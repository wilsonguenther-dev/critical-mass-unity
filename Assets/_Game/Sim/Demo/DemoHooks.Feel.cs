// Demo tools, lane 5 (attack timing that belongs to the demo only). Lane 5 owns this whole file and edits no other file in Sim.
// What each method is for and when it runs: docs/demo/HOOKS.md.
//
// TO CHANGE HOW AN ATTACK FEELS, change numbers in TWO tables, both in this file and nowhere else:
//   FeelDemoConfig  (just below)     how long things take and how slow the player walks. These are game rules.
//   FeelLook        (end of file)    how it looks and sounds: poses, freeze, effect size. These never change who wins.
using System;
using CriticalMass.Sim.Config;

namespace CriticalMass.Sim.Config
{
    /// <summary>One class's attack timing in a sandbox match. Seconds are real seconds on the clock.</summary>
    public sealed class FeelSwing
    {
        /// <summary>Wind-up: from the press to the hit (real seconds). Longer = easier to see coming.</summary>
        public double WindupSeconds;
        /// <summary>Follow-through: from the hit until this fighter can swing again (real seconds). Longer = a bigger opening to hit back.</summary>
        public double RecoverySeconds;
        /// <summary>How fast the PLAYER walks during the wind-up, as a share of normal (1 = no slowing, 0 = rooted). Bots are never slowed.</summary>
        public double PlayerWindupWalk = 1;
        /// <summary>The same share during the follow-through.</summary>
        public double PlayerRecoveryWalk = 1;

        public FeelSwing Clone() => (FeelSwing)MemberwiseClone();
    }

    /// <summary>Lane 5's knobs (DemoConfig.Feel). An array needs its own line in Clone.</summary>
    public sealed class FeelDemoConfig
    {
        /// <summary>One row per class, in ClassId order: Warrior, Farmer, Miner, Demolitions, Builder, Healer. FeelRules copies the
        /// two times onto this match's own class rows; the shared class rows never change.</summary>
        public FeelSwing[] Swings =
        {
            // Warrior: turns his back, then sweeps right round. The longest follow-through: that is the moment to hit him.
            new FeelSwing { WindupSeconds = 0.40, RecoverySeconds = 0.40, PlayerWindupWalk = 0.45, PlayerRecoveryWalk = 0.60 },
            // Farmer: staff drawn back like a pool cue, one long poke, straight back to guard.
            new FeelSwing { WindupSeconds = 0.29, RecoverySeconds = 0.20, PlayerWindupWalk = 0.60, PlayerRecoveryWalk = 0.80 },
            // Miner: pick over the shoulder, one narrow chop, a yank back. The new Miner's own chop is made for exactly these times.
            new FeelSwing { WindupSeconds = 0.35, RecoverySeconds = 0.25, PlayerWindupWalk = 0.55, PlayerRecoveryWalk = 0.75 },
            // Demolitions: a short, light jab with the pry bar. Her TNT has its own time below.
            new FeelSwing { WindupSeconds = 0.24, RecoverySeconds = 0.20, PlayerWindupWalk = 0.70, PlayerRecoveryWalk = 0.85 },
            // Builder: mallet straight up, the slowest and biggest thump. It sticks, he tugs it free.
            new FeelSwing { WindupSeconds = 0.46, RecoverySeconds = 0.36, PlayerWindupWalk = 0.45, PlayerRecoveryWalk = 0.55 },
            // Healer: a quick flick of the lantern, the lightest hit, then she floats back.
            new FeelSwing { WindupSeconds = 0.19, RecoverySeconds = 0.20, PlayerWindupWalk = 0.75, PlayerRecoveryWalk = 0.90 },
        };

        /// <summary>Healer's mend: from the press to the moment the friend is healed (real seconds). 0 = heals at once, as the normal game does.</summary>
        public double MendWindupSeconds = 0.18;
        /// <summary>Demolitions' TNT: from the player's press to the moment it leaves her hand (real seconds). 0 = at once. Bots throw at once.</summary>
        public double ThrowWindupSeconds = 0.30;
        /// <summary>How fast the player walks while drawing the arm back for a TNT throw, as a share of normal.</summary>
        public double PlayerThrowWalk = 0.55;
        /// <summary>The steering help that bends a player's walk toward things nearby. Off in a sandbox match: your keys do exactly what you press.</summary>
        public bool MovementAssist = false;

