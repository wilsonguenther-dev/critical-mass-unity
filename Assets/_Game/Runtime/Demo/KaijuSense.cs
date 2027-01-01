using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Config;

namespace CriticalMass.Runtime.Demo
{
    /// <summary>
    /// What the computer fighters do about the other side's kaiju (KaijuSenseDemoConfig). Every sandbox match has the setting
    /// (DemoRules.ApplySandbox): they keep the hill, step out of its blows and help a player who hits it. To compare: -kaijuHunt starts
    /// without it, and one or two of five hunt it all the time it is up.
    /// </summary>
    public static class KaijuSense
    {
        public const string HuntFlag = "-kaijuHunt";

        static bool? _on;
        public static bool On => _on ?? (_on = !GamePaths.HasFlag(HuntFlag)).Value;

        /// <summary>Tests and pictures; null = what the start line says.</summary>
        public static void Set(bool? on) => _on = on;
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => Set(null);

        /// <summary>Into a sandbox match's own config, after its rules.</summary>
        public static void ApplyTo(GameConfig cfg) => cfg.Depth.Demo.KaijuSense.On = On;
    }
}
