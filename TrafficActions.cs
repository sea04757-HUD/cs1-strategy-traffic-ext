using System;
using System.Collections.Generic;
using UnityEngine;

namespace StrategyTrafficExtMod
{
    /// <summary>
    /// Controlled macro traffic-relief actions (simulation thread only).
    /// </summary>
    public static class TrafficActions
    {
        private const int ClearCooldownSeconds = 15;
        private static DateTime _lastClearUtc = DateTime.MinValue;

        private struct StuckCandidate
        {
            public int VehicleId;
            public int BlockCounter;
        }

        public static void ResetSessionState()
        {
            _lastClearUtc = DateTime.MinValue;
            TmpeInterop.ResetProbe();
            TrafficAnalyzer.InvalidateCache();
        }

        /// <summary>
        /// Action: ext_traffic_optimize_lights
        /// Args: { districtId?: 0..127, mode?: "remove_minor" | "remove_all", respectCustom?: true }
        /// </summary>
        public static Dictionary<string, object> ExecuteOptimizeTrafficLights(Dictionary<string, object> args)
        {
            int districtId = GetInt(args, "districtId", 0, 0, 127);
            string mode = GetString(args, "mode", "remove_minor").ToLowerInvariant();
            if (mode != "remove_minor" && mode != "remove_all") mode = "remove_minor";
            bool respectCustom = GetBool(args, "respectCustom", true);

            NetManager nm = NetManager.instance;
            DistrictManager dm = DistrictManager.instance;
            if (nm == null || nm.m_nodes.m_buffer == null || nm.m_segments.m_buffer == null)
            {
                throw new InvalidOperationException("NetManager unavailable.");
            }
            if (districtId > 0)
            {
                if (dm == null || dm.m_districts.m_buffer == null || districtId >= dm.m_districts.m_buffer.Length
                    || (dm.m_districts.m_buffer[districtId].m_flags & District.Flags.Created) == 0)
                {
                    throw new ArgumentException("District does not exist: " + districtId);
                }
            }

            if (!TmpeInterop.IsSafeToModifyLights())
            {
                Dictionary<string, object> skipped = new Dictionary<string, object>();
                skipped["districtId"] = districtId;
                skipped["mode"] = mode;
                skipped["removed"] = 0;
                skipped["skippedTmpeUnavailable"] = true;
                skipped["message"] = "检测到 TM:PE 已启用但接口未就绪，已安全跳过红绿灯修改以防冲突。";
                return skipped;
            }

            NetNode[] nodes = nm.m_nodes.m_buffer;
            NetSegment[] segs = nm.m_segments.m_buffer;
            int totalNodes = Math.Min((int)nm.m_nodes.m_size, nodes.Length);

            int inspected = 0;
            int removed = 0;
            int keptMajor = 0;
            int skippedCustom = 0;
            int skippedTmpeTimed = 0;

            for (int i = 1; i < totalNodes; i++)
            {
                NetNode.Flags flags = nodes[i].m_flags;
                if ((flags & NetNode.Flags.Created) == 0 || (flags & NetNode.Flags.Deleted) != 0) continue;
                if ((flags & NetNode.Flags.Junction) == 0) continue;
                if ((flags & (NetNode.Flags.Outside | NetNode.Flags.Untouchable)) != 0) continue;
                if ((flags & NetNode.Flags.TrafficLights) == 0) continue;

                if (districtId > 0 && dm != null && dm.GetDistrict(nodes[i].m_position) != (byte)districtId)
                {
                    continue;
                }

                inspected++;

                if (respectCustom && (flags & NetNode.Flags.CustomTrafficLights) != 0)
                {
                    skippedCustom++;
                    continue;
                }

                ushort nodeId = (ushort)i;
                if (TmpeInterop.IsNodeManagedByTmpeSignal(nodeId))
                {
                    skippedTmpeTimed++;
                    continue;
                }

                if (mode == "remove_minor" && IsCrossingOfTwoArterials(nodeId, ref nodes[i], segs))
                {
                    keptMajor++;
                    continue;
                }

                if (TmpeInterop.IsTmpeEnabled)
                {
                    NetNode nodeCopy = nodes[i];
                    if (TmpeInterop.TryRemoveTrafficLightViaTmpe(nodeId, ref nodeCopy))
                    {
                        nodes[i] = nodeCopy;
                        nm.UpdateNodeFlags(nodeId);
                        nm.UpdateNodeRenderer(nodeId, true);
                        removed++;
                    }
                }
                else
                {
                    nodes[i].m_flags = (flags & ~NetNode.Flags.TrafficLights) | NetNode.Flags.CustomTrafficLights;
                    nm.UpdateNodeFlags(nodeId);
                    nm.UpdateNodeRenderer(nodeId, true);
                    removed++;
                }
            }

            TrafficAnalyzer.InvalidateCache();

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["districtId"] = districtId;
            res["mode"] = mode;
            res["inspectedLightNodes"] = inspected;
            res["removed"] = removed;
            res["keptMajorIntersections"] = keptMajor;
            res["skippedCustomNodes"] = skippedCustom;
            res["skippedTmpeSignals"] = skippedTmpeTimed;
            res["tmpeDetected"] = TmpeInterop.IsTmpeEnabled;
            res["message"] = "已治理路口红绿灯：移除 " + removed + " 处冗余红绿灯，保留 " + keptMajor + " 处主干道十字路口。";
            return res;
        }

