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
    /// <summary>The switch behind -stompThrow (StompDemoConfig.Throw): how far a stomp throws, how long he is down, what saves him, and the rim.</summary>
    public sealed class StompThrowTests
    {
        const int Hz = 30;
        /// <summary>A step from the sky at the south rim of the shrine's island (EdgeFallTests).</summary>
        const double RimX = 56, RimZ = 3.47;

        static World Hatched(bool thrown, bool edge = false)
        {
            World w = DemoKit.Sandbox(77, ClassId.Farmer, c =>
            {
                c.Depth.Demo.Stomp.Throw = thrown;
                c.Depth.Demo.Edge.On = edge;
            });
            DemoKit.Run(w, 30, DemoKit.Still());
            w.ForceHatch = true;
            DemoKit.Run(w, 8 * Hz, DemoKit.Still());
            Assert.IsTrue(w.Match.Hatched);
            w.Demo.Roster.Frozen = true;
            for (int i = 0; i < w.ActorCount; i++) w.Actors[i].SpawnProtect = 0;
            return w;
        }

        static void Put(World w, double x, double z)
        {
            w.X[0] = w.PrevX[0] = (float)x;
            w.Z[0] = w.PrevZ[0] = (float)z;
            w.Actors[0].SpawnProtect = 0;
            w.Actors[0].StandUp = 0;
        }

        /// <summary>Crimson's grown kaiju, on the hill, stomps with this point as the middle in the next tick.</summary>
        static void Stomp(World w, double x, double z)
        {
            w.Demo.Roster.Frozen = false;   // a held field holds the kaiju too
            Kaiju k = w.Kaiju;
            k.State = KaijuState.Crimson;
            k.KoIn = 0;
            k.X = w.Map.Hill.X;
            k.Z = w.Map.Hill.Z;
            k.TelegraphX = x;
            k.TelegraphZ = z;
            k.TelegraphIn = 0.01;
        }

        /// <summary>A place with more than three units of free way to the east, a clear line from the west, and nobody near.</summary>
        static void OpenLane(World w, out double x, out double z)
        {
            MapDef m = w.Map;
            for (int c = 0; c < m.Cells.Length; c++)
            {
                x = c % m.Width + 0.5;
                z = c / m.Width + 0.5;
                if (m.Cells[c] != Cell.Floor || x < 8 || x > m.Width - 8 || Near(x, z, m.Hill.X, m.Hill.Z) || !Collide.FootprintClear(w, 0, x, z)) continue;
                if (!SegmentClear.Clear(m, x - 4.9, z, x, z)) continue;
                Collide.SweepActor(w, 0, x, z, 3.3, 0, false, out double nx, out double nz);
                if (nx < x + 3.29 || Math.Abs(nz - z) > 0.01) continue;
                bool alone = true;
                for (int i = 1; i < w.ActorCount && alone; i++) alone = !w.Actors[i].Alive || !Near(x, z, w.X[i], w.Z[i]);
                if (alone) return;
            }
            x = z = 0;
            Assert.Fail("no open place on the map");
        }

        static bool Near(double x, double z, double ox, double oz) => (x - ox) * (x - ox) + (z - oz) * (z - oz) < 81;

        /// <summary>How far a stomp whose middle is this far west of him moves him, and how many ticks he could do nothing.</summary>
        static double Thrown(bool on, double from, out int stunned)
        {
            World w = Hatched(on);
            OpenLane(w, out double x, out double z);
            Put(w, x, z);
            Stomp(w, x - from, z);
            stunned = 0;
            for (int t = 0; t < 40; t++)
            {
                DemoKit.Run(w, 1, DemoKit.Still());
                if (w.Actors[0].HitStunTicks > 0) stunned++;
            }
            Assert.Less(w.Actors[0].Hp, w.Actors[0].MaxHp, "it hit him");
            Assert.IsTrue(w.Actors[0].Alive);
            Assert.AreEqual(z, w.Z[0], 0.05, "straight outward");
            return w.X[0] - x;
        }

        // ------------------------------------------------------------------ off

        [Test]
        public void OffIsTheOldMatchBitForBit()
        {
            World a = DemoKit.Sandbox(77, ClassId.Farmer), b = DemoKit.Sandbox(77, ClassId.Farmer, c =>
            {
                c.Depth.Demo.Stomp.ThrowCentre = 9;
                c.Depth.Demo.Stomp.ThrowEdge = 9;
                c.Depth.Demo.Stomp.ThrowStunSeconds = 3;
                c.Depth.Demo.Stomp.ThrowFreeSeconds = 5;
            });
            Assert.IsFalse(a.Config.Depth.Demo.Stomp.Throw);
            Assert.IsNull(a.Demo.Fair);
            Assert.AreEqual(ConfigHash.Of(a.Config), ConfigHash.Of(b.Config), "off: its numbers are in no fingerprint");
            Assert.AreNotEqual(ConfigHash.Of(a.Config), ConfigHash.Of(DemoKit.Sandbox(77, ClassId.Farmer, c => c.Depth.Demo.Stomp.Throw = true).Config));
            PhysicsConfig p = a.Config.Physics;
            for (double d = 0; d <= 5; d += 0.5)
                Assert.AreEqual((p.SlamKnockCentre + (p.SlamKnockEdge - p.SlamKnockCentre) * (d / 5)) * Damage.KaijuThrow(a), DemoHooks.StompPush(a, d, 5), "the push of before, to the last bit");
            Assert.AreEqual(a.Dur.SlamStun, DemoHooks.StompStun(a));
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
            World Match() => DemoKit.Sandbox(77, ClassId.Farmer, c => { c.Depth.Demo.Stomp.Throw = c.Depth.Demo.Stomp.LateEyes = true; });
            World a = Match(), b = Match();
            for (int t = 0; t < 400; t++)
            {
                DemoKit.Run(a, Hz);
                DemoKit.Run(b, Hz);
                Assert.AreEqual(StateHash.Of(a), StateHash.Of(b), "second " + t);
            }
        }

        // ------------------------------------------------------------------ on

        [Test]
        public void ItThrowsFarInTheMiddleAndStillWellAtTheEdge()
        {
            World w = DemoKit.Sandbox(77, ClassId.Farmer, c => c.Depth.Demo.Stomp.Throw = true);
            Assert.AreEqual(2.4, DemoHooks.StompPush(w, 0, 5), 1e-9);
            Assert.AreEqual(1.2, DemoHooks.StompPush(w, 5, 5), 1e-9);
            double mass = w.Config.Class(ClassId.Farmer).Mass;
            Assert.AreEqual(DemoHooks.StompPush(w, 0.5, 5) / mass, Thrown(true, 0.5, out _), 0.08);
            double edge = Thrown(true, 4.85, out _);
            Assert.AreEqual(DemoHooks.StompPush(w, 4.85, 5) / mass, edge, 0.08);
            Assert.Greater(edge, 1.2);
            Assert.Less(Thrown(false, 4.85, out _), 0.5, "and without the switch he stands about where he stood");
        }

        [Test]
        public void HeIsDownForEightTenthsOfASecondAndThenHisOwnAgain()
        {
            Thrown(true, 2, out int on);
            Thrown(false, 2, out int off);
            Assert.GreaterOrEqual(on, 22, "0.8 s, not cut off at the half second of a chain of blows");
            Assert.LessOrEqual(on, 24);
            Assert.LessOrEqual(off, 15);
            Assert.LessOrEqual(new StompDemoConfig().ThrowStunSeconds, 1);

            World w = Hatched(true);
            OpenLane(w, out double x, out double z);
            Put(w, x, z);
            Stomp(w, x - 4.85, z);
            DemoKit.Run(w, 26, DemoKit.Still());
            Assert.AreEqual(0, w.Actors[0].HitStunTicks);
            double from = w.X[0];
            InputFrame east = DemoKit.Still();
            east.MoveX = 1;
            DemoKit.Run(w, 10, east);
            Assert.Greater(w.X[0], from + 0.5, "he walks again");
        }

        [Test]
        public void AStunThatAlreadyRanCountsSoNobodyIsHeldLongerThanTheThrow()
        {
            World w = Hatched(true);
            OpenLane(w, out double x, out double z);
            Put(w, x, z);
            Knock.Push(w, 0, -1, 1, 0, 0, w.Dur.SlamStun, 1, DamageCause.Melee);
            w.Demo.Roster.Frozen = false;
            int held = 0;
            for (int t = 0; t < 60; t++)
            {
                if (t == 8) Stomp(w, x - 2, z);
                DemoKit.Run(w, 1, DemoKit.Still());
                if (w.Actors[0].HitStunTicks > 0) held++;
            }
            Assert.Greater(held, w.Dur.SlamStun);
            Assert.LessOrEqual(held, DemoHooks.StompStun(w));
        }

        [Test]
        public void WhoJumpsIsNeitherHurtNorThrown()
        {
            World w = Hatched(true);
            OpenLane(w, out double x, out double z);
            Put(w, x, z);
            InputFrame jump = DemoKit.Still();
            jump.MoveX = 1;
            DemoKit.Run(w, 3, jump);
            jump.Jump = true;
            DemoKit.Run(w, 2, jump);
            Actor a = w.Actors[0];
            Assert.Greater(a.AirLen, 0);
            Stomp(w, w.X[0], w.Z[0] + 0.5);
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(a.MaxHp, a.Hp, 1e-9);
            Assert.AreEqual(0, a.HitStunTicks);
            Assert.AreEqual(0, a.KVx);
            Assert.AreEqual(0, a.KVz);
        }

        // ------------------------------------------------------------------ the get-up

        /// <summary>A stomp catches somebody who stays two steps from the kaiju, which looks at nobody else. For its first claw on him after every stomp: the ticks he
        /// could do something before it.</summary>
        static List<int> FreeBeforeTheClaw(double free)
        {
            World w = DemoKit.Sandbox(77, ClassId.Warrior, c =>
            {
                c.Depth.Demo.Bots.Play(BotMix.Balanced);
                c.Depth.Demo.Stomp.Throw = true;
                c.Depth.Demo.Stomp.ThrowFreeSeconds = free;
            });
            DemoKit.Run(w, 241 * Hz);
            Assert.IsTrue(w.Match.Hatched);
            Kaiju k = w.Kaiju;
            k.State = KaijuState.Crimson;
            int id = 0;
            while (w.Actors[id].Team != TeamId.Azure || !w.Actors[id].Alive || DemoHooks.Benched(w, id)) id++;
            k.X = w.Map.Hill.X;
            k.Z = w.Map.Hill.Z;
            k.TelegraphX = k.X;
            k.TelegraphZ = k.Z;
            k.TelegraphIn = 0.01;
            k.MeleeCd = 0;
            k.Facing = 0;
            w.Actors[id].HitStunTicks = 3;   // he cannot jump over it
            int head = w.EventHead, over = -1;
            var ticks = new List<int>();
            void Stays()
            {
                w.X[id] = k.X + 2;
                w.Z[id] = k.Z;
                w.Actors[id].Hp = w.Actors[id].MaxHp;
                w.Actors[id].SpawnProtect = 0;
                k.Hp = k.MaxHp;
                k.TargetId = id;
                w.KaijuNav.RetargetIn = 9;
            }
            Stays();
            DemoKit.Run(w, 10 * Hz, null, x =>
            {
                for (; head < x.EventHead; head++)
                {
                    SimEvent e = x.Events[head % x.Events.Length];
                    if (e.Type != SimEventType.Hit || e.A != id) continue;
                    if (e.Cause == DamageCause.KaijuSlam) over = 0;
                    else if (e.Cause == DamageCause.KaijuMelee && over >= 0) { ticks.Add(over); over = -1; }
                }
                if (over >= 0 && x.Actors[id].HitStunTicks <= 0) over++;
                Stays();
            });
            return ticks;
        }

        [Test]
        public void WhoWasThrownCanActForSixTenthsOfASecondBeforeTheNextClaw()
        {
            List<int> without = FreeBeforeTheClaw(0), with = FreeBeforeTheClaw(new StompDemoConfig().ThrowFreeSeconds);
            Assert.IsTrue(without.Exists(t => t < 18), "without the rule it strikes him as he gets up: " + string.Join(" ", without));
            Assert.IsNotEmpty(with, "and with it, it still strikes");
            Assert.IsFalse(with.Exists(t => t < 18), "ticks he had: " + string.Join(" ", with));
        }

        /// <summary>A claw meant for somebody beside him goes past him; the next stomp does not.</summary>
        [Test]
        public void InThatTimeAClawForSomebodyElseGoesPastHimAndAStompDoesNot()
        {
            World w = Hatched(true);
            int mate = 1;
            while (w.Actors[mate].Team != w.Actors[0].Team || !w.Actors[mate].Alive || DemoHooks.Benched(w, mate)) mate++;
            for (int i = 1; i < w.ActorCount; i++) if (i != mate) w.Actors[i].Alive = false;
            double hx = w.Map.Hill.X, hz = w.Map.Hill.Z;
            void Beside(int id, double dz)
            {
                w.X[id] = w.PrevX[id] = (float)(hx + 2);
                w.Z[id] = w.PrevZ[id] = (float)(hz + dz);
                w.Actors[id].StandUp = 0;
                w.Actors[id].SpawnProtect = 0;
                w.Actors[id].Hp = w.Actors[id].MaxHp;
            }
            Beside(0, -0.6);
            Beside(mate, 0.6);
            Stomp(w, hx, hz);
            Kaiju k = w.Kaiju;
            k.TelegraphIn = 0;
            k.Facing = k.ClawFacing = 0;
            k.ClawX = k.X;
            k.ClawZ = k.Z;
            k.MeleeTargetId = mate;
            k.MeleeWindupIn = 1;
            w.Demo.Fair.Left[0] = 10;
            w.Actors[mate].HitStunTicks = 3;   // it stays where it is
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.Less(w.Actors[mate].Hp, w.Actors[mate].MaxHp, "the claw landed");
            Assert.AreEqual(w.Actors[0].MaxHp, w.Actors[0].Hp, 1e-9, "past him");
            Assert.Greater(w.Demo.Fair.Left[0], 0);
            Stomp(w, hx, hz);
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.Less(w.Actors[0].Hp, w.Actors[0].MaxHp, "the stomp hits him all the same");
            Assert.AreEqual(Durations.RealSeconds(w.Config, 0.6, w.Dur.Pace), w.Demo.Fair.Left[0], "and his time begins anew");
        }

        // ------------------------------------------------------------------ with the fall off the island

        [Test]
        public void WithTheFallOnItThrowsWhoStandsNearTheRimOverItAndTheKaijuHasTheKnockOut()
        {
            foreach (bool on in new[] { false, true })
            {
                World w = Hatched(on, true);
                Put(w, RimX, RimZ + 1.5);
                Stomp(w, RimX, RimZ + 1.9);
                DemoKit.Run(w, 40, DemoKit.Still());
                Actor a = w.Actors[0];
                Assert.AreEqual(!on, a.Alive, "the plain push ends before the rim (EdgeFallTests), the throw does not");
                if (!on) continue;
                Assert.AreEqual(DamageCause.Fall, a.LastCause);
                Assert.AreEqual(Damage.KaijuSource, a.LastAttacker);
            }
        }

        [Test]
        public void WithTheFallOnNobodyGoesOverFromTheMiddleOfTheHill()
        {
            for (int k = 0; k < 8; k++)
            {
                World w = Hatched(true, true);
                double a = k * Math.PI / 4, hx = w.Map.Hill.X, hz = w.Map.Hill.Z;
                Put(w, hx + 2.5 * Math.Cos(a), hz + 2.5 * Math.Sin(a));
                Stomp(w, hx, hz);
                DemoKit.Run(w, 1, DemoKit.Still());
                Assert.Less(w.Actors[0].Hp, w.Actors[0].MaxHp, "it hit him");
                Assert.AreEqual(0, w.Demo.Edge.Over[0], "way " + k);
                DemoKit.Run(w, 30, DemoKit.Still());
                Assert.AreNotEqual(DamageCause.Fall, w.Actors[0].LastCause, "way " + k);
            }
        }
    }
}
