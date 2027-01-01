using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The rule behind -secondHalf (DemoConfig.SecondHalf). Off in every match until the owners and their client say yes.</summary>
    public sealed class SecondHalfTests
    {
        static World Match(System.Action<SecondHalfDemoConfig> set) => DemoKit.Sandbox(77, ClassId.Warrior, c =>
        {
            c.Depth.Demo.Bots.Play(BotMix.Balanced);
            set(c.Depth.Demo.SecondHalf);
        });

        static void Numbers(SecondHalfDemoConfig c)
        {
            c.GetsUp = KaijuGetsUp.OtherSide;
            c.Grudge = true;
            c.TogetherCount = 1;
            c.Together = 9;
            c.DownSeconds = 5;
        }

        /// <summary>A whole match, tick by tick, with a knock-out of the kaiju in it: with the switch off the rule's numbers change nothing.</summary>
        [Test]
        public void OffIsTheOldMatchBitForBit()
        {
            Assert.IsFalse(new DemoConfig().SecondHalf.On);
            Assert.IsFalse(DemoKit.Sandbox().Config.Depth.Demo.SecondHalf.On);
            World a = Match(c => { }), b = Match(Numbers);
            Assert.AreEqual(ConfigHash.Of(a.Config), ConfigHash.Of(b.Config), "off: its numbers are in no fingerprint");
            bool fell = false;
            for (int t = 0; t < 400 * 30; t += 30)
            {
                if (t == 250 * 30) a.Kaiju.Hp = b.Kaiju.Hp = 1;
                DemoKit.Run(a, 30);
                DemoKit.Run(b, 30);
                fell |= a.Kaiju.KoIn > 0;
                Assert.AreEqual(StateHash.Of(a), StateHash.Of(b), "second " + t / 30);
            }
            Assert.IsTrue(a.Match.Hatched && fell, "the kaiju hatched and was knocked out on the way");
        }
    }
}
