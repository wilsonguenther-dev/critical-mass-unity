using System;
using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>World finish (demo/world-look), step 1: the three mistakes, each checked on what the player sees.</summary>
    public class WorldFinishTests
    {
        static WorldKitCatalog Cat => WorldKitCatalog.Load();
        static MapDef Map() => SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault());

        [TearDown]
        public void Reset() => WorldSwitches.ResetForTests();

        static WorldPlan PlanNow()
        {
            Assert.IsNotNull(Cat, WorldKitCatalog.AssetPath);
            return WorldDresser.Plan(Map(), BasesFile.Load(), Cat.Centroid, Cat.Body);
        }

        /// <summary>A placed model's points as drawn (Matrix x model), world space.</summary>
        static IEnumerable<Vector3> Points(WorldPlacement p, Func<MeshFilter, bool> keep = null)
        {
            GameObject model = Cat.Find(p.Piece);
            Assert.IsNotNull(model, p.Piece);
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (keep != null && !keep(mf)) continue;
                Matrix4x4 m = p.Matrix * (model.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix);
                foreach (Vector3 v in mf.sharedMesh.vertices) yield return m.MultiplyPoint3x4(v);
            }
        }

        /// <summary>Fails before the fix: every corner triangle lay on the void side of its cell, half a turn off.</summary>
        [Test]
        public void CornerTrianglesFillTheCornerTheyWereCutFor()
        {
            MapDef map = Map();
            bool Land(int x, int z) => x >= 0 && z >= 0 && x < map.Width && z < map.Height && WorldDresser.Solid(map.Cells[z * map.Width + x]);
            int n = 0;
            var wrong = new List<string>();
            foreach (WorldPlacement p in PlanNow().Placements.Where(q => q.Piece == "env_ground_fill_tri"))
            {
                Vector3 c = Vector3.zero;
                int k = 0;
                foreach (Vector3 v in Points(p)) { c += v; k++; }
                c /= Mathf.Max(1, k);
                int cx = (int)Math.Floor(p.SimX), cz = (int)Math.Floor(p.SimZ);
                int sx = c.x > p.SimX ? 1 : -1, sz = -c.z > p.SimZ ? 1 : -1;
                n++;
                if (!Land(cx + sx, cz) || !Land(cx, cz + sz)) wrong.Add(cx + "," + cz);
            }
            Assert.Greater(n, 100, "corner triangles on the map");
            CollectionAssert.IsEmpty(wrong, wrong.Count + " of " + n + " corner triangles leave their corner open");
        }

        /// <summary>Fails before the fix: 39 % of the bases' wall points stood on floor that fighters walk through.</summary>
        [Test]
        public void BaseWallsStandOffTheWalkableFloor()
        {
            MapDef map = Map();
            foreach (WorldPlacement p in PlanNow().Placements.Where(q => q.Piece.StartsWith("cm_layout_", StringComparison.Ordinal)))
            {
                int n = 0, inside = 0;
                foreach (Vector3 v in Points(p, mf => mf.name.Contains("cm_district_")))
                {
                    if (v.y - p.Y < 0.3f || v.y - p.Y > 1.9f) continue;
                    n++;
                    if (MapGrid.IsWalkable(map, (int)Math.Floor(v.x), (int)Math.Floor(-v.z))) inside++;
                }
                Assert.Greater(n, 1000, p.Piece + " wall points");
                Assert.Less(inside / (double)n, 0.02, p.Piece + ": share of its wall points standing on walkable floor");
            }
        }

        /// <summary>Fails before the fix: the shrine only met the Sim with the whole site turned round and eight pieces moved back.</summary>
        [Test]
        public void NoSiteNeedsTurningOrNudging()
        {
            WorldPlan plan = PlanNow();
            CollectionAssert.IsEmpty(plan.Notes, "layout repairs");
            CollectionAssert.IsEmpty(plan.DroppedBases, "pieces left out");
            foreach (WorldBreakable b in plan.Breakables) Assert.Greater(b.Cells.Count, 0, b.Family + " has Sim cells");
        }

        /// <summary>The turn is a picture change only: same pieces, same places, and the hill's crown stays as it reads today.</summary>
        [Test]
        public void TheTurnMovesNoPivotAndLeavesTheCrown()
        {
            WorldPlan on = PlanNow();
            WorldSwitches.Set(WorldSwitch.Turn);
            WorldPlan off = PlanNow();
            CollectionAssert.AreEqual(off.Counts(), on.Counts(), "pieces");
            CollectionAssert.AreEqual(off.Dressed, on.Dressed, "covered cells");
            WorldPlacement a = on.Placements.Single(p => p.Piece == "cm_hill_dais"), b = off.Placements.Single(p => p.Piece == "cm_hill_dais");
            Assert.AreEqual(b.Matrix, a.Matrix, "the crown");
            for (int i = 0; i < on.Placements.Count; i++)
                if (on.Placements[i].Cat != "base")
                    Assert.AreEqual(off.Placements[i].Matrix.GetColumn(3), on.Placements[i].Matrix.GetColumn(3), "pivot of " + on.Placements[i].Piece);
        }

        /// <summary>Fails before the fix: the shader read the shade tone at about a third of the authored strength.</summary>
        [TestCase("_MidRatio", 1)]
        [TestCase("_ShadowRatio", 2)]
        public void LeavesShowTheAuthoredTones(string prop, int tone)
        {
            var m = Resources.Load<Material>(WorldKit.ResourcePath(WorldLook.Foliage));
            Assert.IsNotNull(m, "WorldFoliage");
            ColorUtility.TryParseHtmlString(WorldKit.LeafTones[0], out Color lit);
            ColorUtility.TryParseHtmlString(WorldKit.LeafTones[tone], out Color want);
            Color ratio = m.GetColor(prop).linear, l = lit.linear;   // what the shader is handed for a colour property
            Color seen = new Color(l.r * ratio.r, l.g * ratio.g, l.b * ratio.b, 1f).gamma;
            Assert.AreEqual(want.r, seen.r, 0.01f, "red");
            Assert.AreEqual(want.g, seen.g, 0.01f, "green");
            Assert.AreEqual(want.b, seen.b, 0.01f, "blue");
        }

        [Test]
        public void SwitchesParse()
        {
            Assert.AreEqual(WorldSwitch.None, WorldSwitches.Parse(new[] { "game" }));
            Assert.AreEqual(WorldSwitch.All, WorldSwitches.Parse(new[] { "game", "-worldOff" }));
            Assert.AreEqual(WorldSwitch.All, WorldSwitches.Parse(new[] { "-worldOff", "-other" }));
            Assert.AreEqual(WorldSwitch.Turn | WorldSwitch.Leaves, WorldSwitches.Parse(new[] { "-worldOff", "turn, LEAVES,nonsense,64000" }));
        }
    }
}
