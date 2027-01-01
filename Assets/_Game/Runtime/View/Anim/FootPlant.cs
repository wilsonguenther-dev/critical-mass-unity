using System;
using CriticalMass.Runtime.View.Art;
using UnityEngine;

namespace CriticalMass.Runtime.View.Anim
{
    /// <summary>
    /// Which way a fighter's legs run, and how fast that may change. View only, one per ActorAnimator.
    /// <para>The legs used to copy the drawn velocity every frame. Bodies brushing past push a fighter 20 to 60 degrees off
    /// its walk for a few ticks, so the whole lower body swung round over a foot that was on the ground, and a fighter going
    /// straight sideways (15 degrees from the change-over) swapped one strafe for the other in a single frame: 0.33 u of
    /// foot in one tick, 176 degrees of hip.</para>
    /// <para>Now a push turns the legs slowly (the walk has not changed: the body's own sim velocity says so), never more
    /// than HoldDeg behind where the body really goes; the clip weights and the warp fade over FadeSeconds; and the strafes
    /// swap only when the swap has been wanted for SwapWait and both feet are in the air.</para>
    /// </summary>
    public sealed class LegHeading
    {
        /// <summary>Degrees per sim second the legs turn: on the fighter's own turn, under a push, and under a lasting one (a wall).</summary>
        public const double TurnRate = 1200, PushedRate = 20, LastingRate = 240;
        /// <summary>A drawn direction further than this from the sim velocity is a push; after LastingAfter seconds it is a slide along something.</summary>
        public const double PushDeg = 12, LastingAfter = 0.7;
        /// <summary>The legs never stride more than HoldDeg away from where the body moves (the facing checks allow 30); past ReverseDeg it is a turn-around.</summary>
        public const double HoldDeg = 25, ReverseDeg = 100;
        /// <summary>One clip direction fades to its neighbour (60 degrees of hip) in this many sim seconds.</summary>
        public const double FadeSeconds = 0.12;
        public const double SwapWait = 0.3;
        /// <summary>Cycles after mid-stance between which both feet of a run are off the ground.</summary>
        public const double AirFrom = 0.08, AirTo = 0.25;

        readonly float[] _want = new float[Locomotion.DirCount];
        readonly float[] _shown = new float[Locomotion.DirCount];
        double _yaw, _pushed, _swap, _shownWarp;
        bool _has, _hasShown;
        int _side = Locomotion.NoSide;

        /// <summary>The strafe index the sideways hysteresis holds, or Locomotion.NoSide.</summary>
        public int Side => _side;
        /// <summary>The faded weights of the six directions (sum 1) and the leg warp that goes with them (degrees, + left).</summary>
        public float[] Weights => _shown;
        public double Warp => _shownWarp;
        /// <summary>The direction the legs stride, Unity yaw in degrees.</summary>
        public double YawDeg => _yaw;

        public void Reset()
        {
            _has = _hasShown = _hasOwn = false;
            _pushed = _swap = _shownWarp = 0;
            _side = Locomotion.NoSide;
        }

        /// <summary>His own way is coming round when it is this far from what it lately was, toward where he faces (degrees; s).</summary>
        public const double OwnTurnDeg = 6, OwnTurnTau = 0.05;
        double _ownLate;
        bool _hasOwn;

        /// <summary>True while the body's own velocity is turning toward the facing: a running turn, not a strafe or a push.</summary>
        bool OwnTurn(double ownX, double ownZ, double facingYaw, double dt)
        {
            if (ownX * ownX + ownZ * ownZ < 1.0) { _hasOwn = false; return false; }
            double now = Math.Atan2(ownX, ownZ) * 180.0 / Math.PI;
            if (!_hasOwn) { _ownLate = now; _hasOwn = true; }
            _ownLate = Locomotion.Wrap180(_ownLate + Locomotion.Wrap180(now - _ownLate) * (1 - Math.Exp(-Math.Max(0, dt) / OwnTurnTau)));
            double turned = Locomotion.Wrap180(now - _ownLate), left = Locomotion.Wrap180(facingYaw - now);
            return Math.Abs(turned) > OwnTurnDeg && (Math.Abs(left) < 20 || turned * left > 0);
        }

