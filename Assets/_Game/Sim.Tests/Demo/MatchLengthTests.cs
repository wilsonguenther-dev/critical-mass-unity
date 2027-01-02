using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The sandbox match's clock and end, and the rule that a kaiju on the hill stops its own team's score.</summary>
    public sealed class MatchLengthTests
    {
        const int Hz = 30;

        /// <summary>Jumps to a moment of the match without playing up to it.</summary>
        static World At(double seconds)
        {
            World w = DemoKit.Sandbox();
            w.Match.Time = seconds;
            w.Match.Hatched = seconds > w.Config.HatchSeconds;
            if (w.Match.Hatched) w.Kaiju.State = KaijuState.Neutral;
            return w;
        }

        [Test]
        public void EightMinutesWithTheHatchHalfWay()
        {
            World w = DemoKit.Sandbox();
            Assert.AreEqual(480, w.Config.MatchSeconds);
            Assert.AreEqual(240, w.Config.HatchSeconds);
            GameConfig normal = GameConfig.CreateDefault();
            Assert.AreEqual(normal.MatchSeconds, w.Config.MatchSeconds, "the length the game was balanced on");
        }

        [Test]
        public void AMatchNobodyOpenedTheBoardInEnds()
        {
            World w = At(470);
            DemoKit.Run(w, 12 * Hz, DemoKit.Still());
            Assert.AreEqual(MatchPhase.Ended, w.Match.Phase);
            Assert.AreEqual(480, w.Match.Time, 0.1);
        }

        [Test]
        public void OpeningTheBoardAtSevenFiftyKeepsTheMatchGoing()
        {
            World w = At(470);
            Assert.IsFalse(DemoHooks.FreePlay(w));
            Assert.LessOrEqual(Match.GetMatchClock(w).Remaining, 10);
            Assert.IsTrue(DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.BoardOpened)));
            DemoKit.Run(w, 40 * Hz, DemoKit.Still());
            Assert.IsTrue(DemoHooks.FreePlay(w));
            Assert.AreEqual(MatchPhase.Playing, w.Match.Phase, "half a minute past the whistle");
            Assert.AreEqual(510, w.Match.Time, 0.2);
            Assert.IsTrue(double.IsPositiveInfinity(Match.GetMatchClock(w).Remaining), "so nobody calls the last minute");
        }

        [Test]
        public void TheEggStillHatchesOnTheClockInFreePlay()
        {
            World w = At(235);
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.BoardOpened));
            DemoKit.Run(w, 6 * Hz, DemoKit.Still());
            Assert.IsTrue(w.Match.Hatched);
        }

        [Test]
        public void ANewMatchHasItsClockBack()
        {
            World w = DemoKit.Sandbox();
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.BoardOpened));
            DemoKit.Run(w, 2, DemoKit.Still());
            Assert.IsTrue(DemoHooks.FreePlay(w));
            World.ResetWorld(w, w.Opts);
            Assert.IsFalse(DemoHooks.FreePlay(w));
        }

        [Test]
        public void ANormalMatchHasNoFreePlay()
        {
            World w = DemoKit.Normal();
            Assert.IsFalse(DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.BoardOpened)));
            Assert.IsFalse(DemoHooks.FreePlay(w));
        }

        // ---- a kaiju on the hill

        /// <summary>The player alone holds the hill with a sided kaiju on it; how much each side scores in two seconds.</summary>
        static PerTeam TwoSeconds(KaijuState kaiju, bool rule, bool onHill = true, bool down = false)
        {
            World w = DemoKit.Sandbox(tweak: c => c.Depth.Demo.KaijuStopsHillScore = rule);
            w.Match.Hatched = true;
            w.Kaiju.State = kaiju;
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.ClearOtherBots));
            DemoKit.Run(w, 1, DemoKit.Still());
            HillDef hill = w.Map.Hill;
            double azure = w.Match.HillSeconds.Azure, crimson = w.Match.HillSeconds.Crimson;
            for (int t = 0; t < 2 * Hz; t++)
            {
                w.Kaiju.X = hill.X + (onHill ? 0 : w.Config.Hill.Radius + w.Config.Kaiju.Radius + 4);
                w.Kaiju.Z = hill.Z;
                w.Kaiju.KoIn = down ? 5 : 0;
                w.X[0] = hill.X + 1;
                w.Z[0] = hill.Z;
                Hill.HillSystem(w, 1.0 / Hz);
            }
            return new PerTeam { Azure = w.Match.HillSeconds.Azure - azure, Crimson = w.Match.HillSeconds.Crimson - crimson };
        }

        [Test]
        public void TheScoreStopsWhileYourKaijuIsOnTheHill()
        {
            Assert.AreEqual(0, TwoSeconds(KaijuState.Azure, true).Azure, 1e-9, "its own team scores nothing");
            Assert.AreEqual(2, TwoSeconds(KaijuState.Azure, true, onHill: false).Azure, 1e-6, "it walked off");
            Assert.AreEqual(2, TwoSeconds(KaijuState.Azure, true, down: true).Azure, 1e-6, "it is knocked out");
            Assert.AreEqual(2, TwoSeconds(KaijuState.Crimson, true).Azure, 1e-6, "the other team's kaiju");
            Assert.AreEqual(2, TwoSeconds(KaijuState.Berserk, true).Azure, 1e-6, "nobody's kaiju");
        }

        [Test]
        public void TheRuleIsOnInEverySandboxMatchAndHasItsOneSwitch()
        {
            World w = DemoKit.Sandbox();
            Assert.IsTrue(w.Config.Depth.Demo.KaijuStopsHillScore);
            Assert.IsTrue(DemoHooks.KaijuStopsHill(w));
            Assert.AreEqual(2, TwoSeconds(KaijuState.Azure, false).Azure, 1e-6, "switched off it scores");
            Assert.IsFalse(w.Config.Depth.Comeback.Enabled, "nothing else of the comeback rules comes with it");
            Assert.IsFalse(Comeback.On(w));
        }
    }
}
