using System;
using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// The rock round the hill that never breaks: its stones are pushed into each other until the cut edges between them are gone and share one grey, so it reads
    /// as grown rock with ledges beside the laid stones that can be broken. The walk and the battlements on it stay as they are. Pure.
    /// </summary>
    public static class GrownStone
    {
        public static bool Wanted(string mesh) => mesh != null && mesh.StartsWith("cm_hill_arc", StringComparison.Ordinal);

        /// <summary>So far each stone goes into its neighbours (u): as much as the modelled stones' edges are cut.</summary>
        public const float Into = 0.075f;
        /// <summary>What ends higher is the walk or stands on it (u).</summary>
        const float WalkAt = 2.29f;

        /// <summary>Changes v and c in place; the middle of the round wall is the model's own origin. Returns the stones moved.</summary>
        public static int Settle(Vector3[] v, Color32[] c, int[] tris)
        {
            if (v.Length == 0 || c.Length != v.Length || tris.Length == 0) return 0;
            int[] of = ShrineEgg.Islands(v, tris, out int count);
            var lo = new float[count];
            var hi = new float[count];
            var first = new int[count];
            var from = new float[count];
            var to = new float[count];
            for (int k = 0; k < count; k++) { lo[k] = from[k] = float.MaxValue; hi[k] = to[k] = float.MinValue; first[k] = -1; }
            float Angle(Vector3 p, int k) => Mathf.DeltaAngle(Mathf.Atan2(v[first[k]].z, v[first[k]].x) * Mathf.Rad2Deg, Mathf.Atan2(p.z, p.x) * Mathf.Rad2Deg);
            foreach (int i in tris)
            {
                int k = of[i];
                if (first[k] < 0) first[k] = i;
                float a = Angle(v[i], k);
                from[k] = Mathf.Min(from[k], a); to[k] = Mathf.Max(to[k], a);
                lo[k] = Mathf.Min(lo[k], v[i].y); hi[k] = Mathf.Max(hi[k], v[i].y);
            }
            var rock = new bool[count];
            int moved = 0;
            double r = 0, g = 0, b = 0;
            for (int k = 0; k < count; k++)
            {
                if (first[k] < 0) continue;
                Color32 col = c[first[k]];
                float reach = new Vector2(v[first[k]].x, v[first[k]].z).magnitude;
                rock[k] = col.a == 0 && hi[k] < WalkAt && hi[k] - lo[k] > 0.25f && (to[k] - from[k]) * Mathf.Deg2Rad * reach > 0.5f && col.g <= col.r * 1.1f && col.r < col.b * 1.6f;
                if (!rock[k]) continue;
                moved++;
                r += col.r; g += col.g; b += col.b;
            }
            if (moved == 0) return 0;
            var mean = new Vector3((float)(r / moved), (float)(g / moved), (float)(b / moved));
            for (int i = 0; i < v.Length; i++)
            {
                int k = of[i];
                if (k < 0 || k >= count || !rock[k]) continue;
                Vector3 p = v[i];
                float half = (to[k] - from[k]) * 0.5f, mid = (from[k] + to[k]) * 0.5f, reach = new Vector2(p.x, p.z).magnitude, more = Into / reach * Mathf.Rad2Deg;
                float turn = (Angle(p, k) - mid) / half * more * Mathf.Deg2Rad, cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
                float high = (p.y - lo[k]) / (hi[k] - lo[k]) * 2f - 1f;
                if (high < 0f && lo[k] < 0.1f) high = 0f;   // it stands on the ground
                float y = Mathf.Min(p.y + high * Into, WalkAt - 0.06f);
                v[i] = new Vector3(p.x * cos - p.z * sin, y, p.x * sin + p.z * cos);
                var was = new Vector3(c[i].r, c[i].g, c[i].b);
                Vector3 now = Vector3.Lerp(was, mean, 0.8f);
                c[i] = new Color32((byte)now.x, (byte)now.y, (byte)now.z, 0);
            }
            return moved;
        }
    }
}
