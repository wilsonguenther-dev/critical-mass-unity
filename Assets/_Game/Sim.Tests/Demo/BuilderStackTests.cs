using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>
    /// The Builder stacks in a sandbox match, with his block and with his wall on the same spot, up to three high; a ladder takes
    /// him to the top; and the Miner still digs and places, because the hut stays off.
    /// </summary>
    public sealed class BuilderStackTests
    {
        const int Cx = 15, Cz = 42;   // open ground south of the base

        static World Yard(System.Action<GameConfig> tweak = null)
        {
            World w = DemoKit.Sandbox(7, ClassId.Builder, tweak);
            Put(w, 13.2, Cz + 0.5);
            return w;
        }

        static void Put(World w, double x, double z)
        {
            w.X[0] = w.PrevX[0] = x;
            w.Z[0] = w.PrevZ[0] = z;
        }

        static InputFrame Aim()
        {
            InputFrame f = DemoKit.Still();
            f.AimX = Cx + 0.5;
            f.AimZ = Cz + 0.5;
            return f;
        }

        static void Wait(World w, int ticks = 40) => DemoKit.Run(w, ticks, Aim());

        static void Press(World w)
        {
            InputFrame f = Aim();
            f.Terraform = true;
            DemoKit.Run(w, 1, f);
            Wait(w);
        }

        static void Switch(World w)
        {
            InputFrame f = Aim();
            f.TerraformSwitch = true;
            DemoKit.Run(w, 1, f);
        }

        static int Lift(World w) => w.Map.Lift[Cz * w.Map.Width + Cx];
        static byte At(World w, int cx = Cx) => w.Map.Cells[Cz * w.Map.Width + cx];
        static int Why(World w) => BuilderWalls.Refusal(w, 0, Cx + 0.5, Cz + 0.5);

        [Test]
        public void BlocksGoThreeHighAndTheFourthSaysWhy()
        {
            World w = Yard();
            Assert.AreEqual(ClassId.Miner, Terraform.OwnerClass(w), "digging and placing stay the Miner's");
            Wait(w, 5);
            Switch(w);
            Assert.AreEqual(BuildPiece.Block, BuilderWalls.Piece(w, 0));
            for (int level = 1; level <= 3; level++)
            {
                Assert.AreEqual(0, Why(w), "level " + level);
                Press(w);
                Assert.AreEqual(level, Lift(w));
            }
            Assert.AreEqual(TerrainHeight.RefusedTooHigh, Why(w));
            Assert.AreEqual("TOO HIGH - 3 MAX", BuilderWalls.Word(Why(w)));
            Press(w);
            Assert.AreEqual(3, Lift(w));
        }

        [Test]
        public void TheWallKeyOnTheSameSpotStacksToo()
        {
            World w = Yard();
            Wait(w, 5);
            Assert.AreEqual(BuildPiece.Wall, BuilderWalls.Piece(w, 0), "his first tool");
            Press(w);
            Assert.AreEqual(Cell.LowWall, At(w));
            int cells = BuilderWalls.OwnedCells(w, 0), wood = BuilderWalls.Wood(w, TeamId.Azure);
            Assert.AreEqual(0, Why(w), "the second press used to say NO GROUND");
            Assert.IsTrue(BuilderWalls.Ghost(w, 0, out _, out _, out _, out _, out int len, out _, out bool ok) && ok);
            Assert.AreEqual(1, len);
            Assert.IsTrue(BuilderWalls.GhostStack(w, 0, out int level));
            Assert.AreEqual(2, level, "the wall and the block on it");
            Assert.AreEqual(Cell.LowWall, At(w), "asking changes nothing");
            Press(w);
            Assert.AreEqual(Cell.Floor, At(w));
            Assert.AreEqual(2, Lift(w));
            Assert.AreEqual(cells - 1, BuilderWalls.OwnedCells(w, 0), "the rest of the wall stands");
            Assert.AreEqual(wood - 1, BuilderWalls.Wood(w, TeamId.Azure), "one block");
            Press(w);
            Assert.AreEqual(3, Lift(w));
            Assert.AreEqual(TerrainHeight.RefusedTooHigh, Why(w));
            Assert.AreEqual(BuildPiece.Wall, BuilderWalls.Piece(w, 0), "his tool never changes by itself");
        }

        /// <summary>A ladder goes on the side of a stack and carries him to the top.</summary>
        [Test]
        public void ALadderTakesHimToTheTop()
        {
            World w = Yard();
            Wait(w, 5);
            for (int i = 0; i < 3; i++) Press(w);
            Assert.AreEqual(3, Lift(w));
            Put(w, Cx - 0.6, Cz + 0.5);
            Wait(w, 5);
            InputFrame f = Aim();
            f.AimX = w.X[0] + 3;
            f.Ability = true;
            DemoKit.Run(w, 1, f);
            Assert.AreEqual(Cell.Bridge, At(w), "the ladder leans on the stack");
            InputFrame go = DemoKit.Still();
            go.MoveX = 1;
            int top = 0;
            DemoKit.Run(w, 60, go, x => top = System.Math.Max(top, w.Map.Lift[(int)w.Z[0] * w.Map.Width + (int)w.X[0]]));
            Assert.AreEqual(3, top, "he stood on the third level");
        }

        [Test]
        public void HisOwnBodyIsNamedAndOneStepBackIsEnough()
        {
            World w = Yard();
            Put(w, Cx - 0.6, Cz + 0.5);
            Wait(w, 2);
            Switch(w);
            Assert.AreEqual(TerrainHeight.RefusedSomeone, Why(w));
            Assert.IsTrue(DemoHooks.OwnBodyInTheWay(w, 0, Cx, Cz));
            Put(w, 13.9, Cz + 0.5);
            Assert.IsFalse(DemoHooks.OwnBodyInTheWay(w, 0, Cx, Cz));
            Assert.AreEqual(0, Why(w));
        }

        /// <summary>The same rules without the demo switch: a wall on a wall is refused as it always was.</summary>
        [Test]
        public void ANormalMatchIsUntouched()
        {
            World w = Yard(c => c.Depth.Demo.On = false);
            Wait(w, 5);
            Press(w);
            Assert.AreEqual(Cell.LowWall, At(w));
            Assert.AreEqual(BuilderWalls.RefusedGround, Why(w));
            Press(w);
            Assert.AreEqual(Cell.LowWall, At(w));
        }

        /// <summary>The promised moment: the Miner takes the ground away and puts it back.</summary>
        [Test]
        public void TheMinerStillDigsAndPutsBack()
        {
            World w = DemoKit.Sandbox(7, ClassId.Miner);
            Put(w, 13.9, Cz + 0.5);
            Wait(w, 5);
            int before = Lift(w);
            Press(w);
            Assert.AreEqual(before - 1, Lift(w), "dug");
            Switch(w);
            Press(w);
            Assert.AreEqual(before, Lift(w), "and put back");
        }
    }
}
