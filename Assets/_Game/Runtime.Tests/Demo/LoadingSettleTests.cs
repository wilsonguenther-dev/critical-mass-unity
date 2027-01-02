using CriticalMass.Runtime.Menus;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>a1-faster-start S2: the loading screen's settle bound drops from 1.5 s to 0.5 s, the calm frames stay the real
    /// exit, the shorter bound never lets the screen go on a hitch, and a window that never calms still goes at the old bound.</summary>
    public sealed class LoadingSettleTests
    {
        [Test]
        public void TheBoundIsHalfASecondAndTheCalmFramesStayTheExit()
        {
            Assert.AreEqual(0.5f, LoadingScreen.SettleWaitSeconds, 1e-6f);
            Assert.AreEqual(1.5f, LoadingScreen.SettleHardCapSeconds, 1e-6f, "the old bound stays for a window that never calms");
            Assert.IsTrue(LoadingScreen.Settled(LoadingScreen.SettleFrames, 0f, 1f / 60f), "calm frames: at once, as before");
            Assert.IsFalse(LoadingScreen.Settled(LoadingScreen.SettleFrames - 1, 0.3f, 1f / 60f), "before the bound: wait for calm");
        }

        [Test]
        public void TheShorterBoundNeverLetsTheScreenGoOnAHitch()
        {
            Assert.IsTrue(LoadingScreen.Settled(0, 0.5f, 0.06f), "a slow but steady frame after the bound");
            Assert.IsFalse(LoadingScreen.Settled(0, 0.5f, 0.25f), "a spike: not now");
            Assert.IsFalse(LoadingScreen.Settled(0, 1.2f, 0.25f), "still a spike");
            Assert.IsTrue(LoadingScreen.Settled(0, LoadingScreen.SettleHardCapSeconds, 0.25f), "the hard cap: the screen never hangs");
        }
    }
}
