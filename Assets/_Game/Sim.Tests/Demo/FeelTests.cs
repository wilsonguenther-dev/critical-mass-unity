using System;
using System.Collections.Generic;
using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>
    /// Attack feel in a sandbox match, the parts a test can check: the six wind-ups are clearly different, damage lands on the
    /// hit tick and no other, the follow-through finishes before the next swing, only the player is slowed, a mend and a TNT
    /// throw have a wind-up too, and the one-on-one order the owners asked for still holds. Whether it FEELS right needs a person.
    /// </summary>
    public sealed class FeelTests
    {
        static readonly ClassId[] Six = { ClassId.Warrior, ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer };

        static FeelDemoConfig Feel(World w) => w.Config.Depth.Demo.Feel;

        /// <summary>The player and one enemy face to face on clear ground, everyone else parked far away and out of the fight.</summary>
        static World FaceToFace(ClassId me, ClassId foe, double gap, out int enemy, Action<GameConfig> tweak = null)
        {
            World w = DemoKit.Sandbox(77, me, tweak);
            enemy = -1;
            for (int i = 1; i < w.ActorCount; i++)
                if (w.Actors[i].Team != w.Actors[0].Team && w.Actors[i].Cls == foe) { enemy = i; break; }
            if (enemy < 0)
            {
                for (int i = 1; i < w.ActorCount && enemy < 0; i++) if (w.Actors[i].Team != w.Actors[0].Team) enemy = i;
                w.Actors[enemy].Cls = foe;
                w.Actors[enemy].MaxHp = w.Actors[enemy].Hp = w.Config.Class(foe).MaxHp;
            }
            for (int i = 1; i < w.ActorCount; i++) if (i != enemy) Kill(w, i);
            FindFloor(w, out double x, out double z);
            Place(w, 0, x, z, 0);
            Place(w, enemy, x + gap, z, Math.PI);
            return w;
        }

        static void Kill(World w, int i)
        {
            w.Actors[i].Alive = false;
            w.Actors[i].Hp = 0;
            w.Actors[i].RespawnIn = 1e9;
        }

        static void Place(World w, int i, double x, double z, double facing)
        {
            w.X[i] = w.PrevX[i] = x;
            w.Z[i] = w.PrevZ[i] = z;
            w.Vx[i] = w.Vz[i] = 0;
            w.Actors[i].Facing = facing;
            w.Actors[i].SpawnProtect = 0;
            w.Actors[i].StandUp = 0;
        }

        /// <summary>A flat patch 9 cells across, away from the middle.</summary>
        static void FindFloor(World w, out double x, out double z)
        {
            var m = w.Map;
            for (int cz = 8; cz < m.Height - 8; cz++)
                for (int cx = 8; cx < m.Width - 8; cx++)
                {
                    double dx = cx - m.Shrine.X, dz = cz - m.Shrine.Z;
                    if (dx * dx + dz * dz < 14 * 14) continue;
                    bool ok = true;
                    for (int oz = -4; oz <= 4 && ok; oz++)
                        for (int ox = -4; ox <= 4 && ok; ox++)
                        {
                            int c = (cz + oz) * m.Width + cx + ox;
                            ok = m.Cells[c] == Cell.Floor && !TerrainHeight.Raised(m, c);
                        }
                    if (!ok) continue;
                    x = cx + 0.5;
                    z = cz + 0.5;
                    return;
                }
            throw new InvalidOperationException("no flat patch");
        }

        static readonly InputFrame Idle = DemoKit.Still();

        static void Step(World w, InputFrame me, int enemy)
        {
            SimInput.ApplyInput(w, 0, me);
            for (int i = 1; i < w.ActorCount; i++) SimInput.ApplyInput(w, i, Idle);
            SimStep.Step(w);
        }

        static InputFrame Press(World w, int at, double moveX = 0, bool attack = true)
        {
            InputFrame f = DemoKit.Still();
            f.Attack = attack;
            f.MoveX = moveX;
            if (at >= 0) { f.AimX = w.X[at]; f.AimZ = w.Z[at]; }
            return f;
        }

        [Test]
        public void TheSixWindupsAreSpreadOutInTheOrderTheOwnersAskedFor()
        {
            World w = DemoKit.Sandbox();
            var order = new[] { ClassId.Builder, ClassId.Warrior, ClassId.Miner, ClassId.Farmer, ClassId.Demolitions, ClassId.Healer };
            for (int k = 1; k < order.Length; k++)
            {
                double slow = w.Config.Class(order[k - 1]).AttackWindupSeconds, quick = w.Config.Class(order[k]).AttackWindupSeconds;
                Assert.GreaterOrEqual(slow - quick, 0.045, order[k - 1] + " is clearly slower than " + order[k]);
            }
            foreach (ClassId c in Six)
            {
                Assert.AreEqual(Durations.RealSeconds(w.Config, Feel(w).Swings[(int)c].WindupSeconds, w.Dur.Pace), w.Dur.AttackWindup[(int)c], c + " the sim uses the table");
                Assert.AreEqual(Durations.RealSeconds(w.Config, Feel(w).Swings[(int)c].RecoverySeconds, w.Dur.Pace), w.Dur.Recovery[(int)c], c + " the sim uses the table");
            }
            foreach (ClassId c in Six)
                if (c != ClassId.Warrior)
                    Assert.Greater(Feel(w).Swings[0].RecoverySeconds, Feel(w).Swings[(int)c].RecoverySeconds, "the Warrior's follow-through is the longest");
        }

        [Test]
        public void ANormalMatchKeepsItsOwnTimes()
        {
            GameConfig plain = GameConfig.CreateDefault();
            World sandbox = DemoKit.Sandbox(), normal = DemoKit.Normal();
            foreach (ClassId c in Six)
            {
                Assert.AreEqual(plain.Class(c).AttackWindupSeconds, normal.Config.Class(c).AttackWindupSeconds, c + " wind-up");
                Assert.AreEqual(plain.Class(c).RecoverySeconds, normal.Config.Class(c).RecoverySeconds, c + " follow-through");
            }
            Assert.AreNotSame(sandbox.Config.Depth.CombatFeel.Classes, normal.Config.Depth.CombatFeel.Classes);
        }

        [Test]
        public void ACopiedTableIsItsOwnTable()
        {
            var a = new FeelDemoConfig();
            FeelDemoConfig b = a.Clone();
            b.Swings[0].WindupSeconds = 9;
            Assert.AreNotEqual(9, a.Swings[0].WindupSeconds);
        }

        [TestCase(ClassId.Warrior)]
        [TestCase(ClassId.Farmer)]
        [TestCase(ClassId.Miner)]
        [TestCase(ClassId.Demolitions)]
        [TestCase(ClassId.Builder)]
        [TestCase(ClassId.Healer)]
        public void DamageLandsOnTheHitTickAndOnNoOther(ClassId cls)
        {
            World w = FaceToFace(cls, ClassId.Miner, 1.2, out int e);
            w.Actors[e].MaxHp = w.Actors[e].Hp = 5000;
            Actor me = w.Actors[0];
            int hits = 0, head = w.EventHead;
            double hp = w.Actors[e].Hp;
            for (int t = 0; t < 400; t++)
            {
                Place(w, e, w.X[0] + 1.2, w.Z[0], Math.PI);
                Step(w, Press(w, e), e);
                bool hitTick = w.Tick == me.SwingTick + me.SwingWindup;
                for (; head < w.EventHead; head++)
                {
                    SimEvent ev = w.Events[head % World.EventCapacity];
                    if (ev.Type != SimEventType.Hit || ev.B != 0) continue;
                    Assert.IsTrue(hitTick, cls + " hit on tick " + w.Tick + ", the swing's hit tick is " + (me.SwingTick + me.SwingWindup));
                    hits++;
                }
                if (w.Actors[e].Hp < hp) Assert.IsTrue(hitTick, cls + " health dropped outside the hit tick");
                hp = w.Actors[e].Hp;
            }
            Assert.GreaterOrEqual(hits, 5, cls + " landed its swings");
        }

        [TestCase(ClassId.Warrior)]
        [TestCase(ClassId.Farmer)]
        [TestCase(ClassId.Miner)]
        [TestCase(ClassId.Demolitions)]
        [TestCase(ClassId.Builder)]
        [TestCase(ClassId.Healer)]
        public void HoldingAttackStillFinishesEveryFollowThrough(ClassId cls)
        {
            World w = FaceToFace(cls, ClassId.Miner, 6, out int e);
            Actor me = w.Actors[0];
            int last = -1, lastEnd = -1, swings = 0;
            for (int t = 0; t < 400; t++)
            {
                Step(w, Press(w, -1), e);
                if (me.SwingTick != last && me.SwingPending)
                {
                    if (lastEnd >= 0) Assert.GreaterOrEqual(me.SwingTick, lastEnd, cls + " began a swing before the last one finished");
                    last = me.SwingTick;
                    swings++;
                }
                if (me.SwingTick == last && !me.SwingPending) lastEnd = me.SwingTick + me.SwingWindup + me.SwingRecovery;
            }
            Assert.Greater(swings, 3, cls + " kept swinging");
        }

        [TestCase(ClassId.Warrior)]
        [TestCase(ClassId.Farmer)]
        [TestCase(ClassId.Miner)]
        [TestCase(ClassId.Demolitions)]
        [TestCase(ClassId.Builder)]
        [TestCase(ClassId.Healer)]
        public void ThePlayerWalksSlowerWhileWindingUpAndABotDoesNot(ClassId cls)
        {
            double free = Travel(cls, true, false), windup = Travel(cls, true, true);
            double want = new FeelDemoConfig().Swings[(int)cls].PlayerWindupWalk;
            Assert.Less(windup, free * (want + 0.25), cls + " the player is held back");
            Assert.Greater(windup, free * 0.25, cls + " but never rooted");
            Assert.AreEqual(Travel(cls, false, false), Travel(cls, false, true), 1e-9, cls + " a bot in the same swing walks at full speed");
        }

        /// <summary>Ground covered between the press and the hit, walking at full speed from the start.</summary>
        static double Travel(ClassId cls, bool human, bool swing)
        {
            World w = FaceToFace(cls, ClassId.Miner, -4, out int e);
            w.Actors[0].IsHuman = human;
            for (int t = 0; t < 12; t++) Step(w, Press(w, -1, 1, false), e);
            double x0 = w.X[0];
            int n = w.Dur.AttackWindup[(int)cls];
            for (int t = 0; t < n; t++) Step(w, Press(w, -1, 1, swing), e);
            return w.X[0] - x0;
        }

        [Test]
        public void TheHealerSwingsHerLanternWhenNobodyNeedsMending()
        {
            World w = FaceToFace(ClassId.Healer, ClassId.Miner, 1.2, out int e);
            double hp = w.Actors[e].Hp;
            Step(w, Press(w, -1), e);
            Assert.IsTrue(w.Actors[0].SwingPending, "one press, one swing");
            for (int t = 0; t < 40; t++) Step(w, Press(w, -1, 0, false), e);
            Assert.Less(w.Actors[e].Hp, hp, "and it hurts");
        }

        static World HurtFriend(ClassId me, out int friend, out int e)
        {
            World w = FaceToFace(me, ClassId.Miner, 6, out e);
            friend = -1;
            for (int i = 1; i < w.ActorCount && friend < 0; i++) if (w.Actors[i].Team == w.Actors[0].Team) friend = i;
            Actor f = w.Actors[friend];
            f.Alive = true;
            f.RespawnIn = 0;
            f.Hp = 20;
            Place(w, friend, w.X[0] + 1.5, w.Z[0], 0);
            return w;
        }

        [Test]
        public void AMendHasAWindupAndHealsWhenTheLanternComesForward()
        {
            World w = HurtFriend(ClassId.Healer, out int friend, out int e);
            int n = CombatFeel.Ticks(w, Feel(w).MendWindupSeconds);
            Step(w, Press(w, -1), e);
            Assert.AreEqual(FeelCast.Mend, w.Demo.Feel.CastKind[0]);
            Assert.AreEqual(0, w.Actors[0].AnimAction, 0.05, "the view starts her animation on the press");
            for (int t = 1; t < n; t++)
            {
                Step(w, Press(w, -1, 0, false), e);
                Assert.AreEqual(20, w.Actors[friend].Hp, 1e-9, "not healed yet, tick " + t);
            }
            double anim = w.Actors[0].AnimAction;
            Step(w, Press(w, -1, 0, false), e);
            Assert.Greater(w.Actors[friend].Hp, 20, "healed on the release tick");
            Assert.AreEqual(1, w.Healer.Stats.Mends);
            Assert.Greater(w.Actors[0].AnimAction, anim, "one animation, not two");
            Assert.IsFalse(w.Actors[0].SwingPending);
        }

        [Test]
        public void AMendIsNoSlowerToRepeatThanBefore()
        {
            int with = MendsIn(600, null), without = MendsIn(600, c => c.Depth.Demo.Feel.MendWindupSeconds = 0);
            Assert.GreaterOrEqual(with, without - 1, "the wind-up sits inside the cooldown");
            Assert.Greater(without, 5);
        }

        static int MendsIn(int ticks, Action<GameConfig> tweak)
        {
            World w = HurtFriend(ClassId.Healer, out int friend, out int e);
            tweak?.Invoke(w.Config);
            for (int t = 0; t < ticks; t++) { w.Actors[friend].Hp = 20; Step(w, Press(w, -1), e); }
            return w.Healer.Stats.Mends;
        }

        [Test]
        public void AStaggerBreaksAMendAndNothingIsSpent()
        {
            World w = HurtFriend(ClassId.Healer, out int friend, out int e);
            Step(w, Press(w, -1), e);
            w.Actors[0].HitStunTicks = 8;
            for (int t = 0; t < 4; t++) Step(w, Press(w, -1, 0, false), e);
            Assert.AreEqual(FeelCast.None, w.Demo.Feel.CastKind[0]);
            Assert.AreEqual(20, w.Actors[friend].Hp, 1e-9);
            Assert.AreEqual(0, w.Actors[0].AttackCd, 1e-9);
        }

        [Test]
        public void TheDemolitionistsAttackIsAlwaysThePryBarAndHerDigKeyThrowsAfterAWindup()
        {
            World w = FaceToFace(ClassId.Demolitions, ClassId.Miner, 4, out int e);
            Assert.LessOrEqual(w.Demolitions.TntReadyTick[0], w.Tick + 1, "her TNT is ready");
            Step(w, Press(w, e), e);
            Assert.IsTrue(w.Actors[0].SwingPending, "attack is the pry bar even with TNT ready and a target far off");
            Assert.AreEqual(0, Thrown(w));
            for (int t = 0; t < 60; t++) Step(w, Press(w, e, 0, false), e);

            InputFrame dig = Press(w, e, 0, false);
            dig.Terraform = true;
            int n = CombatFeel.Ticks(w, Feel(w).ThrowWindupSeconds);
            Step(w, dig, e);
            for (int t = 1; t < n; t++)
            {
                Step(w, Press(w, e, 0, false), e);   // a quick tap: the key is already up
                Assert.AreEqual(0, Thrown(w), "still in her hand, tick " + t);
            }
            Step(w, Press(w, e, 0, false), e);
            Assert.AreEqual(1, Thrown(w), "it leaves her hand on the release tick");
            for (int t = 0; t < 60; t++) Step(w, Press(w, e, 0, false), e);
            Assert.AreEqual(1, Thrown(w), "one press, one throw");
        }

        [Test]
        public void AThrowKnockedOutOfHerHandSaysSo()
        {
            // Played 2026-12-31: F for the TNT did nothing while she was being hit, and nothing on the screen said why.
            World w = FaceToFace(ClassId.Demolitions, ClassId.Miner, 4, out int e);
            InputFrame dig = Press(w, e, 0, false);
            dig.Terraform = true;
            Step(w, dig, e);
            w.Actors[0].HitStunTicks = 12;
            bool said = false;
            for (int t = 0; t < 4; t++)
            {
                long from = w.EventHead;
                Step(w, Press(w, e, 0, false), e);
                for (long k = from; k < w.EventHead; k++)
                {
                    SimEvent v = w.Events[k % World.EventCapacity];
                    said |= v.Type == SimEventType.ActionRefused && v.A == 0 && v.B == PlayerReasons.ButtonDigPlace && (int)v.Value == PlayerReasons.RefusedStaggered;
                }
            }
            Assert.AreEqual(0, Thrown(w), "the blow took it");
            Assert.IsTrue(said, "and the screen can say so");
        }

        static int Thrown(World w) => w.Demolitions.TntReadyTick[0] > w.Tick + 5 ? 1 : 0;

        // ---- the three beats as they are drawn (pure arithmetic, FeelBeat)

        [Test]
        public void EveryAttackIsHeldThenStrikesFastAndEndsExactlyOnTheHit()
        {
            FeelDemoConfig f = new FeelDemoConfig();
            for (int c = 0; c < 6; c++)
            {
                double w = f.Swings[c].WindupSeconds, r = f.Swings[c].RecoverySeconds, stick = FeelLook.Swings[c].StickSeconds, s = FeelBeat.StrikeOf(w);
                double held = 0;
                for (double t = 0; t < w - s; t += 0.001)
                {
                    FeelBeat.At(t, w, r, stick, out double k, out double strike, out _);
                    Assert.AreEqual(0, strike, "no strike before the strike");
                    if (k >= 0.89) held += 0.001;
                }
                Assert.GreaterOrEqual(held, c == (int)ClassId.Healer ? 0.03 : 0.045, Six[c] + " the raised pose is held (s)");
                FeelBeat.At(w - 1e-6, w, r, stick, out _, out double before, out _);
                FeelBeat.At(w, w, r, stick, out double kHit, out double at, out double follow);
                Assert.AreEqual(1, before, 1e-3);
                Assert.AreEqual(1, at);
                Assert.AreEqual(1, kHit);
                Assert.AreEqual(0, follow, "the follow-through starts after the hit");
                FeelBeat.At(w - s * 0.5, w, r, stick, out _, out double half, out _);
                Assert.Less(half, 0.5, "the weapon is fastest at the hit");
            }
        }

        [Test]
        public void EveryFollowThroughIsReachedBeforeTheNextSwingEvenAfterTheHitFreeze()
        {
            FeelDemoConfig f = new FeelDemoConfig();
            for (int c = 0; c < 6; c++)
            {
                double w = f.Swings[c].WindupSeconds, r = f.Swings[c].RecoverySeconds, best = 0;
                const double freeze = 0.06;
                for (double t = 0; t <= r; t += 0.001)
                {
                    double after = FeelBeat.AfterHit(t, Math.Min(t, freeze), r);
                    FeelBeat.At(w + after, w, r, FeelLook.Swings[c].StickSeconds, out double k, out _, out double follow);
                    if (t <= freeze) Assert.AreEqual(0, after, "frozen on the hit");
                    best = Math.Max(best, Math.Min(k, follow));
                }
                Assert.GreaterOrEqual(best, 0.95, Six[c] + " shows its whole follow-through pose");
                Assert.AreEqual(r, FeelBeat.AfterHit(r, freeze, r), 1e-9, "and is back on time");
                FeelBeat.At(w + r + FeelLook.SettleSeconds + 1e-6, w, r, 0, out double end, out _, out _);
                Assert.AreEqual(0, end, 1e-6, "then the pose lets go");
            }
        }

        [Test]
        public void AClipsHitMomentLandsOnTheHitWhateverTheTimes()
        {
            // the new Miner's chop: raised by 0.20 s, hits at 0.35 s, settled at 0.65 s
            foreach (double w in new[] { 0.2, 0.35, 0.46 })
            {
                Assert.AreEqual(0.35, FeelBeat.ClipTime(w, w, 0.25, 0.20, 0.35, 0.65), 1e-9);
                Assert.AreEqual(0.65, FeelBeat.ClipTime(w + 0.25 + FeelLook.SettleSeconds, w, 0.25, 0.20, 0.35, 0.65), 1e-9);
                double last = -1;
                for (double t = 0; t < 1; t += 0.005)
                {
                    double now = FeelBeat.ClipTime(t, w, 0.25, 0.20, 0.35, 0.65);
                    Assert.GreaterOrEqual(now, last - 1e-12, "the clip never runs backwards");
                    last = now;
                }
            }
        }

        [Test]
        public void EveryAttackHasThreeWholePoses()
        {
            Assert.AreEqual(8, FeelLook.Swings.Length, "six classes, the mend, the TNT throw");
            foreach (FeelSwingLook s in FeelLook.Swings)
                foreach (FeelPose p in new[] { s.Coil, s.Hit, s.Follow }) Assert.AreEqual(FeelPose.Count, p.V.Length);
        }

        // ---- does the player matter?

        struct Impact { public double Kills, Damage, Lead; }

        /// <summary>5v5 sandbox fights with the player's seat played well (Hard) or like the others (Normal): the player's share of
        /// the team's kills and damage, and the team's lead in kills. The teams start face to face, so nearly every tick is fighting.</summary>
        static Impact Play5v5(bool strong, int seeds, int ticks, Action<GameConfig> tweak)
        {
            double k0 = 0, kt = 0, d0 = 0, dt = 0, lead = 0;
            for (int seed = 0; seed < seeds; seed++)
            {
                World w = DemoKit.Sandbox(9000 + seed, Six[seed % 6], tweak);
                LineUp(w, 4);
                var f = new InputFrame();
                int head = w.EventHead;
                for (int t = 0; t < ticks && w.Match.Phase != MatchPhase.Ended; t++)
                {
                    BotReflex.BeginFills(w);
                    BotDifficulty keep = w.Opts.AllyBotDifficulty;
                    if (strong) w.Opts.AllyBotDifficulty = BotDifficulty.Hard;
                    BotBrain.FillBotInput(w, 0, f);
                    SimInput.ApplyInput(w, 0, f);
                    w.Opts.AllyBotDifficulty = keep;
                    BotBrain.BotsThink(w, SimStep.Dt(w.Config));
                    for (int id = 1; id < w.ActorCount; id++) { BotBrain.FillBotInput(w, id, f); SimInput.ApplyInput(w, id, f); }
                    BotReflex.EndFills(w);
                    SimStep.Step(w);
                    for (; head < w.EventHead; head++)
                    {
                        SimEvent e = w.Events[head % World.EventCapacity];
                        if (e.B < 0 || e.B >= w.ActorCount || e.A < 0 || e.A >= w.ActorCount || w.Actors[e.A].Team == w.Actors[e.B].Team) continue;
                        bool ours = w.Actors[e.B].Team == w.Actors[0].Team;
                        if (e.Type == SimEventType.Hit && ours) { dt += e.Value; if (e.B == 0) d0 += e.Value; }
                        if (e.Type != SimEventType.Death) continue;
                        lead += ours ? 1 : -1;
                        if (ours) { kt++; if (e.B == 0) k0++; }
                    }
                }
            }
            return new Impact { Kills = k0 / Math.Max(1, kt), Damage = d0 / Math.Max(1, dt), Lead = lead / seeds };
        }

        /// <summary>Both teams in two rows, gap apart, on the open ground nearest to the middle of the map.</summary>
        static void LineUp(World w, double gap)
        {
            const int Half = 5;
            double mx = w.Map.Width / 2.0, mz = w.Map.Height / 2.0, best = double.MaxValue;
            int bx = -1, bz = -1;
            for (int z = Half; z < w.Map.Height - Half; z++)
            for (int x = Half; x < w.Map.Width - Half; x++)
            {
                double d = (x - mx) * (x - mx) + (z - mz) * (z - mz);
                if (d >= best) continue;
                bool open = true;
                for (int cz = z - Half; cz <= z + Half && open; cz++)
                for (int cx = x - Half; cx <= x + Half && open; cx++) open = w.Map.Cells[cz * w.Map.Width + cx] == Cell.Floor;
                if (open) { best = d; bx = x; bz = z; }
            }
            Assert.GreaterOrEqual(bx, 0, "open ground for ten");
            int ours = 0, theirs = 0;
            for (int i = 0; i < w.ActorCount; i++)
            {
                bool mine = w.Actors[i].Team == w.Actors[0].Team;
                int k = mine ? ours++ : theirs++;
                Place(w, i, bx + 0.5 + (k - 2) * 1.8, bz + 0.5 + (mine ? -gap / 2 : gap / 2), mine ? Math.PI / 2 : -Math.PI / 2);
            }
        }

        static void AsBefore(GameConfig c)
        {
            GameConfig plain = GameConfig.CreateDefault();
            for (int k = 0; k < 6; k++)
            {
                c.Depth.CombatFeel.Classes[k].AttackWindupSeconds = plain.Depth.CombatFeel.Classes[k].AttackWindupSeconds;
                c.Depth.CombatFeel.Classes[k].RecoverySeconds = plain.Depth.CombatFeel.Classes[k].RecoverySeconds;
                c.Depth.Demo.Feel.Swings[k].PlayerWindupWalk = c.Depth.Demo.Feel.Swings[k].PlayerRecoveryWalk = 1;
            }
            c.Depth.Demo.Feel.MendWindupSeconds = c.Depth.Demo.Feel.ThrowWindupSeconds = 0;
            c.Depth.Demo.Feel.PlayerHitPower = 1;
        }

        /// <summary>The slower, readable swings cost the player influence (measured over 36 matches: 0.20 of the team's kills before,
        /// 0.15 with the new times alone, 0.22 with PlayerHitPower 1.5). This keeps the number from slipping back.</summary>
        [Test, Timeout(300000)]   // 288 short fights: about a minute on a build machine
        public void ThePlayersBlowsCountForMoreThanABots()
        {
            // Ten seconds from face to face say as much as a whole match of three minutes, most of which is walking and carrying, and
            // cost an eighteenth of it. Few fights are not enough: drawn at random out of 144 of them, 12 fail this test one time in
            // five without any fault. With a hit power of 1 both sides are the same and it always fails.
            const int seeds = 96, ticks = 300;
            Impact with = Play5v5(true, seeds, ticks, null), without = Play5v5(true, seeds, ticks, c => c.Depth.Demo.Feel.PlayerHitPower = 1), before = Play5v5(true, seeds, ticks, AsBefore);
            foreach (var (name, r) in new[] { ("before this lane", before), ("new times only", without), ("with hit power", with) })
                Console.WriteLine("[impact] " + name + ": player's share of kills " + r.Kills.ToString("0.00") + ", of damage " + r.Damage.ToString("0.00") + ", team kill lead " + r.Lead.ToString("0.0"));
            Assert.Greater(with.Damage, without.Damage + 0.04, "the player's share of the damage");
            Assert.Greater(with.Kills, without.Kills, "the player's share of the kills");
            Assert.GreaterOrEqual(with.Damage, before.Damage, "no less than before the new times");
        }

        [Test]
        public void OnlyThePlayersOwnBlowIsStrongerAndTheClassRowIsPutBack()
        {
            double Blow(bool human)
            {
                World w = FaceToFace(ClassId.Miner, ClassId.Farmer, 1.2, out int e);
                w.Actors[0].IsHuman = human;
                double row = w.Config.Class(ClassId.Miner).AttackDamage, hp = w.Actors[e].Hp;
                for (int t = 0; t < 30; t++)
                {
                    Step(w, Press(w, e, 0, t == 0), e);
                    Assert.AreEqual(row, w.Config.Class(ClassId.Miner).AttackDamage, "the row between ticks");
                }
                return hp - w.Actors[e].Hp;
            }
            double bot = Blow(false), player = Blow(true);
            Assert.Greater(bot, 0);
            Assert.AreEqual(new FeelDemoConfig().PlayerHitPower, player / bot, 0.02);
        }

        [Test]
        public void SteeringHelpIsOffInASandboxMatch() => Assert.IsFalse(Feel(DemoKit.Sandbox()).MovementAssist);

        /// <summary>Every class against every other under sandbox rules, both swinging. The owners' rule: the Warrior wins one on one, the Healer loses.</summary>
        [Test]
        public void TheWarriorStillWinsOneOnOneAndTheHealerStillLoses()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            var wins = new Dictionary<ClassId, double>();
            foreach (ClassId c in Six) wins[c] = 0;
            for (int i = 0; i < Six.Length; i++)
                for (int j = 0; j < Six.Length; j++)
                {
                    if (i == j) continue;
                    CombatFeelTests.DuelResult r = CombatFeelTests.RunDuel(Six[i], Six[j], true, true, 40, cfg.Clone());
                    ClassId? who = r.Winner == 0 ? Six[i] : r.Winner == 1 ? Six[j] : (ClassId?)null;
                    if (who.HasValue) wins[who.Value]++;
                    else { wins[Six[i]] += 0.5; wins[Six[j]] += 0.5; }
                    Console.WriteLine("[demo duel] " + Six[i] + " v " + Six[j] + ": " + (who.HasValue ? who.ToString() : "even") + " in " + r.Seconds.ToString("0.0") + " sim s, " + r.HpLeft.ToString("0") + " HP left");
                }
            foreach (ClassId c in Six) Console.WriteLine("[demo duel wins] " + c + " " + wins[c] + " of 10");
            Assert.GreaterOrEqual(wins[ClassId.Warrior], 8, "the Warrior wins, with an occasional loss");
            Assert.LessOrEqual(wins[ClassId.Healer], 2, "the Healer loses, with an occasional win");
            foreach (ClassId c in Six)
                if (c != ClassId.Warrior) Assert.Less(wins[c], wins[ClassId.Warrior], c + " does not out-duel the Warrior");
        }
    }
}
