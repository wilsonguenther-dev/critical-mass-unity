using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using CriticalMass.Runtime.Hud.Interact;
using CriticalMass.Runtime.Spectator;
using CriticalMass.Sim.Config;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>
    /// DEMO CONTROLS (F1, D-pad left on a controller, or the pause menu's line of the same name), in a sandbox match only. The match keeps running behind it: the panel never sets Paused, so a command
    /// lands on the next tick and its result shows at once. Rows come from DemoPanelRows; DemoPanelView
    /// draws them and nothing else.
    /// </summary>
    [GameOverlay(Order = 97, Scope = OverlayScope.MatchOnly)]
    public sealed class DemoPanel : MonoBehaviour
    {
        /// <summary>The panel is on screen in this match.</summary>
        public static bool IsOpen { get; private set; }

        /// <summary>The match on screen is a sandbox match, so F1 belongs to this panel and not to the debug box.</summary>
        public static bool OwnsF1 { get; private set; }

        /// <summary>Opens the board on a controller (pings, its other job, are off in the demo).</summary>
        public const string PadPath = "<Gamepad>/dpad/left";

        /// <summary>A controller is on the board now: its stick, D-pad, A and B belong to the board and not to the fighter.</summary>
        public static bool PadDrives => IsOpen && _front && ControlBindings.ActiveDevice == ControlDevice.Gamepad;

        static bool _front;   // nothing lies over the board
        bool _wasFree;

        readonly DemoPanelContext _context = new DemoPanelContext();
        HumanInputSource _input;
        DemoPanelView _view;

        void Start()
        {
            var driver = GetComponent<SimDriverBehaviour>();
            World w = driver != null ? driver.World : null;
            if (w == null || !DemoHooks.On(w))
            {
                enabled = false;
                return;
            }
            _context.Driver = driver;
            _context.World = w;
            _input = GetComponent<HumanInputSource>();
            DemoPanelRows.Build();
            _view = gameObject.AddComponent<DemoPanelView>();
            _view.Build(_context, () => SetOpen(false));
            OwnsF1 = true;
            SetOpen(false);
        }

        void Update()
        {
            // Under the pause menu nothing ticks, so a button would seem dead: the panel steps aside until the match resumes.
            bool paused = _input != null && _input.State.Paused;
            Keyboard kb = Keyboard.current;
            if (!paused && kb != null && kb.f1Key.wasPressedThisFrame) SetOpen(!IsOpen);
            _front = !paused && !LoadingScreen.IsOpen && !ControlsCardScreen.IsOpen && !FullMap.IsOpen && _context.World.Match.Phase != MatchPhase.Ended;
            Pad(Gamepad.current);
            _view.Show(IsOpen && !paused);
        }

        /// <summary>D-pad left opens the board, B closes it, and the view walks it. A press counts only if nothing lay over the
        /// match a frame ago: the button that closes the pause menu does not work the board too.</summary>
        void Pad(Gamepad pad)
        {
            ControlBindings.Sample();
            bool free = _front && _wasFree;
            _wasFree = _front;
            if (pad != null && free)
            {
                if (!IsOpen) { if (pad.dpad.left.wasPressedThisFrame && PadMayOpen()) { SetOpen(true); free = false; } }
                else if (pad.buttonEast.wasPressedThisFrame && PadDrives) SetOpen(false);
            }
            if (PadDrives && pad != null) _view.Steer(pad, free, Time.unscaledTime);
            else _view.LeavePad();
        }

        /// <summary>D-pad left picks a class on the knocked-out board, walks the HUD's cards, and jumps between places while watching.</summary>
        static bool PadMayOpen() => !KnockedOutBoard.Shown && !SpectatorMode.IsSpectating && !(HudInteract.Instance != null && HudInteract.Instance.HudFocus);

        public void SetOpen(bool open)
        {
            if (_view == null) return;
            // A presenter is never cut off: from the first look at the board this match has no whistle.
            if (open && !DemoHooks.FreePlay(_context.World)) DemoHooks.Queue(_context.World, new DemoCommand(DemoCommandKind.BoardOpened));
            // The enemies added from the panel stand still while it is open, so nobody is hit behind it.
            if (IsOpen && !open) DemoHooks.Queue(_context.World, new DemoCommand(DemoCommandKind.ReleaseEnemies));
            IsOpen = open;
            _view.Show(open);
        }

        void OnDestroy()
        {
            if (_view == null) return;   // a normal match: never owned the statics
            IsOpen = _front = false;
            OwnsF1 = false;
        }

        /// <summary>SimDriverBehaviour, on the player's frame each tick: with the panel open the two mouse buttons work the panel,
        /// so they never swing or cast. Everything on the keyboard still plays.</summary>
        public static void KeepMouseOffTheFight(InputFrame frame)
        {
            if (!IsOpen) return;
            frame.Attack = false;
            frame.Ability = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            IsOpen = _front = false;
            OwnsF1 = false;
        }
    }
}
