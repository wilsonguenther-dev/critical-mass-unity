using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Config;

namespace CriticalMass.Runtime.Demo
{
    /// <summary>
    /// SWINGS LAND (DemoHooks.Swings.cs) as the game starts with it: off. To feel it: tick Critical Mass, Demo, Swings land in the Editor,
    /// or start with -swingsLand. Then the demo panel has a line that turns it on and off in the match, so both can be felt in a row.
    /// </summary>
    public static class SwingRules
    {
        public const string Flag = "-swingsLand", PrefKey = "cm.dev.swingsLand";
        public const bool Default = false;

        static bool? _on;
        public static bool On => _on ?? (_on = Default || GamePaths.HasFlag(Flag) || (GamePaths.InEditor && CmPrefs.GetInt(PrefKey, 0) == 1)).Value;

        /// <summary>Tests and the Editor's menu; null = what the start flag and the menu say.</summary>
        public static void Set(bool? on) => _on = on;
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => Set(null);

        /// <summary>Into a sandbox match's own config, after its rules.</summary>
        public static void ApplyTo(GameConfig cfg) => cfg.Depth.Demo.Swings.SwingsLand = On;
    }
}
