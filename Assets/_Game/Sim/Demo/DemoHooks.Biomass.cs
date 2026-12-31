// Demo tools, lane 2 (carry limit, carry slowdown, throw). Lane 2 owns this whole file and edits no other file in Sim.
// What each method is for and when it runs: docs/demo/HOOKS.md.
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>Lane 2's knobs (DemoConfig.Biomass). An array needs its own line in Clone.</summary>
    public sealed class BiomassDemoConfig
    {
        public BiomassDemoConfig Clone() => (BiomassDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    /// <summary>Lane 2's sim state (World.Demo.Biomass): public fields only, arrays sized in Init. After adding a field, regenerate
    /// Net/StateHash.Generated.cs (docs/demo/HOOKS.md).</summary>
    public sealed class BiomassDemoState
    {
        public void Init(World w) { }
        public void Reset(World w) { }
    }

    public static partial class DemoHooks
    {
        static void BiomassRules(GameConfig cfg) { }
        static void BiomassApply(World w, DemoCommand c) { }
        static void BiomassStep(World w, double dt) { }
        static void BiomassEndStep(World w) { }

        static double BiomassSpeedScale(World w, int id) => 1.0;
        static double BiomassCarryCap(World w, int id, double cap) => cap;
        static int BiomassMeatCap(World w, int id, int cap) => cap;
        static int BiomassNodeCost(World w, int id, ResourceNode node) => 1;
    }
}