        public FeelDemoConfig Clone()
        {
            var c = (FeelDemoConfig)MemberwiseClone();
            c.Swings = new FeelSwing[Swings.Length];
            for (int i = 0; i < Swings.Length; i++) c.Swings[i] = Swings[i].Clone();
            return c;
        }
    }
}

namespace CriticalMass.Sim.Core
{
    /// <summary>What a fighter is winding up that is not a weapon swing.</summary>
    public static class FeelCast
    {
        public const byte None = 0, Mend = 1, Throw = 2;
    }

    /// <summary>Lane 5's sim state (World.Demo.Feel): public fields only, arrays sized in Init. After adding a field, regenerate
    /// Net/StateHash.Generated.cs (docs/demo/HOOKS.md).</summary>
    public sealed class FeelDemoState
    {
        public const int Never = -1000000;
        /// <summary>Per actor: the mend or TNT throw being wound up now (FeelCast), None when there is none.</summary>
        public byte[] CastKind;
        /// <summary>Per actor: the tick of the press, and the tick it lets go (kept after the release so the view can draw the follow-through).</summary>
        public int[] CastStart, CastAt;
        /// <summary>Per actor: what the last cast was (FeelCast), kept after the release for the view.</summary>
        public byte[] LastCast;
        /// <summary>Per actor: the mend's cooldown and animation clock are put back after the release (the wind-up already started them).</summary>
        public double[] HoldCd, HoldAnim;

        public void Init(World w)
        {
            int cap = World.ActorCapacity(w.Config);
            CastKind = new byte[cap];
            LastCast = new byte[cap];
            CastStart = new int[cap];
            CastAt = new int[cap];
            HoldCd = new double[cap];
            HoldAnim = new double[cap];
            Reset(w);
        }

        public void Reset(World w)
        {
            for (int i = 0; i < CastKind.Length; i++)
            {
                CastKind[i] = LastCast[i] = FeelCast.None;
                CastStart[i] = CastAt[i] = Never;
                HoldCd[i] = HoldAnim[i] = 0;
            }
        }
    }

    public static partial class DemoHooks
    {
        /// <summary>The spread wind-ups and follow-throughs, on this sandbox match's own class rows.</summary>
        static void FeelRules(GameConfig cfg)
        {
            FeelSwing[] s = cfg.Depth.Demo.Feel.Swings;
            ClassConfig[] rows = cfg.Depth.CombatFeel.Classes;
            for (int c = 0; c < s.Length && c < rows.Length; c++)
            {
                rows[c].AttackWindupSeconds = s[c].WindupSeconds;
                rows[c].RecoverySeconds = s[c].RecoverySeconds;
            }
        }

        static void FeelApply(World w, DemoCommand c) { }

        /// <summary>Gives the mend and the player's TNT throw a wind-up. Both are instant in the shared rules, so the press is held
        /// here and handed on when the arm comes forward: the shared code then does exactly what it always did.</summary>
        static void FeelStep(World w, double dt)
        {
            FeelDemoState s = w.Demo.Feel;
            FeelDemoConfig f = w.Config.Depth.Demo.Feel;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (s.CastKind[i] == FeelCast.Mend) StepMend(w, s, i, a);
                else if (s.CastKind[i] == FeelCast.Throw) StepThrow(w, s, i, a);
                else if (a.Cls == ClassId.Healer) { if (f.MendWindupSeconds > 0) TryStartMend(w, s, f, i, a, dt); }
                else if (a.Cls == ClassId.Demolitions && f.ThrowWindupSeconds > 0) TryStartThrow(w, s, f, i, a);
            }
        }

        /// <summary>Free to begin (same checks as Combat's, one tick early: movement counts the stun down before combat looks).</summary>
        static bool FeelFree(World w, int i, Actor a) =>
            a.Alive && !(a.StandUp > 0) && a.HitStunTicks <= 1 && !Dodge.Active(w, i) && !MovesHooks.AttackLocked(w, i);

        static void TryStartMend(World w, FeelDemoState s, FeelDemoConfig f, int i, Actor a, double dt)
        {
            if (Combat.TickDown(a.AttackCd, dt) > 0 || !FeelFree(w, i, a)) return;
            if (a.SwingPending && w.Tick < a.SwingTick + a.SwingWindup) return;
            if (!CombatFeel.WantsAttack(w, i, w.Inputs[i].Attack) || Healer.AimsAtEnemy(w, i)) return;
            if (MendTargetNow(w, i) < 0) return;   // nobody hurt in reach: combat swings the lantern
            CombatFeel.TookPress(w, i);
            StartCast(w, s, i, a, FeelCast.Mend, f.MendWindupSeconds);
            a.AttackCd = w.Config.Class(ClassId.Healer).AttackCooldown;
        }

