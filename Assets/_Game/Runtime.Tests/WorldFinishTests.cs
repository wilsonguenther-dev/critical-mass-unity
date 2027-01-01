using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Game;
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
                double x = (i % cols + 0.5) / WorldField.TexelsPerUnit - WorldField.HillX, z = (i / cols + 0.5) / WorldField.TexelsPerUnit - WorldField.HillZ;
                double r = System.Math.Sqrt(x * x + z * z);
                // 0.4: half a stone past the collar, as WorldField.Collar has it (this said 0.5, a tenth more than is cleared)
                if (r > WorldField.RingEdge + WorldField.CollarWidth + 0.4) Assert.AreEqual(before[i].r, after[i].r, "path distance");
                else Assert.GreaterOrEqual(after[i].r, 5f, "no paving in the ring's collar");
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

        /// <summary>Anisotropic reads of a tile whose place jumps (the lane's cobbles, the grain) cost a software renderer minutes a picture.</summary>
        [Test]
        public void ASoftwareRendererReadsNoTileSideways()
        {
            foreach (string cpu in new[] { "llvmpipe (LLVM 15.0.7, 256 bits)", "Microsoft Basic Render Driver", "SwiftShader Device (LLVM 10.0.0)" })
                Assert.AreEqual(0, WorldFinish.SidewaysReads(2, cpu), cpu);
            foreach (string chip in new[] { "Intel(R) UHD Graphics 620", "Apple M1", "NVIDIA GeForce GTX 1050", "AMD Radeon(TM) Graphics" })
                Assert.AreEqual(2, WorldFinish.SidewaysReads(2, chip), chip + " keeps the sharper picture");
        }

        /// <summary>Every tile the world's shaders are handed has gone through that.</summary>
        [Test]
        public void EveryTileComesThroughTheOneDoor()
        {
            var m = new Material(Shader.Find("CM/WorldGround"));
            try
            {
                WorldSwitches.Set(WorldSwitch.None);
                Assert.IsTrue(WorldFinish.BindGround(m));
                foreach (var (prop, tile) in WorldFinish.GroundTiles)
                {
                    Texture t = m.GetTexture(prop);
                    Assert.AreSame(WorldFinish.Tile(tile), t, tile);
                    Assert.AreEqual(WorldFinish.SidewaysReads(t.anisoLevel, SystemInfo.graphicsDeviceName), t.anisoLevel, tile);
                }
                Texture2D grain = WorldFinish.GrainSheet();
                Assert.AreSame(WorldFinish.Tile(WorldFinish.GrainTile), grain);
                Assert.AreEqual(WorldFinish.SidewaysReads(grain.anisoLevel, SystemInfo.graphicsDeviceName), grain.anisoLevel, "the grain");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(m);
            }
            // A tile loaded past WorldFinish.Tile would miss it.
            foreach (string f in Directory.GetFiles(Path.Combine(Application.dataPath, "_Game/Runtime"), "*.cs", SearchOption.AllDirectories))
                if (Path.GetFileName(f) != "WorldFinish.cs") StringAssert.DoesNotContain("World/Finish", File.ReadAllText(f), Path.GetFileName(f));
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
        public void TheHillsStoneFloorIsCalmerThanOtherStone()
        {
            Vector4 floor = WorldFinish.HillFloor;
            Assert.AreEqual(WorldField.HillX, floor.x, 1e-4);
            Assert.AreEqual(-WorldField.HillZ, floor.y, 1e-4, "Unity z is the sim's, turned round");
            Assert.AreEqual(WorldField.RingEdge, Mathf.Sqrt(floor.z), 1e-3);
            Assert.That(floor.w, Is.InRange(0.2f, 0.5f), "a third of the strokes stays: calm, not bare");
            string shader = File.ReadAllText(Path.Combine(Application.dataPath, "_Game/Art/Shaders/CMToon.shader"));
            StringAssert.Contains("_CMHillFloor.w", shader);
        }

        // ------------------------------------------------------------------------------------------- step 5: crowns
        [Test]
        public void ACrownFillsTheSameBoxAndIsAlwaysTheSame()
        {
            WorldKitCatalog kit = WorldKitCatalog.Load();
            if (kit == null || kit.Find("env_tree_round_l") == null) Assert.Ignore("kit not imported");
            foreach (string piece in new[] { "env_bush", "env_bush_berry", "env_tree_gnarl", "env_tree_oak", "env_tree_round_l", "env_tree_round_s", "env_tree_tall_l", "env_tree_tall_s", "env_tree_pine", "env_stump" })
            foreach (CrownMesh.Detail detail in new[] { CrownMesh.Detail.Light, CrownMesh.Detail.Middle, CrownMesh.Detail.Full })
            for (int shape = 0; shape < CrownMesh.Shapes; shape++)
            {
                Mesh m = kit.Find(piece).GetComponentInChildren<MeshFilter>(true).sharedMesh;
                int[] tri = m.GetTriangles(0);
                CrownMesh.Kind kind = CrownMesh.KindOf(piece).Value;
                CrownMesh.Shape a = CrownMesh.Grow(m.vertices, m.normals, m.colors32, null, tri, detail, shape, kind), b = CrownMesh.Grow(m.vertices, m.normals, m.colors32, null, tri, detail, shape, kind);
                Assert.IsNotNull(a, piece);
                CollectionAssert.AreEqual(a.V, b.V, piece + " grows the same every time");
                CollectionAssert.AreEqual(a.T, b.T, piece);
                Bounds was = BoundsOf(m.vertices, tri), now = BoundsOf(a.V, a.T);
                Assert.Less(Mathf.Abs(was.max.y - now.max.y), 0.02f, piece + " " + detail + " height");
                Assert.Less(Mathf.Max(was.min.x - now.min.x, now.max.x - was.max.x, Mathf.Max(was.min.z - now.min.z, now.max.z - was.max.z), was.min.y - now.min.y), 0.02f, piece + " " + detail + " stays in its place");
                Assert.LessOrEqual(a.T.Length / 3, detail == CrownMesh.Detail.Full ? 2300 : detail == CrownMesh.Detail.Middle ? 1400 : 850, piece + " " + detail);
                Assert.AreEqual(a.V.Length, a.Sway.Length, piece + ": every point has its wind");
                // Clumps first: five to nine a tree, each one piece in the wind with its own middle; the ground holds the foot still.
                int lowest = System.Array.IndexOf(a.V, a.V.OrderBy(q => q.y).First());
                Vector2 trunk = new Vector2(a.Sway[lowest].x, a.Sway[lowest].y);
                int clumps = kind == CrownMesh.Kind.Pine ? a.Sway.Where((w, q) => w.z > 0f && a.C[q].g > a.C[q].r).GroupBy(w => w.z).Count(g => g.Count() >= 40)
                    : a.Sway.Select(w => new Vector2(w.x, w.y)).Distinct().Count(w => (w - trunk).magnitude > 1e-4f);
                if (kind == CrownMesh.Kind.Stump) Assert.IsTrue(a.Sway.All(w => w.z == 0f), "a stump stands still");
                else if (kind == CrownMesh.Kind.Pine) Assert.AreEqual(4, clumps, "the pine's tiers");
                else if (kind == CrownMesh.Kind.Bush || kind == CrownMesh.Kind.BerryBush) Assert.AreEqual(3, clumps, piece);
                else Assert.That(clumps, Is.InRange(5, 9), piece + " " + detail);
                for (int k = 0; k < a.V.Length; k++)
                    if (kind != CrownMesh.Kind.Bush && kind != CrownMesh.Kind.BerryBush && a.V[k].y < was.min.y + was.size.y * 0.1f) Assert.Less(a.Sway[k].z, 0.05f, piece + " roots hold");
                Assert.IsTrue(a.N.All(n => Mathf.Abs(n.magnitude - 1f) < 0.01f), piece + " normals");
                Assert.IsTrue(a.V.All(v => !float.IsNaN(v.x + v.y + v.z)), piece);
            }
        }

        /// <summary>In the demo only a bulb looks as if there were something to pick up: no bush has berries, and none is as bright a yellow-green.</summary>
        [Test]
        public void InTheDemoABushLooksLikeNothingToUse()
        {
            WorldKitCatalog kit = WorldKitCatalog.Load();
            if (kit == null || kit.Find("env_bush_berry") == null) Assert.Ignore("kit not imported");
            foreach (string piece in new[] { "env_bush", "env_bush_berry" })
            {
                Mesh m = kit.Find(piece).GetComponentInChildren<MeshFilter>(true).sharedMesh;
                CrownMesh.Kind own = CrownMesh.KindOf(piece).Value, demo = CrownMesh.InTheDemo(own);
                CrownMesh.Shape a = CrownMesh.Grow(m.vertices, m.normals, m.colors32, null, m.GetTriangles(0), CrownMesh.Detail.Middle, 0, own);
                CrownMesh.Shape b = CrownMesh.Grow(m.vertices, m.normals, m.colors32, null, m.GetTriangles(0), CrownMesh.Detail.Middle, 0, demo);
                Assert.IsFalse(b.C.Any(c => c.b > c.g), piece + " has berries");
                Assert.Less(b.C.Max(c => c.r + c.g), a.C.Max(c => c.r + c.g) * 0.85f, piece + " is duller than in the full game");
            }
            foreach (CrownMesh.Kind k in new[] { CrownMesh.Kind.Round, CrownMesh.Kind.Tall, CrownMesh.Kind.Oak, CrownMesh.Kind.Bent, CrownMesh.Kind.Pine, CrownMesh.Kind.Stump }) Assert.AreEqual(k, CrownMesh.InTheDemo(k), "the trees stay");
        }

        static Bounds BoundsOf(Vector3[] v, int[] tri)
        {
            var b = new Bounds(v[tri[0]], Vector3.zero);
            foreach (int i in tri) b.Encapsulate(v[i]);
            return b;
        }

        /// <summary>The match camera sees grown trees at every quality and distance; the detail follows the quality.</summary>
        [Test]
        public void EveryQualityGrowsItsTreesAtEveryDistance()
        {
            try
            {
                WorldSwitches.Set(WorldSwitch.None);
                foreach (string piece in new[] { "env_tree_oak", "env_tree_pine", "env_bush" })
                    for (int l = 0; l < SceneryLod.Levels; l++)
                    {
                        Assert.AreEqual((int)CrownMesh.Detail.Light, SceneryLod.CrownAt(piece, FramePolicy.LevelLow, l));
                        Assert.AreEqual((int)CrownMesh.Detail.Middle, SceneryLod.CrownAt(piece, FramePolicy.LevelMedium, l));
                        Assert.AreEqual((int)CrownMesh.Detail.Full, SceneryLod.CrownAt(piece, FramePolicy.LevelMedium + 1, l));
                    }
                Assert.AreEqual(-1, SceneryLod.CrownAt("env_rocks", FramePolicy.LevelMedium + 1, 0));
                WorldSwitches.Set(WorldSwitch.Crowns);
                Assert.AreEqual(-1, SceneryLod.CrownAt("env_tree_oak", FramePolicy.LevelMedium + 1, 0), "switched off");
            }
            finally { WorldSwitches.Set(WorldSwitch.None); }
        }

        /// <summary>All the trees and bushes of the map together, on Low: a small part of its 1.4 million triangles, in all three shapes.</summary>
        [Test]
        public void LowPaysForItsTreesAndEveryShapeIsUsed()
        {
            WorldKitCatalog kit = WorldKitCatalog.Load();
            if (kit == null || kit.Find("env_tree_round_l") == null) Assert.Ignore("kit not imported");
            WorldPlan plan = WorldDresser.Plan(Map(), BasesFile.Load(), Cat.Centroid, Cat.Body);
            int total = 0;
            var shapes = new HashSet<int>();
            foreach (WorldPlacement p in plan.Placements.Where(q => SceneryLod.CrownAt(q.Piece, FramePolicy.LevelLow, 2) >= 0))
            {
                Mesh m = kit.Find(p.Piece).GetComponentInChildren<MeshFilter>(true).sharedMesh;
                int shape = SceneryLod.CrownShape(p.SimX, p.SimZ);
                shapes.Add(shape);
                total += CrownMesh.Grow(m.vertices, m.normals, m.colors32, null, m.GetTriangles(0), CrownMesh.Detail.Light, shape, CrownMesh.KindOf(p.Piece).Value).T.Length / 3;
            }
            Assert.Less(total, 44000, "of 1,400,000");
            Assert.AreEqual(CrownMesh.Shapes, shapes.Count);
        }

        // ------------------------------------------------------------------------------------------- step 6: edges, cliff, water, clouds, lines
        [Test]
        public void ABevelIsMarkedWithoutBleedingOverTheWallBesideIt()
        {
            // A wall (0 1 2), and a thin slanted strip (1 2 3 and 2 4 3) along its top that shares two corners with it.
            var v = new[] { new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(0, 1.04f, 0.04f), new Vector3(1, 1.04f, 0.04f) };
            var subs = new[] { new[] { 0, 1, 2, 1, 3, 2, 2, 3, 4 } };
            Assert.IsFalse(WornEdges.IsBevel(v[0], v[1], v[2]), "the wall");
            Assert.IsTrue(WornEdges.IsBevel(v[1], v[3], v[2]), "the strip");
            Assert.IsTrue(WornEdges.Find(v, subs, out List<int> from, out List<bool> marked));
            Assert.AreEqual(7, from.Count, "the two shared corners are doubled");
            for (int k = 0; k < 3; k++) Assert.IsFalse(marked[subs[0][k]], "the wall keeps clean corners");
            for (int k = 3; k < 9; k++) Assert.IsTrue(marked[subs[0][k]], "the strip is marked all over");
            Vector3 At(int k) => v[from[subs[0][k]]];
            Assert.AreEqual(v[1], At(3)); Assert.AreEqual(v[3], At(4)); Assert.AreEqual(v[2], At(5)); Assert.AreEqual(v[4], At(8));
            var flat = new[] { new[] { 0, 1, 2 } };
            Assert.IsFalse(WornEdges.Find(v, flat, out _, out _), "no bevel, nothing to do");
        }

        /// <summary>World polish 1: no flat green lump is left on the hill's and the pads' stones, the hill's grass ring has the ground's
        /// calm green, some stone edges carry moss, and it never adds a triangle.</summary>
        [TestCase("cm_hill_dais")]
        [TestCase("cm_respawn_pad")]
        public void MossBelongsToTheStoneEdges(string piece)
        {
            Assert.IsTrue(StoneMoss.Wanted(piece));
            Mesh mesh = WorldKitCatalog.Load().Find(piece).GetComponentInChildren<MeshFilter>(true).sharedMesh;
            var subs = new int[mesh.subMeshCount][];
            for (int s = 0; s < subs.Length; s++) subs[s] = mesh.GetTriangles(s);
            Assert.IsTrue(WornEdges.Find(mesh.vertices, subs, out List<int> from, out List<bool> marked));
            Vector3[] v0 = mesh.vertices;
            Color32[] c0 = mesh.colors32;
            var v = new Vector3[from.Count];
            var c = new Color32[from.Count];
            var uv = new Vector2[from.Count];
            for (int i = 0; i < v.Length; i++) { v[i] = v0[from[i]]; c[i] = c0[from[i]]; uv[i] = marked[i] ? new Vector2(WornEdges.Mark, 0f) : Vector2.zero; }
            int before = 0, after = 0, moss = 0;
            foreach (int[] s in subs) before += s.Length;
            Assert.Greater(StoneMoss.Settle(v, c, uv, subs), 4, "lumps taken off");
            foreach (int[] s in subs) after += s.Length;
            Assert.Less(after, before);
            foreach (Color32 k in c) if (k.r == StoneMoss.Moss.r && k.g == StoneMoss.Moss.g && k.b == StoneMoss.Moss.b) moss++;
            Assert.Greater(moss, 0, "moss on a stone's edge");
        }

        [Test]
        public void EachPartOfTheFinishHasItsOwnSwitchAndCharactersTakeNone()
        {
            try
            {
                WorldSwitches.Set(WorldSwitch.None);
                Assert.AreEqual(new Vector4(1, 0, 0, 1), WorldFinish.FinishOf(WorldLook.Structure));
                Assert.AreEqual(new Vector4(0, 0, 0, 1), WorldFinish.FinishOf(WorldLook.Foliage));
                Assert.AreEqual(2f, WorldFinish.FinishOf(WorldLook.Flat).z, "clouds");
                Assert.AreEqual(Vector4.zero, WorldFinish.FinishOf(WorldLook.Crystal), "crystals keep the strong line");
                Assert.AreEqual(1f, WorldFinish.FinishOf(WorldLook.Water).z);
                Assert.AreEqual(1f, WorldFinish.RockFinish(true).y);
                Assert.AreEqual(0f, WorldFinish.RockFinish(false).y, "blocks are not cliffs");
                WorldSwitches.Set(WorldSwitch.Edges | WorldSwitch.Cliff | WorldSwitch.Water | WorldSwitch.Clouds | WorldSwitch.Lines);
                foreach (WorldLook look in WorldKit.AllLooks) Assert.AreEqual(Vector4.zero, WorldFinish.FinishOf(look), look.ToString());
                Assert.AreEqual(Vector4.zero, WorldFinish.RockFinish(true));
                var m = new Material(Shader.Find("CM/Toon"));
                Assert.AreEqual(Vector4.zero, m.GetVector("_Finish"), "off on every other CM/Toon material");
                UnityEngine.Object.DestroyImmediate(m);
            }
            finally { WorldSwitches.Set(WorldSwitch.None); }
        }

        [Test]
        public void TheIslandsSidesKnowHowDeepTheyAre()
        {
            var skirt = new IslandSkirt();
            skirt.Build(WorldDresser.Plan(Map(), BasesFile.Load()));
            Assert.Greater(skirt.Parts.Count, 0);
            float deepest = 0f;
            foreach (IslandSkirt.Part p in skirt.Parts.Values)
                foreach (Vector2 w in p.W) { Assert.GreaterOrEqual(w.y, -0.01f); deepest = Mathf.Max(deepest, w.y); }
            Assert.Greater(deepest, 4f);
        }

        // ------------------------------------------------------------------------------------------- step 7: life
        [Test]
        public void OnlyTheClothOfABannerMoves()
        {
            Vector3 min = new Vector3(-0.52f, 1f, 0.06f), max = new Vector3(0.52f, 2.75f, 0.59f);
            Assert.AreEqual(0f, WorldView.ClothWeight(min, max, new Vector3(0f, 1.5f, -0.05f)), "the pole behind it");
            Assert.AreEqual(0f, WorldView.ClothWeight(min, max, new Vector3(0.6f, 2.9f, 0f)), "the rod");
            Assert.AreEqual(0f, WorldView.ClothWeight(min, max, new Vector3(0f, 2.75f, 0.1f)), 1e-4f, "where it hangs");
            Assert.AreEqual(1f, WorldView.ClothWeight(min, max, new Vector3(0f, 1f, 0.5f)), 1e-4f, "its foot");
            Assert.Greater(WorldView.ClothWeight(min, max, new Vector3(0f, 2f, 0.3f)), 0.2f, "the emblem goes with it");
            Assert.AreEqual(0f, WorldView.ClothWeight(Vector3.one * 1e9f, Vector3.one * -1e9f, Vector3.zero), "no cloth at all");
            try
            {
                WorldSwitches.Set(WorldSwitch.None);
                Assert.AreEqual(8, WorldKit.SwayKind("cm_banner"));
                WorldFinish.ApplyLife();
                Assert.AreEqual(1f, Shader.GetGlobalFloat("_CMLife"));
                WorldSwitches.Set(WorldSwitch.Life);
                Assert.AreEqual(0, WorldKit.SwayKind("cm_banner"), "still when switched off");
                WorldFinish.ApplyLife();
                Assert.AreEqual(0f, Shader.GetGlobalFloat("_CMLife"));
            }
            finally { WorldSwitches.Set(WorldSwitch.None); Shader.SetGlobalFloat("_CMLife", 0f); }
        }

        [Test]
        public void TheGrassOnLowHearsTheNearestFeetAndNothingInTheSimChanges()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            World w = World.CreateWorld(new WorldOptions { Seed = cfg.Seed, TeamSize = cfg.TeamSize, HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = cfg });
            double[] x = (double[])w.X.Clone(), z = (double[])w.Z.Clone();
            var feet = new Vector4[CriticalMass.Runtime.View.Reactions.ForceField.FeetMax];
            var centre = new Vector2((float)w.X[0], -(float)w.Z[0]);
            int n = CriticalMass.Runtime.View.Reactions.ForceField.PickFeet(w, 1.0, centre, feet);
            Assert.AreEqual(Mathf.Min(feet.Length, Enumerable.Range(0, w.ActorCount).Count(i => w.Actors[i].Alive)), n);
            Assert.AreEqual(centre.x, feet[0].x, 1e-3f, "nearest first");
            for (int i = 1; i < n; i++)
                Assert.GreaterOrEqual((new Vector2(feet[i].x, feet[i].y) - centre).magnitude + 1e-3f, (new Vector2(feet[i - 1].x, feet[i - 1].y) - centre).magnitude);
            CollectionAssert.AreEqual(x, w.X, "only read");
            CollectionAssert.AreEqual(z, w.Z, "only read");
        }

        // ------------------------------------------------------------------------------------------- step 4: contact shade
        [Test]
        public void AStandingBlockGetsASeamAndLosesItWhenItIsGone()
        {
            MapDef map = Map();
            var plan = new WorldPlan { Width = map.Width, Height = map.Height };   // no models, no ledges: only the grid's own blocks
            int cx = (int)map.Hill.X + 6, cz = (int)map.Hill.Z, i = cz * map.Width + cx;
            byte[] cells = map.Cells.Select(c => c == Cell.Void ? Cell.Void : Cell.Floor).ToArray();
            var lift = new sbyte[cells.Length];
            var shade = new ContactShade();
            byte At(byte[] px, double x, double z) => px[(int)(z * ContactShade.TexelsPerUnit) * map.Width * ContactShade.TexelsPerUnit + (int)(x * ContactShade.TexelsPerUnit)];
            byte[] before = shade.Compute(plan, cells, lift, map.Height01, _ => null);
            Assert.IsTrue(before.All(b => b == 0), "bare floor has no seam");
            lift[i] = 1;   // a stacked block
            byte[] with = shade.Compute(plan, cells, lift, map.Height01, _ => null);
            Assert.Greater(At(with, cx - 0.1, cz + 0.5), 60, "dark right at its foot");
            Assert.Less(At(with, cx - 0.4, cz + 0.5), At(with, cx - 0.1, cz + 0.5), "fading out");
            Assert.AreEqual(0, At(with, cx - 1.5, cz + 0.5), "gone a unit and a half away");
            Assert.LessOrEqual(with.Max(), (byte)(ContactShade.Strongest * 255 + 1), "never black");
            lift[i] = 0;
            CollectionAssert.AreEqual(before, shade.Compute(plan, cells, lift, map.Height01, _ => null), "dug away again");
            cells[i] = Cell.Barricade;
            Assert.Greater(At(shade.Compute(plan, cells, lift, map.Height01, _ => null), cx - 0.1, cz + 0.5), 60, "a barricade too");
            lift[i] = -1; cells[i] = Cell.Floor;
            CollectionAssert.AreEqual(before, shade.Compute(plan, cells, lift, map.Height01, _ => null), "a pit is not a block");
        }

        [Test]
        public void AModelsFootIsItsOutlineJustOverTheGround()
        {
            var pts = new List<Vector3>();
            ContactShade.Cut(new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 0.1f, 1), pts);
            Assert.AreEqual(0, pts.Count, "flat pieces leave none");
            ContactShade.Cut(new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0), pts);
            Assert.Greater(pts.Count, 5, "a wall leaves a line");
            Assert.IsTrue(pts.All(v => Mathf.Abs(v.y - ContactShade.CutHeight) < 1e-4f), "in the plane");
            Assert.AreEqual(0.8f, pts.Max(v => v.x) - pts.Min(v => v.x), 0.01f, "as long as the wall is there");
        }

        [Test]
        public void SwitchesParse()
        {
            Assert.AreEqual(WorldSwitch.None, WorldSwitches.Parse(new[] { "game" }));
            Assert.AreEqual(WorldSwitch.All, WorldSwitches.Parse(new[] { "game", "-worldOff" }));
            Assert.AreEqual(WorldSwitch.All, WorldSwitches.Parse(new[] { "-worldOff", "-other" }));
            Assert.AreEqual(WorldSwitch.Turn | WorldSwitch.Leaves, WorldSwitches.Parse(new[] { "-worldOff", "turn, LEAVES,nonsense,65536" }), "unknown words and a number past the last switch are left out");
            foreach (WorldSwitch s in System.Enum.GetValues(typeof(WorldSwitch)))
                Assert.AreEqual(s, WorldSwitches.ParseList(s.ToString().ToLowerInvariant()), "every step can be named: " + s);
            Assert.Less((int)WorldSwitch.All, 65536, "a new step: take the next power of two above as the number past the last switch");
        }
    }
}
