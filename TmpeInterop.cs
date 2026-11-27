using System;
using System.Reflection;
using ColossalFramework.Plugins;

namespace StrategyTrafficExtMod
{
    /// <summary>
    /// Zero-dependency reflection interop with TM:PE (CitiesSkylinesMods/TMPE, MIT).
    /// Protects TM:PE timed/manual signals and safely yields if TM:PE is enabled
    /// but its runtime API cannot be bound.
    /// </summary>
    public static class TmpeInterop
    {
        private static bool _probed;
        private static bool _tmpeEnabled;
        private static bool _apiReady;
        private static object _tlSimManager;
        private static MethodInfo _hasTimedSim;
        private static MethodInfo _hasManualSim;
        private static object _tlManager;
        private static MethodInfo _removeTrafficLight;
        private static int _removeArgCount;

        public static void ResetProbe()
        {
            _probed = false;
            _tmpeEnabled = false;
            _apiReady = false;
            _tlSimManager = null;
            _hasTimedSim = null;
            _hasManualSim = null;
            _tlManager = null;
            _removeTrafficLight = null;
            _removeArgCount = 0;
        }

        public static void EnsureProbed()
        {
            if (_probed) return;
            _probed = true;
            _tmpeEnabled = DetectTmpeEnabled();
            if (!_tmpeEnabled) return;

            try
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                Type constantsType = null;
                for (int i = 0; i < assemblies.Length; i++)
                {
                    Type t = assemblies[i].GetType("TrafficManager.Constants", false);
                    if (t != null)
                    {
                        constantsType = t;
                        break;
                    }
                }
                if (constantsType == null) return;

                PropertyInfo mfProp = constantsType.GetProperty(
                    "ManagerFactory",
                    BindingFlags.Public | BindingFlags.Static);
                if (mfProp == null) return;
                object factory = mfProp.GetValue(null, null);
                if (factory == null) return;

                Type fType = factory.GetType();
                PropertyInfo simProp = fType.GetProperty("TrafficLightSimulationManager");
                PropertyInfo tlProp = fType.GetProperty("TrafficLightManager");
                if (simProp != null) _tlSimManager = simProp.GetValue(factory, null);
                if (tlProp != null) _tlManager = tlProp.GetValue(factory, null);

                if (_tlSimManager != null)
                {
                    Type sType = _tlSimManager.GetType();
                    _hasTimedSim = sType.GetMethod("HasTimedSimulation", new Type[] { typeof(ushort) });
                    _hasManualSim = sType.GetMethod("HasManualSimulation", new Type[] { typeof(ushort) });
                }

                if (_tlManager != null)
                {
                    Type mType = _tlManager.GetType();
                    MethodInfo m2 = mType.GetMethod(
                        "RemoveTrafficLight",
                        new Type[] { typeof(ushort), typeof(NetNode).MakeByRefType() });
                    if (m2 != null)
                    {
                        _removeTrafficLight = m2;
                        _removeArgCount = 2;
                    }
                    else
                    {
                        MethodInfo m1 = mType.GetMethod("RemoveTrafficLight", new Type[] { typeof(ushort) });
                        if (m1 != null)
                        {
                            _removeTrafficLight = m1;
                            _removeArgCount = 1;
                        }
                    }
                }

                _apiReady = (_tlSimManager != null && _tlManager != null && _removeTrafficLight != null);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[StrategyTrafficExt] TM:PE reflection probe failed: " + ex.Message);
                _apiReady = false;
            }
        }

        public static bool IsTmpeEnabled
        {
            get { EnsureProbed(); return _tmpeEnabled; }
        }

        public static bool IsTmpeApiReady
        {
            get { EnsureProbed(); return _apiReady; }
        }

        public static bool IsSafeToModifyLights()
        {
            EnsureProbed();
            if (!_tmpeEnabled) return true;
            return _apiReady;
        }

        public static bool IsNodeManagedByTmpeSignal(ushort nodeId)
        {
            EnsureProbed();
            if (!_tmpeEnabled || !_apiReady || _tlSimManager == null) return false;
            try
            {
                object[] args = new object[] { nodeId };
                if (_hasTimedSim != null && (bool)_hasTimedSim.Invoke(_tlSimManager, args)) return true;
                if (_hasManualSim != null && (bool)_hasManualSim.Invoke(_tlSimManager, args)) return true;
            }
            catch
            {
                // Err on the side of caution if invocation fails
                return true;
            }
            return false;
        }

        public static bool TryRemoveTrafficLightViaTmpe(ushort nodeId, ref NetNode node)
        {
            EnsureProbed();
            if (!_tmpeEnabled || !_apiReady || _tlManager == null || _removeTrafficLight == null)
            {
                return false;
            }
            try
            {
                if (_removeArgCount == 2)
                {
                    object[] args = new object[] { nodeId, node };
                    object ret = _removeTrafficLight.Invoke(_tlManager, args);
                    if (args[1] is NetNode)
                    {
                        node = (NetNode)args[1];
                    }
                    return (ret is bool) ? (bool)ret : true;
                }
                else
                {
                    object ret = _removeTrafficLight.Invoke(_tlManager, new object[] { nodeId });
                    return (ret is bool) ? (bool)ret : true;
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[StrategyTrafficExt] TM:PE RemoveTrafficLight failed on node " + nodeId + ": " + ex.Message);
                return false;
            }
        }

        private static bool DetectTmpeEnabled()
        {
            try
            {
                PluginManager pm = PluginManager.instance;
                if (pm == null) return false;
                foreach (PluginManager.PluginInfo info in pm.GetPluginsInfo())
                {
                    if (info == null || !info.isEnabled) continue;
                    string wid = info.publishedFileID.AsUInt64.ToString();
                    if (wid == "1637663252" || wid == "1806963141") return true;
                    string lower = (info.name ?? "").ToLowerInvariant();
                    if (lower.Contains("trafficmanager") || lower.Contains("tmpe")) return true;
                }
            }
            catch
            {
                // Ignore
            }
            return false;
        }
    }
}
