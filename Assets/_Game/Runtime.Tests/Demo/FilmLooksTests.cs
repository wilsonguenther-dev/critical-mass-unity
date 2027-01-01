using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Art;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The looks that wait for a yes: off for every player, on for one film by its command line.</summary>
    public sealed class FilmLooksTests
    {
        static readonly string[] Looks = { FilmLooks.Egg, FilmLooks.Lime, FilmLooks.Fear, FilmLooks.Loads, FilmLooks.Hatch };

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
        public void TheyAllWaitForTheYes()
        {
            Assert.IsFalse(NewKaijuEgg.Default);
            Assert.IsFalse(KaijuLook.LimeWhenNobodys);
            Assert.IsFalse(KaijuLook.FrightenedBaby);
            Assert.IsFalse(View.Anim.CarriedLoads.Default);
        }
    }
}
