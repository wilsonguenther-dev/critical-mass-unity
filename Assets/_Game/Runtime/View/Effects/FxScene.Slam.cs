using System;
using UnityEngine;

namespace CriticalMass.Runtime.View.Effects
{
    /// <summary>
    /// The grown kaiju's slam on the ground. Everything here lies on what is really there: a crack or a stretch of the dust ring
    /// is walked over the cells and ends where the ground ends, so nothing hangs over the sky or the water. The reach is the
    /// slam's real radius (the telegraph's): the longest crack and the ring's outer edge end exactly on it, never past it.
    /// </summary>
    public sealed partial class FxScene
    {
        public const int SlamCracks = 8, SlamStones = 12, SlamPuffs = 12, SlamRingSegments = 36;
        /// <summary>A crack does not climb or fall more than this from one step to the next (u): it ends at a ledge.</summary>
        public const float CrackStep = 0.5f;
        public const byte RingOnGround = 7;

        /// <summary>The dark in a crack: warm, so it reads as depth in the ground and not as ink.</summary>
        public static readonly Color32 CrackDark = new Color32(48, 36, 42, 255);

        private readonly Vector3[] _crack = new Vector3[5];
        private readonly Vector3[] _net = new Vector3[SlamCracks * 4];
        private readonly float[] _netShare = new float[SlamCracks * 4];

        private void SpawnSlam(double t, double x, double z, float R, uint seed)
        {
            double h = Ground(x, z);
            Vector3 c = W(x, h, z);
            bool calm = FeelGate.ReduceMotion;
            AddRing(t, c, 0.4f, R, 0.62f, S(calm ? 0.5 : 0.36), DustOf(GroundKinds.At(_map, x, z)), RingOnGround);
            AddRing(t + S(0.05), c, 0.2f, R * 0.7f, 0.3f, S(0.3), Warn, RingOnGround);
            AddMark(t, c, R, 0, seed, calm ? 0.0 : S(0.09), S(Dressing.GroundMarks.Kept ? HandedOver : 7.0));
            for (int k = 0; k < SlamPuffs; k++)
            {
                float a = (k + R01(seed, (uint)k) * 0.6f) / SlamPuffs * Mathf.PI * 2f, d = R * (0.62f + 0.3f * R01(seed, (uint)k + 90));
                double px = x + Math.Cos(a) * d, pz = z + Math.Sin(a) * d;
                if (!IsGround(px, pz)) continue;
                AddPuff(t + S(0.03 * (k % 3)), W(px, Ground(px, pz) + 0.2, pz), seed, (uint)k, 0.62f, DustMid, 1);
            }
            // What lies about jumps where it lies: up, hardly sideways, in the stuff of the ground under it.
            int stones = calm ? SlamStones / 3 : SlamStones;
            for (int k = 0; k < stones; k++)
            {
                float a = (k + 0.7f * R01(seed, (uint)k + 40)) / stones * Mathf.PI * 2f, d = R * (0.2f + 0.68f * R01(seed, (uint)k + 50));
                double px = x + Math.Cos(a) * d, pz = z + Math.Sin(a) * d;
                if (!IsGround(px, pz)) continue;
                AddChunk(t + S(0.012 * d), W(px, Ground(px, pz) + 0.12, pz), 0.05f, seed, (uint)k, ChunkOf(GroundKinds.At(_map, px, pz)), 1.05f, 0.24f);
            }
        }

        /// <summary>All of a mark of this size lies on the painted ground, so the paint can take it over.</summary>
        private bool WholeOnPaint(Vector3 p, float size)
        {
            double x = SimX(p), z = SimZ(p), hx = x - Dressing.WorldField.HillX, hz = z - Dressing.WorldField.HillZ, near = Dressing.WorldField.RingEdge + size;
            if (_map.Hill != null && hx * hx + hz * hz < near * near) return false;
            for (int k = 0; k < 16; k++)
            {
                double a = k * Math.PI / 4, d = k < 8 ? size : size * 0.5;
                byte c = CellAt(x + Math.Cos(a) * d, z + Math.Sin(a) * d);
                if (c != Sim.Core.Cell.Floor && c != Sim.Core.Cell.BreakableDestroyed) return false;
            }
            return true;
        }

