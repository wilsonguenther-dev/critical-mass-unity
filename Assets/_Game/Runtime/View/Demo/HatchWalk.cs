using System;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// The new kaiju's first steps, view only (sandbox matches). The rules put him outside the shrine at once; the picture shows him
    /// break out of the shell where the egg stood, stand there facing the match camera, then jump down between the towers and bound to
    /// the rules' place, wherever that has gone by then. When a blow of his is about to land, or he is knocked out, he hurries there: a
    /// blow never comes from where he is not. In his first moments he then leaves the shell in one leap, straight to that place: the rules'
    /// shortest wind-up is longer than that leap. Everything drawn at his feet or over his head asks Shown, so it stays with him.
    /// </summary>
    public sealed class HatchWalk
    {
        /// <summary>Seconds from the hatch: he is out and lands on the pedestal; he leaves it; he is where the rules have him.</summary>
        public const double OutSeconds = 0.65, LeavesAt = 1.25, ArrivesAt = 2.6;
        /// <summary>The same three for the hatch that is on (HatchMoment takes its time over them).</summary>
        public static double Out => HatchMoment.Now ? HatchStory.Landed : OutSeconds;
        public static double Leaves => HatchMoment.Now ? HatchStory.Leaves : LeavesAt;
        public static double Arrives => HatchMoment.Now ? HatchStory.Arrives : ArrivesAt;
        /// <summary>The hurried way there.</summary>
        public const double HurrySeconds = 0.3;
        /// <summary>While he stands on the pedestal he faces the match camera (Unity yaw).</summary>
        public const float FaceYaw = 45f;
        public const int Bounds = 3;
        /// <summary>How high he comes out over the pedestal, and each bound.</summary>
        public const float OutHeight = 1.5f, BoundHeight = 1.15f;

        /// <summary>He is still on his way (false from ArrivesAt on, and when no hatch was seen).</summary>
        public bool Away { get; private set; }
        /// <summary>Climbing out of the shell; in the air on his way.</summary>
        public bool Climbing { get; private set; }
        public bool Bounding { get; private set; }
        /// <summary>How many of his bounds have come down.</summary>
        public int Down { get; private set; }
        /// <summary>Where he is drawn, and the way he faces while Away.</summary>
        public Vector3 At { get; private set; }
        public float Yaw { get; private set; }
        /// <summary>His drawn speed over the ground, u/s.</summary>
        public double Speed { get; private set; }

        double _hatchTime = double.NaN, _hurry = double.PositiveInfinity, _was = double.NaN;
        Vector3 _gate;
        float _face = FaceYaw;

        // What the rest of the picture asks: one kaiju, one match.
        static World _shownIn;
        static Vector3 _shownAt;
        static double _shownX, _shownZ;

        /// <summary>One picture. since: seconds after the hatch; egg: the pedestal's top under the egg; rules: the rules' place on the
        /// ground; ground: height of the ground at a world point; hurry: MustBeThere.</summary>
        public void Step(World w, double hatchTime, double simTime, Vector3 egg, Vector3 rules, bool hurry, Func<Vector3, float> ground)
        {
            double since = simTime - hatchTime;
            if (!hatchTime.Equals(_hatchTime))
            {
                _hatchTime = hatchTime;
                _hurry = double.PositiveInfinity;
                _was = double.NaN;
                _face = HatchMoment.FacesYaw(w);
                // Between the two towers of the open side, just short of the place the rules chose.
                _gate = new Vector3(egg.x, rules.y, rules.z + Math.Sign(egg.z - rules.z));
            }
            if (since < _hurry && double.IsPositiveInfinity(_hurry) == false) _hurry = double.PositiveInfinity;   // the clock went back
            if (hurry && since >= 0 && since < Arrives && double.IsPositiveInfinity(_hurry)) _hurry = since;
            Away = since >= 0 && since < Arrival(_hurry);
            Down = Landings(since, _hurry);
            if (!Away)
            {
                Climbing = Bounding = false;
                if (_shownIn == w) _shownIn = null;
                return;
            }
            double way = Way(since, _hurry);
            Vector3 p = Along(egg, _gate, rules, (float)way);
            double dt = since - _was;
            p += Around(w, egg, rules, p, (float)way, dt, out float over);
            p.y = way <= 0 ? egg.y : Mathf.Lerp(egg.y, ground(p), Mathf.Clamp01((float)way * Bounds));
            p.y += Lift(since, _hurry) + over;
            if (dt > 0)
            {
                Vector3 d = p - At;
                Speed = Math.Sqrt(d.x * d.x + d.z * d.z) / dt;
                if (way > 0 && d.x * d.x + d.z * d.z > 1e-6f) Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            }
            if (double.IsNaN(_was)) Speed = 0;
            if (way <= 0) { Yaw = _face; Speed = 0; }
            _was = since;
            At = p;
            Climbing = since < Out && since <= _hurry;
            Bounding = !Climbing && way > 0;
            _shownIn = w;
            _shownAt = p;
            _shownX = p.x;
            _shownZ = -p.z;
            _still = way <= 0;
        }

        /// <summary>He has to go now: a blow lands in this many seconds (infinity = none is coming), or he is down (pure). He is there a moment
        /// before it lands, so it is seen to be his.</summary>
        public static bool MustBeThere(bool down, double blowIn) => down || blowIn <= HurrySeconds + 0.15;

        /// <summary>When he is where the rules have him (pure). hurry: seconds after the hatch at which he had to, infinity = never.</summary>
        public static double Arrival(double hurry) =>
            hurry < Arrives ? Math.Min(Arrives, hurry + HurrySeconds) : Arrives;

        /// <summary>Seconds after the hatch as his climb counts them (pure): when he had to leave before he was out, the rest of the climb is
        /// over when he lands, so that he is up, at his full size and free to strike there.</summary>
        public static double Clock(double since, double hurry)
        {
            double lands = hurry + HurrySeconds;
            if (!(since > hurry) || lands >= Out) return since;
            return since < lands ? hurry + (Out - hurry) * (since - hurry) / HurrySeconds : since + Out - lands;
        }

        /// <summary>The same for this hatch.</summary>
        public double Clock(double since) => Clock(since, _hurry);

        /// <summary>The share of the way done, 0 on the pedestal, 1 at the rules' place (pure).</summary>
        public static double Way(double since, double hurry)
        {
            if (!(since > 0)) return 0;
            double end = Arrival(hurry);
            if (since >= end) return 1;
            if (since <= hurry) return Calm(since);
            double from = Calm(hurry);
            return from + (1 - from) * (since - hurry) / (end - hurry);
        }

        /// <summary>Bounds that have come down by now (pure): one leap to his place, when he had to hurry, is one landing.</summary>
        public static int Landings(double since, double hurry)
        {
            if (!(since > 0)) return 0;
            if (since >= Arrival(hurry)) return Bounds;
            return (int)(Calm(Math.Min(since, hurry)) * Bounds + 1e-9);
        }

        static double Calm(double since) => Math.Max(0, Math.Min(1, (since - Leaves) / (Arrives - Leaves)));

        /// <summary>His height over the ground he crosses, or over the pedestal (pure).</summary>
        public static float Lift(double since, double hurry)
        {
            if (!(since > 0) || since >= Arrival(hurry)) return 0;
            if (since <= hurry) return CalmLift(since);
            double q = (since - hurry) / (Arrival(hurry) - hurry);
            // One leap from wherever he was.
            return (float)(CalmLift(hurry) * (1 - q) + 4 * q * (1 - q) * (hurry < Out ? 2.4 : BoundHeight));
        }

        static float CalmLift(double since)
        {
            bool slow = HatchMoment.Now;
            if (slow && since < Out) return HatchStory.Heave(since);
            // Up fast, over the rim of the shell, and down on the same spot.
            if (since < OutSeconds) { double u = Math.Pow(since / OutSeconds, 0.75); return (float)(4 * u * (1 - u) * OutHeight); }
            double way = Calm(since) * Bounds;
            if (way <= 0 || way >= Bounds) return 0;
            double f = way - Math.Floor(way);
            return (float)(4 * f * (1 - f) * (slow ? HatchStory.Bound((int)way) : BoundHeight));
        }

        /// <summary>The way on the ground: out under the arch on the side away from the camera, round its leg, through the gate, then to
        /// the place (pure). Straight to the gate he would go through that leg.</summary>
        public static Vector3 Along(Vector3 egg, Vector3 gate, Vector3 place, float way)
        {
            if (way <= 0f) return egg;
            if (way >= 1f) return place;
            float toGate = Flat(egg, gate);
            Vector3 clear = Vector3.Lerp(egg, gate, ClearOfTheArch / Mathf.Max(ClearOfTheArch, toGate));
            float yaw = FaceYaw * Mathf.Deg2Rad;
            var under = new Vector3(egg.x - Mathf.Sin(yaw) * UnderTheArch, egg.y, egg.z - Mathf.Cos(yaw) * UnderTheArch);
            float bend = 0;
            Vector3 was = egg;
            for (int i = 1; i <= BendSteps; i++) { Vector3 p = Bend(egg, under, clear, i / (float)BendSteps); bend += Flat(was, p); was = p; }
            float a = Flat(clear, gate), b = Flat(gate, place), s = way * (bend + a + b);
            if (bend + a + b < 1e-4f) return place;
            if (s >= bend) return s < bend + a ? Vector3.Lerp(clear, gate, (s - bend) / a) : Vector3.Lerp(gate, place, (s - bend - a) / Mathf.Max(1e-4f, b));
            was = egg;
            for (int i = 1; i <= BendSteps; i++)
            {
                Vector3 p = Bend(egg, under, clear, i / (float)BendSteps);
                float d = Flat(was, p);
                if (s <= d) return Vector3.Lerp(was, p, s / Mathf.Max(1e-4f, d));
                s -= d;
                was = p;
            }
            return clear;
        }

        /// <summary>Metres: how far the bend round the arch's leg swings out, and where it is back on the line to the gate.</summary>
        const float UnderTheArch = 3.1f, ClearOfTheArch = 2.9f;
        const int BendSteps = 16;

        static Vector3 Bend(Vector3 a, Vector3 b, Vector3 c, float t) => (1 - t) * (1 - t) * a + 2 * t * (1 - t) * b + t * t * c;

        static float Flat(Vector3 a, Vector3 b) => Mathf.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z));

        // ---------------------------------------------------------------- round the people on his way

        /// <summary>Metres his middle keeps from a fighter's, and from the lens of who stands behind his fighter; he begins to swing out this far
        /// before them. Where there is no ground beside somebody (the bridge) he goes over him.</summary>
        public const float RoomForOne = 1.9f, RoomForLens = 2.6f, SwingsOut = 3.6f, OverHim = 1.8f;
        const int Most = 64;
        const float Swing = 9f;   // how fast he takes the side, per second
        readonly sbyte[] _pass = new sbyte[Most + 1];
        Vector3 _aside;
        float _over;

        Vector3 Around(World w, Vector3 egg, Vector3 rules, Vector3 p, float way, double dt, out float over)
        {
            over = 0f;
            if (way <= 0f || way >= 1f || double.IsNaN(dt))
            {
                Array.Clear(_pass, 0, _pass.Length);
                _aside = Vector3.zero;
                _over = 0f;
                return Vector3.zero;
            }
            Vector3 dir = Along(egg, _gate, rules, Mathf.Min(1f, way + 0.02f)) - Along(egg, _gate, rules, Mathf.Max(0f, way - 0.02f));
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-8f) return Vector3.zero;
            dir.Normalize();
            p += dir * Mathf.Min(1.6f, (float)Speed / Swing);   // he follows a moment later, so he looks as far ahead as he goes in it
            var side = new Vector3(dir.z, 0f, -dir.x);
            float want = 0f;
            int n = Math.Min(w.ActorCount, Most);
            for (int i = 0; i < n; i++)
            {
                if (!w.Actors[i].Alive) { _pass[i] = 0; continue; }
                Further(ref want, Aside(w, ref _pass[i], p, dir, side, SimSpace.ToWorld(w.X[i], 0, w.Z[i]), RoomForOne));
            }
            if (Camera.GroundView.IsActive && !HatchShot.On)
            {
                UnityEngine.Camera lens = UnityEngine.Camera.main;
                if (lens != null) Further(ref want, Aside(w, ref _pass[Most], p, dir, side, lens.transform.position, RoomForLens));
            }
            // Free of the arch before he swings out, and at the rules' place in the end.
            want *= Mathf.Clamp01(Flat(egg, p) - 1.2f) * Mathf.Clamp01((1f - way) / 0.1f);
            float can = want;
            for (int k = 0; k < 4 && Mathf.Abs(can) > 0.05f && !Ground(w, p + side * can); k++) can *= 0.6f;
            float ease = 1f - Mathf.Exp(-Swing * Mathf.Max(0f, (float)dt));
            float most = 13f * Mathf.Max(0f, (float)dt);
            _aside += Vector3.ClampMagnitude((side * can - _aside) * ease, most);   // a swerve, not a jump, also where his way bends
            _over += Mathf.Clamp(((Mathf.Abs(want) < 0.05f ? 0f : OverHim * Mathf.Clamp01(3f * (1f - can / want))) - _over) * ease, -0.65f * most, 0.65f * most);
            over = _over;
            return _aside;
        }

        static void Further(ref float want, float this_) { if (Mathf.Abs(this_) > Mathf.Abs(want)) want = this_; }

        static bool Ground(World w, Vector3 p) => Terraform.WalkableAt(w.Map, p.x, -p.z);

        /// <summary>How far to the side (along `side`) he has to be here to get past somebody at q. pass: the side he chose, kept until he is past.</summary>
        static float Aside(World w, ref sbyte pass, Vector3 p, Vector3 dir, Vector3 side, Vector3 q, float room)
        {
            Vector3 r = q - p;
            float ahead = r.x * dir.x + r.z * dir.z, off = r.x * side.x + r.z * side.z;
            if (Mathf.Abs(ahead) >= SwingsOut || Mathf.Abs(off) >= room + 1f) { pass = 0; return 0f; }
            if (pass == 0)
            {
                int s = off > 0f ? -1 : 1;
                if (!Ground(w, q + side * (s * room)) && Ground(w, q - side * (s * room))) s = -s;
                pass = (sbyte)s;
            }
            return pass * Mathf.Max(0f, pass * off + RoomAt(ahead, room));
        }

        /// <summary>The room he keeps, this far before or past somebody (pure): all of it beside him, none SwingsOut away.</summary>
        public static float RoomAt(float ahead, float room)
        {
            float u = Mathf.Clamp01((SwingsOut - Mathf.Abs(ahead)) / (SwingsOut - 1.2f));
            return room * (u * u * (3f - 2f * u));
        }

        /// <summary>He still stands where the egg stood.</summary>
        public static bool OnPedestal(World w) => ReferenceEquals(_shownIn, w) && w != null && _still;
        static bool _still;

        /// <summary>He is drawn at this place, which is not the rules' (GrowingUp: it stayed behind for a moment).</summary>
        public static void Stays(World w, Vector3 at)
        {
            _shownIn = w;
            _shownAt = at;
            _shownX = at.x;
            _shownZ = -at.z;
            _still = false;
        }

        /// <summary>The kaiju's place in the picture (rules' coordinates): the rules' own, but while he is on his way the place he is
        /// drawn at. True while he is on his way.</summary>
        public static bool Shown(World w, double alpha, out double x, out double z)
        {
            Kaiju k = w.Kaiju;
            bool away = ReferenceEquals(_shownIn, w);
            x = away ? _shownX : k.PrevX + (k.X - k.PrevX) * alpha;
            z = away ? _shownZ : k.PrevZ + (k.Z - k.PrevZ) * alpha;
            return away;
        }

        /// <summary>The height of his feet while he is on his way.</summary>
        public static float ShownHeight => _shownAt.y;

        /// <summary>Where the hatch is seen and heard: at the egg in a sandbox match, else the rules' place.</summary>
        public static void Hatched(World w, ref double x, ref double z)
        {
            if (!DemoHooks.On(w)) return;
            x = w.Map.Shrine.X;
            z = w.Map.Shrine.Z;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => _shownIn = null;
    }
}
