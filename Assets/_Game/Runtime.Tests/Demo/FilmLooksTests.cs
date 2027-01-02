using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Art;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The looks a film turns on or, once they have the owners' yes, leaves out; a player's start never changes.</summary>
    public sealed class FilmLooksTests
    {
        static readonly string[] Looks = { FilmLooks.Egg, FilmLooks.Lime, FilmLooks.Fear, FilmLooks.Loads, FilmLooks.Hatch, FilmLooks.Side, FilmLooks.Knot, FilmLooks.OnTop, FilmLooks.Weak, FilmLooks.Number, FilmLooks.Free, FilmLooks.Nest };

        [Test]
        public void AFilmTurnsALookOn()
        {
            foreach (string look in Looks)
            {
                Assert.IsTrue(FilmLooks.Asked(new[] { "Game", "-demoTour", "-tourPart", "hatch", look }, look));
                Assert.IsTrue(FilmLooks.Asked(new[] { "Game", look.ToUpperInvariant(), "-worldTour" }, look));
                Assert.IsFalse(FilmLooks.Asked(new[] { "Game", "-demoTour" }, look), "a film that did not ask");
            }
            Assert.IsFalse(FilmLooks.Asked(new[] { "Game", "-demoTour", FilmLooks.Lime }, FilmLooks.Egg), "each its own");
        }

        [Test]
        public void APlayersStartIsNeverChanged()
        {
            foreach (string look in Looks)
            {
                Assert.IsFalse(FilmLooks.Asked(new[] { "Game", look }, look));
                Assert.IsFalse(FilmLooks.Asked(new[] { "Game", "-autoplay", look }, look), "only the two films count");
                Assert.IsFalse(FilmLooks.Asked(new[] { "Game", "-tourPart", "hatch", look }, look));
                Assert.IsFalse(FilmLooks.Asked(null, look));
            }
        }

        [Test]
        public void SevenLooksHaveTheOwnersYesAndTheOthersWait()
        {
            Assert.IsTrue(Hud.MatchScreenTwo.Default);
            Assert.IsTrue(NewKaijuEgg.Default);
            Assert.IsTrue(View.Dressing.WaterLight.Default);
            Assert.IsTrue(Menu.BoldFocus.Default);
            Assert.IsTrue(KaijuLook.FrightenedBaby);
            Assert.IsTrue(KaijuLook.LimeWhenNobodys);
            Assert.IsTrue(View.Dressing.WorldPolish2.Default);
            Assert.AreEqual(7, FilmLooks.Approved.Length);

            Assert.IsFalse(View.B13.GhostBlock.Default, "the owner keeps the white frame");
            Assert.IsFalse(View.Anim.CarriedLoads.Default);
            Assert.IsFalse(View.HitLooks2.Default);
            Assert.IsFalse(View.PillarMarks.Default);
            Assert.IsFalse(View.Atmosphere.Backdrop2.Default);
            Assert.IsFalse(View.BridgeGive.Default);
            Assert.IsFalse(View.Demo.WeakWalls.Default);
            Assert.IsFalse(Hud.YourNumber.Default);
            Assert.IsFalse(Hud.HillFree.Default);
            Assert.IsFalse(Hud.GuardNest.Default);
        }

        [Test]
        public void AFilmLeavesALookOut()
        {
            foreach (string look in FilmLooks.Approved)
            {
                string name = look.Substring(1);
                Assert.IsTrue(FilmLooks.Without(new[] { "Game", "-demoTour", "-without", name }, look), look);
                Assert.IsTrue(FilmLooks.Without(new[] { "Game", "-WITHOUT", name.ToUpperInvariant(), "-worldTour" }, look), look);
                Assert.IsTrue(FilmLooks.Without(new[] { "Game", "-demoTour", look, "-without", name }, look), "it wins over the old flag");
                foreach (string other in FilmLooks.Approved)
                    if (other != look) Assert.IsFalse(FilmLooks.Without(new[] { "Game", "-demoTour", "-without", name }, other), other + " stays without " + look);
                Assert.IsFalse(FilmLooks.Without(new[] { "Game", "-demoTour", look }, look), "the old flag changes nothing");
                Assert.IsFalse(FilmLooks.Without(new[] { "Game", "-without", name }, look), "a player's own start");
                Assert.IsFalse(FilmLooks.Without(new[] { "Game", "-autoplay", "-without", name }, look));
            }
            Assert.IsFalse(FilmLooks.Without(null, FilmLooks.Egg));
        }

        [Test]
        public void SeveralLooksAreLeftOutTogetherAndAWrongNameIsSaid()
        {
            foreach (string[] args in new[]
            {
                new[] { "Game", "-demoTour", "-without", "newEgg,limeCrystals, frightenedBaby" },
                new[] { "Game", "-demoTour", "-without", "newEgg", "-without", "limeCrystals", "-without", "frightenedBaby" },
            })
            {
                foreach (string look in new[] { FilmLooks.Egg, FilmLooks.Lime, FilmLooks.Fear }) Assert.IsTrue(FilmLooks.Without(args, look), look);
                Assert.IsFalse(FilmLooks.Without(args, FilmLooks.Focus));
                Assert.IsEmpty(FilmLooks.Unknown(args));
            }
            CollectionAssert.AreEqual(new[] { "newEggs" }, FilmLooks.Unknown(new[] { "Game", "-demoTour", "-without", "waterLight,newEggs" }));
            CollectionAssert.AreEqual(new[] { "" }, FilmLooks.Unknown(new[] { "Game", "-demoTour", "-without", "-quality", "High" }), "nothing was named");
            CollectionAssert.AreEqual(new[] { "heavyLoads" }, FilmLooks.Unknown(new[] { "Game", "-demoTour", "-without", "heavyLoads" }), "it is off already");
        }
    }
}