        /// <summary>How far one can go in a straight line from a to b (sim x, z) with ground underfoot all the way: 0 to 1.</summary>
        public float GroundShare(double ax, double az, double bx, double bz)
        {
            const int n = 6;
            double was = Ground(ax, az);
            if (!IsGround(ax, az)) return 0f;
            for (int k = 1; k <= n; k++)
            {
                double x = ax + (bx - ax) * k / n, z = az + (bz - az) * k / n;
                double h = IsGround(x, z) ? Ground(x, z) : double.NaN;
                if (Math.Abs(h - was) <= CrackStep) { was = h; continue; }
                // the edge lies inside this step: close in on it
                double lo = (k - 1) / (double)n, hi = k / (double)n;
                for (int j = 0; j < 4; j++)
                {
                    double m = (lo + hi) * 0.5, mx = ax + (bx - ax) * m, mz = az + (bz - az) * m;
                    if (IsGround(mx, mz) && Math.Abs(Ground(mx, mz) - was) <= CrackStep) lo = m; else hi = m;
                }
                return (float)lo;
            }
            return 1f;
        }

        /// <summary>
        /// The shattered ground of a slam: a net of cracks round the middle (three uneven rings joined by eight spokes, no star
        /// and no pane), the plates between them tipped a little lighter or darker, and spokes that run out to a point, the
        /// longest exactly to the slam's reach. Every line is walked over the ground and ends where it ends. At most 280 vertices.
        /// </summary>
        private void DrawCrack(FxMeshBuilder g, Vector3 c, float size, float rot, uint seed, float fade)
        {
            double x = SimX(c), z = SimZ(c);
            if (size <= 0.01f || !IsGround(x, z)) return;
            float lift = c.y - (float)Ground(x, z), wide = 0.04f + 0.019f * size;
            for (int k = 0; k < SlamCracks; k++)
            for (int j = 0; j < 4; j++)
            {
                float r = j == 3 ? size * (k == 0 ? 1f : 0.76f + 0.24f * R01(seed, (uint)k + 320))
                    : size * (j == 0 ? 0.17f : j == 1 ? 0.4f : 0.64f) * (0.78f + 0.4f * R01(seed, (uint)(k * 4 + j) + 330));
                float a = rot + (k + 0.55f * (R01(seed, (uint)(k * 4 + j) + 370) - 0.5f)) * Mathf.PI * 2f / SlamCracks;
                double qx = x + Math.Cos(a) * r, qz = z + Math.Sin(a) * r;
                double fx = j == 0 ? x : SimX(_net[k * 4 + j - 1]), fz = j == 0 ? z : SimZ(_net[k * 4 + j - 1]);
                float share = j > 0 && _netShare[k * 4 + j - 1] < 1f ? 0f : GroundShare(fx, fz, qx, qz);
                qx = fx + (qx - fx) * share; qz = fz + (qz - fz) * share;
                _netShare[k * 4 + j] = share;
                _net[k * 4 + j] = W(qx, Ground(qx, qz) + lift, qz);
            }
            for (int k = 0; k < SlamCracks; k++)   // the plates, under the lines
            {
                int o = k * 4, p = (k + 1) % SlamCracks * 4, j = k % 3 == 2 ? 1 : 0;
                if (_netShare[o + j + 1] < 1f || _netShare[p + j + 1] < 1f || !g.Room(4, 6)) continue;
                Color32 col = A(k % 2 == 0 ? CrackDark : DustLight, fade * (k % 2 == 0 ? 0.2f : 0.16f));
                int v = g.V(_net[o + j], col);
                g.V(_net[p + j], col); g.V(_net[p + j + 1], col); g.V(_net[o + j + 1], col);
                g.T(v, v + 1, v + 2); g.T(v, v + 2, v + 3);
            }
            for (int k = 0; k < SlamCracks; k++)   // the spokes
            {
                int n = 0;
                for (int j = 0; j < 4 && _netShare[k * 4 + j] > 0.05f; j++) { _crack[n++] = _net[k * 4 + j]; if (_netShare[k * 4 + j] < 1f) break; }
                if (n < 2) continue;
                Ribbon(g, n, 3, wide * 1.05f, wide * 0.6f, A(DustMid, fade * 0.38f));
                Ribbon(g, n, 3, wide, 0f, A(CrackDark, fade * 0.92f));
            }
            for (int j = 0; j < 3; j++)   // from spoke to spoke: the inner ring whole, the outer ones broken
            for (int k = 0; k < SlamCracks; k++)
            {
                if (R01(seed, (uint)(j * 8 + k) + 410) > (j == 0 ? 1f : j == 1 ? 0.7f : 0.3f)) continue;
                int o = k * 4 + j, p = (k + 1) % SlamCracks * 4 + j;
                if (_netShare[o] < 1f || _netShare[p] < 1f) continue;
                double mx = (SimX(_net[o]) + SimX(_net[p])) * 0.5, mz = (SimZ(_net[o]) + SimZ(_net[p])) * 0.5;
                double bend = 1.0 + 0.28 * (R01(seed, (uint)(j * 8 + k) + 440) - 0.35);
                mx = x + (mx - x) * bend; mz = z + (mz - z) * bend;
                if (GroundShare(SimX(_net[o]), SimZ(_net[o]), mx, mz) < 1f || GroundShare(mx, mz, SimX(_net[p]), SimZ(_net[p])) < 1f) continue;
                _crack[0] = _net[o]; _crack[1] = W(mx, Ground(mx, mz) + lift, mz); _crack[2] = _net[p];
                Ribbon(g, 3, 9, wide * (j == 0 ? 0.7f : j == 1 ? 0.6f : 0.42f), 0f, A(CrackDark, fade * 0.9f));
            }
        }

