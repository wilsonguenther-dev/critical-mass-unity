using System;
using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// World finish: marks painted into the ground instead of flat plates laid on it. Pools and puddles were blue discs with a
    /// hard white ring; here they are a distance map the ground shader turns into damp earth, shallows and deep water
    /// (CMGroundMarks.hlsl). It shares the contact shade's texture (red = seam, green = water), so it costs no extra read. Pure;
    /// runs on a worker.
    /// </summary>
    public static class GroundMarks
    {
        public const string Puddle = "env_puddle", Shrine = "cm_shrine_core";
        /// <summary>The puddle plate's half sizes, and the shrine's pool in its own model (under its little waterfall): middle and radius.</summary>
        public const float PuddleX = 0.72f, PuddleZ = 0.42f, ShrinePoolZ = 3.3f, ShrinePoolRadius = 0.92f;
        /// <summary>How far from the waterline the map reaches, each way (u).</summary>
        public const float Shore = 0.5f;

        public struct Pool { public float X, Z, AlongX, AlongZ, HalfLong, HalfShort; }

        /// <summary>Every pool of a plan, sim space.</summary>
        public static List<Pool> Pools(WorldPlan plan)
        {
            var o = new List<Pool>();
            foreach (WorldPlacement p in plan.Placements)
            {
                if (p.Piece != Puddle && p.Piece != Shrine) continue;
                bool puddle = p.Piece == Puddle;
                Vector3 at = p.Matrix.MultiplyPoint3x4(puddle ? Vector3.zero : new Vector3(0f, 0f, ShrinePoolZ));
                Vector3 along = p.Matrix.MultiplyVector(new Vector3(1f, 0f, 0f));
                float size = Mathf.Max(1e-4f, along.magnitude);
                o.Add(new Pool
                {
                    X = at.x, Z = -at.z, AlongX = along.x / size, AlongZ = -along.z / size,
                    HalfLong = size * (puddle ? PuddleX : ShrinePoolRadius), HalfShort = size * (puddle ? PuddleZ : ShrinePoolRadius),
                });
            }
            return o;
        }

        /// <summary>How far inside a pool a point lies (u, negative outside; near enough for an oval).</summary>
        public static float Inside(in Pool p, float x, float z)
        {
            float dx = x - p.X, dz = z - p.Z, a = (dx * p.AlongX + dz * p.AlongZ) / p.HalfLong, b = (-dx * p.AlongZ + dz * p.AlongX) / p.HalfShort;
            float k = Mathf.Sqrt(a * a + b * b), g = Mathf.Sqrt(a * a / (p.HalfLong * p.HalfLong) + b * b / (p.HalfShort * p.HalfShort));
            return k < 1e-3f ? p.HalfShort : (1f - k) * k / Mathf.Max(1e-4f, g);
        }

        /// <summary>RGBA bytes for the ground: the seam in red (or none), water in green.</summary>
        public static byte[] Compute(WorldPlan plan, byte[] seam, int cols, int rows, bool water)
        {
            var o = new byte[cols * rows * 4];
            if (seam != null && seam.Length == cols * rows) for (int i = 0; i < seam.Length; i++) o[i * 4] = seam[i];
            const int T = ContactShade.TexelsPerUnit;
            if (water)
                foreach (Pool p in Pools(plan))
                {
                    float reach = Mathf.Max(p.HalfLong, p.HalfShort) + Shore + 0.3f;
                    for (int j = Math.Max(0, (int)((p.Z - reach) * T)); j <= Math.Min(rows - 1, (int)((p.Z + reach) * T)); j++)
                    for (int i = Math.Max(0, (int)((p.X - reach) * T)); i <= Math.Min(cols - 1, (int)((p.X + reach) * T)); i++)
                    {
                        float v = Mathf.Clamp01(0.5f + 0.5f * Inside(p, (i + 0.5f) / T, (j + 0.5f) / T) / Shore);
                        int k = (j * cols + i) * 4 + 1;
                        o[k] = (byte)Math.Max(o[k], (int)(v * 255f + 0.5f));
                    }
                }
            return o;
        }

        /// <summary>The triangles of the shrine model that are its old flat pool and white ring.</summary>
        public static bool IsOldPool(Vector3 a, Vector3 b, Vector3 c) => OnPool(a) && OnPool(b) && OnPool(c);

        static bool OnPool(Vector3 v) => v.y < 0.1f && v.x * v.x + (v.z - ShrinePoolZ) * (v.z - ShrinePoolZ) < 0.98f * 0.98f;
    }
}
