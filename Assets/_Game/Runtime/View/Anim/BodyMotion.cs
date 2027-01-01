using System;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using UnityEngine;

namespace CriticalMass.Runtime.View.Anim
{
    /// <summary>How one class carries its weight (view only). Every number is a look: no speed or timing of the game is here.</summary>
    public sealed class BodyFeel
    {
        /// <summary>Degrees of lean per u/s the body is ahead of its own recent speed, and the most it leans.</summary>
        public float Lean = 5.8f, MaxLean = 9f;
        /// <summary>The lean's spring: how quick it is (1/s) and how much it swings past and settles (1 = not at all).</summary>
        public float Quick = 18f, Damp = 0.45f;
        /// <summary>How far the hips sink as he pushes off, brakes or turns hard, and as he stands on guard (u).</summary>
        public float Sink = 0.035f, GuardSink = 0.05f;
        /// <summary>Standing: the side-to-side weight shift (u) and its period (s); breaths per second and their size (degrees).</summary>
        public float Sway = 0.022f, SwayEvery = 5.5f, Breath = 0.28f, BreathDeg = 1.1f;
        /// <summary>One step on the spot (s), and how far a glance turns his head (degrees).</summary>
        public float Step = 0.13f, Glance = 38f;
        /// <summary>How much hanging things (hair, beard, cloth, pouches, pack) swing: 1 = the plain amount.</summary>
        public float Cloth = 1f;

        static readonly BodyFeel
            // Warrior: armour. Slow to tip, sinks into his stance, hardly sways.
            Warrior = new BodyFeel { Lean = 5.6f, MaxLean = 8f, Quick = 17f, Damp = 0.5f, Sink = 0.04f, GuardSink = 0.065f, Sway = 0.016f, SwayEvery = 6.5f, Breath = 0.24f, BreathDeg = 1.0f, Step = 0.14f, Glance = 32f, Cloth = 0.9f },
            // Farmer: long and loose. Leans the most, swings past, sways.
            Farmer = new BodyFeel { Lean = 6.8f, MaxLean = 10f, Quick = 17f, Damp = 0.34f, Sink = 0.03f, GuardSink = 0.04f, Sway = 0.03f, SwayEvery = 5f, Breath = 0.26f, BreathDeg = 1.3f, Step = 0.13f, Glance = 46f, Cloth = 1.1f },
            // Miner: short and stocky. Low, firm, quick feet.
            Miner = new BodyFeel { Lean = 5.6f, MaxLean = 8.5f, Quick = 21f, Damp = 0.45f, Sink = 0.045f, GuardSink = 0.055f, Sway = 0.018f, SwayEvery = 5.8f, Breath = 0.3f, BreathDeg = 1.2f, Step = 0.12f, Glance = 36f, Cloth = 1.1f },
            // Demolitions: restless. The quickest spring, short breaths, looks about the most.
            Demolitions = new BodyFeel { Lean = 6.6f, MaxLean = 9.5f, Quick = 23f, Damp = 0.36f, Sink = 0.035f, GuardSink = 0.045f, Sway = 0.024f, SwayEvery = 3.6f, Breath = 0.38f, BreathDeg = 1.0f, Step = 0.11f, Glance = 52f, Cloth = 1f },
            // Builder: big and steady. The slowest, one swing and he stands.
            Builder = new BodyFeel { Lean = 5.2f, MaxLean = 7.5f, Quick = 16f, Damp = 0.52f, Sink = 0.045f, GuardSink = 0.05f, Sway = 0.02f, SwayEvery = 7f, Breath = 0.22f, BreathDeg = 1.3f, Step = 0.14f, Glance = 30f, Cloth = 0.9f },
            // Healer: light and upright. Small lean, soft settle, cloth does the talking.
            Healer = new BodyFeel { Lean = 5.2f, MaxLean = 7.5f, Quick = 19f, Damp = 0.42f, Sink = 0.022f, GuardSink = 0.03f, Sway = 0.022f, SwayEvery = 5f, Breath = 0.27f, BreathDeg = 1.0f, Step = 0.12f, Glance = 40f, Cloth = 1.25f };

        public static BodyFeel Of(ClassId c)
        {
            switch (c)
            {
                case ClassId.Warrior: return Warrior;
                case ClassId.Farmer: return Farmer;
                case ClassId.Miner: return Miner;
                case ClassId.Demolitions: return Demolitions;
                case ClassId.Builder: return Builder;
                default: return Healer;
            }
        }
    }

