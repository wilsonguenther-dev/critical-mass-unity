using System;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The painted egg: its switch, what it does before, at and after the hatch, and how its burst meets the baby's climb.</summary>
    public sealed class PaintedEggTests
    {
        const double None = double.NaN, Far = 100, Never = double.PositiveInfinity;

        [Test]
        public void ItIsForSandboxMatchesAndFollowsItsSwitch()
        {
            Assert.IsTrue(NewKaijuEgg.On, "the owners said yes");
            Assert.IsNull(ArtMapping.PaintedEggFor(null));
            Assert.IsFalse(ArtMapping.PaintedEggIn(false, true), "off: the old egg");
            Assert.IsFalse(ArtMapping.PaintedEggIn(true, false), "a full match keeps the old egg");
            Assert.IsTrue(ArtMapping.PaintedEggIn(true, true));
            Assert.AreEqual(ArtMapping.KaijuEgg, ArtMapping.KaijuModel(KaijuState.Egg, 0), "the rules' egg keeps its key");
        }

        [Test]
        public void ItRestsShiversWhenFedShakesCracksAndBursts()
        {
            Assert.AreEqual(0f, EggStory.Before(Far, 0f, None, false).Share, "at rest");
            EggStory.Moment fed = EggStory.Before(Far, 0f, EggStory.FedSeconds / 2, false);
            Assert.AreEqual(ArtMapping.Shake, fed.Clip);
            Assert.AreEqual(1f, fed.Share);
            Assert.AreEqual(0f, EggStory.Before(Far, 0f, EggStory.FedSeconds, false).Share, "a short shiver");
            Assert.AreEqual(ArtMapping.Shake, EggStory.Before(5.5, 0f, None, false).Clip, "it shakes when the old one began to");
            Assert.AreEqual(0f, EggStory.Before(5.5, 0f, None, true).Share, "reduced motion: no shaking");
            Assert.AreEqual(EggStory.Crack1, EggStory.Before(4, 0f, None, false).Clip);
            Assert.AreEqual(EggStory.Crack2, EggStory.Before(2.5, 0f, None, false).Clip);
            Assert.AreEqual(EggStory.Crack3, EggStory.Before(1, 0f, None, false).Clip);
            Assert.AreEqual(EggStory.Burst, EggStory.Before(0.1, 0f, None, false).Clip);
            Assert.AreEqual(ArtMapping.Idle, EggStory.Before(-5, 0f, None, false).Clip, "a hatch that is held back does not burst it");
        }

        [Test]
        public void TheClipsFollowOneAnotherWithoutAJump()
        {
            double was = 0;
            for (double left = EggStory.CracksSeconds + EggStory.BurstEarly; left > 0; left -= 1 / 60.0)
            {
                double told = Told(EggStory.Before(left, 0f, None, false));
                Assert.That(told - was, Is.InRange(-1e-9, 0.04), "at " + left + " s before the hatch");
                was = told;
            }
            Assert.AreEqual(Told(EggStory.Before(0, 0f, None, false)), Told(EggStory.After(0)), 1e-9, "over the hatch too");
        }

        [Test]
        public void HatchNowTellsTheWholeStoryInItsShortTime()
        {
            double was = 0;
            string seen = "";
            for (double gone = 0; gone < HatchShot.LeadSeconds; gone += 1 / 60.0)
            {
                EggStory.Moment m = EggStory.Before(Far, (float)(0.35 + 0.65 * gone / HatchShot.LeadSeconds), None, false);
                if (!seen.EndsWith(m.Clip)) seen += " " + m.Clip;
                Assert.GreaterOrEqual(Told(m) + 1e-4, was);
                was = Told(m);
            }
            Assert.AreEqual(" Crack1 Crack2 Crack3 Burst", seen);
            Assert.AreEqual(Told(EggStory.After(0)), was, 0.05, "and the burst is where the hatch takes it on");
        }

        [Test]
        public void TheShellIsOpenBeforeTheBabyIsUp()
        {
            // Measured on both models together: a fifth of a second, or whole plates go through its face.
            Assert.AreEqual(0.2, EggStory.BurstEarly, 1e-9);
            Assert.AreEqual(EggStory.BurstEarly, EggStory.After(0).Seconds, 1e-9);
            Assert.Less(EggStory.HeartSize(EggStory.After(HatchWalk.OutSeconds)), 0.05f, "the light is gone when it stands there");
            Assert.AreEqual(1f, EggStory.FallenSize(HatchWalk.ArrivesAt), 1e-6f, "the pieces lie there while it leaves");
            Assert.AreEqual(0f, EggStory.FallenSize(EggStory.BurstSeconds + EggStory.PiecesLie + EggStory.PiecesGo), 1e-6f);
            Assert.IsTrue(EggStory.Over(EggStory.BurstSeconds + EggStory.PiecesLie + EggStory.PiecesGo));
            Assert.IsFalse(EggStory.Over(1));
        }

        [Test]
        public void TheSecondsLeftRunSmoothlyBetweenTicks()
        {
            const double tick = 1 / 30.0;
            Assert.AreEqual(5.0, EggStory.Smooth(double.NaN, 5.0, 0.01, tick));
            Assert.AreEqual(4.99, EggStory.Smooth(5.0, 5.0, 0.01, tick), 1e-9);
            Assert.AreEqual(5.0 - tick, EggStory.Smooth(5.0 - tick, 5.0, 0.01, tick), 1e-9, "never more than a tick ahead of the clock");
            Assert.AreEqual(3.0, EggStory.Smooth(5.0, 3.0, 0.01, tick), 1e-9, "a clock that jumped is followed");
        }

        /// <summary>Seconds of the whole story told so far.</summary>
        static double Told(EggStory.Moment m) =>
            m.Clip == EggStory.Crack1 ? m.Seconds : m.Clip == EggStory.Crack2 ? EggStory.CrackSeconds + m.Seconds : m.Clip == EggStory.Crack3 ? 2 * EggStory.CrackSeconds + m.Seconds :
            m.Clip == EggStory.Burst ? EggStory.CracksSeconds + m.Seconds : 0;
    }
}