        /// <summary>
        /// One view update. vx, vz: the drawn velocity; ownX, ownZ: the sim's own velocity of the body (both Unity XZ);
        /// facingYaw: the drawn yaw. Returns the legs' travel angle relative to the facing, degrees, + left.
        /// </summary>
        public double Step(double vx, double vz, double ownX, double ownZ, double facingYaw, double phase, double refPlant, double dt)
        {
            double speed = Math.Sqrt(vx * vx + vz * vz);
            bool full = Locomotion.MoveWeight(speed) >= 1f;
            bool turns = OwnTurn(ownX, ownZ, facingYaw, dt);
            if (speed > 0.2)
            {
                // He runs round a corner: the legs go with the body he turns, not with the speed that is still coming round. They
                // used to strafe for a tenth of a second in every such turn, and run and strafe hold the swinging leg so
                // differently that the blend threw the foot over the knee.
                double to = turns ? facingYaw : Math.Atan2(vx, vz) * 180.0 / Math.PI;
                if (!_has || !full) { _yaw = to; _has = true; _pushed = 0; }
                else
                {
                    bool own = turns || ownX * ownX + ownZ * ownZ < 0.25
                        || Math.Abs(Locomotion.Wrap180(to - Math.Atan2(ownX, ownZ) * 180.0 / Math.PI)) < PushDeg;
                    _pushed = own ? 0 : _pushed + dt;
                    double max = (own ? TurnRate : _pushed < LastingAfter ? PushedRate : LastingRate) * dt;
                    double d = Locomotion.Wrap180(to - _yaw);
                    _yaw = Math.Abs(d) > ReverseDeg ? to : Locomotion.Wrap180(_yaw + Math.Max(-max, Math.Min(max, d)));
                    d = Locomotion.Wrap180(to - _yaw);
                    if (Math.Abs(d) > HoldDeg) _yaw = Locomotion.Wrap180(to - Math.Sign(d) * HoldDeg);
                }
            }
            // Since the last Reset he has not gone anywhere: there is no way the legs run. Measured against the way he went before
            // the Reset, a fighter who only stood could already hold one strafe or the other, and started to walk on it.
            double left = _has ? Locomotion.Wrap180(facingYaw - _yaw) : 0;

            int was = _side;
            double warp = Locomotion.DirectionWeights(left, _want, ref _side);
            bool swap = full && was >= 0 && _side >= 0 && _side != was;
            _swap = swap ? _swap + dt : 0;
            if (swap)
            {
                double since = Locomotion.Frac((phase - refPlant) * 2) * 0.5;
                if (_swap < SwapWait || since < AirFrom || since > AirTo)
                {
                    _want[_side] = 0f;
                    _want[was] = 1f;
                    _side = was;
                    warp = Locomotion.Wrap180(left - was * Locomotion.DirStepDeg);
                }
                else _swap = 0;
            }

            // Weights and warp move together by the same share, so a half-way pose is half-way in both.
            double share = 1;
            if (_hasShown && full)
            {
                double far = 0;
                for (int k = 0; k < _want.Length; k++) far += Math.Abs(_want[k] - _shown[k]);
                far = Math.Max(far * 0.5, Math.Abs(warp - _shownWarp) / Locomotion.DirStepDeg);
                if (far > 1e-9) share = Math.Min(1, Math.Max(0, dt) / FadeSeconds / far);
            }
            for (int k = 0; k < _want.Length; k++)
            {
                _shown[k] += (float)((_want[k] - _shown[k]) * share);
                if (_shown[k] < 1e-6f) _shown[k] = 0f;
            }
            _shownWarp += (warp - _shownWarp) * share;
            _hasShown = true;
            return left;
        }
    }

