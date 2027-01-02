using System;
using CriticalMass.Net;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The switches behind -stompLate and -stompCrowd (DemoConfig.Stomp): when the computer fighters notice a stomp, and where the foot comes down.</summary>
    public sealed class StompTests
    {
        const int Hz = 30;

        static World Match(bool late, bool crowd = false, double jumps = 0.5, int seed = 77) => DemoKit.Sandbox(seed, ClassId.Farmer, c =>
        {
            c.Depth.Demo.Stomp.LateEyes = late;
            c.Depth.Demo.Stomp.AtCrowd = crowd;
            c.Depth.Demo.Stomp.JumpShare = jumps;
        });

        /// <summary>The kaiju is the player's, stands in the middle of the hill, and the reds stand at these distances east of it; everybody else is far away.</summary>
        static World Grown(World w, params double[] east)
        {
            DemoKit.Run(w, 30, DemoKit.Still());
            w.ForceHatch = true;
            DemoKit.Run(w, 8 * Hz, DemoKit.Still());
            Assert.IsTrue(w.Match.Hatched);
            Kaiju k = w.Kaiju;
            k.State = KaijuState.Azure;
            k.KoIn = k.TelegraphIn = k.MeleeWindupIn = 0;
            k.X = w.Map.Hill.X;
            k.Z = w.Map.Hill.Z;
            int n = 0;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (DemoHooks.Benched(w, i) || a.Team != TeamId.Crimson) continue;
                a.SpawnProtect = a.StandUp = a.HitStunTicks = 0;
                bool here = n < east.Length;
                w.X[i] = w.PrevX[i] = (float)(here ? k.X + east[n] : 100);
                w.Z[i] = w.PrevZ[i] = (float)(here ? k.Z + (n % 2 == 0 ? 0.6 : -0.6) : 36);
                n++;
            }
            return w;
        }

        [Test]
        public void OffIsTheOldMatchBitForBit()
        {
            World a = DemoKit.Sandbox(77, ClassId.Farmer), b = DemoKit.Sandbox(77, ClassId.Farmer, c => { c.Depth.Demo.Stomp.Reach = 9; c.Depth.Demo.Stomp.EyesTo = 3; c.Depth.Demo.Stomp.JumpShare = 0; });
            Assert.AreEqual(ConfigHash.Of(a.Config), ConfigHash.Of(b.Config), "off: its numbers are in no fingerprint");
            Assert.AreNotEqual(ConfigHash.Of(a.Config), ConfigHash.Of(Match(true).Config));
            Assert.AreNotEqual(ConfigHash.Of(a.Config), ConfigHash.Of(Match(false, true).Config));
            for (int t = 0; t < 400; t++)
            {
                DemoKit.Run(a, Hz);
                DemoKit.Run(b, Hz);
                Assert.AreEqual(StateHash.Of(a), StateHash.Of(b), "second " + t);
            }
        }

        [Test]
        public void TheSameSeedTwiceIsTheSameMatch()
        {
            World a = Match(true, true), b = Match(true, true);
            for (int t = 0; t < 400; t++)
            {
                DemoKit.Run(a, Hz);
                DemoKit.Run(b, Hz);
                Assert.AreEqual(StateHash.Of(a), StateHash.Of(b), "second " + t);
            }
        }

        [Test]
        public void AComputerFighterNoticesTheStompAfterAPersonsTimeAndAPersonIsNeverAsked()
        {
            World w = Match(true);
            Grown(w);
            int foe = 1;
            while (w.Actors[foe].Team != TeamId.Crimson) foe++;
            int first = int.MaxValue, last = 0;
            for (int s = 0; s < 40; s++)
            {
                w.Tick += 300;
                int seen = -1, start = w.Tick;
                for (int age = 0; age < w.Dur.SlamTelegraph; age++, w.Tick++)
                {
                    w.Kaiju.TelegraphIn = (w.Dur.SlamTelegraph - age) / (double)Hz;
                    Assert.IsFalse(DemoHooks.StompUnseen(w, 0), "his own eyes are his own");
                    bool blind = DemoHooks.StompUnseen(w, foe);
                    if (!blind && seen < 0) seen = age;
                    Assert.AreEqual(seen < 0, blind, "once noticed it stays noticed");
                }
                w.Tick = start;
                first = Math.Min(first, seen);
                last = Math.Max(last, seen);
            }
            Assert.GreaterOrEqual(first, 12, "0.4 s");
            Assert.LessOrEqual(last, 18, "0.6 s");
            Assert.Less(first, last, "a new time for every stomp");
        }

        [Test]
        public void TheFootComesDownWhereMostEnemiesStandButNotFarAway()
        {
            World w = Grown(Match(false, true), 6, 7);
            Assert.AreEqual(2, DemoHooks.StompPlace(w, 5, false, out double x, out double z));
            double dx = x - w.Kaiju.X, dz = z - w.Kaiju.Z;
            Assert.LessOrEqual(dx * dx + dz * dz, 3 * 3 + 1e-9);
            Assert.Greater(dx, 2, "toward them");
            World off = Grown(Match(false), 6, 7);
            Assert.AreEqual(0, DemoHooks.StompPlace(off, 5, false, out x, out z));
            Assert.AreEqual(off.Kaiju.X, x, "off: under itself");
            World near = Grown(Match(false, true), 2, -2);
            Assert.AreEqual(2, DemoHooks.StompPlace(near, 5, false, out x, out z));
            Assert.AreEqual(near.Kaiju.X, x, "nobody more to win: under itself");
        }
    }
}
