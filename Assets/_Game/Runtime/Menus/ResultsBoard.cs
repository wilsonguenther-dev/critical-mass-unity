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

        static int Whole(double seconds) => Mathf.RoundToInt((float)Math.Max(0, seconds));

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
        /// <summary>The stage's picture (its wooden frame is drawn round it).</summary>
        public static readonly Rect Stage = new Rect(66f, 200f, 548f, 812f);
        public static readonly Rect Bar = new Rect(TextX, 340f, 940f, 50f);

        public readonly Text Title, HillLine, AzureSeconds, CrimsonSeconds, YouLine, KaijuLine;
        public readonly RawImage StageImage;
        public readonly PictureSlot HillPicture, YouPicture, KaijuPicture;
        readonly HudIcon _crest;
        readonly VectorShape _bar;
        readonly RectTransform _cut;

        public ResultsBoard(RectTransform p)
        {
            // the stage: a dark opening in the wall with timber round it
            RectTransform st = MenuUi.Rt(p, "Stage");
            MenuUi.Place(st, Stage.x, Stage.y, Stage.width, Stage.height);
            StageImage = st.gameObject.AddComponent<RawImage>();
            StageImage.raycastTarget = false;
            StageImage.enabled = false;
            WoodSprites.Put(p, "Stage Post L", "post-thin", Stage.x - 34f, Stage.y - 14f, 46f, Stage.height + 28f);
            WoodSprites.Put(p, "Stage Post R", "post-thin", Stage.xMax - 12f, Stage.y - 14f, 46f, Stage.height + 28f);
            WoodSprites.Put(p, "Stage Beam", "rail", Stage.x - 46f, Stage.y - 34f, Stage.width + 92f, 48f);
            WoodSprites.Put(p, "Stage Sill", "rail", Stage.x - 46f, Stage.yMax - 14f, Stage.width + 92f, 48f);

            WoodSprites.Put(p, "Title Plank", "wood-l", 540f, 22f, 840f, 136f);
            Title = DemoHudUi.Words(p, "Title", CMTokens.Chunky, 96, MenuLook.Cream, TextAnchor.MiddleCenter, 1040f, 120f, 610f);
            _crest = HudIcon.Make(p, "Crest", 580f, 20f, 128f, 144f);

            float[] top = { 190f, 430f, 650f, 870f };
            for (int i = 0; i < 3; i++) WoodSprites.Put(p, "Board " + i, i % 2 == 0 ? "board-a" : "board-b", X, top[i], W, top[i + 1] - top[i] - 4f);

            HillPicture = new PictureSlot(p, "Hill Picture", X + 30f, top[0] + 38f, 150f);
            Heading(p, "Hill Heading", ResultsWords.Hill, top[0] + 66f);
            HillLine = Line(p, "Hill Line", top[0] + 122f);
            _bar = MenuUi.Shape(p, "Hill Bar", ShapeKind.RoundRect, Bar.x, Bar.y, Bar.width, Bar.height, CMTokens.Azure.Color, 12f);
            _bar.EmptyColor = CMTokens.Crimson.Color;
            _bar.OutlineColor = MenuLook.Ink;
            _bar.OutlinePx = 6f;
            _bar.RimPx = 0f;
            _cut = DemoHudUi.Shape(p, "Hill Bar Cut", ShapeKind.RoundRect, Bar.x, Bar.y, 7f, Bar.height, MenuLook.Ink, 0f).rectTransform;
            AzureSeconds = DemoHudUi.Words(p, "Azure Seconds", CMTokens.Ui, 30, MenuLook.Cream, TextAnchor.MiddleLeft, Bar.x + 20f, Bar.y + 35f, 440f);
            CrimsonSeconds = DemoHudUi.Words(p, "Crimson Seconds", CMTokens.Ui, 30, MenuLook.Cream, TextAnchor.MiddleRight, Bar.xMax - 20f, Bar.y + 35f, 440f);

            YouPicture = new PictureSlot(p, "You Picture", X + 30f, top[1] + 33f, 150f);
            Heading(p, "You Heading", ResultsWords.You, top[1] + 88f);
            YouLine = Line(p, "You Line", top[1] + 146f);

            KaijuPicture = new PictureSlot(p, "Kaiju Picture", X + 30f, top[2] + 33f, 150f);
            Heading(p, "Kaiju Heading", ResultsWords.Kaiju, top[2] + 88f);
            KaijuLine = Line(p, "Kaiju Line", top[2] + 146f);
        }

        static void Heading(Transform p, string name, string s, float y) =>
            DemoHudUi.Words(p, name, CMTokens.Chunky, 44, MenuLook.Cream, TextAnchor.MiddleLeft, TextX, y, 900f, s).color = MenuLook.Heading;

        static Text Line(Transform p, string name, float y) =>
            DemoHudUi.Words(p, name, CMTokens.Ui, 44, MenuLook.Cream, TextAnchor.MiddleLeft, TextX, y, 940f);

        public void Bind(MatchResult winner, double azure, double crimson, KaijuState kaiju, ClassId cls, TeamId team, double myHillSeconds)
        {
            bool draw = winner != MatchResult.Azure && winner != MatchResult.Crimson;
            int won = winner == MatchResult.Crimson ? 1 : 0;
            HudText.Set(Title, ResultsWords.Title(winner));
            _crest.Set(UiIcons.Crest[won], 4);
            if (_crest.Rt.gameObject.activeSelf == draw) _crest.Rt.gameObject.SetActive(!draw);
            DemoHudUi.At(Title, CMTokens.Chunky, 96, draw ? 960f : 1040f, 120f, 610f);   // no crest to make room for
            HudText.Set(HillLine, ResultsWords.HillLine(winner, azure, crimson));
            HudText.Set(AzureSeconds, "Azure " + ResultsWords.Seconds(azure));
            HudText.Set(CrimsonSeconds, "Crimson " + ResultsWords.Seconds(crimson));
            float share = Mathf.Clamp(azure + crimson > 0 ? (float)(azure / (azure + crimson)) : 0.5f, 0f, 1f);
            _bar.Fill01 = share;
            bool cut = share > 0.02f && share < 0.98f;
            if (_cut.gameObject.activeSelf != cut) _cut.gameObject.SetActive(cut);
            MenuUi.Place(_cut, Bar.x + Bar.width * share - 3f, Bar.y, 7f, Bar.height);
            HudText.Set(YouLine, ResultsWords.YouLine(myHillSeconds));
            HudText.Set(KaijuLine, ResultsWords.KaijuLine(kaiju));
            HillPicture.Show(PictureSlot.PlainStone, UiIcons.Crown, "portrait-hill");
            YouPicture.Show(PictureSlot.Stone(team), UiIcons.Portrait[(int)cls, (int)team], PictureSlot.ForClass(cls, team));
            KaijuPicture.Show(kaiju == KaijuState.Azure ? PictureSlot.Stone(TeamId.Azure) : kaiju == KaijuState.Crimson ? PictureSlot.Stone(TeamId.Crimson) : PictureSlot.PlainStone,
                PictureSlot.KaijuIcon(kaiju), PictureSlot.ForKaiju(kaiju));
        }
    }
}
