using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The way to the hill on the screen: one direction and one distance for the goal line, the mark at the screen's edge and the trail on the
    /// ground, so that no two of them can point different ways. It only reads the World (HillWay, HillLead).
    /// </summary>
    public static class HillGuide
    {
        static readonly HillWay Way = new HillWay();
        static readonly HillLead Lead = new HillLead();
        static World _world;
        static int _tick = -1, _frame = -1;
        static float _angle, _speed;
        static bool _fresh = true;

        /// <summary>There is a hill, and a player who can walk to it.</summary>
        public static bool Has { get; private set; }
        /// <summary>The place a few steps along the way, and the metres left to the edge of the hill.</summary>
        public static double X { get; private set; }
        public static double Z { get; private set; }
        public static double Metres { get; private set; }
        public static bool Been => Lead.Been;
        public static bool Still => Has && Lead.Still;
        /// <summary>He has not been there yet, or comes no nearer: the way on the ground is due.</summary>
        public static bool Shows => Has && Lead.Shows;
        internal static HillWay Path => Way;
        /// <summary>The goal line sends him to the hill now, or says what wins (DemoHudView sets it).</summary>
        public static bool Leads { get; internal set; }

        /// <summary>One look at the match, once a frame; it only thinks when the match has moved on.</summary>
        internal static void Tick(World w, int me)
        {
            if (w == null || me < 0 || me >= w.ActorCount || w.Config.Hill == null || w.Config.Hill.Radius <= 0) { Has = false; _world = null; return; }
            if (w == _world && w.Tick == _tick) return;
            if (w != _world) _fresh = true;
            _world = w;
            _tick = w.Tick;
            if (HillLead.OnIt(w, me)) { Has = true; X = w.Map.Hill.X; Z = w.Map.Hill.Z; Metres = 0; }   // nothing to look for
            else
            {
                Has = Way.Look(w, w.X[me], w.Z[me], out double x, out double z, out double m);
                X = x;
                Z = z;
                Metres = m;
            }
            Lead.Tick(w, me, Metres);
        }

        /// <summary>The way on the screen, in degrees from "to the right", against the clock. It turns smoothly; the same for all who ask in a frame.</summary>
        public static float Angle(UnityEngine.Camera cam, World w, int me, double alpha)
        {
            if (cam == null || _frame == Time.frameCount) return _angle;
            _frame = Time.frameCount;
            double x = w.PrevX[me] + (w.X[me] - w.PrevX[me]) * alpha, z = w.PrevZ[me] + (w.Z[me] - w.PrevZ[me]) * alpha;
            Vector3 from = SimSpace.ToWorld(x, GroundHeight.At(w.Map, x, z), z), to = SimSpace.ToWorld(X, GroundHeight.At(w.Map, X, Z), Z);
            float want = Degrees(cam, from, to);
            _angle = _fresh ? want : Mathf.SmoothDampAngle(_angle, want, ref _speed, 0.12f, Mathf.Infinity, Mathf.Max(1e-4f, Time.unscaledDeltaTime));
            _fresh = false;
            return _angle;
        }

        /// <summary>From one place on the ground to another, as it looks on the screen. What is behind the camera has no picture: then it goes by where the
        /// camera looks, and up is ahead.</summary>
        public static float Degrees(UnityEngine.Camera cam, Vector3 from, Vector3 to)
        {
            Vector3 a = cam.WorldToScreenPoint(from), b = cam.WorldToScreenPoint(to);
            Vector2 d = new Vector2(b.x - a.x, b.y - a.y);
            if (a.z < 1f || b.z < 1f || d.sqrMagnitude < 4f) d = Flat(cam.transform.right, cam.transform.forward, cam.transform.up, to - from);
            return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        }

        /// <summary>Pure: a step on the ground as right and ahead of a camera, also of one that looks straight down.</summary>
        public static Vector2 Flat(Vector3 right, Vector3 forward, Vector3 up, Vector3 step)
        {
            Vector3 ahead = Mathf.Abs(forward.y) > 0.99f ? up : forward;
            ahead.y = 0f;
            right.y = 0f;
            return new Vector2(Vector3.Dot(step, right.normalized), Vector3.Dot(step, ahead.normalized));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Has = Leads = false;
            _world = null;
            _tick = _frame = -1;
            _angle = _speed = 0f;
            _fresh = true;
        }
    }
}
