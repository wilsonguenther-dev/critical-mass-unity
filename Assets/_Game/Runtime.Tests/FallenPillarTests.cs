using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>What a knocked-over pillar leaves on the grid is dressed as the pillar, on every quality level: the cells that block
    /// and no others, never the plain grid boxes.</summary>
    public sealed class FallenPillarTests
    {
        const int W = 14, H = 10;
        const double G = 0.5;
        static int I(int x, int z) => z * W + x;
        static double[] Heights() => Enumerable.Repeat(G, W * H).ToArray();

        /// <summary>A pillar at (3, 4) falls along +x over 4 x 3 cells; column 6 of its strip was a bridge.</summary>
        static void Down(out byte[] was, out byte[] now, out bool[] touched, out List<int> strip)
        {
            was = Enumerable.Repeat(Cell.Floor, W * H).ToArray();
            for (int z = 0; z < H; z++) was[I(6, z)] = Cell.Bridge;
            now = (byte[])was.Clone();
            touched = new bool[W * H];
            strip = new List<int>();
            for (int x = 4; x <= 7; x++)
                for (int z = 3; z <= 5; z++) { now[I(x, z)] = Cell.Wall; strip.Add(I(x, z)); touched[I(x, z)] = was[I(x, z)] == Cell.Bridge; }
        }

        /// <summary>The cell a face belongs to: a step in from it, so a side on the cell's edge counts as its own.</summary>
        static int CellOf(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
        {
            Vector3 m = (a + b + c) / 3f - normal * 0.01f;
            return I(Mathf.Clamp(Mathf.FloorToInt(m.x), 0, W - 1), Mathf.Clamp(Mathf.FloorToInt(-m.z), 0, H - 1));
        }

        [TestCase(FramePolicy.LevelVeryLow)]
        [TestCase(FramePolicy.LevelLow)]
        [TestCase(FramePolicy.LevelMedium)]
        [TestCase(FramePolicy.LevelHigh)]
        public void EveryCellThatBlocksIsDressedOnEveryQuality(int level)
        {
            int old = RenderTier.Level;
            try
            {
                RenderTier.Set(level);
                Down(out byte[] was, out byte[] now, out bool[] touched, out List<int> strip);
                foreach (int i in strip)
                    Assert.IsTrue(TerrainEditMesh.Owns(now[i], TerrainEdits.Classify(was[i], now[i], touched[i]), was[i], 0, false), "the plain grid box is left out");
                var m = new TerrainEditMesh();
                m.Build(W, H, now, Heights(), was, touched, 0, 0, W, H);
                Assert.AreEqual(strip.Count, m.FallenCells);
                var top = new float[W * H];
                var tris = new int[W * H];
                for (int t = 0; t + 2 < m.Tris.Count; t += 3)
                {
                    Vector3 a = m.Verts[m.Tris[t]], b = m.Verts[m.Tris[t + 1]], c = m.Verts[m.Tris[t + 2]];
                    int i = CellOf(a, b, c, m.Normals[m.Tris[t]]);
                    tris[i]++;
                    top[i] = Mathf.Max(top[i], Mathf.Max(a.y, Mathf.Max(b.y, c.y)));
                }
                for (int i = 0; i < W * H; i++)
                {
                    if (!strip.Contains(i)) { Assert.AreEqual(0, tris[i], "nothing outside the cells that block"); continue; }
                    Assert.That(top[i] - (float)G, Is.InRange(TerrainEditMesh.FallenLow, TerrainEditMesh.FallenHigh), "a wall's height, cell " + i);
                    Assert.That(tris[i], Is.InRange(60, TerrainEditMesh.MaxTrisPerFallenCell), "more than a box, cell " + i);
                }
                foreach (Vector3 v in m.Verts)
                    Assert.IsTrue(v.x >= 4f - 1e-3f && v.x <= 8f + 1e-3f && -v.z >= 3f - 1e-3f && -v.z <= 6f + 1e-3f, "inside the strip: " + v);
            }
            finally { RenderTier.Set(old); }
        }

        [Test]
        public void ARampIsBrokenStoneAndABuildersBridgeKeepsItsOwnDeck()
        {
            var was = new byte[W * H];   // void
            var now = (byte[])was.Clone();
            for (int x = 4; x <= 7; x++) for (int z = 3; z <= 5; z++) now[I(x, z)] = Cell.Bridge;
            var m = new TerrainEditMesh();
            m.Build(W, H, now, Heights(), was, new bool[W * H], 0, 0, W, H);
            Assert.AreEqual(12, m.RampCells);
            Assert.LessOrEqual(m.Tris.Count / 3, 12 * TerrainEditMesh.MaxTrisPerRampCell);
            Assert.LessOrEqual(m.Verts.Max(v => v.y), (float)G + 0.02f, "level with the ground it joins");
            Assert.IsTrue(TerrainEditMesh.Owns(Cell.Bridge, TerrainEdits.Kind.None, Cell.Void, 0, false));
            Assert.IsFalse(TerrainEditMesh.Owns(Cell.Bridge, TerrainEdits.Kind.None, Cell.Void, 0, true));
            Assert.IsFalse(TerrainEditMesh.Owns(Cell.Bridge, TerrainEdits.Kind.None, Cell.Bridge, 0, false), "the map's own bridge");
            m.OwnDeck = _ => true;
            m.Build(W, H, now, Heights(), was, new bool[W * H], 0, 0, W, H);
            Assert.AreEqual(0, m.RampCells);
            Assert.AreEqual(0, m.Verts.Count);
        }

        [Test]
        public void ABridgeSquarePutBackIsBoardsAndEarthPutBackIsGround()
        {
            byte[] was = Enumerable.Repeat(Cell.Floor, W * H).ToArray(), now = (byte[])was.Clone();
            was[I(5, 5)] = Cell.Bridge;
            var touched = new bool[W * H];
            touched[I(5, 5)] = touched[I(9, 5)] = true;
            var m = new TerrainEditMesh { GroundPainted = true };
            m.Build(W, H, now, Heights(), was, touched, 0, 0, W, H);
            Assert.AreEqual(1, m.PatchCells);
            Assert.AreEqual(1, m.BlockCells);
            foreach (Color32 c in m.Colors) Assert.IsFalse(c.g > c.r, "no grass tile on either");
        }

        /// <summary>A flat roof in the team colour gets joints that change sides with it; the ground pads and slanted cloth do not.</summary>
        [Test]
        public void APlainRoofGetsJointsAndMoss()
        {
            var cloth = new Color32(42, 149, 174, 255);
            Vector3[] v = { new Vector3(-0.5f, 3f, -0.5f), new Vector3(0.5f, 3f, -0.5f), new Vector3(0.5f, 3f, 0.5f), new Vector3(-0.5f, 3f, 0.5f) };
            Vector3[] n = Enumerable.Repeat(Vector3.up, 4).ToArray();
            Color32[] c = Enumerable.Repeat(cloth, 4).ToArray();
            int[] t = { 0, 2, 1, 0, 3, 2 };
            List<Vector3> oV = new List<Vector3>(), oN = new List<Vector3>();
            var oC = new List<Color32>();
            Assert.AreEqual(1, CapDetail.Add(v, n, c, t, oV, oN, oC));
            Assert.LessOrEqual(oV.Count / 3, CapDetail.MostTriangles);
            Assert.IsTrue(oC.Any(k => WorldView.IsCloth(k) && k.r < cloth.r), "joints in the roof's own colour");
            foreach (Vector3 p in oV) Assert.IsTrue(Mathf.Abs(p.x) <= 0.501f && Mathf.Abs(p.z) <= 0.501f && p.y > 3f, "on the roof");
            Assert.IsTrue(CapDetail.Wanted("cm_tower"));
            Assert.IsFalse(CapDetail.Wanted(ClearFloor.StartPad));
            Color32[] stone = Enumerable.Repeat(new Color32(190, 176, 146, 0), 4).ToArray();
            Assert.AreEqual(0, CapDetail.Add(v, n, stone, t, oV, oN, oC), "bare stone is left alone");
        }
    }
}
