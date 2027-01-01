using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// The keyboard, mouse and controller of a -hands run: devices of the Input System like any other, so menus, key settings, aim help
    /// and the device rules all see a person's input. The computer's own devices are switched off meanwhile. The controller is plugged
    /// in the first time it is used, because the game shows other prompts when there is one.
    /// </summary>
    public sealed class HandsDevices : IDisposable
    {
        const string Tag = "Hands ";
        const int FramesPerNotch = 3;   // the game counts a wheel notch on its rising edge

        readonly List<InputDevice> _off = new List<InputDevice>();
        readonly InputSettings.BackgroundBehavior _background;
#if UNITY_EDITOR
        readonly InputSettings.EditorInputBehaviorInPlayMode _editorRule;
#endif
        Keyboard _keys;
        Mouse _mouse;
        Gamepad _pad;
        HandsPiece _piece = new HandsPiece { Seconds = 1 };
        readonly HashSet<Key> _down = new HashSet<Key>();
        MouseButton[] _buttons = Array.Empty<MouseButton>();
        Vector2 _sent, _owed, _glideFrom;
        int _notches, _notchWait;

        /// <summary>The cursor in window pixels from the bottom left, as the engine counts.</summary>
        public Vector2 Cursor { get; private set; }
        public bool HasPad => _pad != null;

        public HandsDevices()
        {
            _background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            _editorRule = InputSystem.settings.editorInputBehaviorInPlayMode;   // or keys would go to whichever Editor panel is in front
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            foreach (InputDevice d in InputSystem.devices.ToArray()) SwitchOff(d);
            _keys = InputSystem.AddDevice<Keyboard>(Tag + "Keyboard");
            _mouse = InputSystem.AddDevice<Mouse>(Tag + "Mouse");
            _keys.MakeCurrent();
            _mouse.MakeCurrent();
            InputSystem.onDeviceChange += OnChange;
            Cursor = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = Cursor });
        }

        static bool Plays(InputDevice d) => d is Keyboard || d is Pointer || d is Gamepad || d is Joystick;
        bool Ours(InputDevice d) => d == _keys || d == _mouse || d == _pad || d.name.StartsWith(Tag, StringComparison.Ordinal);

        void SwitchOff(InputDevice d)
        {
            if (!Plays(d) || Ours(d) || !d.enabled) return;
            InputSystem.DisableDevice(d);
            _off.Add(d);
        }

        void OnChange(InputDevice d, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected || change == InputDeviceChange.Enabled) SwitchOff(d);
        }

        public void Dispose()
        {
            InputSystem.onDeviceChange -= OnChange;
            if (_keys != null) InputSystem.RemoveDevice(_keys);
            if (_mouse != null) InputSystem.RemoveDevice(_mouse);
            if (_pad != null) InputSystem.RemoveDevice(_pad);
            _keys = null;
            _mouse = null;
            _pad = null;
            foreach (InputDevice d in _off) if (d.added) InputSystem.EnableDevice(d);
            _off.Clear();
            InputSystem.settings.backgroundBehavior = _background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = _editorRule;
#endif
        }

        /// <summary>The next piece of the list; what stays held is not pressed again.</summary>
        public void Begin(HandsPiece p)
        {
            _owed += _piece.Look - _sent;   // the last piece ended a frame early: nothing of its travel is lost
            _sent = Vector2.zero;
            _glideFrom = Cursor;
            _notches += p.Wheel;
            _piece = p;
            if (p.UsesPad && _pad == null) _pad = InputSystem.AddDevice<Gamepad>(Tag + "Controller");
        }

        /// <summary>Everything let go.</summary>
        public void Release()
        {
            Begin(new HandsPiece { Seconds = 1 });
            _owed = Vector2.zero;
            _notches = 0;
            Feed(0, 0, 960);
        }

        /// <summary>What the hands do in the frame that comes: at seconds into the piece, a frame of dt.</summary>
        public void Feed(double at, double dt, int wide)
        {
            Keys();
            Mouse(at + dt, wide);
            Pad();
        }

        void Keys()
        {
            if (_down.SetEquals(_piece.Keys)) return;
            _down.Clear();
            _down.UnionWith(_piece.Keys);
            InputSystem.QueueStateEvent(_keys, new KeyboardState(_down.ToArray()));
        }

        void Mouse(double until, int wide)
        {
            Vector2 look = _piece.Look * Mathf.Clamp01((float)(until / _piece.Seconds));
            Vector2 by = look - _sent + _owed;
            _sent = look;
            _owed = Vector2.zero;
            by.y = -by.y;   // pictures count down, the engine counts up
            bool locked = UnityEngine.Cursor.lockState == CursorLockMode.Locked;
            Vector2 to = Cursor;
            if (_piece.Point.HasValue)
            {
                float k = Mathf.Clamp01((float)(until / Math.Min(HandsCommand.GlideSeconds, _piece.Seconds)));
                Vector2 goal = ToWindow(_piece.Point.Value, wide, Screen.width, Screen.height);
                to = Vector2.Lerp(_glideFrom, goal, k);
                by += to - Cursor;
            }
            else if (!locked) to += by;
            to.x = Mathf.Clamp(to.x, 0, Screen.width - 1);
            to.y = Mathf.Clamp(to.y, 0, Screen.height - 1);
            float notch = 0;
            if (_notchWait > 0) _notchWait--;
            else if (_notches != 0)
            {
                notch = Math.Sign(_notches);
                _notches -= Math.Sign(_notches);
                _notchWait = FramesPerNotch - 1;
            }
            bool same = _buttons.Length == _piece.Buttons.Count && !_piece.Buttons.Except(_buttons).Any();
            if (by == Vector2.zero && to == Cursor && notch == 0 && same) return;
            Cursor = to;
            _buttons = _piece.Buttons.ToArray();
            var s = new MouseState { position = Cursor, delta = by, scroll = new Vector2(0, notch) };
            foreach (MouseButton b in _buttons) s = s.WithButton(b);
            InputSystem.QueueStateEvent(_mouse, s);
        }

        void Pad()
        {
            if (_pad == null) return;
            var s = new GamepadState { leftStick = _piece.LeftStick, rightStick = _piece.RightStick, leftTrigger = _piece.LeftTrigger, rightTrigger = _piece.RightTrigger };
            foreach (GamepadButton b in _piece.Pad) s = s.WithButton(b);
            InputSystem.QueueStateEvent(_pad, s);
        }

        /// <summary>A place on a picture (from its top left) as a place in the window (from its bottom left). Pure (tests).</summary>
        public static Vector2 ToWindow(Vector2 picture, int wide, int windowW, int windowH)
        {
            float k = windowW / (float)wide;
            return new Vector2(Mathf.Clamp(picture.x * k, 0, windowW - 1), Mathf.Clamp(windowH - 1 - picture.y * k, 0, windowH - 1));
        }
    }
}
