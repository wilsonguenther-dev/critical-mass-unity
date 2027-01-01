using System;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// DG-51 and DG-61: hardware and OS events during a live match. View side only: it pauses through the pause menu
    /// (the same path as the Pause key), so the sim sees an ordinary pause in its input stream and determinism holds.
    /// <list type="bullet">
    /// <item>Focus lost (a streamer clicks chat) during a live match: the pause menu opens. Drawing and sound go on (FrameGovernor).</item>
    /// <item>A controller is unplugged during a live match: pause with "Controller disconnected"; when it comes back and the
    /// menu we opened is still up, the match resumes.</item>
    /// <item>The audio output changes (headphones, a dock): the audio system is reset and AudioDeviceChanged fires so the
    /// sound lane (DG-18) can restart its music.</item>
    /// <item>Wake from sleep or a display change: FrameGovernor re-reads the display; this logs the wake.</item>
    /// </list>
    /// "Live match" = a game exists, no title screen, the match is not over, it is not a backdrop behind the menus, and it
    /// is not an autoplay run. Self-installs (DontDestroyOnLoad) like the other services.
    /// </summary>
    public sealed class SystemEvents : MonoBehaviour
    {
        public const string ControllerNotice = "Controller disconnected. Reconnect it to continue.";

        /// <summary>The notice FrameGovernor shows while a controller is missing (null otherwise).</summary>
        public static string Notice { get; private set; }

        /// <summary>Raised on the main thread after the audio output device changed and audio was reset.</summary>
        public static event Action AudioDeviceChanged;
        /// <summary>Integration batch 5: tests that assert no unexpected log turn this off; a real audio device change on the
        /// test machine (headphones, a call) otherwise logs "audio output changed" mid-test and fails it. The reset still runs.</summary>
        public static bool LogAudioResets = true;

        /// <summary>Pauses opened by this class since boot (tests).</summary>
        public static int PausesOpened { get; private set; }

        static GameObject _host;
        bool _pausedForController, _audioChanged, _pendingControllerPause, _usedPadLeft;
        Gamepad _used;
        PauseMenu _pausedMenu;
        float _lastFrameRealtime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (_host != null) return;
            _host = new GameObject("CriticalMass SystemEvents");
            DontDestroyOnLoad(_host);
            _host.AddComponent<SystemEvents>();
        }

        void OnEnable()
        {
            InputSystem.onDeviceChange += OnDeviceChange;
            AudioSettings.OnAudioConfigurationChanged += OnAudioConfigurationChanged;
        }

        void OnDisable()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            AudioSettings.OnAudioConfigurationChanged -= OnAudioConfigurationChanged;
        }

        /// <summary>true while a human is playing a real match (pure inputs; tests).</summary>
        public static bool IsLiveMatch(bool hasWorld, bool titleUp, bool ended, bool backdrop, bool autoplay) =>
            hasWorld && !titleUp && !ended && !backdrop && !autoplay;

        static PauseMenu FindMenu(out SimDriverBehaviour driver, out bool live)
        {
            driver = FindAnyObjectByType<SimDriverBehaviour>();
            PauseMenu menu = FindAnyObjectByType<PauseMenu>();
            bool hasWorld = driver != null && driver.World != null;
            live = IsLiveMatch(hasWorld, FindAnyObjectByType<TitleScreen>() != null,
                hasWorld && driver.World.Match != null && driver.World.Match.Phase == MatchPhase.Ended,
                hasWorld && driver.Request != null && driver.Request.Backdrop, AutoplayArgs.Current.Autoplay);
            return menu;
        }

        void OnApplicationFocus(bool focus)
        {
            if (focus || Application.isEditor || WindowFocus.Ignored) return;
            PauseMenu menu = FindMenu(out _, out bool live);
            if (!live || menu == null || menu.IsOpen) return;
            menu.Pause();
            PausesOpened++;
            Debug.Log("[CM.System] focus lost during a match: paused (drawing and sound continue)");
        }

        /// <summary>A console puts the game to sleep and wakes it again, with or without taking the focus first: a live match
        /// waits behind the pause menu. Every other player hears only OnApplicationFocus, as before.</summary>
        void OnApplicationPause(bool asleep)
        {
            if (!ConsolePlayer.On) return;
            if (asleep) OnApplicationFocus(false);
            Debug.Log(asleep ? "[CM.System] asleep" : "[CM.System] awake again");
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (!(device is Gamepad)) return;
            if (ConsolePlayer.On) Debug.Log("[CM.System] controller " + change);
            if (change == InputDeviceChange.Removed || change == InputDeviceChange.Disconnected)
            {
                _pendingControllerPause = true;   // acted on next frame, on the main loop, after the input update
                if (device == _used) _usedPadLeft = true;
            }
            else if (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected)
            {
                if (Notice == ControllerNotice) Notice = null;
                _pendingControllerPause = _usedPadLeft = false;   // back before the match began
                if (_pausedForController)
                {
                    _pausedForController = false;
                    PauseMenu menu = FindMenu(out _, out _);
                    if (menu != null && menu.IsOpen && menu.CurrentPage == PauseMenu.Page.Root) menu.Resume();
                    Debug.Log("[CM.System] controller reconnected: resumed");
                }
            }
        }

        /// <summary>Whether a controller that left stops the match (pure; tests): the only one, or the one that was playing. A
        /// second one that nobody holds does not play on for it.</summary>
        public static bool LeavesThePlayer(int padsLeft, bool wasTheOneInUse) => padsLeft == 0 || wasTheOneInUse;

        /// <summary>Applies a pending controller pause now (the next frame after the device left; tests call it directly).</summary>
        public void ApplyPending()
        {
            if (!_pendingControllerPause) return;
            if (CriticalMass.Runtime.Menus.LoadingScreen.IsOpen) return;   // the match behind it has not begun: it opens paused
            _pendingControllerPause = false;
            bool used = _usedPadLeft;
            _usedPadLeft = false;
            if (!LeavesThePlayer(Gamepad.all.Count, used)) return;
            PauseMenu menu = FindMenu(out _, out bool live);
            if (!live || menu == null) return;
            Notice = ControllerNotice;
            if (!menu.IsOpen)
            {
                menu.Pause();
                PausesOpened++;
                _pausedForController = true;
                _pausedMenu = menu;
            }
            Debug.Log("[CM.System] controller disconnected during a match: paused");
        }

        void OnAudioConfigurationChanged(bool deviceWasChanged)
        {
            if (deviceWasChanged) _audioChanged = true;   // handled on the next Update, not inside the audio callback
        }

        void Update()
        {
            ApplyPending();
            if (_pausedForController && (_pausedMenu == null || !_pausedMenu.IsOpen))
            {
                // the player went on with something else: no notice, and a later reconnect does not close a pause of theirs
                _pausedForController = false;
                if (Notice == ControllerNotice) Notice = null;
            }
            if (Notice == ControllerNotice && Gamepad.all.Count > 0 && !_pausedForController) Notice = null;
            if (Gamepad.current != null) _used = Gamepad.current;
            float now = Time.realtimeSinceStartup;
            if (_lastFrameRealtime > 0 && now - _lastFrameRealtime > 20f)
                Debug.Log($"[CM.System] resumed after {now - _lastFrameRealtime:0} s without frames (sleep or a hidden window)");
            _lastFrameRealtime = now;
            if (!_audioChanged) return;
            _audioChanged = false;
            try
            {
                AudioConfiguration cfg = AudioSettings.GetConfiguration();
                AudioSettings.Reset(cfg);
                if (LogAudioResets) Debug.Log("[CM.System] audio output changed: audio reset");
                AudioDeviceChanged?.Invoke();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[CM.System] audio reset failed: {e.Message}");
            }
        }
    }
}
