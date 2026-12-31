using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>World finish: the corruption island and the stain round the egg.</summary>
    public sealed class SpoiltGroundTests
    {
        static MapDef Map() => SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault());

        [Test]
        public void TheStainGrowsWithTheNumberAndStaysOnTheEggsIsland()
        {
            MapDef map = Map();
            Assert.AreEqual(Vector4.zero, SpoiltGround.Stain(map, 0f), "clean at 0");
            Vector4 half = SpoiltGround.Stain(map, 50f), full = SpoiltGround.Stain(map, 100f);
            Assert.AreEqual((float)map.Shrine.X, half.x, 1e-3f);
            Assert.AreEqual((float)-map.Shrine.Z, half.y, 1e-3f);
            Assert.That(half.z, Is.InRange(4.5f, 6f));
            Assert.Greater(full.z, half.z * 1.6f, "the last half is easy to see");
            float last = 0f;
            for (int n = 1; n <= 100; n++) { float r = SpoiltGround.Stain(map, n).z; Assert.Greater(r, last); last = r; }
        }

        [Test]
        public void TheSpoiltIslandCoversEveryCorruptionNodeAndNoOtherSource()
        {
            MapDef map = Map();
            Vector4 i = SpoiltGround.Island(map);
            float To(double x, double z) => Vector2.Distance(new Vector2(i.x, i.y), new Vector2((float)x, (float)-z));
            foreach (PointXZ p in map.CorruptionNodes) Assert.Less(To(p.X, p.Z), i.z - 2f);
            Assert.Greater(To(map.Hill.X, map.Hill.Z), i.z + 5f);
            Assert.Greater(To(map.Shrine.X, map.Shrine.Z), i.z + 5f);
            Assert.AreEqual(Vector4.zero, SpoiltGround.Island(new MapDef()));
        }
    }
}
