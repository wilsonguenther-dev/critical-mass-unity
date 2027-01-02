using System;
using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>An enemy beside the player looks like one: he strikes, or springs back and comes again; and a hurt friend does not walk away in the
    /// moment an enemy comes.</summary>
    public sealed class RealEnemiesTests
    {
        const int Hz = 30;

        static double Way(World w, int i) => Math.Sqrt((w.X[i] - w.X[0]) * (w.X[i] - w.X[0]) + (w.Z[i] - w.Z[0]) * (w.Z[i] - w.Z[0]));

        static World Match(int m, BotMix mix, ClassId cls) => DemoKit.Sandbox(1000 + 77 * m, cls, k => k.Depth.Demo.Bots.Play(mix));

        [Test]
        public void OnlyBalancedHasIt()
        {
            var k = new BotsDemoConfig();
            foreach (BotMix mix in (BotMix[])Enum.GetValues(typeof(BotMix)))
            {
                k.Play(mix);
                bool on = mix == BotMix.Balanced;
                Assert.AreEqual((on, on, on, on, on, on), (k.Patience > 0, k.Feints > 0, k.FeintsFirst > 0, k.StayWith > 0, k.StepsUp, k.SecondWaits > 0), mix.ToString());
            }
            var before = new BotsDemoConfig();
            before.Play(BotMix.BalancedFourth);
            k.Play(BotMix.Balanced);
            foreach (System.Reflection.FieldInfo f in typeof(BotsDemoConfig).GetFields())
                if (f.Name != "Patience" && f.Name != "Feints" && f.Name != "FeintsFirst" && f.Name != "StayWith" && f.Name != "StepsUp" && f.Name != "SecondWaits") Assert.AreEqual(f.GetValue(before), f.GetValue(k), f.Name);
        }

        /// <summary>The player stands on the hill, in some matches at his bush, and does nothing. How often an enemy who is after him is within
        /// reach of his weapon for more than 1.5 s without a wind-up, a blow or a step back.</summary>
        [Test]
        public void NobodyStandsBesideHimWithNothingToDo([Values(ClassId.Warrior, ClassId.Farmer)] ClassId cls)
        {
            int[] stands = new int[2], blows = new int[2], feints = new int[2];
            for (int arm = 0; arm < 2; arm++)
                for (int m = 0; m < 10; m++)
                {
                    World w = Match(m, arm == 0 ? BotMix.BalancedFourth : BotMix.Balanced, cls);
                    BotsState st = BotBrain.GetBotsState(w);
                    var run = new int[w.ActorCount];
                    int head = w.EventHead;
                    DemoKit.Run(w, 100 * Hz, DemoKit.Still(), x =>
                    {
                        for (; head < x.EventHead; head++)
                        {
                            SimEvent e = x.Events[head % World.EventCapacity];
                            if (e.Type != SimEventType.AttackStart || e.A < x.ActorCount / 2 || e.A >= x.ActorCount) continue;
                            run[e.A] = -15;
                            if (st.Target[e.A] == 0) blows[arm]++;
                        }
                        if (x.Actors[0].Alive && x.Match.Time > 8)
                        {
                            x.X[0] = cls == ClassId.Farmer ? 31 : 54;
                            x.Z[0] = cls == ClassId.Farmer ? 22.5f : 40;
                        }
                        for (int i = x.ActorCount / 2; i < x.ActorCount; i++)
                        {
                            Actor a = x.Actors[i];
                            if (DemoHooks.StepsBack(x, i, 0)) { feints[arm]++; run[i] = 0; continue; }
                            bool beside = a.Alive && x.Actors[0].Alive && x.Actors[0].SpawnProtect <= 0 && !DemoHooks.Benched(x, i) && a.AiState == AiState.Fight && st.Target[i] == 0
                                && !a.SwingPending && a.HitStunTicks == 0 && Way(x, i) <= x.Config.Class(a.Cls).AttackRange + 0.5;
                            if (!beside) { run[i] = Math.Min(run[i], 0); continue; }
                            if (++run[i] == 46) stands[arm]++;
                        }
                    });
                }
            Console.WriteLine($"[real enemies] {cls}, 10 x 100 s, before | now: beside him over 1.5 s without a blow {stands[0]} | {stands[1]}, blows {blows[0]} | {blows[1]}, steps of springing back {feints[0]} | {feints[1]}");
            Assert.Greater(stands[0], 2);
            Assert.LessOrEqual(stands[1], 1);
            Assert.AreEqual(0, feints[0]);
            Assert.Greater(feints[1], 0);
        }

        /// <summary>The friend has a quarter of his life and stands beside the player at the egg; an enemy comes into sight.</summary>
        [Test]
        public void AHurtFriendStaysWhenAnEnemyComes([Values(0.25, 0.1)] double life)
        {
            int[] left = new int[2];
            for (int arm = 0; arm < 2; arm++)
                for (int m = 0; m < 8; m++)
                {
                    World w = Match(m, arm == 0 ? BotMix.BalancedFourth : BotMix.Balanced, ClassId.Farmer);
                    DemoKit.Run(w, (100 + 7 * m) * Hz, DemoKit.Still());
                    if (!w.Actors[0].Alive || w.Match.Hatched) continue;
                    int friend = 1, enemy = -1;
                    while (friend < w.ActorCount / 2 && (!w.Actors[friend].Alive || w.Actors[friend].Cls == ClassId.Healer || DemoHooks.Benched(w, friend))) friend++;
                    for (int i = w.ActorCount / 2; i < w.ActorCount && enemy < 0; i++) if (w.Actors[i].Alive && w.Actors[i].Cls == ClassId.Warrior && !DemoHooks.Benched(w, i)) enemy = i;
                    if (friend >= w.ActorCount / 2 || enemy < 0) continue;
                    void Put(int i, double x, double z) { w.X[i] = (float)x; w.Z[i] = (float)z; }
                    w.Actors[friend].CarryAmount = 0;
                    w.Actors[friend].Hp = (float)(w.Actors[friend].MaxHp * life);
                    bool away = false;
                    for (int t = 0; t < 3 * Hz; t++)
                    {
                        Put(0, 53, 8);
                        if (t == 0) { Put(friend, 51, 9); Put(enemy, 46, 9); }
                        DemoKit.Run(w, 1, DemoKit.Still());
                        away |= w.Actors[friend].Alive && w.Actors[friend].AiState == AiState.Retreat;
                    }
                    if (away) left[arm]++;
                }
            Console.WriteLine($"[real enemies] a friend with {100 * life:0} % of his life beside the player when an enemy comes: he leaves, before | now {left[0]} | {left[1]} of 8");
            Assert.Greater(left[0], 2);
            if (life > 0.2) Assert.AreEqual(0, left[1]); else Assert.AreEqual(left[0], left[1], "nearly dead: he goes");
        }

        /// <summary>The state goes back with the match, and the same match twice is the same match.</summary>
        [Test]
        public void TheSameMatchTwice()
        {
            World a = Match(2, BotMix.Balanced, ClassId.Miner), b = Match(2, BotMix.Balanced, ClassId.Miner);
            DemoKit.Run(a, 90 * Hz);
            DemoKit.Run(b, 90 * Hz);
            Assert.AreEqual(StateHash.Of(a), StateHash.Of(b));
            World.ResetWorld(a, a.Opts);
            foreach (int v in a.Demo.Bots.Beside) Assert.AreEqual(0, v);
            foreach (int v in a.Demo.Bots.StepBack) Assert.AreEqual(0, v);
            foreach (bool v in a.Demo.Bots.Feinted) Assert.IsFalse(v);
            Assert.AreEqual(World.NeverTick, a.Demo.Bots.FoeLast);
        }
    }
}
