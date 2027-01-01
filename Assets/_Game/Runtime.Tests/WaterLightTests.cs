using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Atmosphere;
using CriticalMass.Runtime.View.Dressing;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>The WaterLight switch: on since the owners' yes, what each quality level gets, and that nothing of it can hide a fight.</summary>
    public class WaterLightTests
    {
        const int High = FramePolicy.LevelMedium + 1;

        [Test]
        public void ItIsOffUnlessAskedFor()
        {
            Assert.IsFalse(WaterLight.Parse(null));
            Assert.IsFalse(WaterLight.Parse(new[] { "game", "-water" }));
            Assert.IsTrue(WaterLight.Parse(new[] { "game", "-WATERLIGHT" }));
        }

        [Test]
        public void WithoutTheFlagItFollowsTheDefault()
        {
            WaterLight.ResetForTests();
            Assert.AreEqual(WaterLight.Default || WaterLight.Parse(System.Environment.GetCommandLineArgs()), WaterLight.On);
            WaterLight.Set(!WaterLight.Default);
            Assert.AreEqual(!WaterLight.Default, WaterLight.On);
            WaterLight.ResetForTests();
        }

        static WorldPlacement At(string piece, string cat, float x, float z)
        {
            Matrix4x4 m = Matrix4x4.identity;
            m.m03 = x;
            m.m23 = -z;
            return new WorldPlacement { Piece = piece, Cat = cat, Matrix = m };
        }

        /// <summary>A level field of ground, a puddle in its middle.</summary>
        static WorldPlan Field(int size)
        {
            var plan = new WorldPlan { Width = 20, Height = 20 };
            for (int z = 0; z < size; z++) for (int x = 0; x < size; x++) plan.Placements.Add(At("env_ground_cell", "ground", 10 - size / 2 + x + 0.5f, 10 - size / 2 + z + 0.5f));
            plan.Placements.Add(At(GroundMarks.Puddle, "ground_decal", 10f, 10f));
            return plan;
        }

        [Test]
        public void APoolIsLargeAndUnevenWithTheSwitchOnAndAsBeforeWithout()
        {
            WorldPlan plan = Field(12);
            GroundMarks.Pool small = GroundMarks.Pools(plan)[0], wide = GroundMarks.WidePools(plan)[0];
            Assert.AreEqual(GroundMarks.PuddleX, small.HalfLong, 1e-5f);
            Assert.AreEqual(0f, small.Uneven);
            Assert.GreaterOrEqual(wide.HalfShort * 2f * 73f * 0.82f, 60f, "pixels high at the match camera");
            float least = 9f, most = 0f;
            for (int i = 0; i < 36; i++)
            {
                float a = i * Mathf.PI / 18f, r = 0f;
                float dx = Mathf.Cos(a) * wide.HalfLong, dz = Mathf.Sin(a) * wide.HalfShort;
                while (r < 2f && GroundMarks.Inside(wide, wide.X + r * (dx * wide.AlongX - dz * wide.AlongZ), wide.Z + r * (dx * wide.AlongZ + dz * wide.AlongX)) > 0f) r += 0.01f;
                least = Mathf.Min(least, r);
                most = Mathf.Max(most, r);
            }
            Assert.Greater(most - least, 0.12f, "not an oval");
            Assert.That(most, Is.LessThan(1.25f));
            Assert.That(least, Is.GreaterThan(0.75f));
        }

        [Test]
        public void APoolKeepsToLevelGroundClearOfTreesOrIsLeftOut()
        {
            Assert.AreEqual(0, GroundMarks.WidePools(Field(2)).Count, "no room at all");
            WorldPlan plan = Field(12);
            plan.Placements.Add(At("env_tree_tall_s", "tree", 10.5f, 10.2f));
            List<GroundMarks.Pool> pools = GroundMarks.WidePools(plan);
            Assert.AreEqual(1, pools.Count);
            Assert.Less(GroundMarks.Inside(pools[0], 10.5f, 10.2f), -0.5f, "beside the tree, not under it");
            for (int z = 0; z < 80; z++) for (int x = 0; x < 80; x++)
                if (GroundMarks.Inside(pools[0], x * 0.25f, z * 0.25f) > 0f) Assert.IsTrue(x >= 16 && x < 64 && z >= 16 && z < 64, "water past the edge of the ground");
        }

        [Test]
        public void LowerLevelsGetLess()
        {
            WaterLight.Tier low = WaterLight.For(FramePolicy.LevelLow), mid = WaterLight.For(FramePolicy.LevelMedium), high = WaterLight.For(High);
            Assert.AreEqual(0, low.Detail);
            Assert.Less(low.Sprites, mid.Sprites);
            Assert.Less(mid.Sprites, high.Sprites);
            Assert.LessOrEqual(low.Sprites, 60);
            // The strips come on top: with the six falls the map shows, all of it together is lighter on Low than one kit fall was (756 triangles).
            var six = new List<WaterLight.Pour>();
            for (int i = 0; i < 6; i++) six.Add(new WaterLight.Pour { Lip = new Vector3(i * 9f, 0f, -5f), Out = new Vector2(1f, 0f), Half = WaterLight.FallHalf });
            int all = WaterLight.Sprites(low, six, null, 112, 72).Count;
            Assert.LessOrEqual(all, 60 + 6 * WaterLight.FallRows);
            Assert.Less(all * 2, 756);
            Assert.LessOrEqual(high.Rings, WaterLight.MaxRings);
        }

        static WorldPlacement FallAt(float x, float z, float yaw)
        {
            float a = yaw * Mathf.Deg2Rad;
            Matrix4x4 m = Matrix4x4.identity;
            m.m00 = Mathf.Cos(a); m.m02 = Mathf.Sin(a); m.m20 = -Mathf.Sin(a); m.m22 = Mathf.Cos(a);   // the model pours to its own +z
            m.m03 = x; m.m23 = -z;
            return new WorldPlacement { Piece = WaterLight.Fall, Cat = "water", Matrix = m };
        }

        [Test]
        public void OnlyWaterThatPoursTowardsTheCameraIsShown()
        {
            var plan = new WorldPlan { Width = 20, Height = 20 };
            plan.Placements.Add(FallAt(4f, 4f, 90f));    // to world +x
            plan.Placements.Add(FallAt(8f, 8f, 180f));   // to world -z
            List<WaterLight.Pour> now = WaterLight.Pours(plan, 225f), diamond = WaterLight.Pours(plan, 315f);
            Assert.AreEqual(1, now.Count, "the other one hangs behind its own island");
            Assert.AreEqual(1f, now[0].Out.x, 1e-4f);
            Assert.AreEqual(4.25f, now[0].Lip.x, 1e-4f, "past the edge");
            Assert.AreEqual(2, diamond.Count, "the other camera sees both");
            Assert.AreEqual(0, WaterLight.Pours(null, 225f).Count);
        }

        [Test]
        public void AFallIsOneStripFromItsPoolToItsEndAtEveryLevel()
        {
            var falls = new List<WaterLight.Pour>();
            for (int i = 0; i < 30; i++) falls.Add(new WaterLight.Pour { Lip = new Vector3(i * 3f, 0f, -5f), Out = new Vector2(1f, 0f), Half = WaterLight.FallHalf });
            foreach (int level in new[] { FramePolicy.LevelLow, FramePolicy.LevelMedium, High })
            {
                List<AmbientSprite> all = WaterLight.Sprites(WaterLight.For(level), falls, null, 112, 72);
                for (int i = 0; i < falls.Count * WaterLight.FallRows; i++)
                {
                    Assert.AreEqual(12, all[i].Kind, "the water lies under its spray and its mist");
                    Assert.AreEqual(i % WaterLight.FallRows, all[i].Seed, "pieces in order, none missing");
                    Assert.AreEqual(falls[i / WaterLight.FallRows].Lip, all[i].Anchor);
                }
                Assert.AreNotEqual(12, all[falls.Count * WaterLight.FallRows].Kind);
            }
        }

        [Test]
        public void AFallRunsOutOfAPoolThatReachesTheEdge()
        {
            WorldPlan plan = Field(12);
            plan.Placements.Add(FallAt(16f, 10f, 90f));
            float yaw = WaterLight.Yaw;
            WaterLight.Yaw = 225f;
            List<GroundMarks.Pool> pools = GroundMarks.WidePools(plan);
            WaterLight.Yaw = yaw;
            Assert.Greater(pools.Count, 4, "a stream, not one slab");
            Assert.Greater(GroundMarks.Inside(pools[1], 15.9f, 10f), 0.1f, "water right up to the edge");
            Assert.Greater(pools[1].HalfLong, WaterLight.FallHalf, "as wide as the fall");
            Assert.AreEqual(1f, Mathf.Abs(pools[1].AlongZ), 1e-4f, "it lies along the edge");
            Assert.AreEqual(1, GroundMarks.Pools(plan).Count, "none without the switch");

            // From the lip inland there is always more water touching it, until a pool at least as wide as the stream.
            var wet = new List<GroundMarks.Pool> { pools[1] };
            for (int i = 2; i < pools.Count; i++)
            {
                GroundMarks.Pool p = pools[i];
                Assert.IsTrue(wet.Exists(q => GroundMarks.Inside(q, p.X, p.Z) > 0f || GroundMarks.Inside(p, q.X, q.Z) > 0f), "a gap in the stream at " + i);
                wet.Add(p);
            }
            Assert.Less(pools.GetRange(2, pools.Count - 2).Min(p => p.X), 14.1f, "it comes from inland");
            foreach (GroundMarks.Pool p in pools.Skip(2))
                for (int k = 0; k < 16; k++)
                {
                    float x = p.X + Mathf.Cos(k * Mathf.PI / 8f) * p.HalfShort, z = p.Z + Mathf.Sin(k * Mathf.PI / 8f) * p.HalfShort;
                    Assert.IsTrue(z > 4f && z < 16f && x > 4f, "off the ground on a side that is not the fall's");
                }
        }

        [Test]
        public void TheShaderCountsTheSamePieces()
        {
            string s = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "_Game", "Art/Shaders/CMWaterLight.hlsl"));
            StringAssert.Contains($"#define CM_WL_FALL_ROWS {WaterLight.FallRows}.0 ", s);
            StringAssert.Contains("#define CM_WL_FALL_LEAD " + WaterLight.FallLead.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " ", s);
        }

        [Test]
        public void AStreamGoesRoundATree()
        {
            WorldPlan plan = Field(12);
            plan.Placements.Add(FallAt(16f, 10f, 90f));
            plan.Placements.Add(At("env_tree_tall_s", "tree", 13.2f, 10f));
            float yaw = WaterLight.Yaw;
            WaterLight.Yaw = 225f;
            List<GroundMarks.Pool> pools = GroundMarks.WidePools(plan);
            WaterLight.Yaw = yaw;
            foreach (GroundMarks.Pool p in pools) Assert.Less(GroundMarks.Inside(p, 13.2f, 10f), 0f, "water through the trunk");
        }

        [Test]
        public void TheEggsBasinTakesTheWaterOfThePoolsAndNothingElseChanges()
        {
            var v = new[] { new Vector3(0f, 0.27f, 1.6f), new Vector3(0f, 0.8f, 0.95f), new Vector3(0.66f, 0.28f, 1.6f), new Vector3(0f, 0.27f, 3.3f), new Vector3(2f, 0.27f, 1.6f), new Vector3(0.1f, 0.27f, 1.6f) };
            var cyan = new Color32(111, 192, 236, 0);
            var ring = new Color32(247, 249, 246, 64);
            var stone = new Color32(120, 118, 110, 0);
            var c = new[] { cyan, cyan, ring, cyan, cyan, stone };
            WaterLight.CalmBasin(v, c);
            for (int i = 0; i < 3; i++) Assert.Less(c[i].b, 210, "no bright cyan or white beside the egg");
            Assert.AreEqual(0, c[2].a, "the ring does not glow");
            Assert.AreEqual(cyan, c[3]);
            Assert.AreEqual(cyan, c[4]);
            Assert.AreEqual(stone, c[5]);
            Assert.IsTrue(WaterLight.BasinUnderside(new Vector3(0f, 0.25f, 1.6f), new Vector3(0.3f, 0.25f, 1.6f), new Vector3(0f, 0.25f, 1.9f)), "the faces under the water draw black through it");
            Assert.IsFalse(WaterLight.BasinUnderside(new Vector3(0f, 0.27f, 1.6f), new Vector3(0.3f, 0.27f, 1.6f), new Vector3(0f, 0.27f, 1.9f)), "the water itself stays");
        }

        [Test]
        public void EveryFallEndsInACloudThatIsAlwaysThere()
        {
            var falls = new List<WaterLight.Pour> { new WaterLight.Pour { Lip = new Vector3(5f, 0f, -5f), Out = new Vector2(1f, 0f), Half = WaterLight.FallHalf } };
            foreach (int level in new[] { FramePolicy.LevelLow, FramePolicy.LevelMedium, High })
            {
                List<AmbientSprite> banks = WaterLight.Sprites(WaterLight.For(level), falls, null, 112, 72).Where(s => s.Kind == 10 && s.Params.x > 0.5f).ToList();
                Assert.GreaterOrEqual(banks.Count, 1);
                Assert.Less(banks[0].Anchor.y, -4f, "at the foot, not before the rock");
                Assert.Greater(banks[0].Size, WaterLight.FallHalf * 2f, "wider than the water");
            }
        }

        [Test]
        public void LeavesNeverStartAboveTheLowestGround()
        {
            var falls = new List<WaterLight.Pour> { new WaterLight.Pour { Lip = new Vector3(5f, 0f, -5f), Out = new Vector2(1f, 0f), Half = WaterLight.FallHalf } };
            var trees = new List<Vector3> { new Vector3(3f, 1.5f, -4f), new Vector3(30f, 0f, -40f) };
            foreach (int level in new[] { FramePolicy.LevelLow, FramePolicy.LevelMedium, High })
            {
                WaterLight.Tier t = WaterLight.For(level);
                List<AmbientSprite> all = WaterLight.Sprites(t, falls, trees, 112, 72);
                int leaves = 0;
                foreach (AmbientSprite s in all)
                {
                    if (s.Kind != 11) continue;
                    leaves++;
                    Assert.LessOrEqual(s.Anchor.y, WaterLight.LeafTop);
                    Assert.Greater(s.Params.x, 0f, "a leaf only sinks");
                }
                Assert.AreEqual(t.Leaves, leaves);
                Assert.AreEqual(t.Leaves + t.Spray + t.Mist + WaterLight.FallRows, all.Count);
            }
        }

        [Test]
        public void RingsComeOnlyFromStepsInAPool()
        {
            var pools = new List<GroundMarks.Pool> { new GroundMarks.Pool { X = 10f, Z = 10f, AlongX = 1f, AlongZ = 0f, HalfLong = 1f, HalfShort = 1f } };
            var book = new RingBook();
            Assert.IsFalse(book.Walk(pools, 0, 20f, 20f, 1f, 1f), "dry ground");
            Assert.IsTrue(book.Walk(pools, 0, 10f, 10f, 1f, 1f));
            Assert.IsFalse(book.Walk(pools, 0, 10.1f, 10f, 1f, 1.2f), "it has hardly moved");
            Assert.IsTrue(book.Walk(pools, 0, 10.5f, 10f, 1f, 1.4f));
            Assert.AreEqual(-10f, book.Rows[0].y, 1e-4f, "world z");
            Assert.IsTrue(book.Drop(pools, 10f, 10.6f, 2f));
            Assert.IsFalse(book.Drop(pools, 10f, 10.6f, 2.1f), "the same splash twice");
            for (int i = 0; i < 30; i++) book.Walk(pools, 1, i % 2 == 0 ? 9.5f : 10.5f, 10f, 1f, 3f + i);
            Assert.AreEqual(WaterLight.MaxRings, book.Rows.Length);
        }

        [Test]
        public void LampsPaintTheirOwnBytesOnly()
        {
            var px = new byte[64 * 64 * 4];
            WaterLight.PaintLamps(px, new List<WaterLight.Lamp> { new WaterLight.Lamp { X = 8f, Z = 8f, Reach = 2f, Strength = 1f }, new WaterLight.Lamp { X = 4f, Z = 4f, Reach = 1f, Strength = 1f, Cool = true } }, 64, 64);
            int warm = 0, cool = 0;
            for (int i = 0; i < px.Length; i += 4)
            {
                Assert.AreEqual(0, px[i] + px[i + 1], "the seams and the water stay");
                warm += px[i + 2];
                cool += px[i + 3];
            }
            Assert.Greater(warm, 0);
            Assert.Greater(cool, 0);
        }

        [Test]
        public void OnlyTheRopesSwing()
        {
            Assert.AreEqual(0f, WaterLight.Rope(new Vector3(0f, 0.1f, -1f)), "deck");
            Assert.AreEqual(0f, WaterLight.Rope(new Vector3(1.55f, 0.5f, 0.05f)), 1e-4f, "at the post");
            Assert.Greater(WaterLight.Rope(new Vector3(-1.55f, 0.48f, -1.02f)), 0.9f, "half way");
        }

        [Test]
        public void NightHasNoSunAndBrighterLamps()
        {
            var day = new TimeOfDayPreset { Stars = 0f, LightPools = 0f };
            var night = new TimeOfDayPreset { Stars = 1f, LightPools = 1f };
            Assert.AreEqual(1f, WaterLight.Light(day).x);
            Assert.AreEqual(1f, WaterLight.Light(day).z, 1e-4f);
            Assert.AreEqual(0f, WaterLight.Light(night).z, 1e-4f);
            Assert.Less(WaterLight.Light(night).y, WaterLight.Light(day).y);
            Assert.Greater(WaterLight.LampLight(night), WaterLight.LampLight(day));
        }
    }
}
