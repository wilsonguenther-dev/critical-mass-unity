// Demo tools, lane 5 (attack timing that belongs to the demo only). Lane 5 owns this whole file and edits no other file in Sim.
// What each method is for and when it runs: docs/demo/HOOKS.md.
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>Lane 5's knobs (DemoConfig.Feel). An array needs its own line in Clone.</summary>
    public sealed class FeelDemoConfig
    {
        public FeelDemoConfig Clone() => (FeelDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    /// <summary>Lane 5's sim state (World.Demo.Feel): public fields only, arrays sized in Init. After adding a field, regenerate
    /// Net/StateHash.Generated.cs (docs/demo/HOOKS.md).</summary>
    public sealed class FeelDemoState
    {
        public void Init(World w) { }
        public void Reset(World w) { }
    }

    public static partial class DemoHooks
    {
        static void FeelRules(GameConfig cfg) { }
        static void FeelApply(World w, DemoCommand c) { }
        static void FeelStep(World w, double dt) { }
        static void FeelEndStep(World w) { }

        static double FeelSpeedScale(World w, int id) => 1.0;
    }
}
