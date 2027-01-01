using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// DG-11 scoreboard, shown while the Scoreboard action is held (Tab on keyboard, View on a controller; rebindable in
    /// Settings). Two team tables side by side, up to 16 rows each (32 at 16v16): class, knock-outs, deaths, hill seconds,
    /// biomass delivered, corruption delivered, sorted by knock-outs then hill time. The local player's row is on a Tool
    /// Brass plate; knocked-out players are dimmed. Reads CombatTally (sim counters plus delivery tally); allocation-free.
    /// </summary>
    public sealed class Scoreboard : MonoBehaviour
    {
        public const int MaxRows = 16;
        public const int Columns = 9;   // class, KO, deaths, hill s, biomass, corruption; player-experience lane D: + DMG, HEAL, AST
        public const float TableW = 860f, Gap = 32f, RowH = 36f, Pitch = 40f, HeadH = 132f, FootH = 24f;
        public const float FadeSeconds = 0.12f;

        static readonly string[] Headings = { "CLASS", "KO", "DEATHS", "HILL S", "BIOMASS", "CORRUPTION", "DMG", "HEAL", "AST" };
        /// <summary>The same columns in the demo build, in plain words.</summary>
        static readonly string[] PlainHeadings = { "Fighter", "KO", "Deaths", "Hill sec", "Biomass", "Corruption", "Damage", "Healing", "Assists" };
        /// <summary>Column x (from the table's left) and width.</summary>
        // owner walk 1: CORRUPTION gets 128 px (it spilled out of 100 px even at the 11 px floor); the number columns give it room
        static readonly float[] ColX = { 52f, 246f, 362f, 590f, 668f, 756f, 444f, 520f, 302f };   // on screen: CLASS KO AST DEATHS DMG HEAL HILL BIOMASS CORRUPTION
        static readonly float[] ColW = { 190f, 56f, 82f, 78f, 88f, 100f, 76f, 70f, 60f };

        /// <summary>The demo's board: no damage and no healing (a width of 0 leaves a column out), so the rest has the size of the
        /// match boxes' letters. On screen: FIGHTER KO ASSISTS DEATHS HILL BIOMASS CORRUPTION.</summary>
        static readonly float[] PlainX = { 62f, 326f, 464f, 548f, 640f, 736f, 0f, 0f, 380f };
        static readonly float[] PlainW = { 262f, 52f, 84f, 92f, 96f, 120f, 0f, 0f, 84f };

        /// <summary>MatchScreenTwo: who it is and the three numbers that matter. On screen: FIGHTER, HILL SECONDS, KNOCK-OUTS,
        /// FED THE EGG.</summary>
        static readonly string[] ShortHeadings = { "Fighter", "Knock-outs", "", "Hill seconds", "Fed the egg", "", "", "", "" };
        static readonly float[] ShortX = { 62f, 546f, 0f, 388f, 696f, 0f, 0f, 0f, 0f };
        static readonly float[] ShortW = { 316f, 140f, 0f, 148f, 148f, 0f, 0f, 0f, 0f };
        const float PlainRowH = 48f, PlainPitch = 52f;
        bool _plain, _short;
        float Pitched => _plain ? PlainPitch : Pitch;
        float High => _plain ? PlainRowH : RowH;
        int HeadPx => _plain ? 22 : UiScale.TypeMin;
        int WordPx => _plain ? 27 : 21;
        int NumberPx => _plain ? 29 : 22;

        /// <summary>Opens the board regardless of input (captures, the results screen). Default false.</summary>
        public static bool ForceOpen;

        public Canvas Canvas { get; private set; }
        public bool IsOpen { get; private set; }
        /// <summary>true while any scoreboard is open (the event banner hides under it, batch 4).</summary>
        public static bool AnyOpen { get; private set; }

        void OnDisable() => AnyOpen = false;

        CombatLog _log;
        RectTransform _board;
        CanvasGroup _group;
        VectorShape _panel;
        float _alpha;
        int _tier = 2;
        int _rowsShown = -1;
        readonly Table[] _tables = new Table[2];
        World _world;

        sealed class Row
        {
            public RectTransform Rt;
            public VectorShape Plate;
            public HudIcon Badge;
            /// <summary>The demo's badge: the head of the class's own picture, on a tile in the team's colour.</summary>
            public BoldFace Face;
            public int FaceOf = -1;
            /// <summary>Mechanics depth (U-065): the team's level of this row's class, as three pips under the badge.</summary>
            public readonly VectorShape[] Pips = new VectorShape[3];
            public readonly Text[] Cells = new Text[Columns];
            public readonly TextOutline[] Outlines = new TextOutline[Columns];
            public int Index;
            public int Actor = -1;
            public bool Own, Dim, Styled;
            /// <summary>b15 profile: the player's mastery frame ring on the badge, and the cached label with its title.</summary>
            public VectorShape Frame;
            public string LabelBase, LabelTitle, Label;
        }

        sealed class Table
        {
            public RectTransform Rt;
            public Text Name, Total;
            public Text Picks;   // b15-hook: the team's hut picks
            public int PicksKey = -1;
            public HudIcon Crest;
            public readonly Row[] Rows = new Row[MaxRows];
            public readonly int[] Order = new int[MaxRows];
            public int Count;
        }

        void Awake() => Build();

        public void Build()
        {
            if (Canvas != null) return;
            using MenuLook.Scope look = MenuLook.Begin();
            _plain = Demo.DemoBuild.On;
            _short = _plain && MatchScreenTwo.On;
            Canvas = FeedUi.MakeCanvas(transform, "Scoreboard Canvas", 20);
            float w = TableW * 2f + Gap + 48f;
            _board = FeedUi.Anchored(Canvas.transform, "Scoreboard", new Vector2(0.5f, 0.5f), 0f, 0f, w, Height(MaxRows));
            _group = _board.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _panel = MenuUi.Panel(_board, "Panel", 0f, 0f, w, Height(MaxRows));
            _panel.SetFill(CMTokens.WithAlpha(CMTokens.PanelNavy.Color, 0.94f));
            for (int t = 0; t < 2; t++) _tables[t] = BuildTable((TeamId)t, 24f + t * (TableW + Gap));
            _board.gameObject.SetActive(false);
        }

        static bool Bold => MenuLook.On && MenuLook.BoldMatch;
        static Color RowDark => Bold ? BoldLook.Pressed.Face : MenuLook.On ? MenuLook.Recess : CMTokens.VoidNavy.Color;

        float Height(int rows) => HeadH + rows * Pitched + FootH;

        Table BuildTable(TeamId team, float x)
        {
            var tb = new Table();
            tb.Rt = MenuUi.Rt(_board, team + " Table");
            MenuUi.Place(tb.Rt, x, 0f, TableW, Height(MaxRows));
            Color tc = CMTokens.TeamInk(team);   // polish pass 1: text ink (4.5 : 1 on the panel)
            tb.Crest = HudIcon.Make(tb.Rt, "Crest", 8f, 18f, 44f, 44f);
            tb.Crest.Set(UiIcons.Crest[(int)team], _tier);
            tb.Name = MenuUi.Fit(MenuUi.Label(tb.Rt, "Team", CMTokens.Display, UiScale.TypeLead, tc, TextAnchor.MiddleLeft, 62f, 18f, 360f, 44f,
                team == TeamId.Azure ? "AZURE" : "CRIMSON", 3f), 34);
            MenuUi.Label(tb.Rt, "Total Label", CMTokens.Ui, _plain ? 24 : UiScale.TypeMin, CMTokens.WithAlpha(CMTokens.WarmCream.Color, 0.8f), TextAnchor.MiddleRight,
                420f, 18f, 240f, 44f, "HILL SECONDS", 2f);
            tb.Total = MenuUi.Label(tb.Rt, "Total", CMTokens.Mono, UiScale.TypeHeading, tc, TextAnchor.MiddleRight, 670f, 18f, 100f, 44f, "", 3f);
            tb.Name.color = tb.Total.color = tc;   // the wood look makes new letters cream
            tb.Picks = MenuUi.Fit(MenuUi.Label(tb.Rt, "Hut Picks", CMTokens.Ui, UiScale.TypeMin, CMTokens.ToolBrass.Color, TextAnchor.MiddleLeft, 62f, 61f, 708f, 22f, "", 2f), 11);   // b15-hook
            float[] colX = _short ? ShortX : _plain ? PlainX : ColX, colW = _short ? ShortW : _plain ? PlainW : ColW;
            for (int c = 0; c < Columns; c++)
                if (colW[c] > 0f) HudText.SetOneLine(MenuUi.Label(tb.Rt, "Heading " + c, CMTokens.Ui, HeadPx, CMTokens.WithAlpha(CMTokens.WarmCream.Color, 0.8f),
                    c == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, colX[c], 82f, colW[c], 32f, "", 2f), (_short ? ShortHeadings : MenuLook.Building ? PlainHeadings : Headings)[c], HeadPx, _plain ? 16 : 11);
            for (int r = 0; r < MaxRows; r++)
            {
                var row = new Row { Index = r };
                row.Rt = MenuUi.Rt(tb.Rt, "Row " + r);
                MenuUi.Place(row.Rt, 0f, HeadH + r * Pitched, TableW, High);
                row.Plate = MenuUi.Shape(row.Rt, "Plate", ShapeKind.RoundRect, 0f, 0f, TableW, High,
                    CMTokens.WithAlpha(CMTokens.VoidNavy.Color, r % 2 == 0 ? 0.55f : 0.3f), 10f);
                row.Plate.OutlinePx = 0f;
                row.Plate.RimPx = 0f;
                row.Badge = HudIcon.Make(row.Rt, "Badge", 12f, 2f, 32f, 32f);
                if (_plain) row.Face = MakeFace(row.Rt, team);
                row.Frame = MenuUi.Shape(row.Rt, "Look Frame", ShapeKind.Circle, 10f, 0f, 36f, 36f, new Color(0f, 0f, 0f, 0f), 0f);   // b15 profile
                row.Frame.RimPx = 0f;
                row.Frame.OutlinePx = 0f;
                row.Frame.gameObject.SetActive(false);
                for (int p = 0; p < 3; p++)
                {
                    row.Pips[p] = MenuUi.Shape(row.Rt, "Level Pip " + p, ShapeKind.Diamond, 13f + p * 11f, High - 9f, 8f, 9f, CMTokens.MeterEmpty.Color, 2f);
                    row.Pips[p].OutlinePx = 1.5f;
                    row.Pips[p].RimPx = 0f;
                    row.Pips[p].gameObject.SetActive(false);
                }
                for (int c = 0; c < Columns; c++)
                {
                    row.Cells[c] = MenuUi.Label(row.Rt, "Cell " + c, c == 0 ? CMTokens.Ui : CMTokens.Mono, c == 0 ? WordPx : NumberPx,
                        CMTokens.WarmCream.Color, c == 0 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, colX[c], 0f, colW[c], High, "", 2f);
                    if (colW[c] <= 0f) row.Cells[c].gameObject.SetActive(false);
                }
                for (int c = 0; c < Columns; c++) row.Outlines[c] = row.Cells[c].GetComponent<TextOutline>();
                row.Rt.gameObject.SetActive(false);
                tb.Rows[r] = row;
            }
            return tb;
        }

        const float FaceX = 8f, FaceSize = 42f;

        static BoldFace MakeFace(Transform row, TeamId team)
        {
            float y = (PlainRowH - FaceSize) * 0.5f;
            if (Bold) BoldLook.Flat(row, "Face Tile", team == TeamId.Azure ? BoldLook.Azure : BoldLook.Crimson, FaceX, y, FaceSize, FaceSize, 0f, 2f, 0f);
            else MenuUi.Shape(row, "Face Tile", ShapeKind.RoundRect, FaceX, y, FaceSize, FaceSize, CMTokens.Team(team), 6f).RimPx = 0f;
            RectTransform rt = MenuUi.Rt(row, "Face");
            MenuUi.Place(rt, FaceX, y, FaceSize, FaceSize);
            BoldFace face = rt.gameObject.AddComponent<BoldFace>();
            face.raycastTarget = false;
            face.Chip = 0f;
            face.Slope = Bold ? BoldLook.MatchLean : 0f;
            face.enabled = false;
            return face;
        }

        /// <summary>The row's portrait. The game's old one stays up only while a class has no picture.</summary>
        static void ShowFace(Row row, int cls, TeamId team)
        {
            int face = cls * 2 + (int)team;
            if (row.FaceOf == face) return;
            row.FaceOf = face;
            row.Face.Show(BoldLook.Load(BoldLook.Figure((ClassId)cls, team)), BoldLook.HeadOf((ClassId)cls));
            row.Badge.Rt.gameObject.SetActive(!row.Face.enabled);
        }

        void LateUpdate() { var cost = CriticalMass.Runtime.Game.FrameCost.Enter(); LateUpdateCost(); CriticalMass.Runtime.Game.FrameCost.Exit(CriticalMass.Runtime.Game.FrameCost.Slot.Scoreboard, cost); }

        void LateUpdateCost()
        {
            if (_log == null) _log = GetComponent<CombatLog>();
            if (CriticalMass.Runtime.Flow.GameFlow.MenuIdle) return;   // batch 4: hidden behind a menu over a backdrop match
            int tier = FeedUi.Refresh(Canvas);
            if (tier != _tier) { _tier = tier; SetTier(tier); }
            World w = _log != null && _log.Driver != null ? _log.Driver.World : null;
            bool want = w != null && !_log.Suppressed && (ForceOpen || _log.ScoreboardHeld);
            float dt = Time.unscaledDeltaTime;
            _alpha = Mathf.MoveTowards(_alpha, want ? 1f : 0f, dt / FadeSeconds);
            bool show = _alpha > 0f;
            if (_board.gameObject.activeSelf != show) _board.gameObject.SetActive(show);
            if (Canvas.enabled != show) Canvas.enabled = show;
            IsOpen = want;
            AnyOpen = want;
            if (!show) return;
            if (Mathf.Abs(_group.alpha - _alpha) > 1e-3f) _group.alpha = _alpha;
            Refresh(w, _log.Log, _log.LocalActor);
        }

        void SetTier(int tier)
        {
            for (int t = 0; t < 2; t++)
            {
                _tables[t].Crest.SetTier(tier);
                for (int r = 0; r < MaxRows; r++) _tables[t].Rows[r].Badge.SetTier(tier);
            }
        }

        /// <summary>Fills both tables from the world and tally (tests call it directly). Allocation-free.</summary>
        public void Refresh(World w, CombatTally tally, int localActor)
        {
            if (Canvas == null) Build();
            if (w == null || tally == null) return;
            _world = w;
            View.Mechanics.DepthNames.Bind(w);
            int n = Mathf.Min(w.ActorCount, CombatTally.MaxActors);
            _tables[0].Count = 0;
            _tables[1].Count = 0;
            for (int id = 0; id < n; id++)
            {
                if (DemoHooks.Benched(w, id)) continue;   // demo tools: a fighter who is not on the field has no row
                Table tb = _tables[(int)w.Actors[id].Team];
                if (tb.Count >= MaxRows) continue;
                // insertion sort: knock-outs desc, then hill seconds desc, then id
                int k = tb.Count++;
                while (k > 0 && Before(w, id, tb.Order[k - 1]))
                {
                    tb.Order[k] = tb.Order[k - 1];
                    k--;
                }
                tb.Order[k] = id;
            }
            int rows = Mathf.Max(_tables[0].Count, _tables[1].Count);
            if (rows != _rowsShown)
            {
                _rowsShown = rows;
                float h = Height(rows);
                _board.sizeDelta = new Vector2(_board.sizeDelta.x, h);
                MenuUi.FitPanel(_panel, _board.sizeDelta.x, h);
                for (int t = 0; t < 2; t++) MenuUi.Place(_tables[t].Rt, 24f + t * (TableW + Gap), 0f, TableW, h);
            }
            MatchState m = w.Match;
            for (int t = 0; t < 2; t++)
            {
                Table tb = _tables[t];
                double hill = t == 0 ? m.HillSeconds.Azure : m.HillSeconds.Crimson;
                HudText.Set(tb.Total, NumberCache.Int((int)System.Math.Floor(hill)));
                int picksKey = CriticalMass.Sim.Core.HutChoices.On(w) ? w.HutVote.Mask[t] : -2;   // b15-hook
                if (picksKey != tb.PicksKey)
                {
                    tb.PicksKey = picksKey;
                    HudText.Set(tb.Picks, Mechanics.B15Hud.Picks(w, (TeamId)t));
                }
                for (int r = 0; r < MaxRows; r++)
                {
                    Row row = tb.Rows[r];
                    bool on = r < tb.Count;
                    if (row.Rt.gameObject.activeSelf != on) row.Rt.gameObject.SetActive(on);
                    if (!on) { row.Actor = -1; continue; }
                    FillRow(row, tally.Tally(tb.Order[r]), localActor);
                }
            }
        }

        static bool Before(World w, int a, int b)
        {
            Actor x = w.Actors[a], y = w.Actors[b];
            if (x.Kills != y.Kills) return x.Kills > y.Kills;
            if (x.HillSeconds != y.HillSeconds) return x.HillSeconds > y.HillSeconds;
            return a < b;
        }

        void FillRow(Row row, ActorTally s, int localActor)
        {
            int cls = Mathf.Clamp((int)s.Cls, 0, KillWords.ClassUpper.Length - 1);
            bool own = s.Id == localActor;
            bool dim = !s.Alive;
            if (row.Actor != s.Id || row.Own != own || row.Dim != dim || !row.Styled)
            {
                row.Actor = s.Id;
                row.Own = own;
                row.Dim = dim;
                row.Styled = true;
                row.Plate.SetFill(own ? Bold ? BoldLook.Gold.Face : CMTokens.ToolBrass.Color : CMTokens.WithAlpha(RowDark, row.Index % 2 == 0 ? 0.55f : 0.3f));
                Color text = own ? (Bold ? BoldLook.OnGold : MenuLook.On ? MenuLook.Dark : CMTokens.VoidNavy.Color) : CMTokens.WarmCream.Color;
                text.a = dim ? 0.5f : 1f;
                if (row.Face != null) row.Face.color = new Color(1f, 1f, 1f, text.a);
                // navy text on brass takes a cream outline to stay a sticker; cream text keeps the navy outline
                Color outline = own ? CMTokens.WarmCream.Color : CMTokens.VoidNavy.Color;
                for (int c = 0; c < Columns; c++)
                {
                    row.Cells[c].color = text;
                    if (MenuLook.On) MenuLook.Carve(row.Cells[c], own);
                    TextOutline o = row.Outlines[c];
                    if (o != null && o.OutlineColor != outline) { o.OutlineColor = outline; row.Cells[c].SetVerticesDirty(); }
                }
            }
            if (row.Face != null) ShowFace(row, cls, s.Team);
            if (row.Face == null || !row.Face.enabled)
                row.Badge.Set(UiIcons.Portrait[cls, (int)s.Team], _tier);   // b14 final look: the rebuilt portraits, as the HUD and class cards (was the class glyph)
            // Mechanics depth (U-067): named bots with their play style ("THORN  BRAWLER"); the class word without names.
            // b15 profile: a human's mastery title after the name and the frame ring on the badge (cosmetic, from the lobby / profile)
            CriticalMass.Net.CosmeticLook look = CriticalMass.Runtime.Progression.LookRegistry.For(s.Id);
            string labelBase = View.Mechanics.DepthNames.RowLabel(s.Id, own, KillWords.You, KillWords.ClassUpper[cls]);
            string title = look.Title > 0 ? CriticalMass.Runtime.Progression.MetaWords.Title(s.Cls, look.Title) : null;
            if (!ReferenceEquals(labelBase, row.LabelBase) || !ReferenceEquals(title, row.LabelTitle) || row.Label == null)
            {
                row.LabelBase = labelBase;
                row.LabelTitle = title;
                row.Label = title != null ? labelBase + "  " + title : labelBase;
            }
            HudText.SetOneLine(row.Cells[0], row.Label, WordPx, _plain ? 18 : 13);
            bool framed = look.Frame > 0;
            if (row.Frame.gameObject.activeSelf != framed) row.Frame.gameObject.SetActive(framed);
            if (framed) CriticalMass.Runtime.Progression.LookView.Ring(row.Frame, look.Frame, 0f, new Color(0f, 0f, 0f, 0f));
            World w = _world;
            bool levels = w != null && View.Mechanics.DepthRead.StationsOn(w);
            int lvl = levels ? View.Mechanics.DepthRead.Level(w, s.Team, s.Cls) : 0, max = levels ? View.Mechanics.DepthRead.MaxLevel(w) : 0;
            for (int p = 0; p < 3; p++)
            {
                bool on = levels && p < max;
                VectorShape pip = row.Pips[p];
                if (pip.gameObject.activeSelf != on) pip.gameObject.SetActive(on);
                if (!on) continue;
                Color pc = p < lvl ? CMTokens.ToolBrass.Color : CMTokens.MeterEmpty.Color;
                if (pip.FillColor != pc) pip.SetFill(pc);
            }
            HudText.Set(row.Cells[1], NumberCache.Int(s.Knockouts));
            HudText.Set(row.Cells[2], NumberCache.Int(s.Deaths));
            HudText.Set(row.Cells[3], NumberCache.Int((int)System.Math.Floor(s.HillSeconds)));
            HudText.Set(row.Cells[4], NumberCache.Int(s.BiomassDelivered));
            HudText.Set(row.Cells[5], NumberCache.Int(s.CorruptionDelivered));
            CriticalMass.Runtime.Hud.Player.PlayerHud px = CriticalMass.Runtime.Hud.Player.PlayerHud.Current;
            HudText.Set(row.Cells[8], NumberCache.Int(px != null ? px.Assists.Assists(s.Id) : 0));
            if (_plain) return;
            // player-experience lane D (P5 F12): damage and healing from MatchStats (the results screen's numbers), assists
            // from the HUD's tracker (an 8 s damage window before a knock-out by someone else)
            CriticalMass.Runtime.Game.MatchStats ms = CriticalMass.Runtime.Game.MatchStatsRecorder.Current;
            CriticalMass.Runtime.Game.ActorStats st = ms != null && ms.Actors != null && s.Id >= 0 && s.Id < ms.ActorCount && s.Id < ms.Actors.Length ? ms.Actors[s.Id] : null;
            HudText.Set(row.Cells[6], NumberCache.Int(st != null ? (int)System.Math.Round(st.Damage) : 0));
            HudText.Set(row.Cells[7], NumberCache.Int(st != null ? (int)System.Math.Round(st.HealingDone) : 0));
        }

        // ---- read-back for tests and captures

        /// <summary>Rows shown for a team.</summary>
        public int RowCount(TeamId team) => _tables[(int)team].Count;
        /// <summary>Actor id on row r of team's table (-1 when the row is empty).</summary>
        public int RowActor(TeamId team, int r) => r >= 0 && r < MaxRows ? _tables[(int)team].Rows[r].Actor : -1;
        /// <summary>The picture in row r's portrait (the demo's board).</summary>
        public Texture Portrait(TeamId team, int r) => _tables[(int)team].Rows[r].Face != null ? _tables[(int)team].Rows[r].Face.mainTexture : null;
        /// <summary>Cell text (column 0 class ... 5 corruption).</summary>
        public string Cell(TeamId team, int r, int column) =>
            r >= 0 && r < MaxRows && column >= 0 && column < Columns ? _tables[(int)team].Rows[r].Cells[column].text : null;
    }
}
