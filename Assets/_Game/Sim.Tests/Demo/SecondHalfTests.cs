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
            c.Takes = 9;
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

        /// <summary>Half of every blow counts, and the one that was knocked out gets up as nobody's, for both sides the same.</summary>
        [TestCase(KaijuState.Azure, TeamId.Crimson)]
        [TestCase(KaijuState.Crimson, TeamId.Azure)]
        public void ASidesKaijuIsHarderToKnockDownAndGetsUpWild(KaijuState whose, TeamId other)
        {
            World off = Hatched(false, whose), on = Hatched(true, whose);
            foreach (World w in new[] { off, on })
            {
                double before = w.Kaiju.Hp;
                Kaiju.DamageKaiju(w, OneOf(w, other), 100);
                Assert.AreEqual(w == on ? 50 : 100, before - w.Kaiju.Hp, 1e-3);
                w.Kaiju.Hp = 1;
                Kaiju.DamageKaiju(w, OneOf(w, other), 100);
                Assert.Greater(w.Kaiju.KoIn, 0);
                Assert.AreEqual(whose, w.Kaiju.State, "while it lies there it is still theirs");
                DemoKit.Run(w, 61 * 30);
                Assert.LessOrEqual(w.Kaiju.KoIn, 0);
                Assert.AreEqual(w == on ? KaijuState.Berserk : whose, w.Kaiju.State);
            }
            Assert.AreNotEqual(ConfigHash.Of(off.Config), ConfigHash.Of(on.Config));
        }

        /// <summary>A wild one is nobody's already: full blows, and it stays wild.</summary>
        [Test]
        public void AWildOneIsAsBefore()
        {
            World w = Hatched(true, KaijuState.Berserk);
            double before = w.Kaiju.Hp;
            Kaiju.DamageKaiju(w, OneOf(w, TeamId.Azure), 100);
            Assert.AreEqual(100, before - w.Kaiju.Hp, 1e-3);
            w.Kaiju.Hp = 1;
            Kaiju.DamageKaiju(w, OneOf(w, TeamId.Azure), 100);
            DemoKit.Run(w, 61 * 30);
            Assert.AreEqual(KaijuState.Berserk, w.Kaiju.State);
        }
    }
}
