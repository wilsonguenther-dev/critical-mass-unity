// Demo tools: a stomp of the grown kaiju that somebody has to reckon with. Off by default; while it is off this block is not in the config fingerprint and the
// stomp, its place and the computer fighters' answer to it are as ever. It keeps nothing in the World. What it changes: docs/demo/HOOKS.md ("The stomp").
using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Config
{
    /// <summary>The switches and their numbers (DemoConfig.Stomp). Each works alone.</summary>
    public sealed class StompDemoConfig
    {
        /// <summary>A computer fighter notices the warning of a stomp only after a person's time, a new one for every stomp, instead of in the same tick.</summary>
        public bool LateEyes = false;
        /// <summary>That time lies between these two (real s).</summary>
        public double EyesFrom = 0.4, EyesTo = 0.6;
        /// <summary>... and, still in the ring at the end, it gets its jump over the blow right in this share of the stomps. 1 = always, as ever: then the late eyes
        /// alone change next to nothing, because whoever does not walk out jumps.</summary>
        public double JumpShare = 0.5;
        /// <summary>The kaiju puts its foot down where most enemies stand, no farther than Reach from itself, instead of always under itself.</summary>
        public bool AtCrowd = false;
        public double Reach = 3;

        public bool AnyOn => LateEyes || AtCrowd;

        public StompDemoConfig Clone() => (StompDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    public static partial class DemoHooks
    {
        static StompDemoConfig StompCfg(World w) => w.Demo == null ? null : Cfg(w).Stomp;

        /// <summary>BotSteer and BotReflex: this computer fighter has not noticed the stomp that is being wound up. A person's own fighter is never asked.</summary>
        public static bool StompUnseen(World w, int id)
        {
            StompDemoConfig c = StompCfg(w);
            if (c == null || !c.LateEyes || w.Actors[id].IsHuman) return false;
            int left = StompCue.TicksToBlow(w), age = w.Dur.SlamTelegraph - left;
            double s = c.EyesFrom + (c.EyesTo - c.EyesFrom) * BotSkill.Roll(w, id, 941, w.Tick + left);
            return age < s * w.Config.SimHz * w.Dur.Pace;
        }

        /// <summary>BotSteer: it gets this jump right.</summary>
        internal static bool StompJumped(World w, int id)
        {
            StompDemoConfig c = StompCfg(w);
            if (c == null || !c.LateEyes || c.JumpShare >= 1 || w.Actors[id].IsHuman) return true;
            return BotSkill.Roll(w, id, 942, w.Tick + StompCue.TicksToBlow(w)) < c.JumpShare;
        }

        /// <summary>Kaiju.Ai: where the foot comes down and how many enemies stand there. Off: under the kaiju itself.</summary>
        public static int StompPlace(World w, double r, bool seen, out double x, out double z)
        {
            Kaiju k = w.Kaiju;
            x = k.X; z = k.Z;
            int best = Kaiju.CountHostilesWithin(w, x, z, r, seen);
            StompDemoConfig c = StompCfg(w);
            if (c == null || !c.AtCrowd) return best;
            for (int id = 0; id < w.ActorCount; id++)
            {
                Actor a = w.Actors[id];
                if (!a.Alive || a.SpawnProtect > 0 || !Kaiju.KaijuHostileTo(w, id)) continue;
                double dx = w.X[id] - k.X, dz = w.Z[id] - k.Z, d = Math.Sqrt(dx * dx + dz * dz);
                if (d < 1e-6 || d > c.Reach + r) continue;
                double s = Math.Min(d, c.Reach) / d, px = k.X + dx * s, pz = k.Z + dz * s;
                if (!SegmentClear.Clear(w.Map, k.X, k.Z, px, pz)) continue;
                int n = Kaiju.CountHostilesWithin(w, px, pz, r, seen);
                if (n > best) { best = n; x = px; z = pz; }
            }
            return best;
        }
    }
}
