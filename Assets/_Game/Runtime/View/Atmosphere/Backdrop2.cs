using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Dressing;
using UnityEngine;

namespace CriticalMass.Runtime.View.Atmosphere
{
    /// <summary>
    /// The world beyond the map, second round: one switch, OFF unless the game is started with <c>-backdrop2</c>. From the ground half of the
    /// picture is horizon, and that was flat cards: now it is land with a body at three depths, old ruins that say who was here before the
    /// two towns (a great stone ring, a bowl that still runs over, a broken water bridge), clouds with a lit and a shaded side, a sky that
    /// deepens upward, and one calm sea of cloud under all of it that ends in the colour of the sky.
    /// <para>Two meshes: the land just past the edge, which the match camera sees too, stays in World Beyond's mesh and paint
    /// (<see cref="Backdrop2Layout.Close"/>); everything else is one mesh and one draw on CM/Backdrop (<see cref="Backdrop2Layout.Far"/>)
    /// and hides for cameras that look down. Always paler and greyer than what a player must read, and no large cyan or red: those are the
    /// teams'. View only: its own seed, nothing of the match is read or changed.</para>
    /// </summary>
    public static class Backdrop2
    {
        public const string Flag = "-backdrop2";
        /// <summary>The owners' yes: true turns it on for everyone.</summary>
        public const bool Default = false;
        /// <summary>y of the cloud floor (WorldDresser's env_cloud_floor).</summary>
        public const float SeaY = -11f;

        static bool? _on;
        /// <summary>On with its own flag, or as the far world of the living world (<see cref="LivingPart.Sky"/>).</summary>
        public static bool On => _on ?? (_on = Default || Parse(Environment.GetCommandLineArgs()) || LivingWorld.Has(LivingPart.Sky)).Value;
        public static bool Parse(string[] args) => args != null && Array.Exists(args, a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));
        /// <summary>Films and tests; the world beyond makes itself again by the next frame.</summary>
        public static void Set(bool on) => _on = on;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests() => _on = null;

        /// <summary>What the shaders read (CMBackdrop.hlsl): x on, y detail, z the cloud floor.</summary>
        public static Vector4 ForShaders(bool on, int level) => new Vector4(on ? 1f : 0f, level <= FramePolicy.LevelLow ? 0f : level == FramePolicy.LevelMedium ? 1f : 2f, SeaY, 0f);
        public static void Tell(int level) => Shader.SetGlobalVector("_CMBackdrop", ForShaders(On, level));

        /// <summary>How much of it a quality level gets.</summary>
        public readonly struct Tier
        {
            /// <summary>Corners round an island, rings under it; the roundness of a cloud's lumps; trees on an island.</summary>
            public readonly int Spokes, Rings, Round, Trees;
            /// <summary>Plain islands at each depth; swells on the sea, clouds in the air, banks on the horizon, birds.</summary>
            public readonly int First, Second, Third, Swells, Drifts, Banks, Birds;
            public Tier(int spokes, int rings, int round, int trees, int first, int second, int third, int swells, int drifts, int banks, int birds)
            {
                Spokes = spokes; Rings = rings; Round = round; Trees = trees; First = first; Second = second; Third = third;
                Swells = swells; Drifts = drifts; Banks = banks; Birds = birds;
            }
            public bool Low => Round == 0;
        }

        public static Tier For(int level) => level <= FramePolicy.LevelLow ? new Tier(8, 2, 0, 2, 3, 5, 6, 8, 5, 8, 0)
            : level == FramePolicy.LevelMedium ? new Tier(11, 3, 1, 3, 6, 8, 10, 12, 9, 9, 5) : new Tier(14, 4, 1, 6, 8, 10, 13, 20, 14, 12, 10);

