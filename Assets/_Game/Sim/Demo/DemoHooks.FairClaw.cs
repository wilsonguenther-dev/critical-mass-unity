// Demo tools: the kaiju does not strike somebody it has just stunned. Off by default; while it is off this block is not in the config fingerprint,
// World.Demo.Fair is null and every blow lands as ever. What it changes: docs/demo/HOOKS.md ("A fair claw").
using System;
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>The switch and its number (DemoConfig.FairClaw).</summary>
    public sealed class FairClawDemoConfig
    {
        /// <summary>Whom the grown kaiju's stomp or claw has stunned, neither of them hits again before he could do something about it. For both sides the same.</summary>
        public bool On = false;
        /// <summary>This long after the stun is over (real s).</summary>
        public double After = 0.6;

        public bool AnyOn => On;

        public FairClawDemoConfig Clone() => (FairClawDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    /// <summary>World.Demo.Fair: null unless the rule is on, so nothing of it is hashed in any other match.</summary>
    public sealed class FairClawDemoState
    {
        /// <summary>Per fighter: ticks the kaiju still spares him. They start to run when his stun is over.</summary>
        public int[] Left = Array.Empty<int>();

        public void Init(World w) => Left = new int[w.X.Length];   // the capacity: the fighter count is only set by InitWorld
        public void Reset() => Array.Clear(Left, 0, Left.Length);
    }

    public static partial class DemoHooks
    {
        static void FairClawStep(World w)
        {
            if (w.Demo.Fair == null) return;
            int[] left = w.Demo.Fair.Left;
            for (int i = 0; i < w.ActorCount; i++)
            {
                if (left[i] <= 0) continue;
                if (!w.Actors[i].Alive) left[i] = 0;
                else if (w.Actors[i].HitStunTicks <= 0) left[i]--;
            }
        }

        /// <summary>Kaiju.Ai, after a blow of the kaiju has landed on fighter id.</summary>
        internal static void KaijuHit(World w, int id)
        {
            if (w.Demo == null || w.Demo.Fair == null || !w.Actors[id].Alive || w.Actors[id].HitStunTicks <= 0) return;
            w.Demo.Fair.Left[id] = Durations.RealSeconds(w.Config, Cfg(w).FairClaw.After, w.Dur.Pace);
        }

        /// <summary>Kaiju.Ai: this blow goes past him.</summary>
        public static bool KaijuSpares(World w, int id) => w.Demo != null && w.Demo.Fair != null && w.Demo.Fair.Left[id] > 0;

        /// <summary>Kaiju.Ai: a claw that begins now would still go past him, so it waits.</summary>
        internal static bool KaijuWaits(World w, int id, int windup) => KaijuSpares(w, id) && w.Actors[id].HitStunTicks + w.Demo.Fair.Left[id] > windup;
    }
}
