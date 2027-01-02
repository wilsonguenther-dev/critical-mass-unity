using System;

namespace CriticalMass.Runtime.Audio.Sound
{
    /// <summary>
    /// The quiet sounds of a place, one at a time: the waterfall, the hill or the leaves, whichever is strongest where the player
    /// looks. They share the voice the water always had: the old one sinks, then the new one rises. Pure; the director feeds it.
    /// </summary>
    public sealed class NearBeds
    {
        public const int Water = 0, Hill = 1, Leaves = 2, Count = 3;
        /// <summary>A new place must be this much stronger than the one playing; sinking and rising take this long.</summary>
        public const float Clearly = 1.3f, FadeSeconds = 0.7f;

        /// <summary>The bed playing now (-1 = none yet) and how far it is up, 0 to 1.</summary>
        public int Now { get; private set; } = -1;
        public float Level { get; private set; }

        public void Reset() { Now = -1; Level = 0f; }

        /// <summary>gains: how strong each bed would be here. Returns the level of the bed playing now, before the ducks.</summary>
        public float Step(float[] gains, float dt)
        {
            int best = 0;
            for (int i = 1; i < Count; i++) if (gains[i] > gains[best]) best = i;
            float step = Math.Max(0f, dt) / FadeSeconds;
            if (Now < 0) Now = best;
            bool leave = best != Now && gains[best] > gains[Now] * Clearly && gains[best] > 0.002f;
            Level = leave ? Math.Max(0f, Level - step) : Math.Min(1f, Level + step);
            if (leave && Level <= 0f) Now = best;
            return gains[Now] * Level;
        }

        /// <summary>The wind is a little stronger toward the rim of the island: 1 inside, up to 1.7 at the edge (r = how far out, 0 to 1).</summary>
        public static float RimWind(double r) => 1f + 0.7f * (float)Math.Max(0, Math.Min(1, (r - 0.55) / 0.4));

        /// <summary>a1-sounds: the shore's water plays at this share of the waterfall's level, heard from this near and far (u).</summary>
        public const float ShoreShare = 0.6f, ShoreNear = 3f, ShoreFar = 18f;
        /// <summary>One shore point for each block of this many cells a side.</summary>
        public const int ShoreBlock = 4;

        /// <summary>a1-sounds (pure; tests): where open water meets land. One point per ShoreBlock square that holds a water
        /// cell beside a walkable one (the middle of the first such cell), written into xs / zs; returns how many. Made once a
        /// scene, no allocation.</summary>
        public static int ShorePoints(byte[] cells, int width, int height, float[] xs, float[] zs)
        {
            if (cells == null || xs == null || zs == null || width <= 0 || height <= 0 || cells.Length < width * height) return 0;
            int n = 0, cap = Math.Min(xs.Length, zs.Length);
            for (int bz = 0; bz < height && n < cap; bz += ShoreBlock)
            for (int bx = 0; bx < width && n < cap; bx += ShoreBlock)
            {
                bool found = false;
                for (int z = bz; z < Math.Min(height, bz + ShoreBlock) && !found; z++)
                for (int x = bx; x < Math.Min(width, bx + ShoreBlock) && !found; x++)
                {
                    if (cells[z * width + x] != CriticalMass.Sim.Core.Cell.Water) continue;
                    if (!Land(cells, width, height, x - 1, z) && !Land(cells, width, height, x + 1, z)
                        && !Land(cells, width, height, x, z - 1) && !Land(cells, width, height, x, z + 1)) continue;
                    xs[n] = x + 0.5f;
                    zs[n++] = z + 0.5f;
                    found = true;
                }
            }
            return n;
        }

        static bool Land(byte[] cells, int width, int height, int x, int z)
        {
            if (x < 0 || z < 0 || x >= width || z >= height) return false;
            byte c = cells[z * width + x];
            return c == CriticalMass.Sim.Core.Cell.Floor || c == CriticalMass.Sim.Core.Cell.Bridge || c == CriticalMass.Sim.Core.Cell.BreakableDestroyed;
        }
    }
}
