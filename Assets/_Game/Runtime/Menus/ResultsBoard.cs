using System;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>What the demo's one results page says (pure).</summary>
    public static class ResultsWords
    {
        public const string Hill = "The hill", You = "You", Kaiju = "The kaiju", Again = "Play again", Change = "Change class", Home = "Home";

        internal static int Whole(double seconds) => Mathf.RoundToInt((float)Math.Max(0, seconds));

        /// <summary>The same, short, for a narrow part of the hill bar.</summary>
        public static string Short(double s) => NumberCache.Int(Whole(s)) + " sec";

        public static string Seconds(double s) => Whole(s) == 1 ? "1 second" : NumberCache.Int(Whole(s)) + " seconds";

        public static string Title(MatchResult r) => r == MatchResult.Azure ? "Azure wins!" : r == MatchResult.Crimson ? "Crimson wins!" : "It is a draw!";

        /// <summary>By how much, from the two whole numbers under it, so they always add up.</summary>
        public static string HillLine(MatchResult r, double azure, double crimson)
        {
            int a = Whole(azure), c = Whole(crimson);
            if (a == 0 && c == 0) return "Nobody held the hill.";
            if (r != MatchResult.Azure && r != MatchResult.Crimson) return a == c ? "Both teams held it just as long." : "Too close to call.";
            string team = r == MatchResult.Azure ? "Azure" : "Crimson";
            int more = r == MatchResult.Azure ? a - c : c - a;
            return more > 0 ? team + " held it " + Seconds(more) + " longer." : more == 0 ? team + " held it a moment longer." : team + " won the match.";
        }

        public static string YouLine(double hillSeconds) =>
            Whole(hillSeconds) > 0 ? "You held the hill for " + Seconds(hillSeconds) + "." : "You did not hold the hill this time.";

        public static string KaijuLine(KaijuState k) => k == KaijuState.Egg ? "The egg did not hatch." : DemoHudWords.Chose(k) + ".";
    }

    /// <summary>
    /// The demo build's results, all on one page: who won, by how much, what you did, whom the kaiju chose, and three buttons.
    /// Your own fighter stands on the left (<see cref="ResultStage"/>).
    /// </summary>
    public sealed class ResultsBoard
    {
        const float X = 680f, W = 1190f, TextX = 894f;
        /// <summary>The wood stage's picture (its wooden frame is drawn round it).</summary>
        public static readonly Rect Stage = new Rect(66f, 200f, 548f, 812f);
        /// <summary>The bold page's place for your fighter: the feet stand on its lower edge.</summary>
        public static readonly Rect BoldStage = new Rect(-14f, 212f, 692f, 808f);
        public static readonly Rect Bar = new Rect(TextX, 340f, 940f, 50f);

        /// <summary>The bold page's still picture of the fighter: for a class that has no live one yet, and for a draw.</summary>
        public bool ShowStill(ClassId cls)
        {
            if (!_bold) return false;
            StageImage.texture = Resources.Load<Texture2D>(WoodSprites.Folder + BoldLook.Figure(cls));
            StageImage.enabled = StageImage.texture != null;
            BoldLook.StandAt(StageImage, BoldStage.center.x, BoldStage.yMax, cls == ClassId.Warrior ? BoldStage.height : 730f);
            Ground(322f, 540f, 1f);
            return true;
        }

        /// <summary>The live fighter's picture (ResultStage), its axis and ground line where the page wants them; null: nobody yet.
        /// His shield passes in front of the panels; the buttons stay in front of him.</summary>
        public void ShowLive(Texture picture, Rect at)
        {
            StageImage.texture = picture;
            StageImage.enabled = picture != null;
            if (picture == null)
            {
                Ground(0f, 0f, 0f);
                return;
            }
            MenuUi.Place(StageImage.rectTransform, at.x, at.y, at.width, at.height);
            if (_panels != null) StageImage.transform.SetSiblingIndex(_panels.GetSiblingIndex());
        }

        const float GroundW = 540f, GroundH = 48f, GroundY = 1016f;

        /// <summary>The soft shadow under the fighter. It has a canvas of its own, so that moving it leaves the page alone.</summary>
        public void Ground(float middle, float width, float strength)
        {
            if (_ground == null) return;
            bool on = width > 1f && strength > 0.01f;
            if (_ground.gameObject.activeSelf != on) _ground.gameObject.SetActive(on);
            if (!on) return;
            float k = width / GroundW, tall = Mathf.Lerp(0.6f, 1f, strength);
            _ground.rectTransform.localScale = new Vector3(k, tall, 1f);
            _ground.rectTransform.anchoredPosition = new Vector2(middle, -GroundY);
            _ground.canvasRenderer.SetAlpha(strength);
        }

        public readonly Text Title, HillLine, AzureSeconds, CrimsonSeconds, YouLine, KaijuLine;
        public readonly RawImage StageImage;
        public readonly PictureSlot HillPicture, YouPicture, KaijuPicture;
        readonly bool _bold;
        public bool Bold => _bold;
        readonly HudIcon _crest;
        readonly VectorShape _bar;
        readonly RectTransform _cut;
        // the bold page: the winner's colour behind the title and the fighter, and a bar of three leaning pieces
        readonly BoldShape _titleBar, _band, _bandLight;
        readonly RectTransform _share;
        // the shadow under the fighter, and the last panel (a live fighter is drawn right after it)
        readonly BoldShape _ground;
        readonly RectTransform _panels;
        // a team whose part of the bar is too narrow for its words has them on a tag of its colour over the bar
        readonly Component _azureTag, _crimsonTag;
        /// <summary>The least clear bar at each end of a team's words, and the tag's height.</summary>
        public const float Clear = 20f;
        const float TagH = 42f;

        /// <summary>A part of the bar this wide holds words this wide with clear room at both ends (pure).</summary>
        public static bool Holds(float part, float words) => part >= words + 2f * Clear;

        /// <summary>Azure's part of the bar, from the whole numbers that are shown (pure).</summary>
        public static float Share(double azure, double crimson)
        {
            int a = ResultsWords.Whole(azure), c = ResultsWords.Whole(crimson);
            return a + c > 0 ? a / (float)(a + c) : 0.5f;
        }

        static Component Tag(RectTransform p, string name, bool bold, bool azure)
        {
            if (!bold) return DemoHudUi.Shape(p, name, ShapeKind.RoundRect, 0f, 0f, 200f, TagH, azure ? CMTokens.Azure.Color : CMTokens.Crimson.Color, 10f);
            BoldShape s = BoldLook.Plate(p, name, azure ? BoldLook.Azure : BoldLook.Crimson, 0f, 0f, 200f, TagH, 0f, 0f, 4f);
            s.Edge = s.Shadow = false;
            return s;
        }

        /// <summary>A team's words inside its own colour: in its part of the bar, or on its tag beside the heading.</summary>
        void Place(Text t, string said, Component tag, bool left, float part, Rect bar)
        {
            float words = Width(t, said);
            bool inside = Holds(part, words);
            if (tag.gameObject.activeSelf == inside) tag.gameObject.SetActive(!inside);
            float y = bar.y + (_bold ? 36f : 35f), edge = left ? bar.x + 20f : bar.xMax - 20f;
            if (!inside)
            {
                float w = words + 2f * Clear, x = left ? bar.x + 220f : bar.xMax - w, top = bar.y - (_bold ? 118f : 122f);
                MenuUi.Place((RectTransform)tag.transform, x, top, w, TagH);
                y = top + TagH * 0.5f + 11f;
                edge = left ? x + Clear : x + w - Clear;
            }
            DemoHudUi.At(t, CMTokens.Ui, _bold ? 31 : 30, edge, y, words + 8f);
            HudText.Set(t, said);   // after its box: words are cut to the box they are set in
        }

        float Width(Text t, string s) => TextFit.WidthOf(t, s, _bold ? 31 : 30);

        /// <summary>The two teams' words, both in the longest form that stands inside both parts: "Crimson 137 seconds", "Crimson 137 sec".
        /// When
        /// the smaller part holds neither, it says "60 sec" in its colour; when even that is too wide, "Crimson 3 sec" goes on the tag.</summary>
        void Words(double azure, double crimson, float azurePart, float crimsonPart, out string a, out string c)
        {
            a = "Azure " + ResultsWords.Seconds(azure);
            c = "Crimson " + ResultsWords.Seconds(crimson);
            if (!Holds(azurePart, Width(AzureSeconds, a)) || !Holds(crimsonPart, Width(CrimsonSeconds, c)))
            {
                a = Shorter(AzureSeconds, "Azure ", ResultsWords.Short(azure), azurePart);
                c = Shorter(CrimsonSeconds, "Crimson ", ResultsWords.Short(crimson), crimsonPart);
            }
        }

        string Shorter(Text t, string team, string seconds, float part) =>
            !Holds(part, Width(t, team + seconds)) && Holds(part, Width(t, seconds)) ? seconds : team + seconds;

        public ResultsBoard(RectTransform p)
        {
            _bold = MenuLook.Bold;
            float[] top = { 190f, 430f, 650f, 870f };
            if (_bold)
            {
                // taller and wider than the page, so a taller or a wider screen shows no end of them
                _band = BoldLook.Plate(p, "Team Band", BoldLook.Azure, 140f, -315f, 420f, 1720f, 0f, 0f, 6f);
                _bandLight = BoldLook.Plate(p, "Team Band Light", BoldLook.Azure, 441f, -315f, 84f, 1720f, 0f, 0f, 0f);
                _band.Edge = _bandLight.Edge = _bandLight.Shadow = false;
                _ground = BoldLook.Ground(p, "Stage Ground", 322f, GroundY, GroundW, GroundH);
                _ground.gameObject.AddComponent<Canvas>();
            }
            RectTransform st = MenuUi.Rt(p, "Stage");
            Rect at = _bold ? BoldStage : Stage;
            MenuUi.Place(st, at.x, at.y, at.width, at.height);
            StageImage = st.gameObject.AddComponent<RawImage>();
            StageImage.raycastTarget = false;
            StageImage.enabled = false;
            if (_bold)
            {
                _titleBar = BoldLook.Plate(p, "Title Bar", BoldLook.Azure, 640f, 26f, 3000f, 138f, 12f, 0f, 6f);
                Title = DemoHudUi.Words(p, "Title", CMTokens.Lean, 124, MenuLook.Cream, TextAnchor.MiddleLeft, 868f, 135f, 1000f);
                _crest = HudIcon.Make(p, "Crest", 676f, 16f, 158f, 158f);
                for (int i = 0; i < 3; i++) _panels = BoldLook.Plate(p, "Panel " + i, BoldLook.Navy, BoldX(i), BoldY(i), 1120f, 206f, 0f, i == 0 ? 30f : 22f).rectTransform;

                HillPicture = new PictureSlot(p, "Hill Picture", BoldX(0) + 30f, BoldY(0) + 28f, 150f);
                Heading(p, "Hill Heading", ResultsWords.Hill, 50, BoldX(0) + 222f, BoldY(0) + 60f);
                HillLine = Line(p, "Hill Line", 42, BoldX(0) + 222f, BoldY(0) + 112f);
                Rect b = BoldBar;
                BoldLook.Plate(p, "Hill Bar", BoldLook.Crimson, b.x, b.y, b.width, b.height, 0f, 0f, 4f).Edge = false;
                BoldShape share = BoldLook.Plate(p, "Hill Bar Azure", BoldLook.Azure, b.x, b.y, b.width, b.height, 0f, 0f, 0f);
                share.Edge = share.Shadow = false;
                _share = share.rectTransform;
                BoldShape cut = BoldLook.Plate(p, "Hill Bar Cut", BoldPaint.Flat(BoldLook.Ink), b.x, b.y, 6f, b.height, 0f, 0f, 0f);
                cut.Edge = cut.Shadow = false;
                _cut = cut.rectTransform;
                _azureTag = Tag(p, "Azure Tag", true, true);
                _crimsonTag = Tag(p, "Crimson Tag", true, false);
                AzureSeconds = DemoHudUi.Words(p, "Azure Seconds", CMTokens.Ui, 31, MenuLook.Cream, TextAnchor.MiddleLeft, b.x + 20f, b.y + 36f, 400f);
                CrimsonSeconds = DemoHudUi.Words(p, "Crimson Seconds", CMTokens.Ui, 31, MenuLook.Cream, TextAnchor.MiddleRight, b.xMax - 20f, b.y + 36f, 400f);

                YouPicture = new PictureSlot(p, "You Picture", BoldX(1) + 30f, BoldY(1) + 28f, 150f);
                Heading(p, "You Heading", ResultsWords.You, 54, BoldX(1) + 222f, BoldY(1) + 86f);
                YouLine = Line(p, "You Line", 44, BoldX(1) + 222f, BoldY(1) + 148f);

                KaijuPicture = new PictureSlot(p, "Kaiju Picture", BoldX(2) + 30f, BoldY(2) + 28f, 150f);
                Heading(p, "Kaiju Heading", ResultsWords.Kaiju, 54, BoldX(2) + 222f, BoldY(2) + 86f);
                KaijuLine = Line(p, "Kaiju Line", 44, BoldX(2) + 222f, BoldY(2) + 148f);
                return;
            }
            // the stage: a dark opening in the wall with timber round it
            WoodSprites.Put(p, "Stage Post L", "post-thin", Stage.x - 34f, Stage.y - 14f, 46f, Stage.height + 28f);
            WoodSprites.Put(p, "Stage Post R", "post-thin", Stage.xMax - 12f, Stage.y - 14f, 46f, Stage.height + 28f);
            WoodSprites.Put(p, "Stage Beam", "rail", Stage.x - 46f, Stage.y - 34f, Stage.width + 92f, 48f);
            WoodSprites.Put(p, "Stage Sill", "rail", Stage.x - 46f, Stage.yMax - 14f, Stage.width + 92f, 48f);

            WoodSprites.Put(p, "Title Plank", "wood-l", 540f, 22f, 840f, 136f);
            Title = DemoHudUi.Words(p, "Title", CMTokens.Chunky, 96, MenuLook.Cream, TextAnchor.MiddleCenter, 1040f, 120f, 610f);
            _crest = HudIcon.Make(p, "Crest", 580f, 20f, 128f, 144f);

            for (int i = 0; i < 3; i++) WoodSprites.Put(p, "Board " + i, i % 2 == 0 ? "board-a" : "board-b", X, top[i], W, top[i + 1] - top[i] - 4f);

            HillPicture = new PictureSlot(p, "Hill Picture", X + 30f, top[0] + 38f, 150f);
            Heading(p, "Hill Heading", ResultsWords.Hill, 44, TextX, top[0] + 66f);
            HillLine = Line(p, "Hill Line", 44, TextX, top[0] + 122f);
            _bar = MenuUi.Shape(p, "Hill Bar", ShapeKind.RoundRect, Bar.x, Bar.y, Bar.width, Bar.height, CMTokens.Azure.Color, 12f);
            _bar.EmptyColor = CMTokens.Crimson.Color;
            _bar.OutlineColor = MenuLook.Ink;
            _bar.OutlinePx = 6f;
            _bar.RimPx = 0f;
            _cut = DemoHudUi.Shape(p, "Hill Bar Cut", ShapeKind.RoundRect, Bar.x, Bar.y, 7f, Bar.height, MenuLook.Ink, 0f).rectTransform;
            _azureTag = Tag(p, "Azure Tag", false, true);
            _crimsonTag = Tag(p, "Crimson Tag", false, false);
            AzureSeconds = DemoHudUi.Words(p, "Azure Seconds", CMTokens.Ui, 30, MenuLook.Cream, TextAnchor.MiddleLeft, Bar.x + 20f, Bar.y + 35f, 440f);
            CrimsonSeconds = DemoHudUi.Words(p, "Crimson Seconds", CMTokens.Ui, 30, MenuLook.Cream, TextAnchor.MiddleRight, Bar.xMax - 20f, Bar.y + 35f, 440f);

            YouPicture = new PictureSlot(p, "You Picture", X + 30f, top[1] + 33f, 150f);
            Heading(p, "You Heading", ResultsWords.You, 44, TextX, top[1] + 88f);
            YouLine = Line(p, "You Line", 44, TextX, top[1] + 146f);

            KaijuPicture = new PictureSlot(p, "Kaiju Picture", X + 30f, top[2] + 33f, 150f);
            Heading(p, "Kaiju Heading", ResultsWords.Kaiju, 44, TextX, top[2] + 88f);
            KaijuLine = Line(p, "Kaiju Line", 44, TextX, top[2] + 146f);
        }

        /// <summary>The bold panels: each one lower stands further left, along the lean.</summary>
        static float BoldY(int i) => 204f + i * 222f;
        static float BoldX(int i) => 752f - i * 222f * BoldShape.Lean;
        static Rect BoldBar => new Rect(BoldX(0) + 222f, BoldY(0) + 134f, 846f, 50f);

        static void Heading(Transform p, string name, string s, int size, float x, float y) =>
            DemoHudUi.Words(p, name, MenuLook.Letters, size, MenuLook.Cream, TextAnchor.MiddleLeft, x, y, 900f, s).color = MenuLook.Bold ? BoldLook.Heading : MenuLook.Heading;

        static Text Line(Transform p, string name, int size, float x, float y) =>
            DemoHudUi.Words(p, name, CMTokens.Ui, size, MenuLook.Cream, TextAnchor.MiddleLeft, x, y, MenuLook.Bold ? 850f : 940f);

        void Colour(BoldPaint c)
        {
            _titleBar.Paint = _band.Paint = c;
            _bandLight.Paint = BoldPaint.Flat(c.Facet);
            foreach (BoldShape s in new[] { _titleBar, _band, _bandLight }) s.SetVerticesDirty();
        }

        public void Bind(MatchResult winner, double azure, double crimson, KaijuState kaiju, ClassId cls, TeamId team, double myHillSeconds)
        {
            bool draw = winner != MatchResult.Azure && winner != MatchResult.Crimson;
            int won = winner == MatchResult.Crimson ? 1 : 0;
            HudText.Set(Title, ResultsWords.Title(winner));
            _crest.Set(UiIcons.Crest[won], 4);
            if (_crest.Rt.gameObject.activeSelf == draw) _crest.Rt.gameObject.SetActive(!draw);
            // no crest to make room for when nobody won
            if (_bold)
            {
                DemoHudUi.At(Title, CMTokens.Lean, 124, draw ? 706f : 868f, 135f, 1000f);
                Colour(draw ? BoldLook.Navy : won == 1 ? BoldLook.Crimson : BoldLook.Azure);
            }
            else DemoHudUi.At(Title, CMTokens.Chunky, 96, draw ? 960f : 1040f, 120f, 610f);
            HudText.Set(HillLine, ResultsWords.HillLine(winner, azure, crimson));
            float share = Share(azure, crimson);
            Rect bar = _bold ? BoldBar : Bar;
            Words(azure, crimson, bar.width * share, bar.width * (1f - share), out string azureWords, out string crimsonWords);
            Place(AzureSeconds, azureWords, _azureTag, true, bar.width * share, bar);
            Place(CrimsonSeconds, crimsonWords, _crimsonTag, false, bar.width * (1f - share), bar);
            if (_bold) MenuUi.Place(_share, bar.x, bar.y, Mathf.Max(0.02f, bar.width * share), bar.height);
            else _bar.Fill01 = share;
            bool cut = share > 0.02f && share < 0.98f;
            if (_cut.gameObject.activeSelf != cut) _cut.gameObject.SetActive(cut);
            MenuUi.Place(_cut, bar.x + bar.width * share - 3f, bar.y, _bold ? 6f : 7f, bar.height);
            HudText.Set(YouLine, ResultsWords.YouLine(myHillSeconds));
            HudText.Set(KaijuLine, ResultsWords.KaijuLine(kaiju));
            HillPicture.Show(PictureSlot.PlainStone, UiIcons.Crown, "portrait-hill");
            if (_bold) YouPicture.ShowHead(team, cls);
            else YouPicture.Show(PictureSlot.Stone(team), UiIcons.Portrait[(int)cls, (int)team], PictureSlot.ForClass(cls, team));
            KaijuPicture.Show(kaiju == KaijuState.Azure ? PictureSlot.Stone(TeamId.Azure) : kaiju == KaijuState.Crimson ? PictureSlot.Stone(TeamId.Crimson) : PictureSlot.PlainStone,
                PictureSlot.KaijuIcon(kaiju), _bold && kaiju != KaijuState.Egg ? BoldLook.Hatchling : PictureSlot.ForKaiju(kaiju));
        }
    }
}
