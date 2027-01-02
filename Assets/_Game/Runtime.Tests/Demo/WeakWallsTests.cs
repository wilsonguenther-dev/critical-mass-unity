using System;
using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.B13;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Runtime.View.WallDamage;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The one sign of what can be broken: what it is made of, that it is no damage, where it is not, and that it goes and comes with the wall.</summary>
    public sealed class WeakWallsTests
    {
        static readonly Color32 Stone = new Color32(150, 140, 115, 0), Glow = new Color32(20, 200, 215, 255);

        [TearDown]
        public void SwitchBack() => WeakWalls.ResetForTests();

        static World NewWorld()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            return World.CreateWorld(new WorldOptions { Seed = cfg.Seed, TeamSize = cfg.TeamSize, HumanTeam = TeamId.Azure, HumanClass = ClassId.Miner, Config = cfg });
        }

        sealed class Model
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Color32> C = new List<Color32>();
            public int[] T => Enumerable.Range(0, V.Count).ToArray();

            public Model Box(Vector3 lo, Vector3 hi, Color32 col)
            {
                Vector3 P(int k) => new Vector3((k & 1) == 0 ? lo.x : hi.x, (k & 2) == 0 ? lo.y : hi.y, (k & 4) == 0 ? lo.z : hi.z);
                foreach (int k in new[] { 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6, 0, 1, 5, 0, 5, 4, 2, 6, 7, 2, 7, 3, 0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5 }) { V.Add(P(k)); C.Add(col); }
                return this;
            }
        }

        /// <summary>A wall of three courses, 1.2 u long, 0.8 u thick, with a glowing slab on top.</summary>
        static Model Wall()
        {
            var m = new Model();
            for (int k = 0; k < 3; k++)
                for (int j = 0; j < 2; j++) m.Box(new Vector3(j * 0.6f - 0.59f, k * 0.7f, -0.4f), new Vector3(j * 0.6f - 0.01f, k * 0.7f + 0.68f, 0.4f), Stone);
            return m.Box(new Vector3(-0.59f, 2.1f, -0.4f), new Vector3(0.59f, 2.2f, 0.4f), Glow);
        }

        [Test]
        public void TheSignIsAHairlineAStoneOutOfLineAndLooseStonesAtTheFoot()
        {
            Model m = Wall();
            Vector3[] was = m.V.ToArray(), v = m.V.ToArray();
            Color32[] c = m.C.ToArray();
            WeakSign.Shape s = WeakSign.Make(v, m.T, c, 11, WeakSign.FootRoom);

            var moved = Enumerable.Range(0, v.Length).Where(i => v[i] != was[i]).ToList();
            Assert.AreEqual(36, moved.Count, "one stone, all of it");
            Assert.AreEqual(1, moved.Select(i => i / 36).Distinct().Count());
            Assert.Less(moved.Max(i => (v[i] - was[i]).magnitude), WeakSign.Push + 0.06f, "a little");
            Assert.IsTrue(moved.All(i => c[i].r > Stone.r), "and lighter");
            Assert.IsTrue(Enumerable.Range(0, v.Length).Where(i => m.C[i].a == 255).All(i => v[i] == was[i] && c[i].Equals(Glow)), "what glows stays");

            Assert.Greater(s.Hairline, 0, "loose stones");
            for (int i = 0; i < s.Hairline; i++)
            {
                Assert.That(s.V[i].y, Is.InRange(-0.3f, 0.5f), "they lie on the ground");
                Assert.That(Mathf.Abs(s.V[i].z), Is.InRange(0.34f, 0.4f + WeakSign.FootRoom + 0.1f), "before the wall's broad sides, near it");
            }
            Assert.Greater(s.V.Count, s.Hairline, "a hairline");
            for (int i = s.Hairline; i < s.V.Count; i++) Assert.Less(s.V[i].y, 2.1f, "not over what glows");
            Assert.AreEqual(s.V.Count, s.Tris.Count);
            Assert.AreEqual(s.V.Count, s.N.Count);
            Assert.AreEqual(s.V.Count, s.Line.Count);
            Assert.IsTrue(s.C.All(q => q.a == 0), "fixed colours");

            WeakSign.Shape again = WeakSign.Make(m.V.ToArray(), m.T, m.C.ToArray(), 11, WeakSign.FootRoom);
            CollectionAssert.AreEqual(s.V, again.V, "the same seed, the same sign");
        }

        /// <summary>The same wall without the glowing slab: its top stones are open to the sky.</summary>
        static Model OpenWall()
        {
            var m = new Model();
            for (int k = 0; k < 3; k++)
                for (int j = 0; j < 2; j++) m.Box(new Vector3(j * 0.6f - 0.59f, k * 0.7f, -0.4f), new Vector3(j * 0.6f - 0.01f, k * 0.7f + 0.68f, 0.4f), Stone);
            return m;
        }

        [Test]
        public void FromAboveOneTopStoneIsOutOfLineAndLighterToo()
        {
            // the integrator saw the sign only on the sides: from the high camera one sees the top stones alone
            Model m = OpenWall();
            Vector3[] was = m.V.ToArray(), v = m.V.ToArray();
            Color32[] c = m.C.ToArray();
            WeakSign.Make(v, m.T, c, 11, WeakSign.FootRoom);
            var stones = Enumerable.Range(0, v.Length).Where(i => v[i] != was[i]).Select(i => i / 36).Distinct().ToList();
            Assert.AreEqual(2, stones.Count, "the side's stone and one on top");
            int top = stones.Single(k => k >= 4);
            var of = Enumerable.Range(top * 36, 36).ToList();
            Assert.IsTrue(of.All(i => v[i] != was[i]), "all of it");
            Assert.AreEqual(2.08f, of.Max(i => v[i].y), 1e-5f, "as high as it was: nothing rises");
            Assert.Less(of.Max(i => (v[i] - was[i]).magnitude), WeakSign.Push * WeakSign.TopShare + 0.04f, "half as far as the side's");
            Assert.Greater(of.Max(i => (v[i] - was[i]).magnitude), 0.02f, "but out of line, as a seam seen from above");
            Assert.IsTrue(of.All(i => c[i].r > Stone.r + 20), "and lighter");
            for (int seed = 0; seed < 8; seed++)
            {
                Vector3[] v2 = m.V.ToArray();
                WeakSign.Make(v2, m.T, m.C.ToArray(), seed, WeakSign.FootRoom);
                Assert.AreEqual(2, Enumerable.Range(0, v2.Length).Where(i => v2[i] != was[i]).Select(i => i / 36).Distinct().Count(k => k >= 4) + 1, "one top stone with seed " + seed);
            }
        }

        [Test]
        public void WhatLiesOnTheTopStonesKeepsThemStill()
        {
            Model m = Wall();
            Vector3[] was = m.V.ToArray(), v = m.V.ToArray();
            WeakSign.Make(v, m.T, m.C.ToArray(), 11, WeakSign.FootRoom);
            Assert.IsTrue(Enumerable.Range(4 * 36, 2 * 36).All(i => v[i] == was[i]), "under the glowing slab no top stone moves");
        }

        [Test]
        public void MossOnATopStoneDoesNotKeepItStillAndGoesWithIt()
        {
            // on the map nearly every stone of a wall has moss on it, and no top stone ever moved there
            var moss = new Color32(96, 128, 60, 0);
            Model m = OpenWall();
            for (int j = 0; j < 2; j++) m.Box(new Vector3(j * 0.6f - 0.5f, 2.07f, -0.3f), new Vector3(j * 0.6f - 0.15f, 2.1f, 0.25f), moss);
            Vector3[] was = m.V.ToArray();
            for (int seed = 0; seed < 8; seed++)
            {
                Vector3[] v = m.V.ToArray();
                Color32[] c = m.C.ToArray();
                WeakSign.Make(v, m.T, c, seed, WeakSign.FootRoom);
                List<int> moved = Enumerable.Range(0, v.Length).Where(i => v[i] != was[i]).Select(i => i / 36).Distinct().ToList();
                int top = moved.Single(k => k == 4 || k == 5);
                Assert.AreEqual(top + 2, moved.Single(k => k >= 6), "its own moss goes with it, the other one stays, seed " + seed);
                Assert.IsTrue(Enumerable.Range((top + 2) * 36, 36).All(i => c[i].Equals(moss)), "moss stays moss");
                // as if it were glued on: as far from the stone's corner as before
                for (int i = 0; i < 36; i++)
                    Assert.AreEqual((was[(top + 2) * 36 + i] - was[top * 36]).magnitude, (v[(top + 2) * 36 + i] - v[top * 36]).magnitude, 1e-4f);
            }
        }

        [Test]
        public void ASlabOnTheNextStoneDoesNotKeepThisOneStill()
        {
            Model m = OpenWall();
            m.Box(new Vector3(-0.08f, 2.1f, -0.4f), new Vector3(0.59f, 2.2f, 0.4f), Glow);   // lies on the right one, touches the left one's edge
            Vector3[] was = m.V.ToArray();
            for (int seed = 0; seed < 8; seed++)
            {
                Vector3[] v = m.V.ToArray();
                WeakSign.Make(v, m.T, m.C.ToArray(), seed, WeakSign.FootRoom);
                Assert.AreEqual(4, Enumerable.Range(4 * 36, 3 * 36).Where(i => v[i] != was[i]).Select(i => i / 36).Distinct().Single(), "the free one, seed " + seed);
            }
        }

        [Test]
        public void TheHairlineIsNoDamage()
        {
            foreach (float size in new[] { 0.9f, 1.4f, 2f, 3.5f, 5f })
                Assert.LessOrEqual(WeakSign.Hair(size), StoneCracks.HalfWidth(size) * 0.5f, "half as wide as a blow's crack or less, size " + size);
            Model m = Wall();
            WeakSign.Shape s = WeakSign.Make(m.V.ToArray(), m.T, m.C.ToArray(), 11, 0f);
            Assert.AreEqual(0, s.Hairline, "no loose stones where there is no room");
            int ink = ((Color32)MeshPieces.CrackColour).r;
            Assert.IsTrue(s.C.All(q => q.r > 60 && q.r > ink), "in the stone's own shade, not in ink");
            Assert.AreEqual(0f, StoneArea(s, m, 11), 1e-9f);
        }

        /// <summary>0 when the hairline covers less than a third of what the crack of the last step covers.</summary>
        static float StoneArea(WeakSign.Shape s, Model m, int seed)
        {
            float Area(IList<Vector3> p, IList<int> t)
            {
                float a = 0f;
                for (int k = 0; k + 2 < t.Count; k += 3) a += Vector3.Cross(p[t[k + 1]] - p[t[k]], p[t[k + 2]] - p[t[k]]).magnitude * 0.5f;
                return a;
            }
            var points = new List<Vector3>();
            var tris = new List<int>();
            StoneCracks.Lay(m.V.ToArray(), m.T, seed, 3, 0.012f, points, tris);
            return Mathf.Max(0f, Area(s.V, s.Tris) - Area(points, tris) / 3f);
        }

        [Test]
        public void RockThatNeverBreaksLosesItsJointsAndKeepsItsWalk()
        {
            Assert.IsTrue(GrownStone.Wanted("cm_hill_arc_a") && GrownStone.Wanted("cm_hill_arc_b_lod1"));
            Assert.IsFalse(GrownStone.Wanted("cm_hill_breakable_intact") || GrownStone.Wanted("cm_shrine_breakable_intact") || GrownStone.Wanted("cm_hill_dais") || GrownStone.Wanted(null));
            var plank = new Color32(190, 130, 75, 0);
            // two stones side by side on a round of 10 u, one on top of them, a plank over all
            Model m = new Model().Box(new Vector3(9.6f, 0f, -1.2f), new Vector3(10.4f, 0.7f, -0.04f), new Color32(80, 82, 90, 0)).Box(new Vector3(9.6f, 0f, 0.04f), new Vector3(10.4f, 0.7f, 1.2f), new Color32(110, 112, 120, 0))
                .Box(new Vector3(9.6f, 0.76f, -0.6f), new Vector3(10.4f, 1.4f, 0.6f), new Color32(95, 97, 105, 0)).Box(new Vector3(9.5f, 2.24f, -1f), new Vector3(10.5f, 2.31f, 1f), plank);
            Vector3[] v = m.V.ToArray();
            Color32[] c = m.C.ToArray();
            Assert.AreEqual(3, GrownStone.Settle(v, c, m.T));
            float Most(int box, Func<Vector3, float> f) => Enumerable.Range(box * 36, 36).Max(i => f(v[i]));
            Assert.Greater(Most(0, p => p.z), -Most(1, p => -p.z), "the two go into each other");
            Assert.Greater(Most(0, p => p.y), -Most(2, p => -p.y), "and into the one above");
            Assert.AreEqual(0f, -Most(0, p => -p.y), 1e-4f, "they stand on the ground");
            Assert.Less(c[36].r - c[0].r, 10, "one grey");
            for (int i = 108; i < 144; i++) { Assert.AreEqual(m.V[i], v[i]); Assert.AreEqual(plank, c[i]); }
        }

        [Test]
        public void BesideAHoleTheLooseStonesLieInsideTheCell()
        {
            Model m = Wall();
            var p = new BuilderBlocks.Piece { Verts = m.V.Select(q => new Vector3(q.x * 0.8f, q.y, q.z)).ToArray(), Normals = new Vector3[m.V.Count], Outline = new Vector3[m.V.Count],
                Colors = m.C.ToArray(), Weights = new Vector2[m.V.Count], Tris = m.T };
            int from = p.Verts.Length, moved = 0;
            for (int seed = 0; seed < 6; seed++)
            {
                BuilderBlocks.Piece open = BuilderBlocks.Weak(p, seed), edge = BuilderBlocks.Weak(p, seed, true);
                Assert.AreEqual(open.Verts.Length, edge.Verts.Length);
                int stones = Enumerable.Range(from, open.Verts.Length - from).Count(i => open.Weights[i].x == 1f);
                Assert.AreEqual(6 * WeakSign.StonePoints, stones, "three on each side");
                for (int i = 0; i < open.Verts.Length; i++)
                {
                    Assert.AreEqual(open.Verts[i].y, edge.Verts[i].y);
                    if (i < from || i >= from + stones) { Assert.AreEqual(open.Verts[i], edge.Verts[i], "nothing but loose stones moves"); continue; }
                    Assert.LessOrEqual(Mathf.Max(Mathf.Abs(edge.Verts[i].x), Mathf.Abs(edge.Verts[i].z)), 0.4801f);
                    if (open.Verts[i] != edge.Verts[i]) moved++;
                }
            }
            Assert.Greater(moved, 0, "they did reach out of it");
            var cells = new byte[25];
            for (int i = 0; i < 25; i++) cells[i] = Cell.Floor;
            cells[6] = Cell.Void;
            Assert.IsTrue(BuilderBlocks.BesideHole(cells, 5, 5, 2, 2), "corner to corner");
            Assert.IsFalse(BuilderBlocks.BesideHole(cells, 5, 5, 3, 3));
            Assert.IsTrue(BuilderBlocks.BesideHole(cells, 5, 5, 4, 2), "the end of the map");
        }

        [Test]
        public void ABuildersWallWearsItAndThePieceStaysAsItIs()
        {
            Model m = Wall();
            var p = new BuilderBlocks.Piece { Verts = m.V.ToArray(), Normals = new Vector3[m.V.Count], Outline = new Vector3[m.V.Count], Colors = m.C.ToArray(), Weights = new Vector2[m.V.Count], Tris = m.T };
            BuilderBlocks.Piece w = BuilderBlocks.Weak(p, 3);
            CollectionAssert.AreEqual(m.V, p.Verts);
            CollectionAssert.AreEqual(m.C, p.Colors);
            Assert.Greater(w.Verts.Length, p.Verts.Length);
            foreach (int n in new[] { w.Normals.Length, w.Outline.Length, w.Colors.Length, w.Weights.Length }) Assert.AreEqual(w.Verts.Length, n);
            Assert.Less(w.Tris.Max(), w.Verts.Length);
            Assert.AreEqual(0f, w.Weights[w.Weights.Length - 1].x, "no ink line round the hairline");
            Assert.AreEqual(1f, w.Weights[p.Verts.Length].x, "one round the loose stones");
        }

        [Test]
        public void APillarWearsTheSameSignInsteadOfItsOwn()
        {
            CrownMesh.Shape now = PillarModel.Build(), weak = PillarModel.Build(true);
            var ink = new Color32(66, 60, 56, 0);
            Assert.IsTrue(now.C.Any(c => c.Equals(ink)), "today: three dark cracks");
            Assert.IsFalse(weak.C.Any(c => c.Equals(ink)), "with the sign: none");
            Assert.AreEqual(now.V.Max(p => p.y), weak.V.Max(p => p.y), 0.02f, "as tall");
            Assert.Less(weak.V.Max(p => new Vector2(p.x, p.z).magnitude), PillarModel.Reach + WeakSign.Push + 0.05f, "nothing of it lies on the ground: it would rise with the falling pillar");
            WeakSign.Shape foot = PillarModel.FootStones();
            Assert.Greater(foot.V.Count, 0);
            Assert.IsTrue(foot.V.All(p => p.y < 0.5f && new Vector2(p.x, p.z).magnitude < 1.2f));
            Assert.AreEqual(foot.V.Count, foot.Hairline, "only loose stones");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TheSignGoesWithTheBlowAndComesBackWithTheWall(bool on)
        {
            WeakWalls.Set(on);
            World w = NewWorld();
            MapDef map = w.Map;
            int cell = Array.IndexOf(map.Cells, Cell.BreakableIntact);
            Assert.GreaterOrEqual(cell, 0);
            Vector3 at = SimSpace.ToWorld(cell % map.Width + 0.5, 0, cell / map.Width + 0.5);
            Model m = Wall();
            var mesh = new Mesh();
            mesh.SetVertices(m.V.ConvertAll(p => at + Vector3.Scale(p, new Vector3(0.8f, 1f, 1f))));
            mesh.SetColors(m.C);
            mesh.SetTriangles(m.T, 0);
            mesh.RecalculateNormals();
            var section = new GameObject("test section");
            try
            {
                BreakableCellSet.ClearAll();
                BreakableCellSet set = BreakableCellSet.TryBuild(new List<int> { cell }, map.Width, mesh, null, mesh, section.transform, map.Cells.Length);
                var mats = new Material[] { null };
                int renderers = section.GetComponentsInChildren<Renderer>(true).Length;
                int Points(byte state, bool first)
                {
                    map.Cells[cell] = state;
                    set.Sync(w, mats, first);
                    return section.GetComponentsInChildren<MeshFilter>(true).First(f => f.name.StartsWith("Cell") && f.sharedMesh != null).sharedMesh.vertexCount;
                }
                int whole = Points(Cell.BreakableIntact, true), struck = Points(Cell.BreakableCracked, false);
                if (on) Assert.Greater(whole, struck, "the struck one is the plain stone with its crack");
                else Assert.AreEqual(whole, struck);
                Points(Cell.BreakableDestroyed, false);
                Assert.AreEqual(whole, Points(Cell.BreakableIntact, false), "whole again, the sign is back");
                Assert.AreEqual(2, renderers, "the cell and its crack, as without the sign");
            }
            finally
            {
                BreakableCellSet.ClearAll();
                UnityEngine.Object.DestroyImmediate(section);
                UnityEngine.Object.DestroyImmediate(mesh);
                var pool = GameObject.Find("CM Rubble");
                if (pool != null) UnityEngine.Object.DestroyImmediate(pool);
            }
        }

        [Test]
        public void TheFilmFindsItsPlaces()
        {
            World w = NewWorld();
            double up = Math.Sqrt(0.5);
            Assert.Greater(TourPlaces.Pillars(w, -up, up).Count, 0);
            List<TourPlaces.Spot> rock = TourPlaces.Rock(w, -up, up);
            Assert.Greater(rock.Count, 0);
            Assert.AreEqual(Cell.Wall, MapGrid.CellAt(w.Map, rock[0].Cx, rock[0].Cz));
            Assert.Less(Math.Abs(rock[0].X - w.Map.Hill.X) + Math.Abs(rock[0].Z - w.Map.Hill.Z), 17, "the hill's");
        }
    }
}
