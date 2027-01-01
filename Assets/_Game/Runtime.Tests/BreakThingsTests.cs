using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Runtime.View.WallDamage;
using CriticalMass.Runtime.View.Affordance;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>Every swing that meets something solid is answered, and nobody's swing at thin air is.</summary>
    public class BreakThingsTests
    {
        sealed class Sink : IFxSink
        {
            public readonly List<FxEvent> Got = new List<FxEvent>();
            public void OnFx(ref FxEvent e, World w) => Got.Add(e);
            public FxEvent Of(FxKind k) => Got.Find(e => e.Kind == k);
            public bool Has(FxKind k) => Got.Exists(e => e.Kind == k);
        }

        [TearDown]
        public void Back() { StructureHits.Clear(); StepDip.Clear(); }

        static World Match()
        {
            GameConfig cfg = GameConfig.CreateBrowser5v5();
            cfg.Depth.Classic = false;
            return World.CreateWorld(new WorldOptions { Seed = 7, TeamSize = cfg.TeamSize, HumanTeam = TeamId.Azure, HumanClass = ClassId.Builder, Config = cfg });
        }

        /// <summary>The player in the middle of a piece of plain floor, looking along +x; cell is the one before him.</summary>
        static World OnFloor(out int cell)
        {
            World w = Match();
            MapDef m = w.Map;
            for (int z = 4; z < m.Height - 4; z++)
                for (int x = 4; x < m.Width - 4; x++)
                {
                    bool plain = true;
                    for (int a = -3; a <= 3 && plain; a++) for (int b = -3; b <= 3 && plain; b++) plain = m.Cells[(z + a) * m.Width + x + b] == Cell.Floor;
                    if (!plain) continue;
                    w.X[0] = x + 0.5; w.Z[0] = z + 0.5;
                    cell = z * m.Width + x + 1;
                    return w;
                }
            cell = -1;
            Assert.Fail("no plain floor on the map");
            return null;
        }

        static int Ahead(World w, byte[] props = null) => SolidAhead.Find(w, props, 0, 1, 0, HitFeelTuning.SimReach(w.Config, ClassId.Builder), out _, out _);

        [Test]
        public void OpenFloorIsAMiss()
        {
            World w = OnFloor(out _);
            Assert.AreEqual(SolidAhead.Nothing, Ahead(w));
            Assert.AreEqual(SolidAhead.Nothing, SolidAhead.Find(w, null, 0, 0, 0, 2, out _, out _), "no direction");
            Assert.AreEqual(SolidAhead.Nothing, SolidAhead.Find(w, null, -1, 1, 0, 2, out _, out _), "nobody");
        }

        [Test]
        public void WallsBlocksAndThingsAreMet()
        {
            World w = OnFloor(out int cell);
            foreach (byte t in new[] { Cell.Wall, Cell.LowWall, Cell.Barricade, Cell.BreakableIntact, Cell.BreakableCracked })
            {
                w.Map.Cells[cell] = t;
                Assert.AreEqual(PlayerReasons.StructureSolid, Ahead(w), "cell type " + t);
            }
            w.Map.Cells[cell] = Cell.Floor;
            var props = new byte[w.Map.Cells.Length];
            props[cell] = SolidAhead.Tree;
            Assert.AreEqual(SolidAhead.Tree, Ahead(w, props));
            Assert.IsNotNull(w.Map.Lift, "the rules with raised blocks");
            w.Map.Lift[cell] = 1;
            Assert.AreEqual(SolidAhead.Block, Ahead(w));
            w.Map.Lift[cell - 1] = 1;
            Assert.AreEqual(SolidAhead.Nothing, Ahead(w), "he stands as high himself");
            w.Map.Lift[cell - 1] = 0;
            w.Map.Lift[cell] = -1;
            Assert.AreEqual(SolidAhead.Nothing, Ahead(w), "a hole stops no weapon");
        }

        [TestCase("env_tree_oak", SolidAhead.Tree)]
        [TestCase("cm_dress_crate_small", SolidAhead.Wood)]
        [TestCase("env_boulder_l", SolidAhead.Stone)]
        [TestCase("env_crystal_cluster", SolidAhead.Crystal)]
        [TestCase("env_grass_tuft", SolidAhead.Nothing)]
        [TestCase("env_cliff", SolidAhead.Nothing)]
        [TestCase(null, SolidAhead.Nothing)]
        public void ThingsAreKnownByName(string piece, int kind) => Assert.AreEqual(kind, SolidAhead.KindOf(piece));

        static Sink Swing(World w, Action<World> also)
        {
            var feed = new CombatFeed(World.ActorCapacity(w.Config));
            var sink = new Sink();
            feed.OnTick(w, sink, null, null);
            sink.Got.Clear();
            w.Tick++;
            also?.Invoke(w);
            World.PushEvent(w, SimEventType.AttackContact, 0, -1, w.X[0] + 1.6, w.Z[0], 0, null, DamageCause.None, 0, 1, 0, 0, 0, 0, 0);
            feed.OnTick(w, sink, null, null);
            return sink;
        }

        [Test]
        public void ABlockAnswersAndIsNoMiss()
        {
            World w = OnFloor(out int cell);
            Assert.AreEqual(0, Swing(w, null).Of(FxKind.Contact).Value, "thin air");
            w.Map.Lift[cell] = 1;
            Sink s = Swing(w, null);
            FxEvent hit = s.Of(FxKind.StructureHit);
            Assert.AreEqual(SolidAhead.Block, hit.B);
            Assert.Greater(hit.DirX, 0.9);
            Assert.AreEqual(0, hit.Value, "no harm done");
            Assert.AreEqual(1, s.Of(FxKind.Contact).Value);
        }

        [Test]
        public void APillarAnswersAndIsNoMiss()
        {
            World w = OnFloor(out _);
            Sink s = Swing(w, x => World.PushEvent(x, SimEventType.ToppleHit, 0, 0, x.X[0] + 1, x.Z[0], 1));
            Assert.AreEqual(SolidAhead.Pillar, s.Of(FxKind.StructureHit).B);
            Assert.AreEqual(1, s.Of(FxKind.Contact).Value);
        }

        [Test]
        public void AFallIsTold()
        {
            World w = OnFloor(out int cell);
            Sink s = Swing(w, x => World.PushEvent(x, SimEventType.Fall, 0, cell, x.X[0], x.Z[0], 1));
            Assert.AreEqual(cell, s.Of(FxKind.StepIn).B);
        }

        [Test]
        public void ABlowThatDoesNoHarmShakesTheWallAndNothingElse()
        {
            World w = OnFloor(out int cell);
            double x = cell % w.Map.Width + 0.5, z = cell / w.Map.Width + 0.5;
            w.Map.Cells[cell] = Cell.LowWall;
            var e = new FxEvent { Kind = FxKind.StructureHit, B = PlayerReasons.StructureSolid, X = x, Z = z, DirX = 1, Extra = 1 };
            StructureHits.Push(ref e, w);
            double now = Time.unscaledTimeAsDouble;
            Assert.IsTrue(StructureHits.Latest(ReactKind.Barricade, StructureHits.Knocked, x, z, 0.6, now, 1, out _));
            Assert.IsFalse(StructureHits.Latest(ReactKind.Barricade, 0, x, z, 0.6, now, 1, out _), "no damage pulse: no crack, no plank lost");
            Assert.IsFalse(StructureHits.EventsSeen);
            w.Map.Cells[cell] = Cell.BreakableIntact;
            StructureHits.Push(ref e, w);
            Assert.IsTrue(StructureHits.Latest(ReactKind.Wall, StructureHits.Knocked, x, z, 0.6, now, 1, out _));
        }

        [TestCase(1, 0.2, -1, 0)]
        [TestCase(-1, 0.2, 1, 0)]
        [TestCase(0.3, 1, 0, -1)]
        [TestCase(0.3, -1, 0, 1)]
        public void TheFaceTowardsTheStrikerIsMarked(double dx, double dz, double nx, double nz)
        {
            FxScene.FaceOf(dx, dz, out double x, out double z);
            Assert.AreEqual(nx, x);
            Assert.AreEqual(nz, z);
        }

        [Test]
        public void TheWordsSayWhyItStands()
        {
            World w = OnFloor(out int cell);
            double x = cell % w.Map.Width + 0.5, z = cell / w.Map.Width + 0.5;
            string Word(byte t) { w.Map.Cells[cell] = t; return ActionTags.SolidWord(w, x, z); }
            Assert.AreEqual(ActionTags.OwnWall, Word(Cell.LowWall));
            Assert.AreEqual(ActionTags.OwnWall, Word(Cell.Barricade));
            Assert.AreEqual(ActionTags.MinerBreaks, Word(Cell.BreakableIntact));
            Assert.AreEqual(ActionTags.CantBreak, Word(Cell.Wall));
            Assert.AreEqual(ActionTags.CantBreak, ActionTags.SolidWord(w, -5, 1000));
        }

        [Test]
        public void EverySandboxMatchHasBothSettingsAndOnlyAFlagBringsTheirLines()
        {
            try
            {
                BreakRules.Set(null, null);
                Assert.IsTrue(BreakRules.OwnWalls && BreakRules.HitBlocks && BreakRules.WallTouch, "on without a flag");
                foreach (bool touch in new[] { true, false })
                {
                    BreakRules.Set(null, null, touch);
                    GameConfig g = GameConfig.CreateDefault();
                    DemoRules.ApplySandbox(g);
                    BreakRules.ApplyTo(g);
                    Assert.AreEqual(touch, g.Depth.Demo.Breaks.TouchFaces, "-noWallTouch");
                }
                BreakRules.Set(null, null);
                foreach (bool on in new[] { false, true })
                {
                    BreakRules.Set(on, true);
                    GameConfig cfg = GameConfig.CreateDefault();
                    new MatchRules { Sandbox = true }.ApplyTo(cfg);
                    Assert.AreEqual(on, cfg.Depth.Demo.Breaks.OwnWalls);
                    Assert.IsTrue(cfg.Depth.Demo.Breaks.HitBlocks);
                    DemoPanelRows.Build();
                    int lines = 0;
                    foreach (DemoPanelRow r in DemoPanelRows.All) if (r.Id == "walls.own" || r.Id == "walls.blocks") lines++;
                    Assert.AreEqual(on ? 0 : 2, lines, "the panel is as it was without a flag");
                }
                GameConfig normal = GameConfig.CreateDefault();
                new MatchRules { MatchSeconds = 300 }.ApplyTo(normal);
                Assert.IsFalse(normal.Depth.Demo.Breaks.AnyOn, "a normal match never gets them");
            }
            finally { BreakRules.Set(null, null); DemoPanelRows.Build(); }
        }

        /// <summary>The film of falling walls asked for a tall one by writing into the match, and his wheel turned it back to a short one
        /// before he built. Asked on the wheel it is a tall one.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void ATallWallIsAskedForOnHisWheel(bool onTheWheel)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            cfg.Depth.Build.TierAtHutLevel = new[] { 1 };
            World w = World.CreateWorld(new WorldOptions { Seed = 7, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Builder, Config = cfg });
            var belt = new BuilderToolbelt();
            InputFrame f = SimInput.EmptyInput(), scratch = SimInput.EmptyInput();
            void Run(int ticks)
            {
                for (int t = 0; t < ticks; t++) { belt.Step(w, 0, false, 1, -1, false, false, 0, 0, f); MatchTick.Advance(w, f, scratch); }
            }
            w.Walls.Tall[0] = 0;
            Run(60);   // he builds short walls
            if (onTheWheel) Assert.IsTrue(belt.Pick(w, 0, BuilderTool.TallWall)); else w.Walls.Tall[0] = 1;
            Run(24);   // the film's 0.8 seconds
            Assert.AreEqual(onTheWheel, BuilderWalls.TallSelected(w, 0));
        }

        [Test]
        public void ABlockCracksAndComesDownAwayFromTheBlow()
        {
            World w = OnFloor(out int cell);
            var on = new FxScene(w.Config, w.Map);
            w.Map.Lift[cell] = 1;
            double now = w.Tick / (double)w.Config.SimHz + 0.01;
            var e = new FxEvent { Kind = FxKind.StructureHit, Tick = w.Tick, A = 0, B = PlayerReasons.StructureBlock, X = cell % w.Map.Width + 0.5, Z = cell / w.Map.Width + 0.5, DirX = 1, Value = 1, Extra = 2 / 3.0 };
            on.OnFx(ref e, w);
            Assert.AreEqual(1, on.ScarCount(now), "cracked");
            e.Extra = 1 / 3.0;
            on.OnFx(ref e, w);
            Assert.AreEqual(3, on.ScarCount(now), "about to fall: one more, and one through its middle");
            w.Map.Lift[cell] = 0;
            e.Extra = 0;
            on.OnFx(ref e, w);
            Assert.AreEqual(0, on.ScarCount(now), "down");
            Assert.AreEqual("BLOCK", WorldPops.StructureWordsFor(PlayerReasons.StructureBlock));
        }

        [Test]
        public void TheKneesGiveAndComeBack()
        {
            Assert.AreEqual(1f, StepDip.Scale(3, 10, false));
            StepDip.Start(3, 10, 0.45);
            Assert.AreEqual(1f, StepDip.Scale(3, 10, false), "nothing yet");
            Assert.Less(StepDip.Scale(3, 10 + StepDip.Seconds * 0.3, false), 0.95f);
            Assert.GreaterOrEqual(StepDip.Scale(3, 10 + StepDip.Seconds * 0.3, false), 1f - StepDip.Deep);
            Assert.AreEqual(1f, StepDip.Scale(3, 10 + StepDip.Seconds, false));
            Assert.AreEqual(1f, StepDip.Scale(3, 10 + StepDip.Seconds * 0.3, true), "Reduced motion");
            Assert.AreEqual(1f, StepDip.Scale(4, 10.1, false), "somebody else");
            Assert.AreEqual(1f, StepDip.Scale(999, 10.1, false));
        }

        [Test]
        public void TheNewMarksFitTheLayer()
        {
            World w = Match();
            var scene = new FxScene(w.Config, w.Map);
            Assert.LessOrEqual(scene.WorstCaseVerts(0), CombatFx.GroundVerts);
            double at = w.Tick / (double)w.Config.SimHz;
            Assert.AreEqual(0, scene.ScarCount(at));
            World f = OnFloor(out int cell);
            var on = new FxScene(f.Config, f.Map);
            f.Map.Cells[cell] = Cell.LowWall;
            var e = new FxEvent { Kind = FxKind.StructureHit, Tick = f.Tick, A = 0, B = PlayerReasons.StructureSolid, X = cell % f.Map.Width + 0.5, Z = cell / f.Map.Width + 0.5, DirX = 1, Extra = 1 };
            for (int k = 0; k < FxScene.MaxScars + 6; k++) on.OnFx(ref e, f);
            double now = f.Tick / (double)f.Config.SimHz + 0.01;
            Assert.AreEqual(FxScene.MaxScars, on.ScarCount(now), "the pool, never more");
            e.Kind = FxKind.BarricadeBroken; e.B = 0; e.Value = Barricades.BarricadeDestroyed;
            on.OnFx(ref e, f);
            Assert.AreEqual(0, on.ScarCount(now), "the wall went and took its marks along");
        }
    }
}
