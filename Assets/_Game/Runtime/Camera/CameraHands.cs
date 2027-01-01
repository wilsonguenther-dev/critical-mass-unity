using System;

namespace CriticalMass.Runtime.Camera
{
    /// <summary>One frame for <see cref="CameraHands"/>. Angles in degrees, right positive.</summary>
    public struct HandsInput
    {
        public double Dt;
        /// <summary>What his own hand turned this frame: mouse, trackpad, right stick or the two keys.</summary>
        public double LookYaw, LookPitch;
        /// <summary>A move key or the left stick is held, and where it points on the screen (0 = ahead, 90 = right, 180 = back).</summary>
        public bool MoveHeld;
        public double MoveAngle;
        /// <summary>The world yaw he walks toward, and whether his body really goes about that way (false against a wall).</summary>
        public double Want;
        public bool Going;
        /// <summary>Not now: a fight, a swing, a throw being aimed.</summary>
        public bool Hold;
        /// <summary>An enemy he can see stands close ahead: a sideways or backward walk is a strafe then, not a turn.</summary>
        public bool EnemyAhead;
        /// <summary>He walks with a stick: only then does the camera come round by itself. With keys it is his mouse (or the two keys) that
        /// turns it, and nothing else: a step to the side or back is a step, not a turn.</summary>
        public bool Stick;
        /// <summary>The camera speed setting (1 = normal; 0 reads as 1) and reduce motion.</summary>
        public double Speed;
        public bool ReduceMotion;
    }

    /// <summary>
    /// The third-person camera in the player's hands (a first-time player, 2026-12-31: "How do you turn it?", "it doesn't turn as
    /// fast as you want", "sometimes it don't be turning"). His hand turns the camera at once, degree for degree, and wins: nothing
    /// else turns it while he does. With keys nothing else turns it at all (2026-12-31, a whole match played: a step back or to
    /// the side swung the view round, and the next W went over the wrong bridge). With a stick the camera comes slowly round behind a walk
    /// that goes more or less ahead, AfterHand seconds after his hand was still; never for a walk to the side or back, never in a fight.
    /// "Behind me" (Behind) brings it round fast, whatever he holds. It waits Delay seconds, so a tap does not swing it, then closes the
    /// gap on a spring that never passes its mark. Pure: no clock, no Unity. The top-down camera does not use this.
    /// </summary>
    public sealed class CameraHands
    {
        /// <summary>Seconds a new direction must be held before the camera starts round.</summary>
        public const double Delay = 0.12;
        /// <summary>Asked for (Behind): the spring and the fastest turn (deg/s). By itself, with a stick: StickSmoothTime and StickRate.</summary>
        public const double SmoothTime = 0.22, ReducedSmoothTime = 0.16, MaxRate = 320, StickSmoothTime = 0.5, StickRate = 60;
        /// <summary>A change of direction this small is followed at once.</summary>
        public const double SameDirDeg = 12;
        /// <summary>After his hand is still: seconds until the camera may follow a walk ahead, and until the height of the view may come back.
        /// Then it takes SoftSeconds to come up to speed. SideDeg: a walk further to the side than this is never followed.</summary>
        public const double AfterHand = 0.8, AfterHandSide = 2.5, SoftSeconds = 0.8;
        public const double SideDeg = 60, SlantDeg = 30;
        /// <summary>A strafe before an enemy lasts at most this long; whoever goes on that way is walking away.</summary>
        public const double StrafeSeconds = 1.5;
        /// <summary>A hand resting on a trackpad shakes: less than this, fading over HandTau, turns the camera but does not stop the follow.</summary>
        public const double HandDeg = 0.8, HandTau = 0.25;
        /// <summary>A turn that is called off runs out in about this long, never at a stroke.</summary>
        public const double CoastTau = 0.07;

