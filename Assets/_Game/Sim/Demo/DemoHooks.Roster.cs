// Demo tools, lane 1 (class switch, enemy spawn, freeze, health). Lane 1 owns this whole file and edits no other file in Sim.
// What each method is for and when it runs: docs/demo/HOOKS.md.
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>Lane 1's knobs (DemoConfig.Roster). An array needs its own line in Clone.</summary>
    public sealed class RosterDemoConfig
    {
        /// <summary>Extra slots a side for spawned enemies (6 = one per class). 0 until lane 1 can bench them, or they would just
        /// be six more bots. Both sides get the same number because the sim needs equal teams.</summary>
        public int SpareSlotsPerTeam = 0;

        public RosterDemoConfig Clone() => (RosterDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    /// <summary>Lane 1's sim state (World.Demo.Roster): public fields only, arrays sized in Init. After adding a field, regenerate
    /// Net/StateHash.Generated.cs (docs/demo/HOOKS.md).</summary>
    public sealed class RosterDemoState
    {
        public void Init(World w) { }
        public void Reset(World w) { }
    }

    public static partial class DemoHooks
    {
        static void RosterRules(GameConfig cfg) { }
        static void RosterApply(World w, DemoCommand c) { }
        static void RosterStep(World w, double dt) { }
        static void RosterEndStep(World w) { }

        static bool RosterHoldsKaiju(World w) => false;
        static bool RosterHoldsClock(World w) => false;
        static void RosterBotFrame(World w, int id, InputFrame frame) { }
        static bool RosterHoldsRespawn(World w, int id) => false;
    }
}
