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
    /// The WaterLight switch: painted water, warm light with passing cloud shadows, soft clouds and a few leaves in the air. ON since
    /// the owners' yes of 2026-12-31; off (a film with <c>-without waterLight</c>), nothing of it is made or set and the picture is the one before it. It adds no
    /// material, texture, shader variant or draw call: numbers for the shaders (CMWaterLight.hlsl), two spare channels of the ground's
    /// marks map, and a few more sprites in the meshes AmbientLife makes with the world. View only.
    /// </summary>
    public static class WaterLight
    {
        public const string Flag = "-waterLight";

        /// <summary>What one quality level gets. The shaders read Detail; the sprites are made once, with the world.</summary>
        public readonly struct Tier
        {
            /// <summary>0 one noise for a fall and round soft clouds, 1 two and billows, 2 finer billows.</summary>
            public readonly int Detail;
            /// <summary>Rings on the water at once; spray and mist sprites for each fall, falls that get them; leaves and motes over the map.</summary>
            public readonly int Rings, Spray, Mist, Falls, Leaves;
            public Tier(int detail, int rings, int spray, int mist, int falls, int leaves) { Detail = detail; Rings = rings; Spray = spray; Mist = mist; Falls = falls; Leaves = leaves; }
            /// <summary>At most, besides the falls' own strips (FallRows for each fall shown, the same at every level).</summary>
            public int Sprites => (Spray + Mist) * Falls + Leaves;
        }

        public const int MaxRings = 8;

        public static Tier For(int level) =>
            level <= FramePolicy.LevelLow ? new Tier(0, 4, 1, 1, 20, 12) : level == FramePolicy.LevelMedium ? new Tier(1, 6, 3, 2, 20, 40) : new Tier(2, MaxRings, 5, 3, 24, 72);

        /// <summary>The owners' yes.</summary>
        public const bool Default = true;

        private static bool? _on;

        /// <summary>The switch. A change shows with the next world build (WorldView.Rebuild).</summary>
        public static bool On => _on ?? (_on = (Default || Parse(Environment.GetCommandLineArgs())) && !FilmLooks.Without(Flag)).Value;

        public static bool Parse(string[] args) => args != null && Array.Exists(args, a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));

        /// <summary>Tests and picture runs.</summary>
        public static void Set(bool on) => _on = on;

        public static void ResetForTests() => _on = null;

        // ------------------------------------------------------------------------------------------- the falls

        /// <summary>Half the width of a fall, and how far it comes down before the last of it is gone in the mist (u).</summary>
        public const float FallHalf = 0.95f, FallLength = 6.2f;
        /// <summary>CM_WL_FALL_ROWS and CM_WL_FALL_LEAD of CMWaterLight.hlsl.</summary>
        public const int FallRows = 11;
        public const float FallLead = 0.4f;
        /// <summary>The size of the cloud at its foot (u).</summary>
        public const float BankSize = 2.3f;
        /// <summary>The model whose place a fall takes.</summary>
        public const string Fall = "env_waterfall";

        /// <summary>The match camera's yaw in this world (Unity degrees). WorldView sets it before it builds.</summary>
        public static float Yaw = (float)WorldDresser.MatchCameraYaw;

        /// <summary>Whether the match camera sees water that pours this way (world x z). Water that pours away from it hangs behind its own
        /// island: a sliver past the edge, never a fall. Those are left out, and their sound with them.</summary>
        public static bool Faces(Vector2 way, float yaw) => way.x * Mathf.Sin(yaw * Mathf.Deg2Rad) + way.y * Mathf.Cos(yaw * Mathf.Deg2Rad) < -0.3f;

        /// <summary>The falls of a plan that are shown with water and light on.</summary>
        public static List<Pour> Pours(WorldPlan plan, float yaw)
        {
            var o = new List<Pour>();
            if (plan == null) return o;
            foreach (WorldPlacement p in plan.Placements)
                if (p.Piece == Fall && Pouring(p, yaw, out Pour f)) o.Add(f);
            return o;
        }

        public static bool Pouring(in WorldPlacement p, float yaw, out Pour f)
        {
            Vector3 way = p.Matrix.MultiplyVector(Vector3.forward);
            way.y = 0f;
            way = way.sqrMagnitude > 1e-6f ? way / Mathf.Sqrt(way.sqrMagnitude) : Vector3.forward;
            f = new Pour { Lip = p.Matrix.MultiplyPoint3x4(new Vector3(0f, 0f, 0.25f)), Out = new Vector2(way.x, way.z), Half = FallHalf };
            return Faces(f.Out, yaw);
        }

        /// <summary>How freely a point of a bridge tile swings (mesh space): 0 on the deck and at the posts, 1 half way along its side ropes.</summary>
        public static float Rope(Vector3 v) =>
            Mathf.Abs(v.x) < 1.46f || v.y < 0.2f || v.y > 0.69f ? 0f : Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Clamp01((-v.z - 0.1f) / 1.86f)));

        // ------------------------------------------------------------------------------------------- the egg's water

        /// <summary>The flat see-through discs of warm light round the egg: the lamps and the egg light the ground there themselves now
        /// (CMWlGround), and a disc over a pool turned its water lavender.</summary>
        public static bool OldLight(string piece) => piece == "cm_light_pool" || piece == "cm_egg_pool";
        /// <summary>How far from the egg those stand (u).</summary>
        public const double OldLightReach = 7;

        static readonly Color32 Basin = new Color32(84, 120, 163, 0), BasinEdge = new Color32(140, 168, 200, 0), BasinFall = new Color32(128, 165, 205, 0),
            BasinStreak = new Color32(141, 176, 212, 64), BasinLip = new Color32(170, 198, 222, 64);   // 64: no ink line round so thin a piece

        /// <summary>The basin on the egg's steps, its rim and the little fall into it, in the model's own frame: the slate water of the pools
        /// instead of bright cyan in a white ring, which is a team's colour beside the egg. The fall's white bar and dashes, in which it read
        /// as a painted sign, become its own paler water.</summary>
        public static void CalmBasin(Vector3[] v, Color32[] c)
        {
            for (int i = 0; i < c.Length && i < v.Length; i++)
            {
                if (Mathf.Abs(v[i].x) > 0.72f || v[i].z < 0.85f || v[i].z > 2.35f || v[i].y < 0.2f || v[i].y > (v[i].z < 1.1f ? 1.56f : 1.47f)) continue;
                bool water = c[i].a < 32 && c[i].b > 200 && c[i].r < 140, ring = c[i].a == 64 && v[i].y < 0.35f, foam = c[i].a == 64 && c[i].b > 200 && v[i].z < 1.1f;
                if (water) c[i] = v[i].y < 0.35f && v[i].z > 1.01f ? Basin : BasinFall;
                else if (ring) c[i] = BasinEdge;
                else if (foam) c[i] = v[i].y > 1.4f ? BasinLip : BasinStreak;
            }
        }

        /// <summary>The underside of the basin's water and rim, slabs two and four centimetres thick: nobody sees it, but the ink hull draws
        /// exactly the faces turned away, and so close under the water they came through it as black patches.</summary>
        public static bool BasinUnderside(Vector3 a, Vector3 b, Vector3 c)
        {
            float top = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
            return top < 0.256f && top > 0.244f && Mathf.Abs(a.x) < 0.8f && a.z > 1.01f && a.z < 2.4f;
        }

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

        /// <summary>The falls themselves (FallRows pieces each), spray at the lips, mist at the feet, leaves beside the edge trees and motes over the drop (pure; its own seed).</summary>
        public static List<AmbientSprite> Sprites(in Tier t, IList<Pour> falls, IList<Vector3> trees, int mapW, int mapH)
        {
            var o = new List<AmbientSprite>();
            uint s = 0x3A17u;
            float R() { unchecked { s ^= s << 13; s ^= s >> 17; s ^= s << 5; } return (s & 0xFFFFFF) / 16777216f; }
            int n = falls != null ? Math.Min(falls.Count, t.Falls) : 0;
            for (int f = 0; falls != null && f < falls.Count; f++)   // the water first, at every level: its spray and its mist lie over it
            for (int k = 0; k < FallRows; k++)
                o.Add(new AmbientSprite { Kind = 12, Seed = k, Size = FallLength, Anchor = falls[f].Lip, Params = new Vector4(falls[f].Out.x, falls[f].Out.y, falls[f].Half, 0.37f * (f + 1)) });
            for (int f = 0; f < n; f++)
            {
                Pour p = falls[f];
                var way = new Vector3(p.Out.x, 0f, p.Out.y);
                for (int k = 0; k < t.Spray; k++)
                    o.Add(new AmbientSprite { Kind = 9, Seed = (k + 0.2f + 0.6f * R()) / t.Spray, Size = 0.30f + 0.16f * R(), Anchor = p.Lip, Params = new Vector4(p.Out.x, p.Out.y, p.Half, 0f) });
                int banks = t.Mist > 2 ? 2 : Math.Min(1, t.Mist);   // the cloud it ends in hides the foot of the rock too; the others drift up
                for (int k = 0; k < banks; k++)
                    o.Add(new AmbientSprite
                    {
                        Kind = 10, Seed = (k + 0.2f + 0.6f * R()) / banks, Size = k == 0 ? BankSize : BankSize * 0.8f, Params = new Vector4(1f, 0f, 0f, 0f),
                        Anchor = p.Lip + way * (0.95f + 0.3f * k) + new Vector3(way.z, 0f, -way.x) * (1.5f * k) + Vector3.down * (FallLength * 0.77f + 0.5f * k),
                    });
                for (int k = banks; k < t.Mist; k++)
                    o.Add(new AmbientSprite { Kind = 10, Seed = (k + 0.2f + 0.6f * R()) / t.Mist, Size = 1.3f + 0.6f * R(), Anchor = p.Lip + way * 1.35f + Vector3.down * (FallLength * 0.66f + 0.8f * R()) });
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
            {
                float reach = pools[i].HalfLong * 1.3f + near;   // a stream is many small rounds: most are far off
                if (Mathf.Abs(pools[i].X - x) > reach || Mathf.Abs(pools[i].Z - z) > reach) continue;
                if (GroundMarks.Inside(pools[i], x, z) > -near) return true;
            }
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