    /// <summary>
    /// Keeps a running fighter's standing foot where it came down. View only, one per ActorAnimator, applied to the bones
    /// after the clips (and the leg warp) are written.
    /// <para>The clips and the speed match put the foot nearly still by themselves; what is left (the clip's own unevenness,
    /// a stride a few percent off, a body pushed by its neighbours) showed as sliding. While a foot is down its toes hold
    /// their ground point: the leg is re-bent to reach it, and when the leg is too short the foot tips up on its toes. In
    /// the air the correction fades out, and toes that would scrape the ground on the way forward are lifted clear. Standing, jumping, sliding, climbing and thrown bodies are left to their clips.</para>
    /// </summary>
    public sealed class FootPlant
    {
        /// <summary>A foot comes down within DownHeight of its lowest and lifts above UpHeight (u); in between it stays as it was.</summary>
        public const float DownHeight = 0.035f, UpHeight = 0.06f;
        /// <summary>The lowest height seen is forgotten at this rate (u/s), so one low clip does not set the floor for the next.</summary>
        public const float FloorRise = 0.15f;
        /// <summary>A foot can only be down within this many cycles of its own mid-stance (a swinging foot also passes low).</summary>
        public const double NearStance = 0.25;
        /// <summary>The furthest a foot is held from where the clip puts it (u); a longer push drags it.</summary>
        public const float MaxHold = 0.3f;
        public const double ReleaseTau = 0.05;
        /// <summary>The highest a toe bone can be and still be taken for the floor when nothing is known yet (u; it rests at 0.035 to 0.045).</summary>
        public const float FirstFloor = 0.05f;
        /// <summary>No floor is lower than this (u): in a sharp turn a mix of two clips pushes the toes into the ground for a frame, and
        /// read as the floor that left the other, swinging foot scraping along the real one.</summary>
        public const float LeastFloor = 0.03f;
        /// <summary>The lower foot of a walking or running fighter is never further than this off the ground (u, toe or ankle joint; they
        /// rest at 0.04 to 0.13): what is more goes off his hips. The old fighters of a plain match leap in their side steps and runs,
        /// both feet up to 0.32 u in the air; the new ones stay under it by themselves (0.15 in the run, 0.08 in the side step).</summary>
        public const float MostFlight = 0.22f;
        /// <summary>Between the push of one foot and the touch of the other both are off the ground for a tick or two: the pushing one just gone,
        /// the landing one not yet there, the nearer of them 0.07 to 0.09 u over where it stands. What the nearer one (toes or heel) is over
        /// LowFlight comes off the hips by FlightShare, never more than FlightDrop (u): the run keeps its stride and has less of a hop.</summary>
        public const float LowFlight = 0.03f, FlightShare = 0.6f, FlightDrop = 0.035f;
        /// <summary>A foot swinging past the other clears the ground by this much (u): several class clips scrape the toes there.</summary>
        public const float SwingClear = 0.06f;
        /// <summary>Above this speed the body is thrown or dodging, and its feet do slide (u/s; the fastest class runs 4.2).</summary>
        public const double MaxSpeed = 6.5;
        /// <summary>The leg never straightens past this share of its length, nor the foot past this share of its own.</summary>
        public const float LegReach = 0.995f, FootReach = 0.97f;
        /// <summary>A held foot may tip up on its toes but not swing round over them: its toe direction moves sideways by at
        /// most this share of the foot's length (about 15 degrees of heading), and it never tips over past upright (the toes
        /// keep ToesAhead of the length in front) unless the clip does. In a quick turn the stretched leg used to swing the
        /// foot by up to 150 degrees for a few frames; past the limit the foot lets go and follows.</summary>
        public const float SideTwist = 0.2f, ToesAhead = 0.1f;

        /// <summary>A standing foot that the leg cannot keep to within this of its place (u), because he was shoved away from it, is not
        /// dragged there: it lifts by SwingClear and steps after him, and may come down again once it is back within StepDone.</summary>
        public const float GiveUp = 0.05f, StepDone = 0.02f;

        /// <summary>The foot cannot stay (pure). wanted: how far it must be held from the clip to stand still; got: how far the leg could hold it.</summary>
        public static bool GivesUp(Vector2 wanted, Vector2 got) =>
            (got - wanted).sqrMagnitude > GiveUp * GiveUp || wanted.sqrMagnitude >= MaxHold * MaxHold * 0.998f;

        struct Foot { public bool Down, HasFloor, Stepping, HasHeel; public float Floor, Heel, Lift; public Vector2 At, Off; }

        Foot _l, _r;

        public bool LeftDown => _l.Down;
        public bool RightDown => _r.Down;

        public void Reset() { _l = default; _r = default; }

        /// <summary>groundL, groundR: the floor under each foot over the model's own height (a step in the floor; 0 on the flat).</summary>
        public void Apply(ModelView m, double phase, double refPlant, double speed, double dt, float groundL = 0f, float groundR = 0f)
        {
            float rootY = m.Transform.position.y;
            bool walking = Locomotion.MoveWeight(speed) >= 0.5f && speed <= MaxSpeed;
            if (walking) KeepLow(m, rootY + groundL, rootY + groundR, _l, _r);
            Leg(m, ref _l, "upperleg.l", "lowerleg.l", "foot.l", "toes.l", phase - refPlant, walking, rootY + groundL, dt);
            Leg(m, ref _r, "upperleg.r", "lowerleg.r", "foot.r", "toes.r", phase - refPlant - 0.5, walking, rootY + groundR, dt);
        }

