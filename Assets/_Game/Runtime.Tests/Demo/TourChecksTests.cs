using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Game;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The pure half of how the tour stages a scene: the squares it tries, nearest first, and the way a wall runs.</summary>
    public sealed class TourChecksTests
    {
        [Test]
        public void TheRingsStartAtTheSquareAndGrowOneRingAtATime()
        {
            List<(int X, int Z)> cells = TourChecks.Rings(10, 20, 3).ToList();
            Assert.AreEqual((10, 20), cells[0], "the square he stands on first");
            Assert.AreEqual(1 + 8 + 16 + 24, cells.Count, "ring r holds 8r squares");
            Assert.AreEqual(cells.Count, cells.Distinct().Count(), "no square twice");
            int last = 0;
            foreach ((int x, int z) in cells)
            {
                int ring = System.Math.Max(System.Math.Abs(x - 10), System.Math.Abs(z - 20));
                Assert.GreaterOrEqual(ring, last, "never back to a nearer ring");
                last = ring;
            }
        }

        [Test]
        public void TheRingsAreTheSameOnEveryRun()
        {
            CollectionAssert.AreEqual(TourChecks.Rings(3, 4, 5).ToList(), TourChecks.Rings(3, 4, 5).ToList());
        }

        [Test]
        public void FirstOpenTakesTheNearestSquareThatPasses()
        {
            // open ground only east of x = 14: from (10, 10) the first one is on ring 4
            List<(int X, int Z)> found = TourChecks.FirstOpen(10, 10, 8, 1, 0, (x, z) => x >= 14);
            Assert.AreEqual(1, found.Count);
            Assert.AreEqual(14, found[0].X);
            Assert.AreEqual(4, System.Math.Max(System.Math.Abs(found[0].X - 10), System.Math.Abs(found[0].Z - 10)));
        }

        [Test]
        public void FirstOpenKeepsItsPlacesApartAndStopsAtCount()
        {
            List<(int X, int Z)> found = TourChecks.FirstOpen(0, 0, 10, 4, 4, (x, z) => true);
            Assert.AreEqual(4, found.Count);
            for (int a = 0; a < found.Count; a++)
                for (int b = a + 1; b < found.Count; b++)
                {
                    int dx = found[a].X - found[b].X, dz = found[a].Z - found[b].Z;
                    Assert.GreaterOrEqual(dx * dx + dz * dz, 16, "at least 4 squares apart");
                }
        }

        [Test]
        public void FirstOpenFindsNothingWhenNothingPasses()
        {
            Assert.IsEmpty(TourChecks.FirstOpen(0, 0, 6, 3, 2, (x, z) => false));
            Assert.IsEmpty(TourChecks.FirstOpen(0, 0, 6, 3, 2, null));
        }

        [Test]
        public void AWallRunsAcrossTheNearerAxisTiesToX()
        {
            TourChecks.Across(1, 0.2, out int dx, out int dz);
            Assert.AreEqual((0, 1), (dx, dz), "aimed along x: the wall runs along z");
            TourChecks.Across(0.1, -1, out dx, out dz);
            Assert.AreEqual((1, 0), (dx, dz), "aimed along z: the wall runs along x");
            TourChecks.Across(0.7, 0.7, out dx, out dz);
            Assert.AreEqual((0, 1), (dx, dz), "a tie goes to x, as the game plans it");
        }

        [Test]
        public void AFailedPartLineReadsBackAsItsPartAndReason()
        {
            string line = TourChecks.Line("tall-walls", "tall-walls-above: one press stood 0 squares (3 wanted)");
            StringAssert.StartsWith("[CM.Tour] PART-FAILED tall-walls: ", line, "the fixed start compare-films.py greps");
            Assert.IsTrue(TourChecks.TryParse(line, out string part, out string why));
            Assert.AreEqual("tall-walls", part);
            Assert.AreEqual("tall-walls-above: one press stood 0 squares (3 wanted)", why, "a colon inside the reason stays in it");
            Assert.IsTrue(TourChecks.TryParse("12:00:01 " + line + "  ", out part, out why), "words before it and spaces after are fine");
            Assert.AreEqual("tall-walls", part);
        }

        [Test]
        public void OtherLinesAreNotFailedParts()
        {
            foreach (string line in new[] { null, "", "[CM.DemoTour] tour-03-big-bang-above-ring NOT REACHED: no TNT lies there ()", "[CM.Tour] parts failed: 0",
                         "[CM.Tour] PART-FAILED", "[CM.Tour] PART-FAILED big bang: a part name has no space", "[CM.Tour] PART-FAILED big-bang no colon" })
                Assert.IsFalse(TourChecks.TryParse(line, out _, out _), line ?? "null");
        }

        [Test]
        public void AReasonStaysOnOneLine()
        {
            string line = TourChecks.Line("big-bang", "a wall\nbetween");
            Assert.IsFalse(line.Contains("\n"));
            Assert.AreEqual("[CM.Tour] PART-FAILED big-bang: no reason given", TourChecks.Line("big-bang", ""));
        }

        [Test]
        public void APartThatStoppedBeforeItsScenesFails()
        {
            Assert.IsNull(TourChecks.Verdict("tall-walls", 2), "both views checked");
            StringAssert.Contains("1 of 2", TourChecks.Verdict("tall-walls", 1));
            StringAssert.Contains("0 of 8", TourChecks.Verdict("weak-walls", 0));
            Assert.IsNull(TourChecks.Verdict("menus", 0), "a part without a postcondition never fails here");
            Assert.IsNull(TourChecks.Verdict(null, 0));
        }

        [Test]
        public void EveryPostconditionBelongsToARealPart()
        {
            foreach (string part in TourChecks.Scenes.Keys) CollectionAssert.Contains(DemoTour.PartNames, part, part);
            foreach (string part in new[] { "tall-walls", "big-bang", "egg-trail", "egg-feels", "hill-watch", "weak-walls", "reach-line" })
                Assert.IsTrue(TourChecks.Scenes.ContainsKey(part), part + " has its postcondition");
        }

        [Test]
        public void AFriendBehindAnEnemyIsFurtherAlongTheLineFromTheLens()
        {
            // the lens at the origin looking along +z; the enemy 5 u ahead
            Assert.IsTrue(TourChecks.Behind(0, 0, 0, 5, 0, 5.95, 0.5, 2), "right behind him");
            Assert.IsTrue(TourChecks.Behind(0, 0, 0, 5, 0.3, 6.2, 0.5, 2), "a little aside is still behind");
            Assert.IsFalse(TourChecks.Behind(0, 0, 0, 5, 0, 4.05, 0.5, 2), "before him: the friend hides the enemy");
            Assert.IsFalse(TourChecks.Behind(0, 0, 0, 5, 1.2, 5.9, 0.5, 2), "beside him: both are seen whole");
            Assert.IsFalse(TourChecks.Behind(0, 0, 0, 5, 0, 9, 0.5, 2), "far beyond him is not a knot");
            Assert.IsFalse(TourChecks.Behind(0, 0, 0, 0, 0, 1, 0.5, 2), "a lens on top of the enemy sees no line");
            Assert.IsTrue(TourChecks.Behind(-3, -4, 0, 0, 0.6, 0.8, 0.3, 2), "along any heading");
        }

        [Test]
        public void APointIsInThePictureOnlyBeforeTheLensAndInsideTheFrame()
        {
            Assert.IsTrue(TourChecks.InView(0.5, 0.5, 10));
            Assert.IsTrue(TourChecks.InView(0, 1, 0.1), "the very edge counts");
            Assert.IsFalse(TourChecks.InView(0.5, 0.5, -3), "behind the lens");
            Assert.IsFalse(TourChecks.InView(1.2, 0.5, 10), "off to the right");
            Assert.IsFalse(TourChecks.InView(0.5, -0.1, 10), "below the frame");
        }

        [Test]
        public void TheFiveNewPartsHaveTheirPostconditions()
        {
            foreach ((string part, int scenes) in new[] { ("clear-knot", 6), ("in-reach", 4), ("his-hill-rule", 2), ("kaiju-close", 6), ("hatch-moment", 4), ("edge-fall", 3) })
                Assert.AreEqual(scenes, TourChecks.Scenes[part], part);
        }

        // an island: ground for z >= 3, open sky below it (and off the map)
        static bool Sky(double x, double z) => z < 3;
        static bool Ground(double x, double z) => z >= 3;

        [Test]
        public void ARimHasGroundBehindAndSkyAheadPastTheJump()
        {
            Assert.IsTrue(TourChecks.Rim(Sky, Ground, 10, 3.5, 0, -1, 6), "half a step from the sky, sky beyond");
            Assert.IsFalse(TourChecks.Rim(Sky, Ground, 10, 5.5, 0, -1, 6), "too far from the rim");
            Assert.IsFalse(TourChecks.Rim(Sky, Ground, 10, 3.5, 0, 1, 6), "facing inland");
            Assert.IsFalse(TourChecks.Rim(Sky, Ground, 10, 3.5, 1, 0, 6), "along the rim");
            Assert.IsFalse(TourChecks.Rim(Sky, Ground, 10, 2.5, 0, -1, 6), "already over the sky");
            Assert.IsFalse(TourChecks.Rim((x, z) => z < 3 && z > -1, Ground, 10, 3.5, 0, -1, 6), "ground across the gap within the jump: he would land");
            Assert.IsTrue(TourChecks.Rim((x, z) => z < 3 && z > -1, Ground, 10, 3.5, 0, -1, 3), "a shorter jump does not reach it");
            Assert.IsFalse(TourChecks.Rim(null, Ground, 10, 3.5, 0, -1, 6));
        }

        [Test]
        public void ALeapCameAboutOnlyAsTheRuleSays()
        {
            Assert.IsNull(TourChecks.LeapCameAbout(true, true, true, true, 3, 6, true));
            StringAssert.Contains("did not go off", TourChecks.LeapCameAbout(true, false, false, true, 0, 6, true));
            StringAssert.Contains("not by a fall", TourChecks.LeapCameAbout(true, true, false, true, 3, 6, true));
            StringAssert.Contains("did not come back", TourChecks.LeapCameAbout(true, true, true, false, 3, 6, true));
            StringAssert.Contains("not beside it", TourChecks.LeapCameAbout(true, true, true, true, 30, 6, true), "back in his base is not beside the spot");
            Assert.IsNull(TourChecks.LeapCameAbout(false, false, false, true, 0, 6, true), "off: the rim held him");
            StringAssert.Contains("rule off", TourChecks.LeapCameAbout(false, true, true, true, 0, 6, true));
            StringAssert.Contains("over the sky", TourChecks.LeapCameAbout(false, false, false, true, 0, 6, false));
        }

        [Test]
        public void AThrowCameAboutOnlyAsTheRuleSays()
        {
            Assert.IsNull(TourChecks.ThrowCameAbout(true, true, true, true, true));
            StringAssert.Contains("did not throw", TourChecks.ThrowCameAbout(true, false, false, false, true));
            StringAssert.Contains("not by a fall", TourChecks.ThrowCameAbout(true, true, false, true, true));
            StringAssert.Contains("kaiju's", TourChecks.ThrowCameAbout(true, true, true, false, true));
            Assert.IsNull(TourChecks.ThrowCameAbout(false, false, false, false, true), "off: the rim held him");
            StringAssert.Contains("rule off", TourChecks.ThrowCameAbout(false, true, true, true, true));
        }

        [Test]
        public void TheSummaryNamesTheFailedParts()
        {
            Assert.AreEqual("[CM.Tour] parts failed: 0", TourChecks.Summary(new List<string>()));
            Assert.AreEqual("[CM.Tour] parts failed: 2 (tall-walls, big-bang)", TourChecks.Summary(new List<string> { "tall-walls", "big-bang" }));
        }
    }
}
