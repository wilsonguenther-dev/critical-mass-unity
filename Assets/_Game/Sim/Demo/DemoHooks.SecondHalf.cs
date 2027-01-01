// Demo tools: the second half of a sandbox match. Off by default; while it is off this block is not in the config fingerprint and a kaiju
// that was knocked out is back after KaijuConfig.KoSeconds. What the kaiju is worth and what this rule changes: docs/demo/SECOND-HALF.md.
using System;
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>The switch and its number (DemoConfig.SecondHalf).</summary>
    public sealed class SecondHalfDemoConfig
    {
        /// <summary>A side's kaiju that the other side knocks out stays down for most of what is left: then nobody has it.</summary>
        public bool On = false;
        /// <summary>For this long, instead of KaijuConfig.KoSeconds.</summary>
        public double DownSeconds = 105;

        public bool AnyOn => On;

        public SecondHalfDemoConfig Clone() => (SecondHalfDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        /// <summary>How long the kaiju that falls now is down: seconds, or the rule's own time for a side's kaiju.</summary>
        static double SecondHalfDown(World w, double seconds) =>
            Cfg(w).SecondHalf.On && (w.Kaiju.State == KaijuState.Azure || w.Kaiju.State == KaijuState.Crimson) ? Cfg(w).SecondHalf.DownSeconds : seconds;
    }
}
