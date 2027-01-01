using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>Whose kaiju it is and how long it lies there (KaijuSide), and the last act's switch: both wait for a yes.</summary>
    public sealed class KaijuSideTests
    {
        [TearDown] public void Back() { KaijuSide.ResetForTests(); LastAct.Override = null; }

        static World Match(bool lastAct)
        {
            GameConfig c = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(c);
            c.Depth.Demo.LastAct.On = lastAct;
            return World.CreateWorld(new WorldOptions { Seed = 7, TeamSize = DemoRules.TeamSize(c), HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = c });
        }

        [Test]
        public void BothWaitForTheYes()
        {
            Assert.IsFalse(KaijuSide.Default);
            Assert.IsFalse(LastAct.Default);
            Assert.IsTrue(FilmLooks.Asked(new[] { "Game", "-demoTour", "-kaijuSide" }, FilmLooks.Side));
        }

        /// <summary>The demo match reads the rule's switch once, when it is made.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void TheMatchTakesTheRuleFromTheSwitch(bool on)
        {
            LastAct.Override = on;
            GameConfig c = GameConfig.CreateDefault();
            new MatchRules { Sandbox = true }.ApplyTo(c);
            Assert.AreEqual(on, c.Depth.Demo.LastAct.On);
        }

        [Test]
        public void TheTwoSidesDifferInShapeAndNobodysHasNoRing()
        {
            Assert.AreNotEqual(FxScene.Toothed(KaijuState.Azure), FxScene.Toothed(KaijuState.Crimson));
            Assert.IsTrue(FxScene.Sided(KaijuState.Azure) && FxScene.Sided(KaijuState.Crimson));
            Assert.IsFalse(FxScene.Sided(KaijuState.Neutral) || FxScene.Sided(KaijuState.Berserk) || FxScene.Sided(KaijuState.Egg));
        }

        /// <summary>The clock on the ground fills over the knock-out it really has, and the word never promises what the whistle takes away.</summary>
        [Test]
        public void TheClockRunsOverTheRealLength()
        {
            World w = Match(true);
            w.Match.Hatched = true;
            w.Kaiju.State = KaijuState.Crimson;
            w.Match.Time = w.Config.MatchSeconds - 37;
            w.Kaiju.KoIn = 15;
            Assert.AreEqual(15, KaijuSide.KoLength(w));
            Assert.AreEqual(0f, KaijuSide.Gone(15, 15));
            w.Kaiju.KoIn = 5;
            Assert.AreEqual(15, KaijuSide.KoLength(w), "still the same one");
            Assert.AreEqual(2f / 3f, KaijuSide.Gone(w.Kaiju.KoIn, KaijuSide.KoLength(w)), 1e-5f);
            Assert.AreEqual(DemoHudWords.BackIn + "5", KaijuSide.Word(w));
            w.Kaiju.KoIn = 0;
            KaijuSide.KoLength(w);
            w.Kaiju.KoIn = 40;
            Assert.AreEqual(40, KaijuSide.KoLength(w), "the next one");
            Assert.AreEqual(DemoHudWords.DownToTheEnd, KaijuSide.Word(w), "37 seconds are left");
            World old = Match(false);
            old.Kaiju.KoIn = 12;
            Assert.AreEqual(old.Config.Kaiju.KoSeconds, KaijuSide.KoLength(old), "without the rule: as ever");
        }
    }
}
