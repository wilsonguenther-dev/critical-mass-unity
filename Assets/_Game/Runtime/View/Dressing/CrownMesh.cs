using System;
using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// World finish: the plants of the drawn tree sheet, made at load in place of the kit's smooth green balls. Clumps first: five to nine
    /// big domes a tree (three a bush, four tiers a pine), each two to four jagged leaf skirts that hang one over the other, yellow-green on
    /// top, a clean green, a dark underside; leaves show only as the skirts' edges. Between the clumps the branches show, under them a strong
    /// trunk with bark planes, root feet and a little moss. Three shapes a kind. The crown stays inside the box the kit's own crown fills,
    /// its foot lifted off the ground, so a plant hides no more of the arena than before.
    /// <para>Pure arithmetic and always the same for the same model and shape (its own little random numbers): no new model files.</para>
    /// </summary>
    public static class CrownMesh
    {
        public enum Detail
        {
            /// <summary>Medium: 400 to 1,300 triangles a plant.</summary>
            Middle = 0,
            /// <summary>High: 700 to 2,100.</summary>
            Full = 1,
            /// <summary>Low: 150 to 700.</summary>
            Light = 2,
        }

        /// <summary>Different shapes of one kind of tree.</summary>
        public const int Shapes = 3;

        /// <summary>A grown leaf mesh. Line = outline directions (zero on leaf points: they carry no ink).</summary>
        public sealed class Shape
        {
            public Vector3[] V, N, Line;
            /// <summary>The wind for each point: the x and z it swings round (its clump, or the trunk) and how far, 0 to 1; null for things that stand still.</summary>
            public Vector3[] Sway;
            public Color32[] C;
            public int[] T;
        }

        /// <summary>The tones, deep to light, in linear light; and the kit's leaf colour they were chosen against (#86BD4E).</summary>
        static readonly double[][] Tones = { Lin(34, 78, 46), Lin(66, 122, 54), Lin(116, 168, 64), Lin(182, 208, 82) };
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

        /// <summary>The mesh being made: flat-coloured points, wound faces.</summary>
        sealed class Made
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(), L = new List<Vector3>();
            public readonly List<Color32> C = new List<Color32>();
            public readonly List<int> T = new List<int>();

            /// <summary>The clump being made; its points get their wind when all clumps stand (Ids). Where: the wind by place, for everything after.</summary>
            public int Id;
            public readonly List<int> Ids = new List<int>();
            public readonly List<Vector3> Sway = new List<Vector3>();
            public Func<Vector3, Vector3> Where;

            public int Add(Vector3 v, Vector3 n, Vector3 line, Color32 c)
            {
                V.Add(v); N.Add(n); L.Add(line); C.Add(c);
                if (Where != null) Sway.Add(Where(v)); else Ids.Add(Id);
                return V.Count - 1;
            }

            public Shape Done() => new Shape { V = V.ToArray(), N = N.ToArray(), Line = L.ToArray(), C = C.ToArray(), T = T.ToArray(), Sway = Sway.ToArray() };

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
            public void Limb(Vector3[] path, float[] r, int sides, Rnd rnd, Color32 dark, Color32 light, float[] flare, double moss)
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
                        // Moss on the backs that look up, and on the trunk's foot.
                        double back = Unit((a + b) * 0.5f - path[i]).y;
                        if (moss > 0 && i == 0 && path.Length > 2 && back > -0.2 && rnd.Next() < moss) col = Mix(new Color32(Moss.r, Moss.g, Moss.b, dark.a), col, 0.15);
                        Vector3 la = Unit(a - path[i]), lb = Unit(b - path[i]), lc = Unit(c - path[i + 1]), ld = Unit(d - path[i + 1]);
                        Plane(a, b, c, mid, col, la, lb, lc);
                        Plane(a, c, d, mid, col, la, lc, ld);
                    }
            }
        }

        static Color32 Mix(Color32 a, Color32 b, double f) => new Color32((byte)(a.r + (b.r - a.r) * f), (byte)(a.g + (b.g - a.g) * f), (byte)(a.b + (b.b - a.b) * f), a.a);

        /// <summary>The plants of the drawn tree sheet.</summary>
        public enum Kind { Round, Tall, Oak, Bent, Pine, Bush, BerryBush, Stump, PlainBush }

        /// <summary>The plant a kit piece stands for; null for every other piece.</summary>
        public static Kind? KindOf(string piece)
        {
            switch (piece)
            {
                case "env_tree_round_l": case "env_tree_round_s": return Kind.Round;
                case "env_tree_tall_l": case "env_tree_tall_s": return Kind.Tall;
                case "env_tree_oak": return Kind.Oak;
                case "env_tree_gnarl": return Kind.Bent;
                case "env_tree_pine": return Kind.Pine;
                case "env_bush": return Kind.Bush;
                case "env_bush_berry": return Kind.BerryBush;
                case "env_stump": return Kind.Stump;
                default: return null;
            }
        }

        /// <summary>In the demo a bush is only a bush: the one thing there that glows yellow-green and looks ripe is a bulb with biomass. So no berries, and
        /// the dull greens of the leaves only.</summary>
        public static Kind InTheDemo(Kind k) => k == Kind.Bush || k == Kind.BerryBush ? Kind.PlainBush : k;
        /// <summary>How far up the leaf colours a plain bush goes (the last of them is nearly a bulb's own).</summary>
        public const double PlainTop = 0.6;

        static readonly Vector3 Up = new Vector3(0, 1, 0);
        static readonly Color32 Moss = new Color32(98, 116, 48, 0), Berry = new Color32(204, 116, 214, 0), CutWood = new Color32(206, 156, 100, 0);

        /// <summary>The clumps of a kind, in the crown's own box: x, z from -1 to 1, y from 0 (its foot) to 1 (its top), and the width.</summary>
        static double[][] Layout(Kind kind, Detail detail)
        {
            switch (kind)
            {
                case Kind.Round: return new[] { new[] { -0.08, 0.76, 0.05, 0.50 }, new[] { 0.66, 0.44, 0.20, 0.39 }, new[] { 0.08, 0.38, 0.68, 0.41 }, new[] { -0.64, 0.42, 0.34, 0.38 }, new[] { -0.46, 0.50, -0.56, 0.40 }, new[] { 0.36, 0.52, -0.58, 0.39 } };
                case Kind.Tall:
                {
                    var all = new[] { new[] { 0.0, 0.78, 0.0, 0.60 }, new[] { 0.42, 0.50, 0.16, 0.52 }, new[] { -0.40, 0.56, 0.22, 0.50 }, new[] { -0.02, 0.46, -0.46, 0.52 }, new[] { 0.10, 0.24, 0.42, 0.50 }, new[] { -0.36, 0.22, -0.20, 0.46 } };
                    if (detail == Detail.Light) Array.Resize(ref all, 5);
                    return all;
                }
                case Kind.Oak: return new[] { new[] { -0.18, 0.82, 0.18, 0.40 }, new[] { 0.32, 0.76, -0.24, 0.36 }, new[] { 0.76, 0.46, 0.16, 0.31 }, new[] { 0.38, 0.38, 0.70, 0.32 }, new[] { -0.28, 0.40, 0.76, 0.32 }, new[] { -0.76, 0.44, 0.24, 0.31 }, new[] { -0.66, 0.54, -0.44, 0.32 }, new[] { -0.08, 0.50, -0.76, 0.32 }, new[] { 0.62, 0.42, -0.62, 0.30 } };
                case Kind.Bent: return new[] { new[] { -0.30, 0.70, 0.08, 0.62 }, new[] { 0.34, 0.60, -0.28, 0.52 }, new[] { 0.72, 0.30, 0.26, 0.40 }, new[] { -0.70, 0.46, -0.34, 0.40 }, new[] { 0.14, 0.48, 0.56, 0.44 } };
                default: return new[] { new[] { 0.00, 0.62, -0.10, 0.60 }, new[] { 0.56, 0.38, 0.32, 0.48 }, new[] { -0.54, 0.38, 0.38, 0.48 } };
            }
        }

        /// <summary>One clump: a dome of two to four leaf skirts, each with a jagged edge that hangs over the next, light on top and dark below.</summary>
        static void Clump(Made made, Rnd rnd, int id, Vector3 c, Vector3 axis, float wide, float high, int teeth, int skirts, double light, Func<double, double, Color32> tone, Vector3 middle)
        {
            made.Id = id;
            Vector3 ax = Unit(Vector3.Cross(axis, new Vector3(0.31f, 0.1f, 0.94f))), az = Vector3.Cross(ax, axis);
            Vector3 Dir(double phi, double a) => ax * (float)(Math.Sin(phi) * Math.Cos(a)) + az * (float)(Math.Sin(phi) * Math.Sin(a)) + axis * (float)Math.Cos(phi);
            Vector3 At(double phi, double a, double s)
            {
                double y = Math.Cos(phi) * high * (phi > Math.PI / 2 ? 0.7 : 1), r = Math.Sin(phi) * wide;
                return c + (ax * (float)(Math.Cos(a) * r) + az * (float)(Math.Sin(a) * r) + axis * (float)y) * (float)s;
            }
            Vector3 whole = Unit(c - middle);
            double turn = rnd.Range(0, 6.28);
            // Skirt i starts under the one before it and hangs to its own ring; from the top down to a little under the widest place.
            const double from = 0.40, to = 2.00;
            double reach = (to - from) / skirts, last = 0;
            var ring = new Vector3[teeth];
            double tuck = Math.Max(0.045, 1.02 - Math.Cos(Math.PI / teeth));   // far enough in that a flat side of the skirt above never cuts it
            for (int i = 0; i < skirts; i++)
            {
                double inner = i == 0 ? from : last - 0.10, outer = from + reach * (i + 1) + 0.12, s = 1.0 - tuck * i, off = turn + i * Math.PI / teeth;
                double level = light - Math.Pow(i / (double)(skirts - 1), 0.8) * 0.66;
                var edge = new double[teeth];
                for (int k = 0; k < teeth; k++) edge[k] = off + (k + rnd.Range(-0.14, 0.14)) * 2 * Math.PI / teeth;
                double valley = last = inner + (outer - inner) * 0.56;
                if (i == 0)
                {
                    int top = made.Add(At(0, 0, 1.0), axis, axis, tone(level + 0.10, 1));
                    int first = made.V.Count;
                    for (int k = 0; k < teeth; k++) made.Add(At(inner, edge[k], s), Dir(inner * 0.7, edge[k]), Dir(inner, edge[k]), tone(level + 0.04, 1));
                    for (int k = 0; k < teeth; k++) Face(made.T, made.V, top, first + k, first + (k + 1) % teeth, c);
                }
                for (int k = 0; k < teeth; k++)
                {
                    double a = edge[k], b = k + 1 < teeth ? edge[k + 1] : edge[0] + 2 * Math.PI, m = (a + b) / 2 + rnd.Range(-0.16, 0.16) * (b - a), hang = outer + rnd.Range(-0.16, 0.16);
                    // One direction for the whole tooth: the light's edge then runs along the leaves and not across them.
                    Vector3 lit = Unit(Dir(0.62 * (inner + outer) / 2, m) * 0.85f + whole * 0.15f);
                    Color32 root = tone(i == 0 ? level + 0.02 : level - 0.20, 1), rim = tone(level + rnd.Range(-0.05, 0.05), 1), point = tone(level - 0.05, 1);
                    int n = made.Add(At(inner, a, s), lit, Dir(inner, a), root);
                    made.Add(At(inner, b, s), lit, Dir(inner, b), root);
                    made.Add(At(valley, a, s), lit, Dir(valley, a), rim);
                    made.Add(At(valley, b, s), lit, Dir(valley, b), rim);
                    made.Add(At(hang, m, s * (1.09 + rnd.Range(-0.03, 0.05))), lit, Dir(hang, m), point);
                    Face(made.T, made.V, n, n + 2, n + 4, c);
                    Face(made.T, made.V, n, n + 4, n + 1, c);
                    Face(made.T, made.V, n + 1, n + 4, n + 3, c);
                    if (i == skirts - 1) ring[k] = At(valley, a, s);
                }
            }
            // The dark underside closes it.
            Vector3 low = c - axis * (high * 0.22f);
            int mid = made.Add(low, axis * -1f, default, tone(-0.2, 0.8));
            for (int k = 0; k < teeth; k++) made.Add(ring[k], axis * -1f, default, tone(-0.1, 0.8));
            for (int k = 0; k < teeth; k++) Face(made.T, made.V, mid, mid + 1 + k, mid + 1 + (k + 1) % teeth, c + axis * high);
        }

        /// <summary>Grows a plant from one kit mesh (y up); null when it has nothing to grow. shape: 0 to Shapes - 1.</summary>
        public static Shape Grow(Vector3[] v, Vector3[] n, Color32[] c, Vector3[] line, int[] tri, Detail detail, int shape = 0, Kind kind = Kind.Round)
        {
            if (v == null || tri == null || tri.Length < 12) return null;
            var far = new Vector3(1e9f, 1e9f, 1e9f);
            // The kit model gives the plant its box, its foot and its leaf colour: leaves are green, bark is brown.
            Vector3 boxLo = far, boxHi = far * -1f, barkLo = far, barkHi = far * -1f, foot = default;
            var mean = new double[3];
            byte alpha = 255, barkAlpha = 0;
            int seen = 0, feet = 0;
            foreach (int i in tri)
            {
                bool leaf = c == null || c.Length <= i || c[i].g > c[i].r * 1.15f;
                if (kind != Kind.Stump && leaf)
                {
                    boxLo = Min(boxLo, v[i]); boxHi = Max(boxHi, v[i]);
                    if (c == null || c.Length <= i) continue;
                    mean[0] += ToLinear(c[i].r / 255.0); mean[1] += ToLinear(c[i].g / 255.0); mean[2] += ToLinear(c[i].b / 255.0);
                    alpha = c[i].a; seen++;
                }
                else if (c == null || c.Length <= i || c[i].r > c[i].b) { barkLo = Min(barkLo, v[i]); barkHi = Max(barkHi, v[i]); if (c != null && c.Length > i) barkAlpha = c[i].a; }
            }
            var rnd = new Rnd((uint)(53 + shape * 17 + (int)kind * 101));
            if (kind == Kind.Stump) return barkHi.y > barkLo.y ? Stump(barkLo, barkHi, barkAlpha, detail, rnd) : null;
            if (boxHi.y <= boxLo.y) return null;
            bool trunk = barkHi.y > barkLo.y, bush = kind == Kind.Bush || kind == Kind.BerryBush || kind == Kind.PlainBush, light = detail == Detail.Light, full = detail == Detail.Full;
            for (int k = 0; k < 3; k++) mean[k] = seen == 0 ? 1 : mean[k] / seen / KitLeaf[k];
            if (trunk)
            {
                foreach (int i in tri)
                    if (c != null && c.Length > i && c[i].g <= c[i].r * 1.15f && c[i].r > c[i].b && v[i].y < barkLo.y + (barkHi.y - barkLo.y) * 0.5f) { foot += v[i]; feet++; }
                if (feet > 0) foot *= 1f / feet;
                foot.y = barkLo.y;
            }
            else foot = new Vector3((boxLo.x + boxHi.x) / 2, boxLo.y, (boxLo.z + boxHi.z) / 2);
            float ground = trunk ? Math.Max(foot.y, 0f) : boxLo.y, all = Longest(boxHi - boxLo);
            Vector3 outer = Min(boxLo, barkLo);
            // The kit's crowns sit almost on the ground: lifted, so that the trunk, its roots and the ground under it show.
            float lift = kind == Kind.Pine ? 0.10f : kind == Kind.Tall ? 0.26f : kind == Kind.Bent ? 0.46f : bush ? 0.16f : 0.36f;
            boxLo.y = Math.Max(boxLo.y, ground + (boxHi.y - ground) * lift);
            Vector3 middle = (boxLo + boxHi) * 0.5f, half = (boxHi - boxLo) * 0.5f;

            Color32 Tone(double s, double shade)
            {
                s = Clamp01(s) * (kind == Kind.PlainBush ? PlainTop : 1) * (Tones.Length - 1);
                int k = Math.Min((int)s, Tones.Length - 2);
                double f = s - k;
                double[] a = Tones[k], b = Tones[k + 1];
                return new Color32(ToByte((a[0] + (b[0] - a[0]) * f) * shade * mean[0]), ToByte((a[1] + (b[1] - a[1]) * f) * shade * mean[1]), ToByte((a[2] + (b[2] - a[2]) * f) * shade * mean[2]), alpha);
            }

            var made = new Made();
            var at = new List<Vector3>();   // every clump's middle, and where its branch ends
            var ends = new List<Vector3>();
            if (kind == Kind.Pine)
            {
                int tiers = 4, teeth = light ? 9 : full ? 16 : 12;
                for (int k = 0; k < tiers; k++)
                {
                    // Tier k from the bottom: a jagged skirt that hangs over the one below; the top one closes in a point.
                    made.Id = k;
                    double h = (double)k / tiers, r = (1 - h) * 0.84 + 0.18, y0 = boxLo.y + (boxHi.y - boxLo.y) * (h * 0.86 + 0.05), y1 = k == tiers - 1 ? boxHi.y : y0 + (boxHi.y - boxLo.y) * 0.31;
                    double turn = rnd.Range(0, 6.28), level = 0.46 + 0.42 * h;
                    at.Add(new Vector3(middle.x, (float)y0, middle.z));
                    Vector3 P(double a, double q, double y) => new Vector3(middle.x + (float)(Math.Cos(a) * q * half.x), (float)y, middle.z + (float)(Math.Sin(a) * q * half.z));
                    for (int j = 0; j < teeth; j++)
                    {
                        double a = turn + j * 2 * Math.PI / teeth, b = turn + (j + 1) * 2 * Math.PI / teeth, m = (a + b) / 2 + rnd.Range(-0.05, 0.05), q = k == tiers - 1 ? 0.0 : r * 0.42;
                        var side = new Vector3((float)Math.Cos(m), 0, (float)Math.Sin(m));
                        Vector3 lit = Unit(side * 0.8f + Up * 0.62f);
                        double up = level + (j % 2 == 0 ? 0.05 : -0.05);
                        Color32 root = Tone(up - 0.62, 0.72);
                        int i0 = made.Add(P(a, q, y1), lit, Up, root), i1 = made.Add(P(b, q, y1), lit, Up, root);
                        if (k == tiers - 1) { made.C[i0] = Tone(up + 0.1, 1); made.C[i1] = Tone(up + 0.1, 1); }
                        double yv = y0 + (y1 - y0) * 0.26;
                        int v0 = made.Add(P(a, r * 0.80, yv), lit, side, Tone(up, 1)), v1 = made.Add(P(b, r * 0.80, yv), lit, side, Tone(up, 1));
                        int t = made.Add(P(m, r * rnd.Range(0.98, 1.10), y0 - half.y * rnd.Range(0.02, 0.09)), lit, side, Tone(up + 0.18, 1));
                        Vector3 behind = new Vector3(middle.x, (float)y0, middle.z);
                        Face(made.T, made.V, i0, v0, t, behind);
                        Face(made.T, made.V, i0, t, i1, behind);
                        Face(made.T, made.V, i1, t, v1, behind);
                    }
                }
            }
            else
            {
                double[][] layout = Layout(kind, detail);
                double angle = shape * 2.2 + rnd.Range(-0.2, 0.2), flat = Math.Min(half.x, half.z);
                int teeth = light ? kind == Kind.Tall ? 6 : bush ? 9 : 10 : full ? bush ? 16 : 14 : kind == Kind.Tall ? 8 : bush ? 12 : 10, skirts = light ? 2 : full ? 4 : 3;
                for (int k = 0; k < layout.Length; k++)
                {
                    double[] q = layout[k];
                    double x = q[0] * (shape == 2 ? -1 : 1), z = q[2], y = q[1], r = q[3] * (shape == 0 ? 1 : rnd.Range(0.86, 1.10));
                    if (shape != 0) { x += rnd.Range(-0.07, 0.07); z += rnd.Range(-0.07, 0.07); y += rnd.Range(-0.05, 0.05); }
                    double keep = 1 - r * 0.9 < Math.Sqrt(x * x + z * z) ? (1 - r * 0.9) / Math.Sqrt(x * x + z * z) : 1;
                    (x, z) = ((x * Math.Cos(angle) - z * Math.Sin(angle)) * keep, (x * Math.Sin(angle) + z * Math.Cos(angle)) * keep);
                    var centre = new Vector3(middle.x + (float)x * half.x, boxLo.y + (float)y * 2 * half.y, middle.z + (float)z * half.z);
                    float wide = (float)(r * flat * 1.04), high = kind == Kind.Tall ? Math.Min(wide * 1.55f, half.y * 0.62f) : wide * 0.74f;
                    Vector3 lean = Unit(Up + new Vector3((float)x, 0, (float)z) * (kind == Kind.Tall ? 0.10f : 0.42f));
                    Clump(made, rnd, k, centre, lean, wide, high, teeth, skirts, 0.72 + 0.34 * (y - 0.4), Tone, middle);
                    at.Add(centre);
                    ends.Add(centre - lean * (high * 0.10f));
                    if (kind != Kind.BerryBush) continue;
                    int berries = light ? 3 : full ? 6 : 5;
                    for (int j = 0; j < berries; j++)
                    {
                        double a = (j + rnd.Range(0, 0.6)) * 2 * Math.PI / berries, phi = rnd.Range(0.35, 1.15);
                        var d = new Vector3((float)(Math.Sin(phi) * Math.Cos(a)), (float)Math.Cos(phi), (float)(Math.Sin(phi) * Math.Sin(a)));
                        Ball(made, centre + new Vector3(d.x * wide, d.y * high, d.z * wide) * 1.05f, all * (light ? 0.052f : 0.044f), light ? 4 : 6, Berry);
                    }
                }
            }

            // Never wider or higher than the kit's own crown.
            Vector3 gl = far, gh = far * -1f;
            foreach (int t in made.T) { gl = Min(gl, made.V[t]); gh = Max(gh, made.V[t]); }
            Vector3 k1 = boxHi - boxLo, k2 = gh - gl;
            Vector3 Fit(Vector3 p) => new Vector3(boxLo.x + (p.x - gl.x) * k1.x / k2.x, boxLo.y + (p.y - gl.y) * k1.y / k2.y, boxLo.z + (p.z - gl.z) * k1.z / k2.z);
            for (int i = 0; i < made.V.Count; i++) made.V[i] = Fit(made.V[i]);
            for (int i = 0; i < at.Count; i++) at[i] = Fit(at[i]);

            // The wind: a clump moves as one piece round its own middle, each with its own beat; the wood hardly at all.
            double Bend(double y) { double h = Clamp01((y - ground) / Math.Max(1e-3, boxHi.y - ground)); return h * h; }
            foreach (int id in made.Ids) made.Sway.Add(new Vector3(kind == Kind.Pine ? foot.x : at[id].x, kind == Kind.Pine ? foot.z : at[id].z, (float)Bend(at[id].y + (kind == Kind.Pine ? half.y * 0.3f : 0f))));
            Vector3 Still(Vector3 p) => new Vector3(foot.x, foot.z, (float)Bend(p.y) * 0.6f);

            Color32 dark = kind == Kind.Bent ? new Color32(88, 68, 56, barkAlpha) : new Color32(92, 58, 38, barkAlpha), pale = kind == Kind.Bent ? new Color32(156, 126, 102, barkAlpha) : new Color32(168, 116, 76, barkAlpha);
            made.Where = Still;
            if (trunk)
            {
                float girth = Math.Max(0.07f, all * (kind == Kind.Oak ? 0.085f : kind == Kind.Pine ? 0.045f : kind == Kind.Tall ? 0.050f : kind == Kind.Bent ? 0.085f : 0.066f));
                float tall = Math.Max(0.35f, (kind == Kind.Pine ? boxLo.y + half.y * 0.3f : boxLo.y + half.y * (kind == Kind.Tall ? 0.9f : 0.34f)) - foot.y);
                Vector3 off = new Vector3(middle.x - foot.x, 0, middle.z - foot.z), head = foot + off * 0.4f + Up * tall;
                Vector3 bow = kind == Kind.Pine || kind == Kind.Tall ? default : new Vector3((float)rnd.Range(-1, 1), 0, (float)rnd.Range(-1, 1)) * (tall * (kind == Kind.Bent ? 0.20f : kind == Kind.Oak ? 0.04f : 0.14f));
                int sides = light ? 5 : full ? 8 : 6;
                Vector3 low = foot + bow * 0.55f + off * 0.10f + Up * (tall * 0.34f), high = foot + off * 0.28f - bow * 0.35f + Up * (tall * 0.70f);
                if (light) made.Limb(new[] { foot, (low + high) * 0.5f, head }, new[] { girth * 1.55f, girth * 0.95f, girth * 0.74f }, sides, rnd, dark, pale, new[] { 1.35f, 1.06f, 1f }, 0.10);
                else made.Limb(new[] { foot, foot + (low - foot) * 0.45f + Up * (tall * 0.02f), low, high, head }, new[] { girth * 1.6f, girth * 1.10f, girth * 0.96f, girth * 0.86f, girth * 0.74f }, sides, rnd, dark, pale, new[] { 1.35f, 1.15f, 1.06f, 1.04f, 1f }, 0.14);
                // Four to six root feet that come out of the trunk, lie on the ground and go into it; moss on their backs.
                int roots = light ? 4 : full ? 6 : 5;
                double turn = rnd.Range(0, 6.28);
                for (int k = 0; k < roots; k++)
                {
                    double a = turn + (k + rnd.Range(-0.22, 0.22)) * 2 * Math.PI / roots;
                    var d = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a));
                    Vector3 side = new Vector3(-d.z, 0, d.x) * (girth * (float)rnd.Range(-0.8, 0.8));
                    float reach = girth * (float)rnd.Range(3.0, 4.2);
                    Vector3 basis = new Vector3(foot.x, ground, foot.z);
                    var path = light ? new[] { basis + d * (girth * 0.7f) + Up * (girth * 0.85f), basis + d * reach + side } : new[] { basis + d * (girth * 0.6f) + Up * (girth * 1.15f), basis + d * (reach * 0.52f) + side * 0.3f + Up * (girth * 0.30f), basis + d * reach + side };
                    made.Limb(path, light ? new[] { girth * 0.62f, girth * 0.10f } : new[] { girth * 0.62f, girth * 0.42f, girth * 0.08f }, light ? 3 : 4, rnd, dark, pale, null, 0.40);
                }
                // Thick branches out to the clumps, from the upper half of the trunk.
                for (int k = 0; k < ends.Count; k++)
                {
                    Vector3 end = Fit(ends[k]), start = kind == Kind.Tall ? foot + off * 0.3f + Up * Math.Min(tall * 0.95f, Math.Max(tall * 0.45f, end.y - foot.y - girth * 4f)) : Vector3.Dot(end - head, end - head) > 0 && k % 2 == 1 ? high + (head - high) * 0.5f : head;
                    if ((end - start).magnitude < girth * 1.6f) continue;
                    Vector3 bend = (start + end) * 0.5f + new Vector3(end.x - start.x, 0, end.z - start.z) * 0.14f - Up * (girth * 0.5f);
                    float near = (float)Bend(start.y) * 0.6f, mine = (float)Bend(at[k].y);
                    Vector3 home = at[k];
                    made.Where = p =>
                    {
                        float t = (float)Clamp01(Vector3.Dot(p - start, end - start) / Math.Max(1e-4f, (end - start).sqrMagnitude));
                        return t < 0.6f ? new Vector3(foot.x, foot.z, near + (mine - near) * t) : new Vector3(home.x, home.z, mine);
                    };
                    float thick = girth * (kind == Kind.Oak ? 0.50f : 0.56f);
                    made.Limb(light ? new[] { start, end } : new[] { start - Up * (girth * 0.3f), bend, end }, light ? new[] { thick, thick * 0.4f } : new[] { thick, thick * 0.72f, thick * 0.34f }, light ? 3 : full ? 5 : 4, rnd, dark, pale, null, 0);
                }
                made.Where = Still;
                if (kind == Kind.Bent && !light)
                {
                    // A dead branch.
                    var d = Unit(new Vector3(-bow.x, 0, -bow.z) + new Vector3(0.01f, 0, 0));
                    made.Limb(new[] { high, high + d * (girth * 2.6f) + Up * (girth * 0.6f), high + d * (girth * 3.6f) + Up * (girth * 2.4f) }, new[] { girth * 0.42f, girth * 0.28f, girth * 0.05f }, 3, rnd, dark, pale, null, 0);
                }
            }
            else
            {
                // A bush stands on a few stems.
                for (int k = 0; k < ends.Count; k++)
                {
                    Vector3 end = Fit(ends[k]);
                    var start = new Vector3(foot.x + (end.x - foot.x) * 0.25f, boxLo.y - (boxHi.y - ground) * lift, foot.z + (end.z - foot.z) * 0.25f);
                    start.y = ground;
                    made.Limb(new[] { start, end }, new[] { all * 0.045f, all * 0.028f }, 3, rnd, dark, pale, null, 0);
                }
            }
            for (int i = 0; i < made.V.Count; i++) made.V[i] = Min(Max(boxHi, barkHi), Max(outer, made.V[i]));   // roots and boughs too
            return made.Done();
        }

        /// <summary>A little ball: two points and a belt of 'round' corners.</summary>
        static void Ball(Made made, Vector3 c, float r, int round, Color32 col)
        {
            int n = made.V.Count;
            made.Add(c + Up * r, Up, Up, col);
            made.Add(c - Up * r, Up * -1f, Up * -1f, col);
            for (int k = 0; k < round; k++)
            {
                var d = new Vector3((float)Math.Cos((k + 0.5) * 2 * Math.PI / round), 0, (float)Math.Sin((k + 0.5) * 2 * Math.PI / round));
                made.Add(c + d * r, d, d, col);
            }
            for (int k = 0; k < round; k++) { Face(made.T, made.V, n, n + 2 + k, n + 2 + (k + 1) % round, c); Face(made.T, made.V, n + 1, n + 2 + k, n + 2 + (k + 1) % round, c); }
        }

        /// <summary>A sawn stump: planes of bark, a pale top with a ring, root feet with moss; inside the kit stump's box.</summary>
        static Shape Stump(Vector3 lo, Vector3 hi, byte alpha, Detail detail, Rnd rnd)
        {
            bool light = detail == Detail.Light, full = detail == Detail.Full;
            Vector3 mid = (lo + hi) * 0.5f, foot = new Vector3(mid.x, Math.Max(lo.y, 0f), mid.z), top = new Vector3(mid.x, hi.y, mid.z);
            float half = Math.Min(hi.x - lo.x, hi.z - lo.z) * 0.5f, wide = half * 0.56f;
            Color32 dark = new Color32(92, 58, 38, alpha), pale = new Color32(168, 116, 76, alpha), wood = new Color32(CutWood.r, CutWood.g, CutWood.b, alpha), line = new Color32(158, 108, 66, alpha);
            var made = new Made { Where = _ => default };
            int sides = light ? 7 : full ? 11 : 9, roots = light ? 4 : 5;
            made.Limb(new[] { foot, top - Up * 0.013f }, new[] { wide * 1.22f, wide }, sides, rnd, dark, pale, null, 0.12);
            for (int ring = light ? 1 : 0; ring < 2; ring++)
            {
                // The outer face of the cut, and a darker year ring just over it.
                float r = ring == 0 ? wide * 1.03f : light ? wide * 1.03f : wide * 0.60f, y = top.y - (light || ring == 1 ? 0f : 0.012f);
                int n = made.Add(new Vector3(mid.x, y, mid.z), Up, default, wood);
                for (int k = 0; k < sides; k++) made.Add(new Vector3(mid.x + (float)Math.Cos(k * 2 * Math.PI / sides) * r, y, mid.z + (float)Math.Sin(k * 2 * Math.PI / sides) * r), Up, Up, ring == 0 || light ? wood : line);
                for (int k = 0; k < sides; k++) Face(made.T, made.V, n, n + 1 + k, n + 1 + (k + 1) % sides, foot);
            }
            double turn = rnd.Range(0, 6.28);
            for (int k = 0; k < roots; k++)
            {
                double a = turn + (k + rnd.Range(-0.2, 0.2)) * 2 * Math.PI / roots;
                var d = new Vector3((float)Math.Cos(a), 0, (float)Math.Sin(a));
                made.Limb(new[] { foot + d * (wide * 0.8f) + Up * (wide * 0.42f), foot + d * (half * 0.97f) }, new[] { wide * 0.34f, wide * 0.05f }, 3, rnd, dark, pale, null, 0.45);
            }
            for (int i = 0; i < made.V.Count; i++) made.V[i] = Min(hi, Max(lo, made.V[i]));
            return made.Done();
        }

        /// <summary>A triangle wound so that it faces away from a point behind it (Unity: clockwise seen from the front).</summary>
        static void Face(List<int> into, List<Vector3> v, int a, int b, int c, Vector3 behind)
        {
            bool ok = Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), v[a] - behind) > 0;
            into.Add(a); into.Add(ok ? b : c); into.Add(ok ? c : b);
        }

        static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
        static float Longest(Vector3 a) => Math.Max(a.x, Math.Max(a.y, a.z));
        static Vector3 Min(Vector3 a, Vector3 b) => new Vector3(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z));
        static Vector3 Max(Vector3 a, Vector3 b) => new Vector3(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z));
        static Vector3 Unit(Vector3 a) { float m = a.magnitude; return m > 1e-6f ? a * (1f / m) : default; }
    }
}
