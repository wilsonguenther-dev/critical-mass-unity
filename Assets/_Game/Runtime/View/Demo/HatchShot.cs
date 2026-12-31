using System;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// HATCH NOW is a show, not only a command: the picture cuts to the egg from its open side, the egg shakes, it breaks, the
    /// kaiju jumps down and the camera goes with him, then it cuts back. Only the presenter's button starts it; a natural
    /// hatch leaves the player's camera alone. Walking, the camera key (F5), FOLLOW IT or a restart ends it at once.
    /// Sandbox matches only; it never writes the World.
    /// </summary>
    [DefaultExecutionOrder(31)]   // after JuvenileFollow, before the camera's LateUpdate
    public sealed class HatchShot : MonoBehaviour
    {
        /// <summary>
        /// The side the egg is seen from: the match camera's own. The arch over the egg now stands across that picture with the egg
        /// inside it (ClearFloor), so 98% of the egg is clear; from 315, the side used before, the arch would stand in front of it.
        /// </summary>
        public const float UnityYaw = 225f;
        /// <summary>Seconds (match clock) of the shaking egg before it breaks, and on the kaiju after.</summary>
        public const double LeadSeconds = 1.3, AfterSeconds = 6.0;
        const double StayOnEgg = 0.35, MoveOver = 1.1;

        static HatchShot _live;
        static bool _watch;

        /// <summary>The picture is on the egg or the new kaiju.</summary>
        public static bool On => _live != null && _live._active;

        /// <summary>Seconds until a pressed hatch really happens; NaN when nobody pressed (the sound gets ready on this).</summary>
        public static double SecondsLeft
        {
            get
            {
                if (_live == null || _live._hatch == null || _live.Driver == null || _live.Driver.World == null) return double.NaN;
                return Math.Max(0, LeadSeconds - (_live.Clock(_live.Driver.World) - _live._from));
            }
        }

        public SimDriverBehaviour Driver;
        CameraFollowTarget _camera;
        HumanInputSource _input;
        CameraView? _viewBefore;
        Action _hatch;
        bool _active, _sent, _letGo;
        double _from, _sentAt, _hatchedAt = double.NaN;
        int _lastTick;

        /// <summary>The panel's button: the picture first, the hatch LeadSeconds later. Without a running match view: the hatch now.</summary>
        public static void Press(Action hatch)
        {
            if (_live == null || !_live.isActiveAndEnabled || _live.Driver == null || _live.Driver.World == null) { hatch(); return; }
            _live.Begin(hatch);
        }

        /// <summary>Hold the picture on the egg (the tour's pictures of it), or let it go.</summary>
        public static void Watch(bool on)
        {
            _watch = on;
            if (_live == null) return;
            if (on) _live.Begin(null);
            else _live.Stop();
        }

        /// <summary>While the picture is held on the kaiju: near by and from the front, on this head (the tour's picture of its face). null = as before.</summary>
        public static void Face(Transform head)
        {
            _face = head;
            _faceYaw = float.NaN;
        }

        /// <summary>While the picture is held: near by, following this point (the tour's film from the egg to the grown kaiju). null = as before.</summary>
        public static void Near(Func<Vector3> point)
        {
            _near = point;
            _nearAt = null;
        }

        static Func<Vector3> _near;
        static Vector3? _nearAt;
        const float NearYaw = 330f, NearPitch = 24f, NearReach = 15f, NearUp = 1.8f, NearFollow = 7f;   // from the open side of the shrine

        static Transform _face;
        static float _faceYaw = float.NaN;
        const float FacePitch = 18f, FaceReach = 9f, FaceTurn = 50f;

        /// <summary>Ends it now; a hatch that was asked for still happens.</summary>
        public static void End()
        {
            _watch = false;
            if (_live != null) _live.Stop();
        }

        void Awake() => _live = this;

        double Clock(World w) => (w.Tick + Driver.Alpha) / w.Config.SimHz;

        void Begin(Action hatch)
        {
            World w = Driver.World;
            if (_hatch != null) return;   // pressed twice
            if (_camera == null) _camera = FindAnyObjectByType<CameraFollowTarget>();
            if (_camera == null) { hatch?.Invoke(); return; }
            JuvenileFollow.Stop();
            _hatch = hatch;
            _from = Clock(w);
            _lastTick = w.Tick;
            _hatchedAt = double.NaN;
            _sent = _letGo = false;
            if (_active) return;
            _active = true;
            _viewBefore = GroundView.ViewOverride;
            GroundView.ViewOverride = CameraView.TopDown;
        }

        void Stop()
        {
            Send();
            if (!_active) return;
            _active = false;
            _face = null;
            _near = null;
            ShrineEgg.Stir = 0f;
            GroundView.ViewOverride = _viewBefore;
            if (GroundView.Current != null) GroundView.Current.EndClearView();
            if (_camera != null) _camera.CutHome();
        }

        void Send()
        {
            Action h = _hatch;
            _hatch = null;
            h?.Invoke();
        }

        void Update()
        {
            if (!_active) return;
            World w = Driver != null ? Driver.World : null;
            if (w == null || w.Tick < _lastTick || w.Match.Phase == MatchPhase.Ended) { _hatch = null; _watch = false; Stop(); return; }
            _lastTick = w.Tick;
            double now = Clock(w);
            if (GroundView.ViewOverride != CameraView.TopDown)
            {
                // The camera key: back to the player, in the view that press chose.
                if (GroundView.ViewOverride.HasValue && !_viewBefore.HasValue) GameSettings.CameraView = GroundView.ViewOverride.Value;
                End();
                return;
            }
            if (_input == null) _input = Driver.GetComponent<HumanInputSource>();
            bool walking = _input != null && _input.State.MoveHeld;
            if (!walking) _letGo = true;                                   // a key still down from before does not count
            else if (_letGo && !_watch) { End(); return; }

            bool out_ = w.Match.Hatched && w.Kaiju.State != KaijuState.Egg;
            if (_hatch != null && (out_ || now - _from >= LeadSeconds)) { Send(); _sent = true; _sentAt = now; }
            if (out_ && double.IsNaN(_hatchedAt)) _hatchedAt = now;
            if (!_watch && (Over(now - _hatchedAt) || (!out_ && _sent && now - _sentAt > 2.0) || (!out_ && !_sent && _hatch == null))) { Stop(); return; }

            ShrineEgg.Stir = out_ || _hatch == null ? 0f : 0.35f + 0.65f * Mathf.Clamp01((float)((now - _from) / LeadSeconds));
            double k = out_ ? Lean(now - _hatchedAt) : 0;
            double kx = w.Kaiju.PrevX + (w.Kaiju.X - w.Kaiju.PrevX) * Driver.Alpha, kz = w.Kaiju.PrevZ + (w.Kaiju.Z - w.Kaiju.PrevZ) * Driver.Alpha;
            double x = w.Map.Shrine.X + (kx - w.Map.Shrine.X) * k, z = w.Map.Shrine.Z + (kz - w.Map.Shrine.Z) * k;
            if (_near != null)
            {
                Vector3 at = _near() + Vector3.up * NearUp;
                _nearAt = _nearAt.HasValue ? Vector3.Lerp(_nearAt.Value, at, 1f - Mathf.Exp(-NearFollow * Time.deltaTime)) : at;
                _camera.SetShot(x, z, NearYaw);
                _camera.SetCloseShot(_nearAt.Value, NearPitch, NearReach);
            }
            else if (_face != null && k >= 1)
            {
                // In front of the face; it cuts to the new front only when the kaiju has turned well away.
                float front = SimSpace.YawDeg(w.Kaiju.Facing) + 180f;
                if (float.IsNaN(_faceYaw) || Mathf.Abs(Mathf.DeltaAngle(front, _faceYaw)) > FaceTurn) _faceYaw = front;
                _camera.SetShot(x, z, _faceYaw);
                _camera.SetCloseShot(_face.position, FacePitch, FaceReach);
            }
            else _camera.SetShot(x, z, UnityYaw);
            if (GroundView.Current != null)
            {
                if (k > 0) GroundView.Current.ClearView(kx, kz, w.Config.Kaiju.Radius, w.Config.Render.KaijuHeight);
                else GroundView.Current.EndClearView();
            }
        }

        /// <summary>The shot is over this long after the hatch; not a number (no hatch yet) is never over (pure).</summary>
        public static bool Over(double sinceHatch) => sinceHatch > AfterSeconds;

        /// <summary>0 on the egg, 1 on the kaiju, this long after the hatch (pure).</summary>
        public static double Lean(double sinceHatch)
        {
            double u = Math.Min(1, Math.Max(0, (sinceHatch - StayOnEgg) / MoveOver));
            return u * u * (3 - 2 * u);
        }

        void OnDestroy()
        {
            _hatch = null;
            if (_active) { _active = false; ShrineEgg.Stir = 0f; GroundView.ViewOverride = _viewBefore; }
            if (_live == this) { _live = null; _watch = false; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() { _live = null; _watch = false; _face = null; _near = null; }
    }

    /// <summary>The new kaiju's jump from the pedestal down to the place the rules put him, view only (sandbox matches).</summary>
    public static class HatchLeap
    {
        public const double Seconds = 0.65;
        const float Height = 1.6f;
        /// <summary>The new hatchling's feet are wider than the old one's: straight up out of the shell first, then over its rim and the
        /// stone, or they would go through both.</summary>
        const float YoungHeight = 2.8f;

        /// <summary>Where he is drawn, this long after the hatch; to: the rules' place.</summary>
        public static Vector3 At(double sinceHatch, Vector3 from, Vector3 to)
        {
            if (!(sinceHatch >= 0) || sinceHatch >= Seconds) return to;
            float u = (float)(sinceHatch / Seconds);
            if (Art.ArtMapping.NewKaijuHatchling)
            {
                Vector3 q = Vector3.Lerp(from, to, u * u * (2f - u));
                q.y = Mathf.Lerp(from.y, to.y, u * u * u) + YoungHeight * 4f * u * (1f - u);
                return q;
            }
            Vector3 p = Vector3.Lerp(from, to, u);
            p.y += Height * 4f * u * (1f - u);
            return p;
        }
    }
}
