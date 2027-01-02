using System.Collections.Generic;
using System.IO;
using System.Linq;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Atmosphere;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>The second backdrop: off until the owners say yes, outside the map, land at three depths all round, paler than the teams' colours, within its budget.</summary>
    public sealed class Backdrop2Tests
    {
        const int MapW = 112, MapH = 72;
        static readonly int[] Levels = { FramePolicy.LevelLow, FramePolicy.LevelMedium, FramePolicy.LevelHigh };
        static readonly Vector3 Mid = new Vector3(MapW * 0.5f, 0f, -MapH * 0.5f);

        static BeyondMesh Far(int level, out List<BeyondFeature> f)
        {
            var m = new BeyondMesh();
            f = Backdrop2Layout.Far(m, level, MapW, MapH);
            return m;
        }

        static BeyondMesh Close(int level, out List<BeyondFeature> f)
        {
            var m = new BeyondMesh();
            f = Backdrop2Layout.Close(m, level, MapW, MapH);
            return m;
        }

        /// <summary>How far outside the map's rectangle, u (negative: over it).</summary>
        static float Outside(Vector3 v)
        {
            float dx = Mathf.Max(-v.x, v.x - MapW), dz = Mathf.Max(v.z, -MapH - v.z);
            return dx > 0f && dz > 0f ? Mathf.Sqrt(dx * dx + dz * dz) : Mathf.Max(dx, dz);
        }

        [Test]
        public void OffUntilAskedFor()
        {
            Assert.IsFalse(Backdrop2.Default);
            Assert.IsFalse(Backdrop2.Parse(new[] { "Game", "-waterLight" }));
            Assert.IsTrue(Backdrop2.Parse(new[] { "Game", "-BACKDROP2" }));
            Assert.AreEqual(0f, Backdrop2.ForShaders(false, FramePolicy.LevelHigh).x, "off: no shader takes the new branch");
            Assert.AreEqual(new Vector4(1f, 0f, Backdrop2.SeaY, 0f), Backdrop2.ForShaders(true, FramePolicy.LevelLow));
        }

        [Test]
        public void NothingStandsOverTheMap()
        {
            foreach (int q in Levels)
            {
                BeyondMesh near = Close(q, out List<BeyondFeature> f);
                foreach (BeyondFeature x in f)
                {
                    Assert.Greater(Outside(x.Centre), x.Radius, $"{x.Name} at {x.Centre} lies beside the map, level {q}");
                    Assert.LessOrEqual(x.Centre.y, -2f, $"{x.Name} lies lower than the ground people stand on");
                }
                foreach (Vector3 v in near.V) Assert.Less(Outside(v) < 0f ? v.y : -9f, -1.5f, $"{v} over the map, level {q}");
                BeyondMesh far = Far(q, out _);
                for (int i = 0; i < far.V.Count; i++)
                    if (far.U1[i].z < BackdropShapes.Sky) Assert.Greater(Outside(far.V[i]), Backdrop2Layout.FarFrom, $"{far.V[i]} level {q}");
            }
        }

        /// <summary>What moves goes round the middle of the map, or round a point far from it: it can never come over the map.</summary>
        [Test]
        public void NothingThatMovesComesOverTheMap()
        {
            float corner = new Vector2(MapW, MapH).magnitude * 0.5f;
            foreach (int q in Levels)
            {
                BeyondMesh m = Far(q, out _);
                int clouds = 0, birds = 0;
                for (int i = 0; i < m.V.Count; i++)
                {
                    Vector3 v = m.V[i], about = m.U2[i];
                    if (m.U1[i].z == BackdropShapes.Cloud)
                    {
                        clouds++;
                        Assert.Greater(new Vector2(v.x - Mid.x, v.z - Mid.z).magnitude, corner + 15f, $"cloud at {v}, level {q}");
                        Assert.Less(Mathf.Abs(m.U1[i].w), 0.01f, "clouds drift");
                    }
                    else if (m.U1[i].z == BackdropShapes.Bird)
                    {
                        birds++;
                        float orbit = new Vector2(v.x - about.x, v.z - about.z).magnitude, away = new Vector2(about.x - Mid.x, about.z - Mid.z).magnitude;
                        Assert.Greater(away - orbit, corner + 15f, $"bird at {v}, level {q}");
                    }
                }
                Assert.Greater(clouds, 0);
                Assert.AreEqual(Backdrop2.For(q).Birds * 4, birds);
            }
        }

        [Test]
        public void LandAtThreeDepthsWhereverSomebodyLooks()
        {
            foreach (int q in Levels)
            {
                Far(q, out List<BeyondFeature> f);
                foreach (string l in new[] { "the great ring", "the running bowl", "the western town", "the eastern town", "the broken water bridge" })
                    Assert.IsTrue(f.Any(x => x.Name == l), $"{l} on level {q}");
                for (int band = 0; band < 3; band++)
                {
                    float[] d = f.Where(x => x.Band == band).Select(x => new Vector2(x.Centre.x - Mid.x, x.Centre.z - Mid.z).magnitude).ToArray();
                    Assert.GreaterOrEqual(d.Length, 3, $"depth {band} on level {q}");
                    Assert.That(d, Is.All.InRange(new[] { 110f, 180f, 300f }[band], new[] { 180f, 290f, 420f }[band]), $"depth {band} on level {q}");
                }
                List<float> a = f.Select(x => Mathf.Repeat(Mathf.Atan2(x.Centre.z - Mid.z, x.Centre.x - Mid.x) * Mathf.Rad2Deg, 360f)).OrderBy(x => x).ToList();
                float gap = 360f - a[a.Count - 1] + a[0];
                for (int i = 1; i < a.Count; i++) gap = Mathf.Max(gap, a[i] - a[i - 1]);
                Assert.Less(gap, 50f, $"the widest empty piece of horizon on level {q}, degrees");
            }
            Assert.Less(Backdrop2.AirFirst + 0.15f, Backdrop2.AirSecond, "a clear step");
            Assert.Less(Backdrop2.AirSecond + 0.15f, Backdrop2.AirThird, "a clear step");
        }

        /// <summary>Cyan and red belong to the teams: nothing out here has either, and nothing has a strong colour at all.</summary>
        [Test]
        public void NothingLooksLikeATeam()
        {
            foreach (int q in Levels)
                foreach (BeyondMesh m in new[] { Far(q, out _), Close(q, out _) })
                    for (int i = 0; i < m.V.Count; i++)
                    {
                        if (m.U1[i].z != BackdropShapes.Solid) continue;
                        Assert.AreEqual(0f, m.U1[i].y, "no team paint");
                        Color.RGBToHSV(m.C[i], out float h, out float s, out _);
                        h *= 360f;
                        Assert.Less(s, 0.66f, $"{m.C[i]} at {m.V[i]}");
                        if (h < 16f || h > 340f || (h > 160f && h < 200f)) Assert.Less(s, 0.25f, $"{m.C[i]} at {m.V[i]}");
                    }
        }

        [Test]
        public void EachLevelStaysInItsBudget()
        {
            // Measured with the real shaders: +0.03, +0.10 and +0.15 ms on a fast computer.
            int[] far = { 15000, 55000, 90000 }, near = { 3000, 11000, 16000 };
            for (int k = 0; k < 3; k++)
            {
                Assert.LessOrEqual(Far(Levels[k], out _).Tris, far[k], $"horizon, level {Levels[k]}");
                Assert.LessOrEqual(Close(Levels[k], out _).Tris, near[k], $"near land, level {Levels[k]}");
            }
            Assert.AreEqual(1, WorldHorizonBudget.Draws, "the whole horizon is one draw, as before");
            Assert.AreEqual(0, Backdrop2.For(FramePolicy.LevelLow).Birds);
        }

        [Test]
        public void TheSameInEveryMatchAndWellFormed()
        {
            foreach (int q in Levels)
            {
                BeyondMesh a = Far(q, out _), b = Far(q, out _);
                CollectionAssert.AreEqual(a.T, b.T);
                CollectionAssert.AreEqual(a.V, b.V);
                foreach (BeyondMesh m in new[] { a, Close(q, out _) })
                {
                    foreach (int n in new[] { m.N.Count, m.C.Count, m.U0.Count, m.U1.Count, m.U2.Count }) Assert.AreEqual(m.V.Count, n);
                    Assert.AreEqual(0, m.T.Count % 3);
                    Assert.IsTrue(m.T.All(i => i >= 0 && i < m.V.Count));
                    Assert.IsTrue(m.V.Concat(m.N).All(v => !float.IsNaN(v.x + v.y + v.z) && !float.IsInfinity(v.x + v.y + v.z)), "finite");
                }
            }
        }

        [Test]
        public void TheShadersAgree()
        {
            string R(string file) => File.ReadAllText(Path.Combine(Application.dataPath, "_Game", file));
            string horizon = R("Runtime/View/Atmosphere/Resources/CMBackdrop.shader");
            StringAssert.Contains("CMBackdrop.hlsl", horizon);
            StringAssert.Contains("_HideBelowDeg", horizon, "one empty draw for a camera that looks down");
            StringAssert.DoesNotContain("ShadowCaster", horizon);
            StringAssert.Contains("if (_CMBackdrop.x > 0.5) color = CMBdFloor(", R("Art/Shaders/CMToon.shader"), "the cloud floor changes only with the switch");
            StringAssert.Contains("if (_CMBackdrop.x < 0.5) return c;", R("Runtime/View/Atmosphere/Resources/CMWorldBeyond.shader"));
        }

        [Test]
        public void TheFilmStandsWherePeopleStand()
        {
            MapDef map = SkybreakBasinMap.BuildSkybreakBasin(CriticalMass.Sim.Config.GameConfig.CreateDefault());
            CollectionAssert.AllItemsAreUnique(WorldTour.Stands.Select(s => s.name));
            foreach (var (name, x, z) in WorldTour.Stands) Assert.IsTrue(MapGrid.IsWalkableType(map.Cells[(int)z * map.Width + (int)x]), name);
            CollectionAssert.AreEquivalent(new[] { 0f, 90f, 180f, 270f }, WorldTour.Ways.Select(w => w.yaw));
            CollectionAssert.AllItemsAreUnique(WorldTour.RimCams.Concat(WorldTour.FixedCams).Select(c => c.Name));
        }
    }

    /// <summary>The living world: off until the owners say yes, each part alone, gusts that run with the wind, high flocks far outside the map.</summary>
    public sealed class LivingWorldTests
    {
        const int MapW = 112, MapH = 72;

        [TearDown]
        public void Reset() { LivingWorld.ResetForTests(); Backdrop2.ResetForTests(); }

        [Test]
        public void OffUntilAskedForAndEachPartAlone()
        {
            Assert.IsFalse(LivingWorld.Default);
            Assert.AreEqual(LivingPart.None, LivingWorld.Parse(new[] { "Game", "-backdrop2" }));
            Assert.AreEqual(LivingPart.All, LivingWorld.Parse(new[] { "Game", "-LIVINGWORLD" }));
            Assert.AreEqual(LivingPart.All, LivingWorld.Parse(new[] { "Game", "-livingWorld", "-quality", "Low" }));
            Assert.AreEqual(LivingPart.Wind | LivingPart.Birds, LivingWorld.Parse(new[] { "Game", "-livingWorld", "wind, birds" }));
            Assert.AreEqual(LivingPart.None, LivingWorld.Parse(null));
            Assert.AreEqual(Vector4.zero, LivingWorld.ForShaders(LivingPart.None, FramePolicy.LevelHigh), "off: no shader takes the new branch");
            Assert.AreEqual(new Vector4(1f, 0f, 0f, 0f), LivingWorld.ForShaders(LivingPart.All, FramePolicy.LevelLow), "no glints on Low");
            Assert.AreEqual(new Vector4(1f, 1f, 0f, 0f), LivingWorld.ForShaders(LivingPart.All, FramePolicy.LevelMedium));
        }

        [Test]
        public void TheSkyPartTurnsTheSecondBackdropOn()
        {
            LivingWorld.Set(LivingPart.Sky);
            Backdrop2.ResetForTests();
            Assert.IsTrue(Backdrop2.On);
            LivingWorld.Set(LivingPart.Wind | LivingPart.Shore);
            Backdrop2.ResetForTests();
            Assert.AreEqual(Backdrop2.Parse(System.Environment.GetCommandLineArgs()), Backdrop2.On);
        }

        [Test]
        public void GustsRunDownwindOnlyWhenOn()
        {
            Assert.AreEqual(0.22f, LivingWorld.Gust(false, 0.22f));
            Assert.AreEqual(0.6f, LivingWorld.Strength(false, 0.6f));
            Assert.Less(LivingWorld.Gust(true, 0.22f), 0f, "negative: the crests of sin(2 pi w t + dot(pivot, k)) move along +k");
            Assert.LessOrEqual(LivingWorld.Strength(true, 0.9f), 1f);
            // The sway shader's gust phase runs along k = (0.11, 0.07): it must point with the wind, so the crests travel downwind.
            Vector2 k = new Vector2(0.11f, 0.07f).normalized, wind = new Vector2(0.8f, 0.6f).normalized;
            Assert.Greater(Vector2.Dot(k, wind), 0.99f);
            float speed = 2f * Mathf.PI * LivingWorld.GustHz / new Vector2(0.11f, 0.07f).magnitude;
            Assert.That(speed, Is.InRange(4f, 12f), "a gust crosses the island in seconds, not in a blink");
        }

        [Test]
        public void HighFlocksFlyFarOutsideTheMapAndNeverOnLow()
        {
            Assert.AreEqual(0, LivingWorld.HighFlocks(LivingPart.All, FramePolicy.LevelLow));
            Assert.AreEqual(0, LivingWorld.HighFlocks(LivingPart.Wind, FramePolicy.LevelHigh));
            int high = LivingWorld.HighFlocks(LivingPart.All, FramePolicy.LevelHigh);
            Assert.Greater(high, 0);
            AmbientBudget b = AmbientBudget.For(FramePolicy.LevelHigh);
            List<AmbientCreature> before = AmbientLayout.Creatures(b, MapW, MapH), with = AmbientLayout.Creatures(b, MapW, MapH, high);
            Assert.AreEqual(before.Count + high * LivingWorld.HighFlockBirds, with.Count);
            for (int i = 0; i < before.Count; i++) Assert.AreEqual(before[i].CentreX, with[i].CentreX, "the old creatures keep their numbers");
            for (int i = before.Count; i < with.Count; i++)
            {
                AmbientCreature c = with[i];
                Assert.AreEqual(2, c.Kind);
                Assert.GreaterOrEqual(c.Height, LivingWorld.HighFrom - 0.5f);
                for (int step = 0; step < 64; step++)
                {
                    Vector3 p = AmbientLayout.PositionAt(c, step * 2.5f);
                    float dx = Mathf.Abs(p.x - MapW * 0.5f) - MapW * 0.5f, dz = Mathf.Abs(p.z + MapH * 0.5f) - MapH * 0.5f;
                    Assert.Greater(Mathf.Max(dx, dz), 8f, $"a high bird at {p} is over or beside the map");
                }
            }
        }
    }
}
