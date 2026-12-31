using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Maps;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>World finish: the marks painted into the ground (GroundMarks).</summary>
    public sealed class GroundMarksTests
    {
        static WorldPlan PlanNow() => WorldDresser.Plan(SkybreakBasinMap.BuildSkybreakBasin(GameConfig.CreateDefault()), BasesFile.Load(), WorldKitCatalog.Load().Centroid, WorldKitCatalog.Load().Body);

        [Test]
        public void EveryPuddleAndTheShrinesPoolIsPaintedAsWater()
        {
            WorldPlan plan = PlanNow();
            List<GroundMarks.Pool> pools = GroundMarks.Pools(plan);
            Assert.AreEqual(plan.Placements.Count(p => p.Piece == GroundMarks.Puddle) + 1, pools.Count);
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
