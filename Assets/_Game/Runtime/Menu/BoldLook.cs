using System.Collections.Generic;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Sim.Config;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menu
{
    /// <summary>
    /// The bold menus: navy to read and press, gold for the main button and for what is chosen, teal and crimson only for the
    /// teams. Every part is a <see cref="BoldShape"/>. The pictures (the hill, the fighters, the kaiju) and the title
    /// typeface are written by tools/art/menu_bold/export.py. Screens open it with MenuLook.BeginMenu; MenuLook.WoodMenus is
    /// the one switch back to the wood.
    /// </summary>
    public static class BoldLook
    {
        // ---- colours (the approved pictures)
        public static readonly BoldPaint Navy = new BoldPaint("#16294B", "#1D3459", "#5B7FB5", "#0A1630");
        public static readonly BoldPaint Pointed = new BoldPaint("#24477D", "#2D558F", "#9CC0F0", "#0A1630");
        public static readonly BoldPaint Pressed = new BoldPaint("#101F3B", "#142646", "#3B5682", "#0A1630");
        public static readonly BoldPaint Gold = new BoldPaint("#FFC22E", "#FFCE4F", "#FFF0B4", "#B56A10");
        public static readonly BoldPaint GoldPointed = new BoldPaint("#FFD45C", "#FFE088", "#FFFBE6", "#B56A10");
        public static readonly BoldPaint GoldPressed = new BoldPaint("#EFAA1C", "#F5B734", "#FFD667", "#B56A10");
        public static readonly BoldPaint NotReady = new BoldPaint("#4A5870", "#526079", "#73819A", "#333F54");
        public static readonly BoldPaint Azure = new BoldPaint("#0F6F85", "#1C8FA6", "#7FE0F0", "#083F4D");
        public static readonly BoldPaint Crimson = new BoldPaint("#BE303C", "#D9505A", "#FFB1AC", "#6B1822");

        // the match, the demo controls and the knocked-out page
        public static readonly BoldPaint Straight = new BoldPaint("#0F1D38", "#0F1D38", "#5B7FB5", "#0A1630");
        public static readonly BoldPaint Hollow = new BoldPaint("#08101F", "#08101F", "#08101F", "#0A1630");

        public static readonly Color Ink = CMTokens.ParseHex("#0B1428");
        public static readonly Color Cream = CMTokens.ParseHex("#FFF8EA");
        public static readonly Color Heading = CMTokens.ParseHex("#FFDD74");
        /// <summary>Letters on gold.</summary>
        public static readonly Color OnGold = CMTokens.ParseHex("#14233F");
        public static readonly Color Resting = CMTokens.ParseHex("#E3E8F0");
        /// <summary>Danger, and nothing else.</summary>
        public static readonly Color Danger = CMTokens.ParseHex("#FF8A3D");
        /// <summary>A quiet line on navy.</summary>
        public static readonly Color Soft = CMTokens.ParseHex("#C9D6EC");
        public static readonly Color GroundShade = new Color(0.106f, 0.141f, 0.251f, 0.5f);

        // ---- parts

        /// <summary>A plate at (x, y) from the parent's top left; it never catches the mouse.</summary>
        public static BoldShape Plate(Transform parent, string name, BoldPaint paint, float x, float y, float w, float h, float side = 0f, float chip = 22f, float ink = 5f)
        {
            RectTransform rt = MenuUi.Rt(parent, name);
            MenuUi.Place(rt, x, y, w, h);
            BoldShape s = rt.gameObject.AddComponent<BoldShape>();
            s.raycastTarget = false;
            s.Paint = paint;
            s.Side = side;
            s.Chip = chip;
            s.Ink = ink;
            return s;
        }

        /// <summary>The lean of a box of the match (4 degrees): calmer than the menus, because a fight goes on beside it.</summary>
        public const float MatchLean = 0.0699f;

        /// <summary>A flat plate of a match screen: no side, no lighter cut, no shadow.</summary>
        public static BoldShape Flat(Transform parent, string name, BoldPaint paint, float x, float y, float w, float h, float chip = 0f, float ink = 3f, float edge = 3f, float lean = MatchLean)
        {
            BoldShape s = Plate(parent, name, paint, x, y, w, h, 0f, chip, ink);
            s.Slope = lean;
            s.Shadow = s.Facet = false;
            s.Edge = edge > 0f;
            s.EdgePx = edge;
            return s;
        }

        /// <summary>The box behind a group of the match: its ink ends 7 px outside the group's rect, as the wooden rim did.</summary>
        public static BoldShape Box(Transform parent, string name, float w, float h, float chip, float alpha = 0.92f, float x = 0f, float y = 0f)
        {
            BoldShape s = Flat(parent, name, alpha < 1f ? Navy.Clear(alpha) : Navy, 0f, 0f, 1f, 1f, chip, 4f);
            FitBox(s, w, h, x, y);
            return s;
        }

        /// <summary>The face is the rect grown by 3 px, narrowed so that its leaning ends stay inside.</summary>
        public static void FitBox(BoldShape s, float w, float h, float x = 0f, float y = 0f)
        {
            float high = h + 6f, d = BoldShape.Out(high, s.Slope);
            MenuUi.Place(s.rectTransform, x - 3f + d, y - 3f, w + 6f - 2f * d, high);
        }

        /// <summary>The soft shadow a figure stands on.</summary>
        public static BoldShape Ground(Transform parent, string name, float cx, float cy, float w, float h)
        {
            BoldShape s = Plate(parent, name, Navy, cx - w * 0.5f, cy - h * 0.5f, w, h);
            s.Ground = true;
            return s;
        }

        /// <summary>The bold part that stands for a painted one, or null for the timber and rope this look leaves out.</summary>
        public static BoldShape Put(Transform parent, string name, string part, float x, float y, float w, float h)
        {
            if (part != "paper" && part != "panel" && part != "slab" && !part.StartsWith("board") && !part.StartsWith("wood")) return null;
            BoldShape s = Plate(parent, name, Navy, x, y, w, h, 0f, h > 90f ? 28f : 22f);
            if (MenuLook.InMatch)
            {
                s.Shadow = false;
                s.Slope = h > 200f ? 0f : MatchLean;   // a tall leaning board beside a fight is all edge
            }
            Contain(s, x, y, w, h);
            return s;
        }

        /// <summary>Makes a tall plate so wide that what was laid out for a straight box still sits on it.</summary>
        public static void Contain(BoldShape s, float x, float y, float w, float h)
        {
            float more = h > 200f ? BoldShape.Out(h, s.Slope) : 0f;
            MenuUi.Place(s.rectTransform, x - more, y, w + 2f * more, h);
        }

        /// <summary>A page's title on a bar that comes in from the left edge of the screen, however wide it is.</summary>
        public static Text Title(Transform parent, string words, out BoldShape bar)
        {
            const float Far = 2400f;
            bar = Plate(parent, "Title Bar", Navy, -Far, 30f, Far + 740f, 104f, 0f, 30f);
            Text t = MenuUi.Label(parent, "Title", CMTokens.Display, 82, MenuLook.Cream, TextAnchor.MiddleLeft, 62f, 30f, 900f, 104f, words);
            FitTitle(t, bar);
            return t;
        }

        /// <summary>The bar ends a little after the title's last letter.</summary>
        public static void FitTitle(Text t, BoldShape bar)
        {
            if (bar == null) return;
            RectTransform rt = bar.rectTransform;
            float left = rt.anchoredPosition.x - rt.sizeDelta.x * 0.5f, end = 62f + Mathf.Min(900f, TextFit.WidthOf(t, MenuWords.Sentence(t.text), t.fontSize)) + 64f;   // as it will be shown, not in capitals
            MenuUi.Place(rt, left, -rt.anchoredPosition.y - rt.sizeDelta.y * 0.5f, end - left, rt.sizeDelta.y);
        }

        /// <summary>A bar along the bottom of the screen for the line of key hints; it goes on under the edge of a taller screen.</summary>
        public static BoldShape Footer(Transform parent, float y = 1022f) => Plate(parent, "Footer Bar", Navy, -2400f, y, 6720f, 460f, 0f, 0f);

        /// <summary>Sets a line of a tall leaning panel (h high) sideways, so its margin follows the panel's edge.</summary>
        public static void Follow(RectTransform line, float h)
        {
            Vector2 at = line.anchoredPosition;
            line.anchoredPosition = new Vector2(at.x + 8f + (h * 0.5f + at.y) * BoldShape.Lean, at.y);
        }

        // ---- pictures

        static readonly string[] Slug = { "warrior", "farmer", "miner", "demolitions", "builder", "healer" };
        public static string Figure(ClassId c) => "bold-figure-" + Slug[(int)c];
        /// <summary>The fighter in a team's cloth. The new pictures have a crimson one of everybody; today's have one of the Miner,
        /// with red crystals, because blue ones are the other team's.</summary>
        public static string Figure(ClassId c, TeamId t) => t == TeamId.Crimson && (NewMenuPictures.On || c == ClassId.Miner) ? Figure(c) + "-crimson" : Figure(c);
        public static Texture2D Load(string file) => Resources.Load<Texture2D>(NewMenuPictures.Path(WoodSprites.Folder, file));
        /// <summary>Where each fighter's head is in that same picture (BoldFace.Part). The picture is the only file a class has:
        /// a new one goes in under the same name. docs/demo/MENU-STILLS.md says its size, crop and light.</summary>
        static readonly Vector3[] Head =
        {
            new Vector3(0.56f, 0.2f, 0.37f), new Vector3(0.61f, 0.195f, 0.37f), new Vector3(0.64f, 0.215f, 0.42f),
            new Vector3(0.57f, 0.195f, 0.37f), new Vector3(0.535f, 0.205f, 0.36f), new Vector3(0.48f, 0.18f, 0.35f),
        };
        /// <summary>The same for the new pictures (NewMenuPictures); a crimson one is cut like its azure one.</summary>
        static readonly Vector3[] NewHead =
        {
            new Vector3(0.545f, 0.19f, 0.37f), new Vector3(0.53f, 0.19f, 0.37f), new Vector3(0.63f, 0.215f, 0.42f),
            new Vector3(0.61f, 0.195f, 0.37f), new Vector3(0.555f, 0.185f, 0.36f), new Vector3(0.475f, 0.2f, 0.4f),
        };
        public static Vector3 HeadOf(ClassId c) => (NewMenuPictures.On ? NewHead : Head)[(int)c];
        public const string Kaiju = "bold-kaiju", KaijuLime = "bold-kaiju-lime", Hatchling = "bold-hatchling", HatchlingWild = "bold-hatchling-wild", HatchlingLime = "bold-hatchling-lime", HatchlingCrimson = "bold-hatchling-crimson", Hill = "bg-hill", SoftHill = "bg-hill-soft";

        /// <summary>The baby on the results page; a wild one is purple and frightened with KaijuLook.FrightenedBaby. With
        /// KaijuLook.LimeWhenNobodys the one cyan crystal is Azure's alone: lime on nobody's, red on Crimson's, as in the match.</summary>
        public static string HatchlingFor(CriticalMass.Sim.Core.KaijuState state) =>
            state == CriticalMass.Sim.Core.KaijuState.Berserk && CriticalMass.Runtime.View.Art.KaijuLook.Fear ? HatchlingWild
            : CriticalMass.Runtime.View.Art.KaijuLook.IsLime(state) ? HatchlingLime
            : state == CriticalMass.Sim.Core.KaijuState.Crimson && CriticalMass.Runtime.View.Art.KaijuLook.Lime ? HatchlingCrimson : Hatchling;

        /// <summary>The kaiju of the main menu is on nobody's side.</summary>
        public static string MenuKaiju => CriticalMass.Runtime.View.Art.KaijuLook.Lime ? KaijuLime : Kaiju;

        /// <summary>Every picture of the look (tests).</summary>
        public static IEnumerable<string> Pictures()
        {
            yield return Hill;
            yield return SoftHill;
            yield return Kaiju;
            yield return KaijuLime;
            yield return Hatchling;
            yield return HatchlingWild;
            yield return HatchlingLime;
            yield return HatchlingCrimson;
            for (int i = 0; i < Slug.Length; i++) yield return Figure((ClassId)i);
            yield return Figure(ClassId.Miner, TeamId.Crimson);
        }

        /// <summary>A picture standing on a floor line: cx is its middle, floor its lower edge, h its height.</summary>
        public static RawImage Stand(Transform parent, string name, string file, float cx, float floor, float h)
        {
            RawImage i = MenuUi.Rt(parent, name).gameObject.AddComponent<RawImage>();
            i.raycastTarget = false;
            i.texture = Load(file);
            i.enabled = i.texture != null;
            StandAt(i, cx, floor, h);
            return i;
        }

        /// <summary>The kaiju behind the Warrior, where the main menu has them (also while the game loads).</summary>
        public static void Heroes(RectTransform space)
        {
            Ground(space, "Kaiju Ground", 1610f, 868f, 640f, 64f);
            Stand(space, "Kaiju", MenuKaiju, 1635f, 882f, 790f);
            Ground(space, "Warrior Ground", 1130f, 948f, 620f, 56f);
            Stand(space, "Warrior", Figure(ClassId.Warrior), 1138f, 952f, 900f);
        }

        /// <summary>Puts another picture on the same floor line.</summary>
        public static void Swap(RawImage i, string file, float cx, float floor, float h)
        {
            i.texture = Load(file);
            i.enabled = i.texture != null;
            StandAt(i, cx, floor, h);
        }

        /// <summary>Words with nothing behind them but the picture: an ink edge keeps them readable on sky and grass.</summary>
        public static void OnPicture(Text t, float px = 0f)
        {
            TextOutline o = t.GetComponent<TextOutline>();
            if (o == null) o = t.gameObject.AddComponent<TextOutline>();
            o.OutlineColor = Ink;
            o.Radius = px > 0f ? px : Mathf.Max(3f, t.fontSize * 0.14f);
        }

        public static void StandAt(RawImage i, float cx, float floor, float h)
        {
            float w = i.texture != null ? h * i.texture.width / i.texture.height : h;
            MenuUi.Place(i.rectTransform, cx - w * 0.5f, floor - h, w, h);
        }

        /// <summary>The hill behind a menu, where the wood has a painting of its own for each: sharp on the main menu, the loading
        /// screen and the results, soft and small behind everything with a lot to read.</summary>
        public static RawImage Backdrop(Transform canvasRoot, string name)
        {
            RectTransform rt = MenuUi.Rt(canvasRoot, "Backdrop " + name);
            MenuUi.Stretch(rt);
            RawImage i = rt.gameObject.AddComponent<RawImage>();
            bool sharp = name == "bg-main" || name == "bg-results";
            i.texture = Resources.Load<Texture2D>(WoodSprites.Folder + (sharp ? Hill : SoftHill));
            i.color = i.texture == null ? Ink : name == "bg-results" ? new Color(0.89f, 0.9f, 0.92f, 1f) : name == "bg-wall" ? new Color(0.62f, 0.7f, 0.84f, 1f) : Color.white;
            i.raycastTarget = true;
            HillView v = rt.gameObject.AddComponent<HillView>();
            v.Look = name == "bg-main" ? new Vector3(0.19f, 0f, 1f) : name == "bg-results" ? new Vector3(0.67f, 0f, 1f) : new Vector3(0.41f, 1f, 1.1f);
            v.Fit();
            return i;
        }
    }

    /// <summary>Shows the part of the hill a screen looks at, whatever the shape of the window: never stretched, never an empty edge.</summary>
    public sealed class HillView : UIBehaviour
    {
        /// <summary>Where the window sits in the picture (0 = left or top, 1 = right or bottom) and how much closer it is.</summary>
        public Vector3 Look = new Vector3(0.5f, 0.5f, 1f);

        protected override void OnRectTransformDimensionsChange() => Fit();

        public void Fit()
        {
            RawImage i = GetComponent<RawImage>();
            if (i == null || i.texture == null) return;
            Rect r = i.rectTransform.rect;
            if (r.width < 1f || r.height < 1f) return;
            i.uvRect = Part(r.width / r.height, i.texture.width / (float)i.texture.height, Look);
        }

        /// <summary>The part of a picture of shape <paramref name="picture"/> that fills a window of shape <paramref name="window"/> (pure).</summary>
        public static Rect Part(float window, float picture, Vector3 look)
        {
            float w = Mathf.Min(1f, window / picture) / look.z, h = Mathf.Min(1f, picture / window) / look.z;
            return new Rect((1f - w) * look.x, (1f - h) * (1f - look.y), w, h);
        }
    }

    /// <summary>
    /// A button of the bold menus. Pointed at: lighter, 4 px up, a gold bar at its left end. Pressed: 9 px down on a thin side,
    /// darker. Reached with the keys or a controller: also a cream ring. Chosen: gold. Not ready: grey-blue. With BoldFocus on:
    /// a cream outline for every device and a little larger in place of bar and ring, and an open tab underlined, not gold.
    /// </summary>
    public sealed class BoldSkin : ButtonSkin
    {
        public const float Lift = 4f, Press = 9f;

        bool _main;
        float _side, _small;
        BoldShape _plate;

        public override bool Gold => _main || (Chosen && !(Tab && BoldFocus.On));
        protected override bool Grows => BoldFocus.On;
        public override float Shift => (_down ? -Press : _on ? Lift : 0f) * _small;
        /// <summary>What is drawn (tests).</summary>
        public BoldShape Plate => _plate;
        /// <summary>The plate shows its lighter cut only while it is gold (the class plates).</summary>
        public bool PlainNavy;

        public static BoldSkin DressBold(RectTransform box, string part)
        {
            BoldSkin s = box.gameObject.AddComponent<BoldSkin>();
            float h = box.rect.height;
            s._main = part != null && (part.StartsWith("gold", System.StringComparison.Ordinal) || part == "sign-play");
            s._small = h >= 66f ? 1f : 0.5f;
            s._side = h >= 130f ? 14f : h >= 96f ? 12f : h >= 66f ? 9f : h >= 40f ? 5f : 3f;
            s._plate = BoldLook.Plate(box, "Plate", BoldLook.Navy, 0f, 0f, box.rect.width, h, s._side, Mathf.Clamp(h * (s._main ? 0.31f : 0.27f), 9f, 40f), h >= 130f ? 6f : h >= 66f ? 5f : 3f);
            s._plate.Shard = part == "sign-play";
            s._plate.Shadow = s._small >= 1f;   // the small ones stand on a navy panel, where it only smears into the next line
            s._plate.transform.SetAsFirstSibling();
            MenuUi.Stretch(s._plate.rectTransform);
            s.Redraw();
            return s;
        }

        protected override void Draw()
        {
            if (_plate == null) return;
            bool gold = Gold;
            _plate.Paint = _off ? BoldLook.NotReady
                : gold ? _down ? BoldLook.GoldPressed : _on ? BoldLook.GoldPointed : BoldLook.Gold
                : _down ? BoldLook.Pressed : _on ? BoldLook.Pointed : BoldLook.Navy;
            _plate.Side = _down ? Mathf.Min(3f, _side) : _side;
            _plate.Facet = gold || !PlainNavy;
            bool look = _plate.Thin = BoldFocus.On;
            _plate.Marked = !look && !gold && !_off && (_on || _down);
            _plate.Under = look && Tab && Chosen && !_off ? 6f : 0f;
            _plate.RingPx = look ? _on ? BoldShape.RingWide : 0f : _on && !_down && !MenuItem.PointerNavigated ? _small >= 1f ? 20f : 11f : 0f;
            _plate.rectTransform.anchoredPosition = new Vector2(0f, Shift);
            _plate.SetVerticesDirty();
        }

        public override void Letter(Text t)
        {
            if (t == null) return;
            t.color = _off ? BoldLook.Resting : Gold ? BoldLook.OnGold : BoldLook.Cream;
            WoodLetters l = t.GetComponent<WoodLetters>();
            if (l != null) l.Paint(false, Color.white, new Vector2(0f, Shift));
        }
    }

    /// <summary>
    /// A button or a tile of a match screen (the demo controls, the knocked-out page). Pointed at: lighter and 2 px up.
    /// Pressed: 3 px down and darker. Reached with the keys or a controller: also a cream ring, which a controller keeps while
    /// it holds the button down (BoldFocus on: the outline of the menus). On now: gold. Resting: grey-blue without an edge. It
    /// is painted ten times a second while the board is open, so it draws only when it looks different.
    /// </summary>
    public sealed class MatchSkin : ButtonSkin
    {
        public const float Lift = 2f, Press = 3f, Lip = 4f;

        static readonly BoldPaint Button = new BoldPaint("#24427A", "#24427A", "#7FA3DA", "#0A1630");
        static readonly BoldPaint ButtonOn = new BoldPaint("#30579D", "#30579D", "#B4D0F5", "#0A1630");
        static readonly BoldPaint ButtonDown = new BoldPaint("#1A315C", "#1A315C", "#4F6FA0", "#0A1630");
        static readonly BoldPaint Rest = new BoldPaint("#2B3852", "#2B3852", "#2B3852", "#0A1630");
        static readonly BoldPaint Tile = new BoldPaint("#5F7193", "#697B9D", "#93A6C8", "#0A1630");
        static readonly BoldPaint TileOn = new BoldPaint("#7286AB", "#7D91B6", "#C3D2EC", "#0A1630");
        static readonly BoldPaint Empty = new BoldPaint("#1C2F52", "#1C2F52", "#4F6FA0", "#0A1630");
        static readonly BoldPaint EmptyOn = new BoldPaint("#2A4474", "#2A4474", "#7FA3DA", "#0A1630");
        static readonly BoldPaint CrimsonOn = new BoldPaint("#D0424E", "#D0424E", "#FFD0CC", "#6B1822");
        public static readonly Color RestLetters = CMTokens.ParseHex("#A9B4C8");
        public static BoldPaint RestPaint => Rest;
        public static BoldPaint ButtonPaint => Button;
        public static BoldPaint TilePaint => Tile;

        /// <summary>No ring for the keys: this board is worked with the mouse only.</summary>
        public bool MouseOnly;
        BoldShape _plate;
        string _part;
        bool _tile;
        int _drawn = -1;

        protected override bool Grows => BoldFocus.On && !MouseOnly;
        public override bool Gold => (Chosen && !(Tab && BoldFocus.On)) || _part.StartsWith("gold", System.StringComparison.Ordinal) || _part == "tile-gold" || _part == "sign-play";
        public override float Shift => _down ? -Press : _on ? Lift : 0f;
        /// <summary>What is drawn (tests).</summary>
        public BoldShape Plate => _plate;

        /// <summary>A button: it leans as in the menus and its slanted ends stay inside the box.</summary>
        public static MatchSkin Dress(RectTransform box, string part)
        {
            float h = box.rect.height, d = BoldShape.Out(h - 4f - Lip) + 2f;
            MatchSkin s = Make(box, part ?? "wood", d, 2f, 2f + Lip, Mathf.Max(9f, h * 0.24f), 3f, BoldShape.Lean);
            s._plate.Side = Lip;
            s.Redraw();
            return s;
        }

        /// <summary>A tile with a picture on it: flat, with room round it for its outline.</summary>
        public static MatchSkin DressTile(RectTransform box, string part, float side, float top, float bottom, float ink, float lean, bool cut = false)
        {
            MatchSkin s = Make(box, part, side, top, bottom, 0f, ink, lean);
            s._tile = true;
            s._plate.Facet = cut;
            s.Redraw();
            return s;
        }

        static MatchSkin Make(RectTransform box, string part, float side, float top, float bottom, float chip, float ink, float lean)
        {
            MatchSkin s = box.gameObject.AddComponent<MatchSkin>();
            s._part = part;
            s._plate = BoldLook.Flat(box, "Plate", Button, 0f, 0f, 1f, 1f, chip, ink, 3f, lean);
            s._plate.transform.SetAsFirstSibling();
            RectTransform rt = s._plate.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(side, bottom);
            rt.offsetMax = new Vector2(-side, -top);
            s._home = rt.anchoredPosition;
            return s;
        }

        Vector2 _home;

        public override void Use(string part)
        {
            if (_part == part) return;
            _part = part;
            Redraw();
        }

        BoldPaint Now()
        {
            if (_off) return Rest;
            if (Gold) return _down ? BoldLook.GoldPressed : _on ? BoldLook.GoldPointed : BoldLook.Gold;
            if (_part == "tile-red") return _on ? CrimsonOn : BoldLook.Crimson;
            if (_part == "tile-dark") return _on ? EmptyOn : Empty;
            if (_tile) return _on ? TileOn : Tile;
            return _down ? ButtonDown : _on ? ButtonOn : Button;
        }

        protected override void Draw()
        {
            if (_plate == null) return;
            bool pad = ControlBindings.ActiveDevice == ControlDevice.Gamepad;
            bool ring = _on && !MouseOnly && (BoldFocus.On || (!MenuItem.PointerNavigated && (!_down || pad)));
            bool wide = pad && _plate.Ink > 4f;   // a thick ink covers most of the 9 px ring: too little of it is left to be seen from a sofa
            int look = (_off ? 1 : 0) | (_on ? 2 : 0) | (_down ? 4 : 0) | (Gold ? 8 : 0) | (ring ? 16 : 0) | (_part == "tile-red" ? 32 : 0) | (_part == "tile-dark" ? 64 : 0) | (ring && wide ? 128 : 0);
            if (look == _drawn) return;
            _drawn = look;
            _plate.Paint = Now();
            _plate.Edge = !_off;
            if (!_tile) _plate.Side = _off ? 0f : _down ? Lip - Press : Lip;
            _plate.Thin = BoldFocus.On;
            _plate.RingPx = !ring ? 0f : BoldFocus.On ? BoldShape.RingWide : wide ? 11f : 9f;
            _plate.rectTransform.anchoredPosition = _home + new Vector2(0f, Shift);
            _plate.SetVerticesDirty();
        }

        public override void Letter(Text t)
        {
            if (t == null) return;
            t.color = _off ? RestLetters : Gold ? BoldLook.OnGold : BoldLook.Cream;
            WoodLetters l = t.GetComponent<WoodLetters>();
            if (l != null) l.Paint(false, Color.white, new Vector2(0f, Shift));
        }
    }
}
