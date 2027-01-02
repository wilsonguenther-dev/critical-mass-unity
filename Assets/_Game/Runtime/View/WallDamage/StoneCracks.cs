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

        /// <summary>A face counts for a side when it looks that way at least so much.</summary>
        const float Facing = 0.4f;
        /// <summary>How far a crack has come through the piece at step 1, 2, 3, and how wide it is there.</summary>
        static readonly float[] Through = { 0f, 0.45f, 0.75f, 1f }, Wide = { 0f, 0.6f, 0.8f, 1f };
        /// <summary>Every eighth line of DamageLook.CrackLines is a crack of its own, the others fork from its corners, in this order.</summary>
        const int Forks = 8, Steps = 8;
        static readonly int[] Corner = { 0, 2, 5, 1, 4, 7, 3, 6 };

        /// <summary>Half the width of a crack at its mouth, for a piece of this size (u).</summary>
        public static float HalfWidth(float size) => Mathf.Clamp(size * 0.016f, 0.034f, 0.066f);

        /// <summary>The cracks of one side at a step: lo to hi is the side, they run along its longer way from its upper end.</summary>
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
            int lines = DamageLook.CrackLines(stage);
            var spine = new Vector2[Steps + 1];
            for (int l = 0; l < lines; l++)
            {
                int main = l / Forks, s = seed + main * 977;
                // the spine is the same at every step; only how much of it is open changes
                float side = 0.25f + 0.5f * DamageLook.Hash01(s + 3);
                if (main % 2 == 1) side = 1f - side;
                bool up = main % 2 == 1;   // every other one comes from the far end to meet it
                float reach = (main == 0 ? 1f : 0.45f + 0.25f * DamageLook.Hash01(s + 5)) * Through[stage];
                for (int k = 0; k <= Steps; k++)
                {
                    float along = k / (float)Steps;
                    spine[k] = At(up ? 1f - along : along, side);
                    side = Mathf.Clamp(side + (k % 2 == 0 ? 1f : -1f) * (0.06f + 0.2f * DamageLook.Hash01(s + 11 + k)) * (DamageLook.Hash01(s + 7) < 0.5f ? 1f : -1f), 0.06f, 0.94f);
                }
                float mouth = half * Wide[stage] * (main == 0 ? 1f : 0.75f);
                int from = l % Forks;
                if (from == 0)
                {
                    float end = reach * Steps;
                    for (int k = 0; k < end; k++)
                    {
                        float t0 = k / end, t1 = Mathf.Min(1f, (k + 1) / end);
                        Vector2 b = k + 1 <= end ? spine[k + 1] : Vector2.Lerp(spine[k], spine[k + 1], end - k);
                        into.Add(new Bit(spine[k], b, Taper(mouth, t0), Taper(mouth, t1)));
                    }
                    continue;
                }
                // a fork: out of a corner of the spine, two bits long
                int c = Corner[from];
                if (c >= reach * Steps) continue;
                Vector2 dir = (spine[c] - spine[c - 1]).normalized, p = spine[c];
                float bend = (from % 2 == 0 ? 1f : -1f) * (40f + 30f * DamageLook.Hash01(s + 31 + from)), wide = Taper(mouth, c / (reach * Steps)) * 0.6f;
                float length = Mathf.Min(across * 0.3f, run * 0.14f) * (0.7f + 0.6f * DamageLook.Hash01(s + 41 + from)) * Wide[stage];
                Vector2 q = p + Turn(dir, bend) * length, r = q + Turn(dir, bend * 0.35f) * (length * 0.8f);
                into.Add(new Bit(p, q, wide, wide * 0.6f));
                into.Add(new Bit(q, r, wide * 0.6f, 0.008f));
            }
        }

        static float Taper(float mouth, float t) => Mathf.Max(0.01f, mouth * (1f - 0.8f * t));
        static Vector2 Turn(Vector2 d, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(d.x * c - d.y * s, d.x * s + d.y * c);
        }

        /// <summary>The cracks laid on the piece v, t at a step: points and triangles, lifted off the stone by lift.</summary>
        public static void Lay(Vector3[] v, int[] t, int seed, int stage, float lift, List<Vector3> points, List<int> tris)
        {
            points.Clear();
            tris.Clear();
            if (v.Length == 0 || t.Length < 3) return;
            Vector3 lo = v[t[0]], hi = lo;
            foreach (int i in t) { lo = Vector3.Min(lo, v[i]); hi = Vector3.Max(hi, v[i]); }
            float half = HalfWidth((hi - lo).magnitude);
            int count = t.Length / 3;
            var n = new Vector3[count];
            for (int k = 0; k < count; k++) n[k] = Vector3.Cross(v[t[k * 3 + 1]] - v[t[k * 3]], v[t[k * 3 + 2]] - v[t[k * 3]]).normalized;
            var bits = new List<Bit>();
            var poly = new List<Vector2>(10);
            var next = new List<Vector2>(10);
            for (int side = 0; side < 6; side++)
            {
                int axis = side / 2, a = axis == 0 ? 2 : 0, b = axis == 1 ? 2 : 1;   // b is the height, except from above
                float sign = side % 2 == 0 ? 1f : -1f;
                Lines(new Vector2(lo[a], lo[b]), new Vector2(hi[a], hi[b]), seed + side * 131, stage, half, bits);
                for (int k = 0; k < count; k++)
                {
                    if (n[k][axis] * sign < Facing) continue;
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
