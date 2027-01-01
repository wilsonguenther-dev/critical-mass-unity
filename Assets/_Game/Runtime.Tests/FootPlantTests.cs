using System;
using CriticalMass.Runtime.View.Anim;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>The rules that keep a running fighter's standing foot on its spot (FootPlant) and its legs from swinging round
    /// when somebody brushes past (LegHeading). Pure maths; the drawn result is AnimationPassPlayTests' eight rows.</summary>
    public sealed class FootPlantTests
    {
        const double Ref = 0.203, Dt = 1.0 / 60;

        /// <summary>Running to the character's left (facing +z, moving -x) until everything has settled.</summary>
        static LegHeading Sideways(double phase = Ref)
        {
            var h = new LegHeading();
            for (int i = 0; i < 60; i++) h.Step(-3.6, 0, -3.6, 0, 0, phase, Ref, Dt);
            Assert.AreEqual(1, h.Side);
            Assert.AreEqual(30, h.Warp, 1e-6);
            return h;
        }

        /// <summary>Shoved away from a foot the leg cannot keep there, he steps; he does not drag it. A walk never gets there.</summary>
        [Test]
        public void AFootTheLegCannotKeepStepsInsteadOfDragging()
        {
            Assert.IsFalse(FootPlant.GivesUp(Vector2.zero, Vector2.zero));
            Assert.IsFalse(FootPlant.GivesUp(new Vector2(0.15f, 0f), new Vector2(0.15f, 0f)), "held where it stands");
            Assert.IsFalse(FootPlant.GivesUp(new Vector2(0.15f, 0f), new Vector2(0.12f, 0f)), "three centimetres are the clip's own unevenness");
            Assert.IsTrue(FootPlant.GivesUp(new Vector2(0.19f, 0f), new Vector2(0.08f, 0f)), "the new Demolitions, shoved while moving down-left");
            Assert.IsTrue(FootPlant.GivesUp(new Vector2(0f, FootPlant.MaxHold), new Vector2(0f, FootPlant.MaxHold)), "the furthest a foot is held");
        }

        /// <summary>After a Reset the legs know nothing of the way he went before it: the same start picks the same strafe.</summary>
        [Test]
        public void AResetForgetsTheWayHeWentBefore()
        {
            for (int before = 0; before < 360; before += 15)
            {
                var h = new LegHeading();
                double a = before * Math.PI / 180, bx = 4 * Math.Sin(a), bz = 4 * Math.Cos(a);
                for (int i = 0; i < 20; i++) h.Step(bx, bz, bx, bz, 0, 0, 0.2, 1 / 30.0);
                h.Reset();
                for (int i = 0; i < 2; i++) h.Step(0, 0, 0, 0, 0, 0, 0.2, 1 / 30.0);   // he stands, facing ahead
                Assert.AreEqual(Locomotion.NoSide, h.Side, "standing, after going " + before);
                double r = 91.1 * Math.PI / 180;
                for (int i = 0; i < 10; i++) h.Step(4 * Math.Sin(r), 4 * Math.Cos(r), 4 * Math.Sin(r), 4 * Math.Cos(r), 0, 0, 0.2, 1 / 30.0);
                Assert.AreEqual(5, h.Side, "to the right: StrafeR, after going " + before);
            }
        }

        [Test]
        public void AShortPushDoesNotSwapTheStrafeOrSwingTheLegs()
        {
            LegHeading h = Sideways();
            double before = h.Warp;
            // 0.17 s pushed 45 degrees off, still walking left by its own velocity
            for (int i = 0; i < 10; i++)
            {
                h.Step(-2.5, -2.5, -3.6, 0, 0, Ref, Ref, Dt);
                Assert.AreEqual(1, h.Side, "frame " + i);
                Assert.LessOrEqual(Math.Abs(h.Warp - before), 60 * Dt / LegHeading.FadeSeconds + 1e-6, "one frame's turn, frame " + i);
                before = h.Warp;
            }
            Assert.LessOrEqual(Math.Abs(Locomotion.Wrap180(-135 - h.YawDeg)), LegHeading.HoldDeg + 1e-6, "never more than HoldDeg from where the body goes");
        }

        [Test]
        public void TheFightersOwnTurnMovesTheLegsAtOnce()
        {
            LegHeading h = Sideways();
            for (int i = 0; i < 12; i++) h.Step(-2.5, 2.5, -2.5, 2.5, 0, Ref, Ref, Dt);
            Assert.AreEqual(-45, h.YawDeg, 1e-6);
            Assert.AreEqual(0.25f, h.Weights[0], 1e-4f);
            Assert.AreEqual(0.75f, h.Weights[1], 1e-4f);
            Assert.AreEqual(0, h.Warp, 1e-4);
        }

        [Test]
        public void TheStrafesSwapOnlyWithBothFeetInTheAir()
        {
            // 110 degrees: past the change-over, still in the sideways sector
            double r = 110 * Math.PI / 180, vx = -3.6 * Math.Sin(r), vz = 3.6 * Math.Cos(r);
            LegHeading h = Sideways();
            for (int i = 0; i < 60; i++) h.Step(vx, vz, vx, vz, 0, Ref, Ref, Dt);
            Assert.AreEqual(1, h.Side, "a foot is down: no swap, however long it is wanted");
            h.Step(vx, vz, vx, vz, 0, Ref + 0.15, Ref, Dt);
            Assert.AreEqual(2, h.Side, "in the air");
            Assert.Less(h.Weights[2], 0.5f, "and it fades in");
            for (int i = 0; i < 12; i++) h.Step(vx, vz, vx, vz, 0, Ref + 0.15, Ref, Dt);
            Assert.AreEqual(1f, h.Weights[2], 1e-5f);
            Assert.AreEqual(-10, h.Warp, 1e-4);
        }

        [Test]
        public void AFootStaysWhereItCameDownUntilItLifts()
        {
            bool down = false, has = false;
            float floor = 0, lift = 0;
            Vector2 at = default, off = default;
            FootPlant.Step(ref down, ref has, ref floor, ref at, ref off, ref lift, new Vector2(0, 0), 0.02f, true, true, Dt);
            Assert.IsTrue(down);
            for (int i = 1; i <= 5; i++)
            {
                var toe = new Vector2(0.03f * i, 0.01f * i);
                FootPlant.Step(ref down, ref has, ref floor, ref at, ref off, ref lift, toe, 0.03f, true, true, Dt);
                Assert.AreEqual(0f, (toe + off).magnitude, 1e-5f, "sample " + i);
                Vector2 was = off;
                FootPlant.Step(ref down, ref has, ref floor, ref at, ref off, ref lift, toe, 0.03f, true, true, 0);
                Assert.AreEqual(was, off, "a repeated view update changes nothing");
            }
            FootPlant.Step(ref down, ref has, ref floor, ref at, ref off, ref lift, new Vector2(1, 0), 0.03f, true, true, Dt);
            Assert.AreEqual(FootPlant.MaxHold, off.magnitude, 1e-5f, "dragged, never stretched further");
            for (int i = 0; i < 20; i++) FootPlant.Step(ref down, ref has, ref floor, ref at, ref off, ref lift, new Vector2(1, 0), 0.2f, false, true, Dt);
            Assert.IsFalse(down);
            Assert.Less(off.magnitude, 0.001f, "in the air the clip has the foot back");
        }

        /// <summary>A mix of two clips in a sharp turn puts the toes into the ground for a frame: that is no floor.</summary>
        [Test]
        public void ToesInTheGroundAreNoFloorAndComeUp()
        {
            bool down = false, has = false;
            float floor = 0, lift = 0;
            Vector2 at = default, off = default;
            FootPlant.Step(ref down, ref has, ref floor, ref at, ref off, ref lift, Vector2.zero, 0.04f, true, true, Dt);
            FootPlant.Step(ref down, ref has, ref floor, ref at, ref off, ref lift, Vector2.zero, -0.01f, true, true, Dt);
            Assert.AreEqual(FootPlant.LeastFloor, floor, 1e-5f);
            Assert.AreEqual(FootPlant.LeastFloor, -0.01f + lift, 1e-5f, "the standing toes are on the ground, not in it");
            FootPlant.Step(ref down, ref has, ref floor, ref at, ref off, ref lift, Vector2.one, 0f, false, true, Dt);
            Assert.AreEqual(FootPlant.LeastFloor + FootPlant.SwingClear, lift, 1e-5f, "and the swinging foot clears the real floor");
        }

        [TestCase(0.05f, 0.6f, 0f)] [TestCase(0.6f, 0.22f, 0f)] [TestCase(0.32f, 0.5f, 0.1f)]
        public void TheLowerFootIsNeverFurtherOffTheGroundThanAStride(float left, float right, float over) =>
            Assert.AreEqual(over, FootPlant.Over(left, right), 1e-5f);

        /// <summary>The flight of a run: the nearer foot decides, a foot on the ground means no drop, and a leap is not pulled flat.</summary>
        [TestCase(0f, 0.2f, 0f)] [TestCase(0.02f, 0.02f, 0f)] [TestCase(0.08f, 0.2f, 0.03f)] [TestCase(0.2f, 0.08f, 0.03f)] [TestCase(0.3f, 0.3f, 0.035f)]
        public void TheHipsComeDownALittleInTheFlightOfAStep(float left, float right, float down) =>
            Assert.AreEqual(down, FootPlant.Hop(left, right), 1e-5f);

        [Test]
        public void ASwingingFootClearsTheGroundAndNeverCountsAsDown()
        {
            bool down = false, has = false;
            float floor = 0, lift = 0;
            Vector2 at = default, off = default;
            FootPlant.Step(ref down, ref has, ref floor, ref at, ref off, ref lift, Vector2.zero, 0.05f, true, true, Dt);
            down = false;
            FootPlant.Step(ref down, ref has, ref floor, ref at, ref off, ref lift, Vector2.one, 0.04f, false, true, Dt);
            Assert.IsFalse(down);
            Assert.AreEqual(0.05f + FootPlant.SwingClear, 0.04f + lift, 1e-5f);
        }

        [TestCase(0.05f, 0f, 0f)] [TestCase(0.15f, 0f, 0.1f)] [TestCase(-0.15f, 0.05f, 0.1f)]   // 0.2 to the side swings the foot round: AHeldFootTipsUpButDoesNotSwingRound
        public void TheLegReachesTheToesPointWithoutStretching(float x, float y, float z)
        {
            Vector3 hip = new Vector3(0, 0.5f, 0), knee = new Vector3(0, 0.29f, 0.06f), ankle = new Vector3(0, 0.08f, 0), toe = new Vector3(0, 0.02f, 0.12f);
            var move = new Vector3(x, y, z);
            Assert.IsTrue(FootPlant.Solve(hip, knee, ankle, toe, move, out Vector3 k, out Vector3 a, out Vector3 t));
            Assert.AreEqual(0f, (t - (toe + move)).magnitude, 1e-4f, "the toes are where they were asked");
            Lengths(hip, knee, ankle, toe, k, a, t);
        }

        [Test]
        public void TooFarAMoveIsCutShort()
        {
            Vector3 hip = new Vector3(0, 0.5f, 0), knee = new Vector3(0, 0.29f, 0.06f), ankle = new Vector3(0, 0.08f, 0), toe = new Vector3(0, 0.02f, 0.12f);
            Assert.IsTrue(FootPlant.Solve(hip, knee, ankle, toe, new Vector3(0.9f, 0, 0), out Vector3 k, out Vector3 a, out Vector3 t));
            Assert.Less(t.x, 0.6f);
            Assert.Greater(t.x, 0.1f);
            Lengths(hip, knee, ankle, toe, k, a, t);
        }

        /// <summary>
        /// Build five: in a quick turn the stretched leg swung the held foot round over its toes, up to 150 degrees for a few
        /// frames (the Builder's front read 41 degrees off). A foot that would turn further than SideTwist lets go instead.
        /// </summary>
        [Test]
        public void AHeldFootTipsUpButDoesNotSwingRound()
        {
            Vector3 hip = new Vector3(0, 0.5f, 0), knee = new Vector3(0, 0.29f, 0.06f), ankle = new Vector3(0, 0.08f, 0), toe = new Vector3(0, 0.02f, 0.12f);
            for (int d = 0; d < 24; d++)
            for (float far = 0.05f; far <= FootPlant.MaxHold; far += 0.05f)
            {
                double a = d * Math.PI / 12;
                var move = new Vector3((float)Math.Sin(a), 0f, (float)Math.Cos(a)) * far;
                Assert.IsTrue(FootPlant.Solve(hip, knee, ankle, toe, move, out Vector3 k, out Vector3 an, out Vector3 t));
                Lengths(hip, knee, ankle, toe, k, an, t);
                Vector3 was = toe - ankle, now = t - an;
                Assert.IsTrue(FootPlant.Straight(was, now), d * 15 + " degrees, " + far);
                Assert.Greater(now.z, 0f, "the toes stay in front");
                Assert.LessOrEqual(Math.Abs(now.x), FootPlant.SideTwist * was.magnitude + 1e-4f);
            }
            Assert.IsFalse(FootPlant.Straight(new Vector3(0, -0.06f, 0.12f), new Vector3(0.1f, -0.06f, 0.06f)), "swung to the side");
            Assert.IsFalse(FootPlant.Straight(new Vector3(0, -0.06f, 0.12f), new Vector3(0, -0.13f, -0.03f)), "tipped over past upright");
            Assert.IsTrue(FootPlant.Straight(new Vector3(0, -0.06f, 0.12f), new Vector3(0, -0.12f, 0.06f)), "up on the toes");
        }

        static void Lengths(Vector3 hip, Vector3 knee, Vector3 ankle, Vector3 toe, Vector3 k, Vector3 a, Vector3 t)
        {
            Assert.AreEqual((knee - hip).magnitude, (k - hip).magnitude, 1e-4f, "thigh");
            Assert.AreEqual((ankle - knee).magnitude, (a - k).magnitude, 1e-4f, "shin");
            Assert.AreEqual((toe - ankle).magnitude, (t - a).magnitude, 1e-4f, "foot");
        }
    }
}
