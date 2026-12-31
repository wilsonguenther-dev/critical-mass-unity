using System;
using System.Collections.Generic;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// World finish 4: the soft dark seam where things meet the ground, so walls, trunks, crates and placed blocks stand ON the
    /// island instead of floating over it (Low has no cast shadows at all). One byte a texel, 4 texels a unit, the same rectangle
    /// as the path map; the ground shader multiplies it in.
    /// <para>Drawn from: the outline each model cuts through a plane just over its foot (WorldKitCatalog.Foot), the island's own
    /// ledges, and the grid's standing cells (stacked blocks, barricades, low walls, unbroken breakables), so a dig, a place or a
    /// broken wall only needs Refresh again: it softens only where the outlines differ from the last time, and says where that was
    /// (nowhere, for most digs: a pit has no seam). Pure apart from its own buffers; one instance is used by one thread at a time.</para>
    /// </summary>
    public sealed class ContactShade
    {
        public const int TexelsPerUnit = WorldField.TexelsPerUnit;
        /// <summary>The outline is drawn twice as fine as the texture, then softened over about a quarter of a unit.</summary>
        const int Fine = 2, PerUnit = TexelsPerUnit * Fine, Reach = 5;
        const double Sigma = 0.24;
        /// <summary>The height over a model's pivot where its outline is taken, and the darkest the seam gets (1 = all of the tint).</summary>
        public const float CutHeight = 0.2f;
        public const float Strongest = 0.72f;

        static readonly float[] Kernel = MakeKernel();
        byte[] _now = Array.Empty<byte>(), _was = Array.Empty<byte>(), _out = Array.Empty<byte>();   // the outlines, those of the last time, the texture
        float[] _a = Array.Empty<float>(), _b = Array.Empty<float>();
        int _w, _h;
        bool _known;   // _was and _out hold a finished map

        static float[] MakeKernel()
        {
            var k = new float[2 * Reach + 1];
            float sum = 0;
            for (int i = -Reach; i <= Reach; i++) sum += k[i + Reach] = (float)Math.Exp(-0.5 * i * i / (Sigma * PerUnit * Sigma * PerUnit));
            for (int i = 0; i < k.Length; i++) k[i] /= sum;
            return k;
        }

        /// <summary>True for a standing cell: it rises over the floor beside it and is drawn as a block of its own.</summary>
        public static bool Stands(byte cell, int lift) =>
            cell == Cell.BreakableIntact || cell == Cell.BreakableCracked || cell == Cell.Barricade || cell == Cell.LowWall || (lift > 0 && cell != Cell.Void);

        /// <summary>Pieces that lie flat, hang, or are too small to press on the ground.</summary>
        public static bool Presses(WorldPlacement p)
        {
            if (p.Cat == "sky" || p.Cat == "ground" || p.Cat == "ground_decal" || p.Cat == "cliff" || p.Cat == "edge") return false;
            foreach (string s in Light) if (p.Piece.StartsWith(s, StringComparison.Ordinal)) return false;
            return true;
        }

        static readonly string[] Light = { "env_grass_tuft", "env_flower", "env_pebbles", "env_cloud", "env_sky", "env_waterfall", "env_bridge", "env_lip", "env_cliff", "cm_light_pool" };

        /// <summary>The texture's bytes (0 none .. 255 darkest), rows from the sim's z0 side; a copy, all worked out anew.</summary>
        public byte[] Compute(WorldPlan plan, byte[] cells, sbyte[] lift, double[] height, Func<string, Vector3[]> foot)
        {
            Forget();
            Refresh(plan, cells, lift, height, foot, out _);
            return (byte[])_out.Clone();
        }

        /// <summary>The texture as Refresh left it (its own buffer: read it before the next Refresh).</summary>
        public byte[] Texels => _out;
        /// <summary>The next Refresh works everything out.</summary>
        public void Forget() => _known = false;

        /// <summary>Brings Texels up to date; false when nothing changed. changed: the texels that may differ. foot: a piece's outline
        /// points in its own frame (null = none known).</summary>
        public bool Refresh(WorldPlan plan, byte[] cells, sbyte[] lift, double[] height, Func<string, Vector3[]> foot, out RectInt changed)
        {
            _w = plan.Width * PerUnit;
            _h = plan.Height * PerUnit;
            if (_now.Length != _w * _h)
            {
                _now = new byte[_w * _h];
                _was = new byte[_w * _h];
                _a = new float[_w * _h];
                _b = new float[_w * _h];
                _out = new byte[plan.Width * TexelsPerUnit * plan.Height * TexelsPerUnit];
                _known = false;
            }
            else Array.Clear(_now, 0, _now.Length);

            foreach (WorldPlacement p in plan.Placements)
            {
                if (!Presses(p)) continue;
                Vector3[] pts = foot(p.Piece);
                if (pts == null || pts.Length == 0) continue;
                int cx = (int)Math.Floor(p.SimX), cz = (int)Math.Floor(p.SimZ);
                if (cx < 0 || cz < 0 || cx >= plan.Width || cz >= plan.Height) continue;
                if (height != null && Math.Abs(p.Matrix.m13 - height[cz * plan.Width + cx]) > 0.35 && cells[cz * plan.Width + cx] != Cell.Wall) continue;   // it stands on something else
                Matrix4x4 m = p.Matrix;
                foreach (Vector3 v in pts)
                    Dot(m.m00 * v.x + m.m01 * v.y + m.m02 * v.z + m.m03, -(m.m20 * v.x + m.m21 * v.y + m.m22 * v.z + m.m23));
            }
            foreach (WorldEdge e in plan.Ledge)
            {
                double len = Math.Sqrt((e.Qx - e.Px) * (e.Qx - e.Px) + (e.Qz - e.Pz) * (e.Qz - e.Pz));
                int n = Math.Max(1, (int)(len * PerUnit));
                for (int k = 0; k <= n; k++) Dot(e.Px + (e.Qx - e.Px) * k / n + e.Nx * 0.06, e.Pz + (e.Qz - e.Pz) * k / n + e.Nz * 0.06);
            }
            for (int i = 0; i < cells.Length; i++)
            {
                if (!Stands(cells[i], lift != null ? lift[i] : 0)) continue;
                int x0 = i % plan.Width * PerUnit, z0 = i / plan.Width * PerUnit;
                for (int z = z0; z < z0 + PerUnit; z++) for (int x = x0; x < x0 + PerUnit; x++) _now[z * _w + x] = 1;
            }

            // Where the outlines differ from the last time.
            int left = 0, right = _w - 1, first = 0, last = _h - 1;
            if (_known)
            {
                left = _w; right = -1; first = _h; last = -1;
                for (int z = 0; z < _h; z++)
                {
                    int row = z * _w;
                    if (_now.AsSpan(row, _w).SequenceEqual(_was.AsSpan(row, _w))) continue;
                    first = Math.Min(first, z);
                    last = z;
                    for (int x = 0; x < left; x++) if (_now[row + x] != _was[row + x]) { left = x; break; }
                    for (int x = _w - 1; x > right; x--) if (_now[row + x] != _was[row + x]) { right = x; break; }
                }
            }
            (_now, _was) = (_was, _now);
            _known = true;
            changed = default;
            if (last < 0) return false;

            // The softening carries a change Reach texels out; whole texels of the texture.
            left = Math.Max(0, left - Reach) / Fine * Fine;
            first = Math.Max(0, first - Reach) / Fine * Fine;
            right = Math.Min(_w, (right + Reach + Fine) / Fine * Fine);
            last = Math.Min(_h, (last + Reach + Fine) / Fine * Fine);
            Soften(_was, left, first, right, last);
            int cols = plan.Width * TexelsPerUnit;
            for (int z = first / Fine; z < last / Fine; z++)
            for (int x = left / Fine; x < right / Fine; x++)
            {
                int k = z * Fine * _w + x * Fine;
                float v = (_a[k] + _a[k + 1] + _a[k + _w] + _a[k + _w + 1]) * 0.25f;
                _out[z * cols + x] = (byte)(Math.Min(1f, v * 1.35f) * Strongest * 255f + 0.5f);
            }
            changed = new RectInt(left / Fine, first / Fine, (right - left) / Fine, (last - first) / Fine);
            return true;
        }

        /// <summary>One outline point, three fine texels wide.</summary>
        void Dot(double simX, double simZ)
        {
            int x = (int)Math.Floor(simX * PerUnit), z = (int)Math.Floor(simZ * PerUnit);
            for (int j = Math.Max(0, z - 1); j <= Math.Min(_h - 1, z + 1); j++)
            for (int i = Math.Max(0, x - 1); i <= Math.Min(_w - 1, x + 1); i++) _now[j * _w + i] = 1;
        }

        /// <summary>The outlines softened, into _a, for x0 to x1 and z0 to z1 (ends not included).</summary>
        void Soften(byte[] from, int x0, int z0, int x1, int z1)
        {
            for (int z = Math.Max(0, z0 - Reach); z < Math.Min(_h, z1 + Reach); z++)
            for (int x = x0; x < x1; x++)
            {
                float s = 0;
                for (int k = -Reach; k <= Reach; k++) { int i = x + k; if (i >= 0 && i < _w && from[z * _w + i] != 0) s += Kernel[k + Reach]; }
                _b[z * _w + x] = s;
            }
            for (int z = z0; z < z1; z++)
            for (int x = x0; x < x1; x++)
            {
                float s = 0;
                for (int k = -Reach; k <= Reach; k++) { int j = z + k; if (j >= 0 && j < _h) s += _b[j * _w + x] * Kernel[k + Reach]; }
                _a[z * _w + x] = s;
            }
        }

        /// <summary>Adds the points where triangle abc cuts the plane y = CutHeight, about one every 0.1 u.</summary>
        public static void Cut(Vector3 a, Vector3 b, Vector3 c, List<Vector3> into)
        {
            Vector3 p = default, q = default;
            int n = 0;
            void Side(Vector3 u, Vector3 v)
            {
                if ((u.y > CutHeight) == (v.y > CutHeight)) return;
                Vector3 at = u + (v - u) * ((CutHeight - u.y) / (v.y - u.y));
                if (n++ == 0) p = at; else q = at;
            }
            Side(a, b); Side(b, c); Side(c, a);
            if (n < 2) return;
            int steps = Math.Max(1, (int)Math.Ceiling((q - p).magnitude / 0.1f));
            for (int k = 0; k <= steps; k++) into.Add(p + (q - p) * ((float)k / steps));
        }
    }
}
