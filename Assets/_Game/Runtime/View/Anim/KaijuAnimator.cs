using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Audio.Sound;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Anim
{
    /// <summary>
    /// The hatched Kaiju's pose (DG-92, DG-93, A13, A14; fix/kaiju-alive-1). Clip layer: KO (and a get-up when it
    /// recovers), slam telegraph (SlamWindup stretched over the sim's real telegraph length), slam (its impact frame lands
    /// on the tick the slam resolves and is held a beat), claw wind-up (SwipeWindup when the art has it, else the Swipe
    /// clip's own anticipation up to its contact frame, stretched over the sim's real wind-up ticks), the strike after it
    /// (Swipe from its contact frame, so the arm is at speed on the damage tick), roars, berserk, and Idle/Walk at the
    /// MEASURED stride (playback rate = ground speed / the Walk clip's planted-foot speed, so the feet do not slide).
    /// Procedural layer on top, after the graph wrote the bones: the drawn yaw follows the sim facing through a fast spring
    /// (no snap turns), the body leans into turns, the tail lags behind them, the neck and head look at the target, and a
    /// hit jerks the head back. Roars on hatch, on choosing a side and on going berserk (clip, plus the existing
    /// kaiju_roar cue, pitched per stage). A footfall on each measured foot contact (the force bus turns it into the
    /// ground shake the camera allows, dust, footprints and the deep step thud). Hatchling: quicker, lighter, higher.
    /// The new grown kaiju also wakes up and gets confused (KaijuGait): other idles and walks under the same speed and the same attacks.
    /// View only: nothing here writes the sim.
    /// </summary>
    public sealed class KaijuAnimator
    {
        public const double GrowSeconds = 0.5, SlamHold = 0.3, StrikeSeconds = 0.6, FlinchSeconds = 0.25, FlinchDeg = 5.0;
        public const double FallbackWalkSpeed = 1.5;
        /// <summary>Roar: delay after the hatch (the shell falls first), the moving share of the Roar clip (legs keep the
        /// stride), and the get-up after a knock-out.</summary>
        /// <summary>Walk playback = ground speed / the clip's planted-foot speed, clamped; below WalkFrom u/s the Walk blends
        /// to Idle, full Walk from WalkFull (a slow creep plays the Walk slowly, not a half-weight shuffle that slides).</summary>
        public const double MinWalkRate = 0.25, MaxWalkRate = 3.2, WalkFrom = 0.08, WalkFull = 0.3;
        public const double HatchRoarDelay = 0.35, GetUpSeconds = 1.0;
        static double HatchRoar => Demo.HatchMoment.Now ? Demo.HatchStory.Roars : HatchRoarDelay;
        /// <summary>Seconds into the Roar clip when the jaw opens (measured on the two models' Jaw bone).</summary>
        const double HatchlingMouth = 0.3, AdultMouth = 0.42;
        public const float RoarWhileMoving = 0.4f;
        /// <summary>A body with a planter: its slowest stride (share of the clip's own pace) and how long walking mixes in and out.</summary>
        public const double SlowestStride = 0.1, WalkEaseSeconds = 0.2;

        // The new hatchling's climb (the Hatch clip, 30 frames a second): it stirs at frame 14, one fist out, then the other, and lands
        // at 46. That part runs over the jump from the pedestal, so it lands when the jump does; then it shakes itself, unless it runs off.
        public const double HatchClipFrom = 14 / 30.0, HatchClipLands = 46 / 30.0, HatchOutSeconds = 0.18, HatchEndSeconds = 0.3;
        /// <summary>Where in its stride the run starts as it lands (share of the clip): the feet are where the landing left them. From other
        /// places the change dips them up to 0.13 u into the ground.</summary>
        public const double RunFromLanding = 0.6;
        /// <summary>It runs above the first speed and is back to a walk below the second (u/s); the change takes RunEaseSeconds.</summary>
        public const double RunFrom = 1.6, RunUntil = 1.2, RunEaseSeconds = 0.2;

        /// <summary>The time in the Hatch clip, this long after the hatch (pure).</summary>
        public static double HatchClipTime(double since)
        {
            double jump = Demo.HatchWalk.Out;
            if (!(since > 0)) return HatchClipFrom;
            if (Demo.HatchMoment.Now && since < jump)   // curled in the light for a moment, then at the clip's own pace
                return HatchClipFrom + (HatchClipLands - HatchClipFrom) * Math.Max(0, since - Demo.HatchStory.Curled) / (jump - Demo.HatchStory.Curled);
            return since < jump ? HatchClipFrom + (HatchClipLands - HatchClipFrom) * since / jump : HatchClipLands + (since - jump);
        }

        /// <summary>Its size at that time in the clip: half of it fits the shell, all of it lands. The artist's own growth, which the
        /// file cannot carry (build_young_kaiju.py writes the numbers in its report); within 0.015 of it at every frame (pure).</summary>
        public static float HatchGrowth(double clipTime)
        {
            double u = Math.Max(0, Math.Min(1, (clipTime * 30 - 11) / 34));
            return (float)(0.5 + 0.5 * u * u * (3 - 2 * u));
        }
        /// <summary>The new grown kaiju's roar begins with a long breath, so the clip starts late and fades in: the roar is heard when it always was.</summary>
        public const double RoarFadeIn = 0.2;
        /// <summary>How fast the purple on its body follows the corruption number (0 to 100), seconds.</summary>
        public const double PurpleSeconds = 1.5;
        /// <summary>Procedural limits (degrees) and the yaw spring (1/s). The adult turns at most TurnRateDeg per second.</summary>
        public const float LookMaxDeg = 40f, LeanMaxDeg = 7f, TailMaxDeg = 28f, HitHeadDeg = 12f;
        public const double YawOmega = 18.0, TurnRateDeg = 360.0, HatchlingTurnRateDeg = 540.0, HeadLeadSeconds = 0.12;
        /// <summary>
        /// rig-kaiju-2: a model with a vertex-colour face (the green-crystal adult: no expression atlases) shows the same face
        /// range through its jaw and head: FacePose gives (jaw open, head pitch + = chin down, head roll) in degrees per
        /// expression, eased in and out. Neutral keeps the clips' goofy half-open mouth. ActorViews sets Face every frame.
        /// </summary>
        public KaijuExpression Face { get; set; }
        /// <summary>The new kaiju's way from the egg to the rules' place; ActorViews sets it before each pose. null = none.</summary>
        public Demo.HatchWalk OnHisWay { get; set; }
        /// <summary>How the young one becomes the grown one (HatchMoment); null = the old change in one picture.</summary>
        public Demo.GrowingUp Growing { get; set; }
        bool _longRoar, _grewRoared;
        int _setDown;
        double Growth => Growing != null ? Growing.U : double.NaN;

        // Nobody's baby has nothing to do: while it stands it looks about, then shakes the dust off, and so on (never a still picture).
        public const double LookEase = 0.3, StandRest = 0.5;
        double _standT;
        /// <summary>This pose began to shake off dust.</summary>
        public bool ShookNow { get; private set; }

        /// <summary>What the standing baby does, this long after it stood still (pure): 1 = looks about, 2 = shakes itself, 0 = breathes;
        /// at: seconds into that; weight: over its breathing.</summary>
        public static int Standing(double t, double lookLength, double shakeLength, out double at, out float weight)
        {
            double round = lookLength + shakeLength + StandRest;
            at = t > 0 ? t % round : 0;
            int what = !(t > 0) ? 0 : at < lookLength ? 1 : at < lookLength + shakeLength ? 2 : 0;
            at = what == 0 ? 0 : what == 2 ? at - lookLength : at;
            double length = what == 1 ? lookLength : shakeLength;
            weight = what == 0 ? 0f : (float)Math.Max(0, Math.Min(1, Math.Min(at, length - at) / LookEase));
            return what;
        }
        public const double FaceRate = 8.0;
        /// <summary>The eased jaw offset of the face, degrees (tests and captures).</summary>
        public float FaceJawDeg => (float)_faceJaw;

        public static void FacePose(KaijuExpression e, out double jaw, out double pitch, out double roll)
        {
            switch (e)
            {
                case KaijuExpression.Happy: jaw = 10; pitch = -4; roll = 7; break;      // a goofy grin with a head tilt
                case KaijuExpression.Angry: jaw = 14; pitch = 6; roll = 0; break;       // snarl, head (brow plates) dipped
                case KaijuExpression.Berserk: jaw = 18; pitch = 4; roll = 0; break;
                case KaijuExpression.Hurt: jaw = 6; pitch = -10; roll = -5; break;      // head knocked back
                case KaijuExpression.Sleepy: jaw = 3; pitch = 12; roll = 6; break;      // head droops
                default: jaw = 0; pitch = 0; roll = 0; break;                          // Neutral and Blink
            }
        }

        /// <summary>fix/movement-shiver-1: the drawn yaw follows the actual motion above this speed (u/s), and ignores a heading
        /// error under this many degrees.</summary>
        public const double WalkYawMinSpeed = 0.6, YawDeadZoneDeg = 2.0;

        sealed class Measured
        {
            public double WalkSpeed = FallbackWalkSpeed;
            public double[] Contacts = new double[0];
            /// <summary>Which foot (0 = Foot_L, 1 = Foot_R) lands at Contacts[i] (kaiju-walk-1: the re-authored Walk plants
            /// the right foot first in clip time, so "even index = left" put every footfall under the wrong foot).</summary>
            public int[] ContactFoot = new int[0];
            public double SlamContact = -1, SwipeContact = -1;
            public bool StrideMeasured;
            /// <summary>Holds the hands and feet of a painted body to the ground; null = an older body, which has LockFeet.</summary>
            public LimbPlanter Planter;
        }

        readonly Dictionary<ModelView, Measured> _measured = new Dictionary<ModelView, Measured>();
        double _idleT, _walkT, _prevWalkT;
        double _walkShare;   // how much it walks (0 stands), eased for a body with a planter
        double _run, _runT, _prevRunT, _hatchW;   // the new hatchling: how much it runs, and how much of its climb is still shown
        double _strikeAt = double.NegativeInfinity, _flinchAt = double.NegativeInfinity, _growAt = double.NegativeInfinity;
        double _roarAt = double.NegativeInfinity, _getUpAt = double.NegativeInfinity, _hatchAt = double.NegativeInfinity;
        double _teleTotal, _lastTeleIn;
        int _lastWindup, _windupLen;
        double _lastHp = double.NaN, _lastKo, _lastKoAt;
        KaijuState _lastState = KaijuState.Egg;
        bool _roarPending, _roarSoundPending;
        double _roarSoundAt;
        float _roarPitch = 1f, _roarGain = 1f;
        readonly KaijuVoice _voice = new KaijuVoice();
        TurnGrind _grind;
        bool _landed;
        int _bounds;
        /// <summary>How hard a bound of the baby comes down, beside his leap out of the egg (0.5) and a grown step (1).</summary>
        const float BoundStep = 0.4f;
        ModelView _lastModel;
        // the new grown kaiju: waking up, then corruption
        readonly KaijuGait _gait = new KaijuGait();
        ModelView _gaitModel;
        bool _story;
        double _adultSeenAt = double.NaN, _purple, _confused;

        /// <summary>0 stumbling .. 1 awake (1 for a body without those moves), and how much corruption is in its moves and in its
        /// colour, 0 .. 1. As drawn in the last pose.</summary>
        public double Awake { get; private set; } = 1;
        public double ConfusedMoves => _confused;
        public double Purple => _purple;
        /// <summary>The mix of walks and idles of the last pose (tests and captures).</summary>
        public KaijuGait Gait => _gait;
        int _lastTick = -1;
        // procedural state
        double _yaw = double.NaN, _yawRate, _lean, _tail, _look, _faceJaw, _facePitch, _faceRoll;
        /// <summary>fix/movement-shiver-1: the drawn yaw's reversal counter (view half of the "no shiver" detector).</summary>
        public readonly ViewShiverProbe YawProbe = new ViewShiverProbe("Kaiju");

        /// <summary>Measured walk ground speed of a model (u/s at rate 1), for tests and the capture report.</summary>
        public double WalkSpeedOf(ModelView m) => m != null && _measured.TryGetValue(m, out Measured r) ? r.WalkSpeed : FallbackWalkSpeed;

        /// <summary>True when the model's Walk clip had planted-foot contacts to measure (a static clip has none).</summary>
        public bool StrideMeasuredOf(ModelView m) => m != null && _measured.TryGetValue(m, out Measured r) && r.StrideMeasured;

        /// <summary>Sim time of the last claw strike (wind-up ended) and of the last health loss (the flinch); -infinity before
        /// any. ActorViews reads them for the Kaiju face (angry while striking, hurt after a hit).</summary>
        public double LastStrikeAt => _strikeAt;

        /// <summary>
        /// feat/kaiju-bridges-1: 0..1, how squeezed the Kaiju is onto a narrow bridge (Kaiju.SqueezeAmount, eased over about
        /// 0.25 s). For the art pass: tuck the arms and narrow the stance by it (the new model's feet are 2.5 to 3 m apart and a
        /// diagonal bridge is about 2 to 2.6 m wide). View only: nothing in the Sim reads it.
        /// </summary>
        public float Squeeze { get; private set; }
        public double LastFlinchAt => _flinchAt;
        /// <summary>Sim time of the last roar (hatch, side, berserk); -infinity before any.</summary>
        public double LastRoarAt => _roarAt;

        /// <summary>Footfalls raised by the Kaiju since start, and roars started.</summary>
        public int Steps { get; private set; }
        public int Roars { get; private set; }

        /// <summary>The clip with the most weight in the last pose ("Walk", "Swipe", "SlamWindup", ...), for tests.</summary>
        public string Dominant { get; private set; } = "";
        /// <summary>The Walk clip's playback rate in the last pose (ground speed / measured stride speed).</summary>
        public double WalkRate { get; private set; }
        /// <summary>The planted-foot speed of the drawn model's Walk at Scale 1 (world u/s), as measured.</summary>
        public double LastWalkSpeed { get; private set; }
        /// <summary>Metres the body travels per Walk cycle at Scale 1 (planted-foot speed x cycle length).</summary>
        public double LastStrideMetres { get; private set; }
        /// <summary>The drawn yaw (degrees, view space) and the procedural lean, tail and look angles of the last pose.</summary>
        public float DrawnYaw => (float)_yaw;
        public float LeanDeg => (float)_lean;
        public float TailDeg => (float)_tail;
        public float LookDeg => (float)_look;

        /// <summary>The scale the model is drawn at this frame (1 except during the hatchling-to-adult tween).</summary>
        public float Scale { get; private set; } = 1f;

        /// <summary>
        /// Poses the hatchling or adult model m (already placed by ActorViews; `facing` is the sim facing as a view
        /// rotation). slamAt / berserkAt: the sim times ActorViews latched for the slam resolving and berserk starting.
        /// </summary>
        public void Pose(ModelView m, ModelView hatchling, ModelView adult, World w, GameConfig cfg, Quaternion facing, double simTime,
            double dSim, double speed, bool telegraph, double slamAt, double berserkAt)
        {
            Kaiju k = w.Kaiju;
            Measured me = Measure(m);
            if (w.Tick < _lastTick) Reset();   // a new match (or a reset world): forget the last one's edges
            bool newTick = w.Tick != _lastTick;
            _lastTick = w.Tick;
            Squeeze = Mathf.MoveTowards(Squeeze, (float)Kaiju.SqueezeAmount(w), Time.deltaTime * 4f);
            bool isHatchling = m == hatchling && hatchling != null;

            // Edges, once per sim tick.
            if (newTick)
            {
                if (_lastWindup > 0 && k.MeleeWindupIn <= 0 && k.KoIn <= 0) _strikeAt = simTime;
                if (k.MeleeWindupIn > 0 && _lastWindup <= 0) _windupLen = Math.Max(k.MeleeWindupLen, k.MeleeWindupIn);
                _lastWindup = k.MeleeWindupIn;
                if (!double.IsNaN(_lastHp) && k.Hp < _lastHp - 1e-9) _flinchAt = simTime;
                _lastHp = k.Hp;
                // The slam telegraph's real length (the sim floors it to KaijuSlamMinRealSeconds at the match pace).
                if (k.TelegraphIn > 0 && (_lastTeleIn <= 0 || k.TelegraphIn > _lastTeleIn)) _teleTotal = k.TelegraphIn;
                _lastTeleIn = k.TelegraphIn;
                // b12 r3: the get-up starts when the sim recovered (last seen KO time left added to when it was seen), not
                // when a view frame first notices it: a capture that steps many ticks between frames (KaijuKoShots) or a
                // catch-up frame saw it late, so the "recovered" still showed it still flat on its belly (weight 1.0).
                if (_lastKo > 0 && k.KoIn <= 0)
                {
                    _getUpAt = Math.Min(simTime, _lastKoAt + _lastKo);
                    _upRoar = w.Demo != null && cfg.Depth.Demo.LastAct.On;   // the last act: everybody hears that it is back
                }
                if (k.KoIn > 0) _upRoar = false;
                if (_upRoar && simTime - _getUpAt >= GetUpSeconds)
                {
                    _upRoar = false;
                    StartRoar(simTime, isHatchling ? 1.12f : 1f, 1f, true, isHatchling ? HatchlingMouth : AdultMouth);
                }
                _lastKo = k.KoIn;
                _lastKoAt = simTime;
                // Roars: the hatch, a side chosen (or switched), berserk.
                if (k.State != _lastState)
                {
                    if (_lastState == KaijuState.Egg) { _hatchAt = simTime; _roarPending = true; _landed = false; _bounds = 0; _hatchW = 1; _run = 0; }
                    else if (k.State == KaijuState.Berserk) StartRoar(simTime, 0.8f, 1.1f, isHatchling && !m.HasClip(ArtMapping.Berserk));   // the Berserk clip is the roar
                    else if (k.State == KaijuState.Azure || k.State == KaijuState.Crimson) StartRoar(simTime, isHatchling ? 1.12f : 1f, 1f, true, isHatchling ? HatchlingMouth : AdultMouth);
                    _lastState = k.State;
                }
                double mouth = isHatchling ? HatchlingMouth : AdultMouth;
                if (_roarPending && simTime - _hatchAt >= HatchRoar - mouth)
                {
                    // The clip starts early so that the mouth is open when the roar is heard, HatchRoarDelay after the break.
                    _roarPending = false;
                    // The new hatchling's mouth opens at that moment in its climb itself.
                    StartRoar(simTime, isHatchling ? 1.12f : 1f, Demo.HatchMoment.Now ? Demo.HatchStory.SmallVoice : 1f, Demo.HatchMoment.Now || !(isHatchling && m.HasClip(ArtMapping.Hatch)), Math.Max(0, _hatchAt + HatchRoar - simTime));
                }
            }
            double grows = Growth;   // NaN, or seconds from the change (below 0 before it)
            if (_lastModel == hatchling && hatchling != null && m == adult && Growing == null) _growAt = simTime;
            _lastModel = m;
            WakeAndConfuse(m, adult, w, simTime, dSim);
            Frighten(isHatchling ? m : null, w, dSim);

            // Hatchling to adult: the adult starts at the hatchling's height and grows (never more than ~8% a frame).
            float s = 1f;
            double g = simTime - _growAt;
            if (m == adult && g >= 0 && g < GrowSeconds)
            {
                ModelSpec asp = ArtMapping.Spec(ArtMapping.KaijuAdult);
                float from = asp != null && asp.Height > 0 ? ArtMapping.HatchlingHeight / asp.Height : 0.45f;
                s = Mathf.Lerp(from, 1f, Locomotion.Smooth(0, 1, g / GrowSeconds));
            }
            if (m == adult && grows >= 0)
            {
                ModelSpec asp = ArtMapping.Spec(ArtMapping.KaijuAdult);
                s = Demo.GrowingUp.Size(grows, asp != null && asp.Height > 0 ? ArtMapping.HatchlingHeight / asp.Height : 0.45f);
            }
            GrownRoar(m == adult, k, w, telegraph, simTime, slamAt, grows);
            double hatched = simTime - _hatchAt;
            if (OnHisWay != null) hatched = OnHisWay.Clock(hatched);
            _sinceHatch = hatched;
            bool climbs = isHatchling && hatched >= 0 && m.HasClip(ArtMapping.Hatch);
            if (isHatchling && m.Spec != null && m.Spec.Height > 0) s = ArtMapping.HatchlingHeight / m.Spec.Height;
            if (climbs) s *= HatchGrowth(HatchClipTime(hatched));
            // b13-k (from b12-r): the hatch-picked type draws the same model within 10 % of its size, and tints it.
            KaijuType type = w.Match.Hatched ? KaijuTypes.Type(w) : KaijuType.Elder;
            s *= KaijuTypeLook.Scale(type);
            DrawnType = type;
            if (m == adult) m.SetVariant(KaijuTypeLook.Variant(type));   // b15 Kaiju parts: the type's own part set (ELDER: default)
            // The hatchling keeps the look it has in the egg: no gold edge and no painted pattern of its type.
            ApplyTypeLook(m, type, k.State, w.Match.Hatched && !isHatchling);
            Scale = s;
            m.Transform.localScale = m.BaseScale * s;   // fix/model-scale: set from the stored base, the Kaiju's own models only

            // Drawn yaw: a fast spring toward the sim facing, rate-limited (the sim snaps its facing toward a target).
            double target = facing.eulerAngles.y;
            // fix/movement-shiver-2: the drawn yaw follows the sim facing again. Round 1 steered it by the position change each
            // tick, which includes the crowd's shoves on a standing Kaiju (the hill), so the body twitched toward every push:
            // 27 "view Kaiju yaw reversed" lines in the live matches. The sim facing is now the way its own walk went (shoves
            // excluded) or toward its target, so it is the steady signal. The dead zone below stays.
            if (double.IsNaN(_yaw) || (OnHisWay != null && OnHisWay.Climbing)) { _yaw = target; _yawRate = 0; }
            double yawStep = 0;
            if (dSim > 0)
            {
                double err = Locomotion.Wrap180(target - _yaw);
                if (Math.Abs(err) < YawDeadZoneDeg) err = 0;
                double maxStep = (isHatchling ? HatchlingTurnRateDeg : TurnRateDeg) * dSim;
                yawStep = Math.Max(-maxStep, Math.Min(maxStep, err * (1 - Math.Exp(-YawOmega * dSim))));
                if (Math.Abs(err) > 150 && k.KoIn > 0) yawStep = err;   // knocked out: no spin
                _yaw = _yaw + yawStep;
                YawProbe.SampleYaw(yawStep, simTime, k.X, k.Z);
                double rate = yawStep / dSim;
                _yawRate += (rate - _yawRate) * (1 - Math.Exp(-12 * dSim));
            }
            Quaternion drawn = Quaternion.Euler(0f, (float)_yaw, 0f);

            // Flinch: a tip backwards (the Flinch clip blends on top when the art has it). Lean into the turn.
            double fl = simTime - _flinchAt;
            float flinch = fl >= 0 && fl < FlinchSeconds ? (float)(1 - fl / FlinchSeconds) : 0f;
            double moving = Math.Min(1.0, speed / Math.Max(0.3, me.WalkSpeed));
            double leanTarget = k.KoIn > 0 ? 0 : -Math.Max(-LeanMaxDeg, Math.Min(LeanMaxDeg, _yawRate * 0.035 * (0.35 + 0.65 * moving)));
            if (dSim > 0) _lean += (leanTarget - _lean) * (1 - Math.Exp(-8 * dSim));
            // b11-eh: knocked out = down on its belly. The root tips forward (KaijuDownPose) and slides back so the lying body
            // stays over the sim position; DownPose below rests the belly and chin on the ground and splays the limbs.
            float down = m.Spec != null && m.Spec.FallsByItself ? 0f : KaijuDownPose.Weight(k.KoIn, Demo.KaijuSide.KoLength(w), simTime - _getUpAt, GetUpSeconds);
            DownWeight = down;
            DownRootPitchDeg = KaijuDownPose.RootPitchDeg * down;
            m.SetFacing(drawn * Quaternion.Euler((float)(-FlinchDeg * flinch) + DownRootPitchDeg, 0f, (float)_lean));
            if (down > 0f)
            {
                float bodyH = (m.Spec != null && m.Spec.Height > 0 ? m.Spec.Height : 5f) * s;
                m.Transform.localPosition += (drawn * Vector3.back) * (KaijuDownPose.BackShare * bodyH * down);
            }

            // Stride: turning in place steps too (a 1 u stance swings at |yaw rate| x 1 u).
            double turnSpeed = Math.Abs(_yawRate) * Math.PI / 180.0 * (isHatchling ? 0.5 : 1.0);
            // Turning steps only while (nearly) standing: on the move the stride follows the ground speed. CI run 43491982024:
            // the walk sat at its 3.2 cap while the Kaiju moved ~1.3 u/s (rate needed ~1.4), because a chasing Kaiju turns
            // about 180 deg/s and the turn term (|yaw rate| x 1 u = ~3 u/s) won the max; the planted feet ran backwards at
            // ~2.3x the body speed (slide 1.27 u/u). Pivot steps also use the half stance (0.5 u), not 1 u.
            double stepSpeed = speed >= WalkFull ? speed : Math.Max(speed, 0.5 * turnSpeed);
            LimbPlanter planter = me.Planter;
            // These bodies step round by themselves when they turn on the spot, so the walk follows the ground alone; it goes as slowly as
            // the ground does, stops with it, and mixes in and out softly.
            if (planter != null) stepSpeed = speed;
            double slowest = planter == null ? MinWalkRate : speed < 1e-3 ? 0 : SlowestStride;
            double share = Locomotion.Smooth(WalkFrom, WalkFull, stepSpeed);
            _walkShare = planter == null ? share : Toward(_walkShare, share, dSim / WalkEaseSeconds);
            _idleT += dSim * (isHatchling ? 1.25 : 1.0);
            // Cap 3.2: the adult's Walk plants at 0.91 u/s at full size (CI run 4) and it moves at up to 2.6 u/s; a 2.2 cap slid.
            double walkRate = Math.Max(slowest, Math.Min(MaxWalkRate, stepSpeed / Math.Max(1e-3, me.WalkSpeed * s)));
            WalkRate = walkRate;
            LastWalkSpeed = me.WalkSpeed;
            LastStrideMetres = me.WalkSpeed * m.ClipLength(ArtMapping.Walk);
            _prevWalkT = _walkT;
            _walkT += dSim * walkRate;
            bool runs = isHatchling && m.HasClip(ArtMapping.Run);
            if (!runs) _run = 0;
            else
            {
                if (dSim > 0) _run = Toward(_run, stepSpeed > (_run > 0 ? RunUntil : RunFrom) ? 1 : 0, dSim / RunEaseSeconds);
                double runRate = Math.Max(slowest, Math.Min(MaxWalkRate, stepSpeed / Math.Max(1e-3, ArtMapping.HatchlingRunSpeed * s)));
                if (OnHisWay != null && OnHisWay.Away && !OnHisWay.Bounding) _runT = RunFromLanding * m.ClipLength(ArtMapping.Run);
                _prevRunT = _runT;
                _runT += dSim * runRate;
                if (_run >= 0.5)
                {
                    WalkRate = runRate;
                    LastWalkSpeed = ArtMapping.HatchlingRunSpeed;
                    LastStrideMetres = ArtMapping.HatchlingRunSpeed * m.ClipLength(ArtMapping.Run);
                }
            }
            if (_story)
            {
                _gait.Step(dSim, stepSpeed / Math.Max(1e-3, s), slowest, MaxWalkRate);
                WalkRate = _gait.Rate;
                LastWalkSpeed = _gait.Speed;
                LastStrideMetres = _gait.LoopMetres / _gait.Strides;
            }

            m.BeginPose();
            ShookNow = false;
            float walkW = 0f, held = 0f;
            double since = simTime - slamAt, strike = simTime - _strikeAt, roar = simTime - _roarAt, getUp = simTime - _getUpAt;
            float slamLen = m.ClipLength(ArtMapping.Slam), berserkLen = m.ClipLength(ArtMapping.Berserk), roarLen = m.ClipLength(ArtMapping.Roar);
            float koLen = m.ClipLength(ArtMapping.KO);
            double mouthAt = _longRoar ? Demo.GrowingUp.RoarHeard : isHatchling ? HatchlingMouth : AdultMouth;
            float curl = isHatchling ? Demo.GrowingUp.Curl(grows) : 0f;
            bool rises = !isHatchling && grows >= 0 && grows < Demo.GrowingUp.Up && koLen > 0f;
            _risesW = !rises || Growing.Held ? 1f : (float)Toward(_risesW, 0, dSim / 0.25);
            double breath = m.Spec != null && m.Spec.RoarMouthAt > mouthAt ? m.Spec.RoarMouthAt - mouthAt : 0;
            roarLen -= (float)breath;
            const double lead = 2.0 / 30.0;
            string dom;
            // A body without a slam of its own strikes with the claw; without a knock-out it stands while the root tips over (DownPose).
            bool clawSlam = slamLen <= 0f && since >= 0 && since < StrikeSeconds;
            if (clawSlam) strike = strike >= 0 ? Math.Min(strike, since) : since;
            if (k.KoIn > 0 && koLen <= 0f) { PoseGait(m, 1f, 0f); dom = ArtMapping.KO; }
            else if (climbs && hatched < Demo.HatchWalk.Out && k.KoIn <= 0) { m.Pose(ArtMapping.Hatch, HatchClipTime(hatched), 1f, false); dom = ArtMapping.Hatch; }
            else if (k.KoIn > 0) { m.Pose(ArtMapping.KO, Demo.KaijuSide.KoLength(w) - k.KoIn, 1f, false); dom = ArtMapping.KO; }
            else if (telegraph)
            {
                double total = _teleTotal > 0 ? _teleTotal : cfg.Kaiju.SlamTelegraphSeconds;
                double u = Math.Max(0, Math.Min(1, (total - k.TelegraphIn) / Math.Max(1e-3, total)));
                if (m.HasClip(ArtMapping.SlamWindup)) m.Pose(ArtMapping.SlamWindup, u * m.ClipLength(ArtMapping.SlamWindup), 1f, false);
                else m.Pose(ArtMapping.Swipe, u * Math.Max(0, (me.SwipeContact >= 0 ? me.SwipeContact : 0.1) - lead), 1f, false);
                dom = ArtMapping.SlamWindup;
            }
            else if (k.MeleeWindupIn > 0)
            {
                // The wind-up runs over the sim's real wind-up (MeleeWindupLen ticks, floored to 0.45 real s), not the
                // config's 11: with 11 the pose sat at frame 0 for most of a 27-tick wind-up and then snapped.
                int len = Math.Max(1, _windupLen > 0 ? _windupLen : (int)Math.Round(cfg.Kaiju.MeleeWindupTicks));
                double u = Math.Max(0, Math.Min(1, (len - k.MeleeWindupIn) / (double)len));
                if (m.HasClip(ArtMapping.SwipeWindup)) { m.Pose(ArtMapping.SwipeWindup, u * m.ClipLength(ArtMapping.SwipeWindup), 1f, false); dom = ArtMapping.SwipeWindup; }
                else if (m.HasClip(ArtMapping.Swipe))
                {
                    double c = me.SwipeContact >= 0 ? me.SwipeContact : 0.1;
                    m.Pose(ArtMapping.Swipe, u * Math.Max(0, c - lead), 1f, false);
                    dom = ArtMapping.Swipe;
                }
                else { m.Pose(ArtMapping.Roar, u * m.ClipLength(ArtMapping.Roar), 1f, false); dom = ArtMapping.Roar; }
            }
            else if (since >= 0 && SlamTime(since, me.SlamContact, lead) < slamLen - 1e-3)
            {
                m.Pose(ArtMapping.Slam, SlamTime(since, me.SlamContact, lead), 1f, false);
                dom = ArtMapping.Slam;
            }
            else if (strike >= 0 && strike < StrikeSeconds && StrikeClip(m, me, out string sc, out double sct))
            {
                double t = Math.Max(0, sct - lead) + strike;
                float wgt = (float)Math.Min(1, (StrikeSeconds - strike) / 0.15);
                walkW = (float)_walkShare;
                if (walkW > 0f && m.HasUpperLayer && m.PoseUpper(sc, Math.Min(t, m.ClipLength(sc) - 1e-3), 1f, false))
                {
                    // Moving again after the swing: the legs keep the stride, the swing finishes on the torso and arms.
                    m.UpperWeight = wgt;
                    PoseGait(m, 1f - walkW, walkW);
                }
                else
                {
                    m.Pose(sc, Math.Min(t, m.ClipLength(sc) - 1e-3), wgt, false);
                    walkW *= 1f - wgt;
                    PoseGait(m, 1f - wgt - walkW, walkW);
                }
                dom = clawSlam ? ArtMapping.Slam : sc;
            }
            else if (getUp >= 0 && getUp < GetUpSeconds && koLen > 0f)
            {
                // Get up: the knock-out fall played backwards, blending into the idle.
                double u = getUp / GetUpSeconds;
                m.Pose(ArtMapping.KO, koLen * (1 - u), (float)(1 - u * 0.5), false);
                PoseGait(m, (float)(u * 0.5), 0f);
                dom = ArtMapping.KO;
            }
            else if (curl > 0f)
            {
                // It curls up as it lay in the shell.
                walkW = (float)_walkShare * (1f - curl);
                m.Pose(ArtMapping.Hatch, HatchClipFrom, curl, false);
                PoseGait(m, (1f - curl) - walkW, walkW);
                dom = ArtMapping.Hatch;
            }
            else if (rises)
            {
                // The fall of the knock-out backwards: on its chest between its fists, up, half back down, and on its feet. HeavyRise does the stumble.
                held = _risesW * (float)Math.Min(1, (Demo.GrowingUp.Up - grows) / 0.15);
                walkW = (float)_walkShare * (1f - held);
                m.Pose(ArtMapping.KO, koLen * (RisenShare + (DownShare - RisenShare) * Demo.GrowingUp.Low(grows)), held, false);
                PoseGait(m, (1f - held) - walkW, walkW);
                dom = held >= 0.5f ? ArtMapping.KO : walkW >= 0.5f ? ArtMapping.Walk : ArtMapping.Idle;
            }
            else if (roar >= 0 && roar < roarLen)
            {
                walkW = (float)_walkShare;
                float fade = (float)Math.Min(1, (roarLen - roar) / 0.2);
                if (breath > 0) fade *= (float)Math.Min(1, roar / RoarFadeIn);
                if (walkW > 0f && m.HasUpperLayer && m.PoseUpper(ArtMapping.Roar, roar + breath, 1f, false))
                {
                    // Roaring on the move: full roar on the torso, head and jaw over an unbroken stride.
                    m.UpperWeight = fade;
                    PoseGait(m, 1f - walkW, walkW);
                    dom = ArtMapping.Roar;
                }
                else
                {
                    float rw = (walkW > 0.3f ? RoarWhileMoving : 1f) * fade;
                    m.Pose(ArtMapping.Roar, roar + breath, rw, false);
                    PoseGait(m, (1f - rw) * (1f - walkW), (1f - rw) * walkW);
                    walkW *= 1f - rw;
                    dom = rw >= 0.5f ? ArtMapping.Roar : walkW > 0.5f ? ArtMapping.Walk : ArtMapping.Roar;
                }
            }
            else if (BerserkFor(simTime - berserkAt, hatched, climbs) is double wild && wild >= 0 && wild < berserkLen)
            {
                walkW = isHatchling ? (float)_walkShare : 0f;   // the baby holds its head standing; its feet never slide
                m.Pose(ArtMapping.Berserk, wild, 1f - walkW, false);
                if (walkW > 0f) PoseGait(m, 0f, walkW);
                dom = walkW >= 0.5f ? (_run >= 0.5 ? ArtMapping.Run : ArtMapping.Walk) : ArtMapping.Berserk;
            }
            else
            {
                // Landed: running off ends the climb's last part at once, standing still plays it to its end.
                double left = climbs ? m.ClipLength(ArtMapping.Hatch) - HatchClipTime(hatched) : 0;
                if (Demo.HatchMoment.Now) left = Math.Min(left, HatchRoar - HatchlingMouth - hatched);   // he stands for the roar
                walkW = (float)_walkShare;
                if (left <= 0) _hatchW = 0;
                else if (walkW > 0f && dSim > 0) _hatchW = Toward(_hatchW, 0, dSim / HatchOutSeconds);
                float hatchW = left > 0 ? (float)Math.Min(_hatchW, left / HatchEndSeconds) : 0f;
                if (hatchW > 0f) m.Pose(ArtMapping.Hatch, HatchClipTime(hatched), hatchW, false);
                walkW *= 1f - hatchW;
                float idleW = 1f - hatchW - walkW, doing = 0f;
                if (isHatchling && m.HasClip(ArtMapping.LookAround))
                {
                    bool stands = walkW <= 0f && left <= 0 && (OnHisWay == null || !OnHisWay.Away);
                    double lookLen = m.ClipLength(ArtMapping.LookAround), shakeLen = Math.Max(0, m.ClipLength(ArtMapping.Hatch) - HatchClipLands);
                    int was = Standing(_standT, lookLen, shakeLen, out _, out _);
                    _standT = stands ? _standT + dSim : 0;
                    int what = Standing(_standT, lookLen, shakeLen, out double at, out doing);
                    doing *= idleW;
                    ShookNow = what == 2 && was != 2;
                    if (doing > 0f) m.Pose(what == 1 ? ArtMapping.LookAround : ArtMapping.Hatch, what == 1 ? at : HatchClipLands + at, doing, false);
                }
                PoseGait(m, idleW - doing, walkW);
                dom = hatchW >= 0.5f ? ArtMapping.Hatch : walkW >= 0.5f ? (_run >= 0.5 ? ArtMapping.Run : ArtMapping.Walk) : ArtMapping.Idle;
            }
            if (flinch > 0f && m.HasClip(ArtMapping.Flinch)) m.Pose(ArtMapping.Flinch, fl, flinch * 0.6f, false);
            Dominant = dom;
            _lockWalkW = walkW;
            bool wrote = m.Evaluate(true);

            if (_roarSoundPending && simTime >= _roarSoundAt)
            {
                _roarSoundPending = false;
                bool wild = k.State == KaijuState.Berserk;
                SoundDirector.PlayCueAt(KaijuVoice.RoarOf(isHatchling, wild), k.X, k.Z, _roarGain, isHatchling && wild ? BabyWildPitch : isHatchling ? 1f : _roarPitch);
            }
            Voice(w, k, simTime, dSim, yawStep, hatched, isHatchling, telegraph, dom);

            if (wrote) Procedural(m, w, k, dSim, flinch, isHatchling, drawn);
            if (planter == null) { if (wrote && !LimbPlanter.Knows(m.Spec)) LockFeet(m, dSim); }
            else if (!wrote) planter.Reset();
            else
            {
                bool climbing = curl > 0f || (climbs && hatched < Demo.HatchWalk.Out) || (OnHisWay != null && OnHisWay.Bounding), claw = dom == ArtMapping.Swipe;
                bool own = down <= 0f && !climbing && (dom == ArtMapping.Idle || dom == ArtMapping.Walk || dom == ArtMapping.Run || dom == ArtMapping.Roar || dom == ArtMapping.Hatch);
                if (held > 0f) HeavyRise.Apply(m, planter, grows, held);
                planter.Apply(own || (claw && down <= 0f), own, speed < 1e-3 && _walkShare < 0.02, dSim);
            }
            if (wrote && down > 0f) DownPose(m, down, drawn, s);
            else DownChinHeight = float.NaN;

            // Footfalls on the measured contacts of the Walk clip (the force bus makes the shake, dust and thud).
            float walkLen = m.ClipLength(ArtMapping.Walk);
            int main = _gait.Main;
            bool running = _run >= 0.5;
            double[] lands = _story ? KaijuGait.Landings[main] : running ? ArtMapping.HatchlingRunLands : me.Contacts;
            if (running) walkLen = m.ClipLength(ArtMapping.Run);
            if (walkW > 0.5f && walkLen > 0f && lands.Length > 0 && dSim > 0)
            {
                double p0 = _story ? _gait.LastShareOf(main) : Locomotion.Frac((running ? _prevRunT : _prevWalkT) / walkLen);
                double p1 = _story ? _gait.ShareOf(main) : Locomotion.Frac((running ? _runT : _walkT) / walkLen);
                for (int i = 0; i < lands.Length; i++)
                {
                    if (!Locomotion.Crossed(p0, p1, lands[i])) continue;
                    bool leftStep = _story ? KaijuGait.LandingFoot(i) == 0 : running ? i == 0 : i < me.ContactFoot.Length ? me.ContactFoot[i] == 0 : (i & 1) == 0;
                    Transform foot = m.Bone(leftStep ? "Foot_L" : "Foot_R");
                    bool adultStep = m == adult;
                    Steps++;
                    Footfalls.Emit(new Footfall { Tick = w.Tick, Actor = -2, Kind = FootfallKind.KaijuStep,
                        Position = foot != null ? foot.position : m.Transform.position,
                        Strength = Footfalls.KaijuStepStrength * (adultStep ? 1f : 0.5f), Radius = Footfalls.KaijuStepRadius * (adultStep ? 1f : 0.5f),
                        Left = leftStep, Team = TeamId.Azure });
                }
            }
        }

        /// <summary>Where in the KO clip the grown one still stands, and where it lies on its chest (share of the clip).</summary>
        const float RisenShare = 0.22f, DownShare = 0.56f;
        float _risesW = 1f;

        /// <summary>The grown one's own first moments: each fist that takes the weight is heard, then its one roar, unless it strikes.</summary>
        void GrownRoar(bool grown, Kaiju k, World w, bool telegraph, double simTime, double slamAt, double u)
        {
            if (!grown || !(u >= 0)) { _grewRoared = false; _setDown = 0; return; }
            int down = HeavyRise.Thuds(u);
            if (down > _setDown)
            {
                _setDown = down;
                Footfalls.Emit(new Footfall { Tick = w.Tick, Actor = -2, Kind = FootfallKind.KaijuStep, Position = Growing.At,
                    Strength = Footfalls.KaijuStepStrength * (down > 2 ? 0.5f : 1f), Radius = Footfalls.KaijuStepRadius * (down > 2 ? 0.5f : 1f), Left = (down & 1) == 1, Team = TeamId.Azure });
            }
            if (_grewRoared || u < Demo.GrowingUp.RoarAt) return;
            if (telegraph || k.MeleeWindupIn > 0 || k.KoIn > 0 || simTime - slamAt < StrikeSeconds || simTime - _strikeAt < StrikeSeconds) return;   // as soon as its hands are free
            _grewRoared = true;
            StartRoar(simTime, 0.94f, 1f, true, Demo.GrowingUp.RoarHeard);
            _longRoar = true;
        }

        /// <summary>Seconds into the Berserk clip (pure): from the moment it went wild, but one that hatches wild first climbs out and goes its
        /// way; negative = not yet.</summary>
        public static double BerserkFor(double sinceWild, double hatched, bool climbs) =>
            climbs ? Math.Min(sinceWild, hatched - Demo.HatchWalk.Arrives) : sinceWild;

        /// <summary>The baby stays past its time (ArtMapping.HatchlingSeconds) while it falls, and while it gets up again: the grown one takes
        /// over from a body that lies flat or stands (pure). koIn: knock-out seconds left; sinceUp: seconds since it ended.</summary>
        public static bool BabyStays(double koIn, double koSeconds, double koClip, double sinceUp) =>
            koIn > 0 ? koSeconds - koIn < koClip : sinceUp >= 0 && sinceUp < GetUpSeconds;

        /// <summary>The same for this match's kaiju. The end of the knock-out may not have been seen yet: _lastKo is still running then.</summary>
        public bool Stays(ModelView baby, World w, double simTime)
        {
            if (baby == null || baby.Spec == null || !baby.Spec.FallsByItself) return false;
            double up = _lastKo > 0 && w.Kaiju.KoIn <= 0 ? 0 : simTime - _getUpAt;
            return BabyStays(w.Kaiju.KoIn, Demo.KaijuSide.KoLength(w), baby.ClipLength(ArtMapping.KO), up);
        }

        /// <summary>The corrupted roar, as high as a baby has it.</summary>
        const float BabyWildPitch = 1.4f;
        /// <summary>Metres to the side of him where the voices he hears seem to be.</summary>
        const double WhisperAway = 7;
        int _whisperSide = 1;

        /// <summary>His small sounds: what he says between the big moments, the stones that grind when he turns, and both feet on the
        /// ground after the leap from the egg.</summary>
        void Voice(World w, Kaiju k, double simTime, double dSim, double yawStep, double hatched, bool isHatchling, bool telegraph, string dom)
        {
            if (k.State == KaijuState.Egg || dSim <= 0) return;
            float size = isHatchling ? 0.5f : 1f;
            if (k.KoIn <= 0 && _grind.Step(yawStep, dSim, out float grind))
                SoundDirector.PlayCueAt("stone_turn", k.X, k.Z, grind * RockWeight.Gain(size), RockWeight.Rate(size));
            if (isHatchling && !_landed && hatched >= Demo.HatchWalk.Out)
            {
                _landed = true;
                if (hatched < Demo.HatchWalk.Out + 0.3)
                    Footfalls.Emit(new Footfall { Tick = w.Tick, Actor = -2, Kind = FootfallKind.KaijuStep,
                        Position = OnHisWay != null && OnHisWay.Away ? OnHisWay.At : SimSpace.ToWorld(k.X, GroundHeight.Body(w.Map, k.X, k.Z), k.Z),
                        Strength = Footfalls.KaijuStepStrength * size, Radius = Footfalls.KaijuStepRadius * size, Left = true, Team = TeamId.Azure });
            }
            if (isHatchling && OnHisWay != null && OnHisWay.Down != _bounds)
            {
                bool down = OnHisWay.Down > _bounds && hatched < Demo.HatchWalk.Arrives + 0.3;
                _bounds = OnHisWay.Down;
                if (down)
                    Footfalls.Emit(new Footfall { Tick = w.Tick, Actor = -2, Kind = FootfallKind.KaijuStep,
                        Position = OnHisWay.Away ? OnHisWay.At : SimSpace.ToWorld(k.X, GroundHeight.Body(w.Map, k.X, k.Z), k.Z),
                        Strength = Footfalls.KaijuStepStrength * BoundStep, Radius = Footfalls.KaijuStepRadius * BoundStep, Left = (_bounds & 1) == 0, Team = TeamId.Azure });
            }
            if (ShookNow) SoundDirector.PlayCueAt("baby_shake", k.X, k.Z);
            if (!isHatchling && !_story || !DemoHooks.On(w)) return;
            bool busy = k.KoIn > 0 || telegraph || k.MeleeWindupIn > 0 || k.State == KaijuState.Berserk || dom == ArtMapping.Roar || dom == ArtMapping.Slam || w.Match.Phase == MatchPhase.Ended;
            string say = _voice.Step(simTime, isHatchling, hatched, Awake, _confused, busy);
            if (say == null) return;
            SoundDirector.PlayCueAt(say, k.X, k.Z);
            if (say != KaijuVoice.Murmur) return;
            // The voices in his head come from one side, then from the other.
            _whisperSide = -_whisperSide;
            SoundDirector.PlayCueAt("kaiju_whisper", k.X + WhisperAway * _whisperSide, k.Z, (float)_confused, 1f);
        }

        /// <summary>
        /// The new grown kaiju wakes up: it stumbles for the first seconds after it first appears in a match (once, not after every
        /// knock-out), and only when it is awake does the corruption in it show in its moves. The number is the one the match shows.
        /// </summary>
        void WakeAndConfuse(ModelView m, ModelView adult, World w, double simTime, double dSim)
        {
            _story = m == adult && m.HasClip(KaijuGait.WakeWalk);
            if (!_story) { Awake = 1; return; }
            if (_gaitModel != m)
            {
                _gaitModel = m;
                for (int i = 0; i < KaijuGait.Walks.Length; i++) _gait.SetLength(i, m.ClipLength(KaijuGait.Walks[i]));
                Worried.Bind(m);
            }
            double number = DemoHooks.CorruptionNumber(w) / (double)DemoHooks.CorruptionMax;
            if (double.IsNaN(_adultSeenAt))
            {
                _adultSeenAt = simTime;
                _idleT = 0;
                _purple = number;
                _confused = 0;
                _gait.Reset();
                _struck = false;
            }
            double firm = DemoHooks.KaijuFirm(w, simTime);
            _struck |= w.Kaiju.TelegraphIn > 0 || w.Kaiju.MeleeWindupIn > 0;
            if (!double.IsNaN(firm)) Awake = firm;   // the waking rule says when it can strike, and the walk says the same
            else if (!Demo.HatchMoment.Now) Awake = KaijuGait.Awake(simTime - _adultSeenAt);
            else Awake = _struck ? Toward(Awake, 1, dSim / RousedSeconds) : KaijuGait.Firm(simTime - _adultSeenAt - Demo.GrowingUp.Over);
            if (dSim > 0)
            {
                _purple = Toward(_purple, number, dSim / PurpleSeconds);
                _confused = Awake < 1 ? 0 : Toward(_confused, _purple, dSim / KaijuGait.CorruptEaseSeconds);
            }
            _gait.Choose(Awake, _confused);
        }

        /// <summary>Without the waking rule it may strike at any time: a blow of its own wakes it, this fast.</summary>
        const double RousedSeconds = 0.5;
        bool _struck;

        ModelView _baby;
        double _babyFear;
        /// <summary>The baby's worried look: behind the switch KaijuLook.FrightenedBaby.</summary>
        public readonly WorriedFace WorriedBaby = new WorriedFace();

        /// <summary>The baby of a corrupted egg is unsure and frightened from its first moment, by the number the match shows.</summary>
        void Frighten(ModelView baby, World w, double dSim)
        {
            if (baby == null || !KaijuLook.Fear) { if (_baby != null) { WorriedBaby.Show(0); _baby = null; } return; }
            double number = DemoHooks.CorruptionNumber(w) / (double)DemoHooks.CorruptionMax;
            if (_baby != baby)
            {
                _baby = baby;
                _babyFear = number;
                WorriedBaby.Bind(baby);
            }
            else if (dSim > 0) _babyFear = Toward(_babyFear, number, dSim / PurpleSeconds);
            WorriedBaby.Show(_babyFear);
        }

        static double Toward(double from, double to, double step) => from < to ? Math.Min(to, from + step) : Math.Max(to, from - step);

        /// <summary>Standing and walking, with the given weights: the plain two clips, or the new grown kaiju's mix.</summary>
        void PoseGait(ModelView m, float idle, float walk)
        {
            if (!_story)
            {
                m.Pose(ArtMapping.Idle, _idleT, idle, true);
                m.Pose(ArtMapping.Walk, _walkT, walk * (float)(1 - _run), true);
                if (_run > 0) m.Pose(ArtMapping.Run, _runT, walk * (float)_run, true);
                return;
            }
            for (int i = 0; i < KaijuGait.Idles.Length; i++)
                if (_gait.Idle[i] > 0) m.Pose(KaijuGait.Idles[i], _idleT, idle * (float)_gait.Idle[i], true);
            for (int i = 0; i < KaijuGait.Walks.Length; i++)
                if (_gait.Walk[i] > 0) m.Pose(KaijuGait.Walks[i], _gait.Seconds(i), walk * (float)_gait.Walk[i], true);
        }

        // The new grown kaiju's colours: one block, written when its side or corruption changes.
        MaterialPropertyBlock _paint;
        int _paintKey = -1, _paintPurple = -1;
        /// <summary>The grown kaiju's worried look, driven by the same number as the purple.</summary>
        public readonly WorriedFace Worried = new WorriedFace();

        int _paintGlow;

        /// <summary>The light of growing up in its own crystals, in the colours of its side: 0 (as painted) to 1. Steps of a hundredth.</summary>
        int GrowGlow => double.IsNaN(Growth) ? 0 : Mathf.RoundToInt(100f * Demo.GrowingUp.Light(Growth, Effects.FeelGate.ReduceFlashing));

        static void GlowUp(MaterialPropertyBlock b, KaijuState state, int glow, bool fromNobodys)
        {
            float k = glow / 100f;
            KaijuLook side = state == KaijuState.Azure ? KaijuLook.Azures : state == KaijuState.Crimson ? KaijuLook.Crimson : state == KaijuState.Berserk ? KaijuLook.Wild : KaijuLook.Nobodys;
            float turned = fromNobodys ? Mathf.Clamp01(k / 0.45f) : 1f;
            Vector4 c = Vector4.Lerp(KaijuLook.Nobodys.Glow, side.Glow, turned) * (1f + 0.9f * k);
            c.w = Dressing.PaintedEgg.SeamsToo;
            KaijuLook.SetCrystals(b, c, Vector4.Lerp(KaijuLook.Nobodys.Light, side.Light, turned));
        }

        void ApplyPainted(ModelView m, KaijuState state)
        {
            int glow = GrowGlow;
            int key = (int)state, purple = Mathf.RoundToInt((float)_purple * 200f);
            if (key == _paintKey && purple == _paintPurple && glow == _paintGlow) return;
            if (_paint == null) _paint = new MaterialPropertyBlock();
            if (key != _paintKey || (glow == 0 && _paintGlow != 0))
            {
                _paint.Clear();
                // No _KaijuGlow here: it lays the type's gold over every facet that turns away from the lens, and on this body of flat
                // plates that is a wide gold edge on each of them.
                _paint.SetVector(KaijuTypeLook.ToneProperty, Vector4.one);
                KaijuLook.Of(state).Apply(_paint, purple / 200f);
            }
            else KaijuLook.SetCorruption(_paint, purple / 200f);
            if (glow > 0) GlowUp(_paint, state, glow, false);
            _paintGlow = glow;
            _paintKey = key;
            _paintPurple = purple;
            Renderer[] rs = m.Renderers;
            for (int i = 0; i < rs.Length; i++) if (rs[i] != null) rs[i].SetPropertyBlock(_paint);
            Worried.Show(purple / 200.0);
        }

        // b12-r: the type look (one property block, reused; written only when the type or the neutral flag changes).
        MaterialPropertyBlock _typeBlock;   // created on the first typed pose (never in a MonoBehaviour field initializer)
        ModelView _lookModelA, _lookModelB;
        int _lookKeyA = -1, _lookKeyB = -1;

        /// <summary>The type the last pose drew (STANDARD before the hatch).</summary>
        public KaijuType DrawnType { get; private set; }

        /// <summary>
        /// b12-r: the type tint on the Kaiju's own renderers. Before the hatch it is cleared (today's egg / hatchling look).
        /// b14 polish (Kaiju readability at night): once hatched EVERY type, ELDER included, takes its look: the body bands
        /// lifted (KaijuTypeLook.BodyLift: a lighter value that separates from the dark ground), a soft fresnel emissive and a
        /// per-type glow pattern in the type hue (_KaijuGlow / _KaijuPattern, CMToonCommon.hlsl), and while NEUTRAL the
        /// crystals (team-glow code 6) take the type colour; an owned or berserk Kaiju keeps its allegiance glow on the crystals
        /// and its hard rim, so the side still reads. No allocation: one block, applied only on a change. The renderers leave
        /// the SRP Batcher while tinted (same draw calls: one Kaiju).
        /// </summary>
        void ApplyTypeLook(ModelView m, KaijuType type, KaijuState state, bool hatched)
        {
            if (m == null) return;
            if (m.Spec?.GlowMap != null) { ApplyPainted(m, state); return; }
            int key = !hatched ? 0 : 10 + (int)type * 2 + (state == KaijuState.Neutral ? 1 : 0);
            int fear = m == _baby ? Mathf.RoundToInt(KaijuLook.Purple(_babyFear) * 100f) : 0;
            int glow = m.Spec != null && m.Spec.Key == ArtMapping.KaijuHatchling ? GrowGlow : 0;
            key += fear * 1000 + glow * 1000000;
            // Two models take the look (hatchling and adult): remember the last key per model.
            if (m != _lookModelA && m != _lookModelB)
            {
                if (_lookModelA == null) { _lookModelA = m; _lookKeyA = -1; }
                else { _lookModelB = m; _lookKeyB = -1; }
            }
            bool isA = m == _lookModelA;
            if ((isA ? _lookKeyA : _lookKeyB) == key) return;
            if (isA) _lookKeyA = key;
            else _lookKeyB = key;
            if (_typeBlock == null) _typeBlock = new MaterialPropertyBlock();
            _typeBlock.Clear();
            // b15 view polish r2: an unhatched Kaiju is still a Kaiju to CM/Toon (_KaijuTone.a above 0: no character gain,
            // half the time-of-day grade), with the identity tone
            if (!hatched) _typeBlock.SetVector(KaijuTypeLook.ToneProperty, KaijuTypeLook.ToneVector(KaijuType.Elder));
            if (fear > 0) KaijuLook.SetFear(_typeBlock, fear / 100f);
            if (glow > 0) GlowUp(_typeBlock, state, glow, true);
            if (hatched)
            {
                // b15 Kaiju parts: a model with part sets carries the type in its geometry and palette (bark, horns, logs,
                // sail): no body tint, no painted glow pattern (the plates and vents are modelled, code 2), and a half lift
                // (its palette is authored a value step above the old dark slate). The soft fresnel in the type hue stays.
                bool parts = m.Spec?.Variants != null && m.Spec.Variants.Length > 0;
                // b15 wave-two combine (one lift, not two): the world look's character band + gain (CMToon charW, rim above
                // 0) already lifts every character, the Kaiju included, so a parts model takes NO extra band lift here (the
                // material's own ratios and lit multiplier stand), and a model without part sets keeps only its type tint
                // (BodyRatio) without the b14 value lift (LitLift / MidLift / ShadowLift). The lift constants are kept for the
                // in-Editor value probe (EDITOR-CHECKLIST: Kaiju brightness) in case the world look's lift alone reads flat.
                // b15 Editor review (2026-11-21): the world look's lift alone read flat on the adult parts model: body minus
                // ground -0.03 to -0.21 at Day/Dusk and -0.03 to +0.05 at Night on the hill (bars +0.12 / +0.15), so the
                // parts lift is back (checklist 0.4 fallback). Models without part sets keep only their type tint.
                // b15 view polish (Editor review item 1): the root cause was that the Kaiju had NO rim, so CM/Toon never gave
                // it the character lift at all (ArtMapping.KaijuRim). With the rim on, the world look's character lift is THE
                // one lift path; the uniform parts lift is gone, and only a palette VALUE correction stays for the two dark
                // palettes (BRUTE's brown hide, MIRE's slate): KaijuTypeLook.PaletteValue, identity for ELDER, GROVE, TIMBER.
                // b15 view polish r2 (Editor review round 2): that palette value lift washed BRUTE and MIRE pale (28..47% of
                // body pixels clipped). Gone: each type's identity is its tone (KaijuTypeLook.Tone, _KaijuTone, set below
                // for every state), at a mid value that never clips.
                if (!parts)
                {
                    Vector4 body = KaijuTypeLook.BodyRatio(type);
                    _typeBlock.SetVector("_MidRatio", body);
                    _typeBlock.SetVector("_ShadowRatio", body);
                }
                _typeBlock.SetVector(KaijuTypeLook.ToneProperty, KaijuTypeLook.ToneVector(type));
                Color g = ArtMaterials.Hex(KaijuTypeLook.GlowHex(type));
                g.a = KaijuTypeLook.GlowStrength;
                _typeBlock.SetColor("_KaijuGlow", g);
                _typeBlock.SetFloat("_KaijuPattern", parts ? 0f : KaijuTypeLook.Pattern(type));
                if (state == KaijuState.Neutral && type != KaijuType.Elder)
                {
                    Color crystal = ArtMaterials.Hex(KaijuTypeLook.CrystalHex(type));
                    _typeBlock.SetColor("_TeamGlow", crystal);
                    if (parts) _typeBlock.SetColor("_TeamCloth", crystal);   // the team plates (code 8) read the type while neutral
                }
            }
            Renderer[] rs = m.Renderers;
            for (int i = 0; i < rs.Length; i++)
            {
                if (rs[i] == null) continue;
                rs[i].SetPropertyBlock(_typeBlock);
            }
        }

        /// <summary>Forget every edge and spring (a new match): the next hatch roars again.</summary>
        public void Reset()
        {
            _paintKey = _paintPurple = -1;
            _grewRoared = _longRoar = false;
            _setDown = 0;
            _adultSeenAt = double.NaN;
            _purple = _confused = 0;
            _lookKeyA = _lookKeyB = -1;   // b12-r: rewrite the type look on the next pose
            _upRoar = false;
            _strikeAt = _flinchAt = _growAt = _roarAt = _getUpAt = _hatchAt = double.NegativeInfinity;
            _teleTotal = _lastTeleIn = 0;
            _lastWindup = _windupLen = 0;
            _lastHp = double.NaN;
            _pinned[0] = _pinned[1] = false;
            _pinW[0] = _pinW[1] = 0f;
            _lockModel = null;
            _lastKo = _lastKoAt = 0;
            _lastState = KaijuState.Egg;
            _roarPending = _roarSoundPending = false;
            _yaw = double.NaN;
            _yawRate = _lean = _tail = _look = 0;
            _run = _hatchW = _walkShare = 0;
            foreach (Measured r in _measured.Values) r.Planter?.Reset();
            _lastTick = -1;
        }

        bool _upRoar;

        void StartRoar(double simTime, float pitch, float gain, bool animate, double soundIn = 0)
        {
            _longRoar = false;
            _roarSoundAt = simTime + soundIn;
            if (animate) _roarAt = simTime;
            _roarPitch = pitch;
            _roarGain = gain;
            _roarSoundPending = true;
            Roars++;
        }

        /// <summary>
        /// Secondary motion on the evaluated pose (the graph rewrites every bone each frame, so nothing accumulates): the
        /// tail lags the turn, the neck and head look toward the target, a hit jerks the head back.
        /// </summary>
        // ---- foot locking (fix/kaiju-alive-1, CI run 43493373067): the Kaiju's Walk is a heavy stomp whose planted foot
        // barely sweeps back (the slide read ~1.0 u/u at every playback rate: the planted foot travelled with the body).
        // The weight-bearing foot is pinned where it landed: its thigh is aimed at the pin (the rig's leg is Thigh -> Foot,
        // one bone, so an aim is the whole IK), the correction capped at MaxLockDeg (40 halved the slide to 0.49 in run 43496001979; 70 covers a full stride); it releases when the foot lifts or the
        // pin falls behind by more than a stride, and fades out over LockFade so the swing does not pop.
        // kaiju-walk-1: the adult's Walk now plants at the source (each contact holds its world point through stance at
        // playback 1.0 = 2.6 u/s) and its Foot_L/Foot_R are the real feet at the sole (Thigh > Shin > Foot), so this lock
        // only trims what the clip cannot know: curved paths, blends and rate clamps. The hatchling keeps the old rig.
        public const float MaxLockDeg = 70f, LockFade = 0.08f, ReplantShare = 0.3f;
        readonly Vector3[] _pin = new Vector3[2];
        readonly bool[] _pinned = new bool[2];
        readonly float[] _pinW = new float[2];
        readonly Quaternion[] _lastFix = { Quaternion.identity, Quaternion.identity };
        ModelView _lockModel;
        float _lockWalkW;

        void LockFeet(ModelView m, double dSim)
        {
            if (_lockModel != m) { _lockModel = m; _pinned[0] = _pinned[1] = false; _pinW[0] = _pinW[1] = 0f; }
            Transform tl = m.Bone("Thigh_L"), tr = m.Bone("Thigh_R"), fl = m.Bone("Foot_L"), fr = m.Bone("Foot_R");
            if (tl == null || tr == null || fl == null || fr == null) return;
            float rootY = m.Transform.position.y;
            ModelSpec spec = m.Spec;
            float h = (spec != null && spec.Height > 0 ? spec.Height : 5f) * Scale;
            float yl = fl.position.y - rootY, yr = fr.position.y - rootY;
            float band = 0.02f * h;   // double support: both feet within 2 % of the height of each other
            // Which foot bears the weight: the lower one, or both in double support.
            bool bl = yl <= yr + band, br = yr <= yl + band;
            for (int f = 0; f < 2; f++)
            {
                Transform thigh = f == 0 ? tl : tr, foot = f == 0 ? fl : fr;
                bool bearing = f == 0 ? bl : br, otherBearing = f == 0 ? br : bl;
                Vector3 p = foot.position;
                // Plant on landing while walking; a planted foot stays planted (through a stop, too) until it lifts AND the
                // other foot has the weight, so the body is never left with no foot down.
                // Its run leaves the ground with both feet and its planted feet already keep pace: a pin would hold it back in the air.
                if (_run > 0) _pinned[f] = false;
                else if (!_pinned[f] && bearing && _lockWalkW > 0.05f) { _pinned[f] = true; _pin[f] = p; _pinW[f] = 1f; _lastFix[f] = Quaternion.identity; }
                else if (_pinned[f] && !bearing && otherBearing) _pinned[f] = false;
                if (_pinned[f])
                {
                    Vector3 off = new Vector3(_pin[f].x - p.x, 0f, _pin[f].z - p.z);
                    if (off.magnitude > ReplantShare * h) { _pin[f] = p; off = Vector3.zero; }   // a stride behind: re-plant
                    Vector3 hip = thigh.position;
                    Vector3 from = p - hip, to = p + off - hip;
                    _lastFix[f] = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(from, to), MaxLockDeg);
                    _pinW[f] = 1f;
                }
                else _pinW[f] = Mathf.Max(0f, _pinW[f] - (float)dSim / LockFade);   // out over 2 to 3 frames
                if (_pinW[f] > 0f) thigh.rotation = Quaternion.Slerp(Quaternion.identity, _lastFix[f], _pinW[f]) * thigh.rotation;
            }
        }

        double _sinceHatch = double.PositiveInfinity;

        void Procedural(ModelView m, World w, Kaiju k, double dSim, float flinch, bool hatchling, Quaternion drawn)
        {
            Quaternion parent = m.Transform.parent != null ? m.Transform.parent.rotation : Quaternion.identity;
            Vector3 up = parent * Vector3.up;
            double tailTarget = k.KoIn > 0 ? 0 : -Math.Max(-TailMaxDeg, Math.Min(TailMaxDeg, _yawRate * 0.12));
            double lookTarget = 0;
            int t = k.MeleeWindupIn > 0 ? k.MeleeTargetId : k.TargetId;
            if (k.KoIn <= 0 && t >= 0 && t < w.ActorCount)
            {
                double dx = w.X[t] - k.X, dz = w.Z[t] - k.Z;
                if (dx * dx + dz * dz > 0.25)
                {
                    double want = SimSpace.YawDeg(Math.Atan2(dz, dx));
                    lookTarget = Math.Max(-LookMaxDeg, Math.Min(LookMaxDeg, Locomotion.Wrap180(want - _yaw)));
                }
            }
            bool waking = hatchling && Demo.HatchMoment.Now && k.KoIn <= 0 && _sinceHatch >= 0 && _sinceHatch < Demo.HatchStory.Awake;
            if (waking && _sinceHatch < Demo.HatchStory.Roars) lookTarget = Demo.HatchStory.Look(_sinceHatch);   // his first look at the world
            // Then he finds the player; the grown one finds him again when it roars.
            bool finds = waking && _sinceHatch >= Demo.HatchStory.FindsYou && _sinceHatch < Demo.HatchStory.LeavesYou || Growth >= Demo.GrowingUp.RoarAt;
            if (finds && Demo.HatchMoment.ToPlayer(w, m.Transform.position.x, -m.Transform.position.z, out double you))
                lookTarget = Math.Max(-LookMaxDeg, Math.Min(LookMaxDeg, Locomotion.Wrap180(you - _yaw)));
            // kaiju-walk-1: the head leads a turn (looks where the body is turning, HeadLeadSeconds ahead), the tail lags it.
            if (k.KoIn <= 0) lookTarget = Math.Max(-LookMaxDeg, Math.Min(LookMaxDeg, lookTarget + _yawRate * HeadLeadSeconds));
            if (dSim > 0)
            {
                _tail += (tailTarget - _tail) * (1 - Math.Exp(-(hatchling ? 9 : 6) * dSim));
                _look += (lookTarget - _look) * (1 - Math.Exp(-(hatchling ? 10 : 6) * dSim));
            }
            Turn(m.Bone("Tail1"), up, _tail * 0.3);
            Turn(m.Bone("Tail2"), up, _tail * 0.35);
            Turn(m.Bone("Tail3"), up, _tail * 0.35);
            if (waking)
            {
                Demo.HatchStory.Stumble(_sinceHatch, OnHisWay != null && OnHisWay.Bounding ? 1 : _walkShare, out float sway, out float ahead);
                Transform back = m.Bone("Spine");
                Turn(back, parent * (drawn * Vector3.forward), sway);
                Turn(back, parent * (drawn * Vector3.right), ahead);
                Turn(m.Bone("Head"), parent * (drawn * Vector3.forward), -0.6 * sway);   // the head tries to stay level
            }
            Turn(m.Bone("Neck"), up, _look * 0.4);
            Turn(m.Bone("Head"), up, _look * 0.6);
            // rig-kaiju-2: no face atlases on the green-crystal adult, so its face is the jaw and the head (view only).
            ModelSpec spec = m.Spec;
            if (spec != null && spec.VertexColourFace)
            {
                FacePose(Face, out double fj, out double fp, out double fr);
                if (dSim > 0)
                {
                    double a = 1 - Math.Exp(-FaceRate * dSim);
                    _faceJaw += (fj - _faceJaw) * a; _facePitch += (fp - _facePitch) * a; _faceRoll += (fr - _faceRoll) * a;
                }
                Vector3 side = parent * (drawn * Vector3.right), fwd = parent * (drawn * Vector3.forward);
                Transform jaw = m.Bone("Jaw"), head = m.Bone("Head");
                if (head != null && (Math.Abs(_facePitch) > 1e-3 || Math.Abs(_faceRoll) > 1e-3))
                    head.rotation = Quaternion.AngleAxis((float)_faceRoll, fwd) * Quaternion.AngleAxis((float)_facePitch, side) * head.rotation;
                if (jaw != null && Math.Abs(_faceJaw) > 1e-3) jaw.rotation = Quaternion.AngleAxis((float)_faceJaw, side) * jaw.rotation;
            }
            else { _faceJaw = 0; _facePitch = 0; _faceRoll = 0; }
            if (flinch > 0f)
            {
                Transform head = m.Bone("Head");
                if (head != null) head.rotation = Quaternion.AngleAxis(-HitHeadDeg * flinch, parent * (drawn * Vector3.right)) * head.rotation;
            }
        }

        /// <summary>b11-eh: the down pose's weight this frame (0 standing, 1 fully down), its root pitch and the head height
        /// above the ground it left (NaN when not down). Tests and captures read them.</summary>
        public float DownWeight { get; private set; }
        public float DownRootPitchDeg { get; private set; }
        public float DownChinHeight { get; private set; } = float.NaN;

        static readonly string[] DownTorso = { "Hips", "Spine2", "Chest" };

        /// <summary>
        /// b11-eh: on the evaluated KO pose (root already tipped by KaijuDownPose.RootPitchDeg): lift the root until the
        /// torso rests on the ground instead of sinking into it, swing the neck so the head (chin) rests at
        /// KaijuDownPose.HeadRestShare of the height, and splay the legs and arms outward. Every step scales with the weight.
        /// </summary>
        void DownPose(ModelView m, float wgt, Quaternion drawn, float scale)
        {
            Quaternion parent = m.Transform.parent != null ? m.Transform.parent.rotation : Quaternion.identity;
            Vector3 up = parent * Vector3.up, fwd = parent * (drawn * Vector3.forward), side = parent * (drawn * Vector3.right);
            float h = (m.Spec != null && m.Spec.Height > 0 ? m.Spec.Height : 5f) * scale;
            float ground = m.Transform.position.y;   // ActorViews stands the root on the ground before the pose
            float low = float.PositiveInfinity;
            for (int i = 0; i < DownTorso.Length; i++)
            {
                Transform b = m.Bone(DownTorso[i]);
                if (b != null) low = Mathf.Min(low, b.position.y);
            }
            if (!float.IsInfinity(low))
            {
                float lift = Mathf.Max(0f, ground + KaijuDownPose.BellyRestShare * h - low) * wgt;
                if (lift > 0f) m.Transform.position += up * lift;
            }
            Transform hips = m.Bone("Hips");
            Vector3 centre = hips != null ? hips.position : m.Transform.position;
            KaijuDownPose.Splay(m.Bone("Thigh_L"), m.Bone("Shin_L"), centre, side, KaijuDownPose.ThighSplayDeg * wgt);
            KaijuDownPose.Splay(m.Bone("Thigh_R"), m.Bone("Shin_R"), centre, side, KaijuDownPose.ThighSplayDeg * wgt);
            KaijuDownPose.Splay(m.Bone("Arm_L") ?? m.Bone("UArm_L"), m.Bone("Forearm_L") ?? m.Bone("FArm_L"), centre, side, KaijuDownPose.ArmSplayDeg * wgt);
            KaijuDownPose.Splay(m.Bone("Arm_R") ?? m.Bone("UArm_R"), m.Bone("Forearm_R") ?? m.Bone("FArm_R"), centre, side, KaijuDownPose.ArmSplayDeg * wgt);
            Transform neck = m.Bone("Neck"), head = m.Bone("Head");
            if (neck != null && head != null)
            {
                float deg = KaijuDownPose.NeckCorrectionDeg(neck.position, head.position, fwd, ground + KaijuDownPose.HeadRestShare * h) * wgt;
                if (Mathf.Abs(deg) > 1e-3f) neck.rotation = Quaternion.AngleAxis(deg, side) * neck.rotation;
                DownChinHeight = head.position.y - ground;
            }
            else DownChinHeight = float.NaN;
        }

        static void Turn(Transform bone, Vector3 axis, double deg)
        {
            if (bone == null || Math.Abs(deg) < 1e-3) return;
            bone.rotation = Quaternion.AngleAxis((float)deg, axis) * bone.rotation;
        }

        /// <summary>Slam clip time `since` the slam resolved: 2 frames before impact, the impact held SlamHold, then the tail.</summary>
        public static double SlamTime(double since, double contact, double lead)
        {
            if (contact < 0) return since;
            double t0 = Math.Max(0, contact - lead);
            if (since < contact - t0) return t0 + since;
            if (since < contact - t0 + SlamHold) return contact;
            return contact + (since - (contact - t0) - SlamHold);
        }

        static bool StrikeClip(ModelView m, Measured me, out string clip, out double contact)
        {
            if (m.HasClip(ArtMapping.Swipe)) { clip = ArtMapping.Swipe; contact = me.SwipeContact >= 0 ? me.SwipeContact : 0.1; return true; }
            if (m.HasClip(ArtMapping.Slam) && me.SlamContact >= 0) { clip = ArtMapping.Slam; contact = me.SlamContact; return true; }
            clip = null;
            contact = 0;
            return false;
        }

        /// <summary>Once per model: walk ground speed and foot contacts (Foot_L/Foot_R), slam and swipe hand-speed peaks.</summary>
        Measured Measure(ModelView m)
        {
            if (_measured.TryGetValue(m, out Measured r)) return r;
            r = new Measured();
            _measured[m] = r;
            // The Kaiju always animates (one actor, always relevant): with CullCompletely the first pose after the model is
            // shown (no visibility result yet, or a -nographics test) wrote no bones, so this measurement read a static
            // Walk and cached the fallback stride with no foot contacts for the rest of the match.
            Animator an = m.Root.GetComponent<Animator>();
            if (an != null && an.cullingMode != AnimatorCullingMode.AlwaysAnimate) an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Transform fl = m.Bone("Foot_L"), fr = m.Bone("Foot_R");
            float len = m.ClipLength(ArtMapping.Walk);
            if (fl != null && fr != null && len > 0f)
            {
                const int n = 48;
                // Measure in WORLD units at the grown size (Scale 1): the root at its imported BaseScale for the measure, so the
                // stride carries every scale above and below the root (CI run 2 read a stride ~2x short in model-local units,
                // the Walk ran at its 2.2 cap and the planted feet slid 1.2 u per u travelled).
                Vector3 keepScale = m.Transform.localScale;
                m.Transform.localScale = m.BaseScale;
                var y = new float[2, n + 1];
                var p = new Vector3[2, n + 1];
                for (int k = 0; k <= n; k++)
                {
                    m.BeginPose();
                    m.Pose(ArtMapping.Walk, len * k / n, 1f, true);
                    if (!m.Evaluate(true)) { m.Transform.localScale = keepScale; _measured.Remove(m); return r; }
                    p[0, k] = fl.position - m.Transform.position;
                    p[1, k] = fr.position - m.Transform.position;
                    y[0, k] = p[0, k].y;
                    y[1, k] = p[1, k].y;
                }
                ModelSpec spec = m.Spec;
                float tol = 0.015f * (spec != null && spec.Height > 0 ? spec.Height : 2f);
                var contacts = new List<(double at, int foot)>();
                double speedSum = 0;
                int speedN = 0;
                for (int f = 0; f < 2; f++)
                {
                    float min = float.PositiveInfinity, max = float.NegativeInfinity;
                    for (int k = 0; k <= n; k++) { min = Mathf.Min(min, y[f, k]); max = Mathf.Max(max, y[f, k]); }
                    if (max - min < tol) continue;   // a foot that never lifts: no contacts (a static clip)
                    for (int k = 0; k < n; k++)
                    {
                        bool a = y[f, k] < min + tol, b = y[f, k + 1] < min + tol;
                        if (a && b)
                        {
                            Vector3 d = p[f, k + 1] - p[f, k];
                            speedSum += new Vector2(d.x, d.z).magnitude / (len / n);
                            speedN++;
                        }
                        if (!a && b) contacts.Add(((double)(k + 1) / n, f));
                    }
                }
                m.Transform.localScale = keepScale;
                double sp = speedN > 0 ? speedSum / speedN : 0;   // world units per second at Scale 1
                if (sp > 0.2 && sp < 10) { r.WalkSpeed = sp; r.StrideMeasured = contacts.Count > 0; }
                contacts.Sort((x, y2) => x.at.CompareTo(y2.at));
                r.Contacts = new double[contacts.Count];
                r.ContactFoot = new int[contacts.Count];
                for (int i = 0; i < contacts.Count; i++) { r.Contacts[i] = contacts[i].at; r.ContactFoot[i] = contacts[i].foot; }
            }
            r.SlamContact = m.Spec != null && m.Spec.SlamLandsAt >= 0 ? m.Spec.SlamLandsAt : PeakTime(m, ArtMapping.Slam);
            r.SwipeContact = PeakTime(m, ArtMapping.Swipe);
            r.Planter = LimbPlanter.For(m);
            return r;
        }

        static double PeakTime(ModelView m, string clip)
        {
            float len = m.ClipLength(clip);
            Transform hand = m.Bone("Fist_R") ?? m.Bone("Forearm_R") ?? m.Bone("Arm_R") ?? m.Bone("Hand_R");
            if (len <= 0f || hand == null) return -1;
            const int n = 40;
            Vector3 prev = Vector3.zero;
            double best = -1, bestT = -1;
            for (int k = 0; k <= n; k++)
            {
                m.BeginPose();
                m.Pose(clip, len * k / n, 1f, false);
                if (!m.Evaluate(true)) return -1;
                Vector3 q = m.Transform.InverseTransformPoint(hand.position);
                if (k > 0)
                {
                    double v = (q - prev).magnitude;
                    if (v > best + 1e-6) { best = v; bestT = len * k / n; }
                }
                prev = q;
            }
            return best > 1e-4 ? bestT : -1;
        }
    }

    /// <summary>
    /// b13-k (from b12-r): how each Kaiju type is drawn (view only, the one table): same model, a size within 10 %, a body band
    /// tint and the crystal colour a NEUTRAL Kaiju shows. ELDER = today's look. GROVE moss green, BRUTE ember red-orange (kept
    /// clear of the Crimson glow #F2563F), TIMBER bark brown, MIRE slate teal (kept clear of the Azure glow).
    /// </summary>
    public static class KaijuTypeLook
    {
        public const float GroveScale = 1.06f, BruteScale = 0.97f, TimberScale = 1.04f, MireScale = 1.0f;
        public const string GroveCrystal = "#5FAE3C", BruteCrystal = "#FF8A1F", TimberCrystal = "#9A6A3A", MireCrystal = "#4E9A94";
        /// <summary>Linear per-channel multipliers of the body's mid and shadow bands.</summary>
        public static readonly Vector4 GroveBody = new Vector4(0.80f, 1.00f, 0.72f, 1f), BruteBody = new Vector4(1.00f, 0.76f, 0.62f, 1f),
            TimberBody = new Vector4(0.94f, 0.80f, 0.64f, 1f), MireBody = new Vector4(0.70f, 0.88f, 0.90f, 1f);
        public const string GroveName = "GROVE KAIJU", BruteName = "BRUTE KAIJU", TimberName = "TIMBER KAIJU", MireName = "MIRE KAIJU";
        /// <summary>Between the type name and its power word in the hatch callout ("GROVE KAIJU - REGROWTH").</summary>
        public const string PowerJoin = " - ";

        public static float Scale(KaijuType t) =>
            t == KaijuType.Grove ? GroveScale : t == KaijuType.Brute ? BruteScale : t == KaijuType.Timber ? TimberScale : t == KaijuType.Mire ? MireScale : 1f;
        public static Vector4 BodyRatio(KaijuType t) =>
            t == KaijuType.Grove ? GroveBody : t == KaijuType.Brute ? BruteBody : t == KaijuType.Timber ? TimberBody : t == KaijuType.Mire ? MireBody : Vector4.one;
        /// <summary>The crystal colour of a NEUTRAL Kaiju of this type (ELDER: the neutral glow, as today).</summary>
        public static string CrystalHex(KaijuType t) =>
            t == KaijuType.Grove ? GroveCrystal : t == KaijuType.Brute ? BruteCrystal : t == KaijuType.Timber ? TimberCrystal : t == KaijuType.Mire ? MireCrystal : ArtMapping.GlowNeutral;
        // b14 polish (Kaiju readability at night): the hatched body is one value step lighter than the dark ground (lit band
        // x LitLift, mid x MidLift, shadow x ShadowLift on top of the type ratio), plus a glow hue and a glow SHAPE per type:
        // GROVE leaf green crest, BRUTE amber back plates, TIMBER pale bark bands, MIRE blue-violet mist spots, ELDER gold spine.
        // Hues stay off both team hues (Azure cyan, Crimson red) and the corruption purple #8E3FD1.
        public const float LitLift = 1.22f, MidLift = 1.38f, ShadowLift = 1.55f, GlowStrength = 0.85f;
        /// <summary>b15 view polish: the fresnel weight of a parts model's type glow (CM_KAIJU_PARTS_FRESNEL in
        /// CMToonCommon.hlsl; the painted-pattern models keep 0.32).</summary>
        public const float PartsFresnel = 0.50f;

        // b15 view polish r2 (Editor review round 2): the round-1 value lift (palette x 1.8..2.2 plus the character gain)
        // washed the Kaiju pale and clipped it (MIRE 35..47% of body pixels, BRUTE pale pink) and they stayed Day-bright at
        // Night. Now each type keeps a saturated identity colour at a mid value: CMToonKaijuTone (saturation about the
        // linear luma, a linear tint, a hue-kept cap), no character band fill or gain, half the time-of-day grade.
        // Separation from the pale hill comes from the edge (fresnel, team rim, outline) and the contact shadow instead.
        public const string ToneProperty = "_KaijuTone";
        /// <summary>CM_KAIJU_TOD_SHARE: the share of the time-of-day grade the Kaiju takes (1 = the world's).</summary>
        public const float TodShare = 0.5f;
        /// <summary>CM_KAIJU_TONE_MAX: no toned channel passes this (no band can clip).</summary>
        public const float ToneMax = 0.92f;
        /// <summary>BRUTE a rich warm brown-red (hide #5C4B47 -> about #793E31), MIRE a deep blue-violet (#6E7EA4 -> about
        /// #6D65B0); ELDER, GROVE (its green as is) and TIMBER keep their palette.</summary>
        public static readonly Vector3 BruteTint = new Vector3(1.30f, 0.80f, 0.72f), MireTint = new Vector3(1.30f, 0.63f, 0.90f);
        public const float BruteSaturation = 2.4f, MireSaturation = 1.7f;
        public static Vector3 ToneTint(KaijuType t) => t == KaijuType.Brute ? BruteTint : t == KaijuType.Mire ? MireTint : Vector3.one;
        public static float ToneSaturation(KaijuType t) => t == KaijuType.Brute ? BruteSaturation : t == KaijuType.Mire ? MireSaturation : 1f;
        public static Vector4 ToneVector(KaijuType t) { Vector3 v = ToneTint(t); return new Vector4(v.x, v.y, v.z, ToneSaturation(t)); }

        /// <summary>CMToonKaijuTone on a linear albedo (tests mirror the shader with it).</summary>
        public static Color Tone(Color linear, KaijuType t)
        {
            Vector3 k = ToneTint(t);
            float s = ToneSaturation(t), l = 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;
            var c = new Color(Mathf.Max(0f, l + (linear.r - l) * s) * k.x, Mathf.Max(0f, l + (linear.g - l) * s) * k.y,
                Mathf.Max(0f, l + (linear.b - l) * s) * k.z, 1f);
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            return m > ToneMax ? new Color(c.r * ToneMax / m, c.g * ToneMax / m, c.b * ToneMax / m, 1f) : c;
        }
        /// <summary>b15 Kaiju parts: the adult's part set for a type (ModelSpec.Variants); null = the default ELDER set.</summary>
        public static string Variant(KaijuType t) =>
            t == KaijuType.Grove ? "Grove" : t == KaijuType.Brute ? "Brute" : t == KaijuType.Timber ? "Timber" : t == KaijuType.Mire ? "Mire" : null;
        public const string GroveGlow = "#86F25A", BruteGlow = "#FF9A2E", TimberGlow = "#F3DDA8", MireGlow = "#9AB0FF", ElderGlow = "#FFD24A";
        /// <summary>Pattern ids of CMToonKaijuGlow: 1 crest, 2 plates, 3 bands, 4 spots, 5 spine.</summary>
        public static float Pattern(KaijuType t) =>
            t == KaijuType.Grove ? 1f : t == KaijuType.Brute ? 2f : t == KaijuType.Timber ? 3f : t == KaijuType.Mire ? 4f : 5f;
        public static string GlowHex(KaijuType t) =>
            t == KaijuType.Grove ? GroveGlow : t == KaijuType.Brute ? BruteGlow : t == KaijuType.Timber ? TimberGlow : t == KaijuType.Mire ? MireGlow : ElderGlow;
        /// <summary>"GROVE KAIJU" ... "MIRE KAIJU", null for ELDER.</summary>
        public static string Name(KaijuType t) =>
            t == KaijuType.Grove ? GroveName : t == KaijuType.Brute ? BruteName : t == KaijuType.Timber ? TimberName : t == KaijuType.Mire ? MireName : null;
        /// <summary>The hatch callout: the name, plus " - POWER" once the fed power is level 1 or more; null for ELDER.</summary>
        public static string Callout(KaijuType t, int level)
        {
            string n = Name(t);
            if (n == null) return null;
            return level >= 1 ? n + PowerJoin + KaijuTypes.PowerWord(t) : n;
        }
    }

    /// <summary>
    /// b11-eh: the knocked-out Kaiju's down pose, every number in one place. Default (Jeisil was asked and may change it):
    /// slumped on its belly, chin on the ground, limbs splayed. The KO clip alone only crouched it (hips down 0.72, a 10
    /// degree hip tip and a 24 degree spine bend on a 5 u body), so on top of the clip the root tips forward RootPitchDeg
    /// (torso about level with the clip's own bend), slides back BackShare of the height so the lying body stays over its
    /// sim position, rests the torso BellyRestShare of the height above the ground, swings the neck until the head sits
    /// HeadRestShare above it, and turns thighs and arms outward. Ramps in with the clip's collapse (frames 10 to 34 of 60
    /// at 30 fps) and out over the get-up. View only.
    /// </summary>
    public static class KaijuDownPose
    {
        public const double FallDelay = 0.33, FallSeconds = 0.8;
        public const float RootPitchDeg = 60f, BackShare = 0.25f;
        public const float BellyRestShare = 0.1f, HeadRestShare = 0.1f;
        public const float ThighSplayDeg = 25f, ArmSplayDeg = 35f, MaxNeckDeg = 75f;
        /// <summary>The bands a capture or test holds the down pose to: root pitch, and the head height as a share of height.</summary>
        public const float RootPitchMinDeg = 45f, RootPitchMaxDeg = 95f, HeadBandShare = 0.06f;

        /// <summary>
        /// Down weight 0..1: koIn = the sim's knock-out time left (seconds, 0 when up), koSeconds its full length,
        /// sinceGetUp = seconds since it recovered (NegativeInfinity or less than 0: never), getUpSeconds the get-up length.
        /// </summary>
        public static float Weight(double koIn, double koSeconds, double sinceGetUp, double getUpSeconds)
        {
            if (koIn > 0) return Smooth01((koSeconds - koIn - FallDelay) / FallSeconds);
            if (sinceGetUp >= 0 && sinceGetUp < getUpSeconds) return 1f - Smooth01(sinceGetUp / getUpSeconds);
            return 0f;
        }

        static float Smooth01(double u)
        {
            float t = Mathf.Clamp01((float)u);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Degrees to turn a joint at pivot about the body's side axis (positive tips forward-pointing bones down) so that
        /// tip ends at height targetY; fwd is the body's facing. Clamped to MaxNeckDeg. Pure.
        /// </summary>
        public static float NeckCorrectionDeg(Vector3 pivot, Vector3 tip, Vector3 fwd, float targetY)
        {
            Vector3 v = tip - pivot;
            float len = v.magnitude;
            if (len < 1e-4f) return 0f;
            float e = Mathf.Asin(Mathf.Clamp(v.y / len, -1f, 1f));
            float e2 = Mathf.Asin(Mathf.Clamp((targetY - pivot.y) / len, -1f, 1f));
            float sign = Vector3.Dot(v, fwd) >= 0f ? 1f : -1f;
            return Mathf.Clamp((e - e2) * Mathf.Rad2Deg * sign, -MaxNeckDeg, MaxNeckDeg);
        }

        /// <summary>Turn limb (towards its child) outward from the body centre along side by deg. Allocation-free.</summary>
        public static void Splay(Transform limb, Transform child, Vector3 centre, Vector3 side, float deg)
        {
            if (limb == null || child == null || Mathf.Abs(deg) < 1e-3f) return;
            Vector3 outward = side * (Vector3.Dot(limb.position - centre, side) >= 0f ? 1f : -1f);
            Vector3 axis = Vector3.Cross(child.position - limb.position, outward);
            if (axis.sqrMagnitude < 1e-8f) return;
            limb.rotation = Quaternion.AngleAxis(deg, axis.normalized) * limb.rotation;
        }

        /// <summary>Is a pose inside the down band: root pitch, and head height above the ground for a body of height h.</summary>
        public static bool InBand(float rootPitchDeg, float headHeight, float h) =>
            rootPitchDeg >= RootPitchMinDeg && rootPitchDeg <= RootPitchMaxDeg &&
            Mathf.Abs(headHeight - HeadRestShare * h) <= HeadBandShare * h;
    }
}
