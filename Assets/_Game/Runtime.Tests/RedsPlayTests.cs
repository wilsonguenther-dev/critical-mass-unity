using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Sim.Config;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests
{
    public sealed class RedsPlayTests
    {
        [TestCase("game", ExpectedResult = BotMix.Balanced)]
        [TestCase("game -reds off", ExpectedResult = BotMix.Off)]
        [TestCase("game -reds balanced", ExpectedResult = BotMix.Balanced)]
        [TestCase("game -reds Gentle -firstMinutes", ExpectedResult = BotMix.Gentle)]
        [TestCase("game -reds hard", ExpectedResult = BotMix.Hard)]
        [TestCase("game -reds balancedBefore", ExpectedResult = BotMix.BalancedBefore)]
        [TestCase("game -reds balancedSecond", ExpectedResult = BotMix.BalancedSecond)]
        [TestCase("game -reds balancedThird", ExpectedResult = BotMix.BalancedThird)]
        [TestCase("game -reds balancedFourth", ExpectedResult = BotMix.BalancedFourth)]
        public BotMix TheStartLineChooses(string line) => RedsPlay.Read(line.Split(' '));

        [Test]
        public void OffLeavesTheMatchAsItIsAndBalancedReachesASandboxMatch()
        {
            try
            {
                foreach (BotMix m in new[] { BotMix.Off, BotMix.Balanced })
                {
                    RedsPlay.Set(m);
                    GameConfig cfg = GameConfig.CreateDefault(), want = GameConfig.CreateDefault();
                    RedsPlay.ApplyTo(cfg);
                    want.Depth.Demo.Bots.Play(m);
                    Assert.AreEqual(want.Depth.Demo.Bots.FollowMost, cfg.Depth.Demo.Bots.FollowMost);
                    Assert.AreEqual(m != BotMix.Off, cfg.Depth.Demo.Bots.EggFights);
                }
            }
            finally { RedsPlay.Set(null); }
        }
    }
}
