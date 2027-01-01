using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>
    /// One button of the demo panel. It is worked with the mouse, or by the view for a controller, and is never the selected
    /// control, so Space, Enter and the movement keys go on playing the match while the panel is open.
    /// </summary>
    public sealed class DemoPanelKey : UIBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public DemoPanelButton Button;
        public Action Pressed;
        /// <summary>Called again and again while it is held down, with the size of the step. Null = a plain button.</summary>
        public Action<int> Held;
        public ButtonSkin Skin;
        public Text Label;
        public Image Mark;
        /// <summary>The bold look's mark: this is the standing bar of its plus; without it the mark is a minus.</summary>
        public BoldShape Upright;
        bool _over, _held, _off, _pad, _reached;
        int _repeats;
        float _next;

        public bool Usable => !_off;
        /// <summary>The controller is on it (tests).</summary>
        public bool Reached => _pad && _reached;
        bool On => _pad ? _reached : _over;

        public void OnPointerEnter(PointerEventData e)
        {
            _over = true;
            UiCursor.Hover(!_off);
            Paint();
        }

        public void OnPointerExit(PointerEventData e)
        {
            _over = false;
            UiCursor.Hover(false);
            Paint();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            Down(Time.unscaledTime);
        }

        void Down(float now)
        {
            _held = true;
            _repeats = 0;
            _next = now + DemoHold.Wait;
            Paint();
        }

        /// <summary>A controller is (or is no longer) in use on the board, and whether it is on this button: then a ring shows it.
        /// A mouse at rest lights nothing meanwhile.</summary>
        public void Reach(bool pad, bool on)
        {
            if (_pad == pad && _reached == on) return;
            if (_held && !(pad && on)) _held = false;
            _pad = pad;
            _reached = on;
            if (Skin is MatchSkin m) m.MouseOnly = !pad;
            Paint();
        }

        /// <summary>A goes down on it.</summary>
        public void PadDown(float now) { if (!_off) Down(now); }

        /// <summary>A comes up again: a press, unless it was held down. canceled = it does nothing.</summary>
        public void PadUp(bool canceled)
        {
            if (!_held) return;
            _held = false;
            Paint();
            if (!canceled && !_off && _repeats == 0) Pressed?.Invoke();
        }

        public void OnPointerUp(PointerEventData e)
        {
            _held = false;
            Paint();
        }

        public void OnPointerClick(PointerEventData e)
        {
            // letting go after a hold is not one more press
            if (!_off && e.button == PointerEventData.InputButton.Left && _repeats == 0) Pressed?.Invoke();
        }

        void Update()
        {
            if (_held && Held != null) Step(Time.unscaledTime);
        }

        /// <summary>One frame of holding it down: at most one step, so each one starts from the number the last one made.</summary>
        public void Step(float now)
        {
            if (!_held || !On || _off || Held == null || now < _next) return;
            Held(DemoHold.Size(_repeats));
            _next = now + DemoHold.Gap(_repeats++);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            _over = _held = false;
            if (UiCursor.Hovering) UiCursor.Reset();
            Paint();
        }

        /// <summary>What the match says about it now: usable or resting, and whether it is the choice that is on.</summary>
        public void Show(bool usable, bool chosen)
        {
            if (_off == !usable && Skin.Chosen == chosen) return;
            _off = !usable;
            Skin.SetChosen(chosen);
            Paint();
        }

        public void Paint()
        {
            if (Skin == null) return;
            Skin.Paint(On, On && _held, _off);
            Skin.Letter(Label);
        }
    }

    /// <summary>
    /// Draws DemoPanelRows as the approved panel: a tall board on the right with one dark board per group. Everything comes
    /// from the rows; a row's Look says which parts it uses, and a row that says nothing gets a line of equal buttons, so a new
    /// row always shows. Its canvas is off while the panel is closed.
    /// </summary>
    public sealed class DemoPanelView : MonoBehaviour
    {
        public const float X = 1378f, Width = 526f, Pad = 24f, Inner = Width - 2f * Pad;
        /// <summary>How far the board comes in from the right at TV size.</summary>
        public const float TvEdge = 86f;
        const float Top = 100f, Bottom = 1066f, RowH = 48f, Gap = 5f, Aside = 132f, HeadH = 38f, FootH = 78f;
        const float RefreshSeconds = 0.1f;

        DemoPanelContext _context;
        Action _close;
        RectTransform _side;
        float _nextRefresh;
        readonly List<DemoPanelKey> _keys = new List<DemoPanelKey>();
        readonly List<Action> _live = new List<Action>();

        public Canvas Canvas { get; private set; }
        public IReadOnlyList<DemoPanelKey> Keys => _keys;
        public DemoPanelKey CloseKey { get; private set; }
        /// <summary>Where the groups end, 1080 at most without scrolling (tests).</summary>
        public float ContentEnd { get; private set; }

        public void Build(DemoPanelContext context, Action close)
        {
            if (Canvas != null) return;
            _context = context;
            _close = close;
            PauseMenu.EnsureEventSystem(transform);
            Canvas = MenuCanvas.Make(transform, "Demo Panel Canvas", 25, out RectTransform space);
            // It hugs the right edge on a wide screen too.
            _side = MenuUi.Rt(Canvas.transform, "Side");
            _side.anchorMin = _side.anchorMax = _side.pivot = new Vector2(1f, 0.5f);
            _side.sizeDelta = new Vector2(HudLayout.RefW - X, HudLayout.RefH);
            _side.anchoredPosition = Vector2.zero;
            space.gameObject.SetActive(false);
            // at TV size it stands clear of the screen's edge
            TvSpace.Add(_side).OnLaid(on => _side.anchoredPosition = new Vector2(on ? -TvEdge : 0f, 0f));
            using (MenuLook.Begin()) BuildAll();
            Refresh();
            Canvas.enabled = false;
        }

        public void Show(bool on)
        {
            if (Canvas == null || Canvas.enabled == on) return;
            Canvas.enabled = on;
            if (!on) { LeavePad(); _at = -1; return; }
            MenuCanvas.UpdateScale(Canvas);
            Refresh();
        }

        void Update()
        {
            if (Canvas == null || !Canvas.enabled) return;
            MenuCanvas.UpdateScale(Canvas);
            if (Time.unscaledTime >= _nextRefresh) Refresh();
        }

        /// <summary>Reads every word, number and state again (ten times a second, and right after a press).</summary>
        public void Refresh()
        {
            _nextRefresh = Time.unscaledTime + RefreshSeconds;
            if (_context == null || _context.World == null) return;
            for (int i = 0; i < _live.Count; i++) _live[i]();
        }

        // ---------------------------------------------------------------- a controller

        /// <summary>First step at once, the next after this long, then one each StepEvery seconds.</summary>
        public const float StepWait = 0.35f, StepEvery = 0.12f;
        const float StickOn = 0.55f, StickOff = 0.35f;
        static readonly Vector3[] Corners = new Vector3[4];

        readonly List<DemoPanelKey> _walk = new List<DemoPanelKey>();   // every button, the closing one last
        Rect[] _rects;
        bool[] _usable;
        int _at = -1, _dx, _dy;
        float _nextStep, _column = float.NaN;
        bool _padOn, _stickReady;

        /// <summary>The button a controller is on, or null (tests).</summary>
        public DemoPanelKey At => _padOn && _at >= 0 ? _walk[_at] : null;

        /// <summary>One frame with a controller: D-pad or left stick walks, A presses or holds. mayPress = the board was in front
        /// a frame ago as well.</summary>
        public void Steer(Gamepad pad, bool mayPress, float now)
        {
            Vector2 stick = pad.leftStick.ReadValue(), cross = pad.dpad.ReadValue();
            float big = Mathf.Max(Mathf.Abs(stick.x), Mathf.Abs(stick.y));
            // the stick that was walking the fighter first has to come back to the middle
            if (!_padOn) _stickReady = false;
            if (big < StickOff) _stickReady = true;
            Vector2 v = cross.sqrMagnitude > 0.25f ? cross : _stickReady && big > StickOn ? stick : Vector2.zero;
            int dx = 0, dy = 0;
            if (v != Vector2.zero) { if (Mathf.Abs(v.x) > Mathf.Abs(v.y)) dx = v.x > 0f ? 1 : -1; else dy = v.y > 0f ? 1 : -1; }
            Walk(dx, dy, now, mayPress);
            DemoPanelKey k = At;
            if (k == null) return;
            if (mayPress && pad.buttonSouth.wasPressedThisFrame) k.PadDown(now);
            if (pad.buttonSouth.wasReleasedThisFrame) k.PadUp(!mayPress);
        }

        /// <summary>One frame of holding a direction (0, 0 = none).</summary>
        public void Walk(int dx, int dy, float now, bool mayStep = true)
        {
            Measure();
            if (!_padOn)
            {
                _padOn = true;
                if (_at < 0 || !_usable[_at]) _at = FirstKey();
                _dx = dx; _dy = dy;                      // the press that opened the board does not also walk it
                _nextStep = now + StepWait;
            }
            else if (dx != _dx || dy != _dy)
            {
                _dx = dx; _dy = dy;
                _nextStep = now + StepWait;
                if (mayStep) StepTo(dx, dy);
            }
            else if ((dx != 0 || dy != 0) && now >= _nextStep)
            {
                _nextStep = now + StepEvery;
                StepTo(dx, dy);
            }
            // a button that has just gone to rest cannot be pressed: the nearest one that can takes over
            if (_at >= 0 && !_usable[_at]) _at = BoardSteer.Nearest(_rects, _usable, _walk.Count, _at);
            for (int i = 0; i < _walk.Count; i++) _walk[i].Reach(true, i == _at);
        }

        void StepTo(int dx, int dy) => _at = BoardSteer.Next(_rects, _usable, _walk.Count, _at, dx, dy, ref _column);

        /// <summary>The mouse or the keyboard is in use again, or the board is closed.</summary>
        public void LeavePad()
        {
            if (!_padOn) return;
            _padOn = false;
            _column = float.NaN;
            for (int i = 0; i < _walk.Count; i++) _walk[i].Reach(false, false);
        }

        /// <summary>It starts on the class you play, so another class is a step and a press away.</summary>
        int FirstKey()
        {
            for (int i = 0; i < _walk.Count; i++)
                if (_usable[i] && _walk[i].name.StartsWith("Class ", StringComparison.Ordinal) && _walk[i].Button.On(_context)) return i;
            return BoardSteer.Nearest(_rects, _usable, _walk.Count, -1);
        }

        void Measure()
        {
            if (_rects == null)
            {
                _walk.AddRange(_keys);
                if (!_walk.Contains(CloseKey)) _walk.Add(CloseKey);
                _rects = new Rect[_walk.Count];
                _usable = new bool[_walk.Count];
            }
            for (int i = 0; i < _walk.Count; i++)
            {
                ((RectTransform)_walk[i].transform).GetWorldCorners(Corners);
                Vector2 a = _side.InverseTransformPoint(Corners[0]), b = _side.InverseTransformPoint(Corners[2]);
                _rects[i] = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
                _usable[i] = _walk[i].Usable && _walk[i].isActiveAndEnabled;
            }
        }

        // ---------------------------------------------------------------- build

        void BuildAll()
        {
            RectTransform page = MenuUi.Rt(_side, "Groups");
            MenuUi.Stretch(page);
            IReadOnlyList<DemoPanelRow> rows = DemoPanelRows.All;
            DemoPanelRow footer = null;
            float y = Top;
            for (int i = 0; i < rows.Count;)
            {
                if (rows[i].Look == DemoRowLook.Footer) { footer = rows[i++]; continue; }
                // rows under one heading share a board
                int end = i + 1;
                while (end < rows.Count && rows[end].Section == rows[i].Section && rows[end].Look != DemoRowLook.Footer) end++;
                y = Group(page, rows, i, end, y);
                i = end;
            }
            float footH = footer != null ? FootH : 0f;
            ContentEnd = y + footH;
            float viewBottom = Bottom - footH;
            ContainedScroll.Contain(page, 0f, Top - 4f, Width + 12f, viewBottom);   // only when the rows outgrow the screen

            bool bold = MenuLook.Bold;
            if (footer != null)
            {
                float fy = Mathf.Min(y, viewBottom);
                Board(_side, "Foot Board", "board-b", fy, 1064f - fy);
                if (bold) Key(_side, footer.Buttons[0], Pad + 3f, fy + 4f, Inner - 6f, 66f, 48);
                else Key(_side, footer.Buttons[0], Pad + 3f, fy + 7f, Inner - 6f, 58f, 48);
            }
            if (bold)
            {
                // one dark sheet behind all the boards, so the match does not flicker between them
                BoldLook.Flat(_side, "Back", BoldPaint.Flat(BoldLook.Ink), -4f, 96f, 534f, 974f, 0f, 0f, 0f, 0f).transform.SetAsFirstSibling();
                BoldLook.Flat(_side, "Title Plank", BoldLook.Navy, -10f, 12f, 532f, 78f, 0f, 6f, 4f, 0f);
            }
            else WoodSprites.Put(_side, "Title Plank", "wood-m", -14f, 8f, Width + 20f, 82f);
            MenuUi.Label(_side, "Title", CMTokens.Display, bold ? 66 : 55, MenuLook.Cream, TextAnchor.MiddleLeft, 22f, 8f, 412f, 82f, PauseMenu.DemoControls);
            CloseKey = Make(_side, "Close", Width - 88f, 19f, 72f, 62f, "red-s");
            if (bold)
            {
                Bar(CloseKey, "Cross A", 36f, 29f, 34f, 9f, 45f);
                Bar(CloseKey, "Cross B", 36f, 29f, 34f, 9f, -45f);
            }
            else CloseKey.Skin.Carry(WoodSprites.Put(CloseKey.transform, "Cross", "mark-close", 22f, 16f).rectTransform);
            // a controller closes it with B, so the button says so
            var b = new DemoKey(CloseKey.transform, "B");
            b.Set(InputGlyphs.ForPath("<Gamepad>/buttonEast"));
            b.At(36f - b.Width * 0.5f, 14f);
            CloseKey.Skin.Carry(b.Rt);
            var cross = new List<GameObject>();
            foreach (Transform t in CloseKey.transform) if (t.name.StartsWith("Cross", StringComparison.Ordinal)) cross.Add(t.gameObject);
            _live.Add(() =>
            {
                bool pad = ControlBindings.ActiveDevice == ControlDevice.Gamepad;
                if (b.Rt.gameObject.activeSelf != pad) b.Rt.gameObject.SetActive(pad);
                for (int i = 0; i < cross.Count; i++) if (cross[i].activeSelf == pad) cross[i].SetActive(!pad);
            });
            CloseKey.Pressed = () => _close?.Invoke();
        }

        /// <summary>A board across the whole panel: straight, so its words start on one line.</summary>
        static void Board(RectTransform parent, string name, string part, float y, float h)
        {
            if (MenuLook.Bold) BoldLook.Flat(parent, name, BoldLook.Straight, 0f, y, Width, h, 0f, 4f, 2f, 0f);
            else WoodSprites.Put(parent, name, part, 0f, y, Width, h);
        }

        /// <summary>One bar of a drawn mark, its middle at (x, y); it moves with the button.</summary>
        static BoldShape Bar(DemoPanelKey k, string name, float x, float y, float w, float h, float turn = 0f)
        {
            BoldShape s = BoldLook.Flat(k.transform, name, BoldPaint.Flat(BoldLook.Cream), x - w * 0.5f, y - h * 0.5f, w, h, 0f, 0f, 0f, 0f);
            if (turn != 0f) s.rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn);
            k.Skin.Carry(s.rectTransform);
            return s;
        }

        /// <summary>One heading, its rows and the board behind them; returns where it ends.</summary>
        float Group(RectTransform page, IReadOnlyList<DemoPanelRow> rows, int from, int to, float y)
        {
            RectTransform boards = MenuUi.Rt(page, "Boards " + rows[from].Section);
            float top = y;
            y += 5f;
            bool aside = rows[from].Look == DemoRowLook.Aside;
            Text head = MenuUi.Label(page, "Heading " + rows[from].Section, CMTokens.Display, MenuLook.Bold ? 40 : 37, MenuLook.Bold ? MenuLook.Cream : CMTokens.ToolBrass.Color, TextAnchor.MiddleLeft,
                Pad, y, aside ? Aside - 8f : 196f, aside ? RowH : HeadH, rows[from].Section);
            MenuUi.Fit(head, 22);
            if (!aside)
            {
                Note(page, rows, from, to, Pad + 200f, y, Inner - 200f, HeadH, TextAnchor.MiddleRight);
                y += HeadH + 1f;
            }
            for (int i = from; i < to;)
            {
                // neighbours with the same look share a line (or a grid)
                int end = i + 1;
                while (end < to && rows[end].Look == rows[i].Look && rows[i].Look != DemoRowLook.Line) end++;
                var buttons = new List<DemoPanelButton>();
                for (int k = i; k < end; k++) buttons.AddRange(rows[k].Buttons);
                switch (rows[i].Look)
                {
                    case DemoRowLook.ClassTiles: y = Tiles(page, buttons, y); break;
                    case DemoRowLook.EnemyTiles: y = Enemies(page, buttons, y); break;
                    case DemoRowLook.Aside:
                        bool words = rows[i].Note != null;
                        float x = Pad + Aside;
                        if (words) Note(page, rows, i, end, x, y, 170f, RowH, TextAnchor.MiddleLeft);
                        Line(page, buttons, words ? x + 176f : x, y, Pad + Inner - (words ? x + 176f : x), 29);
                        y += RowH + Gap;
                        break;
                    default:
                        Line(page, buttons, Pad + 3f, y, Inner - 6f, 32);
                        y += RowH + Gap;
                        break;
                }
                i = end;
            }
            for (int i = from; i < to; i++)
            {
                if (rows[i].Under == null) continue;
                LiveLabel(page, "Under " + rows[i].Id, rows[i].Under, Pad, y - 4f, Inner, 28f, TextAnchor.MiddleRight, 24);
                y += 26f;
            }
            y += 3f;
            Board(boards, "Board", y - top > 200f ? "board-a" : "board-b", top, y - top - 5f);   // one plank, so no seam runs through words
            MenuUi.Place(boards, 0f, 0f, HudLayout.RefW - X, 1f);
            return y;
        }

        void Note(RectTransform page, IReadOnlyList<DemoPanelRow> rows, int from, int to, float x, float y, float w, float h, TextAnchor side)
        {
            for (int i = from; i < to; i++)
            {
                Func<DemoPanelContext, string> words = rows[i].Note ?? (rows[i].Look == DemoRowLook.Line ? rows[i].Text : null);
                if (words == null) continue;
                LiveLabel(page, "Note " + rows[i].Id, words, x, y, w, h, side, 25);
                return;
            }
        }

        void LiveLabel(RectTransform page, string name, Func<DemoPanelContext, string> words, float x, float y, float w, float h, TextAnchor side, int size)
        {
            Text t = MenuUi.Fit(MenuUi.Label(page, name, CMTokens.Ui, size, MenuLook.Cream, side, x, y, w, h, ""), 14);
            _live.Add(() => HudText.Set(t, words(_context) ?? string.Empty));
        }

        float Tiles(RectTransform page, List<DemoPanelButton> buttons, float y)
        {
            const int cols = 6;
            const float h = 80f;
            float cw = Inner / cols;
            for (int i = 0; i < buttons.Count; i++)
            {
                DemoPanelButton b = buttons[i];
                DemoPanelKey k = Make(page, "Class " + b.Class, Pad + i % cols * cw + 3f, y + i / cols * (h + 8f), cw - 6f, h, "tile-stone");
                Picture(k, ClassRack.Head(b.Class), false, 8f, 4f, 58f, 69f);
                Text number = MenuUi.Label(k.transform, "Number", CMTokens.Display, MenuLook.Bold ? 38 : 32, MenuLook.Cream, TextAnchor.MiddleLeft, 7f, 40f, 30f, 40f, ((int)b.Class + 1).ToString());
                if (MenuLook.Bold) BoldLook.OnPicture(number, 3.5f);
                k.Skin.Carry(number.rectTransform);   // cream on gold too, so all six read the same
                Bind(k, b, true, on => k.Skin.Use(on ? "tile-gold" : "tile-stone"));
            }
            return y + ((buttons.Count - 1) / cols + 1) * (h + 8f);
        }

        float Enemies(RectTransform page, List<DemoPanelButton> buttons, float y)
        {
            const int cols = 3;
            const float h = 54f;
            float cw = Inner / cols;
            for (int i = 0; i < buttons.Count; i++)
            {
                DemoPanelButton b = buttons[i];
                DemoPanelKey k = Make(page, "Enemy " + b.Class, Pad + i % cols * cw + 3f, y + i / cols * (h + 8f), cw - 6f, h, "tile-dark");
                Picture(k, ClassRack.Face(b.Class), true, 8f, 2f, 58f, 49f);
                if (MenuLook.Bold)
                {
                    k.Skin.Carry(BoldLook.Flat(k.transform, "Sign", MatchSkin.ButtonPaint, cw - 78f, 8f, 60f, 36f, 0f, 3f, 0f, BoldShape.Lean).rectTransform);
                    Bar(k, "Minus", cw - 48f, 26f, 26f, 8f);
                    k.Upright = Bar(k, "Plus", cw - 48f, 26f, 8f, 26f);
                }
                else
                {
                    k.Skin.Carry(WoodSprites.Put(k.transform, "Sign", "wood-s", cw - 80f, 5f, 64f, 42f).rectTransform);
                    k.Mark = WoodSprites.Put(k.transform, "Mark", "mark-plus", cw - 60f, 14f);
                    k.Skin.Carry(k.Mark.rectTransform);
                }
                Bind(k, b, true, on =>
                {
                    k.Skin.Use(on ? "tile-red" : "tile-dark");
                    if (k.Upright != null) DemoHudUi.Show(k.Upright, !on);
                    else WoodSprites.Set(k.Mark, on ? "mark-minus" : "mark-plus");
                });
            }
            return y + ((buttons.Count - 1) / cols + 1) * (h + 8f);
        }

        /// <summary>A fighter on a tile, as he looks on the player's team, or on the other one.</summary>
        void Picture(DemoPanelKey k, string part, bool enemy, float x, float y, float w, float h)
        {
            Image i = WoodSprites.Put(k.transform, "Picture", part, x, y, w, h);
            k.Skin.Carry(i.rectTransform);
            _live.Add(() =>
            {
                bool crimson = _context.World.Actors[_context.Player].Team == TeamId.Crimson;
                WoodSprites.Set(i, WoodSprites.For(part, crimson != enemy ? TeamId.Crimson : TeamId.Azure));
            });
        }

        /// <summary>A line of buttons sharing the width; a longer word gets more of it, a number sits on paper.</summary>
        void Line(RectTransform page, List<DemoPanelButton> buttons, float x, float y, float w, int size)
        {
            if (buttons.Count == 0) return;
            float total = 0f;
            for (int i = 0; i < buttons.Count; i++) total += Weight(buttons[i]);
            float room = w - Gap * (buttons.Count - 1);
            for (int i = 0; i < buttons.Count; i++)
            {
                DemoPanelButton b = buttons[i];
                float bw = room * Weight(b) / total;
                if (b.Reading) Reading(page, b, x, y, bw);
                else Key(page, b, x, y, bw, RowH, size);
                x += bw + Gap;
            }
        }

        static float Weight(DemoPanelButton b) => b.Weight > 0f ? b.Weight : 1f;

        void Reading(RectTransform page, DemoPanelButton b, float x, float y, float w)
        {
            if (MenuLook.Bold)
            {
                BoldLook.Flat(page, "Number Paper", BoldLook.Hollow, x + 4f, y + 1f, w - 8f, 46f, 0f, 3f, 0f, BoldShape.Lean);
                BoldLook.Flat(page, "Number Line", BoldPaint.Flat(b.Colour), x + 10f, y + 39f, w - 22f, 6f, 0f, 0f, 0f, BoldShape.Lean);
            }
            else
            {
                WoodSprites.Put(page, "Number Paper", "paper", x, y - 3f, w, 54f);
                VectorShape line = MenuUi.Shape(page, "Number Line", ShapeKind.RoundRect, x + 8f, y + 40f, w - 16f, 7f, b.Colour, 2f);
                line.OutlinePx = 0f;
                line.RimPx = 0f;
            }
            Text t = MenuUi.Fit(MenuUi.Label(page, "Number", CMTokens.Display, 42, MenuLook.Bold ? MenuLook.Cream : MenuLook.Dark, TextAnchor.MiddleCenter, x + 6f, y - 3f, w - 12f, 46f, "0"), 26);
            _live.Add(() => HudText.Set(t, b.Label(_context)));
        }

        void Key(RectTransform page, DemoPanelButton b, float x, float y, float w, float h, int size)
        {
            DemoPanelKey k = Make(page, "Button", x, y, w, h, "wood-s");
            bool bold = MenuLook.Bold;
            float side = bold ? Mathf.Min(13f, w * 0.1f) : 6f;   // the ends of a leaning button take some of the room
            k.Label = MenuUi.Fit(MenuUi.Label(k.transform, "Label", CMTokens.Display, bold ? size + 4 : size, MenuLook.Cream, TextAnchor.MiddleCenter, side, 0f, w - 2f * side, bold ? h - 4f : h, " "), 18);
            Bind(k, b, false, on => k.Skin.Use(on ? "gold-s" : "wood-s"));
        }

        DemoPanelKey Make(RectTransform page, string name, float x, float y, float w, float h, string part)
        {
            VectorShape box = MenuUi.Shape(page, name, ShapeKind.RoundRect, x, y, w, h, MenuLook.Ink, 8f, true);
            box.Hidden = true;
            DemoPanelKey k = box.gameObject.AddComponent<DemoPanelKey>();
            if (!MenuLook.Bold) k.Skin = WoodSkin.Dress(box.rectTransform, part);
            else
            {
                MatchSkin s = part == "tile-stone" ? MatchSkin.DressTile(box.rectTransform, part, 6f, 2f, 2f, 4f, BoldShape.Lean)
                    : part == "tile-dark" ? MatchSkin.DressTile(box.rectTransform, part, 4f, 2f, 4f, 3f, BoldShape.Lean) : MatchSkin.Dress(box.rectTransform, part);
                s.MouseOnly = true;
                k.Skin = s;
            }
            return k;
        }

        void Bind(DemoPanelKey k, DemoPanelButton b, bool pictured, Action<bool> turn)
        {
            k.Button = b;
            k.Pressed = () =>
            {
                b.Press?.Invoke(_context);
                Refresh();
            };
            if (b.Hold != null) k.Held = size =>
            {
                b.Hold(_context, size);
                Refresh();
            };
            _keys.Add(k);
            _live.Add(() =>
            {
                bool on = b.On != null && b.On(_context);
                turn(on);
                // the choice that is on is shown gold, not grey: pressing it again would change nothing
                k.Show(on || b.Enabled == null || b.Enabled(_context), false);
                if (!pictured) HudText.Set(k.Label, b.Label(_context));
                k.Paint();
            });
        }
    }
}
