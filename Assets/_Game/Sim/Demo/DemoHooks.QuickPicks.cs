// Demo tools: picking in one go gets faster. Off by default; while it is off this block is not in the config fingerprint, World.Demo.Picks is
// null and every pick takes ClassConfig.GatherSeconds. What it changes: docs/demo/HOOKS.md ("Quicker picks").
using System;
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>The switch and its numbers (DemoConfig.QuickPicks).</summary>
    public sealed class QuickPicksDemoConfig
    {
        /// <summary>Each further pick without letting go of the button is faster; a hit, or a load handed in, starts from the beginning. For
        /// every class and both sides the same, and for the computer fighters too.</summary>
        public bool On = false;
        /// <summary>The next pick takes this share of the time of the one before, down to Least of the class's own time: a Farmer's ten take five and a half seconds, and from the sixth on he has time to let go at the number he wants.</summary>
        public double Faster = 0.82, Least = 0.4;

        public bool AnyOn => On;

        public QuickPicksDemoConfig Clone() => (QuickPicksDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    /// <summary>World.Demo.Picks: null unless the rule is on, so nothing of it is hashed in any other match.</summary>
    public sealed class QuickPicksDemoState
    {
        /// <summary>Per fighter: picks since he took hold of the button.</summary>
        public int[] Run = Array.Empty<int>();

        public void Init(World w) => Run = new int[w.X.Length];   // the capacity: the fighter count is only set by InitWorld
        public void Reset() => Array.Clear(Run, 0, Run.Length);
    }

    public static partial class DemoHooks
    {
        /// <summary>How long fighter id's pick takes now, of the seconds his class needs. Also read by the ring and the bar that show it.</summary>
        public static double PickSeconds(World w, int id, double seconds)
        {
            if (w.Demo == null || w.Demo.Picks == null) return seconds;
            QuickPicksDemoConfig q = Cfg(w).QuickPicks;
            double share = 1;
            for (int k = w.Demo.Picks.Run[id]; k > 0 && share > q.Least; k--) share *= q.Faster;
            return seconds * (share > q.Least ? share : q.Least);
        }

        /// <summary>SimResources: one more is in his hands.</summary>
        internal static void PickLanded(World w, int id) { if (w.Demo != null && w.Demo.Picks != null) w.Demo.Picks.Run[id]++; }

        /// <summary>SimResources and Damage: he let go, is down, hands his load in, or was hit.</summary>
        internal static void PickBreaks(World w, int id) { if (w.Demo != null && w.Demo.Picks != null) w.Demo.Picks.Run[id] = 0; }
    }
}
