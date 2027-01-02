using CriticalMass.Runtime.Input;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>
    /// Can a PERSON playing the Builder in a demo match reach the ladder and the bridge? The view half (the Builder's tool wheel,
    /// BuilderToolbelt; the sim half is Sim.Tests/Demo/LadderBridgeTests). In a sandbox match the number keys change class, so
    /// the wheel (mouse wheel, R / I, the left bumper: HumanInputSource.ReadDevices) is the only way to pick a tool; LADDER and
    /// BRIDGE are always on the wheel (BuilderToolbelt.Available), and the use press (F, or K / right mouse, the ability keys that
    /// the demo's throw leaves alone) becomes the sim's ability press. THESE TESTS ASSERT MY READING OF THE CODE: if one is
    /// red, the reading is wrong, not the game.
    /// </summary>
    public sealed class BuilderBeltDemoTests
    {
        static World DemoWorld()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions
            {
                Seed = 4242, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Builder, Config = cfg,
            });
            Actor a = w.Actors[0];
            a.Cls = ClassId.Builder;
            a.MaxHp = w.Config.Class(ClassId.Builder).MaxHp;
            a.Hp = a.MaxHp;
            a.Alive = true;
            a.StandUp = 0;
            a.AbilityCd = 0;
            a.HitStunTicks = 0;
            w.Builder.Spent[(int)a.Team] -= 10;
            w.WallChangeTick = w.Tick - 100000;
            return w;
        }

        /// <summary>Stands the player at a floor spot and makes the next cell toward +x a Void (gap) or a Wall (one cliff cell).</summary>
        static bool MakeSpot(World w, bool gap, out int x, out int z)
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
                    map.Cells[z * map.Width + x + 1] = gap ? Cell.Void : Cell.Wall;
                    w.X[0] = w.PrevX[0] = x + 0.5;
                    w.Z[0] = w.PrevZ[0] = z + 0.5;
                    return true;
                }
            }
            x = z = -1;
            return false;
        }

        /// <summary>Steps the wheel forward (one press per call, as the mouse wheel does) until tool t is selected.</summary>
        static bool WheelTo(BuilderToolbelt belt, World w, BuilderTool t, InputFrame o)
        {
            for (int n = 0; n <= BuilderToolbelt.Count && belt.Selected != t; n++)
                belt.Step(w, 0, n > 0, 1, -1, false, false, double.NaN, double.NaN, o);
            return belt.Selected == t;
        }

        /// <summary>My reading: in a demo match the Builder has the walls and not dig / place (the hut is off, so those are the
        /// Miner's), and LADDER and BRIDGE are on his wheel. If red, the reading is wrong, not the game.</summary>
        [Test]
        public void TheDemoBuildersWheelHasTheLadderAndTheBridge()
        {
            World w = DemoWorld();
            Assert.IsTrue(DemoHooks.On(w));
            BuilderToolbelt.Rules(w, 0, out bool walls, out bool terrain, out bool tall);
            Assert.IsTrue(walls, "the wall pieces are his");
            Assert.IsFalse(terrain, "dig and place are the Miner's in a demo match");
            Assert.IsTrue(BuilderToolbelt.Available(BuilderTool.Ladder, walls, terrain, tall));
            Assert.IsTrue(BuilderToolbelt.Available(BuilderTool.Bridge, walls, terrain, tall));
            var o = SimInput.EmptyInput();
            var belt = new BuilderToolbelt();
            Assert.IsTrue(WheelTo(belt, w, BuilderTool.Ladder, o), "the wheel reaches LADDER");
            Assert.IsTrue(WheelTo(belt, w, BuilderTool.Bridge, o), "the wheel reaches BRIDGE");
        }

        /// <summary>My reading: with BRIDGE on the wheel, facing a gap, one use press becomes the sim's ability press aimed along the
        /// gap's axis. If red, the reading is wrong, not the game.</summary>
        [Test]
        public void AUsePressWithTheBridgeFacingAGapBecomesTheAbilityPress()
        {
            World w = DemoWorld();
            Assert.IsTrue(MakeSpot(w, true, out int x, out int z));
            var o = SimInput.EmptyInput();
            var belt = new BuilderToolbelt();
            Assert.IsTrue(WheelTo(belt, w, BuilderTool.Bridge, o));
            belt.Step(w, 0, false, 1, -1, true, true, x + 3.5, z + 0.5, o);
            Assert.IsTrue(o.Ability, "the press went to the sim as the Builder's ability");
            Assert.Greater(o.AimX, w.X[0], "aimed along +x, over the gap");
            Assert.IsFalse(o.Terraform);
        }

        /// <summary>My reading, the narrower thing I am sure of for the ladder: the wheel does NOT send a ladder press that saves
        /// fewer than LadderClimb.MinSavedSteps (4) steps over walking round ("no shortcut here"), as against a single cliff cell
        /// with open ground either side. So a person's ladder needs a cliff long enough that walking round is at least 4 steps
        /// longer; whether the demo map has such a cliff where a Builder goes is for the running game. If red, the reading is wrong.</summary>
        [Test]
        public void ALadderPressAgainstAShortWallIsNotSent()
        {
            World w = DemoWorld();
            Assert.IsTrue(MakeSpot(w, false, out int x, out int z));
            var o = SimInput.EmptyInput();
            var belt = new BuilderToolbelt();
            Assert.IsTrue(WheelTo(belt, w, BuilderTool.Ladder, o));
            Assert.AreEqual(0, BuiltPieces.Plan(w, 0, 1, 0, BuiltPieces.Ladder), "the sim would take it");
            belt.Step(w, 0, false, 1, -1, true, true, x + 3.5, z + 0.5, o);
            Assert.IsFalse(o.Ability, "the wheel keeps back a ladder that is no shortcut");
        }
    }
}
