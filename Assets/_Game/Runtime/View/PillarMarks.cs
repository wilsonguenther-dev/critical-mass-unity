using System.Collections.Generic;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.View
{
    /// <summary>
    /// What lies at the foot of a pillar that still stands: one fan of neutral stone with an ink edge, on the side the player hits it
    /// from, in two halves. In each half a small picture of what a hit from there makes, a ramp or a wall, and a wedge that points at the
    /// pillar. The halves are the simulation's own (Topple.ModeFor). The ways he falls lie over the drop and on the bridge, so nothing is
    /// drawn there. No team's colour in it. It waits for the owners' yes. A yes is one line: <see cref="Default"/> = true. Off = the two
    /// arrows (DecorationView), as before.
    /// <para>One mesh a pillar in the blocks' own lit material, so it darkens with the night and takes the pillar's shadow; the two
    /// arrows were two. Nothing moves.</para>
    /// </summary>
    public static class PillarMarks
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;
        /// <summary>Turns it on for one filmed run (an automation flag must be there too).</summary>
        public const string Flag = "-pillarmarks";

        static bool? _on;
        public static bool On => (_on ?? (_on = Default || AutoplayArgs.HasAutomationFlag(Flag)).Value) || GroundMarks.On;   // part of the ground's marks
        /// <summary>Tests and pictures; shows with the next match.</summary>
        public static void Set(bool on) => _on = on;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests() => _on = null;

        /// <summary>Warm grey stone and the game's ink (alpha 0: no team's paint, as the blocks have it).</summary>
        public static readonly Color32 StoneCol = new Color32(0xC6, 0xBE, 0xAC, 0), InkCol = new Color32(0x18, 0x23, 0x3B, 0);
        /// <summary>The fan (u from the pillar's middle) and what lies on it.</summary>
        public const float Near = 0.85f, Far = 2.60f, Ink = 0.075f, IconAt = 1.98f, WedgeAt = 1.20f;
        /// <summary>Heights of the ink, the stone and the pictures over the ground: no two in one plane.</summary>
        public const float InkUp = 0.030f, StoneUp = 0.045f, PictureUp = 0.060f;
        /// <summary>Degrees the fan goes past the middle of each half.</summary>
        public const float Past = 27f, StepDeg = 4.5f;

        static readonly Dictionary<(int, int, int, int), Mesh> Made = new Dictionary<(int, int, int, int), Mesh>();

        /// <summary>The fan for a pillar that falls along ramp or block; made once for each pair of ways.</summary>
        public static Mesh Fan(CellDir ramp, CellDir block)
        {
            var key = ((int)ramp.Dx, (int)ramp.Dz, (int)block.Dx, (int)block.Dz);
            if (Made.TryGetValue(key, out Mesh m) && m != null) return m;
            var v = new List<Vector3>();
            var c = new List<Color32>();
            var t = new List<int>();
            Shape(ramp, block, v, c, t);
            var up = new List<Vector3>(v.Count);
            for (int i = 0; i < v.Count; i++) up.Add(Vector3.up);
            m = new Mesh { name = "Pillar fall fan", hideFlags = HideFlags.DontSave };
            m.SetVertices(v);
            m.SetNormals(up);
            m.SetColors(c);
            m.SetUVs(0, new Vector2[v.Count]);
            m.SetUVs(3, up);
            m.SetUVs(4, new Vector2[v.Count]);   // weight 0: the material's own line stays out of it, the edge is modelled
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return Made[key] = m;
        }

        /// <summary>Its faces (pure), all upwards. ramp, block: the ways it falls (sim, at right angles). He stands opposite to make it.</summary>
        public static void Shape(CellDir ramp, CellDir block, List<Vector3> v, List<Color32> c, List<int> t)
        {
            Vector3 a = -new Vector3(ramp.Dx, 0f, -ramp.Dz).normalized, b = -new Vector3(block.Dx, 0f, -block.Dz).normalized;
            Strip(v, c, t, a, b, Ink, InkUp, InkCol);
            Strip(v, c, t, a, b, 0f, StoneUp, StoneCol);
            Vector3 mid = (a + b).normalized, side = new Vector3(mid.z, 0f, -mid.x) * (Ink * 0.45f);
            Quad(v, c, t, mid * Near - side, mid * Near + side, mid * Far + side, mid * Far - side);
            Wedge(v, c, t, a);
            Wedge(v, c, t, b);
            // The pictures stand upright for the match camera, whichever way the pillar falls.
            float yaw = (float)WorldDresser.MatchCameraYaw * Mathf.Deg2Rad;
            Vector3 up = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw)), right = new Vector3(Mathf.Cos(yaw), 0f, -Mathf.Sin(yaw));
            Vector3 r = a * IconAt, w = b * IconAt;
            float to = Vector3.Dot(a, right) < 0f ? 1f : -1f;   // the ramp climbs towards the pillar: the way the push goes
            Tri(v, c, t, r - right * (0.46f * to) - up * 0.24f, r + right * (0.46f * to) - up * 0.24f, r + right * (0.46f * to) + up * 0.28f);
            Brick(v, c, t, w, right, up, -0.43f, -0.03f, -0.27f, -0.02f);
            Brick(v, c, t, w, right, up, 0.03f, 0.43f, -0.27f, -0.02f);
            Brick(v, c, t, w, right, up, -0.43f, -0.25f, 0.04f, 0.29f);
            Brick(v, c, t, w, right, up, -0.19f, 0.19f, 0.04f, 0.29f);
            Brick(v, c, t, w, right, up, 0.25f, 0.43f, 0.04f, 0.29f);
        }

        static void Strip(List<Vector3> v, List<Color32> c, List<int> t, Vector3 a, Vector3 b, float grow, float up, Color32 col)
        {
            int n = Mathf.RoundToInt((90f + 2f * Past) / StepDeg);
            Vector3 in0 = default, out0 = default;
            for (int i = 0; i <= n; i++)
            {
                float rad = (-Past + StepDeg * i) * Mathf.Deg2Rad, wide = (i == 0 ? -1f : i == n ? 1f : 0f) * grow;
                Vector3 d = a * Mathf.Cos(rad) + b * Mathf.Sin(rad), along = b * Mathf.Cos(rad) - a * Mathf.Sin(rad);
                Vector3 in1 = d * (Near - grow) + along * wide, out1 = d * (Far + grow) + along * wide;
                if (i > 0) { Face(v, c, t, in0, out0, out1, up, col); Face(v, c, t, in0, out1, in1, up, col); }
                in0 = in1; out0 = out1;
            }
        }

        /// <summary>A small wedge that points at the pillar from way d.</summary>
        static void Wedge(List<Vector3> v, List<Color32> c, List<int> t, Vector3 d)
        {
            Vector3 side = new Vector3(d.z, 0f, -d.x);
            Tri(v, c, t, d * (WedgeAt - 0.16f), d * (WedgeAt + 0.14f) + side * 0.24f, d * (WedgeAt + 0.14f) - side * 0.24f);
        }

        static void Brick(List<Vector3> v, List<Color32> c, List<int> t, Vector3 at, Vector3 right, Vector3 up, float x0, float x1, float y0, float y1) =>
            Quad(v, c, t, at + right * x0 + up * y0, at + right * x1 + up * y0, at + right * x1 + up * y1, at + right * x0 + up * y1);

        static void Quad(List<Vector3> v, List<Color32> c, List<int> t, Vector3 p, Vector3 q, Vector3 r, Vector3 s) { Tri(v, c, t, p, q, r); Tri(v, c, t, p, r, s); }
        static void Tri(List<Vector3> v, List<Color32> c, List<int> t, Vector3 p, Vector3 q, Vector3 r) => Face(v, c, t, p, q, r, PictureUp, InkCol);

        static void Face(List<Vector3> v, List<Color32> c, List<int> t, Vector3 p, Vector3 q, Vector3 r, float up, Color32 col)
        {
            int i = v.Count;
            bool turn = Vector3.Cross(q - p, r - p).y < 0f;
            t.Add(i); t.Add(turn ? i + 2 : i + 1); t.Add(turn ? i + 1 : i + 2);
            Vector3 lift = Vector3.up * up;
            v.Add(p + lift); v.Add(q + lift); v.Add(r + lift);
            c.Add(col); c.Add(col); c.Add(col);
        }

        /// <summary>Lays the fan under the pillar's marks (built with the match, hidden once the pillar is down).</summary>
        public static void Lay(Transform marks, DecorationDef d)
        {
            var go = new GameObject("Fall fan");
            go.transform.SetParent(marks, false);
            go.AddComponent<MeshFilter>().sharedMesh = Fan(d.Ramp, d.Block);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = TerrainEditMesh.Material();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
    }
}
