using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.WallDamage
{
    /// <summary>
    /// Cracks that run over a struck piece: on each of its sides jagged wedges go in from the edge and fork, laid on the stones they cross, so the stone,
    /// its colours and its ink lines stay as they are. Each step keeps the cracks of the step before, longer and wider, and adds more; at the last one they go
    /// right through. Plain arithmetic, no engine call; the same seed gives the same cracks.
    /// </summary>
    public static class StoneCracks
    {
        /// <summary>One straight bit of a crack on a side, flat: from A to B, half as wide as HalfA and HalfB say.</summary>
        public readonly struct Bit
        {
            public readonly Vector2 A, B;
            public readonly float HalfA, HalfB;
            public Bit(Vector2 a, Vector2 b, float halfA, float halfB) { A = a; B = b; HalfA = halfA; HalfB = halfB; }
        }

        /// <summary>A face looks up when it looks so much that way. Cracks lie on the outer share of the piece, not on every ledge and joint inside.</summary>
        const float LooksUp = 0.8f, OuterShare = 0.3f, TopShare = 0.2f;
        /// <summary>The directions round the piece in which its reach is measured.</summary>
        const int Ways = 16;
        /// <summary>How far the crack has come through the piece at step 1, 2, 3, and how wide it is there.</summary>
        static readonly float[] Through = { 0f, 0.45f, 0.75f, 1f }, Wide = { 0f, 0.6f, 0.8f, 1f };
        /// <summary>The first line of DamageLook.CrackLines is the crack, the others are branches out of its corners, in this order.</summary>
        static readonly int[] Corner = { 0, 2, 5, 3, 6 };
        const int Steps = 8;

        /// <summary>Half the width of the crack at its mouth, for a piece of this size (u).</summary>
        public static float HalfWidth(float size) => Mathf.Clamp(size * 0.0141f, 0.03f, 0.058f);

        /// <summary>The crack of one side at a step: lo to hi is the side, it runs along its longer way from its upper end. One line with a few branches, all of
        /// one piece: no bit stands alone.</summary>
        public static void Lines(Vector2 lo, Vector2 hi, int seed, int stage, float half, List<Bit> into)
        {
            into.Clear();
            if (stage <= 0) return;
            stage = Mathf.Min(stage, 3);
            Vector2 size = hi - lo;
            bool tall = size.y >= size.x;
            float run = tall ? size.y : size.x, across = tall ? size.x : size.y;
            if (run < 0.05f || across < 0.05f) return;
            Vector2 At(float along, float side) => tall ? new Vector2(lo.x + side * across, hi.y - along * run) : new Vector2(hi.x - along * run, lo.y + side * across);
            // the line is the same at every step; only how much of it is open changes
            var spine = new Vector2[Steps + 1];
            float at = 0.3f + 0.4f * DamageLook.Hash01(seed + 3), first = DamageLook.Hash01(seed + 7) < 0.5f ? 1f : -1f;
            for (int k = 0; k <= Steps; k++)
            {
                spine[k] = At(k / (float)Steps, at);
                at = Mathf.Clamp(at + (k % 2 == 0 ? first : -first) * (0.06f + 0.2f * DamageLook.Hash01(seed + 11 + k)), 0.06f, 0.94f);
            }
            float mouth = half * Wide[stage], end = Through[stage] * Steps;
            for (int k = 0; k < end; k++)
                into.Add(new Bit(spine[k], k + 1 <= end ? spine[k + 1] : Vector2.Lerp(spine[k], spine[k + 1], end - k), Taper(mouth, k / end), Taper(mouth, Mathf.Min(1f, (k + 1) / end))));
            for (int l = 1; l < DamageLook.CrackLines(stage) && l < Corner.Length; l++)
            {
                int c = Corner[l];
                if (c >= end) continue;
                // out of the corner's outer side, where a stone would split
                Vector2 came = (spine[c] - spine[c - 1]).normalized, goes = (spine[c + 1] - spine[c]).normalized, p = spine[c];
                float bend = (Cross(came, goes) >= 0f ? -1f : 1f) * (18f + 22f * DamageLook.Hash01(seed + 31 + l)), wide = Taper(mouth, c / end) * 0.6f;
                float length = Mathf.Min(across * 0.3f, run * 0.14f) * (0.8f + 0.6f * DamageLook.Hash01(seed + 41 + l)) * Wide[stage];
                Vector2 q = p + Turn(came, bend) * length, r = q + Turn(came, bend * 0.3f) * (length * 0.8f);
                into.Add(new Bit(p, q, wide, wide * 0.5f));
                into.Add(new Bit(q, r, wide * 0.5f, Mathf.Min(0.003f, wide * 0.5f)));
            }
        }

        /// <summary>So many bits of Lines are the crack itself; its branches come after them.</summary>
        static int SpineBits(int stage) => Mathf.CeilToInt(Through[Mathf.Clamp(stage, 0, 3)] * Steps);

        /// <summary>Thick where the blow landed, running out thin.</summary>
        static float Taper(float mouth, float t) => mouth * (0.16f + 0.84f * Mathf.Pow(1f - t, 1.8f));

        /// <summary>The one side a face belongs to (x and -x, up, z and -z), -1 = none: a bevel or a slanted wall that took the cracks of two sides showed scraps of
        /// both. The bevel of a joint in the middle goes with the side it lies on, so the crack runs on over the joint; what faces another stone inside has none.</summary>
        static int SideOf(Vector3 n, Vector3 p, Vector3 lo, Vector3 hi, float[] reach)
        {
            if (Mathf.Abs(n.y) > LooksUp) return n.y > 0f && p.y >= hi.y - TopShare * (hi.y - lo.y) ? 2 : -1;
            int x = n.x > 0f ? 0 : 1, z = n.z > 0f ? 4 : 5, way = Mathf.RoundToInt(Mathf.Atan2(n.z, n.x) / (2f * Mathf.PI) * Ways + Ways) % Ways;
            // the line between two sides lies 10 degrees off the diagonal: the two faces of a wall that stands on it get a crack each, not one round their corner
            bool mostX = Mathf.Abs(n.x - 0.176f * n.z) >= Mathf.Abs(n.z + 0.176f * n.x);
            Vector3 d = Way(way);
            // a flat slanted wall has no depth, so both sides of this are the same number: without the small step the rounding of the machine chose whether it cracks
            if (Vector3.Dot(p, d) >= reach[way] - OuterShare * (reach[way] + reach[(way + Ways / 2) % Ways]) - 1e-4f) return mostX ? x : z;
            bool outX = Mathf.Abs(n.x) > 0.4f && (x == 0 ? hi.x - p.x : p.x - lo.x) <= OuterShare * (hi.x - lo.x);
            bool outZ = Mathf.Abs(n.z) > 0.4f && (z == 4 ? hi.z - p.z : p.z - lo.z) <= OuterShare * (hi.z - lo.z);
            return outX && (mostX || !outZ) ? x : outZ ? z : -1;
        }

        static Vector3 Way(int k) => new Vector3(Mathf.Cos(k * 2f * Mathf.PI / Ways), 0f, Mathf.Sin(k * 2f * Mathf.PI / Ways));

        static Vector2 Turn(Vector2 d, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(d.x * c - d.y * s, d.x * s + d.y * c);
        }

        /// <summary>The cracks laid on the piece v, t at a step: points and triangles, lifted off the stone by lift. hair: only the one line without branches, this half as wide (u); 0 = the crack of a blow, by the size of the piece. pull: gets the way from each point to the middle of its crack.</summary>
        public static void Lay(Vector3[] v, int[] t, int seed, int stage, float lift, List<Vector3> points, List<int> tris, float hair = 0f, List<Vector3> pull = null)
        {
            points.Clear();
            tris.Clear();
            pull?.Clear();
            if (v.Length == 0 || t.Length < 3) return;
            Vector3 lo = v[t[0]], hi = lo;
            foreach (int i in t) { lo = Vector3.Min(lo, v[i]); hi = Vector3.Max(hi, v[i]); }
            float half = hair > 0f ? hair : HalfWidth((hi - lo).magnitude);
            int count = t.Length / 3;
            var n = new Vector3[count];
            var of = new int[count];
            var reach = new float[Ways];
            for (int w = 0; w < Ways; w++)
            {
                Vector3 d = Way(w);
                reach[w] = float.NegativeInfinity;
                foreach (int i in t) reach[w] = Mathf.Max(reach[w], Vector3.Dot(v[i], d));
            }
            for (int k = 0; k < count; k++)
            {
                Vector3 p0 = v[t[k * 3]], p1 = v[t[k * 3 + 1]], p2 = v[t[k * 3 + 2]];
                n[k] = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                of[k] = n[k] == Vector3.zero ? -1 : SideOf(n[k], (p0 + p1 + p2) / 3f, lo, hi, reach);
            }
            var bits = new List<Bit>();
            var poly = new List<Vector2>(10);
            var next = new List<Vector2>(10);
            for (int side = 0; side < 6; side++)
            {
                if (side == 3) continue;   // nobody sees it from below
                int axis = side / 2, a = axis == 0 ? 2 : 0, b = axis == 1 ? 2 : 1;   // b is the height, except from above
                // as far as this side's own faces go: a slanted wall fills only a part of the piece's box
                Vector2 from = new Vector2(float.MaxValue, float.MaxValue), to = -from;
                for (int i = 0; i < count * 3; i++)
                {
                    if (of[i / 3] != side) continue;
                    var q = new Vector2(v[t[i]][a], v[t[i]][b]);
                    from = Vector2.Min(from, q);
                    to = Vector2.Max(to, q);
                }
                if (from.x > to.x) continue;
                Lines(from, to, seed + side * 131, stage, half, bits);
                if (hair > 0f) bits.RemoveRange(SpineBits(stage), bits.Count - SpineBits(stage));
                for (int k = 0; k < count; k++)
                {
                    if (of[k] != side) continue;
                    Vector3 p0 = v[t[k * 3]], p1 = v[t[k * 3 + 1]], p2 = v[t[k * 3 + 2]];
                    Vector2 q0 = new Vector2(p0[a], p0[b]), q1 = new Vector2(p1[a], p1[b]), q2 = new Vector2(p2[a], p2[b]);
                    Vector2 tl = Vector2.Min(q0, Vector2.Min(q1, q2)), th = Vector2.Max(q0, Vector2.Max(q1, q2));
                    float turn = Cross(q1 - q0, q2 - q0);
                    if (Mathf.Abs(turn) < 1e-7f) continue;
                    foreach (Bit s in bits)
                    {
                        float w = Mathf.Max(s.HalfA, s.HalfB);
                        if (Mathf.Min(s.A.x, s.B.x) - w > th.x || Mathf.Max(s.A.x, s.B.x) + w < tl.x || Mathf.Min(s.A.y, s.B.y) - w > th.y || Mathf.Max(s.A.y, s.B.y) + w < tl.y) continue;
                        Vector2 d = (s.B - s.A).normalized, o = new Vector2(-d.y, d.x);
                        poly.Clear();
                        poly.Add(s.A - o * s.HalfA); poly.Add(s.B - o * s.HalfB); poly.Add(s.B + d * (s.HalfB * 0.6f)); poly.Add(s.B + o * s.HalfB); poly.Add(s.A + o * s.HalfA);
                        if (!Keep(poly, next, q0, q1, turn) || !Keep(poly, next, q1, q2, turn) || !Keep(poly, next, q2, q0, turn)) continue;
                        int first = points.Count;
                        foreach (Vector2 q in poly)
                        {
                            Vector3 p = Vector3.zero;
                            p[a] = q.x;
                            p[b] = q.y;
                            p[axis] = p0[axis] - (n[k][a] * (q.x - q0.x) + n[k][b] * (q.y - q0.y)) / n[k][axis];
                            points.Add(p + n[k] * lift);
                            if (pull == null) continue;
                            // the way from here to the middle of the crack, along the stone: half of it, and the crack is half as wide
                            Vector2 in2 = -o * Vector2.Dot(q - s.A, o);
                            Vector3 w3 = Vector3.zero;
                            w3[a] = in2.x;
                            w3[b] = in2.y;
                            w3[axis] = -(n[k][a] * in2.x + n[k][b] * in2.y) / n[k][axis];
                            pull.Add(w3);
                        }
                        for (int j = 1; j + 1 < poly.Count; j++)
                        {
                            bool right = Vector3.Dot(Vector3.Cross(points[first + j] - points[first], points[first + j + 1] - points[first]), n[k]) >= 0f;
                            tris.Add(first); tris.Add(first + (right ? j : j + 1)); tris.Add(first + (right ? j + 1 : j));
                        }
                    }
                }
            }
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        /// <summary>What of the shape lies on the triangle's side of the line a to b.</summary>
        static bool Keep(List<Vector2> poly, List<Vector2> next, Vector2 a, Vector2 b, float turn)
        {
            next.Clear();
            float s = turn > 0f ? 1f : -1f;
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 p = poly[i], q = poly[(i + 1) % poly.Count];
                float dp = Cross(b - a, p - a) * s, dq = Cross(b - a, q - a) * s;
                if (dp >= 0f) next.Add(p);
                if (dp >= 0f != dq >= 0f) next.Add(p + (q - p) * (dp / (dp - dq)));
            }
            poly.Clear();
            poly.AddRange(next);
            return poly.Count >= 3;
        }
    }
}
