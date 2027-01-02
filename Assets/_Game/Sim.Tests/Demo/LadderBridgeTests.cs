using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Tests.Harness;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>
    /// Can a Builder's ladder or rope bridge come about in a demo match? The sim half of the answer. The sim has them
    /// (BuiltPieces.CastBuild, called for a Builder's ability press in Abilities.AbilitiesSystem), and nothing in the sandbox
    /// rules turns them off: B13Hooks.TakeAbilityPress only takes a Miner's press, the hut being off only moves digging and
    /// placing to the Miner, and BuiltPieces.BuildRefusal asks only class, pieces owned, the spot, the team's biomass and the
    /// world-change gap. THESE TESTS ASSERT MY READING OF THE CODE: if one is red, the reading is wrong, not the game.
    /// The person's tool wheel (the view side) is in Runtime.Tests/Demo/BuilderBeltDemoTests.
    /// </summary>
    public sealed class LadderBridgeTests
    {
        /// <summary>
        /// A spot where a piece of kind can be built from (x, z) toward +x: cells x-1 .. x+3 on rows z-1 .. z+1 are plain floor,
        /// nowhere near the map's edge or the shrine; then cell (x+1, z) is made a Void (bridge) or a Wall (ladder), so a
        /// one-cell run lies between two floor cells. The cell is written raw (no world-change tick), so the gap rule is untouched.
        /// </summary>
        static bool MakeSpot(World w, bool bridge, out int x, out int z)
        {
            MapDef map = w.Map;
            for (z = 3; z < map.Height - 3; z++)
            {
                for (x = 3; x < map.Width - 5; x++)
                {
                    bool ok = true;
                    for (int dz = -1; dz <= 1 && ok; dz++)
                        for (int dx = -1; dx <= 3 && ok; dx++)
                            ok = map.Cells[(z + dz) * map.Width + x + dx] == Cell.Floor;
                    if (!ok) continue;
                    double sx = x + 1.5 - map.Shrine.X, sz = z + 0.5 - map.Shrine.Z;
                    if (sx * sx + sz * sz <= 8 * 8) continue;
                    map.Cells[z * map.Width + x + 1] = bridge ? Cell.Void : Cell.Wall;
                    return true;
                }
            }
            x = z = -1;
            return false;
        }

        /// <summary>A demo match with the other fighters sent away, the player a Builder, with biomass to spare and no recent
        /// change to the ground.</summary>
        static World PlayerBuilder()
        {
            World w = DemoKit.Sandbox(cls: ClassId.Builder);
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.ClearOtherBots));
            DemoKit.Run(w, 1, DemoKit.Still());
            DepthKit.Become(w, 0, ClassId.Builder);
            w.Builder.Spent[(int)w.Actors[0].Team] -= 10;   // ten biomass more in the bank than the start gives
            return w;
        }

        /// <summary>The person stands at (x, z), ready to press: ability ready, not stunned, no recent change to the ground.
        /// BuiltPieces.Plan reads the actor's own cell, so BuildRefusal means nothing before this.</summary>
        static void Stand(World w, int x, int z)
        {
            DepthKit.Put(w, 0, x + 0.5, z + 0.5);
            Actor a = w.Actors[0];
            a.AbilityCd = 0;
            a.HitStunTicks = 0;
            w.WallChangeTick = w.Tick - 100000;
        }

        /// <summary>The person presses the ability toward +x, standing at (x, z); true when a piece of that kind was laid.</summary>
        static bool PressToward(World w, int x, int z, bool bridge)
        {
            Stand(w, x, z);
            int ladders = w.Builder.Stats.Ladders, bridges = w.Builder.Stats.Bridges;
            InputFrame f = DemoKit.Still();
            f.Ability = true;
            f.AimX = x + 0.5 + 3;
            f.AimZ = z + 0.5;
            DemoKit.Run(w, 1, f);
            bool laid = w.Map.Cells[z * w.Map.Width + x + 1] == Cell.Bridge;
            return laid && (bridge ? w.Builder.Stats.Bridges == bridges + 1 : w.Builder.Stats.Ladders == ladders + 1);
        }

        /// <summary>My reading: a person playing the Builder in a demo match lays a rope bridge with his ability press over a gap.
        /// If red, the reading is wrong, not the game.</summary>
        [Test]
        public void APersonBuilderInADemoMatchLaysABridgeOverAGap()
        {
            World w = PlayerBuilder();
            Assert.IsTrue(DemoHooks.On(w));
            Assert.IsTrue(MakeSpot(w, true, out int x, out int z), "a floor spot to make a one-cell gap in");
            Stand(w, x, z);   // on the spot first, as the computer test does: the plan is read from where he stands
            Assert.AreEqual(0, BuiltPieces.BuildRefusal(w, 0, 1, 0), "the sim's own test accepts the bridge (refusal code 0)");
            Assert.IsTrue(PressToward(w, x, z, true), "one ability press laid a bridge");
        }

        /// <summary>My reading: a person playing the Builder in a demo match lays a ladder with his ability press against a cliff cell
        /// (in the sim; the view's tool wheel also drops a ladder press that saves fewer than 4 steps, see BuilderBeltDemoTests).
        /// If red, the reading is wrong, not the game.</summary>
        [Test]
        public void APersonBuilderInADemoMatchLaysALadderAgainstAWall()
        {
            World w = PlayerBuilder();
            Assert.IsTrue(MakeSpot(w, false, out int x, out int z), "a floor spot to stand a one-cell wall in");
            Stand(w, x, z);   // on the spot first, as the computer test does: the plan is read from where he stands
            Assert.AreEqual(0, BuiltPieces.BuildRefusal(w, 0, 1, 0), "the sim's own test accepts the ladder (refusal code 0)");
            Assert.IsTrue(PressToward(w, x, z, false), "one ability press laid a ladder");
        }

        /// <summary>My reading: nothing in a demo match forbids a computer Builder a ladder or a bridge. It asks the same test the
        /// person's press does (BotFsm.DecideBuilder -> BuiltPieces.BuildRefusal), the wall rule only goes first when it has a wall
        /// to put up (BotBuild.DecideBuilder returns false otherwise, BotFsm.cs:351), and no demo hook clears its ability press.
        /// Whether a computer Builder MEETS a gap or cliff that shortens its way in a real match cannot be settled on paper: the
        /// second half only prints how many pieces computer players laid in 90 s of a normal demo match. If red, the reading is wrong.</summary>
        [Test]
        public void NothingInADemoMatchForbidsAComputerBuilderALadderOrABridge()
        {
            World w = DemoKit.Sandbox();
            int bot = w.ActorCount / 2;   // the first enemy slot: a computer player
            DepthKit.Become(w, bot, ClassId.Builder);
            w.Builder.Spent[(int)w.Actors[bot].Team] -= 10;
            w.WallChangeTick = w.Tick - 100000;
            Assert.IsTrue(MakeSpot(w, true, out int x, out int z));
            DepthKit.Put(w, bot, x + 0.5, z + 0.5);
            Assert.AreEqual(0, BuiltPieces.BuildRefusal(w, bot, 1, 0), "a computer Builder at a gap: the bridge is accepted");
            Assert.GreaterOrEqual(w.Config.Abilities.BuilderPieces.MaxActivePerBuilder, 1.0, "pieces are allowed at all");
            Assert.Greater(w.Config.Bots.Easy.AbilityChance, 0.0, "an Easy computer player uses its ability at times");

            World m = DemoKit.Sandbox(seed: 99);
            int builders = 0;
            for (int i = 0; i < m.ActorCount; i++) if (m.Actors[i].Alive && m.Actors[i].Cls == ClassId.Builder) builders++;
            DemoKit.Run(m, 90 * 30);
            TestContext.WriteLine("demo match, 90 s, seed 99: living Builders at the start " + builders + "; ladders "
                + m.Builder.Stats.Ladders + ", bridges " + m.Builder.Stats.Bridges + ", refused " + m.Builder.Stats.Refused);
        }
    }
}
