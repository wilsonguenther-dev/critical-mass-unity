using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.WallDamage
{
    /// <summary>
    /// The one sign of a thing that can be broken: a hairline crack where the real one will open, one of its stones a little out of line and lighter, and a
    /// few loose stones at the foot. All of it is the thing's own stone in its own mesh, so it costs no draw call, leaves with the mesh when the thing is struck
    /// and is back when it stands whole again. Plain arithmetic but for <see cref="Signed"/>; the same seed gives the same sign.
    /// </summary>
    public static class WeakSign
    {
        /// <summary>The points of a sign. Line is the direction of the ink line, Tris count from 0.</summary>
        public sealed class Shape
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(), Line = new List<Vector3>();
            public readonly List<Color32> C = new List<Color32>();
            public readonly List<int> Tris = new List<int>();
            /// <summary>From this point on it is the hairline crack, which has no ink line.</summary>
            public int Hairline;
        }

        /// <summary>Half the width of the hairline at its upper end by the size of the thing (u): at most two dots of a full-HD picture from above, a third of a struck
        /// wall's crack.</summary>
        public static float Hair(float size) => Mathf.Clamp(size * 0.0068f, 0.01f, 0.017f);
        /// <summary>So far the stone is pushed out of line (u; less in a low wall, whose inside would show) and turned (degrees).</summary>
        public const float Push = 0.11f, Turn = 5f;
        /// <summary>The sign on top, for the camera high above, which sees only the top stones: one of them out of line by this share of Push and Turn,
        /// and lighter by TopLighter (the side's stone: Lighter).</summary>
        public const float TopShare = 0.5f, TopLighter = 0.4f;
        /// <summary>A loose stone at the foot lies at most this far from the wall (u).</summary>
        public const float FootRoom = 0.34f;
        const float Lift = 0.012f, Shade = 0.6f, Lighter = 0.3f, Outside = 0.2f;
        const int Ways = 16;

        /// <summary>The sign for the thing v, t with the colours c; the stone out of line is moved and lightened in v and c themselves, the rest comes back. foot: how far from it its loose stones may lie (0 = none).</summary>
        public static Shape Make(Vector3[] v, int[] t, Color32[] c, int seed, float foot) => Make(v, t, c, seed, foot, true);

        /// <summary>Only the loose stones at its foot, for a thing that falls over and leaves them lying.</summary>
        public static Shape FootOnly(Vector3[] v, int[] t, Color32[] c, int seed, float foot) => Make(v, t, c, seed, foot, false);

        static Shape Make(Vector3[] v, int[] t, Color32[] c, int seed, float foot, bool wall)
        {
            var s = new Shape();
            if (v.Length == 0 || t.Length < 3 || c.Length != v.Length) return s;
            int count = t.Length / 3;
            var n = new Vector3[count];
            var stone = new bool[count];
            double xx = 0, xz = 0, zz = 0, r = 0, g = 0, b = 0, all = 0;
            Vector3 lo = Vector3.one * 1e9f, hi = -lo;
            for (int k = 0; k < count; k++)
            {
                Vector3 p0 = v[t[k * 3]], p1 = v[t[k * 3 + 1]], p2 = v[t[k * 3 + 2]], cross = Vector3.Cross(p1 - p0, p2 - p0);
                float area = cross.magnitude;
                n[k] = area > 1e-9f ? cross / area : Vector3.zero;
                Color32 col = c[t[k * 3]];
                // laid stone: no cloth or glow, no planks, no moss
                stone[k] = col.a == 0 && area > 1e-9f && col.r < col.b * 1.6f && col.g <= col.r * 1.1f;
                if (!stone[k]) continue;
                lo = Vector3.Min(lo, Vector3.Min(p0, Vector3.Min(p1, p2)));
                hi = Vector3.Max(hi, Vector3.Max(p0, Vector3.Max(p1, p2)));
                if (Mathf.Abs(n[k].y) > 0.5f) continue;
                r += area * col.r; g += area * col.g; b += area * col.b; all += area;
            }
            if (all <= 0) return s;
            // the broad sides: the way most of the steep faces outside look, not those in the joints
            var reach = new float[Ways];
            for (int w = 0; w < Ways; w++)
            {
                reach[w] = float.MinValue;
                Vector3 to = Way(w);
                for (int i = 0; i < t.Length; i++) if (stone[i / 3]) reach[w] = Mathf.Max(reach[w], Vector3.Dot(v[t[i]], to));
            }
            for (int k = 0; k < count; k++)
            {
                if (!stone[k] || Mathf.Abs(n[k].y) > 0.5f) continue;
                int w = Mathf.RoundToInt(Mathf.Atan2(n[k].z, n[k].x) / (2f * Mathf.PI) * Ways + Ways) % Ways;
                Vector3 p0 = v[t[k * 3]], p1 = v[t[k * 3 + 1]], p2 = v[t[k * 3 + 2]];
                if (Vector3.Dot((p0 + p1 + p2) / 3f, Way(w)) < reach[w] - Outside) continue;
                float area = Vector3.Cross(p1 - p0, p2 - p0).magnitude;
                xx += area * n[k].x * n[k].x; xz += area * n[k].x * n[k].z; zz += area * n[k].z * n[k].z;
            }
            var mean = new Color((float)(r / all / 255), (float)(g / all / 255), (float)(b / all / 255));

            float a = 0.5f * Mathf.Atan2((float)(2 * xz), (float)(xx - zz));
            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            for (int side = 0; side < 2; side++)
            {
                Vector3 to = side == 0 ? d : -d;
                if (foot > 0f) Foot(s, v, t, stone, lo, hi, to, seed + side * 57, mean, foot);
            }
            s.Hairline = s.V.Count;
            if (!wall) return s;
            OutOfLine(v, t, c, stone, lo, hi, d, seed);
            Hairline(s, v, t, c, stone, seed, Hair((hi - lo).magnitude));
            return s;
        }

        static Vector3 Way(int k) => new Vector3(Mathf.Cos(k * 2f * Mathf.PI / Ways), 0f, Mathf.Sin(k * 2f * Mathf.PI / Ways));

        /// <summary>The line the real crack will take (the same seed), thin and in the shade of the stone under it, not in ink; over stone only, not over cloth, glow, planks
        /// or moss.</summary>
        static void Hairline(Shape s, Vector3[] v, int[] t, Color32[] c, bool[] stone, int seed, float half)
        {
            var points = new List<Vector3>();
            var tris = new List<int>();
            var laid = new List<int>(t.Length);
            for (int i = 0; i < t.Length; i++) if (stone[i / 3]) laid.Add(t[i]);
            int[] on = laid.ToArray();
            StoneCracks.Lay(v, on, seed, 2, Lift, points, tris, half);
            for (int k = 0; k + 2 < tris.Count; k += 3)
            {
                Vector3 p0 = points[tris[k]], p1 = points[tris[k + 1]], p2 = points[tris[k + 2]], n = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                if (n == Vector3.zero) continue;
                Color32 col = Mul(ColourUnder(v, on, c, (p0 + p1 + p2) / 3f - n * Lift, n), Shade);
                Point(s, p0, n, n, col); Point(s, p1, n, n, col); Point(s, p2, n, n, col);
            }
        }

        /// <summary>The colour of the face p lies on: of the faces in its plane the one whose middle is nearest.</summary>
        static Color ColourUnder(Vector3[] v, int[] t, Color32[] c, Vector3 p, Vector3 n)
        {
            float best = float.MaxValue;
            Color32 col = c[t[0]];
            for (int k = 0; k + 2 < t.Length; k += 3)
            {
                Vector3 mid = (v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3f;
                float d = (mid - p).sqrMagnitude + 100f * Mathf.Abs(Vector3.Dot(v[t[k]] - p, n));
                if (d >= best) continue;
                best = d;
                col = c[t[k]];
            }
            return col;
        }

        /// <summary>One whole stone of the thing is pushed out along its broad sides' way, turned a little and lighter: a big one that shows outside, rather high up,
        /// where it is seen from above, but not the top, which carries other things. And one top stone with nothing but moss lying on it, half as far out of line
        /// and lighter still, for the camera high above (TopStone); its moss goes with it.</summary>
        static void OutOfLine(Vector3[] v, int[] t, Color32[] c, bool[] stone, Vector3 lo, Vector3 hi, Vector3 d, int seed)
        {
            int[] of = Dressing.ShrineEgg.Islands(v, t, out int count);
            var a = new Vector3[count];
            var b = new Vector3[count];
            var laid = new bool[count];
            for (int k = 0; k < count; k++) { a[k] = Vector3.one * 1e9f; b[k] = -a[k]; }
            float near = float.MaxValue, far = float.MinValue;
            var from = new float[count];
            var to = new float[count];
            for (int k = 0; k < count; k++) { from[k] = float.MaxValue; to[k] = float.MinValue; }
            for (int i = 0; i < t.Length; i++)
            {
                if (!stone[i / 3]) continue;
                int k = of[t[i]];
                Vector3 p = v[t[i]];
                float x = Vector3.Dot(p, d);
                laid[k] = true;
                a[k] = Vector3.Min(a[k], p); b[k] = Vector3.Max(b[k], p);
                from[k] = Mathf.Min(from[k], x); to[k] = Mathf.Max(to[k], x);
                near = Mathf.Min(near, x); far = Mathf.Max(far, x);
            }
            int best = -1;
            float most = 0f, high = hi.y - lo.y;
            for (int k = 0; k < count; k++)
            {
                if (!laid[k]) continue;
                Vector3 size = b[k] - a[k];
                float at = ((a[k].y + b[k].y) * 0.5f - lo.y) / high, score = size.x * Mathf.Min(size.y, high * 0.2f) * size.z * (1f - Mathf.Abs(at - 0.6f));
                if (b[k].y > lo.y + high * 0.8f && at > 0.8f) continue;
                if (from[k] > near + 0.04f && to[k] < far - 0.04f) score *= 0.5f;   // it hides inside
                if (score <= most) continue;
                most = score;
                best = k;
            }
            if (best < 0) return;
            int top = TopStone(v, t, c, stone, of, a, b, laid, count, best, hi, high, seed);   // chosen before anything moves
            Move(v, c, of, best, a[best], b[best], d, high, seed, 1f, Lighter);
            if (top < 0) return;
            List<int> moss = MossOn(v, t, c, of, a[top], b[top]);   // where it lay before the stone moves
            Move(v, c, of, top, a[top], b[top], d, high, seed + 17, TopShare, TopLighter);
            foreach (int k in moss) Move(v, c, of, k, a[top], b[top], d, high, seed + 17, TopShare, 0f);
        }

        /// <summary>Moss: greener than it is red, and neither cloth nor glow.</summary>
        static bool Moss(Color32 c) => c.a == 0 && c.g > c.r * 1.1f;

        /// <summary>The pieces of moss that touch the stone from a to b.</summary>
        static List<int> MossOn(Vector3[] v, int[] t, Color32[] c, int[] of, Vector3 a, Vector3 b)
        {
            const float Touch = 0.03f;
            var lo = new Dictionary<int, Vector3>();
            var hi = new Dictionary<int, Vector3>();
            for (int i = 0; i < t.Length; i++)
            {
                if (!Moss(c[t[i - i % 3]])) continue;
                int k = of[t[i]];
                Vector3 p = v[t[i]];
                lo[k] = lo.TryGetValue(k, out Vector3 l) ? Vector3.Min(l, p) : p;
                hi[k] = hi.TryGetValue(k, out Vector3 h) ? Vector3.Max(h, p) : p;
            }
            var on = new List<int>();
            foreach (KeyValuePair<int, Vector3> m in lo)
            {
                Vector3 l = m.Value, h = hi[m.Key];
                if (l.x < b.x + Touch && h.x > a.x - Touch && l.y < b.y + Touch && h.y > a.y - Touch && l.z < b.z + Touch && h.z > a.z - Touch) on.Add(m.Key);
            }
            return on;
        }

        /// <summary>Stone k out of line along d by share of the push, turned by share of the turn, and lighter by light.</summary>
        static void Move(Vector3[] v, Color32[] c, int[] of, int k, Vector3 a, Vector3 b, Vector3 d, float high, int seed, float share, float light)
        {
            float way = DamageLook.Hash01(seed + 5) < 0.5f ? -1f : 1f, off = Mathf.Min(Push, high * 0.06f), turn = (DamageLook.Hash01(seed + 9) < 0.5f ? -1f : 1f) * Turn * (off / Push) * share * Mathf.Deg2Rad, cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
            Vector3 mid = (a + b) * 0.5f, push = d * (way * off * share);
            for (int i = 0; i < v.Length; i++)
            {
                if (of[i] != k) continue;
                Vector3 p = v[i] - mid;
                v[i] = mid + push + new Vector3(p.x * cos - p.z * sin, p.y, p.x * sin + p.z * cos);
                c[i] = Mix(c[i], new Color(0.97f, 0.91f, 0.78f), light);
            }
        }

        /// <summary>This share of a top stone at each side does not count as lying under something: the hill's walls run slantwise, and the glowing slab of the next
        /// stone reached into the corner of this one's box.</summary>
        const float Rim = 0.2f;

        /// <summary>A stone of the top course (it reaches the top) with nothing lying over it (a glowing slab, cloth, a plank) but moss, which grows on nearly every stone of the map: the biggest
        /// seen from above, the seed choosing between near equals. -1 when there is none.</summary>
        static int TopStone(Vector3[] v, int[] t, Color32[] c, bool[] stone, int[] of, Vector3[] a, Vector3[] b, bool[] laid, int count, int skip, Vector3 hi, float high, int seed)
        {
            float course = hi.y - Mathf.Max(0.05f, high * 0.12f);
            int best = -1;
            float most = 0f;
            for (int k = 0; k < count; k++)
            {
                if (!laid[k] || k == skip || b[k].y < course) continue;
                Vector3 size = b[k] - a[k];
                float score = size.x * size.z * (0.8f + 0.2f * DamageLook.Hash01(seed + 23 + k));
                if (score <= most) continue;
                float ix = size.x * Rim, iz = size.z * Rim;
                bool covered = false;
                for (int q = 0; q + 2 < t.Length && !covered; q += 3)
                {
                    if (stone[q / 3] || of[t[q]] == k || Moss(c[t[q]])) continue;
                    Vector3 p0 = v[t[q]], p1 = v[t[q + 1]], p2 = v[t[q + 2]], lo = Vector3.Min(p0, Vector3.Min(p1, p2)), up = Vector3.Max(p0, Vector3.Max(p1, p2));
                    covered = up.y >= b[k].y - 0.02f && lo.x < b[k].x - ix && up.x > a[k].x + ix && lo.z < b[k].z - iz && up.z > a[k].z + iz;
                }
                if (covered) continue;
                most = score;
                best = k;
            }
            return best;
        }

        /// <summary>Three stones of different size lie before the side to.</summary>
        static void Foot(Shape s, Vector3[] v, int[] t, bool[] stone, Vector3 lo, Vector3 hi, Vector3 to, int seed, Color mean, float room)
        {
            Vector3 right = Vector3.Cross(Vector3.up, to);
            float reach = float.MinValue, from = float.MaxValue, until = float.MinValue;
            for (int i = 0; i < t.Length; i++)
            {
                if (!stone[i / 3] || v[t[i]].y > lo.y + 0.5f) continue;
                reach = Mathf.Max(reach, Vector3.Dot(v[t[i]], to));
                from = Mathf.Min(from, Vector3.Dot(v[t[i]], right));
                until = Mathf.Max(until, Vector3.Dot(v[t[i]], right));
            }
            if (until - from < 0.2f) return;
            float mid = Mathf.Lerp(from, until, 0.35f + 0.3f * DamageLook.Hash01(seed + 61)), big = Mathf.Min(0.16f, room * 0.45f);
            for (int k = 0; k < 3; k++)
            {
                float size = big * (k == 0 ? 1f : k == 1 ? 0.72f : 0.55f), yaw = 6.283f * DamageLook.Hash01(seed + 71 + k);
                float along = mid + (k == 0 ? 0f : k == 1 ? 0.27f : -0.21f) * (0.85f + 0.4f * DamageLook.Hash01(seed + 81 + k)), off = Mathf.Lerp(size, room - size, k == 2 ? 0.9f : 0.5f * DamageLook.Hash01(seed + 91 + k));
                var x = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                Vector3 up = (Vector3.up + x * 0.16f).normalized, z = Vector3.Cross(x, Vector3.up), ground = right * along + to * (reach + off) + Vector3.up * lo.y;
                Block(s, ground + Vector3.up * (size * 1.05f), (x - up * Vector3.Dot(x, up)).normalized, z, up, size * 0.8f, size * 0.62f, size * 1.3f, size * 0.3f, Mul(mean, 1.1f + 0.1f * k));
            }
        }

        /// <summary>A stone: its front round mid, w and h half its width and height along x and y, deep behind it along z, its front edges cut by bevel. It has no back.</summary>
        static void Block(Shape s, Vector3 mid, Vector3 x, Vector3 y, Vector3 z, float w, float h, float deep, float bevel, Color32 col)
        {
            var p = new Vector3[12];
            for (int k = 0; k < 4; k++)
            {
                float sx = k == 0 || k == 3 ? -1f : 1f, sy = k < 2 ? -1f : 1f;
                p[k] = mid + x * (sx * (w - bevel)) + y * (sy * (h - bevel));
                p[k + 4] = mid + x * (sx * w) + y * (sy * h) - z * bevel;
                p[k + 8] = p[k + 4] - z * deep;
            }
            Vector3 inside = mid - z * ((deep + bevel) * 0.5f);
            void Face(int a, int b, int c, int d)
            {
                Vector3 n = Vector3.Cross(p[b] - p[a], p[c] - p[a]).normalized;
                bool right = Vector3.Dot(n, p[a] - inside) > 0f;
                if (!right) n = -n;
                foreach (int i in right ? new[] { a, b, c, a, c, d } : new[] { a, c, b, a, d, c }) Point(s, p[i], n, (p[i] - inside).normalized, col);
            }
            Face(0, 1, 2, 3);
            for (int k = 0; k < 4; k++)
            {
                int j = (k + 1) % 4;
                Face(k, j, j + 4, k + 4);
                Face(k + 4, j + 4, j + 8, k + 8);
            }
        }

        /// <summary>The points of one loose stone (Block).</summary>
        public const int StonePoints = 54;

        /// <summary>Loose stones that reach out of the cell round the middle, half wide each way, are moved in whole, up against the foot of the thing: outside it may be nothing
        /// to lie on.</summary>
        public static void KeepIn(Shape s, float half)
        {
            for (int from = 0; from + StonePoints <= s.Hairline; from += StonePoints)
            {
                Vector3 lo = s.V[from], hi = lo;
                for (int i = from + 1; i < from + StonePoints; i++) { lo = Vector3.Min(lo, s.V[i]); hi = Vector3.Max(hi, s.V[i]); }
                var by = new Vector3(Mathf.Max(0f, -half - lo.x) - Mathf.Max(0f, hi.x - half), 0f, Mathf.Max(0f, -half - lo.z) - Mathf.Max(0f, hi.z - half));
                if (by == Vector3.zero) continue;
                for (int i = from; i < from + StonePoints; i++) s.V[i] += by;
            }
        }

        static void Point(Shape s, Vector3 p, Vector3 n, Vector3 line, Color32 col)
        {
            s.Tris.Add(s.V.Count);
            s.V.Add(p); s.N.Add(n); s.Line.Add(line); s.C.Add(col);
        }

        static Color32 Mul(Color c, float by) => new Color(Mathf.Min(1f, c.r * by), Mathf.Min(1f, c.g * by), Mathf.Min(1f, c.b * by), 0f);
        static Color32 Mix(Color a, Color b, float t) => new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, 0f);

        /// <summary>A copy of the mesh with the sign on it, in the material most of it has; the mesh itself when it cannot carry one.</summary>
        public static Mesh Signed(Mesh src, int seed, float foot)
        {
            if (src == null || !src.isReadable) return src;
            Color32[] c = src.colors32;
            Vector3[] v = src.vertices;
            Shape s = Make(v, src.triangles, c, seed, foot);
            if (s.V.Count == 0) return src;
            T[] Join<T>(T[] a, List<T> b) { var j = new T[a.Length + b.Count]; a.CopyTo(j, 0); b.CopyTo(j, a.Length); return j; }
            var uv = new List<Vector2>();
            var line = new List<Vector3>();
            src.GetUVs(0, uv);
            src.GetUVs(3, line);
            var m = new Mesh { name = src.name + " weak" };
            if (v.Length + s.V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(Join(v, s.V));   // v and c with the stone out of line
            m.SetNormals(Join(src.normals, s.N));
            m.SetColors(Join(c, s.C));
            if (uv.Count == v.Length) { uv.AddRange(new Vector2[s.V.Count]); m.SetUVs(0, uv); }
            if (line.Count == v.Length) { line.AddRange(s.Line); m.SetUVs(3, line); }
            m.subMeshCount = src.subMeshCount;
            int most = 0;
            for (int k = 1; k < src.subMeshCount; k++) if (src.GetIndexCount(k) > src.GetIndexCount(most)) most = k;
            for (int k = 0; k < src.subMeshCount; k++)
            {
                var t = new List<int>(src.GetTriangles(k));
                if (k == most) foreach (int i in s.Tris) t.Add(v.Length + i);
                m.SetTriangles(t, k, false);
            }
            m.RecalculateBounds();
            return m;
        }
    }
}