    /// <summary>
    /// The weight of a fighter, on top of his clips. View only, one per ActorAnimator; it reads what is drawn and never delays it.
    /// <para>The clips say what the legs and arms do; nothing said where the weight is. So he started and stopped like a figure
    /// on a rail, turned on the spot with both feet skating, hopped up a step in one frame and stood like a post. Here:</para>
    /// <para>1. Lean: the whole body tips toward where its speed is going (start, stop, turn, sideways and back alike) on a
    /// spring that swings past a little and settles. 2. Feet: standing, each foot keeps its place on the ground and steps
    /// home, one after the other, when the body has turned or moved too far from it. 3. Hips: they sink on a push, a
    /// landing and on guard, sway over one leg and then the other, and come round a moment after the chest in a turn.
    /// 4. Chest and head: breath, a glance, and eyes on the nearest enemy. 5. Ground: a step in the floor is taken over a few
    /// frames and each foot finds its own height. 6. Hanging things swing after the body.</para>
    /// <para>The pure parts (Lean, StepFoot, StepRise, Swing) are static and tested without a model.</para>
    /// </summary>
    public sealed class BodyMotion
    {
        /// <summary>For comparing in tests and captures; the game leaves it on.</summary>
        public static bool On = true;

        /// <summary>He stands below StandSpeed and walks again above LeaveSpeed (u/s, drawn).</summary>
        public const float StandSpeed = 0.35f, LeaveSpeed = 0.6f;
        /// <summary>The body's own recent speed: the quick and the slow average whose difference is the lean (s).</summary>
        public const float QuickTau = 0.02f, SlowTau = 0.06f;
        /// <summary>A standing foot steps home when it is this far (u) or this much turned (degrees) from there; while he turns fast the smaller angle counts.</summary>
        public const float StepAway = 0.13f, StepTurn = 32f, StepTurnFast = 12f, FastTurn = 240f;
        /// <summary>The second foot may leave the ground when the first is this far through its step.</summary>
        public const float Overlap = 0.45f;
        /// <summary>After a fast turn the feet keep its quick steps and its small angle this long, until both point his way (s).</summary>
        public const float QuickFor = 0.2f;
        /// <summary>In a fast turn: the most a standing foot may point away from where the body does (degrees). Turned further, it pivots on its
        /// ball along with him: the toes keep their place, so nothing slides, and whoever aims left points left at once.</summary>
        public const float MostTwist = 20f;
        public const float StepHeight = 0.07f;
        /// <summary>The height a floor step is smoothed over (s), and the tallest one that is a step and not a fall or a lift (u).</summary>
        public const float RiseTau = 0.06f, MaxRise = 0.3f;
        /// <summary>An enemy this near (u) is watched; this near he is on guard.</summary>
        public const float WatchRange = 9f, GuardRange = 6.5f;
        /// <summary>He watches whom he faces: an enemy further to the side than WatchFull (degrees) turns the head less, one past WatchNone
        /// not at all. Where he aims comes first, and the head never looks back the way he turned from.</summary>
        public const float WatchFull = 50f, WatchNone = 90f, WatchMost = 50f;
        /// <summary>Having turned or struck he looks where he aims for this long before he glances about again (s).</summary>
        public const float GlanceAfter = 1.2f;
        const float MaxFrame = 0.1f, SubStep = 1f / 120f;

        // ---- lean
        Vector2 _quick, _slow, _lean, _leanV;
        Vector3 _last;
        bool _has;
        public Vector2 LeanDeg => _lean;

        // ---- ground
        float _rise;
        /// <summary>What is added to the drawn height this frame (u).</summary>
        public float Rise => _rise;

        // ---- hips
        float _sink, _sinkV, _hipLag, _prevYaw, _swinging, _carry, _hipsY, _free = 1f;
        bool _landed, _skipped;
        bool _hasYaw;

        // ---- feet
        public struct Foot
        {
            public Vector2 At, From, Drawn;
            public float Yaw, FromYaw, T, Height, FromHeight, Ground;
            public bool Stepping, Has;
            public Vector2 Off;
            public float OffYaw, OffUp;
        }
        Foot _l, _r;
        bool _standing;
        float _quickFor, _restL, _restR;
        bool _restKnown;
        /// <summary>How much of a walk or run the clips still show, 0..1 (EaseMove). The animator says it before Apply.</summary>
        public float Walking;
        double _stood, _nextShift;
        int _shifts;
        Vector2 _stanceL, _stanceR;
        public bool Standing => _standing;
        public Vector2 ToeAt(int foot) => foot == 0 ? _l.Drawn : _r.Drawn;
        public bool HasToes => _l.Has && _r.Has;
        public float GroundUnder(int foot) => foot == 0 ? _l.Ground : _r.Ground;

        // ---- chest and head
        float _look, _lookV, _guard, _still, _calm;
        float _threatYaw;
        bool _threat, _near;
        double _clock;
        public float Guard => _guard;
        public float LookDeg => _look;

