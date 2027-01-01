using System;
using System.Collections.Generic;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Runtime.View.WallDamage;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>
    /// The walls of the hill that can be broken ended in long black splinters: each of their triangles went whole to one map cell, so the long faces
    /// of a stone stood up to 0.84 u out over the hole beside it, with nothing behind them. Read from the real models at the real places of the map.
    /// </summary>
    public sealed class WallShapeTests
    {
        /// <summary>A stone may stand this far over the border of its cell (u): a small one stays whole, and cuts are uneven.</summary>
        const float MayReach = 0.5f;

        [Test]
        public void EveryCellsShareOfAWallIsAClosedBodyInItsOwnPlace()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Seed = 1, TeamSize = DemoRules.TeamSize(cfg), Config = cfg });
            WorldKitCatalog kit = WorldKitCatalog.Load();
            if (kit == null) Assert.Ignore("kit not imported");
            WorldPlan plan = WorldDresser.Plan(w.Map, BasesFile.Load(), kit.Centroid, kit.Body);
            int width = w.Map.Width, shares = 0, chunks = 0;
            foreach (WorldBreakable b in plan.Breakables)
                foreach (string look in new[] { "intact", "cracked", "destroyed" })
                {
                    Mesh src = kit.Find(b.Family + look).GetComponentInChildren<MeshFilter>(true).sharedMesh;
                    string what = b.Family + look + " at " + (int)b.CentreX + "," + (int)b.CentreZ;
                    // The importer leaves out a few small faces of the rubble; the cut must not add a single open side to those.
                    int had = OpenSides(src), open = 0;
                    if (look != "destroyed") Assert.AreEqual(0, had, what + ": the model itself is closed");
                    Vector3 o = src.bounds.center;
                    Func<Vector3, Vector2> toSim = v => { Vector3 p = b.Matrix.MultiplyPoint3x4(v); return new Vector2(p.x, -p.z); };
                    MeshPiece[] pieces = MeshPieces.TryCells(src, toSim, b.Cells, width, 1);
                    double all = 0;
                    Bounds box = src.bounds;
                    box.Expand(0.01f);
                    for (int c = 0; c < pieces.Length; c++)
                    {
                        if (pieces[c] == null) continue;
                        Mesh m = pieces[c].Mesh;
                        shares++;
                        all += Volume(m, o);
                        foreach (Vector3 v in m.vertices)
                        {
                            Assert.IsTrue(box.Contains(v), what + ": outside the model it is cut from");
                            Assert.Less(Over(toSim(v), b.Cells, c, width), MayReach, what + ": cell " + b.Cells[c] + " reaches into the next");
                        }
                        open += OpenSides(m);
                        if (had == 0) Assert.AreEqual(0, open, what + ": one looks into the stones of cell " + b.Cells[c]);
                        if (look == "intact")
                        {
                            MeshPiece[] thrown = MeshPieces.TryGrid(m, 2, 1);
                            Assert.Greater(thrown.Length, 2, what);
                            double rubble = 0;
                            foreach (MeshPiece t in thrown)
                            {
                                chunks++;
                                rubble += Volume(t.Mesh, t.Mesh.bounds.center);
                                Assert.AreEqual(0, OpenSides(t.Mesh), what + ": a thrown piece is open");
                                for (int a = 0; a < 3; a++) Assert.Less(t.Mesh.bounds.size[a], m.bounds.size[a] * 0.5f + 2f * MayReach, what + ": a thrown piece is half a wall");
                            }
                            Assert.AreEqual(Volume(m, o), rubble, 0.01, what + ": what flies off is what stood there");
                            Free(thrown);
                        }
                    }
                    Assert.LessOrEqual(open, had, what + ": no new open side");
                    Assert.AreEqual(Volume(src, o), all, 0.01, what + ": the shares together are the whole");
                    Free(pieces);
                }
            Assert.Greater(shares, 30, "the map has them");
            Assert.Greater(chunks, 30);
        }

        static float Over(Vector2 p, List<int> cells, int own, int width)
        {
            var me = new Vector2(cells[own] % width + 0.5f, cells[own] / width + 0.5f);
            float over = 0f;
            for (int c = 0; c < cells.Count; c++)
            {
                if (c == own) continue;
                var it = new Vector2(cells[c] % width + 0.5f, cells[c] / width + 0.5f);
                over = Mathf.Max(over, Vector2.Dot(p - (it + me) * 0.5f, (it - me).normalized));
            }
            return over;
        }

        static (int, int, int) Key(Vector3 p) => (Mathf.RoundToInt(p.x * 1000f), Mathf.RoundToInt(p.y * 1000f), Mathf.RoundToInt(p.z * 1000f));

        /// <summary>Sides of triangles that no other triangle closes.</summary>
        static int OpenSides(Mesh m)
        {
            Vector3[] v = m.vertices;
            int[] t = m.triangles;
            var sides = new Dictionary<((int, int, int), (int, int, int)), int>();
            for (int i = 0; i < t.Length; i++)
            {
                (int, int, int) a = Key(v[t[i]]), b = Key(v[t[i % 3 == 2 ? i - 2 : i + 1]]);
                if (a == b) continue;
                sides.TryGetValue((a, b), out int n);
                sides[(a, b)] = n + 1;
            }
            int open = 0;
            foreach (var s in sides)
            {
                sides.TryGetValue((s.Key.Item2, s.Key.Item1), out int back);
                open += Mathf.Max(0, s.Value - back);
            }
            return open;
        }

        static double Volume(Mesh m, Vector3 o)
        {
            Vector3[] v = m.vertices;
            int[] t = m.triangles;
            double sum = 0;
            for (int i = 0; i < t.Length; i += 3) sum += Vector3.Dot(v[t[i]] - o, Vector3.Cross(v[t[i + 1]] - o, v[t[i + 2]] - o)) / 6.0;
            return sum;
        }

        static void Free(MeshPiece[] pieces)
        {
            foreach (MeshPiece p in pieces)
            {
                if (p == null) continue;
                Object.DestroyImmediate(p.Mesh);
                foreach (Mesh m in p.Cracks) if (m != null) Object.DestroyImmediate(m);
            }
        }
    }
}
