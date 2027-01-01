using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>World finish: the marks painted into the ground (GroundMarks).</summary>
    public sealed class GroundMarksTests
    {
        static WorldPlan PlanNow() => WorldDresser.Plan(SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault()), BasesFile.Load(), WorldKitCatalog.Load().Centroid, WorldKitCatalog.Load().Body);

        [TearDown]
        public void Reset() => WorldPolish2.ResetForTests();

        [Test]
        public void EveryPuddleAndTheShrinesPoolIsPaintedAsWater([Values] bool polish)
        {
            WorldPolish2.Set(polish);
            WorldPlan plan = PlanNow();
            List<GroundMarks.Pool> pools = GroundMarks.Pools(plan);
            WorldPolish2.Set(false);
            List<GroundMarks.Pool> all = GroundMarks.Pools(plan);
            WorldPolish2.Set(polish);
            Assert.AreEqual(plan.Placements.Count(p => p.Piece == GroundMarks.Puddle) + 1, all.Count, "every puddle there is (today's map has none) and the shrine's pool");
            Assert.AreEqual(1, pools.Count(p => p.HalfLong <= p.HalfShort * 1.05f), "the shrine's round pool is always there");
            foreach (GroundMarks.Pool p in all)
                if (!pools.Any(o => o.X == p.X && o.Z == p.Z))
                {
                    Assert.IsTrue(polish, "only the polish leaves one out");
                    Assert.Less(WorldDresser.PathDist(plan, p.X, p.Z), WorldPolish2.LaneHalf + p.HalfLong * 1.2f, "and only where a lane runs");
                }
            int cols = plan.Width * ContactShade.TexelsPerUnit, rows = plan.Height * ContactShade.TexelsPerUnit;
            byte[] px = GroundMarks.Compute(plan, null, cols, rows, true), dry = GroundMarks.Compute(plan, null, cols, rows, false);
            int At(byte[] b, float x, float z) => b[((int)(z * ContactShade.TexelsPerUnit) * cols + (int)(x * ContactShade.TexelsPerUnit)) * 4 + 1];
            foreach (GroundMarks.Pool p in pools)
            {
                Assert.Greater(At(px, p.X, p.Z), 150, "deep in the middle");
                Assert.Less(At(px, p.X + p.AlongX * (p.HalfLong + 0.6f), p.Z + p.AlongZ * (p.HalfLong + 0.6f)), 90, "dry past the shore");
                Assert.AreEqual(0, At(dry, p.X, p.Z), "nothing with the switch off");
            }
        }

        /// <summary>The old disc and ring leave the shrine model; its paving, arch and little waterfall stay.</summary>
        /// <summary>Digs, blocks and walls through a match: the kept map is always the one made from nothing, a dug pit changes nothing,
        /// and a block changes only its surroundings.</summary>
        [Test]
        public void TheKeptMapFollowsDigsAndBlocksAndOnlyWhereTheyAre()
        {
            MapDef map = SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault());
            WorldPlan plan = PlanNow();
            byte[] cells = (byte[])map.Cells.Clone();
            var lift = new sbyte[cells.Length];
            System.Func<string, Vector3[]> foot = WorldKitCatalog.Load().Foot;
            foreach (string piece in plan.Placements.Select(p => p.Piece).Distinct()) foot(piece);   // read the models before anything is measured
            int cols = plan.Width * ContactShade.TexelsPerUnit, rows = plan.Height * ContactShade.TexelsPerUnit;
            var kept = new GroundMap();
            Assert.IsTrue(kept.Update(plan, cells, lift, map.Height01, foot, true, true), "the first map");
            Assert.IsFalse(kept.Update(plan, cells, lift, map.Height01, foot, true, true), "nothing changed, nothing to upload");
            int hill = (int)map.Hill.Z * map.Width + (int)map.Hill.X;
            lift[hill] = -1;
            Assert.IsFalse(kept.Update(plan, cells, lift, map.Height01, foot, true, true), "a pit has no seam: nothing to upload");

            var seam = new ContactShade();
            seam.Refresh(plan, cells, lift, map.Height01, foot, out _);
            lift[hill] = 1;
            Assert.IsTrue(seam.Refresh(plan, cells, lift, map.Height01, foot, out RectInt r));
            Assert.LessOrEqual(r.width * r.height, 100, "one block: its cell and the softened edge round it");

            var rnd = new System.Random(7);
            for (int step = 0; step < 25; step++)
            {
                for (int k = 0; k < 4; k++)
                {
                    int i = rnd.Next(cells.Length);
                    if (cells[i] == Cell.Void) continue;
                    if (rnd.Next(2) == 0) lift[i] = (sbyte)rnd.Next(-2, 3);
                    else cells[i] = rnd.Next(2) == 0 ? Cell.Barricade : Cell.Floor;
                }
                kept.Update(plan, cells, lift, map.Height01, foot, true, true);
                CollectionAssert.AreEqual(GroundMarks.Compute(plan, new ContactShade().Compute(plan, cells, lift, map.Height01, foot), cols, rows, true), kept.Pixels, "after step " + step);
            }
        }

        [Test]
        public void OnlyTheFlatPoolLeavesTheShrineModel()
        {
            Mesh m = WorldKitCatalog.Load().Find(GroundMarks.Shrine).GetComponentInChildren<MeshFilter>(true).sharedMesh;
            Vector3[] v = m.vertices;
            int[] t = m.triangles;
            int gone = 0;
            for (int k = 0; k + 2 < t.Length; k += 3) if (GroundMarks.IsOldPool(v[t[k]], v[t[k + 1]], v[t[k + 2]])) gone++;
            Assert.That(gone, Is.InRange(150, 230), "62 for the disc and 128 for the ring");
        }
    }
}
