using System;
using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>Computer fighters on the hill walk their posts and keep their eyes on the enemy instead of standing where they stopped.</summary>
    public sealed class BotsMoveTests
    {
        const int Hz = 30;

        /// <summary>Three matches to past the hatch with the computer in every seat; each(w, id) for every living fighter every tick.</summary>
        static void Matches(Action<World, int> each, Action<World> start = null)
        {
            for (int m = 0; m < 3; m++)
            {
                World w = DemoKit.Sandbox(1000 + 77 * m, (ClassId)m);
                start?.Invoke(w);
                DemoKit.Run(w, 300 * Hz, null, x =>
                {
                    for (int id = 0; id < x.ActorCount; id++)
                        if (x.Actors[id].Alive && !DemoHooks.Benched(x, id)) each(x, id);
                });
            }
        }

        [Test]
        public void NobodyHoldingTheHillStandsOnOneSpotForLong()
        {
            var fromX = new double[64];
            var fromZ = new double[64];
            var ticks = new int[64];
            long alive = 0, stood = 0;
            int longest = 0;
            Matches((w, id) =>
            {
                alive++;
                double dx = w.X[id] - fromX[id], dz = w.Z[id] - fromZ[id];
                if (w.Actors[id].AiState != AiState.HoldHill || dx * dx + dz * dz > 1)
                {
                    fromX[id] = w.X[id];
                    fromZ[id] = w.Z[id];
                    ticks[id] = 0;
                    return;
                }
                if (++ticks[id] > longest) longest = ticks[id];
                if (ticks[id] > 5 * Hz) stood++;
            }, w => Array.Clear(ticks, 0, ticks.Length));
            double share = 100.0 * stood / alive;
            Console.WriteLine($"[bots move] holders past 5 s within 1 u: {share:0.0}% of all living time (limit 3), longest {longest / (double)Hz:0.0} s (limit 15)");
            Assert.Less(share, 3, "holders stay on one spot (it was 15 to 24% when a new post did not make them walk)");
            Assert.Less(longest, 15 * Hz);
        }

        [Test]
        public void AHolderLooksAtTheNearestEnemy()
        {
            long held = 0, looking = 0;
            Matches((w, id) =>
            {
                Actor a = w.Actors[id];
                if (a.AiState != AiState.HoldHill || a.StandUp > 0) return;
                int e = Enemy(w, id, HillWatch.Near - 1);
                if (e < 0) return;
                held++;
                double dx = w.X[e] - w.X[id], dz = w.Z[e] - w.Z[id], d = Math.Sqrt(dx * dx + dz * dz);
                if (d < 1e-6 || (dx * Math.Cos(a.Facing) + dz * Math.Sin(a.Facing)) / d > 0.7) looking++;
            });
            Console.WriteLine($"[bots move] holders with an enemy near face him {100.0 * looking / held:0}% of the time (limit 90)");
            Assert.Greater(held, 1000);
            Assert.Greater(looking, 0.9 * held);
        }

        [Test]
        public void TheWarriorStandsInFrontAndTheHealerBehind()
        {
            var sum = new double[ClassIds.All.Count];
            var n = new int[ClassIds.All.Count];
            BotsState st = null;
            Matches((w, id) =>
            {
                st = BotBrain.GetBotsState(w);
                if (w.Actors[id].AiState != AiState.HoldHill) return;
                int e = Enemy(w, id, HillWatch.Near);
                double ux = e < 0 ? 0 : w.X[e] - w.Map.Hill.X, uz = e < 0 ? 0 : w.Z[e] - w.Map.Hill.Z, far = Math.Sqrt(ux * ux + uz * uz);
                if (far < 4) return;
                int c = (int)w.Actors[id].Cls;
                sum[c] += ((st.PostX[id] - w.Map.Hill.X) * ux + (st.PostZ[id] - w.Map.Hill.Z) * uz) / far;
                n[c]++;
            });
            int war = (int)ClassId.Warrior, heal = (int)ClassId.Healer;
            Assert.Greater(n[war], 300);
            Assert.Greater(n[heal], 300);
            Console.WriteLine($"[bots move] posts toward the enemy: Warrior {sum[war] / n[war]:0.0} u, Healer {sum[heal] / n[heal]:0.0} u");
            Assert.Greater(sum[war] / n[war], sum[heal] / n[heal] + 2);
        }

        [Test]
        public void OutsideTheDemoNothingChanges()
        {
            World w = DemoKit.Normal();
            DemoKit.Run(w, 60);
            BotsState st = BotBrain.GetBotsState(w);
            for (int id = 0; id < w.ActorCount; id++)
            {
                Assert.IsFalse(HillWatch.Look(w, id, false, out _, out _));
                st.Settled[id] = 1;
                double x = st.PostX[id], z = st.PostZ[id];
                HillWatch.NewPost(w, st, id);
                Assert.AreEqual(1, st.Settled[id]);
                Assert.AreEqual(x, st.PostX[id]);
                Assert.AreEqual(z, st.PostZ[id]);
            }
        }

        [Test]
        public void TheSameMatchTwiceIsTheSameMatch()
        {
            World a = DemoKit.Sandbox(1077), b = DemoKit.Sandbox(1077);
            DemoKit.Run(a, 90 * Hz);
            DemoKit.Run(b, 90 * Hz);
            Assert.AreEqual(StateHash.Of(a), StateHash.Of(b));
        }

        static int Enemy(World w, int id, double range)
        {
            int best = -1;
            double near = range * range;
            for (int j = 0; j < w.ActorCount; j++)
            {
                if (!w.Actors[j].Alive || w.Actors[j].Team == w.Actors[id].Team) continue;
                double dx = w.X[j] - w.X[id], dz = w.Z[j] - w.Z[id], d = dx * dx + dz * dz;
                if (d < near)
                {
                    near = d;
                    best = j;
                }
            }
            return best;
        }
    }
}
