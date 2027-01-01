using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Maps;
using NUnit.Framework;
using UnityEngine;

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

        /// <summary>The real mesh: laying its parts logs no warning, and none of them shares an index with another. Other code of the game may set
        /// sub-mesh 0 by hand (the effects, whose mesh has no other), never a further one.</summary>
        [Test]
        public void NoTwoPartsOfAGroupShareAnIndex()
        {
            var v = new List<Vector3>();
            var tri = new List<int>();
            for (int i = 0; i < 9000; i++)
            {
                var at = new Vector3(i % 97 * 0.16f, i % 7, -(i % 89) * 0.18f);
                for (int k = 0; k < 3; k++) { tri.Add(v.Count); v.Add(at + new Vector3(k == 1 ? 0.2f : 0f, 0f, k == 2 ? 0.2f : 0f)); }
            }
            StoneCells cells = StoneCells.Sort(v, tri);
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt16 };
            try
            {
                mesh.SetVertices(v);
                mesh.SetTriangles(tri, 0, true);
                Bounds all = mesh.bounds;
                WorldView.LayParts(mesh, tri, cells);
                UnityEngine.TestTools.LogAssert.NoUnexpectedReceived();
                Assert.AreEqual(cells.Parts, mesh.subMeshCount);
                Assert.AreEqual(all, mesh.bounds);
                var parts = new List<(int, int)>();
                for (int i = 0; i < mesh.subMeshCount; i++) parts.Add(((int)mesh.GetIndexStart(i), (int)mesh.GetIndexCount(i)));
                CollectionAssert.AreEqual(cells.Layout(), parts);
                Assert.AreEqual((-1, -1), StoneCells.Shared(parts));
                CollectionAssert.AreEqual(tri, mesh.GetTriangles(0));
                var again = new List<int>();
                for (int i = 1; i < mesh.subMeshCount; i++) again.AddRange(mesh.GetTriangles(i));
                CollectionAssert.AreEqual(tri, again, "the leaves together are the whole");
            }
            finally { Object.DestroyImmediate(mesh); }
            foreach (string f in System.IO.Directory.GetFiles(System.IO.Path.Combine(Application.dataPath, "_Game/Runtime"), "*.cs", System.IO.SearchOption.AllDirectories))
                if (System.IO.Path.GetFileName(f) != "WorldView.cs") StringAssert.DoesNotMatch(@"\.SetSubMesh\((?!0,)", System.IO.File.ReadAllText(f), f);
        }
    }
}