        static void KeepLow(ModelView m, float floorL, float floorR, in Foot l, in Foot r)
        {
            Transform hips = m.Bone("hips"), footL = m.Bone("foot.l"), toesL = m.Bone("toes.l"), footR = m.Bone("foot.r"), toesR = m.Bone("toes.r");
            if (hips == null || footL == null || toesL == null || footR == null || toesR == null) return;
            float over = Over(Mathf.Min(footL.position.y, toesL.position.y) - floorL, Mathf.Min(footR.position.y, toesR.position.y) - floorR);
            if (l.HasFloor && r.HasFloor && l.HasHeel && r.HasHeel)
                over = Mathf.Max(over, Hop(Mathf.Min(toesL.position.y - floorL - l.Floor, footL.position.y - floorL - l.Heel), Mathf.Min(toesR.position.y - floorR - r.Floor, footR.position.y - floorR - r.Heel)));
            if (over > 0f) hips.position -= Vector3.up * over;
        }

        /// <summary>How far the hips come down in the flight of a step, the feet this far over where each of them stands (pure).</summary>
        public static float Hop(float left, float right) => Mathf.Clamp((Mathf.Min(left, right) - LowFlight) * FlightShare, 0f, FlightDrop);

        /// <summary>How far he hangs too high with his feet this far off the ground (pure).</summary>
        public static float Over(float left, float right) => Mathf.Max(0f, Mathf.Min(left, right) - MostFlight);

        static void Leg(ModelView m, ref Foot f, string upperName, string lowerName, string footName, string toesName, double fromStance,
            bool walking, float rootY, double dt)
        {
            Transform upper = m.Bone(upperName), lower = m.Bone(lowerName), foot = m.Bone(footName), toes = m.Bone(toesName);
            if (upper == null || lower == null || foot == null || toes == null) return;
            Vector3 toe = toes.position;
            bool near = walking && Math.Abs(fromStance - Math.Round(fromStance)) < NearStance;
            if (f.Stepping)
            {
                float gone = (float)Math.Exp(-Math.Max(0, dt) / ReleaseTau);
                f.Off *= gone;
                f.Lift = Mathf.Max(f.Lift * gone, walking && !near ? f.Floor + SwingClear - (toe.y - rootY) : 0f);   // and he swings it clear of the ground to its next place
                f.Stepping = walking && f.Lift > StepDone;
            }
            else Step(ref f.Down, ref f.HasFloor, ref f.Floor, ref f.At, ref f.Off, ref f.Lift, new Vector2(toe.x, toe.z), toe.y - rootY,
                near, walking, dt);
            if (f.Down)
            {
                // The ankle's height with the foot on the ground: its lowest, forgotten like the floor.
                float heel = foot.position.y - rootY;
                f.Heel = f.HasHeel ? Mathf.Min(heel, f.Heel + FloorRise * (float)dt) : heel;
                f.HasHeel = true;
            }
            if (f.Off.sqrMagnitude < 1e-8f && f.Lift < 1e-4f) return;

            Vector3 hip = upper.position, knee = lower.position, ankle = foot.position;
            if (!Solve(hip, knee, ankle, toe, new Vector3(f.Off.x, f.Lift, f.Off.y), out Vector3 newKnee, out Vector3 newAnkle, out Vector3 newToe)) return;
            Vector2 got = new Vector2(newToe.x - toe.x, newToe.z - toe.z);
            if (f.Down && GivesUp(f.Off, got))
            {
                f.Down = false;
                f.Stepping = true;
                f.Off = got;
                f.Lift = Mathf.Max(0f, f.Floor + SwingClear - (toe.y - rootY));
                if (!Solve(hip, knee, ankle, toe, new Vector3(f.Off.x, f.Lift, f.Off.y), out newKnee, out newAnkle, out newToe)) return;
            }
            f.Off = new Vector2(newToe.x - toe.x, newToe.z - toe.z);
            Quaternion footRot = Quaternion.FromToRotation(toe - ankle, newToe - newAnkle) * foot.rotation;
            upper.rotation = Quaternion.FromToRotation(knee - hip, newKnee - hip) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(foot.position - lower.position, newAnkle - lower.position) * lower.rotation;
            foot.rotation = footRot;
        }

