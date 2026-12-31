using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View.Mechanics;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    public enum WatchKind { OwnSpot, Fighter, Kaiju }

    /// <summary>
    /// Whom the picture follows while the player waits to come back (pure: it reads the World and never writes it).
    /// A fighter knocked you out: that fighter. The kaiju did: the kaiju. Nobody did (a fall, falling stone): your own spot.
    /// The choice is made once, at the knock-out. When the followed one is knocked out or leaves, the picture stays where they
    /// were for the rest of the wait, also when they come back somewhere else.
    /// </summary>
    public sealed class WatchTarget
    {
        public WatchKind Kind { get; private set; }
        /// <summary>The fighter followed, or -1.</summary>
        public int Fighter { get; private set; } = -1;
        /// <summary>The followed one was knocked out or left: the point does not move any more.</summary>
        public bool Held { get; private set; }
        /// <summary>The point to look at (sim units).</summary>
        public double X { get; private set; }
        public double Z { get; private set; }

        /// <summary>me was knocked out just now.</summary>
        public void Begin(World w, int me)
        {
            Actor a = w.Actors[me];
            X = w.X[me];
            Z = w.Z[me];
            Fighter = -1;
            Held = false;
            Kind = WatchKind.OwnSpot;
            if (a.LastCause == DamageCause.Fall || a.LastCause == DamageCause.Crush) return;
            int by = a.LastAttacker;
            if (by >= 0 && by < w.ActorCount && by != me)
            {
                Kind = WatchKind.Fighter;
                Fighter = by;
            }
            else if (a.LastCause == DamageCause.KaijuMelee || a.LastCause == DamageCause.KaijuSlam) Kind = WatchKind.Kaiju;
        }

        /// <summary>One frame: alpha is the share of the way from the last tick to this one.</summary>
        public void Step(World w, double alpha)
        {
            if (Held || Kind == WatchKind.OwnSpot) return;
            if (Kind == WatchKind.Kaiju)
            {
                Kaiju k = w.Kaiju;
                if (k.State == KaijuState.Egg || k.KoIn > 0) { Held = true; return; }
                X = k.PrevX + (k.X - k.PrevX) * alpha;
                Z = k.PrevZ + (k.Z - k.PrevZ) * alpha;
                return;
            }
            if (Fighter >= w.ActorCount || !w.Actors[Fighter].Alive || DemoHooks.Benched(w, Fighter)) { Held = true; return; }
            X = w.PrevX[Fighter] + (w.X[Fighter] - w.PrevX[Fighter]) * alpha;
            Z = w.PrevZ[Fighter] + (w.Z[Fighter] - w.PrevZ[Fighter]) * alpha;
        }

        /// <summary>The small line on the knocked-out board. Empty on your own spot: there is nobody to name.</summary>
        public string Line(World w)
        {
            if (Kind == WatchKind.Kaiju) return "Watching the kaiju";
            if (Kind != WatchKind.Fighter || Fighter >= w.ActorCount) return string.Empty;
            string name = DepthNames.Name(Fighter);
            if (!string.IsNullOrEmpty(name)) return "Watching " + name.Substring(0, 1).ToUpperInvariant() + name.Substring(1).ToLowerInvariant();
            Actor a = w.Actors[Fighter];
            return "Watching " + DemoHudWords.TeamName(a.Team) + " " + KillWords.ClassName(a.Cls);
        }
    }

    /// <summary>
    /// While the player waits to come back, the match camera glides to the one who knocked them out and follows. Its angle and
    /// height stay the match's own and it never turns; it only moves over the ground. When the wait ends it is back over the
    /// player at once. Demo build, sandbox matches only; it never writes the World.
    /// </summary>
    [GameOverlay(Order = 71, Scope = OverlayScope.MatchOnly)]
    [DefaultExecutionOrder(32)]   // after JuvenileFollow and HatchShot (a presenter's picture goes first), before the camera's LateUpdate
    public sealed class KnockOutWatch : MonoBehaviour
    {
        /// <summary>The words for the board; empty when nobody is followed.</summary>
        public static string Line { get; private set; } = string.Empty;
        public static bool On { get; private set; }
        /// <summary>The watched point on the ground (world space): the fighters round it are drawn in full.</summary>
        public static Vector3 At { get; private set; }

        readonly WatchTarget _target = new WatchTarget();
        SimDriverBehaviour _driver;
        CameraFollowTarget _camera;
        int _epoch, _lastTick;

        /// <summary>The player of w is waiting to come back (pure).</summary>
        public static bool Waiting(World w, int me) =>
            w != null && DemoHooks.On(w) && w.Match.Phase == MatchPhase.Playing && me >= 0 && me < w.ActorCount && !w.Actors[me].Alive;

        void Update()
        {
            if (_driver == null) _driver = GetComponent<SimDriverBehaviour>();
            World w = _driver != null ? _driver.World : null;
            bool want = DemoBuild.On && !(_driver != null && _driver.HumanAutopilot) && Waiting(w, LocalSeat.Actor);
            if (On && (!want || w.Epoch != _epoch || w.Tick < _lastTick)) End();
            if (!want) return;
            _lastTick = w.Tick;
            if (!On)
            {
                if (_camera == null) _camera = FindAnyObjectByType<CameraFollowTarget>();
                if (_camera == null) return;
                On = true;
                _epoch = w.Epoch;
                _target.Begin(w, LocalSeat.Actor);
                DepthNames.Bind(w);
                Line = _target.Line(w);
                GroundView.KeepHigh = true;
            }
            _target.Step(w, _driver.Alpha);
            At = SimSpace.ToWorld(_target.X, 0, _target.Z);
            _camera.Watch(_target.X, _target.Z);
        }

        void End()
        {
            On = false;
            Line = string.Empty;
            GroundView.KeepHigh = false;
            if (_camera != null) _camera.EndWatch();
        }

        void OnDisable()
        {
            if (On) End();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() { On = false; Line = string.Empty; }
    }
}
