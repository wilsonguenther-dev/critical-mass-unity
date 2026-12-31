// Demo tools, lane 3 (young kaiju, corruption number). Lane 3 owns this whole file and edits no other file in Sim.
// What each method is for and when it runs: docs/demo/HOOKS.md.
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>Lane 3's knobs (DemoConfig.Juvenile). An array needs its own line in Clone.</summary>
    public sealed class JuvenileDemoConfig
    {
        public JuvenileDemoConfig Clone() => (JuvenileDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    /// <summary>Lane 3's sim state (World.Demo.Juvenile): public fields only, arrays sized in Init. After adding a field, regenerate
    /// Net/StateHash.Generated.cs (docs/demo/HOOKS.md).</summary>
    public sealed class JuvenileDemoState
    {
        public void Init(World w) { }
        public void Reset(World w) { }
    }

    public static partial class DemoHooks
    {
        static void JuvenileRules(GameConfig cfg) { }
        static void JuvenileApply(World w, DemoCommand c) { }
        static void JuvenileStep(World w, double dt) { }
        static void JuvenileEndStep(World w) { }
    }
}
