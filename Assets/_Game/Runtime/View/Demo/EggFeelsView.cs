using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Audio.Sound;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Runtime.View.Fog;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// The switch for feeding the egg that answers, and its numbers. On: what a fighter brings flies from his hands into the egg
    /// in an arc; the egg gives with a squash and settles a little bigger, as big as the hatch is near; it glows in the colour of
    /// the side it leans to, brighter the more it has grown, with a soft flash in the feeder's colour each time; a note rises with
    /// the hatch's nearness, another sound tells of the last stretch and one more the moment it is full; each load ticks its side's
    /// part of the egg up in a ring round it, the same ring for both sides. Off: the egg exactly as it was. View and sound only: the rules never see it.
    /// The egg's look has the owners' yes, so this waits for theirs: <see cref="Default"/> = false. A game started with -eggFeels has
    /// it; tests, pictures and the Editor set <see cref="Override"/>.
    /// </summary>
    public static class EggFeels
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;
        public const string Flag = "-eggFeels";
        /// <summary>Tests, pictures and the Editor: on or off whatever the start line says. Read every frame, so it may change in a match.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => Override ?? _asked;

        // ---- the numbers, all in one place

        /// <summary>How much bigger the egg has grown by the hatch (a share of its size); how hard a load pushes it in (own, anybody
        /// else's, the most several loads together may); how long the squash takes to settle (s); how fast the kept growth comes (s).</summary>
        public const float Grows = 0.16f, KickOwn = 0.09f, KickOther = 0.05f, KickMost = 0.13f, KickSeconds = 0.42f, GrowSeconds = 0.18f;
        /// <summary>Seconds before the hatch from which a load sounds the last stretch (the same as the hatch's first stir).</summary>
        public const double NearSeconds = 30;
        /// <summary>A piece's flight (s), the time between two pieces of one load (s), the arc's height (m).</summary>
        public const float FlySeconds = 0.45f, PieceGap = 0.035f, Arc = 1.25f;
        /// <summary>Pieces in the air at most (Low picture: half); a load shows at most so many pieces (the feeder's own, anybody else's).</summary>
        public const int PiecesMost = 40, OwnMost = 10, OtherMost = 5;
        /// <summary>How long the flash of a load lasts, and the feeder's ring (s).</summary>
        public const float PulseSeconds = 0.6f, TallySeconds = 1.8f;

        /// <summary>The rising notes: a major pentatonic over an octave and a third, one step for each ninth of the way to the hatch.</summary>
        static readonly int[] Steps = { 0, 2, 4, 7, 9, 12, 14, 16 };
        public const float LowestNote = 0.8f;

        // ---- small sums (pure; tests)

        /// <summary>0..1: how near the hatch is. secondsLeft infinite or NaN (it is held, or it has hatched): 0.</summary>
        public static float Progress(double secondsLeft, double hatchSeconds)
        {
            if (!(hatchSeconds > 0) || double.IsNaN(secondsLeft) || double.IsInfinity(secondsLeft)) return 0f;
            return Mathf.Clamp01((float)(1.0 - secondsLeft / hatchSeconds));
        }

        /// <summary>The last stretch: the hatch is coming, and this near.</summary>
        public static bool Near(double secondsLeft) => secondsLeft >= 0 && secondsLeft <= NearSeconds;

        /// <summary>The pitch of a load's note: higher step by step as the hatch nears; never lower for a later load.</summary>
        public static float Note(float progress)
        {
            int i = Mathf.Clamp((int)(Mathf.Clamp01(progress) * Steps.Length), 0, Steps.Length - 1);
            return LowestNote * Mathf.Pow(2f, Steps[i] / 12f);
        }

        /// <summary>How many pieces fly for a load of this many units: more for more, a few always, never past the caps.</summary>
        public static int Pieces(double units, bool own, bool low)
        {
            if (!(units > 0)) return 0;
            int n = own ? Mathf.Clamp(Mathf.CeilToInt((float)units), 2, OwnMost) : Mathf.Clamp(Mathf.CeilToInt((float)units * 0.5f), 1, OtherMost);
            return low ? (n + 1) / 2 : n;
        }

        /// <summary>How hard a load of this many units pushes the egg in.</summary>
        public static float Kick(double units, bool own) => (own ? KickOwn : KickOther) * (0.6f + 0.4f * Mathf.Clamp01((float)units / 10f));

        /// <summary>The squash this long after a push: in at once, back out past its size, and settled by KickSeconds.</summary>
        public static float Squash(float amp, float since)
        {
            if (!(amp > 0f) || since < 0f || since >= KickSeconds) return 0f;
            return amp * Mathf.Exp(-7f * since) * Mathf.Cos(2f * Mathf.PI * since / 0.26f) * (1f - since / KickSeconds);
        }

        /// <summary>The egg's scale: its kept growth, squashed down and out (half as much out as down) or stretched up and in.</summary>
        public static Vector3 Shape(float grown, float amp, float since)
        {
            float k = Squash(amp, since), g = 1f + Mathf.Max(0f, grown);
            return new Vector3(g * (1f + 0.5f * k), g * (1f - k), g * (1f + 0.5f * k));
        }

        /// <summary>How a load's ring looks: the flash's ring over the paving (its band, how far it runs out, how bright, its halo, how
        /// strong) and the ring round the egg that ticks up the side's part (TallySeconds).</summary>
        public struct RingLook
        {
            public float Band, Reach, Bright, Halo, Strength, Seconds, TallySeconds;
        }

        /// <summary>The ring of a load: the same width, brightness and time for every side, only its colour (CMTokens.Team) differs. It
        /// once hung on whether the player fed it himself, and in the films that was always Azure: Crimson's was thin and gone in half a
        /// second.</summary>
        public static RingLook Ring(TeamId team) =>
            new RingLook { Band = 0.16f, Reach = 1.9f, Bright = 0.9f, Halo = 0.55f, Strength = 1f, Seconds = PulseSeconds, TallySeconds = TallySeconds };

        /// <summary>A team's part of what the egg was given, 0..1 (0 when nobody has fed it).</summary>
        public static float Share(double mine, double theirs) => mine + theirs > 0 ? Mathf.Clamp01((float)(mine / (mine + theirs))) : 0f;

        // ---- the egg's shape now: written by EggFeelsView, read by ShrineEgg

        static float _grown, _amp, _kickAt = -100f;

        /// <summary>The egg's scale at this Time.time (ShrineEgg).</summary>
        public static Vector3 Shape(float now) => Shape(_grown, _amp, now - _kickAt);

        /// <summary>A load goes in: a new push on top of what is left of the last one, never more than KickMost.</summary>
        internal static void Push(float amp, float now)
        {
            float left = Mathf.Abs(Squash(_amp, now - _kickAt));
            _amp = Mathf.Min(KickMost, left + amp);
            _kickAt = now;
        }

        internal static void Grown(float grown) => _grown = grown;

        /// <summary>A new match, or the switch off: the egg at its own size.</summary>
        internal static void Rest() { _grown = 0f; _amp = 0f; _kickAt = -100f; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            Rest();
            _asked = Default || Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// Draws and sounds <see cref="EggFeels"/>: three fixed meshes (the ground, the pieces, the light), made the first time the
    /// switch is seen on, and a fixed pool of pieces; nothing is made per frame. Reads the World's event ring and never writes it.
    /// Sixteen feeders at once stay cheap: pieces past the pool are not drawn, pushes on the egg add up to a cap, flashes of one side
    /// that come together are one, and the crowd's notes are quiet and capped by the sound table. An enemy hidden by the fog sends
    /// no pieces from where he stands. With ClassFun on, its stream and notes are the feeder's own and these step aside.
    /// </summary>
    [GameOverlay(Order = 66, Scope = OverlayScope.MatchOnly)]
    [DefaultExecutionOrder(58)]
    public sealed class EggFeelsView : MonoBehaviour
    {
        const int GroundVerts = 2400, SolidVerts = EggFeels.PiecesMost * 48 + 48, AirVerts = 800, Loads = 32, Pulses = 8, Round = 48;
        const float HandHeight = 1.1f, EggMiddle = 0.95f, TallyIn = 1.3f, TallyOut = 1.48f;

        struct Load { public float At; public int Id, Actor, N, Sent; public TeamId Team; public bool Mine, Arrived, Corrupt; public BiomassType Bio; public double Units; public float Before, After; }
        struct Piece { public bool On; public float At, Half, Spin; public Vector3 From; public Color32 Light, Mid, Dark; }
        struct Pulse { public float At, Strength; public Color32 Col; public bool Mine; }

        readonly List<Load> _loads = new List<Load>(Loads);
        readonly Piece[] _pieces = new Piece[EggFeels.PiecesMost];
        readonly Pulse[] _pulses = new Pulse[Pulses];
        int _nextPulse;

        SimDriverBehaviour _driver;
        FxMeshBuilder _ground, _solid, _air;
        Material _groundMat, _solidMat, _airMat;
        MeshRenderer _groundR, _solidR, _airR;
        Transform _root;
        bool _built, _failed, _wasOn;

        World _w;
        int _epoch = -1, _tick = -1, _head;
        double _prevAzure, _prevCrimson;
        float _grownTo, _grownShown, _lastOwnNote = -100f;
        float _tallyAt = -100f, _tallyFrom, _tallyTo;
        TeamId _tallyTeam;
        int _tallyLoad = -1, _loadIds;
        const float HeldGrowth = 0.85f;

        /// <summary>Pieces in the air this frame (captures, tests).</summary>
        public int Flying { get; private set; }

        void Start()
        {
            _driver = GetComponent<SimDriverBehaviour>();
            if (_driver == null) { enabled = false; return; }
            _driver.Ticked += OnTicked;
        }

        void OnDestroy()
        {
            if (_driver != null) _driver.Ticked -= OnTicked;
            EggFeels.Rest();
            if (_root != null) Destroy(_root.gameObject);
            if (_groundMat != null) Destroy(_groundMat);
            if (_solidMat != null) Destroy(_solidMat);
            if (_airMat != null) Destroy(_airMat);
            if (_ground != null) Destroy(_ground.Mesh);
            if (_solid != null) Destroy(_solid.Mesh);
            if (_air != null) Destroy(_air.Mesh);
        }

        bool Build()
        {
            if (_built) return true;
            if (_failed) return false;
            Shader sh = UnityEngine.Resources.Load<Shader>("CMFxUnlit");
            if (sh == null) { _failed = true; return false; }
            _root = new GameObject("Egg Feels").transform;
            _root.SetParent(transform, false);
            _ground = new FxMeshBuilder("Egg Feels Ground", GroundVerts, GroundVerts * 3) { ViewCulled = false };
            _solid = new FxMeshBuilder("Egg Feels Pieces", SolidVerts, SolidVerts * 2) { ViewCulled = true, NearFade = true };
            _air = new FxMeshBuilder("Egg Feels Light", AirVerts, AirVerts * 3) { ViewCulled = true, NearFade = true };
            _groundMat = Mat(sh, "Egg Feels Ground", 0, 0, -1, 2941);   // on the paving, under the signs of danger
            _solidMat = Mat(sh, "Egg Feels Pieces", 2, 1, 0, 2457);     // solid toon chunks with their ink hull (Cull Back)
            _airMat = Mat(sh, "Egg Feels Light", 0, 0, 0, 3098);
            _groundR = Layer(_ground, _groundMat);
            _solidR = Layer(_solid, _solidMat);
            _airR = Layer(_air, _airMat);
            _built = true;
            return true;
        }

        static Material Mat(Shader sh, string name, int cull, int zwrite, int offset, int queue)
        {
            var m = new Material(sh) { name = name, renderQueue = queue };
            m.SetFloat("_Cull", cull);
            m.SetFloat("_ZWrite", zwrite);
            m.SetFloat("_OffsetUnits", offset);
            return m;
        }

        MeshRenderer Layer(FxMeshBuilder b, Material m)
        {
            var go = new GameObject(b.Mesh.name);
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = b.Mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false;
            return r;
        }

        void Forget(World w)
        {
            _loads.Clear();
            for (int i = 0; i < _pieces.Length; i++) _pieces[i].On = false;
            for (int i = 0; i < _pulses.Length; i++) _pulses[i].Strength = 0f;
            _grownTo = _grownShown = 0f;
            _tallyAt = -100f;
            _tallyLoad = -1;
            _lastOwnNote = -100f;
            EggFeels.Rest();
            _prevAzure = w != null ? w.Match.Allegiance.Azure : 0;
            _prevCrimson = w != null ? w.Match.Allegiance.Crimson : 0;
        }

        // ---- what happened (once a tick)

        void OnTicked(World w)
        {
            if (w == null) return;
            bool fresh = !ReferenceEquals(w, _w) || w.Epoch != _epoch || w.Tick < _tick || w.EventHead < _head;
            if (fresh) { _w = w; _epoch = w.Epoch; Forget(w); _head = w.EventHead; }
            _tick = w.Tick;
            if (!EggFeels.On || fresh) { Remember(w); return; }
            int from = Math.Max(_head, w.EventHead - World.EventCapacity);
            for (int k = from; k < w.EventHead; k++)
            {
                SimEvent e = w.Events[k % World.EventCapacity];
                if (e == null) continue;
                if ((e.Type == SimEventType.DeliverBiomass || e.Type == SimEventType.DeliverCorruption) && e.Value > 0) Fed(w, e);
                else if (e.Type == SimEventType.Hatch) Full(w);
            }
            Remember(w);
        }

        void Remember(World w)
        {
            _head = w.EventHead;
            _prevAzure = w.Match.Allegiance.Azure;
            _prevCrimson = w.Match.Allegiance.Crimson;
        }

        void Fed(World w, SimEvent e)
        {
            int a = e.A;
            bool actor = a >= 0 && a < w.ActorCount;
            TeamId team = e.B == 1 ? TeamId.Crimson : TeamId.Azure;   // SimResources: B = 0 Azure, 1 Crimson
            bool mine = actor && a == LocalSeat.Actor, pieces = actor && !Hidden(a, mine) && !ClassFunStreams;
            bool corrupt = e.Type == SimEventType.DeliverCorruption;
            float now = Time.time;
            // a load of two kinds is two events in one tick: one load
            for (int i = 0; i < _loads.Count; i++)
            {
                Load l = _loads[i];
                if (l.Actor != a || l.At != now || l.Sent > 0) continue;
                l.Units += e.Value;
                if (pieces) l.N = Math.Max(l.N, EggFeels.Pieces(l.Units, mine, Low));
                l.After = After(w, team);
                _loads[i] = l;
                return;
            }
            if (_loads.Count >= Loads) Land(w, 0, now);   // the oldest goes in at once: the egg answers every load
            double mineBefore = team == TeamId.Azure ? _prevAzure : _prevCrimson, theirsBefore = team == TeamId.Azure ? _prevCrimson : _prevAzure;
            _loads.Add(new Load
            {
                At = now, Id = _loadIds++, Actor = a, N = pieces ? EggFeels.Pieces(e.Value, mine, Low) : 0, Team = team, Mine = mine, Units = e.Value,
                Corrupt = corrupt, Bio = !corrupt && e.Bio.HasValue ? e.Bio.Value : BiomassType.Plant,
                Before = EggFeels.Share(mineBefore, theirsBefore), After = After(w, team),
            });
        }

        static float After(World w, TeamId team) =>
            team == TeamId.Azure ? EggFeels.Share(w.Match.Allegiance.Azure, w.Match.Allegiance.Crimson) : EggFeels.Share(w.Match.Allegiance.Crimson, w.Match.Allegiance.Azure);

        static bool Hidden(int a, bool mine) => !mine && FogOfWar.Hides(a);

        /// <summary>ClassFun on: it streams every load into the egg already, with its own notes for the feeder.</summary>
        static bool ClassFunStreams => ClassFun.On;

        static bool Low => QualitySettings.GetQualityLevel() <= FramePolicy.LevelLow;

        /// <summary>The moment it is full: the hatch. HatchMoment has its own story for it, so this is quiet then.</summary>
        void Full(World w)
        {
            if (HatchMoment.Now) return;
            SoundDirector.PlayCueAt("egg_full", w.Map.Shrine.X, w.Map.Shrine.Z, false, 1f, 1f);
            AddPulse(FxScene.EggColour(w.Kaiju.State), 1.4f, false, Time.time);
        }

        // ---- each frame

        void LateUpdate()
        {
            bool on = EggFeels.On;
            if (!on)
            {
                if (_wasOn) { _wasOn = false; Hide(); }
                return;
            }
            World w = _driver != null ? _driver.World : null;
            if (w == null || w.Map == null || !Build()) return;
            _wasOn = true;
            float now = Time.time;
            double left = SecondsLeft(w);
            bool whole = !w.Match.Hatched;

            Vector3 foot = SimSpace.ToWorld(w.Map.Shrine.X, GroundHeight.At(w.Map, w.Map.Shrine.X, w.Map.Shrine.Z) + KaijuMoments.RaisedTop(w.Map, w.Map.Shrine.X, w.Map.Shrine.Z), w.Map.Shrine.Z);
            Vector3 egg = foot + Vector3.up * (EggMiddle * (1f + _grownShown));
            Vector3 paving = PxProject.Point(w, w.Map.Shrine.X, w.Map.Shrine.Z, FxScene.EggPaving + 0.04f);

            for (int i = _loads.Count - 1; i >= 0; i--)
            {
                Load l = _loads[i];
                while (l.Sent < l.N && now >= l.At + l.Sent * EggFeels.PieceGap) { Send(w, l, now); l.Sent++; }
                _loads[i] = l;
                if (!l.Arrived && (l.N == 0 || now >= l.At + EggFeels.FlySeconds)) { Arrive(w, l, now, left); l.Arrived = true; _loads[i] = l; }
                if (l.N == 0 || now >= l.At + (l.N - 1) * EggFeels.PieceGap + EggFeels.FlySeconds) _loads.RemoveAt(i);
            }

            _grownShown = Mathf.MoveTowards(_grownShown, _grownTo, Time.deltaTime * EggFeels.Grows / EggFeels.GrowSeconds);
            EggFeels.Grown(_grownShown);

            _ground.Clear();
            _solid.Clear();
            _air.Clear();
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            Vector3 right = cam != null ? cam.transform.right : Vector3.right, up = cam != null ? cam.transform.up : Vector3.up;
            Fly(egg, now);
            if (whole) Glow(w, egg, paving, right, up, left);
            DrawPulses(egg, paving, right, up, now);
            Tally(w, paving, cam, now);
            Put(_ground, _groundR);
            Put(_solid, _solidR);
            Put(_air, _airR);
        }

        /// <summary>Seconds to the hatch as the hatch itself counts them (the presenter's button too); infinite while none is coming,
        /// NaN once it has hatched.</summary>
        static double SecondsLeft(World w) => w.Match.Hatched ? double.NaN : HatchMoment.Left(w, 0);

        /// <summary>How near the hatch is for the egg's growth and notes. While the egg is held (no hatch is coming) the match clock,
        /// short of the last part: it never sounds the last stretch then.</summary>
        float ProgressNow(World w, double left)
        {
            if (!double.IsInfinity(left)) return EggFeels.Progress(left, w.Config.HatchSeconds);
            return w.Config.HatchSeconds > 0 ? Mathf.Min(HeldGrowth, Mathf.Clamp01((float)(w.Match.Time / w.Config.HatchSeconds))) : 0f;
        }

        void Hide()
        {
            for (int i = 0; i < _pieces.Length; i++) _pieces[i].On = false;
            for (int i = 0; i < _pulses.Length; i++) _pulses[i].Strength = 0f;
            _loads.Clear();
            _grownTo = _grownShown = 0f;
            _tallyAt = -100f;
            EggFeels.Rest();
            if (!_built) return;
            _groundR.enabled = _solidR.enabled = _airR.enabled = false;
        }

        static void Put(FxMeshBuilder b, MeshRenderer r)
        {
            bool any = b.IndexCount > 0;
            if (any) b.Upload();
            if (r.enabled != any) r.enabled = any;
        }

        /// <summary>A load reaches the egg (its first piece, or at once without pieces): the push, the growth it keeps, the flash, the note.</summary>
        void Arrive(World w, in Load l, float now, double left)
        {
            float p = ProgressNow(w, left);
            float amp = EggFeels.Kick(l.Units, l.Mine) * (FeelGate.ReduceMotion ? 0.35f : 1f);
            EggFeels.Push(amp, now);
            _grownTo = Mathf.Max(_grownTo, EggFeels.Grows * p);
            AddPulse(CMTokens.Team(l.Team), EggFeels.Ring(l.Team).Strength, l.Mine, now);
            // every side's load ticks its side's part up round the egg, in the same ring (EggFeels.Ring)
            _tallyAt = now;
            _tallyFrom = l.Before;
            _tallyTo = l.After;
            _tallyTeam = l.Team;
            _tallyLoad = l.Id;
            bool near = EggFeels.Near(left);
            if (l.Mine && !near && ClassFunStreams) return;   // ClassFun's notes are his
            if (l.Mine && now - _lastOwnNote < 0.1f) return;     // never two of his own on top of each other
            if (l.Mine) _lastOwnNote = now;
            SoundDirector.PlayCueAt(near ? "egg_near" : "egg_grow", w.Map.Shrine.X, w.Map.Shrine.Z, l.Mine, l.Mine ? 1f : 0.45f, EggFeels.Note(p));
        }

        /// <summary>A load goes in now, without the rest of its pieces (the list is full).</summary>
        void Land(World w, int i, float now)
        {
            Load l = _loads[i];
            if (!l.Arrived) Arrive(w, l, now, SecondsLeft(w));
            _loads.RemoveAt(i);
        }

        void AddPulse(Color32 col, float strength, bool mine, float now)
        {
            // flashes of one side that come together are one, a little stronger
            for (int i = 0; i < _pulses.Length; i++)
            {
                ref Pulse q = ref _pulses[i];
                if (q.Strength > 0f && now - q.At < 0.08f && q.Col.r == col.r && q.Col.g == col.g && q.Col.b == col.b)
                {
                    q.Strength = Mathf.Min(1.5f, Mathf.Max(q.Strength, strength) + 0.1f);
                    q.Mine |= mine;
                    return;
                }
            }
            _pulses[_nextPulse] = new Pulse { At = now, Strength = strength, Col = col, Mine = mine };
            _nextPulse = (_nextPulse + 1) % _pulses.Length;
        }

        // ---- the pieces

        void Send(World w, in Load l, float now)
        {
            int most = Low ? EggFeels.PiecesMost / 2 : EggFeels.PiecesMost;
            for (int i = 0; i < most; i++)
            {
                if (_pieces[i].On) continue;
                ref Piece p = ref _pieces[i];
                p.On = true;
                p.At = now;
                p.From = PxProject.Actor(w, l.Actor, _driver.Alpha, HandHeight);
                p.Half = l.Mine ? 0.09f : 0.075f;
                p.Spin = 180f + 97f * ((i * 7 + l.Sent * 3) % 5);
                Colours(l, out p.Light, out p.Mid, out p.Dark);
                return;
            }
        }

        /// <summary>The colour of what he carried.</summary>
        static void Colours(in Load l, out Color32 light, out Color32 mid, out Color32 dark)
        {
            bool corrupt = l.Corrupt;
            BiomassType bio = l.Bio;
            if (corrupt) { light = new Color32(185, 120, 240, 255); mid = FxScene.CorruptionC; dark = new Color32(90, 35, 140, 255); return; }
            switch (bio)
            {
                case BiomassType.Meat: light = new Color32(236, 128, 108, 255); mid = new Color32(192, 82, 72, 255); dark = new Color32(128, 48, 48, 255); return;
                case BiomassType.Wood: light = new Color32(206, 156, 96, 255); mid = new Color32(152, 106, 62, 255); dark = new Color32(100, 70, 42, 255); return;
                case BiomassType.Water: light = new Color32(160, 216, 255, 255); mid = new Color32(92, 160, 230, 255); dark = new Color32(50, 110, 190, 255); return;
                default: light = FxScene.BiomassC; mid = new Color32(124, 190, 40, 255); dark = new Color32(72, 130, 30, 255); return;
            }
        }

        void Fly(Vector3 egg, float now)
        {
            Flying = 0;
            for (int i = 0; i < _pieces.Length; i++)
            {
                ref Piece p = ref _pieces[i];
                if (!p.On) continue;
                float t = (now - p.At) / EggFeels.FlySeconds;
                if (t >= 1f || t < 0f) { p.On = false; continue; }
                float ease = t * t * (3f - 2f * t);
                Vector3 at = Vector3.Lerp(p.From, egg, ease) + Vector3.up * (EggFeels.Arc * 4f * t * (1f - t));
                Quaternion turn = Quaternion.Euler(p.Spin * t, i * 67f + p.Spin * 0.7f * t, 40f * t);
                float half = p.Half * Mathf.Lerp(1.2f, 0.55f, t);
                _solid.Chunk(at, turn, new Vector3(half, half * 0.8f, half), 0.02f, p.Light, p.Mid, p.Dark, FxScene.Navy);
                Flying++;
            }
        }

        // ---- the light

        /// <summary>The egg's own light: the colour of the side it leans to, brighter the more it has grown. Nobody has fed it: none.
        /// HatchMoment's own light takes over in its last half minute.</summary>
        void Glow(World w, Vector3 egg, Vector3 paving, Vector3 right, Vector3 up, double left)
        {
            if (w.Match.Allegiance.Azure + w.Match.Allegiance.Crimson <= 0) return;
            if (HatchMoment.Now && left < HatchStory.StirFrom) return;
            KaijuState leans = HatchMoment.Leans(w);
            if (leans == KaijuState.Neutral) return;
            Color32 col = FxScene.EggColour(leans);
            float grown = Mathf.Clamp01(_grownShown / EggFeels.Grows), a = 0.1f + 0.26f * grown;
            const float tau = Mathf.PI * 2f;
            _air.Add = 255;
            _air.Ring(egg, right, up, 0f, 1.15f + 0.55f * grown, 0f, tau, 24, A(col, a), A(col, 0f));
            _air.Add = 0;
            _ground.Add = 255;
            _ground.Ring(paving, Vector3.right, Vector3.forward, 0f, 2.2f + 0.6f * grown, 0f, tau, 28, A(col, 0.4f * a), A(col, 0f));
            _ground.Add = 0;
        }

        /// <summary>Each load's flash in the feeder's colour: a soft halo that opens round the egg and a ring that runs out over the
        /// paving, with an ink edge so it reads on any ground. No white in it: a hit's flash is white and quick.</summary>
        void DrawPulses(Vector3 egg, Vector3 paving, Vector3 right, Vector3 up, float now)
        {
            const float tau = Mathf.PI * 2f;
            bool calm = FeelGate.ReduceFlashing;
            EggFeels.RingLook look = EggFeels.Ring(TeamId.Azure);   // the same for both sides; only the colour is the side's
            float seconds = look.Seconds * (calm ? 1.5f : 1f);
            for (int i = 0; i < _pulses.Length; i++)
            {
                ref Pulse q = ref _pulses[i];
                if (q.Strength <= 0f) continue;
                float t = (now - q.At) / seconds;
                if (t >= 1f || t < 0f) { q.Strength = 0f; continue; }
                float open = 1f - (1f - t) * (1f - t), fade = (1f - t) * (1f - t);
                float halo = look.Halo * Mathf.Min(1f, q.Strength) * (calm ? 0.5f : 1f) * fade;
                _air.Add = 255;
                _air.Ring(egg, right, up, 0f, 1.0f + 1.2f * open, 0f, tau, 24, A(q.Col, halo), A(q.Col, 0f));
                _air.Add = 0;
                float r = 1.2f + look.Reach * open, band = look.Band, ring = look.Bright * (1f - t);
                _ground.Ring(paving, Vector3.right, Vector3.forward, r - band - 0.06f, r + 0.06f, 0f, tau, Round, A(FxScene.Navy, 0.7f * ring));
                _ground.Ring(paving + Vector3.up * 0.005f, Vector3.right, Vector3.forward, r - band, r, 0f, tau, Round, A(q.Col, ring));
            }
        }

        /// <summary>The feeder's own beat, without a word: a ring round the egg that holds his side's part of what it was given, ticking
        /// up piece by piece from where it was to where his load took it, with a bright head at its end.</summary>
        void Tally(World w, Vector3 paving, UnityEngine.Camera cam, float now)
        {
            float age = now - _tallyAt;
            float tally = EggFeels.Ring(_tallyTeam).TallySeconds;
            if (age < 0f || age > tally) return;
            float shown = Mathf.Clamp01(age / 0.12f) * (1f - Mathf.Clamp01((age - (tally - 0.4f)) / 0.4f));
            if (shown <= 0f) return;
            int n = 1;
            for (int i = 0; i < _loads.Count; i++) if (_loads[i].Id == _tallyLoad) n = Math.Max(1, _loads[i].N);
            // it ticks: one step a piece as they land, in the time the stream takes
            float stream = Mathf.Max(0.001f, (n - 1) * EggFeels.PieceGap + 0.25f);
            int step = Mathf.Min(n, 1 + (int)(age / stream * n));
            float share = Mathf.Lerp(_tallyFrom, _tallyTo, step / (float)n);
            // from the top of the picture, clockwise as seen from above
            Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up) : Vector3.forward;
            if (fwd.sqrMagnitude < 1e-4f && cam != null) fwd = Vector3.ProjectOnPlane(cam.transform.up, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            float top = Mathf.Atan2(fwd.z, fwd.x), tau = Mathf.PI * 2f;
            Color32 team = CMTokens.Team(_tallyTeam);
            _ground.Ring(paving, Vector3.right, Vector3.forward, TallyIn - 0.05f, TallyOut + 0.05f, 0f, tau, Round, A(FxScene.Navy, 0.72f * shown));
            if (share <= 0.002f) return;
            Vector3 over = paving + Vector3.up * 0.006f;
            int seg = Mathf.Max(2, Mathf.CeilToInt(Round * share));
            _ground.Ring(over, Vector3.right, Vector3.forward, TallyIn, TallyOut, top - tau * share, top, seg, A(team, shown));
            float head = Mathf.Min(0.12f, tau * share);
            _ground.Add = 255;
            _ground.Ring(over + Vector3.up * 0.002f, Vector3.right, Vector3.forward, TallyIn - 0.03f, TallyOut + 0.03f, top - tau * share, top - tau * share + head, 3,
                A(team, 0.9f * shown * (1f - Mathf.Clamp01(age / tally) * 0.5f)));
            _ground.Add = 0;
        }

        static Color32 A(Color32 c, float a)
        {
            c.a = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
            return c;
        }
    }
}
