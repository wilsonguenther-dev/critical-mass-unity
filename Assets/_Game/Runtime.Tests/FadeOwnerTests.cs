using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Maps;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>On the real map: every tree, crystal, bush and prop that the third-person view may take away has a number, and no two that stand
    /// apart share one; no stone, no wall, no ground and no bridge has any.</summary>
    public sealed class FadeOwnerTests
    {
        [Test]
        public void EveryPieceThatMayGoHasItsOwnNumberAndNoStoneHasOne()
        {
            WorldKitCatalog cat = WorldKitCatalog.Load();
            List<WorldPlacement> all = WorldDresser.Plan(SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault()), BasesFile.Load(), cat.Centroid, cat.Body).Placements;
            foreach (WorldPlacement p in all)
            {
                bool may = FadeOwner.Solid(p) && !StoneShape.Is(p);
                Assert.AreEqual(may, FadeOwner.Has(FadeOwner.Of(p)), p.Piece + " at " + p.SimX + ", " + p.SimZ);
                if (p.Surface) Assert.AreEqual(FadeOwner.None, FadeOwner.Of(p), p.Piece);
            }
            List<WorldPlacement> own = all.Where(p => FadeOwner.Has(FadeOwner.Of(p))).ToList();
            Assert.Greater(own.Count, 200);
            // a sign shares its post's number, so the two go together; things that stand apart never share one
            foreach (IGrouping<float, WorldPlacement> g in own.GroupBy(p => FadeOwner.Of(p)))
                foreach (WorldPlacement p in g)
                    Assert.Less(System.Math.Abs(p.SimX - g.First().SimX) + System.Math.Abs(p.SimZ - g.First().SimZ), 0.3, p.Piece + " and " + g.First().Piece);
        }
    }
}
