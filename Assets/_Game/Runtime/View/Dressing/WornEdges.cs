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
}
