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
    /// broken wall only needs Compute again. Pure apart from its own buffers; one instance is used by one thread at a time.</para>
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
        float[] _a = Array.Empty<float>(), _b = Array.Empty<float>();
        int _w, _h;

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

        /// <summary>The texture's bytes (0 none .. 255 darkest), rows from the sim's z0 side. foot: a piece's outline points in its own
        /// frame (null = none known).</summary>
        public byte[] Compute(WorldPlan plan, byte[] cells, sbyte[] lift, double[] height, Func<string, Vector3[]> foot)
        {
            _w = plan.Width * PerUnit;
            _h = plan.Height * PerUnit;
            if (_a.Length != _w * _h) { _a = new float[_w * _h]; _b = new float[_w * _h]; }
            else Array.Clear(_a, 0, _a.Length);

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
                for (int z = z0; z < z0 + PerUnit; z++) for (int x = x0; x < x0 + PerUnit; x++) _a[z * _w + x] = 1f;
            }

            Soften();
            int cols = plan.Width * TexelsPerUnit, rows = plan.Height * TexelsPerUnit;
            var o = new byte[cols * rows];
            for (int z = 0; z < rows; z++)
            for (int x = 0; x < cols; x++)
            {
                int k = z * Fine * _w + x * Fine;
                float v = (_a[k] + _a[k + 1] + _a[k + _w] + _a[k + _w + 1]) * 0.25f;
                o[z * cols + x] = (byte)(Math.Min(1f, v * 1.35f) * Strongest * 255f + 0.5f);
            }
            return o;
        }

        /// <summary>One outline point, three fine texels wide.</summary>
        void Dot(double simX, double simZ)
        {
            int x = (int)Math.Floor(simX * PerUnit), z = (int)Math.Floor(simZ * PerUnit);
            for (int j = Math.Max(0, z - 1); j <= Math.Min(_h - 1, z + 1); j++)
            for (int i = Math.Max(0, x - 1); i <= Math.Min(_w - 1, x + 1); i++) _a[j * _w + i] = 1f;
        }

        void Soften()
        {
            for (int z = 0; z < _h; z++)
            for (int x = 0; x < _w; x++)
            {
                float s = 0;
                for (int k = -Reach; k <= Reach; k++) { int i = x + k; if (i >= 0 && i < _w) s += _a[z * _w + i] * Kernel[k + Reach]; }
                _b[z * _w + x] = s;
            }
            for (int z = 0; z < _h; z++)
            for (int x = 0; x < _w; x++)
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
