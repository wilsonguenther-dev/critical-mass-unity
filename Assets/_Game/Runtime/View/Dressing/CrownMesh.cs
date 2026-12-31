using System;
using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// World finish 5: fuller tree and bush crowns, grown at load from the kit's own models. Each big leaf lump becomes a rounded,
    /// slightly lumpy one with two or three smaller ones on its shoulders and little leaf points on the outline; tones run from
    /// deep green underneath to light green on top and darken where lumps meet. The result is squeezed into exactly the box today's
    /// crown fills, so a tree hides no more of the arena than before. Trunks, berries and other small parts are not touched.
    /// <para>Pure arithmetic and always the same for the same model (its own little random numbers), so it needs no new model files.</para>
    /// </summary>
    public static class CrownMesh
    {
        public enum Detail
        {
            /// <summary>About 350 to 900 triangles a tree or bush.</summary>
            Middle = 0,
            /// <summary>About 1,400 to 3,400 a tree.</summary>
            Full = 1,
        }

        /// <summary>A grown leaf mesh. Line = outline directions (zero on leaf points: they carry no ink).</summary>
        public sealed class Shape
        {
            public Vector3[] V, N, Line;
            public Color32[] C;
            public int[] T;
        }

        /// <summary>The tones, deep to light, in linear light; and the kit's leaf colour they were chosen against (#86BD4E).</summary>
        static readonly double[][] Tones = { Lin(74, 132, 58), Lin(112, 170, 68), Lin(158, 204, 86) };
        static readonly double[] KitLeaf = Lin(134, 189, 78);

        static double[] Lin(int r, int g, int b) => new[] { ToLinear(r / 255.0), ToLinear(g / 255.0), ToLinear(b / 255.0) };
        static double ToLinear(double c) => c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        static byte ToByte(double c)
        {
            c = Math.Max(0, Math.Min(1, c));
            return (byte)((c <= 0.0031308 ? c * 12.92 : 1.055 * Math.Pow(c, 1 / 2.4) - 0.055) * 255 + 0.5);
        }

        sealed class Rnd
        {
            uint _s;
            public Rnd(uint seed) { _s = seed * 2654435761u + 12345u; }
            public double Next() { _s ^= _s << 13; _s ^= _s >> 17; _s ^= _s << 5; return _s / 4294967296.0; }
            public double Range(double a, double b) => a + (b - a) * Next();
            public Vector3 Dir()
            {
                double z = Range(-1, 1), a = Range(0, 2 * Math.PI), r = Math.Sqrt(1 - z * z);
                return new Vector3((float)(r * Math.Cos(a)), (float)z, (float)(r * Math.Sin(a)));
            }
        }

        struct Lump { public Vector3 C, R; }

        /// <summary>Grows a crown from the leaf triangles of one kit mesh (y up); null when it has no leaf lump big enough.</summary>
        public static Shape Grow(Vector3[] v, Vector3[] n, Color32[] c, Vector3[] line, int[] tri, Detail detail)
        {
            if (v == null || tri == null || tri.Length < 12) return null;
            int[] part = Parts(v, tri, out int parts);
            var lo = new Vector3[parts];
            var hi = new Vector3[parts];
            for (int p = 0; p < parts; p++) { lo[p] = new Vector3(1e9f, 1e9f, 1e9f); hi[p] = new Vector3(-1e9f, -1e9f, -1e9f); }
            Vector3 allLo = new Vector3(1e9f, 1e9f, 1e9f), allHi = new Vector3(-1e9f, -1e9f, -1e9f);
            for (int t = 0; t < tri.Length; t++)
            {
                int p = part[t / 3];
                lo[p] = Min(lo[p], v[tri[t]]); hi[p] = Max(hi[p], v[tri[t]]);
            }
            // Leaves are the green lumps; the trunk and branches share the mesh and the material.
            var green = new int[parts];
            for (int t = 0; t < tri.Length; t++)
                if (c == null || c.Length <= tri[t] || c[tri[t]].g > c[tri[t]].r * 1.15f) green[part[t / 3]]++; else green[part[t / 3]]--;
            for (int p = 0; p < parts; p++)
                if (green[p] > 0) { allLo = Min(allLo, lo[p]); allHi = Max(allHi, hi[p]); }
            float all = Longest(allHi - allLo);
            var lumps = new List<Lump>();
            var grown = new bool[parts];
            Vector3 boxLo = new Vector3(1e9f, 1e9f, 1e9f), boxHi = new Vector3(-1e9f, -1e9f, -1e9f);
            for (int p = 0; p < parts; p++)
            {
                if (green[p] <= 0 || Longest(hi[p] - lo[p]) < 0.2f * all) continue;
                grown[p] = true;
                lumps.Add(new Lump { C = (lo[p] + hi[p]) * 0.5f, R = (hi[p] - lo[p]) * 0.5f });
                boxLo = Min(boxLo, lo[p]); boxHi = Max(boxHi, hi[p]);
            }
            if (lumps.Count == 0) return null;

            // The source's mean leaf colour keeps a species' own tone; its alpha is the shader's mask code.
            double[] mean = new double[3];
            byte alpha = 255;
            int seen = 0;
            for (int t = 0; t < tri.Length; t++)
            {
                if (!grown[part[t / 3]] || c == null || c.Length <= tri[t]) continue;
                Color32 k = c[tri[t]];
                mean[0] += ToLinear(k.r / 255.0); mean[1] += ToLinear(k.g / 255.0); mean[2] += ToLinear(k.b / 255.0);
                alpha = k.a; seen++;
            }
            for (int k = 0; k < 3; k++) mean[k] = seen == 0 ? 1 : mean[k] / seen / KitLeaf[k];

            bool full = detail == Detail.Full;
            var rnd = new Rnd(53);
            int big = lumps.Count;
            Vector3 middle = default;
            for (int i = 0; i < big; i++) middle += lumps[i].C * (1f / big);
            for (int i = 0; i < big; i++)
            for (int k = 0; k < (full ? 3 : 2); k++)
            {
                Vector3 d = rnd.Dir();
                d.y = Math.Abs(d.y) * 0.6f - 0.05f;
                Vector3 away = lumps[i].C - middle;
                d = Unit(Unit(d) * 0.8f + Unit(away) * 0.5f);
                Vector3 r = lumps[i].R;
                lumps.Add(new Lump { C = lumps[i].C + new Vector3(d.x * r.x, d.y * r.y, d.z * r.z) * 0.8f, R = r * (float)rnd.Range(0.44, 0.60) });
            }

            Vector3 cl = new Vector3(1e9f, 1e9f, 1e9f), ch = new Vector3(-1e9f, -1e9f, -1e9f);
            foreach (Lump l in lumps) { cl = Min(cl, l.C - l.R); ch = Max(ch, l.C + l.R); }
            Vector3 cc = (cl + ch) * 0.5f, cr = (ch - cl) * 0.5f;
            float size = (cr.x + cr.y + cr.z) / 3f;

            var V = new List<Vector3>(); var N = new List<Vector3>(); var L = new List<Vector3>(); var C = new List<Color32>(); var T = new List<int>();
            void Point(Vector3 p, Vector3 nn, Vector3 ink, double shade)
            {
                double h = Clamp01((p.y - cl.y) / Math.Max(ch.y - cl.y, 1e-4f)), s = Clamp01(h * 0.62 + nn.y * 0.36 + 0.10);
                double[] a = s < 0.5 ? Tones[0] : Tones[1], b = s < 0.5 ? Tones[1] : Tones[2];
                double f = s < 0.5 ? s * 2 : s * 2 - 1;
                V.Add(p); N.Add(nn); L.Add(ink);
                C.Add(new Color32(ToByte((a[0] + (b[0] - a[0]) * f) * shade * mean[0]), ToByte((a[1] + (b[1] - a[1]) * f) * shade * mean[1]), ToByte((a[2] + (b[2] - a[2]) * f) * shade * mean[2]), alpha));
            }

            for (int i = 0; i < lumps.Count; i++)
            {
                Sphere(i < big ? (full ? 2 : 1) : (full ? 1 : 0), out Vector3[] sv, out int[] st);
                Lump l = lumps[i];
                var wave = new Rnd((uint)(97 + i * 31));
                var wd = new Vector3[5]; var wp = new double[5];
                for (int k = 0; k < 5; k++) { wd[k] = wave.Dir(); wp[k] = wave.Range(0, 2 * Math.PI); }
                int at = V.Count;
                var inside = new bool[sv.Length];
                var near = new double[sv.Length];
                for (int j = 0; j < sv.Length; j++)
                {
                    Vector3 u = sv[j];
                    double w = 0;
                    for (int k = 0; k < 5; k++) w += Math.Sin(Vector3.Dot(u, wd[k]) * 2.3 * (1 + k * 0.45) + wp[k]) / (1 + k * 0.35);
                    float g = (float)(1.05 + 0.085 * w / 2.6);
                    Vector3 p = l.C + new Vector3(u.x * l.R.x, u.y * l.R.y, u.z * l.R.z) * g;
                    near[j] = 1;
                    for (int m = 0; m < lumps.Count; m++)
                    {
                        if (m == i) continue;
                        Vector3 q = p - lumps[m].C, o = lumps[m].R * 1.03f;
                        double d = new Vector3(q.x / o.x, q.y / o.y, q.z / o.z).magnitude;
                        if (d < 0.93) inside[j] = true;
                        near[j] = Math.Min(near[j], Clamp01((d - 0.93) / 0.42));
                    }
                    Vector3 nn = Unit(new Vector3(u.x / l.R.x, u.y / l.R.y, u.z / l.R.z));
                    Vector3 round = p - cc;
                    round = Unit(new Vector3(round.x / cr.x, round.y / cr.y, round.z / cr.z));
                    nn = Unit(nn * 0.72f + round * 0.28f);
                    Point(p, nn, nn, 0.52 + 0.48 * near[j]);
                }
                for (int k = 0; k < st.Length; k += 3)
                    if (!(inside[st[k]] && inside[st[k + 1]] && inside[st[k + 2]])) { T.Add(at + st[k]); T.Add(at + st[k + 1]); T.Add(at + st[k + 2]); }
                // Little three sided leaf points that break the outline: closed against the crown, so they never show a back.
                int leaves = (int)((full ? 46 : 16) * ((l.R.x + l.R.y + l.R.z) / 3f / size));
                for (int k = 0; k < leaves; k++)
                {
                    int j = (int)(wave.Next() * sv.Length);
                    Vector3 ax = wave.Dir();
                    double grow = wave.Range(0.8, 1.3);
                    if (inside[j] || near[j] < 0.5) continue;
                    Vector3 p = V[at + j], nj = N[at + j], t1 = Unit(Vector3.Cross(nj, ax)), b = Vector3.Cross(nj, t1);
                    float s = (float)(0.075 * size * grow) * (full ? 1f : 1.3f);
                    int z = V.Count;
                    Vector3 root = p - nj * (s * 0.25f), tip = p + nj * (s * 0.42f) + t1 * (s * 0.95f);
                    Point(root - t1 * (s * 0.75f), nj, default, 1.0);
                    Point(root + t1 * (s * 0.35f) + b * (s * 0.7f), nj, default, 1.0);
                    Point(root + t1 * (s * 0.35f) - b * (s * 0.7f), nj, default, 1.0);
                    Point(tip, nj, default, 1.12);
                    Face(T, V, z, z + 1, z + 3, p - nj * s); Face(T, V, z + 1, z + 2, z + 3, p - nj * s); Face(T, V, z + 2, z, z + 3, p - nj * s);
                }
            }

            // Exactly today's outer size.
            Vector3 gl = new Vector3(1e9f, 1e9f, 1e9f), gh = new Vector3(-1e9f, -1e9f, -1e9f);
            foreach (int t in T) { gl = Min(gl, V[t]); gh = Max(gh, V[t]); }
            Vector3 k1 = boxHi - boxLo, k2 = gh - gl;
            for (int i = 0; i < V.Count; i++)
                V[i] = new Vector3(boxLo.x + (V[i].x - gl.x) * k1.x / k2.x, boxLo.y + (V[i].y - gl.y) * k1.y / k2.y, boxLo.z + (V[i].z - gl.z) * k1.z / k2.z);

            // Whatever was too small to grow stays as it is.
            for (int t = 0; t < tri.Length; t++)
            {
                if (grown[part[t / 3]]) continue;
                int i = tri[t];
                T.Add(V.Count); V.Add(v[i]);
                Vector3 nn = n != null && n.Length > i ? n[i] : new Vector3(0, 1, 0);
                N.Add(nn); L.Add(line != null && line.Length > i ? line[i] : nn);
                C.Add(c != null && c.Length > i ? c[i] : new Color32(255, 255, 255, 255));
            }
            return new Shape { V = V.ToArray(), N = N.ToArray(), Line = L.ToArray(), C = C.ToArray(), T = T.ToArray() };
        }

        /// <summary>A triangle wound so that it faces away from a point behind it (Unity: clockwise seen from the front).</summary>
        static void Face(List<int> into, List<Vector3> v, int a, int b, int c, Vector3 behind)
        {
            bool ok = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), v[a] - behind) > 0;
            into.Add(a); into.Add(ok ? b : c); into.Add(ok ? c : b);
        }

        static readonly Dictionary<int, (Vector3[], int[])> Spheres = new Dictionary<int, (Vector3[], int[])>();

        /// <summary>A unit sphere from an icosahedron cut "cuts" times, faces wound outward.</summary>
        static void Sphere(int cuts, out Vector3[] v, out int[] t)
        {
            lock (Spheres)
            {
                if (!Spheres.TryGetValue(cuts, out var s))
                {
                    float g = (float)((1 + Math.Sqrt(5)) / 2);
                    var p = new List<Vector3>
                    {
                        Unit(new Vector3(-1, g, 0)), Unit(new Vector3(1, g, 0)), Unit(new Vector3(-1, -g, 0)), Unit(new Vector3(1, -g, 0)),
                        Unit(new Vector3(0, -1, g)), Unit(new Vector3(0, 1, g)), Unit(new Vector3(0, -1, -g)), Unit(new Vector3(0, 1, -g)),
                        Unit(new Vector3(g, 0, -1)), Unit(new Vector3(g, 0, 1)), Unit(new Vector3(-g, 0, -1)), Unit(new Vector3(-g, 0, 1)),
                    };
                    var f = new List<int> { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                        3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
                    for (int k = 0; k < cuts; k++)
                    {
                        var mid = new Dictionary<(int, int), int>();
                        int Mid(int a, int b)
                        {
                            var key = a < b ? (a, b) : (b, a);
                            if (mid.TryGetValue(key, out int m)) return m;
                            p.Add(Unit(p[a] + p[b]));
                            return mid[key] = p.Count - 1;
                        }
                        var next = new List<int>();
                        for (int i = 0; i < f.Count; i += 3)
                        {
                            int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                            next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                        }
                        f = next;
                    }
                    var wound = new List<int>();
                    for (int i = 0; i < f.Count; i += 3) Face(wound, p, f[i], f[i + 1], f[i + 2], default);
                    Spheres[cuts] = s = (p.ToArray(), wound.ToArray());
                }
                (v, t) = s;
            }
        }

        /// <summary>The connected lump each triangle belongs to (corners at the same place are the same corner).</summary>
        static int[] Parts(Vector3[] v, int[] tri, out int count)
        {
            var at = new Dictionary<(int, int, int), int>();
            var up = new List<int>();
            int Root(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
            var node = new int[tri.Length];
            for (int t = 0; t < tri.Length; t++)
            {
                Vector3 p = v[tri[t]];
                var key = ((int)Math.Round(p.x * 1000), (int)Math.Round(p.y * 1000), (int)Math.Round(p.z * 1000));
                if (!at.TryGetValue(key, out int k)) { at[key] = k = up.Count; up.Add(k); }
                node[t] = k;
            }
            for (int t = 0; t < tri.Length; t += 3) { up[Root(node[t + 1])] = Root(node[t]); up[Root(node[t + 2])] = Root(node[t]); }
            var id = new Dictionary<int, int>();
            var part = new int[tri.Length / 3];
            for (int t = 0; t < part.Length; t++)
            {
                int r = Root(node[t * 3]);
                if (!id.TryGetValue(r, out int k)) id[r] = k = id.Count;
                part[t] = k;
            }
            count = id.Count;
            return part;
        }

        static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static float Longest(Vector3 a) => Math.Max(a.x, Math.Max(a.y, a.z));
        static Vector3 Min(Vector3 a, Vector3 b) => new Vector3(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z));
        static Vector3 Max(Vector3 a, Vector3 b) => new Vector3(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z));
        static Vector3 Unit(Vector3 a) { float m = a.magnitude; return m > 1e-6f ? a * (1f / m) : default; }
    }
}
