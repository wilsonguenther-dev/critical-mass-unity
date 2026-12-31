using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// The follow button's camera. Off by default, and nothing but the button turns it on. While it is on the high camera flies
    /// to the young kaiju and stays over it; it never turns. Off again: the button, the camera key (F5), a restart, or the end of the match.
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
        public static void Toggle() => On = !On && JuvenileView.Shown;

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
            _camera.SetOverride(_fromX + (JuvenileView.DrawnX - _fromX) * k, _fromZ + (JuvenileView.DrawnZ - _fromZ) * k);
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
        }

        void End()
        {
            _active = false;
            GroundView.ViewOverride = _viewBefore;
            if (_camera != null) _camera.ClearOverride();
        }

        void OnDestroy()
        {
            On = false;
            if (_active) End();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => On = false;
    }
}
