using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.View
{
    /// <summary>
    /// A wooden bridge gives under those who walk on it: the deck dips a few centimetres under each fighter, more under a full load and
    /// most under the kaiju, and swings out after a landing or a slam. OFF unless the game is started with <c>-bridgeGive</c>; off on Low.
    /// <para>View only. The Sim is read and never written: aim, hits, digging and every height of the rules stay as they are. The vertex
    /// shader (CMBridgeGive in CMToonCommon.hlsl) and the feet (<see cref="Dip"/>) work out the same formula from the same few numbers, so
    /// a foot is always on its board. A board stays straight, because the dip depends only on the way ALONG the bridge. At both ends the
    /// dip is zero. Only the planked bridges of the map move; a fallen pillar, a stack of blocks and the land never do.</para>
    /// </summary>
    public static class BridgeGive
    {
        public const string Flag = "-bridgeGive";
        /// <summary>The owners' yes: true turns it on for everyone.</summary>
        public const bool Default = false;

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
        /// <summary>The films and the tests; the world must be built again afterwards.</summary>
        public static void Set(bool on) { _on = on; _parsed = true; }
        public static bool Works(int level) => On && level > FramePolicy.LevelLow;

        // ------------------------------------------------------------------------------------------------- how much
        /// <summary>u in the middle of a bridge, before the soft limit: a fighter, a Warrior, what a full load adds, the kaiju.</summary>
        public const float Fighter = 0.07f, Warrior = 0.09f, FullLoad = 0.08f, Kaiju = 0.30f, Slam = 0.24f;
        /// <summary>A load of this many is half a full one.</summary>
        public const float HalfLoad = 25f;
        /// <summary>However many stand on it, the deck never gives more than this, u.</summary>
        public const float Most = 0.5f;
        /// <summary>The deck is level this far to each side of a fighter and rises over the next Reach, u.</summary>
        public const float Flat = 0.4f, Reach = 3.2f, KaijuReach = 4.5f;
        /// <summary>At most this many fighters count on one bridge, those nearest the player.</summary>
        public const int PerBridge = 6;
        /// <summary>The swing: turns a second (as an angle), how soon it dies, the knock of a landing (share of the weight), the slam's seconds.</summary>
        public const float Swing = 10.5f, Dies = 0.24f, Landing = 1.3f, SlamSeconds = 2.6f;
        /// <summary>A jump this high has left the deck behind, u.</summary>
        public const float OffDeck = 0.35f;
        /// <summary>Loads the shader has room for: everybody, the kaiju and the slams.</summary>
        public const int MaxLoads = 44, MaxSlams = 6;
        /// <summary>Rails and ropes beside the deck go with it, u.</summary>
        public const float Beside = 0.9f;

        /// <summary>One planked bridge: where its deck starts (sim), which way it runs, how long and how half-wide it is.</summary>
        public struct Span { public float X, Z, Ux, Uz, Length, Half; }

        struct Load { public float X, Z, Ux, Uz, Depth, Flat, Rise, Wide; }
        struct Spring { public float Depth, Speed, X, Z; public int On; public bool Air; }
        struct Blow { public float X, Z, Size, Age; public int On; }

        static Span[] _spans = Array.Empty<Span>();
        static readonly Load[] _loads = new Load[MaxLoads];
        static int _count;
        static Spring[] _actors = Array.Empty<Spring>();
        static Spring _kaiju;
        static readonly Blow[] _blows = new Blow[MaxSlams];
        static int _nextBlow;
        static int[] _standsOn = Array.Empty<int>();
        static float[] _far = Array.Empty<float>();
        static bool _warned, _shown;
        static World _world;
        static double _at = double.NaN;

        static readonly Vector4[] _a = new Vector4[MaxLoads], _b = new Vector4[MaxLoads];
        /// <summary>Apart, so that the numbers can be worked out without an engine.</summary>
        static class Ids { public static readonly int Give = Shader.PropertyToID("_CMGive"), A = Shader.PropertyToID("_CMGiveA"), B = Shader.PropertyToID("_CMGiveB"); }

        /// <summary>Loads on all bridges now (tests, films).</summary>
        public static int Count => _count;
        public static int Spans => _spans.Length;
        public static Span SpanOf(int i) => _spans[i];

        /// <summary>The bridges of the world that is being built, as WorldDresser lays them: x0, z0, x1, z1, heights, length, the share of
        /// the line where the deck starts and ends, half its width.</summary>
        public static void Use(List<double[]> spans)
        {
            var o = new Span[spans == null ? 0 : spans.Count];
            for (int i = 0; i < o.Length; i++)
            {
                double[] s = spans[i];
                double ux = (s[2] - s[0]) / s[6], uz = (s[3] - s[1]) / s[6];
                o[i] = new Span
                {
                    X = (float)(s[0] + (s[2] - s[0]) * s[7]), Z = (float)(s[1] + (s[3] - s[1]) * s[7]),
                    Ux = (float)ux, Uz = (float)uz, Length = (float)((s[8] - s[7]) * s[6]), Half = (float)s[9],
                };
            }
            _spans = o;   // whole at once: the worker threads that build the meshes read it
            Forget();
        }

        // ------------------------------------------------------------------------------------------------- the shape
        /// <summary>How freely this place of a bridge moves: 0 at both ends, 1 in the middle.</summary>
        public static float Weight(int span, float x, float z)
        {
            Span[] all = _spans;
            if (span < 0 || span >= all.Length) return 0f;
            Span s = all[span];
            float t = Mathf.Clamp01(((x - s.X) * s.Ux + (z - s.Z) * s.Uz) / Mathf.Max(0.01f, s.Length));
            return Mathf.Max(0f, Mathf.Sin(Mathf.PI * t));
        }

        /// <summary>The bridge under a place, -1 for none. Where two cross, the one that moves less (its boards lie higher).</summary>
        public static int SpanAt(float x, float z, float beside = 0.15f)
        {
            Span[] all = _spans;
            int best = -1;
            float least = 2f;
            for (int i = 0; i < all.Length; i++)
            {
                Span s = all[i];
                float dx = x - s.X, dz = z - s.Z, along = dx * s.Ux + dz * s.Uz;
                if (along < 0f || along > s.Length || Mathf.Abs(dx * s.Uz - dz * s.Ux) > s.Half + beside) continue;
                float w = Weight(i, x, z);
                if (w >= least) continue;
                least = w;
                best = i;
            }
            return best;
        }

        /// <summary>How hard all loads press here, before the place's own weight (the twin of CMBridgeGive).</summary>
        static float Press(float x, float z)
        {
            float sum = 0f;
            for (int i = 0; i < _count; i++)
            {
                Load l = _loads[i];
                float dx = x - l.X, dz = z - l.Z;
                if (Mathf.Abs(dx * l.Uz - dz * l.Ux) > l.Wide) continue;
                float q = Mathf.Clamp01((Mathf.Abs(dx * l.Ux + dz * l.Uz) - l.Flat) * l.Rise);
                float k = 1f - q * q;
                sum += l.Depth * k * k;
            }
            return sum * Most / (Mathf.Abs(sum) + Most);
        }

        /// <summary>How far the deck is down at sim (x, z) now, u; 0 off the bridges, on a stack of blocks and with the switch off.</summary>
        public static float Dip(MapDef map, double x, double z)
        {
            if (_count == 0) return 0f;
            int s = SpanAt((float)x, (float)z);
            if (s < 0 || map != null && GroundHeight.LiftU(map, x, z) != 0) return 0f;
            return Weight(s, (float)x, (float)z) * Press((float)x, (float)z);
        }

        /// <summary>The same for a body that may be in the air: it leaves the deck within OffDeck of height and meets it again on the way down.</summary>
        public static float Feet(MapDef map, double x, double z, float lift) =>
            _count == 0 || lift >= OffDeck ? 0f : Dip(map, x, z) * (1f - Mathf.Clamp01(lift / OffDeck));

        /// <summary>What a fighter weighs, u.</summary>
        public static float Heft(ClassId cls, int load)
        {
            load = Math.Max(0, load);
            return (cls == ClassId.Warrior ? Warrior : Fighter) + FullLoad * load / (load + HalfLoad);
        }

        // ------------------------------------------------------------------------------------------------- the clock
        /// <summary>Once a frame, by whoever draws feet or rings first; asked again at the same moment it does nothing.</summary>
        public static void Step(World w, double alpha)
        {
            if (w == null || _spans.Length == 0 || !Works(RenderTier.Level)) { if (_shown || _count > 0) { Forget(); Show(false); } return; }
            double now = (w.Tick + alpha) / w.Config.SimHz;
            if (!ReferenceEquals(w, _world)) { Forget(); _world = w; }
            if (now == _at) return;
            float dt = double.IsNaN(_at) ? 0f : (float)Math.Min(0.1, Math.Max(0, now - _at));
            _at = now;
            Advance(w, alpha, dt, GameSettings.ReducedMotion);
            Show(true);
        }

        /// <summary>Everything still: a new match, a new world.</summary>
        public static void Forget()
        {
            _count = 0;
            _world = null;
            _at = double.NaN;
            _warned = false;
            _kaiju = default;
            Array.Clear(_actors, 0, _actors.Length);
            Array.Clear(_blows, 0, _blows.Length);
        }

        /// <summary>The loads, dt seconds on. calm: reduced motion, the deck gives but never swings.</summary>
        public static void Advance(World w, double alpha, float dt, bool calm)
        {
            int n = w.ActorCount;
            if (_actors.Length < n) { _actors = new Spring[n]; _standsOn = new int[n]; _far = new float[n]; }
            _count = 0;
            int me = LocalSeat.Actor >= 0 && LocalSeat.Actor < n ? LocalSeat.Actor : 0;
            float mx = n > 0 ? At(w.PrevX[me], w.X[me], alpha) : 0f, mz = n > 0 ? At(w.PrevZ[me], w.Z[me], alpha) : 0f;
            for (int i = 0; i < n; i++)
            {
                float x = At(w.PrevX[i], w.X[i], alpha), z = At(w.PrevZ[i], w.Z[i], alpha);
                _standsOn[i] = w.Actors[i] != null && w.Actors[i].Alive ? SpanAt(x, z) : -1;
                _far[i] = (x - mx) * (x - mx) + (z - mz) * (z - mz);
            }
            for (int i = 0; i < n; i++)
            {
                ref Spring s = ref _actors[i];
                Actor a = w.Actors[i];
                int on = _standsOn[i];
                bool air = a != null && a.AirLen > 0;
                float weight = 0f;
                if (on >= 0)
                {
                    s.X = At(w.PrevX[i], w.X[i], alpha);
                    s.Z = At(w.PrevZ[i], w.Z[i], alpha);
                    s.On = on;
                    if (!air && Counts(i, n))
                    {
                        weight = Heft(a.Cls, a.CarryAmount + a.CarryMeat);
                        if (s.Air && !calm) s.Speed += Landing * weight * Swing;
                    }
                }
                s.Air = air;
                Settle(ref s, weight, dt, calm, Flat, Reach);
            }

            Kaiju k = w.Kaiju;
            bool walks = k != null && k.State != KaijuState.Egg && !HatchWalk.Shown(w, alpha, out _, out _);
            int under = -1;
            if (walks)
            {
                float x = At(k.PrevX, k.X, alpha), z = At(k.PrevZ, k.Z, alpha);
                under = SpanAt(x, z, 0.5f);
                if (under >= 0) { _kaiju.X = x; _kaiju.Z = z; _kaiju.On = under; }
            }
            bool warns = walks && k.TelegraphIn > 0;
            if (_warned && !warns && walks && k.KoIn <= 0 && !calm) Strike(k.TelegraphX, k.TelegraphZ, w.Config.Kaiju.SlamRadius);
            _warned = warns;
            Settle(ref _kaiju, under >= 0 ? Kaiju : 0f, dt, calm, (float)w.Config.Physics.KaijuBodyRadius * 1.1f, KaijuReach);

            for (int i = 0; i < MaxSlams; i++)
            {
                ref Blow b = ref _blows[i];
                if (b.Size <= 0f) continue;
                b.Age += dt;
                if (b.Age >= SlamSeconds) { b.Size = 0f; continue; }
                Add(b.On, b.X, b.Z, b.Size * After(b.Age), 1.2f, KaijuReach);
            }
        }

        /// <summary>The swing after a slam, -1 to 1: down first, then up and down ever less, nothing at the end.</summary>
        public static float After(float age)
        {
            float left = Mathf.Clamp01(1f - age / SlamSeconds);
            return left * left * Mathf.Exp(-0.9f * age) * Mathf.Sin(Swing * 0.8f * age);
        }

        /// <summary>A slam at sim (x, z): every bridge within its reach swings, from the place nearest to it.</summary>
        public static void Strike(double x, double z, double radius)
        {
            for (int i = 0; i < _spans.Length; i++)
            {
                Span s = _spans[i];
                float dx = (float)x - s.X, dz = (float)z - s.Z, along = Mathf.Clamp(dx * s.Ux + dz * s.Uz, 0f, s.Length);
                float px = s.X + s.Ux * along, pz = s.Z + s.Uz * along, ex = (float)x - px, ez = (float)z - pz;
                if (ex * ex + ez * ez > (radius + s.Half) * (radius + s.Half)) continue;
                _blows[_nextBlow] = new Blow { X = px, Z = pz, On = i, Size = Slam * (0.3f + 0.7f * Weight(i, px, pz)) };
                _nextBlow = (_nextBlow + 1) % MaxSlams;
            }
        }

        static float At(double from, double to, double alpha) => (float)(from + (to - from) * alpha);

        /// <summary>He is one of the PerBridge on his bridge that stand nearest the player.</summary>
        static bool Counts(int i, int n)
        {
            int nearer = 0;
            for (int j = 0; j < n; j++)
                if (j != i && _standsOn[j] == _standsOn[i] && (_far[j] < _far[i] || _far[j] == _far[i] && j < i) && ++nearer >= PerBridge) return false;
            return true;
        }

        static void Settle(ref Spring s, float weight, float dt, bool calm, float flat, float reach)
        {
            if (weight == 0f && s.Depth == 0f && s.Speed == 0f) return;
            float dies = calm ? 1f : Dies;
            for (float left = dt; left > 1e-6f; left -= 1f / 120f)
            {
                float h = Mathf.Min(left, 1f / 120f);
                s.Speed += (Swing * Swing * (weight - s.Depth) - 2f * dies * Swing * s.Speed) * h;
                s.Depth += s.Speed * h;
            }
            if (weight == 0f && Mathf.Abs(s.Depth) < 4e-4f && Mathf.Abs(s.Speed) < 4e-3f) { s.Depth = s.Speed = 0f; return; }
            Add(s.On, s.X, s.Z, s.Depth * Weight(s.On, s.X, s.Z), flat, reach);
        }

        static void Add(int span, float x, float z, float depth, float flat, float reach)
        {
            if (_count >= MaxLoads || span < 0 || span >= _spans.Length || depth == 0f) return;
            Span s = _spans[span];
            float along = (x - s.X) * s.Ux + (z - s.Z) * s.Uz;   // on the bridge's middle line: the boards are straight, and the next bridge is out of reach
            _loads[_count++] = new Load { X = s.X + s.Ux * along, Z = s.Z + s.Uz * along, Ux = s.Ux, Uz = s.Uz, Depth = depth, Flat = flat, Rise = 1f / reach, Wide = s.Half + Beside };
        }

        static void Show(bool on)
        {
            _shown = on;
            for (int i = 0; i < _count; i++)
            {
                Load l = _loads[i];
                _a[i] = new Vector4(l.X, -l.Z, l.Ux, -l.Uz);
                _b[i] = new Vector4(l.Depth, l.Flat, l.Rise, l.Wide);
            }
            Shader.SetGlobalVector(Ids.Give, new Vector4(on ? _count : 0f, on ? 1f : 0f, Most, 0f));
            if (!on || _count == 0) return;
            Shader.SetGlobalVectorArray(Ids.A, _a);
            Shader.SetGlobalVectorArray(Ids.B, _b);
        }
    }
}
