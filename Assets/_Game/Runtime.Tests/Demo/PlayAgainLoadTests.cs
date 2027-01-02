using CriticalMass.Runtime.Flow;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>a1-faster-start PA: a fade from clear to clear under the loading screen no longer waits, a real curtain still
    /// fades, and the load's step line names every step before the bar can move, in order.</summary>
    public sealed class PlayAgainLoadTests
    {
        [Test]
        public void NothingToFadeOnlyWhenBothEndsAreClear()
        {
            Assert.IsTrue(FlowDirector.NothingToFade(0f, FlowDirector.CurtainAlpha(true)), "the loading screen covers: no wait");
            Assert.IsFalse(FlowDirector.NothingToFade(0f, FlowDirector.CurtainAlpha(false)), "a dark curtain still takes its time");
            Assert.IsFalse(FlowDirector.NothingToFade(1f, 0f), "a curtain lifting still takes its time");
        }

        [Test]
        public void TheStepLineNamesEveryStepInOrder()
        {
            string[] names = LoadSteps.StepNames;
            Assert.AreEqual(new[] { LoadSteps.Hide, LoadSteps.Fade, LoadSteps.Release, LoadSteps.Destroys, LoadSteps.LoadCall, LoadSteps.Teardown, LoadSteps.NewScene }, names);
            string line = LoadSteps.Line("Results", names, new double[] { 1, 0, 30, 800, 2, 2100, 150 }, 3083);
            StringAssert.StartsWith("[CM.Load] before the bar can move (from Results): screens hidden 1 ms, fade 0 ms", line);
            StringAssert.Contains("old scene torn down 2100 ms", line);
            StringAssert.EndsWith("; total 3083 ms", line);
        }
    }
}
