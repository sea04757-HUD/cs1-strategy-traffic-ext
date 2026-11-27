using System;
using System.IO;
using System.Text;

namespace StrategyTrafficExtMod
{
    /// <summary>
    /// Lightweight key=value settings persisted in %LOCALAPPDATA%\Colossal Order\Cities_Skylines\StrategyTrafficExt.cfg.
    /// </summary>
    public sealed class ModSettings
    {
        private static readonly object Sync = new object();
        private static ModSettings _current;

        public bool RespectCustomLights = true;
        public bool RespectTmpe = true;
        public bool AutoOptimizeOnLoad = false;
        public bool AutoClearStuck = false;

        public static ModSettings Current
        {
            get
            {
                lock (Sync)
                {
                    if (_current == null)
                    {
                        _current = Load();
                    }
                    return _current;
                }
            }
        }

        private static string GetConfigPath()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string dir = Path.Combine(Path.Combine(localAppData, "Colossal Order"), "Cities_Skylines");
            return Path.Combine(dir, "StrategyTrafficExt.cfg");
        }

        public static ModSettings Load()
        {
            ModSettings s = new ModSettings();
            try
            {
                string path = GetConfigPath();
                if (File.Exists(path))
                {
                    string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                    for (int i = 0; i < lines.Length; i++)
                    {
                        string line = lines[i].Trim();
                        if (line.Length == 0 || line.StartsWith("#")) continue;
                        int eq = line.IndexOf('=');
                        if (eq <= 0) continue;
                        string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                        string val = line.Substring(eq + 1).Trim().ToLowerInvariant();
                        bool b = (val == "true" || val == "1");
                        if (key == "respectcustomlights") s.RespectCustomLights = b;
                        else if (key == "respecttmpe") s.RespectTmpe = b;
                        else if (key == "autooptimizeonload") s.AutoOptimizeOnLoad = b;
                        else if (key == "autoclearstuck") s.AutoClearStuck = b;
                    }
                }
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[StrategyTrafficExt] Failed to load settings: " + ex.Message);
            }
            return s;
        }

        public void Save()
        {
            try
            {
                string path = GetConfigPath();
                string dir = Path.GetDirectoryName(path);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                string content = "# StrategyTrafficExtMod settings\r\n"
                    + "respectCustomLights=" + (RespectCustomLights ? "true" : "false") + "\r\n"
                    + "respectTmpe=" + (RespectTmpe ? "true" : "false") + "\r\n"
                    + "autoOptimizeOnLoad=" + (AutoOptimizeOnLoad ? "true" : "false") + "\r\n"
                    + "autoClearStuck=" + (AutoClearStuck ? "true" : "false") + "\r\n";
                File.WriteAllText(path, content, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogWarning("[StrategyTrafficExt] Failed to save settings: " + ex.Message);
            }
        }
    }
}
