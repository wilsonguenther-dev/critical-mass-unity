using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menu
{
    /// <summary>
    /// The two looks of the demo build: bold (BoldLook), and hewn wood behind two switches, one for the menus, one for the match.
    /// The wood: planks, cut stone and paper, chunky letters, ordinary sentences instead of
    /// capitals. A screen builds itself inside <see cref="Begin"/>; while that scope is open MenuUi makes its lines, panels
    /// and buttons from the painted parts. Outside it (every normal build, and the match HUD) nothing changes.
    /// </summary>
    public static class MenuLook
    {
        static int _open;
        static bool _bold, _match;

        /// <summary>The one switch between the two looks of the menus: true = the wood ones again.</summary>
        public static bool WoodMenus;

        /// <summary>The same for everything shown during a match (boxes, demo controls, knocked out, scoreboard): true = the wood again.</summary>
        public static bool WoodMatch;

        /// <summary>The boxes of a match are the bold ones.</summary>
        public static bool BoldMatch => !WoodMatch;

        /// <summary>The menus of this build are the bold ones (BoldLook).</summary>
        public static bool BoldMenus => On && !WoodMenus;

        /// <summary>A bold screen is being built right now.</summary>
        public static bool Bold => _open > 0 && _bold;

        /// <summary>It is one shown during a match: calmer, it leans half as far and has no shadows.</summary>
        public static bool InMatch => Bold && _match;

        /// <summary>This build wears the look.</summary>
        public static bool On => DemoBuild.On;

        /// <summary>A screen that wears it is being built right now.</summary>
        public static bool Building => _open > 0;

        /// <summary>using (MenuLook.Begin()) { ... }: everything shown during a match. Does nothing in a normal build.</summary>
        public static Scope Begin(bool wear = true) => new Scope(wear && On, BoldMatch, true);

        /// <summary>The same for a menu (main menu, class select, pause, results, ...): bold, or wood with the switch on.</summary>
        public static Scope BeginMenu(bool wear = true) => new Scope(wear && On, !WoodMenus, false);

        public readonly struct Scope : IDisposable
        {
            readonly bool _mine, _before, _matchBefore;

            public Scope(bool on, bool bold, bool match)
            {
                _mine = on;
                _before = _bold;
                _matchBefore = _match;
                if (!on) return;
                _open++;
                _bold = bold;
                _match = match;
            }

            public void Dispose()
            {
                if (!_mine) return;
                _open--;
                _bold = _before;
                _match = _matchBefore;
            }
        }

        // ---- colours (all measured from the approved pictures)
        public static readonly Color Ink = CMTokens.ParseHex("#211522");
        public static readonly Color Cream = CMTokens.ParseHex("#F7F0E3");
        public static readonly Color Heading = CMTokens.ParseHex("#FFE08A");
        public static readonly Color Dark = CMTokens.ParseHex("#3A2010");
        public static readonly Color Resting = CMTokens.ParseHex("#C9BCAF");
        public static readonly Color LipOnGold = CMTokens.ParseHex("#FFE9A8");
        public static readonly Color Recess = CMTokens.ParseHex("#3A2117");
        /// <summary>The thin inner edge of a box cut into the wood.</summary>
        public static readonly Color Rim = CMTokens.ParseHex("#6B4026");

        /// <summary>Words on a paper of the wood look; the bold look has a navy plate there.</summary>
        public static Color OnPaper => Bold ? BoldLook.Cream : Dark;
        /// <summary>The letters of titles, buttons and numbers.</summary>
        public static Typeface Letters => Bold ? CMTokens.Lean : CMTokens.Chunky;
        public static Color Outline => Bold ? BoldLook.Ink : Ink;

        /// <summary>The empty part of a bar: a dark cut in the wood, or the usual navy.</summary>
        public static Color Trough => Bold ? BoldLook.Navy.Side : Building ? Recess : CMTokens.MeterEmpty.Color;

        /// <summary>A navy box is a dark cut in the wood here; every other colour means something and stays.</summary>
        public static Color Plate(Color c) => Same(c, CMTokens.VoidNavy.Color) || Same(c, CMTokens.PanelNavy.Color) ? CMTokens.WithAlpha(Bold ? BoldLook.Pressed.Face : Recess, c.a) : c;

        /// <summary>Letters on a gold box (dark, with a light lower lip) or back on wood.</summary>
        public static void Carve(Text t, bool gold)
        {
            WoodLetters l = t != null ? t.GetComponent<WoodLetters>() : null;
            if (l != null) l.Paint(gold, LipOnGold, Vector2.zero);
        }

        /// <summary>The smallest letters any of these screens may shrink to.</summary>
        public const int SmallestType = 14;

        /// <summary>The face a label of the look uses: chunky letters for titles, buttons and numbers; tables of keys keep even columns.</summary>
        public static Typeface Face(Typeface asked, float outline) =>
            asked.Resource == CMTokens.Display.Resource || (asked.Resource == CMTokens.Mono.Resource && outline > 0f) ? Letters : asked;

        /// <summary>Colours, letters and wording of a new label (its font is already the look's).</summary>
        public static void Dress(Text t, Color asked)
        {
            bool dark = asked == CMTokens.VoidNavy.Color || asked == Dark || asked == BoldLook.OnGold;   // the letters of a key cap ask for OnGold: made cream here, they were lost on the cream cap
            bool brass = Same(asked, CMTokens.ToolBrass.Color);
            t.color = Bold ? dark ? BoldLook.OnGold : brass ? BoldLook.Heading : BoldLook.Cream : dark ? Dark : brass ? Heading : Cream;
            if (Bold) { if (t.font == CMTokens.Font(CMTokens.Lean)) WoodLetters.On(t).Plain = true; }
            else if (t.font == CMTokens.Font(CMTokens.Chunky)) WoodLetters.On(t).Paint(dark, Color.white, Vector2.zero);
            ContainedText c = ContainedText.Of(t);
            if (c == null) return;
            if (c.MinSize < SmallestType) c.Configure(c.MaxSize, Mathf.Min(SmallestType, c.MaxSize));
            c.Sentences = true;   // last: it fits the words again
        }

        static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;

        /// <summary>One of the painted parts, or what the bold look has in its place (nothing, for its timber and rope).</summary>
        public static Component Put(Transform parent, string name, string part, float x, float y, float w = 0f, float h = 0f) =>
            Bold ? (Component)BoldLook.Put(parent, name, part, x, y, w, h) : WoodSprites.Put(parent, name, part, x, y, w, h);

        /// <summary>How far a line at height y starts left of one at <paramref name="from"/>: the bold column leans, the wood one stands.</summary>
        public static float Slide(float y, float from) => Bold ? (from - y) * BoldShape.Lean : 0f;

        /// <summary>The picture behind a whole menu.</summary>
        public static RawImage Backdrop(Transform canvasRoot, string name) =>
            Bold ? BoldLook.Backdrop(canvasRoot, name) : WoodSprites.Backdrop(canvasRoot, name == "bg-results" ? "bg-wall" : name);

        /// <summary>A title on its own plank, as on every screen of the look.</summary>
        public static Text Title(Transform parent, string words, float x, float y, float w, float h, int size)
        {
            if (Bold) return BoldLook.Title(parent, words, out _);
            WoodSprites.Put(parent, "Title Plank", h >= 104f ? "wood-l" : "wood-m", x, y, w, h);
            Nails(parent, x, y, w, h);
            return MenuUi.Label(parent, "Title", CMTokens.Display, size, Cream, TextAnchor.MiddleCenter, x + 44f, y, w - 88f, h, words);
        }

        public static void Nails(Transform parent, float x, float y, float w, float h)
        {
            if (Bold) return;
            WoodSprites.Put(parent, "Nail L", "nail", x + 11f, y + h * 0.5f - 10f);
            WoodSprites.Put(parent, "Nail R", "nail", x + w - 31f, y + h * 0.5f - 10f);
        }
    }

    /// <summary>
    /// Turns the game's capital lines into sentences ("PRESS AGAIN: QUIT" is "Press again: quit"). Words with a small letter
    /// in them are already sentences and stay. Names, key names and short codes keep their capitals.
    /// </summary>
    public static class MenuWords
    {
        static readonly Dictionary<string, string> Done = new Dictionary<string, string>(256);

        static readonly HashSet<string> Names = new HashSet<string>
        {
            "KAIJU", "AZURE", "CRIMSON", "WARRIOR", "FARMER", "MINER", "DEMOLITIONIST", "BUILDER", "HEALER",
            "ENTER", "ESC", "TAB", "SPACE", "SHIFT", "CTRL", "ALT", "CAPS", "I",
        };

        static readonly HashSet<string> Codes = new HashSet<string>
        {
            "HUD", "TV", "MVP", "TNT", "KO", "HP", "SP", "FPS", "UI", "AI", "XP", "OK", "LB", "RB", "LT", "RT", "LS", "RS", "L1", "L2", "L3", "R1", "R2", "R3", "WASD", "CC0", "3D", "2D",
        };

        public static string Sentence(string s)
        {
            if (string.IsNullOrEmpty(s)) return s ?? string.Empty;
            if (Done.TryGetValue(s, out string known)) return known;
            string r = Seconds(Make(s));
            if (Done.Count > 2000) Done.Clear();   // numbers in a line could fill it
            Done[s] = r;
            return r;
        }

        /// <summary>"12 s" is "12 sec" here: the chunky letters' lone s has a stroke through it and read as dollars ("1 $ to 1 $").</summary>
        static string Seconds(string s) => s.IndexOf(" s", StringComparison.Ordinal) < 0 ? s
            : System.Text.RegularExpressions.Regex.Replace(s, @"(?<=\d) s\b(?!')", " sec");

        static string Make(string s)
        {
            for (int i = 0; i < s.Length; i++) if (char.IsLower(s[i])) return s;
            var sb = new System.Text.StringBuilder(s.Length);
            bool start = true;
            int at = 0;
            while (at < s.Length)
            {
                char c = s[at];
                if (!Letter(c) && !char.IsDigit(c))
                {
                    // a new line, a full stop, a separator dot or a wide gap starts a new sentence
                    if (c == '\n' || c == '.' || c == '?' || c == '!' || c == '·' || (c == ' ' && at + 1 < s.Length && s[at + 1] == ' ')) start = true;
                    sb.Append(c);
                    at++;
                    continue;
                }
                int end = at;
                while (end < s.Length && (Letter(s[end]) || char.IsDigit(s[end]) || (s[end] == '\'' && end + 1 < s.Length && Letter(s[end + 1])))) end++;
                string word = s.Substring(at, end - at);
                sb.Append(Word(word, start, Lone(s, at, end)));
                start = false;
                at = end;
            }
            return sb.ToString();
        }

        static bool Letter(char c) => char.IsLetter(c);

        /// <summary>A single A beside other single letters is a key (W A S D) and not the word.</summary>
        static bool Lone(string s, int at, int end)
        {
            if (end - at != 1) return false;
            if (s[at] != 'A') return true;
            bool before = at >= 2 && s[at - 1] == ' ' && Letter(s[at - 2]) && (at == 2 || !Letter(s[at - 3]));
            bool after = end + 1 < s.Length && s[end] == ' ' && Letter(s[end + 1]) && (end + 2 == s.Length || !Letter(s[end + 2]));
            return before || after;
        }

        /// <summary>1ST, 2ND, 3RD, 10TH: written small, as in any sentence.</summary>
        static bool Ordinal(string w) => w.Length > 2 && char.IsDigit(w[0]) && char.IsDigit(w[w.Length - 3])
            && (w.EndsWith("ST", StringComparison.Ordinal) || w.EndsWith("ND", StringComparison.Ordinal) || w.EndsWith("RD", StringComparison.Ordinal) || w.EndsWith("TH", StringComparison.Ordinal));

        static string Word(string w, bool start, bool key)
        {
            if (key || Codes.Contains(w)) return w;
            if (Ordinal(w)) return w.ToLowerInvariant();
            for (int i = 0; i < w.Length; i++) if (char.IsDigit(w[i])) return w;   // F2, 60, 1920
            string low = w.ToLowerInvariant();
            return start || Names.Contains(w) ? char.ToUpperInvariant(low[0]) + low.Substring(1) : low;
        }
    }

    /// <summary>
    /// The look's letters. On wood: a thick ink outline (a tenth of the letter size) with a second copy a little lower. On
    /// gold and paper: dark letters with a light lower lip. Sizes follow the letters, so a line that shrinks keeps its look.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public sealed class WoodLetters : BaseMeshEffect
    {
        const int Round = 12, Under = 8;

        public bool Carved { get; private set; }
        /// <summary>No outline and no lip: flat letters that only move with their button (the bold look).</summary>
        public bool Plain;
        Color32 _lip = Color.white;
        Vector2 _shift;
        static readonly List<UIVertex> Verts = new List<UIVertex>(4096);
        static readonly List<UIVertex> Out = new List<UIVertex>(4096 * (Round + Under + 1));

        public static WoodLetters On(Text t)
        {
            WoodLetters l = t.GetComponent<WoodLetters>();
            return l != null ? l : t.gameObject.AddComponent<WoodLetters>();
        }

        /// <summary>Dark letters with a lip, or light letters with an outline; the shift moves them with a pressed button.</summary>
        public void Paint(bool carved, Color lip, Vector2 shift)
        {
            Color32 l = lip;
            if (carved == Carved && l.r == _lip.r && l.g == _lip.g && l.b == _lip.b && shift == _shift) return;
            Carved = carved;
            _lip = l;
            _shift = shift;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || (Plain && _shift == Vector2.zero)) return;
            Verts.Clear();
            vh.GetUIVertexStream(Verts);
            Out.Clear();
            float size = ((Text)graphic).fontSize;
            if (Plain) { }
            else if (Carved) Copy(new Vector2(0f, -size * 0.045f), _lip);
            else
            {
                Color32 ink = MenuLook.Ink;
                float r = size * 0.1f;
                for (int d = 0; d < Under; d++) Copy(Around(d, Under, r) + new Vector2(0f, -size * 0.07f), ink);
                for (int d = 0; d < Round; d++) Copy(Around(d, Round, r), ink);
            }
            for (int i = 0; i < Verts.Count; i++)
            {
                UIVertex v = Verts[i];
                v.position += (Vector3)_shift;
                Out.Add(v);
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(Out);
        }

        static Vector2 Around(int d, int n, float r)
        {
            float a = Mathf.PI * 2f * d / n;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }

        void Copy(Vector2 by, Color32 c)
        {
            Vector3 off = by + _shift;
            for (int i = 0; i < Verts.Count; i++)
            {
                UIVertex v = Verts[i];
                v.position += off;
                Color32 k = c;
                k.a = v.color.a;
                v.color = k;
                Out.Add(v);
            }
        }
    }

    /// <summary>
    /// How a button of the menus looks and moves: the state (pointed at, pressed, not ready, chosen) and what rides on it are
    /// the same for both looks; a look only draws it.
    /// </summary>
    public abstract class ButtonSkin : MonoBehaviour
    {
        readonly List<RectTransform> _riders = new List<RectTransform>();
        readonly List<Vector2> _homes = new List<Vector2>();
        protected bool _on, _down, _off;

        /// <summary>The choice that is on now: gold (BoldFocus on: a tab has a gold line under it).</summary>
        public bool Chosen { get; private set; }
        /// <summary>One of a row of tabs. BoldFocus on: the open one is underlined, because gold all over means the main button.</summary>
        public bool Tab;

        /// <summary>BoldFocus on: the chosen item stands out by this much, and a pressed one gives way; in this many seconds.</summary>
        public const float Grown = 1.04f, Pushed = 0.97f, GrowSeconds = 0.08f;
        const float GrowMostPx = 16f;   // a side: a row as wide as the page stays on its panel
        float _size = 1f, _want = 1f;
        protected virtual bool Grows => false;

        /// <summary>The size of a button this wide in this state (pure; tests).</summary>
        public static float SizeFor(bool on, bool down, float width) =>
            down ? Pushed : on ? Mathf.Min(Grown, 1f + 2f * GrowMostPx / Mathf.Max(1f, width)) : 1f;

        void Resize()
        {
            if (!Grows) return;
            _want = SizeFor(_on, _down, ((RectTransform)transform).rect.width);
            if (!Application.isPlaying || GameSettings.ReduceMotion) SetSize(_want);
        }

        void SetSize(float s)
        {
            if (_size == s) return;
            _size = s;
            transform.localScale = new Vector3(s, s, 1f);
        }

        void Update()
        {
            if (_size != _want) SetSize(Mathf.MoveTowards(_size, _want, Time.unscaledDeltaTime * ((Grown - 1f) / GrowSeconds)));
        }

        void OnDisable() => SetSize(_want);
        /// <summary>The main button, or the choice that is on now.</summary>
        public abstract bool Gold { get; }
        public bool Pointed => _on;
        /// <summary>How far up (or down) the button is, px.</summary>
        public abstract float Shift { get; }

        /// <summary>Dresses a box in the look of the screen being built.</summary>
        public static ButtonSkin For(RectTransform box, string part = null) =>
            MenuLook.InMatch ? MatchSkin.Dress(box, part) : MenuLook.Bold ? (ButtonSkin)BoldSkin.DressBold(box, part) : WoodSkin.Dress(box, part);

        /// <summary>Another part from now on (a tile turning gold).</summary>
        public virtual void Use(string part) { }

        public void SetChosen(bool on)
        {
            if (Chosen == on) return;
            Chosen = on;
            Redraw();
        }

        /// <summary>A picture on the button that moves with it.</summary>
        public void Carry(RectTransform rt)
        {
            _riders.Add(rt);
            _homes.Add(rt.anchoredPosition);
        }

        public void Paint(bool on, bool down, bool off)
        {
            _on = on && !off;
            _down = down && !off;
            _off = off;
            Redraw();
        }

        protected void Redraw()
        {
            Draw();
            Resize();
            for (int i = 0; i < _riders.Count; i++)
                if (_riders[i] != null) _riders[i].anchoredPosition = _homes[i] + new Vector2(0f, Shift);
        }

        protected abstract void Draw();

        /// <summary>The words on the button follow its state.</summary>
        public abstract void Letter(Text t);
    }

    /// <summary>
    /// A button's plank. Pointed at (mouse, keys or controller): lighter wood, 3 px up, a yellow ring. Pressed: 8 px down on
    /// a thinner side. Resting: grey. Chosen: gold, which means "the main button" or "on now" and nothing else.
    /// </summary>
    public sealed class WoodSkin : ButtonSkin
    {
        public const float Lift = 3f, Press = 8f;

        string _part, _size;
        Image _wood, _ring;
        bool _ringTight;

        public override bool Gold => _part.StartsWith("gold", StringComparison.Ordinal) || _part == "sign-play" || _part == "tile-gold" || (Chosen && _size != null);
        /// <summary>The plank's picture (tests).</summary>
        public Image Wood => _wood;

        /// <summary>Dresses a box: no part = a plank that suits its height.</summary>
        public static WoodSkin Dress(RectTransform box, string part = null)
        {
            var s = box.gameObject.AddComponent<WoodSkin>();
            float h = box.rect.height;
            s._size = part == null ? h >= 104f ? "l" : h >= 66f ? "m" : "s" : null;
            s._part = part ?? "wood-" + s._size;
            s._ringTight = h < 66f;
            s._ring = Layer(box, "Ring");
            s._wood = Layer(box, "Wood");
            s._ring.transform.SetAsFirstSibling();
            s._wood.transform.SetSiblingIndex(1);
            WoodSprites.Set(s._ring, "ring");
            WoodSprites.Cover(s._ring, "ring", 0f, s._ringTight ? 1f : 8f);
            if (s._ringTight) s._ring.pixelsPerUnitMultiplier = 1.6f;
            s._ring.gameObject.SetActive(false);
            if (h >= 66f && (part == null || part.StartsWith("gold-") || part.StartsWith("wood-")))
            {
                float w = box.rect.width;
                s.Carry(WoodSprites.Put(box, "Nail L", "nail", 11f, h * 0.5f - 10f).rectTransform);
                s.Carry(WoodSprites.Put(box, "Nail R", "nail", w - 31f, h * 0.5f - 10f).rectTransform);
            }
            s.Redraw();
            return s;
        }

        static Image Layer(RectTransform box, string name)
        {
            Image i = MenuUi.Rt(box, name).gameObject.AddComponent<Image>();
            i.raycastTarget = false;
            return i;
        }

        /// <summary>Another plank from now on (the class plate turning gold keeps its own size).</summary>
        public override void Use(string part)
        {
            if (_part == part) return;
            _part = part;
            Redraw();
        }

        public override float Shift => _down ? -Press : _on ? Lift : 0f;

        protected override void Draw()
        {
            if (_wood == null) return;
            string body = Chosen && _size != null ? "gold-" + _size : _part;
            string state = _off ? "-rest" : _down ? "-down" : _on ? "-on" : string.Empty;
            if (_off && !WoodSprites.Parts.ContainsKey(body + state) && _size != null) body = "wood-" + _size;
            string part = state.Length > 0 && WoodSprites.Parts.ContainsKey(body + state) ? body + state : body;
            WoodSprites.Set(_wood, part);
            WoodSprites.Cover(_wood, part, -Shift);
            bool ring = _on && !_down;
            if (_ring.gameObject.activeSelf != ring) _ring.gameObject.SetActive(ring);
        }

        public override void Letter(Text t)
        {
            if (t == null) return;
            bool carved = Gold && !_off;
            t.color = _off ? MenuLook.Resting : carved ? MenuLook.Dark : MenuLook.Cream;
            WoodLetters l = t.GetComponent<WoodLetters>();
            if (l != null) l.Paint(carved, MenuLook.LipOnGold, new Vector2(0f, Shift));
        }
    }
}
