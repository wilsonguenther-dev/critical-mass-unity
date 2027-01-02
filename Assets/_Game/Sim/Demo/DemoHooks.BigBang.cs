// Demo tools: a TNT hurts nearly as much at its edge as in its middle. Off by default; while it is off this block is not in the config fingerprint
// and every blast is as ever. What it changes: docs/demo/HOOKS.md ("A big bang").
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>The switch and its number (DemoConfig.BigBang).</summary>
    public sealed class BigBangDemoConfig
    {
        /// <summary>The thrown TNT has its own share at the edge. Both sides the same; her plate, every other blast and what she does to herself are not touched.</summary>
        public bool On = false;
        /// <summary>What is left of a TNT's damage at its edge, instead of PhysicsConfig.BlastEdgeDamageShare.</summary>
        public double EdgeShare = 0.7;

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

        /// <summary>The rule is on in this match (the picture asks the same question).</summary>
        public static bool BigBang(World w) => On(w) && Cfg(w).BigBang.On;
    }
}
