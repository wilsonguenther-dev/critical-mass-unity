// Demo tools: a stomp of the grown kaiju that somebody has to reckon with. Off by default; while it is off this block is not in the config fingerprint and the
// stomp, its place and the computer fighters' answer to it are as ever. Only Throw keeps something in the World (World.Demo.Fair). What it changes: docs/demo/HOOKS.md ("The stomp").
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
        /// <summary>Whom the stomp catches it throws: ThrowCentre and ThrowEdge instead of PhysicsConfig.SlamKnockCentre / SlamKnockEdge x KaijuKnockScale, and
        /// ThrowStunSeconds instead of SlamStunSeconds. Damage, jumping over it, his weight and a raised shield from the front stay as they are.</summary>
        public bool Throw = false;
        /// <summary>How far, for a fighter of mass 1, outward (u): right under the foot and at the ring's edge, even in between. Divided by his mass as every
        /// push is: a Warrior (1.6) goes 1.5 and 0.75, a Farmer (0.8) 3 and 1.5. With the fall off the island on, about 1.75 and more can carry him over a rim.</summary>
        public double ThrowCentre = 2.4, ThrowEdge = 1.2;
        /// <summary>How long he can do nothing (real s, at most 1): 0.14 to go over, 0.3 on the ground, 0.36 to get up (KnockPose), and the push has run out by then.
        /// Below 0.55 the picture only staggers. As long as the get-up after a knock-out (RespawnConfig.StandUpSeconds).</summary>
        public double ThrowStunSeconds = 0.8;
        /// <summary>Whom a stomp threw no claw of the kaiju hits before he could do something for this long after that stun (real s): it begins none at him that would
        /// land sooner, and one meant for somebody else goes past him. The next stomp still hits him. FairClaw has the same number for every blow of it.</summary>
        public double ThrowFreeSeconds = 0.6;

        public bool AnyOn => LateEyes || AtCrowd || Throw;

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

        /// <summary>This match's stomp throws whom it catches.</summary>
        public static bool StompThrows(World w) => w != null && w.Demo != null && Cfg(w).Stomp.Throw;

        /// <summary>Kaiju.Ai: how far the stomp pushes a fighter who stands d from its middle (u, before his own weight and shield).</summary>
        public static double StompPush(World w, double d, double r)
        {
            PhysicsConfig p = w.Config.Physics;
            if (!StompThrows(w)) return (p.SlamKnockCentre + (p.SlamKnockEdge - p.SlamKnockCentre) * (d / r)) * Damage.KaijuThrow(w);
            StompDemoConfig c = Cfg(w).Stomp;
            return c.ThrowCentre + (c.ThrowEdge - c.ThrowCentre) * (d / r);
        }

        /// <summary>Kaiju.Ai: how long whoever it catches is stunned (ticks).</summary>
        public static int StompStun(World w) => StompThrows(w) ? Durations.RealSeconds(w.Config, Cfg(w).Stomp.ThrowStunSeconds, w.Dur.Pace) : w.Dur.SlamStun;

        /// <summary>Knock.Push, before a stun is cut to what one unbroken run may last (CombatFeelConfig.StaggerChainCapSeconds, 0.5 s): a run with a throw in it may
        /// last as long as the throw's own stun, what came before it counted. Without this the throw would end after half a second.</summary>
        internal static void StompRoom(World w, int id, DamageCause cause)
        {
            if (cause != DamageCause.KaijuSlam || !StompThrows(w)) return;
            int more = StompStun(w) - CombatFeel.Ticks(w, CombatFeel.Cfg(w).StaggerChainCapSeconds);
            if (more > 0) w.Depth.Feel.LockRun[id] -= more;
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
