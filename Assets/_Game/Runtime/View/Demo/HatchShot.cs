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
    /// kaiju comes out and jumps down and the camera goes with him, then it cuts back. Only the presenter's button starts it; a natural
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
        /// <summary>HatchMoment: until the grown one has roared. Who walks has his own picture back at once, as ever.</summary>
        public static double After => HatchMoment.Now ? Art.ArtMapping.HatchlingSeconds + GrowingUp.RoarAt + GrowingUp.RoarHeard + 1.5 : AfterSeconds;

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
            _framed = _both = false;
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
            // On the egg, then on the kaiju: he comes out where the egg stood, so the picture goes with him when he goes.
            bool away = false;
            double x = w.Map.Shrine.X, z = w.Map.Shrine.Z;
            if (out_) away = HatchWalk.Shown(w, Driver.Alpha, out x, out z);
            // This may run before the first picture of him: he is in the egg then, not where the rules have him.
            if (out_ && !away && now - _hatchedAt < 0.1) { away = true; x = w.Map.Shrine.X; z = w.Map.Shrine.Z; }
            if (_near != null)
            {
                Vector3 at = _near() + Vector3.up * NearUp;
                _nearAt = _nearAt.HasValue ? Vector3.Lerp(_nearAt.Value, at, 1f - Mathf.Exp(-NearFollow * Time.deltaTime)) : at;
                _camera.SetShot(x, z, NearYaw);
                _camera.SetCloseShot(_nearAt.Value, NearPitch, NearReach);
            }
            else if (_face != null && out_ && !away)
            {
                // In front of the face; it cuts to the new front only when the kaiju has turned well away.
                float front = SimSpace.YawDeg(w.Kaiju.Facing) + 180f;
                if (float.IsNaN(_faceYaw) || Mathf.Abs(Mathf.DeltaAngle(front, _faceYaw)) > FaceTurn) _faceYaw = front;
                _camera.SetShot(x, z, _faceYaw);
                _camera.SetCloseShot(_face.position, FacePitch, FaceReach);
            }
            else
            {
                Frame(w, x, z);
                _camera.SetShot(x + _aside.x, z + _aside.y, UnityYaw);
            }
            if (GroundView.Current != null)
            {
                if (out_) GroundView.Current.ClearView(x, z, w.Config.Kaiju.Radius, w.Config.Render.KaijuHeight);
                else GroundView.Current.EndClearView();
            }
        }

        bool _framed, _both;
        Vector2 _aside;

        /// <summary>HatchMoment: a player who stands near is in the picture with the kaiju, clear of every box of the screen, until the shot ends; the
        /// kaiju may have to give up the middle for it. Who is too far away for one picture sees the kaiju alone, as before.</summary>
        void Frame(World w, double x, double z)
        {
            Vector2 want = Vector2.zero;
            int me = LocalSeat.Actor;
            if (HatchMoment.Now && !_watch && me >= 0 && me < w.ActorCount && w.Actors[me].Alive)
            {
                double a = Driver.Alpha, px = w.PrevX[me] + (w.X[me] - w.PrevX[me]) * a, pz = w.PrevZ[me] + (w.Z[me] - w.PrevZ[me]) * a;
                Vector3 it = SimSpace.ToWorld(x, GroundHeight.At(w.Map, x, z), z), him = SimSpace.ToWorld(px, GroundHeight.At(w.Map, px, pz), pz);
                float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 16f / 9f, share = HatchFrame.Share(it, him, UnityYaw, aspect);
                _both = HatchFrame.Keeps(_both, it, him, share, UnityYaw, aspect);
                if (_both) want = new Vector2((float)(px - x), (float)(pz - z)) * share;
            }
            else _both = false;
            _aside = _framed ? Vector2.Lerp(_aside, want, 1f - Mathf.Exp(-HatchFrame.Follow * (float)Driver.FrameDt)) : want;
            _framed = true;
        }

        /// <summary>The shot is over this long after the hatch; not a number (no hatch yet) is never over (pure).</summary>
        public static bool Over(double sinceHatch) => sinceHatch > After;
        /// <summary>The hatch is still what everybody looks at, in every view.</summary>
        public static bool Shows(double sinceHatch) => !Over(sinceHatch);

        void OnDestroy()
        {
            _hatch = null;
            if (_active) { _active = false; ShrineEgg.Stir = 0f; GroundView.ViewOverride = _viewBefore; }
            if (_live == this) { _live = null; _watch = false; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() { _live = null; _watch = false; _face = null; _near = null; }
    }
}
