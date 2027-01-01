using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>-worldTour: hidden like every capture flag, its camera spots are on the map, its timing rows add one switch at a time.</summary>
    public sealed class WorldTourTests
    {
        [Test]
        public void TheFlagIsAnAutomationFlag()
        {
            CollectionAssert.Contains(AutomationWindow.AutomationFlags, WorldTour.Flag);
            Assert.IsTrue(AutoplayArgs.HasAutomationFlag(new[] { "Game", "-worldTour" }, WorldTour.Flag));
            Assert.IsFalse(AutoplayArgs.HasAutomationFlag(new[] { "Game", "-demoTour" }, WorldTour.Flag));
        }

        [Test]
        public void EverySpotButTheEggIsWalkableFloor()
        {
            MapDef map = SkybreakBasinMap.BuildSkybreakBasin(CriticalMass.Sim.Config.GameConfig.CreateDefault());
            foreach (var (name, x, z) in WorldTour.Spots)
            {
                if (name == "egg") continue;   // it lies on the shrine's raised centre
                Assert.IsTrue(MapGrid.IsWalkableType(map.Cells[(int)z * map.Width + (int)x]), name);
            }
            Assert.AreEqual(map.Hill.X, WorldTour.Spots[0].x, 0.01, "hill");
            Assert.AreEqual(map.Hill.Z, WorldTour.Spots[0].z, 0.01, "hill");
            Assert.AreEqual(map.Shrine.X, WorldTour.Spots[1].x, 0.01, "egg");
            Assert.AreEqual(map.Shrine.Z, WorldTour.Spots[1].z, 0.01, "egg");
        }

        /// <summary>The cameras never move: a picture is compared with the same one of an older build. Their names pair the two.</summary>
        [Test]
        public void TheFixedCamerasHaveTheirOwnNamesAndStandOnTheMap()
        {
            CollectionAssert.AllItemsAreUnique(WorldTour.FixedCams.Select(c => c.Name));
            MapDef map = SkybreakBasinMap.BuildSkybreakBasin(CriticalMass.Sim.Config.GameConfig.CreateDefault());
            foreach (WorldTour.Cam c in WorldTour.FixedCams)
                Assert.IsTrue(c.X > 0 && c.Z > 0 && c.X < map.Width && c.Z < map.Height, c.Name);
            CollectionAssert.DoesNotContain(WorldTour.FixedCams.Select(c => c.Name), WorldTour.CrowdCam.Name, "the crowd comes after them: their numbers stay");
            Assert.AreEqual(map.Hill.X, WorldTour.CrowdCam.X, 0.01);
            Assert.AreEqual(map.Hill.Z, WorldTour.CrowdCam.Z, 0.01);
            WorldTour.Cam clouds = WorldTour.FixedCams.Single(c => c.Name == "cam-clouds-below");
            for (int dx = -3; dx <= 3; dx++)
                for (int dz = -3; dz <= 3; dz++)
                    Assert.AreEqual(CriticalMass.Sim.Core.Cell.Void, MapGrid.CellAt(map, clouds.X + dx, clouds.Z + dz), "open sky under the clouds camera");
        }

        /// <summary>A look asked for by a flag this build does not know would be filmed as if it were on.</summary>
        [Test]
        public void EveryLookOfTheCamerasIsInThisBuild()
        {
            foreach ((string flag, string type) in WorldTour.LookFlags)
            {
                StringAssert.StartsWith("-", flag);
                if (flag == "-pillarMarks" || flag == "-ghostBlock") continue;   // may be missing: the run then says SKIPPED
                Assert.IsNotNull(typeof(WorldTour).Assembly.GetType(type), flag);
            }
        }

        [Test]
        public void TheTimingRowsAddOneSwitchAtATimeAndEndWhereTheyBegan()
        {
            List<(string label, WorldSwitch off)> rows = WorldTour.Rows();
            Assert.AreEqual(WorldSwitch.All, rows[0].off);
            Assert.AreEqual(rows[0].off, rows[rows.Count - 1].off, "drift row");
            Assert.AreEqual(WorldSwitch.None, rows[rows.Count - 2].off);
            Assert.AreEqual(WorldSwitch.None, rows[rows.Count - 3].off, "the last switch added turns everything on");
            for (int i = 1; i < rows.Count - 2; i++)
            {
                int added = (int)(rows[i - 1].off & ~rows[i].off);
                Assert.IsTrue(added != 0 && (added & (added - 1)) == 0, rows[i].label + " adds one switch");
            }
        }

        [Test]
        public void PercentilesAreNearestRank()
        {
            var s = Enumerable.Range(1, 100).Reverse().Select(i => (double)i).ToList();
            Assert.AreEqual(50, WorldTour.Percentile(s, .5));
            Assert.AreEqual(95, WorldTour.Percentile(s, .95));
            Assert.AreEqual(0, WorldTour.Percentile(new List<double>(), .5));
        }
    }
}
