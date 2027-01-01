using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The setting that opens the hill some seconds after the start (DemoConfig.HillOpensAfter, off).</summary>
    public sealed class HillOpensTests
    {
        const int Hz = 30;

        static World Match(int seed, double opens) => DemoKit.Sandbox(seed, ClassId.Warrior, c => c.Depth.Demo.HillOpensAfter = opens);

        [Test]
        public void ItIsOffAndNoNormalMatchHasIt()
        {
            Assert.AreEqual(0, new DemoConfig().HillOpensAfter);
            World w = DemoKit.Sandbox();
            Assert.AreEqual(0, w.Config.Depth.Demo.HillOpensAfter, "a sandbox match either");
            Assert.IsFalse(DemoHooks.HillClosed(w));
            Assert.IsFalse(DemoHooks.HillClosed(DemoKit.Normal()));
        }

        [TestCase(4242)]
        [TestCase(7)]
        [TestCase(99)]
        public void NobodyScoresBeforeItOpensAndThenWhoStandsThereDoes(int seed)
        {
            World w = Match(seed, DemoRules.HillOpensAfter);
            bool stood = false;
            double first = -1;
            DemoKit.Run(w, 40 * Hz, null, x =>
            {
                double sum = x.Match.HillSeconds.Azure + x.Match.HillSeconds.Crimson;
                stood |= sum <= 0 && x.Match.HillCount.Azure + x.Match.HillCount.Crimson > 0;
                if (sum > 0 && first < 0) first = x.Match.Time;
                if (x.Match.Time < DemoRules.HillOpensAfter - 0.1) Assert.AreEqual(HillState.Neutral, x.Match.HillState);
            });
            Assert.IsTrue(stood, "they stand there and wait");
            Assert.GreaterOrEqual(first, DemoRules.HillOpensAfter - 1e-6);
            Assert.Less(first, DemoRules.HillOpensAfter + 6);
        }

        /// <summary>The guide's first line promises a ramp: from where everybody starts the pillar of his base falls that way.</summary>
        [Test]
        public void FromTheStartThePillarFallsIntoARamp()
        {
            World w = DemoKit.Sandbox();
            Assert.Greater(w.Map.Decorations.Length, 0);
            foreach (DecorationDef d in w.Map.Decorations)
                for (int i = 0; i < w.ActorCount; i++)
                    if (Math.Abs(d.Cx - w.X[i]) < 20 && !DemoHooks.Benched(w, i)) Assert.AreEqual(Topple.Ramp, Topple.ModeFor(d, w.X[i], w.Z[i]), "fighter " + i);
        }
    }
}