        public double Yaw { get; private set; } = 315;
        /// <summary>Degrees a second the camera turns by itself now.</summary>
        public double Rate { get; private set; }
        /// <summary>Seconds since his hand turned it.</summary>
        public double SinceHand { get; private set; } = 999;
        /// <summary>His hand has the camera (or had it a moment ago).</summary>
        public bool Steers => SinceHand < AfterHand;
        /// <summary>The camera is on its way round to where he walks.</summary>
        public bool Coming { get; private set; }

        double _target = 315, _pending = double.NaN, _held, _soft = 1, _nudge, _strafe;
        int _side;
        bool _behind;

        public void Reset(double yaw)
        {
            Yaw = _target = Norm(yaw);
            Rate = _held = _nudge = _strafe = 0;
            _pending = double.NaN;
            _soft = 1;
            _side = 0;
            _behind = false;
            SinceHand = 999;
            Coming = false;
        }

        /// <summary>He asked for it behind him now: no waiting, in a fight and before an enemy too, until it is there or his hand
        /// turns it. Standing he faces where it looks, so it is behind him already.</summary>
        public void Behind()
        {
            _behind = true;
            _soft = 1;
        }

        /// <summary>Something else moved the yaw (the fight's own slow drift): go on from there.</summary>
        public void Adopt(double yaw) => Yaw = Norm(yaw);

        public double Step(in HandsInput f)
        {
            double dt = f.Dt;
            if (!(dt > 0))
            {
                if (f.LookYaw != 0) Yaw = _target = Norm(Yaw + f.LookYaw);   // the match holds its breath, his hand does not
                return Yaw;
            }

            // his hand first
            _nudge = _nudge * Math.Exp(-dt / HandTau) + Math.Abs(f.LookYaw) + Math.Abs(f.LookPitch);
            bool looked = f.LookYaw != 0 || f.LookPitch != 0;
            if (looked) Yaw = Norm(Yaw + f.LookYaw);
            if (looked && _nudge >= HandDeg)
            {
                SinceHand = 0;
                _soft = Rate = _held = _strafe = 0;
                _behind = false;
                _target = Yaw;
                _pending = double.NaN;
                Coming = false;
                return Yaw;
            }
            SinceHand += dt;
            _behind &= f.MoveHeld;
            if (f.Hold && !_behind) _soft = 0;

            // where he walks, once he means it
            if (!f.MoveHeld)
            {
                _target = Yaw;
                _pending = double.NaN;
                _held = 0;
            }
            else if (_behind || Math.Abs(Delta(_target, f.Want)) <= SameDirDeg)
            {
                _target = Norm(f.Want);
                _pending = double.NaN;
                _held = 0;
            }
            else
            {
                _held = double.IsNaN(_pending) || Math.Abs(Delta(_pending, f.Want)) > SameDirDeg ? 0 : _held + dt;
                _pending = Norm(f.Want);
                if (_held >= Delay - 1e-9)
                {
                    _target = _pending;
                    _pending = double.NaN;
                    _held = 0;
                    _strafe = 0;
                    Coming = false;
                    _side = Math.Abs(Rate) > 30 ? Math.Sign(Rate) : 0;
                }
            }

            double off = Math.Abs(Delta(0, f.MoveAngle));
            _strafe = f.MoveHeld && f.EnemyAhead && off > SlantDeg ? _strafe + dt : 0;
            bool strafes = _strafe > 0 && _strafe < StrafeSeconds && !Coming;
            bool go = _behind || (f.Stick && f.MoveHeld && f.Going && !f.Hold && !strafes && off <= SideDeg && SinceHand >= AfterHand);
            if (!go)
            {
                Rate = Math.Abs(Rate) < 1 ? 0 : Rate * Math.Exp(-dt / CoastTau);
                Yaw = Norm(Yaw + Rate * dt);
                if (Rate == 0) Coming = false;
                return Yaw;
            }

            // a half turn has no shorter side: the one it began with
            double gap = Delta(Yaw, _target);
            if (_side != 0 && Math.Abs(gap) > 135 && Math.Sign(gap) != _side) gap += 360 * _side;
            _side = Math.Sign(gap);

            _soft = Math.Min(1, _soft + dt / SoftSeconds);
            double speed = f.Speed > 0 ? Math.Max(0.7, Math.Min(1.5, Math.Sqrt(f.Speed))) : 1;
            double smooth = (!_behind ? StickSmoothTime : f.ReduceMotion ? ReducedSmoothTime : SmoothTime) / speed;
            double most = (_behind ? MaxRate : StickRate) * speed * (0.1 + 0.9 * _soft * _soft * (3 - 2 * _soft)) * smooth;
            // the critically damped spring (the SmoothDamp form), its reach cut so that the rate stays under the most
            double omega = 2 / smooth, x = omega * dt;
            double exp = 1 / (1 + x + 0.48 * x * x + 0.235 * x * x * x);
            double change = Math.Max(-most, Math.Min(most, -gap));
            double temp = (Rate + omega * change) * dt;
            Rate = (Rate - omega * temp) * exp;
            double move = (change + temp) * exp - change;
            if (gap >= 0 ? move > gap : move < gap) { move = gap; Rate = 0; }
            Yaw = Norm(Yaw + move);
            Coming = Math.Abs(gap - move) > 1;
            _behind &= Coming;
            return Yaw;
        }

