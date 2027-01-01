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

        [Test]
        public void APieceOfSeveralBoxesGoesAsOneAndStoneNeverDoes()
        {
            StoneGhost.SetPlainForTests(false);
            PieceGhost.Begin();
            PieceGhost.Add(new SeeThroughCylinder { X = 1, Z = 2, R = 1, Y1 = 2, Owner = 4004 }, 0.3f);
            PieceGhost.Add(new SeeThroughCylinder { X = 2, Z = 2, R = 1, Y1 = 4, Owner = 4004 }, 0.8f);
            PieceGhost.Add(new SeeThroughCylinder { X = 2, Z = 2, R = 1, Y1 = 4, Owner = FadeOwner.None }, 1f);
            PieceGhost.Add(new SeeThroughCylinder { X = 2, Z = 2, R = 1, Y1 = 4, Owner = FadeOwner.Grove }, 1f);
            Assert.AreEqual(1, PieceGhost.Count);
            Assert.AreEqual(0.8f, PieceGhost.Share(4004), 1e-5f);
            Assert.AreEqual(0f, PieceGhost.Share(4008));
            for (int i = 0; i < 40; i++) PieceGhost.Add(new SeeThroughCylinder { R = 1, Y1 = 1, Owner = 8000 + 4 * i }, 1f);
            Assert.AreEqual(PieceGhost.Most, PieceGhost.Count);
            PieceGhost.Off();
            StoneGhost.SetPlainForTests(true);
            PieceGhost.Begin();
            PieceGhost.Add(new SeeThroughCylinder { R = 1, Y1 = 1, Owner = 4004 }, 0.4f);
            Assert.AreEqual(0, PieceGhost.Count, "the lowest pictures: still there");
            PieceGhost.Add(new SeeThroughCylinder { R = 1, Y1 = 1, Owner = 4004 }, 0.9f);
            Assert.AreEqual(1, PieceGhost.Count, "gone at once");
            PieceGhost.Off();
            StoneGhost.SetPlainForTests(null);
            Assert.AreEqual(0f, PieceGhost.Share(4004), "another view: everything is there again");
        }
    }
}
