using System;
using System.IO;
using System.Linq;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Runtime.View.Reactions;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>What a match leaves on the ground: off until the yes, a fixed number of marks, the oldest fading first, nothing in the Sim.</summary>
    [TestFixture]
    public sealed class BattleMarksTests
    {
        const int Hz = 30;

        [SetUp] public void Before() { GroundMarks.ResetForTests(); PillarMarks.ResetForTests(); }
        [TearDown] public void After() { GroundMarks.ResetForTests(); PillarMarks.ResetForTests(); }

        static MapDef Floor(int w = 40, int h = 30)
        {
            var cells = new byte[w * h];
            for (int i = 0; i < cells.Length; i++) cells[i] = Cell.Floor;
            return new MapDef { Width = w, Height = h, Cells = cells };
        }

        static BattleMarks New(MapDef map, int big = 4, int small = 6) => new BattleMarks(map, 6, big, small, 8, Hz);

        static WorldForce Blow(ForceSource s, float x, float z, int tick, float size = 0f, ExplosionKind kind = ExplosionKind.Tnt)
        {
            ForceTable.Of(s, size, kind, out float strength, out float radius, out float shock);
            return new WorldForce { Tick = tick, Source = s, X = x, Z = z, Strength = strength, Radius = radius, Shock = shock, DirX = 1f, Seed = (uint)(tick * 2 + 2), Tier = 2 };
        }

        static byte At(BattleMarks m, float x, float z, int channel) => m.Pixels[((int)(z * m.PerUnit) * m.Cols + (int)(x * m.PerUnit)) * 4 + channel];

        static int Most(BattleMarks m, int channel)
        {
            int best = 0;
            for (int i = channel; i < m.Pixels.Length; i += 4) best = Math.Max(best, m.Pixels[i]);
            return best;
        }

        [Test]
        public void TheyWaitForTheYesAndTakeThePillarsSignsWithThem()
        {
            Assert.IsFalse(GroundMarks.Default);
            Assert.IsFalse(GroundMarks.On);
            Assert.IsFalse(PillarMarks.On);
            Assert.AreEqual(GroundMarks.Flag, GroundMarks.Flag.ToLowerInvariant(), "the flag test compares lower case");
            GroundMarks.Set(true);
            Assert.IsTrue(PillarMarks.On, "one yes for everything that marks the ground");
            GroundMarks.Set(false);
            Assert.IsFalse(PillarMarks.On);
        }

        [Test]
        public void ANewMatchStartsClean()
        {
            BattleMarks m = New(Floor());
            for (int i = 0; i < m.Pixels.Length; i += 4)
                if (m.Pixels[i] != 0 || m.Pixels[i + 1] != 0 || m.Pixels[i + 2] != 0 || m.Pixels[i + 3] != 128) Assert.Fail("texel " + i / 4);
        }

        [Test]
        public void ABlastBurnsASlamCracksAWallOnlyCrumbles()
        {
            BattleMarks m = New(Floor());
            m.Force(Blow(ForceSource.Explosion, 10, 10, 1, 2f), false);
            Assert.Greater(At(m, 10, 10, 1), 180, "burnt in the middle");
            Assert.AreEqual(0, At(m, 13, 10, 1), "and only about two units across");
            Assert.AreEqual(0, Most(m, 2), "a blast cracks nothing");
            m.Force(Blow(ForceSource.KaijuSlam, 25, 15, 2, 5f), true);
            Assert.Greater(Most(m, 2), 200, "broken");
            Assert.AreEqual(2, m.Count(true));
            Assert.IsTrue(m.Urgent, "shown at once");

            BattleMarks wall = New(Floor());
            wall.Force(Blow(ForceSource.Explosion, 10, 10, 1, 1.2f, ExplosionKind.WallBreak), false);
            Assert.AreEqual(0, Most(wall, 1), "a wall coming down burns nothing");
            Assert.Greater(At(wall, 10, 10, 0), 40);
        }

        [Test]
        public void TheNumberOfMarksIsFixedAndTheOldestFadesFirst()
        {
            World w = World.CreateWorld(new WorldOptions { Seed = 3, TeamSize = 1, HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = GameConfig.CreateDefault() });
            BattleMarks m = New(w.Map, 2, 3);
            for (int k = 0; k < 3; k++) m.Force(Blow(ForceSource.Explosion, 40 + 8 * k, 40, k + 1, 2f), false);
            Assert.AreEqual(2, m.Count(true), "the third takes the first one's place");
            byte oldest = At(m, 40, 40, 1), next = At(m, 48, 40, 1);
            Assert.Greater(oldest, 180, "it does not vanish at a stroke");
            for (int t = 4; t < 4 + Hz * 2; t++) { w.Tick = t; m.Tick(w); }
            Assert.Less(At(m, 40, 40, 1), oldest, "it fades");
            Assert.Greater(At(m, 40, 40, 1), 0);
            for (int t = 4 + Hz * 2; t < Hz * 8; t++) { w.Tick = t; m.Tick(w); }
            Assert.AreEqual(0, At(m, 40, 40, 1), "gone");
            Assert.AreEqual(128, At(m, 40, 40, 3), "and the ground is level again");
            Assert.AreEqual(next, At(m, 48, 40, 1), "the others have not moved");
            for (int k = 0; k < 200; k++) m.Force(Blow(ForceSource.HitCritical, 20 + 2 * (k % 30), 20 + 2 * (k % 17), 300 + k), true);
            Assert.AreEqual(3, m.Count(false));
            Assert.AreEqual(2, m.Count(true), "small marks never push a big one out");
        }

        [Test]
        public void ABlowOnAnOldMarkDeepensItAndAddsNone()
        {
            BattleMarks m = New(Floor());
            for (int k = 1; k < 9; k++) m.Force(Blow(ForceSource.HitCritical, 10 + 0.05f * k, 10, k), true);
            Assert.AreEqual(1, m.Count(false));
        }

        [Test]
        public void APathIsNeverABattlefieldAndALoadLeavesTwoGrooves()
        {
            BattleMarks m = New(Floor());
            for (int trip = 0; trip < 400; trip++)
                for (int s = 0; s <= 20; s++) m.Step(0, 5 + (trip % 2 == 0 ? s : 20 - s) * 0.5f, 8, true, 3);
            Assert.Greater(At(m, 10, 8, 0), 90, "where many walk there is a path");
            Assert.LessOrEqual(Most(m, 0), (int)(255 * BattleMarks.PathCap) + 1);
            Assert.AreEqual(0, At(m, 10, 10, 0), "and beside it there is none");

            BattleMarks load = New(Floor());
            for (int s = 0; s <= 20; s++) load.Step(1, 5 + s * 0.5f, 8, true, BattleMarks.HeavyLoad);
            Assert.Greater(At(load, 10, 8.27f, 0), 150);
            Assert.Greater(At(load, 10, 7.73f, 0), 150);
            Assert.Less(At(load, 10, 8f, 0), At(load, 10, 8.27f, 0) / 2, "two lines, not one broad one");
        }

        [Test]
        public void HeThatJumpsLeavesNoStepsInTheAir()
        {
            BattleMarks m = New(Floor());
            for (int s = 0; s <= 20; s++) m.Step(0, 5 + s * 0.5f, 8, false, 0);
            m.Step(0, 30, 8, true, 0);
            Assert.AreEqual(0, Most(m, 0));
        }

        [Test]
        public void CracksStopAtTheEdge()
        {
            MapDef map = Floor();
            for (int z = 0; z < map.Height; z++) for (int x = 20; x < 23; x++) map.Cells[z * map.Width + x] = Cell.Void;
            BattleMarks m = New(map);
            m.Force(Blow(ForceSource.KaijuSlam, 17, 15, 2, 5f), true);
            for (float z = 9; z < 21; z += 0.1f) Assert.AreEqual(0, At(m, 23.6f, z, 2), "nothing on the far side of the gap");
        }

        [Test]
        public void AHoleHasLooseEarthRoundItAndAFilledOneABarePatch()
        {
            World w = World.CreateWorld(new WorldOptions { Seed = 3, TeamSize = 1, HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = GameConfig.CreateDefault() });
            BattleMarks m = New(w.Map);
            int c = Array.FindIndex(w.Map.Cells, 112 * 40 + 20, b => b == Cell.Floor), x = c % w.Map.Width, z = c / w.Map.Width, size = w.Map.Cells.Length / 270 + 2;
            w.Map.Cells[c] = Cell.Void;
            for (int t = 0; t < size; t++) m.Tick(w);
            Assert.Greater(At(m, x + 0.5f, z + 1.05f, 0), 30);
            w.Map.Cells[c] = Cell.Floor;
            for (int t = 0; t < size; t++) m.Tick(w);
            Assert.Greater(At(m, x + 0.5f, z + 0.5f, 0), 150);
        }

        [Test]
        public void LowKeepsFewerAndASmallerMap()
        {
            ReactionBudget low = ReactionBudget.For(ReactionTier.Low), high = ReactionBudget.For(ReactionTier.High);
            Assert.Less(low.MarksBig + low.MarksSmall, high.MarksBig + high.MarksSmall);
            Assert.LessOrEqual(high.MarksBig + high.MarksSmall, 40);
            Assert.Less(low.WearTexels, high.WearTexels);
            Assert.Greater(low.WearUpload, high.WearUpload);
            Assert.LessOrEqual(112 * 72 * low.WearTexels * low.WearTexels * 4, 520 * 1024, "bytes on Low");
        }

        [Test]
        public void AMatchAllocatesNothingAndIsNotChanged()
        {
            World Play(bool marked, out long bytes)
            {
                GameConfig cfg = GameConfig.CreateDefault();
                DemoRules.ApplySandbox(cfg);
                World w = World.CreateWorld(new WorldOptions { Seed = 11, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = cfg, BotDifficulty = BotDifficulty.Easy });
                var bus = new WorldForceBus(Hz);
                var feed = new CombatFeed(World.ActorCapacity(cfg));
                BattleMarks m = new BattleMarks(w.Map, 6, 12, 28, World.ActorCapacity(cfg), Hz);
                if (marked) bus.Subscribe(new To { Marks = m });
                InputFrame scratch = SimInput.EmptyInput();
                bytes = 0;
                for (int t = 0; t < 60 * Hz; t++)
                {
                    MatchTick.Advance(w, null, scratch);
                    feed.OnTick(w, bus);
                    bus.OnTick(w);
                    if (!marked) continue;
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    m.Tick(w);
                    if (t > 30) bytes += GC.GetAllocatedBytesForCurrentThread() - before;
                }
                return w;
            }
            World with = Play(true, out long used), without = Play(false, out _);
            Assert.AreEqual(0, used);
            CollectionAssert.AreEqual(without.X.Take(without.ActorCount), with.X.Take(with.ActorCount), "the same match to the last digit");
            CollectionAssert.AreEqual(without.Map.Cells, with.Map.Cells);
        }

        sealed class To : IWorldForceListener
        {
            public BattleMarks Marks;
            public void OnForce(ref WorldForce f) => Marks.Force(in f, false);
        }

        [Test]
        public void BothGroundsReadTheMapAndNothingInTheSimKnowsIt()
        {
            string art = Path.Combine(Application.dataPath, "_Game", "Art", "Shaders");
            foreach (string f in new[] { "CMWorldGround.shader", "CMToon.shader" })
            {
                string s = File.ReadAllText(Path.Combine(art, f));
                StringAssert.Contains("[branch] if (_CMWearRect.z > 0.0", s, f + ": off costs one comparison");
                StringAssert.Contains("CMBattleGround(", s, f);
            }
            foreach (string f in Directory.GetFiles(Path.Combine(Application.dataPath, "_Game", "Sim"), "*.cs", SearchOption.AllDirectories))
                StringAssert.DoesNotContain("BattleMarks", File.ReadAllText(f), f);
        }
    }
}
