using System;
using System.Collections.Generic;
using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>At five a side the computer fighters step in: nobody stands beside an enemy without swinging.</summary>
    public sealed class BotsFightTests
    {
        const int Hz = 30;

        sealed class Count
        {
            /// <summary>Seconds a match: two enemies within 3 u in plain sight, both standing, past 2 s without a swing.</summary>
            public double Stood;
            /// <summary>Seconds a match, all bots together: holding the hill with an enemy within 3 u.</summary>
            public double Beside;
            /// <summary>Seconds a match: a carrier or gatherer running on past 2 s with an enemy within 3 u and no blow from either.</summary>
            public double Chased;
            public double Hits;
        }

        static Count Matches(bool stepIn, int from, int n)
        {
            var c = new Count();
            for (int m = from; m < from + n; m++)
            {
                World w = DemoKit.Sandbox(1000 + 77 * m, (ClassId)(m % 6), k => k.Depth.Demo.Bots.StepIn = stepIn);
                BotsState st = BotBrain.GetBotsState(w);
                var near = new Dictionary<int, int>();
                int[] swung = new int[w.ActorCount];
                int head = w.EventHead;
                DemoKit.Run(w, 300 * Hz, null, x =>
                {
                    for (; head < x.EventHead; head++) if (x.Events[head % World.EventCapacity].Type == SimEventType.Hit) c.Hits++;
                    for (int i = 0; i < x.ActorCount; i++)
                    {
                        Actor a = x.Actors[i];
                        if (!a.Alive || DemoHooks.Benched(x, i)) continue;
                        if (a.SwingPending || a.HitStunTicks > 0 || a.AbilityActive > 0) swung[i] = x.Tick;
                        bool beside = false;
                        for (int j = 0; j < x.ActorCount; j++)
                        {
                            Actor b = x.Actors[j];
                            if (b.Team == a.Team) continue;
                            double dx = x.X[j] - x.X[i], dz = x.Z[j] - x.Z[i];
                            bool close = b.Alive && !DemoHooks.Benched(x, j) && dx * dx + dz * dz <= 9;
                            beside |= close;
                            if (j < i) continue;
                            int key = i * 64 + j;
                            if (!close || swung[i] == x.Tick || swung[j] == x.Tick || !SegmentClear.Clear(x.Map, x.X[i], x.Z[i], x.X[j], x.Z[j])) { near.Remove(key); continue; }
                            near.TryGetValue(key, out int t);
                            near[key] = ++t;
                            if (t <= 2 * Hz) continue;
                            if (Speed(x, i) < 0.7 && Speed(x, j) < 0.7) c.Stood += 1.0 / Hz;
                            if (Errand(a) || Errand(b)) c.Chased += 1.0 / Hz;
                        }
                        if (beside && a.AiState == AiState.HoldHill) c.Beside += 1.0 / Hz;
                    }
                });
            }
            c.Stood /= n;
            c.Beside /= n;
            c.Chased /= n;
            c.Hits /= n;
            return c;
        }

        static double Speed(World w, int i) => Math.Sqrt(w.Vx[i] * w.Vx[i] + w.Vz[i] * w.Vz[i]);

        static bool Errand(Actor a) => a.AiState == AiState.Gather || a.AiState == AiState.Deliver || a.AiState == AiState.Corrupt;

        [Test]
        public void TwoEnemiesDoNotStandBesideEachOtherWithoutASwing([Values(0, 5)] int from)
        {
            Count off = Matches(false, from, 5), on = Matches(true, from, 5);
            Console.WriteLine($"[bots fight] five minutes, before | now: both standing within 3 u past 2 s {off.Stood:0.0} | {on.Stood:0.0} s, holding beside an enemy {off.Beside:0} | {on.Beside:0} s, " +
                              $"on an errand with an enemy at his heels {off.Chased:0.0} | {on.Chased:0.0} s, hits {off.Hits:0} | {on.Hits:0}");
            Assert.LessOrEqual(on.Stood, 0.25);
            Assert.Less(on.Beside, off.Beside * 0.4, "a holder who has been hit still fights who stands beside him");
            Assert.Less(on.Chased, off.Chased * 0.7, "a carrier turns on the enemy at his heels");
            Assert.Greater(on.Hits, off.Hits);
        }

        [Test]
        public void NobodyWaitsForCompanyAtTheEdgeOfTheCircle()
        {
            World w = DemoKit.Sandbox(1077);
            BotsDemoConfig k = DemoHooks.Cfg(w).Bots;
            BotsState st = BotBrain.GetBotsState(w);
            DemoKit.Run(w, 1);
            st.Rally[11] = TeamBrain.RallyStage;
            w.Z[11] = (float)w.Map.Hill.Z;
            foreach ((double d, bool waits) in new[] { (7.0, false), (k.WaitFrom - 0.5, false), (k.WaitFrom + 1, true), (k.WaitTo + 1, false) })
            {
                w.X[11] = (float)(w.Map.Hill.X + d);
                Assert.AreEqual(waits, TeamBrain.HoldsAtStage(w, st, 11), d + " u from the middle");
            }
        }

        [TestCase(TeamId.Azure)]
        [TestCase(TeamId.Crimson)]
        public void SharperEnemiesAreOffAndOnlyTouchTheFirstOfAnEasyTeam(TeamId me)
        {
            Assert.AreEqual(0, GameConfig.CreateDefault().Depth.Demo.Bots.SharpEnemies);
            World w = DemoKit.Sandbox(1000, tweak: k => k.Depth.Demo.Bots.SharpEnemies = 2);
            w.Opts.HumanTeam = me;
            w.Opts.AllyBotDifficulty = BotDifficulty.Hard;
            w.Opts.BotDifficulty = BotDifficulty.Easy;
            int half = w.ActorCount / 2, first = me == TeamId.Azure ? half : 0;
            for (int i = 0; i < w.ActorCount; i++)
                Assert.AreEqual(w.Actors[i].Team == me ? BotDifficulty.Hard : i < first + 2 ? BotDifficulty.Normal : BotDifficulty.Easy, BotSkill.Of(w, i), "actor " + i);
            w.Opts.BotDifficulty = BotDifficulty.Hard;
            Assert.AreEqual(BotDifficulty.Hard, BotSkill.Of(w, first), "a harder team stays as it is");
        }

        static void Follow(GameConfig k)
        {
            k.Depth.Demo.Bots.Play(BotMix.Balanced);
        }

        [Test]
        public void TheFollowingMixIsOffAndMovesSlowlyOneAtATimeWhereNobodySeesIt()
        {
            BotsDemoConfig off = GameConfig.CreateDefault().Depth.Demo.Bots;
            Assert.AreEqual(0, off.FollowMost);
            Assert.AreEqual(0, off.VisitAfter);
            int changes = 0, highest = 0;
            for (int m = 0; m < 4; m++)
            {
                World w = DemoKit.Sandbox(1000 + 77 * m, (ClassId)m, Follow);
                BotsDemoConfig k = DemoHooks.Cfg(w).Bots;
                byte[] was = new byte[w.ActorCount];
                int level = 0, last = 0;
                DemoKit.Run(w, 300 * Hz, null, x =>
                {
                    BotsDemoState s = x.Demo.Bots;
                    if (s.Level != level)
                    {
                        Assert.AreEqual(1, Math.Abs(s.Level - level), "one at a time");
                        Assert.GreaterOrEqual(x.Match.Time, k.FollowAfter - 0.1, "a gentle first minute");
                        if (last > 0) Assert.GreaterOrEqual(x.Tick - last, k.FollowEvery * Hz - 1, "slow steps");
                        level = s.Level;
                        last = x.Tick;
                        highest = Math.Max(highest, level);
                    }
                    for (int i = 0; i < x.ActorCount; i++)
                    {
                        if (s.Sharp[i] == was[i]) continue;
                        was[i] = s.Sharp[i];
                        changes++;
                        Assert.AreNotEqual(x.Actors[0].Team, x.Actors[i].Team, "only the other side");
                        double dx = x.X[i] - x.X[0], dz = x.Z[i] - x.Z[0];
                        // he may have taken one step, or come back to life, in the same tick
                        Assert.IsTrue(!x.Actors[i].Alive || x.Actors[i].StandUp > 0 || dx * dx + dz * dz > (k.FollowUnseen - 1) * (k.FollowUnseen - 1), "nobody sees him change");
                    }
                });
            }
            Console.WriteLine($"[bots fight] following mix: {changes} changes in 4 half matches, highest {highest}");
            Assert.Greater(changes, 3);
        }

        [Test]
        public void TheFollowingMixChangesNothingButHowWellTheyPlay()
        {
            World on = DemoKit.Sandbox(1077, tweak: Follow), off = DemoKit.Sandbox(1077);
            on.Demo.Bots.Level = 5;
            for (int i = 0; i < on.ActorCount; i++) { on.Demo.Bots.Sharp[i] = 1; on.Demo.Bots.Awake[i] = true; }   // Awake: his friends, once the first life is over
            for (int i = 0; i < on.ActorCount; i++)
            {
                Assert.AreEqual(off.Actors[i].MaxHp, on.Actors[i].MaxHp);
                Assert.AreEqual(on.Actors[i].Team == on.Actors[0].Team ? BotSkill.Of(off, i) : BotDifficulty.Normal, BotSkill.Of(on, i));
            }
            DemoKit.Run(on, Hz);
            World.ResetWorld(on, on.Opts);
            Assert.AreEqual(0, on.Demo.Bots.Level);
            foreach (byte b in on.Demo.Bots.Sharp) Assert.AreEqual(0, b);
        }

        [Test]
        public void TheWavesBringOneEnemyAndThenLeaveThePlayerAlone()
        {
            World w = DemoKit.Sandbox(1000, tweak: k => { k.Depth.Demo.Bots.VisitAfter = 5; });
            int came = 0, rest = 0, most = 0, left = 0;
            DemoKit.Run(w, 200 * Hz, null, x =>
            {
                int now = 0;
                for (int i = 0; i < x.ActorCount; i++) if (DemoHooks.VisitsPlayer(x, i)) now++;
                most = Math.Max(most, now);
                if (x.Demo.Bots.Wave) came += now; else rest += now;
                left += x.Demo.Bots.Rest > 0 ? 1 : 0;
            });
            Assert.AreEqual(1, most);
            Assert.Greater(came, 10 * Hz);
            Assert.Greater(left, 10 * Hz);
            Assert.AreEqual(0, rest);
        }

        [Test]
        public void TheThreeSettingsAreOffAndOffIsTodaysMatch()
        {
            BotsDemoConfig k = GameConfig.CreateDefault().Depth.Demo.Bots, off = k.Clone();
            off.Play(BotMix.Off);
            foreach (System.Reflection.FieldInfo f in typeof(BotsDemoConfig).GetFields()) Assert.AreEqual(f.GetValue(k), f.GetValue(off), f.Name);
            Assert.IsFalse(k.EggFights || k.GroundWork);
            foreach (BotMix m in new[] { BotMix.Gentle, BotMix.Balanced, BotMix.Hard }) { off.Play(m); Assert.Greater(off.FollowMost, 0); Assert.IsTrue(off.EggFights); }
        }

        /// <summary>Change 6: with the setting on, more blows fall at the egg before the hatch.</summary>
        [Test]
        public void TheyFightForTheEgg([Values(0, 5)] int from)
        {
            int[] carriersHit = new int[2];
            for (int arm = 0; arm < 2; arm++)
                for (int m = from; m < from + 5; m++)
                {
                    World w = DemoKit.Sandbox(1000 + 77 * m, (ClassId)(m % 6), k => k.Depth.Demo.Bots.EggFights = arm == 1);
                    int head = w.EventHead;
                    DemoKit.Run(w, 235 * Hz, null, x =>
                    {
                        for (; head < x.EventHead; head++)
                        {
                            SimEvent e = x.Events[head % World.EventCapacity];
                            if (e.Type == SimEventType.Hit && e.A >= 0 && e.A < x.ActorCount && e.B >= 0 && x.Actors[e.A].CarryAmount > 0) carriersHit[arm]++;
                        }
                    });
                }
            Console.WriteLine($"[bots fight] blows on carriers before the hatch, 5 matches from {from}: {carriersHit[0]} | {carriersHit[1]}");
            Assert.Greater(carriersHit[1], carriersHit[0] * 1.15);
        }

        /// <summary>Change 7: a computer Miner digs, and nothing else about the match's rules moves.</summary>
        [Test]
        public void ComputerMinersDigOnTheRun()
        {
            int[] dug = new int[2];
            for (int arm = 0; arm < 2; arm++)
                for (int m = 0; m < 6; m++)
                {
                    World w = DemoKit.Sandbox(1000 + 77 * m, ClassId.Miner, k => k.Depth.Demo.Bots.GroundWork = arm == 1);
                    int head = w.EventHead;
                    DemoKit.Run(w, 300 * Hz, null, x =>
                    {
                        for (; head < x.EventHead; head++)
                        {
                            SimEvent e = x.Events[head % World.EventCapacity];
                            if (e.Type == SimEventType.Terraform && (int)e.Value == Terraform.Dug && x.Actors[e.A].Cls == ClassId.Miner) dug[arm]++;
                        }
                    });
                }
            Console.WriteLine($"[bots fight] digs by computer Miners, 6 matches: {dug[0]} | {dug[1]}");
            Assert.Greater(dug[1], dug[0] + 6);
        }

        /// <summary>Change 7: a computer Builder walls off the hill more often.</summary>
        [Test]
        public void ComputerBuildersWallOffTheHill([Values(0, 5)] int from)
        {
            int[] walls = new int[2];
            for (int arm = 0; arm < 2; arm++)
                for (int m = from; m < from + 5; m++)
                {
                    World w = DemoKit.Sandbox(1000 + 77 * m, ClassId.Builder, k => k.Depth.Demo.Bots.GroundWork = arm == 1, BotDifficulty.Normal);
                    w.Actors[0].IsHuman = false;
                    int head = w.EventHead;
                    DemoKit.Run(w, 300 * Hz, null, x =>
                    {
                        for (; head < x.EventHead; head++)
                        {
                            SimEvent e = x.Events[head % World.EventCapacity];
                            if (e.Type == SimEventType.WallBuilt && e.B >= 0) walls[arm]++;
                        }
                    });
                }
            Console.WriteLine($"[bots fight] walls by a computer Builder, 5 matches from {from}: {walls[0]} | {walls[1]}");
            Assert.Greater(walls[1], walls[0] + 2);   // in each half: together at least the 6 of before
        }

        [Test]
        public void TheSameMatchTwiceIsTheSameMatchAndTheSettingIsACopy()
        {
            World a = DemoKit.Sandbox(1154), b = DemoKit.Sandbox(1154);
            DemoKit.Run(a, 90 * Hz);
            DemoKit.Run(b, 90 * Hz);
            Assert.AreEqual(StateHash.Of(a), StateHash.Of(b));
            GameConfig c = GameConfig.CreateDefault(), d = c.Clone();
            d.Depth.Demo.Bots.StepIn = false;
            Assert.IsTrue(c.Depth.Demo.Bots.StepIn);
        }
    }
}
