using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>Small builders of the match screen: words by their baseline, plain shapes, painted parts.</summary>
    public static class DemoHudUi
    {
        /// <summary>From the middle of a line down to its baseline, as a share of the letter size.</summary>
        static float Drop(Typeface f) => f.Resource == CMTokens.Chunky.Resource ? 0.305f : 0.329f;

        /// <summary>Words with their baseline at y. x is the left end, the middle or the right end, by the anchor.</summary>
        public static Text Words(Transform p, string name, Typeface face, int size, Color c, TextAnchor a, float x, float y, float w, string s = "", float outline = -1f)
        {
            Text t = MenuUi.Label(p, name, face, size, c, a, 0f, 0f, w, size * 1.4f, s, outline >= 0f ? outline : size * (face.Resource == CMTokens.Chunky.Resource ? 0.1f : 0.11f));
            TextOutline o = t.GetComponent<TextOutline>();
            if (o != null) o.OutlineColor = DemoHudLook.Ink;
            At(t, face, size, x, y, w);
            return t;
        }

        /// <summary>A small plate behind words: a leaning one, or the wood look's dark one with cut corners.</summary>
        public static MaskableGraphic Plate(Transform p, string name, float x, float y, float w, float h, float alpha, float cut, float outline)
        {
            if (!DemoHudLook.Bold) return Shape(p, name, ShapeKind.Chamfer, x, y, w, h, CMTokens.WithAlpha(DemoHudLook.Tray, alpha), cut, outline);
            return BoldLook.Flat(p, name, BoldLook.Navy.Clear(alpha), x, y, w, h, 0f, outline, outline > 0f ? 2f : 0f);
        }

        /// <summary>Moves words to another place or size.</summary>
        public static void At(Text t, Typeface face, int size, float x, float y, float w)
        {
            float h = size * 1.4f, left = t.alignment == TextAnchor.MiddleRight ? x - w : t.alignment == TextAnchor.MiddleCenter ? x - w * 0.5f : x;
            MenuUi.Place(t.rectTransform, left, y - Drop(face) * size - h * 0.5f, w, h);
            ContainedText.Of(t)?.Configure(size, Mathf.Min(size, Mathf.Max(12, Mathf.RoundToInt(size * 0.7f))), 1);
        }

        public static VectorShape Shape(Transform p, string name, ShapeKind kind, float x, float y, float w, float h, Color fill, float radius = -1f, float outline = 0f)
        {
            VectorShape s = MenuUi.Shape(p, name, kind, x, y, w, h, fill, radius);
            s.OwnFinish = true;
            s.OutlinePx = outline;
            s.OutlineColor = DemoHudLook.Ink;
            s.RimPx = 0f;
            return s;
        }

        /// <summary>The size of every distance on the screen's edge, and of the name over it: the smallest letters of the match screen.</summary>
        public const int DistancePx = 26;
        /// <summary>Their baselines in a marker's box (88 x 120).</summary>
        public const float MarkNameY = 92f, MarkFarY = 117f;

        /// <summary>The name in a marker's box. A long one ("Wild kaiju") is written smaller, it never runs into the next marker.</summary>
        public static Text MarkName(Transform edge, string s)
        {
            Text t = Words(edge, "Name", CMTokens.Ui, DistancePx, DemoHudLook.Cream, TextAnchor.MiddleCenter, 44f, MarkNameY, 92f, s, 2f);
            AtMark(t, 1f, MarkNameY, 92f);
            return t;
        }

        /// <summary>Lays a marker's words out f times as big.</summary>
        public static void AtMark(Text t, float f, float y, float w, float x = 44f)
        {
            int size = Mathf.RoundToInt(DistancePx * f);
            At(t, CMTokens.Ui, size, x * f, y * f, w * f);
            ContainedText.Of(t)?.Configure(size, size / 2, 1);
        }

        /// <summary>Every distance beside a marker wears the same letters, whichever helper drew the marker.</summary>
        public static void AsDistance(Text t)
        {
            Font f = CMTokens.Font(CMTokens.Ui);
            if (t == null || t.font == f) return;
            t.font = f;
            t.color = DemoHudLook.Cream;
            ContainedText.Of(t)?.Configure(DistancePx, 14, 1);
            TextOutline o = t.GetComponent<TextOutline>();
            if (o != null) { o.OutlineColor = DemoHudLook.Ink; o.Radius = DistancePx * 0.11f; }
        }

        public static void Show(Component c, bool on)
        {
            if (c != null && c.gameObject.activeSelf != on) c.gameObject.SetActive(on);
        }

        public static void Colour(Text t, Color c)
        {
            if (t.color != c) t.color = c;
        }
    }

    /// <summary>
    /// The box behind a group of the match screen: a leaning navy plate, or the painted wood. It is drawn again only when its
    /// size or its ring changes.
    /// </summary>
    public sealed class DemoTray
    {
        readonly Image _wood;
        readonly BoldShape _bold;
        BoldPaint _calm;
        bool _alarm;

        public RectTransform Rt => _bold != null ? _bold.rectTransform : _wood.rectTransform;
        /// <summary>The plate, or null in the wood look (tests).</summary>
        public BoldShape Plate => _bold;

        public DemoTray(Transform parent, float w, float h, float chip = 0f, float alpha = 0.92f)
        {
            if (!DemoHudLook.Bold)
            {
                _wood = WoodSprites.Put(parent, "Tray", "hud-tray", 0f, 0f, w, h);
                return;
            }
            _bold = BoldLook.Box(parent, "Tray", w, h, chip, alpha);
            _calm = _bold.Paint;
        }

        /// <summary>Another size (and another cut corner; under 0 = the same). x: how far left of the group it starts.</summary>
        public void Fit(float w, float h, float chip = -1f, float x = 0f)
        {
            if (_bold == null)
            {
                WoodSprites.Part p = WoodSprites.Parts["hud-tray"];
                MenuUi.Place(_wood.rectTransform, -p.L, -p.T, w + p.L + p.R, h + p.T + p.B);
                return;
            }
            BoldLook.FitBox(_bold, w, h, x);
            if (chip < 0f || chip == _bold.Chip) return;
            _bold.Chip = chip;
            _bold.SetVerticesDirty();
        }

        /// <summary>Danger: an orange ring in place of the light top edge.</summary>
        public void Alarm(bool on)
        {
            if (_bold == null) WoodSprites.Set(_wood, on ? "hud-tray-hot" : "hud-tray");
            else if (on != _alarm) Ring(on ? 4f : 0f, on ? BoldLook.Danger : _calm.Edge);
            _alarm = on;
        }

        /// <summary>The bots stand still: a ring of ice.</summary>
        public void Ice()
        {
            if (_bold == null) WoodSprites.Set(_wood, "hud-tray-ice");
            else Ring(3f, DemoHudLook.Ice);
        }

        void Ring(float px, Color c)
        {
            _bold.Frame = px;
            _bold.Paint = _calm.Edged(c);
            _bold.SetVerticesDirty();
        }
    }

    /// <summary>
    /// The hill's two marks: over the hill while it is on screen, else on the screen's edge. Both say HILL, and both are bigger
    /// for the first minute, when a new player has to find it. The edge one takes its place before any other marker.
    /// </summary>
    public sealed class DemoHillMark
    {
        public const string Word = "HILL";
        public const double FirstSeconds = 60;
        public const float Big = 1.6f, Later = 1.2f;
        /// <summary>Half of its box at size 1: the arrow reaches beyond the disc on every side, and never out of the box.</summary>
        public static readonly Vector2 Half = new Vector2(62f, 72f);

        /// <summary>How much bigger than the other markers it is at this moment of the match: most until he has been there.</summary>
        public static float SizeAt(double matchTime, bool been = true) => matchTime < FirstSeconds || !been ? Big : Later;

        /// <summary>Its colour: whose hill it is, and gold while it is nobody's. Grey was taken for a part of the box beside it.</summary>
        public static Color Strong(HillState h) => h == HillState.Azure ? CMTokens.Team(CriticalMass.Sim.Config.TeamId.Azure) : h == HillState.Crimson ? CMTokens.Team(CriticalMass.Sim.Config.TeamId.Crimson) : Gold;
        static readonly Color Gold = CMTokens.ParseHex("#F2A20C");

        /// <summary>Nearer than this to the middle of the hill (u) the painted floor says it, and the mark over it is put away.</summary>
        public const double NearU = 14;

        /// <summary>The mark over the hill is drawn: the hill is not right here, and the mark would stand on nobody (pure; tests).</summary>
        public static bool Over(double distance, bool coversSomebody) => distance > NearU && !coversSomebody;

        /// <summary>The mark's box at this place would touch somebody's body: feet and head are where he stands on the screen, wide half his
        /// width there. All in one unit (pure; tests).</summary>
        public static bool Covers(Rect mark, Vector2 feet, Vector2 head, float wide) =>
            mark.Overlaps(Rect.MinMaxRect(Mathf.Min(feet.x, head.x) - wide, Mathf.Min(feet.y, head.y), Mathf.Max(feet.x, head.x) + wide, Mathf.Max(feet.y, head.y)));

        /// <summary>Does the mark stand on the hatched kaiju or on a living fighter? mark is in pixels from the bottom left.</summary>
        public static bool OnSomebody(World w, UnityEngine.Camera cam, Rect mark, double alpha)
        {
            if (w.Match.Hatched && w.Kaiju.State != KaijuState.Egg)
            {
                float r = (float)w.Config.Kaiju.Radius * KaijuCover.Wide;
                if (On(cam, mark, KaijuFoot(w, alpha), KaijuHigh(w) + 1f, r)) return true;
            }
            for (int i = 0; i < w.ActorCount; i++)
                if (w.Actors[i].Alive && On(cam, mark, CriticalMass.Runtime.Hud.Player.PxProject.Actor(w, i, alpha, 0f), BodyHigh, BodyWide)) return true;
            return false;
        }

        static bool On(UnityEngine.Camera cam, Rect mark, Vector3 foot, float high, float radius)
        {
            Vector3 a = cam.WorldToScreenPoint(foot), b = cam.WorldToScreenPoint(foot + Vector3.up * high), c = cam.WorldToScreenPoint(foot + cam.transform.right * radius);
            return a.z > 0.1f && b.z > 0.1f && Covers(mark, a, b, Mathf.Abs(c.x - a.x));
        }

        /// <summary>How high and how wide (half) a fighter is for the marks (u).</summary>
        public const float BodyHigh = 2.1f, BodyWide = 0.6f;

        /// <summary>Where his body stands on the screen, in px: from under his feet to the top of his head. flat = how much of the ground's depth the camera sees
        /// (0 = level, 1 = straight down). Pure.</summary>
        public static Rect BodyBox(Vector2 feet, Vector2 head, float wide, float flat)
        {
            float deep = wide * Mathf.Clamp01(Mathf.Abs(flat));
            return Rect.MinMaxRect(Mathf.Min(feet.x, head.x) - wide, Mathf.Min(feet.y, head.y) - deep, Mathf.Max(feet.x, head.x) + wide, Mathf.Max(feet.y, head.y) + deep);
        }

        /// <summary>My own body on the screen, for the marks at the edge: none when it is not drawn (out of his own eyes) or not before the camera.</summary>
        public static Rect MyBody(World w, UnityEngine.Camera cam, int me, double alpha)
        {
            if (me < 0 || me >= w.ActorCount || CriticalMass.Runtime.Camera.GroundView.ActiveView == CriticalMass.Runtime.Camera.CameraView.FirstPerson) return HudEdgeMarkers.Nowhere;
            Vector3 foot = CriticalMass.Runtime.Hud.Player.PxProject.Actor(w, me, alpha, 0f);
            Vector3 a = cam.WorldToScreenPoint(foot), b = cam.WorldToScreenPoint(foot + Vector3.up * BodyHigh), c = cam.WorldToScreenPoint(foot + cam.transform.right * BodyWide);
            return a.z > 0.1f && b.z > 0.1f ? BodyBox(a, b, Mathf.Abs(c.x - a.x), cam.transform.forward.y) : HudEdgeMarkers.Nowhere;
        }

        /// <summary>Head and chest of the kaiju begin at this share of its height.</summary>
        public const float ChestFrom = 0.45f;

        static float KaijuHigh(World w) => CriticalMass.Runtime.View.KaijuMoments.DrawnHeight > 0f ? CriticalMass.Runtime.View.KaijuMoments.DrawnHeight : (float)w.Config.Render.KaijuHeight;

        /// <summary>Under the kaiju that is drawn: on its way from the egg the rules have it somewhere else.</summary>
        static Vector3 KaijuFoot(World w, double alpha)
        {
            bool away = CriticalMass.Runtime.View.Demo.HatchWalk.Shown(w, alpha, out double x, out double z);
            return SimSpace.ToWorld(x, away ? CriticalMass.Runtime.View.Demo.HatchWalk.ShownHeight : GroundHeight.At(w.Map, x, z), z);
        }

        /// <summary>The hatched kaiju on the screen, as large as it is drawn now, and its head and chest alone; Nowhere when there is none before the camera.</summary>
        public static Rect KaijuBody(World w, UnityEngine.Camera cam, double alpha, out Rect face)
        {
            face = HudEdgeMarkers.Nowhere;
            if (!w.Match.Hatched || w.Kaiju.State == KaijuState.Egg) return face;
            float high = KaijuHigh(w), half = (float)w.Config.Kaiju.Radius * KaijuCover.Wide * Mathf.Clamp(high / (float)w.Config.Render.KaijuHeight, 0.3f, 1.2f);
            Vector3 foot = KaijuFoot(w, alpha), a = cam.WorldToScreenPoint(foot), m = cam.WorldToScreenPoint(foot + Vector3.up * (high * ChestFrom)),
                b = cam.WorldToScreenPoint(foot + Vector3.up * high), c = cam.WorldToScreenPoint(foot + cam.transform.right * half);
            if (a.z <= 0.1f || b.z <= 0.1f) return face;
            float wide = Mathf.Abs(c.x - a.x), flat = cam.transform.forward.y;
            face = BodyBox(m, b, wide, flat);
            return BodyBox(a, b, wide, flat);
        }

        readonly RectTransform _edge, _disc, _crown, _pivot, _arrow, _over, _overDisc, _overCrown;
        readonly Text _name, _far, _overName;
        float _size;
        bool _under;
        readonly VectorShape _discLook, _arrowLook;

        /// <summary>Turns the arrow outwards and paints the mark for who holds the hill. An arrow that points down has the words over it, not under it.</summary>
        public void Point(float degrees, HillState hill)
        {
            _pivot.localRotation = Quaternion.Euler(0f, 0f, degrees);
            float down = -Mathf.Sin(degrees * Mathf.Deg2Rad);
            bool under = down > (_under ? 0.2f : 0.35f);
            if (under != _under) { _under = under; float f = _size; _size = 0f; Size(f); }
            Color c = Strong(hill);
            _discLook.SetFill(c);
            _arrowLook.SetFill(c);
        }

        /// <summary>edge = the pointer on the screen's edge, over = the mark above the hill, as GameHud builds them.</summary>
        public DemoHillMark(RectTransform edge, RectTransform over)
        {
            _edge = edge;
            _disc = (RectTransform)edge.Find("Icon");
            _crown = (RectTransform)_disc.Find("Crown");
            _pivot = (RectTransform)edge.Find("Arrow Pivot");
            _arrow = (RectTransform)_pivot.Find("Arrow");
            _discLook = _disc.GetComponent<VectorShape>();
            _arrowLook = _arrow.GetComponent<VectorShape>();
            _arrowLook.RimPx = 2.5f;
            _arrowLook.OutlineColor = DemoHudLook.Ink;
            _arrowLook.OutlinePx = 4f;
            _discLook.RimPx = 4f;
            _far = edge.Find("Distance").GetComponent<Text>();
            DemoHudUi.AsDistance(_far);
            _name = DemoHudUi.MarkName(edge, Word);
            _over = over;
            _overDisc = (RectTransform)over.Find("Medallion");
            _overCrown = (RectTransform)_overDisc.Find("Crown");
            over.Find("Word").gameObject.SetActive(false);
            _overName = DemoHudUi.Words(over, "Name", CMTokens.Ui, DemoHudUi.DistancePx, DemoHudLook.Cream, TextAnchor.MiddleCenter, 60f, 70f, 110f, Word, 2.2f);
            Size(1f);
        }

        /// <summary>The mark over the hill would be written through the kaiju's line: that one goes first (pure).</summary>
        public static bool UnderLine(Rect mark, Rect line) => line.width > 0f && mark.Overlaps(line);

        /// <summary>Lays both marks out f times as big; nothing happens while f stays the same.</summary>
        public void Size(float f)
        {
            if (f == _size) return;
            _size = f;
            _edge.sizeDelta = 2f * f * Half;
            float mid = _under ? 82f : 62f;
            MenuUi.Place(_disc, 32f * f, (mid - 30f) * f, 60f * f, 60f * f);
            MenuUi.Place(_crown, 8f * f, 8f * f, 44f * f, 44f * f);
            MenuUi.Place(_pivot, 62f * f, mid * f, 0f, 0f);
            _arrow.sizeDelta = new Vector2(30f * f, 34f * f);
            _arrow.anchoredPosition = new Vector2(45f * f, 0f);
            DemoHudUi.AtMark(_name, f, _under ? 14f : 105f, 124f, 62f);
            DemoHudUi.AtMark(_far, f, _under ? 38f : 129f, 124f, 62f);
            _over.sizeDelta = new Vector2(120f * f, 76f * f);
            MenuUi.Place(_overDisc, 38f * f, 0f, 44f * f, 44f * f);
            MenuUi.Place(_overCrown, 4f * f, 4f * f, 36f * f, 36f * f);
            DemoHudUi.At(_overName, CMTokens.Ui, Mathf.RoundToInt(DemoHudUi.DistancePx * f), 60f * f, 70f * f, 110f * f);
        }
    }

    /// <summary>
    /// A bar whose filled part keeps its shape at any length: round for friends, slanted for the other team. It is drawn again
    /// only when the filled part grows or shrinks by a whole pixel.
    /// </summary>
    public sealed class DemoBar
    {
        public readonly RectTransform Rt;
        public readonly VectorShape Back, Lost, Fill, Shine;
        float _w, _h, _edge;
        int _fillPx = -1, _lostPx = -1;

        /// <summary>x, y, w, h: the bar without its dark edge.</summary>
        public DemoBar(Transform p, string name, float x, float y, float w, float h, Color c, float edge, ShapeKind kind = ShapeKind.RoundRect, bool lost = false, bool shine = false)
        {
            Rt = MenuUi.Rt(p, name);
            MenuUi.Place(Rt, x, y, w, h);
            Back = DemoHudUi.Shape(Rt, "Back", kind, 0f, 0f, 1f, 1f, DemoHudLook.BarBack, -1f, edge);
            if (lost) Lost = DemoHudUi.Shape(Rt, "Lost", kind, 0f, 0f, 1f, 1f, Color.white);
            Fill = DemoHudUi.Shape(Rt, "Fill", kind, 0f, 0f, 1f, 1f, c);
            if (shine)
            {
                Shine = DemoHudUi.Shape(Fill.transform, "Shine", ShapeKind.RoundRect, 0f, 0f, 1f, 1f, Color.white);
                RectTransform r = Shine.rectTransform;
                r.anchorMin = Vector2.zero;
                r.anchorMax = Vector2.one;
            }
            Size(w, h, edge);
        }

        public void Size(float w, float h, float edge)
        {
            if (w == _w && h == _h && edge == _edge) return;
            _w = w; _h = h; _edge = edge;
            Rt.sizeDelta = new Vector2(w, h);
            MenuUi.Place(Back.rectTransform, -edge, -edge, w + 2f * edge, h + 2f * edge);
            Left(Fill.rectTransform);
            if (Lost != null) Left(Lost.rectTransform);
            if (Shine != null)
            {
                Shine.rectTransform.offsetMin = new Vector2(h * 0.5f, h * 0.64f);
                Shine.rectTransform.offsetMax = new Vector2(-h * 0.5f, -h * 0.16f);
            }
            int f = _fillPx, l = _lostPx;
            _fillPx = _lostPx = -1;
            if (f >= 0) Set(f / w);
            if (l >= 0) SetLost(l / w);
        }

        void Left(RectTransform rt)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(_w, _h);
        }

        public void Kind(ShapeKind k)
        {
            if (Fill.Kind == k) return;
            Fill.Kind = Back.Kind = k;
            Fill.SetVerticesDirty();
            Back.SetVerticesDirty();
            if (Lost == null) return;
            Lost.Kind = k;
            Lost.SetVerticesDirty();
        }

        public void Set(float v) => Length(Fill.rectTransform, v, ref _fillPx);

        public void SetLost(float v)
        {
            if (Lost != null) Length(Lost.rectTransform, v, ref _lostPx);
        }

        void Length(RectTransform rt, float v, ref int px)
        {
            int n = v <= 0f ? 0 : Mathf.Max(1, Mathf.RoundToInt(Mathf.Clamp01(v) * _w));
            if (n == px) return;
            px = n;
            if (rt.gameObject.activeSelf != n > 0) rt.gameObject.SetActive(n > 0);
            if (n > 0) rt.sizeDelta = new Vector2(Mathf.Max(n, _h * 0.6f), _h);
        }
    }

    /// <summary>One key or button as the match screen draws it: a paper key cap, a mouse with the button filled in, or the pad's own glyph.</summary>
    public sealed class DemoKey
    {
        public readonly RectTransform Rt;
        readonly Image _cap, _mouse;
        /// <summary>The bold look draws the cap and the mouse; they need no picture.</summary>
        readonly InputGlyphGraphic _drawn;
        readonly Text _letter;
        readonly InputGlyphView _other;
        readonly float _k, _room;
        GlyphSpec _spec;
        bool _set;
        /// <summary>The words of the key ("Right click"), for tests and logs.</summary>
        public string Words => _spec.Words;
        public float Width { get; private set; }

        /// <summary>k = 1 is the prompt's size (a 33 px cap); room makes a cap with a word on it that much wider.</summary>
        public DemoKey(Transform p, string name, float k = 1f, float room = 0f)
        {
            _k = k;
            _room = room;
            Rt = MenuUi.Rt(p, name);
            MenuUi.Place(Rt, 0f, 0f, 33f * k, 33f * k);
            bool bold = DemoHudLook.Bold;
            if (bold)
            {
                _drawn = MenuUi.Rt(Rt, "Cap").gameObject.AddComponent<InputGlyphGraphic>();
                _drawn.raycastTarget = false;
                _drawn.Bold = true;
            }
            else
            {
                _cap = WoodSprites.Put(Rt, "Cap", "hud-key", 0f, 0f, 33f * k, 33f * k);
                _mouse = WoodSprites.Put(Rt, "Mouse", "hud-mouse-l", 0f, -3f * k, 28f * k, 39f * k);
            }
            _letter = DemoHudUi.Words(Rt, "Letter", CMTokens.Ui, Mathf.RoundToInt(22f * k), bold ? BoldLook.OnGold : DemoHudLook.Dark, TextAnchor.MiddleCenter, 16.5f * k, 23.5f * k, 33f * k, "", 0f);
            _other = InputGlyphView.Make(Rt, "Glyph", 34f * k);
            if (!bold) return;
            _other.Graphic.Bold = true;
            _other.Cap.color = BoldLook.OnGold;
        }

        /// <summary>A key that has nothing to print, but has a name, prints its name: a cap is never empty. Pure.</summary>
        public static GlyphSpec NeverEmpty(GlyphSpec s) =>
            (s.IsEmpty || (s.Kind == GlyphKind.Key && string.IsNullOrEmpty(s.Cap) && s.Mark == GlyphMark.None)) && !string.IsNullOrEmpty(s.Words) && s.Words != GlyphSpec.Empty.Words
                ? new GlyphSpec(GlyphKind.Key, GlyphMark.None, s.Words, s.Words, s.Face) : s;

        public void Set(GlyphSpec s)
        {
            s = NeverEmpty(s);
            if (_set && s.Equals(_spec)) return;
            _set = true;
            _spec = s;
            bool mouse = s.Kind == GlyphKind.Mouse && (s.Mark == GlyphMark.Left || s.Mark == GlyphMark.Right), key = s.Kind == GlyphKind.Key && !string.IsNullOrEmpty(s.Cap);
            DemoHudUi.Show(_cap, key);
            DemoHudUi.Show(_letter, key);
            DemoHudUi.Show(_mouse, mouse);
            DemoHudUi.Show(_other, !mouse && !key && !s.IsEmpty);
            if (_drawn != null)
            {
                DemoHudUi.Show(_drawn, mouse || key);
                if (mouse) MenuUi.Place(_drawn.rectTransform, -4f * _k, -7f * _k, 36f * _k, 47f * _k);
                if (mouse || key) _drawn.Set(s.Kind, s.Mark, BoldLook.Cream);
            }
            if (mouse)
            {
                if (_mouse != null) WoodSprites.Set(_mouse, s.Mark == GlyphMark.Left ? "hud-mouse-l" : "hud-mouse-r");
                Width = 28f * _k;
            }
            else if (key)
            {
                Width = (33f + Mathf.Max(0, s.Cap.Length - 1) * 13.6f + (s.Cap.Length > 1 ? _room : 0f)) * _k;
                if (_drawn != null) MenuUi.Place(_drawn.rectTransform, -3f, -3f, Width + 6f, 33f * _k + 9f);
                else
                {
                    WoodSprites.Part p = WoodSprites.Parts["hud-key"];
                    MenuUi.Place(_cap.rectTransform, -p.L, -p.T, Width + p.L + p.R, 33f * _k + p.T + p.B);
                }
                DemoHudUi.At(_letter, CMTokens.Ui, Mathf.RoundToInt(22f * _k), Width * 0.5f, 23.5f * _k, Width - 4f);
                HudText.Set(_letter, s.Cap);
            }
            else Width = s.IsEmpty ? 0f : _other.Set(s);
        }

        public void At(float x, float y) => MenuUi.Place(Rt, x, y, Mathf.Max(1f, Width), 33f * _k);
    }

    /// <summary>The wait behind the dig key, which has no place of its own on the player's card: the Demolitionist's TNT, and the Healer's cleansing at
    /// the egg. The other classes dig and build without one. Pure.</summary>
    public static class DigKeyWait
    {
        /// <summary>Seconds until the key works again, as WhyNot answers a press; 0 = now, or no wait at all.</summary>
        public static float Seconds(World w, int me)
        {
            if (w == null || me < 0 || me >= w.ActorCount || !w.Actors[me].Alive) return 0f;
            ClassId cls = w.Actors[me].Cls;
            int ticks = cls == ClassId.Demolitions ? Demolitions.TntWaitTicks(w, me) : cls == ClassId.Healer ? Healer.PurifyWaitTicks(w, me) : 0;
            return (float)MatchSpeed.ToReal(ticks / (double)w.Config.SimHz);
        }

        /// <summary>The bomb; cleansing has no picture of its own and wears the class's.</summary>
        public static string Icon(ClassId cls, int team) => cls == ClassId.Demolitions ? UiIcons.Attack[(int)cls, team] : UiIcons.ClassBadge[(int)cls, team];
    }

    /// <summary>
    /// What the game's helpers would like the one prompt to say this frame. The match screen picks one and draws it
    /// (DemoHudView.Prompt); a helper that stops asking is forgotten on the next frame.
    /// </summary>
    public static class DemoPrompts
    {
        public struct Ask
        {
            public string Action, Words;
            public bool Hold;
            public int Count;
            public float Progress;
            internal int Frame;
            public bool Fresh => Words != null && Frame >= Time.frameCount - 1;
        }

        /// <summary>At a station, a bridge, a friend to hand food to, or gathering.</summary>
        public static Ask Station;
        /// <summary>The ground, wall or block in front of the player that the class can work on right now.</summary>
        public static Ask Ground;

        public static void AskStation(string action, string words, float progress) =>
            Station = new Ask { Action = action, Words = words, Count = -1, Progress = progress, Frame = Time.frameCount };

        public static void AskGround(string action, string words, bool hold, int count) =>
            Ground = new Ask { Action = action, Words = words, Hold = hold, Count = count, Progress = -1f, Frame = Time.frameCount };

        public static void Clear() { Station = default; Ground = default; }
    }
}