        /// <summary>
        /// Action: ext_traffic_clear_stuck
        /// Args: { districtId?: 0..127, maxCount?: 1..50, minBlockCounter?: 80..250, includeCargo?: false, forceWithTmpe?: false }
        /// </summary>
        public static Dictionary<string, object> ExecuteClearStuckVehicles(Dictionary<string, object> args)
        {
            int districtId = GetInt(args, "districtId", 0, 0, 127);
            int maxCount = GetInt(args, "maxCount", 15, 1, 50);
            int minBlockCounter = GetInt(args, "minBlockCounter", 160, 80, 250);
            bool includeCargo = GetBool(args, "includeCargo", false);
            bool forceWithTmpe = GetBool(args, "forceWithTmpe", false);

            if (TmpeInterop.IsTmpeEnabled && !forceWithTmpe)
            {
                Dictionary<string, object> yielded = new Dictionary<string, object>();
                yielded["districtId"] = districtId;
                yielded["cleared"] = 0;
                yielded["yieldedToTmpe"] = true;
                yielded["message"] = "检测到 TM:PE 已启用，默认尊重其防消失规则而让位（如需应急疏通可传 forceWithTmpe=true）。";
                return yielded;
            }

            double sinceLast = (DateTime.UtcNow - _lastClearUtc).TotalSeconds;
            if (_lastClearUtc != DateTime.MinValue && sinceLast < ClearCooldownSeconds)
            {
                int waitSec = (int)Math.Ceiling(ClearCooldownSeconds - sinceLast);
                Dictionary<string, object> cool = new Dictionary<string, object>();
                cool["districtId"] = districtId;
                cool["cleared"] = 0;
                cool["cooldownRemainingSec"] = waitSec;
                cool["message"] = "疏通冷却中，请 " + waitSec + " 秒后再试。";
                return cool;
            }

            VehicleManager vm = VehicleManager.instance;
            DistrictManager dm = DistrictManager.instance;
            if (vm == null || vm.m_vehicles.m_buffer == null)
            {
                throw new InvalidOperationException("VehicleManager unavailable.");
            }
            if (districtId > 0)
            {
                if (dm == null || dm.m_districts.m_buffer == null || districtId >= dm.m_districts.m_buffer.Length
                    || (dm.m_districts.m_buffer[districtId].m_flags & District.Flags.Created) == 0)
                {
                    throw new ArgumentException("District does not exist: " + districtId);
                }
            }

            Vehicle[] vehs = vm.m_vehicles.m_buffer;
            int totalVehs = Math.Min((int)vm.m_vehicles.m_size, vehs.Length);

            Vehicle.Flags excludedFlags =
                Vehicle.Flags.Emergency1 |
                Vehicle.Flags.Emergency2 |
                Vehicle.Flags.Stopped |
                Vehicle.Flags.WaitingCargo |
                Vehicle.Flags.WaitingLoading |
                Vehicle.Flags.WaitingSpace |
                Vehicle.Flags.WaitingPath;

            List<StuckCandidate> candidates = new List<StuckCandidate>();
            for (int i = 1; i < totalVehs; i++)
            {
                Vehicle.Flags vf = vehs[i].m_flags;
                if ((vf & Vehicle.Flags.Created) == 0 || (vf & Vehicle.Flags.Deleted) != 0) continue;
                if ((vf & Vehicle.Flags.Spawned) == 0) continue;
                if ((vf & excludedFlags) != 0) continue;
                if (vehs[i].m_leadingVehicle != 0 || vehs[i].m_trailingVehicle != 0) continue;
                if (vehs[i].m_blockCounter < minBlockCounter) continue;
                if (vehs[i].GetLastFrameVelocity().sqrMagnitude >= 0.05f) continue;

                VehicleInfo info = vehs[i].Info;
                if (info == null || info.m_vehicleAI == null) continue;
                bool isPassenger = info.m_vehicleAI is PassengerCarAI;
                bool isCargo = includeCargo && (info.m_vehicleAI is CargoTruckAI);
                if (!isPassenger && !isCargo) continue;

                if (districtId > 0 && dm != null && dm.GetDistrict(vehs[i].GetLastFramePosition()) != (byte)districtId)
                {
                    continue;
                }

                candidates.Add(new StuckCandidate
                {
                    VehicleId = i,
                    BlockCounter = (int)vehs[i].m_blockCounter
                });
            }

            // Clear the most severely deadlocked vehicles first (head of the jam)
            candidates.Sort(CompareStuckDesc);

            int cleared = 0;
            int limit = Math.Min(candidates.Count, maxCount);
            for (int i = 0; i < limit; i++)
            {
                int vid = candidates[i].VehicleId;
                Vehicle.Flags vf = vehs[vid].m_flags;
                if ((vf & Vehicle.Flags.Created) == 0 || (vf & Vehicle.Flags.Deleted) != 0) continue;
                vm.ReleaseVehicle((ushort)vid);
                cleared++;
            }

            if (cleared > 0)
            {
                _lastClearUtc = DateTime.UtcNow;
                TrafficAnalyzer.InvalidateCache();
            }

            Dictionary<string, object> res = new Dictionary<string, object>();
            res["districtId"] = districtId;
            res["cleared"] = cleared;
            res["remainingCandidates"] = Math.Max(0, candidates.Count - cleared);
            res["minBlockCounter"] = minBlockCounter;
            res["includeCargo"] = includeCargo;
            res["message"] = "已安全疏通 " + cleared + " 辆长期死锁车辆（剩余候选 " + Math.Max(0, candidates.Count - cleared) + " 辆）。";
            return res;
        }