        /// <summary>Degrees turned after each of these seconds when a walker with a stick turns by so much (behind: he asked for it).</summary>
        public static double[] Curve(double turn, double[] at, bool reduceMotion = false, double speed = 1, double fps = 60, bool behind = false)
        {
            var h = new CameraHands();
            h.Reset(0);
            if (behind) h.Behind();
            var got = new double[at.Length];
            int k = 0;
            for (int i = 1; k < at.Length; i++)
            {
                h.Step(new HandsInput { Dt = 1 / fps, Stick = true, MoveHeld = true, Going = true, MoveAngle = turn, Want = turn, ReduceMotion = reduceMotion, Speed = speed });
                while (k < at.Length && i / fps >= at[k] - 1e-9) got[k++] = Math.Abs(Delta(0, h.Yaw));
            }
            return got;
        }

        // ---- the two keys for hands that stay on the keyboard

        public const double KeyDegPerSec = 150, KeyRampSeconds = 0.25;
        /// <summary>Degrees a second for a key held so long: a tap is a small step, a hold a steady turn.</summary>
        public static double KeyRate(double heldSeconds) =>
            KeyDegPerSec * (0.4 + 0.6 * Math.Max(0, Math.Min(1, heldSeconds / KeyRampSeconds)));

        static double Norm(double deg) => ((deg % 360) + 360) % 360;

        /// <summary>From a to b by the shorter way, (-180, 180].</summary>
        static double Delta(double a, double b)
        {
            double d = Norm(b - a);
            return d > 180 ? d - 360 : d;
        }
    }

    /// <summary>
    /// What "ahead" means for the move keys in third person. It is the camera's ahead at the moment a direction is pressed, and it
    /// stays so while that direction is held: the camera coming round behind a walker does not bend his path. Another direction is
    /// read from the screen as it is then, so W is always ahead on the screen he looks at. His own hand on the camera turns the path
    /// with it, degree for degree. Pure.
    /// </summary>
    public sealed class MoveBasis
    {
        /// <summary>A stick that wanders less than this still means the same direction; two keys are 45 apart.</summary>
        public const double SameDeg = 30;
        public double Yaw { get; private set; } = 315;
        bool _held;
        double _angle;

        public void Reset(double yaw)
        {
            Yaw = yaw;
            _held = false;
        }

        /// <summary>The keys of this frame, before they become a move.</summary>
        public double Press(bool held, double angle, double cameraYaw)
        {
            if (!held || !_held || Math.Abs(Math.IEEERemainder(angle - _angle, 360)) > SameDeg)
            {
                Yaw = cameraYaw;
                _angle = angle;
            }
            _held = held;
            return Yaw;
        }

        /// <summary>His hand turned the camera by so much.</summary>
        public void Turn(double degrees) => Yaw = (((Yaw + degrees) % 360) + 360) % 360;
    }
}
