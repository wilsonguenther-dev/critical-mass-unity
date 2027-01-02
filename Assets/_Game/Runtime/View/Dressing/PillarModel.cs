using System;
using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// The knock-down pillar, made by script (about 1,500 triangles; the kit's column has 126 and read as one more ruin). It has to
    /// say "push me" from above: a tall leaning stack of drums with a heavy broken head, standing on a neck chopped as thin as a
    /// felled tree's, two wooden wedges driven under it and cracks running up from the cut. Same height, same foot and same width as
    /// the column it replaces; picture only. Pure (no scene), so a test can count and measure it.
    /// </summary>
    public static class PillarModel
    {
        public const float Height = DecorationView.PillarHeight, Reach = 0.66f;
        const int Sides = 28;

        static readonly Color32 Stone = new Color32(190, 176, 146, 0), Light = new Color32(214, 202, 172, 0), Shade = new Color32(150, 137, 114, 0),
            Cut = new Color32(96, 88, 78, 0), Crack = new Color32(66, 60, 56, 0), Moss = new Color32(134, 168, 70, 0),
            Wood = new Color32(166, 106, 58, 0), WoodEnd = new Color32(214, 160, 96, 0);

        sealed class Maker
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<Color32> C = new List<Color32>();

            /// <summary>One flat triangle whose face looks away from 'inside'.</summary>
            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 inside, Color32 col)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.sqrMagnitude < 1e-10f) return;
                if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f) { Vector3 t = b; b = c; c = t; n = -n; }
                n.Normalize();
                V.Add(a); V.Add(b); V.Add(c);
                N.Add(n); N.Add(n); N.Add(n);
                C.Add(col); C.Add(col); C.Add(col);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside, Color32 col) { Tri(a, b, c, inside, col); Tri(a, c, d, inside, col); }
        }

        struct Ring { public float Y, R, Flute; public Color32 Col; }

        static Ring At(float y, float r, float flute, Color32 col) => new Ring { Y = y, R = r, Flute = flute, Col = col };

        /// <summary>A turned stone: rings bottom to top, every second corner pulled in by the flute, closed at both ends. The colour of
        /// a ring is the colour of the band above it.</summary>
        static void Turned(Maker m, Vector3 mid, float yaw, float lean, int sides, uint seed, float rough, params Ring[] rings)
        {
            Vector3 P(int k, int j)
            {
                Ring q = rings[k];
                double a = yaw + j * 2 * Math.PI / sides;
                double r = q.R - (j % 2 == 0 ? 0 : q.Flute) + (Hash(seed, (uint)(j % sides), (uint)(k / 2)) - 0.5) * rough;
                return mid + new Vector3((float)(Math.Cos(a) * r) + lean * q.Y, q.Y, (float)(Math.Sin(a) * r));
            }
            for (int k = 0; k + 1 < rings.Length; k++)
            {
                var inside = mid + new Vector3(lean * rings[k].Y, (rings[k].Y + rings[k + 1].Y) * 0.5f, 0f);
                for (int j = 0; j < sides; j++) m.Quad(P(k, j), P(k, (j + 1) % sides), P(k + 1, (j + 1) % sides), P(k + 1, j), inside, rings[k].Col);
            }
            int top = rings.Length - 1;
            Vector3 low = mid + new Vector3(lean * rings[0].Y, rings[0].Y, 0f), high = mid + new Vector3(lean * rings[top].Y, rings[top].Y, 0f), core = (low + high) * 0.5f;
            for (int j = 0; j < sides; j++)
            {
                m.Tri(low, P(0, j), P(0, (j + 1) % sides), core, rings[0].Col);
                m.Tri(high, P(top, j), P(top, (j + 1) % sides), core, rings[top].Col);
            }
        }

        static double Hash(uint a, uint b, uint c)
        {
            uint h = a * 2654435761u ^ (b + 1u) * 2246822519u ^ (c + 1u) * 3266489917u;
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            return h / 4294967296.0;
        }

        /// <summary>A wedge: a box whose far end runs out to an edge; from 'thick' end to 'thin' end.</summary>
        static void Wedge(Maker m, Vector3 thick, Vector3 thin, float width, float high)
        {
            Vector3 along = (thin - thick).normalized, side = Vector3.Cross(Vector3.up, along).normalized * (width * 0.5f), up = Vector3.up * high;
            Vector3 a = thick - side, b = thick + side, c = thin + side, d = thin - side, inside = (thick + thin) * 0.5f + up * 0.25f;
            m.Quad(a, b, b + up, a + up, inside, WoodEnd);
            m.Quad(a + up, b + up, c, d, inside, Wood);
            m.Quad(a, b, c, d, inside, Wood);
            m.Tri(a, a + up, d, inside, Wood);
            m.Tri(b, b + up, c, inside, Wood);
        }

        /// <summary>A crack: a dark strip zigzagging up the outside, thin at its far end, standing a hair off the stone.</summary>
        static void CrackUp(Maker m, double angle, float y0, float y1, float r, float lean, uint seed)
        {
            const int steps = 6;
            Vector3 Q(int k, float half)
            {
                float t = k / (float)steps, y = y0 + (y1 - y0) * t;
                double a = angle + (k % 2 == 0 ? -0.10 : 0.10) + (Hash(seed, (uint)k, 3u) - 0.5) * 0.22 + half * (1 - t * 0.85f);
                return new Vector3((float)(Math.Cos(a) * r) + lean * y, y, (float)(Math.Sin(a) * r));
            }
            for (int k = 0; k < steps; k++)
                m.Quad(Q(k, -0.09f), Q(k, 0.09f), Q(k + 1, 0.09f), Q(k + 1, -0.09f), new Vector3(lean * y0, (y0 + y1) * 0.5f, 0f), Crack);
        }

        /// <summary>weak: it wears the one sign of what can be broken instead of its own three dark cracks.</summary>
        public static CrownMesh.Shape Build(bool weak = false)
        {
            var m = new Maker();
            const float lean = 0.028f;
            // The foot: a chipped block, and the neck cut above it.
            Turned(m, Vector3.zero, 0.2f, 0f, 10, 11u, 0.05f, At(0f, 0.55f, 0f, Shade), At(0.05f, 0.57f, 0f, Stone), At(0.30f, 0.56f, 0f, Light), At(0.38f, 0.49f, 0f, Light));
            Turned(m, Vector3.zero, 0.0f, lean, 14, 12u, 0.05f, At(0.38f, 0.43f, 0f, Stone), At(0.56f, 0.41f, 0f, Cut), At(0.78f, 0.21f, 0f, Cut), At(0.86f, 0.21f, 0f, Cut), At(1.08f, 0.40f, 0f, Stone));
            Wedge(m, new Vector3(0.58f, 0.60f, 0.10f), new Vector3(0.16f, 0.74f, 0.04f), 0.17f, 0.20f);
            Wedge(m, new Vector3(-0.38f, 0.60f, -0.42f), new Vector3(-0.10f, 0.74f, -0.13f), 0.17f, 0.20f);
            // Three fluted drums, each a little off the one below.
            float y = 1.08f;
            float[] high = { 0.92f, 0.86f, 0.78f };
            Vector3[] off = { new Vector3(0f, 0f, 0f), new Vector3(0.05f, 0f, -0.045f), new Vector3(-0.05f, 0f, 0.04f) };
            for (int k = 0; k < 3; k++)
            {
                float a = y, b = y + high[k] - 0.05f;
                Turned(m, off[k], 0.35f * k, lean, Sides, (uint)(20 + k), 0.02f,
                       At(a, 0.38f, 0f, Shade), At(a + 0.05f, 0.42f, 0.07f, k == 1 ? Light : Stone), At(b - 0.05f, 0.41f, 0.07f, Shade), At(b, 0.37f, 0f, Shade));
                Turned(m, off[k], 0f, lean, 8, 40u, 0f, At(b, 0.33f, 0f, Cut), At(b + 0.05f, 0.33f, 0f, Cut));   // the open joint
                y += high[k];
            }
            // The head: too heavy for the neck, one corner gone, moss on top.
            Turned(m, new Vector3(-0.02f, 0f, 0.02f), 0.1f, lean, 12, 31u, 0.03f, At(y, 0.40f, 0f, Shade), At(y + 0.22f, 0.52f, 0f, Light), At(y + 0.30f, 0.52f, 0f, Stone));
            Turned(m, new Vector3(-0.03f, 0f, 0.02f), (float)(Math.PI / 4), lean, 8, 33u, 0.09f, At(y + 0.30f, 0.54f, 0f, Stone), At(y + 0.56f, 0.53f, 0f, Light), At(y + 0.62f, 0.47f, 0f, Light));
            Turned(m, new Vector3(-0.12f, 0f, 0.08f), 0.4f, lean, 7, 35u, 0.10f, At(y + 0.60f, 0.30f, 0f, Moss), At(Height, 0.22f, 0f, Moss));
            if (!weak)
            {
                CrackUp(m, 0.75, 1.02f, 2.55f, 0.425f, lean, 51u);
                CrackUp(m, -1.35, 1.02f, 2.10f, 0.425f, lean, 52u);
                CrackUp(m, 2.90, 1.02f, 2.35f, 0.425f, lean, 53u);
            }

            // The line's direction: the average of every face that meets at a point, so the hull has no gaps at hard edges.
            var sum = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 1000f), Mathf.RoundToInt(p.y * 1000f), Mathf.RoundToInt(p.z * 1000f));
            for (int i = 0; i < m.V.Count; i++) { Vector3Int k = Key(m.V[i]); sum.TryGetValue(k, out Vector3 s); sum[k] = s + m.N[i]; }
            var line = new Vector3[m.V.Count];
            var tri = new int[m.V.Count];
            for (int i = 0; i < line.Length; i++)
            {
                Vector3 s = sum[Key(m.V[i])];
                line[i] = s.sqrMagnitude > 1e-6f ? s.normalized : m.N[i];
                tri[i] = i;
            }
            if (weak)
            {
                Vector3[] v = m.V.ToArray();
                Color32[] c = m.C.ToArray();
                // its loose stones lie on the ground (FootStones): they do not fall with it
                WallDamage.WeakSign.Shape s = WallDamage.WeakSign.Make(v, tri, c, WeakSeed, 0f);
                T[] Join<T>(IList<T> a, List<T> b) { var j = new T[a.Count + b.Count]; a.CopyTo(j, 0); b.CopyTo(j, a.Count); return j; }
                return new CrownMesh.Shape { V = Join(v, s.V), N = Join(m.N, s.N), Line = Join(line, s.Line), C = Join(c, s.C), T = Join(tri, s.Tris.ConvertAll(i => i + tri.Length)) };
            }
            return new CrownMesh.Shape { V = m.V.ToArray(), N = m.N.ToArray(), Line = line, C = m.C.ToArray(), T = tri };
        }

        const int WeakSeed = 29;

        /// <summary>The loose stones at the pillar's foot.</summary>
        public static WallDamage.WeakSign.Shape FootStones()
        {
            CrownMesh.Shape p = Build();
            return WallDamage.WeakSign.FootOnly(p.V, p.T, p.C, WeakSeed, WallDamage.WeakSign.FootRoom);
        }

        static Mesh _foot;

        /// <summary>FootStones as the one mesh every pillar of the map shares.</summary>
        public static Mesh FootMesh
        {
            get
            {
                if (_foot != null) return _foot;
                WallDamage.WeakSign.Shape s = FootStones();
                _foot = new Mesh { name = "Pillar foot stones" };
                _foot.SetVertices(s.V);
                _foot.SetNormals(s.N);
                _foot.SetColors(s.C);
                _foot.SetUVs(0, new Vector2[s.V.Count]);
                _foot.SetUVs(2, new Vector3[s.V.Count]);
                _foot.SetUVs(3, s.Line);
                _foot.SetTriangles(s.Tris, 0);
                _foot.RecalculateBounds();
                return _foot;
            }
        }

        static Mesh _mesh;

        /// <summary>The one mesh every pillar of the map shares.</summary>
        public static Mesh Shared
        {
            get
            {
                if (_mesh != null) return _mesh;
                CrownMesh.Shape s = Build(Demo.WeakWalls.On);
                _mesh = new Mesh { name = "Pillar" };
                _mesh.SetVertices(s.V);
                _mesh.SetNormals(s.N);
                _mesh.SetColors(s.C);
                _mesh.SetUVs(0, new Vector2[s.V.Length]);
                _mesh.SetUVs(2, new Vector3[s.V.Length]);
                _mesh.SetUVs(3, s.Line);
                _mesh.SetTriangles(s.T, 0);
                _mesh.RecalculateBounds();
                return _mesh;
            }
        }
    }
}
