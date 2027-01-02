using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.View.Effects
{
    /// <summary>
    /// Every pooled combat effect plus the state-driven ones (Kaiju slam telegraph, berserk aura, Warrior shield arcs).
    /// Spawned from FxEvents with the event's tick as birth time, evaluated analytically from SIM time (tick + alpha) / SimHz,
    /// so a replay or a capture after the same ticks draws the same frame. Each pool is a fixed ring: a spawn into a full
    /// pool reuses the oldest slot, so a pool can never exceed its cap. Plain C# (EditMode-testable); CombatFx owns the meshes.
    /// Times below are authored in wall seconds at the default match speed and converted with Config.DefaultSpeed.
    /// <para>v2 (this file: pools, palette, dispatch, hit tiers, trails, droplets, sparks, puffs, rings, shields, Kaiju
    /// state). FxScene.Gore.cs: splat shapes, KO pools, drips, gibs, wall-top splats. FxScene.Boom.cs: explosions, light
    /// pulse, smoke column, scorch, screen trauma. FxScene.World.cs: footsteps, plank dust, foliage rustle, splashes,
    /// biomass motes, corruption bubbles and puddles.</para>
    /// <para>Every element's worst-case vertex cost is a constant next to the code that draws it (Cost*), and
    /// WorstCaseVerts sums pool caps times costs per layer; a test holds each layer's worst case under its fixed buffer.</para>
    /// </summary>
    public sealed partial class FxScene : IFxSink
    {
        // ---- hard budgets (32 fighters); v1 values in brackets, reasons in the PR budget table ----
        public const int MaxBursts = 64;    // [48] three hit tiers + Kaiju claws share the pool
        public const int MaxDroplets = 192; // [160] directional spray adds 2-3 mist drops on heavy hits
        public const int MaxDecals = 224;   // [192] blood only now (scorch, cracks, corruption moved to Marks); wall tops too
        public const int MaxRings = 48;     // [32] shock rings, block ripples, splash rings, Kaiju stomps
        public const int MaxTrails = 48;    // [40] five classes have a trail now (v1: two shapes)
        public const int MaxChunks = 144;   // [120] explosions throw 6 to 14 chunks each
        public const int MaxPuffs = 128;    // [96] footstep puffs, plank dust, knock-back dust, splash foam
        public const int MaxSparks = 128;   // [96] embers, water drops, grit
        public const int MaxMarks = 24;     // new: slam cracks, scorch decals, corruption puddles (long-lived, few)
        public const int MaxDrips = 96;     // new: blood trail drips behind badly hurt actors
        public const int MaxGibs = 24;      // new: cartoon meat chunks and bones (a few per stomp or blast knock-out)
        public const int MaxExplosions = 8; // new: fireball, lobes, smoke column, light pulse (analytic per explosion)
        public const int MaxMotes = 48;     // new: biomass sparkles homing into the carrier
        public const int MaxBubbles = 48;   // new: corruption bubbles
        public const int MaxLeaves = 64;    // new: grass and bush rustle flecks

        // ---- palette (sRGB; three flat tone steps per material, Void Navy outline) ----
        public static readonly Color32 Navy = new Color32(24, 35, 59, 255);
        // b15 combat feel (routed patch from PR #222, blind-spot audit P5 / A2): hit colour stays out of the team hues. The blood
        // tones ARE the FULL-gore violet-brown of ImpactPalette (GoreLight / GoreMid / GoreDark): at least 30 degrees of hue from
        // Azure, Crimson and the colour-blind pair. Wave-two combine: read from ImpactPalette (one source), and the duplicate
        // DustLight / DustDark the inlined copy declared next to the puff dust below (CS0102) is gone.
        public static readonly Color32 BloodLight = ImpactPalette.GoreLight, BloodMid = ImpactPalette.GoreMid, BloodDark = ImpactPalette.GoreDark;
        /// <summary>Hit sparks (ImpactPalette, PR #222): neutral cream / white, under 0.25 saturation (the old SparkYellow sat
        /// beside the colour-blind Crimson amber #FFB000).</summary>
        public static readonly Color32 SparkHot = ImpactPalette.SparkHot, SparkMid = ImpactPalette.SparkMid, SparkEdge = ImpactPalette.SparkEdge;
        // World around arena 1 (2026-11-13): marks left ON THE GROUND by hits and knock-outs (splats, drips, the stamped
        // paint) are a neutral dark ink, not red. Red ground paint read as "Crimson team" under every fight, which breaks
        // the bible's reserved-hue rule (art direction 2026-11-12: ground decals for hits and knock-outs are neutral marks
        // in Void Navy, never red, never Azure or Crimson). Low chroma (under 0.03 OKLab), hue of Void Navy, drawn at
        // GroundInkAlpha so the ground shows through and the marks stay quieter than the fighters.
        public static readonly Color32 GroundInkLight = new Color32(104, 104, 118, 255), GroundInkMid = new Color32(64, 66, 82, 255), GroundInkDark = new Color32(38, 42, 58, 255);
        public const float GroundInkAlpha = 0.72f;
        /// <summary>polish-5 (candidate-2 gore sheets: the Full knock-out stain was a big near-black patch that read as oil
        /// or scorch): the knock-out pool is a clear tone, not black. b15 (PR #222 routed patch): it takes the Gore tones
        /// (violet-brown), no longer a red that reads as the Crimson team.</summary>
        public static readonly Color32 PoolLight = BloodLight, PoolMid = BloodMid, PoolDark = BloodDark;
        public const float PoolAlpha = 0.82f;
        /// <summary>polish-5: the pool's base size (was 1.25: about 3.2 u across with its lobes). Its widest reach is
        /// KnockOutPoolReach x size, about one fighter's footprint (1.2 u across) at Full; Reduced scales it by 0.7; Off
        /// draws none (GoreGate).</summary>
        public const float KnockOutPoolSize = 0.45f, KnockOutPoolReach = 1.33f;
        /// <summary>polish-5 (the knock-out poof covered the standing fighter): the poof is a few small soft puffs at the
        /// downed fighter's feet, low and slow, gone in about 0.3 s, no navy outline.</summary>
        /// <summary>cand5-reds-1: a knock-out's 14 big drops used to land as splats of size 0.43 to 0.68 in the dark
        /// grey-brown ground ink, strung 2 to 6 u along the hit, and were stamped into the ground paint in that ink: the
        /// grey-brown smear beside the pop (sheet-gore-5b38dff, row knockout-pop). At Full they still land (nothing is taken
        /// out of Full) but in the pool's dark blood red (kind KindPoolRed, stamped red too) and capped at
        /// KnockOutDropSplatMax. fix/gore-reduced-1: at Reduced they land as the same red splats at 0.7 of Full's size
        /// (GoreGate.SizeScale, applied in AddDecal) with the ordinary Reduced fade (GoreGate.LifeScale), never stamped
        /// (GroundStain is Full only) and with no pool (KnockOutPool is Full only). Off throws no drops at all.</summary>
        public static bool LandsAsSplat(bool knockOutDrop, GoreLevel gore) => !knockOutDrop || gore != GoreLevel.Off;

        /// <summary>Decal kind drawn (and stamped) in the pool's dark blood red: the pool and the knock-out drop splats.</summary>
        public const byte KindPoolRed = 1;
        public const float KnockOutDropSplatMax = 0.35f, KnockOutDropSplatK = 1.8f;
        public static float KnockOutDropSplatSize(float dropSize) => Mathf.Min(dropSize * KnockOutDropSplatK, KnockOutDropSplatMax);
        public static bool SplatIsPoolRed(byte kind, byte shape) => shape == 6 || kind == KindPoolRed;

        public const int PopPuffs = 4;
        public const float PopPuffSize = 0.2f, PopPuffHeight = 0.12f;
        public const byte PuffPop = 8;
        public const double PopLifeScale = 0.7;
        public static readonly Color32 SparkWhite = new Color32(255, 251, 236, 255), SparkYellow = new Color32(255, 214, 72, 255), SparkOrange = new Color32(255, 150, 40, 255);
        public static readonly Color32 Steel = new Color32(196, 210, 226, 255);
        public static readonly Color32 DustLight = new Color32(247, 240, 229, 255), DustMid = new Color32(214, 202, 184, 255), DustDark = new Color32(158, 146, 132, 255);
        public static readonly Color32 RockLight = new Color32(156, 160, 176, 255), RockMid = new Color32(111, 114, 130, 255), RockDark = new Color32(68, 71, 88, 255);
        public static readonly Color32 WoodLight = new Color32(214, 160, 96, 255), WoodMid = new Color32(166, 110, 60, 255), WoodDark = new Color32(106, 66, 38, 255);
        public static readonly Color32 Warn = new Color32(255, 196, 58, 255), WarnHot = new Color32(255, 112, 36, 255);
        public static readonly Color32 BiomassC = new Color32(183, 242, 56, 255), CorruptionC = new Color32(142, 63, 209, 255);
        public static readonly Color32 Berserk = new Color32(238, 44, 192, 255);
        public static readonly Color32 AzureC = new Color32(22, 199, 217, 255), CrimsonC = new Color32(255, 90, 95, 255);
        // v2
        public static readonly Color32 FireYellow = new Color32(255, 232, 112, 255), FireOrange = new Color32(255, 146, 38, 255), FireRed = new Color32(232, 64, 36, 255);
        public static readonly Color32 Glow = new Color32(255, 176, 92, 255);
        public static readonly Color32 SmokeLight = new Color32(196, 192, 200, 255), SmokeMid = new Color32(146, 142, 152, 255), SmokeDark = new Color32(100, 96, 108, 255);
        public static readonly Color32 ScorchOuter = new Color32(74, 64, 62, 255), ScorchInner = new Color32(38, 32, 34, 255);
        public static readonly Color32 DirtLight = new Color32(176, 136, 96, 255), DirtMid = new Color32(132, 96, 64, 255), DirtDark = new Color32(86, 60, 40, 255);
        public static readonly Color32 MeatLight = new Color32(240, 120, 128, 255), MeatMid = new Color32(196, 60, 76, 255), MeatDark = new Color32(124, 28, 44, 255);
        public static readonly Color32 BoneLight = new Color32(252, 244, 220, 255), BoneMid = new Color32(226, 210, 176, 255), BoneDark = new Color32(172, 152, 120, 255);
        public static readonly Color32 CorruptDark = new Color32(70, 22, 110, 255), CorruptLight = new Color32(196, 128, 246, 255), OilSheen = new Color32(92, 232, 212, 255);
        public static readonly Color32 WaterLight = new Color32(226, 246, 255, 255), WaterMid = new Color32(120, 200, 238, 255);
        public static readonly Color32 HarvestGold = new Color32(255, 214, 110, 255);

        private struct Burst { public double Born, Life; public Vector3 P, Tan; public float Size; public byte Kind; public float Rot; }
        private struct Droplet { public double Born; public Vector3 P0, V; public float Size, TLand, GroundY; public bool Landed, Pool; public double DirX, DirZ; }
        private struct Decal { public double Born, Life; public Vector3 P; public float Size, Rot, Grow; public uint Seed; public byte Kind, Shape; public float DirA; }
        private struct Ring { public double Born, Life; public Vector3 P; public float R0, R1, Width, Facing; public Color32 Col; public byte Kind; }
        private struct Trail { public double Born; public Vector3 P; public float Facing, Arc, Radius; public Color32 Team; public byte Kind; public int Actor, SwingTick; public bool Local, Crit; }
        /// <summary>px lane C: trail kinds past the classes: a whiff's wind streak, a dodger's after-image streak.</summary>
        private const byte TrailWhiff = 100, TrailDodge = 101;

        /// <summary>px lane C: the world size (u) of the burst the last own hit spawned (0 when the last hit was not own):
        /// CombatFx reports it to the ledger as ImpactBurst.</summary>
        public float LastBurstSize { get; private set; }

        // the last hit SpawnHit drew (OnCritical adds to it the same tick)
        double _lastHitAt, _lastHitDirX, _lastHitDirZ;
        Vector3 _lastHitP, _lastHitTan;
        uint _lastHitSeed;
        bool _lastHitThird;

        /// <summary>
        /// Critical hits (lead's call 12): on top of the hit SpawnHit just drew, a two-stage burst (the cracked impact frame,
        /// then a bigger star 50 ms later), radial spark lines, and the attacker's swing trail recoloured hot gold for its
        /// follow-through. Sets LastBurstSize to the stage-2 size (the ledger's ImpactBurst). Returns that size.
        /// </summary>
        public float SpawnCritical(int attacker)
        {
            double t = _lastHitAt;
            float k3 = _lastHitThird ? Anim.HitFeelTuning.Burst3PShare : 1f;   // fix round 2: behind and smaller in third person
            bool blow = HitLooks2.On;
            if (!blow) AddBurst(t, _lastHitP, Anim.HitFeelTuning.BurstCritStage1 * k3, 4, _lastHitSeed + 11, _lastHitTan, S(Anim.HitFeelTuning.BurstCritLife));
            if (blow) AddBurst(t + S(Anim.HitFeelTuning.BurstCritStage2Delay), _lastHitP, BlowMost * k3, BlowHeavy, _lastHitSeed + 12, BlowWay(_lastHitDirX, _lastHitDirZ), S(Anim.HitFeelTuning.BurstCritLife));
            else AddBurst(t + S(Anim.HitFeelTuning.BurstCritStage2Delay), _lastHitP, Anim.HitFeelTuning.BurstCritStage2 * k3, 1, _lastHitSeed + 12, _lastHitTan,
                S(Anim.HitFeelTuning.BurstCritLife));
            int n = Anim.HitFeelTuning.CritRadialLines;
            for (int k = 0; k < n; k++)
            {
                double a = blow ? Math.Atan2(_lastHitDirZ, _lastHitDirX) + ((k + 0.5) / n - 0.5) * Math.PI * 0.7 : k * Math.PI * 2 / n;   // a blow: all of them its own way
                AddSpark(t, _lastHitP, Math.Cos(a), Math.Sin(a), _lastHitSeed + 13, (uint)(k + 120), 1);
            }
            if (!blow) AddRing(t, _lastHitP, 0.3f, 1.2f, 0.12f, S(0.22), SparkWhite, 5);
            // the swing's follow-through in the critical colour
            int best = -1; double born = double.NegativeInfinity;
            for (int i = 0; i < MaxTrails; i++)
                if (_trails[i].Actor == attacker && _trails[i].Kind < TrailWhiff && _trails[i].Born > born) { born = _trails[i].Born; best = i; }
            if (best >= 0) { _trails[best].Team = Anim.HitFeelTuning.CritTrail; _trails[best].Crit = true; }
            LastBurstSize = Anim.HitFeelTuning.BurstCritStage2 * k3;
            return LastBurstSize;
        }
        private struct Puff { public double Born, Life; public Vector3 P0, V; public float Size; public Color32 Col; public byte Kind; }

        private readonly Burst[] _bursts = new Burst[MaxBursts];
        private readonly Droplet[] _drops = new Droplet[MaxDroplets];
        private readonly Decal[] _decals = new Decal[MaxDecals];
        private readonly Ring[] _rings = new Ring[MaxRings];
        private readonly Trail[] _trails = new Trail[MaxTrails];
        private readonly Puff[] _puffs = new Puff[MaxPuffs];
        private readonly Puff[] _sparks = new Puff[MaxSparks];
        private int _nb, _nd, _ndc, _nr, _nt, _np, _ns;

        private readonly float[] _radii = new float[16];
        private readonly GameConfig _cfg;
        private readonly double _speed;
        private readonly double _hz;
        private readonly MapDef _map;
        private readonly int _cap;

        /// <summary>
        /// The GORE level in force (GoreGate; CombatFx sets it live from the setting). Full: today's droplets, splats,
        /// pools, drips and gibs. Reduced: half the drops, smaller splats that fade in 4 s, no pool, drips, gibs or stamped
        /// stains. Off: no gore piece at all, neutral sparks, a longer silhouette flash and a sparkle poof on a knock-out.
        /// Every gore spawn goes through Allow(piece) and every gore draw through Shows(piece), at the source.
        /// </summary>
        public GoreLevel Gore = GoreLevel.Full;

        /// <summary>Blood on = any GORE level but Off (older callers and tests; setting it picks Full or Off).</summary>
        public bool Blood { get => Gore != GoreLevel.Off; set => Gore = value ? GoreLevel.Full : GoreLevel.Off; }

        private readonly int[] _goreSpawns = new int[GoreGate.All.Length];

        /// <summary>Gore pieces spawned by this scene so far, per registry entry (tests enumerate GoreGate.All with it).</summary>
        public int GoreSpawns(GorePiece p) => _goreSpawns[(int)p];

        /// <summary>All gore pieces spawned so far, every registry entry together.</summary>
        public int GoreSpawnsTotal()
        {
            int n = 0;
            for (int i = 0; i < _goreSpawns.Length; i++) n += _goreSpawns[i];
            return n;
        }

        /// <summary>Zero the gore counters (a capture counts each level on its own).</summary>
        public void ResetGoreCounts() => System.Array.Clear(_goreSpawns, 0, _goreSpawns.Length);

        /// <summary>Gate and count one gore spawn: false = the level in force does not allow it, so do not spawn it.</summary>
        private bool Allow(GorePiece p)
        {
            if (!GoreGate.Allows(p, Gore)) return false;
            _goreSpawns[(int)p]++;
            return true;
        }

        /// <summary>May a gore piece already alive be drawn at the level in force (a change applies to what is on screen).</summary>
        private bool Shows(GorePiece p) => GoreGate.Allows(p, Gore);

        /// <summary>The driver's interpolation alpha for this build (CombatFx sets it): blob shadows follow the drawn bodies.</summary>
        public double Alpha;
        /// <summary>The match pace in force (sim seconds per wall second; CombatFx sets it from the driver): pulses are in wall Hz.</summary>
        public double Pace;
        /// <summary>Physics audit B1/M8: flat ground blobs under fighters and the Kaiju where the quality level has no shadow map.</summary>
        public bool BlobShadows;

        /// <summary>Blob shadow radius as a multiple of the body radius, and its opacity.</summary>
        public const float BlobScale = 1.35f, BlobAlpha = 0.34f;
        /// <summary>Slam telegraph rim pulse in wall Hz (was 18 rad per sim second: 5.7 Hz on screen at pace 2).</summary>
        public const float SlamPulseHz = 2f;
        public const float BerserkPulseHz = 1.5f, ShieldPulseHz = 2f, MeleePulseHz = 2f;
        /// <summary>
        /// World reactions: the ground paint texture (Reactions.GroundPaint). When set and accepting, a still decal or mark
        /// (blood once spread, scorch, slam crack) is drawn ONCE into Paint.Builder and leaves the per-frame ground mesh one
        /// paint flush later; animated parts (spreading pools, corruption puddles, drips) stay in the mesh. Null: as before.
        /// </summary>
        public IGroundPaintTarget Paint;

        /// <summary>A Kaiju footfall at sim (x, z) (CombatFx forwards it to the WorldForceBus until DG-93 pushes contacts).</summary>
        public System.Action<double, double> KaijuFootfall;

        private readonly int[] _decalStamp = new int[MaxDecals];
        private readonly int[] _markStamp = new int[MaxMarks];

        /// <summary>True when the decal at p lies on the island ground (not a wall top): only those go to the paint.</summary>
        private bool OnGround(Vector3 p)
        {
            double x = SimX(p), z = SimZ(p);
            return IsGround(x, z) && Mathf.Abs(p.y - (float)Ground(x, z)) < 0.2f;
        }

        /// <summary>
        /// Paint hand-off for one still mark: false = draw it in the mesh this frame. Stamps it on the first call after it
        /// is still, keeps drawing it until the paint has flushed once since (no blank frame), then skips it.
        /// </summary>
        private bool PaintedAway(ref int stamp, Vector3 p, bool still)
        {
            if (Paint == null || !Paint.Accepts || !still) return false;
            if (stamp == -2) return false;                    // not on paintable ground: mesh only
            if (stamp == -1)
            {
                if (!OnGround(p)) { stamp = -2; return false; }
                stamp = Paint.Frame;
                return false;                                 // caller stamps now and still draws it this frame
            }
            return Paint.Frame > stamp;
        }

        /// <summary>Decals and marks drawn in the ground mesh last build (budget tests: under 6k verts with paint on).</summary>
        public int LastGroundMarks { get; private set; }

        public FxScene(GameConfig cfg, MapDef map)
        {
            _cfg = cfg;
            _map = map;
            _speed = cfg.DefaultSpeed > 0 ? cfg.DefaultSpeed : 1;
            _hz = cfg.SimHz;
            _cap = World.ActorCapacity(cfg);
            Clear();
        }

        /// <summary>
        /// fix/gore-proof-1: every live effect gone (the state a new scene starts in). CombatFx calls it when the world is
        /// reset (the sim clock goes back), because every effect is aged by sim time: an effect born at tick 900 of the old
        /// world reads as "not born yet" in the new one (now - Born is negative, so it counts as alive and draws), so a blood
        /// splat from the last match, or from a capture's FULL pass, came back in the next. The gore counters are kept
        /// (ResetGoreCounts clears them).
        /// </summary>
        public void Clear()
        {
            for (int i = 0; i < MaxBursts; i++) _bursts[i].Born = double.NegativeInfinity;
            for (int i = 0; i < MaxDroplets; i++) { _drops[i].Born = double.NegativeInfinity; _drops[i].Landed = true; }
            for (int i = 0; i < MaxDecals; i++) { _decals[i].Born = double.NegativeInfinity; _decals[i].Life = 0; _decalStamp[i] = -1; }
            for (int i = 0; i < MaxMarks; i++) _markStamp[i] = -1;
            for (int i = 0; i < MaxRings; i++) _rings[i].Born = double.NegativeInfinity;
            for (int i = 0; i < MaxTrails; i++) _trails[i].Born = double.NegativeInfinity;
            for (int i = 0; i < MaxPuffs; i++) _puffs[i].Born = double.NegativeInfinity;
            for (int i = 0; i < MaxSparks; i++) _sparks[i].Born = double.NegativeInfinity;
            InitGore();
            InitBoom();
            InitWorld();
            InitLays();
        }

        /// <summary>Sim seconds for a wall-clock duration at the default match speed.</summary>
        public double S(double wallSeconds) => wallSeconds * _speed;

        // Lifetimes (sim seconds).
        private double DecalLife => S(20.0);
        private double TrailLife => S(0.2);
        /// <summary>Lane C fix round: the dodge after-image and the whiff streak live longer than a slash (s wall).</summary>
        public const double DodgeTrailSeconds = 0.36, WhiffTrailSeconds = 0.3;
        private double PuffLife => S(0.42);
        private double SparkLife => S(0.24);
        private const float G = 22f; // gravity, units per sim second squared

        // ---- deterministic noise (no System.Random: the same tick and actor always give the same shape) ----
        public static uint Hash(uint a, uint b, uint c)
        {
            uint h = 2166136261u;
            h = (h ^ a) * 16777619u; h ^= h >> 13;
            h = (h ^ b) * 16777619u; h ^= h >> 15;
            h = (h ^ c) * 16777619u; h ^= h >> 16;
            h *= 0x85EBCA6Bu; h ^= h >> 13;
            return h;
        }

        private static float R01(uint h, uint k) => (Hash(h, k, 0x9E37u) & 0xFFFFFF) / 16777216f;

        private double T(int tick) => tick / _hz;

        private static Vector3 W(double x, double y, double z) => SimSpace.ToWorld(x, y, z);

        private double Ground(double x, double z) => CriticalMass.Runtime.GroundHeight.At(_map, x, z);

        /// <summary>The cell type under sim (x, z), Void off the map.</summary>
        public byte CellAt(double x, double z)
        {
            int cx = (int)Math.Floor(x), cz = (int)Math.Floor(z);
            if (_map.Cells == null || cx < 0 || cz < 0 || cx >= _map.Width || cz >= _map.Height) return Cell.Void;
            return _map.Cells[cz * _map.Width + cx];
        }

        /// <summary>True when (x, z) is walkable ground (floor, bridge, rubble, barricade footing): decals land only there.</summary>
        public bool IsGround(double x, double z)
        {
            byte c = CellAt(x, z);
            return c == Cell.Floor || c == Cell.Bridge || c == Cell.BreakableDestroyed || c == Cell.Barricade || c == Cell.LowWall;   // b13-hook
        }

        /// <summary>
        /// The top face a splat can rest on at sim (x, z): ground cells at their height, walls at their top face (the grey
        /// box heights of GridChunkMeshView.CellBox: wall and intact breakable +1.5, cracked +0.75). False for void and water.
        /// </summary>
        public bool SurfaceTop(double x, double z, out double y)
        {
            byte c = CellAt(x, z);
            double h = Ground(x, z);
            switch (c)
            {
                case Cell.Floor:
                case Cell.Bridge:
                case Cell.BreakableDestroyed:
                case Cell.Barricade:
                case Cell.LowWall: y = h; return true;   // b13-hook
                case Cell.Wall:
                case Cell.BreakableIntact: y = h + 1.5; return true;
                case Cell.BreakableCracked: y = h + 0.75; return true;
                default: y = h; return false;
            }
        }

        // ---- counts (tests, budgets) ----
        public int ActiveCount(double now)
        {
            int n = 0;
            for (int i = 0; i < MaxBursts; i++) if (now - _bursts[i].Born < _bursts[i].Life) n++;
            for (int i = 0; i < MaxDroplets; i++) if (!_drops[i].Landed) n++;
            for (int i = 0; i < MaxDecals; i++) if (now - _decals[i].Born < _decals[i].Life) n++;
            for (int i = 0; i < MaxRings; i++) if (now - _rings[i].Born < _rings[i].Life) n++;
            for (int i = 0; i < MaxTrails; i++) if (now - _trails[i].Born < TrailLife) n++;
            for (int i = 0; i < MaxPuffs; i++) if (now - _puffs[i].Born < _puffs[i].Life) n++;
            for (int i = 0; i < MaxSparks; i++) if (now - _sparks[i].Born < _sparks[i].Life) n++;
            return n + ActiveGore(now) + ActiveBoom(now) + ActiveWorld(now);
        }

        /// <summary>Live blood splats and pools (wall tops included).</summary>
        public int DecalCount(double now)
        {
            int n = 0;
            for (int i = 0; i < MaxDecals; i++) if (now - _decals[i].Born < _decals[i].Life && _decals[i].Kind <= 1) n++;
            return n;
        }

        public int SparkCount(double now)
        {
            int n = 0;
            for (int i = 0; i < MaxSparks; i++) if (now - _sparks[i].Born < _sparks[i].Life) n++;
            return n;
        }

        /// <summary>Every live blood piece: droplets in flight, splats and pools, drips and gibs (0 whenever Blood is off).</summary>
        public int BloodCount(double now)
        {
            int n = DecalCount(now) + DripCount(now) + GibCount(now);
            for (int i = 0; i < MaxDroplets; i++) if (!_drops[i].Landed) n++;
            return n;
        }

        public static int Capacity => MaxBursts + MaxDroplets + MaxDecals + MaxRings + MaxTrails + MaxChunks + MaxPuffs + MaxSparks +
                                      MaxMarks + MaxDrips + MaxGibs + MaxExplosions + MaxMotes + MaxBubbles + MaxLeaves;

        // ---- worst-case vertex cost per element and layer (the draw code below stays inside these) ----
        public const int CostBurst = 270, CostDroplet = 30, CostDecal = 130, CostRingGround = 390, CostRingAir = 52, CostTrail = 160;   // px lane C: + the 2 x 30-vert reach arc (Warrior 150, Demolitions 158)
        public const int CostChunk = 48, CostPuff = 40, CostSpark = 27, CostMark = 280, CostDrip = 14, CostGib = 144;
        public const int CostExplosionAir = 520, CostExplosionGround = 21, CostMote = 36, CostBubble = 74, CostLeaf = 14;
        public const int CostShield = 66, CostKaijuGround = 600, CostKaijuAir = 108;

        /// <summary>Upper bound of vertices per layer (0 ground, 1 air, 2 solid) with every pool full at its worst shape.</summary>
        public int WorstCaseVerts(int layer)
        {
            switch (layer)
            {
                case 0: return MaxDecals * CostDecal + MaxMarks * CostMark + MaxDrips * CostDrip + MaxRings * CostRingGround +
                               MaxExplosions * CostExplosionGround + CostKaijuGround + MaxScars * CostScar;
                case 1: return MaxBursts * CostBurst + MaxDroplets * CostDroplet + MaxSparks * CostSpark + MaxPuffs * CostPuff +
                               MaxTrails * CostTrail + _cap * CostShield + CostKaijuAir + MaxExplosions * CostExplosionAir +
                               MaxMotes * CostMote + MaxBubbles * CostBubble + MaxLeaves * CostLeaf + MaxRings * CostRingAir;
                default: return MaxChunks * CostChunk + MaxGibs * CostGib + MaxLays * CostLay;
            }
        }

        // ---- spawning from events ----

        public void OnFx(ref FxEvent e, World w)
        {
            double t = T(e.Tick);
            uint seed = Hash((uint)e.Tick, (uint)(e.A + 7), (uint)e.Kind);
            switch (e.Kind)
            {
                case FxKind.Hit:
                case FxKind.Death:
                    if (e.Kind == FxKind.Death && e.Cause == DamageCause.Fall) { OverTheRim(ref e, t, seed); break; }
                    SpawnHit(ref e, w, t, seed);
                    break;
                case FxKind.Block:
                {
                    double h = Ground(e.X, e.Z);
                    double facing = e.A >= 0 && e.A < w.ActorCount ? w.Actors[e.A].Facing : Math.Atan2(-e.DirZ, -e.DirX);
                    double fx = JsMath.Cos(facing), fz = JsMath.Sin(facing);
                    // the demo: on the shield he holds out in front (ShieldHold)
                    bool held = DemoHooks.On(w);
                    double reach = held ? CriticalMass.Runtime.View.Anim.ShieldHold.Ahead : 0.7;
                    Vector3 p = W(e.X + fx * reach, h + (held ? CriticalMass.Runtime.View.Anim.ShieldHold.Up : 0.95), e.Z + fz * reach);
                    if (held && CriticalMass.Runtime.View.Anim.ShieldHold.Where(e.A, out Vector3 drawn)) p = drawn;
                    // lane C fix round (defect 6): a block must read as a BLOCK in both cameras: a steel clang star, a wide
                    // shield-face ripple and a camera-facing steel ring, 0.3 s or longer (bigger when it is my block or my hit).
                    bool own = e.Local;
                    AddBurst(t, p, own ? 1.0f : 0.7f, 2, seed, Vector3.zero, S(own ? 0.32 : 0.26));
                    for (int k = 0; k < (own ? 12 : 8); k++) AddSpark(t, p, -e.DirX, -e.DirZ, seed, (uint)k, 2);
                    // Ring ripple across the shield face: an expanding arc on the real +-60 degree cone.
                    AddRing(t, W(e.X, h + 0.9, e.Z), 0.84f, own ? 2.1f : 1.7f, own ? 0.26f : 0.2f, S(0.34), Steel, 3, (float)-facing);
                    AddRing(t, p, 0.35f, own ? 1.3f : 1.0f, 0.14f, S(0.3), Steel, 5);
                    LastBurstSize = 0f;
                    break;
                }
                case FxKind.Swing:
                    AddTrail(t, e, w);
                    break;
                case FxKind.Contact:
                    if (e.Value <= 0) AddWhiffStreak(t, e, w);   // px lane C: a miss LOOKS like a miss
                    break;
                case FxKind.Blocked:
                    SpawnBlocked(ref e, w, t, seed);
                    break;
                case FxKind.StructureHit:
                    SpawnStructureHit(ref e, w, t, seed);
                    break;
                case FxKind.Dig:
                    SpawnDig(ref e, w, t, seed);
                    break;
                case FxKind.StepIn:
                    SpawnFall(ref e, w, t, seed);
                    break;
                case FxKind.KaijuHit:
                {
                    double h = Ground(e.X, e.Z);
                    double kr = _cfg.Kaiju.Radius;
                    float a = R01(seed, 1) * Mathf.PI * 2f;
                    Vector3 p = W(e.X + Math.Cos(a) * kr * 0.8, h + 1.4 + R01(seed, 2) * 0.8, e.Z + Math.Sin(a) * kr * 0.8);
                    byte tier = FxTier(e.Value, false);
                    AddBurst(t, p, 0.45f + 0.3f * Mathf.Clamp01((float)(e.Value / 30.0)), tier == 0 ? (byte)0 : (byte)1, seed, Vector3.down, S(tier == 0 ? 0.16 : 0.2));
                    for (int k = 0; k < 3 + tier * 2; k++) AddSpark(t, p, Math.Cos(a), Math.Sin(a), seed, (uint)k, 1);
                    break;
                }
                case FxKind.KaijuSlam:
                    SpawnExplosion(t, e.X, e.Z, Mathf.Clamp((float)e.Value, 0.5f, 8f), ExplosionKind.KaijuSlam, seed, w);
                    break;
                case FxKind.Explosion:
                {
                    int k = e.B;
                    if (k < 0 || k > (int)ExplosionKind.KaijuSlam) k = 0;
                    SpawnExplosion(t, e.X, e.Z, Mathf.Clamp((float)e.Value, 0.5f, 6f), (ExplosionKind)k, seed, w);
                    break;
                }
                case FxKind.KaijuRoar:
                case FxKind.Hatch:
                case FxKind.BerserkLock:
                {
                    double h = Ground(e.X, e.Z);
                    Vector3 c = W(e.X, h + 0.08, e.Z);
                    Color32 col = e.Kind == FxKind.BerserkLock ? Berserk : e.Kind == FxKind.Hatch ? DustLight : Warn;
                    float big = e.Kind == FxKind.KaijuRoar ? 1f : 1.6f;
                    if (e.Kind == FxKind.Hatch && Demo.HatchMoment.Now) { RustleArea(e.X, e.Z, 4.0, t, seed); break; }   // light and one wave of dust instead (EggOpens)
                    AddRing(t, c, 1.2f, 4.5f * big, 0.22f, S(0.45), col, 1);
                    AddRing(t + S(0.12), c, 1.2f, 3.4f * big, 0.16f, S(0.4), col, 1);
                    if (e.Kind != FxKind.KaijuRoar) AddRing(t + S(0.24), c, 1.0f, 6.5f, 0.3f, S(0.6), col, 1);
                    if (e.Kind == FxKind.Hatch) RustleArea(e.X, e.Z, 4.0, t, seed);
                    break;
                }
                case FxKind.Respawn:
                {
                    double h = Ground(e.X, e.Z);
                    Vector3 c = W(e.X, h + 0.06, e.Z);
                    Color32 col = e.Team == TeamId.Azure ? AzureC : CrimsonC;
                    AddRing(t, c, 0.2f, 1.6f, 0.2f, S(0.5), col, 2);   // the beam (kind 2) and the ground ring
                    AddRing(t, c, 0.3f, 1.4f, 0.16f, S(0.5), col, 0);
                    for (int k = 0; k < 5; k++) AddPuff(t + S(0.05), c + Vector3.up * 0.3f, seed, (uint)k, 0.3f, DustLight, 0);
                    break;
                }
                case FxKind.Gather:
                case FxKind.DeliverBiomass:
                case FxKind.DeliverCorruption:
                    SpawnResource(ref e, w, t, seed);
                    break;
                case FxKind.BarricadePlaced:
                {
                    double h = Ground(e.X, e.Z);
                    Vector3 c = W(e.X, h + 0.15, e.Z);
                    for (int k = 0; k < 6; k++) AddPuff(t, c, seed, (uint)k, 0.35f, DustMid, 1);
                    break;
                }
                case FxKind.BarricadeBroken:
                case FxKind.WallCrack:
                {
                    if (e.Kind == FxKind.BarricadeBroken && e.B >= 0) { SpawnWallDown(ref e, w, t, seed); break; }
                    double h = Ground(e.X, e.Z);
                    bool wood = e.Kind == FxKind.BarricadeBroken;
                    int n = e.Kind == FxKind.WallCrack ? 5 : 12;
                    Vector3 c = W(e.X, h + (wood ? 0.6 : 0.9), e.Z);
                    for (int k = 0; k < n; k++) AddChunk(t, c, 0.4f, seed, (uint)k, wood ? (byte)1 : WallStone, e.Kind == FxKind.WallCrack ? 0.6f : 0.85f, 1f);
                    for (int k = 0; k < (n + 1) / 2; k++) AddPuff(t, c, seed, (uint)k + 20, 0.45f, DustMid, 1);
                    break;
                }
                case FxKind.WallBreak:
                    SpawnExplosion(t, e.X, e.Z, 1.1f, ExplosionKind.WallBreak, seed, w);
                    break;
                case FxKind.Splash:
                    SpawnSplash(t, e.X, e.Z, Mathf.Clamp((float)e.Value, 0.3f, 3f), seed);
                    break;
                case FxKind.Land:
                    SpawnLanding(t, e.X, e.Z, e.Value >= 1, seed);
                    break;
            }
        }

        /// <summary>How long a dead actor's body is shown (Death clip, a beat on the floor, then the pop), sim seconds.</summary>
        // At GORE Off the body poofs out sooner (0.9 s wall: the longest death launch has landed by then).
        public double CorpseSeconds => S(Gore == GoreLevel.Off ? 0.9 : 1.35);
        public double PopSeconds => S(0.14);

        /// <summary>Same tiers as CombatFeed.TierOf (hits decoded elsewhere carry their tier in FxEvent.Tier).</summary>
        private static byte FxTier(double dmg, bool death) => CombatFeed.TierOf(dmg, death);

        /// <summary>
        /// The world direction the weapon travels through the victim (slash arcs follow it). Horizontal cleaves sweep across
        /// the attack arc the way AddTrail draws them; chops (Miner, Builder) come down; Demolitions diagonal; Kaiju claws down
        /// and across.
        /// </summary>
        private static Vector3 SwingTangent(ref FxEvent e)
        {
            Vector3 d = W(e.DirX, 0, e.DirZ);
            if (d.sqrMagnitude < 1e-6f) d = Vector3.right;
            d.Normalize();
            var across = new Vector3(d.z, 0, -d.x); // the cleave's sweep direction at the victim (basis angle decreasing)
            if (e.B == Damage.KaijuSource) return (across + Vector3.down * 1.3f).normalized;
            if (!e.HasAttacker) return across;
            switch (e.AttCls)
            {
                case ClassId.Miner:
                case ClassId.Builder: return (Vector3.down * 1.6f + d * 0.4f).normalized;
                case ClassId.Demolitions: return (across + Vector3.down).normalized;
                case ClassId.Farmer: return -across;
                default: return across;
            }
        }

        /// <summary>He went over the edge: one puff where his feet left the rim. No blow, no blood, and nothing at the end: he is gone in the clouds.</summary>
        private void OverTheRim(ref FxEvent e, double t, uint seed)
        {
            LastBurstSize = 0f;
            Vector3 feet = W(e.X + e.DirX * 0.4, Ground(e.X, e.Z) + 0.12, e.Z + e.DirZ * 0.4);
            for (int k = 0; k < PopPuffs; k++) AddPuff(t, feet, seed, (uint)(k + 60), 0.36f, DustMid, 2, e.DirX, e.DirZ);
        }

        private void SpawnHit(ref FxEvent e, World w, double t, uint seed)
        {
            bool death = e.Kind == FxKind.Death;
            double h = Ground(e.X, e.Z);
            double r = _cfg.Class(e.Cls).Radius;
            // Contact point: the victim's surface facing the source, at chest height.
            Vector3 contact = W(e.X - e.DirX * r * 0.8, h + 0.95, e.Z - e.DirZ * r * 0.8);
            float dmg01 = Mathf.Clamp01((float)(e.Value / 45.0));
            byte tier = death ? (byte)2 : e.Tier;
            Vector3 tan = SwingTangent(ref e);
            // fix round 2 (review pass 2, 1a): in third person my own hit burst covered 30-60% of the enemy at impact. There
            // it is drawn behind him (his far side from the lens, so his body sits in front of it), smaller and shorter; his
            // flash and recoil stay the main read.
            bool third = (e.A == LocalSeat.Actor || e.B == LocalSeat.Actor) && CriticalMass.Runtime.Camera.GroundView.PlayActive;
            if (third)
            {
                UnityEngine.Camera lens = UnityEngine.Camera.main;
                Vector3 vc = W(e.X, h + 0.95, e.Z);
                Vector3 away = lens != null ? vc - lens.transform.position : Vector3.zero;
                away.y = 0f;
                if (away.sqrMagnitude > 1e-4f)
                {
                    // fix round 5 (impact pop): the burst on his NEAR side beside his body centre, toward the attacker's
                    // weapon side (HitFeelTuning.ContactSpark3P), 0.8 of the own size: it pops on the impact frame, touches
                    // his edge and never covers his centre. Short spark lines fly off it.
                    float size3 = CriticalMass.Runtime.View.Anim.HitFeelTuning.BurstSize(death ? (byte)2 : e.Tier, e.Local, e.Value) * CriticalMass.Runtime.View.Anim.HitFeelTuning.Burst3PShare;
                    contact = CriticalMass.Runtime.View.Anim.HitFeelTuning.ContactSpark3P(vc, lens.transform.position, SimSpace.ToWorld(e.DirX, 0, e.DirZ), (float)r, size3);
                    for (int k = 0; k < CriticalMass.Runtime.View.Anim.HitFeelTuning.NearSpark3PLines; k++)
                        AddSpark(t, contact, e.DirX, e.DirZ, seed + 7, (uint)(k + 150), 1);
                }
            }
            _lastHitThird = third;
            _lastHitAt = t; _lastHitP = contact; _lastHitTan = tan; _lastHitSeed = seed; _lastHitDirX = e.DirX; _lastHitDirZ = e.DirZ;
            // Shape language per tier: light = star burst; heavy = star + slash arc along the swing; critical or finishing =
            // the big cracked impact frame. Kaiju melee adds three claw rakes.
            // px lane C (2026-11-22): sized for the shipped cameras and tiered, own hits (the local player is the attacker or
            // the victim) bigger and longer (light >= 0.9 u, heavy >= 1.3 u, >= 0.22 s) with the slash along the swing at
            // every tier; everyone else's hits stay modest (threat hierarchy: a 16v16 brawl is not fireworks).
            bool own = e.Local;
            float size = CriticalMass.Runtime.View.Anim.HitFeelTuning.BurstSize(tier, own, e.Value) + (death ? 0.1f : 0f);
            double life = S(CriticalMass.Runtime.View.Anim.HitFeelTuning.BurstLife(tier, own));
            if (third)
            {
                size *= CriticalMass.Runtime.View.Anim.HitFeelTuning.Burst3PShare;
                life = Math.Min(life, S(CriticalMass.Runtime.View.Anim.HitFeelTuning.Burst3PLife));
            }
            byte kind = tier >= 2 ? (byte)4 : own || tier == 1 ? (byte)1 : (byte)0;
            if (HitLooks2.On) AddBurst(t, contact, Mathf.Min(size, BlowMost), tier >= 1 ? BlowHeavy : BlowLight, seed, BlowWay(e.DirX, e.DirZ), life);
            else AddBurst(t, contact, size, kind, seed, tan, life);
            LastBurstSize = own ? size : 0f;
            if (e.B == Damage.KaijuSource) AddBurst(t, contact + Vector3.up * 0.2f, 1.05f, 5, seed + 1, tan, S(0.24));

            // Knock-back dust at the feet, blown along the hit.
            // feat/light-weapons-2: a light-weapon hit shoves, so it gets the same dust (two puffs) to read as a push-back.
            // px lane C: own hits kick dust at every tier.
            if (tier >= 1 || own || CriticalMass.Runtime.View.Anim.LightWeaponView.Shoves(_cfg, e.HasAttacker, e.AttCls))
            {
                Vector3 feet = W(e.X, h + 0.12, e.Z);
                int puffs = Math.Max(2 + tier, own ? CriticalMass.Runtime.View.Anim.HitFeelTuning.OwnDustPuffs + tier : 0);
                for (int k = 0; k < puffs; k++) AddPuff(t, feet, seed, (uint)(k + 60), (own ? 0.36f : 0.3f) + 0.06f * tier, DustMid, 2, e.DirX, e.DirZ);
                RustleArea(e.X, e.Z, 0.9 + 0.5 * tier, t, seed);
            }

            if (death) RememberDeath(t, e.X, e.Z, h, seed, e.DirX, e.DirZ);
            if (Blood)
            {
                int n = death ? 14 : 2 + (int)Math.Min(6, e.Value / 6) + tier * 2;
                if (Gore != GoreLevel.Full) n = Math.Max(1, (int)Math.Round(n * GoreGate.CountScale(Gore)));   // Reduced: half
                float spread = tier == 0 ? 0.95f : tier == 1 ? 0.6f : 0.75f;
                for (int k = 0; k < n; k++) AddDroplet(t, e, h, seed, (uint)k, death, spread, 1f);
                // Mist: small fast drops straight down the hit line (the "spray").
                if (Gore == GoreLevel.Full) for (int k = 0; k < tier; k++) AddDroplet(t, e, h, seed, (uint)(k + 40), false, 0.2f, 1.7f);
                if (death)
                {
                    if (SurfaceTop(e.X, e.Z, out double py))
                        AddDecal(t, W(e.X + e.DirX * 0.25, py, e.Z + e.DirZ * 0.25), KnockOutPoolSize, 1, 6, seed, e.DirX, e.DirZ, S(1.0));
                    if (GibWorthy(ref e, w)) AddGibs(t, e.X, e.Z, h, seed, e.DirX, e.DirZ);
                }
            }
            else
            {
                int n = death ? 12 : 2 + (int)Math.Min(6, e.Value / 6);
                for (int k = 0; k < n + 2 + tier * 2; k++) AddSpark(t, contact, e.DirX, e.DirZ, seed, (uint)k, 1);
            }
            if (death)
            {
                // The corpse pops out with a puff when CombatFx stops showing it (CorpseSeconds after the death).
                double pop = t + CorpseSeconds;
                Vector3 p = W(e.X, h + PopPuffHeight, e.Z);   // polish-5: at the feet, small, low, soft and short
                for (int k = 0; k < PopPuffs; k++) AddPuff(pop, p, seed, (uint)(k + 40), PopPuffSize, DustLight, PuffPop);
                // GORE Off: the poof sparkles (eight warm-white stars), so a knock-out ends clean with nothing left behind.
                if (Gore == GoreLevel.Off) for (int k = 0; k < 8; k++) AddSpark(pop, p + Vector3.up * 0.15f, 0, 0, seed, (uint)(k + 80), 1);
            }
        }

        private void AddBurst(double t, Vector3 p, float size, byte kind, uint seed, Vector3 tan, double life)
        {
            ref Burst b = ref _bursts[_nb++ % MaxBursts];
            b.Born = t; b.P = p; b.Size = size; b.Kind = kind; b.Rot = R01(seed, 77) * Mathf.PI; b.Tan = tan; b.Life = life;
        }

        private void AddDroplet(double t, FxEvent e, double h, uint seed, uint k, bool big, float spreadRad, float speedMul)
        {
            if (!Allow(GorePiece.BloodDroplet)) return;
            ref Droplet d = ref _drops[_nd++ % MaxDroplets];
            float spread = (R01(seed, k * 3 + 1) - 0.5f) * 2f * spreadRad;
            double dx = e.DirX * Math.Cos(spread) - e.DirZ * Math.Sin(spread);
            double dz = e.DirX * Math.Sin(spread) + e.DirZ * Math.Cos(spread);
            float sp = ((big ? 2.4f : 1.6f) + R01(seed, k * 3 + 2) * (big ? 3.2f : 2.6f)) * speedMul;
            float vy = (3.0f + R01(seed, k * 3 + 3) * 3.4f) / Mathf.Sqrt(speedMul);
            d.Born = t;
            d.P0 = W(e.X + e.DirX * 0.15, h + 0.95, e.Z + e.DirZ * 0.15);
            Vector3 dirW = W(dx, 0, dz);
            d.V = dirW * sp + Vector3.up * vy;
            d.Size = ((big ? 0.12f : 0.08f) + R01(seed, k * 7 + 5) * 0.07f) * (speedMul > 1f ? 0.6f : 1f);
            d.GroundY = (float)h;
            float dy = d.P0.y - d.GroundY;
            d.TLand = (vy + Mathf.Sqrt(vy * vy + 2f * G * dy)) / G;
            d.Landed = false;
            d.Pool = big;
            d.DirX = dx;
            d.DirZ = dz;
        }

        private void AddDecal(double t, Vector3 p, float size, byte kind, byte shape, uint seed, double dirX, double dirZ, double grow, double life = -1)
        {
            // Decals are blood only (scorch, cracks and corruption are Marks): shape 6 is the knock-out pool.
            if (!Allow(shape == 6 ? GorePiece.KnockOutPool : GorePiece.BloodSplat)) return;
            size *= GoreGate.SizeScale(Gore);
            _decalStamp[_ndc % MaxDecals] = -1;
            ref Decal d = ref _decals[_ndc++ % MaxDecals];
            d.Born = t; d.P = p; d.Size = size; d.Kind = kind; d.Shape = shape; d.Seed = seed; d.Grow = (float)grow;
            d.Life = (life > 0 ? life : DecalLife) * GoreGate.LifeScale(Gore);
            d.Rot = R01(seed, 11) * Mathf.PI * 2f;
            d.DirA = Mathf.Atan2((float)-dirZ, (float)dirX); // basis angle in the ground plane (right = +X, up = +Z world)
        }

        private void AddRing(double t, Vector3 p, float r0, float r1, float width, double life, Color32 col, byte kind, float facing = 0f)
        {
            ref Ring r = ref _rings[_nr++ % MaxRings];
            r.Born = t; r.P = p; r.R0 = r0; r.R1 = r1; r.Width = width; r.Life = life; r.Col = col; r.Kind = kind; r.Facing = facing;
        }

        private void AddTrail(double t, FxEvent e, World w)
        {
            ref Trail tr = ref _trails[_nt++ % MaxTrails];
            double h = Ground(e.X, e.Z);
            // feat/hit-feel-2: the smear starts with the strike (the last frames of the wind-up), not on the press, so the arc
            // sweeps through the contact instead of before it.
            double windup = e.A >= 0 && e.A < w.ActorCount ? System.Math.Max(0, w.Actors[e.A].SwingWindup) / w.Config.SimHz : 0;
            tr.Born = t + S(CriticalMass.Runtime.View.Anim.HitFeel.SmearDelay(windup));
            tr.P = W(e.X, h, e.Z);
            tr.Facing = (float)Math.Atan2(e.DirZ, e.DirX);
            // feat/light-weapons-2: a light weapon draws its own short arc (its reach and width, not the class row's).
            // px lane C: the picture matches the rule: the slash sweeps the TRUE reach (range + body widening) and the
            // widened arc the sim tests, along the LIVE SwingFacing until contact (lane S1 tracks the aim in the wind-up).
            tr.Arc = (float)(CriticalMass.Runtime.View.Anim.HitFeelTuning.DrawnHalfArc(_cfg, e.Cls) * 2);
            tr.Radius = (float)CriticalMass.Runtime.View.Anim.HitFeelTuning.SimReach(_cfg, e.Cls);
            if (CriticalMass.Runtime.View.B17.MovesRead.HeavySwing(w, e.A, out float mvReach, out float mvHalf)) { tr.Arc = mvHalf * 2f; tr.Radius = mvReach; }   // mv-6: the heavy's slash
            tr.Team = e.Team == TeamId.Azure ? AzureC : CrimsonC;
            tr.Kind = (byte)e.Cls;
            tr.Actor = e.A;
            tr.SwingTick = e.A >= 0 && e.A < w.ActorCount ? w.Actors[e.A].SwingTick : -1;
            tr.Local = e.A == LocalSeat.Actor;
            tr.Crit = false;
        }

        /// <summary>px lane C: a whiff's thin wind streak, past the arc's end at the true reach (over-rotation), pale.</summary>
        private void AddWhiffStreak(double t, FxEvent e, World w)
        {
            if (e.A < 0 || e.A >= w.ActorCount) return;
            ref Trail tr = ref _trails[_nt++ % MaxTrails];
            double x = w.X[e.A], z = w.Z[e.A];
            tr.Born = t;
            tr.P = W(x, Ground(x, z), z);
            tr.Facing = (float)Math.Atan2(e.DirZ, e.DirX);
            tr.Arc = (float)(CriticalMass.Runtime.View.Anim.HitFeelTuning.DrawnHalfArc(_cfg, w.Actors[e.A].Cls) * 2);
            tr.Radius = (float)CriticalMass.Runtime.View.Anim.HitFeelTuning.SimReach(_cfg, w.Actors[e.A].Cls);
            tr.Team = SparkWhite;
            tr.Kind = TrailWhiff;
            tr.Actor = -1;
            tr.SwingTick = -1;
            tr.Local = e.A == LocalSeat.Actor;
            tr.Crit = false;
        }

        /// <summary>
        /// px lane C: a blocked hit LOOKS blocked (no victim flash, no hit burst): a dodge draws an after-image streak on the
        /// dodger; a ward, shield, spawn protection or immunity a short camera-facing shimmer ring at the contact point; a
        /// wall between a small grit spark on the wall side. Lane D shows the word.
        /// </summary>
        private void SpawnBlocked(ref FxEvent e, World w, double t, uint seed)
        {
            if (e.A < 0 || e.A >= w.ActorCount) return;
            double h = Ground(e.X, e.Z);
            double r = _cfg.Class(e.Cls).Radius;
            int why = (int)Math.Round(e.Value);
            Vector3 contact = W(e.X - e.DirX * r, h + 0.95, e.Z - e.DirZ * r);
            if (why == PlayerReasons.BlockedDodge)
            {
                ref Trail tr = ref _trails[_nt++ % MaxTrails];
                tr.Born = t;
                tr.P = W(e.X, h, e.Z);
                tr.Facing = (float)Math.Atan2(e.DirZ, e.DirX);
                tr.Arc = 0;
                tr.Radius = (float)r;
                tr.Team = e.Team == TeamId.Azure ? AzureC : CrimsonC;
                tr.Kind = TrailDodge;
                tr.Actor = e.A;
                tr.SwingTick = -1;
                tr.Local = e.Local;
                tr.Crit = false;
                for (int k = 0; k < 4; k++) AddPuff(t, W(e.X, h + 0.1, e.Z), seed, (uint)(k + 90), 0.34f, DustLight, 2, -e.DirZ, e.DirX);
                // fix round (defect 6): plus a white camera-facing ring round the dodger's body: the dodge reads at a glance
                AddRing(t, W(e.X, h + 1.0, e.Z), 0.5f, e.Local ? 1.5f : 1.2f, 0.12f, S(0.32), SparkWhite, 5);
            }
            else if (why == PlayerReasons.BlockedWall)
            {
                for (int k = 0; k < 4; k++) AddSpark(t, contact, -e.DirX, -e.DirZ, seed, (uint)k, 7);
            }
            else if (why == PlayerReasons.BlockedShield) { /* the Hit decoded as a Block draws the block look */ }
            else if (why == PlayerReasons.BlockedGlancing)
            {
                for (int k = 0; k < 3; k++) AddSpark(t, contact, -e.DirX, -e.DirZ, seed, (uint)k, 2);
            }
            else if (why != PlayerReasons.BlockedPassive)
            {
                AddRing(t, contact, 0.35f, e.Local ? 0.95f : 0.75f, 0.1f, S(0.24), Steel, 5);
                for (int k = 0; k < 4; k++) AddSpark(t, contact, -e.DirX, -e.DirZ, seed, (uint)k, 2);
            }
        }

        /// <summary>
        /// px lane C: a structure answers a swing (StructureHit): chips and sparks burst at the cell face toward the
        /// attacker (wood for barricades and pieces, stone for walls and breakables); cannot-break rock (StructureSolid,
        /// Value 0) gives a dull grit spark and a small dust puff only. The wall shake and crack step come from StructureHits.
        /// </summary>
        /// <summary>Lane C fix round: how long the fresh-earth patch stays on a dug cell (s wall), and its colours.</summary>
        public const double DigMarkSeconds = 1.1;
        public static readonly Color32 DigEarth = new Color32(46, 30, 20, 255), DigRim = new Color32(236, 214, 170, 255);

        /// <summary>Dust off the back of the baby as it shakes itself (CombatFx.ShakeDust).</summary>
        public void ShakeDust(double x, double z, World w)
        {
            double t = T(w.Tick);
            Vector3 c = W(x, Ground(x, z) + 1.5, z);
            for (int k = 0; k < 9; k++)
            {
                float a = k * Mathf.PI * 2f / 9f;
                AddPuff(t + S(0.05 * k), c + new Vector3(Mathf.Cos(a) * 0.9f, 0f, Mathf.Sin(a) * 0.9f), Hash((uint)w.Tick, 91u, 17u), (uint)k, 0.32f, DustLight, 0);
            }
        }

        private void AddPuff(double t, Vector3 p, uint seed, uint k, float size, Color32 col, byte kind, double dirX = 0, double dirZ = 0)
        {
            ref Puff f = ref _puffs[_np++ % MaxPuffs];
            float a = R01(seed, k * 3 + 100) * Mathf.PI * 2f;
            float sp = (kind == 1 ? 1.4f : 0.8f) + R01(seed, k * 3 + 101) * 1.2f;
            f.Born = t;
            f.P0 = p;
            var v = new Vector3(Mathf.Cos(a) * sp, 0.6f + R01(seed, k * 3 + 102) * 0.9f, Mathf.Sin(a) * sp);
            if ((kind == 2 || kind == PuffFoot) && (dirX != 0 || dirZ != 0)) v = W(dirX, 0, dirZ) * (1.6f + R01(seed, k + 105) * 1.4f) + v * 0.45f; // knock-back: blown along the hit
            if (kind == 3) v *= 0.5f; // plank dust: short and low
            if (kind == PuffPop) v = new Vector3(v.x * 0.3f, 0.12f, v.z * 0.3f); // polish-5: the knock-out poof stays at the feet
            if (kind == PuffFoot) v = new Vector3(v.x * 0.55f, v.y * 0.4f, v.z * 0.55f);   // dust at the feet stays low
            f.V = v;
            f.Size = size * (0.7f + 0.6f * R01(seed, k * 3 + 103));
            f.Col = PuffColour(p, col, kind);
            f.Kind = kind;
            f.Life = PuffLife * (0.8 + 0.4 * R01(seed, k + 104)) * (kind == 5 ? 2.2 : kind == PuffPop ? PopLifeScale : 1.0);
        }

        /// <summary>kind 1 white-yellow hit spark, 2 steel block spark, 3 biomass mote, 5 ember, 6 water drop, 7 grit.</summary>
        private void AddSpark(double t, Vector3 p, double dirX, double dirZ, uint seed, uint k, byte kind)
        {
            ref Puff s = ref _sparks[_ns++ % MaxSparks];
            float a = R01(seed, k * 3 + 200) * Mathf.PI * 2f;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            if (dirX != 0 || dirZ != 0) dir = (W(dirX, 0, dirZ) * 1.3f + dir * 0.8f).normalized;
            float sp = 3f + R01(seed, k * 3 + 201) * 4f;
            if (kind == 3) sp *= 0.4f;
            if (kind == 5) sp *= 0.35f;
            s.Born = t;
            s.P0 = p;
            float up = kind == 3 ? 3.2f : kind == 5 ? 2.4f + R01(seed, k + 204) * 2f : kind == 6 ? 4f + R01(seed, k + 204) * 2.5f : 1.5f + R01(seed, k + 202) * 2.5f;
            s.V = dir * sp + Vector3.up * up;
            s.Size = (kind == 3 ? 0.12f : kind == 6 ? 0.1f : 0.09f) + R01(seed, k + 203) * 0.06f;
            s.Col = kind == 2 ? Steel : kind == 3 ? BiomassC : kind == 5 ? FireOrange : kind == 6 ? WaterMid : kind == 7 ? DirtMid : kind == 1 ? SparkMid : SparkYellow;   // b15: a hit spark (kind 1) is ImpactPalette neutral
            s.Kind = kind;
            s.Life = SparkLife * (kind == 3 ? 2.2 : kind == 5 ? 3.6 : kind == 6 ? 1.8 : 1.0);
        }

        private static double SimX(Vector3 p) => p.x;
        private static double SimZ(Vector3 p) => -p.z;

        // ---- per-frame update and mesh build ----

        /// <summary>Land droplets, chunks and gibs whose flight ended by `now` (each landing's birth = its exact landing time).</summary>
        public void Advance(double now)
        {
            for (int i = 0; i < MaxDroplets; i++)
            {
                ref Droplet d = ref _drops[i];
                if (d.Landed || now < d.Born + d.TLand) continue;
                d.Landed = true;
                if (!LandsAsSplat(d.Pool, Gore)) continue;
                Vector3 p = d.P0 + d.V * d.TLand;
                double sx = p.x, sz = -p.z;
                if (!SurfaceTop(sx, sz, out double top)) continue;
                p.y = (float)top;
                uint seed = Hash((uint)i, (uint)(d.Born * 1000), 3u);
                // Six splat shapes for flying drops; the pool shape (6) is the knock-out's own.
                byte shape = (byte)(Hash(seed, 5u, 9u) % 6u);
                // cand5-reds-1: a knock-out drop lands as a small splat in the pool's dark blood red (kind KindPoolRed), capped.
                if (d.Pool) AddDecal(d.Born + d.TLand, p, KnockOutDropSplatSize(d.Size), KindPoolRed, shape, seed, d.DirX, d.DirZ, S(0.05));
                else AddDecal(d.Born + d.TLand, p, d.Size * 3.0f, 0, shape, seed, d.DirX, d.DirZ, S(0.05));
            }
            AdvanceSolids(now);
        }

        private static Color32 A(Color32 c, float a)
        {
            c.a = (byte)Mathf.Clamp(a * 255f, 0, 255);
            return c;
        }

        /// <summary>Rebuild the three layer meshes: ground (decals, marks, rings, telegraph, light pulses), air (billboards,
        /// trails, fireballs, smoke), solid (chunks, gibs).</summary>
        public void Build(double now, World w, Vector3 camRight, Vector3 camUp, FxMeshBuilder ground, FxMeshBuilder air, FxMeshBuilder solid)
        {
            ground.Clear();
            air.Clear();
            solid.Clear();
            Vector3 gr = Vector3.right, gu = Vector3.forward; // ground plane basis (world)
            const float lift = 0.03f;
            if (BlobShadows) DrawBlobShadows(w, ground);

            LastGroundMarks = 0;
            BuildMarks(now, ground);
            BuildDecals(now, ground);
            BuildDrips(now, ground);
            BuildScars(now, ground);

            // Expanding rings (0 ground ring, 1 roar double ring, 2 respawn beam, 3 shield ripple, 4 water splash ring).
            for (int i = 0; i < MaxRings; i++)
            {
                ref Ring r = ref _rings[i];
                double age = now - r.Born;
                if (age < 0 || age >= r.Life) continue;
                float t = (float)(age / r.Life);
                float e = 1f - (1f - t) * (1f - t) * (1f - t);
                if (r.Kind == 2)
                {
                    // Respawn beam: a tall camera-facing column in team colour with a white core, shrinking to a line.
                    Vector3 side = Vector3.ProjectOnPlane(camRight, Vector3.up).normalized;
                    float wdt = r.R1 * 0.32f * (1f - t);
                    float hgt = 4.2f;
                    Vector3 mid = r.P + Vector3.up * (hgt * 0.5f);
                    air.Quad(mid, side * (wdt + 0.06f), Vector3.up * (hgt * 0.5f), A(Navy, (1 - t) * 0.8f), A(Navy, 0));
                    air.Quad(mid, side * wdt, Vector3.up * (hgt * 0.5f), A(r.Col, 1 - t), A(r.Col, 0));
                    air.Quad(mid, side * wdt * 0.4f, Vector3.up * (hgt * 0.5f), A(SparkWhite, 1 - t), A(SparkWhite, 0));
                    continue;
                }
                float rad = Mathf.Lerp(r.R0, r.R1, e);
                float wd = r.Width * (1f - 0.6f * t);
                float fade = 1f - t * t;
                if (r.Kind == RingOnGround) { DrawDustRing(ground, r, t, lift); continue; }
                if (r.Kind == RingShock) { DrawShockRing(ground, r, t); continue; }
                if (r.Kind == 6)
                {
                    // lane C fix round: a dug (or placed) cell: a flat square over the cell (dark fresh earth, or none for a
                    // placed block) with a light rim, holding then fading over the last 40% of its life.
                    float hf = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                    Vector3 cc = r.P + Vector3.up * lift;
                    float half = r.R0;
                    if (r.Col.r < 128) ground.Quad(cc, gr * half, gu * half, A(r.Col, hf * 0.85f), A(r.Col, hf * 0.85f));
                    Color32 rim = r.Col.r < 128 ? DigRim : r.Col;
                    float b = 0.07f;
                    ground.Quad(cc + gu * (half - b), gr * half, gu * b, A(rim, hf), A(rim, hf));
                    ground.Quad(cc - gu * (half - b), gr * half, gu * b, A(rim, hf), A(rim, hf));
                    ground.Quad(cc + gr * (half - b), gr * b, gu * half, A(rim, hf), A(rim, hf));
                    ground.Quad(cc - gr * (half - b), gr * b, gu * half, A(rim, hf), A(rim, hf));
                    continue;
                }
                if (r.Kind == 5)
                {
                    // px lane C: blocked-hit shimmer: a camera-facing ring at the contact point, steel then white.
                    air.Ring(r.P, camRight, camUp, rad - wd * 0.5f - 0.03f, rad + wd * 0.5f + 0.03f, 0, Mathf.PI * 2f, 12, A(Navy, fade * 0.7f));
                    air.Ring(r.P, camRight, camUp, rad - wd * 0.5f, rad + wd * 0.5f, 0, Mathf.PI * 2f, 12, A(t < 0.35f ? SparkWhite : r.Col, fade));
                    continue;
                }
                if (r.Kind == 3)
                {
                    // Shield ripple: the struck arc pushed outward, navy then steel-white.
                    float half = (float)(Damage.ShieldHalfArcDeg * Math.PI / 180) * (1f - 0.3f * t);
                    air.Ring(r.P, gr, gu, rad - wd * 0.5f - 0.04f, rad + wd * 0.5f + 0.04f, r.Facing - half, r.Facing + half, 12, A(Navy, fade * 0.8f));
                    air.Ring(r.P, gr, gu, rad - wd * 0.5f, rad + wd * 0.5f, r.Facing - half, r.Facing + half, 12, A(t < 0.3f ? SparkWhite : r.Col, fade));
                    continue;
                }
                Vector3 c = r.P + Vector3.up * lift;
                int seg = Mathf.Clamp((int)(rad * 10f), 20, 64);
                ground.Ring(c, gr, gu, rad - wd * 0.5f - 0.05f, rad + wd * 0.5f + 0.05f, 0, Mathf.PI * 2f, seg, A(Navy, fade * 0.85f));
                ground.Ring(c, gr, gu, rad - wd * 0.5f, rad + wd * 0.5f, 0, Mathf.PI * 2f, seg, A(r.Col, fade));
                if (r.Kind == 0) ground.Ring(c, gr, gu, rad - wd * 0.5f, rad - wd * 0.1f, 0, Mathf.PI * 2f, seg, A(SparkWhite, fade * 0.8f));
            }

            HatchLightGlow = Color.clear;
            DrawEgg(w, ground, air, now, camRight, camUp);
            DrawGrowingUp(w, ground, air, camRight, camUp);
            DrawKaijuSide(w, ground, air, now, camRight, camUp);
            DrawKaijuState(w, ground, air, now);
            DrawSwingTelegraphs(w, ground, air, camRight, camUp);
            DrawLanterns(w, air, camRight, camUp);
            DrawShields(w, air, now);
            BuildBoomGround(now, ground);

            BuildTrails(now, w, air, gr, gu);
            BuildBursts(now, air, camRight, camUp);

            // Blood droplets in flight: teardrops stretched along their own velocity, navy rims (GORE Full and Reduced).
            bool drops = Shows(GorePiece.BloodDroplet);
            for (int i = 0; i < MaxDroplets && drops; i++)
            {
                ref Droplet d = ref _drops[i];
                if (d.Landed) continue;
                float age = (float)(now - d.Born);
                if (age < 0) continue;
                Vector3 p = d.P0 + d.V * age + Vector3.down * (0.5f * G * age * age);
                Vector3 v = d.V + Vector3.down * (G * age);
                float vx = Vector3.Dot(v, camRight), vy = Vector3.Dot(v, camUp);
                float vl = Mathf.Sqrt(vx * vx + vy * vy);
                Vector3 back = vl > 1e-3f ? -(camRight * (vx / vl) + camUp * (vy / vl)) : -camUp;
                Vector3 side = Vector3.Cross(back, Vector3.Cross(camRight, camUp)).normalized;
                float tail = d.Size * Mathf.Min(2.6f, 0.6f + vl * 0.12f);
                air.Blob(p, camRight, camUp, d.Size + 0.03f, null, 7, 0, Navy);
                air.Quad(p + back * (tail * 0.5f), back * (tail * 0.5f), side * (d.Size * 0.62f + 0.03f), Navy, Navy);
                air.Blob(p, camRight, camUp, d.Size, null, 7, 0, BloodMid);
                air.Quad(p + back * (tail * 0.5f), back * (tail * 0.5f), side * (d.Size * 0.62f), BloodMid, BloodMid);
                air.Blob(p + (camUp - camRight) * d.Size * 0.3f, camRight, camUp, d.Size * 0.38f, null, 5, 0, BloodLight);
            }

            // Sparks (diamonds), embers, water drops, grit.
            for (int i = 0; i < MaxSparks; i++)
            {
                ref Puff s = ref _sparks[i];
                double age = now - s.Born;
                if (age < 0 || age >= s.Life) continue;
                float t = (float)(age / s.Life);
                float a = (float)age;
                float grav = s.Kind == 3 ? -2f : s.Kind == 5 ? 1.2f : s.Kind == 6 ? G : G * 0.6f;
                Vector3 p = s.P0 + s.V * a + Vector3.down * (0.5f * grav * a * a);
                if (s.Kind == 5) p += camRight * (0.12f * Mathf.Sin(a * 7f + i)); // embers flicker sideways as they float
                float sz = s.Size * (1f - t * 0.7f);
                float fade = 1f - t * t;
                if (s.Kind == 6)
                {
                    air.Blob(p, camRight, camUp, sz + 0.03f, null, 6, 0, A(Navy, fade * 0.8f));
                    air.Blob(p, camRight, camUp, sz, null, 6, 0, A(t < 0.4f ? WaterLight : s.Col, fade));
                    continue;
                }
                air.Star(p, camRight, camUp, sz + 0.035f, 0.45f, 4, 0.785f, A(Navy, fade));
                Color32 col = s.Col;
                if (s.Kind == 5) col = t < 0.3f ? FireYellow : t < 0.65f ? FireOrange : FireRed; // stepped cooling
                air.Star(p, camRight, camUp, sz, 0.45f, 4, 0.785f, A(col, fade));
                if (s.Kind <= 2 || s.Kind == 5) air.Star(p, camRight, camUp, sz * 0.5f, 0.5f, 4, 0.785f, A(SparkWhite, fade));
            }

            // Dust puffs: chunky outlined cloud blobs, rise and fade (kind 3 plank dust in wood tones, 4 foam, 5 smoke).
            for (int i = 0; i < MaxPuffs; i++)
            {
                ref Puff f = ref _puffs[i];
                double age = now - f.Born;
                if (age < 0 || age >= f.Life) continue;
                float t = (float)(age / f.Life);
                float drag = 1f - Mathf.Exp(-4f * (float)age);
                Vector3 p = f.P0 + f.V * (drag / 4f) * 1.6f;
                float sz = f.Size * (0.5f + 0.8f * Mathf.Sqrt(t)) * (1f - t * 0.35f);
                float fade = 1f - t * t;
                if (f.Kind != 4 && f.Kind != 5)   // dust: soft, in the ground's colour (FxScene.Dust.cs)
                {
                    float peak = f.Kind == PuffFoot ? FootDustAlpha : f.Kind == PuffPop ? DustAlpha * 0.75f : DustAlpha;
                    DrawDust(air, p, camRight, camUp, sz * 1.25f, f.Col, fade * peak, (uint)i * 31u);
                    continue;
                }
                Color32 hi = f.Kind == 4 ? WaterLight : SmokeLight, lo = f.Kind == 4 ? WaterMid : SmokeDark;
                air.Blob(p, camRight, camUp, sz + 0.05f, null, 9, 0, A(Navy, fade * 0.85f));
                air.Blob(p, camRight, camUp, sz, null, 9, 0, A(f.Col, fade));
                air.Blob(p + (camUp - camRight) * sz * 0.25f, camRight, camUp, sz * 0.55f, null, 8, 0, A(hi, fade));
                air.Blob(p - (camUp - camRight * 0.4f) * sz * 0.3f, camRight, camUp, sz * 0.45f, null, 8, 0, A(lo, fade * 0.8f));
            }

            BuildBoomAir(now, air, camRight, camUp);
            BuildWorldAir(now, w, air, camRight, camUp);
            BuildSolids(now, solid);
            BuildLays(now, solid);
        }

        // ---- hit bursts: light star, heavy star + slash, block, gather, critical impact frame, Kaiju claws ----

        private void BuildBursts(double now, FxMeshBuilder air, Vector3 camRight, Vector3 camUp)
        {
            Vector3 toCam = -Vector3.Cross(camRight, camUp);
            for (int i = 0; i < MaxBursts; i++)
            {
                ref Burst b = ref _bursts[i];
                double age = now - b.Born;
                if (age < 0 || age >= b.Life) continue;
                float t = (float)(age / b.Life);
                float s = b.Size * (t < 0.25f ? Mathf.Lerp(0.55f, 1.15f, t / 0.25f) : Mathf.Lerp(1.15f, 0.35f, (t - 0.25f) / 0.75f));
                float fade = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                Vector3 p = b.P + toCam * 0.3f; // nudge toward the camera
                // The slash plane: the swing tangent projected into the camera plane.
                float tx = Vector3.Dot(b.Tan, camRight), ty = Vector3.Dot(b.Tan, camUp);
                float tl = Mathf.Sqrt(tx * tx + ty * ty);
                if (tl < 1e-3f) { tx = 1; ty = 0; tl = 1; }
                Vector3 sR = camRight * (tx / tl) + camUp * (ty / tl);
                Vector3 sU = Vector3.Cross(toCam, sR).normalized;
                switch (b.Kind)
                {
                    case BlowLight:
                    case BlowHeavy:
                        DrawBlow(air, p, sR, sU, b.Size, b.Kind == BlowHeavy, t, fade, FeelGate.ReduceMotion);
                        break;
                    case 4:
                        DrawImpactFrame(air, p, sR, sU, camRight, camUp, b, (float)age, t, fade);
                        break;
                    case 5:
                    {
                        // Kaiju claws: three parallel rakes along the swing, hot yellow on navy.
                        for (int k = -1; k <= 1; k++)
                        {
                            Vector3 o = sU * (k * 0.22f * b.Size);
                            Slash(air, p + o, sR, sU, b.Size * 0.9f, 0.13f, t, fade, WarnHot, Warn, 1.15f);
                        }
                        air.Star(p, camRight, camUp, s * 0.5f + 0.04f, 0.42f, 8, b.Rot, A(Navy, fade));
                        air.Star(p, camRight, camUp, s * 0.5f, 0.42f, 8, b.Rot, A(Warn, fade));
                        break;
                    }
                    default:
                    {
                        // b15 wave two: a hit burst (kinds 0 and 1) is ImpactPalette neutral (cream body, warm-sand core), no
                        // yellow / orange that reads as the colour-blind Crimson amber; block steel and biomass keep their tones.
                        Color32 mid = b.Kind == 2 ? Steel : b.Kind == 3 ? BiomassC : b.Kind <= 1 ? SparkMid : SparkYellow;
                        int pts = b.Kind == 2 ? 6 : 8;
                        if (b.Kind == 1) Slash(air, p, sR, sU, b.Size * 1.1f, 0.15f, t, fade, SparkMid, SparkWhite, 1.0f);
                        air.Star(p, camRight, camUp, s * 1.22f + 0.04f, 0.42f, pts, b.Rot, A(Navy, fade));
                        air.Star(p, camRight, camUp, s, 0.42f, pts, b.Rot, A(mid, fade));
                        air.Star(p, camRight, camUp, s * 0.62f, 0.5f, pts, b.Rot + 0.2f, A(SparkWhite, fade));
                        if (b.Kind == 0 || b.Kind == 1) air.Blob(p, camRight, camUp, s * 0.24f, null, 8, 0, A(SparkEdge, fade));
                        break;
                    }
                }
            }
        }

        /// <summary>A slash arc through p along sR (the head sweeps in, the tail follows): navy, colour, white core. 78 verts.</summary>
        private static void Slash(FxMeshBuilder air, Vector3 p, Vector3 sR, Vector3 sU, float rad, float w, float t, float fade, Color32 col, Color32 core, float span)
        {
            Vector3 c = p - sU * rad;
            float a0 = Mathf.PI * 0.5f + span * 0.5f, a1 = Mathf.PI * 0.5f - span * 0.5f;
            float sweep = Mathf.Clamp01(t / 0.45f);
            sweep = 1f - (1f - sweep) * (1f - sweep);
            float head = Mathf.Lerp(a0, a1, sweep);
            float tail = Mathf.Lerp(a0, head, Mathf.Clamp01(t * 1.6f));
            float f = t < 0.5f ? 1f : fade;
            air.Crescent(c, sR, sU, rad, w * 1.4f, tail, head, 12, A(Navy, 0), A(Navy, f));
            air.Crescent(c, sR, sU, rad, w, tail, head, 12, A(col, 0), A(col, f));
            air.Crescent(c, sR, sU, rad + w * 0.15f, w * 0.45f, tail, head, 12, A(core, 0), A(core, f));
        }

        /// <summary>
        /// The finisher's cracked impact frame: for its first two frames an inverted navy star with a white rim (a manga-style
        /// impact frame, local to the hit, never full screen); then a 12-point white and yellow star, a slash across it and
        /// six crack lines that shoot outward. At most 201 verts.
        /// </summary>
        private void DrawImpactFrame(FxMeshBuilder air, Vector3 p, Vector3 sR, Vector3 sU, Vector3 camRight, Vector3 camUp, in Burst b, float age, float t, float fade)
        {
            float s = b.Size * (t < 0.18f ? Mathf.Lerp(0.6f, 1.25f, t / 0.18f) : Mathf.Lerp(1.25f, 0.45f, (t - 0.18f) / 0.82f));
            bool inverted = age < S(0.034);
            air.Star(p, camRight, camUp, s * 1.18f + 0.06f, 0.36f, 12, b.Rot, A(inverted ? SparkWhite : Navy, fade));
            air.Star(p, camRight, camUp, s, 0.36f, 12, b.Rot, A(inverted ? Navy : SparkWhite, fade));
            if (!inverted) air.Star(p, camRight, camUp, s * 0.6f, 0.44f, 12, b.Rot + 0.13f, A(SparkYellow, fade));
            Slash(air, p, sR, sU, b.Size * 1.25f, 0.2f, t, fade, SparkWhite, SparkYellow, 1.2f);
            // Crack lines: jagged spokes that run out from the rim.
            float run = Mathf.Clamp01(t / 0.35f);
            for (int k = 0; k < 6; k++)
            {
                float a = b.Rot + k * Mathf.PI / 3f + 0.3f;
                Vector3 dir = camRight * Mathf.Cos(a) + camUp * Mathf.Sin(a);
                Vector3 perp = camRight * -Mathf.Sin(a) + camUp * Mathf.Cos(a);
                float r0 = s * 0.9f, r1 = s * (1.0f + 0.9f * run);
                Vector3 mid = p + dir * ((r0 + r1) * 0.5f);
                air.Quad(mid, dir * ((r1 - r0) * 0.5f), perp * 0.07f, A(Navy, fade), A(Navy, fade));
                air.Quad(mid, dir * ((r1 - r0) * 0.5f), perp * 0.03f, A(SparkWhite, fade), A(SparkWhite, fade));
            }
        }

        // ---- per-class weapon trails ----

        private void BuildTrails(double now, World w, FxMeshBuilder air, Vector3 gr, Vector3 gu)
        {
            for (int i = 0; i < MaxTrails; i++)
            {
                ref Trail tr = ref _trails[i];
                // px lane C: until the contact the slash follows the LIVE SwingFacing and the swinger's body (lane S1's tracking)
                if (w != null && tr.Kind < TrailWhiff && tr.Actor >= 0 && tr.Actor < w.ActorCount)
                {
                    Actor sa = w.Actors[tr.Actor];
                    if (sa.SwingTick == tr.SwingTick && sa.SwingPending)
                    {
                        tr.Facing = (float)sa.SwingFacing;
                        double sx = w.PrevX[tr.Actor] + (w.X[tr.Actor] - w.PrevX[tr.Actor]) * Alpha, sz = w.PrevZ[tr.Actor] + (w.Z[tr.Actor] - w.PrevZ[tr.Actor]) * Alpha;
                        tr.P = W(sx, Ground(sx, sz), sz);
                    }
                }
                double age = now - tr.Born;
                double life = tr.Kind == TrailDodge ? S(DodgeTrailSeconds) : tr.Kind == TrailWhiff ? S(WhiffTrailSeconds) : TrailLife;
                if (age < 0 || age >= life) continue;
                float t = (float)(age / life);
                float sweep = Mathf.Clamp01(t / 0.55f);
                sweep = 1f - (1f - sweep) * (1f - sweep);
                float fade = t < 0.55f ? 1f : 1f - (t - 0.55f) / 0.45f;
                Vector3 fwd = W(Math.Cos(tr.Facing), 0, Math.Sin(tr.Facing)).normalized;
                if (tr.Kind == TrailWhiff)
                {
                    // a miss: a thin pale wind streak at the true reach that runs PAST the arc's end (over-rotation)
                    float centre = -tr.Facing, half = tr.Arc * 0.5f;
                    float a0 = centre + half, a1 = centre - half * 1.45f;
                    float head = Mathf.Lerp(a0, a1, sweep), tail = Mathf.Lerp(a0, head, Mathf.Clamp01(t * 1.3f));
                    // fix round (item 5): the streak was too faint: navy rim + full white, 2.5x wider, an inner second band
                    float k = tr.Local ? 1f : SwingAtMe.On ? SwingAtMe.OthersWhiff : 0.6f;
                    Vector3 cw = tr.P + Vector3.up * 0.9f;
                    air.Crescent(cw, gr, gu, tr.Radius, 0.22f, tail, head, 14, A(Navy, 0), A(Navy, fade * k * 0.75f));
                    air.Crescent(cw, gr, gu, tr.Radius, 0.17f, tail, head, 14, A(SparkWhite, 0), A(SparkWhite, fade * k));
                    air.Crescent(cw + Vector3.up * 0.22f, gr, gu, tr.Radius * 0.84f, 0.1f, tail, head, 12, A(SparkWhite, 0), A(SparkWhite, fade * k * 0.8f));
                    continue;
                }
                if (tr.Kind == TrailDodge)
                {
                    // a dodge: five after-image speed lines through the dodger, across the attack line, navy-rimmed team colour
                    // with a white core (fix round: 0.36 s, about 2x longer and 2x thicker; the old lines were never seen)
                    Vector3 across = Vector3.Cross(Vector3.up, fwd).normalized;
                    float dfade = 1f - t * t;
                    for (int k = 0; k < 5; k++)
                    {
                        Vector3 mid = tr.P + Vector3.up * (0.35f + 0.42f * k) - across * (0.3f + 0.7f * t);
                        float len = 0.9f * (1f - 0.35f * t);
                        air.Quad(mid, across * (len + 0.06f), Vector3.up * 0.11f, A(Navy, dfade * 0.7f), A(Navy, 0));
                        air.Quad(mid, across * len, Vector3.up * 0.08f, A(tr.Team, dfade), A(tr.Team, 0));
                        air.Quad(mid, across * (len * 0.8f), Vector3.up * 0.03f, A(SparkWhite, dfade), A(SparkWhite, 0));
                    }
                    continue;
                }
                // px lane C: the weapon-coloured reach arc at chest height across the widened arc: where the hit really lands
                {
                    float centre = -tr.Facing, half = tr.Arc * 0.5f;
                    float head = Mathf.Lerp(centre + half, centre - half, sweep), tail = Mathf.Lerp(centre + half, head, Mathf.Clamp01(t * 1.4f));
                    Color32 wc = tr.Crit ? tr.Team : ClassTrailColour((ClassId)tr.Kind, tr.Team);
                    Vector3 cr = tr.P + Vector3.up * 0.95f;
                    float k = tr.Local ? 1f : 0.7f;
                    air.Crescent(cr, gr, gu, tr.Radius, 0.1f, tail, head, 14, A(Navy, 0), A(Navy, fade * 0.7f * k));
                    air.Crescent(cr, gr, gu, tr.Radius, 0.06f, tail, head, 14, A(wc, 0), A(wc, fade * k));
                }
                // the class chops (Miner, Builder, Demolitions) come down AT the true reach: their arc centre moves forward
                float chopShift = Mathf.Max(0f, tr.Radius - 0.95f);
                switch ((ClassId)tr.Kind)
                {
                    case ClassId.Warrior:
                    {
                        // Cleave: a wide horizontal crescent across the real attack arc, team colour with a white edge.
                        float centre = -tr.Facing; // sim angle -> ground basis angle
                        float a0 = centre + tr.Arc * 0.5f, a1 = centre - tr.Arc * 0.5f;
                        float head = Mathf.Lerp(a0, a1, sweep);
                        float tail = Mathf.Lerp(a0, head, Mathf.Clamp01(t * 1.4f));
                        Vector3 c = tr.P + Vector3.up * 0.85f;
                        air.Crescent(c, gr, gu, tr.Radius, 0.3f, tail, head, 14, A(Navy, 0), A(Navy, fade * 0.95f));
                        air.Crescent(c, gr, gu, tr.Radius, 0.23f, tail, head, 14, A(tr.Team, 0), A(tr.Team, fade * 0.9f));
                        air.Crescent(c, gr, gu, tr.Radius + 0.03f, 0.1f, tail, head, 14, A(SparkWhite, 0), A(SparkWhite, fade));
                        break;
                    }
                    case ClassId.Farmer:
                    {
                        // Harvest sweep: a thin, low, fast crescent the other way round, gold with a biomass-green edge.
                        float centre = -tr.Facing;
                        float a0 = centre - tr.Arc * 0.5f, a1 = centre + tr.Arc * 0.5f;
                        float head = Mathf.Lerp(a0, a1, Mathf.Clamp01(sweep * 1.2f));
                        float tail = Mathf.Lerp(a0, head, Mathf.Clamp01(t * 1.6f));
                        Vector3 c = tr.P + Vector3.up * 0.6f;
                        air.Crescent(c, gr, gu, tr.Radius * 1.05f, 0.18f, tail, head, 12, A(Navy, 0), A(Navy, fade * 0.95f));
                        air.Crescent(c, gr, gu, tr.Radius * 1.05f, 0.13f, tail, head, 12, A(HarvestGold, 0), A(HarvestGold, fade * 0.9f));
                        air.Crescent(c, gr, gu, tr.Radius * 1.05f + 0.04f, 0.05f, tail, head, 12, A(BiomassC, 0), A(BiomassC, fade));
                        break;
                    }
                    case ClassId.Demolitions:
                    {
                        // Heavy diagonal haymaker in hot orange, with a puff of smoke where it ends.
                        Vector3 up = (Vector3.up + Vector3.Cross(Vector3.up, fwd)).normalized;
                        Vector3 c = tr.P + Vector3.up * 0.8f + fwd * chopShift;
                        float a0 = 2.1f, a1 = -0.5f;
                        float head = Mathf.Lerp(a0, a1, sweep);
                        float tail = Mathf.Lerp(a0, head, Mathf.Clamp01(t * 1.4f));
                        air.Crescent(c, fwd, up, 0.9f, 0.26f, tail, head, 12, A(Navy, 0), A(Navy, fade * 0.95f));
                        air.Crescent(c, fwd, up, 0.9f, 0.2f, tail, head, 12, A(WarnHot, 0), A(WarnHot, fade * 0.9f));
                        air.Crescent(c, fwd, up, 0.92f, 0.08f, tail, head, 12, A(SparkYellow, 0), A(SparkYellow, fade));
                        if (t > 0.45f)
                        {
                            Vector3 end = c + (fwd * Mathf.Cos(a1) + up * Mathf.Sin(a1)) * 0.9f;
                            float pf = 1f - (t - 0.45f) / 0.55f;
                            air.Blob(end, gr, Vector3.up, 0.22f + 0.04f, null, 9, 0, A(Navy, pf * 0.8f));
                            air.Blob(end, gr, Vector3.up, 0.22f, null, 9, 0, A(SmokeMid, pf));
                        }
                        break;
                    }
                    case ClassId.Builder:
                    {
                        // Hammer: a short, tight overhead arc in wood tones with a white edge.
                        Vector3 c = tr.P + Vector3.up * 0.7f + fwd * Mathf.Max(0f, tr.Radius - 0.72f);
                        float a0 = 1.7f, a1 = -0.2f;
                        float head = Mathf.Lerp(a0, a1, sweep);
                        float tail = Mathf.Lerp(a0, head, Mathf.Clamp01(t * 1.5f));
                        air.Crescent(c, fwd, Vector3.up, 0.72f, 0.22f, tail, head, 10, A(Navy, 0), A(Navy, fade * 0.95f));
                        air.Crescent(c, fwd, Vector3.up, 0.72f, 0.16f, tail, head, 10, A(WoodLight, 0), A(WoodLight, fade * 0.9f));
                        air.Crescent(c, fwd, Vector3.up, 0.74f, 0.06f, tail, head, 10, A(SparkWhite, 0), A(SparkWhite, fade));
                        break;
                    }
                    default:
                    {
                        // Miner pick: a vertical chop arc, overhead behind to low in front, yellow and white.
                        Vector3 c = tr.P + Vector3.up * 0.75f + fwd * chopShift;
                        float a0 = 1.9f, a1 = -0.35f;
                        float head = Mathf.Lerp(a0, a1, sweep);
                        float tail = Mathf.Lerp(a0, head, Mathf.Clamp01(t * 1.4f));
                        air.Crescent(c, fwd, Vector3.up, 0.95f, 0.2f, tail, head, 12, A(Navy, 0), A(Navy, fade * 0.95f));
                        air.Crescent(c, fwd, Vector3.up, 0.95f, 0.15f, tail, head, 12, A(SparkYellow, 0), A(SparkYellow, fade * 0.9f));
                        air.Crescent(c, fwd, Vector3.up, 0.97f, 0.07f, tail, head, 12, A(SparkWhite, 0), A(SparkWhite, fade));
                        break;
                    }
                }
            }
        }

        /// <summary>px lane C: the weapon colour of a class's slash (the class trail's own tone).</summary>
        private static Color32 ClassTrailColour(ClassId c, Color32 team)
        {
            switch (c)
            {
                case ClassId.Farmer: return HarvestGold;
                case ClassId.Demolitions: return WarnHot;
                case ClassId.Builder: return WoodLight;
                case ClassId.Warrior: return team;
                default: return SparkYellow;
            }
        }

        /// <summary>How high a flat mark of this radius lies over the ground, so that the hill's paving never covers it.</summary>
        private float DiscLift(double x, double z, double radius)
        {
            bool hill = _map != null && _map.Hill != null;
            return SwingTelegraph.DiscLift(x, z, radius, hill ? _map.Hill.X : 0, hill ? _map.Hill.Z : 0, hill);
        }

        private void DrawKaijuState(World w, FxMeshBuilder ground, FxMeshBuilder air, double now)
        {
            Kaiju k = w.Kaiju;
            if (k.State == KaijuState.Egg) return;
            Vector3 gr = Vector3.right, gu = Vector3.forward;
            // Slam telegraph: the full ring appears at once at the real slam radius (the shape is the hitbox), the inner
            // disc fills as the wind-up runs out.
            bool spares = HitLooks2.On && HitLooks2.SlamSpares(w, LocalSeat.Actor);
            if (k.TelegraphIn > 0 && spares)
                DrawSlamThatSpares(ground, W(k.TelegraphX, Ground(k.TelegraphX, k.TelegraphZ) + DiscLift(k.TelegraphX, k.TelegraphZ, _cfg.Kaiju.SlamRadius), k.TelegraphZ), (float)_cfg.Kaiju.SlamRadius,
                    Mathf.Clamp01(1f - (float)(k.TelegraphIn / Telegraphs.SlamTotalSim(w))), CriticalMass.Runtime.Hud.Style.CMTokens.Team(k.State == KaijuState.Azure ? TeamId.Azure : TeamId.Crimson));
            else if (k.TelegraphIn > 0)
            {
                float R = (float)_cfg.Kaiju.SlamRadius;
                // fix/kaiju-alive-1: the fill runs over the sim's real telegraph (floored to KaijuSlamMinRealSeconds at the
                // pace), not the config's 1.2 s: at pace 2 the disc stayed empty for the first quarter of the warning.
                float p = Mathf.Clamp01(1f - (float)(k.TelegraphIn / Telegraphs.SlamTotalSim(w)));
                double h = Ground(k.TelegraphX, k.TelegraphZ);
                Vector3 c = W(k.TelegraphX, h + DiscLift(k.TelegraphX, k.TelegraphZ, R), k.TelegraphZ);
                float pulse = 0.75f + 0.25f * (FeelGate.Pulse(now, PaceNow, SlamPulseHz) * 2f - 1f) * (FeelGate.ReduceFlashing ? 0.4f : 1f);
                ground.Blob(c, gr, gu, R, null, 48, 0, A(WarnHot, 0.14f));
                ground.Blob(c, gr, gu, Mathf.Max(0.05f, R * p), null, 48, 0, A(Warn, 0.32f + 0.2f * p));
                ground.Ring(c, gr, gu, R - 0.2f, R + 0.08f, 0, Mathf.PI * 2f, 64, A(Navy, 0.9f));
                ground.Ring(c, gr, gu, R - 0.14f, R + 0.02f, 0, Mathf.PI * 2f, 64, A(WarnHot, pulse));
                for (int s = 0; s < 8; s++)
                {
                    float a = s * Mathf.PI / 4f + (float)now * 0.6f;
                    ground.Ring(c, gr, gu, R * p - 0.12f, R * p + 0.02f, a, a + 0.42f, 6, A(Navy, 0.6f));
                }
                // feat/ground-camera: from a low camera a ground ring is a thin line; a fading wall on the hitbox edge keeps
                // the slam readable at a grazing angle (the shape stays the hitbox: radius R exactly).
                if (CriticalMass.Runtime.Camera.GroundView.IsActive) Fence(air, c, R, 0f, Mathf.PI * 2f, 40, 1.6f, A(WarnHot, 0.55f * pulse));
            }
            if (k.MeleeWindupIn > 0 && CriticalMass.Runtime.Camera.GroundView.IsActive)
            {
                double kx = k.PrevX + (k.X - k.PrevX) * Alpha, kz = k.PrevZ + (k.Z - k.PrevZ) * Alpha;
                Fence(air, W(kx, Ground(kx, kz) + 0.05, kz), (float)(_cfg.Kaiju.MeleeRange + Kaiju.MeleeLeash), 0f, Mathf.PI * 2f, 36, 1.0f, A(WarnHot, 0.4f));
            }
            if (k.MeleeWindupIn > 0) DrawMeleeTelegraph(w, ground, now);
            else DrawPreWarnings(w, ground);
            if (k.State == KaijuState.Berserk)
            {
                Demo.HatchWalk.Shown(w, 1, out double bx, out double bz);
                double h = Ground(bx, bz);
                Vector3 c = W(bx, h + DiscLift(bx, bz, _cfg.Kaiju.Radius * 1.7) + 0.01, bz);
                float R = (float)_cfg.Kaiju.Radius * 1.7f;
                float pulse = FeelGate.Pulse(now, PaceNow, BerserkPulseHz);
                if (FeelGate.ReduceFlashing) pulse = 0.5f + 0.2f * (pulse - 0.5f);
                ground.Star(c, gr, gu, R * (1.05f + 0.1f * pulse) + 0.1f, 0.62f, 10, (float)now * 0.8f, A(Navy, 0.75f));
                ground.Star(c, gr, gu, R * (1.05f + 0.1f * pulse), 0.62f, 10, (float)now * 0.8f, A(Berserk, 0.55f + 0.3f * pulse));
                ground.Ring(c, gr, gu, R * 0.55f, R * 0.62f, 0, Mathf.PI * 2f, 40, A(SparkWhite, 0.5f * pulse));
                // Rising embers around the body.
                for (int s = 0; s < 6; s++)
                {
                    float ph = (float)((now * 0.9 + s * 0.17) % 1.0);
                    float a = s * 1.047f + (float)now * 0.5f;
                    Vector3 p = c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R * 0.75f + Vector3.up * (0.4f + ph * 3.2f);
                    air.Star(p, Vector3.right, Vector3.up, 0.16f * (1 - ph) + 0.04f, 0.45f, 4, 0.785f, A(Navy, 1 - ph));
                    air.Star(p, Vector3.right, Vector3.up, 0.12f * (1 - ph), 0.45f, 4, 0.785f, A(Berserk, 1 - ph));
                }
            }
        }

        /// <summary>
        /// b15 combat feel (view half of item A): every fighter's wind-up draws its real hit shape on the ground for the
        /// whole wind-up: a wedge of the class row's AttackRange and AttackArcDeg (GameConfig.Class, the numbers ResolveSwing
        /// uses) along the locked SwingFacing, from the swinger's body; a body touching the drawn edge is hit. The fill
        /// grows from the body to the edge as the wind-up runs out. Quiet for everyone (threat tier 2); brighter and
        /// orange-edged when the local fighter is inside an enemy's wedge (tier 1: "this one is coming at you"). Drawn only
        /// while CombatFeel is on (with it off the 0.10 s wind-ups are too short to read).
        /// </summary>
        /// <summary>b15 view polish r2: on-attacker wind-up cues drawn this frame (tests, capture logs).</summary>
        public int SwingCuesDrawn { get; private set; }

        /// <summary>What is drawn of my own swing's shape on the ground (SwingAtMe).</summary>
        private float _ownShape = 1f;

        private void DrawSwingTelegraphs(World w, FxMeshBuilder ground, FxMeshBuilder air, Vector3 camRight, Vector3 camUp)
        {
            SwingCuesDrawn = 0;
            if (!CombatFeel.On(w.Config)) return;
            Vector3 gr = Vector3.right, gu = Vector3.forward;
            int me = LocalSeat.Actor;
            bool alone = SwingAtMe.On;   // the demo: the blow that is coming at me stands alone
            _ownShape = alone ? Mathf.MoveTowards(_ownShape, SwingAtMe.Any(w, me) ? 0f : 1f, Time.unscaledDeltaTime / SwingAtMe.OwnFade) : 1f;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (!a.Alive || !a.SwingPending || a.SwingWindup <= 0) continue;
                int left = a.SwingTick + a.SwingWindup - w.Tick;
                if (left <= 0) continue;
                ClassConfig cc = _cfg.Class(a.Cls);
                // px lane C: the wedge is the TRUE hit shape: a body whose centre (its ground ring) is inside it is hit
                // (range + body widening, the arc widened by asin(r / d) at the edge), along the LIVE SwingFacing.
                float reach = (float)CriticalMass.Runtime.View.Anim.HitFeelTuning.SimReach(_cfg, a.Cls), half = (float)CriticalMass.Runtime.View.Anim.HitFeelTuning.DrawnHalfArc(_cfg, a.Cls);
                bool mvHeavy = CriticalMass.Runtime.View.B17.MovesRead.HeavySwing(w, i, out float mvReach, out float mvHalf);   // mv-6: a heavy's wedge is the heavy's shape (one telegraph per swing)
                if (mvHeavy) { reach = mvReach; half = mvHalf; }
                float p = Mathf.Clamp01((float)((a.SwingWindup - left + Alpha) / a.SwingWindup));
                double x = w.PrevX[i] + (w.X[i] - w.PrevX[i]) * Alpha, z = w.PrevZ[i] + (w.Z[i] - w.PrevZ[i]) * Alpha;
                // b15 view polish r2: (c) the wedge is secondary and sits on the local walking surface (over the hill
                // paving on the hill; it was 0.035 over the world ground, under the raised paving)
                bool hasHill = _map.Hill != null;
                Vector3 c = W(x, Ground(x, z) + SwingTelegraph.SurfaceLift(x, z, hasHill ? _map.Hill.X : 0, hasHill ? _map.Hill.Z : 0, hasHill), z);
                float ang = -(float)a.SwingFacing; // sim (cos f, sin f) is world (cos f, -sin f)
                bool atMe = SwingAtMe.Reaches(w, i, me);
                // b15 view polish (Editor review item 3): invisible at the gameplay camera (team-tinted fill at 0.07..0.16 x
                // 0.55). Now neutral (ImpactPalette sand / cream, never a team hue), about three times as opaque, from closer
                // to the body, with a thicker inked rim and a thin bright LEADING EDGE on the growing fill. The outer edge
                // stays the hit shape (reach exactly). Drawn in the ground layer (queue GroundFxQueue: after the world decals,
                // depth-tested so characters stand over it). Reduced flashing caps the bright edge (SwingTelegraph.For).
                SwingTelegraph st = SwingTelegraph.For(atMe, FeelGate.ReduceFlashing).Fainter(CriticalMass.Runtime.View.Anim.HitFeelDemo.FanFill, atMe ? 1f : CriticalMass.Runtime.View.Anim.HitFeelDemo.FanEdge);   // demo tools: fainter in a sandbox match
                float shape = SwingAtMe.GroundShare(alone, atMe, i == me, _ownShape), leadW = alone && atMe ? SwingAtMe.LeadW : SwingTelegraph.LeadW;
                if (alone && atMe) st = SwingTelegraph.Warning(FeelGate.ReduceFlashing, CriticalMass.Runtime.Hud.Style.CMTokens.ColourBlindTeams);
                else if (shape < 1f) st = st.Fainter(shape, shape);
                int seg = Mathf.Clamp((int)((mvHeavy ? half * 2f * Mathf.Rad2Deg : (float)cc.AttackArcDeg) / 9), 6, mvHeavy ? 32 : 16);
                float r0 = SwingTelegraph.Inner;
                bool flared = alone && atMe;
                if (flared) Flared(w, i, me, ground, c, r0, reach, reach, ang, half, seg, st.Fill, st.BaseIn, st.BaseOut);
                else if (shape > 0f) ground.Ring(c, gr, gu, r0, reach, ang - half, ang + half, seg, A(st.Fill, st.BaseIn), A(st.Fill, st.BaseOut));
                float front = Mathf.Max(r0 + 0.04f, reach * p);
                if (p > 0.02f && shape > 0f)
                {
                    float fh = flared ? SwingAtMe.HalfAt(w, i, me, front, half, reach) : half;
                    if (flared) Flared(w, i, me, ground, c, r0, front, reach, ang, half, seg, st.Grow, st.GrowIn, st.GrowOut);
                    else ground.Ring(c, gr, gu, r0, front, ang - half, ang + half, seg, A(st.Grow, st.GrowIn), A(st.Grow, st.GrowOut));
                    ground.Ring(c, gr, gu, Mathf.Max(r0, front - leadW), front, ang - fh, ang + fh, seg, A(st.Lead, st.LeadA));
                }
                if (shape > 0f)
                {
                    if (flared) Sides(w, i, me, ground, c, r0, reach, ang, half, SwingTelegraph.InkW, A(Navy, st.InkA));
                    ground.Ring(c, gr, gu, reach - SwingTelegraph.InkW, reach + 0.02f, ang - half, ang + half, seg, A(Navy, st.InkA));
                    ground.Ring(c, gr, gu, reach - SwingTelegraph.EdgeW, reach, ang - half, ang + half, seg, A(st.Lead, st.EdgeA));
                    if (flared) Sides(w, i, me, ground, c, r0, reach, ang, half, SwingTelegraph.EdgeW, A(st.Lead, st.EdgeA));
                }

                // b15 view polish r2: the primary cues ON THE ATTACKER (air layer, depth-tested: over ground and paving).
                double tickWall = 1.0 / (_cfg.SimHz * Math.Max(1e-3, PaceNow));
                float windupS = (float)(a.SwingWindup * tickWall), sinceS = (float)((a.SwingWindup - left + Alpha) * tickWall);
                bool reduced = FeelGate.ReduceFlashing;
                float k = SwingTelegraph.CueAlpha(SwingTelegraph.Strength(p, windupS), reduced) * (atMe ? 1f : 0.85f);
                Vector3 feet = W(x, Ground(x, z) + SwingTelegraph.SurfaceLift(x, z, hasHill ? _map.Hill.X : 0, hasHill ? _map.Hill.Z : 0, hasHill) - SwingTelegraph.GroundLift, z);
                // (b) a thin bright arc at chest height along the swing path, outside the body; a navy ink under it for the
                // pale paving; a brighter head sweeps along it with the wind-up (left to right in the swing's direction)
                float arcR = SwingTelegraph.ArcRadius(reach, (float)cc.Radius);
                Vector3 chest = feet + Vector3.up * SwingTelegraph.ArcHeight;
                float ch = flared ? SwingAtMe.HalfAt(w, i, me, arcR, half, reach) : half;   // the arc round his chest passes in front of me, wherever I stand
                air.Ring(chest, gr, gu, arcR - SwingTelegraph.ArcInkWidth * 0.5f, arcR + SwingTelegraph.ArcInkWidth * 0.5f, ang - ch, ang + ch, seg, A(Navy, 0.7f * k * shape));
                air.Ring(chest, gr, gu, arcR - SwingTelegraph.ArcWidth * 0.5f, arcR + SwingTelegraph.ArcWidth * 0.5f, ang - ch, ang + ch, seg, A(st.Lead, k * shape));
                float head = ang - ch + 2f * ch * p, hw = Mathf.Min(ch, 0.22f);
                air.Ring(chest, gr, gu, arcR - SwingTelegraph.ArcWidth, arcR + SwingTelegraph.ArcWidth, Mathf.Max(ang - ch, head - hw), head, 4, A(SparkWhite, k * shape));
                if (alone && !atMe && i != me) k *= SwingAtMe.OthersArm;
                // (a) the weapon arm: a streak from the elbow through the hand and on along the weapon, and a glint at the
                // hand (a start flash in full flashing; a steady glow capped under reduced flashing)
                if (!SwingCue.TryArm(i, out Vector3 hand, out Vector3 elbow))
                {
                    Vector3 fwd = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                    hand = chest + fwd * ((float)cc.Radius + 0.15f);
                    elbow = feet + Vector3.up * 1.3f;
                }
                Vector3 along = hand - elbow;
                if (along.sqrMagnitude < 1e-6f) along = Vector3.up * 0.3f;
                Vector3 tip = hand + along.normalized * SwingTelegraph.WeaponExtend;
                Vector3 camFwd = Vector3.Cross(camRight, camUp);
                Vector3 side = Vector3.Cross(tip - elbow, camFwd);
                side = side.sqrMagnitude > 1e-8f ? side.normalized : camRight;
                air.Add = 120;
                air.Quad((elbow + tip) * 0.5f, side * (SwingTelegraph.ArmWidth * 0.5f), (tip - elbow) * 0.5f, A(SparkMid, 0.75f * k), A(SparkHot, k));
                air.SoftMote(hand, camRight, camUp, SwingTelegraph.GlintRadius * SwingTelegraph.GlintScale(sinceS, reduced), 12, A(SparkHot, k));
                air.Add = 0;
                SwingCuesDrawn++;
            }
        }

        /// <summary>demo/swing-at-me-3: a part of the orange wedge, wider toward his feet as the blow itself is (SwingAtMe.HalfAt).</summary>
        private static void Flared(World w, int i, int me, FxMeshBuilder ground, Vector3 c, float from, float to, float rim, float ang, float half, int seg, Color32 colour, float alphaIn, float alphaOut)
        {
            for (int n = 0; n < SwingAtMe.Rings; n++)
            {
                float u0 = n / (float)SwingAtMe.Rings, u1 = (n + 1f) / SwingAtMe.Rings, a = Mathf.Lerp(from, to, u0), b = Mathf.Lerp(from, to, u1);
                float h = SwingAtMe.HalfAt(w, i, me, (a + b) * 0.5f, half, rim);
                ground.Ring(c, Vector3.right, Vector3.forward, a, b, ang - h, ang + h, seg, A(colour, Mathf.Lerp(alphaIn, alphaOut, u0)), A(colour, Mathf.Lerp(alphaIn, alphaOut, u1)));
            }
        }

        /// <summary>demo/swing-at-me-3: the two sides of that wedge as lines, from his feet to its rim, so that its shape is closed and I see myself inside it.</summary>
        private static void Sides(World w, int i, int me, FxMeshBuilder ground, Vector3 c, float from, float to, float ang, float half, float wide, Color32 colour)
        {
            const int steps = 10;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 last = default;
                for (int n = 0; n <= steps; n++)
                {
                    float d = Mathf.Lerp(from, to, n / (float)steps), q = ang + side * SwingAtMe.HalfAt(w, i, me, d, half, to);
                    Vector3 at = c + new Vector3(Mathf.Cos(q) * d, 0f, Mathf.Sin(q) * d);
                    if (n > 0)
                    {
                        Vector3 way = at - last;
                        ground.Quad((at + last) * 0.5f, new Vector3(-way.z, 0f, way.x).normalized * (wide * 0.5f), way * 0.5f, colour, colour);
                    }
                    last = at;
                }
            }
        }

        /// <summary>demo/clear-poses: the Healer's lantern lights up over her head until the hit (LanternLight).</summary>
        private void DrawLanterns(World w, FxMeshBuilder air, Vector3 camRight, Vector3 camUp)
        {
            if (!CombatFeel.On(w.Config)) return;
            double tickWall = 1.0 / (_cfg.SimHz * Math.Max(1e-3, PaceNow));
            bool reduced = FeelGate.ReduceFlashing;
            Vector3 nearer = Vector3.Cross(camRight, camUp) * -0.14f;   // in front of the lantern, not half inside it
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (a.Cls != ClassId.Healer || !a.Alive || a.SwingWindup <= 0) continue;
                float light = LanternLight.Amount(LanternLight.Since(a, w.Tick, Alpha, tickWall), a.SwingWindup * tickWall, a.SwingPending);
                if (light <= 0.01f || !SwingCue.TryLamp(i, out Vector3 at)) continue;
                float r = LanternLight.Radius(light);
                air.Add = 120;
                air.SoftMote(at + nearer, camRight, camUp, r, 14, A(LanternLight.Warm, LanternLight.Alpha(LanternLight.WarmAlpha, light, reduced)));
                air.SoftMote(at + nearer * 1.2f, camRight, camUp, r * LanternLight.CoreShare, 12, A(LanternLight.Core, LanternLight.Alpha(LanternLight.CoreAlpha, light, reduced)));
                air.Add = 0;
            }
        }

        /// <summary>The pace pulses use: the driver's pace when CombatFx set it, else the default match speed.</summary>
        private double PaceNow => Pace > 0 ? Pace : _speed;

        /// <summary>
        /// Physics audit M6 (view half): the Kaiju melee wind-up gets a ground telegraph for its whole length. The swing
        /// hits its locked target if that target is still within MeleeRange + MeleeLeash of the Kaiju when the wind-up runs
        /// out (Kaiju.ResolveMelee), so the shape drawn is that reach circle, a wedge toward the target and a disc under the
        /// target that fills as the wind-up runs out. The wind-up length itself is a sim number (GameConfig
        /// Kaiju.MeleeWindupTicks); lengthening it is the sim lane's change.
        /// </summary>
        private void DrawMeleeTelegraph(World w, FxMeshBuilder ground, double now)
        {
            Kaiju k = w.Kaiju;
            Vector3 gr = Vector3.right, gu = Vector3.forward;
            float reach = (float)(_cfg.Kaiju.MeleeRange + Kaiju.MeleeLeash);
            // fix/kaiju-alive-1: over the wind-up's real length (MeleeWindupLen, floored to 0.45 real s), not the config's 11 ticks.
            float p = Telegraphs.MeleeProgress(k.MeleeWindupIn, k.MeleeWindupLen > 0 ? k.MeleeWindupLen : _cfg.Kaiju.MeleeWindupTicks, Alpha);
            float pulse = 0.7f + 0.3f * FeelGate.Pulse(now, PaceNow, MeleePulseHz) * (FeelGate.ReduceFlashing ? 0.4f : 1f);
            double kx = k.PrevX + (k.X - k.PrevX) * Alpha, kz = k.PrevZ + (k.Z - k.PrevZ) * Alpha;
            Vector3 c = W(kx, Ground(kx, kz) + DiscLift(kx, kz, reach) + 0.01, kz);
            ground.Ring(c, gr, gu, reach - 0.12f, reach + 0.06f, 0, Mathf.PI * 2f, 48, A(Navy, 0.75f));
            ground.Ring(c, gr, gu, reach - 0.08f, reach + 0.02f, 0, Mathf.PI * 2f, 48, A(WarnHot, 0.55f * pulse));
            int t = k.MeleeTargetId;
            if (t < 0 || t >= w.ActorCount || !w.Actors[t].Alive) return;
            double tx = w.PrevX[t] + (w.X[t] - w.PrevX[t]) * Alpha, tz = w.PrevZ[t] + (w.Z[t] - w.PrevZ[t]) * Alpha;
            Vector3 tc = W(tx, Ground(tx, tz) + DiscLift(tx, tz, 1.0) + 0.02, tz);
            Vector3 d = tc - c;
            float ang = Mathf.Atan2(d.z, d.x);
            const float half = 0.42f;   // about 24 degrees each side: reads as "this one is coming at you"
            ground.Ring(c, gr, gu, 0.4f, reach, ang - half, ang + half, 10, A(WarnHot, 0.12f + 0.2f * p), A(Warn, 0.3f + 0.3f * p));
            ground.Ring(c, gr, gu, reach * p - 0.1f, reach * p + 0.04f, ang - half, ang + half, 8, A(Navy, 0.8f));
            float tr = (float)_cfg.Class(w.Actors[t].Cls).Radius * 1.6f + 0.2f;
            ground.Blob(tc, gr, gu, tr + 0.08f, null, 24, 0, A(Navy, 0.6f));
            ground.Blob(tc, gr, gu, tr, null, 24, 0, A(WarnHot, 0.18f));
            ground.Blob(tc, gr, gu, Mathf.Max(0.04f, tr * p), null, 24, 0, A(Warn, 0.35f + 0.35f * p * pulse));
        }

        /// <summary>
        /// Telegraphs.cs pre-warning stage: a faint reach ring and a thin wedge toward the target before the claw wind-up,
        /// a faint dashed slam ring before the slam telegraph, so the total warning meets the owner's minimums on screen.
        /// </summary>
        private void DrawPreWarnings(World w, FxMeshBuilder ground)
        {
            Kaiju k = w.Kaiju;
            Vector3 gr = Vector3.right, gu = Vector3.forward;
            double kx = k.PrevX + (k.X - k.PrevX) * Alpha, kz = k.PrevZ + (k.Z - k.PrevZ) * Alpha;
            Vector3 c = W(kx, Ground(kx, kz) + DiscLift(kx, kz, _cfg.Kaiju.MeleeRange) + 0.005, kz);
            int t = Telegraphs.ClawPreWarning(w, PaceNow);
            if (t >= 0)
            {
                float reach = (float)(_cfg.Kaiju.MeleeRange + Kaiju.MeleeLeash);
                ground.Ring(c, gr, gu, reach - 0.06f, reach + 0.02f, 0, Mathf.PI * 2f, 48, A(WarnHot, 0.28f));
                double tx = w.PrevX[t] + (w.X[t] - w.PrevX[t]) * Alpha, tz = w.PrevZ[t] + (w.Z[t] - w.PrevZ[t]) * Alpha;
                Vector3 d = W(tx, 0, tz) - W(kx, 0, kz);
                float ang = Mathf.Atan2(d.z, d.x);
                ground.Ring(c, gr, gu, 0.4f, reach, ang - 0.42f, ang + 0.42f, 10, A(Warn, 0.06f), A(Warn, 0.14f));
            }
            if (Telegraphs.SlamPreWarning(w, PaceNow) && !(HitLooks2.On && HitLooks2.SlamSpares(w, LocalSeat.Actor)))
            {
                float R = (float)_cfg.Kaiju.SlamRadius;
                for (int s = 0; s < 16; s++)
                {
                    float a = s * Mathf.PI / 8f;
                    ground.Ring(c, gr, gu, R - 0.1f, R + 0.02f, a, a + 0.26f, 4, A(WarnHot, 0.32f));
                }
            }
        }

        /// <summary>
        /// feat/ground-camera: a vertical band standing on a ground circle (centre c, radius r, angles a0..a1), colour at the
        /// foot fading to clear at height h: the telegraph's vertical element for the low ground camera.
        /// </summary>
        private static void Fence(FxMeshBuilder b, Vector3 c, float r, float a0, float a1, int seg, float h, Color32 col)
        {
            Color32 top = col;
            top.a = 0;
            float step = (a1 - a0) / seg;
            for (int i = 0; i < seg; i++)
            {
                float a = a0 + (i + 0.5f) * step;
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                Vector3 mid = c + radial * r + Vector3.up * (h * 0.5f);
                b.Quad(mid, tangent * (r * step * 0.5f * 1.02f), Vector3.up * (h * 0.5f), col, top);
            }
        }

        /// <summary>Flat dark blobs under every living fighter and the hatched Kaiju (Low: no shadow map), interpolated.</summary>
        private void DrawBlobShadows(World w, FxMeshBuilder ground)
        {
            Vector3 gr = Vector3.right, gu = Vector3.forward;
            Color32 col = A(Navy, BlobAlpha);
            for (int i = 0; i < w.ActorCount; i++)
            {
                if (!w.Actors[i].Alive) continue;
                double x = w.PrevX[i] + (w.X[i] - w.PrevX[i]) * Alpha, z = w.PrevZ[i] + (w.Z[i] - w.PrevZ[i]) * Alpha;
                float r = (float)_cfg.Class(w.Actors[i].Cls).Radius * BlobScale;
                ground.Blob(W(x, Ground(x, z) + 0.02, z), gr, gu, r, null, 12, 0, col);
            }
            Kaiju k = w.Kaiju;
            if (k.State != KaijuState.Egg)
            {
                Demo.HatchWalk.Shown(w, Alpha, out double x, out double z);
                ground.Blob(W(x, Ground(x, z) + 0.02, z), gr, gu, (float)_cfg.Kaiju.Radius * 1.1f, null, 20, 0, col);
            }
        }

        private void DrawShields(World w, FxMeshBuilder air, double now)
        {
            if (DemoHooks.On(w)) return;   // there the shield itself is held out to be seen, with the wall of light round it (SkillFxCore)
            double half = Damage.ShieldHalfArcDeg * Math.PI / 180;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (!a.Alive || a.Cls != ClassId.Warrior || !(a.AbilityActive > 0)) continue;
                double h = Ground(w.X[i], w.Z[i]);
                Vector3 c = W(w.X[i], h + 0.9, w.Z[i]);
                float centre = (float)-a.Facing;
                Color32 team = a.Team == TeamId.Azure ? AzureC : CrimsonC;
                float pulse = 0.75f + 0.25f * (FeelGate.Pulse(now + i * 0.11, PaceNow, ShieldPulseHz) * 2f - 1f) * (FeelGate.ReduceFlashing ? 0.4f : 1f);
                air.Ring(c, Vector3.right, Vector3.forward, 0.66f, 0.86f, centre - (float)half, centre + (float)half, 10, A(Navy, 0.85f));
                air.Ring(c, Vector3.right, Vector3.forward, 0.69f, 0.83f, centre - (float)half + 0.03f, centre + (float)half - 0.03f, 10, A(team, 0.75f * pulse));
                air.Ring(c + Vector3.up * 0.01f, Vector3.right, Vector3.forward, 0.79f, 0.83f, centre - (float)half + 0.05f, centre + (float)half - 0.05f, 10, A(SparkWhite, 0.8f * pulse));
            }
        }
    }
}