        /// <summary>The walked line as a band that narrows to nothing at its full length (and stays open where an edge cut it off).</summary>
        private void Ribbon(FxMeshBuilder g, int n, int steps, float wide, float aside, Color32 col)
        {
            if (!g.Room(n * 2, (n - 1) * 6)) return;
            int first = 0;
            for (int j = 0; j < n; j++)
            {
                Vector3 d = _crack[Mathf.Min(n - 1, j + 1)] - _crack[Mathf.Max(0, j - 1)];
                Vector3 side = Vector3.Cross(Vector3.up, d.normalized);
                float w = wide * (1f - (float)j / steps) + 0.006f;
                Vector3 p = _crack[j] + side * (aside * (1f - (float)j / steps));
                int v = g.V(p - side * w, col);
                g.V(p + side * w, col);
                if (j == 0) { first = v; continue; }
                int i = first + (j - 1) * 2;
                g.T(i, i + 2, i + 3);
                g.T(i, i + 3, i + 1);
            }
        }

        /// <summary>A soft, broken ring of dust that runs out over the ground only: 3 vertices a step, none where there is no ground.</summary>
        private void DrawDustRing(FxMeshBuilder g, in Ring r, float t, float lift)
        {
            float e = FeelGate.ReduceMotion ? 1f : 1f - (1f - t) * (1f - t) * (1f - t);
            float outer = Mathf.Lerp(r.R0, r.R1, e), wd = Mathf.Min(outer, r.Width * (1f - 0.45f * t)), fade = (1f - t * t) * 0.85f * (r.Col.a / 255f);
            const int seg = SlamRingSegments;
            if (!g.Room((seg + 1) * 3, seg * 12)) return;
            double x = SimX(r.P), z = SimZ(r.P);
            uint seed = (uint)(r.R1 * 977f);
            bool had = false;
            float hadY = 0f;
            for (int k = 0; k <= seg; k++)
            {
                float a = k % seg * Mathf.PI * 2f / seg, j = R01(seed, (uint)(k % seg) + 7);
                float o = outer * (1f - 0.07f * j), m = o - wd * (0.4f + 0.2f * j), n = Mathf.Max(0f, o - wd);
                float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                double mx = x + cos * m, mz = z + sin * m;
                bool on = IsGround(mx, mz) && IsGround(x + cos * o, z + sin * o);
                float y = on ? (float)Ground(mx, mz) + lift : 0f;
                if (on)
                {
                    Color32 none = A(r.Col, 0f);
                    int v = g.V(new Vector3((float)(x + cos * n), y, -(float)(z + sin * n)), none);
                    g.V(new Vector3((float)mx, y, -(float)mz), A(r.Col, fade * (0.5f + 0.5f * j)));
                    g.V(new Vector3((float)(x + cos * o), y, -(float)(z + sin * o)), none);
                    if (had && Mathf.Abs(hadY - y) < CrackStep)
                    {
                        g.T(v - 3, v, v + 1); g.T(v - 3, v + 1, v - 2);
                        g.T(v - 2, v + 1, v + 2); g.T(v - 2, v + 2, v - 1);
                    }
                }
                had = on; hadY = y;
            }
        }
    }
}
