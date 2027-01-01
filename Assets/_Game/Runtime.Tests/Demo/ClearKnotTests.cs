using System.IO;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>A knot that can be read from above: off it changes nothing; on, where the team's colour stays.</summary>
    public sealed class ClearKnotTests
    {
        [SetUp] public void Off() => ClearKnot.Set(false);
        [TearDown] public void Back() => ClearKnot.ResetForTests();

        [Test]
        public void ItWaitsForTheYesAndOffChangesNothing()
        {
            Assert.IsFalse(ClearKnot.Default);
            Assert.IsTrue(FilmLooks.Asked(new[] { "Game", "-demoTour", "-tourPart", "clear-knot", "-clearKnot" }, FilmLooks.Knot));
            Assert.IsFalse(FilmLooks.Asked(new[] { "Game", "-clearKnot" }, FilmLooks.Knot), "a player's start is never changed");
            Assert.AreEqual(0.52f, ClearKnot.TopTint(true, 0.52f));
            Assert.AreEqual(0.36f, ClearKnot.TopTint(false, 0.36f));
        }

        [Test]
        public void OnlyAPaintedFighterKeepsHisOwnColours()
        {
            ClearKnot.Set(true);
            Assert.AreEqual(0f, ClearKnot.TopTint(true, 0.52f));
            Assert.AreEqual(0.36f, ClearKnot.TopTint(false, 0.36f), "without a picture nothing but the tint says his team from above");
        }

        /// <summary>The Miner's pack is his largest piece from above: without a little blue on it only a line and a bar say whose side he is on.</summary>
        [Test]
        public void PacksAndBacksLeanToTheTeam()
        {
            Assert.AreEqual(0f, ClearKnot.BackTint(TeamId.Azure, true), "off");
            ClearKnot.Set(true);
            Assert.Greater(ClearKnot.BackTint(TeamId.Azure, true), ClearKnot.BackTint(TeamId.Crimson, true), "blue greys over wood before it is blue");
            Assert.Greater(ClearKnot.BackTint(TeamId.Crimson, true), 0.3f);
            Assert.AreEqual(0f, ClearKnot.BackTint(TeamId.Azure, false));
            foreach (string who in new[] { "Warrior", "Farmer", "Miner", "Demolitions", "Builder", "Healer" })
                Assert.IsTrue(File.Exists("Assets/_Game/Art/" + who + "New/Resources/" + ClearKnot.BackOf(who + "New/" + who + "New_Base") + ".png"), who);
            Assert.IsNull(ClearKnot.BackOf(null));
        }
    }
}
