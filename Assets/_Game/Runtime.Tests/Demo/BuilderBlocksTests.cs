using System;
using System.Collections.Generic;
using System.Linq;
using CriticalMass.Editor.Art;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.B13;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>
    /// The Builder's block set and his placement preview: the blocks are exactly as big as the ones they replace, the right wall is
    /// picked for team and health, a stack is its courses and one plain top, and "you can" and "you cannot" have different shapes.
    /// How they look needs a person: the film tour's builder steps.
    /// </summary>
    public sealed class BuilderBlocksTests
    {
        const int N = 8;
        const double G = 0.5;

        [OneTimeSetUp]
        public void Catalog() => ArtCatalogBuilder.Build();

        [SetUp]
        public void SwitchOn() => BuilderBlocks.UseForTests(true);

        [TearDown]
        public void SwitchBack() => BuilderBlocks.UseForTests(null);

        static float Top(BuilderBlocks.Piece p) => p.Verts.Max(v => v.y);
        static float Out(BuilderBlocks.Piece p) => p.Verts.Max(v => Mathf.Max(Mathf.Abs(v.x), Mathf.Abs(v.z)));

        [Test]
        public void EveryBlockIsAsBigAsTheOneItReplaces()
        {
            Assert.IsTrue(BuilderBlocks.Ready, "the file is in the game and holds every piece");
            foreach (string name in BuilderBlocks.Names)
            {
                BuilderBlocks.Piece p = BuilderBlocks.Get(name);
                float high = name.Contains("Wall_") ? WallView.ShortTop : BuilderBlocks.StepHigh;
                Assert.AreEqual(high, Top(p), 0.015f, name + " height (the cloth lies 0.012 u on the stone)");
                Assert.AreEqual(0f, p.Verts.Min(v => v.y), 0.001f, name + " stands on the ground");
                Assert.That(Out(p), Is.InRange(0.47f, 0.5001f), name + " fills its cell and stays inside it");
                Assert.LessOrEqual(p.Tris.Length / 3, 300, name + " triangles");
                Assert.IsTrue(p.Colors.All(c => c.a == 0), name + " has fixed colours");
                Assert.IsTrue(p.Weights.Any(w => w.x == 1f) && p.Weights.Any(w => w.x == 0f), name + " has its outline on the stone only");
            }
            Assert.AreEqual(BuilderBlocks.StepHigh, new TerrainEditMesh().StepU, 1e-6, "a course is one level");
        }

        [Test]
        public void TheWallShowsItsTeamAndItsHealth()
        {
            foreach (var (share, stage) in new[] { (1.0, BuilderBlocks.Whole), (0.67, BuilderBlocks.Whole), (0.669, BuilderBlocks.Cracked),
                         (0.34, BuilderBlocks.Cracked), (0.339, BuilderBlocks.Broken), (0.0, BuilderBlocks.Broken) })
                Assert.AreEqual(stage, BuilderBlocks.Stage(share), "health share " + share);
            Assert.IsTrue(BuilderBlocks.Ready);
            var seen = new HashSet<Mesh>();
            foreach (TeamId team in new[] { TeamId.Azure, TeamId.Crimson })
                for (int stage = 0; stage < 3; stage++)
                {
                    Mesh m = BuilderBlocks.Wall(team, stage);
                    Assert.AreEqual(BuilderBlocks.WallName(team, stage), m.name);
                    StringAssert.Contains(team.ToString(), m.name);
                    Assert.IsTrue(seen.Add(m), m.name + " is its own mesh");
                    Assert.AreSame(m, BuilderBlocks.Wall(team, stage), "ready made: nothing is built for a hit");
                }
            // the cloth: more blue than red on one side, more red than blue on the other
            int Cloth(TeamId t, Func<Color32, bool> is_) => BuilderBlocks.Get(BuilderBlocks.WallName(t, 0)).Colors.Count(c => is_(c));
            bool Blue(Color32 c) => c.b > c.r + 60;
            bool Red(Color32 c) => c.r > c.b + 60 && c.r > c.g + 90;
            Assert.IsTrue(Cloth(TeamId.Azure, Blue) > 0 && Cloth(TeamId.Azure, Red) == 0);
            Assert.IsTrue(Cloth(TeamId.Crimson, Red) > 0 && Cloth(TeamId.Crimson, Blue) == 0);
        }

        [Test]
        public void ARowOfWallsLiesAlongItself()
        {
            byte[] c = Enumerable.Repeat(Cell.Floor, N * N).ToArray();
            for (int x = 2; x < 5; x++) c[2 * N + x] = Cell.LowWall;
            for (int z = 4; z < 7; z++) c[z * N + 6] = Cell.LowWall;
            for (int x = 2; x < 5; x++) Assert.AreEqual(1, BuilderBlocks.WallTurn(c, N, N, x, 2) & 1, "along x");
            for (int z = 4; z < 7; z++) Assert.AreEqual(0, BuilderBlocks.WallTurn(c, N, N, 6, z) & 1, "along z");
            Assert.AreNotEqual(BuilderBlocks.WallTurn(c, N, N, 2, 2), BuilderBlocks.WallTurn(c, N, N, 3, 2), "neighbours are not the same stone twice");
            for (int t = 0; t < 4; t++)
                Assert.Less(Vector3.Distance(BuilderBlocks.TurnOf(t) * new Vector3(0.3f, 0.2f, 0.1f), BuilderBlocks.Turned(new Vector3(0.3f, 0.2f, 0.1f), t)), 1e-5f, "both turns go the same way");
        }

        static TerrainEditMesh Patch(int lift, bool blocks, bool wall = false)
        {
            byte[] pristine = Enumerable.Repeat(Cell.Floor, N * N).ToArray(), cells = (byte[])pristine.Clone();
            var touched = new bool[N * N];
            var m = new TerrainEditMesh { Blocks = blocks, Lift = new sbyte[N * N] };
            if (wall) cells[3 * N + 3] = Cell.LowWall;
            else { m.Lift[3 * N + 3] = (sbyte)lift; touched[3 * N + 3] = true; }
            m.Build(N, N, cells, Enumerable.Repeat(G, N * N).ToArray(), pristine, touched, 0, 0, N, N);
            return m;
        }

        [Test]
        public void AStackKeepsItsHeightAndItsCell()
        {
            Assert.IsTrue(BuilderBlocks.Ready);
            for (int lift = 1; lift <= 3; lift++)
            {
                TerrainEditMesh now = Patch(lift, true), old = Patch(lift, false);
                float top = (float)(G + lift * now.StepU);
                Assert.AreEqual(top, now.Verts.Max(v => v.y), 0.002f, lift + " levels");
                Assert.AreEqual(old.Verts.Max(v => v.y), now.Verts.Max(v => v.y), 0.002f, lift + " levels, as before");
                Assert.IsTrue(now.Verts.All(v => v.x > 3f - 1e-3f && v.x < 4f + 1e-3f && -v.z > 3f - 1e-3f && -v.z < 4f + 1e-3f), "inside its cell");
                Assert.AreEqual(lift, now.RaisedCourses);
                Assert.AreEqual(BuilderBlocks.Top.Tris.Length +
                    Enumerable.Range(0, lift - 1).Sum(k => BuilderBlocks.Course((k & 1) == 1).Tris.Length), now.Tris.Count, "the courses and one top, nothing else");
            }
            // a second build of the same patch makes no garbage
            byte[] cells = Enumerable.Repeat(Cell.Floor, N * N).ToArray();
            double[] ground = Enumerable.Repeat(G, N * N).ToArray();
            var touched = new bool[N * N];
            var m = new TerrainEditMesh { Blocks = true, Lift = new sbyte[N * N] };
            for (int i = 9; i < 40; i += 3) { m.Lift[i] = 3; touched[i] = true; }
            for (int k = 0; k < 3; k++) m.Build(N, N, cells, ground, cells, touched, 0, 0, N, N);
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int k = 0; k < 20; k++) m.Build(N, N, cells, ground, cells, touched, 0, 0, N, N);
            long made = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.AreEqual(0, made, "bytes over 20 rebuilds");
            Assert.AreEqual(2, Patch(0, true, wall: true).Tris.Count / 3, "under a wall only its ground: the wall is WallView's");
            Assert.Greater(Patch(0, false, wall: true).Tris.Count / 3, 2, "switched off: the old stone block");
        }

        [Test]
        public void TheSwitchBringsTheOldBlocksBack()
        {
            BuilderBlocks.UseForTests(false);
            Assert.IsFalse(BuilderBlocks.Ready);
            BuilderBlocks.UseForTests(true);
            Assert.IsTrue(BuilderBlocks.Ready);
        }

        static List<BuildPreview.Face> Preview(bool ok, float high)
        {
            var f = new List<BuildPreview.Face>();
            BuildPreview.Add(f, 2, 3, 5, 4, 1f, high, ok);
            foreach (BuildPreview.Face q in f)
                foreach (Vector3 v in new[] { q.A, q.B, q.C, q.D })
                    Assert.IsTrue(v.x > 1.95f && v.x < 5.05f && -v.z > 2.95f && -v.z < 4.05f && v.y >= 1f, "on the three cells: " + v);
            return f;
        }

        static float High(BuildPreview.Face f) => Mathf.Max(f.A.y, f.B.y, f.C.y, f.D.y);
        static float LongX(BuildPreview.Face f) => Mathf.Abs(f.C.x - f.A.x);

        [Test]
        public void YesStandsInASolidFrameAndNoLiesFlatDashedAndCrossed()
        {
            List<BuildPreview.Face> yes = Preview(true, WallView.ShortTop), no = Preview(false, WallView.ShortTop);
            Assert.AreEqual(1f + WallView.ShortTop, yes.Max(High), 0.02f, "yes: as high as the wall will be");
            Assert.GreaterOrEqual(yes.Count(f => f.Col.a == 255 && High(f) > 1.5f && LongX(f) > 2.9f), 2, "yes: unbroken lines along the top");
            Assert.LessOrEqual(no.Max(High), 1.05f, "no: flat on the surface");
            List<BuildPreview.Face> lines = no.Where(f => f.Col.a == 255).ToList();
            Assert.IsTrue(lines.All(f => LongX(f) < 1f), "no: no unbroken side");
            Assert.AreEqual(2 * 9 + 2 * 3 + 2, lines.Count, "no: three dashes a cell all round, and the two arms of the cross");
            Assert.AreEqual(2, lines.Count(f => Mathf.Abs((f.A.x + f.C.x) * 0.5f - 3.5f) < 0.01f && Mathf.Abs((f.A.z + f.C.z) * 0.5f + 3.5f) < 0.01f), "the cross is in the middle");
            Assert.LessOrEqual(yes.Max(f => High(f)) - 1f, WallView.ShortTop + 0.02f);
            Assert.LessOrEqual(Preview(true, 0.05f).Max(High), 1.07f, "filling a hole: a flat frame, flush");
            Assert.LessOrEqual(Mathf.Max(yes.Count, no.Count) * 4, 1000, "small enough for the layer");
        }
    }
}
