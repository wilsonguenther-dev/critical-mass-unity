using System;
using CriticalMass.Net;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>A player in a sandbox match is not stopped dead by a wall he runs at a little off straight, goes round a corner he brushes
    /// and jumps the stones round the nest; he never gets into a wall, and nobody else's rules move.</summary>
    [TestFixture]
    public class SlideTests
    {
        const double Deg = Math.PI / 180;

        static World Alone(Action<GameConfig> tweak = null)
        {
            World w = DemoKit.Sandbox(1, ClassId.Warrior, tweak);
            for (int i = 1; i < w.ActorCount; i++) w.Actors[i].Alive = false;
            return w;
        }

        static double Pace(World w) => w.Config.Class(w.Actors[0].Cls).MoveSpeed * SimStep.Dt(w.Config);

        static void Put(World w, double x, double z, double ux, double uz)
        {
            Actor a = w.Actors[0];
            Jump.ClearJump(a);
            a.JumpBuffer = 0;
            a.UnsupportedTicks = 0;
            a.StandUp = 0;
            w.X[0] = w.PrevX[0] = JsMath.F32(x);
            w.Z[0] = w.PrevZ[0] = JsMath.F32(z);
            double v = w.Config.Class(a.Cls).MoveSpeed;
            w.Vx[0] = JsMath.F32(ux * v);
            w.Vz[0] = JsMath.F32(uz * v);
        }

        /// <summary>Walks n ticks with (ux, uz) held: the longest run of ticks at under a third of his pace. Every tick he stands where a
        /// body may stand and has not gone further than one step.</summary>
        static int Walk(World w, double ux, double uz, int n)
        {
            double dt = SimStep.Dt(w.Config), pace = Pace(w);
            int run = 0, worst = 0;
            for (int t = 0; t < n; t++)
            {
                double x = w.X[0], z = w.Z[0];
                w.Inputs[0].MoveX = ux;
                w.Inputs[0].MoveZ = uz;
                w.Tick++;
                Movement.MovementSystem(w, dt);
                double d = Math.Sqrt((w.X[0] - x) * (w.X[0] - x) + (w.Z[0] - z) * (w.Z[0] - z));
                Assert.IsTrue(Collide.FootprintClear(w, 0, w.X[0], w.Z[0]), "inside something at " + w.X[0] + ", " + w.Z[0]);
                if (w.Config.Depth.Demo.Slide.Players) Assert.LessOrEqual(d, pace * 1.02 + 1e-5, "more than a step at " + x + ", " + z);
                run = d < pace / 3 ? run + 1 : 0;
                if (run > worst) worst = run;
            }
            return worst;
        }

        /// <summary>Walks n ticks with (ux, uz) held: does he get nowhere for half a second, less than a quarter of his way? Trembling on the
        /// spot is that too, however fast each single tick is.</summary>
        static bool GetsNowhere(World w, double ux, double uz, int n)
        {
            const int Half = 15;
            var x = new double[n + 1];
            var z = new double[n + 1];
            x[0] = w.X[0];
            z[0] = w.Z[0];
            bool held = false;
            for (int t = 1; t <= n; t++)
            {
                Walk(w, ux, uz, 1);
                x[t] = w.X[0];
                z[t] = w.Z[0];
                if (t >= Half) held |= Math.Sqrt((x[t] - x[t - Half]) * (x[t] - x[t - Half]) + (z[t] - z[t - Half]) * (z[t] - z[t - Half])) < 0.25 * Half * Pace(w);
            }
            return held;
        }

        /// <summary>The hill's ring: every outer face of every wall cell, run at from 15 to 60 degrees off straight. slanting: those that go at
        /// least 35 degrees off straight at the round wall as it is drawn.</summary>
        static void HillRing(World w, out int runs, out int stops, out int slanting)
        {
            runs = stops = slanting = 0;
            MapDef m = w.Map;
            double r = Collide.ActorRadius(w, 0);
            int[,] side = { { 1, 0 }, { -1, 0 }, { 0, 1 }, { 0, -1 } };
            for (int cz = 28; cz < 52; cz++)
                for (int cx = 44; cx < 68; cx++)
                {
                    byte c = m.Cells[cz * m.Width + cx];
                    if (c != Cell.Wall && c != Cell.BreakableIntact) continue;
                    for (int s = 0; s < 4; s++)
                    {
                        int nx = side[s, 0], nz = side[s, 1];
                        if (!MapGrid.IsWalkable(m, cx + nx, cz + nz)) continue;
                        for (int deg = -60; deg <= 60; deg += 15)
                        {
                            if (deg == 0) continue;
                            double a = deg * Deg, ux = -nx * Math.Cos(a) + nz * Math.Sin(a), uz = -nx * Math.Sin(a) - nz * Math.Cos(a);
                            double x = cx + 0.5 + nx * (0.5 + r + 0.01) - ux * 0.6, z = cz + 0.5 + nz * (0.5 + r + 0.01) - uz * 0.6;
                            if (!Collide.FootprintClear(w, 0, x, z)) continue;
                            Put(w, x, z, ux, uz);
                            runs++;
                            if (!GetsNowhere(w, ux, uz, 45)) continue;
                            stops++;
                            double ox = w.X[0] - 56, oz = w.Z[0] - 40;
                            if (Math.Abs(ox * ux + oz * uz) < Math.Cos(35 * Deg) * Math.Sqrt(ox * ox + oz * oz)) slanting++;
                        }
                    }
                }
        }

        [Test]
        public void AtTheHillsWallsAPlayerIsHardlyEverStopped()
        {
            HillRing(Alone(c => c.Depth.Demo.Slide.Players = false), out int runs, out int before, out int slantingBefore);
            HillRing(Alone(), out int again, out int after, out int slanting);
            TestContext.WriteLine("runs " + runs + ", nowhere for half a second: before " + before + ", now " + after + "; 35 degrees and more off the round wall: before " + slantingBefore + ", now " + slanting);
            Assert.AreEqual(runs, again);
            Assert.Greater(before, runs / 3, "the measure sees the old fault");
            // What is left is straight at the round wall as it is drawn, or nearly.
            Assert.Less(after * 3, before * 2);
            Assert.Less(slanting * 5, slantingBefore);
        }

        /// <summary>Places on the map where a held key left him standing although there was a way round within a step: all eight directions of
        /// the keys from a little field round each. (x, z) and the direction that held him, in degrees from +x to +z.</summary>
        [TestCase(58.25, 28.55, 90, TestName = "the foot of the hill's gate tower")]
        [TestCase(33.55, 53.05, 0, TestName = "beside the bridge at the bulb island")]
        [TestCase(78.45, 53.05, 180, TestName = "beside the bridge across from it")]
        [TestCase(18.55, 39.0, 0, TestName = "a bridge's mouth in the west")]
        [TestCase(93.45, 39.0, 180, TestName = "a bridge's mouth in the east")]
        [TestCase(46.45, 13.0, 180, TestName = "the egg island's bridge, west")]
        [TestCase(65.55, 13.0, 0, TestName = "the egg island's bridge, east")]
        [TestCase(46.45, 29.08, 180, TestName = "the hill island's bridge")]
        [TestCase(46.45, 51.45, 180, TestName = "the hill island's other bridge")]
        [TestCase(54.55, 7.25, 0, TestName = "the egg's west stones")]
        [TestCase(55.25, 9.45, 270, TestName = "the egg's front stones")]
        [TestCase(54.55, 13.45, 270, TestName = "the stones before the egg")]
        public void WhereThereIsAWayRoundHeIsNotHeld(double x, double z, int deg)
        {
            World w = Alone();
            double ux = Math.Round(Math.Cos(deg * Deg), 12), uz = Math.Round(Math.Sin(deg * Deg), 12), pace = Pace(w);
            int runs = 0;
            for (double side = -0.1; side <= 0.11; side += 0.05)
                for (double back = 0.1; back <= 1.3; back += 0.3)
                {
                    double x0 = x - uz * side - ux * back, z0 = z + ux * side - uz * back;
                    if (!Collide.FootprintClear(w, 0, x0, z0)) continue;
                    Put(w, x0, z0, ux, uz);
                    runs++;
                    Walk(w, ux, uz, 60);
                    double on = (w.X[0] - x0) * ux + (w.Z[0] - z0) * uz;
                    Assert.Greater(on, back + 0.5, "held at " + w.X[0] + ", " + w.Z[0]);
                }
            Assert.Greater(runs, 5);
        }

        /// <summary>A post of one square in the open, run at with any part of the body, straight or slanting.</summary>
        [Test]
        public void APostNeverHoldsHim([Values(-20, -5, 0, 5, 20)] int deg)
        {
            World w = Alone();
            w.Map.Cells[33 * w.Map.Width + 9] = Cell.Wall;
            double ux = Math.Sin(deg * Deg), uz = -Math.Cos(deg * Deg);
            for (double at = -0.9; at <= 0.91; at += 0.1)
            {
                Put(w, 9.5 + at - ux * 1.2, 34.46 + 1.2, ux, uz);
                Assert.LessOrEqual(Walk(w, ux, uz, 60), 15, "met " + at + " u beside its middle");
                Assert.Less(w.Z[0], 32.6, "past it, met " + at + " u beside its middle");
            }
        }

        [Test]
        public void StraightAtALongWallHeStops()
        {
            World w = Alone();
            for (int x = 2; x < 16; x++) w.Map.Cells[33 * w.Map.Width + x] = Cell.Wall;
            Put(w, 9, 35, 0, -1);
            Walk(w, 0, -1, 60);
            Assert.AreEqual(9, w.X[0], 0.01);
            Assert.AreEqual(34.45, w.Z[0], 0.02);
        }

        [TestCase(10, 0.25)]
        [TestCase(15, 0.5)]
        [TestCase(30, 0.6)]
        [TestCase(45, 0.85)]
        public void OffStraightHeSlidesTheWayHeLeans(int deg, double least)
        {
            World w = Alone();
            for (int x = 2; x < 16; x++) w.Map.Cells[33 * w.Map.Width + x] = Cell.Wall;
            double ux = Math.Sin(deg * Deg), uz = -Math.Cos(deg * Deg);
            Put(w, 5, 34.46, ux, uz);
            Walk(w, ux, uz, 30);
            Assert.Greater(w.X[0] - 5, least * 30 * Pace(w));
            Assert.Greater(w.Z[0], 34.4);
        }

        [Test]
        public void ACornerHeBrushesLetsHimRoundEvenLeaningTheOtherWay([Values(-15, 0, 15)] int deg, [Values(0.1, 0.3, 0.5)] double overlap)
        {
            World w = Alone();
            for (int x = 2; x < 9; x++) w.Map.Cells[33 * w.Map.Width + x] = Cell.Wall;   // its open corner at x = 9
            double ux = Math.Sin(deg * Deg), uz = -Math.Cos(deg * Deg);
            Put(w, 9 + 0.45 - overlap, 34.46, ux, uz);
            Assert.LessOrEqual(Walk(w, ux, uz, 45), 15);
            Assert.Less(w.Z[0], 32.6, "past the wall");
        }

        [Test]
        public void NobodyGetsThroughAWallOneCellThick([Values(0, 5, 20, 45, 70)] int deg)
        {
            World w = Alone();
            for (int x = 0; x < 20; x++) w.Map.Cells[33 * w.Map.Width + x] = Cell.Wall;
            double ux = Math.Sin(deg * Deg), uz = -Math.Cos(deg * Deg);
            Put(w, 3, 35, ux, uz);
            Walk(w, ux, uz, 120);
            Assert.Greater(w.Z[0], 34.4);
        }

        [Test]
        public void ALedgeHeCanClimbIsStillClimbed([Values(0, 10, 20)] int deg)
        {
            World w = Alone();
            for (int z = 31; z < 34; z++) for (int x = 6; x < 13; x++) w.Map.Lift[z * w.Map.Width + x] = 2;
            double ux = Math.Sin(deg * Deg), uz = -Math.Cos(deg * Deg);
            Put(w, 9, 34.46, ux, uz);
            Walk(w, ux, uz, 40);
            Assert.Less(w.Z[0], 34, "up on it");
        }

        /// <summary>From outside and from inside, pushing at the stones, empty-handed and loaded.</summary>
        [Test]
        public void AJumpGoesOverTheStonesRoundTheNestAndNeverLandsOnThem([Values(1.0, 0.6)] double load)
        {
            World w = Alone();
            MapDef m = w.Map;
            double dt = SimStep.Dt(w.Config), r = Collide.ActorRadius(w, 0);
            int tries = 0, over = 0;
            for (int k = 0; k < 48; k++)
            {
                double a = (5 + 170.0 * k / 47) * Deg, ox = Math.Cos(a), oz = Math.Sin(a);
                foreach (int way in new[] { -1, 1 })   // in, out
                {
                    double ux = ox * way, uz = oz * way, x = 56 - ux * 8, z = 8 - uz * 8;
                    if (way > 0) { x = 56 + ox * 2.6; z = 8 + oz * 2.6; }
                    else { x = 56 + ox * 7; z = 8 + oz * 7; }
                    if (!Collide.FootprintClear(w, 0, x, z)) continue;
                    while (Collide.FootprintClear(w, 0, x + ux * 0.05, z + uz * 0.05) && Math.Abs(Math.Sqrt((x - 56) * (x - 56) + (z - 8) * (z - 8)) - 4.5) < 3) { x += ux * 0.05; z += uz * 0.05; }
                    if (!DemoHooks.StonesBetween(w, x, z, x + ux, z + uz)) continue;   // the open way in
                    Put(w, x, z, ux * load, uz * load);
                    tries++;
                    if (!Jump.StartJump(w, 0, dt)) continue;
                    double fx = w.X[0], fz = w.Z[0];
                    while (w.Actors[0].AirLen > 0) Movement.MovementSystem(w, dt);
                    Assert.IsTrue(Collide.FootprintClear(w, 0, w.X[0], w.Z[0]));
                    if (DemoHooks.StonesBetween(w, fx, fz, w.X[0], w.Z[0])) over++;
                }
            }
            TestContext.WriteLine("jumps at the stones " + tries + ", over " + over);
            Assert.Greater(tries, 40);
            Assert.GreaterOrEqual(over, tries * 0.95);
        }

        /// <summary>A slanting bridge is crossed with the stick up to 60 degrees off its line, as in a normal match: there the rail leads, not this rule.</summary>
        [Test]
        public void ASlantingBridgeIsStillCrossedAtAnAngle([Values(-60, -45, 0, 45, 60)] int deg)
        {
            World w = Alone();
            foreach (BridgeSpan s in BridgeSpans.Diagonal)
                foreach (int way in new[] { 1, -1 })
                {
                    double c = Math.Cos(deg * Deg) * way, n = Math.Sin(deg * Deg) * way, ux = s.Ux * c - s.Uz * n, uz = s.Uz * c + s.Ux * n, at = way > 0 ? 1 : s.Len - 1;
                    Put(w, s.X0 + s.Ux * at, s.Z0 + s.Uz * at, ux, uz);
                    bool over = false;
                    for (int t = 0; t < 40 && !over; t++)
                    {
                        Walk(w, ux, uz, 10);
                        double along = BridgeSpans.Along(s, w.X[0], w.Z[0]);
                        over = way > 0 ? along > s.Len - 1 : along < 1;
                    }
                    Assert.IsTrue(over, "bridge from " + s.X0 + ", " + s.Z0 + " way " + way + ": held up at " + w.X[0] + ", " + w.Z[0]);
                }
        }

        [Test]
        public void TheHillsWallIsNotJumped()
        {
            World w = Alone();
            Assert.IsFalse(DemoHooks.JumpsStone(w, 46, 36));
            Assert.IsFalse(DemoHooks.JumpsStone(w, 55, 8), "the egg's own stone");
            Assert.IsTrue(DemoHooks.JumpsStone(w, 54, 12));
        }

        [Test]
        public void OutsideASandboxMatchNothingMoves()
        {
            World w = DemoKit.Normal();
            Assert.IsFalse(DemoHooks.SlidesRound(w, 0));
            Assert.IsFalse(DemoHooks.JumpsStone(w, 54, 12));
            GameConfig off = GameConfig.CreateDefault(), other = GameConfig.CreateDefault();
            other.Depth.Demo.On = off.Depth.Demo.On = true;
            other.Depth.Demo.Slide.Keep = 0.5;
            Assert.AreEqual(ConfigHash.Of(off), ConfigHash.Of(other), "its numbers are not in the fingerprint while it is off");
            other.Depth.Demo.Slide.Players = true;
            Assert.AreNotEqual(ConfigHash.Of(off), ConfigHash.Of(other));
        }

        [Test]
        public void ComputerPlayersWalkAsBefore()
        {
            World w = DemoKit.Sandbox();
            Assert.IsTrue(DemoHooks.SlidesRound(w, 0) || Bots.BotBrain.ActorZeroOnAutopilot(w));
            for (int i = 1; i < w.ActorCount; i++) if (!w.Actors[i].IsHuman) Assert.IsFalse(DemoHooks.SlidesRound(w, i));
        }
    }
}
