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

        static World Hatched(bool on, KaijuState whose)
        {
            World w = Match(c => c.On = on);
            DemoKit.Run(w, 241 * 30);
            w.Kaiju.State = whose;
            return w;
        }

        static int OneOf(World w, TeamId t)
        {
            for (int i = 0; i < w.ActorCount; i++) if (w.Actors[i].Team == t && w.Actors[i].Alive) return i;
            Assert.Fail("nobody alive");
            return -1;
        }

        /// <summary>It is down for the rule's time and gets up as it was, for both sides the same.</summary>
        [TestCase(KaijuState.Azure, TeamId.Crimson)]
        [TestCase(KaijuState.Crimson, TeamId.Azure)]
        public void ASidesKaijuStaysDownForLonger(KaijuState whose, TeamId other)
        {
            foreach (bool on in new[] { false, true })
            {
                World w = Hatched(on, whose);
                w.Kaiju.Hp = 1;
                Kaiju.DamageKaiju(w, OneOf(w, other), 100);
                Assert.AreEqual(on ? w.Config.Depth.Demo.SecondHalf.DownSeconds : w.Config.Kaiju.KoSeconds, w.Kaiju.KoIn, 1e-3);
                DemoKit.Run(w, (int)(w.Kaiju.KoIn * 30) + 15);
                Assert.LessOrEqual(w.Kaiju.KoIn, 0, "it is back");
                Assert.AreEqual(whose, w.Kaiju.State, "and still theirs");
            }
            Assert.AreNotEqual(ConfigHash.Of(Match(c => { }).Config), ConfigHash.Of(Match(c => c.On = true).Config));
        }

        /// <summary>A wild one was nobody's already.</summary>
        [Test]
        public void AWildOneIsAsBefore()
        {
            World w = Hatched(true, KaijuState.Berserk);
            w.Kaiju.Hp = 1;
            Kaiju.DamageKaiju(w, OneOf(w, TeamId.Azure), 100);
            Assert.AreEqual(w.Config.Kaiju.KoSeconds, w.Kaiju.KoIn, 1e-3);
        }
    }
}
