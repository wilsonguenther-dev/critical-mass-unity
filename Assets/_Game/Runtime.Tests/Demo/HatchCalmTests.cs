using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The waking rule and the picture of the growing up keep one time.</summary>
    public sealed class HatchCalmTests
    {
        const double Frame = 1 / 60.0;

        [Test]
        public void TheRuleWaitsForTheYesAndHasThePicturesNumbers()
        {
            Assert.IsFalse(KaijuWakes.Default);
            var c = new WakingDemoConfig();
            Assert.AreEqual(ArtMapping.HatchlingSeconds - GrowingUp.Charge, c.GrowsAt, 1e-9);
            Assert.AreEqual(GrowingUp.Charge, c.ChangesAt, 1e-9);
            Assert.AreEqual(GrowingUp.Charge + GrowingUp.Over, c.GrowSeconds, 1e-9, "calm until the roar is over");
            Assert.AreEqual(KaijuGait.WakeSeconds, c.Unsure, 1e-9, "with the rule or without it, it takes as long to wake");
            Assert.AreEqual(HatchStory.Leaves, c.Stands, 1e-9, "the rules let it stand as long as it is seen standing");
            Assert.Less(HatchStory.Arrives, c.GrowsAt);
        }

        [TestCase(6.7)] [TestCase(8.4)] [TestCase(66.0)]
        public void ThePictureGrowsWhenTheRulesSaySo(double from)
        {
            var g = new GrowingUp();
            double grew = double.NaN;
            for (double t = 0; t < from + 6; t += Frame)
            {
                g.Step(100, 100 + t, t > 0 ? Frame : 0, Vector3.zero, false, false, false, t < from ? -1 : t - from);
                if (g.Now) grew = t;
            }
            Assert.AreEqual(from + GrowingUp.Charge, grew, 0.03);
        }

        [Test]
        public void WhoJoinsLateSeesItAsItIs()
        {
            var young = new GrowingUp();
            young.Step(100, 150, 0, Vector3.zero, false, false, true, -1);
            Assert.IsFalse(young.Grown, "down since before it grew");
            var grown = new GrowingUp();
            grown.Step(100, 150, 0, Vector3.zero, false, false, false, 20);
            Assert.IsTrue(grown.Grown);
        }
    }
}
