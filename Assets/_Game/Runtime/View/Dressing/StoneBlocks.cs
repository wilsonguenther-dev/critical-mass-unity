using System;
using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// World finish: stone buildings at the light detail level. The kit's far models (15 % of the triangles) were thinned as one
    /// skin, but a wall is dozens of separate stones laid over a core: what was left of each stone was a wedge that cut through
    /// the core and its neighbours, and the face showed dark zigzag triangles. Low draws those models from six units on, so it
    /// saw them everywhere. Here each stone of the full model becomes a plain block of ten triangles with the stone's own
    /// corners and colours, so courses, gaps and roofs stay where the full model has them. Pure arithmetic, made once per mesh.
    /// </summary>
    public static class StoneBlocks
    {
        /// <summary>Parts with fewer triangles are kept as they are (leaves, caps); a part that fills less of its box than this is no stone.</summary>
        public const int Fewest = 36;
        public const float Fills = 0.6f;

        static readonly string[] Buildings = { "cm_tower", "cm_hill_arc_", "cm_layout_district_", "cm_shrine_core", "cm_shrine_yard_walls", "cm_wall_segment_", "cm_hill_horn_", "cm_hill_breakable_" };

        /// <summary>This piece is drawn from its full model as plain blocks at this level.</summary>
        public static bool Draws(string piece, int level)
        {
            if (piece == null || level < 2) return false;
            foreach (string b in Buildings) if (piece.StartsWith(b, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>One sub-mesh with its stones as blocks. Null when there is no stone in it.</summary>
        public static CrownMesh.Shape Make(Vector3[] v, Vector3[] n, Color32[] c, int[] tris)
        {
            if (tris.Length == 0 || c.Length != v.Length || n.Length != v.Length) return null;
            int[] of = ShrineEgg.Islands(v, tris, out int count);
            var parts = new List<int>[count];
            for (int t = 0; t + 2 < tris.Length; t += 3) (parts[of[tris[t]]] ??= new List<int>()).Add(t);
            var o = new Out();
            int blocks = 0;
            foreach (List<int> part in parts)
            {
                if (part == null) continue;
                if (part.Count >= Fewest && Block(v, c, tris, part, o)) { blocks++; continue; }
                foreach (int t in part)
                    for (int k = 0; k < 3; k++) { int i = tris[t + k]; o.Add(v[i], n[i], c[i], n[i]); }
            }
            return blocks == 0 ? null : new CrownMesh.Shape { V = o.V.ToArray(), N = o.N.ToArray(), C = o.C.ToArray(), Line = o.L.ToArray(), T = o.T.ToArray() };
        }

        sealed class Out
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(), L = new List<Vector3>();
            public readonly List<Color32> C = new List<Color32>();
            public readonly List<int> T = new List<int>();
            public void Add(Vector3 v, Vector3 n, Color32 c, Vector3 line) { T.Add(V.Count); V.Add(v); N.Add(n); C.Add(c); L.Add(line); }
        }

        static bool Block(Vector3[] v, Color32[] c, int[] tris, List<int> part, Out o)
        {
            // Which way it is turned: the direction most of its upright faces look along.
            var turn = new float[36];
            var sum = new float[36];
            var face = new Vector3[part.Count];
            for (int p = 0; p < part.Count; p++)
            {
                Vector3 a = v[tris[part[p]]], b = v[tris[part[p] + 1]], d = v[tris[part[p] + 2]], x = Vector3.Cross(b - a, d - a);
                face[p] = x;
                float area = x.magnitude;
                if (area < 1e-9f || Mathf.Abs(x.y) > 0.3f * area) continue;
                float ang = Mathf.Repeat(Mathf.Atan2(x.z, x.x) * Mathf.Rad2Deg, 180f);
                int bin = Mathf.Min(35, (int)(ang / 5f));
                turn[bin] += area;
                sum[bin] += ang * area;
            }
            int most = 0;
            for (int i = 1; i < 36; i++) if (turn[i] > turn[most]) most = i;
            if (turn[most] <= 0f) return false;
            // A round slab (a tower's floor, a pool) looks every way at once: not a block.
            float square = 0f, all = 0f;
            for (int i = 0; i < 36; i++)
            {
                all += turn[i];
                int off = Mathf.Abs(i - most) % 18;
                if (Mathf.Min(off, 18 - off) <= 3) square += turn[i];
            }
            if (square < 0.55f * all) return false;
            float yaw = sum[most] / turn[most] * Mathf.Deg2Rad, cs = Mathf.Cos(yaw), sn = Mathf.Sin(yaw);
            Vector3 Into(Vector3 q) => new Vector3(q.x * cs + q.z * sn, q.y, -q.x * sn + q.z * cs);
            Vector3 Back(Vector3 q) => new Vector3(q.x * cs - q.z * sn, q.y, q.x * sn + q.z * cs);

            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity, own0 = lo, own1 = hi;   // turned with the stone, and as it stands
            foreach (int t in part) for (int k = 0; k < 3; k++) { Vector3 q = Into(v[tris[t + k]]); lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q); own0 = Vector3.Min(own0, v[tris[t + k]]); own1 = Vector3.Max(own1, v[tris[t + k]]); }
            Vector3 mid = (lo + hi) * 0.5f, half = Vector3.Max((hi - lo) * 0.5f, Vector3.one * 1e-5f);
            float volume = 0f;
            foreach (int t in part) volume += Vector3.Dot(Into(v[tris[t]]) - mid, Vector3.Cross(Into(v[tris[t + 1]]) - mid, Into(v[tris[t + 2]]) - mid)) / 6f;
            if (Mathf.Abs(volume) < Fills * 8f * half.x * half.y * half.z) return false;
            float side = volume < 0f ? -1f : 1f;   // the file's winding against its outside

            // Its own eight corners; one that lies far from the box's corner (a chipped stone) is pulled out to it.
            var corner = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                var s = new Vector3((i & 1) != 0 ? 1f : -1f, (i & 2) != 0 ? 1f : -1f, (i & 4) != 0 ? 1f : -1f);
                float best = float.NegativeInfinity;
                Vector3 at = s;
                foreach (int t in part)
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 q = Into(v[tris[t + k]]) - mid;
                        q = new Vector3(q.x / half.x, q.y / half.y, q.z / half.z);
                        float d = Vector3.Dot(q, s);
                        if (d > best) { best = d; at = q; }
                    }
                for (int k = 0; k < 3; k++) if (at[k] * s[k] < 0.2f) at[k] = s[k] * 0.9f;
                corner[i] = Vector3.Max(own0, Vector3.Min(own1, Back(mid + Vector3.Scale(at, half))));   // never past the stone it stands for
            }
            Vector3 centre = Back(mid);
            foreach (int[] q in Faces)
            {
                Vector3 a = corner[q[0]], b = corner[q[1]], d = corner[q[2]], e = corner[q[3]];
                Vector3 nrm = Vector3.Cross(d - a, e - b).normalized;
                bool flip = Vector3.Dot(nrm, (a + b + d + e) * 0.25f - centre) < 0f;
                if (flip) nrm = -nrm;
                Color32 col = Paint(v, c, tris, part, face, nrm * side);
                int[] order = flip == (side > 0f) ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 };
                foreach (int i in order) { Vector3 p = corner[q[i]]; o.Add(p, nrm, col, (p - centre).normalized); }
            }
            return true;
        }

        // Corner bits: 1 x, 2 y, 4 z. The underside is never seen.
        static readonly int[][] Faces = { new[] { 2, 3, 7, 6 }, new[] { 4, 5, 7, 6 }, new[] { 1, 0, 2, 3 }, new[] { 5, 1, 3, 7 }, new[] { 0, 4, 6, 2 } };

        /// <summary>The colour that covers most of the faces looking the same way.</summary>
        static Color32 Paint(Vector3[] v, Color32[] c, int[] tris, List<int> part, Vector3[] face, Vector3 to)
        {
            var area = new Dictionary<int, float>();
            var of = new Dictionary<int, Color32>();
            for (int p = 0; p < part.Count; p++)
            {
                float a = face[p].magnitude, w = Vector3.Dot(face[p], to) > 0.8f * a ? a : a * 1e-4f;
                Color32 k = c[tris[part[p]]];
                int key = (k.r >> 2) | (k.g >> 2) << 8 | (k.b >> 2) << 16 | (k.a >> 2) << 24;
                area[key] = (area.TryGetValue(key, out float s) ? s : 0f) + w;
                of[key] = k;
            }
            int best = 0;
            float most = -1f;
            foreach (KeyValuePair<int, float> kv in area) if (kv.Value > most) { most = kv.Value; best = kv.Key; }
            return of[best];
        }
    }
}
