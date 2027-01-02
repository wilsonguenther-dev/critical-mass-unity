// Demo tools: whose place a player's class takes. Off by default; while it is off this block is not in the config fingerprint and the sides are
// made up as ever (World.BuildRoster). What it changes: docs/demo/HOOKS.md ("Fair classes").
using System;
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>The switch and its number (DemoConfig.FairClasses).</summary>
    public sealed class FairClassesDemoConfig
    {
        /// <summary>A side is two Warriors, a Farmer, a Miner and a Healer. Who picks the Builder or Demolitions takes the place of a Warrior, and his side
        /// fights with one Warrior against two. With this on both Warriors stay and the fighter of MakesRoom goes. No number of a class changes.</summary>
        public bool On = false;
        /// <summary>The class that makes room, if the side has one.</summary>
        public ClassId MakesRoom = ClassId.Miner;

        public bool AnyOn => On;

        public FairClassesDemoConfig Clone() => (FairClassesDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        /// <summary>World.BuildRoster: the class that makes room for a player's class his side does not have; usual unless the rule is on.</summary>
        internal static int MakesRoom(GameConfig c, int[] counts, int usual)
        {
            DemoConfig d = c.Depth.Demo;
            if (d == null || !d.On || !d.FairClasses.On) return usual;
            int k = (int)d.FairClasses.MakesRoom;
            return counts[k] > 0 ? k : usual;
        }
    }
}
