using System;
using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// The ground shader's field texture (environment kit v3 README section 8, layout2.fields): 4 texels per unit, RGBA
    /// half, row 0 on the sim z0 side. R = path distance (u), G = feature distance (u, to rim and ledge edges and to the
    /// hub disc circles; capped at 12 u, the macro bands only need it near features), B = dirt mask 0..1 (Biomass and
    /// Corruption sites, 0.4 u soft edge), A = ledge shadow 0..1 (0.5 u band on the lower ground in front of each ledge).
    /// Deterministic; rebaked when the grid changes.
    /// </summary>
    public static class WorldField
    {
        public const int TexelsPerUnit = 4;
        const double GCap = 12.0;
        const double PathW = 1.9;

        public static Color[] Compute(WorldPlan plan, out int cols, out int rows)
        {
            cols = plan.Width * TexelsPerUnit;
            rows = plan.Height * TexelsPerUnit;
            var px = new Color[cols * rows];
            // Feature segments (rim + ledge edges), bucketed on a 4 u grid.
            const int B = 4;
            int bw = plan.Width / B + 1, bh = plan.Height / B + 1;
            var buckets = new List<WorldEdge>[bw * bh];
            void Add(WorldEdge e)
            {
                int x0 = Mathf.Clamp((int)(Math.Min(e.Px, e.Qx) / B), 0, bw - 1), x1 = Mathf.Clamp((int)(Math.Max(e.Px, e.Qx) / B), 0, bw - 1);
                int z0 = Mathf.Clamp((int)(Math.Min(e.Pz, e.Qz) / B), 0, bh - 1), z1 = Mathf.Clamp((int)(Math.Max(e.Pz, e.Qz) / B), 0, bh - 1);
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                    (buckets[z * bw + x] ??= new List<WorldEdge>()).Add(e);
            }
            foreach (WorldEdge e in plan.Rim) Add(e);
            foreach (WorldEdge e in plan.Ledge) Add(e);
            int reach = (int)Math.Ceiling(GCap / B);
            var ledgeSet = new HashSet<WorldEdge>(plan.Ledge);
            for (int j = 0; j < rows; j++)
            {
                double z = (j + 0.5) / TexelsPerUnit;
                for (int i = 0; i < cols; i++)
                {
                    double x = (i + 0.5) / TexelsPerUnit;
                    double r = WorldDresser.PathDist(plan, x, z);
                    double g = GCap;
                    int bx = Mathf.Clamp((int)(x / B), 0, bw - 1), bz = Mathf.Clamp((int)(z / B), 0, bh - 1);
                    for (int zz = Math.Max(0, bz - reach); zz <= Math.Min(bh - 1, bz + reach); zz++)
                    for (int xx = Math.Max(0, bx - reach); xx <= Math.Min(bw - 1, bx + reach); xx++)
                    {
                        List<WorldEdge> l = buckets[zz * bw + xx];
                        if (l == null) continue;
                        foreach (WorldEdge e in l) g = Math.Min(g, WorldDresser.SegDist(x, z, e.Px, e.Pz, e.Qx, e.Qz));
                    }
                    foreach (double[] c in plan.PathDiscs)
                        g = Math.Min(g, Math.Abs(Math.Sqrt((x - c[0]) * (x - c[0]) + (z - c[1]) * (z - c[1])) - c[2]));
                    double b = 0;
                    foreach (double[] s in plan.Sites)
                    {
                        double d = Math.Sqrt((x - s[0]) * (x - s[0]) + (z - s[1]) * (z - s[1]));
                        b = Math.Max(b, 1 - Math.Max(0, Math.Min(1, (d - (s[2] - 0.2)) / 0.4)));
                    }
                    double a = 0;
                    List<WorldEdge> near = buckets[bz * bw + bx];
                    if (near != null)
                        foreach (WorldEdge e in near)
                        {
                            if (!ledgeSet.Contains(e)) continue;
                            double dx = e.Qx - e.Px, dz = e.Qz - e.Pz;
                            double t = ((x - e.Px) * dx + (z - e.Pz) * dz) / (dx * dx + dz * dz);
                            double sN = (x - e.Px) * e.Nx + (z - e.Pz) * e.Nz;
                            if (t >= -0.05 && t <= 1.05 && sN >= 0 && sN <= 0.5) a = Math.Max(a, 1 - sN / 0.5);
                        }
                    px[j * cols + i] = new Color((float)r, (float)g, (float)b, (float)a);
                }
            }
            return px;
        }

        // ------------------------------------------------------------------------------------------- the painted ground (world finish)
        /// <summary>The flat ground plates of the layout that the painted ground draws itself (132 hard-edged discs before), and how
        /// each is painted: radius (u), and into tone (+1 light grass, -1 dark or mossy) or into dirt.</summary>
        static readonly (string piece, double radius, int tone)[] Plates =
        {
            ("env_ground_patch_light", 1.5, 1), ("env_ground_patch_dark", 1.4, -1), ("env_moss_patch", 0.8, -1),
            ("env_dirt_patch", 1.15, 0), ("env_path_ruts", 0.95, 0),
        };

        /// <summary>True for a flat plate the painted ground replaces (WorldView leaves the model out).</summary>
        public static bool IsPlate(string piece)
        {
            foreach (var p in Plates) if (p.piece == piece) return true;
            return false;
        }

        /// <summary>
        /// Turns the field into the painted ground's: G becomes the grass tone (the macro bands' feature distance is not used there)
        /// and the dirt plates and wheel ruts join the dirt in B. Pure; runs on the worker after Compute. Returns the plates painted.
        /// </summary>
        public static int Paint(Color[] px, int cols, int rows, IEnumerable<WorldPlacement> plates)
        {
            for (int i = 0; i < px.Length; i++) px[i].g = 0f;
            Collar(px, cols, rows);
            int n = 0;
            foreach (WorldPlacement p in plates)
                foreach (var (piece, radius, tone) in Plates)
                {
                    if (p.Piece != piece) continue;
                    n++;
                    double reach = radius * 1.4;
                    int i0 = Math.Max(0, (int)((p.SimX - reach) * TexelsPerUnit)), i1 = Math.Min(cols - 1, (int)((p.SimX + reach) * TexelsPerUnit) + 1);
                    int j0 = Math.Max(0, (int)((p.SimZ - reach) * TexelsPerUnit)), j1 = Math.Min(rows - 1, (int)((p.SimZ + reach) * TexelsPerUnit) + 1);
                    for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        double x = (i + 0.5) / TexelsPerUnit, z = (j + 0.5) / TexelsPerUnit;
                        double d = Math.Sqrt((x - p.SimX) * (x - p.SimX) + (z - p.SimZ) * (z - p.SimZ)) + (Noise(x * 1.7, z * 1.7) - 0.5) * 0.9 * radius * 0.55;
                        double t = Math.Max(0, Math.Min(1, (d - radius * 0.55) / (radius * 0.55)));
                        float m = (float)(1 - t * t * (3 - 2 * t));
                        int k = j * cols + i;
                        if (tone == 0) px[k].b = Math.Max(px[k].b, m);
                        else if (m > Math.Abs(px[k].g)) px[k].g = m * tone;
                    }
                }
            return n;
        }

        /// <summary>The hill's ring: its middle, where its stone rim ends, and how wide the grass round it is (u).</summary>
        public const double HillX = 56, HillZ = 40, RingEdge = 5.9, CollarWidth = 2.0;

        /// <summary>No paving within two units of the ring, and darker grass there: the ring stands clear of the yard's own stones, so the
        /// hill is the plainest shape in the picture. (A stone is laid as a whole, by its centre: the extra 0.4 u is half a stone.)</summary>
        static void Collar(Color[] px, int cols, int rows)
        {
            const double reach = RingEdge + CollarWidth + 1.2;
            for (int j = Math.Max(0, (int)((HillZ - reach) * TexelsPerUnit)); j <= Math.Min(rows - 1, (int)((HillZ + reach) * TexelsPerUnit)); j++)
            for (int i = Math.Max(0, (int)((HillX - reach) * TexelsPerUnit)); i <= Math.Min(cols - 1, (int)((HillX + reach) * TexelsPerUnit)); i++)
            {
                double x = (i + 0.5) / TexelsPerUnit - HillX, z = (j + 0.5) / TexelsPerUnit - HillZ, r = Math.Sqrt(x * x + z * z);
                int k = j * cols + i;
                if (r <= RingEdge + CollarWidth + 0.4) px[k].r = 9f;
                double t = Math.Max(0, Math.Min(1, (r - RingEdge - CollarWidth * 0.5) / (CollarWidth * 0.7)));
                px[k].g = (float)Math.Min(px[k].g, -0.9 * (1 - t * t * (3 - 2 * t)));
            }
        }

        /// <summary>Smooth value noise 0..1 on whole numbers (WorldDresser.H32).</summary>
        static double Noise(double x, double z)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(z);
            double a = x - i, b = z - j;
            a = a * a * (3 - 2 * a);
            b = b * b * (3 - 2 * b);
            double H(int u, int v) => (WorldDresser.H32(u, v, 1201) % 1000) / 999.0;
            return (H(i, j) * (1 - a) + H(i + 1, j) * a) * (1 - b) + (H(i, j + 1) * (1 - a) + H(i + 1, j + 1) * a) * b;
        }

        public static Texture2D Bake(WorldPlan plan)
        {
            Color[] px = Compute(plan, out int cols, out int rows);
            return FromPixels(px, cols, rows);
        }

        /// <summary>perf-smooth-1: the texture for pixels Compute made (Compute is pure and runs on a worker thread during the
        /// match-start build; only this part touches the engine).</summary>
        public static Texture2D FromPixels(Color[] px, int cols, int rows)
        {
            var tex = new Texture2D(cols, rows, TextureFormat.RGBAHalf, false, true)
            {
                name = "WorldField", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
            };
            tex.SetPixels(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
