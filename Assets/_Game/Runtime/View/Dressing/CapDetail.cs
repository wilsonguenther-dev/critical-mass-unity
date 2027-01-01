using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// The flat roof slab of a kit tower is one plain sheet of the team's colour. This finds it (level faces in the team colour that
    /// fill four corners) and lays four slabs' joints, a broken corner and two tufts of moss on it. The joints are a darker shade of the
    /// same team colour, so they change sides with the roof. A few triangles, made once per mesh. Pure.
    /// </summary>
    public static class CapDetail
    {
        public const float Smallest = 0.3f, Off = 0.1f, Lift = 0.012f;
        /// <summary>Most triangles one roof gets (under StoneBlocks.Fewest, so the far models keep them as they are).</summary>
        public const int MostTriangles = 16;
        static readonly Color32 Moss = new Color32(134, 168, 70, 0), MossDark = new Color32(108, 140, 58, 0), Chip = new Color32(120, 111, 94, 0);

        /// <summary>The kit's stone towers and walls (never a pad or a ring on the ground).</summary>
        public static bool Wanted(string mesh) => (WorldPolish2.On && WorldPolish2.GatePost(mesh)) || StoneBlocks.Draws(mesh, 2) || (mesh != null && mesh.StartsWith("cm_district_", System.StringComparison.Ordinal));

        /// <summary>Appends the detail of every roof found in tris to v, n and c (three corners a triangle). Returns the roofs.</summary>
        public static int Add(Vector3[] v, Vector3[] nIn, Color32[] cIn, int[] tris, List<Vector3> oV, List<Vector3> oN, List<Color32> oC, string tiled = null, bool fine = true)
        {
            if (tiled != null) WorldPolish2.Cone(tiled, v, cIn);
            if (tris.Length == 0 || cIn.Length != v.Length || nIn.Length != v.Length) return 0;
            int[] of = ShrineEgg.Islands(v, tris, out _);
            var tops = new Dictionary<(int island, int y), List<int>>();
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                int i = tris[t];
                if (!WorldView.IsCloth(cIn[i])) continue;
                Vector3 x = Vector3.Cross(v[tris[t + 1]] - v[i], v[tris[t + 2]] - v[i]);
                if (x.sqrMagnitude < 1e-10f || Mathf.Abs(x.y) / x.magnitude < 0.98f || nIn[i].y < 0.9f) continue;
                var key = (of[i], Mathf.RoundToInt(v[i].y * 50f));
                if (!tops.TryGetValue(key, out List<int> list)) tops[key] = list = new List<int>();
                list.Add(t);
            }
            int roofs = tiled != null && WorldPolish2.GatePost(tiled) ? WorldPolish2.Hips(v, cIn, tris, oV, oN, oC, fine) : 0;
            var q = new Vector2[4];
            foreach (List<int> top in tops.Values)
            {
                float area = 0f, y = float.MinValue;
                foreach (int t in top)
                {
                    area += Vector3.Cross(v[tris[t + 1]] - v[tris[t]], v[tris[t + 2]] - v[tris[t]]).magnitude * 0.5f;
                    for (int k = 0; k < 3; k++) y = Mathf.Max(y, v[tris[t + k]].y);
                }
                if (area < Smallest || !Corners(v, tris, top, area, q)) continue;
                Color32 own = cIn[tris[top[0]]];
                if (tiled != null)
                {
                    // World polish 2: tiles; the old slab shows as their lit edge.
                    foreach (int t in top)
                        for (int k = 0; k < 3; k++) cIn[tris[t + k]] = new Color32((byte)(own.r * WorldPolish2.EavesValue), (byte)(own.g * WorldPolish2.EavesValue), (byte)(own.b * WorldPolish2.EavesValue), own.a);
                    WorldPolish2.Tile(q, y + Lift, own, oV, oN, oC, 0f, fine);
                    roofs++;
                    continue;
                }
                Draw(q, y + Lift, new Color32((byte)(own.r * 0.62f), (byte)(own.g * 0.62f), (byte)(own.b * 0.62f), own.a), oV, oN, oC);
                roofs++;
            }
            return roofs;
        }

        /// <summary>The four corners the faces reach, in order round the roof; false when the faces do not fill just that shape
        /// (a round roof, a row of posts).</summary>
        static bool Corners(Vector3[] v, int[] tris, List<int> top, float area, Vector2[] q)
        {
            float best = float.MaxValue;
            for (int d = 0; d < 30; d++)
            {
                float a = d * Mathf.PI / 60f;
                var u = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var w = new Vector2(-u.y, u.x);
                Vector2 lo = Vector2.one * 1e9f, hi = -lo;
                foreach (int t in top)
                    for (int k = 0; k < 3; k++)
                    {
                        var p = new Vector2(v[tris[t + k]].x, v[tris[t + k]].z);
                        var r = new Vector2(Vector2.Dot(p, u), Vector2.Dot(p, w));
                        lo = Vector2.Min(lo, r); hi = Vector2.Max(hi, r);
                    }
                float box = (hi.x - lo.x) * (hi.y - lo.y);
                if (box >= best) continue;
                best = box;
                for (int c = 0; c < 4; c++)
                {
                    // Corner c of the box, and the point of the faces nearest to it.
                    var far = u * (c == 1 || c == 2 ? hi.x : lo.x) + w * (c >= 2 ? hi.y : lo.y);
                    float near = float.MaxValue;
                    foreach (int t in top)
                        for (int k = 0; k < 3; k++)
                        {
                            var p = new Vector2(v[tris[t + k]].x, v[tris[t + k]].z);
                            float m = (p - far).sqrMagnitude;
                            if (m < near) { near = m; q[c] = p; }
                        }
                }
            }
            Vector2 e = q[2] - q[0], f = q[3] - q[1];
            float four = Mathf.Abs(e.x * f.y - e.y * f.x) * 0.5f, longest = 0f, shortest = float.MaxValue;
            for (int c = 0; c < 4; c++) { float side = (q[(c + 1) % 4] - q[c]).magnitude; longest = Mathf.Max(longest, side); shortest = Mathf.Min(shortest, side); }
            return Mathf.Abs(area - four) <= four * Off && shortest > 0.4f * longest;
        }

        static void Draw(Vector2[] q, float y, Color32 joint, List<Vector3> oV, List<Vector3> oN, List<Color32> oC)
        {
            // a and b run -1 .. 1 across the roof whatever its shape.
            Vector3 P(float a, float b)
            {
                Vector2 p = Vector2.Lerp(Vector2.Lerp(q[0], q[1], (a + 1f) * 0.5f), Vector2.Lerp(q[3], q[2], (a + 1f) * 0.5f), (b + 1f) * 0.5f);
                return new Vector3(p.x, y, p.y);
            }
            void Tri(Vector3 a, Vector3 b, Vector3 c, Color32 col)
            {
                if (Vector3.Cross(b - a, c - a).y < 0f) { Vector3 t = b; b = c; c = t; }
                oV.Add(a); oV.Add(b); oV.Add(c);
                for (int k = 0; k < 3; k++) { oN.Add(Vector3.up); oC.Add(col); }
            }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 col) { Tri(a, b, c, col); Tri(a, c, d, col); }
            // One long joint, a little askew, and one short joint off each side of it.
            const float j = 0.028f;
            Quad(P(-0.97f, 0.04f - j), P(0.97f, 0.12f - j), P(0.97f, 0.12f + j), P(-0.97f, 0.04f + j), joint);
            Quad(P(-0.22f - j, 0.06f), P(-0.22f + j, 0.06f), P(-0.16f + j, 0.97f), P(-0.16f - j, 0.97f), joint);
            Quad(P(0.30f - j, 0.08f), P(0.30f + j, 0.08f), P(0.36f + j, -0.97f), P(0.36f - j, -0.97f), joint);
            // A corner gone, and moss in two others.
            Tri(P(1f, -1f), P(0.66f, -1f), P(1f, -0.58f), Chip);
            Tri(P(-1f, 1f), P(-0.50f, 1f), P(-0.62f, 0.62f), Moss);
            Tri(P(-1f, 1f), P(-0.62f, 0.62f), P(-1f, 0.40f), MossDark);
            Tri(P(-0.95f, -0.98f), P(-0.60f, -0.98f), P(-0.92f, -0.66f), Moss);
        }
    }
}
