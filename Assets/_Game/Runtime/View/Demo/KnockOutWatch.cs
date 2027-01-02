using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Runtime.View.Mechanics;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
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
    /// Where the camera of the wait looks so that there is always ground in the open part of the picture (over the board): a
    /// fighter on a bridge or at the edge of the island has mostly empty sky round them. It then looks a little more toward the
    /// hill, the least that is enough. Pure: it reads the map.
    /// </summary>
    public static class WatchView
    {
        /// <summary>This share of the open picture must be ground.</summary>
        public const double Enough = 0.5;
        /// <summary>With this share it stays near by, so the followed fighter is still in the picture.</summary>
        public const double Fair = 0.4, Near = 9;
        const double Step = 1.5;
        static readonly double[] Across = { -10, -5, 0, 5, 10 }, Up = { -2, 1, 4, 7 };

        /// <summary>The share of the open picture that is ground when the camera follows (x, z); (ux, uz) is up on the screen.</summary>
        public static double Ground(MapDef m, double x, double z, double ux, double uz)
        {
            int n = 0;
            for (int a = 0; a < Across.Length; a++)
                for (int b = 0; b < Up.Length; b++)
                {
                    int cx = (int)System.Math.Floor(x + ux * Up[b] - uz * Across[a]), cz = (int)System.Math.Floor(z + uz * Up[b] + ux * Across[a]);
                    if (cx >= 0 && cz >= 0 && cx < m.Width && cz < m.Height && m.Cells[cz * m.Width + cx] != Cell.Void) n++;
                }
            return n / (double)(Across.Length * Up.Length);
        }

        public static void Steady(MapDef m, double x, double z, double ux, double uz, out double sx, out double sz)
        {
            double dx = m.Hill.X - x, dz = m.Hill.Z - z, far = System.Math.Sqrt(dx * dx + dz * dz), best = -1;
            sx = x;
            sz = z;
            for (double d = 0; ; d += Step)
            {
                double k = far < 1e-6 ? 1 : System.Math.Min(1, d / far), px = x + dx * k, pz = z + dz * k, g = Ground(m, px, pz, ux, uz);
                if (d > Near && best >= Fair) return;
                if (g > best) { best = g; sx = px; sz = pz; }
                if (g >= Enough || k >= 1) return;
            }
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
        double _x, _z;
        bool _fresh;
        // hill-watch (HillWatch, off by default): one wait's way to the hill, the wait's length (sim s) and when the view left the fighter (s)
        readonly HillPlan _plan = new HillPlan();
        double _wait, _since, _leftAt;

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
                On = _fresh = true;
                _epoch = w.Epoch;
                _target.Begin(w, LocalSeat.Actor);
                DepthNames.Bind(w);
                Line = _target.Line(w);
                GroundView.KeepHigh = true;
                _plan.Reset();   // hill-watch: every wait starts on the one who got you
                HillWatch.Clear();
                _wait = w.Actors[LocalSeat.Actor].RespawnIn;
                _since = 0;
            }
            _target.Step(w, _driver.Alpha);
            if (_target.Held) Line = string.Empty;   // they are gone: nobody to name
            WatchView.Steady(w.Map, _target.X, _target.Z, _camera.UpX, _camera.UpZ, out double x, out double z);
            double near = _fresh ? 1 : 1 - System.Math.Exp(-4 * Time.unscaledDeltaTime);   // it slides there, it never jumps
            _fresh = false;
            _x += (x - _x) * near;
            _z += (z - _z) * near;
            if (HillWatch.On) HillLook(w);   // hill-watch: after the first seconds, the hill (off: nothing here changes)
            else if (_plan.Decided) { _plan.Reset(); HillWatch.Clear(); HillWatch.SetBack(1); ViewZoom.Watch(1); }
            At = SimSpace.ToWorld(_x, 0, _z);
            _camera.Watch(_x, _z);
        }

        /// <summary>hill-watch: from FighterSeconds into the wait the picture goes to the hill and rests there, and the board gets the hill's line.
        /// The time is the wait's own (sim seconds between ticks, as the wall sees them), so a pause stops it with the match.</summary>
        void HillLook(World w)
        {
            Actor me = w.Actors[LocalSeat.Actor];
            double simHz = w.Config.SimHz > 0 ? w.Config.SimHz : 30;
            double since = MatchSpeed.ToReal(_wait - me.RespawnIn - (1 - _driver.Alpha) / simHz);
            if (since > _since) _since = since;
            if (!_plan.Decided)
            {
                if (_since < HillWatch.FighterSeconds) return;
                // the whole hill between the top panels and the board (HillFrame): the point to watch lies e below the hill on the screen,
                // and once the camera's hook is in, the picture also stands back
                double zoom = ViewZoom.Now, aspect = Screen.height > 0 ? Screen.width / (double)Screen.height : 16.0 / 9.0;
                HillFrame.Solve(aspect, HillWatch.FreeTop, HillWatch.FreeBottom, w.Config.Hill.Radius, GameplayCamera.Distance * zoom, HillWatch.PullSeen, out double c, out double back);
                double e = c - CameraFollowTarget.WatchNearer * zoom, hx = w.Map.Hill.X - _camera.UpX * e, hz = w.Map.Hill.Z - _camera.UpZ * e;
                double matchLeft = DemoHooks.FreePlay(w) ? double.PositiveInfinity : MatchSpeed.ToReal(w.Config.MatchSeconds - w.Match.Time);
                _plan.Decide(_x, _z, hx, hz, FeelGate.ReduceMotion, MatchSpeed.ToReal(me.RespawnIn), matchLeft, back);
                _leftAt = _since;
                if (_plan.Leaves) ViewZoom.Watch(_plan.Back);   // the shadows reach as far as the picture will; once, before it sets out
                if (_plan.Leaves && _plan.Cut) _camera.CutHome();   // a cut to the watched point (reduced motion, or a far hill)
            }
            if (HillWatch.PhaseAt(true, _plan.Leaves, HillWatch.FighterSeconds + _since - _leftAt, _plan.Seconds) == HillPhase.Fighter) return;
            _plan.Point(_since - _leftAt, out _x, out _z);
            HillWatch.SetBack(_plan.BackAt(_since - _leftAt));
            Line = string.Empty;   // the fighter is no longer in the picture
            HillWatch.Read(w, me.Team);
        }

        void End()
        {
            On = false;
            Line = string.Empty;
            HillWatch.Clear();
            HillWatch.SetBack(1);
            ViewZoom.Watch(1);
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
