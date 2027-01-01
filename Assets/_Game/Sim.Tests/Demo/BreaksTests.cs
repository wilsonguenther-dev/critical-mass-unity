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
    /// <summary>The two settings of DemoHooks.Breaks: on in every sandbox match and nowhere else; off they are not there; on, only a person's blows count.</summary>
    public sealed class BreaksTests
    {
        World _w;
        InputFrame[] _f;
        readonly InputFrame _scratch = SimInput.EmptyInput();
        int _cx, _cz, _cell;

        /// <summary>The player alone on open ground, one cell west of (_cx, _cz), which he aims at.</summary>
        void Field(ClassId cls, bool own, bool blocks)
        {
            _w = DemoKit.Sandbox(63, cls, c => { c.Depth.Demo.Breaks.OwnWalls = own; c.Depth.Demo.Breaks.HitBlocks = blocks; });
            for (int j = 1; j < _w.ActorCount; j++) { _w.Actors[j].Alive = false; _w.Actors[j].RespawnIn = 1e9; _w.MeatDropped[j] = 1; }
            _f = new InputFrame[_w.ActorCount];
            for (int j = 0; j < _f.Length; j++) _f[j] = DemoKit.Still();
            for (int z = 10; z < 62; z++)
                for (int x = 6; x < 106; x++)
                {
                    bool open = true;
                    for (int a = -2; a <= 2 && open; a++) for (int b = -3; b <= 3 && open; b++) open = BuilderWalls.CellRefusal(_w, x + b, z + a) == 0;
                    if (!open) continue;
                    _cx = x; _cz = z; _cell = z * _w.Map.Width + x;
                    Stand(0, x - 0.65, z + 0.5);
                    _f[0].AimX = x + 0.5; _f[0].AimZ = z + 0.5;
                    _w.Tick = 100;
                    Step(1);
                    return;
                }
            Assert.Fail("no open ground");
        }

        void Stand(int id, double x, double z)
        {
            Actor a = _w.Actors[id];
            a.Alive = true; a.Hp = a.MaxHp; a.SpawnProtect = 0; a.StandUp = 0; a.AirLen = 0;
            _w.X[id] = _w.PrevX[id] = x; _w.Z[id] = _w.PrevZ[id] = z; _w.Vx[id] = _w.Vz[id] = 0;
        }

        void Step(int n) { for (int i = 0; i < n; i++) MatchTick.AdvanceHumans(_w, _f, _scratch); }

        List<SimEvent> Swing()
        {
            int from = _w.EventHead;
            _f[0].Attack = true; Step(2);
            _f[0].Attack = false; Step(45);
            var got = new List<SimEvent>();
            for (int i = from; i < _w.EventHead; i++) got.Add(_w.Events[i % _w.Events.Length]);
            return got;
        }

        /// <summary>A wall the Builder of his side really built (three cells), or a Miner's crate; then given to `team`.</summary>
        Barricade Wall(TeamId team, bool crate = false)
        {
            foreach (Barricade old in _w.Barricades) if (old.Active) old.Ttl = 0;
            Step(2);
            if (crate)
            {
                Barricade c = _w.Barricades[0];
                c.Active = true; c.Owner = 1; c.Team = team; c.Cx = _cx; c.Cz = _cz; c.Hp = _w.Config.Abilities.MinerBarricade.MaxHp; c.Ttl = 1000; c.PrevCell = Cell.Floor;
                MapGrid.SetCell(_w, _cx, _cz, Cell.Barricade);
                return c;
            }
            double px = _w.X[0], pz = _w.Z[0];
            _w.X[0] = -50;   // nobody in the way of the wall
            _w.Actors[1].Cls = ClassId.Builder;
            Stand(1, _cx - 1.5, _cz + 0.5);
            _w.Actors[1].Facing = 0;
            _w.Walls.ReadyTick[1] = 0;
            int built = BuilderWalls.Build(_w, 1, _cx + 0.5, _cz + 0.5);
            _w.Actors[1].Alive = false;
            _w.X[1] = -50;
            Stand(0, px, pz);
            Assert.AreEqual(BuilderWalls.Built, built);
            Barricade mid = null;
            foreach (Barricade b in _w.Barricades) if (b.Active) { b.Team = team; if (b.Cx == _cx && b.Cz == _cz) mid = b; }
            Assert.IsNotNull(mid);
            return mid;
        }

        void Block(int lift) { TerrainHeight.SetLift(_w, _cell, lift); }

        int SwingsToBreak(Barricade b, int most = 12)
        {
            for (int k = 1; k <= most; k++) { Swing(); if (!b.Active) return k; }
            return 0;
        }

        // ---------------------------------------------------------------- on in the demo, and only there

        [Test]
        public void ASandboxMatchHasBothAndANormalOneNeither()
        {
            GameConfig demo = GameConfig.CreateDefault(), plain = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(demo);
            Assert.IsTrue(demo.Depth.Demo.Breaks.OwnWalls && demo.Depth.Demo.Breaks.HitBlocks && demo.Depth.Demo.Breaks.TouchFaces);
            Assert.AreEqual(57, demo.Depth.Build.ShortHp);
            Assert.IsFalse(plain.Depth.Demo.Breaks.AnyOn, "off by default");
            Assert.AreEqual(60, plain.Depth.Build.ShortHp, "a normal match's wall");
            Assert.AreEqual(plain.Depth.Build.TallHp, demo.Depth.Build.TallHp);
        }

        /// <summary>The blows a short wall and a crate of the other side, and his own short wall, take from a player in a sandbox match. Only
        /// the Miner breaks an enemy's short wall in one.</summary>
        [TestCase(ClassId.Warrior, 2, 4, 4)]
        [TestCase(ClassId.Farmer, 2, 4, 4)]
        [TestCase(ClassId.Miner, 1, 3, 2)]
        [TestCase(ClassId.Demolitions, 3, 5, 5)]
        [TestCase(ClassId.Builder, 2, 4, 3)]
        [TestCase(ClassId.Healer, 3, 6, 6)]
        public void BlowsInASandboxMatch(ClassId cls, int wall, int crate, int own)
        {
            Field(cls, true, true);
            TeamId mine = _w.Actors[0].Team, theirs = mine == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
            Assert.AreEqual(wall, SwingsToBreak(Wall(theirs)), "an enemy's short wall");
            Assert.AreEqual(crate, SwingsToBreak(Wall(theirs, true)), "an enemy's crate");
            Assert.AreEqual(own, SwingsToBreak(Wall(mine)), "his own short wall");
        }

        /// <summary>A tall wall (120 health). The demo has no way to one: it needs a hut of level 2 and the hut is off. So the team's tier is
        /// set here. The blows a player needs for the other side's and for his own.</summary>
        [TestCase(ClassId.Warrior, 4, 7)]
        [TestCase(ClassId.Farmer, 4, 8)]
        [TestCase(ClassId.Miner, 3, 5)]
        [TestCase(ClassId.Demolitions, 5, 9)]
        [TestCase(ClassId.Builder, 4, 7)]
        [TestCase(ClassId.Healer, 6, 12)]
        public void BlowsOnATallWall(ClassId cls, int wall, int own)
        {
            Field(cls, true, true);
            _w.Config.Depth.Build.TierAtHutLevel = new[] { 1 };
            _w.Walls.Tall[1] = 1;
            TeamId mine = _w.Actors[0].Team, theirs = mine == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
            int Count(TeamId team)
            {
                Barricade b = Wall(team);
                Assert.AreEqual(120, b.Hp);
                Assert.AreEqual(Cell.Barricade, _w.Map.Cells[_cell], "the kind nobody jumps over");
                return SwingsToBreak(b, 20);
            }
            int enemy = Count(theirs), his = Count(mine);
            Console.WriteLine($"[breaks] tall wall, {cls}: enemy {enemy}, own {his}");
            Assert.AreEqual(wall, enemy, "the other side's");
            Assert.AreEqual(own, his, "his own");
        }

        [Test]
        public void TheDemoHasNoTallWallAsLongAsTheHutIsOff()
        {
            World w = DemoKit.Sandbox(5, ClassId.Builder);
            w.Walls.Tall[0] = 1;
            Assert.AreEqual(0, BuilderWalls.Tier(w, w.Actors[0].Team));
            Assert.IsFalse(BuilderWalls.TallSelected(w, 0));
        }

        // ---------------------------------------------------------------- off

        [Test]
        public void OffTheyAreNotInTheFingerprintAndOnTheyAre()
        {
            GameConfig a = GameConfig.CreateDefault(), b = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(a);
            DemoRules.ApplySandbox(b);
            foreach (GameConfig c in new[] { a, b }) c.Depth.Demo.Breaks.OwnWalls = c.Depth.Demo.Breaks.HitBlocks = c.Depth.Demo.Breaks.TouchFaces = false;
            b.Depth.Demo.Breaks.OwnWallShare = 0.9;
            b.Depth.Demo.Breaks.BlockHits = 7;
            Assert.AreEqual(ConfigHash.Of(a), ConfigHash.Of(b), "numbers of a switched-off setting");
            b.Depth.Demo.Breaks.OwnWalls = true;
            Assert.AreNotEqual(ConfigHash.Of(a), ConfigHash.Of(b));
            b = a.Clone();
            b.Depth.Demo.Breaks.TouchFaces = true;
            Assert.AreNotEqual(ConfigHash.Of(a), ConfigHash.Of(b), "where a blow meets a wall");
        }

        [Test]
        public void MatchesWithoutAPersonAreTheSameWithBothOn()
        {
            foreach (int seed in new[] { 3, 8 })
            {
                World on = DemoKit.Sandbox(seed), off = DemoKit.Sandbox(seed, tweak: c => c.Depth.Demo.Breaks.OwnWalls = c.Depth.Demo.Breaks.HitBlocks = false);
                DemoKit.Run(off, 14500);
                DemoKit.Run(on, 14500);
                Assert.AreEqual(StateHash.Of(off), StateHash.Of(on), "seed " + seed);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OffHisOwnWallStandsAndSaysSo(bool crate)
        {
            Field(ClassId.Warrior, false, false);
            Barricade b = Wall(_w.Actors[0].Team, crate);
            double hp = b.Hp;
            List<SimEvent> e = Swing();
            Assert.AreEqual(hp, b.Hp);
            Assert.IsTrue(e.Exists(x => x.Type == SimEventType.StructureHit && x.B == PlayerReasons.StructureSolid));
        }

        [Test]
        public void OffABlockIsNotTouched()
        {
            Field(ClassId.Warrior, true, false);
            Block(1);
            for (int k = 0; k < 4; k++) Assert.IsFalse(Swing().Exists(x => x.Type == SimEventType.StructureHit));
            Assert.AreEqual(1, _w.Map.Lift[_cell]);
            Assert.AreEqual(0, _w.Map.WallHp[_cell]);
        }

        // ---------------------------------------------------------------- his own side's walls

        [TestCase(ClassId.Warrior)]
        [TestCase(ClassId.Farmer)]
        [TestCase(ClassId.Miner)]
        [TestCase(ClassId.Demolitions)]
        [TestCase(ClassId.Builder)]
        [TestCase(ClassId.Healer)]
        public void HisOwnWallTakesHalfAndFalls(ClassId cls)
        {
            Field(cls, true, false);
            TeamId mine = _w.Actors[0].Team, theirs = mine == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
            _w.Config.Depth.Build.ShortHp = 60;   // one blow of the strongest must leave something to measure
            Barricade b = Wall(theirs);
            Swing();
            double full = 60 - b.Hp;
            Assert.Greater(full, 0);
            b = Wall(mine);
            List<SimEvent> e = Swing();
            Assert.AreEqual(full / 2, 60 - b.Hp, 1e-9);
            SimEvent hit = e.Find(x => x.Type == SimEventType.StructureHit);
            Assert.AreEqual(PlayerReasons.StructureBuiltWall, hit.B, "it answers as a wall that can break, not as rock");
            Assert.AreEqual(full / 2, hit.Value, 1e-9);
            b.Hp = 60;
            int own = SwingsToBreak(b), enemy = SwingsToBreak(Wall(theirs));
            int crate = SwingsToBreak(Wall(mine, true), 20), enemyCrate = SwingsToBreak(Wall(theirs, true), 20);
            Console.WriteLine($"[breaks] {cls}: own wall {own}, enemy wall {enemy}, own crate {crate}, enemy crate {enemyCrate}");
            Assert.Greater(own, enemy);
            Assert.Greater(crate, enemyCrate);
            Assert.AreEqual(Cell.Floor, _w.Map.Cells[_cell]);
        }

        /// <summary>To read: the blows an enemy's short wall and crate take, for a player and a computer player of each class: as it is, with a
        /// stronger pick, and with a slightly weaker short wall.</summary>
        [Test, Category("Slow")]
        public void BlowsOnAnEnemyWallByClass()
        {
            foreach ((double pick, double hp) in new[] { (2.0, 60.0), (2.11, 60.0), (2.0, 57.0) })
                foreach (bool person in new[] { true, false })
                {
                    string line = "";
                    foreach (ClassId cls in new[] { ClassId.Warrior, ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer })
                    {
                        Field(cls, false, false);
                        _w.Config.Depth.CombatFeel.MinerStructureMultiplier = pick;
                        _w.Config.Depth.Build.ShortHp = hp;
                        TeamId theirs = _w.Actors[0].Team == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
                        _w.Actors[0].IsHuman = person;
                        Barricade b = Wall(theirs);
                        Assert.AreEqual(hp, b.Hp);
                        int wall = SwingsToBreak(b), crate = SwingsToBreak(Wall(theirs, true));
                        line += $"  {cls} {wall}/{crate}";
                    }
                    Console.WriteLine($"[breaks] pick x{pick}, short wall {hp}, {(person ? "player  " : "computer")} wall/crate:{line}");
                }
        }

        [Test]
        public void ABaseWallStillCannotBeBroken()
        {
            Field(ClassId.Warrior, true, true);
            MapGrid.SetCell(_w, _cx, _cz, Cell.Wall);
            Assert.IsTrue(Swing().Exists(x => x.Type == SimEventType.StructureHit && x.B == PlayerReasons.StructureSolid));
        }

        [Test]
        public void AComputerPlayerOfHisSideNeverDoes()
        {
            Field(ClassId.Warrior, true, true);
            Barricade b = Wall(_w.Actors[1].Team);
            Stand(1, _w.X[0], _w.Z[0]);
            Stand(0, _w.X[0] - 3, _w.Z[0]);
            _f[1].AimX = _cx + 0.5; _f[1].AimZ = _cz + 0.5;
            int before = _w.Actors[1].SwingTick;
            _f[1].Attack = true; Step(2); _f[1].Attack = false; Step(30);
            Assert.AreNotEqual(before, _w.Actors[1].SwingTick, "he did swing");
            Assert.AreEqual(DemoRules.ShortWallHp, b.Hp);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void HisOwnTntTakesHalf(bool on)
        {
            Field(ClassId.Demolitions, on, false);
            Stand(0, _cx - 2.5, _cz + 0.5);
            Barricade b = Wall(_w.Actors[0].Team);
            _f[0].Terraform = true; Step(2); _f[0].Terraform = false; Step(150);
            Assert.Greater(_w.Demolitions.Stats.TntBlasts, 0, "it went off");
            Assert.AreEqual(DemoRules.ShortWallHp - (on ? _w.Config.Depth.Build.TntDamage / 2 : 0), b.Hp, 1e-9);
        }

        // ---------------------------------------------------------------- raised blocks

        [TestCase(ClassId.Warrior)]
        [TestCase(ClassId.Miner)]
        [TestCase(ClassId.Builder)]
        [TestCase(ClassId.Healer)]
        public void ThreeSwingsALevel(ClassId cls)
        {
            Field(cls, false, true);
            Block(2);
            for (int level = 2; level > 0; level--)
                for (int k = 1; k <= 3; k++)
                {
                    Assert.AreEqual(level, _w.Map.Lift[_cell], "swing " + k);
                    List<SimEvent> e = Swing();
                    SimEvent hit = e.Find(x => x.Type == SimEventType.StructureHit);
                    Assert.AreEqual(PlayerReasons.StructureBlock, hit.B);
                    Assert.AreEqual((3 - k) / 3.0, hit.Radius, 1e-9, "the share left");
                    Assert.AreEqual(k == 3, e.Exists(x => x.Type == SimEventType.Terraform && x.Value == Terraform.Dug));
                }
            Assert.AreEqual(0, _w.Map.Lift[_cell]);
            Assert.AreEqual(0, _w.Map.WallHp[_cell]);
            Assert.IsFalse(Swing().Exists(x => x.Type == SimEventType.StructureHit), "the ground itself is no block");
        }

        [Test]
        public void AFreshLevelIsWholeAgain()
        {
            Field(ClassId.Warrior, false, true);
            Block(1);
            Swing(); Swing();
            Assert.AreEqual(1, _w.Map.WallHp[_cell]);
            Block(2);
            Assert.AreEqual(0, _w.Map.WallHp[_cell]);
        }

        [Test]
        public void NobodyChipsTheBlockHeStandsOnOrACloserOneIsTaken()
        {
            Field(ClassId.Warrior, false, true);
            int under = _cell - 1;
            TerrainHeight.SetLift(_w, under, 1);
            Block(1);
            Step(5);
            Assert.AreEqual(1, TerrainHeight.ActorLevel(_w, 0), "he stands on a block");
            Assert.IsFalse(Swing().Exists(x => x.Type == SimEventType.StructureHit), "as high as he stands");
            Block(2);
            Swing();
            Assert.AreEqual(0, _w.Map.WallHp[under]);
            Assert.AreEqual(2, _w.Map.WallHp[_cell]);
        }

        [Test]
        public void AComputerPlayerNeverChipsABlock()
        {
            Field(ClassId.Warrior, true, true);
            Stand(1, _w.X[0], _w.Z[0]);
            _w.X[0] -= 2;
            Block(1);
            _f[1].AimX = _cx + 0.5; _f[1].AimZ = _cz + 0.5;
            _f[1].Attack = true; Step(2); _f[1].Attack = false; Step(30);
            Assert.AreEqual(0, _w.Map.WallHp[_cell]);
        }

        [Test]
        public void TheLastHitKeepsARouteOpen()
        {
            Field(ClassId.Warrior, false, true);
            MapDef m = _w.Map;
            // a wall right across the island with one gate in it, three levels up, and one block on either side: without that block nobody gets up
            bool found = false;
            var was = new byte[m.Height];
            for (int col = 8; col < (int)m.Hill.X - 8 && !found; col++)
                for (int z = 4; z < m.Height - 4 && !found; z++)
                {
                    if (m.Cells[z * m.Width + col] != Cell.Floor || m.Cells[z * m.Width + col - 1] != Cell.Floor || m.Cells[z * m.Width + col - 2] != Cell.Floor || m.Cells[z * m.Width + col + 1] != Cell.Floor) continue;
                    for (int k = 0; k < m.Height; k++) { was[k] = m.Cells[k * m.Width + col]; if (k != z) m.Cells[k * m.Width + col] = Cell.Void; }
                    int gate = z * m.Width + col;
                    m.Lift[gate] = 3; m.Lift[gate - 1] = m.Lift[gate + 1] = 1;
                    _w.GridVersion++; _w.WallVersion++;
                    if (Terraform.PadsReachHill(m) && !TerrainHeight.KeepsRoutes(_w, gate - 1, 0)) { found = true; _cell = gate - 1; _cx = col - 1; _cz = z; break; }
                    m.Lift[gate] = m.Lift[gate - 1] = m.Lift[gate + 1] = 0;
                    for (int k = 0; k < m.Height; k++) m.Cells[k * m.Width + col] = was[k];
                }
            Assert.IsTrue(found, "no gate on this map");
            _w.GridVersion++; _w.WallVersion++;
            Stand(0, _cx - 0.65, _cz + 0.5);
            _f[0].AimX = _cx + 0.5; _f[0].AimZ = _cz + 0.5;
            Step(1);
            List<SimEvent> last = null;
            for (int k = 0; k < 5; k++) last = Swing();
            Assert.AreEqual(1, m.Lift[_cell]);
            Assert.IsTrue(last.Exists(x => x.Type == SimEventType.Terraform && x.Value == Terraform.RefusedRoute));
            Assert.IsTrue(last.Exists(x => x.Type == SimEventType.StructureHit && x.B == PlayerReasons.StructureBlock && x.Value == 0));
        }

        // ---------------------------------------------------------------- the board

        [Test]
        public void TheBoardTurnsThemOnAndOffInTheMatch()
        {
            Field(ClassId.Warrior, false, false);
            Barricade b = Wall(_w.Actors[0].Team);
            DemoHooks.Queue(_w, new DemoCommand(DemoCommandKind.SetOwnWalls, 1));
            DemoHooks.Queue(_w, new DemoCommand(DemoCommandKind.SetHitBlocks, 1));
            Step(1);
            Assert.IsTrue(_w.Config.Depth.Demo.Breaks.OwnWalls && _w.Config.Depth.Demo.Breaks.HitBlocks);
            Swing();
            Assert.Less(b.Hp, 60);
            DemoHooks.Queue(_w, new DemoCommand(DemoCommandKind.SetOwnWalls, 0));
            double hp = b.Hp;
            Step(1);
            Swing();
            Assert.AreEqual(hp, b.Hp);
        }
    }
}
