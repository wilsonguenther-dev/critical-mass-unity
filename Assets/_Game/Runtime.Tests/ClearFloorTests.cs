using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>Nothing taller than a fighter hides floor a fighter can use, seen from the match camera's side at its flattest pitch.</summary>
    public sealed class ClearFloorTests
    {
        [TearDown]
        public void Reset() => WorldSwitches.ResetForTests();

        static WorldPlan PlanNow() => WorldDresser.Plan(SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault()), BasesFile.Load(), WorldKitCatalog.Load().Centroid, WorldKitCatalog.Load().Body);

        static Bounds Drawn(in WorldPlacement p)
        {
            GameObject model = WorldKitCatalog.Load().Find(p.Piece);
            Bounds? b = null;
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                Matrix4x4 m = p.Matrix * (model.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix);
                foreach (Vector3 v in mf.sharedMesh.vertices)
                {
                    Vector3 w = m.MultiplyPoint3x4(v);
                    if (b == null) b = new Bounds(w, Vector3.zero);
                    else { Bounds c = b.Value; c.Encapsulate(w); b = c; }
                }
            }
            return b.Value;
        }

        [Test]
        public void TheHillsStonesAreSmallAndStandOnTheFarWall()
        {
            WorldPlan plan = PlanNow();
            Vector3 view = Quaternion.Euler(0f, (float)WorldDresser.MatchCameraYaw, 0f) * Vector3.forward;
            WorldPlacement dais = plan.Placements.Single(p => p.Piece == WorldDresser.CrownPiece);
            Vector3 middle = dais.Matrix.GetColumn(3), both = Vector3.zero;
            foreach (string piece in new[] { ClearFloor.StoneLeft, ClearFloor.StoneRight })
            {
                Bounds b = Drawn(plan.Placements.Single(p => p.Piece == piece));
                both += (b.center - middle) * 0.5f;
                Assert.Less(b.size.y, 3.2f, piece + " (it was 7.3)");
                Assert.AreEqual(middle.y + 2.25f, b.min.y, 0.05f, piece + " still stands on the wall");
            }
            Assert.Greater(Vector3.Dot(both, view), 4f, "behind the ring as the camera sees it");
        }

        /// <summary>The arch stands across the match picture: as wide as it gets from that side, the egg between its legs.</summary>
        [Test]
        public void TheArchFramesTheEgg()
        {
            WorldPlacement core = PlanNow().Placements.Single(p => p.Piece == ClearFloor.Arch);
            Quaternion q = Quaternion.Euler(0f, (float)WorldDresser.MatchCameraYaw, 0f);
            GameObject model = WorldKitCatalog.Load().Find(core.Piece);
            float across = 0f, along = 0f;
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                Matrix4x4 m = core.Matrix * (model.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix);
                foreach (Vector3 v in mf.sharedMesh.vertices)
                {
                    Vector3 w = m.MultiplyPoint3x4(v) - (Vector3)core.Matrix.GetColumn(3);
                    if (w.y < 2.6f) continue;   // the arch above the crystals
                    across = Mathf.Max(across, Mathf.Abs(Vector3.Dot(w, q * Vector3.right)));
                    along = Mathf.Max(along, Mathf.Abs(Vector3.Dot(w, q * Vector3.forward)));
                }
            }
            Assert.Greater(across, 2f, "leg to leg");
            Assert.Less(along, 1f, "no leg nearer the camera than the egg");
        }

        [Test]
        public void ItCanBeTurnedOffAndMovesNoPlace()
        {
            WorldPlan on = PlanNow();
            WorldSwitches.Set(WorldSwitch.Clear);
            WorldPlan off = PlanNow();
            Assert.AreEqual(off.Placements.Count, on.Placements.Count);
            for (int i = 0; i < on.Placements.Count; i++)
            {
                Assert.AreEqual(off.Placements[i].Piece, on.Placements[i].Piece);
                Assert.AreEqual(off.Placements[i].SimX, on.Placements[i].SimX);
                Assert.AreEqual(off.Placements[i].SimZ, on.Placements[i].SimZ);
            }
        }

        /// <summary>The light level of a stone building: every stone a clean block, no larger than the building, far fewer triangles.</summary>
        [TestCase("cm_tower", 0.55f)]
        [TestCase("cm_hill_arc_a", 0.3f)]
        public void LightStoneBuildingsAreMadeOfBlocks(string piece, float share)
        {
            Assert.IsTrue(StoneBlocks.Draws(piece, 2));
            Assert.IsFalse(StoneBlocks.Draws(piece, 1), "only the lightest level");
            Assert.IsFalse(StoneBlocks.Draws("env_tree_oak", 2));
            Mesh mesh = WorldKitCatalog.Load().Find(piece).GetComponentInChildren<MeshFilter>(true).sharedMesh;
            CrownMesh.Shape s = StoneBlocks.Make(mesh.vertices, mesh.normals, mesh.colors32, mesh.triangles);
            Assert.IsNotNull(s);
            Assert.Less(s.T.Length, share * mesh.triangles.Length);
            Bounds b = mesh.bounds;
            b.Expand(0.1f);
            for (int t = 0; t < s.T.Length; t += 3)
            {
                Vector3 a = s.V[s.T[t]], c = s.V[s.T[t + 1]], d = s.V[s.T[t + 2]];
                Assert.IsTrue(b.Contains(a), "inside the building");
                if (s.N[s.T[t]] == s.N[s.T[t + 1]]) Assert.GreaterOrEqual(Vector3.Dot(Vector3.Cross(c - a, d - a), s.N[s.T[t]]), -1e-4f, "faces out");
            }
        }

        /// <summary>A crystal beside a path or a bridge is low enough that the chest of the fighter behind it stays in sight.</summary>
        [Test]
        public void NoCrystalHidesAFighterBehindIt()
        {
            WorldPlan plan = PlanNow();
            MapDef map = SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault());
            double yaw = WorldDresser.MatchCameraYaw * Math.PI / 180, slope = Math.Tan(ClearFloor.LowPitch * Math.PI / 180);
            double ax = Math.Sin(yaw), az = -Math.Cos(yaw);
            int cut = 0, all = 0;
            foreach (WorldPlacement p in plan.Placements.Where(q => q.Cat == "crystal"))
            {
                all++;
                float size = p.Matrix.MultiplyVector(Vector3.up).magnitude;
                Assert.That(size, Is.InRange((float)ClearFloor.SmallestCrystal - 0.01f, 1.01f));
                if (size < 0.99f) cut++;
                double top = p.Y + size * SceneryLodTable.Rows[p.Piece].Height;
                for (double d = 0.5; d < 4; d += 0.5)
                {
                    double x = p.SimX + ax * d, z = p.SimZ + az * d;
                    if (size > ClearFloor.SmallestCrystal + 0.01 && ClearFloor.Usable(map, x, z))
                        Assert.LessOrEqual(top - d * slope, GroundHeight.IslandHeightAt(map, x, z) + ClearFloor.Chest + 0.02, p.Piece + " at " + x + "," + z);
                }
            }
            Assert.Greater(cut, 10, "some stood in the way");
            Assert.Less(cut, all, "the ones with nothing behind them keep their size");
        }

        /// <summary>Every banner of the hill and the shrine shows their crest to the match camera.</summary>
        [Test]
        public void EveryBannerOfTheHillAndTheShrineFacesTheMatchCamera()
        {
            WorldPlacement[] posts = PlanNow().Placements.Where(p => p.Piece == ClearFloor.HillBanner).ToArray();
            Assert.AreEqual(10, posts.Length, "eight at the hill, two at the shrine");
            foreach (WorldPlacement p in posts)
            {
                Assert.IsTrue(ClearFloor.CrestFacesCamera(p.Matrix), p.SimX + "," + p.SimZ);
                Assert.Greater(p.Matrix.determinant, 0f, "turned, not mirrored");
            }
        }

        [Test]
        public void ASightLineMeetsAColumnOnlyWhereItStands()
        {
            var c = new SeeThroughCylinder { X = 0, Z = 0, R = 1, Y0 = 1, Y1 = 4 };
            Assert.IsTrue(SceneryFade.Crosses(c, -10, 10, 0, 2, 1, 0), "through its side");
            Assert.IsFalse(SceneryFade.Crosses(c, -10, 10, 3, 2, 1, 3), "past it");
            Assert.IsFalse(SceneryFade.Crosses(c, -10, 30, 0, 9, 14, 0), "over it");
            Assert.IsFalse(SceneryFade.Crosses(c, -10, 10, 0, -3, 1, 0), "it ends in front of it");
        }

        /// <summary>Every tree, post and tower: a fighter right behind it is seen through it, one in front of it is not asked for.</summary>
        [Test]
        public void EveryTallPieceMakesRoomForTheFighterBehindIt()
        {
            WorldPlan plan = PlanNow();
            SeeThroughCylinder[] all = SceneryFade.Gather(plan, WorldKitCatalog.Load());
            Assert.Greater(all.Length, 100);
            double yaw = WorldDresser.MatchCameraYaw * Math.PI / 180, flat = Math.Cos(ClearFloor.LowPitch * Math.PI / 180), up = Math.Sin(ClearFloor.LowPitch * Math.PI / 180);
            double ax = Math.Sin(yaw), az = -Math.Cos(yaw);
            foreach (string piece in new[] { "env_tree_round_l", "cm_tower", "cm_gate_post_ring", "env_ruin_column_intact" })
            {
                var some = new List<SeeThroughCylinder>();
                WorldPlacement p = plan.Placements.First(q => q.Piece == piece);
                Bounds b = Drawn(p);
                foreach (SeeThroughCylinder c in all) if (Math.Abs(c.X - b.center.x) < 2 && Math.Abs(-c.Z - b.center.z) < 2) some.Add(c);
                Assert.IsNotEmpty(some, piece);
                foreach (int side in new[] { 1, -1 })
                {
                    double reach = side > 0 ? 1.2 : Math.Max(b.extents.x, b.extents.z) + 1.5;
                    double x = b.center.x + ax * reach * side, z = -b.center.z + az * reach * side;
                    double lx = x - ax * flat * 23.4, ly = p.Y + up * 23.4, lz = z - az * flat * 23.4;
                    int most = some.Where(c => SceneryFade.Near(c, lx, lz, x, p.Y, z)).Select(c => SceneryFade.Lines(c, lx, ly, lz, x, p.Y, z)).DefaultIfEmpty(0).Max();
                    if (side > 0) Assert.GreaterOrEqual(most, SceneryFade.LinesHidden, piece + ": hides the fighter behind it");
                    else Assert.Less(most, SceneryFade.LinesHidden, piece + ": the fighter in front");
                }
            }
        }

        static int Run(IEnumerator job) { int n = 0; while (job.MoveNext()) n++; return n; }

        static readonly Vector3[] Post = { new Vector3(-0.3f, 0f, -0.3f), new Vector3(0.3f, 0f, 0.3f), new Vector3(-0.3f, 3f, 0.3f), new Vector3(0.3f, 3f, -0.3f) };

        static WorldPlan Posts(int many, int moved = -1)
        {
            var plan = new WorldPlan();
            for (int i = 0; i < many; i++)
                plan.Placements.Add(new WorldPlacement { Piece = "post" + i % 3, Cat = "tree", Matrix = Matrix4x4.Translate(new Vector3(i * 2f, 0f, i == moved ? 1f : 0f)) });
            plan.Placements.Add(new WorldPlacement { Piece = "tile", Cat = "ground", Surface = true, Matrix = Matrix4x4.identity });
            return plan;
        }

        /// <summary>A dig changes a few pieces of the world: only those are worked out again, and no step takes more than one of them.</summary>
        [Test]
        public void AChangedWorldCostsOnlyItsNewPieces()
        {
            var book = new SceneryColumns();
            Func<string, Vector3[]> shape = _ => Post;
            Assert.AreEqual(300, Run(book.Learn(Posts(300), shape)), "one new piece a step");
            Assert.AreEqual(300, book.Worked);
            Assert.AreEqual(300, book.All.Length);
            SeeThroughCylinder[] before = book.All;

            IEnumerator next = book.Learn(Posts(300, 7), shape);
            Assert.IsTrue(next.MoveNext());
            Assert.AreSame(before, book.All, "the old columns serve until the new ones are ready");
            Assert.LessOrEqual(Run(next), 3);
            Assert.AreEqual(301, book.Worked, "299 of the 300 were known");
            Assert.AreEqual(-1.0, book.All[7].Z, 1e-6);
            for (int i = 0; i < 300; i++) Assert.AreEqual(i + 1, book.All[i].Id);
        }

        /// <summary>The next dig comes while the last one is still being worked out: nothing is done twice.</summary>
        [Test]
        public void AnUnfinishedRunIsNotLost()
        {
            var book = new SceneryColumns();
            Func<string, Vector3[]> shape = _ => Post;
            IEnumerator first = book.Learn(Posts(50), shape);
            for (int i = 0; i < 20; i++) first.MoveNext();
            Run(book.Learn(Posts(50), shape));
            Assert.AreEqual(50, book.Worked);
            Assert.AreEqual(50, book.All.Length);
        }

        /// <summary>Step by step gives the very columns the whole world gives at once.</summary>
        [Test]
        public void StepByStepIsTheSameAsAllAtOnce()
        {
            WorldPlan plan = PlanNow();
            var book = new SceneryColumns();
            Run(book.Learn(plan, WorldKitCatalog.Load()));
            CollectionAssert.AreEqual(SceneryFade.Gather(plan, WorldKitCatalog.Load()), book.All);
        }
    }
}
