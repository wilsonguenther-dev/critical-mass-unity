using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menu
{
    /// <summary>
    /// A page that has just opened does not listen for a moment, so that the press that opened it cannot also press what is on
    /// it (MenuItem.SubmitBlockedUntil). A new press of A or Enter in that moment used to be lost without a sign. It is kept
    /// here and given to the same item as soon as the page listens, unless the player has moved on or the page has gone.
    /// A mouse click is still dropped: the second half of a double-click must not choose anything (owner walk 1).
    /// </summary>
    public static class EarlyPress
    {
        /// <summary>A longer block is not a page opening (a new button is being chosen in the settings): nothing is kept.</summary>
        public const float LongestSeconds = 1f;

        static Selectable _who;
        static float _giveUp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            _who = null;
            _giveUp = 0f;
        }

        /// <summary>Whether a press in this frame is a new one, and not the one that opened the page (pure; tests).
        /// since = the frame the block began in, int.MaxValue = a page that came by itself.</summary>
        public static bool Keeps(float now, float until, int frame, int since) =>
            now < until && until - now <= LongestSeconds && since < int.MaxValue - 1 && frame > since + 1;

        /// <summary>The same for a press now.</summary>
        public static bool KeepsNow => Keeps(Time.unscaledTime, MenuItem.SubmitBlockedUntil, Time.frameCount, MenuItem.BlockedSince);

        /// <summary>who was pressed while the page does not listen yet.</summary>
        public static void Keep(Selectable who)
        {
            if (!Application.isPlaying || who == null || !who.isActiveAndEnabled || !KeepsNow) return;
            if (_who == who && Time.unscaledTime < _giveUp) return;
            _who = who;
            _giveUp = MenuItem.SubmitBlockedUntil + 0.1f;
            who.StartCoroutine(Give(who));
        }

        static IEnumerator Give(Selectable who)
        {
            while (_who == who && Time.unscaledTime < MenuItem.SubmitBlockedUntil && IsOn(who)) yield return null;
            if (_who != who) yield break;
            _who = null;
            if (IsOn(who) && Time.unscaledTime >= MenuItem.SubmitBlockedUntil)
                ExecuteEvents.Execute(who.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);   // its sound too
        }

        /// <summary>It is still the chosen one, on a page that is up.</summary>
        static bool IsOn(Selectable who)
        {
            EventSystem es = EventSystem.current;
            if (who == null || es == null || es.currentSelectedGameObject != who.gameObject || !who.IsInteractable()) return false;
            Canvas c = who.GetComponentInParent<Canvas>();
            return c == null || c.enabled;
        }
    }

    /// <summary>
    /// Sofa rules (a player with only a controller, far from a TV): the words and choices that depend on the device in use
    /// or on the machine being a console. Pure, so every page reads the same rule and the tests check it.
    /// </summary>
    public static class Sofa
    {
        public const string PressAnyKey = "PRESS ANY KEY", PressAnyButton = "PRESS ANY BUTTON";

        /// <summary>The "press to go on" line for the device used last.</summary>
        public static string PressWords(CriticalMass.Runtime.Input.ControlDevice d) =>
            d == CriticalMass.Runtime.Input.ControlDevice.Gamepad ? PressAnyButton : PressAnyKey;

        /// <summary>
        /// The machine closes its games itself, so a game offers no QUIT of its own (pure; tests): a console platform, or a
        /// console running a desktop-style app build (it reports itself as a console device).
        /// </summary>
        public static bool ClosesItsOwnGames(bool consolePlatform, DeviceType device) => consolePlatform || device == DeviceType.Console;

        /// <summary>The same for this machine.</summary>
        public static bool ClosesItsOwnGamesHere => ClosesItsOwnGames(Application.isConsolePlatform, SystemInfo.deviceType);
    }
}
