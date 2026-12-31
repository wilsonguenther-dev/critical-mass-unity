using System.Collections.Generic;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Atmosphere;
using CriticalMass.Runtime.View.Dressing;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>The WaterLight switch: off unless asked for, what each quality level gets, and that nothing of it can hide a fight.</summary>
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
        public void LowerLevelsGetLess()
        {
            WaterLight.Tier low = WaterLight.For(FramePolicy.LevelLow), mid = WaterLight.For(FramePolicy.LevelMedium), high = WaterLight.For(High);
            Assert.AreEqual(0, low.Detail);
            Assert.Less(low.Sprites, mid.Sprites);
            Assert.Less(mid.Sprites, high.Sprites);
            Assert.LessOrEqual(low.Sprites, 60);
            Assert.LessOrEqual(high.Rings, WaterLight.MaxRings);
        }

        [Test]
        public void TheFallIsASmallSheetThatFacesOut()
        {
            WaterLight.FallSheet(out Vector3[] v, out Vector3[] n, out Vector2[] uv, out int[] tri);
            Assert.AreEqual(104 * 3, tri.Length);
            Assert.AreEqual(v.Length, n.Length);
            Assert.AreEqual(v.Length, uv.Length);
            for (int t = 0; t < tri.Length; t += 3)
                Assert.Greater(Vector3.Dot(Vector3.Cross(v[tri[t + 1]] - v[tri[t]], v[tri[t + 2]] - v[tri[t]]), new Vector3(0f, 1f, 0.5f)), 0f, "triangle " + t / 3 + " is turned away");
            foreach (Vector2 u in uv)
            {
                Assert.That(u.x, Is.InRange(-1f, 1f));
                Assert.That(u.y, Is.InRange(0f, 1.15f));
            }
        }

        [Test]
        public void EachFallHasItsOwnStretchOfThePaint()
        {
            for (int i = -200; i < 200; i++) Assert.That(WaterLight.Which(i * 0.7f, -i * 1.3f), Is.InRange(0, 15));
            Assert.AreNotEqual(WaterLight.Which(10f, -12f), WaterLight.Which(11f, -12f));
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
                Assert.AreEqual(t.Leaves + t.Spray + t.Mist, all.Count);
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
