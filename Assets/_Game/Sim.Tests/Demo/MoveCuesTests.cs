using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>When the screen says "jump over it" the jump really goes over it, and when it says "dash" the dash really carries him on.</summary>
    [TestFixture]
    public class MoveCuesTests
    {
        static World Alone()
        {
            World w = DemoKit.Sandbox(1, ClassId.Warrior);
            for (int i = 1; i < w.ActorCount; i++) w.Actors[i].Alive = false;
            return w;
        }

        static void Run(World w, double x, double z, double ux, double uz)
        {
            Actor a = w.Actors[0];
            Jump.ClearJump(a);
            a.JumpBuffer = a.UnsupportedTicks = 0;
            a.StandUp = 0;
            w.X[0] = w.PrevX[0] = JsMath.F32(x);
            w.Z[0] = w.PrevZ[0] = JsMath.F32(z);
            double v = w.Config.Class(a.Cls).MoveSpeed;
            w.Vx[0] = JsMath.F32(ux * v);
            w.Vz[0] = JsMath.F32(uz * v);
            w.Inputs[0].MoveX = ux;
            w.Inputs[0].MoveZ = uz;
        }

        static void Tick(World w, bool jump = false)
        {
            w.Inputs[0].Jump = jump;
            w.Tick++;
            Movement.MovementSystem(w, SimStep.Dt(w.Config));
        }

        static bool Stone(World w, int cx, int cz) => MapGrid.InBounds(w.Map, cx, cz) && DemoHooks.JumpsStone(w, cx, cz) && !MapGrid.IsWalkable(w.Map, cx, cz);

        /// <summary>Presses jump now and flies to the end: was there something low under his way that he could not have walked over?</summary>
        static bool JumpGoesOver(World w)
        {
            double x = w.X[0], z = w.Z[0];
            Tick(w, true);
            if (w.Actors[0].AirLen <= 0) return false;
            for (int t = 0; t < 60 && w.Actors[0].AirLen > 0; t++) Tick(w);
            double dx = w.X[0] - x, dz = w.Z[0] - z;
            for (int i = 0; i <= 64; i++)
            {
                int cx = JsMath.FloorToInt(x + dx * i / 64), cz = JsMath.FloorToInt(z + dz * i / 64);
                if (Stone(w, cx, cz) || w.Map.Cells[cz * w.Map.Width + cx] == Cell.LowWall) return Collide.FootprintClear(w, 0, w.X[0], w.Z[0]);
            }
            return false;
        }

        [Test]
        public void WhereverItIsSaidAtTheNestTheJumpGoesOverTheStones()
        {
            World w = Alone();
            int said = 0;
            for (int cz = 0; cz < w.Map.Height; cz++)
                for (int cx = 0; cx < w.Map.Width; cx++)
                {
                    if (!Stone(w, cx, cz)) continue;
                    for (int d = 0; d < 16; d++)
                    {
                        double ux = Math.Cos(d * Math.PI / 8), uz = Math.Sin(d * Math.PI / 8);
                        double x = cx + 0.5 - ux * 1.6, z = cz + 0.5 - uz * 1.6;
                        Run(w, x, z, ux, uz);
                        if (!Collide.FootprintClear(w, 0, w.X[0], w.Z[0]) || !MoveCues.JumpHelps(w, 0)) continue;
                        said++;
                        Assert.IsTrue(JumpGoesOver(w), "said at " + x + ", " + z + " towards " + d * 22.5);
                    }
                }
            Assert.Greater(said, 40, "it is said all round the nest");
        }

        /// <summary>An open place with room on both sides, and a short or a tall wall across it.</summary>
        static World AtAWall(byte wall)
        {
            World w = Alone();
            for (int cz = 3; cz < w.Map.Height - 3; cz++)
                for (int cx = 6; cx < w.Map.Width - 6; cx++)
                {
                    bool open = true;
                    for (int dz = -2; dz <= 2 && open; dz++) for (int dx = -5; dx <= 5 && open; dx++) open = w.Map.Cells[(cz + dz) * w.Map.Width + cx + dx] == Cell.Floor;
                    if (!open) continue;
                    for (int dz = -2; dz <= 2; dz++) w.Map.Cells[(cz + dz) * w.Map.Width + cx] = wall;
                    Run(w, cx - 3, cz + 0.5, 1, 0);
                    return w;
                }
            Assert.Fail("no open place on the map");
            return null;
        }

        [Test]
        public void AShortWallIsSaidWhenHeIsAtItAndWhileHePushesAndTheJumpGoesOver()
        {
            World w = AtAWall(Cell.LowWall);
            Assert.IsFalse(MoveCues.JumpHelps(w, 0), "three steps away it is no news");
            int at = -1;
            for (int t = 0; t < 30 && at < 0; t++) { Tick(w); if (MoveCues.JumpHelps(w, 0)) at = t; }
            Assert.GreaterOrEqual(at, 0);
            for (int t = 0; t < 30; t++) { Tick(w); Assert.IsTrue(MoveCues.JumpHelps(w, 0), "he still runs against it, tick " + t); }
            Assert.IsTrue(JumpGoesOver(w));
        }

        [Test]
        public void NothingIsSaidAtATallWallOrToSomebodyWhoStandsOrFlies()
        {
            World w = AtAWall(Cell.Barricade);
            for (int t = 0; t < 40; t++) { Tick(w); Assert.IsFalse(MoveCues.JumpHelps(w, 0), "no jump goes over that"); }
            w = AtAWall(Cell.LowWall);
            for (int t = 0; t < 30; t++) Tick(w);
            w.Inputs[0].MoveX = 0;
            Assert.IsFalse(MoveCues.JumpHelps(w, 0), "he only stands beside it");
            w.Inputs[0].MoveX = 1;
            Tick(w, true);
            Assert.Greater(w.Actors[0].AirLen, 0);
            Assert.IsFalse(MoveCues.JumpHelps(w, 0), "he is over it already");
        }

        [Test]
        public void ADashIsOfferedOnFreeGroundTowardsThePlaceAndCarriesHimOn()
        {
            World w = AtAWall(Cell.Floor);
            double x = w.X[0], z = w.Z[0];
            Assert.IsTrue(MoveCues.DashHelps(w, 0, x + 20, z));
            Assert.IsFalse(MoveCues.DashHelps(w, 0, x - 20, z), "the other way");
            w.Inputs[0].Dodge = true;
            Tick(w);
            w.Inputs[0].Dodge = false;
            Assert.IsTrue(Dodge.Active(w, 0));
            for (int t = 0; t < 15 && Dodge.Active(w, 0); t++) Tick(w);
            Assert.Greater(w.X[0] - x, 2.4);
            Assert.IsFalse(MoveCues.DashHelps(w, 0, x + 20, z), "not before he can dash again");

            w = AtAWall(Cell.Wall);
            Assert.IsFalse(MoveCues.DashHelps(w, 0, w.X[0] + 20, w.Z[0]), "a wall is in the way");
            w = AtAWall(Cell.Floor);
            w.Inputs[0].MoveX = 0;
            Assert.IsFalse(MoveCues.DashHelps(w, 0, w.X[0] + 20, w.Z[0]), "he stands");
        }

        /// <summary>"Shift dash" was offered, and the game answered "No room to dash".</summary>
        [Test]
        public void WhereADashIsOfferedItGoesItsWholeWay()
        {
            World w = Alone();
            int offered = 0, refused = 0;
            for (int cz = 2; cz < w.Map.Height - 2; cz += 2)
                for (int cx = 2; cx < w.Map.Width - 2; cx += 2)
                    for (int d = 0; d < 8; d++)
                        foreach (bool stands in new[] { false, true })
                        {
                            double ux = Math.Cos(d * Math.PI / 4), uz = Math.Sin(d * Math.PI / 4);
                            Run(w, cx + 0.5, cz + 0.5, stands ? 0 : ux, stands ? 0 : uz);
                            w.Actors[0].Facing = d * Math.PI / 4;
                            w.Dodges.Ensure(w);
                            w.Dodges.Start[0] = -1;
                            w.Dodges.Ready[0] = 0;
                            if (!Collide.FootprintClear(w, 0, w.X[0], w.Z[0])) continue;
                            bool said = MoveCues.DashReady(w, 0);
                            w.Inputs[0].Dodge = true;
                            Tick(w);
                            bool whole = Dodge.Active(w, 0) && w.Dodges.Len[0] == w.Config.Depth.Dodge.DashTicks;
                            Assert.AreEqual(whole, said, "at " + cx + ", " + cz + " towards " + d * 45 + (stands ? ", standing" : ""));
                            if (said) offered++;
                            else refused++;
                        }
            Assert.Greater(offered, 1000);
            Assert.Greater(refused, 200, "there are walls on the map");
        }

        /// <summary>In the first 40 seconds of a real match the moment comes, on the way from either base.</summary>
        [Test]
        public void TheFirstWayToTheHillHasAFreeStretch()
        {
            World w = DemoKit.Sandbox(4242, ClassId.Warrior);
            int ticks = 0;
            DemoKit.Run(w, (int)(40 * w.Config.SimHz), null, v => { if (MoveCues.DashHelps(v, 0, v.Map.Hill.X, v.Map.Hill.Z)) ticks++; });
            Assert.Greater(ticks, w.Config.SimHz / 5, "longer than MoveLessons.SureSeconds");
        }

        /// <summary>A jump is named only where one helps. The words came at the base, and no wall was near.</summary>
        [Test]
        public void WhereAJumpIsNamedALowThingIsInFrontOfHim([Values] ClassId cls, [Values(1, 2)] int seed)
        {
            World w = DemoKit.Sandbox(seed, cls, cfg => cfg.Depth.Demo.Bots.Play(BotMix.Balanced));
            DemoKit.Run(w, (int)(120 * w.Config.SimHz), null, v =>
            {
                for (int i = 0; i < v.ActorCount; i++)
                {
                    if (!MoveCues.JumpHelps(v, i)) continue;
                    double near = double.MaxValue, r = Collide.ActorRadius(v, i) + MoveCues.Near + 1.5;
                    int cx = (int)Math.Floor(v.X[i]), cz = (int)Math.Floor(v.Z[i]);
                    for (int z = cz - 4; z <= cz + 4; z++)
                        for (int x = cx - 4; x <= cx + 4; x++)
                        {
                            if (x < 0 || z < 0 || x >= v.Map.Width || z >= v.Map.Height) continue;
                            byte c = v.Map.Cells[z * v.Map.Width + x];
                            if (c != Cell.LowWall && c != Cell.Barricade && !DemoHooks.JumpsStone(v, x, z)) continue;
                            double dx = x + 0.5 - v.X[i], dz = z + 0.5 - v.Z[i];
                            near = Math.Min(near, Math.Sqrt(dx * dx + dz * dz));
                        }
                    Assert.Less(near, r, "fighter " + i + " at " + v.X[i] + ", " + v.Z[i]);
                }
            });
        }

        /// <summary>After the hatch, or when the egg will hatch wild, no bulb and no crystal is offered; who digs there all the same is told that it is for nothing.</summary>
        [Test]
        public void NothingIsOfferedToPickUpOnceNothingEatsIt([Values] bool crystal, [Values] bool wild)
        {
            World w = Alone();
            ResourceNode n = Array.Find(w.Nodes, k => k.Kind == (crystal ? NodeKind.Corruption : NodeKind.Biomass));
            w.X[0] = JsMath.F32(n.X);
            w.Z[0] = JsMath.F32(n.Z + 0.5);
            Assert.AreEqual(crystal ? HandJob.PickUpCrystals : HandJob.PickUpBiomass, DemoAsks.AtHand(w, 0));
            w.Actors[0].GatherNodeId = Array.IndexOf(w.Nodes, n);
            Assert.IsFalse(DemoAsks.DigsForNothing(w, 0), "the egg takes it");
            if (wild) w.Match.BerserkLocked = true; else w.Match.Hatched = true;
            Assert.AreEqual(HandJob.None, DemoAsks.AtHand(w, 0));
            Assert.IsTrue(DemoAsks.DigsForNothing(w, 0));
            w.Actors[0].GatherNodeId = -1;
            Assert.IsFalse(DemoAsks.DigsForNothing(w, 0), "he only walks past");
        }
    }
}
