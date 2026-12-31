using System;
using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// World finish: trees and bushes with leaves, grown at load from the kit's own models (five or six smooth green balls on a stick).
    /// Each ball becomes a clump of ragged leaf sprays, five or six pointed leaves on one stem, laid over a dark inner lump, so the edge
    /// is broken, the top is light, the underside dark, and between the clumps the branches show. The trunk is new too: flat planes of
    /// bark, a flare and roots that lie on the ground. Three shapes a kind. The crown is squeezed inside the box the kit's own crown
    /// fills, its foot lifted off the ground, so a tree hides no more of the arena than before.
    /// <para>Pure arithmetic and always the same for the same model and shape (its own little random numbers): no new model files.</para>
    /// </summary>
    public static class CrownMesh
    {
        public enum Detail
        {
            /// <summary>About 500 to 2,300 triangles a tree or bush (Medium).</summary>
            Middle = 0,
            /// <summary>About 1,300 to 4,200 (High).</summary>
            Full = 1,
            /// <summary>About 260 to 1,200 (Low).</summary>
            Light = 2,
        }

        /// <summary>Different shapes of one kind of tree.</summary>
        public const int Shapes = 3;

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

        static readonly Vector3 Up = new Vector3(0, 1, 0);

        /// <summary>The mesh being made: flat-coloured points, wound faces.</summary>
        sealed class Made
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(), L = new List<Vector3>();
            public readonly List<Color32> C = new List<Color32>();
            public readonly List<int> T = new List<int>();

            public int Add(Vector3 v, Vector3 n, Vector3 line, Color32 c) { V.Add(v); N.Add(n); L.Add(line); C.Add(c); return V.Count - 1; }

            /// <summary>One flat plane that looks away from 'behind'.</summary>
            public void Plane(Vector3 a, Vector3 b, Vector3 c, Vector3 behind, Color32 col, Vector3 la, Vector3 lb, Vector3 lc)
            {
                Vector3 n = Unit(Vector3.Cross(b - a, c - a));
                if (n.sqrMagnitude < 0.5f) return;
                if (Vector3.Dot(n, (a + b + c) * (1f / 3f) - behind) < 0) n = n * -1f;
                int i = Add(a, n, la, col); Add(b, n, lb, col); Add(c, n, lc, col);
                Face(T, V, i, i + 1, i + 2, a - n);
            }

            /// <summary>A round-ish limb along a path, every side a plane of its own; tones alternate from plane to plane.</summary>
            public void Limb(Vector3[] path, float[] r, int sides, Rnd rnd, Color32 dark, Color32 light, float[] flare)
            {
                var ring = new Vector3[path.Length, sides];
                var tone = new double[sides];
                for (int j = 0; j < sides; j++) tone[j] = rnd.Next();
                double turn = rnd.Range(0, 6.28);
                for (int i = 0; i < path.Length; i++)
                {
                    Vector3 along = Unit(path[Math.Min(i + 1, path.Length - 1)] - path[Math.Max(i - 1, 0)]);
                    Vector3 x = Unit(Vector3.Cross(along, Math.Abs(along.y) > 0.8f ? new Vector3(1, 0, 0) : Up)), z = Vector3.Cross(x, along);
                    for (int j = 0; j < sides; j++)
                    {
                        double a = turn + j * 2 * Math.PI / sides;
                        float q = r[i] * (flare != null && j % 2 == 0 ? flare[i] : 1f);
                        ring[i, j] = path[i] + x * (float)(Math.Cos(a) * q) + z * (float)(Math.Sin(a) * q);
                    }
                }
                for (int i = 0; i + 1 < path.Length; i++)
                    for (int j = 0; j < sides; j++)
                    {
                        int k = (j + 1) % sides;
                        Vector3 mid = (path[i] + path[i + 1]) * 0.5f;
                        Color32 col = Mix(dark, light, Clamp01(tone[j] * 0.75 + (i % 2) * 0.2));
                        Vector3 a = ring[i, j], b = ring[i, k], c = ring[i + 1, k], d = ring[i + 1, j];
                        Vector3 la = Unit(a - path[i]), lb = Unit(b - path[i]), lc = Unit(c - path[i + 1]), ld = Unit(d - path[i + 1]);
                        Plane(a, b, c, mid, col, la, lb, lc);
                        Plane(a, c, d, mid, col, la, lc, ld);
                    }
            }
        }

        static Color32 Mix(Color32 a, Color32 b, double f) => new Color32((byte)(a.r + (b.r - a.r) * f), (byte)(a.g + (b.g - a.g) * f), (byte)(a.b + (b.b - a.b) * f), a.a);

        /// <summary>Grows a tree or bush from one kit mesh (y up); null when it has no leaf lump big enough. shape: 0 to Shapes - 1.
        /// cone: a pine, whose sprays hang in tiers.</summary>
        public static Shape Grow(Vector3[] v, Vector3[] n, Color32[] c, Vector3[] line, int[] tri, Detail detail, int shape = 0, bool cone = false)
        {
            if (v == null || tri == null || tri.Length < 12) return null;
            int[] part = Parts(v, tri, out int parts);
            var lo = new Vector3[parts];
            var hi = new Vector3[parts];
            var far = new Vector3(1e9f, 1e9f, 1e9f);
            for (int p = 0; p < parts; p++) { lo[p] = far; hi[p] = far * -1f; }
            Vector3 allLo = far, allHi = far * -1f;
            // Leaves are the green lumps, bark is brown; berries and the like are neither and stay as they are.
            var green = new int[parts];
            var brown = new int[parts];
            for (int t = 0; t < tri.Length; t++)
            {
                int p = part[t / 3], i = tri[t];
                lo[p] = Min(lo[p], v[i]); hi[p] = Max(hi[p], v[i]);
                bool leaf = c == null || c.Length <= i || c[i].g > c[i].r * 1.15f;
                green[p] += leaf ? 1 : -1;
                if (!leaf && c[i].r > c[i].b) brown[p]++;
            }
            for (int p = 0; p < parts; p++)
                if (green[p] > 0) { allLo = Min(allLo, lo[p]); allHi = Max(allHi, hi[p]); }
            float all = Longest(allHi - allLo);
            var lumps = new List<Lump>();
            var grown = new bool[parts];
            Vector3 boxLo = far, boxHi = far * -1f, barkLo = far, barkHi = far * -1f;
            for (int p = 0; p < parts; p++)
            {
                if (brown[p] > 0 && green[p] <= 0) { grown[p] = true; barkLo = Min(barkLo, lo[p]); barkHi = Max(barkHi, hi[p]); continue; }
                if (green[p] <= 0 || Longest(hi[p] - lo[p]) < 0.2f * all) continue;
                grown[p] = true;
                lumps.Add(new Lump { C = (lo[p] + hi[p]) * 0.5f, R = (hi[p] - lo[p]) * 0.5f });
                boxLo = Min(boxLo, lo[p]); boxHi = Max(boxHi, hi[p]);
            }
            if (lumps.Count == 0) return null;
            bool trunk = barkHi.y > barkLo.y;

            // The source's mean leaf colour keeps a species' own tone; its alpha is the shader's mask code. The foot of the trunk is
            // the middle of its lowest points.
            double[] mean = new double[3];
            byte alpha = 255, barkAlpha = 0;
            int seen = 0, feet = 0;
            Vector3 foot = default;
            float girth = 0;
            for (int t = 0; t < tri.Length; t++)
            {
                int p = part[t / 3], i = tri[t];
                if (!grown[p] || c == null || c.Length <= i) continue;
                Color32 k = c[i];
                if (green[p] <= 0)
                {
                    barkAlpha = k.a;
                    if (v[i].y < barkLo.y + (barkHi.y - barkLo.y) * 0.5f) { foot += v[i]; feet++; }
                    continue;
                }
                mean[0] += ToLinear(k.r / 255.0); mean[1] += ToLinear(k.g / 255.0); mean[2] += ToLinear(k.b / 255.0);
                alpha = k.a; seen++;
            }
            for (int k = 0; k < 3; k++) mean[k] = seen == 0 ? 1 : mean[k] / seen / KitLeaf[k];
            if (feet > 0) foot *= 1f / feet;
            foot.y = barkLo.y;
            girth = Math.Max(0.09f, all * 0.058f);

            bool full = detail == Detail.Full, light = detail == Detail.Light;
            var rnd = new Rnd((uint)(53 + shape * 17));
            var made = new Made();
            int big = lumps.Count;
            Vector3 middle = (boxLo + boxHi) * 0.5f, half = (boxHi - boxLo) * 0.5f;

            // Another shape of the same kind: the lumps turned about the trunk or mirrored, some bigger, some smaller, one lifted.
            for (int i = 0; i < big && !cone; i++)
            {
                Lump l = lumps[i];
                Vector3 d = l.C - middle;
                if (shape == 1) d = new Vector3(-d.z * half.x / Math.Max(half.z, 1e-3f), d.y * 0.9f, d.x * half.z / Math.Max(half.x, 1e-3f));
                if (shape == 2) d = new Vector3(-d.x, d.y * 1.1f, d.z * 0.8f);
                float size = shape == 0 ? 0.86f : (float)rnd.Range(0.68, 1.0);
                lumps[i] = new Lump { C = middle + d, R = l.R * size };
            }

            Vector3 cl = far, ch = far * -1f;
            foreach (Lump l in lumps) { cl = Min(cl, l.C - l.R); ch = Max(ch, l.C + l.R); }
            Color32 Tone(double h, double facing, double shade)
            {
                double s = Clamp01(h * 0.42 + facing * 0.62 + 0.10);
                double[] a = s < 0.5 ? Tones[0] : Tones[1], b = s < 0.5 ? Tones[1] : Tones[2];
                double f = s < 0.5 ? s * 2 : s * 2 - 1;
                return new Color32(ToByte((a[0] + (b[0] - a[0]) * f) * shade * mean[0]), ToByte((a[1] + (b[1] - a[1]) * f) * shade * mean[1]), ToByte((a[2] + (b[2] - a[2]) * f) * shade * mean[2]), alpha);
            }
            double High(Vector3 p) => Clamp01((p.y - cl.y) / Math.Max(ch.y - cl.y, 1e-4f));

            // One spray: pointed leaves round a stem, the stem darker than the points, so every cluster has its own drawing. One flat
            // direction for the whole spray: the light bands then break along the leaves and not across them.
            void Spray(Vector3 at, Vector3 outward, Vector3 lit, float size, int leaves, float droop, double shade)
            {
                Vector3 ax = Unit(Vector3.Cross(outward, rnd.Dir()));
                if (ax.sqrMagnitude < 0.5f) ax = Unit(Vector3.Cross(outward, new Vector3(1, 0, 0)));
                Vector3 ay = Vector3.Cross(outward, ax);
                double h = High(at), turn = rnd.Range(0, 6.28);
                lit = Unit(lit + rnd.Dir() * 0.14f);
                int mid = made.Add(at + outward * (size * 0.16f), lit, outward, Tone(h, lit.y - 0.10, shade * 0.93));
                int first = made.V.Count;
                for (int k = 0; k < leaves * 2; k++)
                {
                    bool tip = k % 2 == 0;
                    double a = turn + k * Math.PI / leaves + rnd.Range(-0.12, 0.12);
                    float r = size * (tip ? (float)rnd.Range(0.85, 1.2) : 0.64f);
                    Vector3 p = at + ax * (float)(Math.Cos(a) * r) + ay * (float)(Math.Sin(a) * r) - outward * (tip ? size * droop : 0f);
                    made.Add(p, lit, outward, Tone(h, lit.y + (tip ? 0.06 : -0.04), shade * (tip ? 1.06 : 0.98)));
                }
                for (int k = 0; k < leaves * 2; k++) Face(made.T, made.V, mid, first + k, first + (k + 1) % (leaves * 2), at - outward * size);
            }

            // Sprays laid evenly over a unit ball (a golden spiral), or over the tiers of a pine.
            int petals = light ? 4 : full ? 6 : 5;
            if (cone)
            {
                int tiers = light ? 5 : 6;
                for (int k = 0; k < tiers; k++)
                {
                    float h = k / (float)tiers, r = (1f - h) * 0.92f + 0.05f;
                    var at = new Vector3(middle.x, boxLo.y + (boxHi.y - boxLo.y) * (h * 0.92f + 0.09f), middle.z);
                    int count = Math.Max(3, (int)Math.Round((light ? 7 : full ? 15 : 10) * r));
                    double turn = rnd.Range(0, 6.28);
                    for (int j = 0; j < count; j++)
                    {
                        double a = turn + j * 2 * Math.PI / count + rnd.Range(-0.15, 0.15);
                        var side = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a));
                        Vector3 outward = Unit(side * 0.75f + Up * 0.62f);
                        float s = half.x * r * (light ? 0.62f : full ? 0.40f : 0.50f) * (float)rnd.Range(0.9, 1.15);
                        Spray(at + new Vector3(side.x * half.x, 0, side.z * half.z) * (r * 0.62f), outward, Unit(side * 0.8f + Up * 0.5f), s, petals, 0.45f, 0.98 + 0.22 * (j % 2));
                        if (full) Spray(at + new Vector3(side.x * half.x, half.y * 0.09f, side.z * half.z) * (r * 0.34f), Unit(side * 0.5f + Up), Unit(side * 0.5f + Up * 0.7f), s * 0.8f, petals, 0.35f, 1.0);
                    }
                }
                Spray(new Vector3(middle.x, boxHi.y - half.y * 0.04f, middle.z), Up, Unit(Up * 0.5f + new Vector3(0.6f, 0, 0.4f)), half.x * 0.15f, petals, 1.6f, 1.0);
                // The dark inside.
                const int around = 7;
                Color32 deep = Tone(0, 0, 0.55);
                var tip = new Vector3(middle.x, boxHi.y - half.y * 0.12f, middle.z);
                for (int j = 0; j < around; j++)
                {
                    double a = j * 2 * Math.PI / around, b = (j + 1) * 2 * Math.PI / around;
                    Vector3 p = new Vector3(middle.x + (float)Math.Cos(a) * half.x * 0.62f, boxLo.y + half.y * 0.10f, middle.z + (float)Math.Sin(a) * half.z * 0.62f);
                    Vector3 q = new Vector3(middle.x + (float)Math.Cos(b) * half.x * 0.62f, boxLo.y + half.y * 0.10f, middle.z + (float)Math.Sin(b) * half.z * 0.62f);
                    made.Plane(p, q, tip, middle, deep, default, default, default);
                    made.Plane(p, q, new Vector3(middle.x, boxLo.y + half.y * 0.25f, middle.z), middle, deep, default, default, default);
                }
            }
            else
            {
                // Smaller clumps on the shoulders of the big ones break the outline once more.
                int extra = light ? 1 : 2;
                for (int i = 0; i < big; i++)
                for (int k = 0; k < extra; k++)
                {
                    Vector3 d = rnd.Dir();
                    d.y = Math.Abs(d.y) * 0.7f;
                    d = Unit(Unit(d) * 0.8f + Unit(lumps[i].C - middle) * 0.6f);
                    Vector3 r = lumps[i].R;
                    lumps.Add(new Lump { C = lumps[i].C + new Vector3(d.x * r.x, d.y * r.y, d.z * r.z) * 0.85f, R = r * (float)rnd.Range(0.40, 0.55) });
                }
                for (int i = 0; i < lumps.Count; i++)
                {
                    Lump l = lumps[i];
                    bool Inside(Vector3 p, float grow)
                    {
                        for (int m = 0; m < lumps.Count; m++)
                        {
                            if (m == i) continue;
                            Vector3 q = p - lumps[m].C, o = lumps[m].R * grow;
                            if (new Vector3(q.x / o.x, q.y / o.y, q.z / o.z).sqrMagnitude < 1f) return true;
                        }
                        return false;
                    }
                    float mean3 = (l.R.x + l.R.y + l.R.z) / 3f;
                    if (i < big || full)
                    {
                        Sphere(0, out Vector3[] sv, out int[] st);
                        int at = made.V.Count;
                        foreach (Vector3 u in sv)
                            made.Add(l.C + new Vector3(u.x * l.R.x, u.y * l.R.y, u.z * l.R.z) * 0.80f, u, default, Tone(High(l.C) * 0.5, u.y * 0.4, 0.62));
                        foreach (int t in st) made.T.Add(at + t);
                    }
                    int count = (int)((i < big ? (light ? 12 : full ? 27 : 18) : (light ? 4 : full ? 9 : 6)) * Clamp01(0.45 + big * 0.11));
                    if (big <= 3) count = (int)(count * (light ? 0.9 : 1.25));
                    float size = mean3 * (float)((light ? 2.15 : 2.3) / Math.Sqrt(Math.Max(1, count)));
                    double start = rnd.Range(0, 6.28);
                    for (int k = 0; k < count; k++)
                    {
                        double y = 1 - (k + 0.5) * 1.62 / count, a = start + k * 2.39996, q = Math.Sqrt(Math.Max(0, 1 - y * y));   // to 0.62 below the middle: the underside stays open
                        Vector3 u = Unit(new Vector3((float)(Math.Cos(a) * q), (float)y, (float)(Math.Sin(a) * q)) + rnd.Dir() * 0.14f);
                        Vector3 p = l.C + new Vector3(u.x * l.R.x, u.y * l.R.y, u.z * l.R.z) * (float)rnd.Range(0.88, 1.02);
                        if (Inside(p, 0.86f)) continue;
                        Vector3 outward = Unit(new Vector3(u.x / l.R.x, u.y / l.R.y, u.z / l.R.z)), round = p - middle;
                        round = Unit(new Vector3(round.x / half.x, round.y / half.y, round.z / half.z));
                        double shade = (Inside(p, 1.18f) ? 0.74 : 0.98) * rnd.Range(0.93, 1.07) * (0.50 + 0.66 * Clamp01(u.y * 0.75 + 0.42));   // each clump light on top, dark below
                        Spray(p, Unit(outward * 0.62f + Up * 0.52f), Unit(outward * 0.8f + round * 0.2f), size * (float)rnd.Range(0.85, 1.2), petals, 0.30f, shade);
                    }
                }
            }

            // Never wider or higher than today's.
            Vector3 gl = far, gh = far * -1f;
            foreach (int t in made.T) { gl = Min(gl, made.V[t]); gh = Max(gh, made.V[t]); }
            // The kit's crowns sit almost on the ground: lifted a little, so that the trunk and its roots show from the match camera.
            if (trunk && !cone) boxLo.y = Math.Max(boxLo.y, foot.y + (boxHi.y - foot.y) * 0.34f);
            Vector3 k1 = boxHi - boxLo, k2 = gh - gl;
            Vector3 Fit(Vector3 p) => new Vector3(boxLo.x + (p.x - gl.x) * k1.x / k2.x, boxLo.y + (p.y - gl.y) * k1.y / k2.y, boxLo.z + (p.z - gl.z) * k1.z / k2.z);
            for (int i = 0; i < made.V.Count; i++) made.V[i] = Fit(made.V[i]);

            if (trunk)
            {
                Color32 dark = new Color32(84, 58, 42, barkAlpha), pale = new Color32(158, 118, 84, barkAlpha);
                float crownLow = Math.Max(boxLo.y, foot.y + 0.3f), top = cone ? boxLo.y + half.y * 0.4f : boxLo.y + (boxHi.y - boxLo.y) * 0.30f, tall = Math.Max(0.4f, top - foot.y);
                Vector3 lean = new Vector3((float)rnd.Range(-0.10, 0.10), 0, (float)rnd.Range(-0.10, 0.10)) * tall;
                Vector3 head = foot + new Vector3((middle.x - foot.x) * 0.35f, tall, (middle.z - foot.z) * 0.35f);
                made.Limb(new[] { foot, foot + Up * (tall * 0.14f), foot + lean + Up * (tall * 0.5f), head }, new[] { girth * 1.35f, girth * 1.05f, girth * 0.88f, girth * 0.72f },
                          light ? 5 : 7, rnd, dark, pale, new[] { 1.45f, 1.12f, 1.05f, 1f });
                // Roots that lie on the ground and go into it.
                int roots = light ? 3 : full ? 5 : 4;
                double turn = rnd.Range(0, 6.28);
                for (int k = 0; k < roots; k++)
                {
                    double a = turn + k * 2 * Math.PI / roots + rnd.Range(-0.35, 0.35);
                    var d = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a));
                    var side = new Vector3(-d.z, 0, d.x) * (girth * (float)rnd.Range(-0.7, 0.7));
                    float reach = girth * (float)rnd.Range(2.6, 3.6);
                    float ground = Math.Max(foot.y, 0f);
                    made.Limb(new[] { foot + d * (girth * 0.6f) + Up * (tall * 0.12f + girth * 0.25f), new Vector3(foot.x, ground + girth * 0.22f, foot.z) + d * (reach * 0.55f) + side * 0.4f, new Vector3(foot.x, foot.y + girth * 0.05f, foot.z) + d * reach + side },
                              new[] { girth * 0.50f, girth * 0.34f, girth * 0.05f }, 3, rnd, dark, pale, null);
                }
                // Branches up into the clumps.
                int limbs = cone ? 0 : Math.Min(big, light ? 3 : full ? 7 : 5);
                for (int k = 0; k < limbs; k++)
                {
                    Vector3 to = Fit(lumps[k].C), bend = (head + to) * 0.5f + rnd.Dir() * (girth * 0.6f);
                    bend.y = Math.Min(bend.y, Math.Max(head.y, to.y) - girth * 0.3f);
                    if ((to - head).magnitude < girth * 2f) continue;
                    made.Limb(new[] { head - Up * (girth * 0.5f), bend, to }, new[] { girth * 0.55f, girth * 0.40f, girth * 0.16f }, light ? 3 : 4, rnd, dark, pale, null);
                }
            }

            // Berries and other small parts stay as they are.
            for (int t = 0; t < tri.Length; t++)
            {
                if (grown[part[t / 3]]) continue;
                int i = tri[t];
                Vector3 nn = n != null && n.Length > i ? n[i] : Up;
                made.T.Add(made.Add(v[i], nn, line != null && line.Length > i ? line[i] : nn, c != null && c.Length > i ? c[i] : new Color32(255, 255, 255, 255)));
            }
            return new Shape { V = made.V.ToArray(), N = made.N.ToArray(), Line = made.L.ToArray(), C = made.C.ToArray(), T = made.T.ToArray() };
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
