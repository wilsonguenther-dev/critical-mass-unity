using CriticalMass.Runtime.Hud;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The kaiju's card: it never promises the kaiju gets up again when the whistle comes first, and its clock never
    /// counts past the whistle; every other case keeps today's words and clock.</summary>
    public sealed class HonestCardTests
    {
        [Test]
        public void DownLongerThanTheMatchSaysTheMatchEndsFirst()
        {
            Assert.AreEqual(DemoHudWords.NotBack, HonestCard.Note(52, 20, false));
            Assert.AreEqual("The match ends first", HonestCard.Note(52, 20, false));
            Assert.AreEqual(20, HonestCard.Clock(52, 20, false), 1e-9, "the card's clock stops at the match's own");
        }

        [Test]
        public void DownExactlyAsLongAsTheMatchIsTheEndToo()
        {
            // it would get up on the whistle itself: no play is left, as DemoHooks.DownToTheEnd says in the sim (>=)
            Assert.AreEqual(DemoHudWords.NotBack, HonestCard.Note(20, 20, false));
            Assert.AreEqual(20, HonestCard.Clock(20, 20, false), 1e-9);
        }

        [Test]
        public void DownShorterThanTheMatchKeepsTodaysWords()
        {
            Assert.AreEqual(DemoHudWords.WillBeBack, HonestCard.Note(19.9, 20, false));
            Assert.AreEqual("Then it gets up again", HonestCard.Note(43, 120, false));
            Assert.AreEqual(43, HonestCard.Clock(43, 120, false), 1e-9);
        }

        [Test]
        public void ASandboxWithNoEndKeepsTodaysWords()
        {
            Assert.AreEqual(DemoHudWords.WillBeBack, HonestCard.Note(52, 0, true));
            Assert.AreEqual(52, HonestCard.Clock(52, 0, true), 1e-9);
        }
    }
}
