using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>An enemy a step too far for his blow runs that step, and in the player's first life two enemies do not strike him together.</summary>
    public sealed class LastDanceTests
    {
        const int Hz = 30;

        static World Match(int m, bool on, ClassId cls) =>
            DemoKit.Sandbox(1000 + 77 * m, cls, k => { k.Depth.Demo.Bots.Play(BotMix.Balanced); if (!on) { k.Depth.Demo.Bots.Patience = 1.2; k.Depth.Demo.Bots.StepsUp = false; k.Depth.Demo.Bots.SecondWaits = 0; } });

        static double Way(World w, int i) => Math.Sqrt((w.X[i] - w.X[0]) * (w.X[i] - w.X[0]) + (w.Z[i] - w.Z[0]) * (w.Z[i] - w.Z[0]));

        /// <summary>The player walks to and fro by the hill. How often an enemy who is after him is within one and a half times his weapon's reach for more than 1.5 s without a blow.</summary>
        [Test]
        public void NobodyDancesJustOutOfReach()
        {
            int[] dances = new int[2], blows = new int[2];
            for (int arm = 0; arm < 2; arm++)
                for (int m = 0; m < 12; m++)
                {
                    World w = Match(m, arm == 1, m % 2 == 0 ? ClassId.Warrior : ClassId.Miner);
                    BotsState st = BotBrain.GetBotsState(w);
                    var run = new int[w.ActorCount];
                    int head = w.EventHead;
                    InputFrame walks = DemoKit.Still();
                    DemoKit.Run(w, 120 * Hz, walks, x =>
                    {
                        double hx = x.Map.Hill.X - x.X[0], hz = x.Map.Hill.Z - x.Z[0], far = Math.Sqrt(hx * hx + hz * hz) + 1e-9;
                        walks.MoveX = far > 5 ? hx / far : x.Tick / 40 % 2 == 0 ? 1 : -1;
                        walks.MoveZ = far > 5 ? hz / far : 0;
                        for (; head < x.EventHead; head++)
                        {
                            SimEvent e = x.Events[head % World.EventCapacity];
                            if (e.Type != SimEventType.AttackStart || e.A < x.ActorCount / 2 || e.A >= x.ActorCount) continue;
                            run[e.A] = -15;
                            if (st.Target[e.A] == 0) blows[arm]++;
                        }
                        for (int i = x.ActorCount / 2; i < x.ActorCount; i++)
                        {
                            Actor a = x.Actors[i];
                            bool at = a.Alive && x.Actors[0].Alive && x.Actors[0].SpawnProtect <= 0 && !DemoHooks.Benched(x, i) && a.AiState == AiState.Fight && st.Target[i] == 0
                                && !a.SwingPending && a.HitStunTicks == 0 && Way(x, i) <= 1.5 * x.Config.Class(a.Cls).AttackRange;
                            if (!at) { run[i] = Math.Min(run[i], 0); continue; }
                            if (++run[i] == 46) dances[arm]++;
                        }
                    });
                }
            Console.WriteLine($"[last dance] 12 x 120 s, before | now: just out of reach over 1.5 s without a blow {dances[0]} | {dances[1]}, blows at him {blows[0]} | {blows[1]}");
            Assert.Greater(dances[0], 2 * dances[1]);
        }

        /// <summary>He stands by the hill in the opening, which is where two Warriors meet him. Blows of two different enemies within a second.</summary>
        [Test]
        public void InHisFirstLifeTheSecondWaits()
        {
            int[] pairs = new int[2], hits = new int[2];
            for (int arm = 0; arm < 2; arm++)
                for (int m = 0; m < 20; m++)
                {
                    World w = Match(m, arm == 1, ClassId.Miner);
                    int head = w.EventHead, by = -1, at = World.NeverTick;
                    DemoKit.Run(w, 40 * Hz, DemoKit.Still(), x =>
                    {
                        if (x.Actors[0].Alive && x.Match.Time > 8 && DemoHooks.FirstLife(x)) { x.X[0] = 54; x.Z[0] = 40; }
                        for (; head < x.EventHead; head++)
                        {
                            SimEvent e = x.Events[head % World.EventCapacity];
                            if (e.Type != SimEventType.Hit || e.A != 0 || e.B < x.ActorCount / 2 || e.B >= x.ActorCount || e.Cause != DamageCause.Melee || !DemoHooks.FirstLife(x)) continue;
                            hits[arm]++;
                            if (by >= 0 && by != e.B && x.Tick - at < Hz) pairs[arm]++;
                            by = e.B;
                            at = x.Tick;
                        }
                    });
                }
            Console.WriteLine($"[last dance] first life, 20 matches, before | now: blows {hits[0]} | {hits[1]}, of them right after another enemy's {pairs[0]} | {pairs[1]}");
            Assert.Greater(pairs[0], 4 * pairs[1]);
            Assert.Greater(hits[1], hits[0] / 3, "one of them still fights him");
        }
    }
}
