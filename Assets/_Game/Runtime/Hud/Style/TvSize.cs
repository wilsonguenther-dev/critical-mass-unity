using System;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using UnityEngine;

namespace CriticalMass.Runtime.Hud.Style
{
    /// <summary>
    /// TV SIZE (Settings, Access; off by default): the pages keep clear of the outer 5 % of the picture, which some televisions
    /// cut off, small words grow to be read from a sofa, the knocked-out board stands lower, and the settings are sorted into
    /// Comfort, Controls, Sound and Picture (from the next time the menu is built). Off, nothing at all is different. Menu pages wear a TvSpace; the
    /// match screen's boxes are laid by DemoHudLayout.
    /// </summary>
    public static class TvSize
    {
        /// <summary>The share of each side that stays empty of anything that matters.</summary>
        public const float Edge = 0.05f;
        public const float EdgeX = HudLayout.RefW * Edge, EdgeY = HudLayout.RefH * Edge;
        /// <summary>No smaller than this on screen, px at 1080p, where the words' own box has the room.</summary>
        public const float Words = 26f;
        /// <summary>The size of a menu page. Pages keep their words at least 31 px from the sides and 17 from the top and bottom,
        /// so at this size those are outside the edge.</summary>
        public const float Page = 0.93f;

        /// <summary>Tests and pictures: on or off whatever the setting says. Null = the setting.</summary>
        public static bool? Override;
        public static bool On => Override ?? SettingsExtras.TvSize;

        /// <summary>The smallest letters of a page drawn at this scale.</summary>
        public static int Floor(float scale) => Mathf.CeilToInt(Words / Mathf.Max(0.1f, scale));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => Override = null;
    }

    /// <summary>
    /// Put on a page's 1920 x 1080 space: at TV SIZE the page is drawn a little smaller, so it clears the edge, and every small
    /// label under it may grow to the floor inside its own box (ContainedText keeps it there). It follows the setting while the
    /// page is open; with the setting off it does nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TvSpace : MonoBehaviour
    {
        float _scale = 1f;
        bool _on;
        int _next;
        Action<bool> _laid;

        public static TvSpace Add(RectTransform space, float scale = TvSize.Page)
        {
            TvSpace t = space.GetComponent<TvSpace>();
            if (t == null) t = space.gameObject.AddComponent<TvSpace>();
            t._scale = scale;
            t.Refresh();
            return t;
        }

        /// <summary>A part of the page that is laid out another way at TV SIZE; called now if it is on, and at every change.</summary>
        public TvSpace OnLaid(Action<bool> lay)
        {
            _laid += lay;
            if (_on) lay(true);
            return this;
        }

        /// <summary>Reads the setting (tests and pictures call it after a page is built).</summary>
        public void Refresh()
        {
            bool on = TvSize.On;
            if (on == _on) { if (on) Raise(); return; }
            _on = on;
            transform.localScale = on ? new Vector3(_scale, _scale, 1f) : Vector3.one;
            _laid?.Invoke(on);
            Raise();
        }

        /// <summary>Labels that were made since the last look get the floor too.</summary>
        void Raise()
        {
            int floor = _on ? TvSize.Floor(_scale) : 0;
            foreach (ContainedText c in GetComponentsInChildren<ContainedText>(true)) c.SetFloor(floor);
            foreach (PromptStrip s in GetComponentsInChildren<PromptStrip>(true)) s.SetFloor(floor);
        }

        void OnEnable()
        {
            SettingsExtras.Changed += Refresh;
            Refresh();
        }

        void OnDisable() => SettingsExtras.Changed -= Refresh;

        void LateUpdate()
        {
            if (!_on || --_next > 0) return;
            _next = 30;
            Raise();
        }
    }
}
