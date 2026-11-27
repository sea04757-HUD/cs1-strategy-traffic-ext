using System;
using System.Collections.Generic;
using System.Reflection;
using ICities;

namespace StrategyTrafficExtMod
{
    /// <summary>
    /// Discovers StrategyBridgeMod.BridgeExtensionRegistry via reflection (zero compile-time
    /// dependency) and registers traffic diagnostics + relief actions with token-safe cleanup.
    /// </summary>
    public static class BridgeRegistrar
    {
        private const int ExpectedProtocolVersion = 1;
        private static readonly object Sync = new object();
        private static readonly List<string> Tokens = new List<string>();
        private static Type _registryType;
        private static bool _registered;

        public static bool IsRegistered
        {
            get { lock (Sync) { return _registered; } }
        }

        public static bool TryRegister()
        {
            lock (Sync)
            {
                if (_registered) return true;

                Type regType = FindRegistryType();
                if (regType == null) return false;

                FieldInfo verField = regType.GetField("ProtocolVersion", BindingFlags.Public | BindingFlags.Static);
                if (verField == null || !(verField.GetValue(null) is int) || (int)verField.GetValue(null) != ExpectedProtocolVersion)
                {
                    return false;
                }

                MethodInfo regAction = regType.GetMethod(
                    "RegisterAction",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new Type[] { typeof(string), typeof(Func<Dictionary<string, object>, Dictionary<string, object>>) },
                    null);
                MethodInfo regSnap = regType.GetMethod(
                    "RegisterSnapshotSection",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new Type[] { typeof(string), typeof(Func<Dictionary<string, object>>) },
                    null);

                if (regAction == null || regSnap == null) return false;

                _registryType = regType;
                List<string> acquired = new List<string>();
                try
                {
                    Func<Dictionary<string, object>, Dictionary<string, object>> optHandler =
                        TrafficActions.ExecuteOptimizeTrafficLights;
                    string t1 = regAction.Invoke(null, new object[] { "ext_traffic_optimize_lights", optHandler }) as string;
                    if (!string.IsNullOrEmpty(t1)) acquired.Add(t1);

                    Func<Dictionary<string, object>, Dictionary<string, object>> clearHandler =
                        TrafficActions.ExecuteClearStuckVehicles;
                    string t2 = regAction.Invoke(null, new object[] { "ext_traffic_clear_stuck", clearHandler }) as string;
                    if (!string.IsNullOrEmpty(t2)) acquired.Add(t2);

                    Func<Dictionary<string, object>> snapProvider =
                        TrafficAnalyzer.CaptureTrafficReportOnSimThread;
                    string t3 = regSnap.Invoke(null, new object[] { "traffic", snapProvider }) as string;
                    if (!string.IsNullOrEmpty(t3)) acquired.Add(t3);

                    if (acquired.Count < 3)
                    {
                        UnregisterTokensLocked(regType, acquired);
                        return false;
                    }

                    Tokens.AddRange(acquired);
                    _registered = true;
                    UnityEngine.Debug.Log("[StrategyTrafficExt] Registered with StrategyBridgeMod core (3 hooks).");
                    return true;
                }
                catch (Exception ex)
                {
                    UnregisterTokensLocked(regType, acquired);
                    UnityEngine.Debug.LogWarning("[StrategyTrafficExt] Registration failed: " + ex.Message);
                    return false;
                }
            }
        }

        public static void UnregisterAll()
        {
            lock (Sync)
            {
                if (_registryType != null && Tokens.Count > 0)
                {
                    UnregisterTokensLocked(_registryType, Tokens);
                }
                Tokens.Clear();
                _registered = false;
                _registryType = null;
            }
        }

        private static void UnregisterTokensLocked(Type regType, List<string> tokens)
        {
            try
            {
                MethodInfo unreg = regType.GetMethod(
                    "Unregister",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new Type[] { typeof(string) },
                    null);
                if (unreg == null) return;
                for (int i = 0; i < tokens.Count; i++)
                {
                    try { unreg.Invoke(null, new object[] { tokens[i] }); } catch { }
                }
            }
            catch
            {
                // Ignore during teardown
            }
        }