        /// <summary>
        /// Distinguishes a true crossing of two arterial roads (>= 4 vehicle lanes meeting at an angle)
        /// from a single arterial passing straight through a T-junction with a minor side street.
        /// </summary>
        private static bool IsCrossingOfTwoArterials(ushort nodeId, ref NetNode node, NetSegment[] segs)
        {
            List<Vector2> arterialDirs = new List<Vector2>();
            for (int s = 0; s < 8; s++)
            {
                ushort segId = node.GetSegment(s);
                if (segId == 0 || segId >= segs.Length) continue;
                NetSegment.Flags sf = segs[segId].m_flags;
                if ((sf & NetSegment.Flags.Created) == 0 || (sf & NetSegment.Flags.Deleted) != 0) continue;

                NetInfo info = segs[segId].Info;
                if (info == null || info.m_class == null || info.m_class.m_service != ItemClass.Service.Road) continue;

                int vehLanes = CountMotorVehicleLanes(info);
                if (vehLanes < 4) continue;

                Vector3 dir3 = (segs[segId].m_startNode == nodeId)
                    ? segs[segId].m_startDirection
                    : segs[segId].m_endDirection;
                Vector2 dir2 = new Vector2(dir3.x, dir3.z);
                float mag = dir2.magnitude;
                if (mag > 0.001f)
                {
                    arterialDirs.Add(dir2 / mag);
                }
            }

            if (arterialDirs.Count < 2) return false;
            for (int a = 0; a < arterialDirs.Count; a++)
            {
                for (int b = a + 1; b < arterialDirs.Count; b++)
                {
                    float dot = Math.Abs(arterialDirs[a].x * arterialDirs[b].x + arterialDirs[a].y * arterialDirs[b].y);
                    // Non-collinear (< ~45 deg from perpendicular) => two distinct arterial roads crossing
                    if (dot < 0.70f) return true;
                }
            }
            return false;
        }

        private static int CountMotorVehicleLanes(NetInfo info)
        {
            if (info == null || info.m_lanes == null) return 0;
            int count = 0;
            for (int i = 0; i < info.m_lanes.Length; i++)
            {
                NetInfo.Lane lane = info.m_lanes[i];
                if (lane == null) continue;
                if ((lane.m_laneType & NetInfo.LaneType.Vehicle) != 0
                    && (lane.m_vehicleType & VehicleInfo.VehicleType.Car) != 0)
                {
                    count++;
                }
            }
            return count;
        }

        private static int CompareStuckDesc(StuckCandidate a, StuckCandidate b)
        {
            int cmp = b.BlockCounter.CompareTo(a.BlockCounter);
            if (cmp != 0) return cmp;
            return a.VehicleId.CompareTo(b.VehicleId);
        }

        private static int GetInt(Dictionary<string, object> args, string key, int def, int min, int max)
        {
            if (args == null) return def;
            object obj;
            if (!args.TryGetValue(key, out obj) || obj == null) return def;
            try
            {
                int val = Convert.ToInt32(obj);
                if (val < min) return min;
                if (val > max) return max;
                return val;
            }
            catch
            {
                return def;
            }
        }

        private static string GetString(Dictionary<string, object> args, string key, string def)
        {
            if (args == null) return def;
            object obj;
            if (args.TryGetValue(key, out obj) && obj is string && !string.IsNullOrEmpty((string)obj))
            {
                return ((string)obj).Trim();
            }
            return def;
        }

        private static bool GetBool(Dictionary<string, object> args, string key, bool def)
        {
            if (args == null) return def;
            object obj;
            if (args.TryGetValue(key, out obj) && obj is bool) return (bool)obj;
            return def;
        }
    }
}