        // ---- hanging things
        static readonly string[] HangNames =
        {
            "Pouch.L", "Pouch.R", "Pack", "BeardTip", "BeardEnd", "BeardSide.L", "BeardSide.R", "Scarf1", "Scarf2", "Scarf3", "TabF1", "TabF2",
            "TabB1", "TabB2", "ApronF1.L", "ApronF2.L", "ApronF1.R", "ApronF2.R", "ApronB1", "ApronB2", "SkB1", "SkB2", "SkF1.L", "SkF2.L",
            "SkF1.R", "SkF2.R", "Wing.L", "Wing.R",
        };
        // A pouch on a strap swings more than a pack on two; the second link of a cloth goes on from the first.
        static readonly float[] HangShare =
        {
            0.8f, 0.8f, 0.25f, 0.5f, 0.6f, 0.4f, 0.4f, 0.6f, 0.7f, 0.8f, 0.7f, 0.8f,
            0.7f, 0.8f, 0.5f, 0.6f, 0.5f, 0.6f, 0.5f, 0.6f, 0.6f, 0.7f, 0.5f, 0.6f,
            0.5f, 0.6f, 0.35f, 0.35f,
        };
        public const float SwingQuick = 11f, SwingDamp = 0.28f, SwingPerAccel = 0.42f, MaxSwing = 20f;
        Vector2 _swing, _swingV;
        ModelView _for;
        readonly Transform[] _hang = new Transform[HangNames.Length];
        Transform _hips, _spine, _chest, _head;
        readonly Transform[] _leg = new Transform[8];
        // What was there before this class wrote: a bone no clip moves must not add up frame after frame.
        readonly Quaternion[] _clean = new Quaternion[HangNames.Length + 3], _wrote = new Quaternion[HangNames.Length + 3];

        public void Reset()
        {
            _has = _hasYaw = _standing = false;
            _quick = _slow = _lean = _leanV = _swing = _swingV = Vector2.zero;
            _rise = _sink = _sinkV = _hipLag = _look = _lookV = _guard = _still = _calm = _quickFor = _swinging = 0f;
            _l = _r = default;
            _stanceL = _stanceR = Vector2.zero;
            _stood = 0;
        }

        // ------------------------------------------------------------------ pure parts

        /// <summary>
        /// How much of the walking pose shows: it follows the speed, but takes UpSeconds to come and DownSeconds to go, so the
        /// legs grow out of the stand and back into it (they used to change in two frames, 40 to 110 degrees of thigh each).
        /// The body itself moves at once; only the pose eases.
        /// turning: he stops and turns fast; then a fading side step would hold hips and feet off the way he aims, so it goes sooner.
        /// </summary>
        public static float EaseMove(float shown, float want, double dt, bool turning = false) =>
            want > shown ? Mathf.Min(want, shown + (float)dt / UpSeconds) : Mathf.Max(want, shown - (float)dt / (turning ? DownTurning : DownSeconds));
        public const float UpSeconds = 0.1f, DownSeconds = 0.14f, DownTurning = 0.07f;
        /// <summary>He is in a fast turn on the spot, or has just been.</summary>
        public bool Turning => _standing && _quickFor > 0f;

