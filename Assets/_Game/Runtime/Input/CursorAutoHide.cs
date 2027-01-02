using UnityEngine;

namespace CriticalMass.Runtime.Input
{
    /// <summary>
    /// controls-1 hygiene: the system cursor hides while the player plays on the keyboard alone or on a controller and comes
    /// back the moment the mouse moves or clicks (ControlBindings.ActiveScheme). Never locked or confined: alt-tab and the
    /// window edges behave normally. Installed once with the game (as SystemEvents); off in batch mode (tests, tools).
    /// </summary>
    public sealed class CursorAutoHide : MonoBehaviour
    {
        static GameObject _host;

        /// <summary>The cursor should show for this scheme (pure; tests).</summary>
        public static bool CursorWanted(ControlScheme scheme) => scheme == ControlScheme.KeyboardMouse;

        /// <summary>
        /// a-screens: before the mouse has ever moved or clicked, a controller that is plugged in counts as the way in: the
        /// first page on a television shows no arrow in the middle of the picture. The first touch of the mouse brings it
        /// back (pure; tests).
        /// </summary>
        public static bool CursorWanted(ControlScheme scheme, bool padPlugged, bool mouseEverUsed) =>
            CursorWanted(scheme) && (mouseEverUsed || !padPlugged);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (_host != null || Application.isBatchMode) return;
            _host = new GameObject("CriticalMass CursorAutoHide");
            DontDestroyOnLoad(_host);
            _host.AddComponent<CursorAutoHide>();
        }

        void Update()
        {
            ControlBindings.Sample();
            bool focused = CriticalMass.Runtime.Game.WindowFocus.Now;
            // controls-1 round 2: the same per-frame focus read drives "Mute when in background" (GameSettings.Mix).
            CriticalMass.Runtime.Menu.GameSettings.SetAppFocused(focused);
            bool mouseUsed = !float.IsInfinity(ControlBindings.MouseIdleFor);
            bool want = CursorWanted(ControlBindings.ActiveScheme, UnityEngine.InputSystem.Gamepad.current != null, mouseUsed) || !focused;
            if (Cursor.visible != want) Cursor.visible = want;
        }

        void OnDisable() => Cursor.visible = true;
    }
}
