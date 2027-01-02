using CriticalMass.Runtime.Game;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>a1-faster-start S5: the sounds and the letters are warmed on a menu at rest, one step at a time, each once, never
    /// while a loading screen is up or in an automated run, and a press (the menu is no longer at rest) stops the rest.</summary>
    public sealed class MenuWarmTests
    {
        [Test]
        public void OnlyOnAMenuAtRestAndEachStepOnce()
        {
            Assert.AreEqual(2, FirstRunWarm.MenuSteps);
            Assert.IsTrue(FirstRunWarm.MenuMayWarm(true, false, false, 0), "the sounds first");
            Assert.IsTrue(FirstRunWarm.MenuMayWarm(true, false, false, 1), "then the letters");
            Assert.IsFalse(FirstRunWarm.MenuMayWarm(true, false, false, 2), "never twice");
            Assert.IsFalse(FirstRunWarm.MenuMayWarm(false, false, false, 0), "a press or a moving menu: skipped, the loading screen does it");
            Assert.IsFalse(FirstRunWarm.MenuMayWarm(true, true, false, 0), "never under a loading screen");
            Assert.IsFalse(FirstRunWarm.MenuMayWarm(true, false, true, 0), "automated runs warm per match, as before");
        }
    }
}
