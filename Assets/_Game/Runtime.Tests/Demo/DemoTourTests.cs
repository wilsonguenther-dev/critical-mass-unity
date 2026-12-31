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
            Assert.IsFalse(AutoplayArgs.HasAutomationFlag(new[] { "Game", "-demoTour" }, DemoTour.DoctorFlag), "the tour alone is not the doctor's run");
        }

        /// <summary>The built game's frozen Miner: the swing wrote bones (the jump into its last moment, and the measuring), and the
        /// clip's time stood still up to the hit. The doctor called that "moves" once.</summary>
        [Test]
        public void ThePoseDoctorCallsASwingWhoseClipStandsStillFrozen()
        {
            string Judge(double ran, double toHit, bool hit = true) =>
                CriticalMass.Runtime.View.Art.PoseDoctor.Judge(97, 60, 40f, true, hit, ran, toHit);
            StringAssert.StartsWith("FROZEN", Judge(0, 0));
            StringAssert.StartsWith("FROZEN", Judge(0.58, 0), "the Builder's: held to the hit, let go after it");
            Assert.AreEqual("moves", Judge(0.6, 0.35));
            Assert.AreEqual("NO HIT SEEN", Judge(0.6, 0, false));
            StringAssert.StartsWith("FROZEN", CriticalMass.Runtime.View.Art.PoseDoctor.Judge(30, 30, 9f, false, false, 0, 0), "a standing body whose clip stands still");
            Assert.AreEqual("moves", CriticalMass.Runtime.View.Art.PoseDoctor.Judge(30, 30, 9f, false, false, 1, 0));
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