        private static Type FindRegistryType()
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type t = assemblies[i].GetType("StrategyBridgeMod.BridgeExtensionRegistry", false);
                if (t != null) return t;
            }
            return null;
        }
    }

    public sealed class TrafficLoadingExtension : LoadingExtensionBase
    {
        public static volatile bool CityLoaded;
        internal static volatile bool PendingAutoOptimize;

        public override void OnLevelLoaded(LoadMode mode)
        {
            base.OnLevelLoaded(mode);
            if (mode == LoadMode.NewGame || mode == LoadMode.LoadGame || mode == LoadMode.NewGameFromScenario)
            {
                CityLoaded = true;
                PendingAutoOptimize = ModSettings.Current.AutoOptimizeOnLoad;
                TrafficActions.ResetSessionState();
                BridgeRegistrar.TryRegister();
            }
        }

        public override void OnLevelUnloading()
        {
            CityLoaded = false;
            PendingAutoOptimize = false;
            BridgeRegistrar.UnregisterAll();
            TrafficActions.ResetSessionState();
            base.OnLevelUnloading();
        }
    }

    public sealed class TrafficThreadingExtension : ThreadingExtensionBase
    {
        private float _retryElapsed;
        private float _loadDelayElapsed;
        private float _autoClearElapsed;

        public override void OnUpdate(float realTimeDelta, float simulationTimeDelta)
        {
            if (!TrafficLoadingExtension.CityLoaded)
            {
                _retryElapsed = 0f;
                _loadDelayElapsed = 0f;
                _autoClearElapsed = 0f;
                return;
            }

            if (!BridgeRegistrar.IsRegistered)
            {
                _retryElapsed += realTimeDelta;
                // Idempotent retry up to 10s in case core mod initializes after this extension
                if (_retryElapsed >= 1.0f && _retryElapsed <= 10.0f)
                {
                    BridgeRegistrar.TryRegister();
                }
            }

            if (TrafficLoadingExtension.PendingAutoOptimize)
            {
                _loadDelayElapsed += realTimeDelta;
                // Wait 3s after city load so TM:PE and road flags settle
                if (_loadDelayElapsed >= 3.0f)
                {
                    TrafficLoadingExtension.PendingAutoOptimize = false;
                    SimulationManager sim = SimulationManager.instance;
                    if (sim != null)
                    {
                        ModSettings settings = ModSettings.Current;
                        sim.AddAction(delegate()
                        {
                            try
                            {
                                if (!TrafficLoadingExtension.CityLoaded) return;
                                Dictionary<string, object> args = new Dictionary<string, object>();
                                args["districtId"] = 0;
                                args["mode"] = "remove_minor";
                                args["respectCustom"] = settings.RespectCustomLights;
                                Dictionary<string, object> res = TrafficActions.ExecuteOptimizeTrafficLights(args);
                                if (res != null && res.ContainsKey("message"))
                                {
                                    UnityEngine.Debug.Log("[StrategyTrafficExt] AutoOptimizeOnLoad: " + res["message"]);
                                }
                            }
                            catch (Exception ex)
                            {
                                UnityEngine.Debug.LogWarning("[StrategyTrafficExt] AutoOptimizeOnLoad failed: " + ex.Message);
                            }
                        });
                    }
                }
            }

            if (ModSettings.Current.AutoClearStuck)
            {
                _autoClearElapsed += realTimeDelta;
                if (_autoClearElapsed >= 45.0f)
                {
                    _autoClearElapsed = 0f;
                    SimulationManager sim = SimulationManager.instance;
                    if (sim != null && !sim.SimulationPaused && !sim.ForcedSimulationPaused)
                    {
                        ModSettings settings = ModSettings.Current;
                        sim.AddAction(delegate()
                        {
                            try
                            {
                                if (!TrafficLoadingExtension.CityLoaded) return;
                                Dictionary<string, object> args = new Dictionary<string, object>();
                                args["districtId"] = 0;
                                args["maxCount"] = 10;
                                args["minBlockCounter"] = 180;
                                args["includeCargo"] = false;
                                args["forceWithTmpe"] = !settings.RespectTmpe;
                                TrafficActions.ExecuteClearStuckVehicles(args);
                            }
                            catch (Exception ex)
                            {
                                UnityEngine.Debug.LogWarning("[StrategyTrafficExt] AutoClearStuck failed: " + ex.Message);
                            }
                        });
                    }
                }
            }
        }
    }
}
