using System;
using System.Collections.Generic;
using UnityEngine;

namespace StrategyTrafficExtMod
{
    /// <summary>
    /// Lightweight read-only traffic congestion analyzer (simulation thread).
    /// Cached for 5 seconds to avoid unnecessary per-tick scans.
    /// </summary>
    public static class TrafficAnalyzer
    {
        private const int MaxHotspots = 8;
        private const int CongestedDensityThreshold = 60;
        private const long CacheTtlMs = 5000L;

        private static readonly object CacheSync = new object();
        private static Dictionary<string, object> _cachedReport;
        private static long _cachedAtUnixMs;

        private struct HotspotEntry
        {
            public int SegmentId;
            public int Density;
            public int DistrictId;
            public bool HasTrafficLight;
            public Vector3 Pos;
        }

        public static void InvalidateCache()
        {
            lock (CacheSync)
            {
                _cachedReport = null;
                _cachedAtUnixMs = 0;
            }
        }

        public static Dictionary<string, object> CaptureTrafficReportOnSimThread()
        {
            long nowMs = UtcUnixMs();
            lock (CacheSync)
            {
                if (_cachedReport != null && (nowMs - _cachedAtUnixMs) < CacheTtlMs)
                {
                    return _cachedReport;
                }
            }

            Dictionary<string, object> report = BuildReportOnSimThread();
            lock (CacheSync)
            {
                _cachedReport = report;
                _cachedAtUnixMs = nowMs;
            }
            return report;
        }

        private static Dictionary<string, object> BuildReportOnSimThread()
        {
            Dictionary<string, object> res = new Dictionary<string, object>();
            NetManager nm = NetManager.instance;
            DistrictManager dm = DistrictManager.instance;
            VehicleManager vm = VehicleManager.instance;

            if (nm == null || nm.m_segments.m_buffer == null || nm.m_nodes.m_buffer == null)
            {
                res["available"] = false;
                return res;
            }

            NetSegment[] segs = nm.m_segments.m_buffer;
            NetNode[] nodes = nm.m_nodes.m_buffer;
            int totalSegs = Math.Min((int)nm.m_segments.m_size, segs.Length);

            long densitySum = 0;
            int roadSegCount = 0;
            int congestedCount = 0;
            List<HotspotEntry> candidates = new List<HotspotEntry>();

            for (int i = 1; i < totalSegs; i++)
            {
                NetSegment.Flags flags = segs[i].m_flags;
                if ((flags & NetSegment.Flags.Created) == 0 || (flags & NetSegment.Flags.Deleted) != 0) continue;

                NetInfo info = segs[i].Info;
                if (info == null || info.m_class == null || info.m_class.m_service != ItemClass.Service.Road) continue;

                int density = (int)segs[i].m_trafficDensity;
                roadSegCount++;
                densitySum += density;

                if (density >= CongestedDensityThreshold)
                {
                    congestedCount++;
                    ushort sNode = segs[i].m_startNode;
                    ushort eNode = segs[i].m_endNode;
                    bool hasLight = false;
                    if (sNode > 0 && sNode < nodes.Length && (nodes[sNode].m_flags & NetNode.Flags.TrafficLights) != 0)
                    {
                        hasLight = true;
                    }
                    else if (eNode > 0 && eNode < nodes.Length && (nodes[eNode].m_flags & NetNode.Flags.TrafficLights) != 0)
                    {
                        hasLight = true;
                    }

                    Vector3 mid = segs[i].m_middlePosition;
                    int dId = (dm != null) ? (int)dm.GetDistrict(mid) : 0;

                    candidates.Add(new HotspotEntry
                    {
                        SegmentId = i,
                        Density = density,
                        DistrictId = dId,
                        HasTrafficLight = hasLight,
                        Pos = mid
                    });
                }
            }

            candidates.Sort(CompareHotspotDesc);

            List<object> hotspots = new List<object>();
            int limit = Math.Min(candidates.Count, MaxHotspots);
            for (int i = 0; i < limit; i++)
            {
                HotspotEntry h = candidates[i];
                string roadName = nm.GetSegmentName((ushort)h.SegmentId);
                string dName = "全市范围";
                if (h.DistrictId > 0 && dm != null)
                {
                    string rawD = dm.GetDistrictName(h.DistrictId);
                    if (!string.IsNullOrEmpty(rawD)) dName = rawD;
                    else dName = "行政区 #" + h.DistrictId;
                }

                Dictionary<string, object> item = new Dictionary<string, object>();
                item["segmentId"] = h.SegmentId;
                item["roadName"] = string.IsNullOrEmpty(roadName) ? ("道路 #" + h.SegmentId) : roadName;
                item["districtId"] = h.DistrictId;
                item["districtName"] = dName;
                item["density"] = h.Density;
                item["flow"] = Math.Max(0, 100 - h.Density);
                item["hasTrafficLight"] = h.HasTrafficLight;
                item["x"] = (double)h.Pos.x;
                item["y"] = (double)h.Pos.y;
                item["z"] = (double)h.Pos.z;
                hotspots.Add(item);
            }

            int stuckVehicles = 0;
            if (vm != null && vm.m_vehicles.m_buffer != null)
            {
                Vehicle[] vehs = vm.m_vehicles.m_buffer;
                int totalVehs = Math.Min((int)vm.m_vehicles.m_size, vehs.Length);
                for (int i = 1; i < totalVehs; i++)
                {
                    Vehicle.Flags vf = vehs[i].m_flags;
                    if ((vf & Vehicle.Flags.Created) == 0 || (vf & Vehicle.Flags.Deleted) != 0) continue;
                    if ((vf & Vehicle.Flags.Spawned) == 0) continue;
                    if (vehs[i].m_leadingVehicle != 0) continue;
                    if (vehs[i].m_blockCounter >= 120 && vehs[i].GetLastFrameVelocity().sqrMagnitude < 0.05f)
                    {
                        stuckVehicles++;
                    }
                }
            }

            int avgDensity = roadSegCount > 0 ? (int)(densitySum / roadSegCount) : 0;
            res["available"] = true;
            res["extensionVersion"] = ModInfo.VersionString;
            res["averageFlow"] = Math.Max(0, Math.Min(100, 100 - avgDensity));
            res["roadSegments"] = roadSegCount;
            res["congestedSegments"] = congestedCount;
            res["stuckVehicles"] = stuckVehicles;
            res["tmpeDetected"] = TmpeInterop.IsTmpeEnabled;
            res["tmpeApiReady"] = TmpeInterop.IsTmpeApiReady;
            res["hotspots"] = hotspots;
            return res;
        }

        private static int CompareHotspotDesc(HotspotEntry a, HotspotEntry b)
        {
            int cmp = b.Density.CompareTo(a.Density);
            if (cmp != 0) return cmp;
            return a.SegmentId.CompareTo(b.SegmentId);
        }

        private static long UtcUnixMs()
        {
            return (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds;
        }
    }
}
