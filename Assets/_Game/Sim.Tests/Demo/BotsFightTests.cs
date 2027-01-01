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

        static Count Matches(bool stepIn, int n = 10)
        {
            var c = new Count();
            for (int m = 0; m < n; m++)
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
        public void TwoEnemiesDoNotStandBesideEachOtherWithoutASwing()
        {
            Count off = Matches(false), on = Matches(true);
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
