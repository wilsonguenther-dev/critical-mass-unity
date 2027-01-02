using System;
using CriticalMass.Runtime.Game;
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

        static int Tenths(double seconds) => Mathf.RoundToInt((float)(Math.Max(0, seconds) * 10));
        static string Dot(int tenths) => (tenths / 10).ToString(System.Globalization.CultureInfo.InvariantCulture) + "." + (tenths % 10).ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>One team won, but both whole numbers are the same: the page counts in tenths, or it would seem to be wrong.</summary>
        public static bool Close(MatchResult r, double azure, double crimson) =>
            (r == MatchResult.Azure || r == MatchResult.Crimson) && Whole(azure) == Whole(crimson) && Tenths(azure) != Tenths(crimson);

        /// <summary>A team's seconds without the word: "190", or "190.4" where only the tenths tell the two apart.</summary>
        public static string Number(double s, bool close) => close ? Dot(Tenths(s)) : Whole(s).ToString(System.Globalization.CultureInfo.InvariantCulture);

        public static string Seconds(double s) => Whole(s) == 1 ? "1 second" : NumberCache.Int(Whole(s)) + " seconds";

        public static string Title(MatchResult r) => r == MatchResult.Azure ? "Azure wins!" : r == MatchResult.Crimson ? "Crimson wins!" : "It is a draw!";

        /// <summary>By how much, from the two whole numbers under it, so they always add up.</summary>
        public static string HillLine(MatchResult r, double azure, double crimson, bool points = false)
        {
            if (points) return PointsLine(r, azure, crimson);
            int a = Whole(azure), c = Whole(crimson);
            if (a == 0 && c == 0) return "Nobody held the hill.";
            if (r != MatchResult.Azure && r != MatchResult.Crimson) return a == c ? "Both teams held it just as long." : "Too close to call.";
            string team = r == MatchResult.Azure ? "Azure" : "Crimson";
            int more = r == MatchResult.Azure ? a - c : c - a;
            return more > 0 ? team + " held it " + Seconds(more) + " longer." : Close(r, azure, crimson) ? team + " held it " + Dot(Mathf.Abs(Tenths(azure) - Tenths(crimson))) + " seconds longer." : more == 0 ? team + " held it a tiny bit longer." : team + " won the match.";
        }

        /// <summary>The same in points, for a match in which seconds on the hill may have given none (EndFacts.InPoints).</summary>
        static string PointsLine(MatchResult r, double azure, double crimson)
        {
            int a = Whole(azure), c = Whole(crimson);
            if (a == 0 && c == 0) return "Nobody scored.";
            if (r != MatchResult.Azure && r != MatchResult.Crimson) return a == c ? "Both teams scored the same." : "Too close to call.";
            string team = r == MatchResult.Azure ? "Azure" : "Crimson";
            int more = r == MatchResult.Azure ? a - c : c - a;
            return more > 0 ? team + " scored " + Points(more) + " more." : Close(r, azure, crimson) ? team + " scored " + Dot(Mathf.Abs(Tenths(azure) - Tenths(crimson))) + " points more." : team + " won the match.";
        }

        public static string Points(double s) => Whole(s) == 1 ? "1 point" : NumberCache.Int(Whole(s)) + " points";

        public static string YouLine(double hillSeconds) =>
            Whole(hillSeconds) > 0 ? "You held the hill for " + Seconds(hillSeconds) + "." : "You did not hold the hill this time.";

        /// <summary>What this fighter did best at its own job, in one sentence; the hill when the job came to nothing.</summary>
        public static string YouLine(ActorStats me)
        {
            if (me == null) return YouLine(0);
            string deed = Deed(me);
            if (deed != null || Whole(me.HillSeconds) > 0) return deed ?? YouLine(me.HillSeconds);
            if (me.Kills > 0) return me.Kills == 1 ? "You knocked out 1 fighter." : "You knocked out " + NumberCache.Int(me.Kills) + " fighters.";
            return YouLine(0);
        }

        /// <summary>The job of his own class, or null when it came to nothing (a Warrior's is the fight and the hill).</summary>
        static string Deed(ActorStats me)
        {
            string deed = null;
            switch (me.Cls)
            {
                case ClassId.Healer: if (Whole(me.HealingDone) > 0) deed = "You healed " + NumberCache.Int(Whole(me.HealingDone)) + " health.";
                    if (CriticalMass.Runtime.View.ClassFun.On) deed = CriticalMass.Runtime.View.ClassFun.SavedLine(CriticalMass.Runtime.View.ClassFun.SavedBy(me.Id)) ?? deed;
                    break;
                case ClassId.Farmer: if (me.Biomass > 0) deed = "You fed the egg " + NumberCache.Int(me.Biomass) + " biomass."; break;
                case ClassId.Builder: if (me.StructuresBuilt > 0) deed = me.StructuresBuilt == 1 ? "You built 1 thing." : "You built " + NumberCache.Int(me.StructuresBuilt) + " things."; break;
                case ClassId.Demolitions: if (me.StructuresBlown > 0) deed = me.StructuresBlown == 1 ? "You blew up 1 thing." : "You blew up " + NumberCache.Int(me.StructuresBlown) + " things."; break;
            }
            return deed;
        }

        /// <summary>His best moment, the first thing said about him: several knocked out in one go, else what he did best (YouLine).
        /// A job that the numbers under it do not name (healing, building, blowing up) is said beside it.</summary>
        public static string BestLine(ActorStats me)
        {
            if (me == null || me.BestMulti < 2) return YouLine(me);
            string many = me.BestMulti == 2 ? "Double knock-out!" : me.BestMulti == 3 ? "Triple knock-out!" : NumberCache.Int(me.BestMulti) + " knock-outs in a row!";
            return me.Cls != ClassId.Farmer && Deed(me) is string deed ? many + " " + deed : many;
        }

        /// <summary>The rest in numbers: knock-outs, biomass fed, time on the hill. What came to nothing, and what the best line
        /// has just said, is left out; null when nothing is left.</summary>
        public static string TallyLine(ActorStats me)
        {
            if (me == null) return null;
            string best = BestLine(me), line = null;
            bool many = me.BestMulti >= 2;
            int hill = Whole(me.HillSeconds);
            if (me.Kills > 0 && (many || Deed(me) != null || hill > 0)) Add(me.Kills == 1 ? "1 knock-out" : NumberCache.Int(me.Kills) + " knock-outs");
            if (me.Biomass > 0 && (many || me.Cls != ClassId.Farmer)) Add(NumberCache.Int(me.Biomass) + " biomass fed");
            if (hill > 0 && best != YouLine(me.HillSeconds)) Add(Seconds(hill) + " on the hill");
            return line;

            void Add(string s) => line = line == null ? s : line + ", " + s;
        }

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
        public bool ShowStill(ClassId cls, TeamId team = TeamId.Azure)
        {
            if (!_bold) return false;
            StageImage.texture = BoldLook.Load(BoldLook.Figure(cls, team));
            _liveAt = default;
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
            MoveLive(at);
            if (_panels != null) StageImage.transform.SetSiblingIndex(_panels.GetSiblingIndex());
        }

        /// <summary>Every frame while he is live: his picture follows his swing. Only its corners change; no words are laid out again.</summary>
        public void MoveLive(Rect at)
        {
            if (at == _liveAt) return;
            _liveAt = at;
            MenuUi.Place(StageImage.rectTransform, at.x, at.y, at.width, at.height);
        }

        Rect _liveAt;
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

        public readonly Text Title, HillLine, AzureSeconds, CrimsonSeconds, YouLine, YouTally, KaijuLine;
        readonly Text _youHeading;
        // the end page's story (EndStory): the reason in the hill panel's heading and line, the tip under the kaiju's line
        readonly Text _hillHeading, _kaijuHeading;
        public readonly Text TipLine;
        /// <summary>The hill's score over the match (only with StoryGraph on); it takes the split bar's place.</summary>
        public readonly LeadGraph Graph;
        readonly Graphic _barPlate;
        /// <summary>Switch, OFF by default: the hill panel shows the score over the match (both lines, the hatch, lead
        /// changes, the biggest swing) in place of the split bar. It changes an approved look, so the owners turn it on.</summary>
        public static bool StoryGraph = false;
        readonly bool _graphOn;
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
        /// <summary>The least clear bar at each end of a team's words.</summary>
        public const float Clear = 20f;

        /// <summary>Azure's part of a bar this wide: its share, but each side always has room for its own words, also at 466 to 0 (pure).</summary>
        public static float Part(float share, float bar, float azureWords, float crimsonWords) =>
            Mathf.Clamp(bar * share, azureWords + 2f * Clear, bar - crimsonWords - 2f * Clear);

        /// <summary>Azure's part of the bar, from the whole numbers that are shown (pure).</summary>
        public static float Share(double azure, double crimson)
        {
            int a = ResultsWords.Whole(azure), c = ResultsWords.Whole(crimson);
            return a + c > 0 ? a / (float)(a + c) : 0.5f;
        }

        /// <summary>A team's words inside its own part of the bar.</summary>
        void Place(Text t, string said, bool left, Rect bar)
        {
            float words = Width(t, said);
            DemoHudUi.At(t, CMTokens.Ui, _bold ? 31 : 30, left ? bar.x + Clear : bar.xMax - Clear, bar.y + (_bold ? 36f : 35f), words + 8f);
            HudText.Set(t, said);   // after its box: words are cut to the box they are set in
        }

        float Width(Text t, string s) => TextFit.WidthOf(t, s, _bold ? 31 : 30);

        bool _close, _points;
        string Number(double seconds) => ResultsWords.Number(seconds, _close);
        string Said(double seconds) => _close ? Number(seconds) + (_points ? " points" : " seconds") : _points ? ResultsWords.Points(seconds) : ResultsWords.Seconds(seconds);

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
                _hillHeading = Heading(p, "Hill Heading", ResultsWords.Hill, 50, BoldX(0) + 222f, BoldY(0) + 54f);
                HillLine = Line(p, "Hill Line", 42, BoldX(0) + 222f, BoldY(0) + 112f);
                Rect b = BoldBar;
                BoldShape barPlate = BoldLook.Plate(p, "Hill Bar", BoldLook.Crimson, b.x, b.y, b.width, b.height, 0f, 0f, 4f);
                barPlate.Edge = false;
                _barPlate = barPlate;
                BoldShape share = BoldLook.Plate(p, "Hill Bar Azure", BoldLook.Azure, b.x, b.y, b.width, b.height, 0f, 0f, 0f);
                share.Edge = share.Shadow = false;
                _share = share.rectTransform;
                BoldShape cut = BoldLook.Plate(p, "Hill Bar Cut", BoldPaint.Flat(BoldLook.Ink), b.x, b.y, 6f, b.height, 0f, 0f, 0f);
                cut.Edge = cut.Shadow = false;
                _cut = cut.rectTransform;
                AzureSeconds = DemoHudUi.Words(p, "Azure Seconds", CMTokens.Ui, 31, MenuLook.Cream, TextAnchor.MiddleLeft, b.x + 20f, b.y + 36f, 400f);
                CrimsonSeconds = DemoHudUi.Words(p, "Crimson Seconds", CMTokens.Ui, 31, MenuLook.Cream, TextAnchor.MiddleRight, b.xMax - 20f, b.y + 36f, 400f);

                YouPicture = new PictureSlot(p, "You Picture", BoldX(1) + 30f, BoldY(1) + 28f, 150f);
                _youHeading = Heading(p, "You Heading", ResultsWords.You, 54, BoldX(1) + 222f, BoldY(1) + 80f);
                YouLine = Line(p, "You Line", 44, BoldX(1) + 222f, BoldY(1) + 148f);
                YouTally = Line(p, "You Tally", TallyPx, BoldX(1) + 222f, BoldY(1) + 168f);

                KaijuPicture = new PictureSlot(p, "Kaiju Picture", BoldX(2) + 30f, BoldY(2) + 28f, 150f);
                _kaijuHeading = Heading(p, "Kaiju Heading", ResultsWords.Kaiju, 54, BoldX(2) + 222f, BoldY(2) + 80f);
                KaijuLine = Line(p, "Kaiju Line", 44, BoldX(2) + 222f, BoldY(2) + 148f);
                TipLine = Line(p, "Tip Line", TallyPx, BoldX(2) + 222f, BoldY(2) + 168f);
                DemoHudUi.Show(TipLine, false);
                _graphOn = StoryGraph;
                if (_graphOn) Graph = MakeGraph(p, new Rect(b.x, BoldY(0) + 110f, b.width, 84f));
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
            _hillHeading = Heading(p, "Hill Heading", ResultsWords.Hill, 44, TextX, top[0] + 66f);
            HillLine = Line(p, "Hill Line", 44, TextX, top[0] + 122f);
            _bar = MenuUi.Shape(p, "Hill Bar", ShapeKind.RoundRect, Bar.x, Bar.y, Bar.width, Bar.height, CMTokens.Azure.Color, 12f);
            _bar.EmptyColor = CMTokens.Crimson.Color;
            _bar.OutlineColor = MenuLook.Ink;
            _bar.OutlinePx = 6f;
            _bar.RimPx = 0f;
            _barPlate = _bar;
            _cut = DemoHudUi.Shape(p, "Hill Bar Cut", ShapeKind.RoundRect, Bar.x, Bar.y, 7f, Bar.height, MenuLook.Ink, 0f).rectTransform;
            AzureSeconds = DemoHudUi.Words(p, "Azure Seconds", CMTokens.Ui, 30, MenuLook.Cream, TextAnchor.MiddleLeft, Bar.x + 20f, Bar.y + 35f, 440f);
            CrimsonSeconds = DemoHudUi.Words(p, "Crimson Seconds", CMTokens.Ui, 30, MenuLook.Cream, TextAnchor.MiddleRight, Bar.xMax - 20f, Bar.y + 35f, 440f);

            YouPicture = new PictureSlot(p, "You Picture", X + 30f, top[1] + 33f, 150f);
            _youHeading = Heading(p, "You Heading", ResultsWords.You, 44, TextX, WoodYou + 88f);
            YouLine = Line(p, "You Line", 44, TextX, WoodYou + 146f);
            YouTally = Line(p, "You Tally", TallyPx, TextX, WoodYou + 176f);

            KaijuPicture = new PictureSlot(p, "Kaiju Picture", X + 30f, top[2] + 33f, 150f);
            _kaijuHeading = Heading(p, "Kaiju Heading", ResultsWords.Kaiju, 44, TextX, top[2] + 88f);
            KaijuLine = Line(p, "Kaiju Line", 44, TextX, top[2] + 146f);
            TipLine = Line(p, "Tip Line", TallyPx, TextX, top[2] + 176f);
            DemoHudUi.Show(TipLine, false);
            _graphOn = StoryGraph;
            if (_graphOn) Graph = MakeGraph(p, new Rect(Bar.x, top[0] + 118f, Bar.width, 96f));
        }

        static LeadGraph MakeGraph(Transform p, Rect g)
        {
            RectTransform grt = MenuUi.Rt(p, "Hill Graph");
            MenuUi.Place(grt, g.x, g.y, g.width, g.height);
            LeadGraph graph = grt.gameObject.AddComponent<LeadGraph>();
            graph.raycastTarget = false;
            graph.AzureColor = CMTokens.Azure.Color;
            graph.CrimsonColor = CMTokens.Crimson.Color;
            graph.Ink = MenuLook.Ink;
            graph.GuideColor = CMTokens.WithAlpha(MenuLook.Cream, 0.12f);
            graph.RuleColor = CMTokens.WithAlpha(MenuLook.Cream, 0.45f);
            graph.SwingColor = CMTokens.WithAlpha(MenuLook.Cream, 0.16f);
            grt.gameObject.SetActive(false);
            return graph;
        }

        /// <summary>
        /// The end page's story over the plain facts Bind set: the reason as the hill panel's heading and line, the praise as
        /// his two lines, the tip under the kaiju's line. With StoryGraph on, the score over the match stands where the split
        /// bar was (the heading and line move up to make room). Null words leave what Bind put there.
        /// </summary>
        public void Tell(string whyBig, string whySmall, string praise, string praise2, string tip, MatchTimeline timeline = null,
            double swingFrom = -1, double swingTo = -1)
        {
            bool graph = _graphOn && Graph != null && timeline != null && timeline.Count > 1;
            float x = _bold ? BoldX(0) + 222f : TextX, y = _bold ? BoldY(0) : 190f;
            if (whyBig != null)
            {
                DemoHudUi.At(_hillHeading, MenuLook.Letters, _bold ? 50 : 44, x, y + (graph ? 46f : _bold ? 60f : 66f), _bold ? 850f : 940f);
                HudText.Set(_hillHeading, whyBig);
            }
            if (whySmall != null)
            {
                DemoHudUi.At(HillLine, CMTokens.Ui, graph ? 34 : _bold ? 42 : 44, x, y + (graph ? 92f : _bold ? 112f : 122f), _bold ? 850f : 940f);
                HudText.Set(HillLine, whySmall);
            }
            if (Graph != null)
            {
                Graph.gameObject.SetActive(graph);
                if (graph)
                {
                    Graph.SwingFrom = swingFrom;
                    Graph.SwingTo = swingTo;
                    Graph.SetData(timeline);
                }
            }
            if (_graphOn)
            {
                DemoHudUi.Show(_barPlate, !graph);
                DemoHudUi.Show(AzureSeconds, !graph);
                DemoHudUi.Show(CrimsonSeconds, !graph);
                if (_share != null) DemoHudUi.Show(_share, !graph);
                DemoHudUi.Show(_cut, !graph);
            }
            if (praise != null) You(praise, praise2);
            bool three = !string.IsNullOrEmpty(tip);
            float kx = _bold ? BoldX(2) + 222f : TextX, ky = _bold ? BoldY(2) : 650f;
            DemoHudUi.At(_kaijuHeading, MenuLook.Letters, three ? (_bold ? 50 : 44) : _bold ? 54 : 44, kx, ky + (three ? (_bold ? 54f : 66f) : _bold ? 80f : 88f), 900f);
            DemoHudUi.At(KaijuLine, CMTokens.Ui, three && _bold ? 42 : 44, kx, ky + (three ? (_bold ? 112f : 122f) : _bold ? 148f : 146f), _bold ? 850f : 940f);
            DemoHudUi.Show(TipLine, three);
            if (three) HudText.Set(TipLine, tip);
        }

        /// <summary>The bold panels: each one lower stands further left, along the lean.</summary>
        static float BoldY(int i) => 204f + i * 222f;
        static float BoldX(int i) => 752f - i * 222f * BoldShape.Lean;
        static Rect BoldBar => new Rect(BoldX(0) + 222f, BoldY(0) + 134f, 846f, 50f);

        static Text Heading(Transform p, string name, string s, int size, float x, float y)
        {
            Text t = DemoHudUi.Words(p, name, MenuLook.Letters, size, MenuLook.Cream, TextAnchor.MiddleLeft, x, y, 900f, s);
            t.color = MenuLook.Bold ? BoldLook.Heading : MenuLook.Heading;
            return t;
        }

        /// <summary>The wood page's second board, and the letters of the numbers under his best moment (those of the hill's bar).</summary>
        const float WoodYou = 430f;
        const int TallyPx = 31;

        /// <summary>His panel: a heading and a line, or with his numbers under them the three rows of the hill's panel.</summary>
        void You(string best, string tally)
        {
            bool three = !string.IsNullOrEmpty(tally);
            float x = _bold ? BoldX(1) + 222f : TextX, y = _bold ? BoldY(1) : WoodYou, w = _bold ? 850f : 940f;
            DemoHudUi.At(_youHeading, MenuLook.Letters, three ? (_bold ? 50 : 44) : _bold ? 54 : 44, x, y + (three ? (_bold ? 54f : 66f) : _bold ? 80f : 88f), 900f);
            DemoHudUi.At(YouLine, CMTokens.Ui, three && _bold ? 42 : 44, x, y + (three ? (_bold ? 112f : 122f) : _bold ? 148f : 146f), w);
            DemoHudUi.Show(YouTally, three);
            HudText.Set(_youHeading, ResultsWords.You);
            HudText.Set(YouLine, best);
            if (three) HudText.Set(YouTally, tally);
        }

        static Text Line(Transform p, string name, int size, float x, float y) =>
            DemoHudUi.Words(p, name, CMTokens.Ui, size, MenuLook.Cream, TextAnchor.MiddleLeft, x, y, MenuLook.Bold ? 850f : 940f);

        void Colour(BoldPaint c)
        {
            _titleBar.Paint = _band.Paint = c;
            _bandLight.Paint = BoldPaint.Flat(c.Facet);
            foreach (BoldShape s in new[] { _titleBar, _band, _bandLight }) s.SetVerticesDirty();
        }

        public void Bind(MatchResult winner, double azure, double crimson, KaijuState kaiju, ClassId cls, TeamId team, double myHillSeconds, string you = null, bool purpleEgg = false, string tally = null, bool points = false)
        {
            _points = points;
            _close = ResultsWords.Close(winner, azure, crimson);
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
            HudText.Set(HillLine, ResultsWords.HillLine(winner, azure, crimson, points));
            Rect bar = _bold ? BoldBar : Bar;
            string azureWords = "Azure " + Said(azure), crimsonWords = "Crimson " + Said(crimson);
            float azurePart = Part(Share(azure, crimson), bar.width, Width(AzureSeconds, azureWords), Width(CrimsonSeconds, crimsonWords));
            Place(AzureSeconds, azureWords, true, bar);
            Place(CrimsonSeconds, crimsonWords, false, bar);
            if (_bold) MenuUi.Place(_share, bar.x, bar.y, Mathf.Max(0.02f, azurePart), bar.height);
            else _bar.Fill01 = azurePart / bar.width;
            MenuUi.Place(_cut, bar.x + azurePart - 3f, bar.y, _bold ? 6f : 7f, bar.height);
            You(you ?? ResultsWords.YouLine(myHillSeconds), tally);
            HudText.Set(KaijuLine, ResultsWords.KaijuLine(kaiju));
            HillPicture.Show(PictureSlot.PlainStone, UiIcons.Crown, "portrait-hill");
            if (_bold) YouPicture.ShowHead(team, cls);
            else YouPicture.Show(PictureSlot.Stone(team), UiIcons.Portrait[(int)cls, (int)team], PictureSlot.ForClass(cls, team));
            KaijuPicture.Show(kaiju == KaijuState.Azure ? PictureSlot.Stone(TeamId.Azure) : kaiju == KaijuState.Crimson ? PictureSlot.Stone(TeamId.Crimson) : PictureSlot.PlainStone,
                PictureSlot.KaijuIcon(kaiju, purpleEgg), _bold && kaiju != KaijuState.Egg ? NewMenuPictures.Result(kaiju) : PictureSlot.ForKaiju(kaiju, purpleEgg));
        }
    }
}
