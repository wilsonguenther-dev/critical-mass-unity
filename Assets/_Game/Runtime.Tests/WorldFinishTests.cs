using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CriticalMass.Runtime.Camera;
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

        /// <summary>Fails before the fix: the crown lay 135 degrees round from the default match camera, 45 from the classic one.</summary>
        [Test]
        public void TheHillsCrownStandsUprightForTheMatchCamera()
        {
            Assert.AreEqual(CameraHeading.UnityYaw(CameraHeading.CreatorAngleIsDefault ? CameraHeading.Creator : CameraHeading.Classic), WorldDresser.MatchCameraYaw, "the default camera");
            WorldPlan plan = PlanNow();
            foreach (double yaw in new[] { WorldDresser.MatchCameraYaw, CameraHeading.UnityYaw(CameraHeading.Classic) })
            {
                if (yaw != WorldDresser.MatchCameraYaw) WorldDresser.FaceCrown(plan, yaw);
                Matrix4x4 m = plan.Placements.Single(p => p.Piece == WorldDresser.CrownPiece).Matrix;
                Vector3 points = m.MultiplyVector(Vector3.forward), up = Quaternion.Euler(0f, (float)yaw, 0f) * Vector3.forward;
                Assert.Greater(Vector3.Dot(points, up), 0.999f, "the crown's points lie toward the top of the screen, camera yaw " + yaw);
                Assert.AreEqual(1f, m.MultiplyVector(Vector3.up).y, 1e-5f, "flat on the hill");
            }
        }

        /// <summary>The turn is a picture change only: same pieces, same places; the hill's crown turns on the spot.</summary>
        [Test]
        public void TheTurnMovesNoPivot()
        {
            WorldPlan on = PlanNow();
            WorldSwitches.Set(WorldSwitch.Turn);
            WorldPlan off = PlanNow();
            CollectionAssert.AreEqual(off.Counts(), on.Counts(), "pieces");
            CollectionAssert.AreEqual(off.Dressed, on.Dressed, "covered cells");
            // By place, not by order: the ring's pieces are listed round the hill and swap names when turned.
            string Where(WorldPlacement p) => p.Piece + " " + Mathf.RoundToInt(p.Matrix.m03 * 50f) + " " + Mathf.RoundToInt(p.Matrix.m13 * 50f) + " " + Mathf.RoundToInt(p.Matrix.m23 * 50f);
            // The shrine's six floor glows are the one exception: they lay across the yard from their braziers, now beside them.
            string[] Places(WorldPlan p) => p.Placements.Where(q => q.Piece != "cm_light_pool").Select(Where).ToArray();
            CollectionAssert.AreEquivalent(Places(off), Places(on), "every piece stands where it stood");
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

        // ------------------------------------------------------------------------------------------- step 2: the painted ground
        static Color[] Pixels(string tile, out int w)
        {
            string path = Path.Combine(Application.dataPath, "_Game/Resources/" + WorldFinish.Dir + tile + ".png");
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Assert.IsTrue(t.LoadImage(File.ReadAllBytes(path)), path);
            w = t.width;
            Color[] px = t.GetPixels();
            UnityEngine.Object.DestroyImmediate(t);
            return px;
        }

        static float Luma(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        /// <summary>How well a fighter reads rests on the ground's average colour, so the paint may not move it, only play around it.</summary>
        [TestCase("ground_grass", 0.05f)]
        [TestCase("ground_dirt", 0.05f)]
        [TestCase("ground_stone", 0.05f)]
        public void PaintKeepsTheAverageGroundColour(string tile, float maxSpread)
        {
            Color[] px = Pixels(tile, out _);
            if (tile == "ground_stone") px = px.Where(c => c.a > 0.4f).ToArray();   // the stones; the joints between them are meant to be darker
            float mean = px.Average(Luma) * 2f, spread = Mathf.Sqrt(px.Average(c => (Luma(c) * 2f - mean) * (Luma(c) * 2f - mean)));
            Debug.Log($"[world finish] {tile}: mean {mean:0.000}, spread {spread:0.000}");
            Assert.AreEqual(1f, mean, 0.02f, "average amount (1 = the flat colour)");
            Assert.Less(spread, maxSpread * 2f, "quiet paint");
        }

        [Test]
        public void TheStoneTileHoldsSixtyFourWholeStones()
        {
            Color[] px = Pixels("ground_stone_id", out int w);
            var n = new int[64];
            foreach (Color c in px) n[Mathf.RoundToInt(c.r * 255f)]++;
            Assert.AreEqual(512, w);
            Assert.IsTrue(n.All(k => k > 512), "every stone has its pixels");
        }

        /// <summary>All 132 flat plates of the layout end up in the map, and nothing else of the map changes.</summary>
        [Test]
        public void TheFlatPlatesArePaintedIn()
        {
            WorldPlan plan = WorldDresser.Plan(Map(), BasesFile.Load(), Cat.Centroid, Cat.Body, true);
            Color[] before = WorldField.Compute(plan, out int cols, out int rows), after = (Color[])before.Clone();
            int plates = plan.Placements.Count(p => WorldField.IsPlate(p.Piece));
            Assert.AreEqual(plates, WorldField.Paint(after, cols, rows, plan.Placements));
            Assert.Greater(plates, 100, "plates in the layout");
            foreach (WorldPlacement p in plan.Placements.Where(q => WorldField.IsPlate(q.Piece)))
            {
                Color c = after[(int)(p.SimZ * WorldField.TexelsPerUnit) * cols + (int)(p.SimX * WorldField.TexelsPerUnit)];
                Assert.Greater(Mathf.Max(Mathf.Abs(c.g), c.b), 0.5f, p.Piece + " at " + p.SimX + ", " + p.SimZ);
            }
            for (int i = 0; i < before.Length; i++)
            {
                Assert.AreEqual(before[i].r, after[i].r, "path distance");
                Assert.AreEqual(before[i].a, after[i].a, "shade");
                Assert.GreaterOrEqual(after[i].b, before[i].b, "dirt is only added");
            }
        }

        [Test]
        public void TheGroundSwitchPutsTheOldGroundBack()
        {
            var m = new Material(Shader.Find("CM/WorldGround"));
            try
            {
                WorldSwitches.Set(WorldSwitch.Ground);
                Assert.IsFalse(WorldFinish.BindGround(m));
                Assert.IsFalse(m.IsKeywordEnabled(WorldFinish.PaintedKeyword));
                WorldSwitches.Set(WorldSwitch.None);
                Assert.IsTrue(WorldFinish.BindGround(m), "every tile is in Resources/" + WorldFinish.Dir);
                Assert.IsTrue(m.IsKeywordEnabled(WorldFinish.PaintedKeyword));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(m);
            }
        }

        // ------------------------------------------------------------------------------------------- step 3: the grain
        [Test]
        public void TheGrainSheetIsBalanced()
        {
            float mean = Pixels(WorldFinish.GrainTile, out int w).Average(c => c.r);
            Assert.AreEqual(1024, w);
            Assert.AreEqual(0.5f, mean, 0.01f, "average 0.5 = unchanged, so stone and wood keep their brightness");
        }

        [Test]
        public void OnlySceneryMadeOfStoneWoodAndClothTakesGrain()
        {
            foreach (WorldLook look in new[] { WorldLook.Ground, WorldLook.Foliage, WorldLook.Water, WorldLook.Crystal, WorldLook.GlowDecal, WorldLook.ShadowDecal, WorldLook.Pool })
                Assert.AreEqual(0f, WorldFinish.GrainOf(look), look.ToString());
            Assert.Greater(WorldFinish.GrainOf(WorldLook.Structure), 0f);
            // Characters and the shader's own default: none.
            var m = new Material(Shader.Find("CM/Toon"));
            try
            {
                Assert.AreEqual(0f, m.GetFloat("_GrainAmount"), "CM/Toon default");
                WorldSwitches.Set(WorldSwitch.Grain);
                Assert.IsFalse(WorldFinish.AddGrain(m, 0.34f), "switched off");
                Assert.AreEqual(0f, m.GetFloat("_GrainAmount"));
                WorldSwitches.Set(WorldSwitch.None);
                Assert.IsTrue(WorldFinish.AddGrain(m, 0.34f), "Resources/" + WorldFinish.Dir + WorldFinish.GrainTile);
                Assert.AreEqual(0.34f, m.GetFloat("_GrainAmount"), 1e-4f);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(m);
            }
            foreach (string f in Directory.GetFiles(Path.Combine(Application.dataPath, "_Game/Resources/Toon"), "*.mat"))
                StringAssert.DoesNotContain("_GrainAmount", File.ReadAllText(f), "no character material asks for grain: " + Path.GetFileName(f));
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
