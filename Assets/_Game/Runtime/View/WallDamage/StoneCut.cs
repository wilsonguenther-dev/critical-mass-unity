using System;
using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.WallDamage
{
    /// <summary>
    /// Cuts a model made of closed bodies (stones, planks, leaves) into places, each a set of flat borders. A body that reaches only a little
    /// over its border stays whole and goes where its middle is; a longer one is cut through there and its cut is closed with a face of its own.
    /// Before, every triangle went whole to the place of its middle: a long stone ended in black splinters up to one and a half units long wherever the cell beside
    /// it was broken out, and one looked into it. Plain arithmetic, no engine call.
    /// </summary>
    public sealed class StoneCut
    {
        /// <summary>A body that reaches no further than this over the border of its place stays whole (u).</summary>
        public const float Whole = 0.35f;
        /// <summary>The cuts of two stones over each other are this far apart at most, each way (u): broken, not sawn.</summary>
        public const float Uneven = 0.10f;
        /// <summary>A cut face is this much darker than the stone round it.</summary>
        public const float CutValue = 0.82f;

        /// <summary>One border: a point p is inside where Dot(Out, p) is at most At. Out has length 1.</summary>
        public readonly struct Border
        {
            public readonly Vector3 Out;
            public readonly float At;
            public Border(Vector3 outward, float at) { Out = outward; At = at; }
            public float Over(Vector3 p) => Out.x * p.x + Out.y * p.y + Out.z * p.z - At;
        }

        public struct Point
        {
            /// <summary>L = the way out for the ink line (UV3 of every stone mesh); without it a piece is drawn without its line.</summary>
            public Vector3 P, N, L;
            public Color32 C;
            public Vector2 UV;
        }

        /// <summary>One place's share: its points, and its triangles for each sub-mesh.</summary>
        public sealed class Share
        {
            public readonly List<Point> Points = new List<Point>();
            public List<int>[] Tris;
            public int Triangles { get { int n = 0; foreach (List<int> t in Tris) n += t.Count / 3; return n; } }
        }

        readonly Point[] _points;
        readonly int _subs;
        readonly List<(int a, int b, int c, int sub)>[] _bodies;
        readonly Vector3[] _middle;

        public int Bodies => _bodies.Length;

        public StoneCut(Point[] points, int[][] tris)
        {
            _points = points;
            _subs = tris.Length;
            int n = points.Length;
            var up = new int[n];
            var at = new Dictionary<Vector3Int, int>(n);
            for (int i = 0; i < n; i++) up[i] = at.TryGetValue(Key(points[i].P), out int same) ? same : at[Key(points[i].P)] = i;
            int Top(int i) { while (up[i] != i) { up[i] = up[up[i]]; i = up[i]; } return i; }
            foreach (int[] t in tris)
                for (int k = 0; k + 2 < t.Length; k += 3)
                {
                    up[Top(t[k + 1])] = Top(t[k]);
                    up[Top(t[k + 2])] = Top(t[k]);
                }
            var of = new Dictionary<int, int>();
            var bodies = new List<List<(int, int, int, int)>>();
            for (int s = 0; s < tris.Length; s++)
                for (int k = 0; k + 2 < tris[s].Length; k += 3)
                {
                    int top = Top(tris[s][k]);
                    if (!of.TryGetValue(top, out int b)) { of[top] = b = bodies.Count; bodies.Add(new List<(int, int, int, int)>()); }
                    bodies[b].Add((tris[s][k], tris[s][k + 1], tris[s][k + 2], s));
                }
            _bodies = bodies.ToArray();
            _middle = new Vector3[_bodies.Length];
            for (int b = 0; b < _bodies.Length; b++)
            {
                Vector3 lo = Vector3.one * 1e9f, hi = Vector3.one * -1e9f;
                foreach ((int i, int j, int k, int _) in _bodies[b])
                {
                    lo = Vector3.Min(lo, Vector3.Min(points[i].P, Vector3.Min(points[j].P, points[k].P)));
                    hi = Vector3.Max(hi, Vector3.Max(points[i].P, Vector3.Max(points[j].P, points[k].P)));
                }
                _middle[b] = (lo + hi) * 0.5f;
            }
        }

        static Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f));

        /// <summary>The places of these map cells in the model's own space: each point belongs to the nearest cell, and what stands outside all of them to
        /// the nearest as well. toSim maps a point of the model to sim x, z (a straight map).</summary>
        public static Border[][] Cells(Func<Vector3, Vector2> toSim, IList<int> cells, int width)
        {
            Vector2 o = toSim(Vector3.zero), x = toSim(new Vector3(1f, 0f, 0f)) - o, y = toSim(new Vector3(0f, 1f, 0f)) - o, z = toSim(new Vector3(0f, 0f, 1f)) - o;
            Vector2 Middle(int i) => new Vector2(i % width + 0.5f, i / width + 0.5f);
            var places = new Border[cells.Count][];
            for (int c = 0; c < cells.Count; c++)
            {
                var all = new List<Border>();
                Vector2 me = Middle(cells[c]);
                for (int d = 0; d < cells.Count; d++)
                {
                    if (d == c) continue;
                    Vector2 it = Middle(cells[d]), to = it - me, half = (it + me) * 0.5f - o;
                    var way = new Vector3(Vector2.Dot(x, to), Vector2.Dot(y, to), Vector2.Dot(z, to));
                    float long1 = way.magnitude;
                    all.Add(new Border(way / long1, Vector2.Dot(half, to) / long1));
                }
                places[c] = all.ToArray();
            }
            return places;
        }

        /// <summary>A box cut into n x n x n places; the outer ones are open to the outside.</summary>
        public static Border[][] Grid(Vector3 lo, Vector3 size, int n)
        {
            var places = new Border[n * n * n][];
            for (int p = 0; p < places.Length; p++)
            {
                int gx = p / (n * n), gy = p / n % n, gz = p % n;
                var all = new List<Border>();
                void Add(Vector3 way, float from, float long1, int g)
                {
                    if (g > 0) all.Add(new Border(way * -1f, -(from + long1 * g / n)));
                    if (g < n - 1) all.Add(new Border(way, from + long1 * (g + 1) / n));
                }
                Add(new Vector3(1f, 0f, 0f), lo.x, size.x, gx);
                Add(new Vector3(0f, 1f, 0f), lo.y, size.y, gy);
                Add(new Vector3(0f, 0f, 1f), lo.z, size.z, gz);
                places[p] = all.ToArray();
            }
            return places;
        }

        /// <summary>The shares of all places together are the whole model: the places must fill the space without lying over each other.</summary>
        public Share[] Cut(Border[][] places)
        {
            var shares = new Share[places.Length];
            for (int s = 0; s < shares.Length; s++)
            {
                shares[s] = new Share { Tris = new List<int>[_subs] };
                for (int k = 0; k < _subs; k++) shares[s].Tris[k] = new List<int>();
            }
            for (int b = 0; b < _bodies.Length; b++)
            {
                int home = Home(places, b);
                if (Reach(places[home], b) <= Whole) { Take(shares[home], b); continue; }
                var skew = new Vector3(Uneven * (2f * Chance(2 * b) - 1f), 0f, Uneven * (2f * Chance(2 * b + 1) - 1f));
                for (int s = 0; s < places.Length; s++) Slice(shares[s], b, places[s], skew);
            }
            return shares;
        }

        static float Chance(int b) => ((uint)(b + 1) * 2654435761u >> 16) / 65535f;

        int Home(Border[][] places, int b)
        {
            int best = 0;
            float least = float.MaxValue;
            for (int s = 0; s < places.Length; s++)
            {
                float over = float.MinValue;
                foreach (Border e in places[s]) over = Mathf.Max(over, e.Over(_middle[b]));
                if (over < least) { least = over; best = s; }
            }
            return best;
        }

        float Reach(Border[] place, int b)
        {
            float over = 0f;
            foreach (Border e in place)
                foreach ((int i, int j, int k, int _) in _bodies[b]) over = Mathf.Max(over, Mathf.Max(e.Over(_points[i].P), Mathf.Max(e.Over(_points[j].P), e.Over(_points[k].P))));
            return over;
        }

        void Take(Share to, int b)
        {
            var map = new Dictionary<int, int>();
            int Put(int i)
            {
                if (!map.TryGetValue(i, out int j)) { map[i] = j = to.Points.Count; to.Points.Add(_points[i]); }
                return j;
            }
            foreach ((int i, int j, int k, int sub) in _bodies[b]) { to.Tris[sub].Add(Put(i)); to.Tris[sub].Add(Put(j)); to.Tris[sub].Add(Put(k)); }
        }

        struct Corner { public Point A, B, C; public int Sub; }

        void Slice(Share to, int b, Border[] place, Vector3 skew)
        {
            var now = new List<Corner>(_bodies[b].Count);
            foreach ((int i, int j, int k, int sub) in _bodies[b]) now.Add(new Corner { A = _points[i], B = _points[j], C = _points[k], Sub = sub });
            var poly = new List<Point>(5);
            foreach (Border whole in place)
            {
                var e = new Border(whole.Out, whole.At + Vector3.Dot(whole.Out, skew));   // all borders move as one, so the shares still meet
                var next = new List<Corner>(now.Count);
                var rim = new List<(Point from, Point to)>();
                int matter = 0;
                foreach (Corner t in now)
                {
                    float a = e.Over(t.A.P), bb = e.Over(t.B.P), c = e.Over(t.C.P);
                    if (a <= 0f && bb <= 0f && c <= 0f) { next.Add(t); continue; }
                    if (a > 0f && bb > 0f && c > 0f) continue;
                    poly.Clear();
                    int leaves = -1, enters = -1;
                    Side(t.A, a, t.B, bb, poly, ref leaves, ref enters);
                    Side(t.B, bb, t.C, c, poly, ref leaves, ref enters);
                    Side(t.C, c, t.A, a, poly, ref leaves, ref enters);
                    if (poly.Count < 3) continue;
                    for (int k = 1; k + 1 < poly.Count; k++) next.Add(new Corner { A = poly[0], B = poly[k], C = poly[k + 1], Sub = t.Sub });
                    if (leaves >= 0 && enters >= 0) { rim.Add((poly[leaves], poly[enters])); matter = t.Sub; }
                }
                Close(rim, e.Out, matter, next);
                now = next;
                if (now.Count == 0) return;
            }
            foreach (Corner t in now)
            {
                int at = to.Points.Count;
                to.Points.Add(t.A); to.Points.Add(t.B); to.Points.Add(t.C);
                to.Tris[t.Sub].Add(at); to.Tris[t.Sub].Add(at + 1); to.Tris[t.Sub].Add(at + 2);
            }
        }

        /// <summary>One side of a triangle, from p on: what of it is inside goes to the shape.</summary>
        static void Side(in Point p, float a, in Point q, float b, List<Point> poly, ref int leaves, ref int enters)
        {
            if (a <= 0f) poly.Add(p);
            if (a <= 0f == b <= 0f) return;
            // Always worked out from the inner end, so that the neighbour over this side gets the very same point.
            Point x = a <= 0f ? Between(p, q, a / (a - b)) : Between(q, p, b / (b - a));
            if (a <= 0f) leaves = poly.Count; else enters = poly.Count;
            poly.Add(x);
        }

        static Point Between(in Point p, in Point q, float t) => new Point
        {
            P = p.P + (q.P - p.P) * t, N = (p.N + (q.N - p.N) * t).normalized, L = Way(p.L, q.L, t), UV = t < 0.5f ? p.UV : q.UV,
            C = new Color32((byte)(p.C.r + (q.C.r - p.C.r) * t), (byte)(p.C.g + (q.C.g - p.C.g) * t), (byte)(p.C.b + (q.C.b - p.C.b) * t), t < 0.5f ? p.C.a : q.C.a),
        };

        /// <summary>The way out between two points: as long as theirs, also where they look apart (a short one draws a thin line).</summary>
        static Vector3 Way(Vector3 a, Vector3 b, float t)
        {
            float length = a.magnitude + (b.magnitude - a.magnitude) * t;
            Vector3 way = (a + (b - a) * t).normalized;
            return (way == Vector3.zero ? a.normalized : way) * length;
        }

        /// <summary>The cut's own face: the ring of cut sides, filled.</summary>
        static void Close(List<(Point from, Point to)> rim, Vector3 outward, int sub, List<Corner> into)
        {
            if (rim.Count < 3) return;
            // Neighbours share their cut points to the last bit (see Side), so even the shortest side is kept: a skipped one leaves a slit.
            Vector3 Same(Vector3 p) => new Vector3(p.x + 0f, p.y + 0f, p.z + 0f);   // no minus zero
            var after = new Dictionary<Vector3, int>();
            for (int i = 0; i < rim.Count; i++) if (!Same(rim[i].from.P).Equals(Same(rim[i].to.P))) after[Same(rim[i].from.P)] = i;
            while (after.Count > 0)
            {
                int first = -1;
                foreach (var kv in after) { first = kv.Value; break; }
                var ring = new List<Vector3>();
                float r = 0f, g = 0f, bl = 0f;
                byte a = rim[first].from.C.a;
                for (Vector3 k = Same(rim[first].from.P); after.TryGetValue(k, out int i); k = Same(rim[i].to.P))
                {
                    after.Remove(k);
                    ring.Add(rim[i].from.P);
                    r += rim[i].from.C.r; g += rim[i].from.C.g; bl += rim[i].from.C.b;
                }
                if (ring.Count < 3) continue;
                float v = CutValue / ring.Count;
                Fill(ring, outward, new Color32((byte)(r * v), (byte)(g * v), (byte)(bl * v), a), sub, into);
            }
        }

        static void Fill(List<Vector3> ring, Vector3 outward, Color32 colour, int sub, List<Corner> into)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 1; i + 1 < ring.Count; i++) sum += Vector3.Cross(ring[i] - ring[0], ring[i + 1] - ring[0]);
            if (Vector3.Dot(sum, outward) < 0f) ring.Reverse();
            Point At(Vector3 p) => new Point { P = p, N = outward, L = outward, C = colour };   // its line lies inside the neighbour until that one is gone
            // Ears off one after the other; a ring that turns back on itself is closed as well as it can be.
            while (ring.Count > 2)
            {
                int ear = -1;
                for (int i = 0; i < ring.Count && ear < 0; i++)
                {
                    Vector3 p = ring[(i + ring.Count - 1) % ring.Count], q = ring[i], s = ring[(i + 1) % ring.Count];
                    if (Vector3.Dot(Vector3.Cross(q - p, s - q), outward) < -1e-9f) continue;
                    bool free = true;
                    for (int k = 0; k < ring.Count && free; k++)
                    {
                        Vector3 o = ring[k];
                        if (o == p || o == q || o == s) continue;
                        free = !(Left(p, q, o, outward) && Left(q, s, o, outward) && Left(s, p, o, outward));
                    }
                    if (free) ear = i;
                }
                if (ear < 0) ear = 0;
                Vector3 u = ring[(ear + ring.Count - 1) % ring.Count], w = ring[ear], x = ring[(ear + 1) % ring.Count];
                into.Add(new Corner { A = At(u), B = At(w), C = At(x), Sub = sub });
                ring.RemoveAt(ear);
            }
        }

        static bool Left(Vector3 a, Vector3 b, Vector3 p, Vector3 outward) => Vector3.Dot(Vector3.Cross(b - a, p - a), outward) > 1e-9f;
    }
}