        static int MendTargetNow(World w, int i)
        {
            bool aim = w.HasAim[i] == 1;
            return Healer.MendTarget(w, i, aim ? w.Inputs[i].AimX : double.NaN, aim ? w.Inputs[i].AimZ : double.NaN);
        }

        static void StepMend(World w, FeelDemoState s, int i, Actor a)
        {
            if (CastBroken(w, s, i, a, ClassId.Healer)) return;
            if (w.Tick < s.CastAt[i]) return;
            s.CastKind[i] = FeelCast.None;
            // The cooldown already runs from the press, and the animation is in the middle of this mend: keep both.
            s.HoldCd[i] = a.AttackCd;
            s.HoldAnim[i] = a.AnimAction;
            if (Healer.TryMend(w, i))
            {
                a.AttackCd = s.HoldCd[i];
                a.AnimAction = s.HoldAnim[i];
            }
            else a.AttackCd = 0;   // the friend got healed or walked off: nothing was spent
        }

        static void TryStartThrow(World w, FeelDemoState s, FeelDemoConfig f, int i, Actor a)
        {
            if (!a.IsHuman || !w.Inputs[i].Terraform || w.Demolitions.PrevPressed[i] != 0) return;
            if (w.Tick < w.Demolitions.TntReadyTick[i] || a.SwingPending || !FeelFree(w, i, a)) return;
            StartCast(w, s, i, a, FeelCast.Throw, f.ThrowWindupSeconds);
            double hold = (s.CastAt[i] - w.Tick) / w.Config.SimHz;
            if (a.AttackCd < hold) a.AttackCd = hold;   // no pry bar with that arm meanwhile
            w.Inputs[i].Terraform = false;
        }

        static void StepThrow(World w, FeelDemoState s, int i, Actor a)
        {
            if (CastBroken(w, s, i, a, ClassId.Demolitions)) return;
            bool now = w.Tick >= s.CastAt[i];
            w.Inputs[i].Terraform = now;   // the held-back press reaches the shared throw on this tick, along the aim of this tick
            if (now) s.CastKind[i] = FeelCast.None;
        }

        static void StartCast(World w, FeelDemoState s, int i, Actor a, byte kind, double seconds)
        {
            s.CastKind[i] = s.LastCast[i] = kind;
            s.CastStart[i] = w.Tick;
            s.CastAt[i] = w.Tick + Math.Max(1, CombatFeel.Ticks(w, seconds));
            a.AnimAction = 0;
        }

        /// <summary>A hit that staggers, a fall or a class change ends the wind-up with nothing spent.</summary>
        static bool CastBroken(World w, FeelDemoState s, int i, Actor a, ClassId cls)
        {
            if (a.Cls == cls && FeelFree(w, i, a)) return false;
            if (a.Alive && a.Cls == cls) a.AttackCd = 0;
            s.CastKind[i] = s.LastCast[i] = FeelCast.None;
            s.CastStart[i] = s.CastAt[i] = FeelDemoState.Never;
            return true;
        }

        static void FeelEndStep(World w) { }

        /// <summary>The player's walk during a wind-up and follow-through. Exactly 1 for every bot: slowed bots pile up on the hill.</summary>
        static double FeelSpeedScale(World w, int id)
        {
            Actor a = w.Actors[id];
            if (!a.IsHuman || a.HitStunTicks > 0 || Dodge.Active(w, id)) return 1.0;
            FeelDemoConfig f = w.Config.Depth.Demo.Feel;
            if (w.Demo.Feel.CastKind[id] == FeelCast.Throw) return f.PlayerThrowWalk;
            int since = w.Tick - a.SwingTick;
            if (a.SwingWindup <= 0 || since <= 0) return 1.0;
            FeelSwing r = f.Swings[(int)a.Cls];
            if (since <= a.SwingWindup) return a.SwingPending ? r.PlayerWindupWalk : 1.0;
            return since <= a.SwingWindup + a.SwingRecovery ? r.PlayerRecoveryWalk : 1.0;
        }
    }
}
