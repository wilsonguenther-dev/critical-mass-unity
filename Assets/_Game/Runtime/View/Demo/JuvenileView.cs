using System;
using CriticalMass.Runtime.Audio.Sound;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// The young kaiju's body (sandbox matches only). It reads World.Demo.Juvenile and never writes it. The walk clip advances
    /// by the distance really drawn, never by time, so the feet do not slide at any speed; the head leads every turn; a hop
    /// is an arc. The model, clips, size and speed come from <see cref="JuvenileModel"/>.
    /// </summary>
    [GameOverlay(Order = 98, Scope = OverlayScope.MatchOnly)]
    [DefaultExecutionOrder(20)]   // after the driver's Update, which sets Alpha
    public sealed class JuvenileView : MonoBehaviour
    {
        const float Blend = 0.2f, HopSeconds = 0.6f, HopHeight = 2.4f, HeadYawMax = 45f;
        const double FallbackWalkSpeed = 1.0, SnapU = 1.0;

        SimDriverBehaviour _driver;
        ModelView _model;
        double _corruption;
        Transform _head, _neck, _footL, _footR;
        float _scale = 1f;
        double _clipSpeed = FallbackWalkSpeed;
        LimbPlanter _planter;   // its hands and feet stay put round a curve; null for the old body
        double[] _contacts = Array.Empty<double>();
        int[] _contactFoot = Array.Empty<int>();
        bool _measured;

        double _lastSim = double.NaN, _lastX, _lastZ, _lastFacing;
        double _walkT, _turnT, _idleT, _hopAt = double.NegativeInfinity;
        float _y, _walkW, _turnW, _gestureW, _headYaw, _headPitch;
        Vector3 _hopFrom;
        int _hops, _lastTick = -1;
        bool _placed;
        Quaternion _headKeep, _neckKeep;
        bool _headMoved;

        /// <summary>The juvenile's worried look (the hatchling has none).</summary>
        public readonly WorriedFace Worried = new WorriedFace();

        /// <summary>Where it is drawn now, and whether it is drawn (the markers and the follow camera read this).</summary>
        public static bool Shown { get; private set; }
        public static double DrawnX { get; private set; }
        public static double DrawnZ { get; private set; }
        /// <summary>The top of its head, world space.</summary>
        public static Vector3 Top { get; private set; }

        void Start()
        {
            _driver = GetComponent<SimDriverBehaviour>();
            World w = _driver != null ? _driver.World : null;
            if (w == null || !DemoHooks.On(w))
            {
                enabled = false;
                return;
            }
            ArtEntry entry = ArtCatalog.Load()?.Find(JuvenileModel.Key);
            if (entry == null) Debug.LogWarning("[YoungKaiju] no model '" + JuvenileModel.Key + "' in the art catalog: markers only");
            else
            {
                _model = new ModelView(entry, transform, "Young Kaiju");
                Worried.Bind(_model);
                float own = _model.Spec != null && _model.Spec.Height > 0 ? _model.Spec.Height : JuvenileModel.HeightU;
                _scale = JuvenileModel.HeightU / own;
                _head = _model.Bone(JuvenileModel.Head);
                _neck = _model.Bone(JuvenileModel.Neck);
                _footL = _model.Bone(JuvenileModel.FootLeft);
                _footR = _model.Bone(JuvenileModel.FootRight);
                _model.SetActive(false);
            }
            gameObject.AddComponent<JuvenileFollow>().Driver = _driver;
            gameObject.AddComponent<HatchShot>().Driver = _driver;
            gameObject.AddComponent<JuvenileHud>().Driver = _driver;
        }

        void Update()
        {
            World w = _driver.World;
            JuvenileDemoState s = w != null ? DemoHooks.YoungKaiju(w) : null;
            Shown = s != null;
            if (_model != null && _model.Active != Shown) _model.SetActive(Shown);
            if (!Shown) { _placed = false; return; }

            double a = _driver.Alpha, hz = w.Config.SimHz, sim = (w.Tick + a) / hz;
            // A restart or a hop starts from a clean pose: nothing is blended across the jump.
            if (w.Tick < _lastTick) _placed = false;
            _lastTick = w.Tick;
            double dt = _placed ? Math.Min(Math.Max(sim - _lastSim, 0), 0.25) : 0;
            _lastSim = sim;
            // The face follows the corruption shown in the match, as softly as the grown kaiju's purple does.
            double number = DemoHooks.CorruptionNumber(w) / (double)DemoHooks.CorruptionMax, ease = dt / KaijuAnimator.PurpleSeconds;
            _corruption = _placed ? _corruption + Math.Max(-ease, Math.Min(ease, number - _corruption)) : number;
            Worried.Show(_corruption);

            double x = s.PrevX + (s.X - s.PrevX) * a, z = s.PrevZ + (s.Z - s.PrevZ) * a;
            double facing = s.PrevFacing + AngleDelta(s.Facing, s.PrevFacing) * a;
            if (_placed && s.Hops != _hops && _model != null)
            {
                _hopAt = sim;
                _hopFrom = _model.Transform.localPosition;
            }
            _hops = s.Hops;

            float ground = (float)GroundHeight.Body(w.Map, x, z);
            _y = _placed ? Mathf.Lerp(_y, ground, 1f - Mathf.Exp(-12f * (float)dt)) : ground;
            Vector3 at = SimSpace.ToWorld(x, _y - BridgeGive.Dip(w.Map, x, z), z);
            float hop = (float)((sim - _hopAt) / HopSeconds);
            bool hopping = hop >= 0f && hop < 1f;
            if (hopping)
            {
                at = Vector3.Lerp(_hopFrom, at, Mathf.SmoothStep(0f, 1f, hop));
                at.y += HopHeight * 4f * hop * (1f - hop);
            }

            double dx = x - _lastX, dz = z - _lastZ, moved = _placed ? Math.Sqrt(dx * dx + dz * dz) : 0;
            if (moved > SnapU) moved = 0;
            double turned = _placed ? AngleDelta(facing, _lastFacing) : 0;
            _lastX = x;
            _lastZ = z;
            _lastFacing = facing;
            _placed = true;
            DrawnX = x;
            DrawnZ = z;
            Top = transform.TransformPoint(at + Vector3.up * JuvenileModel.HeightU);
            if (_model == null) return;

            _model.Transform.localPosition = at;
            _model.Transform.localScale = _model.BaseScale * _scale;
            Quaternion looks = Quaternion.Euler(0f, SimSpace.YawDeg(facing), 0f);
            _model.SetFacing(looks);
            Dressing.BodyGhost.Turned(Dressing.BodyGhost.Young, looks);
            if (!_measured) Measure();
            Pose(w, s, sim, (float)dt, moved, turned, hopping);
        }

        void Pose(World w, JuvenileDemoState s, double sim, float dt, double moved, double turned, bool hopping)
        {
            // Its own clock for the mode it is in: it runs on while the sim holds the creature still, so a freeze ends in idle.
            if (s.Mode != _mode || s.ModeTicks < _modeTicks) _modeSec = 0; else _modeSec += dt;
            _mode = s.Mode;
            _modeTicks = s.ModeTicks;
            double sec = _modeSec;
            bool held = DemoHooks.HoldKaiju(w);
            bool walking = s.Speed > 0.05 && !hopping && !held;
            bool turning = !walking && !hopping && !held && Math.Abs(s.TurnSpeed) > 0.05;
            bool resting = s.Mode == JuvenileMode.Pause && !walking && !hopping;
            bool look = resting && s.Gesture == JuvenileGesture.LookAround, roar = resting && s.Gesture == JuvenileGesture.Roar;
            bool grumble = resting && s.Gesture == JuvenileGesture.Grumble;
            _walkW = Mathf.MoveTowards(_walkW, walking ? 1f : 0f, dt / Blend);
            _turnW = Mathf.MoveTowards(_turnW, turning ? 1f : 0f, dt / Blend);

            double clipSpeed = Math.Max(0.05, _clipSpeed * _scale);
            double before = _walkT;
            _walkT += moved / clipSpeed;
            _idleT += dt;

            string turnClip = turned >= 0 ? JuvenileModel.TurnRight : JuvenileModel.TurnLeft;
            bool hasTurn = _model.HasClip(turnClip);
            if (hasTurn) _turnT += Math.Abs(turned) * Mathf.Rad2Deg / JuvenileModel.TurnClipDegPerSec;
            // No turn clip: it steps round on the spot, and the feet cover the arc they stand on.
            else if (!walking) _walkT += Math.Abs(turned) * 0.25 * JuvenileModel.HeightU / clipSpeed;

            string gesture = look && _model.HasClip(JuvenileModel.LookAround) ? JuvenileModel.LookAround
                : (roar || grumble) && _model.HasClip(JuvenileModel.Roar) ? JuvenileModel.Roar : null;
            float gestureLen = gesture != null ? _model.ClipLength(gesture) : 0f;
            // The whole gesture fits in the stop, and it is back to idle when the stop ends.
            double stop = Math.Max(0.4, s.PauseTicks / w.Config.SimHz), rate = gestureLen > stop ? gestureLen / stop : 1;
            bool on = gesture != null && sec * rate < gestureLen - Blend && sec < stop - Blend;
            if (gesture != null) { _gesture = gesture; _gestureT = sec * rate; }
            else _gestureT += dt;
            _gestureW = Mathf.MoveTowards(_gestureW, on ? (grumble ? 0.5f : 1f) : 0f, dt / Blend);

            if (_grind.Step(turned * Mathf.Rad2Deg, dt, out float grind))
                SoundDirector.PlayCueAt("stone_turn", s.X, s.Z, grind * RockWeight.Gain(JointSize), RockWeight.Rate(JointSize));
            Voice(s, sim, on, look, roar, grumble, gesture == null ? sec : _gestureT);

            RestoreHead();
            _model.BeginPose();
            float rest = 1f, wWalk = _walkW, wTurn = Mathf.Min(_turnW, 1f - wWalk);
            _model.Pose(JuvenileModel.Walk, _walkT, wWalk, true);
            _model.Pose(hasTurn ? turnClip : JuvenileModel.Walk, hasTurn ? _turnT : _walkT, wTurn, true);
            rest -= wWalk + wTurn;
            float wGesture = Mathf.Min(_gestureW, rest);
            if (_gesture != null && wGesture > 0f && _model.Pose(_gesture, _gestureT, wGesture, false)) rest -= wGesture;
            _model.Pose(JuvenileModel.Idle, _idleT, Mathf.Max(rest, 1e-4f), true);
            bool blink = sim % 3.7 < 0.12;
            _model.SeeThrough = Dressing.BodyGhost.ModeOf(Dressing.BodyGhost.Young);
            _model.SetMaterial(ArtMaterials.ForGlow(_model.Spec, JuvenileModel.Glow,
                grumble ? KaijuExpression.Angry : roar ? KaijuExpression.Happy : blink ? KaijuExpression.Blink : KaijuExpression.Neutral));
            if (!_model.Evaluate(true)) { _planter?.Reset(); return; }

            Head(w, s, sec, dt, look && gesture == null, grumble);
            _planter?.Apply(!hopping, !hopping, !walking && !turning && _walkW < 0.02f && _turnW < 0.02f, dt);
            if (walking) Steps(w, before, _walkT);
        }

        /// <summary>How heavy its joints sound beside the grown kaiju's (1).</summary>
        const float JointSize = 0.6f;
        TurnGrind _grind;
        double _voiceT = -1, _grumbleAt = double.NaN;
        int _grumbled = int.MinValue;

        /// <summary>Its voice, on the moment the mouth opens (JuvenileModel's marks; without a Roar clip the roar comes at once).</summary>
        void Voice(JuvenileDemoState s, double sim, bool on, bool look, bool roar, bool grumble, double t)
        {
            // A swing that reached it: the mouth is open a tenth of a second later, whatever clip it was in.
            if (_grumbled == int.MinValue) _grumbled = s.GrumbleTick;
            if (s.GrumbleTick != _grumbled) { _grumbled = s.GrumbleTick; _grumbleAt = sim + JuvenileModel.HuffAt; }
            if (sim >= _grumbleAt)
            {
                _grumbleAt = double.NaN;
                SoundDirector.PlayCueAt("young_grumble", s.X, s.Z);
            }
            double was = t < _voiceT ? -1 : _voiceT;
            _voiceT = look || roar ? t : -1;
            bool clip = _model.HasClip(JuvenileModel.Roar);
            if (roar && on && clip && Passed(JuvenileModel.HuffAt)) SoundDirector.PlayCueAt("young_huff", s.X, s.Z);
            if (roar && Passed(clip ? JuvenileModel.RoarAt : 0) && (on || !clip)) SoundDirector.PlayCueAt("young_roar", s.X, s.Z);
            if (look && (Passed(JuvenileModel.SniffAt) || Passed(JuvenileModel.SniffAgainAt))) SoundDirector.PlayCueAt("young_snuffle", s.X, s.Z);

            bool Passed(double at) => was < at && t >= at;
        }

        string _gesture;
        double _gestureT, _modeSec;
        JuvenileMode _mode;
        int _modeTicks;

        /// <summary>The head goes first: toward a turn, toward the next path point before it sets off, toward whoever hit it, and
        /// down to sniff then up and round when the model has no clip for looking about.</summary>
        void Head(World w, JuvenileDemoState s, double sec, float dt, bool lookAbout, bool grumble)
        {
            if (_head == null) return;
            float yaw = Mathf.Clamp((float)s.TurnSpeed * Mathf.Rad2Deg * 0.35f, -HeadYawMax, HeadYawMax), pitch = 0f;
            if (s.Mode == JuvenileMode.Turn && s.Nav != null && s.Nav.StandCx >= 0) yaw = Toward(s, s.Nav.StandCx + 0.5, s.Nav.StandCz + 0.5);
            if (grumble && s.GrumbleBy >= 0 && s.GrumbleBy < w.ActorCount) yaw = Toward(s, w.X[s.GrumbleBy], w.Z[s.GrumbleBy]);
            if (lookAbout)
            {
                if (sec < 0.7) pitch = 20f;   // a sniff at the ground
                else
                {
                    yaw = 38f * Mathf.Sin((float)(sec - 0.7) * 2.6f);
                    pitch = -14f;
                }
            }
            float k = 1f - Mathf.Exp(-7f * dt);
            _headYaw = Mathf.Lerp(_headYaw, yaw, k);
            _headPitch = Mathf.Lerp(_headPitch, pitch, k);
            if (Mathf.Abs(_headYaw) < 0.1f && Mathf.Abs(_headPitch) < 0.1f) return;
            _headKeep = _head.localRotation;
            if (_neck != null) _neckKeep = _neck.localRotation;
            _headMoved = true;
            Transform body = _model.Transform;
            float share = _neck != null ? 0.5f : 1f;
            Quaternion q = Quaternion.AngleAxis(_headYaw * share, Vector3.up) * Quaternion.AngleAxis(_headPitch * share, body.right);
            if (_neck != null) _neck.rotation = q * _neck.rotation;
            _head.rotation = q * _head.rotation;
        }

        /// <summary>A clip that does not key the head would leave last frame's turn in it, and the turns would add up.</summary>
        void RestoreHead()
        {
            if (!_headMoved) return;
            _headMoved = false;
            _head.localRotation = _headKeep;
            if (_neck != null) _neck.localRotation = _neckKeep;
        }

        static float Toward(JuvenileDemoState s, double x, double z) =>
            Mathf.Clamp((float)AngleDelta(Math.Atan2(z - s.Z, x - s.X), s.Facing) * Mathf.Rad2Deg, -HeadYawMax, HeadYawMax);

        /// <summary>One thump, footprint and puff of dust per planted foot, through the same path as the big kaiju's steps.</summary>
        void Steps(World w, double before, double after)
        {
            float len = _model.ClipLength(JuvenileModel.Walk);
            if (len <= 0f || _walkW < 0.5f) return;
            for (int i = 0; i < _contacts.Length; i++)
            {
                if (Math.Floor(after / len - _contacts[i]) <= Math.Floor(before / len - _contacts[i])) continue;
                Transform foot = _contactFoot[i] == 0 ? _footL : _footR;
                Footfalls.Emit(new Footfall
                {
                    Tick = w.Tick, Actor = -2, Kind = FootfallKind.KaijuStep,
                    Position = new Vector3(foot.position.x, _model.Transform.position.y, foot.position.z),
                    Strength = Footfalls.KaijuStepStrength * 0.6f, Radius = Footfalls.KaijuStepRadius * 0.6f, Left = _contactFoot[i] == 0,
                });
            }
        }

        /// <summary>Once: how fast the Walk clip's planted feet move over the ground at the model's own size, and when each foot
        /// lands. The same measurement the grown kaiju's animator makes.</summary>
        void Measure()
        {
            _measured = true;
            if (JuvenileModel.WalkClipSpeed > 0) _clipSpeed = JuvenileModel.WalkClipSpeed;
            Animator an = _model.Root.GetComponent<Animator>();
            if (an != null && an.cullingMode != AnimatorCullingMode.AlwaysAnimate) an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _planter = LimbPlanter.For(_model);
            float len = _model.ClipLength(JuvenileModel.Walk);
            if (_footL == null || _footR == null || len <= 0f) return;
            const int n = 48;
            Vector3 keep = _model.Transform.localScale;
            _model.Transform.localScale = _model.BaseScale;
            var p = new Vector3[2, n + 1];
            for (int k = 0; k <= n; k++)
            {
                _model.BeginPose();
                // Just short of the end: at the very end a looping clip wraps to its first frame.
                _model.Pose(JuvenileModel.Walk, k < n ? len * k / n : len * 0.9999, 1f, true);
                if (!_model.Evaluate(true)) { _model.Transform.localScale = keep; _measured = false; return; }
                p[0, k] = _footL.position - _model.Transform.position;
                p[1, k] = _footR.position - _model.Transform.position;
            }
            _model.Transform.localScale = keep;
            float own = _model.Spec != null && _model.Spec.Height > 0 ? _model.Spec.Height : 2f, tol = 0.015f * own;
            var at = new System.Collections.Generic.List<(double At, int Foot)>();
            double sum = 0;
            int count = 0;
            for (int f = 0; f < 2; f++)
            {
                float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
                for (int k = 0; k <= n; k++) { lo = Mathf.Min(lo, p[f, k].y); hi = Mathf.Max(hi, p[f, k].y); }
                if (hi - lo < tol) continue;
                for (int k = 0; k < n; k++)
                {
                    bool down = p[f, k].y < lo + tol, next = p[f, k + 1].y < lo + tol;
                    if (down && next)
                    {
                        Vector3 d = p[f, k + 1] - p[f, k];
                        sum += new Vector2(d.x, d.z).magnitude / (len / n);
                        count++;
                    }
                    if (!down && next) at.Add(((k + 1) / (double)n, f));
                }
            }
            double speed = count > 0 ? sum / count : 0;
            if (JuvenileModel.WalkClipSpeed <= 0 && speed > 0.2 && speed < 10) _clipSpeed = speed;
            _contacts = new double[at.Count];
            _contactFoot = new int[at.Count];
            for (int i = 0; i < at.Count; i++) { _contacts[i] = at[i].At; _contactFoot[i] = at[i].Foot; }
            Debug.Log("[YoungKaiju] walk clip " + (_clipSpeed * _scale).ToString("F2") + " u/s at size " + _scale.ToString("F2") + ", " + at.Count + " footfalls a cycle");
        }

        static double AngleDelta(double to, double from)
        {
            double d = (to - from) % (2 * Math.PI);
            return d > Math.PI ? d - 2 * Math.PI : d < -Math.PI ? d + 2 * Math.PI : d;
        }

        void OnDestroy()
        {
            Shown = false;
            _model?.Dispose();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => Shown = false;
    }
}
