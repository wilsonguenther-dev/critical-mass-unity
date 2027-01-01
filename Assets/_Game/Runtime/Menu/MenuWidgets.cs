using System;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menu
{
    /// <summary>
    /// One focusable line of the pause menu and settings page, the same object for keyboard, mouse and controller:
    /// a Button (Enter / A / click), a Stepper (left and right change the value; a click steps forward, or back on the left
    /// third) or a Slider (left and right step it; click or drag sets it). Hovering with the mouse selects it, so the
    /// keyboard, the mouse and the controller share one focus. Drawn as a HUD sticker: Panel Navy fill, Void Navy outline,
    /// Warm Cream rim; focused = Tool Brass fill with Void Navy text.
    /// </summary>
    public sealed class MenuItem : Selectable, IPointerClickHandler, ISubmitHandler, IDragHandler, IInitializePotentialDragHandler
    {
        public enum Kind { Button, Stepper, Slider }

        public Kind ItemKind = Kind.Button;
        public Action Submitted;
        /// <summary>Stepper and Slider: -1 or +1.</summary>
        public Action<int> Stepped;
        /// <summary>Slider: an absolute value 0..1 from the pointer.</summary>
        public Action<float> SetFromPointer;
        public VectorShape Body;
        public Text Label;
        /// <summary>Optional second text (stepper or slider value) recoloured with the focus.</summary>
        public Text Value;
        /// <summary>Slider bar (Fill01 shows the value).</summary>
        public VectorShape Bar;

        /// <summary>The demo build's plate or plank; null = the sticker above.</summary>
        public ButtonSkin Skin;

        /// <summary>This item is one of a row of tabs.</summary>
        public MenuItem AsTab()
        {
            if (Skin != null) Skin.Tab = true;
            return this;
        }

        /// <summary>The choice that is on now (an open tab, the class you play): a gold plank. The sticker shows it with its own rim.</summary>
        public void SetChosen(bool on)
        {
            if (Skin == null) return;
            Skin.SetChosen(on);
            DoStateTransition(currentSelectionState, true);
        }

        /// <summary>Submits are ignored until this unscaled time (a rebind's key must not also press the button).</summary>
        public static float SubmitBlockedUntil
        {
            get => _blockedUntil;
            set
            {
                _blockedUntil = value;
                BlockedSince = Time.frameCount;
            }
        }

        static float _blockedUntil;
        /// <summary>The frame that block began in (EarlyPress); int.MaxValue = presses in it are dropped, not kept.</summary>
        public static int BlockedSince { get; private set; }

        /// <summary>Statics outlive a run in the Editor, and the clock begins again at 0: a block left over from the last run (the pause menu's has no end)
        /// made the title page deaf for as long as that run had lasted.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            _blockedUntil = 0f;
            BlockedSince = 0;
        }

        /// <summary>A page that came by itself (the end of a match): what the player was still pressing in the fight is not an
        /// answer to it.</summary>
        public static void DropEarlyPresses() => BlockedSince = int.MaxValue;

        public static Color IdleFill => CMTokens.PanelNavy.Color;
        public static Color FocusFill => CMTokens.ToolBrass.Color;
        public static Color IdleText => CMTokens.WarmCream.Color;
        public static Color FocusText => CMTokens.VoidNavy.Color;

        bool Blocked => Time.unscaledTime < SubmitBlockedUntil;

        /// <summary>
        /// Polish pass 1: true while the shared focus was last moved by the mouse. Keyboard and controller focus draws a
        /// thicker Warm Cream ring on top of the brass fill, so "the mouse is over it" and "Enter or A presses it" never
        /// look the same.
        /// </summary>
        public static bool PointerNavigated
        {
            get => _pointer && ControlBindings.ActiveDevice != ControlDevice.Gamepad;
            set => _pointer = value;
        }

        static bool _pointer;
        bool _inside;

        /// <summary>A pointer that has come over something: false while a controller is in use, whose hidden pointer may lie anywhere
        /// (a page that opens under it must not lose the item the player is on).</summary>
        public static bool PointerCounts()
        {
            ControlBindings.Sample();
            return ControlBindings.ActiveDevice != ControlDevice.Gamepad;
        }
        /// <summary>Rim of the keyboard and controller focus ring, reference px.</summary>
        public const float FocusRingPx = 5f;
        float _idleRim = -1f;

        public void OnPointerClick(PointerEventData e)
        {
            if (!IsInteractable() || e.button != PointerEventData.InputButton.Left || Blocked) return;
            switch (ItemKind)
            {
                case Kind.Button:
                    Submitted?.Invoke();
                    break;
                case Kind.Stepper:
                    Stepped?.Invoke(LocalX01(e) < 1f / 3f ? -1 : 1);
                    break;
                case Kind.Slider:
                    SetFromPointer?.Invoke(BarX01(e));
                    break;
            }
        }

        public void OnSubmit(BaseEventData e)
        {
            if (!IsInteractable()) return;
            if (Blocked) { EarlyPress.Keep(this); return; }
            if (ItemKind == Kind.Button) Submitted?.Invoke();
            else if (ItemKind == Kind.Stepper) Stepped?.Invoke(1);
        }

        public override void OnMove(AxisEventData e)
        {
            PointerNavigated = false;
            if (ItemKind != Kind.Button && IsInteractable() &&
                (e.moveDir == MoveDirection.Left || e.moveDir == MoveDirection.Right))
            {
                Stepped?.Invoke(e.moveDir == MoveDirection.Left ? -1 : 1);
                e.Use();
                return;
            }
            base.OnMove(e);
        }

        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

        public void OnDrag(PointerEventData e)
        {
            if (ItemKind == Kind.Slider && IsInteractable()) SetFromPointer?.Invoke(BarX01(e));
        }

        public override void OnPointerEnter(PointerEventData e)
        {
            _inside = true;
            bool counts = PointerCounts();
            if (counts) PointerNavigated = true;
            base.OnPointerEnter(e);
            if (!counts) return;
            UiCursor.Hover(IsInteractable());   // owner walk 1: pointer feedback on everything clickable
            if (IsInteractable() && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != gameObject)
                Select();
        }

        public override void OnPointerExit(PointerEventData e)
        {
            _inside = false;
            base.OnPointerExit(e);
            UiCursor.Hover(false);
        }

        /// <summary>The ring comes with a controller and goes with the mouse; the mouse takes the item it lies on.</summary>
        void DeviceChanged(ControlDevice d)
        {
            if (d != ControlDevice.Gamepad && _inside && IsInteractable() && ControlBindings.MouseIdleFor < 0.1f && EventSystem.current != null && EventSystem.current.currentSelectedGameObject != gameObject)
            {
                PointerNavigated = true;
                Select();
            }
            DoStateTransition(currentSelectionState, true);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            ControlBindings.ActiveDeviceChanged += DeviceChanged;
        }

        protected override void OnDisable()
        {
            ControlBindings.ActiveDeviceChanged -= DeviceChanged;
            _inside = false;
            base.OnDisable();
            if (UiCursor.Hovering) UiCursor.Reset();
        }

        float LocalX01(PointerEventData e)
        {
            RectTransform rt = (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera ?? e.enterEventCamera, out Vector2 p))
                return 0.5f;
            Rect r = rt.rect;
            return Mathf.Clamp01((p.x - r.xMin) / Mathf.Max(1f, r.width));
        }

        float BarX01(PointerEventData e)
        {
            RectTransform rt = Bar != null ? Bar.rectTransform : (RectTransform)transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera ?? e.enterEventCamera, out Vector2 p))
                return 0f;
            Rect r = rt.rect;
            return Mathf.Clamp01((p.x - r.xMin) / Mathf.Max(1f, r.width));
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            bool focus = state == SelectionState.Selected || state == SelectionState.Pressed ||
                (state == SelectionState.Highlighted && ControlBindings.ActiveDevice != ControlDevice.Gamepad);   // one chosen item: a hidden pointer lights no second one
            bool off = state == SelectionState.Disabled;
            if (Skin != null)
            {
                Skin.Paint(focus, state == SelectionState.Pressed, off);
                Skin.Letter(Label);
                Skin.Letter(Value);
                return;
            }
            if (Body != null)
            {
                Color f = focus ? FocusFill : IdleFill;
                if (state == SelectionState.Pressed) f = Color.Lerp(f, CMTokens.VoidNavy.Color, 0.2f);
                if (off) f = CMTokens.WithAlpha(f, 0.5f);
                Body.SetFill(f);
                // Keyboard / controller focus: a thick cream ring (hover keeps the thin rim).
                if (_idleRim < 0f) _idleRim = Body.RimPx;
                float rim = state == SelectionState.Selected && !PointerNavigated ? FocusRingPx : _idleRim;
                if (!Mathf.Approximately(Body.RimPx, rim))
                {
                    Body.RimPx = rim;
                    Body.SetVerticesDirty();
                }
            }
            // States: idle (navy), hover (brass, thin rim; hovering moves the shared focus), keyboard / controller focus
            // (brass, thick cream ring), pressed (darker brass and a 3 % shrink, view only), disabled (half alpha, stone
            // text, skipped by navigation).
            float sc = state == SelectionState.Pressed ? UiScale.PressedScale : 1f;
            if (transform.localScale.x != sc) transform.localScale = new Vector3(sc, sc, 1f);
            Color t = focus ? FocusText : IdleText;
            if (off) t = CMTokens.WithAlpha(CMTokens.Stone.Color, 0.9f);
            if (Label != null) Label.color = t;
            if (Value != null) Value.color = t;
            // Outlined text on a brass fill reads as a smudge: drop the outline while focused.
            SetOutline(Label, !focus);
            SetOutline(Value, !focus);
        }

        static void SetOutline(Text t, bool on)
        {
            if (t == null) return;
            TextOutline o = t.GetComponent<TextOutline>();
            if (o != null && o.enabled != on)
            {
                o.enabled = on;
                t.SetVerticesDirty();
            }
        }
    }

    /// <summary>Layout helpers in 1920x1080 reference units, top-left origin (as the HUD builds itself).</summary>
    public static class MenuUi
    {
        public static RectTransform Rt(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        /// <summary>Places rt at (x, y) from the parent's top-left, y down, size (w, h).</summary>
        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x + w * 0.5f, -(y + h * 0.5f));
        }

        /// <summary>
        /// Never clip: the text wraps inside its rect and best-fit shrinks it from its size down to min (uGUI best-fit
        /// only shrinks when the overflow modes are bounded, which HudText.Make leaves unbounded; that is why the match
        /// setup's DEMOLITIONS EXPERT spilled past its card even with best-fit on).
        /// </summary>
        public static Text Fit(Text t, int min = UiScale.TypeMin)
        {
            if (t == null) return null;
            // hud-containment-1: the one text rule (TextFit) instead of Unity's best fit, which with wrap plus vertical
            // truncate dropped a line or cut a word in half. The box allows a second line when it is tall enough.
            int top = ContainedText.Of(t)?.MaxSize ?? t.fontSize;   // fix/hud-containment-3: the built size, not a shrunk one
            t.resizeTextMaxSize = Mathf.Max(top, min);
            t.resizeTextMinSize = Mathf.Min(min, top);
            t.resizeTextForBestFit = false;
            ContainedText.Attach(t, t.resizeTextMaxSize, t.resizeTextMinSize);
            return t;
        }

        /// <summary>
        /// hud-containment-1: puts a label that set Unity's best fit by hand (resizeTextMinSize / MaxSize) under the one
        /// rule with the same size range. Call after the sizes are set.
        /// </summary>
        public static Text Contain(Text t, int lines = 0)
        {
            if (t == null) return null;
            int max = Mathf.Max(t.resizeTextMaxSize, t.resizeTextMinSize), min = Mathf.Min(t.resizeTextMaxSize, t.resizeTextMinSize);
            if (max <= 0) { max = t.fontSize; min = Mathf.Min(t.fontSize, TextFit.HudFloor); }
            t.resizeTextForBestFit = false;
            ContainedText.Attach(t, max, min, lines);
            return t;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;
            rt.anchoredPosition = Vector2.zero;
        }

        public static VectorShape Shape(Transform parent, string name, ShapeKind kind, float x, float y, float w, float h,
            Color fill, float radius = 12f, bool raycast = false)
        {
            RectTransform rt = Rt(parent, name);
            Place(rt, x, y, w, h);
            VectorShape s = rt.gameObject.AddComponent<VectorShape>();
            s.Kind = kind;
            s.Radius = radius;
            s.FillColor = fill;
            s.raycastTarget = raycast;
            if (MenuLook.Building)
            {
                s.OutlineColor = MenuLook.Outline;
                s.RimColor = MenuLook.Bold ? BoldLook.Pressed.Edge : MenuLook.Rim;
                s.FillColor = MenuLook.Plate(fill);
                if (MenuLook.Bold && kind == ShapeKind.RoundRect)
                {
                    s.Kind = ShapeKind.Slant;   // every box and bar leans
                    s.Radius = h * (MenuLook.InMatch ? BoldLook.MatchLean : BoldShape.Lean);
                }
            }
            return s;
        }

        public static Text Label(Transform parent, string name, Typeface face, int size, Color c, TextAnchor anchor,
            float x, float y, float w, float h, string text, float outline = CMTokens.OutlinePx)
        {
            bool wood = MenuLook.Building;
            Text t = HudText.Make(parent, name, wood ? MenuLook.Face(face, outline) : face, size, c, anchor, wood ? 0f : outline);
            Place(t.rectTransform, x, y, w, h);
            t.text = text;
            if (wood) MenuLook.Dress(t, c);
            return t;
        }

        /// <summary>A chunky panel: Panel Navy fill, 3 px Void Navy outline, 2 px Warm Cream rim, 18 px corners.</summary>
        public static VectorShape Panel(Transform parent, string name, float x, float y, float w, float h)
        {
            VectorShape s = Shape(parent, name, ShapeKind.RoundRect, x, y, w, h, CMTokens.PanelNavy.Color, 18f);
            s.OutlinePx = 4f;
            s.RimPx = 3f;
            if (MenuLook.Building)
            {
                s.Hidden = true;
                MenuLook.Put(s.transform, "Board", h > 200f ? "panel" : "board-a", 0f, 0f, w, h);   // one board: no seam runs through words
            }
            return s;
        }

        /// <summary>Gives a <see cref="Panel"/> another size, its painted board with it.</summary>
        public static void FitPanel(VectorShape panel, float w, float h)
        {
            Place(panel.rectTransform, 0f, 0f, w, h);
            Transform board = panel.transform.Find("Board");
            if (board == null) return;
            BoldShape plate = board.GetComponent<BoldShape>();
            if (plate != null)
            {
                BoldLook.Contain(plate, 0f, 0f, w, h);
                return;
            }
            WoodSprites.Part p = WoodSprites.Parts[board.GetComponent<Image>().sprite == WoodSprites.Get("panel") ? "panel" : "board-a"];
            Place((RectTransform)board, -p.L, -p.T, w + p.L + p.R, h + p.T + p.B);
        }

        /// <summary>A focusable sticker line with a label (left, or centred when centre is true). In the demo build's look it
        /// is a plank that suits its height, or the painted <paramref name="part"/> asked for.</summary>
        public static MenuItem Item(Transform parent, string name, float x, float y, float w, float h, string text,
            MenuItem.Kind kind, int fontSize = 24, bool centre = false, Typeface? face = null, string part = null)
        {
            VectorShape body = Shape(parent, name, ShapeKind.RoundRect, x, y, w, h, MenuItem.IdleFill, 12f, true);
            body.RimPx = 2f;
            MenuItem item = body.gameObject.AddComponent<MenuItem>();
            item.ItemKind = kind;
            item.Body = body;
            item.targetGraphic = body;
            item.transition = Selectable.Transition.None;
            bool wood = MenuLook.Building;
            if (wood)
            {
                body.Hidden = true;
                item.Skin = ButtonSkin.For(body.rectTransform, part);
            }
            float pad = centre ? wood ? h >= 66f ? 36f : 10f : 0f : 18f;
            item.Label = Label(body.transform, "Label", face ?? CMTokens.Ui, fontSize, MenuItem.IdleText,
                centre ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft, pad, 0f, w - pad * 2f, h, text, 2f);
            // One line that shrinks before it clips (largest UI scale, long words-pack labels).
            Fit(item.Label, Mathf.Min(fontSize, Mathf.Max(UiScale.TypeMin, Mathf.RoundToInt(fontSize * 0.7f))));
            if (wood) item.Skin.Letter(item.Label);
            return item;
        }
    }
}
