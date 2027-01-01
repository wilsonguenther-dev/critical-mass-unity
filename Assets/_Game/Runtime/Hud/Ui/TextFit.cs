using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Hud.Ui
{
    /// <summary>
    /// hud-containment-1: the ONE text rule for the HUD and the menus. Every text lives in a box that measures it:
    /// <list type="number">
    /// <item>the box may grow up to a stated maximum (the caller sizes the box first, e.g. a pill fitted to its words);</item>
    /// <item>then the text wraps, where the box allows a second line (MaxLines 2);</item>
    /// <item>then it shrinks one point at a time down to a stated minimum size;</item>
    /// <item>then it ends with an ellipsis, cut at a word end when a word end fits.</item>
    /// </list>
    /// No text draws outside its box. Unity's own best fit is never used: with horizontal overflow it is ignored, and with
    /// wrap plus vertical truncate it drops the last line or cuts a word in half.
    /// <para>Type scale (reference px, UiScale): 104 hero, 64 title, 48 display, 36 lead, 30 heading, 28 button, 22 body,
    /// 18 small, 16 min. A shrinking HUD text never goes under 11 px (12 px for names on a card); menu text never under 14.</para>
    /// <para>Cost: work only when the text or the box changes; results are cached by (text, size range, box, font, lines),
    /// so a text set to the same words every frame costs a string compare and no allocation.</para>
    /// </summary>
    public static class TextFit
    {
        /// <summary>The ellipsis the rule ends a cut text with (three dots when the font lacks the glyph).</summary>
        public const char Ellipsis = '…';
        /// <summary>The smallest size any shrinking HUD text may reach.</summary>
        public const int HudFloor = 11;
        /// <summary>The smallest size any shrinking menu text may reach.</summary>
        public const int MenuFloor = 14;

        /// <summary>
        /// Capture flag (-hudStress, HudStressFlag): every contained text is padded by 30% (its own words repeated) so the
        /// longest strings of a future language show on every screen. View only.
        /// </summary>
        public static bool Stress;

        struct Fitted { public int Size; public string Shown; public bool Wrap; }

        static readonly Dictionary<(string, int, int, int, int, int, int), Fitted> Cache = new Dictionary<(string, int, int, int, int, int, int), Fitted>();

        // ---- measuring (fix/hud-containment-3). The rule measures with its own TextGenerator and its own word wrap, not
        // Text.preferredWidth / preferredHeight: on the headless test runner the wrapped height came back too small, so
        // the rule "fit" a 100-character line in a 200 x 50 box and the test proved nothing. One line's width comes from
        // the generator at the label's settings; when a font gives no metrics at all (no graphics device), from a
        // per-character advance table, so the rule still runs and still cuts. Wrapped height = greedy word wrap at the
        // box width x the font's line height. Only runs when a label's words, box or size change (cached by Apply).
        static readonly TextGenerator Gen = new TextGenerator(256);

        /// <summary>One line's width of s on t's font and style at a size (the widest line when s holds line breaks).</summary>
        public static float WidthOf(Text t, string s, int size)
        {
            if (t == null || string.IsNullOrEmpty(s)) return 0f;
            float w = 0f;
            if (t.font != null)
            {
                float ppu = PixelsPerUnit(t);
                TextGenerationSettings st = t.GetGenerationSettings(Vector2.zero);
                st.fontSize = size;
                st.scaleFactor = ppu;   // fix/hud-containment-3: the drawn size (small screens round glyphs up)
                st.resizeTextForBestFit = false;
                st.horizontalOverflow = HorizontalWrapMode.Overflow;
                st.verticalOverflow = VerticalWrapMode.Overflow;
                st.generateOutOfBounds = true;
                w = Gen.GetPreferredWidth(s, st) / ppu;
            }
            return w > 0f || !HasInk(s) ? w : Estimate(s, size);
        }

        /// <summary>One line's height on t's font at a size (the font's line height, else 1.17 x the size), with its spacing.</summary>
        public static float LineHeightOf(Text t, int size)
        {
            Font f = t != null ? t.font : null;
            float lh = f != null && f.fontSize > 0 && f.lineHeight > 0 ? f.lineHeight * size / f.fontSize : size * 1.17f;
            if (lh < size) lh = size * 1.17f;   // a font with no metrics reports a tiny line height
            return lh * (t != null && t.lineSpacing > 0f ? t.lineSpacing : 1f);
        }

        /// <summary>The height s takes on t at a size: wrapped at width w (greedy, at spaces) or one line per line break.</summary>
        public static float HeightOf(Text t, string s, int size, float w, bool wrap)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            int lines = 0, start = 0;
            for (int i = 0; i <= s.Length; i++)
            {
                if (i < s.Length && s[i] != '\n') continue;
                lines += wrap ? WrappedLines(t, s.Substring(start, i - start), size, w) : 1;
                start = i + 1;
            }
            float mine = lines * LineHeightOf(t, size);
            // fix/hud-containment-3: never under Unity's own wrapped height (what it draws), when the font gives one
            if (wrap && t != null && t.font != null && w > 1f)
            {
                float ppu = PixelsPerUnit(t);
                TextGenerationSettings st = t.GetGenerationSettings(new Vector2(w, 0f));
                st.fontSize = size;
                st.scaleFactor = ppu;
                st.resizeTextForBestFit = false;
                st.horizontalOverflow = HorizontalWrapMode.Wrap;
                st.verticalOverflow = VerticalWrapMode.Overflow;
                st.generateOutOfBounds = true;
                float unity = Gen.GetPreferredHeight(s, st) / ppu;
                if (unity > mine) mine = unity;
            }
            return mine;
        }

        /// <summary>The label's canvas pixel scale (1 off a canvas or in a test).</summary>
        public static float PixelsPerUnit(Text t)
        {
            float p = t != null ? t.pixelsPerUnit : 1f;
            return p > 0.01f ? p : 1f;
        }

        static int WrappedLines(Text t, string para, int size, float w)
        {
            if (para.Length == 0 || w <= 1f) return 1;
            int lines = 0, i = 0;
            string line = null;
            while (i < para.Length)
            {
                while (i < para.Length && para[i] == ' ') i++;
                int j = i;
                while (j < para.Length && para[j] != ' ') j++;
                if (j == i) break;
                string word = para.Substring(i, j - i);
                i = j;
                if (line != null)
                {
                    string cand = line + " " + word;
                    if (WidthOf(t, cand, size) <= w + 0.5f) { line = cand; continue; }
                }
                float ww = WidthOf(t, word, size);   // the word starts a new line
                if (ww <= w + 0.5f) { lines++; line = word; }
                else { lines += Mathf.CeilToInt(ww / w); line = null; }   // broken mid-word; the next word starts a new line
            }
            return Mathf.Max(1, lines);
        }

        static bool HasInk(string s)
        {
            for (int i = 0; i < s.Length; i++) if (!char.IsWhiteSpace(s[i])) return true;
            return false;
        }

        /// <summary>Advance estimate when a font gives no metrics (headless runner): em fractions per character class.</summary>
        static float Estimate(string s, int size)
        {
            float line = 0f, best = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\n') { best = Mathf.Max(best, line); line = 0f; continue; }
                float em = c == ' ' ? 0.28f : "iIl.,:;'|!".IndexOf(c) >= 0 ? 0.3f : "MW@".IndexOf(c) >= 0 ? 0.86f
                    : char.IsUpper(c) || char.IsDigit(c) ? 0.64f : char.IsLower(c) ? 0.52f : 0.58f;
                line += em * size;
            }
            return Mathf.Max(best, line);
        }

        /// <summary>Lines a box of this height allows at a size (at least 1; a one-line chip stays one line).</summary>
        public static int LinesFor(float boxH, int size) => Mathf.Max(1, Mathf.FloorToInt(boxH / (Mathf.Max(1, size) * 1.17f)));

        /// <summary>
        /// Applies the rule to t for source s inside t's current rect: size from max down to min, wrapping when maxLines is 2,
        /// then the ellipsis. Returns the text set.
        /// </summary>
        public static string Apply(Text t, string s, int max, int min, int maxLines)
        {
            if (t == null) return s;
            if (s == null) s = string.Empty;
            // fix/hud-containment-3: a contained label is fitted through its component. Fitting it here directly set
            // t.text, which re-ran the component's rule in the middle of this fit (edit mode applies at once) and left the
            // cut on the label while this fit measured it, "fit" and returned the whole line uncut.
            ContainedText owner = ContainedText.Of(t);
            if (owner != null && !owner.Applying)
            {
                owner.Configure(max, min, maxLines);
                owner.SetSource(s);
                return t.text;
            }
            if (Stress && s.Length > 0) s = Padded(s);
            if (min > max) min = max;
            Rect r = t.rectTransform.rect;
            var key = (s, max, min, Mathf.RoundToInt(r.width), Mathf.RoundToInt(r.height), (t.font != null ? t.font.GetInstanceID() : 0) * 31 + Mathf.RoundToInt(PixelsPerUnit(t) * 100f), maxLines);
            t.resizeTextForBestFit = false;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (Cache.TryGetValue(key, out Fitted f))
            {
                SetMode(t, f.Wrap);
                if (t.fontSize != f.Size) t.fontSize = f.Size;
                if (t.text != f.Shown) t.text = f.Shown;
                return f.Shown;
            }
            f = Fit(t, s, max, min, maxLines, r.width, r.height);
            Cache[key] = f;
            return f.Shown;
        }

        static void SetMode(Text t, bool wrap)
        {
            HorizontalWrapMode m = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            if (t.horizontalOverflow != m) t.horizontalOverflow = m;
        }

        static Fitted Fit(Text t, string s, int max, int min, int maxLines, float w, float h)
        {
            var f = new Fitted { Size = max, Shown = s, Wrap = false };
            SetMode(t, false);
            t.text = s;
            if (w <= 1f || s.Length == 0) { t.fontSize = max; return f; }
            for (int size = max; size >= min; size--)
            {
                t.fontSize = size;
                SetMode(t, false);
                if (WidthOf(t, s, size) <= w + 0.5f && HeightOf(t, s, size, w, false) <= h + Mathf.Max(6f, size * 0.5f)) { f.Size = size; return f; }
                if (maxLines >= 2 && LinesFor(h, size) >= 2 && s.IndexOf(' ') > 0)
                {
                    SetMode(t, true);
                    if (HeightOf(t, s, size, w, true) <= h + 0.5f && !CutsAWord(t, s, w)) { f.Size = size; f.Wrap = true; return f; }
                }
            }
            // at the floor: one line (or two) ending with an ellipsis
            t.fontSize = min;
            bool wrap = maxLines >= 2 && LinesFor(h, min) >= 2;
            SetMode(t, wrap);
            f.Size = min;
            f.Wrap = wrap;
            f.Shown = Cut(t, s, w, h, wrap);
            return f;
        }

        /// <summary>True when one word alone is wider than the box (wrap would break it mid-word).</summary>
        static bool CutsAWord(Text t, string s, float w)
        {
            int start = 0;
            bool bad = false;
            for (int i = 0; i <= s.Length && !bad; i++)
            {
                if (i < s.Length && s[i] != ' ' && s[i] != '\n') continue;
                if (i - start > 0 && WidthOf(t, s.Substring(start, i - start), t.fontSize) > w + 0.5f) bad = true;
                start = i + 1;
            }
            return bad;
        }

        static bool Fits(Text t, float w, float h, bool wrap) =>
            wrap ? HeightOf(t, t.text, t.fontSize, w, true) <= h + 0.5f : WidthOf(t, t.text, t.fontSize) <= w + 0.5f;

        /// <summary>The longest start of s plus an ellipsis that fits; a word end is preferred, else any character.</summary>
        static string Cut(Text t, string s, float w, float h, bool wrap)
        {
            t.text = s;
            if (Fits(t, w, h, wrap)) return s;
            string dots = t.font != null && t.font.HasCharacter(Ellipsis) ? Ellipsis.ToString() : "...";
            string best = null;
            for (int n = s.Length - 1; n > 0; n--)
            {
                bool wordEnd = s[n] == ' ' || s[n - 1] == ' ';
                if (!wordEnd) continue;
                string c = s.Substring(0, n).TrimEnd() + dots;
                t.text = c;
                if (Fits(t, w, h, wrap)) { best = c; break; }
            }
            if (best == null)
                for (int n = s.Length - 1; n > 0; n--)
                {
                    string c = s.Substring(0, n) + dots;
                    t.text = c;
                    if (Fits(t, w, h, wrap)) { best = c; break; }
                }
            if (best == null) best = dots;
            t.text = best;
            return best;
        }

        static readonly Dictionary<string, string> PadCache = new Dictionary<string, string>();

        /// <summary>s plus 30% more of its own characters (the stress capture's future-language length).</summary>
        public static string Padded(string s)
        {
            if (PadCache.TryGetValue(s, out string p)) return p;
            int extra = Mathf.CeilToInt(s.Length * 0.3f);
            var sb = new System.Text.StringBuilder(s.Length + extra + 1);
            sb.Append(s);
            for (int i = 0; i < extra; i++) sb.Append(s[i % s.Length] == '\n' ? ' ' : s[i % s.Length]);
            p = sb.ToString();
            PadCache[s] = p;
            return p;
        }

        /// <summary>
        /// For the layout tests and the audit: true when the drawn text of t fits inside t's rect (width for one line,
        /// height when wrapping), measured at t's current settings.
        /// </summary>
        public static bool Contained(Text t)
        {
            if (t == null || string.IsNullOrEmpty(t.text)) return true;
            Rect r = t.rectTransform.rect;
            if (t.horizontalOverflow == HorizontalWrapMode.Wrap) return HeightOf(t, t.text, t.fontSize, r.width, true) <= r.height + 0.5f;
            return WidthOf(t, t.text, t.fontSize) <= r.width + 0.5f && HeightOf(t, t.text, t.fontSize, r.width, false) <= r.height + Mathf.Max(6f, t.fontSize * 0.5f);
        }
    }

    /// <summary>
    /// hud-containment-1: puts a label under <see cref="TextFit"/> for good. Whenever its text (or its box) changes, the rule
    /// runs once, just before the canvases rebuild (Canvas.preWillRenderCanvases). HudText.Make attaches it to every label (MenuUi.Fit, MenuUi.Contain and SetOneLine set other ranges), so every HUD and menu label follows the one rule.
    /// No per-frame work: Unity tells it when the text dirtied its layout.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ContainedText : MonoBehaviour
    {
        public int MaxSize = 22, MinSize = TextFit.HudFloor, MaxLines = 1;
        /// <summary>The words the game set, before any cut (what the label says in full).</summary>
        public string Source { get; private set; } = string.Empty;
        /// <summary>Capital lines are shown as sentences (the demo build's menus); Source keeps the words the game set.</summary>
        public bool Sentences
        {
            get => _sentences;
            set
            {
                if (_sentences == value) return;
                TakeWords();
                _sentences = value;
                Reapply();
            }
        }

        bool _sentences;
        string Words => _sentences ? CriticalMass.Runtime.Menu.MenuWords.Sentence(Source) : Source;
        string _shown;
        int _size;
        Text _text;
        bool _applying;

        static readonly List<ContainedText> Dirty = new List<ContainedText>(512);   // sized for every HUD and menu label: no growth in play
        static readonly Dictionary<Text, ContainedText> ByText = new Dictionary<Text, ContainedText>();
        static bool _hooked;

        public Text Label => _text;
        /// <summary>The rule is running on this label now (TextFit.Apply then fits directly).</summary>
        internal bool Applying => _applying;
        float _ppu = -1f;
        // fix/hud-containment-4: the box the last fit was made in. A fit is only "our own result, nothing new" while the
        // box is the same: in edit mode Unity sends no OnRectTransformDimensionsChange to this script, so a cut made in
        // an old narrow box (CORRUPTION in the CARRY box) survived the move into its new wide box.
        float _fitW = -1f, _fitH = -1f;

        bool BoxChanged()
        {
            Rect r = _text.rectTransform.rect;
            return Mathf.Abs(r.width - _fitW) > 0.5f || Mathf.Abs(r.height - _fitH) > 0.5f;
        }
        /// <summary>What the rule last put on the label (the source, or its cut), null before the first run.</summary>
        public string Shown => _shown;

        /// <summary>Puts t under the rule with this size range (lines from the box height unless given).</summary>
        public static ContainedText Attach(Text t, int max, int min, int lines = 0)
        {
            if (t == null) return null;
            ContainedText c = t.GetComponent<ContainedText>();
            if (c == null) c = t.gameObject.AddComponent<ContainedText>();
            bool keepWords = c._text == t && c._shown != null && t.text == c._shown;   // t shows the rule's cut: keep its words
            c._text = t;
            c.MaxSize = Mathf.Max(max, min);
            c.MinSize = Mathf.Min(max, min);
            c._autoLines = lines <= 0;
            c.MaxLines = lines > 0 ? lines : TextFit.LinesFor(t.rectTransform.rect.height, c.MinSize);
            ByText[t] = c;
            if (!keepWords) c.Source = t.text ?? string.Empty;
            c._shown = null;   // fix/hud-containment-3: a new range refits (it returned early as "our own result")
            if (keepWords) t.text = c.Source;
            c.Hook();
            c.ApplyNow();
            return c;
        }

        /// <summary>The containment of a label, or null (a dictionary lookup, no GetComponent).</summary>
        public static ContainedText Of(Text t) => t != null && ByText.TryGetValue(t, out ContainedText c) && c != null ? c : null;

        /// <summary>The smallest size a label built at this size may shrink to under the rule (60% of it, never under the HUD floor).</summary>
        public static int FloorFor(int size) => Mathf.Min(size, Mathf.Max(TextFit.HudFloor, Mathf.RoundToInt(size * 0.6f)));

        /// <summary>Sets the size range (and lines, 0 = from the box) and runs the rule again if it changed.</summary>
        public void Configure(int max, int min, int lines = 0)
        {
            int mx = Mathf.Max(max, min), mn = Mathf.Min(max, min);
            int ln = lines > 0 ? lines : (_text != null ? TextFit.LinesFor(_text.rectTransform.rect.height, mn) : 1);
            if (mx == MaxSize && mn == MinSize && ln == MaxLines && _autoLines == lines <= 0) return;
            MaxSize = mx;
            MinSize = mn;
            MaxLines = ln;
            _autoLines = lines <= 0;
            _shown = null;
        }

        /// <summary>Sets the label's words and applies the rule now (same words again: no work).</summary>
        public void SetSource(string s)
        {
            if (s == null) s = string.Empty;
            if (_shown != null && s == Source && !BoxChanged()) return;
            _applying = true;
            try { _text.text = s; }
            finally { _applying = false; }
            Source = s;
            _shown = null;
            ApplyNow();
        }

        /// <summary>The game has just put s on the label. Unity tells the rule nothing when a label is emptied or is hidden, so until it
        /// next runs the Source would still be the words before: whoever compares with it set a hidden label again every frame, and left
        /// a label that was emptied empty when the same words came back.</summary>
        internal void Told(string s) => Source = s ?? string.Empty;

        /// <summary>The source words of a contained label, or null if t is not contained (HudText.Set reads it).</summary>
        public static string SourceOf(Text t) => t != null && ByText.TryGetValue(t, out ContainedText c) && c != null ? c.Source : null;

        void Awake() { if (_text == null) _text = GetComponent<Text>(); }

        void OnEnable()
        {
            if (_text == null) _text = GetComponent<Text>();
            if (_text != null) { ByText[_text] = this; Hook(); MarkDirty(); }
        }

        void OnDisable() { if (_text != null) _text.UnregisterDirtyLayoutCallback(OnDirty); }

        void OnDestroy() { if (_text != null) ByText.Remove(_text); }

        bool _autoLines;

        void OnRectTransformDimensionsChange()
        {
            if (_text == null) return;
            if (_autoLines) MaxLines = TextFit.LinesFor(_text.rectTransform.rect.height, MinSize);
            _shown = null;
            MarkDirty();
        }

        UnityEngine.Events.UnityAction _onDirty;
        /// <summary>Made once: written as the method's name it was a new object at every use, three each time a label came and went.</summary>
        UnityEngine.Events.UnityAction OnDirty => _onDirty ??= MarkDirty;

        void Hook()
        {
            if (_text == null) return;
            _text.UnregisterDirtyLayoutCallback(OnDirty);
            _text.RegisterDirtyLayoutCallback(OnDirty);
            // before the UI rebuild of this frame (willRenderCanvases runs the rebuild), so a changed text never shows uncut
            if (!_hooked) { Canvas.preWillRenderCanvases += Flush; _hooked = true; }
        }

        /// <summary>While true the rule waits (a caller measuring the full words to size the box).</summary>
        public bool Paused;

        /// <summary>
        /// The one-line width of a label's full words at its current size, ignoring any cut (for code that sizes a box to
        /// its words: the box grows first, then the rule fits what is left). Leaves the full words on the label.
        /// </summary>
        public static float NaturalWidth(Text t)
        {
            ContainedText c = Of(t);
            if (c == null) return TextFit.WidthOf(t, t.text, t.fontSize);
            string full = c._shown != null && t.text == c._shown ? c.Source : t.text;
            if (c._sentences) full = CriticalMass.Runtime.Menu.MenuWords.Sentence(full);
            c.Paused = true;
            HorizontalWrapMode mode = t.horizontalOverflow;
            try
            {
                if (t.text != full) t.text = full;
                t.horizontalOverflow = HorizontalWrapMode.Overflow;
                // fix/hud-containment-3: at the label's top size. Setting the words ran the rule, which may already have
                // shrunk the label for its old box; measuring at that shrunk size made the new box too small and cut it.
                float w = TextFit.WidthOf(t, full, Mathf.Max(t.fontSize, c.Top));
                t.horizontalOverflow = mode;
                return w;
            }
            finally { c.Paused = false; c.Source = full; c._shown = null; if (Application.isPlaying) c.MarkDirty(); }   // edit mode: the caller sizes the box to the full words
        }

        void MarkDirty()
        {
            if (_applying || Paused) return;
            // Edit mode (layout tests, capture tools) has no canvas render loop: apply at once so reads see the rule's result.
            if (!Application.isPlaying) { ApplyNow(); return; }
            if (!Dirty.Contains(this)) Dirty.Add(this);
        }

        static int _scaleCheck;

        /// <summary>fix/hud-containment-3: a canvas whose scale changed (a resize, the first frame) refits its labels: the
        /// rule measures at the drawn scale. Checked every 30 frames; no allocation (struct enumerator).</summary>
        static void CheckScales()
        {
            if (++_scaleCheck < 30) return;
            _scaleCheck = 0;
            foreach (KeyValuePair<Text, ContainedText> kv in ByText)
            {
                ContainedText c = kv.Value;
                if (c == null || c._text == null || c._ppu < 0f || !c.isActiveAndEnabled) continue;
                if (Mathf.Abs(TextFit.PixelsPerUnit(c._text) - c._ppu) > 0.01f) { c._shown = null; if (!Dirty.Contains(c)) Dirty.Add(c); }
            }
        }

        static void Flush()
        {
            CheckScales();
            for (int i = 0; i < Dirty.Count; i++)
            {
                ContainedText c = Dirty[i];
                if (c != null && c.isActiveAndEnabled) c.ApplyNow();
            }
            Dirty.Clear();
        }

        static bool IsCutOf(string shown, string source) =>
            shown.Length < source.Length + 3 && (shown[shown.Length - 1] == TextFit.Ellipsis || shown.EndsWith("...")) &&
            source.StartsWith(shown.TrimEnd('.', TextFit.Ellipsis).TrimEnd());

        /// <summary>TV SIZE: a label built smaller than this grows to it where its box has the room (0 = as built).</summary>
        int _floor;
        float _taller;
        int Top => Mathf.Max(MaxSize, _floor);

        /// <summary>How far that growth may go (0 = all the way): letters whose place is made for their own size, like a key's
        /// name on its cap.</summary>
        public int GrowTo;

        /// <summary>The game has just given the label its box again: what SetFloor added to the old one is gone with it.</summary>
        internal void BoxPlaced() => _taller = 0f;

        public void SetFloor(int px)
        {
            if (GrowTo > 0) px = Mathf.Min(px, GrowTo);
            if (_floor == px) return;
            bool matters = px > MaxSize || _floor > MaxSize;
            _floor = px;
            if (!matters || _text == null) return;
            // a one-line label's box is as low as its old letters: it gets the height of the larger ones, about its middle
            RectTransform box = _text.rectTransform;
            float need = _floor > MaxSize && MaxLines == 1 ? Mathf.Max(0f, _floor * 1.35f - (box.rect.height - _taller)) : 0f;
            if (box.anchorMin.y == box.anchorMax.y && !Mathf.Approximately(need, _taller))
            {
                box.sizeDelta += new Vector2(0f, need - _taller);
                box.anchoredPosition += new Vector2(0f, (need - _taller) * (box.pivot.y - 0.5f));
                _taller = need;
            }
            TakeWords();
            _shown = null;
            _size = 0;   // the size on the label is the old rule's, not one the game asked for
            _text.text = Source;
            ApplyNow();
        }

        /// <summary>Runs the rule again for the same words (after a size range change).</summary>
        public void Reapply()
        {
            if (_text == null) return;
            TakeWords();
            _shown = null;
            _text.text = Source;
            ApplyNow();
        }

        /// <summary>
        /// The words the game put on the label become the Source. In play the rule waits for the next canvas rebuild, so words
        /// set in this frame are only on the label until then: a Reapply that did not take them first wiped them (first real
        /// build, 2026-12-31: blank planks in the menus and the settings; edit mode applies at once and never showed it).
        /// </summary>
        void TakeWords()
        {
            if (_text == null) return;
            string now = _text.text ?? string.Empty;
            if (_shown != null && now != _shown) Source = now;
            else if (_shown == null && now != Source && now != Words && !(Source.Length > 0 && now.Length > 0 && (IsCutOf(now, Source) || IsCutOf(now, Words)))) Source = now;
        }

        /// <summary>Runs the rule now (tests call it; the HUD lets Flush call it once per change).</summary>
        public void ApplyNow()
        {
            if (_text == null) return;
            string now = _text.text ?? string.Empty;
            if (_shown != null && BoxChanged())
            {
                if (_autoLines) MaxLines = TextFit.LinesFor(_text.rectTransform.rect.height, MinSize);
                _shown = null;   // a new box: refit from the source words (the shown text may be the old box's cut)
            }
            if (_shown != null && ReferenceEquals(now, _shown) && _text.fontSize == _size) return;   // our own result, nothing new
            // the game set a new size itself (a story caption, a scaled overlay): that size becomes the rule's top
            if (_size > 0 && _text.fontSize != _size) { MaxSize = _text.fontSize; if (MinSize > MaxSize) MinSize = MaxSize; }
            TakeWords();
            _applying = true;
            try
            {
                _shown = TextFit.Apply(_text, Words, Top, MinSize, MaxLines);
                _size = _text.fontSize;
                _ppu = TextFit.PixelsPerUnit(_text);
                Rect fr = _text.rectTransform.rect;
                _fitW = fr.width;
                _fitH = fr.height;
            }
            finally { _applying = false; }
        }
    }
}
