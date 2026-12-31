using System;
using System.Collections.Generic;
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
    /// <summary>
    /// The demo build's class select: six fighters in a row, a name and a one-line job each. The
    /// column under the pointer (or the keys) is the choice: a bigger figure and a gold name plate (in the wood also a brighter banner).
    /// ClassSelect owns the choice, the keys and the callbacks; this is only what they look like.
    /// </summary>
    public sealed class ClassRack
    {
        public const float ColumnW = 303f, FirstX = 51f, FigureH = 404f, ChosenFigureH = 478f, FloorY = 728f;
        const string StartHere = "Start here";

        /// <summary>One line each, in class order.</summary>
        public static readonly string[] Jobs =
        {
            "Holds the hill.", "Carries the most.", "Digs ground away,\nand puts it back.", "Blows up\nthe crowd.",
            "Makes bridges\nand walls.", "Keeps everyone\nstanding.",
        };

        static readonly string[] Art = { "warrior", "farmer", "miner", "demolitions", "builder", "healer" };
        public static string Figure(ClassId c) => "figure-" + Art[(int)c];
        public static string Head(ClassId c) => "head-" + Art[(int)c];
        public static string Face(ClassId c) => "face-" + Art[(int)c];

        sealed class Column
        {
            public ClassTile Tile;
            public RectTransform Hit;
            public ButtonSkin Plank;
            public Text Name, Job;
            public RectTransform Plate;
            /// <summary>The wood's banner and figure.</summary>
            public Image Banner, Figure;
            /// <summary>The bold still and its shadow.</summary>
            public RawImage Still;
            public RectTransform Ground;
            public float X;
        }

        readonly List<Column> _columns = new List<Column>();
        readonly List<ClassTile> _tiles = new List<ClassTile>();
        readonly RectTransform _figures;
        readonly bool _bold;
        RectTransform _tall, _tag;
        int _chosen = -1;

        public IReadOnlyList<ClassTile> Tiles => _tiles;
        public ClassId Chosen => (ClassId)_chosen;

        public ClassRack(RectTransform page)
        {
            _bold = MenuLook.Bold;
            if (!_bold)
            {
                WoodSprites.Put(page, "Post L", "post-thin", 4f, 150f, 46f, 800f);
                WoodSprites.Put(page, "Post R", "post-thin", 1870f, 150f, 46f, 800f);
                WoodSprites.Put(page, "Rail", "rail", 10f, 166f, 1900f, 48f);
            }
            RectTransform back = Layer(page, "Banners");
            RectTransform plates = _bold ? Layer(page, "Names") : null;   // the bold fighters stand in front of their plates
            _figures = Layer(page, "Figures");
            RectTransform front = plates != null ? plates : Layer(page, "Names");
            if (_bold)
            {
                BoldShape tall = BoldLook.Plate(back, "Chosen", BoldLook.Gold, 0f, TallY, 300f, PlateY - TallY, 0f, 44f, 6f);
                _tall = tall.rectTransform;
            }
            for (int i = 0; i < ClassIds.All.Count; i++)
            {
                ClassId cls = ClassIds.All[i];
                float x = FirstX + i * ColumnW, cx = x + ColumnW * 0.5f;
                var c = new Column { X = cx };
                if (_bold) BuildBold(c, cls, front);
                else BuildWood(c, cls, i, back, front);

                // the whole column is the button: nothing of it is drawn, the parts above show its state
                VectorShape hit = MenuUi.Shape(page, "Class " + cls, ShapeKind.RoundRect, x + 6f, 214f, ColumnW - 12f, 728f, MenuLook.Ink, 8f, true);
                hit.Hidden = true;
                c.Hit = hit.rectTransform;
                c.Tile = hit.gameObject.AddComponent<ClassTile>();
                c.Tile.transition = Selectable.Transition.None;
                c.Tile.targetGraphic = hit;
                c.Tile.Class = cls;
                c.Tile.Painted = focus => Paint(c, focus);
                _columns.Add(c);
                _tiles.Add(c.Tile);
            }
            _tag = MenuUi.Rt(_bold ? Layer(page, "Tag") : front, "Start Here");
            MenuUi.Place(_tag, 62f, 226f, 206f, 58f);
            if (_bold) BoldLook.Plate(_tag, "Plate", BoldLook.Navy, 0f, 0f, 206f, 60f, 0f, 16f, 4f);
            else
            {
                _tag.localRotation = Quaternion.Euler(0f, 0f, 5f);
                WoodSprites.Put(_tag, "Paper", "paper", 0f, 0f, 206f, 58f);
            }
            MenuUi.Label(_tag, "Words", CMTokens.Display, _bold ? 43 : 40, _bold ? CMTokens.ToolBrass.Color : MenuLook.Dark, TextAnchor.MiddleCenter, 8f, 0f, 190f, 56f, StartHere);
        }

        void BuildWood(Column c, ClassId cls, int i, RectTransform back, RectTransform front)
        {
            float cx = c.X;
            c.Banner = WoodSprites.Put(back, "Banner " + cls, "banner", cx - 125f, 205f);
            WoodSprites.Put(back, "Lashing L " + cls, "knot", cx - 125f + 4f, 173f);
            WoodSprites.Put(back, "Lashing R " + cls, "knot", cx + 125f - 44f, 173f);
            WoodSprites.Put(back, "Plinth " + cls, i % 2 == 0 ? "plinth-a" : "plinth-b", cx - 138f, 712f);
            c.Figure = WoodSprites.Put(_figures, "Figure " + cls, Figure(cls), 0f, 0f);

            c.Plate = MenuUi.Rt(front, "Name Plank " + cls);
            MenuUi.Place(c.Plate, cx - 142f, 772f, 284f, 64f);
            c.Plank = ButtonSkin.For(c.Plate);
            c.Name = MenuUi.Label(c.Plate, "Name", CMTokens.Display, 45, MenuLook.Cream, TextAnchor.MiddleCenter, 14f, 0f, 256f, 64f, KillWords.ClassName(cls));
            WoodSprites.Put(front, "Job Paper " + cls, "paper", cx - 138f, 852f);
            Text job = MenuUi.Label(front, "Job " + cls, CMTokens.Ui, 28, MenuLook.Dark, TextAnchor.MiddleCenter, cx - 126f, 856f, 252f, 78f, Jobs[i]);
            MenuUi.Fit(job, 20);
        }

        // ---- the bold rack: six fighters stand on their name plates; the chosen plate is gold and wider, with a tall gold
        // shape behind its fighter. The others move aside, so the row keeps its width.
        const float BoldX = 44f, BoldW = 274f, BoldChosenW = 372f, BoldGap = 17f, PlateY = 752f, PlateH = 156f, TallY = 184f, BoldGrow = 1.217f;
        /// <summary>How tall each still stands, and how far beside its plate's middle (a hammer, a lantern).</summary>
        static readonly float[] BoldH = { 470f, 476f, 420f, 474f, 470f, 446f }, BoldOff = { 10f, 2f, 0f, 8f, -10f, -30f }, NewOff = { 4f, 16f, 6f, 8f, -14f, 15f };

        void BuildBold(Column c, ClassId cls, RectTransform front)
        {
            c.Ground = BoldLook.Ground(_figures, "Ground " + cls, 0f, 0f, 10f, 10f).rectTransform;
            c.Still = BoldLook.Stand(_figures, "Figure " + cls, BoldLook.Figure(cls), 0f, 0f, 100f);
            c.Plate = MenuUi.Rt(front, "Name Plate " + cls);
            MenuUi.Place(c.Plate, 0f, PlateY, BoldW, PlateH);
            BoldSkin skin = BoldSkin.DressBold(c.Plate, null);
            skin.PlainNavy = true;
            c.Plank = skin;
            c.Name = MenuUi.Label(c.Plate, "Name", CMTokens.Display, 62, MenuLook.Cream, TextAnchor.MiddleCenter, 0f, 0f, BoldW, 90f, KillWords.ClassName(cls));
            c.Job = MenuUi.Label(c.Plate, "Job " + cls, CMTokens.Ui, 30, MenuLook.Cream, TextAnchor.MiddleCenter, 0f, 66f, BoldW, 86f, Jobs[(int)cls]);
            c.Job.lineSpacing = 0.86f;
            MenuUi.Fit(c.Job, 20);
        }

        static void Size(Text t, int max, int min, int lines)
        {
            ContainedText c = ContainedText.Of(t);
            if (c == null) return;
            c.Configure(max, min, lines);
            c.Reapply();
        }

        void LayBold()
        {
            float x = BoldX;
            for (int i = 0; i < _columns.Count; i++)
            {
                Column c = _columns[i];
                bool on = i == _chosen;
                float w = on ? BoldChosenW : BoldW, cx = x + w * 0.5f, h = BoldH[i] * (on ? BoldGrow : 1f);
                MenuUi.Place(c.Plate, x, PlateY, w, PlateH);
                MenuUi.Place(c.Name.rectTransform, 12f, 0f, w - 24f, 90f);
                Size(c.Name, on ? 62 : 50, 30, 1);
                MenuUi.Place(c.Job.rectTransform, 2f, 70f, w - 16f, 82f);
                Size(c.Job, on ? 30 : 28, 22, 2);
                BoldLook.StandAt(c.Still, cx + (NewMenuPictures.On ? NewOff : BoldOff)[i], PlateY + 8f, h);
                MenuUi.Place(c.Ground, cx - w * 0.4f, PlateY - 6f, w * 0.8f, 20f);
                MenuUi.Place(c.Hit, x - BoldGap * 0.5f, 214f, w + BoldGap, PlateY + PlateH - 214f);
                if (on) MenuUi.Place(_tall, x + 68f, TallY, w - 64f, PlateY - TallY);
                x += w + BoldGap;
            }
            // beside the first fighter's head while that one is chosen, over it when another is
            MenuUi.Place(_tag, _chosen == 0 ? 318f : 84f, 214f, 206f, 60f);
        }

        /// <summary>The fighters as the player's team has them (the new pictures have both; of today's only the Miner has).</summary>
        public void Dress(TeamId team)
        {
            for (int i = 0; i < _columns.Count; i++)
                if (!_bold) WoodSprites.Set(_columns[i].Figure, WoodSprites.For(Figure(ClassIds.All[i]), team));
                else _columns[i].Still.texture = BoldLook.Load(BoldLook.Figure(ClassIds.All[i], team));
        }

        static RectTransform Layer(RectTransform page, string name)
        {
            RectTransform rt = MenuUi.Rt(page, name);
            MenuUi.Stretch(rt);
            return rt;
        }

        public void Choose(ClassId cls)
        {
            _chosen = (int)cls;
            for (int i = 0; i < _columns.Count; i++)
            {
                Column c = _columns[i];
                bool on = i == _chosen;
                if (!_bold)
                {
                    WoodSprites.Set(c.Banner, on ? "banner-on" : "banner");
                    Stand(c, i, on);
                }
                c.Plank.SetChosen(on);
                Letter(c);
            }
            if (_bold) LayBold();
            (_bold ? _columns[_chosen].Still.transform : _columns[_chosen].Figure.transform).SetAsLastSibling();   // the big one stands in front of its neighbours
        }

        static void Stand(Column c, int i, bool on)
        {
            WoodSprites.Part p = WoodSprites.Parts[Figure(ClassIds.All[i])];
            float h = on ? ChosenFigureH : FigureH, k = h / p.H, w = p.W * k;
            MenuUi.Place(c.Figure.rectTransform, c.X - w * 0.5f - p.L * k, FloorY - h - p.T * k, w + (p.L + p.R) * k, h + (p.T + p.B) * k);
        }

        static void Paint(Column c, bool focus)
        {
            c.Plank.Paint(focus, false, false);
            Letter(c);
        }

        static void Letter(Column c)
        {
            c.Plank.Letter(c.Name);
            c.Plank.Letter(c.Job);   // on the bold plate; the wood has it on paper
        }
    }
}
