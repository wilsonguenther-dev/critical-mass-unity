using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Skills;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The Warrior's shield in the demo: up at once, there until it ends, white where a blow is stopped.</summary>
    public sealed class ShieldSeenTests
    {
        [Test]
        public void TheShieldIsUpOnTheFirstFrameAndComesDownSoftly()
        {
            float k = ShieldHold.Weight(0f, true, 0f);
            Assert.GreaterOrEqual(k, 0.8f, "on the very frame of the press");
            Assert.AreEqual(1f, ShieldHold.Weight(k, true, 1f / 30f), 1e-4f, "whole a tick later");
            Assert.That(ShieldHold.Weight(1f, false, 1f / 30f), Is.InRange(0.5f, 0.99f));
            Assert.AreEqual(0f, ShieldHold.Weight(1f, false, ShieldHold.FallSeconds), 1e-4f);
        }

        [Test]
        public void ABlockedBlowKnocksItBackAndItComesOutAgain()
        {
            Assert.AreEqual(1f, ShieldHold.Kick(0), 1e-4f);
            Assert.AreEqual(0f, ShieldHold.Kick(ShieldHold.KickSeconds), 1e-4f);
            Assert.AreEqual(0f, ShieldHold.Kick(-0.01), 1e-4f, "not before the blow");
            Assert.AreEqual(0f, ShieldHold.Kick(1e6), 1e-4f, "no blow yet in this match");
        }

        [Test]
        public void TheWallStandsAtOnceFlashesAtABlowAndSinksAtTheEnd()
        {
            Assert.GreaterOrEqual(SkillFxCore.RaisedShare(0, 2.5), 0.5f);
            Assert.AreEqual(1f, SkillFxCore.RaisedShare(0.1, 2.4), 1e-4f);
            Assert.AreEqual(1f, SkillFxCore.RaisedShare(2.1, 0.4), 1e-4f, "it does not fade while it still blocks for a while");
            Assert.Less(SkillFxCore.RaisedShare(2.4, 0.1), 0.5f);
            Assert.AreEqual(0f, SkillFxCore.RaisedFlash(1, double.PositiveInfinity, false), 1e-4f, "no blow, no flash");
            Assert.AreEqual(1f, SkillFxCore.RaisedFlash(1, 0, false), 1e-4f);
            Assert.LessOrEqual(SkillFxCore.RaisedFlash(1, 0, true), 0.35f + 1e-4f, "calmer with less flashing");
        }

        [Test]
        public void ALongFrameDoesNotEatAWord()
        {
            Assert.Less(WorldWords.Aged(WorldWords.Aged(0f, 1.5f), 1.5f), ActionTags.Seconds * 0.5f, "two frames of a second and a half: the word is still there");
            Assert.AreEqual(0.016f, WorldWords.Aged(0f, 0.016f), 1e-6f, "an ordinary frame counts whole");
        }

        [Test]
        public void TheFirstWordRanksLikeTheSmallOne() => Assert.AreEqual(WorldWords.Rank("BLOCKED"), WorldWords.Rank(ActionTags.FirstBlockWord));
    }
}