        /// <summary>One damped spring toward target, in small fixed pieces so every frame rate gives the same swing.</summary>
        public static void Swing(ref Vector2 x, ref Vector2 v, Vector2 target, float omega, float zeta, float dt)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(dt / SubStep));
            float h = dt / n;
            for (int i = 0; i < n; i++)
            {
                v += (omega * omega * (target - x) - 2f * zeta * omega * v) * h;
                x += v * h;
            }
        }

        /// <summary>The lean wanted for a body whose speed is now `quick` and was lately `slow` (degrees, toward the change).</summary>
        public static Vector2 WantedLean(Vector2 quick, Vector2 slow, BodyFeel f)
        {
            Vector2 d = (quick - slow) * f.Lean;
            float n = d.magnitude;
            return n > f.MaxLean ? d * (f.MaxLean / n) : d;
        }

        /// <summary>A step in the floor: the drawn height starts where it was and catches up over RiseTau.</summary>
        public static float StepRise(float rise, float moved, bool grounded, float dt)
        {
            if (grounded && Mathf.Abs(moved) < MaxRise) rise -= moved;
            rise = Mathf.Clamp(rise, -MaxRise, MaxRise);
            return rise * Mathf.Exp(-Mathf.Max(0f, dt) / RiseTau);
        }

        /// <summary>
        /// One standing foot over dt (pure). home, homeYaw: where the clip wants it on the ground; otherBusy: the other foot is
        /// early in its own step. It stays At until it is too far off, then goes home in `seconds`, chasing a home that
        /// still moves. Height: how far it is off the ground.
        /// </summary>
        public static void StepFoot(ref Foot f, Vector2 home, float homeYaw, bool otherBusy, bool force, float turnLimit, float seconds, float dt)
        {
            if (!f.Stepping)
            {
                float turned = Mathf.Abs(Mathf.DeltaAngle(f.Yaw, homeYaw));
                if (!otherBusy && (force || (home - f.At).sqrMagnitude > StepAway * StepAway || turned > turnLimit)) BeginStep(ref f);
                else { f.Height = 0f; return; }
            }
            f.T = Mathf.Min(1f, f.T + dt / Mathf.Max(0.02f, seconds));
            float k = f.T * f.T * (3f - 2f * f.T);
            f.At = Vector2.Lerp(f.From, home, k);
            f.Yaw = f.FromYaw + Mathf.DeltaAngle(f.FromYaw, homeYaw) * k;
            f.Height = f.FromHeight * (1f - k) + StepHeight * 4f * f.T * (1f - f.T);
            if (f.T < 1f) return;
            f.Stepping = false;
            f.Height = 0f;
        }

        /// <summary>A standing foot turned too far from the body comes round on its ball (pure).</summary>
        public static void Pivot(ref Foot f, float homeYaw)
        {
            float over = Mathf.DeltaAngle(homeYaw, f.Yaw);
            if (Mathf.Abs(over) <= MostTwist) return;
            float by = Mathf.Sign(over) * MostTwist - over;
            f.Yaw += by;
            f.FromYaw += by;   // a foot already on its way goes on from there
        }

        /// <summary>How much of an enemy `off` degrees from where he faces his head follows, in degrees (pure).</summary>
        public static float WatchTurn(float off)
        {
            float a = Mathf.Abs(off);
            return Mathf.Clamp(off, -WatchMost, WatchMost) * Mathf.Clamp01((WatchNone - a) / (WatchNone - WatchFull));
        }

        static void BeginStep(ref Foot f)
        {
            f.Stepping = true;
            f.T = 0f;
            f.From = f.At;
            f.FromYaw = f.Yaw;
            f.FromHeight = f.Height;
        }

        // ------------------------------------------------------------------ before the clips are written

        /// <summary>
        /// One view update, before the model is turned. at: the drawn sim point (Unity); grounded: on his feet, not in the air;
        /// hit: 0..1, how much a blow is moving him right now (its own lean shows that).
        /// </summary>
        public void Step(BodyFeel f, Vector3 at, double yaw, bool grounded, float hit, float dt)
        {
            if (!_has) { _last = at; _has = true; }
            Vector3 d = at - _last;
            _last = at;
            if (dt <= 0f) return;
            dt = Mathf.Min(dt, MaxFrame);
            Vector2 v = new Vector2(d.x, d.z) / dt;
            if (v.sqrMagnitude > 30f * 30f) { float y = at.y; Reset(); _last = new Vector3(at.x, y, at.z); _has = true; return; }
            _clock += dt;
            _rise = StepRise(_rise, d.y, grounded, dt);
            Vector2 before = _quick;
            _quick += (v - _quick) * (1f - Mathf.Exp(-dt / QuickTau));
            _slow += (v - _slow) * (1f - Mathf.Exp(-dt / SlowTau));
            Vector2 want = grounded ? WantedLean(_quick, _slow, f) * (1f - 0.8f * Mathf.Clamp01(hit)) : Vector2.zero;
            Swing(ref _lean, ref _leanV, want, f.Quick, f.Damp, dt);
            if (_lean.magnitude > f.MaxLean * 1.15f) _lean = _lean.normalized * (f.MaxLean * 1.15f);

            // Hanging things trail the change of speed and swing out after it.
            Vector2 acc = Vector2.ClampMagnitude((_quick - before) / dt, 45f);
            Swing(ref _swing, ref _swingV, -acc * (SwingPerAccel * f.Cloth), SwingQuick, SwingDamp, dt);
            _swing = Vector2.ClampMagnitude(_swing, MaxSwing);

            float speed = v.magnitude;
            bool stand = grounded && (_standing ? speed < LeaveSpeed : speed < StandSpeed);
            if (stand && !_standing) { _stood = 0; _nextShift = 2.5 + 3 * Hash(_shifts); }
            _standing = stand;
            if (stand) _stood += dt;
        }

        /// <summary>The lean as a turn of the whole model about its feet.</summary>
        public Quaternion LeanRotation()
        {
            float n = _lean.magnitude;
            return n < 0.01f ? Quaternion.identity : Quaternion.AngleAxis(n, new Vector3(_lean.y / n, 0f, -_lean.x / n));
        }

        /// <summary>How far a swing at nothing tips the whole model this frame (up to 9 degrees forward about his feet). Set before Apply, which
        /// makes it a bend in the hips: hips and feet stay where the run or the stand has them. They used to go along, so the pushing
        /// foot of a runner came up with the swing and the toes of a standing one went 0.026 u into the ground.</summary>
        public Quaternion Strike = Quaternion.identity;

        /// <summary>Something pushes him: his body tips that way (degrees a second) and the spring of the lean brings him back.</summary>
        public void Push(Vector2 degPerSecond) => _leanV += degPerSecond;

        /// <summary>He lands from a jump: the knees take it (speed down, u/s).</summary>
        public void Land(float heavy) { _sinkV -= 1.5f * heavy; _landed = true; }

        /// <summary>This frame is not his to place (down, sliding, on a ladder, far away): the next stand starts afresh.</summary>
        public void Skip()
        {
            _l.Has = _r.Has = _stoodFeet = _hasYaw = _landed = false;
            _skipped = true;
            _l.Off = _r.Off = Vector2.zero;
            _l.OffYaw = _r.OffYaw = _l.OffUp = _r.OffUp = _carry = _hipLag = 0f;
        }

        /// <summary>The nearest enemy, as a yaw (degrees), or none.</summary>
        public void Watch(bool threat, bool near, float yaw) { _threat = threat; _near = threat && near; if (threat) _threatYaw = yaw; }
        /// <summary>Whom he watches was on guard distance last time (the distance to leave it is a little longer).</summary>
        public bool Near => _near;

        /// <summary>
        /// He sets off: which foot swings first (0 left, 1 right): the one further behind on the way he goes, so the other
        /// pushes. -1 when he has not been standing.
        /// </summary>
        public int FirstFoot(Vector2 way)
        {
            if (!HasToes || way.sqrMagnitude < 1e-6f) return -1;
            return Vector2.Dot(_l.Drawn - _r.Drawn, way) <= 0f ? 0 : 1;
        }

        /// <summary>
        /// Where in the stride he sets off, cycles after the pushing foot's mid-stance. Measured over the whole stride on the
        /// six fighters: here the feet slide least and no joint jumps (ahead and back: later in the push; sideways: before it).
        /// </summary>
        public static double StartPhase(Vector2 way, double yaw)
        {
            double off = Locomotion.Wrap180(Math.Atan2(way.x, way.y) * 180.0 / Math.PI - yaw);
            return Math.Abs(Math.Abs(off) - 90) < 45 ? -0.2 : 0.2;
        }

        // ------------------------------------------------------------------ after the clips are written

        void Bind(ModelView m)
        {
            if (ReferenceEquals(_for, m)) return;
            _for = m;
            _restKnown = false;
            _l.Has = _r.Has = _stoodFeet = false;   // another body: its feet are not where the last one's were
            _hips = m.Bone("hips"); _spine = m.Bone("spine"); _chest = m.Bone("chest"); _head = m.Bone("head");
            for (int s = 0; s < 2; s++)
            {
                string e = s == 0 ? ".l" : ".r";
                _leg[s * 4] = m.Bone("upperleg" + e); _leg[s * 4 + 1] = m.Bone("lowerleg" + e);
                _leg[s * 4 + 2] = m.Bone("foot" + e); _leg[s * 4 + 3] = m.Bone("toes" + e);
            }
            for (int k = 0; k < HangNames.Length; k++) _hang[k] = m.Bone(HangNames[k]);
            for (int k = 0; k < _wrote.Length; k++) _wrote[k] = new Quaternion(9f, 9f, 9f, 9f);
        }

        Quaternion Clean(int slot, Transform t)
        {
            Quaternion now = t.localRotation;
            Quaternion w = _wrote[slot];
            if (now.x != w.x || now.y != w.y || now.z != w.z || now.w != w.w) _clean[slot] = now;
            return _clean[slot];
        }

        void Turn(int slot, Transform t, Quaternion by)
        {
            if (t == null) return;
            t.localRotation = Clean(slot, t);
            t.rotation = by * t.rotation;
            _wrote[slot] = t.localRotation;
        }

        /// <summary>
        /// The pose of this frame. legs: 0..1, how much the legs are his to place (0 in a swing that commits them, a fall, a
        /// climb); settled: 0..1, how much of the pose is plain standing or walking (not a landing,
        /// gathering, a stagger); upper: 0..1, how free chest and head are
        /// (0 in a swing); groundL, groundR: the floor under each foot relative to the model's own height.
        /// </summary>
        public void Apply(ModelView m, BodyFeel f, double yaw, float legs, float settled, float upper, float groundL, float groundR, int id, float dt)
        {
            Bind(m);
            _skipped = false;
            if (_hips == null || _spine == null || _chest == null || _head == null) return;
            for (int k = 0; k < 8; k++) if (_leg[k] == null) return;
            dt = Mathf.Min(Mathf.Max(0f, dt), MaxFrame);
            Transform root = m.Transform;
            Vector3 origin = root.position;
            Quaternion unlean = Quaternion.Inverse(LeanRotation() * Strike);
            float y = (float)yaw;
            float yawRate = _hasYaw && dt > 0f ? Mathf.DeltaAngle(_prevYaw, y) / dt : 0f;
            // The ankles and toes as the clip has them, upright: the lean and the tip of a swing are the body's, the feet stay flat on the floor.
            Vector3 toeL = origin + unlean * (_leg[3].position - origin), toeR = origin + unlean * (_leg[7].position - origin);
            Quaternion footL = unlean * _leg[2].rotation, footR = unlean * _leg[6].rotation;
            Vector3 ankleL = origin + unlean * (_leg[2].position - origin), ankleR = origin + unlean * (_leg[6].position - origin);

            bool stand = _standing && legs > 0.5f && settled > 0.5f;
            _still += ((stand ? 1f : 0f) - _still) * (1f - Mathf.Exp(-dt / 0.12f));
            bool guard = _near && _standing;
            _guard += ((guard ? 1f : 0f) - _guard) * (1f - Mathf.Exp(-dt / 0.18f));

            // ---- hips
            float push = Mathf.Clamp01(_lean.magnitude / Mathf.Max(1f, f.MaxLean));
            float bob = _guard * 0.008f * Mathf.Sin((float)(_clock * 2 * Math.PI * 1.35) + id);
            float wantSink = -(f.Sink * push + f.GuardSink * _guard * _still) + bob * _still + Mathf.Min(0f, Mathf.Min(groundL, groundR)) * 0.7f * legs;
            {
                Vector2 x = new Vector2(_sink, 0f), v = new Vector2(_sinkV, 0f);
                Swing(ref x, ref v, new Vector2(wantSink, 0f), 20f, 0.75f, dt);
                _sink = Mathf.Clamp(x.x, -0.2f, 0.05f); _sinkV = v.x;
            }
            float beat = (float)(_clock * 2 * Math.PI / f.SwayEvery) + id * 1.3f;
            float side = f.Sway * _still * (1f - 0.5f * _guard) * (0.75f * Mathf.Sin(beat) + 0.25f * Mathf.Sin(beat * 2.3f + 1f));
            Quaternion face = Quaternion.Euler(0f, y, 0f);
            // Touching down, the landing clip starts a hand lower than the flight ended: the hips come down to it, they do not jump.
            float hipsUp = _hips.position.y - origin.y;
            if (_landed) { _carry = Mathf.Clamp(_hipsY - hipsUp, 0f, 0.3f); _landed = false; }
            else _carry *= Mathf.Exp(-dt / 0.05f);
            _hipsY = hipsUp + _carry;
            Vector3 shift = face * new Vector3(side, _sink + _carry, 0f);
            Vector3 hipsAt = _hips.position - origin;
            shift += LeanRotation() * (unlean * hipsAt) - hipsAt;

            // In a turn on the spot the chest and head come first and the hips follow.
            if (_hasYaw) _hipLag = Mathf.Clamp(_hipLag - Mathf.DeltaAngle(_prevYaw, y) * _still, -24f, 24f);
            _hipLag *= Mathf.Exp(-dt / 0.05f);
            _prevYaw = y;
            _hasYaw = true;

            // ---- feet: where each wants to be, then where it is kept
            float yawL = ToeYaw(ankleL, toeL, y), yawR = ToeYaw(ankleR, toeR, y);
            Vector2 homeL = Flat(toeL), homeR = Flat(toeR);
            if (stand)
            {
                // On guard he stands wider, one foot back; at rest he moves a foot now and then.
                Vector2 wide = Flat(face * new Vector3(0.035f, 0f, 0.05f));
                bool shiftNow = false;
                if (_stood > _nextShift && _guard < 0.2f)
                {
                    _shifts++;
                    _nextShift = _stood + 4 + 5 * Hash(_shifts + id * 31);
                    float a = (float)(Hash(_shifts * 7 + id) * 2 * Math.PI);
                    Vector2 by = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 0.045f;
                    if ((_shifts & 1) == 0) _stanceL = by; else _stanceR = by;
                    shiftNow = true;
                }
                homeL += _stanceL - wide * _guard;
                homeR += _stanceR + wide * _guard;
                // A side step fading out still has the hips and toes 60 degrees round: the feet go where they will stand, not along with it.
                if (Walking <= 0f && settled > 0.99f && legs > 0.99f) { _restL = Mathf.DeltaAngle(y, yawL); _restR = Mathf.DeltaAngle(y, yawR); _restKnown = true; }
                float standL = _restKnown ? y + _restL : yawL, standR = _restKnown ? y + _restR : yawR;
                // Both steps of one fast turn are quick, also when the body is round already.
                _quickFor = Mathf.Abs(yawRate) > FastTurn ? QuickFor : _quickFor - dt;
                float limit = _quickFor > 0f ? StepTurnFast : StepTurn;
                float pace = f.Step * (_quickFor > 0f || _l.Stepping && _r.Stepping ? 0.7f : 1f);
                Begin(ref _l, toeL, yawL);
                Begin(ref _r, toeR, yawR);
                bool busyL = _l.Stepping && _l.T < Overlap, busyR = _r.Stepping && _r.T < Overlap;
                bool guardStep = _guard > 0.5f && _still > 0.5f;
                // The foot further off goes first.
                bool leftFirst = Off(_l, homeL, standL) >= Off(_r, homeR, standR);
                bool fixL = shiftNow && (_shifts & 1) == 0 || guardStep && (homeL - _l.At).sqrMagnitude > 0.045f * 0.045f;
                bool fixR = shiftNow && (_shifts & 1) != 0 || guardStep && (homeR - _r.At).sqrMagnitude > 0.045f * 0.045f;
                if (leftFirst)
                {
                    StepFoot(ref _l, homeL, standL, busyR, fixL, limit, pace, dt);
                    StepFoot(ref _r, homeR, standR, _l.Stepping && _l.T < Overlap, fixR, limit, pace, dt);
                }
                else
                {
                    StepFoot(ref _r, homeR, standR, busyL, fixR, limit, pace, dt);
                    StepFoot(ref _l, homeL, standL, _r.Stepping && _r.T < Overlap, fixL, limit, pace, dt);
                }
                if (_quickFor > 0f) { Pivot(ref _l, standL); Pivot(ref _r, standR); }
                Hold(ref _l, toeL, yawL);
                Hold(ref _r, toeR, yawR);
            }
            else
            {
                float gone = Mathf.Exp(-dt / FootRelease);
                Release(ref _l, gone);
                Release(ref _r, gone);
                _stanceL *= gone;
                _stanceR *= gone;
            }
            float reach = 1f - Mathf.Exp(-dt / 0.035f);
            _l.Ground += (Mathf.Clamp(groundL, -MaxRise, MaxRise) * legs - _l.Ground) * reach;
            _r.Ground += (Mathf.Clamp(groundR, -MaxRise, MaxRise) * legs - _r.Ground) * reach;

            // ---- write: hips, then the legs back to their feet, then the chest and head
            Quaternion hipTurn = Quaternion.AngleAxis(_hipLag, Vector3.up) * Quaternion.AngleAxis(-side * 110f, face * Vector3.forward);
            _hips.position += shift;
            _hips.rotation = hipTurn * _hips.rotation;
            _swinging += ((stand || legs <= 0.5f || settled < 0.5f ? 0f : 1f) - _swinging) * (1f - Mathf.Exp(-dt / 0.05f));
            PlaceLeg(0, toeL, footL, _l);
            PlaceLeg(4, toeR, footR, _r);

            _free += (Mathf.Clamp01(upper) - _free) * (1f - Mathf.Exp(-dt / 0.04f));
            float breath = Mathf.Sin((float)(_clock * 2 * Math.PI * f.Breath * (1 + 0.5 * _guard)) + id * 1.7f) * f.BreathDeg * (0.35f + 0.65f * _still) * _free;
            Glance(f, y, yawRate, upper, id, dt);
            Vector3 right = face * Vector3.right;
            int s0 = HangNames.Length;
            // The chest stays where the clip has it, on the aim, whatever the hips do; breath and guard tip it. A look is the head's alone:
            // turned by a glance, the chest carried the weapon a hand's width off the aim.
            Turn(s0, _spine, Quaternion.Inverse(hipTurn) * Quaternion.AngleAxis(-breath * 0.5f + 3f * _guard * _still * _free, right));
            Turn(s0 + 1, _chest, Quaternion.AngleAxis(-breath, right));
            Turn(s0 + 2, _head, Quaternion.AngleAxis(_look * _free * 0.72f, Vector3.up) * Quaternion.AngleAxis(breath * 0.9f - 3f * _guard * _still * _free, right));

            // ---- hanging things: bottoms trail the change of speed
            float sw = _swing.magnitude;
            if (sw > 0.05f)
            {
                Vector3 axis = new Vector3(-_swing.y / sw, 0f, _swing.x / sw);
                for (int k = 0; k < _hang.Length; k++) Turn(k, _hang[k], Quaternion.AngleAxis(sw * HangShare[k], axis));
            }

            _stoodFeet = stand;
        }

        /// <summary>After the last leg writer of the frame: remembers where the toes really are, for the next stand, step or start.</summary>
        public void After()
        {
            if (_skipped || _for == null || _leg[3] == null || _leg[7] == null) return;
            Keep(ref _l, 3);
            Keep(ref _r, 7);
        }

        public const float FootRelease = 0.045f;

        void Glance(BodyFeel f, float yaw, float yawRate, float upper, int id, float dt)
        {
            float want;
            _calm = Mathf.Abs(yawRate) > 60f || upper < 0.5f ? 0f : _calm + dt;
            if (_threat) want = WatchTurn(Mathf.DeltaAngle(yaw, _threatYaw)) * (0.45f + 0.55f * _still);
            else
            {
                // At rest: about one glance in four seconds, left or right, held for a good second.
                double slot = _clock / 1.3 + id * 0.61;
                int n = (int)Math.Floor(slot);
                double pick = Hash(n * 13 + id * 7);
                want = pick < 0.34 && _calm > GlanceAfter ? f.Glance * _still * (Hash(n * 5 + id) < 0.5 ? -1f : 1f) * (float)(0.6 + 0.4 * Hash(n + 3)) : 0f;
            }
            // Turning, the head goes ahead of the body.
            want += Mathf.Clamp(yawRate * 0.02f, -14f, 14f);
            Vector2 x = new Vector2(_look, 0f), v = new Vector2(_lookV, 0f);
            Swing(ref x, ref v, new Vector2(Mathf.Clamp(want, -75f, 75f) * upper, 0f), 13f, 0.85f, dt);
            _look = x.x; _lookV = v.x;
        }

        static float Off(in Foot f, Vector2 home, float yaw) => (home - f.At).magnitude + Mathf.Abs(Mathf.DeltaAngle(f.Yaw, yaw)) * 0.006f;

        /// <summary>He has just come to a stand: each foot starts from where it was last drawn; one in the air goes straight on down.</summary>
        void Begin(ref Foot f, Vector3 toe, float yaw)
        {
            if (_stoodFeet && f.Has) return;
            if (!f.Has) { f.Yaw = yaw; f.At = Flat(toe); f.Height = 0f; }   // nothing known of this foot: where the clip has it
            else { f.At = f.Drawn; f.Yaw = yaw + f.OffYaw; }
            f.Stepping = false;
            if (f.Height > 0.02f) BeginStep(ref f);
        }

        bool _stoodFeet;

        void Hold(ref Foot f, Vector3 toe, float yaw)
        {
            f.Off = f.At - Flat(toe);
            f.OffYaw = Mathf.Clamp(Mathf.DeltaAngle(yaw, f.Yaw), -70f, 70f);
            // The clip may still hold the foot up (a run fading into the stand): the step alone says how high it is.
            f.OffUp = f.Height - Mathf.Max(0f, toe.y - _for.Transform.position.y - ToeRest);
        }

        static void Release(ref Foot f, float gone)
        {
            f.Off *= gone;
            f.OffYaw *= gone;
            f.OffUp *= gone;
            f.Stepping = false;
        }

        void Keep(ref Foot f, int toe)
        {
            Vector3 p = _leg[toe].position;
            f.Drawn = Flat(p);
            if (!_stoodFeet) f.Height = Mathf.Max(0f, p.y - _for.Transform.position.y - f.Ground - ToeRest);
            f.Has = true;
        }

        /// <summary>The toe bone's height over the sole when the foot is flat (u; 0.035 to 0.045 on every fighter).</summary>
        public const float ToeRest = 0.045f;

        void PlaceLeg(int at, Vector3 toeWas, Quaternion footWas, in Foot f)
        {
            Transform upper = _leg[at], lower = _leg[at + 1], foot = _leg[at + 2], toes = _leg[at + 3];
            if (_swinging > 0.01f)
            {
                Vector3 across = _leg[4].position - _leg[0].position;
                Vector3 wasAnkle = foot.position, ahead = new Vector3(-across.z, 0f, across.x);
                // Only as far down as the toes stay clear of the floor: the old Healer's foot points down in mid-swing, and let down
                // by the whole fold it skimmed the ground for three frames (0.2 to 0.4 u of slide for each u walked).
                float clear = Mathf.Min(toeWas.y, toes.position.y) - _for.Transform.position.y - f.Ground - ToeRest - FootPlant.SwingClear;
                if (FootPlant.Fold(upper.position, lower.position, wasAnkle, ahead, f.Ground, _swinging, out Vector3 k2, out Vector3 a2, clear))
                {
                    upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, k2 - upper.position) * upper.rotation;
                    lower.rotation = Quaternion.FromToRotation(foot.position - lower.position, a2 - lower.position) * lower.rotation;
                    toeWas += a2 - wasAnkle;
                }
            }
            Quaternion turn = Quaternion.AngleAxis(f.OffYaw, Vector3.up);
            // The foot as it should stand: the clip's own, upright, turned to where it was put down.
            foot.rotation = turn * footWas;
            Vector3 toe = toes.position, want = toeWas + new Vector3(f.Off.x, f.OffUp + f.Ground, f.Off.y);
            if ((want - toe).sqrMagnitude < 1e-9f) return;
            Vector3 hip = upper.position, knee = lower.position, ankle = foot.position;
            if (!FootPlant.Solve(hip, knee, ankle, toe, want - toe, out Vector3 newKnee, out Vector3 newAnkle, out Vector3 newToe)) return;
            Quaternion footRot = Quaternion.FromToRotation(toe - ankle, newToe - newAnkle) * foot.rotation;
            upper.rotation = Quaternion.FromToRotation(knee - hip, newKnee - hip) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(foot.position - lower.position, newAnkle - lower.position) * lower.rotation;
            foot.rotation = footRot;
        }

        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

        static float ToeYaw(Vector3 ankle, Vector3 toe, float fallback)
        {
            float x = toe.x - ankle.x, z = toe.z - ankle.z;
            return x * x + z * z < 1e-4f ? fallback : Mathf.Atan2(x, z) * Mathf.Rad2Deg;
        }

        static double Hash(int n)
        {
            uint h = (uint)n * 2654435761u;
            h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            return (h & 0xFFFFFF) / (double)0x1000000;
        }
    }
}
