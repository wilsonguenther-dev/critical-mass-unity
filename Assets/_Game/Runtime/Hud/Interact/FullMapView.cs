using System;
using System.Globalization;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Hud.Interact
{
    /// <summary>What the pointer (or the controller reticle) is over on the full map.</summary>
    public enum MapHoverKind { None, Actor, Hill, Shrine, Kaiju, Base, Node, Ping }

    /// <summary>
    /// The full map: a large contained panel over a dimmed, still-running match. The shipped picture of
    /// the island (minimap@4x: 1:1 at 1080p at fit zoom, mipmapped when zoomed out), turned to the way the camera looks, live
    /// ground changes over it (MinimapGround: dug, built, broken), and markers from sim state through the
    /// minimap's projection (MinimapGeometry.Projection): both bases with their respawning allies and timers, the hill with its
    /// owner and capture share, the shrine, the egg or the Kaiju in its state with health, biomass and corruption sources,
    /// teammates as class badges with names and health pips, enemies only under the minimap's visibility rule
    /// (MapRules.Seen), pings, and the player's brass arrow. Zoom 1x..4x (wheel around the cursor, or triggers), pan (drag
    /// or right stick), hover or reticle tooltips (who, class, health, distance), an objective summary and a legend.
    ///
    /// Performance: markers are re-read from the sim at most every RefreshInterval (10 per second); between reads only a
    /// view change (zoom, pan) moves them. Fixed pools, cached strings, no allocation per frame. The texture is loaded on
    /// Show and released on Hide.
    /// </summary>
    public sealed class FullMapView
    {
        // layout in the 1920x1080 reference space (top-left origin, y down)
        public const float PanelX = 150f, PanelY = 54f, PanelW = 1620f, PanelH = 972f;
        public const float ViewX = 186f, ViewY = 132f, ViewW = 1000f, ViewH = 860f;
        public const float SideX = 1222f, SideW = 512f;
        /// <summary>Top of the one-line key hints: under the map frame (ViewY + ViewH + 6), above the panel's bottom edge.</summary>
        public const float HintsY = ViewY + ViewH + 8f;
        public const float MinZoom = 1f, MaxZoom = 4f;
        public const float RefreshInterval = 0.1f;
        public const int MaxActors = 64, MaxNodes = 48, MaxPings = PingBook.Capacity;
        /// <summary>Hover pick radius around a marker, in reference units.</summary>
        public const float HoverRadius = 22f;
        public const float PadPanSpeed = 900f, PadZoomRate = 1.8f;
        const int Pips = 4;

        /// <summary>The camera's heading now (<see cref="Aim"/>): the marks, the picture, the clicks, the zoom and the pan all use this one.</summary>
        MinimapProjection _proj;
        RectTransform _root, _space, _panel, _viewport, _mapLayer, _markers;
        RawImage _image;
        MinimapGround _ground;
        /// <summary>Batch 12 item P: the fog-of-war grey over the map image (shown only while the fog is drawn).</summary>
        global::CriticalMass.Runtime.View.Fog.FogMapLayer _fog;
        Texture2D _tex;
        int _tier = 2;

        float _zoom = 1f;
        Vector2 _centre;          // map pixel (1x) at the viewport centre
        float _fit;
        bool _viewDirty = true;
        float _nextRefresh;
        public int Refreshes { get; private set; }

        public bool IsOpen => _root != null && _root.gameObject.activeSelf;
        public bool Built => _root != null;
        public float Zoom => _zoom;
        public float Scale => _fit * _zoom;
        public Vector2 Centre => _centre;
        public RectTransform Viewport => _viewport;
        public RectTransform Panel => _panel;
        public Texture Texture => _image != null ? _image.texture : null;
        /// <summary>The island's picture as it lies on the map (tests).</summary>
        public RectTransform Picture => _image != null ? _image.rectTransform : null;

        // ---------------------------------------------------------------- markers

        sealed class ActorMarker
        {
            public RectTransform Rt;
            public VectorShape Disc;
            public HudIcon Badge;
            public Text Name, Timer;
            public readonly VectorShape[] Pips = new VectorShape[FullMapView.Pips];
            public bool Shown, Respawning, Enemy;
            public int RespawnSlot;
            public double X, Z;
            public int Cls = -1, Team = -1;
        }

        readonly ActorMarker[] _actors = new ActorMarker[MaxActors];
        readonly RectTransform[] _nodes = new RectTransform[MaxNodes];
        readonly VectorShape[] _nodeDots = new VectorShape[MaxNodes];
        readonly bool[] _nodeShown = new bool[MaxNodes];
        readonly RectTransform[] _pings = new RectTransform[MaxPings];
        readonly CanvasGroup[] _pingGroups = new CanvasGroup[MaxPings];
        readonly VectorShape[] _pingShapes = new VectorShape[MaxPings];
        readonly Text[] _pingWords = new Text[MaxPings];
        readonly int[] _pingSerial = new int[MaxPings];
        readonly RectTransform[] _bases = new RectTransform[2];
        RectTransform _hill, _shrine, _kaiju, _you, _youFacing, _reticle;
        VectorShape _hillDisc, _hillShare, _kaijuHp;
        HudIcon _kaijuIcon;
        Text _hillA, _hillC, _kaijuWord;
        double _youX, _youZ, _kaijuX, _kaijuZ;
        bool _youShown;
        World _world;
        int _me;
        readonly HudState _state = new HudState();

        // side column
        Text _scoreA, _scoreC, _clock, _kaijuState, _allyA, _allyC, _closeKey, _hints;
        VectorShape _hillBar, _allyBar;
        readonly VectorShape[] _rage = new VectorShape[5];
        VectorShape _corruptBar;   // the demo has it in place of the five marks
        Text _corruptWord, _corruptHead;

        // map tooltip (fixed fields, value strings from caches)
        RectTransform _tip;
        VectorShape _tipPanel;
        Text _tipTitle, _tipSub, _tipL1, _tipA1, _tipSep1, _tipB1, _tipL2, _tipA2;
        public MapHoverKind HoverKind { get; private set; }
        public int HoverIndex { get; private set; } = -1;

        static readonly string[] ClassUpper = CriticalMass.Runtime.Hud.GameHud.ClassNames;   // all six (a Healer read BUILDER)
        static readonly string[,] ClassTeam = BuildClassTeam();
        static readonly string[] Metres = BuildTable(1000, "m");
        static readonly string[] Seconds = BuildTable(100, "s");
        static readonly string[] PlaceUpper = BuildPlaceUpper();
        static readonly string[] RespawnClass = Array.ConvertAll(ClassUpper, n => "RESPAWNING · " + n);

        static string[,] BuildClassTeam()
        {
            var a = new string[ClassUpper.Length, 2];
            for (int c = 0; c < ClassUpper.Length; c++)
            {
                a[c, 0] = ClassUpper[c] + " · AZURE";
                a[c, 1] = ClassUpper[c] + " · CRIMSON";
            }
            return a;
        }

        static string[] BuildTable(int n, string suffix)
        {
            var a = new string[n];
            for (int i = 0; i < n; i++) a[i] = i.ToString(CultureInfo.InvariantCulture) + suffix;
            return a;
        }

        static string[] BuildPlaceUpper()
        {
            var a = new string[PingWords.Places.Length];
            for (int i = 0; i < a.Length; i++) a[i] = "YOU · " + PingWords.Places[i].ToUpperInvariant();
            return a;
        }

        static Color Navy => CMTokens.VoidNavy.Color;
        static Color Cream => CMTokens.WarmCream.Color;
        static Color Brass => CMTokens.ToolBrass.Color;
        static Color Sky => CMTokens.ParseHex("#1E2D4A");

        /// <summary>The demo is watched at 720p too: its small words are the size of the match boxes' words.</summary>
        static int Small => Demo.DemoBuild.On ? 24 : UiScale.TypeSmall;
        static int Least => Demo.DemoBuild.On ? 22 : UiScale.TypeMin;
        const int TagPx = 20;

        /// <summary>A line of the side column. Its middle stays where it is when its letters grow.</summary>
        Text Side(string name, Typeface face, int size, Color c, TextAnchor anchor, float x, float y, float w, float h, string text)
        {
            float grow = Demo.DemoBuild.On ? Mathf.Max(0f, size * 1.4f - h) * 0.5f : 0f;
            return MenuUi.Label(_space, name, face, size, c, anchor, x, y - grow, w, h + 2f * grow, text, 2f);
        }

        /// <summary>The words at a mark on the map.</summary>
        static Text Tag(Transform mark, string name, Typeface face, Color c, TextAnchor anchor, float x, float y, float w, float h, string text, int min)
        {
            if (!Demo.DemoBuild.On) return MenuUi.Fit(MenuUi.Label(mark, name, face, UiScale.TypeMin, c, anchor, x, y, w, h, text, 2f), min);
            float wide = w * 1.4f, left = anchor == TextAnchor.MiddleLeft ? x : x - (wide - w) * 0.5f;
            return MenuUi.Fit(MenuUi.Label(mark, name, face, TagPx, c, anchor, left, y - 4f, wide, h + 8f, text, 2f), 16);
        }

        // ---------------------------------------------------------------- build

        /// <summary>Builds the whole panel once under the canvas root (hidden). The texture is not loaded until Show.</summary>
        public void Build(RectTransform canvasRoot, int iconTier)
        {
            if (_root != null) return;
            _tier = iconTier;
            _root = MenuUi.Rt(canvasRoot, "Full Map");
            MenuUi.Stretch(_root);
            InteractUi.Wash(_root, "Dim", 0.6f);
            _space = MenuUi.Rt(_root, "Space");
            _space.anchorMin = _space.anchorMax = _space.pivot = new Vector2(0.5f, 0.5f);
            _space.sizeDelta = new Vector2(HudLayout.RefW, HudLayout.RefH);

            TvSpace.Add(_space, 1f);   // the panel is inside the edge as it is; only its small words grow
            BuildFrame();

            // viewport: sky behind, the masked map layer, then the marker layer (unscaled, centre origin)
            VectorShape frame = MenuUi.Shape(_space, "Map Frame", ShapeKind.RoundRect, ViewX - 6f, ViewY - 6f, ViewW + 12f, ViewH + 12f, Sky, 14f);
            frame.OutlinePx = 4f;
            frame.RimPx = 2f;
            _viewport = MenuUi.Rt(_space, "Viewport");
            MenuUi.Place(_viewport, ViewX, ViewY, ViewW, ViewH);
            _viewport.gameObject.AddComponent<RectMask2D>();
            _mapLayer = MenuUi.Rt(_viewport, "Map Layer");
            _mapLayer.anchorMin = _mapLayer.anchorMax = new Vector2(0.5f, 0.5f);
            _mapLayer.pivot = new Vector2(0f, 1f);
            RectTransform picture = MenuUi.Rt(_mapLayer, "Picture");
            picture.anchorMin = picture.anchorMax = picture.pivot = new Vector2(0f, 1f);
            _image = picture.gameObject.AddComponent<RawImage>();
            _image.raycastTarget = false;
            RectTransform g = MenuUi.Rt(_mapLayer, "Ground Changes");
            MenuUi.Stretch(g);
            _ground = g.gameObject.AddComponent<MinimapGround>();
            _ground.raycastTarget = false;
            // Batch 12 item P: the fog-of-war grey over the image and ground changes, under every marker (pans and zooms with the map)
            RectTransform fg = MenuUi.Rt(_mapLayer, "Fog Of War");
            MenuUi.Stretch(fg);
            _fog = fg.gameObject.AddComponent<global::CriticalMass.Runtime.View.Fog.FogMapLayer>();
            _markers = MenuUi.Rt(_viewport, "Markers");
            MenuUi.Stretch(_markers);
            Aim();

            BuildMarkers();
            using (MenuLook.Begin())
            {
                BuildSide();
                BuildTip();
            }
            _scoreA.color = _allyA.color = CMTokens.Azure.Color;   // the wood look makes new letters cream
            _scoreC.color = _allyC.color = CMTokens.CrimsonInk.Color;
            ApplyView();
            _root.gameObject.SetActive(false);
        }

        /// <summary>
        /// Takes the camera's heading. The shipped picture was drawn for another one, so it is laid turned; everything on top is
        /// drawn for this one. (A picture asked for at this heading is drawn on another thread and is not there yet when the map
        /// opens: the shipped one stood in for it, unturned, a quarter turn away from every mark.)
        /// </summary>
        void Aim()
        {
            if (_proj == MinimapGeometry.Projection) return;
            _proj = MinimapGeometry.Projection;
            _mapLayer.sizeDelta = new Vector2(_proj.Width, _proj.Height);
            RectTransform picture = _image.rectTransform;
            picture.sizeDelta = new Vector2(MinimapGeometry.Shipped.Width, MinimapGeometry.Shipped.Height);
            MinimapGeometry.Lay(MinimapGeometry.Shipped, _proj, out Vector2 corner, out float turn);
            picture.anchoredPosition = new Vector2(corner.x, -corner.y);
            picture.localEulerAngles = new Vector3(0f, 0f, turn);
            _ground.Bind(_proj, MinimapGeometry.BakedMap);
            _fog.Bind(_proj);
            _fit = Mathf.Min(ViewW / _proj.Width, ViewH / _proj.Height);
            _centre = new Vector2(_proj.Width * 0.5f, _proj.Height * 0.5f);
            _viewDirty = true;
        }

        RectTransform _closeChip;

        /// <summary>The panel, its title and the close chip: wood in the demo build. The map and its marks look the same everywhere.</summary>
        void BuildFrame()
        {
            using MenuLook.Scope look = MenuLook.Begin();
            VectorShape panel = MenuUi.Panel(_space, "Panel", PanelX, PanelY, PanelW, PanelH);
            _panel = panel.rectTransform;
            MenuUi.Label(_space, "Title", CMTokens.Display, UiScale.TypeLead, Cream, TextAnchor.MiddleLeft, ViewX, PanelY + 18f, 700f, 56f, "BASIN MAP", 3f);
            VectorShape chip = MenuUi.Shape(_space, "Close Chip", ShapeKind.RoundRect, PanelX + PanelW - 36f - 220f, PanelY + 24f, 220f, 46f, Navy, -1f);
            chip.RimColor = Cream;
            _closeChip = chip.rectTransform;
            _closeKey = MenuUi.Label(chip.transform, "Label", CMTokens.Ui, Small, Cream, TextAnchor.MiddleCenter, 0f, 0f, 220f, 46f, "M  CLOSE", 2f);
        }

        void BuildMarkers()
        {
            for (int i = 0; i < MaxNodes; i++)
            {
                RectTransform rt = InteractUi.Centred(_markers, "Node " + i, 14f, 14f);
                VectorShape d = MenuUi.Shape(rt, "Dot", ShapeKind.Circle, 0f, 0f, 14f, 14f, CMTokens.Biomass.Color, 8f);
                d.OutlinePx = 2f;
                d.RimPx = 0f;
                _nodes[i] = rt;
                _nodeDots[i] = d;
                rt.gameObject.SetActive(false);
            }
            for (int t = 0; t < 2; t++)
            {
                RectTransform b = InteractUi.Centred(_markers, (TeamId)t + " Base", 36f, 36f);
                HudIcon icon = HudIcon.Make(b, "Banner", 0f, 0f, 36f, 36f);
                icon.Set(UiIcons.Banner[t], _tier);
                Tag(b, "Label", CMTokens.Ui, Cream, TextAnchor.MiddleCenter, -42f, 36f, 120f, 18f, t == 0 ? "AZURE BASE" : "CRIMSON BASE", 14);
                _bases[t] = b;
            }
            _hill = InteractUi.Centred(_markers, "Hill", 48f, 48f);
            _hillShare = MenuUi.Shape(_hill, "Capture Share", ShapeKind.Pie, -6f, -6f, 60f, 60f, CMTokens.Azure.Color, 8f);
            _hillShare.EmptyColor = CMTokens.Crimson.Color;
            _hillShare.Fill01 = 0.5f;
            _hillDisc = MenuUi.Shape(_hill, "Owner", ShapeKind.Circle, 4f, 4f, 40f, 40f, Navy, 8f);
            HudIcon crown = HudIcon.Make(_hill, "Crown", 10f, 10f, 28f, 28f);
            crown.Set(UiIcons.MapCrown, _tier);
            Tag(_hill, "Label", CMTokens.Ui, Cream, TextAnchor.MiddleCenter, -36f, 56f, 120f, 18f, "HILL", 14);
            _hillA = MenuUi.Label(_hill, "On Hill Azure", CMTokens.Mono, Small, CMTokens.Azure.Color, TextAnchor.MiddleRight, -46f, 7f, 40f, 34f, "0", 2.5f);
            _hillC = MenuUi.Label(_hill, "On Hill Crimson", CMTokens.Mono, Small, CMTokens.CrimsonInk.Color, TextAnchor.MiddleLeft, 54f, 7f, 40f, 34f, "0", 2.5f);

            _shrine = InteractUi.Centred(_markers, "Shrine", 30f, 30f);
            VectorShape sh = MenuUi.Shape(_shrine, "Shrine", ShapeKind.Hexagon, 0f, 0f, 30f, 30f, Navy, 8f);
            sh.RimColor = CMTokens.EggSeam.Color;
            Tag(_shrine, "Label", CMTokens.Ui, Cream, TextAnchor.MiddleCenter, -45f, -20f, 120f, 18f, "SHRINE", 13);

            _kaiju = InteractUi.Centred(_markers, "Kaiju", 40f, 40f);
            _kaijuIcon = HudIcon.Make(_kaiju, "Icon", 0f, 0f, 40f, 40f);
            _kaijuIcon.Set(UiIcons.MapEgg, _tier);
            _kaijuHp = MenuUi.Shape(_kaiju, "Health", ShapeKind.RoundRect, -4f, 42f, 48f, 7f, CMTokens.MeterOrange.Color, -1f);
            _kaijuHp.EmptyColor = CMTokens.MeterEmpty.Color;
            _kaijuHp.OutlinePx = 1.5f;
            _kaijuHp.RimPx = 0f;
            _kaijuWord = Tag(_kaiju, "Word", CMTokens.Ui, Cream, TextAnchor.MiddleCenter, -40f, 50f, 120f, 18f, "EGG", 14);

            for (int i = 0; i < MaxActors; i++)
            {
                var m = new ActorMarker();
                m.Rt = InteractUi.Centred(_markers, "Unit " + i, 26f, 26f);
                m.Disc = MenuUi.Shape(m.Rt, "Disc", ShapeKind.Circle, 0f, 0f, 26f, 26f, CMTokens.Azure.Color, 8f);
                m.Disc.OutlinePx = 2f;
                m.Disc.RimPx = 0f;
                m.Badge = HudIcon.Make(m.Rt, "Badge", 2f, 2f, 22f, 22f);
                for (int p = 0; p < Pips; p++)
                {
                    VectorShape pip = MenuUi.Shape(m.Rt, "Pip " + p, ShapeKind.RoundRect, -1f + p * 7.5f, 28f, 6f, 5f, Cream, 1f);
                    pip.OutlinePx = 1f;
                    pip.RimPx = 0f;
                    m.Pips[p] = pip;
                }
                m.Name = Tag(m.Rt, "Name", CMTokens.Ui, Cream, TextAnchor.MiddleCenter, -37f, 33f, 100f, 16f, "", 12);
                m.Timer = Tag(m.Rt, "Timer", CMTokens.Mono, Cream, TextAnchor.MiddleCenter, -12f, -18f, 50f, 18f, "", 14);
                m.Rt.gameObject.SetActive(false);
                _actors[i] = m;
            }

            for (int i = 0; i < MaxPings; i++)
            {
                RectTransform rt = InteractUi.Centred(_markers, "Ping " + i, 34f, 34f);
                _pingGroups[i] = rt.gameObject.AddComponent<CanvasGroup>();
                _pingGroups[i].blocksRaycasts = false;
                _pingShapes[i] = MenuUi.Shape(rt, "Shape", ShapeKind.TriangleDown, 0f, 0f, 34f, 34f, CMTokens.MeterOrange.Color, 6f);
                _pingWords[i] = Tag(rt, "Word", CMTokens.Ui, Cream, TextAnchor.MiddleCenter, -53f, 36f, 140f, 18f, "", 14);
                _pings[i] = rt;
                rt.gameObject.SetActive(false);
            }

            _you = InteractUi.Centred(_markers, "You", 30f, 30f);
            _youFacing = InteractUi.Centred(_you, "Facing", 30f, 30f);
            VectorShape arrow = MenuUi.Shape(_youFacing, "Arrow", ShapeKind.TriangleRight, 24f, 7f, 16f, 16f, Brass, 2f);
            arrow.OutlinePx = 2f;
            arrow.RimPx = 0f;
            HudIcon you = HudIcon.Make(_you, "Marker", 0f, 0f, 30f, 30f);
            you.Set(UiIcons.You, _tier);
            Tag(_you, "Label", CMTokens.Ui, Brass, TextAnchor.MiddleLeft, 34f, -10f, 60f, 18f, "YOU", 14);
            _you.gameObject.SetActive(false);

            _reticle = InteractUi.Centred(_markers, "Reticle", 40f, 40f);
            VectorShape ring = MenuUi.Shape(_reticle, "Ring", ShapeKind.Circle, 0f, 0f, 40f, 40f, new Color(0, 0, 0, 0), 8f);
            ring.OutlinePx = 3f;
            ring.RimPx = 2f;
            ring.RimColor = Brass;
            _reticle.gameObject.SetActive(false);
        }

        void BuildSide()
        {
            float x = SideX, w = SideW;
            MenuUi.Label(_space, "Objectives", CMTokens.Display, UiScale.TypeBody, Brass, TextAnchor.MiddleLeft, x, ViewY - 4f, w, 34f, "OBJECTIVES", 2f);
            Side("Hill Head", CMTokens.Ui, Small, Cream, TextAnchor.MiddleLeft, x, ViewY + 38f, w, 24f, "HILL SECONDS");
            _scoreA = MenuUi.Label(_space, "Score Azure", CMTokens.Mono, UiScale.TypeLead, CMTokens.Azure.Color, TextAnchor.MiddleLeft, x, ViewY + 62f, 200f, 50f, "0", 3f);
            _scoreC = MenuUi.Label(_space, "Score Crimson", CMTokens.Mono, UiScale.TypeLead, CMTokens.CrimsonInk.Color, TextAnchor.MiddleRight, x + w - 200f, ViewY + 62f, 200f, 50f, "0", 3f);
            MenuUi.Fit(Side("Azure Word", CMTokens.Ui, Least, Cream, TextAnchor.MiddleLeft, x + 110f, ViewY + 72f, 120f, 30f, "AZURE"), 15);
            MenuUi.Fit(Side("Crimson Word", CMTokens.Ui, Least, Cream, TextAnchor.MiddleRight, x + w - 230f, ViewY + 72f, 120f, 30f, "CRIMSON"), 15);
            _hillBar = MenuUi.Shape(_space, "Hill Share", ShapeKind.RoundRect, x, ViewY + 118f, w, 20f, CMTokens.Azure.Color, -1f);
            _hillBar.EmptyColor = CMTokens.Crimson.Color;
            _hillBar.Fill01 = 0.5f;

            Side("Kaiju Head", CMTokens.Ui, Small, Cream, TextAnchor.MiddleLeft, x, ViewY + 156f, 200f, 24f, "KAIJU");
            _kaijuState = Side("Kaiju State", CMTokens.Display, Small, Cream, TextAnchor.MiddleRight, x + 160f, ViewY + 154f, w - 160f, 28f, "EGG");
            MenuUi.Fit(Side("Allegiance Head", CMTokens.Ui, Least, Cream, TextAnchor.MiddleLeft, x, ViewY + 186f, 200f, 22f, Demo.DemoBuild.On ? DemoHudWords.FedBy : "ALLEGIANCE"), 15);
            _allyA = Side("Allegiance Azure", CMTokens.Mono, Small, CMTokens.Azure.Color, TextAnchor.MiddleLeft, x + 150f, ViewY + 186f, 90f, 22f, "0");
            _allyC = Side("Allegiance Crimson", CMTokens.Mono, Small, CMTokens.CrimsonInk.Color, TextAnchor.MiddleRight, x + w - 90f, ViewY + 186f, 90f, 22f, "0");
            _allyBar = MenuUi.Shape(_space, "Allegiance Bar", ShapeKind.RoundRect, x, ViewY + 214f, w, 18f, CMTokens.Azure.Color, -1f);
            _allyBar.EmptyColor = CMTokens.Crimson.Color;
            _allyBar.Fill01 = 0.5f;
            if (Demo.DemoBuild.On)
            {
                // the same bar and number as in the kaiju's box of the match
                _corruptHead = Side("Corruption Head", CMTokens.Ui, Least, Cream, TextAnchor.MiddleLeft, x, ViewY + 240f, 150f, 26f, "CORRUPTION");
                _corruptBar = MenuUi.Shape(_space, "Corruption Bar", ShapeKind.RoundRect, x + 160f, ViewY + 244f, w - 230f, 18f, CMTokens.Corruption.Color, -1f);
                _corruptBar.EmptyColor = CMTokens.MeterEmpty.Color;
                _corruptBar.Fill01 = 0f;
                _corruptWord = Side("Corruption", CMTokens.Mono, Small, Cream, TextAnchor.MiddleRight, x + w - 64f, ViewY + 240f, 64f, 26f, "0");
            }
            else MenuUi.Fit(Side("Rage Head", CMTokens.Ui, Least, Cream, TextAnchor.MiddleLeft, x, ViewY + 242f, 120f, 22f, "WILD"), 15);
            for (int i = 0; i < _rage.Length && _corruptBar == null; i++)
            {
                VectorShape p = MenuUi.Shape(_space, "Rage " + i, ShapeKind.TriangleDown, x + 70f + i * 26f, ViewY + 244f, 22f, 18f, CMTokens.MeterEmpty.Color, 4f);
                p.OutlinePx = 2f;
                p.RimPx = 0f;
                _rage[i] = p;
            }
            Side("Time Head", CMTokens.Ui, Small, Cream, TextAnchor.MiddleLeft, x, ViewY + 284f, 200f, 24f, "TIME LEFT");
            _clock = MenuUi.Label(_space, "Clock", CMTokens.Mono, UiScale.TypeLead, Cream, TextAnchor.MiddleRight, x + w - 220f, ViewY + 274f, 220f, 46f, "8:00", 3f);

            // legend
            float ly = ViewY + 344f;
            MenuUi.Label(_space, "Legend", CMTokens.Display, UiScale.TypeBody, Brass, TextAnchor.MiddleLeft, x, ly, w, 30f, "LEGEND", 2f);
            ly += 38f;
            bool plain = Demo.DemoBuild.On;
            float step = plain ? 36f : 32f;
            LegendIcon(x, ly, UiIcons.You, "You and where you face"); ly += step;
            LegendDisc(x, ly, CMTokens.Azure.Color, "Your team: class, name, health"); ly += step;
            LegendDisc(x, ly, CMTokens.Crimson.Color, "Enemy, seen near a teammate"); ly += step;
            LegendDisc(x, ly, CMTokens.Stone.Color, plain ? "Knocked out, seconds until back" : "Respawning at base, seconds left"); ly += step;
            LegendIcon(x, ly, UiIcons.MapCrown, plain ? "The hill and who holds it" : "The hill: owner and capture share"); ly += step;
            LegendIcon(x, ly, UiIcons.MapEgg, "Egg at the shrine, then the Kaiju"); ly += step;
            LegendIcon(x, ly, UiIcons.Banner[0], plain ? "Base: where a team starts" : "Base: spawn and safe ground"); ly += step;
            _bioWord = LegendDisc(x, ly, CMTokens.Biomass.Color, SourceWords(false, false, plain)); ly += step;
            _darkWord = LegendDisc(x, ly, CMTokens.Corruption.Color, SourceWords(true, false, plain)); ly += step;
            if (!plain)
            {
                VectorShape ping = MenuUi.Shape(_space, "Legend Ping", ShapeKind.TriangleDown, x + 2f, ly + 2f, 22f, 22f, CMTokens.MeterOrange.Color, 4f);
                ping.RimPx = 0f;
                MenuUi.Label(_space, "Legend Ping Word", CMTokens.Ui, UiScale.TypeMin, Cream, TextAnchor.MiddleLeft, x + 38f, ly, w - 38f, 26f, "Ping: attack, on my way, defend, help", 2f);
            }

            // Integration batch 4: the key hints are one line in the strip under the map frame, so the side column's
            // mechanics and depth legend rows (MechanicsHud, DepthHud) never run into them.
            _hints = MenuUi.Label(_space, "Hints", CMTokens.Ui, plain ? 20 : UiScale.TypeMin, CMTokens.WithAlpha(Cream, 0.85f), TextAnchor.MiddleCenter, ViewX, HintsY - 2f, ViewW, 28f, "", 2f);
        }

        void LegendIcon(float x, float y, string icon, string word)
        {
            HudIcon i = HudIcon.Make(_space, "Legend " + word, x, y, 26f, 26f);
            i.Set(icon, _tier);
            Side("Legend Word " + word, CMTokens.Ui, Least, Cream, TextAnchor.MiddleLeft, x + 38f, y, SideW - 38f, 26f, word);
        }

        Text _bioWord, _darkWord;

        /// <summary>The list's words for a source, before and after the hatch.</summary>
        public static string SourceWords(bool dark, bool hatched, bool demo) => demo ? DemoHudWords.Source(dark, hatched)
            : dark ? (hatched ? "Corruption: no egg to feed" : "Corruption source (can turn it wild)") : hatched ? "Biomass: no egg to feed" : "Biomass source (feeds allegiance)";

        /// <summary>What the map says over a source when it is pointed at.</summary>
        public static string SourceHover(bool dark, bool hatched, bool demo) => hatched ? DemoHudWords.NoEggHover
            : dark ? "CAN TURN THE EGG WILD" : demo ? DemoHudWords.FeedsEgg : "FEEDS THE KAIJU'S ALLEGIANCE";

        Text LegendDisc(float x, float y, Color c, string word)
        {
            VectorShape d = MenuUi.Shape(_space, "Legend " + word, ShapeKind.Circle, x + 3f, y + 3f, 20f, 20f, c, 8f);
            d.OutlinePx = 2f;
            d.RimPx = 0f;
            return Side("Legend Word " + word, CMTokens.Ui, Least, Cream, TextAnchor.MiddleLeft, x + 38f, y, SideW - 38f, 26f, word);
        }

        void BuildTip()
        {
            float k = Demo.DemoBuild.On ? 1.3f : 1f, w = 300f * k, h = 128f * k;
            Text Line(string name, Typeface face, int size, Color c, TextAnchor anchor, float x, float y, float wide, float high) =>
                MenuUi.Label(_tip, name, face, Mathf.RoundToInt(size * k), c, anchor, x * k, y * k, wide * k, high * k, "", 2f);
            _tip = InteractUi.Floating(_space, "Map Tooltip", w, h);
            _tipPanel = MenuUi.Panel(_tip, "Panel", 0f, 0f, w, h);
            _tipTitle = Line("Title", CMTokens.Display, UiScale.TypeSmall, Cream, TextAnchor.MiddleLeft, 16f, 10f, 268f, 28f);
            _tipSub = MenuUi.Fit(Line("Sub", CMTokens.Ui, UiScale.TypeMin, Brass, TextAnchor.MiddleLeft, 16f, 38f, 268f, 22f), 15);
            _tipL1 = MenuUi.Fit(Line("Line 1", CMTokens.Ui, UiScale.TypeMin, Cream, TextAnchor.MiddleLeft, 16f, 64f, 120f, 24f), 15);
            _tipA1 = Line("Value 1a", CMTokens.Mono, UiScale.TypeSmall, Cream, TextAnchor.MiddleRight, 136f, 64f, 64f, 24f);
            _tipSep1 = Line("Value 1 sep", CMTokens.Mono, UiScale.TypeSmall, Cream, TextAnchor.MiddleCenter, 200f, 64f, 24f, 24f);
            _tipB1 = Line("Value 1b", CMTokens.Mono, UiScale.TypeSmall, Cream, TextAnchor.MiddleLeft, 224f, 64f, 64f, 24f);
            _tipL2 = MenuUi.Fit(Line("Line 2", CMTokens.Ui, UiScale.TypeMin, Cream, TextAnchor.MiddleLeft, 16f, 92f, 120f, 24f), 15);
            _tipA2 = Line("Value 2", CMTokens.Mono, UiScale.TypeSmall, Cream, TextAnchor.MiddleRight, 136f, 92f, 152f, 24f);
            _tip.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- open, close

        /// <summary>Loads the picture, shows the panel and reads the sim at once.</summary>
        public void Show(World w, int me, Texture hudTexture)
        {
            if (_root == null) return;
            _hudTexture = hudTexture;
            Aim();
            if (_tex == null) _tex = Resources.Load<Texture2D>("UI/Minimap/minimap@4x");
            _image.texture = _tex;
            _root.gameObject.SetActive(true);
            _viewDirty = true;
            if (w != null) Refresh(w, me);
            Reposition();
        }

        Texture _hudTexture;

        /// <summary>Hides the panel and releases the texture (unless the HUD minimap is drawing the same asset).</summary>
        public void Hide()
        {
            if (_root == null) return;
            _root.gameObject.SetActive(false);
            HoverKind = MapHoverKind.None;
            HoverIndex = -1;
            if (_tip != null) _tip.gameObject.SetActive(false);
            if (_image != null) _image.texture = null;
            if (_tex != null && !ReferenceEquals(_tex, _hudTexture)) Resources.UnloadAsset(_tex);
            _tex = null;
        }

        // ---------------------------------------------------------------- view transform

        /// <summary>Map pixel (1x, top-left origin, y down) to viewport units (centre origin, y up) at the current view.</summary>
        public Vector2 MapPxToView(Vector2 px)
        {
            float k = _fit * _zoom;
            return new Vector2(k * (px.x - _centre.x), -k * (px.y - _centre.y));
        }

        public Vector2 ViewToMapPx(Vector2 v)
        {
            float k = _fit * _zoom;
            return new Vector2(v.x / k + _centre.x, _centre.y - v.y / k);
        }

        /// <summary>Sim point to viewport units through the minimap's projection.</summary>
        public Vector2 SimToView(double x, double z) => MapPxToView(_proj.ToPixel(x, z));

        public void ViewToSim(Vector2 v, out double x, out double z)
        {
            Vector2 px = ViewToMapPx(v);
            _proj.ToSim(px.x, px.y, 1, out x, out z);
        }

        public static bool InsideView(Vector2 v) => Mathf.Abs(v.x) <= ViewW * 0.5f && Mathf.Abs(v.y) <= ViewH * 0.5f;

        /// <summary>Sets zoom and centre (clamped so the map always covers the viewport where it can).</summary>
        public void SetView(float zoom, Vector2 centre)
        {
            _zoom = Mathf.Clamp(zoom, MinZoom, MaxZoom);
            _centre = centre;
            ClampCentre();
            _viewDirty = true;
        }

        /// <summary>Zooms by factor keeping the map point under viewport point v fixed.</summary>
        public void ZoomAt(float factor, Vector2 v)
        {
            Vector2 p = ViewToMapPx(v);
            _zoom = Mathf.Clamp(_zoom * factor, MinZoom, MaxZoom);
            float k = _fit * _zoom;
            _centre = new Vector2(p.x - v.x / k, p.y + v.y / k);
            ClampCentre();
            _viewDirty = true;
        }

        /// <summary>Pans by a viewport-unit delta (the map follows the drag).</summary>
        public void PanBy(Vector2 dv)
        {
            float k = _fit * _zoom;
            _centre = new Vector2(_centre.x - dv.x / k, _centre.y + dv.y / k);
            ClampCentre();
            _viewDirty = true;
        }

        void ClampCentre()
        {
            float k = _fit * _zoom;
            float hw = ViewW * 0.5f / k, hh = ViewH * 0.5f / k;
            _centre.x = _proj.Width <= 2f * hw ? _proj.Width * 0.5f : Mathf.Clamp(_centre.x, hw, _proj.Width - hw);
            _centre.y = _proj.Height <= 2f * hh ? _proj.Height * 0.5f : Mathf.Clamp(_centre.y, hh, _proj.Height - hh);
        }

        void ApplyView()
        {
            float k = _fit * _zoom;
            _mapLayer.localScale = new Vector3(k, k, 1f);
            _mapLayer.anchoredPosition = new Vector2(-k * _centre.x, k * _centre.y);
        }

        // ---------------------------------------------------------------- per frame

        /// <summary>Per frame while open: re-reads the sim at most every RefreshInterval, re-places markers on a view change.</summary>
        public void Tick(World w, int me, float now)
        {
            if (!IsOpen) return;
            if (w != null && now >= _nextRefresh)
            {
                _nextRefresh = now + RefreshInterval;
                Refresh(w, me);
                _viewDirty = true;
            }
            if (_viewDirty) Reposition();
        }

        /// <summary>Reads the sim into the marker pools (positions cached as sim points). Allocation-free.</summary>
        public void Refresh(World w, int me)
        {
            if (_root == null || w == null) return;
            Refreshes++;
            _world = w;
            _me = me;
            if (Demo.DemoBuild.On) View.Mechanics.DepthNames.Bind(w);
            HudBinder.Read(w, me, _state);
            HudState s = _state;
            MapDef map = w.Map;
            _ground.Watch(map, w.GridVersion);
            if (_fog != null) _fog.Sync();
            TeamId mine = s.HasPlayer ? s.Team : TeamId.Azure;

            // side column
            HudText.Set(_scoreA, NumberCache.Int(s.ScoreAzure));
            HudText.Set(_scoreC, NumberCache.Int(s.ScoreCrimson));
            _hillBar.Fill01 = s.HillShareAzure;
            HudText.Set(_clock, s.FreePlay ? DemoHudWords.FreePlay : ClockWords(s.ClockRemaining));
            _clock.color = !s.FreePlay && s.ClockRemaining <= 60 ? Brass : Cream;
            float allyTotal = s.AllegianceAzure + s.AllegianceCrimson;
            _allyBar.Fill01 = allyTotal > 1e-4f ? s.AllegianceAzure / allyTotal : 0.5f;
            HudText.Set(_allyA, NumberCache.Int(Mathf.RoundToInt(s.AllegianceAzure)));
            HudText.Set(_allyC, NumberCache.Int(Mathf.RoundToInt(s.AllegianceCrimson)));
            if (_corruptBar != null)
            {
                bool open = DemoHooks.CorruptionOpen(w);   // after the hatch it can change nothing any more
                DemoHudUi.Show(_corruptBar, open);
                DemoHudUi.Show(_corruptWord, open);
                DemoHudUi.Show(_corruptHead, open);
                int c = DemoHooks.CorruptionNumber(w);
                _corruptBar.Fill01 = c / (float)DemoHooks.CorruptionMax;
                HudText.Set(_corruptWord, NumberCache.Int(c));
            }
            int rage = Mathf.FloorToInt(s.Instability01 * _rage.Length + 1e-4f);
            for (int i = 0; i < _rage.Length && _corruptBar == null; i++) _rage[i].SetFill(i < rage ? CMTokens.Meat.Color : CMTokens.MeterEmpty.Color);
            bool egg = !s.Hatched || s.Kaiju == KaijuState.Egg;
            HudText.Set(_kaijuState, KaijuWord(s, egg));
            _kaijuState.color = KaijuColour(s.Kaiju, egg);

            // hill
            _hillDisc.SetFill(s.HillColour == HillState.Azure ? CMTokens.Azure.Color : s.HillColour == HillState.Crimson ? CMTokens.Crimson.Color :
                s.Hill == HillState.Contested ? CMTokens.Stone.Color : Navy);
            _hillShare.Fill01 = s.HillShareAzure;
            HudText.Set(_hillA, NumberCache.Int(s.OnHillAzure));
            HudText.Set(_hillC, NumberCache.Int(s.OnHillCrimson));

            // kaiju or egg
            _kaijuIcon.Set(egg ? UiIcons.EggFor(UiIcons.MapEgg, View.Art.NewKaijuEgg.Purple(w)) : s.Kaiju == KaijuState.Azure ? UiIcons.Adult[1] : s.Kaiju == KaijuState.Crimson ? UiIcons.Adult[2] :
                s.Kaiju == KaijuState.Berserk ? UiIcons.Adult[3] : NewMenuPictures.NoSide, _tier);
            _kaijuX = egg ? map.Shrine.X : w.Kaiju.X;
            _kaijuZ = egg ? map.Shrine.Z : w.Kaiju.Z;
            _kaijuHp.Fill01 = s.KaijuMeter01;
            _kaijuHp.SetFill(egg ? CMTokens.EggSeam.Color : s.Kaiju == KaijuState.Berserk ? CMTokens.Corruption.Color : CMTokens.MeterOrange.Color);
            HudText.Set(_bioWord, SourceWords(false, !egg, Demo.DemoBuild.On));
            HudText.Set(_darkWord, SourceWords(true, !egg, Demo.DemoBuild.On));
            HudText.Set(_kaijuWord, egg ? HatchWord(s.UntilHatch) : KaijuWord(s, false));
            _shrine.gameObject.SetActive(!egg);

            // nodes
            int nodes = w.Nodes != null ? Math.Min(w.Nodes.Length, MaxNodes) : 0;
            for (int i = 0; i < MaxNodes; i++)
            {
                bool on = i < nodes && w.Nodes[i] != null;
                _nodeShown[i] = on;
                if (_nodes[i].gameObject.activeSelf != on) _nodes[i].gameObject.SetActive(on);
                if (!on) continue;
                ResourceNode n = w.Nodes[i];
                Color c = n.Kind == NodeKind.Corruption ? CMTokens.Corruption.Color : CMTokens.Biomass.Color;
                _nodeDots[i].SetFill(n.Charges > 0 ? c : CMTokens.WithAlpha(c, 0.35f));
            }

            // units
            int count = Math.Min(w.ActorCount, MaxActors);
            int[] respawnCount = _respawnCount;
            respawnCount[0] = respawnCount[1] = 0;
            for (int i = 0; i < MaxActors; i++)
            {
                ActorMarker m = _actors[i];
                bool on = false;
                if (i < count && i != me && !DemoHooks.Benched(w, i))   // demo tools: nobody waits at the base who is not on the field
                {
                    Actor a = w.Actors[i];
                    bool ally = a.Team == mine;
                    m.Enemy = !ally;
                    m.Respawning = !a.Alive && ally;
                    // Batch 12 item P: with the fog drawn an enemy marker follows the fog; without it, the older MapRules.Seen
                    bool seen = global::CriticalMass.Runtime.View.Fog.FogOfWar.Active ? !global::CriticalMass.Runtime.View.Fog.FogOfWar.Hides(i) : MapRules.Seen(w, i, mine, w.ActorCount);
                    on = a.Alive ? (ally || seen) : m.Respawning;
                    if (on) Fill(m, w, i, a, ally, respawnCount);
                }
                m.Shown = on;
                if (m.Rt.gameObject.activeSelf != on) m.Rt.gameObject.SetActive(on);
            }
            _youShown = s.HasPlayer && s.Alive;
            if (_you.gameObject.activeSelf != _youShown) _you.gameObject.SetActive(_youShown);
            if (s.HasPlayer)
            {
                _youX = w.X[me];
                _youZ = w.Z[me];
                _youFacing.localEulerAngles = new Vector3(0f, 0f, _proj.FacingToUiDeg(w.Actors[me].Facing));
            }
            _you.SetAsLastSibling();
            _reticle.SetAsLastSibling();

            // pings
            Pings.Track(w);
            double now = w.Match.Time;
            for (int i = 0; i < MaxPings; i++)
            {
                Ping p = Pings.Book.Get(i);
                float alpha = PingBook.Alpha(p, now);
                bool on = alpha > 0f;
                if (_pings[i].gameObject.activeSelf != on) _pings[i].gameObject.SetActive(on);
                if (!on) continue;
                if (_pingSerial[i] != p.Serial)
                {
                    _pingSerial[i] = p.Serial;
                    _pingShapes[i].Kind = PingWords.Shape[(int)p.Kind];
                    _pingShapes[i].SetFill(PingWords.Colour(p.Kind));
                    _pingShapes[i].SetVerticesDirty();
                    HudText.Set(_pingWords[i], PingWords.Upper[(int)p.Kind]);
                }
                _pingGroups[i].alpha = alpha;
            }
        }

        readonly int[] _respawnCount = new int[2];

        /// <summary>In the demo a fighter has one name everywhere: the scoreboard's.</summary>
        string NameOf(World w, int i) => i != _me && Demo.DemoBuild.On ? View.Mechanics.DepthNames.OrFallback(i, Callsigns.For(w, i, _me)) : Callsigns.For(w, i, _me);

        void Fill(ActorMarker m, World w, int i, Actor a, bool ally, int[] respawnCount)
        {
            int team = a.Team == TeamId.Crimson ? 1 : 0;
            int cls = Mathf.Clamp((int)a.Cls, 0, ClassUpper.Length - 1);
            if (m.Cls != cls || m.Team != team)
            {
                m.Cls = cls;
                m.Team = team;
                m.Badge.Set(UiIcons.ClassBadge[cls, team], _tier);
            }
            if (m.Respawning)
            {
                PadDef pad = w.Map.Pads[Mathf.Clamp(team, 0, w.Map.Pads.Length - 1)];
                m.X = pad.X;
                m.Z = pad.Z;
                m.RespawnSlot = respawnCount[team]++;
                m.Disc.SetFill(CMTokens.Stone.Color);
                HudText.Set(m.Timer, Seconds[Math.Min(99, (int)Math.Ceiling(Math.Max(0, global::CriticalMass.Runtime.Flow.MatchSpeed.ToReal(a.RespawnIn))))]);
                if (!m.Timer.gameObject.activeSelf) m.Timer.gameObject.SetActive(true);
            }
            else
            {
                m.X = w.X[i];
                m.Z = w.Z[i];
                m.Disc.SetFill(CMTokens.Team(a.Team));
                // Polish pass 1: team by shape too (Azure circle, Crimson diamond), as on the minimap.
                ShapeKind dk = GameHud.TeamDot(a.Team);
                if (m.Disc.Kind != dk)
                {
                    m.Disc.Kind = dk;
                    m.Disc.SetVerticesDirty();
                }
                if (m.Timer.gameObject.activeSelf) m.Timer.gameObject.SetActive(false);
            }
            float hp01 = a.MaxHp > 0 ? Mathf.Clamp01((float)(a.Hp / a.MaxHp)) : 0f;
            int lit = a.Alive ? Mathf.CeilToInt(hp01 * Pips - 1e-4f) : 0;
            for (int p = 0; p < Pips; p++) m.Pips[p].SetFill(p < lit ? Cream : CMTokens.MeterEmpty.Color);
            bool named = ally;
            if (m.Name.gameObject.activeSelf != named) m.Name.gameObject.SetActive(named);
            if (named) HudText.Set(m.Name, NameOf(w, i));
        }

        /// <summary>Moves every shown marker to its sim point at the current view (no sim read).</summary>
        public void Reposition()
        {
            if (_root == null) return;
            _viewDirty = false;
            ApplyView();
            if (_world != null)
            {
                MapDef map = _world.Map;
                _hill.anchoredPosition = SimToView(map.Hill.X, map.Hill.Z);
                for (int t = 0; t < 2 && t < map.Pads.Length; t++) _bases[t].anchoredPosition = SimToView(map.Pads[t].X, map.Pads[t].Z);
                _shrine.anchoredPosition = SimToView(map.Shrine.X, map.Shrine.Z);
                int nodes = _world.Nodes != null ? Math.Min(_world.Nodes.Length, MaxNodes) : 0;
                for (int i = 0; i < nodes; i++)
                    if (_nodeShown[i]) _nodes[i].anchoredPosition = SimToView(_world.Nodes[i].X, _world.Nodes[i].Z);
                double now = _world.Match.Time;
                for (int i = 0; i < MaxPings; i++)
                {
                    if (!_pings[i].gameObject.activeSelf) continue;
                    Ping p = Pings.Book.Get(i);
                    _pings[i].anchoredPosition = SimToView(p.X, p.Z);
                }
            }
            _kaiju.anchoredPosition = SimToView(_kaijuX, _kaijuZ);
            for (int i = 0; i < MaxActors; i++)
            {
                ActorMarker m = _actors[i];
                if (!m.Shown) continue;
                Vector2 v = SimToView(m.X, m.Z);
                if (m.Respawning)
                {
                    // fan the waiting allies around their base banner
                    float ang = (m.RespawnSlot * 40f + 200f) * Mathf.Deg2Rad;
                    float r = 34f + 14f * (m.RespawnSlot / 9);
                    v += new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                }
                m.Rt.anchoredPosition = v;
            }
            if (_youShown) _you.anchoredPosition = SimToView(_youX, _youZ);
            SpreadNames();
        }

        // ---- a1-screens-3: no name on the map lies on another name or on any mark. The marks (icons, discs, pips, timers, the
        // hill's counts, pings with their words, crystals) are laid first and always win, a name's own mark too. Then the names
        // in order: YOU, HILL, the egg or Kaiju (HATCH keeps the width of its widest time, so it never jumps as the seconds
        // run), the bases, the shrine, teammates, then the rest. Each name tries its own place and sixteen more around its
        // mark (MapNames.Place) and takes the first that is clear and inside the map; a name that must show and finds none
        // stays at its own place (MustMissed counts it), any other waits. It runs with Reposition (the map's refreshes and
        // view changes), never per frame, and makes no garbage.

        const int MaxBlocks = MaxNodes + MaxActors + MaxPings + 8, MaxNames = MaxActors + 8;
        readonly Rect[] _blocks = new Rect[MaxBlocks + MaxNames];   // the marks first, then the names as they are laid
        int _blockN, _iconN;
        readonly Rect[] _nameRects = new Rect[MaxNames];
        readonly Text[] _nameTexts = new Text[MaxNames];
        readonly bool[] _nameMust = new bool[MaxNames];
        int _nameN;
        readonly System.Collections.Generic.Dictionary<Text, Vector2> _nameHome = new System.Collections.Generic.Dictionary<Text, Vector2>();
        Text _youLabel, _hillLabel, _shrineLabel;
        readonly Text[] _baseLabels = new Text[2];
        float _hatchW;
        int _hatchSize = -1;
        static readonly string[] HatchProbes = BuildHatchProbes();

        static string[] BuildHatchProbes()
        {
            var a = new string[10];
            for (int d = 0; d < 10; d++) a[d] = "HATCH " + d + d + ":" + d + d;
            return a;
        }

        /// <summary>Tests: the marks' rectangles (view units, y up, centred on the map) and the names laid this time.</summary>
        public int IconCount => _iconN;
        public Rect IconRect(int i) => _blocks[i];
        public int NameCount => _nameN;
        public Rect NameRect(int i) => _nameRects[i];
        public Text NameText(int i) => _nameTexts[i];
        public bool NameMust(int i) => _nameMust[i];
        /// <summary>Names that must show (YOU, HILL, the egg, the bases) but found no clear place this time.</summary>
        public int MustMissed { get; private set; }
        /// <summary>Where names may lie: the map picture's window.</summary>
        public static Rect NameBounds => new Rect(-ViewW * 0.5f, -ViewH * 0.5f, ViewW, ViewH);

        static Text Child(RectTransform mark, string name)
        {
            Transform t = mark != null ? mark.Find(name) : null;
            return t != null ? t.GetComponent<Text>() : null;
        }

        void SpreadNames()
        {
            if (_hillLabel == null)
            {
                _youLabel = Child(_you, "Label");
                _hillLabel = Child(_hill, "Label");
                _shrineLabel = Child(_shrine, "Label");
                for (int t = 0; t < 2; t++) _baseLabels[t] = Child(_bases[t], "Label");
            }
            _blockN = 0;
            _nameN = 0;
            MustMissed = 0;
            for (int i = 0; i < MaxNodes; i++)
                if (_nodeShown[i] && _nodes[i].gameObject.activeSelf) Block(_nodes[i], null);
            for (int t = 0; t < 2; t++) Block(_bases[t], _baseLabels[t]);
            Block(_hill, _hillLabel);
            if (_shrine.gameObject.activeSelf) Block(_shrine, _shrineLabel);
            if (_kaiju.gameObject.activeSelf) Block(_kaiju, _kaijuWord);
            for (int i = 0; i < MaxActors; i++)
                if (_actors[i].Shown && _actors[i].Rt.gameObject.activeSelf) Block(_actors[i].Rt, _actors[i].Name);
            for (int i = 0; i < MaxPings; i++)
                if (_pings[i].gameObject.activeSelf) Block(_pings[i], null);
            if (_youShown)
            {
                Block(_you, _youLabel);
                AddBlock(SquareAt(_you, 26f, 26f));   // the facing arrow turns round the marker
            }
            _iconN = _blockN;

            _candN = 0;
            if (_youShown) Candidate(_you, _youLabel, true);
            Candidate(_hill, _hillLabel, true);
            if (_kaiju.gameObject.activeSelf) Candidate(_kaiju, _kaijuWord, true);
            for (int t = 0; t < 2; t++) Candidate(_bases[t], _baseLabels[t], true);
            if (_shrine.gameObject.activeSelf) Candidate(_shrine, _shrineLabel, false);
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < MaxActors; i++)
                {
                    ActorMarker m = _actors[i];
                    if (!m.Shown || m.Enemy != (pass == 1) || !m.Name.gameObject.activeSelf) continue;
                    Candidate(m.Rt, m.Name, false);
                }

            // a1-hunt M3: nothing a name is laid from has changed (the marks, the names, their words, sizes and fonts, the screen's
            // scale): the last laying is put back as it was (a refresh shows a name that waited; it waits again), without measuring
            if (SameKey())
            {
                for (int k = 0; k < _candN; k++)
                {
                    Text t = _laidText[k];
                    if (t == null) continue;
                    if (t.gameObject.activeSelf != _laidOn[k]) t.gameObject.SetActive(_laidOn[k]);
                    RectTransform rt = t.rectTransform;
                    if (rt.anchoredPosition != _laidAt[k]) rt.anchoredPosition = _laidAt[k];
                }
                _blockN = _laidBlockN;
                _nameN = _laidNameN;
                MustMissed = _laidMust;
                return;
            }
            Layouts++;
            for (int k = 0; k < _candN; k++)
            {
                Text t = _candName[k];
                Name(_candMark[k], t, _candMust[k]);
                bool real = t != null && _candMark[k] != null;
                _laidText[k] = real ? t : null;
                _laidOn[k] = real && t.gameObject.activeSelf;
                _laidAt[k] = real ? t.rectTransform.anchoredPosition : default;
            }
            _laidBlockN = _blockN;
            _laidNameN = _nameN;
            _laidMust = MustMissed;
            _laidOnce = true;
        }

        // ---- a1-hunt M3: the names are laid again only when something they are laid from changed (it was ten times a second)

        /// <summary>Tests and the profiler: how many times the names were measured and laid (a Reposition with nothing changed puts the
        /// last laying back and does not count).</summary>
        public int Layouts { get; private set; }

        const int KeyMost = (MaxBlocks + MaxNames) * 4 + MaxNames * 20 + 8;
        double[] _key = new double[KeyMost], _keyWas = new double[KeyMost];
        string[] _keyWords = new string[MaxNames * 2], _keyWordsWas = new string[MaxNames * 2];
        int _keyN, _keyWasN, _wordsN, _wordsWasN;
        bool _laidOnce;
        readonly RectTransform[] _candMark = new RectTransform[MaxNames];
        readonly Text[] _candName = new Text[MaxNames];
        readonly bool[] _candMust = new bool[MaxNames];
        int _candN;
        readonly Text[] _laidText = new Text[MaxNames];
        readonly bool[] _laidOn = new bool[MaxNames];
        readonly Vector2[] _laidAt = new Vector2[MaxNames];
        int _laidBlockN, _laidNameN, _laidMust;

        void Candidate(RectTransform mark, Text name, bool must)
        {
            if (_candN >= MaxNames) return;
            _candMark[_candN] = mark;
            _candName[_candN] = name;
            _candMust[_candN] = must;
            _candN++;
        }

        void K(double v) { if (_keyN < _key.Length) _key[_keyN++] = v; }
        void K(Rect r) { K(r.x); K(r.y); K(r.width); K(r.height); }
        void K(Vector2 v) { K(v.x); K(v.y); }
        void W(string s) { if (_wordsN < _keyWords.Length) _keyWords[_wordsN++] = s; }

        /// <summary>Writes down everything Name reads for this laying and says whether it is what the last laying read (then the last
        /// laying is this one's too: Name is a function of these). Keeps this one as the last.</summary>
        bool SameKey()
        {
            _keyN = _wordsN = 0;
            K(_iconN);
            for (int i = 0; i < _iconN; i++) K(_blocks[i]);
            K(_candN);
            for (int k = 0; k < _candN; k++)
            {
                RectTransform mark = _candMark[k];
                Text name = _candName[k];
                if (mark == null || name == null) { K(-1); continue; }
                RectTransform rt = name.rectTransform;
                K(name.GetInstanceID());
                K(_candMust[k] ? 1 : 0);
                K(mark.anchoredPosition);
                K(mark.rect);
                K(MarkRect(mark, name));
                if (_nameHome.TryGetValue(name, out Vector2 home)) K(home); else { K(double.NaN); K(0); }   // never laid: no match
                K(rt.rect);
                K(rt.anchorMin);
                K(rt.anchorMax);
                K(rt.pivot);
                K(name.fontSize);
                K(name.font != null ? name.font.GetInstanceID() : 0);
                K((int)name.fontStyle);
                K((int)name.alignment);
                K(TextFit.PixelsPerUnit(name));
                W(name.text);
                W(ContainedText.SourceOf(name));
            }
            bool same = _laidOnce && _keyN == _keyWasN && _wordsN == _wordsWasN;
            for (int i = 0; same && i < _keyN; i++) same = _key[i] == _keyWas[i];   // NaN is never equal: laid again
            for (int i = 0; same && i < _wordsN; i++) same = string.Equals(_keyWords[i], _keyWordsWas[i], StringComparison.Ordinal);
            if (same) return true;
            double[] d = _keyWas; _keyWas = _key; _key = d; _keyWasN = _keyN;
            string[] s = _keyWordsWas; _keyWordsWas = _keyWords; _keyWords = s; _wordsWasN = _wordsN;
            return false;
        }

        void AddBlock(Rect r) { if (_blockN < _blocks.Length) _blocks[_blockN++] = r; }

        static Rect SquareAt(RectTransform mark, float halfW, float halfH) =>
            new Rect(mark.anchoredPosition.x - halfW, mark.anchoredPosition.y - halfH, 2f * halfW, 2f * halfH);

        /// <summary>A child's rectangle in its mark's units (y up, from the mark's middle).</summary>
        static Rect Local(RectTransform c)
        {
            Rect r = c.rect;
            Vector3 p = c.localPosition;
            return new Rect(p.x + r.x, p.y + r.y, r.width, r.height);
        }

        /// <summary>Everything a mark draws except the name being placed, as one rectangle on the map.</summary>
        static Rect MarkRect(RectTransform mark, Text skip)
        {
            bool any = false;
            Rect u = default;
            for (int i = 0; i < mark.childCount; i++)
            {
                var c = mark.GetChild(i) as RectTransform;
                if (c == null || !c.gameObject.activeSelf || (skip != null && c == skip.rectTransform)) continue;
                Text t = c.GetComponent<Text>();
                if (t != null && string.IsNullOrEmpty(t.text)) continue;
                Rect r = Local(c);
                u = any ? Rect.MinMaxRect(Mathf.Min(u.xMin, r.xMin), Mathf.Min(u.yMin, r.yMin), Mathf.Max(u.xMax, r.xMax), Mathf.Max(u.yMax, r.yMax)) : r;
                any = true;
            }
            if (!any) u = new Rect(-mark.sizeDelta * 0.5f, mark.sizeDelta);
            u.position += mark.anchoredPosition;
            return u;
        }

        void Block(RectTransform mark, Text skip) => AddBlock(MarkRect(mark, skip));

        /// <summary>The width HATCH m:ss takes at its widest, at the label's size (measured again only when the size changes).</summary>
        float HatchWidth(Text t)
        {
            if (t.fontSize != _hatchSize)
            {
                _hatchSize = t.fontSize;
                _hatchW = 0f;
                for (int d = 0; d < HatchProbes.Length; d++) _hatchW = Mathf.Max(_hatchW, TextFit.WidthOf(t, HatchProbes[d], t.fontSize));
            }
            return _hatchW + 4f;
        }

        void Name(RectTransform mark, Text name, bool must)
        {
            if (name == null || mark == null) return;
            RectTransform rt = name.rectTransform;
            if (!_nameHome.TryGetValue(name, out Vector2 home)) _nameHome[name] = home = rt.anchoredPosition;
            rt.anchoredPosition = home;
            Rect box = Local(rt);
            string words = ContainedText.SourceOf(name) ?? name.text ?? string.Empty;
            float wide = TextFit.WidthOf(name, name.text, name.fontSize) + 4f;
            if (words.StartsWith("HATCH", StringComparison.OrdinalIgnoreCase)) wide = Mathf.Max(wide, HatchWidth(name));
            wide = Mathf.Min(wide, box.width);
            float high = Mathf.Min(box.height, TextFit.LineHeightOf(name, name.fontSize) + 2f);
            TextAnchor a = name.alignment;
            bool left = a == TextAnchor.MiddleLeft || a == TextAnchor.UpperLeft || a == TextAnchor.LowerLeft;
            bool right = a == TextAnchor.MiddleRight || a == TextAnchor.UpperRight || a == TextAnchor.LowerRight;
            var own = new Vector2(left ? box.xMin + wide * 0.5f : right ? box.xMax - wide * 0.5f : box.center.x, box.center.y);
            Vector2 at0 = mark.anchoredPosition;
            int spot = MapNames.Place(at0 + own, new Vector2(wide, high), MarkRect(mark, name), _blocks, _blockN, NameBounds, out Rect at);
            if (spot < 0 && !must)
            {
                if (name.gameObject.activeSelf) name.gameObject.SetActive(false);
                return;
            }
            if (spot < 0) MustMissed++;
            if (!name.gameObject.activeSelf) name.gameObject.SetActive(true);
            rt.anchoredPosition = home + (at.center - (at0 + own));
            AddBlock(at);
            if (_nameN < MaxNames)
            {
                _nameRects[_nameN] = at;
                _nameTexts[_nameN] = name;
                _nameMust[_nameN] = must;
                _nameN++;
            }
        }

        // ---------------------------------------------------------------- hover and tooltip

        /// <summary>Picks the marker nearest viewport point v within HoverRadius (pings, you, units, then objectives).</summary>
        public void Hover(Vector2 v, bool inside)
        {
            MapHoverKind kind = MapHoverKind.None;
            int index = -1;
            if (inside && _world != null)
            {
                float best = HoverRadius * HoverRadius;
                for (int i = 0; i < MaxActors; i++)
                    if (_actors[i].Shown) Consider(ref kind, ref index, ref best, MapHoverKind.Actor, i, _actors[i].Rt.anchoredPosition, v);
                if (_youShown) Consider(ref kind, ref index, ref best, MapHoverKind.Actor, _me, _you.anchoredPosition, v);
                for (int i = 0; i < MaxPings; i++)
                    if (_pings[i].gameObject.activeSelf) Consider(ref kind, ref index, ref best, MapHoverKind.Ping, i, _pings[i].anchoredPosition, v);
                Consider(ref kind, ref index, ref best, MapHoverKind.Hill, 0, _hill.anchoredPosition, v);
                Consider(ref kind, ref index, ref best, MapHoverKind.Kaiju, 0, _kaiju.anchoredPosition, v);
                if (_shrine.gameObject.activeSelf) Consider(ref kind, ref index, ref best, MapHoverKind.Shrine, 0, _shrine.anchoredPosition, v);
                for (int t = 0; t < 2; t++) Consider(ref kind, ref index, ref best, MapHoverKind.Base, t, _bases[t].anchoredPosition, v);
                for (int i = 0; i < MaxNodes; i++)
                    if (_nodeShown[i]) Consider(ref kind, ref index, ref best, MapHoverKind.Node, i, _nodes[i].anchoredPosition, v);
            }
            HoverKind = kind;
            HoverIndex = index;
            if (kind == MapHoverKind.None) { if (_tip.gameObject.activeSelf) _tip.gameObject.SetActive(false); return; }
            FillTip(kind, index);
            // beside the marker, inside the panel; the viewport is centred at (ViewX + ViewW / 2, ViewY + ViewH / 2) of the space
            Vector2 m = MarkerView(kind, index);
            Vector2 spaceCentre = new Vector2(ViewX + ViewW * 0.5f - HudLayout.RefW * 0.5f, HudLayout.RefH * 0.5f - (ViewY + ViewH * 0.5f));
            Vector2 pos = spaceCentre + m + new Vector2(24f, 18f);
            Rect bounds = new Rect(PanelX - HudLayout.RefW * 0.5f, HudLayout.RefH * 0.5f - (PanelY + PanelH), PanelW, PanelH);
            _tip.anchoredPosition = InteractUi.ClampTopLeft(pos, _tip.sizeDelta.x, _tip.sizeDelta.y, bounds);
            if (!_tip.gameObject.activeSelf) _tip.gameObject.SetActive(true);
        }

        static void Consider(ref MapHoverKind kind, ref int index, ref float best, MapHoverKind k, int i, Vector2 at, Vector2 v)
        {
            float d = (at - v).sqrMagnitude;
            if (d < best) { best = d; kind = k; index = i; }
        }

        Vector2 MarkerView(MapHoverKind k, int i)
        {
            switch (k)
            {
                case MapHoverKind.Actor: return i == _me ? _you.anchoredPosition : _actors[i].Rt.anchoredPosition;
                case MapHoverKind.Hill: return _hill.anchoredPosition;
                case MapHoverKind.Kaiju: return _kaiju.anchoredPosition;
                case MapHoverKind.Shrine: return _shrine.anchoredPosition;
                case MapHoverKind.Base: return _bases[i].anchoredPosition;
                case MapHoverKind.Node: return _nodes[i].anchoredPosition;
                case MapHoverKind.Ping: return _pings[i].anchoredPosition;
                default: return Vector2.zero;
            }
        }

        void SetTip(string title, string sub, string l1, string a1, string sep1, string b1, string l2, string a2)
        {
            HudText.Set(_tipTitle, title);
            HudText.Set(_tipSub, sub);
            HudText.Set(_tipL1, l1);
            HudText.Set(_tipA1, a1);
            HudText.Set(_tipSep1, sep1);
            HudText.Set(_tipB1, b1);
            HudText.Set(_tipL2, l2);
            HudText.Set(_tipA2, a2);
        }

        string Distance(double x, double z)
        {
            if (_world == null || _me < 0 || _me >= _world.ActorCount) return "";
            double dx = x - _world.X[_me], dz = z - _world.Z[_me];
            return Metres[Math.Min(999, (int)Math.Round(Math.Sqrt(dx * dx + dz * dz)))];
        }

        public string TipTitle => _tipTitle != null ? _tipTitle.text : null;
        public string TipSub => _tipSub != null ? _tipSub.text : null;

        void FillTip(MapHoverKind kind, int i)
        {
            World w = _world;
            HudState s = _state;
            switch (kind)
            {
                case MapHoverKind.Actor:
                {
                    Actor a = w.Actors[i];
                    int cls = Mathf.Clamp((int)a.Cls, 0, ClassUpper.Length - 1);
                    int team = a.Team == TeamId.Crimson ? 1 : 0;
                    bool respawning = !a.Alive;
                    double x = i == _me ? _youX : _actors[i].X, z = i == _me ? _youZ : _actors[i].Z;
                    if (respawning)
                        SetTip(NameOf(w, i), RespawnClass[cls], "BACK IN", Seconds[Math.Min(99, (int)Math.Ceiling(Math.Max(0, global::CriticalMass.Runtime.Flow.MatchSpeed.ToReal(a.RespawnIn))))], "", "", "AT", team == 0 ? "AZURE BASE" : "CRIMSON BASE");
                    else
                        SetTip(NameOf(w, i), ClassTeam[cls, team], "HEALTH", NumberCache.Int(Mathf.CeilToInt((float)Math.Max(0, a.Hp))), "/",
                            NumberCache.Int(Mathf.CeilToInt((float)a.MaxHp)), "DISTANCE", i == _me ? "-" : Distance(x, z));
                    break;
                }
                case MapHoverKind.Hill:
                    SetTip("THE HILL", HillWord(s.Hill), "ON THE HILL", NumberCache.Int(s.OnHillAzure), "v", NumberCache.Int(s.OnHillCrimson),
                        "DISTANCE", Distance(w.Map.Hill.X, w.Map.Hill.Z));
                    break;
                case MapHoverKind.Kaiju:
                {
                    bool egg = !s.Hatched || s.Kaiju == KaijuState.Egg;
                    if (egg)
                        SetTip("KAIJU EGG", Demo.DemoBuild.On ? DemoHudWords.FeedToWin : "FEED IT TO WIN ITS ALLEGIANCE", "HATCHES IN", ClockWords(s.UntilHatch), "", "", "DISTANCE", Distance(_kaijuX, _kaijuZ));
                    else
                        SetTip("THE KAIJU", KaijuWord(s, false), "HEALTH", NumberCache.Int(Mathf.CeilToInt((float)Math.Max(0, w.Kaiju.Hp))), "/",
                            NumberCache.Int(Mathf.CeilToInt((float)w.Kaiju.MaxHp)), "DISTANCE", Distance(_kaijuX, _kaijuZ));
                    break;
                }
                case MapHoverKind.Shrine:
                    SetTip("THE SHRINE", "WHERE THE EGG HATCHED", "", "", "", "", "DISTANCE", Distance(w.Map.Shrine.X, w.Map.Shrine.Z));
                    break;
                case MapHoverKind.Base:
                {
                    bool own = (i == 0 ? TeamId.Azure : TeamId.Crimson) == (s.HasPlayer ? s.Team : TeamId.Azure);
                    SetTip(i == 0 ? "AZURE BASE" : "CRIMSON BASE", own ? "YOUR SPAWN AND SAFE GROUND" : "ENEMY SPAWN", "RESPAWNING",
                        own ? NumberCache.Int(_respawnCount[i]) : "-", "", "", "DISTANCE", Distance(w.Map.Pads[i].X, w.Map.Pads[i].Z));
                    break;
                }
                case MapHoverKind.Node:
                {
                    ResourceNode n = w.Nodes[i];
                    bool corrupt = n.Kind == NodeKind.Corruption;
                    SetTip(corrupt ? (Demo.DemoBuild.On ? "DARK CRYSTALS" : "CORRUPTION") : "BIOMASS", SourceHover(corrupt, _world.Match.Hatched && _world.Kaiju.State != KaijuState.Egg, Demo.DemoBuild.On), "CHARGES",
                        NumberCache.Int(Math.Max(0, n.Charges)), "/", NumberCache.Int(Math.Max(0, n.MaxCharges)), "DISTANCE", Distance(n.X, n.Z));
                    break;
                }
                case MapHoverKind.Ping:
                {
                    Ping p = Pings.Book.Get(i);
                    SetTip(PingWords.Upper[(int)p.Kind], PlaceUpper[Mathf.Clamp(p.Place, 0, PlaceUpper.Length - 1)], "", "", "", "", "DISTANCE", Distance(p.X, p.Z));
                    break;
                }
            }
            _tipPanel.SetRim(kind == MapHoverKind.Actor && i != _me && i < w.ActorCount && w.Actors[i].Team != (s.HasPlayer ? s.Team : TeamId.Azure)
                ? CMTokens.Crimson.Color : Cream);
        }

        // ---------------------------------------------------------------- controller reticle and hints

        public void ShowReticle(bool on)
        {
            if (_reticle == null || _reticle.gameObject.activeSelf == on) return;
            _reticle.gameObject.SetActive(on);
            _reticle.anchoredPosition = Vector2.zero;
        }

        PromptStrip _hintsPad, _closePad;

        /// <summary>Key hints for the device (allocates; call on open and on a device or binding change only).</summary>
        public void SetHints(ControlDevice d, string mapKey, string pingKey)
        {
            if (_hints == null) return;
            bool pad = d == ControlDevice.Gamepad;
            string ping = DemoHud.Active || Demo.DemoBuild.On ? "" : pingKey + "  HOLD TO PING      ";
            // pad walk: with a controller the key words are its own glyphs (PromptStrip.PadHint), one part between each dot
            string padClose = mapKey == "D-PAD UP" ? "B / UP  CLOSE" : "B  CLOSE";
            string hints = pad
                ? "L STICK  PAN   ·   LT / RT  ZOOM   ·   " + (ping.Length > 0 ? ping.TrimEnd() + "   ·   " : "") + padClose
                : "WHEEL  ZOOM      DRAG  PAN      " + ping + mapKey + " / ESC  CLOSE";
            HudText.Set(_hints, hints);
            _hintsPad = PromptStrip.PadHint(_hints, _hintsPad, hints, d, 22f);
            string chip = (pad ? "B" : mapKey) + "  CLOSE";
            HudText.Set(_closeKey, chip);
            _closePad = PromptStrip.PadHint(_closeKey, _closePad, chip, d, 30f);
        }

        /// <summary>Whether a viewport-space point is on the close chip (top right of the panel).</summary>
        public bool OnCloseChip(Vector2 spaceLocal)
        {
            if (_closeChip == null) return false;
            Vector2 c = SpaceTopLeftToCentre(_closeChip);
            Vector2 half = _closeChip.sizeDelta * 0.5f;
            return Mathf.Abs(spaceLocal.x - c.x) <= half.x && Mathf.Abs(spaceLocal.y - c.y) <= half.y;
        }

        /// <summary>Whether a point in the space (centre origin, y up) is inside the panel.</summary>
        public static bool OnPanel(Vector2 spaceLocal) =>
            spaceLocal.x >= PanelX - HudLayout.RefW * 0.5f && spaceLocal.x <= PanelX + PanelW - HudLayout.RefW * 0.5f &&
            spaceLocal.y <= HudLayout.RefH * 0.5f - PanelY && spaceLocal.y >= HudLayout.RefH * 0.5f - (PanelY + PanelH);

        static Vector2 SpaceTopLeftToCentre(RectTransform rt) =>
            new Vector2(rt.anchoredPosition.x - HudLayout.RefW * 0.5f, rt.anchoredPosition.y + HudLayout.RefH * 0.5f);

        public RectTransform SpaceRect => _space;

        // ---------------------------------------------------------------- test accessors

        public bool ActorShown(int id) => id >= 0 && id < MaxActors && _actors[id].Shown;
        public bool ActorRespawning(int id) => id >= 0 && id < MaxActors && _actors[id].Shown && _actors[id].Respawning;
        public Vector2 ActorView(int id) => _actors[id].Rt.anchoredPosition;
        public bool YouShown => _youShown;
        public Vector2 YouView => _you.anchoredPosition;
        public Vector2 HillView => _hill.anchoredPosition;
        public Vector2 BaseView(int t) => _bases[t].anchoredPosition;
        public Vector2 KaijuView => _kaiju.anchoredPosition;
        public bool PingShown(int slot) => _pings[slot].gameObject.activeSelf;
        public Vector2 PingView(int slot) => _pings[slot].anchoredPosition;
        /// <summary>The map's clocks read like the score box's: "7:56".</summary>
        public static string ClockWords(double seconds) => DemoHud.Active || Demo.DemoBuild.On ? DemoHudWords.Clock(seconds) : NumberCache.Mmss(seconds);

        public string ActorName(int id) => _actors[id].Name.text;

        // ---------------------------------------------------------------- words

        static string HillWord(HillState h) =>
            h == HillState.Azure ? "AZURE HOLDS" : h == HillState.Crimson ? "CRIMSON HOLDS" : h == HillState.Contested ? "CONTESTED" : "NEUTRAL";

        static string KaijuWord(HudState s, bool egg) =>
            egg ? "EGG" : s.Kaiju == KaijuState.Azure ? "AZURE" : s.Kaiju == KaijuState.Crimson ? "CRIMSON" :
            s.Kaiju == KaijuState.Berserk ? "WILD" : "NO SIDE";   // wild means corrupted, nothing else

        static Color KaijuColour(KaijuState k, bool egg) =>
            egg ? CMTokens.EggSeam.Color : k == KaijuState.Azure ? CMTokens.Azure.Color : k == KaijuState.Crimson ? CMTokens.Crimson.Color :
            k == KaijuState.Berserk ? CMTokens.Corruption.Color : Cream;

        static readonly string[] HatchWords = BuildHatchWords();

        static string[] BuildHatchWords()
        {
            var a = new string[601];
            for (int i = 0; i < a.Length; i++) a[i] = "HATCH " + (i / 60).ToString("0", CultureInfo.InvariantCulture) + ":" + (i % 60).ToString("00", CultureInfo.InvariantCulture);
            return a;
        }

        static string HatchWord(double until) => HatchWords[Math.Max(0, Math.Min(600, (int)Math.Ceiling(until - 1e-6)))];
    }
}
