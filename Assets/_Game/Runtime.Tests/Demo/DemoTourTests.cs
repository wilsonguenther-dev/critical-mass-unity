using CriticalMass.Runtime.Game;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>-demoTour hides its window like every capture flag, and nothing else turns it on.</summary>
    public sealed class DemoTourTests
    {
        [Test]
        public void TheTourFlagIsAnAutomationFlagInAnyCase()
        {
            CollectionAssert.Contains(AutomationWindow.AutomationFlags, DemoTour.Flag);
            Assert.AreEqual(DemoTour.Flag, DemoTour.Flag.ToLowerInvariant(), "flags are matched lower case");
            foreach (string typed in new[] { "-demoTour", "-demotour", "-DEMOTOUR" })
            {
                Assert.IsTrue(AutoplayArgs.HasAutomationFlag(new[] { "Game", typed }, DemoTour.Flag), typed);
                Assert.IsTrue(AutomationWindow.ShouldHide(new[] { "Game", typed }), typed + " stays hidden and muted");
            }
        }

        [Test]
        public void ThePoseDoctorFlagHidesItsWindowToo()
        {
            CollectionAssert.Contains(AutomationWindow.AutomationFlags, DemoTour.DoctorFlag);
            Assert.IsTrue(AutoplayArgs.HasAutomationFlag(new[] { "Game", "-poseDoctor" }, DemoTour.DoctorFlag));
            Assert.IsFalse(AutoplayArgs.HasAutomationFlag(new[] { "Game", "-demoTour" }, DemoTour.DoctorFlag), "the tour alone tries no remedies");
        }

        [Test]
        public void NothingElseStartsTheTour()
        {
            Assert.IsFalse(AutoplayArgs.HasAutomationFlag(new[] { "Game" }, DemoTour.Flag));
            Assert.IsFalse(AutoplayArgs.HasAutomationFlag(new[] { "Game", "-sandbox", "-shots" }, DemoTour.Flag));
            AutoplayArgs.Options o = AutoplayArgs.Parse(new[] { "-demoTour" });
            Assert.IsFalse(o.Sandbox || o.Autoplay, "the tour presses PLAY itself");
        }
    }
}
