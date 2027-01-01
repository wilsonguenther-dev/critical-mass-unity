using System;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Sim.Config;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>demo/move-feel: the pure parts of the weight, the standing feet and the swinging knee.</summary>
    public class MoveFeelTests
    {
        static readonly ClassId[] Classes = { ClassId.Warrior, ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer };

        /// <summary>Runs a body along z: speed(t) in u/s; calls each(t, body) after every frame.</summary>
        static BodyMotion Go(ClassId c, Func<double, double> speed, double seconds, double fps, Action<double, BodyMotion> each)
        {
            var b = new BodyMotion();
            double z = 0;
            for (int n = 0; n < seconds * fps; n++)
            {
                double t = n / fps;
                z += speed(t) / fps;
                b.Step(BodyFeel.Of(c), new Vector3(0f, 0f, (float)z), 0, true, 0f, (float)(1 / fps));
                each(t, b);
            }
            return b;
        }

        static double StartStop(double t) => t < 1 ? 0 : t < 1.12 ? 4.6 * (t - 1) / 0.12 : t < 3 ? 4.6 : t < 3.08 ? 4.6 * (1 - (t - 3) / 0.08) : 0;

        [Test]
        public void HeLeansIntoAStartAtOnceAndBackOnAStopAndSettles([Values(30, 60, 144)] int fps)
        {
            foreach (ClassId c in Classes)
            {
                float first = 0, start = 0, run = 0, stop = 0, past = 0, end = 0;
                Go(c, StartStop, 5, fps, (t, b) =>
                {
                    float l = b.LeanDeg.y;
                    if (t <= 1.0 + 0.067) first = l;
                    if (t < 2) start = Mathf.Max(start, l);
                    if (t > 2.3 && t < 3) run = Mathf.Max(run, Mathf.Abs(l));
                    if (t > 3 && t < 4) { stop = Mathf.Min(stop, l); if (t > 3.2) past = Mathf.Max(past, l); }
                    if (t > 4.3) end = Mathf.Max(end, Mathf.Abs(l));
                });
                Assert.Greater(first, 0.15f, c + ": the lean shows within two ticks of the start");
                Assert.That(start, Is.InRange(3f, 11.5f), c + ": degrees of lean into a start");
                Assert.That(stop, Is.InRange(-11.5f, -3f), c + ": degrees of lean back on a stop");
                Assert.Less(run, 0.6f, c + ": running straight he stands on his own lean");
                Assert.Greater(past, 0.05f, c + ": after the stop he swings past and settles");
                Assert.Less(past, 3f, c + ": but he does not wobble");
                Assert.Less(end, 0.1f, c + ": then he stands");
            }
        }

        [Test]
        public void EveryFrameRateGivesTheSameLean()
        {
            float[] peak = new float[3];
            int k = 0;
            foreach (int fps in new[] { 30, 60, 144 })
            {
                float p = 0;
                Go(ClassId.Miner, StartStop, 2.5, fps, (t, b) => p = Mathf.Max(p, b.LeanDeg.y));
                peak[k++] = p;
            }
            Assert.AreEqual(peak[2], peak[1], 1f);
            Assert.AreEqual(peak[2], peak[0], 1.5f);
        }

        [Test]
        public void TheLeanPointsAlongTheChangeAndTipsTheHeadThatWay()
        {
            var b = new BodyMotion();
            float x = 0;
            for (int n = 0; n < 12; n++) { x += n < 2 ? 0 : 4.6f / 60; b.Step(BodyFeel.Of(ClassId.Farmer), new Vector3(x, 0, 0), 0, true, 0, 1f / 60); }
            Vector3 head = b.LeanRotation() * Vector3.up;
            Assert.Greater(head.x, 0.03f, "going to +x the head goes to +x, whatever way he faces");
            Assert.AreEqual(0f, head.z, 0.005f);
            Assert.Greater(head.y, Mathf.Cos(12f * Mathf.Deg2Rad), "never near the 25 degrees a fighter may lean in all");
        }

        [Test]
        public void ABlowAndAThrowDoNotTipHimTwice()
        {
            float Peak(float hit)
            {
                var b = new BodyMotion();
                float z = 0, p = 0;
                for (int n = 0; n < 30; n++) { z += 6f / 60; b.Step(BodyFeel.Of(ClassId.Warrior), new Vector3(0, 0, z), 0, true, hit, 1f / 60); p = Mathf.Max(p, b.LeanDeg.magnitude); }
                return p;
            }
            Assert.Less(Peak(1f), Peak(0f) * 0.5f);
        }

        [Test]
        public void AStepInTheFloorIsTakenOverAFewFramesAndEndsOnTheFloor()
        {
            float rise = 0, drawn = 0, last = 0, worst = 0, h = 0;
            for (int n = 0; n < 60; n++)
            {
                float to = n < 10 ? 0f : 0.22f;
                rise = BodyMotion.StepRise(rise, to - h, true, 1f / 60);
                h = to;
                drawn = h + rise;
                worst = Mathf.Max(worst, Mathf.Abs(drawn - last));
                last = drawn;
            }
            Assert.Less(worst, 0.08f, "it used to be 0.22 u in one frame");
            Assert.AreEqual(0.22f, drawn, 0.002f);
            Assert.AreEqual(0f, BodyMotion.StepRise(0f, 1.5f, true, 1f / 60), 1e-6f, "a fall is no step");
            Assert.AreEqual(0f, BodyMotion.StepRise(0f, 0.2f, false, 1f / 60), 1e-6f, "in the air nothing is smoothed");
        }

        [Test]
        public void AStandingFootStaysUntilHeHasTurnedTooFarThenStepsHome()
        {
            var f = new BodyMotion.Foot { Has = true, At = new Vector2(0.2f, 0.1f) };
            for (int n = 0; n < 30; n++) BodyMotion.StepFoot(ref f, new Vector2(0.25f, 0.12f), 20f, false, false, BodyMotion.StepTurn, 0.13f, 1f / 60);
            Assert.AreEqual(0.2f, f.At.x, 1e-6f, "a small turn leaves the foot where it is");
            Assert.AreEqual(0f, f.Height, 1e-6f);
            Vector2 home = new Vector2(0.05f, 0.25f);
            BodyMotion.StepFoot(ref f, home, 60f, true, false, BodyMotion.StepTurn, 0.13f, 1f / 60);
            Assert.IsFalse(f.Stepping, "not while the other foot has only just left the ground");
            float top = 0;
            int frames = 0;
            do { BodyMotion.StepFoot(ref f, home, 60f, false, false, BodyMotion.StepTurn, 0.13f, 1f / 60); top = Mathf.Max(top, f.Height); frames++; } while (f.Stepping && frames < 60);
            Assert.LessOrEqual(frames, 9, "one step is quick");
            Assert.Greater(top, 0.05f, "and leaves the ground");
            Assert.AreEqual(home.x, f.At.x, 1e-4f);
            Assert.AreEqual(home.y, f.At.y, 1e-4f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(f.Yaw, 60f), 1e-3f);
        }

        [Test]
        public void InAFastTurnAFootNeverPointsFarFromHimAndKeepsItsPlace()
        {
            var f = new BodyMotion.Foot { Has = true, At = new Vector2(0.2f, 0.1f), Yaw = 10f, FromYaw = 10f };
            BodyMotion.Pivot(ref f, 20f);
            Assert.AreEqual(10f, f.Yaw, 1e-4f, "a small turn leaves it alone");
            BodyMotion.Pivot(ref f, 100f);
            Assert.AreEqual(BodyMotion.MostTwist, Mathf.Abs(Mathf.DeltaAngle(f.Yaw, 100f)), 1e-3f, "a quarter turn brings it round on its ball");
            Assert.AreEqual(0.2f, f.At.x, 1e-6f); Assert.AreEqual(0.1f, f.At.y, 1e-6f);
            BodyMotion.Pivot(ref f, -100f);
            Assert.AreEqual(BodyMotion.MostTwist, Mathf.Abs(Mathf.DeltaAngle(f.Yaw, -100f)), 1e-3f, "and the short way round the back");
        }

        [Test]
        public void TheHeadFollowsAnEnemyAheadAndNeverLooksAwayFromTheAim()
        {
            Assert.AreEqual(30f, BodyMotion.WatchTurn(30f), 1e-4f);
            Assert.AreEqual(-BodyMotion.WatchFull, BodyMotion.WatchTurn(-BodyMotion.WatchFull), 1e-4f);
            for (int a = -180; a <= 180; a += 5)
            {
                float turn = BodyMotion.WatchTurn(a);
                Assert.LessOrEqual(Mathf.Abs(turn), BodyMotion.WatchMost + 1e-4f);
                if (Mathf.Abs(a) >= BodyMotion.WatchNone) Assert.AreEqual(0f, turn, 1e-4f, a + " degrees: he faces elsewhere");
            }
        }

        [Test]
        public void ASideStepFadesSoonerWhileHeTurnsFastAndNeverInTwoFrames()
        {
            float slow = 1f, fast = 1f;
            for (int n = 0; n < 2; n++) { slow = BodyMotion.EaseMove(slow, 0f, 1.0 / 60); fast = BodyMotion.EaseMove(fast, 0f, 1.0 / 60, true); }
            Assert.Less(fast, slow);
            Assert.Greater(fast, 0.3f, "no jump of the legs");
            for (int n = 0; n < 3; n++) fast = BodyMotion.EaseMove(fast, 0f, 1.0 / 60, true);
            Assert.AreEqual(0f, fast, 1e-4f);
            Assert.AreEqual(BodyMotion.EaseMove(0.2f, 1f, 1.0 / 60), BodyMotion.EaseMove(0.2f, 1f, 1.0 / 60, true), 1e-6f, "setting off is as it was");
        }

        [Test]
        public void AFootInTheAirIsNoFloor()
        {
            bool down = false, has = false;
            float floor = 0, lift = 0;
            Vector2 at = Vector2.zero, off = Vector2.zero;
            FootPlant.Step(ref down, ref has, ref floor, ref at, ref off, ref lift, Vector2.zero, 0.5f, false, true, 1.0 / 60);
            Assert.LessOrEqual(floor, FootPlant.FirstFloor);
            Assert.AreEqual(0f, lift, 1e-6f, "a foot that is high already is not lifted");
        }

        [Test]
        public void TheSwingingKneeComesDownToTheHipAndPointsAhead()
        {
            // Mid-swing of a run as the clips have it: the heel at the hip, the knee above it.
            Vector3 hip = new Vector3(0, 0.6f, 0), knee = new Vector3(0.09f, 0.82f, 0.09f), ankle = new Vector3(0.01f, 0.54f, 0.10f);
            Assert.IsTrue(FootPlant.Fold(hip, knee, ankle, Vector3.forward, 0f, 1f, out Vector3 k, out Vector3 a));
            Assert.Less(k.y, hip.y + 0.08f, "the clip has it 0.22 over the hip");
            Assert.Greater(k.z, 0.1f, "the knee leads");
            Assert.Less(a.y, ankle.y - 0.05f);
            Assert.AreEqual((knee - hip).magnitude, (k - hip).magnitude, 1e-3f, "no bone changes its length");
            Assert.AreEqual((ankle - knee).magnitude, (a - k).magnitude, 1e-3f);
            // The toes hang under the ankle: it comes down only as far as they have room, and the knee still leads.
            Assert.IsTrue(FootPlant.Fold(hip, knee, ankle, Vector3.forward, 0f, 1f, out k, out a, 0.02f));
            Assert.AreEqual(ankle.y - 0.02f, a.y, 1e-4f);
            Assert.Greater(k.z, 0.1f);
            Assert.AreEqual((knee - hip).magnitude, (k - hip).magnitude, 1e-3f);
            Assert.IsTrue(FootPlant.Fold(hip, knee, ankle, Vector3.forward, 0f, 1f, out k, out a, -0.05f));
            Assert.AreEqual(ankle.y, a.y, 1e-4f, "toes that are low already: the ankle is not let down, and not lifted here either");
            Vector3 down = new Vector3(0, 0.2f, 0.1f), bent = new Vector3(0, 0.4f, 0.12f);
            Assert.IsFalse(FootPlant.Fold(hip, bent, down, Vector3.forward, 0f, 1f, out k, out a), "a leg on the ground is the clip's own");
            Assert.AreEqual(bent, k);
        }

        [Test]
        public void ANearlyStraightKneeKeepsItsSide()
        {
            Vector3 was = new Vector3(0, -0.5f, 0.05f), knee = was * 0.5f + new Vector3(0, 0, 0.004f), foot = new Vector3(0, -0.06f, 0.18f);
            for (int n = -6; n <= 6; n++)
            {
                Vector3 now = new Vector3(0.01f * n, -0.48f, 0.05f * n);
                Vector3 bend = FootPlant.Bend(knee, was, foot, now);
                Assert.Greater(bend.z * 0.48f + bend.y * now.z, 0f, "the knee gives forward, foot at " + now.z);
            }
        }

        [Test]
        public void HeSetsOffWithTheFootBehindAndTheStrideWhereItFits()
        {
            Assert.AreEqual(0.2, BodyMotion.StartPhase(new Vector2(0, 1), 0), 1e-9);
            Assert.AreEqual(0.2, BodyMotion.StartPhase(new Vector2(0, -1), 0), 1e-9);
            Assert.AreEqual(-0.2, BodyMotion.StartPhase(new Vector2(1, 0), 0), 1e-9);
            Assert.AreEqual(0.2, BodyMotion.StartPhase(new Vector2(1, 0), 90), 1e-9);
            Assert.AreEqual(-1, new BodyMotion().FirstFoot(new Vector2(0, 1)), "nothing known yet: the stride goes on as it was");
        }

        [Test]
        public void ThePoseEasesInAndOutButIsWholeWithinTwoTenths()
        {
            float w = 0;
            for (int n = 0; n < 7; n++) w = BodyMotion.EaseMove(w, 1f, 1.0 / 60);
            Assert.AreEqual(1f, w, 1e-4f);
            for (int n = 0; n < 9; n++) w = BodyMotion.EaseMove(w, 0f, 1.0 / 60);
            Assert.AreEqual(0f, w, 1e-4f);
        }

        [Test]
        public void RoundACornerTheLegsRunWithTheBodyButAStrafeStaysAStrafe()
        {
            var legs = new LegHeading();
            double plant = 0.2;
            for (int n = 0; n < 30; n++) legs.Step(0, 4.6, 0, 4.6, 0, 0.3, plant, 1.0 / 60);
            // The corner: he faces +x at once, his own speed comes round in 0.12 s.
            float side = 0;
            for (int n = 0; n < 12; n++)
            {
                double k = Math.Min(1, (n / 2 + 1) * 2 / 60.0 / 0.12), vx = 4.6 * k, vz = 4.6 * (1 - k);
                legs.Step(vx, vz, vx, vz, 90, 0.3, plant, 1.0 / 60);
                side = Mathf.Max(side, 1f - legs.Weights[0]);
            }
            Assert.Less(side, 0.5f, "the strafes hardly show in a running turn");
            // Aiming sideways while the way stays: that is a strafe.
            for (int n = 0; n < 30; n++) legs.Step(4.6, 0, 4.6, 0, 0, 0.3, plant, 1.0 / 60);
            Assert.Less(legs.Weights[0], 0.2f);
        }

        [Test]
        public void EachClassCarriesItselfDifferently()
        {
            for (int a = 0; a < Classes.Length; a++)
                for (int b = a + 1; b < Classes.Length; b++)
                {
                    BodyFeel f = BodyFeel.Of(Classes[a]), g = BodyFeel.Of(Classes[b]);
                    int same = (f.Lean == g.Lean ? 1 : 0) + (f.Quick == g.Quick ? 1 : 0) + (f.SwayEvery == g.SwayEvery ? 1 : 0) + (f.Glance == g.Glance ? 1 : 0);
                    Assert.Less(same, 3, Classes[a] + " and " + Classes[b]);
                }
            foreach (ClassId c in Classes) Assert.LessOrEqual(BodyFeel.Of(c).MaxLean * 1.15f, 11.5f + 1e-3f, c.ToString());
        }
    }
}
