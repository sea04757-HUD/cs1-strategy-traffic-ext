using ICities;

namespace StrategyTrafficExtMod
{
    public sealed class ModInfo : IUserMod
    {
        public const string VersionString = "1.0.0-traffic";

        public string Name
        {
            get { return "Strategy Traffic Relief Extension"; }
        }

        public string Description
        {
            get { return "Lightweight, zero-Harmony traffic diagnostics and relief extension for Strategy Bridge Mod. Coexists with TM:PE."; }
        }

        public void OnDisabled()
        {
            BridgeRegistrar.UnregisterAll();
        }
    }
}