        /// <summary>The air in front of each depth: three clear steps, and the clouds of the horizon behind them.</summary>
        public const float AirFirst = 0.16f, AirSecond = 0.40f, AirThird = 0.62f, AirBanks = 0.60f;
    }

    /// <summary>The shapes the world beyond is made of, on <see cref="BeyondMesh"/>: carved, flat-faced rock; round clouds and trees.</summary>
    public static class BackdropShapes
    {
        public const float Solid = 0f, Water = 1f, Cloud = 2f, Sky = 3f, Bird = 4f;

        static float R(ref uint s) => WorldBeyondLayout.R(ref s);

        /// <summary>One flat triangle that faces away from 'inside'. The ink line follows each corner's own way out.</summary>
        public static void Facet(BeyondMesh m, Vector3 a, Vector3 b, Vector3 c, Color col, Vector3 inside)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) return;
            if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f) { Vector3 t = b; b = c; c = t; n = -n; }
            m.Tri(m.Add(a, n, col, 0f, 0f, default, a - inside), m.Add(b, n, col, 0f, 0f, default, b - inside), m.Add(c, n, col, 0f, 0f, default, c - inside));
        }

        public static void Facet(BeyondMesh m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, Vector3 inside)
        {
            Facet(m, a, b, c, col, inside);
            Facet(m, a, c, d, col, inside);
        }

        /// <summary>Alpha that says: raw rock, no set stones on it (glowing things have 1).</summary>
        public const float Raw = 0.25f;

        public static Color Shade(Color c, float k) => new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), c.a);

        /// <summary>The height of an island's grass over its edge, from the middle (0) to the rim (1), as a share of its radius.</summary>
        public static float Mound(float from) => from < 0.62f ? Mathf.Lerp(0.060f, 0.037f, from / 0.62f) : Mathf.Lerp(0.037f, 0f, (from - 0.62f) / 0.38f);

        /// <summary>A spot on an island's grass: bearing (radians), share of the radius.</summary>
        public static Vector3 On(Vector3 top, float r, float squash, float bearing, float from) =>
            top + new Vector3(Mathf.Cos(bearing) * r * from, r * Mound(from) - 0.01f * r, Mathf.Sin(bearing) * r * from * squash);

        /// <summary>
        /// A floating island: an uneven outline, grass that hangs over the edge, a short cliff, and a carved underside that ends in several
        /// points of different lengths, as if it had been torn out of the ground. depth: how far the longest hangs under the grass.
        /// </summary>
        public static void Isle(BeyondMesh m, Vector3 top, float r, float depth, int spokes, int rings, uint seed, float squash, Color grass, Color grassDark)
        {
            uint s = seed * 2654435761u | 1u;
            float a = R(ref s) * 6.28f, b = R(ref s) * 6.28f, c = R(ref s) * 6.28f;
            var edge = new float[spokes];
            for (int j = 0; j < spokes; j++)
            {
                float t = j * Mathf.PI * 2f / spokes;
                edge[j] = r * (0.86f + 0.10f * Mathf.Sin(2f * t + a) + 0.07f * Mathf.Sin(3f * t + b) + 0.05f * (R(ref s) * 2f - 1f));
            }
            // Where the points hang: one long one near the middle, two or three shorter ones round it.
            int points = spokes > 10 ? 4 : 3;
            var at = new Vector2[points]; var len = new float[points]; var wide = new float[points];
            for (int k = 0; k < points; k++)
            {
                float d = k == 0 ? 0.18f : 0.42f + 0.14f * R(ref s), t = c + k * 2.2f;
                at[k] = new Vector2(Mathf.Cos(t) * d, Mathf.Sin(t) * d);
                len[k] = k == 0 ? 0.56f : 0.28f + 0.26f * R(ref s);
                wide[k] = k == 0 ? 0.40f : 0.22f + 0.08f * R(ref s);
            }
            float lip = Mathf.Min(0.10f * r, 1.5f), cliff = lip + depth * 0.13f;
            float Under(Vector2 p)
            {
                float q = p.magnitude, u = 0.38f * Mathf.Pow(Mathf.Max(0f, 1f - q), 0.7f);
                for (int k = 0; k < points; k++) u += len[k] * Mathf.Exp(-(p - at[k]).sqrMagnitude / (wide[k] * wide[k]));
                return Mathf.Min(u, 1f);
            }
            Vector3 P(int j, float q, float y)
            {
                float t = (j % spokes) * Mathf.PI * 2f / spokes, e = edge[j % spokes] * q;
                return top + new Vector3(Mathf.Cos(t) * e, y, Mathf.Sin(t) * e * squash);
            }
            Vector3 inside = top + Vector3.down * depth * 0.22f, peak = top + Vector3.up * (Mound(0f) * r);
            var hang = new float[spokes];
            for (int j = 0; j < spokes; j++) hang[j] = lip * (0.7f + 0.9f * R(ref s));
            for (int j = 0; j < spokes; j++)
            {
                float y = Mound(0.62f) * r;
                Color g = Shade(grass, 0.96f + 0.08f * R(ref s));
                Facet(m, peak, P(j, 0.62f, y), P(j + 1, 0.62f, y), g, inside);
                Facet(m, P(j, 0.62f, y), P(j, 1f, 0f), P(j + 1, 1f, 0f), P(j + 1, 0.62f, y), Shade(grass, 0.94f + 0.08f * R(ref s)), inside);
                int n = (j + 1) % spokes;
                Facet(m, P(j, 1f, 0f), P(j, 1.03f, -hang[j]), P(n, 1.03f, -hang[n]), P(n, 1f, 0f), grassDark, inside);
                Facet(m, P(j, 0.96f, -hang[j] * 0.9f), P(j, 0.90f, -cliff), P(n, 0.90f, -cliff), P(n, 0.96f, -hang[n] * 0.9f), Shade(Backdrop2Layout.Cliff, 0.94f + 0.14f * R(ref s)), inside);
            }
            // The underside, ring by ring toward the middle. Each corner moves a little on its own, so no two faces are alike.
            var grid = new Vector3[rings + 1, spokes];
            for (int i = 0; i <= rings; i++)
            {
                float q = Mathf.Lerp(0.90f, 0.16f, (float)i / rings);
                for (int j = 0; j < spokes; j++)
                {
                    float t = j * Mathf.PI * 2f / spokes, off = i == 0 ? 0f : (R(ref s) - 0.5f) * 0.10f;
                    var p = new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * (q + off * 0.6f);
                    grid[i, j] = P(j, q + off, i == 0 ? -cliff : -cliff - (depth - cliff) * Mathf.Clamp01(Under(p) * (1f + off)));
                }
            }
            Color Rocky(float y, ref uint h)
            {
                float d = Mathf.Clamp01((top.y - y) / depth);
                Color base0 = d < 0.45f ? Color.Lerp(Backdrop2Layout.Cliff, Backdrop2Layout.Deep, d / 0.45f) : Color.Lerp(Backdrop2Layout.Deep, Backdrop2Layout.Deepest, (d - 0.45f) / 0.55f);
                return Shade(base0, 0.92f + 0.16f * R(ref h));
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < spokes; j++)
                {
                    int n = (j + 1) % spokes;
                    Vector3 p0 = grid[i, j], p1 = grid[i, n], p2 = grid[i + 1, n], p3 = grid[i + 1, j];
                    Vector3 core = inside + Vector3.up * depth * 0.1f;
                    if (((i + j) & 1) == 0) { Facet(m, p0, p1, p2, Rocky(p2.y, ref s), core); Facet(m, p0, p2, p3, Rocky(p3.y, ref s), core); }
                    else { Facet(m, p0, p1, p3, Rocky(p3.y, ref s), core); Facet(m, p1, p2, p3, Rocky(p2.y, ref s), core); }
                }
            Vector3 tip = top + new Vector3(at[0].x * r * 0.5f, -cliff - (depth - cliff) * Under(at[0]), at[0].y * r * 0.5f * squash);
            for (int j = 0; j < spokes; j++) Facet(m, grid[rings, j], grid[rings, (j + 1) % spokes], tip, Rocky(tip.y, ref s), inside + Vector3.up * depth * 0.1f);
        }

        /// <summary>A stone block: half sizes along its own three directions, its top one tone lighter.</summary>
        public static void Block(BeyondMesh m, Vector3 c, Vector3 x, Vector3 y, Vector3 z, Color side, Color top)
        {
            Facet(m, c + y - x - z, c + y + x - z, c + y + x + z, c + y - x + z, top, c);
            Facet(m, c - y - x - z, c - y + x - z, c - y + x + z, c - y - x + z, side, c);
            Facet(m, c + x - y - z, c + x + y - z, c + x + y + z, c + x - y + z, side, c);
            Facet(m, c - x - y - z, c - x + y - z, c - x + y + z, c - x - y + z, side, c);
            Facet(m, c + z - x - y, c + z + x - y, c + z + x + y, c + z - x + y, side, c);
            Facet(m, c - z - x - y, c - z + x - y, c - z + x + y, c - z - x + y, side, c);
        }

        /// <summary>A block that stands on its foot, turned and leaning by degrees.</summary>
        public static void Stone(BeyondMesh m, Vector3 foot, float yaw, float w, float h, float d, Color side, Color top, float lean = 0f)
        {
            Quaternion q = Quaternion.Euler(lean, yaw, 0f);
            Vector3 up = q * Vector3.up * (h * 0.5f);
            Block(m, foot + up, q * Vector3.right * (w * 0.5f), up, q * Vector3.forward * (d * 0.5f), side, top);
        }

        /// <summary>A house: walls, a pointed roof with eaves, one lit window on each long side.</summary>
        public static void House(BeyondMesh m, Vector3 foot, float yaw, float w, float h, float d, Color wall, Color roof)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 x = q * Vector3.right * (w * 0.5f), z = q * Vector3.forward * (d * 0.5f), up = Vector3.up;
            Block(m, foot + up * (h * 0.5f), x, up * (h * 0.5f), z, wall, wall);
            Vector3 e0 = foot + up * (h * 0.92f), rx = x * 1.2f, rz = z * 1.25f, ridge = foot + up * (h + w * 0.55f), mid = foot + up * h;
            Facet(m, e0 - rx - rz, e0 - rx + rz, ridge + rz, ridge - rz, roof, mid);
            Facet(m, e0 + rx - rz, e0 + rx + rz, ridge + rz, ridge - rz, roof, mid);
            Facet(m, e0 - rx - rz, e0 + rx - rz, ridge - rz, Shade(wall, 0.9f), mid);
            Facet(m, e0 - rx + rz, e0 + rx + rz, ridge + rz, Shade(wall, 0.9f), mid);
            foreach (float sd in new[] { 1f, -1f })
                Block(m, foot + up * (h * 0.52f) + x * sd, x * 0.03f, up * (h * 0.15f), z * 0.20f, Backdrop2Layout.Window, Backdrop2Layout.Window);
        }

        /// <summary>A standing stone or a stone column with n flat sides, its head cut at a slant.</summary>
        public static void Column(BeyondMesh m, Vector3 foot, float r, float h, int n, uint seed, Color side, Color top)
        {
            uint s = seed * 2246822519u | 1u;
            float turn = R(ref s) * 6.28f, slant = h * 0.06f;
            Vector3 mid = foot + Vector3.up * (h * 0.5f), head = foot + Vector3.up * h;
            Vector3 P(int j, bool up)
            {
                float t = turn + (j % n) * Mathf.PI * 2f / n;
                return (up ? head + Vector3.up * (Mathf.Cos(t) * slant) : foot) + new Vector3(Mathf.Cos(t), 0f, Mathf.Sin(t)) * (up ? r * 0.88f : r);
            }
            for (int j = 0; j < n; j++)
            {
                Facet(m, P(j, false), P(j + 1, false), P(j + 1, true), P(j, true), Shade(side, 0.94f + 0.12f * R(ref s)), mid);
                Facet(m, P(j, true), P(j + 1, true), head, top, mid);
            }
        }

        // ------------------------------------------------------------------------------------------- round things

        static readonly Vector3[][] BallV = new Vector3[3][];
        static readonly int[][] BallT = new int[3][];

        /// <summary>A ball of 20, 80 or 320 equal faces, corners shared, every face turned outward.</summary>
        static void Ball(int round, out Vector3[] v, out int[] t)
        {
            round = Mathf.Clamp(round, 0, 2);
            if (BallV[round] == null)
            {
                float g = 1.618034f;
                var p = new List<Vector3>
                {
                    new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g),
                    new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
                };
                for (int i = 0; i < p.Count; i++) p[i] = p[i].normalized;
                var f = new List<int>
                {
                    0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                    3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
                };
                for (int k = 0; k < round; k++)
                {
                    var half = new Dictionary<long, int>();
                    int Mid(int a, int b)
                    {
                        long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                        if (half.TryGetValue(key, out int i)) return i;
                        p.Add(((p[a] + p[b]) * 0.5f).normalized);
                        return half[key] = p.Count - 1;
                    }
                    var next = new List<int>(f.Count * 4);
                    for (int i = 0; i < f.Count; i += 3)
                    {
                        int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                        next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                    }
                    f = next;
                }
                for (int i = 0; i < f.Count; i += 3)
                    if (Vector3.Dot(Vector3.Cross(p[f[i + 1]] - p[f[i]], p[f[i + 2]] - p[f[i]]), p[f[i]]) < 0f) { int b = f[i + 1]; f[i + 1] = f[i + 2]; f[i + 2] = b; }
                BallV[round] = p.ToArray();
                BallT[round] = f.ToArray();
            }
            v = BallV[round]; t = BallT[round];
        }

        /// <summary>A round crown: two or three balls of leaves on a short trunk.</summary>
        public static void Tree(BeyondMesh m, Vector3 foot, float h, int balls, int round, uint seed, Color leaf, Color leafDark)
        {
            uint s = seed * 2654435761u | 1u;
            Column(m, foot + Vector3.down * h * 0.04f, h * (balls == 1 ? 0.085f : 0.06f), h * 0.45f, 4, seed, BeyondMesh.WoodDark, BeyondMesh.WoodDark);
            Ball(round, out Vector3[] v, out int[] t);
            for (int k = 0; k < balls; k++)
            {
                float a = seed + k * 2.4f, w = h * (k == 0 ? 0.34f : 0.24f);
                Vector3 c = foot + new Vector3(Mathf.Cos(a) * h * 0.2f * k * 0.7f, h * (k == 0 ? balls == 1 ? 0.58f : 0.68f : 0.50f + 0.1f * R(ref s)), Mathf.Sin(a) * h * 0.2f * k * 0.7f);
                int first = m.V.Count;
                foreach (Vector3 n in v) m.Add(c + Vector3.Scale(n, new Vector3(w, w * 0.86f, w)), n, Color.Lerp(leafDark, leaf, Mathf.Clamp01(n.y * 0.8f + 0.45f)));
                for (int i = 0; i < t.Length; i += 3) m.Tri(first + t[i], first + t[i + 1], first + t[i + 2]);
            }
        }

        /// <summary>
        /// A cloud with a body: lumps along a line, tallest near its middle, on one flat foot. foot: the middle of that foot. turn: radians a
        /// second round the middle of the map. Its lumps share the light of the whole cloud, so it reads as one thing.
        /// </summary>
        public static void CloudBody(BeyondMesh m, Vector3 foot, Vector3 along, float wide, float high, int lumps, int round, uint seed, float turn)
        {
            uint s = seed * 2654435761u | 1u;
            Vector3 x = along.normalized, z = Vector3.Cross(Vector3.up, x);
            Vector3 heart = foot + Vector3.up * (high * 0.25f);
            float crest = R(ref s) * 0.6f - 0.3f, random = R(ref s);
            Ball(round, out Vector3[] v, out int[] t);
            void Lump(Vector3 c, float rx, float r)
            {
                int first = m.V.Count;
                foreach (Vector3 n in v)
                {
                    Vector3 p = c + x * (n.x * rx) + Vector3.up * (n.y * r) + z * (n.z * rx * 0.9f);
                    if (p.y < foot.y) p.y = foot.y + (p.y - foot.y) * 0.12f;
                    Vector3 own = (x * (n.x / rx) + Vector3.up * (n.y / r) + z * (n.z / (rx * 0.9f))).normalized, whole = (p - heart).normalized;
                    int i = m.Add(p, own * 0.62f + whole * 0.38f, Color.white, Cloud, turn, new Vector2(Mathf.Clamp01((p.y - foot.y) / high), 0f));
                    m.U1[i] = new Vector4(m.Band, random, Cloud, turn);
                }
                for (int i = 0; i < t.Length; i += 3) m.Tri(first + t[i], first + t[i + 1], first + t[i + 2]);
            }
            for (int k = 0; k < lumps; k++)
            {
                float q = lumps == 1 ? 0f : k / (lumps - 1f) * 2f - 1f, tall = Mathf.Clamp01(1f - Mathf.Abs(q - crest) / 1.25f);
                float r = high * (0.24f + 0.26f * tall + 0.06f * R(ref s)), rx = Mathf.Max(r * 1.10f, wide / lumps * 0.90f);
                Vector3 c = foot + x * (q * (wide * 0.5f - rx * 0.7f)) + z * ((R(ref s) - 0.5f) * high * 0.5f) + Vector3.up * (high * 0.38f * tall * (0.7f + 0.5f * R(ref s)));
                Lump(c, rx, r);
                // Smaller heads that well up out of it, or a large cloud is an egg.
                for (int b = 0; b < (lumps > 4 ? 2 : 1) && lumps > 2; b++)
                {
                    float side = (b == 0 ? 1f : -1f) * (0.25f + 0.45f * R(ref s)), w = r * (0.42f + 0.16f * R(ref s));
                    Lump(c + x * (side * rx) + Vector3.up * (r * Mathf.Sqrt(1f - side * side) * 0.82f) + z * ((R(ref s) - 0.5f) * rx * 0.9f), w * 1.15f, w);
                }
            }
        }

        /// <summary>The sky: a dome round the camera, dense near the horizon where its colours turn. It is the last thing in the mesh, so
        /// whatever stands before it is already there.</summary>
        public static void Dome(BeyondMesh m, int seg)
        {
            float[] rings = { -89f, -30f, -10f, -3f, 0f, 3f, 10f, 25f, 50f, 89f };
            int first = m.V.Count, row = seg + 1;
            foreach (float e in rings)
                for (int j = 0; j <= seg; j++)
                {
                    float a = j * Mathf.PI * 2f / seg, r = e * Mathf.Deg2Rad;
                    var d = new Vector3(Mathf.Cos(r) * Mathf.Cos(a), Mathf.Sin(r), Mathf.Cos(r) * Mathf.Sin(a));
                    int i = m.Add(d * 500f, -d, Color.white, Sky);
                    m.U1[i] = new Vector4(0f, 0f, Sky, 0f);
                }
            for (int r = 0; r < rings.Length - 1; r++)
                for (int j = 0; j < seg; j++)
                {
                    int a = first + r * row + j;
                    m.Quad(a, a + 1, a + row + 1, a + row);
                }
        }

        /// <summary>A few birds in a loose wedge that circle a far point together, so they come by now and then.</summary>
        public static void Birds(BeyondMesh m, Vector3 about, float orbit, int count, float turn, uint seed)
        {
            uint s = seed * 2654435761u | 1u;
            float lead = R(ref s) * 6.28f;
            var col = BeyondMesh.Hex("#6E7480");
            for (int k = 0; k < count; k++)
            {
                float a = lead - Mathf.Sign(turn) * ((k + 1) / 2) * 0.030f, out0 = orbit + ((k & 1) == 0 ? 1f : -1f) * ((k + 1) / 2) * 3.4f + R(ref s);
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 c = about + way * out0 + Vector3.up * (R(ref s) * 2f), f = new Vector3(-way.z, 0f, way.x) * Mathf.Sign(turn);
                float beat = R(ref s) * 6.28f;
                int C(Vector3 p, float flap)
                {
                    int i = m.Add(p, Vector3.up, col, Bird, turn, new Vector2(flap, beat));
                    m.U2[i] = about;   // the point they circle
                    return i;
                }
                int nose = C(c + f * 0.8f, 0f), tail = C(c - f * 0.6f, 0f), l = C(c - way * 1.9f - f * 0.35f, 0.75f), r = C(c + way * 1.9f - f * 0.35f, 0.75f);
                m.Tri(nose, tail, l);
                m.Tri(nose, r, tail);
            }
        }
    }
}
