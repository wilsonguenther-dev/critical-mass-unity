// Demo tools: a TNT hurts nearly as much at its edge as in its middle, and goes off sooner. Off by default; while it is off this block is not in the config fingerprint
// and every blast is as ever. What it changes: docs/demo/HOOKS.md ("A big bang").
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>The switch and its two numbers (DemoConfig.BigBang).</summary>
    public sealed class BigBangDemoConfig
    {
        /// <summary>The thrown TNT has its own share at the edge and its own fuse. Both sides the same; her plate, every other blast and what she does to herself are not touched.</summary>
        public bool On = false;
        /// <summary>What is left of a TNT's damage at its edge, instead of PhysicsConfig.BlastEdgeDamageShare.</summary>
        public double EdgeShare = 0.7;
        /// <summary>From the throw to the blast, in ticks of 1/30 s, instead of DemolitionsTntConfig.FuseTicks (45). It flies for 12 of them, so the red ring is seen for 0.7 s after it has landed: no shorter.</summary>
        public double FuseTicks = 33;

        public bool AnyOn => On;

        public BigBangDemoConfig Clone() => (BigBangDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        /// <summary>The share of a TNT's damage at its edge: share, or the rule's own.</summary>
        public static double TntEdge(World w, double share) => BigBang(w) ? Cfg(w).BigBang.EdgeShare : share;

        /// <summary>A TNT's fuse: ticks, or the rule's own.</summary>
        public static double TntFuse(World w, double ticks) => BigBang(w) ? Cfg(w).BigBang.FuseTicks : ticks;   // counted at 30 Hz like ticks; who asks turns it into ticks with Durations.T30

        /// <summary>The rule is on in this match (the picture asks the same question).</summary>
        public static bool BigBang(World w) => On(w) && Cfg(w).BigBang.On;
    }
}
