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
    /// The demo build's class select: six fighters under six banners on one rail, a name plank and a one-line job each. The
    /// column under the pointer (or the keys) is the choice: a brighter banner, a bigger figure and a gold name plank.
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
            public Image Banner, Figure;
            public WoodSkin Plank;
            public Text Name;
            public float X;
        }

        readonly List<Column> _columns = new List<Column>();
        readonly List<ClassTile> _tiles = new List<ClassTile>();
        RectTransform _figures;
        int _chosen = -1;

        public IReadOnlyList<ClassTile> Tiles => _tiles;
        public ClassId Chosen => (ClassId)_chosen;

        public ClassRack(RectTransform page)
        {
            WoodSprites.Put(page, "Post L", "post-thin", 4f, 150f, 46f, 800f);
            WoodSprites.Put(page, "Post R", "post-thin", 1870f, 150f, 46f, 800f);
            WoodSprites.Put(page, "Rail", "rail", 10f, 166f, 1900f, 48f);
            RectTransform back = Layer(page, "Banners");
            _figures = Layer(page, "Figures");
            RectTransform front = Layer(page, "Names");
            for (int i = 0; i < ClassIds.All.Count; i++)
            {
                ClassId cls = ClassIds.All[i];
                float x = FirstX + i * ColumnW, cx = x + ColumnW * 0.5f;
                var c = new Column { X = cx };
                c.Banner = WoodSprites.Put(back, "Banner " + cls, "banner", cx - 125f, 205f);
                WoodSprites.Put(back, "Lashing L " + cls, "knot", cx - 125f + 4f, 173f);
                WoodSprites.Put(back, "Lashing R " + cls, "knot", cx + 125f - 44f, 173f);
                WoodSprites.Put(back, "Plinth " + cls, i % 2 == 0 ? "plinth-a" : "plinth-b", cx - 138f, 712f);
                c.Figure = WoodSprites.Put(_figures, "Figure " + cls, Figure(cls), 0f, 0f);

                RectTransform plank = MenuUi.Rt(front, "Name Plank " + cls);
                MenuUi.Place(plank, cx - 142f, 772f, 284f, 64f);
                c.Plank = WoodSkin.Dress(plank);
                c.Name = MenuUi.Label(plank, "Name", CMTokens.Display, 45, MenuLook.Cream, TextAnchor.MiddleCenter, 14f, 0f, 256f, 64f, KillWords.ClassName(cls));
                WoodSprites.Put(front, "Job Paper " + cls, "paper", cx - 138f, 852f);
                Text job = MenuUi.Label(front, "Job " + cls, CMTokens.Ui, 28, MenuLook.Dark, TextAnchor.MiddleCenter, cx - 126f, 856f, 252f, 78f, Jobs[i]);
                MenuUi.Fit(job, 20);

                // the whole column is the button: nothing of it is drawn, the parts above show its state
                VectorShape hit = MenuUi.Shape(page, "Class " + cls, ShapeKind.RoundRect, x + 6f, 214f, ColumnW - 12f, 728f, MenuLook.Ink, 8f, true);
                hit.Hidden = true;
                c.Tile = hit.gameObject.AddComponent<ClassTile>();
                c.Tile.transition = Selectable.Transition.None;
                c.Tile.targetGraphic = hit;
                c.Tile.Class = cls;
                c.Tile.Painted = focus => Paint(c, focus);
                _columns.Add(c);
                _tiles.Add(c.Tile);
            }
            RectTransform tag = MenuUi.Rt(front, "Start Here");
            MenuUi.Place(tag, 62f, 226f, 206f, 58f);
            tag.localRotation = Quaternion.Euler(0f, 0f, 5f);
            WoodSprites.Put(tag, "Paper", "paper", 0f, 0f, 206f, 58f);
            MenuUi.Label(tag, "Words", CMTokens.Display, 40, MenuLook.Dark, TextAnchor.MiddleCenter, 8f, 0f, 190f, 56f, StartHere);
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
                WoodSprites.Set(c.Banner, on ? "banner-on" : "banner");
                Stand(c, i, on);
                c.Plank.SetChosen(on);
                c.Plank.Letter(c.Name);
            }
            _columns[_chosen].Figure.transform.SetAsLastSibling();   // the big one stands in front of its neighbours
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
            c.Plank.Letter(c.Name);
        }
    }
}
