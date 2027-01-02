using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The rule behind -tallWalls (DemoConfig.TallWalls). Off in every match until the owners and their client say yes.</summary>
    public sealed class TallWallsTests
    {
        const int Cx = 15, Cz = 42;   // open ground south of the base

        static World Match(System.Action<TallWallsDemoConfig> set) => DemoKit.Sandbox(77, ClassId.Builder, c =>
        {
            c.Depth.Demo.Bots.Play(BotMix.Balanced);
            set(c.Depth.Demo.TallWalls);
        });

        /// <summary>A whole match with computer Builders in it: with the switch off the rule's numbers change nothing and are in no fingerprint.</summary>
        [Test]
        public void OffIsTheOldMatchBitForBit()
        {
            Assert.IsFalse(new DemoConfig().TallWalls.On);
            Assert.IsFalse(DemoKit.Sandbox().Config.Depth.Demo.TallWalls.On);
            World a = Match(c => { }), b = Match(c => { c.RaiseReach = 9; c.BotTallMost = 5; c.BotRaiseEnemyRange = 40; c.BotBreakCells = 1; c.PocketCells = 99; });
            Assert.AreEqual(ConfigHash.Of(a.Config), ConfigHash.Of(b.Config));
            Assert.AreNotEqual(ConfigHash.Of(a.Config), ConfigHash.Of(Match(c => c.On = true).Config), "on: both sides of a match must agree on it");
            for (int t = 0; t < 300; t++)
            {
                DemoKit.Run(a, 30);
                DemoKit.Run(b, 30);
                Assert.AreEqual(StateHash.Of(a), StateHash.Of(b), "second " + t);
            }
        }

        static World Yard(bool on, ClassId cls = ClassId.Builder)
        {
            World w = DemoKit.Sandbox(7, cls, c => c.Depth.Demo.TallWalls.On = on);
            for (int j = 1; j < w.ActorCount; j++) Away(w, j);
            Put(w, 0, 13.2, Cz + 0.5);
            return w;
        }

        static void Away(World w, int j)
        {
            w.Actors[j].Alive = false;
            w.Actors[j].Hp = 0;
            w.Actors[j].RespawnIn = 1e9;
            w.MeatDropped[j] = 1;
        }

        static void Put(World w, int i, double x, double z)
        {
            Actor a = w.Actors[i];
            a.Alive = true;
            a.Hp = a.MaxHp;
            a.SpawnProtect = a.StandUp = 0;
            w.X[i] = w.PrevX[i] = x;
            w.Z[i] = w.PrevZ[i] = z;
            w.Vx[i] = w.Vz[i] = 0;
        }

        static InputFrame Aim(double x = Cx + 0.5, double z = Cz + 0.5)
        {
            InputFrame f = DemoKit.Still();
            f.AimX = x;
            f.AimZ = z;
            return f;
        }

        static void Press(World w, double x = Cx + 0.5)
        {
            InputFrame f = Aim(x);
            f.Terraform = true;
            DemoKit.Run(w, 1, f);
            DemoKit.Run(w, 40, Aim(x));
        }

        static byte At(World w, int dz = 0) => w.Map.Cells[(Cz + dz) * w.Map.Width + Cx];

        [Test]
        public void TheSecondPressRaisesTheWholeWallForOneMoreWood()
        {
            World w = Yard(true);
            DemoKit.Run(w, 5, Aim());
            int wood = BuilderWalls.Wood(w, TeamId.Azure);
            Press(w);
            for (int d = -1; d <= 1; d++) Assert.AreEqual(Cell.LowWall, At(w, d), "the first press is the one he knows");
            Assert.IsTrue(BuilderWalls.Ghost(w, 0, out int gx, out int gz, out _, out int dz, out int len, out bool tall, out bool ok) && ok);
            Assert.AreEqual(Cx * 1000 + Cz, gx * 1000 + gz);
            Assert.IsTrue(len == 3 && dz == 1 && tall, "the box shows the whole piece");
            Assert.IsTrue(BuilderWalls.GhostStack(w, 0, out int level) && level == 2, "the prompt stays: stack it 2 high");
            Press(w, Cx + 1.3);   // the pointer a little behind the wall still means the wall
            for (int d = -1; d <= 1; d++) Assert.AreEqual(Cell.Barricade, At(w, d), "all of it is tall");
            Assert.AreEqual(wood - 2, BuilderWalls.Wood(w, TeamId.Azure));
            int cells = 0;
            for (int s = 0; s < w.Barricades.Length; s++)
                if (BuilderWalls.SlotKind(w, s) == BuilderWalls.KindTall)
                {
                    cells++;
                    Assert.AreEqual(w.Config.Depth.Build.TallHp, w.Barricades[s].Hp);
                    Assert.AreEqual(w.Config.Depth.Build.TallHp, BuilderWalls.SlotMaxHp(w, s), "cracks and the last blow are counted from here");
                    Assert.Greater(w.Barricades[s].Ttl, 55);
                }
            Assert.AreEqual(3, cells);
            Assert.AreEqual(TerrainHeight.RefusedTooHigh, BuilderWalls.Refusal(w, 0, Cx + 0.5, Cz + 0.5), "and no higher");
        }

        [Test]
        public void TheSwitchOffLeavesTheSecondPressAsItWas()
        {
            World w = Yard(false);
            DemoKit.Run(w, 5, Aim());
            Press(w);
            Press(w);
            Assert.AreEqual(Cell.LowWall, At(w, 1));
            Assert.AreEqual(2, w.Map.Lift[Cz * w.Map.Width + Cx]);
        }

        static double RunAndJump(World w, int ticks)
        {
            InputFrame f = Aim();
            f.MoveX = 1;
            for (int t = 0; t < ticks; t++)
            {
                f.Jump = t % 20 == 10;
                f.JumpHeld = t % 20 >= 10;
                DemoKit.Run(w, 1, f);
            }
            return w.X[0];
        }

        [Test]
        public void AJumpClearsTheShortWallAndOnlyHisOwnSidesTallOne()
        {
            World low = Yard(true), high = Yard(true), own = Yard(true);
            foreach (World w in new[] { low, high, own })
            {
                DemoKit.Run(w, 5, Aim());
                Press(w);
                if (w != low) Press(w);
                if (w != own) foreach (Barricade b in w.Barricades) if (b.Active) b.Team = TeamId.Crimson;
            }
            Assert.Greater(RunAndJump(low, 70), Cx + 1);
            Assert.Less(RunAndJump(high, 70), Cx, "the other side's stops him");
            Assert.Greater(RunAndJump(own, 70), Cx + 1, "his own side's does not: nobody walls in his friends");
        }

        /// <summary>Nobody inside it, but touching it is fine: an enemy pushing against it is when he needs it.</summary>
        [Test]
        public void SomebodyAgainstTheWallDoesNotStopHimSomebodyOnItDoes()
        {
            World w = Yard(true);
            DemoKit.Run(w, 5, Aim());
            Press(w);
            int e = -1;
            for (int j = 1; j < w.ActorCount; j++) if (w.Actors[j].Team != w.Actors[0].Team) { e = j; break; }
            double r = w.Config.Class(w.Actors[e].Cls).Radius;
            Put(w, e, Cx + 1 + r, Cz + 0.5);
            Assert.AreEqual(0, BuilderWalls.Refusal(w, 0, Cx + 0.5, Cz + 0.5));
            Put(w, e, Cx + 0.9, Cz + 0.5);
            Assert.AreEqual(TerrainHeight.RefusedSomeone, BuilderWalls.Refusal(w, 0, Cx + 0.5, Cz + 0.5));
        }

        /// <summary>Everywhere on the island: whatever piece goes up, everybody who could walk or jump to the hill still can.</summary>
        [Test]
        public void NoTallWallClosesAWay()
        {
            World w = Yard(true);
            MapDef m = w.Map;
            BuildConfig b = w.Config.Depth.Build;
            int up = 0, no = 0;
            for (int z = 4; z < m.Height - 4; z += 2)
                for (int x = 4; x < m.Width - 4; x += 2)
                    for (int axis = 0; axis < 2; axis++)
                    {
                        Put(w, 0, x + 0.5 - (axis == 0 ? 2 : 0), z + 0.5 - (axis == 1 ? 2 : 0));
                        w.Walls.ReadyTick[0] = 0;
                        w.Walls.Credit[0] = 9;
                        bool could = DemoHooks.ReachesHill(w, w.X[0], w.Z[0]);
                        if (BuilderWalls.Build(w, 0, x + 0.5, z + 0.5) != BuilderWalls.Built) continue;
                        w.Walls.ReadyTick[0] = 0;
                        if (BuilderWalls.Build(w, 0, x + 0.5, z + 0.5) == BuilderWalls.Built)
                        {
                            up++;
                            Assert.GreaterOrEqual(System.Math.Sqrt((x + 0.5 - m.Hill.X) * (x + 0.5 - m.Hill.X) + (z + 0.5 - m.Hill.Z) * (z + 0.5 - m.Hill.Z)), b.HillKeepout);
                            if (could) Assert.IsTrue(DemoHooks.ReachesHill(w, w.X[0], w.Z[0]), "he is shut in at " + x + "," + z);
                        }
                        else no++;
                        foreach (Barricade k in w.Barricades) if (k.Active) { Barricades.RemoveBarricade(w, System.Array.IndexOf(w.Barricades, k), Barricades.BarricadeExpired); }
                        DemoKit.Run(w, 1, DemoKit.Still());
                    }
            System.Console.WriteLine("raised " + up + ", refused " + no);
            Assert.Greater(up, 200);
        }

        /// <summary>A computer enemy on its way to the hill: round the wall, never standing before it; on the far side within a few seconds.</summary>
        [TestCase(0), TestCase(1), TestCase(2), TestCase(3)]
        public void AComputerEnemyIsNotHeldByATallWallOnOpenGround(int which)
        {
            World w = Yard(true);
            DemoKit.Run(w, 5, Aim());
            Press(w);
            Press(w);
            int e = -1;
            for (int j = 1, k = 0; j < w.ActorCount; j++) if (w.Actors[j].Team != w.Actors[0].Team && k++ == which) { e = j; break; }
            Put(w, 0, Cx - 9, Cz + 0.5);
            Put(w, e, Cx - 2.5, Cz + 0.5);   // the hill is east of the wall
            int t = 0;
            for (; t < 300 && w.X[e] < Cx + 1.5; t++)
            {
                w.Actors[0].Hp = w.Actors[0].MaxHp;
                DemoKit.Run(w, 1, Aim());
            }
            Assert.Less(t, 120, "round it or through it");
        }

        /// <summary>The same enemy where there is no way round within sight: he strikes it until it falls and walks on.</summary>
        [TestCase(0), TestCase(1), TestCase(2), TestCase(3)]
        public void WithNoWayRoundAComputerEnemyBreaksIt(int which)
        {
            World w = Yard(true);
            DemoKit.Run(w, 5, Aim());
            Press(w);
            Press(w);
            Assert.AreEqual(Cell.Barricade, At(w));
            // the passage comes after the wall: across a standing one the rule refuses the second press
            for (int x = Cx - 5; x <= Cx + 1; x++) { Solid(w, x, Cz - 2); Solid(w, x, Cz + 2); }
            for (int z = Cz - 1; z <= Cz + 1; z++) Solid(w, Cx - 5, z);   // a dead end but for the wall
            w.WallVersion++;   // the ways are found anew
            int e = -1;
            for (int j = 1, k = 0; j < w.ActorCount; j++) if (w.Actors[j].Team != w.Actors[0].Team && k++ == which) { e = j; break; }
            Away(w, 0);
            Put(w, e, Cx - 2.5, Cz + 0.5);
            int t = 0;
            for (; t < 450 && w.X[e] < Cx + 1.5; t++)
            {
                DemoKit.Run(w, 1, Aim());
            }
            System.Console.WriteLine("through: " + w.Actors[e].Cls + " " + t / 30.0 + " s");
            Assert.Less(t, 300, "he stands before it");
        }

        static void Solid(World w, int x, int z) => w.Map.Cells[z * w.Map.Width + x] = Cell.Wall;

        [Test]
        public void TheComputerBuilderRaisesHisWallOnlyWhileSomebodyComesAtIt()
        {
            World w = Match(c => c.On = true);
            int tall = 0, most = 0, raised = 0;
            for (int t = 0; t < 230 * 30; t++)
            {
                int from = w.EventHead;
                DemoKit.Run(w, 1);
                for (int k = from; k < w.EventHead; k++)
                {
                    SimEvent v = w.Events[k % World.EventCapacity];
                    if (v.Type == SimEventType.Terraform && (int)v.Value == Terraform.Placed && w.Actors[v.A].Cls == ClassId.Builder) raised++;
                }
                var owners = new System.Collections.Generic.HashSet<int>();
                tall = 0;
                for (int s = 0; s < w.Barricades.Length; s++)
                    if (BuilderWalls.SlotKind(w, s) == BuilderWalls.KindTall && w.Barricades[s].Owner != 0) { tall++; owners.Add(w.Barricades[s].Owner); }
                most = System.Math.Max(most, owners.Count == 0 ? 0 : tall / owners.Count);
            }
            System.Console.WriteLine("raised " + raised);
            Assert.LessOrEqual(most, 3, "one piece each");
        }
    }
}
