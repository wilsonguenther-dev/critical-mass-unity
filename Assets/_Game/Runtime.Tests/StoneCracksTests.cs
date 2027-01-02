using System.Collections.Generic;
using System.IO;
using CriticalMass.Runtime.View.WallDamage;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>A struck wall is the same stone with cracks in it. Plain arithmetic: no mesh is made.</summary>
    public sealed class StoneCracksTests
    {
        /// <summary>A wall one cell wide, three high, 0.8 thick.</summary>
        static readonly Vector3[] V =
        {
            new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 3, 0), new Vector3(0, 3, 0), new Vector3(0, 0, 0.8f), new Vector3(1, 0, 0.8f), new Vector3(1, 3, 0.8f), new Vector3(0, 3, 0.8f),
        };
        static readonly int[] T = { 0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 4, 7, 0, 7, 3, 1, 2, 6, 1, 6, 5, 3, 7, 6, 3, 6, 2, 0, 1, 5, 0, 5, 4 };

        static float Lay(int seed, int stage, out List<Vector3> p, out List<int> t)
        {
            StoneCracks.Lay(V, T, seed, stage, 0.012f, p = new List<Vector3>(), t = new List<int>());
            float area = 0;
            for (int k = 0; k < t.Count; k += 3) area += Vector3.Cross(p[t[k + 1]] - p[t[k]], p[t[k + 2]] - p[t[k]]).magnitude * 0.5f;
            return area;
        }

        [Test]
        public void TheyGrowWithEachStepAndLieOnTheStone()
        {
            const float stone = 2 * 3f + 2 * 2.4f + 2 * 0.8f;
            for (int seed = 0; seed < 40; seed++)
            {
                Assert.AreEqual(0f, Lay(seed, 0, out _, out _), "whole: none");
                float one = Lay(seed, 1, out _, out _), two = Lay(seed, 2, out _, out _), three = Lay(seed, 3, out List<Vector3> p, out _);
                Assert.Greater(one, 0.005f * stone, "seed " + seed);
                Assert.Greater(two, 1.5f * one, "seed " + seed);
                Assert.Greater(three, 1.5f * two, "seed " + seed);
                Assert.Less(three, 0.1f * stone, "most of the stone stays to be seen");
                foreach (Vector3 q in p)
                {
                    float x = Mathf.Max(-q.x, q.x - 1f), y = Mathf.Max(-q.y, q.y - 3f), z = Mathf.Max(-q.z, q.z - 0.8f);
                    Assert.AreEqual(0.012f, Mathf.Max(x, Mathf.Max(y, z)), 1e-4f, "just off a face, never in the air");
                }
            }
        }

        [Test]
        public void TheLastStepGoesRightThroughAndTheFirstDoesNot()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                Lay(seed, 1, out List<Vector3> one, out _);
                Lay(seed, 3, out List<Vector3> last, out _);
                float Lowest(List<Vector3> p) { float y = 9f; foreach (Vector3 q in p) if (q.z < 0f) y = Mathf.Min(y, q.y); return y; }
                Assert.Greater(Lowest(one), 0.9f, "seed " + seed);
                Assert.Less(Lowest(last), 0.05f, "seed " + seed);
            }
        }

        [Test]
        public void ItIsOneCrackWithBranchesThickAtTheBlowAndThinAtItsEnd()
        {
            var bits = new List<StoneCracks.Bit>();
            for (int seed = 0; seed < 40; seed++)
                for (int stage = 1; stage <= 3; stage++)
                {
                    StoneCracks.Lines(Vector2.zero, new Vector2(1, 3), seed, stage, 0.05f, bits);
                    int starts = 0;
                    for (int i = 0; i < bits.Count; i++)
                    {
                        bool hangs = i == 0;
                        for (int j = 0; j < i; j++) hangs |= (bits[j].B - bits[i].A).magnitude < 1e-4f;
                        Assert.IsTrue(hangs, $"seed {seed} step {stage}: a dash on its own");
                        Assert.LessOrEqual(bits[i].HalfB, bits[i].HalfA, "never thicker on the way");
                        for (int j = 0; j < i; j++) if ((bits[j].A - bits[i].A).magnitude < 1e-4f) starts++;
                    }
                    Assert.LessOrEqual(starts, 4, "few branches");
                    Assert.AreEqual(3f, bits[0].A.y, 1e-4f, "from the upper edge");
                    Assert.Less(bits[bits.Count - 1].HalfB, 0.2f * bits[0].HalfA);
                }
        }

        /// <summary>A bevel between two sides took the crack of both, and every ledge a scrap of the top's.</summary>
        [Test]
        public void ABevelAndALedgeShowNoScraps()
        {
            var p = new List<Vector3>();
            var t = new List<int>();
            var v = new List<Vector3>(V);
            var tris = new List<int>(T);
            int n = v.Count;   // a ledge half way up, before the wall
            v.AddRange(new[] { new Vector3(0, 1.5f, -0.5f), new Vector3(1, 1.5f, -0.5f), new Vector3(1, 1.5f, 0), new Vector3(0, 1.5f, 0) });
            tris.AddRange(new[] { n, n + 2, n + 1, n, n + 3, n + 2 });
            StoneCracks.Lay(v.ToArray(), tris.ToArray(), 5, 3, 0.012f, p, t);
            foreach (Vector3 q in p) Assert.IsFalse(Mathf.Abs(q.y - 1.512f) < 1e-3f && q.z < -0.02f, "the top's crack on the ledge");
            // one slanted face: the cracks of one side only, so each of its bits is laid once
            var slant = new[] { new Vector3(0, 0, 1), new Vector3(1, 0, 0), new Vector3(1, 3, 0), new Vector3(0, 3, 1) };
            StoneCracks.Lay(slant, new[] { 0, 1, 2, 0, 2, 3 }, 5, 3, 0f, p, t);
            StoneCracks.Lay(slant, new[] { 0, 2, 1, 0, 3, 2 }, 5, 3, 0f, p, t);
            float area = 0;
            for (int k = 0; k < t.Count; k += 3) area += Vector3.Cross(p[t[k + 1]] - p[t[k]], p[t[k + 2]] - p[t[k]]).magnitude * 0.5f;
            Assert.Greater(area, 0.05f);
            Assert.Less(area, 0.5f);
        }

        /// <summary>Close by a crack is drawn half as wide: each of its points knows the way to the middle, along the stone. The corners of one end go to one place.</summary>
        [Test]
        public void EachPointOfACrackKnowsTheWayToItsMiddle()
        {
            var v = new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 3, 0), new Vector3(0, 3, 0) };
            List<Vector3> p = new List<Vector3>(), pull = new List<Vector3>();
            var t = new List<int>();
            StoneCracks.Lay(v, new[] { 0, 2, 1, 0, 3, 2 }, 5, 3, 0f, p, t, 0f, pull);
            Assert.AreEqual(p.Count, pull.Count);
            Assert.Greater(p.Count, 20);
            float most = 0, full = 0, half = 0;
            foreach (Vector3 w in pull) { most = Mathf.Max(most, w.magnitude); Assert.AreEqual(0f, w.z, 1e-5f, "along the stone"); }
            Assert.AreEqual(StoneCracks.HalfWidth(Mathf.Sqrt(10f)), most, 0.003f, "the widest place is the mouth");
            for (int k = 0; k < t.Count; k += 3)
            {
                Vector3 At(int i, float share) => p[t[k + i]] + pull[t[k + i]] * share;
                full += Vector3.Cross(At(1, 0f) - At(0, 0f), At(2, 0f) - At(0, 0f)).magnitude;
                half += Vector3.Cross(At(1, MeshPieces.CrackNarrow) - At(0, MeshPieces.CrackNarrow), At(2, MeshPieces.CrackNarrow) - At(0, MeshPieces.CrackNarrow)).magnitude;
            }
            Assert.AreEqual(0.5f, half / full, 0.03f);
        }

        /// <summary>The ink line runs along UV3; a cut that lost it gave every wall that can break a look of its own, whole or struck.</summary>
        [Test]
        public void ACutPieceKeepsItsInkLineAlsoRoundTheCut()
        {
            var points = new StoneCut.Point[V.Length];
            for (int i = 0; i < V.Length; i++) points[i] = new StoneCut.Point { P = V[i], N = Vector3.up, L = (V[i] - new Vector3(0.5f, 1.5f, 0.4f)).normalized };
            StoneCut.Share[] shares = new StoneCut(points, new[] { T }).Cut(StoneCut.Grid(Vector3.zero, new Vector3(1, 3, 0.8f), 2));
            int cut = 0;
            foreach (StoneCut.Share s in shares)
                foreach (StoneCut.Point p in s.Points)
                {
                    Assert.Greater(p.L.magnitude, 0.5f, "a point without its line");
                    if (p.N == Vector3.up || p.C.a != 0) continue;
                    cut++;
                    Assert.Greater(Vector3.Dot(p.L, p.N), 0.1f, "out of the cut's face");
                }
            Assert.Greater(cut, 0);
        }

        /// <summary>On 1 January a struck piece wore a dark skin over its colours and its ink lines and had the stones of another model.</summary>
        [Test]
        public void NothingCoversTheStoneAndItIsTheSameStone()
        {
            string dir = "Assets/_Game/Runtime/View/";
            foreach (string f in new[] { "WallDamage/StructureDamage.cs", "WallDamage/MeshPieces.cs" }) StringAssert.DoesNotContain("Tint", File.ReadAllText(dir + f));
            string view = File.ReadAllText(dir + "Dressing/WorldView.cs");
            StringAssert.Contains("TryBuild(b.Cells, _map.Width, bmI, null, bmD,", view);
        }
    }
}
