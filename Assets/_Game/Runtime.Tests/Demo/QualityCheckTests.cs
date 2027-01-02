using CriticalMass.Runtime.Game;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>a1-faster-start S1: the automatic quality check leaves the first loading card. It runs behind the menu, a PLAY
    /// that comes first gets the safe step, it finishes only at a quiet moment, never changes the level in a live match, the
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
        public void TheFirstMatchsCardNeverLooksALaterOneOnlyWhileOwed()
        {
            Assert.IsFalse(QualityCheck.CardMayLook(true, true, 1, false), "the first match of a start: the check is behind the menu");
            Assert.IsTrue(QualityCheck.CardMayLook(true, true, 2, false), "the card of the next match is a quiet moment");
            Assert.IsFalse(QualityCheck.CardMayLook(false, true, 2, false), "done: no card ever looks");
            Assert.IsFalse(QualityCheck.CardMayLook(true, false, 3, false), "never the backdrop behind the menus");
            Assert.IsTrue(QualityCheck.CardMayLook(true, true, 1, true), "editor and batch runs keep the old way");
        }

        [Test]
        public void PlayBeforeTheCheckIsDoneGivesTheSafeStep()
        {
            Assert.AreEqual(AutoQuality.LowStep, QualityCheck.SafeStep(AutoQuality.HighStep, -1), "fresh profile: at most Low");
            Assert.AreEqual(1, QualityCheck.SafeStep(1, -1), "never above the guess");
            Assert.AreEqual(AutoQuality.MediumStep, QualityCheck.SafeStep(AutoQuality.HighStep, AutoQuality.MediumStep), "the proven step");
            Assert.AreEqual(AutoQuality.LowStep, QualityCheck.StepForScene(AutoQuality.HighStep, -1, true, true, false), "match while owed");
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
    }
}
