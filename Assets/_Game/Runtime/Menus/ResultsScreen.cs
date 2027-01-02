using System.Globalization;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Progression;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>
    /// DG-01 results: VICTORY / DEFEAT / DRAW from the player's side, and why: both teams' hill seconds (words and a split
    /// bar, the only win condition), the Kaiju's outcome and its reason (allegiance or instability at the hatch, its
    /// knock-outs), the player's own line (knock-outs, deaths, hill time, biomass and corruption fed, damage, points) and
    /// an MVP per team (MatchStats points). PLAY AGAIN is focused, so one press starts the next match on a new seed;
    /// CHANGE CLASS opens match setup (its Back returns here); MAIN MENU. Back = Main menu.
    /// <para>2026-11-12 (UI rough spots): ONE layout (ResultsLayout). Headline on top, a tab row (SUMMARY, REWARDS,
    /// ACHIEVEMENTS, HIGHLIGHTS), one page at a time in the content area, and the way-out row (MAIN MENU, CHANGE CLASS,
    /// PLAY AGAIN) always visible under it. Nothing opens over anything else: the rewards drawer, the achievement list and
    /// the separate highlights overlay that used to cover the cards are now pages. The highlights page draws its own
    /// stills and, when a still could not be captured, the moment's fighter (or the hatched Kaiju) instead of an empty
    /// tile. LB / RB (or Q / E) switch pages; Back returns to the summary first, then to the main menu.</para>
    /// </summary>
    public sealed class ResultsScreen : FlowScreen
    {
        MenuItem _again, _change, _menu, _save;
        readonly MenuItem[] _tabs = new MenuItem[ResultsLayout.TabCount];
        readonly VectorShape[] _tabMarks = new VectorShape[ResultsLayout.TabCount];
        readonly RectTransform[] _pages = new RectTransform[ResultsLayout.TabCount];
        RewardsPanel _rewards;
        Text _noRewards, _achCount, _saveStatus;
        readonly VectorShape[] _achPlates = new VectorShape[Achievements.All.Length];
        readonly Text[] _achTitle = new Text[Achievements.All.Length], _achLine = new Text[Achievements.All.Length],
            _achState = new Text[Achievements.All.Length];
        readonly RawImage[] _stills = new RawImage[3];
        readonly HudIcon[] _stand = new HudIcon[3];
        readonly VectorShape[] _tileFill = new VectorShape[3];
        readonly Text[] _tileLabel = new Text[3], _tileTime = new Text[3], _tileEmpty = new Text[3];
        bool _photoHooked;

        /// <summary>Tab labels in ResultsTab order (b15: MATCH STORY second).</summary>
        public static readonly string[] TabNames = { "SUMMARY", MatchWords.StoryTab, "REWARDS", "ACHIEVEMENTS", "HIGHLIGHTS" };

        // ---- b15 items 1 and 2: the MATCH STORY page (lead graph, turning point, role awards, your best) ----
        LeadGraph _graph;
        Text _turn, _awardsHeading, _bestTitle, _bestLine, _youBest, _axisTop, _axisMid, _axisZero;
        readonly Text[] _axisTimes = new Text[9];
        readonly GraphSwatch[] _swatches = new GraphSwatch[ResultsLayout.LegendItems];
        readonly Text[] _legend = new Text[ResultsLayout.LegendItems];
        readonly VectorShape[] _awardPlates = new VectorShape[ResultsLayout.AwardRows];
        readonly HudIcon[] _awardPortrait = new HudIcon[ResultsLayout.AwardRows];
        readonly Text[] _awardTitle = new Text[ResultsLayout.AwardRows], _awardLine = new Text[ResultsLayout.AwardRows],
            _awardWho = new Text[ResultsLayout.AwardRows];
        AwardResult[] _awards;
        public AwardResult[] AwardsShown => _awards;
        public string TurningPointText => _turn != null ? _turn.text : string.Empty;
        public string YourBestText => _youBest != null ? _youBest.text : string.Empty;
        public LeadGraph Graph => _graph;

        /// <summary>The page on show.</summary>
        public ResultsTab ActiveTab { get; private set; } = ResultsTab.Summary;
        public MenuItem TabItem(ResultsTab t) => _tabs[(int)t];
        public MenuItem RewardsItem => _tabs[(int)ResultsTab.Rewards];
        public MenuItem HighlightsItem => _tabs[(int)ResultsTab.Highlights];
        public RewardsPanel Rewards => _rewards;
        public bool RewardsOpen => ActiveTab == ResultsTab.Rewards;
        public bool AchievementsOpen => ActiveTab == ResultsTab.Achievements;
        public bool HighlightsOpen => ActiveTab == ResultsTab.Highlights;
        /// <summary>The still or stand-in shown on highlight tile k (tests): a captured still, else null.</summary>
        public Texture StillShown(int k) => k >= 0 && k < 3 && _stills[k] != null && _stills[k].enabled ? _stills[k].texture : null;
        /// <summary>True when tile k shows a picture (a captured still or the fighter stand-in), never an empty tile.</summary>
        public bool TileHasPicture(int k) => k >= 0 && k < 3 && ((_stills[k] != null && _stills[k].enabled) ||
                                                                  (_stand[k] != null && _stand[k].Image.enabled));
        /// <summary>The page roots (tests: exactly one is active).</summary>
        public RectTransform Page(ResultsTab t) => _pages[(int)t];
        public string SaveStatusText => _saveStatus != null ? _saveStatus.text : string.Empty;

        Text _title, _line, _reason, _azSecs, _crSecs, _footer;
        VectorShape _bar;
        HudIcon _kaijuIcon, _youPortrait;
        Text _kaijuCaption, _kaijuReason, _kaijuKOs, _kaijuKills, _youName;
        readonly Text[] _statValues = new Text[7];
        readonly HudIcon[] _mvpPortrait = new HudIcon[2];
        readonly Text[] _mvpName = new Text[2], _mvpLine = new Text[2], _mvpPoints = new Text[2];
        World _world;
        MatchStats _stats;
        MatchSummary _sum;
        int _tier = 2;

        public MatchSummary Summary => _sum;
        public MatchStats Stats => _stats;
        public MenuItem PlayAgainItem => _again;
        public MenuItem ChangeClassItem => _change;
        public MenuItem MainMenuItem => _menu;
        public string TitleText => _title != null ? _title.text : "";
        public string ReasonText => _reason != null ? _reason.text : "";

        protected override string HintKeys => "ENTER SELECT   ·   ESC BACK";
        protected override string HintPad => "A SELECT   ·   B BACK";
        protected override float WashAlpha => 0.78f;
        protected override string Backdrop => "bg-results";

        // ---- the demo build: one page (ResultsBoard) and the fighter's stage in place of the tabs
        ResultsBoard _board;
        readonly ResultStage _stage = new ResultStage();
        /// <summary>The demo build's one page (tests); null in a normal build.</summary>
        public ResultsBoard Board => _board;
        public ResultStage Stage => _stage;

        void BuildBoard(RectTransform space)
        {
            _board = new ResultsBoard(space);
            _title = _board.Title;
            bool bold = MenuLook.Bold;
            Rect a = bold ? new Rect(659f, 900f, 480f, 108f) : new Rect(680f, 926f, 500f, 104f), c = bold ? new Rect(1183f, 908f, 360f, 92f) : new Rect(1210f, 932f, 370f, 92f),
                h = bold ? new Rect(1569f, 908f, 240f, 92f) : new Rect(1610f, 932f, 260f, 92f);
            _again = MenuUi.Item(space, "Play Again", a.x, a.y, a.width, a.height, ResultsWords.Again, MenuItem.Kind.Button, bold ? 76 : 70, true, CMTokens.Display, "gold-l");
            _change = MenuUi.Item(space, "Change Class", c.x, c.y, c.width, c.height, ResultsWords.Change, MenuItem.Kind.Button, bold ? 52 : 48, true, CMTokens.Display);
            _menu = MenuUi.Item(space, "Home", h.x, h.y, h.width, h.height, ResultsWords.Home, MenuItem.Kind.Button, bold ? 52 : 50, true, CMTokens.Display);
            _again.Submitted = () => Director.PlayAgain();
            _change.Submitted = PressChange;
            _menu.Submitted = () => Director.ToMainMenu();
            MenuItem[] row = { _again, _change, _menu };
            for (int i = 0; i < row.Length; i++)
                row[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit, selectOnLeft = row[(i + row.Length - 1) % row.Length], selectOnRight = row[(i + 1) % row.Length],
                };
            ResultsHighlights.AutoShowOnMatchEnd = false;
            RewardsOverlay.AutoShow = false;
            AchievementToast.ShowListAtMatchEnd = false;
            DefaultFocus = _again;
        }

        void RefreshBoard()
        {
            ActorStats me = _stats.ActorCount > LocalSeat.Actor ? _stats.Actors[LocalSeat.Actor] : null;
            MatchState m = _world.Match;
            _board.Bind(_sum.Winner, m.HillSeconds.Azure, m.HillSeconds.Crimson, _sum.Kaiju, me != null ? me.Cls : ClassId.Warrior, _sum.PlayerTeam, me != null ? me.HillSeconds : 0, ResultsWords.BestLine(me), View.Art.NewKaijuEgg.Purple(_world), ResultsWords.TallyLine(me), EndStory.InPoints(_sum.Kaiju, _world.Config));
            TellStory(me, m);
        }

        // ---- the end page's story (EndStory): why, what you did well, one thing to try ----
        readonly EndPraise[] _praise = new EndPraise[3];
        EndFacts _facts;
        EndReason _reason2;
        EndTip _tip;
        ClassId _tryClass;
        bool _hasTry;
        public EndFacts Facts => _facts;
        public EndReason StoryReason => _reason2;
        public EndTip StoryTip => _tip;
        /// <summary>The class CHANGE CLASS opens on: one not yet played this session, else the one just played.</summary>
        public bool ClassToTry(out ClassId c) { c = _tryClass; return _hasTry; }

        void TellStory(ActorStats me, MatchState m)
        {
            MatchTimeline tl = _stats.Timeline;
            int fedAzure = 0, fedCrimson = 0;
            for (int i = 0; i < _stats.ActorCount; i++)
            {
                ActorStats a = _stats.Actors[i];
                if (a == null) continue;
                if (a.Team == TeamId.Azure) fedAzure += a.Biomass; else fedCrimson += a.Biomass;
            }
            bool whole = _stats.EventsMissed == 0;
            double length = tl != null ? tl.MatchSeconds : _world.Config.MatchSeconds;
            _facts = EndStory.Read(tl, _sum.Winner, _sum.PlayerTeam, m.HillSeconds.Azure, m.HillSeconds.Crimson, m.Time, length, whole, fedAzure, fedCrimson, _world.Config);
            _reason2 = EndStory.Reason(_facts);
            ClassId cls = me != null ? me.Cls : _stats.StartClass;
            EndStory.Remember(cls);
            _hasTry = EndStory.Untried(EndStory.Tried, cls, out _tryClass);
            if (!_hasTry) _tryClass = cls;
            int n = EndStory.Praise(me, _stats.Actors, _stats.ActorCount, _facts, whole, _praise);
            string p1 = n > 0 ? EndStory.Line(_praise[0], me, _stats.Actors, _stats.ActorCount, _facts, whole) : null;
            string p2 = n > 1 ? EndStory.Line(_praise[1], me, _stats.Actors, _stats.ActorCount, _facts, whole) : null;
            _tip = EndStory.Tip(_reason2, _facts, me, _hasTry);
            _board.Tell(EndStory.Big(_reason2, _facts), EndStory.Small(_reason2, _facts), p1, p2, EndStory.TipLine(_tip, _tryClass, _facts.InPoints), tl,
                _facts.HasSwing ? _facts.SwingFrom : -1, _facts.HasSwing ? _facts.SwingTo : -1);
        }

        void OpenStage()
        {
            if (_board == null || _sum == null || _stats == null || _stats.ActorCount <= LocalSeat.Actor) return;
            ClassId cls = _stats.Actors[LocalSeat.Actor].Cls;
            if (_board.Bold)
            {
                _shown = ResultStage.Showing.Closed;
                _board.ShowLive(null, default);
                _stage.Beside = BesidePage;
                _stage.Open(cls, _sum.PlayerTeam, _sum.Winner, StageScale);
                ShowStage();
                return;
            }
            bool on = _stage.Show(_stats.Actors[LocalSeat.Actor].Cls, _sum.PlayerTeam, _sum.Winner, ResultsBoard.Stage.width, ResultsBoard.Stage.height);
            _board.StageImage.texture = _stage.Texture;
            _board.StageImage.enabled = on;
        }

        ResultStage.Showing _shown;
        float StageScale => Canvas != null ? Canvas.scaleFactor : 1f;
        float BesidePage => Canvas != null ? (((RectTransform)Canvas.transform).rect.width - HudLayout.RefW) * 0.5f : 0f;

        /// <summary>The match is over; this page comes up in a moment (FlowDirector): the fighter's clips start loading.</summary>
        public static void Prepare(World w)
        {
            if (MenuLook.BoldMenus && w != null && w.ActorCount > LocalSeat.Actor) ResultStage.Prepare(w.Actors[LocalSeat.Actor].Cls, w.Match.Winner);
        }

        /// <summary>The page's fighter gets ready in this many real seconds before the match ends.</summary>
        public const double RehearseSeconds = 10;

        /// <summary>Whether this is the moment for it (pure): the clock is about to run out, and the match ends when it does.</summary>
        public static bool Rehearses(double secondsLeft, bool freePlay) => !freePlay && secondsLeft > 0 && secondsLeft <= RehearseSeconds;

        /// <summary>Every frame of a match (FlowDirector): near its end the stage gets ready behind it, one small step at a time.</summary>
        public void Rehearse(World w)
        {
            if (!MenuLook.BoldMenus || (_board != null && !_board.Bold) || w == null || w.ActorCount <= LocalSeat.Actor) return;
            if (!Rehearses(Flow.MatchSpeed.ToReal(w.Config.MatchSeconds - w.Match.Time), DemoHooks.FreePlay(w))) return;
            _stage.Beside = BesidePage;
            _stage.Rehearse(w.Actors[LocalSeat.Actor].Cls, w.Actors[LocalSeat.Actor].Team, StageScale);
        }

        int _warmFrames;
        /// <summary>Longest the loading screen waits for this, in frames.</summary>
        public const int WarmMostFrames = 90;

        /// <summary>Behind the opaque loading screen, a step a frame (FirstRunWarm): builds the page, draws it once unseen, and draws the
        /// fighter once so the graphics driver has built what he needs; then his files go again. true: done.</summary>
        public bool WarmStep(World w)
        {
            if (!MenuLook.BoldMenus || IsVisible || w == null || w.ActorCount <= LocalSeat.Actor) return true;
            if (_warmFrames == 0)
            {
                EnsureBuilt();
                Canvas.GetComponent<CanvasGroup>().alpha = 0f;
                Canvas.enabled = true;
                ResultFigureLook.LoadShader();
            }
            _stage.Rehearse(w.Actors[LocalSeat.Actor].Cls, w.Actors[LocalSeat.Actor].Team, 0.25f, 1);
            if (_stage.Got < ResultStage.Part.Ready && ++_warmFrames < WarmMostFrames && ResultFigure.On) return false;
            WarmEnd();
            return true;
        }

        /// <summary>Puts away what WarmStep brought up, also when the loading screen ran out of time in the middle of it.</summary>
        public void WarmEnd()
        {
            _warmFrames = 0;
            if (IsVisible) return;
            _stage.Release();
            if (Canvas != null) Canvas.enabled = false;
        }

        /// <summary>Puts what the stage has on the bold page: the live fighter with his shadow, or the still picture.</summary>
        void ShowStage()
        {
            bool live = _stage.State == ResultStage.Showing.Live;
            if (live && _board.StageImage.texture != _stage.Texture) _board.ShowLive(_stage.Texture, _stage.Place);
            else if (!live && _stage.State != _shown && _stage.State == ResultStage.Showing.Still) _board.ShowStill(_stats.Actors[LocalSeat.Actor].Cls, _stats.Actors[LocalSeat.Actor].Team);
            _shown = _stage.State;
            if (live) _board.MoveLive(_stage.Place);
            if (live && _stage.Shadow(out float middle, out float width, out float strength)) _board.Ground(_stage.AxisX + middle, width, strength);
        }

        // The painting covers the whole screen, so the finished match behind it is not drawn (a menu's MenuCover does this for the title's
        // match only). In the game only: the editor's pictures and tests keep the camera as it is.
        UnityEngine.Camera _covered;
        int _coveredMask;

        void CoverWorld(bool on)
        {
            if (on == (_covered != null)) return;
            if (on)
            {
                UnityEngine.Camera cam = Canvas != null ? Canvas.worldCamera : null;
                if (cam == null || Application.isEditor || MenuCover.On) return;
                _covered = cam;
                _coveredMask = cam.cullingMask;
                cam.cullingMask = TitleBackdrop.FrozenCullingMask(Canvas.gameObject.layer);
                return;
            }
            _covered.cullingMask = _coveredMask;
            _covered = null;
        }

        /// <summary>The page is not up and is not coming: what a rehearsal got ready stays for the end of the match.</summary>
        void CloseStage()
        {
            if (_board.Bold)
            {
                if (_stage.State == ResultStage.Showing.Closed) return;
                _board.ShowLive(null, default);
                _stage.Release();
                return;
            }
            if (!_stage.Built) return;
            _board.StageImage.enabled = false;
            _board.StageImage.texture = null;
            _stage.Release();
        }

        protected override void Update()
        {
            base.Update();
            if (_board == null) return;
            CoverWorld(_board.Bold && PictureUp);
            if (IsVisible && _board.Bold)
            {
                _stage.Beside = BesidePage;
                _stage.Tick(Time.unscaledDeltaTime, StageScale);
                ShowStage();
            }
            else if (IsVisible) _stage.Tick(Time.unscaledDeltaTime);
            else if (!IsLeaving) CloseStage();   // it stays for the short fade
        }

        static readonly string[] StatNames = { "KNOCK-OUTS", "DEATHS", "HILL TIME", "BIOMASS FED", "CORRUPTION FED", "DAMAGE", "POINTS" };

        static Text L(Transform parent, string name, Typeface face, int size, Color c, TextAnchor a, Rect r, float outline, int min = UiScale.TypeMin) =>
            MenuUi.Fit(MenuUi.Label(parent, name, face, size, c, a, r.x, r.y, r.width, r.height, "", outline), min);

        protected override void BuildContent(RectTransform space)
        {
            if (MenuLook.Building)
            {
                BuildBoard(space);
                return;
            }
            // ---- headline zone ----
            Rect tr = ResultsLayout.Title;
            _title = L(space, "Title", CMTokens.Display, UiScale.TypeHero, Cream, TextAnchor.MiddleCenter, tr, 6f, UiScale.TypeTitle);
            _line = L(space, "Line", CMTokens.Ui, UiScale.TypeBody, Cream, TextAnchor.MiddleCenter, ResultsLayout.Line, 2f);
            _reason = L(space, "Reason", CMTokens.Display, UiScale.TypeHeading, Brass, TextAnchor.MiddleCenter, ResultsLayout.Reason, 3f, UiScale.TypeSmall);
            // Hill split bar: Azure's share of the hill seconds from the left, Crimson's the rest.
            _azSecs = L(space, "Azure Hill", CMTokens.Mono, UiScale.TypeBody, CMTokens.Azure.Color, TextAnchor.MiddleRight, ResultsLayout.AzureSecs, 3f);
            _azSecs.color = CMTokens.Azure.Color;
            Rect hb = ResultsLayout.HillBar;
            _bar = MenuUi.Shape(space, "Hill Bar", ShapeKind.RoundRect, hb.x, hb.y, hb.width, hb.height, CMTokens.Azure.Color, -1f);
            _bar.EmptyColor = CMTokens.Crimson.Color;
            _crSecs = L(space, "Crimson Hill", CMTokens.Mono, UiScale.TypeBody, CMTokens.CrimsonInk.Color, TextAnchor.MiddleLeft, ResultsLayout.CrimsonSecs, 3f);
            _crSecs.color = CMTokens.CrimsonInk.Color;

            // ---- tab row ----
            for (int i = 0; i < ResultsLayout.TabCount; i++)
            {
                Rect r = ResultsLayout.Tab(i);
                var tab = (ResultsTab)i;
                MenuItem it = MenuUi.Item(space, "Tab " + TabNames[i], r.x, r.y, r.width, r.height, TabNames[i], MenuItem.Kind.Button,
                    UiScale.TypeBody, true, CMTokens.Display);
                it.Body.Radius = 14f;
                it.Submitted = () => ShowTab(tab);
                _tabs[i] = it.AsTab();
                // The page on show: a brass bar under its tab (focus is the brass fill, so the two never read the same).
                _tabMarks[i] = MenuUi.Shape(space, "Tab Mark " + i, ShapeKind.RoundRect, r.x + 24f, r.yMax + 3f, r.width - 48f, 6f, Brass, 3f);
                _tabMarks[i].OutlinePx = 0f;
                _tabMarks[i].RimPx = 0f;
            }

            // ---- pages (one visible at a time, all inside ResultsLayout.Content) ----
            for (int i = 0; i < ResultsLayout.TabCount; i++)
            {
                _pages[i] = MenuUi.Rt(space, "Page " + TabNames[i]);
                MenuUi.Place(_pages[i], 0f, 0f, HudLayout.RefW, HudLayout.RefH);
            }
            RectTransform sum = _pages[(int)ResultsTab.Summary];
            BuildKaiju(sum, ResultsLayout.Card(0).x);
            BuildYou(sum, ResultsLayout.Card(1).x);
            BuildMvps(sum, ResultsLayout.Card(2).x);
            BuildStoryPage(_pages[(int)ResultsTab.Story]);
            BuildRewardsPage(_pages[(int)ResultsTab.Rewards]);
            BuildAchievementsPage(_pages[(int)ResultsTab.Achievements]);
            BuildHighlightsPage(_pages[(int)ResultsTab.Highlights]);

            // ---- the way out, always visible ----
            Rect mr = ResultsLayout.MainMenuButton, cr = ResultsLayout.ChangeClassButton, pr = ResultsLayout.PlayAgainButton;
            // Home lobby (feat/lobby): one press back to HOME, where this match's rewards land on the player card.
            _menu = Button(space, "Main Menu", mr.x, mr.y, mr.width, mr.height, "HOME", () => Director.ToMainMenu(), UiScale.TypeButton);
            _change = Button(space, "Change Class", cr.x, cr.y, cr.width, cr.height, "CHANGE CLASS", PressChange, UiScale.TypeButton);
            _again = Button(space, "Play Again", pr.x, pr.y, pr.width, pr.height, "PLAY AGAIN", () => Director.PlayAgain(), UiScale.TypeHeading);
            _again.Body.RimPx = 4f;
            _again.Body.SetRim(Brass);
            WireNavigation();

            // The results own the end of the match: the highlights, the rewards and the achievement list never open by
            // themselves over it (their own overlays stay for builds without the flow).
            ResultsHighlights.AutoShowOnMatchEnd = false;
            RewardsOverlay.AutoShow = false;
            AchievementToast.ShowListAtMatchEnd = false;
            DefaultFocus = _again;
            _footer = L(space, "Footer", CMTokens.Mono, UiScale.TypeSmall, CMTokens.WithAlpha(Cream, 0.7f), TextAnchor.MiddleRight, ResultsLayout.Footer, 2f);
            ShowTab(ResultsTab.Summary);
        }

        /// <summary>Tabs: left/right wrap, down to the buttons. Buttons: left/right wrap, up to the tab on show.</summary>
        void WireNavigation()
        {
            if (_board != null) return;   // wired where it was built
            MenuItem[] row = { _menu, _change, _again };
            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = _tabs[(i + _tabs.Length - 1) % _tabs.Length],
                    selectOnRight = _tabs[(i + 1) % _tabs.Length],
                    selectOnDown = ActiveTab == ResultsTab.Highlights && _save != null ? _save : _again,
                };
            }
            MenuItem up = _tabs[(int)ActiveTab];
            if (ActiveTab == ResultsTab.Highlights && _save != null)
            {
                up = _save;
                _save.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit, selectOnUp = _tabs[(int)ActiveTab], selectOnDown = _again,
                };
            }
            for (int i = 0; i < row.Length; i++)
            {
                row[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = row[(i + row.Length - 1) % row.Length],
                    selectOnRight = row[(i + 1) % row.Length],
                    selectOnUp = up,
                };
            }
        }

        /// <summary>Shows one page; the others hide. Never covers the headline or the button row.</summary>
        public void ShowTab(ResultsTab tab)
        {
            if (_board != null) return;   // one page
            ActiveTab = tab;
            MomentRecorder.HighlightsPageOpen = tab == ResultsTab.Highlights && IsVisible;
            for (int i = 0; i < ResultsLayout.TabCount; i++)
            {
                bool on = i == (int)tab;
                if (_pages[i] != null && _pages[i].gameObject.activeSelf != on) _pages[i].gameObject.SetActive(on);
                if (_tabMarks[i] != null) _tabMarks[i].gameObject.SetActive(on);
                if (_tabs[i] != null) _tabs[i].SetChosen(on);
            }
            switch (tab)
            {
                case ResultsTab.Rewards: RefreshRewards(); break;
                case ResultsTab.Achievements: RefreshAchievements(); break;
                case ResultsTab.Highlights: RefreshHighlights(); break;
            }
            if (_menu != null) WireNavigation();
            // A focus left on a page that just hid moves to the tab of the page on show (focus is never lost).
            MenuItem f = Focused;
            if (f != null && !f.gameObject.activeInHierarchy && _tabs[(int)tab] != null) Focus(_tabs[(int)tab]);
        }

        void StepTab(int d) => ShowTab((ResultsTab)(((int)ActiveTab + d + ResultsLayout.TabCount) % ResultsLayout.TabCount));

        // ---------------------------------------------------------------- b15 match story page

        void BuildStoryPage(RectTransform page)
        {
            Rect sp = ResultsLayout.StoryPanel, ap = ResultsLayout.AwardsPanel;
            MenuUi.Panel(page, "Story Panel", sp.x, sp.y, sp.width, sp.height);
            MenuUi.Panel(page, "Awards Panel", ap.x, ap.y, ap.width, ap.height);
            _turn = L(page, "Turning Point", CMTokens.Ui, UiScale.TypeBody, Cream, TextAnchor.MiddleLeft, ResultsLayout.StoryTurn, 2f);

            Rect g = ResultsLayout.StoryGraph;
            RectTransform grt = MenuUi.Rt(page, "Lead Graph");
            MenuUi.Place(grt, g.x, g.y, g.width, g.height);
            _graph = grt.gameObject.AddComponent<LeadGraph>();
            _graph.raycastTarget = false;
            _graph.Ink = CMTokens.VoidNavy.Color;
            _graph.GuideColor = CMTokens.WithAlpha(Cream, 0.12f);
            _graph.RuleColor = CMTokens.WithAlpha(Cream, 0.4f);

            Rect ay = ResultsLayout.StoryAxisY;
            _axisTop = L(page, "Axis Top", CMTokens.Mono, UiScale.TypeSmall, Cream, TextAnchor.UpperRight, new Rect(ay.x, g.y - 6f, ay.width, 28f), 2f);
            _axisMid = L(page, "Axis Mid", CMTokens.Mono, UiScale.TypeSmall, Cream, TextAnchor.MiddleRight, new Rect(ay.x, g.center.y - 14f, ay.width, 28f), 2f);
            _axisZero = L(page, "Axis Zero", CMTokens.Mono, UiScale.TypeSmall, Cream, TextAnchor.LowerRight, new Rect(ay.x, g.yMax - 22f, ay.width, 28f), 2f);
            Rect ax = ResultsLayout.StoryAxisX;
            for (int i = 0; i < _axisTimes.Length; i++)
                _axisTimes[i] = L(page, "Axis Time " + i, CMTokens.Mono, UiScale.TypeSmall, Cream, TextAnchor.MiddleCenter, new Rect(g.x - 28f, ax.y, 56f, ax.height), 2f);

            var styles = new[] { GraphSwatch.Style.Solid, GraphSwatch.Style.Dashed, GraphSwatch.Style.Diamond, GraphSwatch.Style.Square, GraphSwatch.Style.Circle };
            for (int i = 0; i < ResultsLayout.LegendItems; i++)
            {
                Rect li = ResultsLayout.LegendItem(i);
                RectTransform srt = MenuUi.Rt(page, "Legend Swatch " + i);
                MenuUi.Place(srt, li.x + 8f, li.y + li.height * 0.5f - 12f, 44f, 24f);
                _swatches[i] = srt.gameObject.AddComponent<GraphSwatch>();
                _swatches[i].Kind = styles[i];
                _swatches[i].Ink = CMTokens.VoidNavy.Color;
                _swatches[i].raycastTarget = false;
                // b15 Editor review: written at build time the words were wiped by the label's fit (all five legend labels
                // read ""); RefreshStory sets them through HudText like every other label on the page.
                _legend[i] = L(page, "Legend " + i, CMTokens.Ui, UiScale.TypeSmall, Cream, TextAnchor.MiddleLeft, new Rect(li.x + 60f, li.y, li.width - 64f, li.height), 2f);
            }

            _awardsHeading = L(page, "Awards Heading", CMTokens.Display, UiScale.TypeHeading, Brass, TextAnchor.MiddleCenter, ResultsLayout.AwardsHeading, 3f, UiScale.TypeSmall);
            HudText.Set(_awardsHeading, MatchWords.AwardsHeading);
            Rect bb = ResultsLayout.AwardsBest;
            VectorShape bestPlate = MenuUi.Shape(page, "Your Best Plate", ShapeKind.RoundRect, bb.x, bb.y, bb.width, bb.height, CMTokens.WithAlpha(Brass, 0.22f), 14f);
            bestPlate.OutlinePx = 0f;
            bestPlate.RimPx = 2f;
            bestPlate.RimColor = Brass;
            _bestTitle = L(page, "Your Best Title", CMTokens.Display, UiScale.TypeSmall, Brass, TextAnchor.MiddleLeft, new Rect(bb.x + 16f, bb.y, 150f, bb.height), 2f);
            HudText.Set(_bestTitle, MatchWords.BestPrefix);
            _bestLine = L(page, "Your Best Line", CMTokens.Ui, UiScale.TypeBody, Cream, TextAnchor.MiddleLeft, new Rect(bb.x + 170f, bb.y, bb.width - 186f, bb.height), 2f);
            for (int i = 0; i < ResultsLayout.AwardRows; i++)
            {
                Rect r = ResultsLayout.AwardRow(i);
                VectorShape plate = MenuUi.Shape(page, "Award " + i, ShapeKind.RoundRect, r.x, r.y, r.width, r.height, CMTokens.VoidNavy.Color, 12f);
                plate.OutlinePx = 0f;
                plate.RimPx = 2f;
                _awardPlates[i] = plate;
                _awardPortrait[i] = HudIcon.Make(page, "Award Portrait " + i, r.x + 8f, r.y + 6f, 52f, 52f);
                _awardTitle[i] = L(page, "Award Title " + i, CMTokens.Display, UiScale.TypeSmall, Brass, TextAnchor.MiddleLeft, new Rect(r.x + 70f, r.y + 4f, 250f, 28f), 2f);
                HudText.Set(_awardTitle[i], MatchWords.AwardTitles[i]);
                _awardWho[i] = L(page, "Award Who " + i, CMTokens.Display, UiScale.TypeSmall, Cream, TextAnchor.MiddleRight, new Rect(r.x + 324f, r.y + 4f, r.width - 336f, 28f), 2f);
                _awardLine[i] = L(page, "Award Line " + i, CMTokens.Ui, UiScale.TypeSmall, Cream, TextAnchor.MiddleLeft, new Rect(r.x + 70f, r.y + 32f, r.width - 82f, 28f), 2f);
            }
        }

        void RefreshStory()
        {
            if (_graph == null || _stats == null || _world == null) return;
            MatchTimeline tl = _stats.Timeline;
            _graph.AzureColor = CMTokens.Team(TeamId.Azure);
            _graph.CrimsonColor = CMTokens.Team(TeamId.Crimson);
            _graph.SetData(tl);
            _swatches[0].color = _graph.AzureColor;
            _swatches[1].color = _graph.CrimsonColor;
            _swatches[2].color = CMTokens.WarmCream.Color;
            _swatches[3].color = CMTokens.WarmCream.Color;
            _swatches[4].color = CMTokens.WarmCream.Color;
            string[] legendWords = { MatchWords.LegendAzure, MatchWords.LegendCrimson, MatchWords.LegendHatch, MatchWords.LegendHut, MatchWords.LegendLead };
            for (int i = 0; i < _legend.Length && i < legendWords.Length; i++) if (_legend[i] != null) HudText.Set(_legend[i], legendWords[i]);
            HudText.Set(_turn, _sum != null ? _sum.TurningPoint : string.Empty);
            HudText.Set(_axisTop, MatchWords.Fill(MatchWords.AxisSeconds, "s", MatchWords.N(_graph.MaxY)));
            HudText.Set(_axisMid, MatchWords.Fill(MatchWords.AxisSeconds, "s", MatchWords.N(_graph.MaxY * 0.5)));
            HudText.Set(_axisZero, MatchWords.Fill(MatchWords.AxisSeconds, "s", "0"));
            Rect g = ResultsLayout.StoryGraph;
            int stepS = _graph.MaxT > 300 ? 120 : 60;
            for (int i = 0; i < _axisTimes.Length; i++)
            {
                double t = i * stepS;
                bool on = t <= _graph.MaxT + 0.5;
                _axisTimes[i].gameObject.SetActive(on);
                if (!on) continue;
                float x = g.x + (float)(t / _graph.MaxT) * g.width;
                MenuUi.Place(_axisTimes[i].rectTransform, x - 28f, ResultsLayout.StoryAxisX.y, 56f, ResultsLayout.StoryAxisX.height);
                HudText.Set(_axisTimes[i], MatchWords.Clock(t));
            }

            _awards = _stats.Awards();
            for (int i = 0; i < ResultsLayout.AwardRows && i < _awards.Length; i++)
            {
                AwardResult a = _awards[i];
                bool none = a.Actor < 0;
                bool mine = a.Actor == LocalSeat.Actor;
                _awardPlates[i].SetFill(mine ? CMTokens.WithAlpha(Brass, 0.35f) : none ? CMTokens.WithAlpha(CMTokens.VoidNavy.Color, 0.6f) : CMTokens.VoidNavy.Color);
                HudText.Set(_awardLine[i], RoleAwards.Line(a));
                _awardLine[i].color = none ? CMTokens.WithAlpha(Cream, 0.6f) : Cream;
                if (none)
                {
                    HudText.Set(_awardWho[i], string.Empty);
                    _awardPortrait[i].Image.enabled = false;
                    continue;
                }
                ActorStats who = _stats.Actors[a.Actor];
                _awardPortrait[i].Set(UiIcons.Portrait[(int)who.Cls, (int)who.Team], _tier);
                _awardPortrait[i].Image.enabled = _awardPortrait[i].Image.texture != null;
                HudText.Set(_awardWho[i], mine ? MatchWords.You : ActorName(a.Actor));
                _awardWho[i].color = mine ? Brass : CMTokens.TeamInk(who.Team);
            }
            HudText.Set(_bestLine, BestLineFor(LocalSeat.Actor));
        }

        string BestLineFor(int id)
        {
            if (_stats == null || id < 0 || id >= _stats.ActorCount) return string.Empty;
            return RoleAwards.BestLine(_stats.BestOf(id), _stats.Actors[id]);
        }

        // ---------------------------------------------------------------- rewards page

        void BuildRewardsPage(RectTransform page)
        {
            _rewards = RewardsPanel.Create(page, 0f, 0f);
            Rect f = ResultsLayout.Fitted(RewardsPanel.Width, RewardsPanel.PanelHeight);
            float s = ResultsLayout.FitScale(RewardsPanel.Width, RewardsPanel.PanelHeight);
            RectTransform rt = (RectTransform)_rewards.transform;
            rt.localScale = new Vector3(s, s, 1f);
            rt.anchoredPosition = new Vector2(f.center.x, -f.center.y);
            _rewards.gameObject.SetActive(false);
            Rect c = ResultsLayout.Content;
            _noRewards = L(page, "No Rewards", CMTokens.Ui, UiScale.TypeBody, Cream, TextAnchor.MiddleCenter,
                new Rect(c.x, c.center.y - 24f, c.width, 48f), 2f);
        }

        void RefreshRewards()
        {
            if (_rewards == null) return;
            // b13 S0 (PR #190 routed patch): a replay never earns rewards; MatchRewardTracker.Last may still hold the
            // previous match's, so the panel stays hidden while the driver shows a replay.
            FlowDirector fd = FlowDirector.Current;
            bool replay = fd != null && fd.Driver != null && fd.Driver.IsReplay;
            MatchRewards r = replay ? null : MatchRewardTracker.Last;
            bool has = r != null;
            if (has) _rewards.Show(r);
            else _rewards.gameObject.SetActive(false);
            HudText.Set(_noRewards, has ? string.Empty
                : replay ? "A replay pays nothing out." : "This match paid nothing out: finish a match to earn coins and SP.");
        }

        // ---------------------------------------------------------------- achievements page

        void BuildAchievementsPage(RectTransform page)
        {
            _achCount = L(page, "Count", CMTokens.Display, UiScale.TypeButton, Brass, TextAnchor.MiddleCenter, ResultsLayout.AchCount, 3f);
            int n = Mathf.Min(Achievements.All.Length, ResultsLayout.AchCols * ResultsLayout.AchRowsPerCol);
            for (int i = 0; i < n; i++)
            {
                Rect r = ResultsLayout.AchCell(i);
                VectorShape plate = MenuUi.Shape(page, "Achievement " + i, ShapeKind.RoundRect, r.x, r.y, r.width, r.height, CMTokens.VoidNavy.Color, 14f);
                plate.RimPx = 2f;
                _achPlates[i] = plate;
                Transform t = plate.transform;
                _achTitle[i] = L(t, "Name", CMTokens.Display, UiScale.TypeBody, Cream, TextAnchor.MiddleLeft, new Rect(24f, 8f, r.width - 220f, 32f), 2f);
                HudText.Set(_achTitle[i], Achievements.All[i].Title.ToUpperInvariant());
                _achLine[i] = L(t, "Rule", CMTokens.Ui, UiScale.TypeSmall, Cream, TextAnchor.UpperLeft, new Rect(24f, 42f, r.width - 220f, 36f), 2f);
                HudText.Set(_achLine[i], Achievements.All[i].Description);
                _achState[i] = L(t, "State", CMTokens.Display, UiScale.TypeSmall, Cream, TextAnchor.MiddleRight, new Rect(r.width - 196f, 0f, 172f, r.height), 2f);
            }
        }

        void RefreshAchievements()
        {
            Achievements a = Achievements.Current;
            int n = Achievements.All.Length;
            HudText.Set(_achCount, a != null ? a.UnlockedCount + " OF " + n + " UNLOCKED" : "0 OF " + n + " UNLOCKED");
            for (int i = 0; i < n && i < _achPlates.Length; i++)
            {
                if (_achPlates[i] == null) continue;
                bool now = a != null && a.EarnedThisMatch(i), ever = a != null && a.IsUnlocked(i);
                _achPlates[i].SetFill(now ? Brass : CMTokens.WithAlpha(CMTokens.PanelNavy.Color, ever ? 1f : 0.7f));
                Color text = now ? Navy : CMTokens.WithAlpha(Cream, ever ? 1f : 0.6f);
                _achTitle[i].color = text;
                _achLine[i].color = text;
                _achState[i].color = now ? Navy : ever ? Brass : CMTokens.WithAlpha(Cream, 0.6f);
                MenuLook.Carve(_achTitle[i], now);
                MenuLook.Carve(_achState[i], now);
                HudText.Set(_achState[i], now ? "EARNED" : ever ? "UNLOCKED" : "LOCKED");
            }
        }

        // ---------------------------------------------------------------- highlights page

        void BuildHighlightsPage(RectTransform page)
        {
            for (int k = 0; k < 3; k++)
            {
                Rect r = ResultsLayout.Tile(k);
                VectorShape frame = MenuUi.Shape(page, "Frame " + k, ShapeKind.RoundRect, r.x - 6f, r.y - 6f, r.width + 12f, r.height + 12f, Navy, 12f);
                frame.RimPx = 2f;
                _tileFill[k] = MenuUi.Shape(page, "Fill " + k, ShapeKind.RoundRect, r.x, r.y, r.width, r.height, CMTokens.PanelNavy.Color, 8f);
                _tileFill[k].OutlinePx = 0f;
                _tileFill[k].RimPx = 0f;
                // Stand-in picture: the fighter who made the moment (or the hatched Kaiju), drawn when no still was captured.
                _stand[k] = HudIcon.Make(page, "Stand-in " + k, r.center.x - 100f, r.y + 24f, 200f, 200f);
                _stand[k].Image.enabled = false;
                _tileEmpty[k] = L(page, "Empty " + k, CMTokens.Display, UiScale.TypeBody, CMTokens.StoneInk.Color, TextAnchor.LowerCenter,
                    new Rect(r.x, r.yMax - 44f, r.width, 36f), 2f);
                RawImage img = MenuUi.Rt(page, "Still " + k).gameObject.AddComponent<RawImage>();
                MenuUi.Place(img.rectTransform, r.x, r.y, r.width, r.height);
                img.raycastTarget = false;
                img.enabled = false;
                _stills[k] = img;
                _tileLabel[k] = L(page, "Label " + k, CMTokens.Display, UiScale.TypeBody, Cream, TextAnchor.MiddleLeft, ResultsLayout.TileLabel(k), 3f);
                _tileTime[k] = L(page, "Time " + k, CMTokens.Mono, UiScale.TypeSmall, Brass, TextAnchor.MiddleLeft, ResultsLayout.TileTime(k), 2f);
            }
            Rect sb = ResultsLayout.SaveButton;
            _save = MenuUi.Item(page, "Save Photo", sb.x, sb.y, sb.width, sb.height,
                "SAVE PHOTO   " + CriticalMass.Runtime.Input.InputGlyphs.ForPath("<Keyboard>/f12").Words.ToUpperInvariant(),
                MenuItem.Kind.Button, UiScale.TypeButton, true, CMTokens.Display);
            _save.Body.Radius = UiScale.ButtonRadius;
            _save.Submitted = SavePhoto;
            _saveStatus = L(page, "Save Status", CMTokens.Ui, UiScale.TypeSmall, Cream, TextAnchor.MiddleCenter, ResultsLayout.SaveStatus, 2f);
        }

        void RefreshHighlights()
        {
            MomentRecorder rec = MomentRecorder.Current;
            for (int k = 0; k < 3; k++)
            {
                if (_stills[k] == null) continue;
                var kind = (MomentKind)k;
                bool has = rec != null && rec.Has(kind);
                Moment m = has ? rec.Get(kind) : default;
                Texture2D still = has ? rec.Still(kind) : null;
                _stills[k].texture = still;
                _stills[k].enabled = still != null;
                string icon = has && still == null ? StandInIcon(kind, m) : null;
                if (icon != null) _stand[k].Set(icon, _tier);
                _stand[k].Image.enabled = icon != null && _stand[k].Image.texture != null;
                _tileFill[k].SetFill(has && still == null ? StandInFill(kind, m) : CMTokens.PanelNavy.Color);
                HudText.Set(_tileLabel[k], HighlightLabel(kind, has, m));
                HudText.Set(_tileTime[k], has ? "AT " + NumberCache.Mmss(m.MatchTime) : string.Empty);
                // Text in the tile only when there is no moment at all (says what did not happen), never "NO PICTURE".
                HudText.Set(_tileEmpty[k], has ? string.Empty : MissingLabel(kind));
            }
            HudText.Set(_saveStatus, string.Empty);
            if (_save != null) _save.interactable = rec != null;
        }

        /// <summary>The picture a moment shows when its still is missing: the knocking-out fighter, or the hatched Kaiju.</summary>
        string StandInIcon(MomentKind kind, Moment m)
        {
            if (kind == MomentKind.Hatch)
                return m.Code >= 0 && m.Code < UiIcons.Adult.Length ? UiIcons.Adult[m.Code] : UiIcons.Egg;
            if (_stats != null && m.Actor >= 0 && m.Actor < _stats.ActorCount)
            {
                ActorStats a = _stats.Actors[m.Actor];
                return UiIcons.Portrait[(int)a.Cls, (int)a.Team];
            }
            return null;
        }

        Color StandInFill(MomentKind kind, Moment m)
        {
            if (kind == MomentKind.Hatch)
                return m.Code == 1 ? CMTokens.WithAlpha(CMTokens.Azure.Color, 0.45f) : m.Code == 2 ? CMTokens.WithAlpha(CMTokens.Crimson.Color, 0.45f)
                    : CMTokens.WithAlpha(CMTokens.Corruption.Color, 0.45f);
            if (_stats != null && m.Actor >= 0 && m.Actor < _stats.ActorCount)
                return CMTokens.WithAlpha(CMTokens.Team(_stats.Actors[m.Actor].Team), 0.45f);
            return CMTokens.PanelNavy.Color;
        }

        static string HighlightLabel(MomentKind k, bool has, Moment m)
        {
            switch (k)
            {
                case MomentKind.FirstKnockOut: return "FIRST KNOCK-OUT";
                case MomentKind.Hatch:
                    if (!has) return "THE HATCH";
                    return m.Code == 1 ? "THE HATCH: AZURE" : m.Code == 2 ? "THE HATCH: CRIMSON" : m.Code == 3 ? "THE HATCH: WILD" : "THE HATCH: NO SIDE";
                default:
                    if (!has) return "MULTI KNOCK-OUT";
                    return m.Count == 2 ? "DOUBLE KNOCK-OUT" : m.Count == 3 ? "TRIPLE KNOCK-OUT" : m.Count + "X KNOCK-OUT";
            }
        }

        static string MissingLabel(MomentKind k) =>
            k == MomentKind.FirstKnockOut ? "NO KNOCK-OUTS" : k == MomentKind.Hatch ? "THE EGG HELD" : "NO MULTI KNOCK-OUT";

        void SavePhoto()
        {
            MomentRecorder rec = MomentRecorder.Current;
            if (rec == null) return;
            if (!_photoHooked)
            {
                _photoHooked = true;
                MomentRecorder.PhotoSaved += OnPhotoSaved;
            }
            HudText.Set(_saveStatus, rec.SaveHighlightsCard() ? "Saving..." : "A photo is already being saved.");
        }

        void OnPhotoSaved(string path)
        {
            if (IsVisible && _saveStatus != null) HudText.Set(_saveStatus, "Saved to " + System.IO.Path.GetFileName(path));
        }

        static Text Wrap(Text t) => MenuUi.Fit(t, UiScale.TypeMin);

        /// <summary>
        /// b12-x1 (owner shot: a "Kaiju ... to th" strip behind the middle card). It was not one of this screen's labels: it
        /// was the match's CaptionBar (Codex/OverlayUi.cs, sorting order 28, a 980 px plate centred at y 700) still showing
        /// a caption that fired late in the match, such as the exact-tie egg line from Secrets/SecretWatcher.cs:98 ("The Kaiju
        /// chose no one, and sat down on the hill to think about it.", 6 s). The results canvas (order 30) drew over it, the
        /// three cards hid its middle, and the gaps between the cards showed "...Kaiju" and "to th...". The results own the
        /// screen: any caption still up is closed when they show and while they are up. Returns true when one was closed.
        /// </summary>
        public static bool HideStrayOverlays()
        {
            // the other lines of the match: what is up goes, what waits is dropped; the announcer's voice may finish
            CriticalMass.Runtime.Audio.Sound.SoundDirector.ClearCaptions();
            ToastLane.Clear();
            DemoMessages.Clear();
            if (!CriticalMass.Runtime.Codex.CaptionBar.IsShowing) return false;
            CriticalMass.Runtime.Codex.CaptionBar.Hide();
            return true;
        }

        protected override bool KeepsEarlyPresses => false;   // it comes up in the middle of a fight

        protected override void OnShow()
        {
            HideStrayOverlays();
            OpenStage();
            // px lane F: after a duel the way out is REMATCH (same classes, a new seed) and SWAP CLASSES (yours and theirs trade).
            bool duel = GameFlow.LastSetup.Mode == MatchMode.Duel;
            if (_again != null && _again.Label != null) HudText.Set(_again.Label, duel ? "REMATCH" : "PLAY AGAIN");
            if (_change != null && _change.Label != null) HudText.Set(_change.Label, duel ? "SWAP CLASSES" : "CHANGE CLASS");
        }

        /// <summary>px lane F: CHANGE CLASS opens match setup; after a duel it is SWAP CLASSES (straight into the swapped duel).</summary>
        void PressChange()
        {
            if (GameFlow.LastSetup.Mode == MatchMode.Duel)
            {
                GameFlow.BeginMatch(PlayModes.Swapped(GameFlow.LastSetup), true);
                return;
            }
            if (GameFlow.LastSetup.Mode == MatchMode.Sandbox)
            {
                // The demo never shows the custom match setup (it would start a normal match): pick a class, play again as it.
                FlowDirector d = Director;
                d.HideFlowScreens();
                GameFlow.Enter(FlowState.Setup);
                // the end page's nudge: the picker opens focused on a class not played yet this session; only a confirmed
                // class is kept, and Play again after backing out is still the class just played (GameFlow.LastSetup)
                ClassId focus = _board != null && ClassToTry(out ClassId next) ? next : GameFlow.LastSetup.Class;
                OpenChangeClass(GameFlow.LastSetup.Team, focus, picked => PlayFlow.StartSandbox(picked), () => d.ReturnToResults());
                return;
            }
            Director.ShowSetup(true);
        }

        /// <summary>CHANGE CLASS in the demo: the class picker focused on focus, which is a suggestion and is not stored.</summary>
        public static ClassSelect OpenChangeClass(TeamId team, ClassId focus, System.Action<ClassId> onConfirm, System.Action onBack) =>
            ClassSelect.ShowSetup(team, focus, onConfirm, onBack);

        static float Top => ResultsLayout.CardsTop;

        static void Card(RectTransform parent, string name, float x, string heading)
        {
            MenuUi.Panel(parent, name, x, Top, ResultsLayout.CardW, ResultsLayout.CardH);
            MenuUi.Fit(MenuUi.Label(parent, name + " Heading", CMTokens.Display, UiScale.TypeHeading, Brass, TextAnchor.MiddleCenter, x,
                Top + 16f, ResultsLayout.CardW, 44f, heading, 3f), UiScale.TypeSmall);
        }

        void BuildKaiju(RectTransform p, float x)
        {
            Card(p, "Kaiju Card", x, "THE KAIJU");
            _kaijuIcon = HudIcon.Make(p, "Kaiju Icon", x + 196f, Top + 68f, 128f, 128f);
            _kaijuCaption = Wrap(MenuUi.Label(p, "Kaiju Caption", CMTokens.Ui, UiScale.TypeBody, Cream, TextAnchor.UpperCenter, x + 32f, Top + 212f, 456f, 72f, "", 2f));
            _kaijuReason = Wrap(MenuUi.Fit(MenuUi.Label(p, "Kaiju Reason", CMTokens.Ui, UiScale.TypeBody, Brass, TextAnchor.UpperCenter, x + 32f, Top + 292f, 456f, 64f, "", 2f), 21));
            _kaijuKOs = Wrap(MenuUi.Label(p, "Kaiju KOs", CMTokens.Ui, UiScale.TypeSmall, Cream, TextAnchor.MiddleCenter, x + 32f, Top + 372f, 456f, 48f, "", 2f));
            _kaijuKills = Wrap(MenuUi.Label(p, "Kaiju Kills", CMTokens.Ui, UiScale.TypeSmall, Cream, TextAnchor.MiddleCenter, x + 32f, Top + 428f, 456f, 48f, "", 2f));
        }

        void BuildYou(RectTransform p, float x)
        {
            Card(p, "You Card", x, "YOUR MATCH");
            _youPortrait = HudIcon.Make(p, "You Portrait", x + 32f, Top + 72f, 104f, 104f);
            // b15 item 2: the name on one line, the player's own best stat under it in brass (prominent, before the table)
            _youName = Wrap(MenuUi.Fit(MenuUi.Label(p, "You Name", CMTokens.Display, UiScale.TypeButton, Cream, TextAnchor.MiddleLeft, x + 156f, Top + 72f, 332f, 44f, "", 3f), 20));
            _youBest = Wrap(MenuUi.Label(p, "You Best", CMTokens.Ui, UiScale.TypeBody, Brass, TextAnchor.UpperLeft, x + 156f, Top + 118f, 332f, 60f, "", 2f));
            for (int i = 0; i < StatNames.Length; i++)
            {
                float y = Top + 196f + i * 42f;
                bool last = i == StatNames.Length - 1;
                Wrap(MenuUi.Label(p, "Stat " + i, CMTokens.Ui, UiScale.TypeBody, last ? Brass : Cream, TextAnchor.MiddleLeft, x + 40f, y, 260f, 38f, StatNames[i], 2f));
                _statValues[i] = Wrap(MenuUi.Label(p, "Stat Value " + i, CMTokens.Mono, UiScale.TypeBody, last ? Brass : Cream, TextAnchor.MiddleRight,
                    x + 300f, y, 180f, 38f, "", 2f));
            }
        }

        void BuildMvps(RectTransform p, float x)
        {
            Card(p, "MVP Card", x, "MVP");
            for (int t = 0; t < 2; t++)
            {
                float y = Top + 72f + t * 214f;
                Color team = t == 0 ? CMTokens.Azure.Color : CMTokens.Crimson.Color;
                VectorShape tag = MenuUi.Shape(p, "MVP Tag " + t, ShapeKind.RoundRect, x + 30f, y, 460f, 196f, CMTokens.WithAlpha(team, 0.22f), 14f);
                tag.OutlinePx = 0f;
                tag.RimPx = 2f;
                tag.RimColor = team;
                // Inset 24 px inside the tag (it used to start at the tag's edge and clip "AZURE" / "CRIMSON").
                Text side = MenuUi.Label(p, "MVP Team " + t, CMTokens.Display, UiScale.TypeBody, team, TextAnchor.MiddleLeft, x + 54f, y + 8f, 400f, 34f,
                    t == 0 ? "AZURE" : "CRIMSON", 3f);
                side.color = team;
                _mvpPortrait[t] = HudIcon.Make(p, "MVP Portrait " + t, x + 50f, y + 50f, 110f, 110f);
                _mvpName[t] = Wrap(MenuUi.Fit(MenuUi.Label(p, "MVP Name " + t, CMTokens.Display, UiScale.TypeButton, Cream, TextAnchor.MiddleLeft, x + 176f, y + 50f, 296f, 40f, "", 3f), 26));
                _mvpLine[t] = Wrap(MenuUi.Label(p, "MVP Line " + t, CMTokens.Ui, UiScale.TypeSmall, Cream, TextAnchor.UpperLeft, x + 176f, y + 94f, 296f, 50f, "", 2f));
                _mvpPoints[t] = Wrap(MenuUi.Label(p, "MVP Points " + t, CMTokens.Mono, UiScale.TypeBody, Brass, TextAnchor.MiddleLeft, x + 176f, y + 146f, 296f, 34f, "", 2f));
            }
        }

        /// <summary>Fills the screen from a finished match (FlowDirector.ShowResults).</summary>
        public void Bind(World w, MatchStats stats, MatchSummary sum)
        {
            _world = w;
            _stats = stats;
            _sum = sum;
            EnsureBuilt();
            Refresh();
            RefreshStory();
            // Every match opens on the summary (headline, the player's line, the MVPs); the rewards are one tab away.
            ShowTab(ResultsTab.Summary);
        }

        static string I(double v) => Mathf.RoundToInt((float)v).ToString(CultureInfo.InvariantCulture);

        string ActorName(int id)
        {
            if (id == LocalSeat.Actor) return "YOU";
            ActorStats a = _stats.Actors[id];
            int slot = _world != null ? World.TeamSlot(_world, id) : id;
            return FlowWords.ClassName(a.Cls) + " " + (slot + 1).ToString(CultureInfo.InvariantCulture);
        }

        void Refresh()
        {
            if (_sum == null || _stats == null || _world == null) return;
            if (_board != null)
            {
                RefreshBoard();
                return;
            }
            MatchState m = _world.Match;
            bool draw = _sum.Winner == MatchResult.Draw;
            TeamId winTeam = _sum.Winner == MatchResult.Crimson ? TeamId.Crimson : TeamId.Azure;
            _title.text = _sum.Title;
            _title.color = draw ? Cream : CMTokens.TeamInk(winTeam);
            HudText.Set(_line, _sum.Line);
            HudText.Set(_reason, _sum.Reason);
            double az = m.HillSeconds.Azure, cr = m.HillSeconds.Crimson;
            HudText.Set(_azSecs, I(az) + " s");
            HudText.Set(_crSecs, I(cr) + " s");
            _bar.Fill01 = az + cr > 0 ? (float)(az / (az + cr)) : 0.5f;

            int adult = _sum.Kaiju == KaijuState.Azure ? 1 : _sum.Kaiju == KaijuState.Crimson ? 2 : _sum.Kaiju == KaijuState.Berserk ? 3 : 0;
            _kaijuIcon.Set(_sum.Kaiju == KaijuState.Egg ? UiIcons.EggFor(UiIcons.Egg, View.Art.NewKaijuEgg.Purple(_world)) : UiIcons.Adult[adult], _tier);
            HudText.Set(_kaijuCaption, _sum.KaijuCaption);
            HudText.Set(_kaijuReason, _sum.KaijuReason);
            HudText.Set(_kaijuKOs, _sum.KaijuKOLine);
            HudText.Set(_kaijuKills, "Players it knocked out: Azure " + _stats.KaijuKillsOfTeam[0] + ", Crimson " + _stats.KaijuKillsOfTeam[1] + ".");

            if (_stats.ActorCount > 0)
            {
                ActorStats me = _stats.Actors[LocalSeat.Actor];
                _youPortrait.Set(UiIcons.Portrait[(int)me.Cls, (int)me.Team], _tier);
                HudText.Set(_youName, FlowWords.ClassName(me.Cls) + "  ·  " + (me.Team == TeamId.Azure ? "AZURE" : "CRIMSON"));
                HudText.Set(_youBest, MatchWords.Fill(MatchWords.BestOnCard, "line", BestLineFor(LocalSeat.Actor)));
                _youName.color = CMTokens.TeamInk(me.Team);
                string[] v =
                {
                    me.Kills.ToString(CultureInfo.InvariantCulture), me.Deaths.ToString(CultureInfo.InvariantCulture),
                    I(me.HillSeconds) + " s", me.Biomass.ToString(CultureInfo.InvariantCulture),
                    me.Corruption.ToString(CultureInfo.InvariantCulture), I(me.Damage), me.Points.ToString(CultureInfo.InvariantCulture),
                };
                for (int i = 0; i < v.Length; i++) HudText.Set(_statValues[i], v[i]);
            }

            for (int t = 0; t < 2; t++)
            {
                int id = _stats.Mvp((TeamId)t);
                if (id < 0)
                {
                    HudText.Set(_mvpName[t], "-");
                    HudText.Set(_mvpLine[t], "");
                    HudText.Set(_mvpPoints[t], "");
                    continue;
                }
                ActorStats a = _stats.Actors[id];
                _mvpPortrait[t].Set(UiIcons.Portrait[(int)a.Cls, t], _tier);
                HudText.Set(_mvpName[t], ActorName(id));
                _mvpName[t].color = id == LocalSeat.Actor ? Brass : Cream;
                // b15 item 2: the MVP's line names what they did best (their job), not only knock-outs
                HudText.Set(_mvpLine[t], BestLineFor(id));
                HudText.Set(_mvpPoints[t], a.Points.ToString(CultureInfo.InvariantCulture) + " PTS");
            }

            HudText.Set(_footer, FooterWords(_stats.Seed, _stats.TeamSize, Mathf.Max(1, GameFlow.MatchesStarted), MenuLook.On || DemoHud.Active));
        }

        /// <summary>The small print under the page. Nothing in the demo: a match number means nothing to a player there, and the size it
        /// was built with is not the size it was played at. Pure.</summary>
        public static string FooterWords(int seed, int teamSize, int match, bool demo) => demo ? string.Empty :
            "SEED " + seed.ToString(CultureInfo.InvariantCulture) + "   ·   " + teamSize + " V " + teamSize + "   ·   MATCH " + match;

        protected override void OnScale(float scale)
        {
            int tier = UiIcons.TierFor(scale);
            if (tier == _tier) return;
            _tier = tier;
            Refresh();
            RefreshStory();
            if (ActiveTab == ResultsTab.Highlights) RefreshHighlights();
        }

        void OnDestroy()
        {
            if (_photoHooked) MomentRecorder.PhotoSaved -= OnPhotoSaved;
            CoverWorld(false);
            _stage.Release();
        }

        public override void Hide()
        {
            MomentRecorder.HighlightsPageOpen = false;
            if (ResultsHighlights.IsOpen) ResultsHighlights.Hide();
            CoverWorld(false);   // the match is there again before the page fades
            base.Hide();
        }

        protected override void Tick()
        {
            HideStrayOverlays();   // b12-x1: a caption fired after the results opened stays behind them; close it
            // LB / RB (Q / E on the keyboard) step through the pages; F12 on the highlights page saves the photo card.
            UnityEngine.InputSystem.Gamepad pad = UnityEngine.InputSystem.Gamepad.current;
            UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
            if ((pad != null && pad.leftShoulder.wasPressedThisFrame) || (kb != null && kb.qKey.wasPressedThisFrame)) StepTab(-1);
            else if ((pad != null && pad.rightShoulder.wasPressedThisFrame) || (kb != null && kb.eKey.wasPressedThisFrame)) StepTab(1);
        }

        /// <summary>Back returns to the summary page first, then goes home.</summary>
        public override void Back()
        {
            if (ActiveTab != ResultsTab.Summary)
            {
                ShowTab(ResultsTab.Summary);
                Focus(_tabs[(int)ResultsTab.Summary]);
                return;
            }
            Director.ToMainMenu();
        }
    }
}
