using CriticalMass.Runtime.Game;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>a1-faster-start S1: the automatic quality check leaves the first loading card. It runs behind the menu, a PLAY
    /// that comes first gets a short look on the first card from the first guess (never Low for it), it finishes only at a quiet moment, never changes the level in a live match, the
    /// player's own choice and the fixed levels win, and it is done once per profile.</summary>
    public sealed class QualityCheckTests
    {
        static AutoMemory Fresh(int step) => new AutoMemory { Step = step, Ceiling = AutoQuality.Steps - 1, Reason = "guess" };

        [Test]
        public void NotStartedOnAFreshProfileAndOwedOnlyWhereItMeasures()
        {
            Assert.IsTrue(QualityCheck.Owed(true, true, false), "fresh profile, Automatic, a run that measures");
            Assert.IsFalse(QualityCheck.Owed(true, false, false), "films and tests that do not measure never owe a check");
            Assert.IsFalse(QualityCheck.Owed(true, true, true), "done once per profile: a second start owes nothing");
        }

        [Test]
        public void ThePlayersOwnChoiceAndEveryFixedLevelWin()
        {
            Assert.IsTrue(QualityCheck.IsAutomatic(true, -1, false, false));
            Assert.IsFalse(QualityCheck.IsAutomatic(true, 2, false, false), "a level chosen in Settings");
            Assert.IsFalse(QualityCheck.IsAutomatic(true, -1, true, false), "-quality, the film and look tools' fixed levels");
            Assert.IsFalse(QualityCheck.IsAutomatic(true, -1, false, true), "safe mode");
            Assert.IsFalse(QualityCheck.Owed(QualityCheck.IsAutomatic(true, 0, false, false), true, false), "no check over a chosen level");
        }

        [Test]
        public void TheFirstMatchsCardLooksShortlyOnlyWhenNothingWasProvenALaterOneWhileOwed()
        {
            Assert.IsTrue(QualityCheck.CardMayLook(true, true, 1, false, true), "PLAY before the menu's check on a fresh profile: a short look");
            Assert.IsFalse(QualityCheck.CardMayLook(true, true, 1, false, false), "a step-up still to be proven: the proven step, no look");
            Assert.IsTrue(QualityCheck.CardMayLook(true, true, 2, false, false), "the card of the next match is a quiet moment");
            Assert.IsFalse(QualityCheck.CardMayLook(false, true, 2, false, true), "done: no card ever looks");
            Assert.IsFalse(QualityCheck.CardMayLook(true, false, 3, false, true), "never the backdrop behind the menus");
            Assert.IsTrue(QualityCheck.CardMayLook(true, true, 1, true, false), "editor and batch runs keep the old way");
            Assert.AreEqual(2.5, QualityCheck.CardLookCapSeconds(true), 1e-9, "the first card looks 2.5 s at most");
            Assert.AreEqual(6.0, QualityCheck.CardLookCapSeconds(false), 1e-9, "a later card as before");
            Assert.IsFalse(QualityCheck.Answered(AutoQuality.MinFrames - 1), "out of time without enough frames: no answer");
            Assert.IsTrue(QualityCheck.Answered(AutoQuality.MinFrames));
        }

        /// <summary>The step the first match is drawn at when PLAY beat the menu's check: the card's scene step, then what is left
        /// when its short look ran out of time with no answer (the look is down only, so no answer changes nothing).</summary>
        static int FirstMatchStep(int guess, bool menuCheckDone)
        {
            bool owed = QualityCheck.Owed(true, true, menuCheckDone);
            int proven = menuCheckDone ? guess : -1;
            bool looks = QualityCheck.CardMayLook(owed, true, 1, false, proven < 0);
            int step = QualityCheck.StepForScene(guess, proven, owed, true, looks);
            (AutoMemory m, _) = QualityCheck.AfterLook(new AutoMemory { Step = step, Ceiling = step, Reason = "guess" }, proven, step, "not enough frames", 0, 0, 4);
            Assert.AreEqual(menuCheckDone ? false : true, looks, "the menu's check done = no look on the card");
            Assert.IsFalse(!menuCheckDone && m.Checked, "out of time without an answer: still owed");
            return m.Step;
        }

        [Test]
        public void FreshProfileInstantPlayOnAStrongMachinePlaysHigh() =>
            Assert.AreEqual(AutoQuality.HighStep, FirstMatchStep(AutoQuality.HighStep, false), "never Low for pressing PLAY early");

        [Test]
        public void FreshProfileInstantPlayOnAWeakMachinePlaysItsGuess()
        {
            Assert.AreEqual(AutoQuality.LowStep, FirstMatchStep(AutoQuality.LowStep, false));
            Assert.AreEqual(AutoQuality.LowStep - 1, FirstMatchStep(AutoQuality.LowStep - 1, false));
        }

        [Test]
        public void TheMenuCheckDoneMeansNoLookOnTheCard() =>
            Assert.AreEqual(AutoQuality.MediumStep, FirstMatchStep(AutoQuality.MediumStep, true));

        [Test]
        public void PlayBeforeTheCheckIsDoneGivesTheSafeStepWhichIsTheGuessOrTheProvenStep()
        {
            Assert.AreEqual(AutoQuality.HighStep, QualityCheck.SafeStep(AutoQuality.HighStep, -1), "fresh profile: its own first guess, never Low for it");
            Assert.AreEqual(AutoQuality.LowStep, QualityCheck.SafeStep(AutoQuality.LowStep, -1), "Low only when the guess is Low");
            Assert.AreEqual(1, QualityCheck.SafeStep(1, -1), "never above the guess");
            Assert.AreEqual(AutoQuality.MediumStep, QualityCheck.SafeStep(AutoQuality.HighStep, AutoQuality.MediumStep), "the proven step");
            Assert.AreEqual(AutoQuality.HighStep, QualityCheck.StepForScene(AutoQuality.HighStep, -1, true, true, false), "match while owed, nothing proven: the guess");
            Assert.AreEqual(AutoQuality.HighStep, QualityCheck.StepForScene(AutoQuality.HighStep, -1, true, false, false),
                "the backdrop shows the remembered step, so the menu judges it");
            Assert.AreEqual(AutoQuality.HighStep, QualityCheck.StepForScene(AutoQuality.HighStep, -1, true, true, true),
                "a card that looks shows the remembered step");
            Assert.AreEqual(AutoQuality.HighStep, QualityCheck.StepForScene(AutoQuality.HighStep, -1, false, true, false), "done: as remembered");
        }

        [Test]
        public void ALookBehindTheMenuFinishesTheCheckOrKeepsItOwed()
        {
            (AutoMemory m, int p) = QualityCheck.AfterLook(Fresh(3), -1, 3, "runs well", 40, 0, 4);
            Assert.IsTrue(m.Checked, "judged the same: done");
            Assert.AreEqual(3, p);
            Assert.AreEqual(3, m.Step);

            (m, p) = QualityCheck.AfterLook(Fresh(3), -1, 3, "cut short", AutoQuality.MinFrames - 1, 0, 4);
            Assert.IsFalse(m.Checked, "PLAY came first: still owed");
            Assert.AreEqual(-1, p);
            Assert.AreEqual(3, m.Step);

            (m, p) = QualityCheck.AfterLook(Fresh(3), -1, 2, "too slow", 40, 0, 4);
            Assert.IsFalse(m.Checked, "a step down is looked at again at the next quiet moment");
            Assert.AreEqual(2, m.Step);
            Assert.AreEqual(2, m.Ceiling, "the steps above close for good");
            Assert.AreEqual(-1, p);

            (m, p) = QualityCheck.AfterLook(Fresh(3), -1, 2, "too slow", 40, 3, 4);
            Assert.IsTrue(m.Checked, "out of looks: done, as behind the card before");
            Assert.AreEqual(2, p);

            (m, p) = QualityCheck.AfterLook(Fresh(3), -1, 4, "room", 40, 0, 4);
            Assert.IsFalse(m.Checked, "a better step proves itself at the next quiet moment");
            Assert.AreEqual(4, m.Step);
            Assert.AreEqual(3, p, "the step it ran at is proven");
            Assert.AreEqual(3, QualityCheck.StepForScene(m.Step, p, true, true, false), "so a first match plays at the proven step");
        }

        [Test]
        public void ASecondStartKeepsItsStepAndNeverChecksAgain()
        {
            AutoMemory done = Fresh(3);
            done.Checked = true;
            Assert.IsFalse(QualityCheck.Owed(true, true, done.Checked));
            (AutoMemory m, int p) = QualityCheck.AfterLook(done, 3, 3, "runs well", 40, 0, 4);
            Assert.IsTrue(m.Checked);
            Assert.AreEqual(3, p);
            (m, p) = QualityCheck.AfterLook(done, 3, 2, "too slow", 40, 0, 4);
            Assert.IsTrue(m.Checked, "a step down on a checked profile stays done");
            Assert.AreEqual(2, p);
        }

        [Test]
        public void TheCheckFinishesOnlyAtAQuietMomentAndNeverChangesALiveMatch()
        {
            Assert.IsTrue(QualityCheck.QuietMoment(true, false, false), "the menu's settling picture");
            Assert.IsTrue(QualityCheck.QuietMoment(false, true, true), "a later card");
            Assert.IsFalse(QualityCheck.QuietMoment(false, true, false), "the first match's card");
            Assert.IsFalse(QualityCheck.QuietMoment(false, false, true), "a walk or a fight");
            Assert.IsFalse(QualityCheck.MayChangeLevel(true, false), "never in a live match");
            Assert.IsTrue(QualityCheck.MayChangeLevel(false, true), "behind an opaque card");
            Assert.IsTrue(QualityCheck.MayChangeLevel(false, false), "between scenes");
        }

        // ---- a1-calm-drop: the tier that rebuilds the scenery waits for a moment nobody sees

        [Test]
        public void ADropInAFightOwesTheRebuildAndTheRestIsAtOnce()
        {
            var t = new TierWait();
            Assert.AreEqual(-1, t.Ask(2, 3, QuietMoment.None, false), "in the fight: the tier waits (the quality level and render scale are SetLevel's at once)");
            Assert.AreEqual(2, t.Owed);
            Assert.AreEqual(-1, t.Land(QuietMoment.None), "still in the fight: nothing lands");
            Assert.AreEqual(2, t.Owed, "and nothing is lost");
        }

        [Test]
        public void TheOwedRebuildLandsAtEachQuietMomentAndOnlyOnce()
        {
            foreach (QuietMoment m in new[] { QuietMoment.NewMatch, QuietMoment.LoadingCard, QuietMoment.Results, QuietMoment.Pause, QuietMoment.Menu })
            {
                var t = new TierWait();
                t.Ask(1, 2, QuietMoment.None, false);
                Assert.AreEqual(1, t.Land(m), m + ": it lands");
                Assert.AreEqual(-1, t.Land(m), m + ": once");
                Assert.AreEqual(-1, t.Owed);
            }
        }

        [Test]
        public void TheOwedRebuildIsNotLostWhenTheMatchEnds()
        {
            var t = new TierWait();
            t.Ask(1, 2, QuietMoment.None, false);
            Assert.AreEqual(QuietMoment.Results, TierWait.Moment(false, false, true, false, false), "the whistle: the results page");
            Assert.AreEqual(1, t.Land(TierWait.Moment(false, false, true, false, false)));
            var u = new TierWait();
            u.Ask(1, 2, QuietMoment.None, false);
            Assert.AreEqual(1, u.Land(TierWait.Moment(true, false, false, false, true)), "or between the scenes, before the next world is built");
        }

        [Test]
        public void ASecondDecisionWhileOneIsOwedMerges()
        {
            var t = new TierWait();
            t.Ask(2, 3, QuietMoment.None, false);
            t.Ask(1, 3, QuietMoment.None, false);   // hotter still
            Assert.AreEqual(1, t.Owed, "the newest level is the one owed");
            Assert.AreEqual(2, t.Merged);
            Assert.AreEqual(1, t.Land(QuietMoment.Pause));
            Assert.AreEqual(-1, t.Land(QuietMoment.Pause), "one rebuild for both");
            var up = new TierWait();
            up.Ask(2, 3, QuietMoment.None, false);
            Assert.AreEqual(-1, up.Ask(3, 3, QuietMoment.None, false), "it cooled before a quiet moment: back where it is");
            Assert.AreEqual(-1, up.Owed, "nothing is owed, nothing is rebuilt");
            var step = new TierWait();
            Assert.AreEqual(-1, step.Ask(3, 2, QuietMoment.None, false), "a step up in a fight waits the same way");
            Assert.AreEqual(3, step.Land(QuietMoment.Results));
        }

        [Test]
        public void ThePlayersOwnChangeIsImmediateAndAQuietMomentIsToo()
        {
            var t = new TierWait();
            t.Ask(1, 3, QuietMoment.None, false);
            Assert.AreEqual(2, t.Ask(2, 3, QuietMoment.None, true), "his own choice is never held");
            Assert.AreEqual(-1, t.Owed, "and it replaces what was owed");
            Assert.AreEqual(1, new TierWait().Ask(1, 2, QuietMoment.Pause, false), "a drop decided on the pause page applies there and then");
            Assert.AreEqual(-1, new TierWait().Ask(2, 2, QuietMoment.None, true), "the same level: nothing to rebuild");
        }

        [Test]
        public void TheKnockedOutWaitAndAFadingCardAreNotQuiet()
        {
            Assert.AreEqual(QuietMoment.None, TierWait.Moment(false, false, false, false, true), "a match on screen, knocked out or not: the world plays behind his page");
            Assert.AreEqual(QuietMoment.LoadingCard, TierWait.Moment(false, true, false, false, true), "the opaque card");
            Assert.AreEqual(QuietMoment.Pause, TierWait.Moment(false, false, false, true, true));
            Assert.AreEqual(QuietMoment.Menu, TierWait.Moment(false, false, false, false, false));
            StringAssert.StartsWith("Changing the picture quality", FrameGovernor.QualityLine, "sentence case, plain words");
        }

        [Test]
        public void AResultsPageStillFadingInIsNotQuiet()
        {
            // hunt 3 G2: the state is Results from the whistle, the page only fully shown a fade later
            Assert.AreEqual(QuietMoment.None, TierWait.Moment(false, false, false, false, TierWait.MatchSeen(false, true, false)), "fading in: the match is still seen");
            Assert.AreEqual(QuietMoment.Results, TierWait.Moment(false, false, true, false, TierWait.MatchSeen(false, true, true)), "fully shown: results");
            Assert.AreEqual(QuietMoment.LoadingCard, TierWait.Moment(false, true, false, false, TierWait.MatchSeen(false, true, false)), "an opaque card still counts");
            Assert.IsTrue(TierWait.MatchSeen(true, false, false), "a match");
            Assert.IsFalse(TierWait.MatchSeen(false, false, false), "a menu");
            Assert.AreEqual(QuietMoment.Menu, TierWait.Moment(false, false, false, false, TierWait.MatchSeen(false, false, false)));
        }

        [Test]
        public void TheQualityLineKeepsAFailureAndLeavesWithItsPage()
        {
            Assert.AreEqual("Settings could not be saved.\n" + FrameGovernor.QualityLine,
                QualityNotice.Add("Settings could not be saved.", FrameGovernor.QualityLine), "hunt 2 T2: a failed save's warning stays beside it");
            Assert.AreEqual(FrameGovernor.QualityLine, QualityNotice.Add(null, FrameGovernor.QualityLine));
            Assert.AreEqual("a", QualityNotice.Add("a", null));
            Assert.AreEqual(0, QualityNotice.Lines(null));
            Assert.AreEqual(3, QualityNotice.Lines("a\nb\nc"), "the box is as tall as its lines");
            int settings = QualityNotice.Page(5, true, true);
            Assert.IsTrue(QualityNotice.Stays(1f, 3f, settings, settings), "T3: on the page it was raised on, for its seconds");
            Assert.IsFalse(QualityNotice.Stays(4f, 3f, settings, settings), "its seconds are up");
            Assert.IsFalse(QualityNotice.Stays(1f, 3f, settings, QualityNotice.Page(5, true, false)), "back to the pause page's first list");
            Assert.IsFalse(QualityNotice.Stays(1f, 3f, settings, QualityNotice.Page(5, false, false)), "back in the match");
            Assert.IsFalse(QualityNotice.Stays(1f, 3f, settings, QualityNotice.Page(3, true, true)), "another flow state");
            Assert.AreEqual(18f, QualityNotice.Top(false, 1f), "in a match: near the top, as before");
            Assert.GreaterOrEqual(QualityNotice.Top(true, 1f), 136f, "F3: under a menu's title band");
            Assert.AreEqual(2f * QualityNotice.Top(true, 1f), QualityNotice.Top(true, 2f), 0.001f, "scaled with the screen");
            // hunt 3 G4: on the settings page neither the title band (0 to 136) nor the tab row (170 to 230) nor the panel (to 1010)
            float h = 24f * 1.3f + 14f, top = QualityNotice.Top(true, true, 1f, 1080f, h);
            Assert.GreaterOrEqual(top, CriticalMass.Runtime.Menu.PauseMenu.PanelY + CriticalMass.Runtime.Menu.PauseMenu.PanelH, "under the settings panel");
            Assert.LessOrEqual(top + h, 1080f, "on the screen");
            Assert.AreEqual(QualityNotice.Top(true, 1f), QualityNotice.Top(true, false, 1f, 1080f, h), "other menus: under the band, as before");
        }
    }
}
