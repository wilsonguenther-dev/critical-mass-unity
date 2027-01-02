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
    /// <summary>World polish 2 is on since the owners' yes, adds only low plants off the lanes, and changes no team colour and no walkable edge.</summary>
    public sealed class WorldPolish2Tests
    {
        [SetUp]
        public void Off() { WorldPolish2.Set(false); IslandSkirt.Heavy = IslandSkirt.Plain = false; }

        [TearDown]
        public void Reset() { WorldPolish2.ResetForTests(); IslandSkirt.Heavy = IslandSkirt.Plain = false; }

        static MapDef Map() => SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault());
        static WorldPlan PlanNow(MapDef map) => WorldDresser.Plan(map, BasesFile.Load(), WorldKitCatalog.Load().Centroid, WorldKitCatalog.Load().Body, true);

        [Test]
        public void ItIsOnWithAndWithoutItsOldFlag()
        {
            WorldPolish2.ResetForTests();
            Assert.IsTrue(WorldPolish2.Default, "the owners said yes");
            Assert.IsTrue(WorldPolish2.On);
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

        static float Luma(Color32 c) => (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;
        static float Saturation(Color32 c) => 1f - Mathf.Min(c.r, c.g, c.b) / (float)Mathf.Max(c.r, c.g, c.b);

        /// <summary>The boards people fight on are one warm honey brown: close in value whatever the model's board was, a step darker than the
        /// model (fighters stand 0.12 above them in the film), nearly as colourful; moss on a few boards at the ends only.</summary>
        [Test]
        public void TheBoardsOfABridgeAreOneCalmBrown()
        {
            var tone = new WorldPolish2.Tone { Kind = WorldPolish2.Planks, Seed = 77 };
            Color32[] boards = { new Color32(208, 145, 83, 0), new Color32(189, 128, 72, 0), new Color32(170, 111, 61, 0) };   // the kit's light, middle and dark board
            Color32 wood = boards[1];
            Color32[] Deck(WorldPolish2.Tone t) => Enumerable.Range(0, 60).Select(plank => WorldPolish2.Shade(t, plank | WorldPolish2.Deck, boards[plank % 3], 1f)).ToArray();
            Color32[] seen = Deck(tone);
            Assert.Greater(seen.Distinct().Count(), 4, "a plank is a little lighter or darker than the next");
            Assert.Less(seen.Max(Luma) / seen.Min(Luma), 1.13f);
            Assert.Less(seen.Average(Luma), 0.88f * Luma(wood), "fighters stand out by value");
            Assert.Greater(seen.Min(Luma), 0.78f * Luma(wood), "not drab");
            Assert.Greater(seen.Min(Saturation), 0.85f * Saturation(wood), "as warm as the model");
            Assert.IsTrue(seen.All(c => c.r > c.g * 1.25f && c.g > c.b * 1.4f), "brown, never green or silver");
            tone.End = true;
            Color32[] end = Deck(tone);
            int mossy = end.Count(c => c.r <= c.g * 1.25f);
            Assert.That(mossy, Is.InRange(8, 32), "a few boards at the end of a bridge are mossy");
            Assert.Less(end.Max(Luma) / end.Min(Luma), 1.2f, "and no lighter or darker than the others");
            var iron = new Color32(70, 76, 92, 0);
            Assert.AreEqual(iron, WorldPolish2.Shade(tone, 3 | WorldPolish2.Deck, iron, 1f));
        }

        [Test]
        public void OnlyTheLongFlatLowPartsOfABridgeAreItsBoards()
        {
            Vector3[] Bar(float y0, float y1, float x, float z) => new[] { new Vector3(-x, y0, -z), new Vector3(x, y0, z), new Vector3(x, y1, -z), new Vector3(-x, y1, z) };
            Vector3[] v = Bar(-0.1f, 0f, 1.4f, 0.15f).Concat(Bar(0.55f, 0.65f, 1.4f, 0.05f)).Concat(Bar(-0.3f, 0.8f, 0.08f, 0.08f)).ToArray();
            int[] of = Enumerable.Range(0, 12).Select(k => k / 4).ToArray();
            WorldPolish2.MarkDeck(v, of);
            CollectionAssert.AreEqual(new[] { 0 | WorldPolish2.Deck, 1, 2 }, new[] { of[0], of[4], of[8] }, "the board; not the rail, not the post");
        }

        /// <summary>The hill's walls: planks that went through each other lie side by side, and their ends make two smooth lines.</summary>
        [TestCase("cm_hill_arc_a")]
        [TestCase("cm_hill_arc_b")]
        [TestCase("cm_hill_breakable_intact")]
        public void ThePiecesOfARoundWallMeet(string piece)
        {
            Assert.IsTrue(WorldPolish2.IsRound(piece));
            bool found = false;
            foreach (MeshFilter mf in WorldKitCatalog.Load().Find(piece).GetComponentsInChildren<MeshFilter>(true))
            {
                Mesh mesh = mf.sharedMesh;
                Vector3[] was = mesh.vertices, now = mesh.vertices, n = mesh.normals;
                Color32[] c = mesh.colors32;
                int laid = WorldPolish2.LayRound(now, n, null, c, mesh.triangles);
                if (laid == 0) continue;
                found = true;
                Assert.Greater(laid, 15);
                for (int i = 0; i < was.Length; i++)
                {
                    Assert.AreEqual(was[i].y, now[i].y, "heights stay");
                    Assert.Less((now[i] - was[i]).magnitude, 0.45f);
                    Assert.AreEqual(1f, n[i].magnitude, 0.02f);
                }
                int[] of = ShrineEgg.Islands(now, mesh.triangles, out _);
                var planks = Enumerable.Range(0, now.Length).Where(i => of[i] >= 0).GroupBy(i => of[i])
                    .Where(g => g.Max(i => now[i].y) - g.Min(i => now[i].y) < 0.14f && g.Max(i => now[i].y) > 2f && g.All(i => c[i].r > c[i].g && c[i].g > c[i].b))
                    .Select(g => (From: g.Min(i => Mathf.Atan2(now[i].z, now[i].x)), To: g.Max(i => Mathf.Atan2(now[i].z, now[i].x)), Out: g.Max(i => new Vector2(now[i].x, now[i].z).magnitude)))
                    .OrderBy(x => x.From).ToArray();
                Assert.Greater(planks.Length, 8);
                for (int i = 1; i < planks.Length; i++)
                {
                    Assert.GreaterOrEqual(planks[i].From, planks[i - 1].To - 1e-4f, "no plank goes through the next");
                    Assert.Less(Mathf.Abs(planks[i].Out - planks[i - 1].Out), 0.13f, "no saw edge");
                }
            }
            Assert.IsTrue(found);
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

        /// <summary>Team colour belongs on the big top surfaces: tiles, edge and cap are all the team's, and only the lines between are ink.</summary>
        [TestCase(true, 78)]
        [TestCase(false, 46)]   // Low: as many as before
        public void ARoofGetsTilesInItsTeamsColour(bool fine, int triangles)
        {
            var v = new[] { new Vector3(0, 3, 0), new Vector3(1, 3, 0), new Vector3(1, 3, 1), new Vector3(0, 3, 1) };
            var n = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            var team = new Color32(22, 199, 217, 255);
            var c = new[] { team, team, team, team };
            var oV = new List<Vector3>(); var oN = new List<Vector3>(); var oC = new List<Color32>();
            Assert.AreEqual(1, CapDetail.Add(v, n, c, new[] { 0, 2, 1, 0, 3, 2 }, oV, oN, oC, "cm_gate_post", fine));
            Assert.AreEqual(triangles, oV.Count / 3);
            Assert.IsTrue(c.All(x => x.a == 255 && x.g > 0.9f * team.g && x.g < team.g), "the lit edge round the tiles");
            Assert.AreEqual(4, oC.Count(x => x.a == 0) / 3, "the dark under the tiles, one a side");
            foreach (Color32 x in oC.Where(x => x.a != 0))
            {
                Assert.AreEqual(255, x.a);
                Assert.AreEqual(x.g / (float)team.g, x.b / (float)team.b, 0.02f, "the team's hue");
                Assert.That(x.g / (float)team.g, Is.InRange(0.55f, 0.92f), "calmer than the flag");
            }
            Assert.IsTrue(oN.All(x => x.y > 0.5f));
            Assert.Less(oV.Max(x => x.y) - 3f, 0.35f, "low");
            // The dark lies under the cap everywhere: it came through its middle before.
            float dark = Enumerable.Range(0, oV.Count).Where(k => oC[k].a == 0).Max(k => oV[k].y), cap = Enumerable.Range(oV.Count - 6, 6).Min(k => oV[k].y);
            Assert.Less(dark, cap - 0.01f);
        }

        [Test]
        public void ThePointedGateRoofsGetTilesToo()
        {
            Vector3 top = new Vector3(0, 3.75f, 0), a = new Vector3(-.61f, 3.36f, -.61f), b = new Vector3(.61f, 3.36f, -.61f), d = new Vector3(.61f, 3.36f, .61f), e = new Vector3(-.61f, 3.36f, .61f);
            var v = new[] { a, top, b, b, top, d, d, top, e, e, top, a };
            var c = Enumerable.Repeat(new Color32(22, 199, 217, 255), 12).ToArray();
            var oV = new List<Vector3>(); var oN = new List<Vector3>(); var oC = new List<Color32>();
            Assert.AreEqual(1, WorldPolish2.Hips(v, c, Enumerable.Range(0, 12).ToArray(), oV, oN, oC));
            Assert.AreEqual(78, oV.Count / 3);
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

        /// <summary>The rock has a line round its outline, one way out for all facets that meet in a corner, and gets darker towards its foot.</summary>
        [Test]
        public void TheHeavyRockHasALineAndADarkFoot()
        {
            WorldPlan plan = PlanNow(Map());
            IslandSkirt.Heavy = true;
            var rock = new IslandSkirt();
            rock.Build(plan);
            var ways = new Dictionary<Vector3, Vector3>();
            int lined = 0, split = 0, lid = 0;
            float high = 0f, low = 0f;
            int highs = 0, lows = 0;
            foreach (IslandSkirt.Part p in rock.Parts.Values)
                for (int i = 0; i < p.V.Count; i++)
                {
                    float depth = p.W[i].y - IslandSkirt.PaintedRock;
                    if (depth < 0f) continue;
                    if (p.W[i].x == 0f) { lid++; continue; }   // what closes it underneath has no line of its own
                    Assert.AreEqual(1f, p.W[i].x, "the line's weight");
                    Assert.AreEqual(1f, p.Outline[i].magnitude, 0.02f);
                    lined++;
                    if (ways.TryGetValue(p.V[i], out Vector3 way)) { if ((way - p.Outline[i]).magnitude > 0.01f) split++; }
                    else ways[p.V[i]] = p.Outline[i];
                    if (depth < 2f) { high += Luma(p.C[i]); highs++; }
                    else if (depth > 6f) { low += Luma(p.C[i]); lows++; }
                }
            Assert.Greater(lined, 3000);
            Assert.AreEqual(rock.CapTris * 3, lid);
            Assert.Less(split, lined / 50, "the line does not come apart at the corners");
            Assert.Less(low / lows, 0.7f * high / highs, "the drop is dark");
        }

        /// <summary>A triangle of the cliff that is in the sun while all its neighbours are in the shade is a pale star in the dark rock.</summary>
        [Test]
        public void NoSingleTriangleOfTheCliffStandsInTheSun()
        {
            IslandSkirt.Heavy = true;
            float was = IslandSkirt.OwnTilt;
            try
            {
                IslandSkirt.OwnTilt = 1f;
                (int before, int all) = AloneInTheSun();
                IslandSkirt.OwnTilt = was;
                (int now, _) = AloneInTheSun();
                Assert.Greater(before, 20, "the measure finds them");
                Assert.Less(now, before * 0.4f, now + " of " + all + ", by their own tilt " + before);   // the rest stand where the whole side turns into the sun
            }
            finally { IslandSkirt.OwnTilt = was; }
        }

        /// <summary>The same of the colour itself: a light triangle with nothing but dark rock beside it. And the cliff keeps about as much light rock as by their own tilt.</summary>
        [Test]
        public void NoSingleLightTriangleStandsInTheDarkRock()
        {
            IslandSkirt.Heavy = true;
            float own = IslandSkirt.OwnShade, stray = IslandSkirt.StrayShade;
            try
            {
                IslandSkirt.OwnShade = 1f;
                IslandSkirt.StrayShade = 0.45f;
                (int before, int all) = Alone(Light);
                float light = LightShare();
                IslandSkirt.OwnShade = own;
                IslandSkirt.StrayShade = stray;
                (int now, _) = Alone(Light);
                Assert.Greater(before, 20, "the measure finds them");
                Assert.Less(now, before * 0.4f, now + " of " + all + ", each by its own tilt " + before);
                Assert.AreEqual(light, LightShare(), 0.12f, "about as much light rock as before");
            }
            finally { IslandSkirt.OwnShade = own; IslandSkirt.StrayShade = stray; }
        }

        /// <summary>1 for the two light rock colours, 0 for the shadow's, which alone is nearly as blue as it is red.</summary>
        static int Light(IslandSkirt.Part p, int a) => p.C[a].b < p.C[a].r * 0.9f ? 1 : 0;

        static float LightShare()
        {
            var rock = new IslandSkirt();
            rock.Build(WorldDresser.RimOf(Map()));
            int light = 0, all = 0;
            foreach (IslandSkirt.Part p in rock.Parts.Values)
                for (int t = 0; t < p.T.Count; t += 3)
                {
                    if (!UnderTheFirstCourse(p, t)) continue;
                    light += Light(p, p.T[t]);
                    all++;
                }
            return (float)light / all;
        }

        static bool UnderTheFirstCourse(IslandSkirt.Part p, int t) => Mathf.Min(p.W[p.T[t]].y, Mathf.Min(p.W[p.T[t + 1]].y, p.W[p.T[t + 2]].y)) >= 20.5f;

        static (int alone, int all) AloneInTheSun()
        {
            // the sun of the day, 50 degrees high, as GameBootstrap sets it for the map's yaw of 45
            double turn = (360.0 - 45.0 + 135.0) * Math.PI / 180, high = 50 * Math.PI / 180;
            var sun = new Vector3((float)(-Math.Sin(turn) * Math.Cos(high)), (float)Math.Sin(high), (float)(-Math.Cos(turn) * Math.Cos(high)));
            return Alone((p, a) => { float d = Vector3.Dot(p.N[a], sun); return d > 0.35f ? 2 : d > -0.05f ? 1 : 0; });
        }

        /// <summary>The triangles under the first course whose neighbours are all darker, by any measure of light.</summary>
        static (int alone, int all) Alone(Func<IslandSkirt.Part, int, int> light)
        {
            var rock = new IslandSkirt();
            rock.Build(WorldDresser.RimOf(Map()));
            var at = new Dictionary<(Vector3, Vector3), List<int>>();
            var band = new List<int>();
            var sides = new List<(Vector3, Vector3)[]>();
            foreach (IslandSkirt.Part p in rock.Parts.Values)
                for (int t = 0; t < p.T.Count; t += 3)
                {
                    int a = p.T[t], b = p.T[t + 1], c = p.T[t + 2];
                    if (!UnderTheFirstCourse(p, t)) continue;
                    var s = new (Vector3, Vector3)[3];
                    int k = 0;
                    foreach ((int i, int j) in new[] { (a, b), (b, c), (c, a) })
                    {
                        Vector3 u = p.V[i], v = p.V[j];
                        s[k] = u.x < v.x || (u.x == v.x && (u.z < v.z || (u.z == v.z && u.y < v.y))) ? (u, v) : (v, u);
                        if (!at.TryGetValue(s[k], out List<int> l)) at[s[k]] = l = new List<int>();
                        l.Add(band.Count);
                        k++;
                    }
                    band.Add(light(p, a));
                    sides.Add(s);
                }
            int alone = 0;
            for (int i = 0; i < band.Count; i++)
            {
                int darker = 0, others = 0;
                foreach ((Vector3, Vector3) e in sides[i]) foreach (int o in at[e]) if (o != i) { others++; if (band[o] < band[i]) darker++; }
                if (others >= 2 && darker == others) alone++;
            }
            return (alone, band.Count);
        }

        /// <summary>Right under the grass the heavy rock is a fan of thin triangles. Those that lie in one plane are one stone and have one value: a single light one hung
        /// there as a pale spike.</summary>
        [Test]
        public void NoPaleSpikeHangsUnderTheEdge()
        {
            IslandSkirt.Heavy = true;
            var rock = new IslandSkirt();
            rock.Build(WorldDresser.RimOf(Map()));
            var at = new Dictionary<(Vector3, Vector3), List<(Vector3 n, float luma)>>();
            foreach (IslandSkirt.Part p in rock.Parts.Values)
                for (int t = 0; t < p.T.Count; t += 3)
                {
                    int a = p.T[t], b = p.T[t + 1], c = p.T[t + 2];
                    float deep = Mathf.Max(p.W[a].y, Mathf.Max(p.W[b].y, p.W[c].y));
                    if (deep < 0.5f || deep > 1.3f || p.C[a].g > p.C[a].r * 1.12f) continue;   // the first course only
                    foreach ((int i, int j) in new[] { (a, b), (b, c), (c, a) })
                    {
                        Vector3 u = p.V[i], v = p.V[j];
                        var key = u.x < v.x || (u.x == v.x && (u.z < v.z || (u.z == v.z && u.y < v.y))) ? (u, v) : (v, u);
                        if (!at.TryGetValue(key, out List<(Vector3, float)> l)) at[key] = l = new List<(Vector3, float)>();
                        l.Add((Vector3.Cross(p.V[b] - p.V[a], p.V[c] - p.V[a]).normalized, Luma(p.C[a])));   // its shape, not the way it is lit
                    }
                }
            int pairs = 0, split = 0;
            foreach (List<(Vector3 n, float luma)> l in at.Values)
                if (l.Count == 2 && Vector3.Dot(l[0].n, l[1].n) > 0.94f) { pairs++; if (Mathf.Max(l[0].luma, l[1].luma) > 1.25f * Mathf.Min(l[0].luma, l[1].luma)) split++; }
            Assert.Greater(pairs, 1000);
            Assert.Less(split, pairs * 0.03f, split + " of " + pairs);
        }

        /// <summary>Two faces of the heavy rock that meet in a point are painted alike there: both dark with depth. What closes the rock underneath had the pale blue of
        /// the old thin rings: grey triangles at the foot of the falls.</summary>
        [Test]
        public void TheHeavyRockHasNoPaleFaceBetweenItsPoints()
        {
            // CMCliff's last line: over 0 the share of the old rings' pale blue, under 0 that of the heavy rock's dark blue.
            float Tint(float depth, float mark) => depth < 19.5f ? Mathf.Clamp01((depth - 0.5f) / 6f) * 0.55f : -Mathf.Clamp01((depth - mark - 1f) / 7f) * 0.55f;
            List<WorldEdge> rim = WorldDresser.RimOf(Map());
            IslandSkirt.Heavy = true;
            foreach (bool plain in new[] { false, true })
            {
                IslandSkirt.Plain = plain;
                var rock = new IslandSkirt();
                rock.Build(rim);
                Assert.Greater(rock.CapTris, 20);
                var least = new Dictionary<Vector3, float>();
                var most = new Dictionary<Vector3, float>();
                foreach (IslandSkirt.Part p in rock.Parts.Values)
                    for (int i = 0; i < p.V.Count; i++)
                    {
                        float tint = Tint(p.W[i].y, plain ? IslandSkirt.PlainRock : IslandSkirt.PaintedRock);
                        least[p.V[i]] = least.TryGetValue(p.V[i], out float a) ? Mathf.Min(a, tint) : tint;
                        most[p.V[i]] = most.TryGetValue(p.V[i], out float b) ? Mathf.Max(b, tint) : tint;
                    }
                Assert.Less(most.Max(q => q.Value - least[q.Key]), 0.12f, "it was 0.9");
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