        /// <summary>
        /// One foot's state for one view update (pure). toe: where the clip puts the toes on the ground plane; height: above
        /// the model's root; near: close to its own mid-stance; lift: how far a swinging foot is raised to clear the ground.
        /// Calling it again with dt 0 changes nothing.
        /// </summary>
        public static void Step(ref bool down, ref bool hasFloor, ref float floor, ref Vector2 at, ref Vector2 off, ref float lift, Vector2 toe, float height, bool near, bool walking, double dt)
        {
            float gone = (float)Math.Exp(-Math.Max(0, dt) / ReleaseTau);
            // A foot that is in the air when he sets off is no floor: read as one, the other way through its swing lifted it 0.3 to
            // 0.5 u too high for a few frames (the knee snapped up to 150 degrees just after a start, a stop or a landing).
            if (!hasFloor) { floor = Mathf.Clamp(height, LeastFloor, FirstFloor); hasFloor = true; }
            else if (near) floor = Mathf.Max(LeastFloor, Mathf.Min(height, floor + FloorRise * (float)dt));
            if (!down)
            {
                if (near && height <= floor + DownHeight) { down = true; at = toe + off; }
            }
            else if (!near || height > floor + UpHeight) down = false;
            lift = down ? Mathf.Max(0f, LeastFloor - height) : Mathf.Max(lift * gone, walking && !near ? floor + SwingClear - height : 0f);
            if (!down) { off *= gone; return; }
            off = at - toe;
            float n = off.magnitude;
            if (n <= MaxHold) return;
            off *= MaxHold / n;
            at = toe + off;
        }

        /// <summary>
        /// The leg that puts the toes at toe + move (pure): the ankle goes along with the toes while the leg reaches; past
        /// that the ankle stays on the leg's reach and the foot tips about the toes; past that the move is cut short. The
        /// knee keeps its bending side. False when the leg has no length.
        /// </summary>
        public static bool Solve(Vector3 hip, Vector3 knee, Vector3 ankle, Vector3 toe, Vector3 move, out Vector3 newKnee, out Vector3 newAnkle, out Vector3 newToe)
        {
            if (!Reach(hip, knee, ankle, toe, move, out newKnee, out newAnkle, out newToe)) return false;
            Vector3 was = toe - ankle;
            if (Straight(was, newToe - newAnkle)) return true;
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 12; i++)
            {
                float mid = (lo + hi) * 0.5f;
                Reach(hip, knee, ankle, toe, move * mid, out newKnee, out newAnkle, out newToe);
                if (Straight(was, newToe - newAnkle)) lo = mid; else hi = mid;
            }
            return Reach(hip, knee, ankle, toe, move * lo, out newKnee, out newAnkle, out newToe);
        }

        /// <summary>The foot now (ankle to toes) still points the way it did (pure; see SideTwist).</summary>
        public static bool Straight(Vector3 was, Vector3 now)
        {
            float f = was.magnitude, flat = Mathf.Sqrt(was.x * was.x + was.z * was.z);
            if (f < 1e-4f || flat < 1e-4f) return true;
            float ux = was.x / flat, uz = was.z / flat;
            return Mathf.Abs(now.x * uz - now.z * ux) <= SideTwist * f + 1e-5f
                && now.x * ux + now.z * uz >= Mathf.Min(flat, ToesAhead * f) - 1e-5f;
        }

        static bool Reach(Vector3 hip, Vector3 knee, Vector3 ankle, Vector3 toe, Vector3 move, out Vector3 newKnee, out Vector3 newAnkle, out Vector3 newToe)
        {
            newKnee = knee; newAnkle = ankle; newToe = toe;
            float a = (knee - hip).magnitude, b = (ankle - knee).magnitude, f = (toe - ankle).magnitude;
            if (a < 1e-4f || b < 1e-4f || f < 1e-4f) return false;
            float reach = Mathf.Max((a + b) * LegReach, (ankle - hip).magnitude);
            Vector3 wantAnkle = ankle + move, wantToe = toe + move;
            if ((wantAnkle - hip).magnitude > reach)
            {
                float far = reach + f * FootReach;
                if ((wantToe - hip).magnitude > far)
                {
                    float lo = 0f, hi = 1f;
                    for (int i = 0; i < 12; i++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        if ((toe + move * mid - hip).magnitude <= far) lo = mid; else hi = mid;
                    }
                    move *= lo;
                    wantAnkle = ankle + move;
                    wantToe = toe + move;
                }
                if ((wantAnkle - hip).magnitude > reach) wantAnkle = Corner(hip, wantToe, reach, f, wantAnkle);
            }
            newToe = wantToe;
            newAnkle = wantAnkle;
            newKnee = Corner(hip, wantAnkle, a, b, hip + Bend(knee - hip, ankle - hip, toe - ankle, wantAnkle - hip));
            return true;
        }

