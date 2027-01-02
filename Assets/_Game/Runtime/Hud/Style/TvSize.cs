using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using UnityEngine;

namespace CriticalMass.Runtime.Hud.Style
{
    /// <summary>
    /// TV SIZE (Settings, Access; off by default): the pages keep clear of the outer 5 % of the picture, which some televisions
    /// cut off, small words grow to be read from a sofa, the knocked-out board stands lower, and the settings are sorted into
    /// Comfort, Controls, Sound and Picture (from the next time the menu is built). Off, the pages keep their places and only words smaller than the reading floor (ReadFloor: 24 px at 1080p, 18 px on a
    /// 720p picture) grow, inside their own boxes. Menu pages wear a TvSpace; the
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
        /// so at this size those are inside the edge. 486 / (540 - 17) = 0.92925 and 864 / (960 - 31) = 0.93003: rounded down, never up
        /// (0.93 left the top and bottom words 0.4 units in the edge).</summary>
        public const float Page = 0.929f;

        /// <summary>Tests and pictures: on or off whatever the setting says. Null = the setting.</summary>
        public static bool? Override;
        /// <summary>Tests: the canvas scale the pages read their reading floor at (the screen shape under test). Null = the canvas's.</summary>
        public static float? ScaleOverride;
        public static bool On => Override ?? SettingsExtras.TvSize;

        /// <summary>The smallest letters of a page drawn at this scale.</summary>
        public static int Floor(float scale) => Mathf.CeilToInt(Words / Mathf.Max(0.1f, scale));

        /// <summary>Reading floor with the setting off, px on the screen at 1080 high (the page's own units at 1080p).</summary>
        public const float ReadAt1080 = 24f;
        /// <summary>Reading floor on any screen, px on the screen: a 720p picture draws the page at two thirds, so 27 units.</summary>
        public const float ReadLeast = 18f;

        /// <summary>
        /// The smallest letters a menu page asks for, in the page's own units, on a canvas drawn at canvasScale (min(w/1920,
        /// h/1080)), the page itself drawn at pageScale (TV SIZE shrinks it). Off: 24 px at 1080p and 18 px on a 720p picture;
        /// on: also the TV floor. A label grows to it only where its own box has the room (ContainedText.SetFloor).
        /// </summary>
        public static int ReadFloor(float canvasScale, bool tv, float pageScale = Page)
        {
            float s = Mathf.Max(0.1f, canvasScale), page = tv ? Mathf.Max(0.1f, pageScale) : 1f;
            float units = Mathf.Max(ReadAt1080, ReadLeast / s) / page;
            int floor = Mathf.CeilToInt(units - 0.01f);
            return tv ? Mathf.Max(floor, Floor(page)) : floor;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            Override = null;
            ScaleOverride = null;
        }
    }

    /// <summary>
    /// Put on a page's 1920 x 1080 space: at TV SIZE the page is drawn a little smaller, so it clears the edge, and every small
    /// label under it may grow to the floor inside its own box (ContainedText keeps it there). It follows the setting while the
    /// page is open; with the setting off the page keeps its size and only the reading floor (TvSize.ReadFloor) applies.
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
            if (on == _on) { Raise(); return; }
            _on = on;
            transform.localScale = on ? new Vector3(_scale, _scale, 1f) : Vector3.one;
            _laid?.Invoke(on);
            Raise();
        }

        /// <summary>The floor last handed to the labels (tests).</summary>
        public int AppliedFloor { get; private set; } = -1;

        /// <summary>The canvas's drawing scale (1 in edit mode and before the first layout).</summary>
        float CanvasScale()
        {
            if (_canvas == null) _canvas = GetComponentInParent<Canvas>(true);
            if (TvSize.ScaleOverride.HasValue) return TvSize.ScaleOverride.Value;
            Canvas root = _canvas != null ? _canvas.rootCanvas : null;
            return root != null && root.scaleFactor > 1e-4f ? root.scaleFactor : 1f;
        }

        /// <summary>Labels that were made since the last look get the floor too; with the setting off the reading floor
        /// (a-screens: 24 px at 1080p, 18 px on a 720p picture), on the TV floor. Lists are kept, so no garbage.</summary>
        void Raise()
        {
            _raisedAt = CanvasScale();
            int floor = TvSize.ReadFloor(_raisedAt, _on, _scale);
            AppliedFloor = floor;
            GetComponentsInChildren(true, _texts);
            // a1-screens-2: the words and key caps of a hint line are the line's to grow, by its one factor (PromptStrip.SetFloor);
            // floored here as well they grew a second time, by another factor than the keys
            for (int i = 0; i < _texts.Count; i++)
                if (_texts[i].GetComponentInParent<PromptStrip>(true) == null) _texts[i].SetFloor(floor);
            GetComponentsInChildren(true, _strips);
            for (int i = 0; i < _strips.Count; i++) _strips[i].SetFloor(floor);
            _texts.Clear();
            _strips.Clear();
        }

        Canvas _canvas;
        readonly List<ContainedText> _texts = new List<ContainedText>(64);
        readonly List<PromptStrip> _strips = new List<PromptStrip>(4);

        void OnEnable()
        {
            SettingsExtras.Changed += Refresh;
            Refresh();
        }

        void OnDisable() => SettingsExtras.Changed -= Refresh;

        bool _drawn;
        float _raisedAt = -1f;

        void LateUpdate()
        {
            // a page that is not drawn (the pause page during play) does no work; the frame it comes up, and the frame the
            // window changes size, it gets its floor before it is drawn, then a look twice a second for new labels
            if (_canvas == null) _canvas = GetComponentInParent<Canvas>(true);
            if (_canvas != null && !_canvas.enabled) { _drawn = false; return; }
            bool fresh = !_drawn || Mathf.Abs(CanvasScale() - _raisedAt) > 1e-4f;
            if (!fresh && --_next > 0) return;
            _drawn = true;
            _next = 30;
            Raise();
        }
    }
}
