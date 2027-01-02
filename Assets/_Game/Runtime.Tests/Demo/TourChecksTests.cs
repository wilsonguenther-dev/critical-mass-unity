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
    }
}
