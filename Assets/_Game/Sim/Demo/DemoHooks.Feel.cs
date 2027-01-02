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
        /// <summary>How hard the PLAYER's weapon hits, as a multiple of the class's normal damage (1 = the same as a bot). Bots never get it.</summary>
        public double PlayerHitPower = 1.5;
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
        /// <summary>Per class: the row's own damage while a player's blow of that class lands this tick (0 = the row is untouched).</summary>
        public double[] RowDamage;
        /// <summary>Per actor, while SwingsLand is on: the enemy this swing is meant for (-1 = nobody), and how far the feet have carried him in it.</summary>
        public int[] SwingAt;
        public double[] SwingStep;

        public void Init(World w)
        {
            int cap = World.ActorCapacity(w.Config);
            CastKind = new byte[cap];
            LastCast = new byte[cap];
            CastStart = new int[cap];
            CastAt = new int[cap];
            HoldCd = new double[cap];
            HoldAnim = new double[cap];
            SwingAt = new int[cap];
            SwingStep = new double[cap];
            RowDamage = new double[w.Config.Depth.CombatFeel.Classes.Length];
            Reset(w);
        }

        public void Reset(World w)
        {
            for (int i = 0; i < CastKind.Length; i++)
            {
                CastKind[i] = LastCast[i] = FeelCast.None;
                CastStart[i] = CastAt[i] = Never;
                HoldCd[i] = HoldAnim[i] = 0;
                SwingAt[i] = -1;
                SwingStep[i] = 0;
            }
            for (int c = 0; c < RowDamage.Length; c++) RowDamage[c] = 0;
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
                if (a.IsHuman && f.PlayerHitPower != 1) PowerUp(w, s, f, a);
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
            if (CastBroken(w, s, i, a, ClassId.Demolitions))
            {
                // his press was taken and then knocked out of his hand: say so (the press itself was never refused, so nobody else would)
                if (a.Alive && a.Cls == ClassId.Demolitions) PlayerSeat.Refuse(w, i, PlayerReasons.ButtonDigPlace, PlayerReasons.RefusedStaggered);
                return;
            }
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

        /// <summary>Lane 1 (freeze, class switch, bench): a mend or throw being wound up is dropped, with nothing spent.</summary>
        internal static void DropCast(World w, int i)
        {
            FeelDemoState s = w.Demo.Feel;
            if (s.CastKind[i] == FeelCast.None) return;
            if (w.Actors[i].Alive) w.Actors[i].AttackCd = 0;
            s.CastKind[i] = s.LastCast[i] = FeelCast.None;
            s.CastStart[i] = s.CastAt[i] = FeelDemoState.Never;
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

        /// <summary>
        /// The player's blow lands this tick: this match's class row carries the stronger damage until the end of the tick
        /// (FeelEndStep puts it back), so the shared combat code does the hit, the stagger and the kill as always. A bot of the
        /// same class landing on the very same tick shares it; that is rare and harmless.
        /// </summary>
        static void PowerUp(World w, FeelDemoState s, FeelDemoConfig f, Actor a)
        {
            int c = (int)a.Cls;
            if (!a.SwingPending || w.Tick < a.SwingTick + a.SwingWindup || s.RowDamage[c] != 0) return;
            ClassConfig row = w.Config.Depth.CombatFeel.Classes[c];
            s.RowDamage[c] = row.AttackDamage;
            row.AttackDamage *= f.PlayerHitPower;
        }

        static void FeelEndStep(World w)
        {
            double[] was = w.Demo.Feel.RowDamage;
            for (int c = 0; c < was.Length; c++)
            {
                if (was[c] == 0) continue;
                w.Config.Depth.CombatFeel.Classes[c].AttackDamage = was[c];
                was[c] = 0;
            }
        }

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

namespace CriticalMass.Sim.Core
{
    /// <summary>One body pose in degrees, relative to the way the fighter faces. "Side" is + toward the weapon hand, "Up" is + up.</summary>
    public sealed class FeelPose
    {
        /// <summary>0 body turn (+ winds back), 1 body lean (+ forward), 2 body tilt (+ toward the weapon hand), then side and up of:
        /// 3-4 weapon upper arm, 5-6 weapon forearm, 7-8 the weapon itself, 9-10 other upper arm, 11-12 other forearm.</summary>
        public const int Count = 13;
        public readonly double[] V;
        public FeelPose(double[] v) { V = v; }
    }

    /// <summary>How one attack looks: three poses the body is pulled into. The times come from FeelDemoConfig.</summary>
    public sealed class FeelSwingLook
    {
        /// <summary>The animation clip played under the poses. Empty = the class's own attack clip.</summary>
        public string Clip = "";
        /// <summary>How long the weapon stays stuck where it hit before it is pulled away (real seconds).</summary>
        public double StickSeconds;
        /// <summary>The held wind-up, the moment of the hit, and the end of the follow-through.</summary>
        public FeelPose Coil, Hit, Follow;
    }

    /// <summary>
    /// ONE PLACE to tell the game when a new animation clip hits. A new rigged character with its own chop needs one line here:
    /// its file, its clip name and its hit moment. The clip is then stretched so that moment lands exactly on the damage tick.
    /// </summary>
    public sealed class FeelClip
    {
        /// <summary>The clip file's name ("" = any file) and the clip's name in it.</summary>
        public string File = "", Clip = "";
        /// <summary>Seconds into the clip: the raised weapon held still, THE HIT, and settled again (-1 = the clip's end).</summary>
        public double HoldAt, HitAt, DoneAt = -1;
        /// <summary>How strongly the poses in FeelLook.Swings are laid on top: 0 = the clip alone (it was made with its own wind-up), 1 = fully.</summary>
        public double PoseShare = 0;
    }

    /// <summary>
    /// Look and sound numbers for a sandbox match. Nothing here changes who wins, so it is not part of the match rules: the drawing
    /// code reads it and the sim never does.
    /// </summary>
    public static class FeelLook
    {
        /// <summary>The wind-up pose is reached this soon after the press (real seconds); the rest of the wind-up is held.</summary>
        public const double RiseSeconds = 0.12;
        /// <summary>The strike itself, from the held pose to the hit (real seconds). Shorter = snappier. At most StrikeShare of the wind-up.</summary>
        public const double StrikeSeconds = 0.07, StrikeShare = 0.35;
        /// <summary>After the hit the weapon carries on to its follow-through pose in this long (real seconds).</summary>
        public const double FollowSeconds = 0.09;
        /// <summary>The follow-through pose is held for this share of the follow-through, then the body returns to normal.</summary>
        public const double FollowHoldShare = 0.7;
        /// <summary>The body may still be easing back to normal this long after the next swing could start (real seconds).</summary>
        public const double SettleSeconds = 0.12;
        /// <summary>Follow-through of the mend and of the TNT throw (real seconds; looks only, neither locks the fighter).</summary>
        public const double MendFollowSeconds = 0.28, ThrowFollowSeconds = 0.30;
        /// <summary>A swing knocked out of someone's hands fades away in this long (real seconds).</summary>
        public const double BrokenSwingSeconds = 0.10;
        /// <summary>Hit star: size and time on screen, as a share of the normal game's. Smaller = the fighters stay visible.</summary>
        public const double BurstSizeShare = 0.6, BurstLifeShare = 0.75;
        /// <summary>Loudness of the game's own whoosh on the press, as a share of normal: the swish on the strike is the one to hear.</summary>
        public const double PressGainShare = 0.35;
        /// <summary>The fan on the ground that shows where a swing will land: how strong its filling and its outline are, as a share
        /// of the normal game's. A fan that is about to hit the player keeps its full outline.</summary>
        public const double FanFillShare = 0.45, FanEdgeShare = 0.8;
        /// <summary>Loudness of the swish as the weapon comes forward (0 = none), and its pitch for the slowest and the quickest class.</summary>
        public const double SwishGain = 0.8, SwishPitchSlow = 0.85, SwishPitchQuick = 1.25;

        /// <summary>Clips with a hit moment of their own. Every clip not listed is measured when it is first played.
        /// The new Miner's chop was made for his times: pick held over the shoulder at 0.20 s, the hit at 0.35 s, settled at 0.65 s.
        /// The new Warrior's sweep: cleaver held behind him at 0.25 s, across the front at 0.40 s, settled at 0.85 s.
        /// The new Farmer's poke: staff drawn back at 0.17 s, out at full length at 0.29 s, most of the way back to guard at
        /// 0.54 s, where the body eases into its stance. The new Demolitions
        /// Expert's jab: bar cocked past her ear at 0.14 s, home at 0.24 s, back on guard at 0.49 s. The new Builder's
        /// thump: mallet held straight up at 0.27 s, down at 0.46 s; it sticks, he tugs it free and is on guard at 0.85 s.
        /// The new Healer's sweep: lantern behind her on her left at 0.11 s, straight out in front of her at 0.19 s, round past her right side
        /// at 0.24 s, most of the way back to guard at 0.34 s. Her mend: lantern hugged to her chest at 0.187 s, lifted high at 0.317 s (the heal), down again at 0.667 s.</summary>
        public static readonly FeelClip[] Clips =
        {
            new FeelClip { File = "MinerNew.fbx", Clip = "Attack2HChop", HoldAt = 0.20, HitAt = 0.35, DoneAt = 0.65 },
            new FeelClip { File = "WarriorNew.fbx", Clip = "AttackSlice", HoldAt = 0.25, HitAt = 0.40, DoneAt = 0.85 },
            new FeelClip { File = "FarmerNew.fbx", Clip = "Attack2HSlice", HoldAt = 0.17, HitAt = 0.29, DoneAt = 0.54 },
            new FeelClip { File = "DemolitionsNew.fbx", Clip = "Attack", HoldAt = 0.14, HitAt = 0.24, DoneAt = 0.49 },
            new FeelClip { File = "BuilderNew.fbx", Clip = "Attack", HoldAt = 0.27, HitAt = 0.46, DoneAt = 0.85 },
            new FeelClip { File = "HealerNew.fbx", Clip = "Attack", HoldAt = 0.11, HitAt = 0.19, DoneAt = 0.345 },
            new FeelClip { File = "HealerNew.fbx", Clip = "Mend", HoldAt = 0.187, HitAt = 0.317, DoneAt = 0.667 },
        };

        /// <summary>Rows after the six classes.</summary>
        public const int MendRow = 6, ThrowRow = 7;

        static FeelPose P(params double[] v) => new FeelPose(v);

        /// <summary>One row per class in ClassId order, then the mend and the TNT throw.</summary>
        public static readonly FeelSwingLook[] Swings =
        {
            // Warrior: turns his back with the cleaver behind him, sweeps right round.
            new FeelSwingLook
            {
                Clip = "", StickSeconds = 0,
                Coil   = P(75, -4, 6, 140, 5, 165, 10, 195, 25, -20, 0, 20, 10),
                Hit    = P(-5, 12, 0, 15, 0, 0, -3, -5, -5, -80, -20, -60, 0),
                Follow = P(-75, 8, -6, -50, 5, -95, 5, -150, 15, -120, -30, -100, -10),
            },
            // Farmer: staff drawn back like a pool cue, one long poke, back up to guard.
            new FeelSwingLook
            {
                Clip = "", StickSeconds = 0,
                Coil   = P(62, -10, 4, 165, -30, 100, 5, 12, 2, 30, -10, 20, 0),
                Hit    = P(-35, 22, 0, 0, 2, 0, -3, 0, -6, -60, -40, 20, -10),
                Follow = P(18, -2, 0, 70, -45, 20, 20, 25, 60, -20, -40, 20, 10),
            },
            // Miner: pick back over the shoulder, a narrow chop, a yank back.
            new FeelSwingLook
            {
                Clip = "", StickSeconds = 0.03,
                Coil   = P(28, -14, 10, 35, 70, 30, 125, 30, 175, 20, 60, 30, 100),
                Hit    = P(-10, 26, 0, 18, -8, 12, -20, 10, -24, -5, -30, 15, -20),
                Follow = P(5, 6, 0, 45, -25, 25, 25, 22, 58, 0, -30, 20, 20),
            },
            // Demolitions: a cocked elbow, a short jab with the bar.
            new FeelSwingLook
            {
                Clip = "", StickSeconds = 0,
                Coil   = P(38, -3, 10, 85, 25, 75, 105, 100, 125, -10, -20, 10, 20),
                Hit    = P(-15, 14, 0, 10, 0, -5, -8, -15, -12, -80, -40, -60, -10),
                Follow = P(-38, 8, -5, -25, -25, -55, -25, -85, -25, -100, -50, -90, -30),
            },
            // Builder: mallet straight up over his head, a big thump; it sticks, then he tugs it free.
            new FeelSwingLook
            {
                Clip = "Attack2HChop", StickSeconds = 0.12,
                Coil   = P(0, -18, 0, 12, 85, 5, 95, 0, 100, -12, 80, 5, 95),
                Hit    = P(0, 34, 0, 8, -15, 0, -30, 0, -35, -8, -20, 8, -30),
                Follow = P(14, 8, 4, 30, -20, 10, 10, 10, 30, -10, -25, 15, 5),
            },
            // Healer: lantern tucked in across her body, flicked out, then she floats back.
            new FeelSwingLook
            {
                Clip = "", StickSeconds = 0,
                Coil   = P(-42, 12, -4, -10, -60, -70, 10, -60, -60, -60, -50, 40, 10),
                Hit    = P(24, -2, 0, 15, 8, 5, 10, 0, 0, -90, -20, -80, 0),
                Follow = P(36, -14, 6, 75, 30, 75, 50, 80, 50, -90, 0, -90, 20),
            },
            // Healer's mend: lantern hugged to her chest, then lifted high toward her friend.
            new FeelSwingLook
            {
                Clip = "", StickSeconds = 0,
                Coil   = P(0, 16, 0, 10, -60, -35, 20, 0, -70, -10, -60, 35, 20),
                Hit    = P(0, -10, 0, 12, 42, 4, 58, 0, 20, -12, 42, -4, 58),
                Follow = P(0, -4, 0, 40, 20, 30, 35, 20, 10, -40, 20, -30, 35),
            },
            // Demolitions' TNT: arm right back, a big throw, then she ducks.
            new FeelSwingLook
            {
                Clip = "", StickSeconds = 0,
                Coil   = P(55, -14, 8, 150, 25, 140, 70, 150, 60, -10, 15, 0, 20),
                Hit    = P(-25, 22, 0, 5, 20, 0, 5, 0, -10, -100, -30, -90, -10),
                Follow = P(-30, 48, -4, -20, -45, -50, -50, -60, -50, -30, 60, 20, 80),
            },
        };

        public static FeelClip ClipOf(string file, string clip)
        {
            foreach (FeelClip c in Clips)
                if (c.Clip == clip && (c.File.Length == 0 || (file != null && file.EndsWith(c.File, StringComparison.Ordinal)))) return c;
            return null;
        }
    }

    /// <summary>
    /// The three beats of an attack, from its real times: rise and hold, a fast strike that ends exactly on the hit, a
    /// follow-through that finishes. Pure arithmetic (real seconds), so tests can check it without the game running.
    /// </summary>
    public static class FeelBeat
    {
        public static double StrikeOf(double windup) => Math.Min(FeelLook.StrikeSeconds, windup * FeelLook.StrikeShare);

        /// <summary>Time since the hit as the picture shows it. hold = the hit freeze so far: the body stands still through it, then
        /// catches up, so a frozen fighter still finishes the follow-through on time.</summary>
        public static double AfterHit(double sinceHit, double hold, double recovery)
        {
            if (sinceHit <= hold) return 0;
            double room = recovery - hold;
            if (sinceHit >= recovery || room <= 1e-6) return sinceHit;
            return (sinceHit - hold) * recovery / room;
        }

        /// <summary>weight: how much of the pose is on the body; strike: 0 coiled to 1 hit; follow: 0 hit to 1 followed through.</summary>
        public static void At(double age, double windup, double recovery, double stick, out double weight, out double strike, out double follow)
        {
            weight = strike = follow = 0;
            if (age <= 0) return;
            double s = StrikeOf(windup), held = windup - s;
            if (age < held)
            {
                double rise = Math.Min(FeelLook.RiseSeconds, held * 0.75), x = Math.Min(1, age / Math.Max(1e-6, rise));
                // reaches nine tenths fast, then creeps the last tenth: a held pose that never looks frozen
                weight = (1 - (1 - x) * (1 - x)) * (0.9 + 0.1 * Math.Max(0, age - rise) / Math.Max(1e-6, held - rise));
                return;
            }
            weight = 1;
            if (age < windup)
            {
                double x = (age - held) / Math.Max(1e-6, s);
                strike = 0.25 * x + 0.75 * x * x;
                return;
            }
            strike = 1;
            double after = age - windup;
            if (after > stick)
            {
                double x = Math.Min(1, (after - stick) / FeelLook.FollowSeconds);
                follow = 1 - (1 - x) * (1 - x);
            }
            double from = recovery * FeelLook.FollowHoldShare;
            if (after > from)
            {
                double k = Math.Max(0, 1 - (after - from) / (recovery - from + FeelLook.SettleSeconds));
                weight = k * k * (3 - 2 * k);
            }
        }

        /// <summary>The clip time to show: hold = its raised pose, hit = its hit moment, done = its last frame (clip seconds).</summary>
        public static double ClipTime(double age, double windup, double recovery, double hold, double hit, double done)
        {
            if (age <= 0) return 0;
            double s = StrikeOf(windup), held = windup - s;
            if (age < held) return hold * Math.Min(1, age / Math.Max(1e-6, Math.Min(FeelLook.RiseSeconds, held)));
            if (age < windup) return hold + (hit - hold) * (age - held) / Math.Max(1e-6, s);
            double x = Math.Min(1, (age - windup) / (recovery + FeelLook.SettleSeconds));
            return hit + (done - hit) * (1 - (1 - x) * (1 - x));
        }
    }
}
