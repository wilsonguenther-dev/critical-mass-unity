using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// World finish 6: finds the bevels of a kit mesh (long, thin, slanted faces) and marks their corners in the texture place the
    /// scenery does not use, so the toon shader can paint them as worn edges. A corner shared with an ordinary face is doubled first,
    /// so the mark never bleeds over a whole wall. Pure.
    /// </summary>
    public static class WornEdges
    {
        /// <summary>The mark in UV0.x (ordinary texture places are 0..1; the shader reads x - 8).</summary>
        public const float Mark = 9f;
        public const float MaxWidth = 0.10f, MinLength = 0.10f, FlatAxis = 0.97f;

        /// <summary>True for a bevel: thin, longer than wide by a good deal, and slanted (not on a main axis).</summary>
        public static bool IsBevel(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            float area = n.magnitude, longest = Mathf.Max((b - a).magnitude, Mathf.Max((c - b).magnitude, (a - c).magnitude));
            if (area < 1e-7f || longest <= MinLength || area / longest >= MaxWidth || area / longest * 1.5f > longest) return false;
            return Mathf.Max(Mathf.Abs(n.x), Mathf.Max(Mathf.Abs(n.y), Mathf.Abs(n.z))) / area < FlatAxis;
        }

        /// <summary>Marks the bevels. from[k] = the old vertex new vertex k copies (the first ones are the old ones in order);
        /// marked[k] = on a bevel. The sub-mesh indices are rewritten in place. False: no bevel, nothing changed.</summary>
        public static bool Find(Vector3[] v, int[][] subs, out List<int> from, out List<bool> marked)
        {
            from = new List<int>(v.Length);
            marked = new List<bool>(v.Length);
            var plain = new bool[v.Length];
            var bevels = new List<(int s, int t)>();
            for (int s = 0; s < subs.Length; s++)
                for (int t = 0; t + 2 < subs[s].Length; t += 3)
                {
                    int[] q = subs[s];
                    if (IsBevel(v[q[t]], v[q[t + 1]], v[q[t + 2]])) bevels.Add((s, t));
                    else plain[q[t]] = plain[q[t + 1]] = plain[q[t + 2]] = true;
                }
            if (bevels.Count == 0) return false;
            for (int i = 0; i < v.Length; i++) { from.Add(i); marked.Add(false); }
            var twin = new Dictionary<int, int>();
            foreach ((int s, int t) in bevels)
                for (int k = t; k < t + 3; k++)
                {
                    int i = subs[s][k];
                    if (!plain[i]) { marked[i] = true; continue; }
                    if (!twin.TryGetValue(i, out int j)) { twin[i] = j = from.Count; from.Add(i); marked.Add(true); }
                    subs[s][k] = j;
                }
            return true;
        }
    }

    /// <summary>
    /// World polish 1: the green of the hill's and the start pads' stones. The flat green lumps lying in the middle of a stone are taken
    /// off; under every second one the nearest worn edge of a stone carries moss instead, fading out along it. The wide grass ring of the
    /// hill takes the calm green of the ground round it, so the scoring ring beside it is the clearest thing. Fewer triangles, no draws. Pure.
    /// </summary>
    public static class StoneMoss
    {
        public static readonly Color32 Grass = new Color32(127, 149, 71, 0), Moss = new Color32(120, 140, 68, 0);
        public const float Reach = 0.45f;

        /// <summary>The hill's floor and the start pads.</summary>
        public static bool Wanted(string mesh) => mesh.StartsWith("cm_hill_dais", System.StringComparison.Ordinal) || mesh.StartsWith(ClearFloor.StartPad, System.StringComparison.Ordinal);

        public static bool IsGreen(Color32 c) => c.a < 16 && c.g > c.r * 1.12f && c.g > c.b * 1.2f;

        /// <summary>Call after the worn edges are marked (uv). Colours and indices change in place; returns the lumps taken off.</summary>
        public static int Settle(Vector3[] v, Color32[] c, Vector2[] uv, int[][] subs)
        {
            if (c.Length != v.Length) return 0;
            var lumps = new List<Vector3>();
            for (int s = 0; s < subs.Length; s++)
            {
                int[] q = subs[s];
                var green = new List<int>();
                for (int t = 0; t + 2 < q.Length; t += 3) if (IsGreen(c[q[t]])) { green.Add(q[t]); green.Add(q[t + 1]); green.Add(q[t + 2]); }
                if (green.Count == 0) continue;
                int[] of = ShrineEgg.Islands(v, green.ToArray(), out int count);
                var lo = new Vector3[count];
                var hi = new Vector3[count];
                for (int k = 0; k < count; k++) { lo[k] = Vector3.positiveInfinity; hi[k] = Vector3.negativeInfinity; }
                foreach (int g in green) { lo[of[g]] = Vector3.Min(lo[of[g]], v[g]); hi[of[g]] = Vector3.Max(hi[of[g]], v[g]); }
                var lump = new bool[count];
                for (int k = 0; k < count; k++)
                {
                    Vector3 box = hi[k] - lo[k];
                    float wide = Mathf.Max(box.x, box.z);
                    if (lo[k].x > hi[k].x || wide > 1.2f || wide < 0.15f || box.y > 0.45f * wide) continue;
                    lump[k] = true;
                    lumps.Add((lo[k] + hi[k]) * 0.5f);
                }
                var keep = new List<int>(q.Length);
                for (int t = 0; t + 2 < q.Length; t += 3)
                {
                    bool g = IsGreen(c[q[t]]);
                    if (g && lump[of[q[t]]]) continue;
                    keep.Add(q[t]); keep.Add(q[t + 1]); keep.Add(q[t + 2]);
                }
                subs[s] = keep.ToArray();
                foreach (int g in green)
                {
                    Vector3 box = hi[of[g]] - lo[of[g]];
                    if (Mathf.Max(box.x, box.z) > 3f) c[g] = Grass;
                }
            }
            if (uv.Length != v.Length) return lumps.Count;
            for (int l = 0; l < lumps.Count; l += 2)
            {
                int near = -1;
                float best = 1f;
                for (int i = 0; i < v.Length; i++)
                {
                    if (uv[i].x < 8.5f || IsGreen(c[i]) || v[i].y < lumps[l].y - 0.14f) continue;
                    float d = new Vector2(v[i].x - lumps[l].x, v[i].z - lumps[l].z).magnitude;
                    if (d < best) { best = d; near = i; }
                }
                if (near < 0) continue;
                Vector3 at = v[near];
                for (int i = 0; i < v.Length; i++)
                {
                    float d = (v[i] - at).magnitude;
                    if (uv[i].x < 8.5f || d > Reach || c[i].a >= 16) continue;
                    c[i] = Color32.Lerp(Moss, c[i], Mathf.Clamp01((d / Reach - 0.55f) / 0.45f));
                    if (d < Reach * 0.8f) uv[i] = Vector2.zero;   // moss, not bare worn stone
                }
            }
            return lumps.Count;
        }
    }
}
