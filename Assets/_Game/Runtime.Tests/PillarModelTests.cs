using CriticalMass.Runtime.View.Dressing;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>World finish: the scripted knock-down pillar.</summary>
    public sealed class PillarModelTests
    {
        [Test]
        public void AboutFifteenHundredTrianglesInTheOldPillarsPlace()
        {
            CrownMesh.Shape s = PillarModel.Build();
            Assert.That(s.T.Length / 3, Is.InRange(1100, 1700));
            var b = new Bounds(s.V[0], Vector3.zero);
            foreach (Vector3 p in s.V) b.Encapsulate(p);
            Assert.AreEqual(0f, b.min.y, 1e-3f, "stands on its foot");
            Assert.AreEqual(PillarModel.Height, b.max.y, 1e-3f, "as tall as the column it replaces");
            Assert.LessOrEqual(Mathf.Max(b.max.x, -b.min.x, Mathf.Max(b.max.z, -b.min.z)), PillarModel.Reach + 1e-3f, "and no wider");
        }

        [Test]
        public void EveryFaceIsWoundTheWayItLooksAndCarriesALineDirection()
        {
            CrownMesh.Shape s = PillarModel.Build();
            for (int k = 0; k + 2 < s.T.Length; k += 3)
            {
                Vector3 a = s.V[s.T[k]], n = Vector3.Cross(s.V[s.T[k + 1]] - a, s.V[s.T[k + 2]] - a);
                Assert.Greater(Vector3.Dot(n, s.N[s.T[k]]), 0f);
            }
            foreach (Vector3 l in s.Line) Assert.AreEqual(1f, l.magnitude, 1e-2f);
        }

        /// <summary>The neck is the thin part: much thinner than the drums it carries. That is what says it can be pushed over.</summary>
        [Test]
        public void TheNeckIsCutThin()
        {
            float neck = 0f, drum = 0f;
            CrownMesh.Shape s = PillarModel.Build();
            for (int i = 0; i < s.V.Length; i++)
            {
                if (s.C[i].r - s.C[i].b > 60) continue;   // the wedges are wood
                Vector3 p = s.V[i];
                float r = new Vector2(p.x, p.z).magnitude;
                if (p.y > 0.7f && p.y < 0.9f) neck = Mathf.Max(neck, r);
                if (p.y > 1.5f && p.y < 3f) drum = Mathf.Max(drum, r);
            }
            Assert.Greater(neck, 0.1f);
            Assert.Less(neck, drum * 0.7f);
        }
    }
}