        /// <summary>
        /// Which way the knee bends once the leg points along `now` instead of `was` (pure): the clip's own bend, turned with the
        /// leg, plus a little toward the toes. It used to be read off the shin alone: with the leg nearly straight a small move
        /// of the foot put the shin on the other side of the line, and the knee flipped over for one frame (up to 110 degrees in
        /// a start, by forward kinematics on the six new fighters).
        /// </summary>
        public static Vector3 Bend(Vector3 knee, Vector3 was, Vector3 foot, Vector3 now)
        {
            float w = was.magnitude, n = now.magnitude;
            if (w < 1e-4f || n < 1e-4f) return knee;
            Vector3 x = was / w, to = now / n;
            Vector3 bend = knee - x * Vector3.Dot(knee, x), ahead = foot - x * Vector3.Dot(foot, x);
            bend += ahead * ToeBend;
            // The smallest turn that takes x to `to`, written out: v + c x v + c x (c x v) / (1 + cos).
            float cos = Vector3.Dot(x, to);
            if (cos < -0.99f) return bend;
            Vector3 c = Vector3.Cross(x, to), cv = Vector3.Cross(c, bend);
            return bend + cv + Vector3.Cross(c, cv) / (1f + cos);
        }

        /// <summary>
        /// A swinging leg that is folded too far (pure). The run clips pull the heel up to the hip in mid-swing; the thigh then
        /// has nowhere to go and turns 60 to 90 degrees in one clip frame, the knee above the hip or out to the side. Here the
        /// ankle keeps FoldRoom of the leg's length under the hip (the last part eased), and the closer the fold, the more the
        /// knee points ahead. floor: how much higher the ground is under this foot (a step up leaves less room). share: how much of it (0 = the clip).
        /// most: the furthest the ankle may be let down (u): the toes go down with it, and a swinging foot that is let down onto the floor
        /// drags along it at the speed of the body. False when nothing had to change.
        /// </summary>
        public static bool Fold(Vector3 hip, Vector3 knee, Vector3 ankle, Vector3 ahead, float floor, float share, out Vector3 newKnee, out Vector3 newAnkle, float most = float.PositiveInfinity)
        {
            newKnee = knee; newAnkle = ankle;
            float a = (knee - hip).magnitude, b = (ankle - knee).magnitude, room = (a + b) * FoldRoom - Mathf.Max(0f, floor), drop = hip.y - ankle.y;
            if (share <= 0f || a < 1e-4f || b < 1e-4f || drop >= room) return false;
            float k = Mathf.Clamp01((room - drop) / (room * 0.5f));
            k = k * k * (3f - 2f * k) * share;
            newAnkle = ankle - Vector3.up * Mathf.Min((room - drop) * (1f - FoldGive) * share, Mathf.Max(0f, most));
            Vector3 x = newAnkle - hip;
            float n = x.magnitude;
            if (n < 1e-4f) return false;
            x /= n;
            Vector3 own = knee - hip, fwd = ahead;
            own -= x * Vector3.Dot(own, x);
            fwd -= x * Vector3.Dot(fwd, x);
            own = own.normalized * (1f - k) + fwd.normalized * k;
            newKnee = Corner(hip, newAnkle, a, b, hip + own);
            return true;
        }

        /// <summary>The ankle stays at least this share of the leg under the hip, and this share of what it misses is let through.</summary>
        public const float FoldRoom = 0.4f, FoldGive = 0.25f;

        /// <summary>How much the toes' direction says which way a straight knee gives (share of the foot's length).</summary>
        public const float ToeBend = 0.15f;

        /// <summary>The corner of the triangle over from..to with sides near (at from) and far (at to), on the side of hint.</summary>
        static Vector3 Corner(Vector3 from, Vector3 to, float near, float far, Vector3 hint)
        {
            Vector3 x = to - from;
            float d = x.magnitude;
            if (d < 1e-5f) return hint;
            x /= d;
            float along = (near * near - far * far + d * d) / (2f * d);
            float up = Mathf.Sqrt(Mathf.Max(0f, near * near - along * along));
            Vector3 y = hint - from;
            y -= x * Vector3.Dot(y, x);
            float n = y.magnitude;
            return n < 1e-6f ? from + x * near : from + x * along + y * (up / n);
        }
    }
}
