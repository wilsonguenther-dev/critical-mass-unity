using System;
using System.Collections.Generic;
using CriticalMass.Sim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View
{
    /// <summary>The ground on which a Builder is at home: every place within reach of the walls he stands by, as one flat shape with no
    /// part of it covered twice, so it can be tinted evenly. Pure.</summary>
    public static class HomeGround
    {
        /// <summary>One slice of the shape, sim units: from Z0 (X0..X1) to Z1 (X2..X3).</summary>
        public struct Strip { public float Z0, Z1, X0, X1, X2, X3; }

        /// <summary>Walls this near each other are one wall (cell middles; the corners of a row that bends).</summary>
        public const double Joined = 1.6;
        const int Slices = 20;

        /// <summary>The middles of his team's walls that count for him here, and of every wall that stands on with them.</summary>
        public static void Walls(World w, int id, double reach, List<Vector2> into)
        {
            into.Clear();
            Barricade[] bs = w.Barricades;
            TeamId team = w.Actors[id].Team;
            foreach (Barricade b in bs) if (b.Active && b.Team == team && Near(b, w.X[id], w.Z[id], reach)) into.Add(Middle(b));
            for (int k = 0; k < into.Count; k++)
                foreach (Barricade b in bs)
                    if (b.Active && b.Team == team && Near(b, into[k].x, into[k].y, Joined) && !into.Contains(Middle(b))) into.Add(Middle(b));
        }

        static Vector2 Middle(Barricade b) => new Vector2(b.Cx + 0.5f, b.Cz + 0.5f);

        static bool Near(Barricade b, double x, double z, double r)
        {
            double dx = b.Cx + 0.5 - x, dz = b.Cz + 0.5 - z;
            return dx * dx + dz * dz <= r * r;
        }

        static readonly List<Vector2> A = new List<Vector2>(), B = new List<Vector2>();

        /// <summary>The union of circles of this radius round the middles, sliced.</summary>
        public static void Shape(List<Vector2> middles, float radius, List<Strip> into)
        {
            into.Clear();
            if (middles.Count == 0) return;
            float lo = float.MaxValue, hi = float.MinValue, step = radius / Slices;
            foreach (Vector2 m in middles) { lo = Math.Min(lo, m.y - radius); hi = Math.Max(hi, m.y + radius); }
            int n = Mathf.CeilToInt((hi - lo) / step);
            for (int k = 0; k < n; k++)
            {
                float z0 = lo + k * step, z1 = Math.Min(hi, z0 + step);
                Cut(middles, radius, z0, A);
                Cut(middles, radius, z1, B);
                if (A.Count == 0 || A.Count != B.Count)
                {
                    Cut(middles, radius, 0.5f * (z0 + z1), A);
                    foreach (Vector2 a in A) into.Add(new Strip { Z0 = z0, Z1 = z1, X0 = a.x, X1 = a.y, X2 = a.x, X3 = a.y });
                }
                else for (int i = 0; i < A.Count; i++) into.Add(new Strip { Z0 = z0, Z1 = z1, X0 = A[i].x, X1 = A[i].y, X2 = B[i].x, X3 = B[i].y });
            }
        }

        /// <summary>Where the line at z runs inside the shape: pieces from x to y, left to right, none touching.</summary>
        static void Cut(List<Vector2> middles, float radius, float z, List<Vector2> into)
        {
            into.Clear();
            foreach (Vector2 m in middles)
            {
                float d = z - m.y, h2 = radius * radius - d * d;
                if (h2 <= 0f) continue;
                float h = Mathf.Sqrt(h2), a = m.x - h, b = m.x + h;
                for (int i = into.Count - 1; i >= 0; i--)
                {
                    if (into[i].y < a || into[i].x > b) continue;
                    a = Math.Min(a, into[i].x);
                    b = Math.Max(b, into[i].y);
                    into.RemoveAt(i);
                }
                int at = 0;
                while (at < into.Count && into[at].x < a) at++;
                into.Insert(at, new Vector2(a, b));
            }
        }
    }
}
