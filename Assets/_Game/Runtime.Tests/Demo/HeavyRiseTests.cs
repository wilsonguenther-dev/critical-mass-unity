using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Demo;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The grown kaiju gets up drowsily, and the picture of HATCH NOW holds it and the player.</summary>
    public sealed class HeavyRiseTests
    {
        const double Frame = 1 / 60.0;

        static bool InTheAir(int i, double u) => HeavyRise.Goal(i, u).y > HeavyRise.Goal(i, 0).y + 0.01f;

        [Test]
        public void WhatStandsOnTheGroundDoesNotMoveOnIt()
        {
            for (int i = 0; i < 4; i++)
                for (double u = 0; u < GrowingUp.Up; u += Frame)
                {
                    Vector3 a = HeavyRise.Goal(i, u), b = HeavyRise.Goal(i, u + Frame);
                    Assert.Less((a - b).magnitude, 0.25f, "no jump, limb " + i + " at " + u);
                    if (InTheAir(i, u) || InTheAir(i, u + Frame)) continue;
                    a.y = b.y = 0;
                    Assert.Less((a - b).magnitude, 0.02f, "limb " + i + " slides at " + u);
                }
        }

        [Test]
        public void ItAlwaysStandsOnAFistAndAFoot()
        {
            for (double u = 0; u < GrowingUp.Up; u += Frame)
            {
                Assert.IsFalse(InTheAir(0, u) && InTheAir(1, u), "both feet at " + u);
                Assert.IsFalse(InTheAir(2, u) && InTheAir(3, u), "both fists at " + u);
            }
        }

        [Test]
        public void TheWeightGoesItCatchesItselfAndTheHeadComesUpLast()
        {
            Assert.AreEqual(0f, HeavyRise.Tip(HeavyRise.Slips), "it leans on the wrong fist first");
            Assert.Greater(HeavyRise.Tip(HeavyRise.Caught), 0.95f);
            Assert.IsFalse(InTheAir(3, HeavyRise.Caught + 0.001), "the other fist is down when the fall ends");
            Assert.Greater(HeavyRise.Droop(1.45), 0.9f);
            Assert.Less(GrowingUp.Low(1.45), 0.25f, "nearly up, and the head still hangs");
            Assert.AreEqual(0f, HeavyRise.Tip(GrowingUp.Up), 1e-4f);
            Assert.AreEqual(0f, HeavyRise.Droop(GrowingUp.RoarAt), 1e-4f, "then it roars");
            Assert.AreEqual(1f, GrowingUp.Size(HeavyRise.LeftFistWrong, 0.4f), 1e-4f, "it does not grow any more while its fists carry it");
            Assert.AreEqual(0, HeavyRise.Thuds(0.5));
            Assert.AreEqual(4, HeavyRise.Thuds(GrowingUp.Up));
        }

        // ---- the picture from above

        const float Yaw = HatchShot.UnityYaw;

        [TestCase(1.778f)] [TestCase(1.6f)] [TestCase(2.333f)]
        public void HeIsClearOfEveryBoxWhereverHeStands(float aspect)
        {
            int together = 0;
            for (int way = 0; way < 360; way += 10)
                for (float far = 0.5f; far < 26f; far += 0.5f)
                {
                    Vector3 him = new Vector3(far * Mathf.Cos(way * Mathf.Deg2Rad), 0, far * Mathf.Sin(way * Mathf.Deg2Rad));
                    float share = HatchFrame.Share(Vector3.zero, him, Yaw, aspect);
                    Assert.IsTrue(HatchFrame.Clear(HatchFrame.Seen(him * (1f - share * 1.0005f), Yaw, aspect)), way + " degrees, " + far + " m");
                    bool both = HatchFrame.Keeps(false, Vector3.zero, him, share, Yaw, aspect);
                    if (both) together++;
                    if (far <= 9f) Assert.IsTrue(both, "both have room, " + way + " degrees, " + far + " m");
                    Assert.IsTrue(HatchFrame.Keeps(true, Vector3.zero, him, share, Yaw, aspect), "he stays in it");
                }
            Assert.Greater(together, 36 * 18);
            Assert.AreEqual(0f, HatchFrame.Share(Vector3.zero, new Vector3(0.1f, 0, 0.1f), Yaw, aspect), "near it the kaiju keeps the middle");
        }

        [Test]
        public void TheClearPlaceTouchesNoBoxOfTheScreen()
        {
            var clear = Rect.MinMaxRect(HatchFrame.Left * 1920f, (1f - HatchFrame.High) * 1080f - 150f, HatchFrame.Right * 1920f, (1f - HatchFrame.Low) * 1080f);   // his body and tag stand over his feet
            foreach (DemoBox b in System.Enum.GetValues(typeof(DemoBox)))
            {
                Rect r = DemoHudLayout.Of(b, false, false);
                Assert.IsFalse(r.Overlaps(clear), b + " " + r);
            }
        }

        [Test]
        public void NothingIsWrittenOverItsFaceUntilItHasRoared()
        {
            Assert.IsFalse(HatchStory.FaceToFace(-HatchStory.Breath - 0.1));
            for (double t = -HatchStory.Breath; t < ArtMapping.HatchlingSeconds + GrowingUp.RoarAt + GrowingUp.RoarHeard + 1; t += 0.05) Assert.IsTrue(HatchStory.FaceToFace(t));
            Assert.IsFalse(HatchStory.FaceToFace(20));
            Assert.IsFalse(HatchStory.FaceToFace(double.NaN));
        }
    }
}
