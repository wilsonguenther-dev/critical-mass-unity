using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>How a whole sandbox match ends, to read and not to pass: hill seconds of the 13 soak seeds, with the player standing
    /// still and with a bot in the player's place, with the kaiju-on-the-hill rule off and on. Run with --all HillNumbers.</summary>
    [TestFixture, Category("Slow")]
    public sealed class HillNumbersTests
    {
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        [TestCase(10)]
        [TestCase(11)]
        [TestCase(12)]
        [TestCase(13)]
        public void HillSecondsOfWholeMatches(int seed)
        {
            foreach (bool rule in new[] { false, true })
                foreach (bool botPlays in new[] { false, true }) Match(seed, botPlays, rule);
        }

        static void Match(int seed, bool botPlays, bool rule)
        {
            World w = DemoKit.Sandbox(seed, ClassId.Warrior, c => c.Depth.Demo.KaijuStopsHillScore = rule);
            double azure = 0, crimson = 0;
            int stopped = 0;
            KaijuState chose = KaijuState.Egg;
            DemoKit.Run(w, (int)(w.Config.MatchSeconds * 30) + 30, botPlays ? null : DemoKit.Still(), x =>
            {
                if (chose == KaijuState.Egg && x.Match.Hatched)
                {
                    chose = x.Kaiju.State;
                    azure = x.Match.HillSeconds.Azure;
                    crimson = x.Match.HillSeconds.Crimson;
                }
                if (Comeback.KaijuBlocking(x) >= 0) stopped++;
            });
            Console.WriteLine($"[hill numbers] seed {seed} player {(botPlays ? "bot" : "still")} rule {(rule ? "on" : "off")} azure {w.Match.HillSeconds.Azure:F0} crimson {w.Match.HillSeconds.Crimson:F0} " +
                              $"at-hatch {azure:F0}/{crimson:F0} kaiju {chose}->{w.Kaiju.State} stopped {stopped / 30.0:F0} winner {w.Match.Winner}");
            Assert.AreEqual(MatchPhase.Ended, w.Match.Phase);
        }
    }
}
