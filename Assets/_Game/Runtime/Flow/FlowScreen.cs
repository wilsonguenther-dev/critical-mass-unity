using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Flow
{
    /// <summary>
    /// Base of the DG-01 screens (main menu, match setup, results), built in code like the HUD and the pause menu: a
    /// Screen Space - Camera canvas above the HUD (sorting 30, under the pause menu's 40), a Void Navy wash, a 1920x1080
    /// layout space and MenuItem stickers from MenuWidgets, so keyboard (arrows, Enter), mouse (hover, click) and controller
    /// (stick or d-pad, A) share one EventSystem focus, as in the pause menu. B, Escape and Start mean Back (Escape and
    /// Start arrive through FlowDirector's PauseHandler, B here). Focus is never lost: when nothing of this screen is
    /// selected, the last focused item (or the default) is selected again, so a focus is always visible.
    /// <para>Show plays a 180 ms fade and 28 px rise and Hide a 120 ms fade (UiMotion: unscaled time, view only, never
    /// touches the sim; Reduce motion keeps the fade and drops the rise, and hides at once). A hiding screen stops taking
    /// input on the first frame, so the screen under it is live while the fade finishes.</para>
    /// </summary>
    public abstract class FlowScreen : MonoBehaviour
    {
        public const float TransitionSeconds = UiMotion.EnterSeconds;
        public const float RisePx = UiMotion.RisePx;
        /// <summary>Top of the key-hint line: inside the HUD's 24 px edge margin at the bottom of the 1080 space.</summary>
        public const float HintY = HudLayout.RefH - HudLayout.Margin - 36f;
        /// <summary>A press that opened a screen must not also press its focused button.</summary>
        /// <para>Owner walk 1: 0.3 s (was 0.15), longer than a double-click, so a double-click on a mode card opens class select
        /// and never also picks the class under the pointer.</para>
        public const float SubmitGuardSeconds = 0.3f;

        public Canvas Canvas { get; private set; }
        public bool IsVisible { get; private set; }
        public FlowDirector Director;

        /// <summary>The focused item when the screen opens.</summary>
        protected MenuItem DefaultFocus;
        /// <summary>The one item focused when the screen opens (tests check every screen has exactly one).</summary>
        public MenuItem DefaultItem => DefaultFocus;
        protected RectTransform Space { get; private set; }
        Text _hint;
        PromptStrip _hintStrip;
        CanvasGroup _group;
        RectTransform _rise;
        MenuItem _lastFocus;
        float _shownAt, _hiddenAt, _alphaAtHide;
        UiTextScale _textScale;

        /// <summary>The text-size setting as applied to this screen (tests).</summary>
        public UiTextScale TextScale => _textScale;
        bool _built, _hiding;

        protected static Color Navy => CMTokens.VoidNavy.Color;
        protected static Color Cream => CMTokens.WarmCream.Color;
        protected static Color Brass => CMTokens.ToolBrass.Color;

        /// <summary>Builds the screen's content into the 1920x1080 space (y down from the top-left).</summary>
        protected abstract void BuildContent(RectTransform space);

        /// <summary>Back: Escape, Start, B or the screen's Back button. Never a dead end.</summary>
        public abstract void Back();

        protected virtual string HintKeys => "ENTER SELECT   ·   ESC BACK";
        protected virtual string HintPad => "A SELECT   ·   B BACK";
        protected virtual float WashAlpha => 0.55f;
        /// <summary>A new press while the page is still opening counts once it listens (EarlyPress). Not on a page that comes by
        /// itself while the player is still pressing things.</summary>
        protected virtual bool KeepsEarlyPresses => true;
        bool _backWaits;
        /// <summary>The painted picture behind the screen in the demo build's look (WoodSprites.Backdrops); null = this screen
        /// does not wear the look.</summary>
        protected virtual string Backdrop => null;
        /// <summary>The key-hint line stays under the painted look (the approved main menu picture has none).</summary>
        protected virtual bool PaintedHint => false;
        bool HintOff => Painted && !PaintedHint;
        bool Painted => MenuLook.On && Backdrop != null;
        MenuCover _cover;
        /// <summary>The painted picture is fully up: nothing behind this screen can be seen.</summary>
        /// <summary>hunt 2 (F1): shown and fully faded in (painted or not).</summary>
        public bool FullyShown => IsVisible && _group != null && _group.alpha >= 0.999f;
        public bool PictureUp => IsVisible && _built && Painted && _group != null && _group.alpha >= 0.999f;

        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            PauseMenu.EnsureEventSystem(transform);
            var go = new GameObject(GetType().Name + " Canvas", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(transform, false);
            Canvas = go.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.sortingOrder = 30;
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            Canvas.worldCamera = cam;
            Canvas.planeDistance = cam != null ? Mathf.Max(0.42f, cam.nearClipPlane * 1.35f) : 0.42f;
            go.AddComponent<GraphicRaycaster>();
            _group = go.AddComponent<CanvasGroup>();
            var root = (RectTransform)go.transform;

            Image wash = MenuUi.Rt(root, "Wash").gameObject.AddComponent<Image>();
            MenuUi.Stretch(wash.rectTransform);
            wash.color = CMTokens.WithAlpha(Navy, WashAlpha);
            wash.raycastTarget = true;   // nothing behind the screen reacts to the mouse

            if (Painted)
            {
                using (MenuLook.BeginMenu()) MenuLook.Backdrop(root, Backdrop);
                _cover = MenuCover.Attach(this);
            }

            _rise = MenuUi.Rt(root, "Rise");
            MenuUi.Stretch(_rise);
            RectTransform space = MenuUi.Rt(_rise, "Space");
            space.anchorMin = space.anchorMax = new Vector2(0.5f, 0.5f);
            space.pivot = new Vector2(0.5f, 0.5f);
            space.sizeDelta = new Vector2(HudLayout.RefW, HudLayout.RefH);
            Space = space;
            TvSpace.Add(space);
            using (MenuLook.BeginMenu(Painted)) BuildContent(space);
            using (MenuLook.BeginMenu(Painted))
                _hint = MenuUi.Label(space, "Hint", CMTokens.Ui, UiScale.TypeSmall, Cream, TextAnchor.MiddleCenter, 260f, HintY, 1400f, 36f, "", 2f);
            if (HintOff) _hint.gameObject.SetActive(false);
            Canvas.enabled = false;
            // Polish pass 1: the UI scale setting grows every line inside its own box (UiTextScale).
            _textScale = UiTextScale.Capture(space);
            UpdateScale();
        }

        public virtual void Show()
        {
            EnsureBuilt();
            IsVisible = true;
            _hiding = false;
            Canvas.enabled = true;
            _group.blocksRaycasts = true;
            _group.interactable = true;
            _shownAt = Time.unscaledTime;
            _group.alpha = 0f;
            _rise.anchoredPosition = new Vector2(0f, -UiMotion.Rise);
            MenuItem.SubmitBlockedUntil = Mathf.Max(MenuItem.SubmitBlockedUntil, Time.unscaledTime + SubmitGuardSeconds);
            if (!KeepsEarlyPresses) MenuItem.DropEarlyPresses();
            _backWaits = false;
            OnShow();
            _lastFocus = null;
            Focus(DefaultFocus);
            UpdateHint();
            UpdateScale();
        }

        protected virtual void OnShow()
        {
        }

        public virtual void Hide()
        {
            if (!IsVisible) return;
            IsVisible = false;
            if (_cover != null) _cover.Drop();
            // Polish pass 1: a short fade out instead of a pop; input goes to whatever is under it at once.
            if (_group != null)
            {
                _group.blocksRaycasts = false;
                _group.interactable = false;
                _alphaAtHide = _group.alpha;
            }
            _hiddenAt = Time.unscaledTime;
            _hiding = Canvas != null && Canvas.enabled && !UiMotion.Reduced && isActiveAndEnabled;
            if (!_hiding && Canvas != null) Canvas.enabled = false;
            EventSystem es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject != null && Canvas != null &&
                es.currentSelectedGameObject.transform.IsChildOf(Canvas.transform))
                es.SetSelectedGameObject(null);
        }

        /// <summary>Selects item (null: the default focus).</summary>
        public void Focus(MenuItem item)
        {
            if (item == null || !item.IsInteractable()) item = DefaultFocus;
            if (item == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(null);
            item.Select();
            _lastFocus = item;
        }

        /// <summary>The focused item of this screen, or null.</summary>
        public MenuItem Focused
        {
            get
            {
                EventSystem es = EventSystem.current;
                GameObject sel = es != null ? es.currentSelectedGameObject : null;
                if (sel == null || Canvas == null || !sel.transform.IsChildOf(Canvas.transform)) return null;
                return sel.GetComponent<MenuItem>();
            }
        }

        public void UpdateScale()
        {
            if (Canvas == null) return;
            UnityEngine.Camera cam = Canvas.worldCamera;
            if (cam == null)
            {
                cam = UnityEngine.Camera.main;
                if (cam != null) Canvas.worldCamera = cam;
            }
            float w = cam != null ? cam.pixelWidth : Screen.width, h = cam != null ? cam.pixelHeight : Screen.height;
            if (w < 1 || h < 1) return;
            float s = HudLayout.Scale(w, h);
            if (Mathf.Abs(Canvas.scaleFactor - s) > 1e-4f) Canvas.scaleFactor = s;
            if (_textScale != null) _textScale.Apply(UiTextScale.Setting);
            OnScale(s);
        }

        /// <summary>The canvas scale changed or was applied (icon tiers).</summary>
        protected virtual void OnScale(float scale)
        {
        }

        void UpdateHint()
        {
            if (_hint == null || HintOff) return;
            string hint = ControlBindings.ActiveDevice == ControlDevice.Gamepad ? HintPad : HintKeys;
            HudText.Set(_hint, hint);
            // 2026-11-12: the hint's key words are drawn as glyphs (the text stays as the hidden plain line).
            if (_hintStrip == null && _hint != null)
            {
                _hintStrip = PromptStrip.Make(_hint.transform.parent, "Hint Prompts", 30f, _hint.fontSize, _hint.color);
                _hintStrip.Sentences = Painted;
                RectTransform hr = _hint.rectTransform, sr = _hintStrip.Rect;
                sr.anchorMin = hr.anchorMin;
                sr.anchorMax = hr.anchorMax;
                sr.pivot = hr.pivot;
                sr.sizeDelta = new Vector2(hr.sizeDelta.x, 44f);
                sr.anchoredPosition = hr.anchoredPosition;
                _hint.enabled = false;
            }
            if (_hintStrip != null) _hintStrip.SetHint(hint, ControlBindings.ActiveDevice);
        }

        /// <summary>The screen is fading out (hidden for input, still drawn for at most UiMotion.ExitSeconds).</summary>
        public bool IsLeaving => _hiding;

        void OnDisable()
        {
            if (!_hiding) return;
            _hiding = false;
            if (Canvas != null) Canvas.enabled = false;
        }

        protected virtual void Update()
        {
            if (!IsVisible)
            {
                if (!_hiding) return;
                float a = UiMotion.Exit(Time.unscaledTime - _hiddenAt);
                _group.alpha = a * _alphaAtHide;
                if (a <= 0f)
                {
                    _hiding = false;
                    Canvas.enabled = false;
                }
                return;
            }
            UpdateScale();
            UpdateHint();
            float e = UiMotion.Enter(Time.unscaledTime - _shownAt);
            // Written only while they change: a settled screen gives the canvas nothing to rebuild.
            if (_group.alpha != e) _group.alpha = e;
            var rise = new Vector2(0f, -UiMotion.Rise * (1f - e));
            if (_rise.anchoredPosition != rise) _rise.anchoredPosition = rise;

            // Focus is always visible: put it back when the mouse clicked empty space or the item went away.
            MenuItem f = Focused;
            if (f != null && f.IsInteractable() && f.isActiveAndEnabled) _lastFocus = f;
            else if (!OwnSelectableFocused()) Focus(_lastFocus);

            Gamepad pad = Gamepad.current;
            bool back = pad != null && pad.buttonEast.wasPressedThisFrame;
            if (Time.unscaledTime < MenuItem.SubmitBlockedUntil)
            {
                if (back && EarlyPress.KeepsNow) _backWaits = true;
                Tick();
            }
            else if (back || _backWaits)
            {
                _backWaits = false;
                Back();
            }
            else Tick();
        }

        /// <summary>
        /// Integration batch 5: a focused control of this screen that is not a MenuItem (the Home fighter, a FighterHotspot)
        /// keeps the focus. The focus keeper used to hand it straight back to the last menu item every frame, so keyboard and
        /// controller focus never reached the fighter and its ring and CUSTOMISE chip never showed.
        /// </summary>
        bool OwnSelectableFocused()
        {
            EventSystem es = EventSystem.current;
            GameObject sel = es != null ? es.currentSelectedGameObject : null;
            if (sel == null || Canvas == null || !sel.transform.IsChildOf(Canvas.transform)) return false;
            UnityEngine.UI.Selectable s = sel.GetComponent<UnityEngine.UI.Selectable>();
            return s != null && s.IsInteractable() && s.isActiveAndEnabled;
        }

        /// <summary>Per-frame work while visible.</summary>
        protected virtual void Tick()
        {
        }

        // ---- build helpers ----

        /// <summary>A big centred Display-face button.</summary>
        protected static MenuItem Button(Transform parent, string name, float x, float y, float w, float h, string text, Action act,
            int size = UiScale.TypeLead)
        {
            MenuItem it = MenuUi.Item(parent, name, x, y, w, h, text, MenuItem.Kind.Button, size, true, CMTokens.Display);
            it.Body.Radius = 16f;
            it.Submitted = act;
            return it;
        }

        /// <summary>
        /// A line with nothing behind it: polish pass 1 takes it off the screen and out of navigation (never a dead
        /// COMING SOON row). ChainVertical skips it.
        /// </summary>
        protected static void MarkComingSoon(MenuItem it, float w, float h)
        {
            it.interactable = false;
            it.Submitted = null;
            it.gameObject.SetActive(false);
        }

        /// <summary>
        /// A stepper line: label left, "&lt; value &gt;" right; left/right (and a click on its left or right part) change it.
        /// </summary>
        protected static MenuItem Stepper(Transform parent, string name, float x, float y, float w, float h, string label,
            Func<string> value, Action<int> step, List<Action> refreshers)
        {
            MenuItem it = MenuUi.Item(parent, name, x, y, w, h, label, MenuItem.Kind.Stepper, UiScale.TypeButton, false, CMTokens.Display);
            it.Body.Radius = 14f;
            float vx = w * 0.42f, vw = w * 0.5f;
            it.Value = MenuUi.Fit(MenuUi.Label(it.transform, "Value", CMTokens.Display, UiScale.TypeButton, MenuItem.IdleText, TextAnchor.MiddleCenter, vx, 0f, vw, h, "", 2f), 26);
            MenuUi.Label(it.transform, "Left", CMTokens.Display, UiScale.TypeButton, Brass, TextAnchor.MiddleCenter, vx - 40f, 0f, 40f, h, "<", 2f);
            MenuUi.Label(it.transform, "Right", CMTokens.Display, UiScale.TypeButton, Brass, TextAnchor.MiddleCenter, vx + vw, 0f, 40f, h, ">", 2f);
            Action refresh = () => HudText.Set(it.Value, value());
            it.Stepped = d =>
            {
                step(d);
                refresh();
            };
            refreshers?.Add(refresh);
            refresh();
            return it;
        }

        /// <summary>Explicit up/down navigation through the interactable items (coming-soon lines are skipped). ends = the list
        /// stops at its first and last item in place of jumping round.</summary>
        public static void ChainVertical(IList<MenuItem> items, bool ends = false)
        {
            var live = new List<MenuItem>();
            for (int i = 0; i < items.Count; i++)
                if (items[i] != null && items[i].interactable) live.Add(items[i]);
            for (int i = 0; i < live.Count; i++)
            {
                live[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = ends && i == 0 ? null : live[(i + live.Count - 1) % live.Count],
                    selectOnDown = ends && i == live.Count - 1 ? null : live[(i + 1) % live.Count],
                };
            }
            for (int i = 0; i < items.Count; i++)
                if (items[i] != null && !items[i].interactable) items[i].navigation = new Navigation { mode = Navigation.Mode.None };
        }
    }
}
