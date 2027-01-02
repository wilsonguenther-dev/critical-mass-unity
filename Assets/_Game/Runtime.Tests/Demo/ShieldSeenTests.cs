using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Skills;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The Warrior's shield in the demo: up at once, there until it ends, white where a blow is stopped.</summary>
    public sealed class ShieldSeenTests
    {
        [Test]
        public void TheShieldIsUpOnTheFirstFrameAndComesDownSoftly()
        {
            float k = ShieldHold.Weight(0f, true, 0f);
            Assert.GreaterOrEqual(k, 0.8f, "on the very frame of the press");
            Assert.AreEqual(1f, ShieldHold.Weight(k, true, 1f / 30f), 1e-4f, "whole a tick later");
            Assert.That(ShieldHold.Weight(1f, false, 1f / 30f), Is.InRange(0.5f, 0.99f));
            Assert.AreEqual(0f, ShieldHold.Weight(1f, false, ShieldHold.FallSeconds), 1e-4f);
        }

        [Test]
        public void ABlockedBlowKnocksItBackAndItComesOutAgain()
        {
            Assert.AreEqual(1f, ShieldHold.Kick(0), 1e-4f);
            Assert.AreEqual(0f, ShieldHold.Kick(ShieldHold.KickSeconds), 1e-4f);
            Assert.AreEqual(0f, ShieldHold.Kick(-0.01), 1e-4f, "not before the blow");
            Assert.AreEqual(0f, ShieldHold.Kick(1e6), 1e-4f, "no blow yet in this match");
        }

        [Test]
        public void BehindItHeStandsBraced()
        {
            Assert.AreEqual(0f, ShieldHold.Stumble(1f), 1e-4f, "up: a missed swing does not turn him and the shield round");
            Assert.AreEqual(1f, ShieldHold.Stumble(0f), 1e-4f, "down: the whole stumble");
            Assert.Less(ShieldHold.Stumble(ShieldHold.FirstFrame), 0.25f);
            Assert.AreEqual(0.5f, ShieldHold.Stumble(0.5f), 1e-4f, "softly in between");
        }

        [Test]
        public void TheWallStandsAtOnceFlashesAtABlowAndSinksAtTheEnd()
        {
            Assert.GreaterOrEqual(SkillFxCore.RaisedShare(0, 2.5), 0.5f);
            Assert.AreEqual(1f, SkillFxCore.RaisedShare(0.1, 2.4), 1e-4f);
            Assert.AreEqual(1f, SkillFxCore.RaisedShare(2.1, 0.4), 1e-4f, "it does not fade while it still blocks for a while");
            Assert.Less(SkillFxCore.RaisedShare(2.4, 0.1), 0.5f);
            Assert.AreEqual(0f, SkillFxCore.RaisedFlash(1, double.PositiveInfinity, false), 1e-4f, "no blow, no flash");
            Assert.AreEqual(1f, SkillFxCore.RaisedFlash(1, 0, false), 1e-4f);
            Assert.LessOrEqual(SkillFxCore.RaisedFlash(1, 0, true), 0.35f + 1e-4f, "calmer with less flashing");
        }

        static Vector3 EyeAt(float around, float above)
        {
            float a = around * Mathf.Deg2Rad, p = above * Mathf.Deg2Rad;   // around: 0 before him, 180 behind him, + on his right
            return new Vector3(Mathf.Cos(p) * Mathf.Sin(a), Mathf.Sin(p), Mathf.Cos(p) * Mathf.Cos(a));
        }

        static float Round(ShieldHold.View v, Vector3 eye) => Mathf.Abs(Vector3.Dot(ShieldHold.Face(v), eye));

        /// <summary>55 is the high camera, 14 third person, 40 third person tipped for a fight, 50 as far as it goes.</summary>
        [Test]
        public void FromEverySideABigRoundIsSeen([Values(0f, 14f, 25f, 40f, 50f, 55f)] float above)
        {
            for (int around = -180; around < 180; around += 5)
            {
                ShieldHold.View v = default;
                Vector3 eye = EyeAt(around, above);
                ShieldHold.Look(ref v, eye, 0f);
                Assert.GreaterOrEqual(Round(v, eye), 0.55f, $"raised with the eye {around} degrees round, {above} up");
                Assert.That(v.Yaw, Is.InRange(-ShieldHold.MostYaw, ShieldHold.MostYaw));
                Assert.That(v.Lean, Is.InRange(ShieldHold.LeastLean, ShieldHold.MostLean), "never flat over his head, never tipped on its face");
            }
            // turning all the way round with it up, both ways, slowly: where he comes to rest it is as big as when it is raised there
            foreach (int way in new[] { 1, -1 })
            {
                ShieldHold.View v = default;
                for (int step = 0; step <= 720; step++)
                {
                    Vector3 eye = EyeAt(way * step, above);
                    for (int t = 0; t < 12; t++) ShieldHold.Look(ref v, eye, 1f / 30f);
                    Assert.GreaterOrEqual(Round(v, eye), 0.55f, $"turned to {way * step} degrees, {above} up");
                }
            }
        }

        /// <summary>The eye this far round him, measured from his feet like a camera: in third person "beside him" is already behind the shield.</summary>
        static Vector3 EyeFromHisFeet(float around, float above)
        {
            bool high = above > 50f;
            return EyeAt(around, above) * (high ? 23.4f : 4.4f) + new Vector3(0f, (high ? 1.1f : 2.2f) - ShieldHold.FrontUp, -ShieldHold.FrontAhead);
        }

        /// <summary>The stone in the team's colour says shield, and whose: straight beside him he shows it, whichever side and whichever way he turned.</summary>
        [Test]
        public void StraightBesideHimItIsTheFrontAndBehindHimTheBack([Values(14f, 25f, 40f, 50f, 55f)] float above, [Values(1, -1)] int side)
        {
            ShieldHold.View v = default;
            void To(float around) { for (int t = 0; t < 15; t++) ShieldHold.Look(ref v, EyeFromHisFeet(side * around, above), 1f / 30f); }
            for (int around = 0; around <= 90; around += 5) { To(around); Assert.IsFalse(v.Inner, $"turning away, {around} round"); }
            Assert.GreaterOrEqual(Round(v, EyeFromHisFeet(side * 90f, above).normalized), 0.6f, "a big round");
            for (int around = 95; around <= 180; around += 5) To(around);
            Assert.IsTrue(v.Inner, "the eye behind him");
            for (int around = 175; around >= 90; around -= 5) To(around);
            Assert.IsFalse(v.Inner, "turning back, straight beside him");
            v = default;
            ShieldHold.Look(ref v, EyeFromHisFeet(side * 90f, above), 0f);
            Assert.IsFalse(v.Inner, "raised there");
        }

        [Test]
        public void FromItsFrontToItsBackItTakesItsTime()
        {
            ShieldHold.View v = default;
            ShieldHold.Look(ref v, EyeAt(60f, 14f), 0f);
            float took = 0f, was = v.Yaw, most = 0f;
            for (int t = 0; t < 30 && !v.Inner; t++) { was = v.Yaw; ShieldHold.Look(ref v, EyeAt(120f, 14f), 1f / 60f); took = 1f / 60f; }
            Assert.IsTrue(v.Inner, "it began");
            do
            {
                ShieldHold.Look(ref v, EyeAt(120f, 14f), 1f / 60f);
                took += 1f / 60f;
                most = Mathf.Max(most, Mathf.Abs(v.Yaw - was));
                was = v.Yaw;
            } while (v.Changing > 0f && took < 1f);
            Assert.That(took, Is.InRange(0.25f, 0.301f));
            Assert.AreEqual(-ShieldHold.MostYawBack, v.Yaw, 0.01f, "and is there then");
            Assert.Less(most, 10f, "no jump in one frame");
        }

        [Test]
        public void ItTurnsSmoothlyAndDoesNotFlutter()
        {
            foreach (float above in new[] { 14f, 55f })
            {
                ShieldHold.View v = default;
                int changes = 0;
                for (int t = 0; t < 360 * 4; t++)
                {
                    ShieldHold.View was = v;
                    ShieldHold.Look(ref v, EyeAt(t * 0.25f + (t % 2 == 0 ? 1.5f : -1.5f), above), 1f / 60f);   // once round, trembling
                    if (t == 0) continue;
                    Assert.Less(Vector3.Dot(ShieldHold.Face(was), ShieldHold.Face(v)) < 1f ? Mathf.Acos(Vector3.Dot(ShieldHold.Face(was), ShieldHold.Face(v))) * Mathf.Rad2Deg : 0f, 22f, "in one frame");
                    if (was.Inner != v.Inner) changes++;
                }
                Assert.LessOrEqual(changes, 2, "its front to its back and again, once each");
            }
        }

        /// <summary>Straight behind his head it read as a big hat: with the eye behind him it is out on his shield side, or across him.</summary>
        [Test]
        public void WithTheEyeBehindHimItStandsBesideHisHead()
        {
            foreach (float above in new[] { 14f, 40f, 55f })
                for (int around = -45; around <= 45; around += 5)
                {
                    ShieldHold.View v = default;
                    ShieldHold.Look(ref v, EyeAt(180 + around, above), 0f);
                    Assert.AreEqual(1f, Mathf.Abs(v.Side), 1e-4f, $"{around} from straight behind, {above} up");
                }
            ShieldHold.View before = default;
            ShieldHold.Look(ref before, EyeAt(0f, 55f), 0f);
            Assert.AreEqual(0f, before.Side, 1e-4f, "before him it is in front of him");
        }

        [Test]
        public void ALongFrameDoesNotEatAWord()
        {
            Assert.Less(WorldWords.Aged(WorldWords.Aged(0f, 1.5f), 1.5f), ActionTags.Seconds * 0.5f, "two frames of a second and a half: the word is still there");
            Assert.AreEqual(0.016f, WorldWords.Aged(0f, 0.016f), 1e-6f, "an ordinary frame counts whole");
        }

        [Test]
        public void TheFirstWordRanksLikeTheSmallOne() => Assert.AreEqual(WorldWords.Rank(ActionTags.Blocked), WorldWords.Rank(ActionTags.FirstBlockWord));
    }
}
