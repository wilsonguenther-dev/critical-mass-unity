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
    /// <summary>World polish 2 is off by default, adds only low plants off the lanes, and changes no team colour and no walkable edge.</summary>
    public sealed class WorldPolish2Tests
    {
        [SetUp]
        public void Off() { WorldPolish2.Set(false); IslandSkirt.Heavy = IslandSkirt.Plain = false; }

        [TearDown]
        public void Reset() { WorldPolish2.Set(false); IslandSkirt.Heavy = IslandSkirt.Plain = false; }

        static MapDef Map() => SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault());
        static WorldPlan PlanNow(MapDef map) => WorldDresser.Plan(map, BasesFile.Load(), WorldKitCatalog.Load().Centroid, WorldKitCatalog.Load().Body, true);

        [Test]
        public void OnlyTheFlagTurnsItOn()
        {
            Assert.IsFalse(WorldPolish2.Parse(null));
            Assert.IsFalse(WorldPolish2.Parse(new[] { "Game", "-worldTour" }));
            Assert.IsTrue(WorldPolish2.Parse(new[] { "Game", WorldPolish2.Flag }));
        }

        [Test]
        public void ThePlanAndTheMapStayAsTheyWere()
        {
            MapDef map = Map();
            WorldPlan plan = PlanNow(map);
            string before = plan.Hash();
            byte[] cells = (byte[])map.Cells.Clone();
            double[] height = (double[])map.Height01.Clone();
            WorldPolish2.Set(true);
            List<WorldPlacement> a = WorldPolish2.Extras(plan, map), b = WorldPolish2.Extras(plan, map);
            Assert.AreEqual(before, plan.Hash(), "the plan is not touched");
            Assert.AreEqual(before, PlanNow(map).Hash(), "nor is a plan made while it is on");
            CollectionAssert.AreEqual(cells, map.Cells);
            CollectionAssert.AreEqual(height, map.Height01);
            Assert.AreEqual(a.Count, b.Count);
            for (int i = 0; i < a.Count; i++) { Assert.AreEqual(a[i].Piece, b[i].Piece); Assert.AreEqual(a[i].SimX, b[i].SimX); Assert.AreEqual(a[i].SimZ, b[i].SimZ); }
        }

        [Test]
        public void PlantsAreLowAndOffTheLanes()
        {
            MapDef map = Map();
            WorldPlan plan = PlanNow(map);
            List<WorldPlacement> all = WorldPolish2.Extras(plan, map);
            Assert.Greater(all.Count, 300);
            Assert.Less(all.Count, 1500);
            var top = new Dictionary<string, float>();
            int triangles = 0;
            foreach (WorldPlacement p in all)
            {
                GameObject model = WorldKitCatalog.Load().Find(p.Piece);
                Assert.IsNotNull(model, p.Piece + " is in the kit");
                MeshFilter mf = model.GetComponentInChildren<MeshFilter>(true);
                Mesh mesh = mf.sharedMesh;
                triangles += (int)(mesh.GetIndexCount(0) / 3);
                if (!top.TryGetValue(p.Piece, out float h))
                {
                    Matrix4x4 m = model.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;   // the importer may turn or scale the mesh
                    h = float.MinValue;
                    foreach (Vector3 v in mesh.vertices) h = Mathf.Max(h, m.MultiplyPoint3x4(v).y);
                    top[p.Piece] = h;
                }
                Assert.IsTrue(WorldPolish2.IsFlat(p.Piece), p.Piece + " is a plant");
                int cx = (int)Math.Floor(p.SimX), cz = (int)Math.Floor(p.SimZ);
                if (map.Cells[cz * map.Width + cx] != Cell.Floor) continue;   // the fringe over the rim
                double onGround = p.Y + h * p.Matrix.GetColumn(1).magnitude - map.Height01[cz * map.Width + cx];
                Assert.LessOrEqual(onGround, WorldPolish2.MostOnGround + 0.045, p.Piece + " at " + p.SimX + ", " + p.SimZ);
                if (p.Y >= map.Height01[cz * map.Width + cx]) Assert.GreaterOrEqual(WorldDresser.PathDist(plan, p.SimX, p.SimZ), WorldPolish2.PlantsFromLane, "off the lane");
            }
            Assert.Less(triangles, 40000, "all the plants of the map together");
            Debug.Log("[WorldPolish2] " + all.Count + " plants, " + triangles + " triangles");
        }

        [Test]
        public void TeamColoursAndLightsAreNeverRepainted()
        {
            foreach (byte code in new byte[] { 32, 64, 96, 128, 160, 192, 224, 255 })
                for (byte kind = 1; kind <= WorldPolish2.Arena; kind++)
                {
                    var c = new Color32(150, 146, 128, code);
                    Color32 o = WorldPolish2.Shade(new WorldPolish2.Tone { Kind = kind, Seed = 1 }, 3, c, 1f);
                    Assert.AreEqual(c.r, o.r); Assert.AreEqual(c.g, o.g); Assert.AreEqual(c.b, o.b); Assert.AreEqual(code, o.a);
                }
        }

        [Test]
        public void PlanksAreOfDifferentWoods()
        {
            var tone = new WorldPolish2.Tone { Kind = WorldPolish2.Planks, Seed = 77 };
            var seen = new HashSet<int>();
            for (int plank = 0; plank < 24; plank++) { Color32 c = WorldPolish2.Shade(tone, plank, new Color32(150, 96, 52, 0)); seen.Add(c.r / 12 * 1000 + c.b / 12); }
            Assert.Greater(seen.Count, 6);
        }

        /// <summary>A block that began under the planks stands on them; its top, and everything that is no block, stays.</summary>
        [TestCase("cm_hill_arc_a")]
        [TestCase("cm_hill_arc_b")]
        [TestCase("cm_hill_breakable_intact")]
        public void TheBlocksOfTheHillsWallsStandOnThePlanks(string piece)
        {
            Assert.IsTrue(WorldPolish2.HasWalk(piece));
            int moved = 0;
            foreach (MeshFilter mf in WorldKitCatalog.Load().Find(piece).GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = mf.sharedMesh;
                Vector3[] was = mesh.vertices, now = mesh.vertices;
                moved += WorldPolish2.Seat(now, mesh.colors32, mesh.triangles);
                Assert.AreEqual(was.Max(p => p.y), now.Max(p => p.y), 1e-4, "no taller");
                for (int i = 0; i < was.Length; i++)
                {
                    Assert.AreEqual(was[i].x, now[i].x); Assert.AreEqual(was[i].z, now[i].z);
                    Assert.GreaterOrEqual(now[i].y, was[i].y - 1e-4f, "only upwards");
                    Assert.Less(now[i].y - was[i].y, 0.51f);
                }
                Assert.AreEqual(0, WorldPolish2.Seat(now, mesh.colors32, mesh.triangles), "nothing left to lift");
            }
            Assert.Greater(moved, 0);
        }

        [Test]
        public void ARoofGetsTilesAndKeepsItsTeamTrim()
        {
            var v = new[] { new Vector3(0, 3, 0), new Vector3(1, 3, 0), new Vector3(1, 3, 1), new Vector3(0, 3, 1) };
            var n = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            var team = new Color32(22, 199, 217, 255);
            var c = new[] { team, team, team, team };
            var oV = new List<Vector3>(); var oN = new List<Vector3>(); var oC = new List<Color32>();
            Assert.AreEqual(1, CapDetail.Add(v, n, c, new[] { 0, 2, 1, 0, 3, 2 }, oV, oN, oC, "cm_gate_post"));
            Assert.AreEqual(46, oV.Count / 3);
            Assert.IsTrue(c.All(x => x.a == 255 && x.g < team.g), "the band round the tiles is the team's, darker");
            Assert.AreEqual(2, oC.Count(x => x.a == 255) / 3, "the cap is the team's");
            Assert.IsTrue(oN.All(x => x.y > 0.5f));
            Assert.Less(oV.Max(x => x.y) - 3f, 0.35f, "low");
        }

        [Test]
        public void ThePointedGateRoofsGetTilesToo()
        {
            Vector3 top = new Vector3(0, 3.75f, 0), a = new Vector3(-.61f, 3.36f, -.61f), b = new Vector3(.61f, 3.36f, -.61f), d = new Vector3(.61f, 3.36f, .61f), e = new Vector3(-.61f, 3.36f, .61f);
            var v = new[] { a, top, b, b, top, d, d, top, e, e, top, a };
            var c = Enumerable.Repeat(new Color32(22, 199, 217, 255), 12).ToArray();
            var oV = new List<Vector3>(); var oN = new List<Vector3>(); var oC = new List<Color32>();
            Assert.AreEqual(1, WorldPolish2.Hips(v, c, Enumerable.Range(0, 12).ToArray(), oV, oN, oC));
            Assert.AreEqual(46, oV.Count / 3);
            Assert.Less(oV.Max(x => x.y), 3.85f, "the tiles lie on the old roof");
            Assert.IsTrue(c.All(x => x.a == 255), "still the team's");
        }

        [Test]
        public void TheHeavyRockIsLighterThanTheOldRingsAndStaysUnderTheEdge()
        {
            WorldPlan plan = PlanNow(Map());
            var old = new IslandSkirt();
            old.Build(plan);
            IslandSkirt.Heavy = true;
            var rock = new IslandSkirt();
            rock.Build(plan);
            Assert.Less(rock.Tris, old.Tris);
            Assert.AreEqual(old.MaxOverhang, rock.MaxOverhang, 1e-6, "the lip people walk up to is the same");
            float deepest = 0f;
            foreach (IslandSkirt.Part p in rock.Parts.Values)
                for (int i = 0; i < p.V.Count; i++) if (p.W[i].y >= IslandSkirt.PaintedRock) deepest = Mathf.Max(deepest, p.W[i].y - IslandSkirt.PaintedRock);
            Assert.Greater(deepest, 6f);
            Assert.Less(deepest, 12f);
            // Low: the same rock with the other mark, which the cliff paint leaves at once.
            IslandSkirt.Plain = true;
            var plain = new IslandSkirt();
            plain.Build(plan);
            Assert.AreEqual(rock.Tris, plain.Tris);
            foreach (KeyValuePair<int, IslandSkirt.Part> kv in rock.Parts)
            {
                IslandSkirt.Part q = plain.Parts[kv.Key];
                Assert.AreEqual(kv.Value.V.Count, q.V.Count);
                for (int i = 0; i < q.V.Count; i++)
                    Assert.AreEqual(kv.Value.W[i].y + (kv.Value.W[i].y >= IslandSkirt.PaintedRock ? IslandSkirt.PlainRock - IslandSkirt.PaintedRock : 0f), q.W[i].y, 1e-3f);
            }
        }

        /// <summary>URP fills _MainLightShadowmapSize with the real map's size only where a level supports soft shadows. Otherwise it holds
        /// the 1 x 1 of the last frame without shadows, and a read one "pixel" aside misses the map: no shadow fell on the ground.</summary>
        [Test]
        public void NoShaderStepsByTheShadowMapsSizeWhileSoftShadowsAreOff()
        {
            string[] levels = System.IO.Directory.GetFiles(Application.dataPath + "/_Game/Settings", "CriticalMass_URP*.asset").Select(System.IO.File.ReadAllText)
                .Where(t => t.Contains("m_SoftShadowsSupported:")).ToArray();
            Assert.AreEqual(3, levels.Length, "Low, Medium, High");
            if (levels.All(t => t.Contains("m_SoftShadowsSupported: 1"))) return;
            int read = 0;
            foreach (string file in System.IO.Directory.GetFiles(Application.dataPath + "/_Game/Art/Shaders", "*.*", System.IO.SearchOption.AllDirectories))
            {
                if (!file.EndsWith(".shader") && !file.EndsWith(".hlsl")) continue;
                read++;
                string code = System.Text.RegularExpressions.Regex.Replace(System.IO.File.ReadAllText(file), @"//[^\n]*|/\*.*?\*/", "", System.Text.RegularExpressions.RegexOptions.Singleline);
                StringAssert.DoesNotContain("_MainLightShadowmapSize", code, file);
                StringAssert.DoesNotContain("_MainLightShadowOffset", code, file);
            }
            Assert.Greater(read, 5);
        }

        [Test]
        public void NoPlantStandsInAPoolAndNoPuddleLiesOnALane()
        {
            MapDef map = Map();
            WorldPlan plan = PlanNow(map);
            int before = GroundMarks.Pools(plan).Count;
            WorldPolish2.Set(true);
            List<GroundMarks.Pool> pools = GroundMarks.Pools(plan), wide = GroundMarks.WidePools(plan);
            Assert.Greater(pools.Count, 0);
            Assert.Greater(wide.Count, 0);
            Assert.LessOrEqual(pools.Count, before);
            foreach (WorldPlacement p in WorldPolish2.Extras(plan, map))
                foreach (GroundMarks.Pool pool in pools.Concat(wide))
                    Assert.LessOrEqual(GroundMarks.Inside(pool, (float)p.SimX, (float)p.SimZ), 0f, p.Piece + " at " + p.SimX + ", " + p.SimZ);
            foreach (GroundMarks.Pool pool in pools.Concat(wide))
                if (pool.HalfLong > pool.HalfShort * 1.05f)   // the shrine's own round basin stays where it is
                    Assert.GreaterOrEqual(WorldDresser.PathDist(plan, pool.X, pool.Z), WorldPolish2.LaneHalf, "pool at " + pool.X + ", " + pool.Z);
        }

        [Test]
        public void TheGroundLooksLieWhereTheirIslandsAre()
        {
            MapDef map = Map();
            for (int cz = 0; cz < map.Height; cz++)
                for (int cx = 0; cx < map.Width; cx++)
                {
                    if (map.Cells[cz * map.Width + cx] != Cell.Floor) continue;
                    WorldPolish2.Look look = WorldPolish2.LookAt(cx + 0.5, cz + 0.5, map.Width);
                    double x = Math.Min(cx + 0.5, map.Width - cx - 0.5);
                    WorldPolish2.Look want = x > 38 ? WorldPolish2.Look.Road : x > 19 ? WorldPolish2.Look.Track : cz < 23 ? WorldPolish2.Look.Garden : WorldPolish2.Look.Court;
                    Assert.AreEqual(want, look, cx + ", " + cz);
                }
        }
    }
}
