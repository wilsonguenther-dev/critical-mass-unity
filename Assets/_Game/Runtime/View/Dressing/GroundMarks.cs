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
        /// <summary>The owners' yes to what a match leaves on the ground (BattleMarks), and to the signs at the pillars' feet with it. False = as before.</summary>
        public const bool Default = false;
        /// <summary>Turns it on for one filmed run (an automation flag must be there too).</summary>
        public const string Flag = "-groundmarks";
        static bool? _on;
        public static bool On => _on ?? (_on = Default || Game.AutoplayArgs.HasAutomationFlag(Flag)).Value;
        /// <summary>Tests and pictures; counts from the next world on.</summary>
        public static void Set(bool on) => _on = on;
        /// <summary>The map is there and shown: the effects then hand their cracks and scorch over to it soon.</summary>
        public static bool Kept { get; internal set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests() { _on = null; Kept = false; }

        public const string Puddle = "env_puddle", Shrine = "cm_shrine_core";
        /// <summary>The puddle plate's half sizes, and the shrine's pool in its own model (under its little waterfall): middle and radius.</summary>
        public const float PuddleX = 0.72f, PuddleZ = 0.42f, ShrinePoolZ = 3.3f, ShrinePoolRadius = 0.92f;
        /// <summary>How far from the waterline the map reaches, each way (u).</summary>
        public const float Shore = 0.5f;

        /// <summary>Uneven 0 is a plain oval; anything else bends the outline, each number its own way.</summary>
        public struct Pool { public float X, Z, AlongX, AlongZ, HalfLong, HalfShort, Uneven; }

        /// <summary>Every pool of a plan, sim space.</summary>
        public static List<Pool> Pools(WorldPlan plan)
        {
            List<Pool> o = Placed(plan);
            if (WorldPolish2.On) o.RemoveAll(p => p.HalfLong > p.HalfShort * 1.05f && OnLane(plan, p));   // the lanes of the second polish stay whole
            return o;
        }

        /// <summary>Some of the water would lie on a lane (never asked about the shrine's own basin).</summary>
        static bool OnLane(WorldPlan plan, in Pool p)
        {
            for (int i = 0; i < 24; i++)
            {
                float t = i * Mathf.PI / 12f, a = Mathf.Cos(t) * p.HalfLong * Bend, b = Mathf.Sin(t) * p.HalfShort * Bend;
                if (WorldDresser.PathDist(plan, p.X + a * p.AlongX - b * p.AlongZ, p.Z + a * p.AlongZ + b * p.AlongX) < WorldPolish2.LaneHalf) return true;
            }
            return WorldDresser.PathDist(plan, p.X, p.Z) < WorldPolish2.LaneHalf;
        }

        static List<Pool> Placed(WorldPlan plan)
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

        /// <summary>The half lengths a puddle may take with water and light on (u), largest first, and how wide it is against that. At the match
        /// camera a unit is about 73 pixels: the smallest is still about 150 by 80.</summary>
        static readonly float[] Lengths = { 1.40f, 1.25f, 1.10f, 0.98f };
        const float Wide = 0.68f, Bend = 1.18f;

        /// <summary>The pools with water and light on: large enough to read as water, with an uneven outline, moved up to a step aside so
        /// that they lie on level ground clear of trees, rocks and walls. One that finds no room is left out. Only paint: nothing in the
        /// match reads it.</summary>
        public static List<Pool> WidePools(WorldPlan plan)
        {
            var ground = new Dictionary<long, float>();
            var things = new List<Vector3>();   // sim x, z, how near a waterline may come
            var banks = new List<Vector3>();    // the same for a stream
            foreach (WorldPlacement p in plan.Placements)
            {
                Vector3 at = p.Matrix.MultiplyPoint3x4(Vector3.zero);
                if (p.Piece == "env_ground_cell") ground[Cell(at.x, -at.z)] = at.y;
                else if (Clear(p) > 0f)
                {
                    things.Add(new Vector3(at.x, -at.z, Clear(p)));
                    banks.Add(p.Piece == "env_reeds" || p.Piece == "env_stump" ? new Vector3(at.x, -at.z, Small) : things[things.Count - 1]);   // reeds and an old stump may stand at its edge
                }
            }
            var o = new List<Pool>();
            foreach (Pool small in Placed(plan))
            {
                Pool p = small;
                p.Uneven = 1f + Mathf.Repeat(small.X * 3.7f + small.Z * 5.3f, 6f);
                bool puddle = small.HalfLong > small.HalfShort * 1.05f;
                if (!puddle || Fit(ref p, ground, things, WorldPolish2.On ? plan : null)) o.Add(p);   // the shrine's pool has its own basin
            }
            int ponds = o.Count;
            foreach (WaterLight.Pour f in WaterLight.Pours(plan, WaterLight.Yaw)) Feed(o, f, ponds, ground, things, banks, WorldPolish2.On ? plan : null);
            return o;
        }

        /// <summary>The stream of a fall: half its width, how far apart the rounds lie that it is painted with, how far from the lip it may bend (u).</summary>
        const float StreamHalf = 0.50f, Round = 0.26f, Straight = 0.75f, Small = 0.15f;
        static readonly float[] Sizes = { 1f, 0.8f }, Springs = { 3.8f, 3.2f, 2.7f, 2.2f, 1.8f }, Bends = { 0.30f, -0.30f, 0.15f, -0.15f, 0.07f, -0.07f, 0f, 0.5f, -0.5f };

        /// <summary>What feeds a fall: a stream that runs to the lip and widens there, out of a pool that lies near or else out of a spring of its
        /// own, in a slow bend round whatever stands about. Where there is no room for one, a small spring right behind the lip.</summary>
        static void Feed(List<Pool> o, in WaterLight.Pour f, int ponds, Dictionary<long, float> ground, List<Vector3> things, List<Vector3> banks, WorldPlan lanes)
        {
            Vector2 lip = new Vector2(f.Lip.x, -f.Lip.z), way = new Vector2(f.Out.x, -f.Out.y), side = new Vector2(-way.y, way.x);
            o.Add(new Pool { X = lip.x - way.x * 0.45f, Z = lip.y - way.y * 0.45f, AlongX = side.x, AlongZ = side.y, HalfLong = f.Half * 1.06f, HalfShort = 0.50f });
            banks = banks.FindAll(b => Mathf.Abs(b.x - lip.x) < 8f && Mathf.Abs(b.y - lip.y) < 8f);
            List<Vector3> big = things.FindAll(b => b.z > Small && Mathf.Abs(b.x - lip.x) < 8f && Mathf.Abs(b.y - lip.y) < 8f);
            float uneven = 1f + Mathf.Repeat(f.Lip.x * 2.3f - f.Lip.z * 1.9f, 6f);
            var run = new List<Pool>();
            int best = -1;
            float near = 5.5f;
            for (int i = 0; i < ponds; i++)
            {
                if (o[i].HalfLong <= o[i].HalfShort * 1.05f) continue;   // the egg's
                var v = new Vector2(lip.x - o[i].X, lip.y - o[i].Z);
                float back = Vector2.Dot(v, way), off = Mathf.Abs(Vector2.Dot(v, side));
                if (back < 1.4f || off > back * 1.1f || v.magnitude >= near || !Runs(run, lip, way, new Vector2(o[i].X, o[i].Z), ground, banks, lanes)) continue;
                near = v.magnitude;
                best = i;
            }
            if (best >= 0)
            {
                Runs(run, lip, way, new Vector2(o[best].X, o[best].Z), ground, banks, lanes);
                o.AddRange(run);
                return;
            }
            foreach (float size in Sizes)
            foreach (float back in Springs)
            foreach (float bend in Bends)
            {
                Vector2 at = lip - way * back + side * (bend * back);
                float a = uneven * 1.7f;
                var spring = new Pool { X = at.x, Z = at.y, AlongX = Mathf.Cos(a), AlongZ = Mathf.Sin(a), HalfLong = 0.92f * size, HalfShort = 0.66f * size, Uneven = uneven };
                if (!ground.TryGetValue(Cell(at.x, at.y), out float level) || !Lies(spring, ground, level, big) || banks.Exists(b => b.z <= Small && Inside(spring, b.x, b.y) > 0.05f) || (lanes != null && OnLane(lanes, spring))) continue;
                if (!Runs(run, lip, way, at, ground, banks, lanes)) continue;
                o.AddRange(run);
                o.Add(spring);
                return;
            }
            o.Add(new Pool { X = lip.x - way.x * 1.05f, Z = lip.y - way.y * 1.05f, AlongX = side.x, AlongZ = side.y, HalfLong = 0.72f, HalfShort = 0.56f, Uneven = uneven });
        }

        /// <summary>The rounds of a stream from the lip back to a pool; false when it would leave the level, cross a lane or run through something.</summary>
        static bool Runs(List<Pool> run, Vector2 lip, Vector2 way, Vector2 from, Dictionary<long, float> ground, List<Vector3> things, WorldPlan lanes)
        {
            run.Clear();
            Vector2 a = lip - way * Straight;
            float far = (from - a).magnitude;
            Vector2 b = a - way * (far * 0.50f), c = from + way * (far * 0.20f);
            if (!ground.TryGetValue(Cell(lip.x - way.x * 0.8f, lip.y - way.y * 0.8f), out float level)) return false;
            int n = Mathf.Max(2, Mathf.CeilToInt(far * 1.12f / Round));
            for (int i = 0; i <= n; i++)
            {
                float t = (float)i / n, u = 1f - t;
                Vector2 at = a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + from * (t * t * t);
                float flare = Mathf.Clamp01(1f - t * far / 1.3f);
                float half = StreamHalf * (1f + 0.75f * flare * flare * (3f - 2f * flare) + 0.10f * Mathf.Sin(t * far * 2.6f + lip.x));
                var p = new Pool { X = at.x, Z = at.y, AlongX = 1f, AlongZ = 0f, HalfLong = half, HalfShort = half };
                if (lanes != null && WorldDresser.PathDist(lanes, at.x, at.y) < WorldPolish2.LaneHalf + half) return false;
                for (int k = 0; k < 8; k++)
                {
                    float w = k * Mathf.PI / 4f, x = at.x + Mathf.Cos(w) * (half + 0.1f), z = at.y + Mathf.Sin(w) * (half + 0.1f);
                    bool land = ground.TryGetValue(Cell(x, z), out float y);
                    if (!land && t * far < 0.9f) continue;   // by the lip the rim of the island may cut it off
                    if (!land || Mathf.Abs(y - level) > 0.05f) return false;
                }
                if (t * far > 0.9f) foreach (Vector3 s in things)   // what stands at the lip stood in the water there before
                    if (Mathf.Abs(s.x - at.x) < 2f && Mathf.Abs(s.y - at.y) < 2f && Inside(p, s.x, s.y) > (s.z <= Small ? 0.24f : -0.3f * s.z)) return false;   // a tuft may stand in the edge of it, a tree on its bank
                run.Add(p);
            }
            return true;
        }

        static long Cell(float x, float z) => (long)Mathf.FloorToInt(x) * 4096 + Mathf.FloorToInt(z);

        /// <summary>How far a waterline stays from the middle of a thing (u); 0 for what may stand in or over water.</summary>
        static float Clear(in WorldPlacement p)
        {
            switch (p.Cat)
            {
                case "tree": return 0.55f;
                case "rock_big": case "landmark": return 1.0f;
                case "crystal": case "break": return 0.75f;
                case "base": return p.Piece == "cm_light_pool" ? 0f : 0.7f;
                case "bridge": return 1.0f;
                case "dress_tall": case "small_tall": return 0.6f;
                case "small": return p.Piece == "env_stump" || p.Piece == "env_bush" ? 0.6f : 0.15f;
                default: return 0f;
            }
        }

        static bool Fit(ref Pool p, Dictionary<long, float> ground, List<Vector3> things, WorldPlan lanes)
        {
            float x = p.X, z = p.Z, turn = Mathf.Atan2(p.AlongZ, p.AlongX);
            if (!ground.TryGetValue(Cell(x, z), out float level)) return false;
            foreach (float length in Lengths)
            for (int ring = 0; ring < 4; ring++)
            for (int side = 0; side < (ring == 0 ? 1 : 8); side++)
            for (int spin = 0; spin < 6; spin++)
            {
                float a = turn + spin * Mathf.PI / 6f, b = side * Mathf.PI / 4f;
                p.X = x + Mathf.Cos(b) * ring * 0.4f;
                p.Z = z + Mathf.Sin(b) * ring * 0.4f;
                p.AlongX = Mathf.Cos(a);
                p.AlongZ = Mathf.Sin(a);
                p.HalfLong = length;
                p.HalfShort = length * Wide;
                if (Lies(p, ground, level, things) && (lanes == null || !OnLane(lanes, p))) return true;
            }
            return false;
        }

        static bool Lies(in Pool p, Dictionary<long, float> ground, float level, List<Vector3> things)
        {
            for (int i = 0; i < 24; i++)
            {
                float t = i * Mathf.PI / 12f, a = Mathf.Cos(t) * (p.HalfLong * Bend + 0.25f), b = Mathf.Sin(t) * (p.HalfShort * Bend + 0.25f);
                if (!ground.TryGetValue(Cell(p.X + a * p.AlongX - b * p.AlongZ, p.Z + a * p.AlongZ + b * p.AlongX), out float y) || Mathf.Abs(y - level) > 0.05f) return false;
            }
            foreach (Vector3 t in things)
                if (Mathf.Abs(t.x - p.X) < 3f && Mathf.Abs(t.y - p.Z) < 3f && Inside(p, t.x, t.y) > -t.z) return false;
            return true;
        }

        /// <summary>How far inside a pool a point lies (u, negative outside; near enough for an oval).</summary>
        public static float Inside(in Pool p, float x, float z)
        {
            float dx = x - p.X, dz = z - p.Z, a = (dx * p.AlongX + dz * p.AlongZ) / p.HalfLong, b = (-dx * p.AlongZ + dz * p.AlongX) / p.HalfShort;
            float k = Mathf.Sqrt(a * a + b * b), g = Mathf.Sqrt(a * a / (p.HalfLong * p.HalfLong) + b * b / (p.HalfShort * p.HalfShort));
            if (p.Uneven != 0f && k > 1e-3f)
            {
                float t = Mathf.Atan2(b, a), s = p.Uneven;   // broad bays and a few small ones
                float out1 = 1f + 0.085f * Mathf.Sin(2f * t + s * 2.1f) + 0.075f * Mathf.Sin(3f * t + s * 4.7f) + 0.055f * Mathf.Sin(5f * t + s * 3.3f);
                k /= out1;
                g /= out1;
            }
            return k < 1e-3f ? p.HalfShort : (1f - k) * k / Mathf.Max(1e-4f, g);
        }

        /// <summary>RGBA bytes for the ground: the seam in red (or none), water in green.</summary>
        public static byte[] Compute(WorldPlan plan, byte[] seam, int cols, int rows, bool water)
        {
            var o = new byte[cols * rows * 4];
            if (seam != null && seam.Length == cols * rows) for (int i = 0; i < seam.Length; i++) o[i * 4] = seam[i];
            if (water) PaintWater(o, Pools(plan), cols, rows);
            return o;
        }

        /// <summary>The pools into the green bytes of an RGBA map (whose green was empty).</summary>
        internal static void PaintWater(byte[] o, List<Pool> pools, int cols, int rows)
        {
            const int T = ContactShade.TexelsPerUnit;
            foreach (Pool p in pools)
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
        }

        /// <summary>The triangles of the shrine model that are its old flat pool and white ring.</summary>
        public static bool IsOldPool(Vector3 a, Vector3 b, Vector3 c) => OnPool(a) && OnPool(b) && OnPool(c);

        static bool OnPool(Vector3 v) => v.y < 0.1f && v.x * v.x + (v.z - ShrinePoolZ) * (v.z - ShrinePoolZ) < 0.98f * 0.98f;
    }

    /// <summary>
    /// The ground's marks map (red = seam, green = water) kept through a match. A dig, a placed block or a new plan changes a small
    /// part of it or nothing: Update works out only that part, in its own buffers, and says whether there is anything to upload.
    /// Used by one thread at a time (a worker; the main thread reads Pixels once it is done).
    /// </summary>
    public sealed class GroundMap
    {
        readonly ContactShade _seam = new ContactShade();
        List<GroundMarks.Pool> _pools, _wide;
        WorldPlan _wideOf;
        bool _shade, _water, _lamps;
        public byte[] Pixels { get; private set; } = Array.Empty<byte>();

        /// <summary>The next Update makes the whole map anew (after one that failed half way).</summary>
        public void Forget() => Pixels = Array.Empty<byte>();

        /// <summary>Brings Pixels up to date with the plan and the grid; false when they are the same as before.</summary>
        public bool Update(WorldPlan plan, byte[] cells, sbyte[] lift, double[] height, Func<string, Vector3[]> foot, bool shade, bool water, bool lamps = false)
        {
            int cols = plan.Width * ContactShade.TexelsPerUnit, rows = plan.Height * ContactShade.TexelsPerUnit;
            bool all = Pixels.Length != cols * rows * 4 || shade != _shade || water != _water || lamps != _lamps;
            if (all)
            {
                Pixels = new byte[cols * rows * 4];
                _seam.Forget();
                _pools = null;
                _shade = shade;
                _water = water;
                _lamps = lamps;
                if (lamps) WaterLight.PaintLamps(Pixels, WaterLight.Lamps(plan), cols, rows);   // blue and alpha: they stay for the whole match
            }
            bool changed = all;
            if (shade && _seam.Refresh(plan, cells, lift, height, foot, out RectInt r))
            {
                changed = true;
                for (int z = r.yMin; z < r.yMax; z++) for (int x = r.xMin; x < r.xMax; x++) Pixels[(z * cols + x) * 4] = _seam.Texels[z * cols + x];
            }
            if (!water) return changed;
            if (lamps && _wideOf != plan) { _wide = GroundMarks.WidePools(plan); _wideOf = plan; }   // once a plan, not at every dig
            List<GroundMarks.Pool> pools = lamps ? _wide : GroundMarks.Pools(plan);
            if (Same(pools, _pools)) return changed;
            for (int i = 1; i < Pixels.Length; i += 4) Pixels[i] = 0;
            GroundMarks.PaintWater(Pixels, pools, cols, rows);
            _pools = pools;
            return true;
        }

        static bool Same(List<GroundMarks.Pool> a, List<GroundMarks.Pool> b)
        {
            if (b == null || a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++)
                if (a[i].X != b[i].X || a[i].Z != b[i].Z || a[i].AlongX != b[i].AlongX || a[i].AlongZ != b[i].AlongZ || a[i].HalfLong != b[i].HalfLong || a[i].HalfShort != b[i].HalfShort || a[i].Uneven != b[i].Uneven) return false;
            return true;
        }
    }
}
