using CriticalMass.Net;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The setting that has the kaiju on its feet for the last minute (DemoConfig.LastAct, off).</summary>
    public sealed class LastActTests
    {
        static LastActDemoConfig Rule(bool on = true, bool inside = true) => new LastActDemoConfig { On = on, Inside = inside };

        [Test]
        public void ItIsOffMovesNoFingerprintAndNoNormalMatchHasIt()
        {
            Assert.IsFalse(new DemoConfig().LastAct.On);
            World w = DemoKit.Sandbox();
            Assert.IsFalse(w.Config.Depth.Demo.LastAct.On, "a sandbox match either");
            GameConfig a = GameConfig.CreateDefault(), b = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(a);
            DemoRules.ApplySandbox(b);
            b.Depth.Demo.LastAct.LeastDown = 1;
            Assert.AreEqual(ConfigHash.Of(a), ConfigHash.Of(b), "off: its numbers are in no fingerprint");
            b.Depth.Demo.LastAct.On = true;
            Assert.AreNotEqual(ConfigHash.Of(a), ConfigHash.Of(b), "on: they are");
            Assert.AreEqual(60, DemoHooks.KoFor(DemoKit.Normal(4242, c => c.Depth.Demo.LastAct.On = true), 60));
        }

        /// <summary>Free play has no whistle, so it has no last minute.</summary>
        [Test]
        public void FreePlayHasNoLastAct()
        {
            World w = DemoKit.Sandbox(4242, ClassId.Warrior, c => c.Depth.Demo.LastAct.On = true);
            w.Match.Time = w.Config.MatchSeconds - 37;
            Assert.AreEqual(15, DemoHooks.KoFor(w, 60));
            w.Demo.BoardOpened = true;
            Assert.AreEqual(60, DemoHooks.KoFor(w, 60));
        }

        [TestCase(200, 60)]    // up by itself with 140 to go
        [TestCase(120, 60)]    // up by itself with exactly a minute to go
        [TestCase(100, 40)]    // up with a minute to go
        [TestCase(76, 16)]
        [TestCase(70, 15)]     // never less than LeastDown
        [TestCase(37, 15)]     // the match that was played: it lay there past the whistle
        [TestCase(5, 15)]
        public void HowLongItIsDown(double left, double down)
        {
            Assert.AreEqual(down, DemoHooks.LastActDown(Rule(), 60, left), 1e-9);
            Assert.AreEqual(60, DemoHooks.LastActDown(Rule(on: false), 60, left), "off");
        }

        [Test]
        public void InsideTheLastActOnlyWhenAsked() => Assert.AreEqual(60, DemoHooks.LastActDown(Rule(inside: false), 60, 37));

        /// <summary>A real blow with 100 seconds to go: down at once, up with a minute to go with all its health, and the event says so.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void ARealKnockOutEndsInTime(bool on)
        {
            World w = DemoKit.Sandbox(4242, ClassId.Warrior, c => c.Depth.Demo.LastAct.On = on);
            DemoKit.Run(w, 241 * 30);
            Assert.IsTrue(w.Match.Hatched);
            w.Match.Time = w.Config.MatchSeconds - 100;
            w.Kaiju.KoIn = 0;
            w.Kaiju.State = KaijuState.Crimson;
            int by = -1;
            for (int i = 0; i < w.ActorCount; i++) if (w.Actors[i].Team == TeamId.Azure && w.Actors[i].Alive && !DemoHooks.Benched(w, i)) by = i;
            Assert.GreaterOrEqual(by, 0);
            Kaiju.DamageKaiju(w, by, 1e6);
            Assert.AreEqual(on ? 40 : 60, w.Kaiju.KoIn, 1e-6);
            Assert.IsFalse(DemoHooks.DownToTheEnd(w));
            double up = -1;
            DemoKit.Run(w, 70 * 30, null, x => { if (up < 0 && x.Kaiju.KoIn <= 0) { up = x.Config.MatchSeconds - x.Match.Time; Assert.AreEqual(x.Kaiju.MaxHp, x.Kaiju.Hp); } });
            Assert.AreEqual(on ? 60 : 40, up, 0.1);
        }
    }
}
