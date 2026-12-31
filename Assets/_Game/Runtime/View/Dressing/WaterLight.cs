using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View.Atmosphere;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// The WaterLight switch: painted water, warm light with passing cloud shadows, soft clouds and a few leaves in the air. OFF unless
    /// <c>-waterLight</c> is on the command line; off, nothing of it is made or set and the picture is the one before it. It adds no
    /// material, texture, shader variant or draw call: numbers for the shaders (CMWaterLight.hlsl), two spare channels of the ground's
    /// marks map, and a few more sprites in the meshes AmbientLife makes with the world. View only.
    /// </summary>
    public static class WaterLight
    {
        public const string Flag = "-waterLight";

        /// <summary>What one quality level gets. The shaders read Detail; the sprites are made once, with the world.</summary>
        public readonly struct Tier
        {
            /// <summary>0 one read for a fall and round soft clouds, 1 two reads and billows, 2 finer billows.</summary>
            public readonly int Detail;
            /// <summary>Rings on the water at once; spray and mist sprites for each fall, falls that get them; leaves and motes over the map.</summary>
            public readonly int Rings, Spray, Mist, Falls, Leaves;
            public Tier(int detail, int rings, int spray, int mist, int falls, int leaves) { Detail = detail; Rings = rings; Spray = spray; Mist = mist; Falls = falls; Leaves = leaves; }
            public int Sprites => (Spray + Mist) * Falls + Leaves;
        }

        public const int MaxRings = 8;

        public static Tier For(int level) =>
            level <= FramePolicy.LevelLow ? new Tier(0, 4, 1, 1, 20, 12) : level == FramePolicy.LevelMedium ? new Tier(1, 6, 3, 2, 20, 40) : new Tier(2, MaxRings, 5, 3, 24, 72);

        /// <summary>The owners' yes. The flag turns it on for one run (films).</summary>
        public const bool Default = false;

        private static bool? _on;

        /// <summary>The switch. A change shows with the next world build (WorldView.Rebuild).</summary>
        public static bool On => _on ?? (_on = Default || Parse(Environment.GetCommandLineArgs())).Value;

        public static bool Parse(string[] args) => args != null && Array.Exists(args, a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));

        /// <summary>Tests and picture runs.</summary>
        public static void Set(bool on) => _on = on;

        public static void ResetForTests() => _on = null;

        // ------------------------------------------------------------------------------------------- the falls' own shape

        /// <summary>Half the width of a fall where it pours over (u). The kit's model is a ribbon of 0.45 with blocks at its foot.</summary>
        public const float FallHalf = 0.80f;
        /// <summary>The model a fall takes the place of, and the height its water comes down (u).</summary>
        public const string Fall = "env_waterfall";
        public const float FallHeight = 7.07f;

        /// <summary>0..15: which stretch of the painted water a fall shows, so two beside each other differ.</summary>
        public static int Which(float x, float z) => Mathf.Abs(Mathf.RoundToInt(x * 3f + z * 7f)) % 16;

        /// <summary>One bowed sheet of water: over the grass, round the lip and down (mesh space of the kit's fall: it pours to +z). 104
        /// triangles where the kit's model has 756. uv: x -1..1 across, y the height (0 foot, 1 lip, above 1 the run-up on the grass).</summary>
        public static void FallSheet(out Vector3[] v, out Vector3[] n, out Vector2[] uv, out int[] tri)
        {
            // height, how far out, half width against FallHalf
            float[,] way = { { 0.03f, -0.72f, 0.62f }, { 0.035f, -0.36f, 0.80f }, { 0.035f, 0f, 0.95f }, { 0.01f, 0.22f, 1f }, { -0.09f, 0.40f, 1f }, { -0.28f, 0.53f, 0.99f }, { -0.60f, 0.63f, 0.97f },
                { -1.10f, 0.73f, 0.95f }, { -1.80f, 0.83f, 0.93f }, { -2.70f, 0.94f, 0.93f }, { -3.80f, 1.04f, 0.95f }, { -4.90f, 1.13f, 0.99f }, { -6.00f, 1.21f, 1.05f }, { -FallHeight, 1.27f, 1.12f } };
            int rows = way.GetLength(0);
            const int cols = 5;   // corners across
            v = new Vector3[rows * cols];
            n = new Vector3[v.Length];
            uv = new Vector2[v.Length];
            tri = new int[(rows - 1) * (cols - 1) * 6];
            for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                float across = c * 2f / (cols - 1) - 1f, y = way[r, 0], bow = 0.12f * (1f - across * across) * Mathf.Clamp01(-y * 4f);
                int at = r * cols + c;
                v[at] = new Vector3(across * FallHalf * way[r, 2], y, way[r, 1] + bow);
                n[at] = new Vector3(across * 0.12f, 0.88f, 0.44f).normalized;   // falling water takes the light like a top: one calm value whichever way it pours
                uv[at] = new Vector2(across, r < 2 ? 1f + (way[2, 1] - way[r, 1]) / FallHeight : Mathf.Clamp01(1f + y / FallHeight));
            }
            int t = 0;
            for (int r = 0; r + 1 < rows; r++)
            for (int c = 0; c + 1 < cols; c++)
            {
                int a = r * cols + c, b = a + 1, d = a + cols, e = d + 1;
                tri[t++] = a; tri[t++] = d; tri[t++] = b;
                tri[t++] = b; tri[t++] = d; tri[t++] = e;
            }
        }

        /// <summary>How freely a point of a bridge tile swings (mesh space): 0 on the deck and at the posts, 1 half way along its side ropes.</summary>
        public static float Rope(Vector3 v) =>
            Mathf.Abs(v.x) < 1.46f || v.y < 0.2f || v.y > 0.69f ? 0f : Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Clamp01((-v.z - 0.1f) / 1.86f)));

        // ------------------------------------------------------------------------------------------- light on the ground

        /// <summary>One lamp on the ground, sim space: how far its light goes, how strong, and which of the two lights it is.</summary>
        public struct Lamp { public float X, Z, Reach, Strength; public bool Cool; }

        /// <summary>Braziers and torches are warm, the blue crystals cool. The other team's crystals and the green ones give none: their
        /// light would paint the ground in a team's colour or in the harvest's.</summary>
        public static List<Lamp> Lamps(WorldPlan plan)
        {
            var o = new List<Lamp>();
            if (plan == null) return o;
            foreach (WorldPlacement p in plan.Placements)
            {
                if (p.Piece == null) continue;
                bool fire = p.Piece == "cm_brazier" || p.Piece == "env_torch", crystal = p.Piece.StartsWith("env_crystal_cluster", StringComparison.Ordinal) && p.Team != WorldTeam.Crimson;
                if (!fire && !crystal) continue;
                Vector3 at = p.Matrix.MultiplyPoint3x4(Vector3.zero);
                o.Add(new Lamp { X = at.x, Z = -at.z, Cool = crystal, Reach = fire ? 3.4f : p.Piece.EndsWith("_small", StringComparison.Ordinal) ? 1.7f : 2.4f, Strength = fire ? 1f : 0.75f });
            }
            return o;
        }

        /// <summary>The lamps into the blue (warm) and alpha (cool) bytes of the ground's marks map. Runs on a worker, once a world.</summary>
        public static void PaintLamps(byte[] px, List<Lamp> lamps, int cols, int rows)
        {
            const int T = ContactShade.TexelsPerUnit;
            foreach (Lamp l in lamps)
                for (int j = Math.Max(0, (int)((l.Z - l.Reach) * T)); j <= Math.Min(rows - 1, (int)((l.Z + l.Reach) * T)); j++)
                for (int i = Math.Max(0, (int)((l.X - l.Reach) * T)); i <= Math.Min(cols - 1, (int)((l.X + l.Reach) * T)); i++)
                {
                    float x = (i + 0.5f) / T - l.X, z = (j + 0.5f) / T - l.Z, k = 1f - (x * x + z * z) / (l.Reach * l.Reach);
                    if (k <= 0f) continue;
                    int at = (j * cols + i) * 4 + (l.Cool ? 3 : 2);
                    px[at] = (byte)Math.Min(255, px[at] + (int)(k * k * l.Strength * 255f));
                }
        }

        // ------------------------------------------------------------------------------------------- the sprites

        /// <summary>One fall of the island: where it pours over (world), the way it pours, and half its width.</summary>
        public struct Pour { public Vector3 Lip; public Vector2 Out; public float Half; }

        /// <summary>Leaves and motes start this far under the lowest ground, and only sink: they can never pass between the camera and a
        /// fighter, whoever stands where.</summary>
        public const float LeafTop = -0.2f;

        /// <summary>Spray at the lips, mist at the feet, leaves beside the edge trees and motes over the drop (pure; its own seed).</summary>
        public static List<AmbientSprite> Sprites(in Tier t, IList<Pour> falls, IList<Vector3> trees, int mapW, int mapH)
        {
            var o = new List<AmbientSprite>();
            uint s = 0x3A17u;
            float R() { unchecked { s ^= s << 13; s ^= s >> 17; s ^= s << 5; } return (s & 0xFFFFFF) / 16777216f; }
            int n = falls != null ? Math.Min(falls.Count, t.Falls) : 0;
            for (int f = 0; f < n; f++)
            {
                Pour p = falls[f];
                var way = new Vector3(p.Out.x, 0f, p.Out.y);
                for (int k = 0; k < t.Spray; k++)
                    o.Add(new AmbientSprite { Kind = 9, Seed = (k + 0.2f + 0.6f * R()) / t.Spray, Size = 0.30f + 0.16f * R(), Anchor = p.Lip, Params = new Vector4(p.Out.x, p.Out.y, p.Half, 0f) });
                for (int k = 0; k < t.Mist; k++)
                    o.Add(new AmbientSprite { Kind = 10, Seed = (k + 0.2f + 0.6f * R()) / t.Mist, Size = 1.5f + 0.7f * R(), Anchor = p.Lip + way * 1.5f + Vector3.down * (5.2f + 0.8f * R()) });
            }
            for (int k = 0; k < t.Leaves; k++)
            {
                bool leaf = trees != null && trees.Count > 0 && k % 3 != 2;
                Vector3 at = leaf ? trees[(int)(R() * trees.Count) % trees.Count] + new Vector3(R() * 5f - 2.5f, 0f, R() * 5f - 2.5f)
                                  : new Vector3(R() * mapW, 0f, -R() * mapH);
                at.y = LeafTop - 0.6f * R();
                o.Add(new AmbientSprite
                {
                    Kind = 11, Seed = R(), Size = leaf ? 0.13f + 0.06f * R() : 0.07f, Anchor = at,
                    Params = new Vector4(3f + 2.5f * R(), 3f + 4f * R(), 1.1f + 1.2f * R(), leaf ? 0.68f * R() : 0.9f),
                });
            }
            return o;
        }

        // ------------------------------------------------------------------------------------------- light by the time of day

        /// <summary>_CMWaterLight at a time of day: the warm sun fades with the dusk, the clouds' shadows with the light that makes them.</summary>
        public static Vector4 Light(in TimeOfDayPreset p)
        {
            float day = 1f - Mathf.Clamp01(p.Stars);
            return new Vector4(1f, 0.25f + 0.75f * day, day, 0.10f + 0.06f * p.LightPools);
        }

        /// <summary>How bright braziers and crystals are on the ground: a breath by day, a real light at night.</summary>
        public static float LampLight(in TimeOfDayPreset p) => Mathf.Lerp(0.34f, 0.62f, p.LightPools);
    }

    /// <summary>
    /// Feeds CMWaterLight.hlsl while the switch is on: a clock that reduced motion slows, how far the clouds have drifted, the egg's
    /// light until it hatches, and rings on the pools where a fighter or the kaiju steps or something lands. Reads the match, never
    /// writes it; makes nothing after its first frame.
    /// </summary>
    [GameOverlay(Order = 82, Scope = OverlayScope.Always)]
    public sealed class WaterLightLife : MonoBehaviour
    {
        /// <summary>Seconds between two looks at the pools, and how far a fighter walks between two rings (u).</summary>
        public const float Look = 0.1f, Stride = 0.45f;
        /// <summary>The clouds' shadows cross the island at this speed (u a second); everything here runs at Calm of its speed under reduced motion.</summary>
        public const float CloudSpeed = 0.9f, Calm = 0.35f;

        static readonly int LightId = Shader.PropertyToID("_CMWaterLight"), ClockId = Shader.PropertyToID("_CMWaterClock"), HillId = Shader.PropertyToID("_CMWaterHill"),
            EggId = Shader.PropertyToID("_CMWaterEgg"), TierId = Shader.PropertyToID("_CMWaterTier"), RingsId = Shader.PropertyToID("_CMWaterRings");

        SimDriverBehaviour _driver;
        WorldView _view;
        World _world;
        List<GroundMarks.Pool> _pools;
        float _clock, _next;
        bool _set;
        readonly RingBook _rings = new RingBook();

        void OnDisable() => Clear();

        void Clear()
        {
            if (!_set) return;
            _set = false;
            Shader.SetGlobalVector(LightId, Vector4.zero);
            Shader.SetGlobalVector(TierId, Vector4.zero);
        }

        void LateUpdate()
        {
            if (!WaterLight.On) { Clear(); return; }
            if (_driver == null) _driver = GetComponent<SimDriverBehaviour>();
            if (_view == null) _view = GetComponent<WorldView>();
            World w = _driver != null ? _driver.World : null;
            if (w == null || w.Map == null) { Clear(); return; }
            _clock += Mathf.Min(Time.deltaTime, 0.1f) * (GameSettings.ReducedMotion ? Calm : 1f);
            if (w != _world)
            {
                _world = w;
                _pools = null;
                _rings.Clear();
            }
            if (_pools == null && _view != null && _view.Plan != null) _pools = GroundMarks.WidePools(_view.Plan);   // once a world, behind the loading picture
            WaterLight.Tier t = WaterLight.For(RenderTier.Level);
            if (_clock >= _next && _pools != null)
            {
                _next = _clock + Look;
                Step(w);
            }
            TimeOfDayPreset p = TimeOfDayDirector.Current != null ? TimeOfDayDirector.Current.Shown : TimeOfDayPresets.Day;
            Vector2 wind = Reactions.ForceField.WindDir.normalized * (CloudSpeed * _clock);
            Vector4 hill = WorldFinish.HillFloor;
            bool egg = w.Kaiju.State == KaijuState.Egg && w.Map.Shrine != null;
            Shader.SetGlobalVector(LightId, WaterLight.Light(p));
            Shader.SetGlobalVector(ClockId, new Vector4(_clock, wind.x, wind.y, WaterLight.LampLight(p) * (1f + 0.06f * Mathf.Sin(_clock * 5.1f) + 0.04f * Mathf.Sin(_clock * 8.3f))));
            Shader.SetGlobalVector(HillId, new Vector4(hill.x, hill.y, 7f, 17f));
            Shader.SetGlobalVector(EggId, egg ? new Vector4((float)w.Map.Shrine.X, (float)-w.Map.Shrine.Z, 6.5f, WaterLight.LampLight(p) * (0.85f + 0.15f * Mathf.Sin(_clock * 1.3f))) : new Vector4(0f, 0f, 1f, 0f));
            Shader.SetGlobalVector(TierId, new Vector4(t.Detail, t.Rings, 0f, 0f));
            Shader.SetGlobalVectorArray(RingsId, _rings.Rows);
            _set = true;
        }

        void Step(World w)
        {
            for (int i = 0; i < w.ActorCount; i++)
                if (w.Actors[i].Alive) _rings.Walk(_pools, i, (float)w.X[i], (float)w.Z[i], w.Actors[i].Cls == ClassId.Warrior ? 1f : 0.75f, _clock);
            if (w.Kaiju.State != KaijuState.Egg) _rings.Walk(_pools, RingBook.Walkers - 1, (float)w.Kaiju.X, (float)w.Kaiju.Z, 1f, _clock);
            WorldForceBus bus = WorldForceBus.Active;
            if (bus == null) return;
            double now = (w.Tick + _driver.Alpha) / _driver.Config.SimHz;
            for (int s = 0; s < WorldForceBus.SlotCount; s++)
                if (bus.TryGetSlot(s, now, out WorldForce f, out _, out float age) && age <= Look * 1.5f && f.Shape != ForceShape.Cone) _rings.Drop(_pools, f.X, f.Z, _clock);
        }
    }

    /// <summary>The rings on the water: a fixed book, the oldest makes room (pure; tests).</summary>
    public sealed class RingBook
    {
        public const int Walkers = 66;
        /// <summary>World x, z, when, strength, as the shader reads them.</summary>
        public readonly Vector4[] Rows = new Vector4[WaterLight.MaxRings];
        readonly Vector2[] _last = new Vector2[Walkers];
        int _next;
        public int Made { get; private set; }

        public void Clear()
        {
            Array.Clear(Rows, 0, Rows.Length);
            Array.Clear(_last, 0, _last.Length);
            _next = 0;
        }

        /// <summary>A walker (sim place): a ring each stride it takes inside a pool. Standing still makes none.</summary>
        public bool Walk(List<GroundMarks.Pool> pools, int who, float x, float z, float strength, float clock)
        {
            if (who < 0 || who >= Walkers) return false;
            var at = new Vector2(x, z);
            if ((at - _last[who]).sqrMagnitude < WaterLightLife.Stride * WaterLightLife.Stride) return false;
            _last[who] = at;
            return Wet(pools, x, z, 0f) && Add(x, z, strength, clock);
        }

        /// <summary>Something landed or went off here: one ring, unless the same fall already made it.</summary>
        public bool Drop(List<GroundMarks.Pool> pools, float x, float z, float clock)
        {
            if (!Wet(pools, x, z, 0.3f)) return false;
            foreach (Vector4 r in Rows)
                if (r.w > 0f && clock - r.z < 0.4f && (r.x - x) * (r.x - x) + (r.y + z) * (r.y + z) < 0.04f) return false;
            return Add(x, z, 1f, clock);
        }

        static bool Wet(List<GroundMarks.Pool> pools, float x, float z, float near)
        {
            if (pools == null) return false;
            for (int i = 0; i < pools.Count; i++)
                if (GroundMarks.Inside(pools[i], x, z) > -near) return true;
            return false;
        }

        bool Add(float x, float z, float strength, float clock)
        {
            Rows[_next] = new Vector4(x, -z, clock, strength);
            _next = (_next + 1) % Rows.Length;
            Made++;
            return true;
        }
    }
}
