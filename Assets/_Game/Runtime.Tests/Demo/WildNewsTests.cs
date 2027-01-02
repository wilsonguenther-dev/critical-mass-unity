using CriticalMass.Runtime.Hud;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>When "Wild" on the egg box jumps, its last line names the side that brought dark crystals, and says only what is true:
    /// one side, both sides, or, when no crystals came (food, water, the demo tools), what the number means as before.</summary>
    public sealed class WildNewsTests
    {
        [Test]
        public void EveryCrystalLineFitsWhereTheWildLineStands()
        {
            foreach (string line in new[] { WildNews.AzureCrystals, WildNews.CrimsonCrystals, WildNews.BothCrystals })
            {
                Assert.LessOrEqual(line.Length, DemoHudWords.BringIt.Length, line);
                StringAssert.DoesNotContain(":", line, "a line, not a label");
            }
        }

        [Test]
        public void TheLineNamesWhoBroughtCrystalsAndNothingElse()
        {
            Assert.AreEqual(WildNews.AzureCrystals, WildNews.CrystalsFrom(true, false));
            Assert.AreEqual(WildNews.CrimsonCrystals, WildNews.CrystalsFrom(false, true));
            Assert.AreEqual(WildNews.BothCrystals, WildNews.CrystalsFrom(true, true));
            Assert.AreEqual(DemoHudWords.WildMeans, WildNews.CrystalsFrom(false, false), "nobody brought crystals: what the number means");
        }

        [Test]
        public void EachTellingNamesOnlyTheCrystalsSinceTheLastOne()
        {
            var n = new WildNews();
            double t = 0, azure = 0, crimson = 0;
            bool Say(int number, bool shown = true) => n.Step(number, shown, t += 0.5, azure, crimson);

            Assert.IsTrue(Say(2), "food moved it first");
            Assert.AreEqual(DemoHudWords.WildMeans, n.Line);
            for (int i = 0; i < 30; i++) Say(2);

            crimson = 5;
            Assert.IsTrue(Say(30), "a load of crystals");
            Assert.AreEqual(WildNews.CrimsonCrystals, n.Line);
            for (int i = 0; i < 30; i++) Say(30);

            azure = 4;
            crimson = 9;
            Assert.IsTrue(Say(45));
            Assert.AreEqual(WildNews.BothCrystals, n.Line);
            for (int i = 0; i < 30; i++) Say(45);

            Assert.IsTrue(Say(60), "the demo tools raised it: no side brought anything");
            Assert.AreEqual(DemoHudWords.WildMeans, n.Line);
            for (int i = 0; i < 30; i++) Say(60);

            azure = 7;
            Assert.IsFalse(Say(61, false), "he cannot see it");
            Assert.IsTrue(Say(75), "told when he can read it, with what came while he could not");
            Assert.AreEqual(WildNews.AzureCrystals, n.Line);
        }

        [Test]
        public void ANewMatchCountsItsOwnCrystals()
        {
            var n = new WildNews();
            double t = 0, azure = 6, crimson = 0;
            bool Say(int number) => n.Step(number, true, t += 0.5, azure, crimson);
            Assert.IsTrue(Say(25));
            Assert.AreEqual(WildNews.AzureCrystals, n.Line);
            for (int i = 0; i < 10; i++) Say(25);

            t = 0;   // the next match: its clock and its counts start again
            azure = 0;
            crimson = 3;
            Assert.IsTrue(Say(20));
            Assert.AreEqual(WildNews.CrimsonCrystals, n.Line);
        }

        [Test]
        public void WithoutCountsTheOldStepSaysWhatTheNumberMeans()
        {
            var n = new WildNews();
            Assert.IsTrue(n.Step(3, true, 0.5));
            Assert.AreEqual(DemoHudWords.WildMeans, n.Line);
        }
    }
}
