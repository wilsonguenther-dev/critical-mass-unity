using System;
using System.Collections.Generic;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// World polish 2: one switch for the whole round, OFF unless the game is started with <c>-worldPolish2</c> (the world tour turns it
    /// on for its "after" pictures). Tiled roofs instead of flat bright slabs, four ground looks instead of one, lanes a stranger can
    /// follow to the hill, plants in the meadows, along walls and over the edges, a heavy rock under every island, planks of different
    /// woods, trees of different greens, calmer stone where people fight. View only: no cell, height, path or rule is read back from
    /// here, nothing here reaches a checksum, and everything is worked out while the world is built.
    /// <para>No objects are added, only plants, none over MostOnGround and none on a lane.</para>
    /// </summary>
    public static class WorldPolish2
    {
        public const string Flag = "-worldPolish2";
        /// <summary>The owners' yes: true turns it on for everyone.</summary>
        public const bool Default = false;
        public const float MostOnGround = 0.3f;
        /// <summary>Plants keep this far from the middle of a lane, u.</summary>
        public const double PlantsFromLane = 1.9;

        static bool _on, _parsed;
        public static bool On
        {
            get
            {
                if (!_parsed) { _on = Default || Parse(Environment.GetCommandLineArgs()); _parsed = true; }
                return _on;
            }
        }
        public static bool Parse(string[] args) => args != null && Array.IndexOf(args, Flag) >= 0;
        /// <summary>The tour and the tests; the world must be built again afterwards.</summary>
        public static void Set(bool on) { _on = on; _parsed = true; }

        // ------------------------------------------------------------------------------------------------- the ground looks
        public enum Look { Road, Court, Track, Garden }

        /// <summary>Where each look lies, sim x, z and radius; the other half of the map is the same, mirrored. Everything else is Road (the
        /// hill, the egg, the corruption island): laid stone. The rims of these discs run over the drop and the bridges only.</summary>
        public static readonly Vector4 Court = new Vector4(9f, 36f, 11.5f, 0f), Garden = new Vector4(9.5f, 18f, 6.2f, 0f),
            TrackNorth = new Vector4(28f, 18f, 9.7f, 0f), TrackSouth = new Vector4(28f, 55.5f, 9.7f, 0f);

        /// <summary>Where people fight: calmer stone (sim x, z, radius).</summary>
        public static readonly Vector4 Fight = new Vector4(56f, 40f, 14f, 0f), FightEgg = new Vector4(56f, 9f, 8f, 0f);

        public static Look LookAt(double x, double z, double width)
        {
            x = Math.Min(x, width - x);
            bool In(Vector4 d) => (x - d.x) * (x - d.x) + (z - d.y) * (z - d.y) < d.z * d.z;
            return In(Court) ? Look.Court : In(Garden) ? Look.Garden : In(TrackNorth) || In(TrackSouth) ? Look.Track : Look.Road;
        }

        // ------------------------------------------------------------------------------------------------- what is added
        /// <summary>Hidden while the polish is on: the plain grey pointers that hang over the hill and the egg.</summary>
        public static bool Drops(string piece) => piece == "cm_marker_diamond";

        /// <summary>Drawn flat, without an ink line, like the kit's own tufts.</summary>
        public static bool IsFlat(string piece) => piece.StartsWith("env_p2_grass", StringComparison.Ordinal) || piece.StartsWith("env_p2_meadow", StringComparison.Ordinal) || piece == "env_p2_fern";
        /// <summary>They move in the wind and thin out on the lighter levels, like the kit's own tufts.</summary>
        public static bool Sways(string piece) => IsFlat(piece);

        /// <summary>No plant this near a spring (its pool is open water), u.</summary>
        public const double FromSpring = 1.3;

        /// <summary>In one of the pools painted into the ground, or at its very edge.</summary>
        public static bool InPool(List<GroundMarks.Pool> pools, double x, double z)
        {
            foreach (GroundMarks.Pool p in pools)
                for (int k = 0; k < 9; k++)
                    if (GroundMarks.Inside(p, (float)x + FromPool * (k % 3 - 1), (float)z + FromPool * (k / 3 - 1)) > 0f) return true;
            return false;
        }
        public const float FromPool = 0.22f;
        /// <summary>Half the width of a lane, u (CM_LANE in CMWorldGroundPaint.hlsl).</summary>
        public const float LaneHalf = 1.35f;

        /// <summary>Everything the polish adds, worked out from the finished plan; the plan itself is not touched. Always the same.</summary>
        public static List<WorldPlacement> Extras(WorldPlan plan, MapDef map)
        {
            var o = new List<WorldPlacement>(1600);
            int w = map.Width, h = map.Height;
            byte[] cells = plan.CellsAtPlan ?? map.Cells;
            var taken = new HashSet<int>();
            var springs = new List<Vector2>();
            List<GroundMarks.Pool> pools = GroundMarks.Pools(plan);
            pools.AddRange(GroundMarks.WidePools(plan));   // as large as they get with water and light on
            bool InWater(double x, double z) => springs.Exists(s => (s.x - x) * (s.x - x) + (s.y - z) * (s.y - z) < FromSpring * FromSpring) || InPool(pools, x, z);
            foreach (WorldPlacement p in plan.Placements)
            {
                if (p.Piece == "env_waterfall") springs.Add(new Vector2((float)p.SimX, (float)p.SimZ));
                if (p.Cat == "ground" || p.Cat == "sky" || p.Cat == "cliff" || p.Cat == "ground_decal" || p.Cat == "water" || p.SimX < 0 || p.SimZ < 0 || p.SimX >= w || p.SimZ >= h) continue;
                taken.Add((int)p.SimZ * w + (int)p.SimX);
            }
            bool Is(int x, int z, byte type) => x >= 0 && z >= 0 && x < w && z < h && cells[z * w + x] == type;
            // Meadow: tufts and flowers cell by cell, thick in drifts and at the foot of walls, none on a lane.
            for (int cz = 0; cz < h; cz++)
                for (int cx = 0; cx < w; cx++)
                {
                    if (cells[cz * w + cx] != Cell.Floor || taken.Contains(cz * w + cx)) continue;
                    double mx = cx + 0.5, mz = cz + 0.5;
                    if ((mx - 56) * (mx - 56) + (mz - 40) * (mz - 40) < 100 || (mx - 56) * (mx - 56) + (mz - 64) * (mz - 64) < 144) continue;   // the hill and the corruption island stay as they are
                    Look look = LookAt(mx, mz, w);
                    double lane = WorldDresser.PathDist(plan, mx, mz);
                    uint a = WorldDresser.H32(cx, cz, 5101);
                    double fromGarden = look == Look.Garden ? Math.Sqrt((Math.Min(mx, w - mx) - Garden.x) * (Math.Min(mx, w - mx) - Garden.x) + (mz - Garden.y) * (mz - Garden.y)) : 9;
                    if (fromGarden > 1.7 && fromGarden < 3.3) continue;   // the garden's walk
                    bool wall = Is(cx - 1, cz, Cell.Wall) || Is(cx + 1, cz, Cell.Wall) || Is(cx, cz - 1, Cell.Wall) || Is(cx, cz + 1, Cell.Wall);
                    double drift = fromGarden <= 1.7 ? 1 : wall ? 0.9 : Drift(mx, mz), want = lane < PlantsFromLane ? 0 : (look == Look.Road ? 0.75 : look == Look.Court ? 0.9 : 1.35) * (0.35 + 1.3 * drift) * Math.Min(1, 0.4 + (lane - PlantsFromLane) * 0.6);
                    int n = (int)want + ((a & 1023) / 1024.0 < want - (int)want ? 1 : 0);
                    for (int k = 0; k < n; k++)
                    {
                        uint r = WorldDresser.H32(cx * 7 + k, cz, 5209);
                        double x = cx + 0.12 + 0.76 * ((r & 255) / 255.0), z = cz + 0.12 + 0.76 * (((r >> 8) & 255) / 255.0);
                        if (WorldDresser.PathDist(plan, x, z) < PlantsFromLane || InWater(x, z)) continue;
                        uint pick = (r >> 16) & 15;
                        string piece = look == Look.Track && pick < 5 ? "env_p2_fern"
                            : drift > 0.58 && pick < 9 ? (look == Look.Garden ? "env_p2_meadow_a" : look == Look.Track ? "env_p2_meadow_c" : "env_p2_meadow_b")
                            : pick < 11 ? "env_p2_grass_a" : pick < 14 ? "env_p2_grass_b" : "env_p2_grass_c";
                        Plant(o, piece, x, map.Height01[cz * w + cx], z, (r >> 20) % 360, 0.8f + 0.3f * ((r >> 28) / 15f));
                    }
                }
            // A fringe of long grass on the lip of every island.
            foreach (WorldEdge e in plan.Rim)
            {
                if (e.Bridge) continue;
                uint r = WorldDresser.H32((long)(e.Px * 4 + e.Qx * 4), (long)(e.Pz * 4 + e.Qz * 4), 5303);
                if ((r & 7) < 3) continue;
                double f = 0.25 + 0.5 * ((r >> 8 & 255) / 255.0), x = e.Px + (e.Qx - e.Px) * f + e.Nx * 0.02, z = e.Pz + (e.Qz - e.Pz) * f + e.Nz * 0.02;
                if ((x - 56) * (x - 56) + (z - 64) * (z - 64) < 144 || InWater(x, z)) continue;
                Plant(o, (r >> 16 & 3) == 0 ? "env_p2_grass_b" : "env_p2_grass_c", x, e.H - 0.03, z, (r >> 20) % 360, 1.15f);
            }
            return o;
        }

        /// <summary>The ground under it is gone (dug, or built on).</summary>
        public static bool Uprooted(in WorldPlacement p, WorldPlan plan)
        {
            if ((p.Cat != "p2_plant" && p.Cat != "p2_ground") || plan.CellsAtPlan == null) return false;
            int cx = (int)Math.Floor(p.SimX), cz = (int)Math.Floor(p.SimZ);
            if (cx < 0 || cz < 0 || cx >= plan.Width || cz >= plan.Height) return false;
            int type = plan.CellsAtPlan[cz * plan.Width + cx];
            return type != Cell.Floor && type != Cell.Void;   // the fringe hangs just over the rim
        }

        static void Plant(List<WorldPlacement> o, string piece, double x, double y, double z, float yaw, float size) => o.Add(new WorldPlacement
        {
            Piece = piece, Cat = "p2_plant", Team = WorldTeam.None, SimX = x, SimZ = z, Y = y,
            Matrix = Matrix4x4.TRS(new Vector3((float)x, (float)y, (float)-z), Quaternion.Euler(0f, yaw, 0f), Vector3.one * size),
        });

        /// <summary>Soft clumps, 0 to 1.</summary>
        static double Drift(double x, double z)
        {
            double V(double fx, double fz)
            {
                long ix = (long)Math.Floor(fx), iz = (long)Math.Floor(fz);
                double u = fx - ix, v = fz - iz;
                u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v);
                double R(long a, long b) => (WorldDresser.H32(a, b, 5407) & 0xFFFF) / 65535.0;
                return (R(ix, iz) * (1 - u) + R(ix + 1, iz) * u) * (1 - v) + (R(ix, iz + 1) * (1 - u) + R(ix + 1, iz + 1) * u) * v;
            }
            return Math.Max(0, Math.Min(1, (V(x * 0.3, z * 0.3) * 0.65 + V(x * 0.8 + 9, z * 0.8) * 0.35 - 0.22) * 1.7));
        }

        // ------------------------------------------------------------------------------------------------- colour, point by point
        /// <summary>How a placement's colours are changed while its chunk is combined (0 = not at all).</summary>
        public struct Tone { public byte Kind; public uint Seed; }
        public const byte Planks = 1, Leaves = 2, Rubble = 3, Courses = 4, Arena = 5;

        public static Tone ToneOf(in WorldPlacement p, double width)
        {
            string s = p.Piece;
            var t = new Tone { Seed = WorldDresser.H32((long)Math.Floor(p.SimX * 8), (long)Math.Floor(p.SimZ * 8), 5501) };
            if (s.StartsWith("env_bridge_", StringComparison.Ordinal)) t.Kind = Planks;
            else if (s.StartsWith("env_tree_", StringComparison.Ordinal) || s == "env_bush")
            {
                if ((p.SimX - 56) * (p.SimX - 56) + (p.SimZ - 64) * (p.SimZ - 64) < 196) return t;
                t.Kind = Leaves;
                Look look = LookAt(p.SimX, p.SimZ, width);
                uint r = t.Seed & 7;
                // Golden trees on the track islands, pale blossom in the gardens, two greens everywhere else.
                t.Seed = look == Look.Track ? (r < 4 ? 1u : r < 6 ? 2u : 0u) : look == Look.Garden ? (r < 5 ? 3u : 0u) : r < 3 ? 4u : r < 5 ? 2u : 0u;
                if (t.Seed == 0) t.Kind = 0;
            }
            else if (s.StartsWith("cm_hill_dais", StringComparison.Ordinal) || s.StartsWith("cm_hill_rim_", StringComparison.Ordinal)) t.Kind = Arena;
            else if (s.StartsWith("cm_hill_", StringComparison.Ordinal) || s.StartsWith("cm_tower", StringComparison.Ordinal) || s.StartsWith("cm_layout_", StringComparison.Ordinal) || s.StartsWith("cm_wall_", StringComparison.Ordinal)) t.Kind = Courses;
            else if (s == "env_ruin_rubble" || s == "env_pebbles" || s == "env_edge_stones") t.Kind = Rubble;
            return t;
        }

        /// <summary>Pure arithmetic, any thread. part: which loose part of the model the point belongs to (a plank); up: how
        /// far it looks up, -1 to 1.</summary>
        public static Color32 Shade(in Tone t, int part, Color32 c, float up = 0f)
        {
            if (t.Kind == 0 || c.a >= 16) return c;   // team colours and lights are never touched
            float r = c.r, g = c.g, b = c.b;
            if (t.Kind == Planks)
            {
                if (r < b) return c;   // iron, rope and stone keep their colour
                uint h = (t.Seed + (uint)part * 2654435761u) * 2246822519u;
                h ^= h >> 13;
                uint k = h % 16;
                float grey = 0.35f * r + 0.45f * g + 0.2f * b, v = 0.92f + 0.16f * ((h >> 8 & 255) / 255f);
                if (k < 5) { r *= 1.16f; g *= 1.22f; b *= 1.18f; }                                                                        // honey
                else if (k < 8) { r = (r * 0.35f + grey * 0.65f) * 1.22f; g = (g * 0.35f + grey * 0.65f) * 1.18f; b = (b * 0.35f + grey * 0.65f) * 1.12f; }   // silver, left in the rain
                else if (k < 10) { r *= 0.70f; g *= 0.68f; b *= 0.74f; }                                                                   // tarred
                else if (k == 10) { r *= 0.86f; g *= 1.16f; b *= 0.78f; }                                                                 // mossy
                r *= v; g *= v; b *= v;
            }
            else if (t.Kind == Leaves)
            {
                if (g <= r * 1.02f || g <= b) return c;   // bark
                switch (t.Seed)
                {
                    case 1: r = r * 0.55f + g * 0.66f; g *= 0.93f; b *= 0.72f; break;                     // gold
                    case 2: r *= 1.12f; g *= 0.98f; b *= 0.72f; break;                                    // olive
                    case 3: { float l = g / 208f; l = 0.42f + 0.58f * l; r = 252f * l; g = 240f * l; b = 214f * l; break; }   // cream blossom
                    default: r *= 0.72f; g *= 0.90f; b *= 1.12f; break;                                   // blue-green
                }
            }
            else if (t.Kind == Courses)
            {
                // The jagged light and dark steps on the stone walls: the models paint the narrow tops of their dark courses almost as pale as
                // the capping stones, and the light and the worn edges lift them again. They go back to a little above their own stone.
                if (up < 0.35f || r < 134f || r > 186f || Math.Abs(r - g) > 16f || r < b) return c;
                r *= 0.72f; g *= 0.72f; b *= 0.76f;
            }
            else if (t.Kind == Arena)
            {
                // The stone people fight on: a third less colour and a little darker, so the fighters are the most colourful thing on it.
                float most = Math.Max(r, Math.Max(g, b)), least = Math.Min(r, Math.Min(g, b));
                if (r <= b || g > r || most - least > most * 0.55f) return c;   // moss, slate and the bright ring keep theirs
                float l = 0.30f * r + 0.59f * g + 0.11f * b;
                r = (l + (r - l) * 0.62f) * 0.92f; g = (l + (g - l) * 0.62f) * 0.92f; b = (l + (b - l) * 0.62f) * 0.92f;
            }
            else if (r > 120f) { float v = 0.72f + 0.12f * ((t.Seed >> 5 & 255) / 255f); r *= v; g *= v * 0.95f; b *= v * 0.82f; }
            return new Color32(Byte(r), Byte(g), Byte(b), c.a);
        }

        static byte Byte(float v) => (byte)(v < 0f ? 0f : v > 255f ? 255f : v + 0.5f);

        // ------------------------------------------------------------------------------------------------- wall tops
        /// <summary>Walls with a walk of planks on top and stone blocks standing on it.</summary>
        public static bool HasWalk(string mesh) => mesh != null && (mesh.StartsWith("cm_hill_arc", StringComparison.Ordinal) || mesh.StartsWith("cm_hill_breakable_intact", StringComparison.Ordinal)
            || mesh.StartsWith("cm_district_walls", StringComparison.Ordinal) || mesh.StartsWith("cm_wall_", StringComparison.Ordinal));

        /// <summary>The blocks on a wall began below the planks, which ran through them. Here each block's foot is lifted onto the planks
        /// it stands over; its top stays where it was. v is changed in place. Returns the blocks moved.</summary>
        public static int Seat(Vector3[] v, Color32[] c, int[] tris)
        {
            if (c.Length != v.Length || tris.Length == 0) return 0;
            int[] of = ShrineEgg.Islands(v, tris, out int count);
            var lo = new Vector3[count];
            var hi = new Vector3[count];
            var plank = new bool[count];
            for (int i = 0; i < count; i++) { lo[i] = Vector3.one * 1e9f; hi[i] = Vector3.one * -1e9f; }
            foreach (int i in tris)
            {
                int k = of[i];
                lo[k] = Vector3.Min(lo[k], v[i]);
                hi[k] = Vector3.Max(hi[k], v[i]);
                plank[k] = !WorldView.IsCloth(c[i]) && c[i].r > c[i].b * 1.7f && c[i].r > c[i].g * 1.25f;
            }
            for (int k = 0; k < count; k++) plank[k] &= hi[k].y - lo[k].y < 0.14f && hi[k].y > 1f && Mathf.Max(hi[k].x - lo[k].x, hi[k].z - lo[k].z) > 0.3f;
            var foot = new float[count];
            int moved = 0;
            for (int k = 0; k < count; k++)
            {
                foot[k] = float.MinValue;
                if (plank[k] || hi[k].y - lo[k].y < 0.4f) continue;
                for (int p = 0; p < count; p++)
                {
                    // The planks it stands in: its foot is under their top (by less than half a u), its body well above them.
                    if (!plank[p] || lo[k].y > hi[p].y - 0.01f || lo[k].y < hi[p].y - 0.5f || hi[k].y < hi[p].y + 0.35f) continue;
                    if (lo[k].x > hi[p].x || hi[k].x < lo[p].x || lo[k].z > hi[p].z || hi[k].z < lo[p].z) continue;
                    foot[k] = Mathf.Max(foot[k], hi[p].y + 0.004f);
                }
                if (foot[k] > float.MinValue) moved++;
            }
            if (moved == 0) return 0;
            for (int i = 0; i < v.Length; i++)
            {
                int k = of[i];
                if (k < 0 || k >= count || foot[k] == float.MinValue) continue;
                v[i].y = foot[k] + (v[i].y - lo[k].y) * (hi[k].y - foot[k]) / (hi[k].y - lo[k].y);
            }
            return moved;
        }

        // ------------------------------------------------------------------------------------------------- roofs
        /// <summary>The bases' and gates' own buildings; the hill's and the shrine's stay as they are.</summary>
        public static bool TilesRoof(string mesh) => mesh != null && !mesh.StartsWith("cm_hill_", StringComparison.Ordinal) && !mesh.StartsWith("cm_shrine_", StringComparison.Ordinal);
        /// <summary>The square posts either side of a base's gates (not the low ones round the shrine): the largest flat roofs of all.</summary>
        public static bool GatePost(string mesh) => mesh != null && mesh.StartsWith("cm_gate_post", StringComparison.Ordinal) && !mesh.StartsWith("cm_gate_post_ring", StringComparison.Ordinal);

        /// <summary>The stepped round roofs of the towers: two courses of slate, then one in the team's colour, a little darker than before.</summary>
        public static void Cone(string mesh, Vector3[] v, Color32[] c)
        {
            if (!mesh.StartsWith("cm_tower", StringComparison.Ordinal) || c.Length != v.Length) return;
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < v.Length; i++) if (WorldView.IsCloth(c[i])) { low = Mathf.Min(low, v[i].y); high = Mathf.Max(high, v[i].y); }
            if (high - low < 0.5f) return;
            for (int i = 0; i < v.Length; i++)
            {
                if (!WorldView.IsCloth(c[i])) continue;
                int step = Mathf.Max(0, Mathf.CeilToInt((v[i].y - low) / 0.25f - 0.3f)) % 3;
                c[i] = step == 0 ? new Color32((byte)(c[i].r * TrimValue), (byte)(c[i].g * TrimValue), (byte)(c[i].b * TrimValue), c[i].a) : step == 1 ? Tiles[0] : Tiles[1];
            }
        }
        /// <summary>Tiles on the pointed square roofs of the gate posts: four slopes of the team's colour that meet in one point. Returns the roofs.</summary>
        public static int Hips(Vector3[] v, Color32[] c, int[] tris, List<Vector3> oV, List<Vector3> oN, List<Color32> oC)
        {
            var tops = new Dictionary<Vector3Int, List<int>>();
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                if (!WorldView.IsCloth(c[tris[t]])) continue;
                Vector3 x = Vector3.Cross(v[tris[t + 1]] - v[tris[t]], v[tris[t + 2]] - v[tris[t]]);
                float m = x.magnitude;
                if (m < 0.4f || x.y / m < 0.6f || x.y / m > 0.97f) continue;
                Vector3 top = v[tris[t]];
                for (int k = 1; k < 3; k++) if (v[tris[t + k]].y > top.y) top = v[tris[t + k]];
                var key = new Vector3Int(Mathf.RoundToInt(top.x * 100f), Mathf.RoundToInt(top.y * 100f), Mathf.RoundToInt(top.z * 100f));
                if (!tops.TryGetValue(key, out List<int> list)) tops[key] = list = new List<int>();
                list.Add(t);
            }
            int roofs = 0;
            foreach (List<int> four in tops.Values)
            {
                if (four.Count != 4) continue;
                Vector3 top = v[tris[four[0]]];
                foreach (int t in four) for (int k = 0; k < 3; k++) if (v[tris[t + k]].y > top.y) top = v[tris[t + k]];
                var foot = new List<Vector3>();
                foreach (int t in four)
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 p = v[tris[t + k]];
                        if (top.y - p.y > 0.1f && !foot.Exists(o => (o - p).sqrMagnitude < 0.01f)) foot.Add(p);
                    }
                if (foot.Count != 4) continue;
                foot.Sort((a, b) => Mathf.Atan2(a.z - top.z, a.x - top.x).CompareTo(Mathf.Atan2(b.z - top.z, b.x - top.x)));
                var q = new Vector2[4];
                float low = 0f;
                for (int k = 0; k < 4; k++) { q[k] = new Vector2(foot[k].x, foot[k].z); low += foot[k].y * 0.25f; }
                Color32 own = c[tris[four[0]]];
                foreach (int t in four)
                    for (int k = 0; k < 3; k++) c[tris[t + k]] = new Color32((byte)(own.r * TrimValue), (byte)(own.g * TrimValue), (byte)(own.b * TrimValue), own.a);
                Tile(q, low + CapDetail.Lift, own, oV, oN, oC, top.y - low);
                roofs++;
            }
            return roofs;
        }

        public const float RoofRise = 0.24f, RoofTrim = 0.80f, TrimValue = 0.74f;
        static readonly Color32[] Tiles = { new Color32(88, 92, 108, 0), new Color32(104, 104, 114, 0), new Color32(120, 110, 98, 0), new Color32(78, 80, 96, 0), new Color32(98, 90, 84, 0), new Color32(112, 126, 74, 0) };

        /// <summary>A low tiled hip roof on a flat square roof: two rows of tiles a side, a cap in the team's colour. The band outside
        /// RoofTrim is the old roof, which stays the team's. q: the four corners in order, y the height. 46 triangles.</summary>
        public static void Tile(Vector2[] q, float y, Color32 own, List<Vector3> oV, List<Vector3> oN, List<Color32> oC, float hip = 0f)
        {
            // hip: the roof already rises that much to a point in the middle, so the tiles lie on it.
            float side = Mathf.Min((q[1] - q[0]).magnitude, (q[2] - q[1]).magnitude), rise = hip > 0f ? hip : Mathf.Min(RoofRise, side * 0.2f), foot = hip > 0f ? 1f : RoofTrim;
            Vector3 P(float a, float b)
            {
                Vector2 p = Vector2.Lerp(Vector2.Lerp(q[0], q[1], (a + 1f) * 0.5f), Vector2.Lerp(q[3], q[2], (a + 1f) * 0.5f), (b + 1f) * 0.5f);
                return new Vector3(p.x, y + rise * (1f - Mathf.Max(Mathf.Abs(a), Mathf.Abs(b)) / foot), p.y);
            }
            void Tri(Vector3 a, Vector3 b, Vector3 c, Color32 col)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (n.y < 0f) { Vector3 t = b; b = c; c = t; n = n * -1f; }
                n = n.normalized;
                oV.Add(a); oV.Add(b); oV.Add(c);
                for (int k = 0; k < 3; k++) { oN.Add(n); oC.Add(col); }
            }
            uint seed = (uint)(int)(q[0].x * 977f) * 31u + (uint)(int)(q[0].y * 613f);
            float[] ring = { RoofTrim, 0.50f, 0.20f };
            var gap = new Color32(48, 48, 58, 0);   // the dark between the tiles
            for (int s = 0; s < 4; s++)
            {
                // a runs along the side, d is how far out it is.
                Vector3 S(float a, float d) => s == 0 ? P(a, d) : s == 1 ? P(d, -a) : s == 2 ? P(-a, -d) : P(-d, a);
                Tri(S(-RoofTrim, RoofTrim), S(RoofTrim, RoofTrim), S(0f, 0f), gap);
                for (int k = 0; k < 2; k++)
                {
                    int n = 3 - k;
                    float o = ring[k], i = ring[k + 1];
                    for (int j = 0; j < n; j++)
                    {
                        float a0 = -1f + 2f * j / n + 0.05f, a1 = -1f + 2f * (j + 1) / n - 0.05f;
                        uint h = (seed + (uint)(s * 16 + k * 5 + j)) * 2654435761u;
                        h ^= h >> 15;
                        Color32 col = Tiles[h % 11 < 10 ? h % 5 : 5];
                        // Its foot lifts a little over the course below, so every row has an edge.
                        Vector3 up = new Vector3(0f, 0.045f, 0f), A = S(a0 * o, o) + up, B = S(a1 * o, o) + up, C = S(a1 * i, i + 0.03f) + up * 0.4f, D = S(a0 * i, i + 0.03f) + up * 0.4f;
                        Tri(A, B, C, col); Tri(A, C, D, col);
                    }
                }
            }
            var lift = new Vector3(0f, 0.05f, 0f);
            Vector3 u0 = P(-0.22f, -0.22f) + lift, u1 = P(0.22f, -0.22f) + lift, u2 = P(0.22f, 0.22f) + lift, u3 = P(-0.22f, 0.22f) + lift;
            var cap = new Color32((byte)(own.r * 0.9f), (byte)(own.g * 0.9f), (byte)(own.b * 0.9f), own.a);
            Tri(u0, u1, u2, cap); Tri(u0, u2, u3, cap);
        }
    }
}
