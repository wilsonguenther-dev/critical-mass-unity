using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// The follow button's camera. Off by default, and nothing but the button turns it on. While it is on the high camera flies
    /// to the young kaiju and stays over it. It picks its side once, at the button press: the one that sees his face, with no
    /// building in the way; after that it never turns. Trees that come between the camera and him are faded.
    /// Off again: the button, the camera key (F5), a restart, or the end of the match.
    /// </summary>
    [DefaultExecutionOrder(30)]   // after JuvenileView placed the body, before the camera's LateUpdate
    public sealed class JuvenileFollow : MonoBehaviour
    {
        const float FlySeconds = 0.7f;

        /// <summary>The player asked to follow it.</summary>
        public static bool On { get; private set; }

        public SimDriverBehaviour Driver;
        CameraFollowTarget _camera;
        CameraView? _viewBefore;
        double _fromX, _fromZ;
        float _fly;
        bool _active;
        int _lastTick;

        /// <summary>The panel button.</summary>
        public static void Toggle()
        {
            if (!On) HatchShot.End();   // one picture at a time
            On = !On && JuvenileView.Shown;
        }

        /// <summary>Off now, not at the next frame (another shot is about to take the camera).</summary>
        public static void Stop()
        {
            On = false;
            if (_live != null && _live._active) _live.End();
        }

        static JuvenileFollow _live;
        float? _yaw;

        void Awake() => _live = this;

        /// <summary>How close a body is taken to be when the trees round it are tested (u).</summary>
        public const double BodyRadius = 1.3;

        /// <summary>
        /// The side to follow from, of the four quarter turns: how much of his face it sees (1 = he looks at the camera, -1 =
        /// away), less for every building in the way; the match's own side wins a near tie (pure).
        /// </summary>
        public static float Side(float matchYaw, double facing, System.Func<float, int> buildings)
        {
            float best = matchYaw;
            double bestScore = double.NegativeInfinity;
            for (int q = 0; q < 4; q++)
            {
                float yaw = Mathf.Repeat(matchYaw + 90f * q, 360f);
                double r = yaw * System.Math.PI / 180;
                // Unity yaw looks along (sin, cos); the sim's facing (cos, sin) is (cos, -sin) in Unity's x and z.
                double face = -(System.Math.Sin(r) * System.Math.Cos(facing) - System.Math.Cos(r) * System.Math.Sin(facing));
                double score = face - 0.6 * (buildings != null ? buildings(yaw) : 0) + (q == 0 ? 0.25 : 0);
                if (score > bestScore) { bestScore = score; best = yaw; }
            }
            return best;
        }

        void Update()
        {
            World w = Driver != null ? Driver.World : null;
            if (w == null || !JuvenileView.Shown || w.Match.Phase == MatchPhase.Ended || w.Tick < _lastTick) On = false;   // a restart clears it too
            _lastTick = w != null ? w.Tick : 0;
            if (_active && On && GroundView.ViewOverride != CameraView.TopDown)
            {
                // The camera key was pressed: back to the player, in the view that press chose.
                if (GroundView.ViewOverride.HasValue && !_viewBefore.HasValue) GameSettings.CameraView = GroundView.ViewOverride.Value;
                On = false;
            }
            if (On != _active)
            {
                if (On) Begin(w); else End();
            }
            if (!_active || _camera == null) return;
            _fly = Mathf.Min(1f, _fly + Time.unscaledDeltaTime / FlySeconds);
            float k = Mathf.SmoothStep(0f, 1f, _fly);
            _camera.SetShot(_fromX + (JuvenileView.DrawnX - _fromX) * k, _fromZ + (JuvenileView.DrawnZ - _fromZ) * k, _yaw);
            if (GroundView.Current != null) GroundView.Current.ClearView(JuvenileView.DrawnX, JuvenileView.DrawnZ, BodyRadius, JuvenileModel.HeightU);
        }

        void Begin(World w)
        {
            if (_camera == null) _camera = FindAnyObjectByType<CameraFollowTarget>();
            if (_camera == null) { On = false; return; }
            _active = true;
            _fly = 0f;
            int me = LocalSeat.Actor;
            _fromX = w.X[me];
            _fromZ = w.Z[me];
            _viewBefore = GroundView.ViewOverride;
            GroundView.ViewOverride = CameraView.TopDown;
            float match = (float)CameraHeading.UnityYaw(Driver.Config.Render.CameraYawDeg);
            JuvenileDemoState s = DemoHooks.YoungKaiju(w);
            Vector3 body = SimSpace.ToWorld(JuvenileView.DrawnX, GroundHeight.At(w.Map, JuvenileView.DrawnX, JuvenileView.DrawnZ), JuvenileView.DrawnZ);
            float side = Side(match, s != null ? s.Facing : 0, yaw => GroundView.Current == null ? 0 : GroundView.Current.HardInWay(
                body - CameraFollowTarget.RigRotation(Driver.Config, yaw) * Vector3.forward * (float)GameplayCamera.Distance,
                JuvenileView.DrawnX, JuvenileView.DrawnZ, BodyRadius, JuvenileModel.HeightU));
            _yaw = Mathf.Abs(Mathf.DeltaAngle(side, match)) < 1f ? (float?)null : side;
            if (_yaw.HasValue) _fly = 1f;   // another side is a cut, not a flight across the map
        }

        void End()
        {
            _active = false;
            GroundView.ViewOverride = _viewBefore;
            if (GroundView.Current != null) GroundView.Current.EndClearView();
            if (_camera == null) return;
            if (_yaw.HasValue) _camera.CutHome(); else _camera.ClearOverride();
            _yaw = null;
        }

        void OnDestroy()
        {
            On = false;
            if (_active) End();
            if (_live == this) _live = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => On = false;
    }
}
