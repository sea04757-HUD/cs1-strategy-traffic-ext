using System;
using System.Collections.Generic;
using ICities;

namespace StrategyTrafficExtMod
{
    public sealed class ModInfo : IUserMod
    {
        public const string VersionString = "1.1.0-traffic";

        public string Name
        {
            get { return "Strategy Traffic Relief Extension"; }
        }

        public string Description
        {
            get { return "Lightweight, zero-Harmony traffic relief mod (standalone + Strategy Bridge Mod). Coexists with TM:PE."; }
        }

        public void OnDisabled()
        {
            BridgeRegistrar.UnregisterAll();
        }

        public void OnSettingsUI(UIHelperBase helper)
        {
            ModSettings settings = ModSettings.Current;

            UIHelperBase optGroup = helper.AddGroup("通用规则 / General Options");
            optGroup.AddCheckbox(
                "保护玩家手动设置的红绿灯 / Respect custom traffic lights",
                settings.RespectCustomLights,
                delegate(bool isChecked)
                {
                    settings.RespectCustomLights = isChecked;
                    settings.Save();
                });
            optGroup.AddCheckbox(
                "检测到 TM:PE 时死锁疏通自动让位 / Yield stuck-car clearing to TM:PE",
                settings.RespectTmpe,
                delegate(bool isChecked)
                {
                    settings.RespectTmpe = isChecked;
                    settings.Save();
                });
            optGroup.AddCheckbox(
                "载入存档后自动清理一次支路冗余红绿灯 / Auto-clean minor lights on city load",
                settings.AutoOptimizeOnLoad,
                delegate(bool isChecked)
                {
                    settings.AutoOptimizeOnLoad = isChecked;
                    settings.Save();
                });
            optGroup.AddCheckbox(
                "后台定时疏通长期死锁私家车（每 45 秒）/ Periodic stuck-car relief (every 45s)",
                settings.AutoClearStuck,
                delegate(bool isChecked)
                {
                    settings.AutoClearStuck = isChecked;
                    settings.Save();
                });

            UIHelperBase actGroup = helper.AddGroup("立即执行（进入城市后可用）/ Manual Actions (In-Game)");
            actGroup.AddButton(
                "清理全城支路冗余红绿灯（保留主干道十字路口）",
                delegate()
                {
                    TriggerInGameAction("optimize_lights");
                });
            actGroup.AddButton(
                "应急疏通长期死锁私家车（最多 15 辆）",
                delegate()
                {
                    TriggerInGameAction("clear_stuck");
                });
        }

        private static void TriggerInGameAction(string kind)
        {
            if (!TrafficLoadingExtension.CityLoaded)
            {
                UnityEngine.Debug.Log("[StrategyTrafficExt] Manual action skipped: load a city first.");
                return;
            }
            SimulationManager sim = SimulationManager.instance;
            if (sim == null) return;

            ModSettings settings = ModSettings.Current;
            sim.AddAction(delegate()
            {
                try
                {
                    if (!TrafficLoadingExtension.CityLoaded) return;
                    Dictionary<string, object> args = new Dictionary<string, object>();
                    args["districtId"] = 0;
                    Dictionary<string, object> res;
                    if (kind == "optimize_lights")
                    {
                        args["mode"] = "remove_minor";
                        args["respectCustom"] = settings.RespectCustomLights;
                        res = TrafficActions.ExecuteOptimizeTrafficLights(args);
                    }
                    else
                    {
                        args["maxCount"] = 15;
                        args["minBlockCounter"] = 160;
                        args["includeCargo"] = false;
                        args["forceWithTmpe"] = !settings.RespectTmpe;
                        res = TrafficActions.ExecuteClearStuckVehicles(args);
                    }
                    if (res != null && res.ContainsKey("message"))
                    {
                        UnityEngine.Debug.Log("[StrategyTrafficExt] " + res["message"]);
                    }
                }
                catch (Exception ex)
                {
                    UnityEngine.Debug.LogWarning("[StrategyTrafficExt] Manual action failed: " + ex.Message);
                }
            });
        }
    }
}
