using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Interact;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CriticalMass.Runtime.Camera
{
    /// <summary>
    /// The player's own distance in the view from above: the mouse wheel, the keys - and =, D-pad down. It waits for the owners' yes:
    /// <see cref="Default"/> = false. A game started with -zoomAbove has it.
    /// <para>The middle is GameplayCamera.Distance, as ever; the two ends are <see cref="Far"/> times further and as much nearer. The angle
    /// and the lens never change, so the picture only grows or shrinks, and the player stays at the same place on the screen. With the
    /// switch on nothing else moves the distance: the step back in a fight and at the hatch (CameraDirector.Zoom) is not taken.</para>
    /// <para>Only the picture: the sim knows nothing of it, and the aim is the line from the real camera through the pointer. Third person,
    /// watching after the match and a presenter's shot keep their own distance. View only; nothing is allocated in play.</para>
    /// </summary>
    public static class ViewZoom
    {
        public const bool Default = false;
        public const string Flag = "-zoomAbove";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => Override ?? _asked;

        /// <summary>The far end: a standing fighter is 64 px from feet to head at 1080p (85 in the middle, 111 at the near end), and the
        /// screen shows 1.7 times the ground. Further out the corners leave what SceneryFade and the fighters' full models reach.</summary>
        public const double Far = 1.3;
        /// <summary>Turns of the wheel (or taps of a key) from the middle to either end.</summary>
        public const int Notches = 4;
        /// <summary>The time the picture takes to follow (s, critically damped: no jump at the start, no swing at the end).</summary>
        public const double Smooth = 0.07;
        /// <summary>A key held this long goes on by itself, at so many notches a second. A wheel gives no more than that either, so a
        /// trackpad's long stream does not throw the view from one end to the other.</summary>
        public const double HoldAfter = 0.3, PerSecond = 9;

        /// <summary>Where the player wants it: -1 near, 0 the middle, 1 far.</summary>
        public static double Goal { get; private set; }
        static double _at, _v, _bucket = 1, _held;
        static bool _known, _dirty, _filming;
        static double _before;

        /// <summary>The distance now, as a share of GameplayCamera.Distance.</summary>
        public static float Now => On ? (float)Factor(_at) : 1f;

        /// <summary>-1..1 to a share of the distance: equal steps look equal (pure).</summary>
        public static double Factor(double p) => Math.Pow(Far, p < -1 ? -1 : p > 1 ? 1 : p);

        /// <summary>A goal moved by so many notches, + = further away. It rests on the middle on its way through (pure).</summary>
        public static double Moved(double goal, double notches)
        {
            double to = goal + notches / Notches;
            if (goal * to < 0 || Math.Abs(to) < 1e-6) return 0;
            return to < -1 ? -1 : to > 1 ? 1 : to;
        }

        /// <summary>The controller's one button: middle, far, near, and round again (pure).</summary>
        public static double NextStop(double goal) => goal < -0.5 ? 0 : goal < 0.5 ? 1 : -1;

        /// <summary>What the wheel says as notches: some mice count 120 to a notch, others 1, a trackpad sends small parts (pure).</summary>
        public static double WheelNotches(double raw)
        {
            double a = Math.Abs(raw);
            return a >= 30 ? raw / 120 : a > 1 ? Math.Sign(raw) : raw;
        }

        /// <summary>One step toward the goal (pure).</summary>
        public static void Ease(ref double at, ref double v, double goal, double dt)
        {
            if (!(dt > 0)) return;
            double w = 1 / Smooth, d = at - goal, t = (v + w * d) * dt, e = Math.Exp(-w * dt);
            v = (v - w * t) * e;
            at = goal + (d + t) * e;
            if (Math.Abs(at - goal) < 1e-4 && Math.Abs(v) < 1e-3) { at = goal; v = 0; }
        }

        /// <summary>Is the wheel free for the view? Not with the map open, while watching, or with the class whose tools are on it.</summary>
        public static bool OwnsWheel(InputContextKind k, bool toolsOnWheel) => k == InputContextKind.Play && !toolsOnWheel;

        /// <summary>D-pad down has no job in the demo's view from above (elsewhere it is the HUD cursor).</summary>
        public static bool OwnsPad(InputContextKind k, bool demo) => demo && k == InputContextKind.Play;

        /// <summary>CameraFollowTarget, once a frame before it moves. own: the camera is over the player, not in somebody's shot. cut: this
        /// frame is a cut, so the distance does not glide either.</summary>
        public static void Step(SimDriverBehaviour driver, bool own, bool cut, bool free, double dt)
        {
            if (!On) { Shadows(1); return; }
            World w = driver.World;
            bool play = own && free && !GroundView.IsActive && w.Match.Phase == MatchPhase.Playing;
            if (!_known)   // the choice of the last time
            {
                _known = cut = true;
                if (!_filming) Goal = GameSettings.ViewDistance;
            }
            if (play) Read(w, dt); else _held = 0;
            if (!free || w.Match.Phase != MatchPhase.Playing) Keep();
            if (!own || cut) { _at = own ? Goal : 0; _v = 0; }   // a shot is a cut and has the middle; from a shot without a cut it glides
            if (own) Ease(ref _at, ref _v, Goal, dt);
            Shadows(own && !GroundView.IsActive ? Math.Max(Factor(Goal), _at == Goal ? 0 : _own) : 1);
        }

        static void Read(World w, double dt)
        {
            InputContextKind k = InputContext.Current;
            HudInteract hud = HudInteract.Instance;
            if (hud != null && (hud.Reasons & (GateReason.Modal | GateReason.PingWheel)) != 0) { _held = 0; return; }
            double by = 0;
            _bucket = Math.Min(1, _bucket + PerSecond * dt);
            Mouse mouse = Mouse.current;
            double raw = mouse != null ? mouse.scroll.ReadValue().y : 0;
            if (raw != 0 && OwnsWheel(k, BuilderToolbelt.Applies(w, LocalSeat.Actor)))
            {
                double n = WheelNotches(raw), give = Math.Min(Math.Abs(n), _bucket);
                _bucket -= give;
                by -= Math.Sign(n) * give;   // turned away from the hand = nearer
            }
            Keyboard kb = Keyboard.current;
            if (kb != null && k == InputContextKind.Play && !Online.OnlineChatHud.EatsKeys)
            {
                bool further = kb.minusKey.isPressed || kb.numpadMinusKey.isPressed, nearer = kb.equalsKey.isPressed || kb.numpadPlusKey.isPressed;
                if (further == nearer) _held = 0;
                else
                {
                    double way = further ? 1 : -1;
                    if (_held == 0) by += way;
                    else if (_held > HoldAfter) by += way * PerSecond * dt;
                    _held += Math.Max(dt, 1e-6);
                }
            }
            else _held = 0;
            if (by != 0) Set(Moved(Goal, by));
            Gamepad pad = Gamepad.current;
            if (pad != null && pad.dpad.down.wasPressedThisFrame && OwnsPad(k, DemoHud.Active)) Set(NextStop(Goal));
        }

        static void Set(double goal)
        {
            if (goal == Goal) return;
            Goal = goal;
            _dirty = !_filming;
        }

        /// <summary>Writes the choice down, when there is a new one: in the pause, at the end of a match, when the camera goes. Never in play.</summary>
        public static void Keep()
        {
            if (!_dirty) return;
            _dirty = false;
            GameSettings.ViewDistance = Goal;
        }

        // ---- a film's own distance: nothing of it is kept

        public static void Film(double goal)
        {
            if (!_filming) _before = Goal;
            _filming = true;
            Goal = _at = goal < -1 ? -1 : goal > 1 ? 1 : goal;
            _v = 0;
        }

        public static void EndFilm()
        {
            if (!_filming) return;
            _filming = false;
            Goal = _at = _before;
        }

        // ---- the shadows reach as far as the picture does (QualityTable: 35 u covers the middle distance)

        static UniversalRenderPipelineAsset _asset;
        static float _was;
        static double _reach = 1, _own = 1, _watch = 1;

        /// <summary>Once when the view sets out to go further, and once when it has come back, so the shadows do not crawl on the way.</summary>
        static void Shadows(double own)
        {
            _own = own;
            Lay();
        }

        /// <summary>A view that stands back times this much (HillWatch: the picture at the hill) lays them as far for as long as it lasts; 1 gives them back. At once: it
        /// does not wait for the next step of the camera, which may never come (the match or the scene ends in it).</summary>
        public static void Watch(double back)
        {
            _watch = back > 1 ? back : 1;
            Lay();
        }

        static void Lay()
        {
            double reach = Math.Max(_own, _watch);
            if (reach < 1 || FrameGovernor.SafeMode) reach = 1;
            if (reach == 1 && _asset == null) return;
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == _asset && reach == _reach) return;
            if (_asset != null) _asset.shadowDistance = _was;   // another quality level has its own
            _reach = reach;
            _asset = reach == 1 ? null : asset;
            if (_asset == null) return;
            _was = _asset.shadowDistance;
            _asset.shadowDistance = _was * (float)reach;
        }

        /// <summary>The camera goes: the choice is written down and the shadows are as they were.</summary>
        public static void Leave()
        {
            Keep();
            _watch = 1;
            Shadows(1);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _asked = Default || Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));
            _v = _held = 0;
            _bucket = _reach = _own = _watch = 1;
            _known = _dirty = _filming = false;
            _asset = null;
            _at = Goal = 0;
        }
    }
}
