using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Flow
{
    /// <summary>
    /// DG-01: runs the game flow on the Game root GameBootstrap builds. Title (TitleScreen) -> main menu -> match setup ->
    /// match (the HUD) -> results -> Play again / Change class / Main menu. Watches the sim's own end signal
    /// (World.Match.Phase == Ended, set by Match.MatchSystem when the clock reaches MatchSeconds, whatever the score,
    /// draws included) and puts the results screen up ResultsDelaySeconds later, closing the pause menu if it is open, so
    /// a finished match never leaves the player in the world with dead controls; this holds with the flow off too
    /// (editor), except in capture mode. Owns the Pause press while one of its screens is up (Escape / Start = Back) and
    /// gives it back to the pause menu in a match. Fades to Void Navy for 160 ms before a reload and back after it (view
    /// only).
    /// </summary>
    public sealed class FlowDirector : MonoBehaviour
    {
        public const float ResultsDelaySeconds = 0.6f;
        public const float FadeSeconds = 0.16f;

        public static FlowDirector Current { get; private set; }

        public SimDriverBehaviour Driver;
        public GameHud Hud;
        public HumanInputSource Input;

        /// <summary>Unscaled time the match end was first seen (-1: not ended).</summary>
        public float EndedAt { get; private set; } = -1f;
        public bool Loading => _loadPath != null;
        /// <summary>A match has been asked for and its scene is about to load. No page takes the flow back now: the match would be built behind the menu and
        /// nobody would tell the loading screen, so it stood on its first line for ever (a start in the title's first frames).</summary>
        bool MatchOnItsWay => Loading && GameFlow.State == FlowState.Match;
        public bool SettingsOpen => _settingsBridge;

        Func<bool> _onPause;
        bool _settingsBridge;
        string _settingsReturnId;
        MonoBehaviour _external;
        float _resultsAt;
        string _loadPath;
        bool _loadIssued;
        bool _worldReleased;
        float _fadeStart;
        float _fadeFrom, _fadeTo;
        Canvas _fadeCanvas;
        Image _fade;
        static bool _fadeInNext;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            Current = null;
            _fadeInNext = false;
        }

        public MainMenu MainMenu => GetScreen<MainMenu>();
        public MatchSetup Setup => GetScreen<MatchSetup>();
        public ResultsScreen Results => GetScreen<ResultsScreen>();
        /// <summary>Home lobby: the mode cards (Setup state).</summary>
        public ModeSelect Modes => GetScreen<ModeSelect>();
        /// <summary>Home lobby: the "match ready" rosters and countdown (Setup state).</summary>
        public ReadyScreen Ready => GetScreen<ReadyScreen>();
        /// <summary>px lane F: the DUEL / PRACTICE RANGE setup (Setup state).</summary>
        public VersusSetup Versus => GetScreen<VersusSetup>();
        /// <summary>px lane F: the first PLAY NOW's class pick (Setup state).</summary>
        public StarterPick Starter => GetScreen<StarterPick>();

        T GetScreen<T>() where T : FlowScreen
        {
            T s = GetComponent<T>();
            if (s == null)
            {
                s = gameObject.AddComponent<T>();
                s.Director = this;
            }
            return s;
        }

        /// <summary>Adds the stats recorder and the director to the Game root and enters the flow's current state.</summary>
        public static FlowDirector Install(GameObject game, SimDriverBehaviour driver, GameHud hud)
        {
            if (game.GetComponent<MatchStatsRecorder>() == null) game.AddComponent<MatchStatsRecorder>();
            // b15 item 3: the first-match class goal line (match start, respawn), until the goal is done once
            if (game.GetComponent<CriticalMass.Runtime.Onboarding.ClassGoalView>() == null) game.AddComponent<CriticalMass.Runtime.Onboarding.ClassGoalView>();
            FlowDirector d = game.GetComponent<FlowDirector>();
            if (d == null) d = game.AddComponent<FlowDirector>();
            d.Driver = driver;
            d.Hud = hud;
            d.Input = game.GetComponent<HumanInputSource>();
            d.EnterState();
            return d;
        }

        void Awake()
        {
            Current = this;
            _onPause = OnPause;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            Menus.LoadingScreen.Hidden -= ReleaseLoadingHold;
            Menus.LoadingScreen.Lifting -= ReleaseLoadingHold;
            if (Input != null && Input.PauseHandler == _onPause) Input.PauseHandler = null;
            MatchEnding.Stop();
        }

        void EnterState()
        {
            if (_fadeInNext)
            {
                _fadeInNext = false;
                float from = CurtainAlpha(Menus.LoadingScreen.IsOpen);
                if (from > 0f) StartFade(from, 0f);
            }
            // No match was built, so nothing would ever finish a loading screen that is open: it goes.
            if (GameFlow.State != FlowState.Match && GameFlow.State != FlowState.Off) Menus.LoadingScreen.Finish();
            switch (GameFlow.State)
            {
                case FlowState.Title:
                    SetHud(false);
                    if (GetComponent<TitleScreen>() == null) TitleScreen.Show(gameObject, Hud);
                    break;
                case FlowState.Menu:
                    SetHud(false);
                    MainMenu.Show();
                    break;
                case FlowState.Setup:
                    SetHud(false);
                    // A backdrop renewal while in the play flow comes back to the mode cards, not the custom setup.
                    if (PlayFlow.InModeFlow) Modes.Show();
                    else Setup.Show();
                    break;
                case FlowState.Match:
                case FlowState.Off:
                    SetHud(true);
                    HoldForLoading();
                    break;
            }
        }

        // ---- DG-13 loading screen: the match clock waits behind it ----

        double _heldPace = -1;

        /// <summary>The loading screen is up (GameFlow.BeginMatch): no sim tick runs until it starts to fade (a1-faster-start S4:
        /// the 0.2 s fade no longer waits; the hold itself is unchanged, and Hidden still releases it if no fade came first).</summary>
        void HoldForLoading()
        {
            if (!Menus.LoadingScreen.IsOpen || Driver == null) return;
            _heldPace = Driver.TimeScale;
            Driver.TimeScale = 0;
            Menus.LoadingScreen.Hidden -= ReleaseLoadingHold;
            Menus.LoadingScreen.Hidden += ReleaseLoadingHold;
            Menus.LoadingScreen.Lifting -= ReleaseLoadingHold;
            Menus.LoadingScreen.Lifting += ReleaseLoadingHold;
            Menus.LoadingScreen.WatchBuilt();
            LoadSteps.BarFree(LoadTimer.Now());   // a1 PA: from here the bar can move
        }

        void ReleaseLoadingHold()
        {
            Menus.LoadingScreen.Hidden -= ReleaseLoadingHold;
            Menus.LoadingScreen.Lifting -= ReleaseLoadingHold;
            if (_heldPace >= 0 && Driver != null) Driver.TimeScale = _heldPace;
            _heldPace = -1;
        }

        /// <summary>The HUD shows only in a match (its component is off behind the menus, so a backdrop never counts).</summary>
        void SetHud(bool on)
        {
            if (Hud == null) return;
            Hud.enabled = on;
            if (Hud.Canvas != null) Hud.Canvas.enabled = on;
        }

        /// <summary>The visible flow screen, or null.</summary>
        public FlowScreen Visible
        {
            get
            {
                FlowScreen[] all = GetComponents<FlowScreen>();
                for (int i = 0; i < all.Length; i++)
                    if (all[i].IsVisible) return all[i];
                return null;
            }
        }

        /// <summary>Hides every flow screen (the play flow before it opens the class screen).</summary>
        public void HideFlowScreens() => HideScreens();

        void HideScreens()
        {
            FlowScreen[] all = GetComponents<FlowScreen>();
            for (int i = 0; i < all.Length; i++) all[i].Hide();
        }

        // ---- transitions (screens call these) ----

        /// <summary>The title was dismissed: the main menu (autoplay: straight into a match). false: the flow is off.</summary>
        public static bool TitleDismissed(TitleScreen title)
        {
            FlowDirector d = Current;
            if (d == null || GameFlow.State == FlowState.Off) return false;
            if (d.MatchOnItsWay) return true;
            if (GameFlow.Autoplay)
            {
                GameFlow.BeginMatch(GameFlow.LastSetup);
                return true;
            }
            d.ShowMenu();
            return true;
        }

        /// <summary>
        /// Back to the title. The title appears at the end of this frame (LateUpdate), so the Escape or B that asked for it
        /// is no longer "pressed this frame" when the title first reads its any-key, and it does not dismiss itself.
        /// </summary>
        public void ShowTitle()
        {
            HideScreens();
            GameFlow.Enter(FlowState.Title);
            SetHud(false);
            _titleNext = true;
        }

        bool _titleNext;

        public void ShowMenu(string focusId = null)
        {
            if (MatchOnItsWay) return;
            PlayFlow.InModeFlow = false;
            HideScreens();
            GameFlow.Enter(FlowState.Menu);
            SetHud(false);
            MainMenu.Show();
            if (focusId != null) MainMenu.FocusEntry(focusId);
        }

        /// <summary>Home lobby: the mode select, focused on focus.</summary>
        public void ShowModes(MatchMode focus)
        {
            HideScreens();
            GameFlow.Enter(FlowState.Setup);
            SetHud(false);
            PlayFlow.InModeFlow = true;
            Modes.Show();
            Modes.FocusMode(focus);
        }

        /// <summary>px lane F: the DUEL or PRACTICE RANGE setup for m.</summary>
        public void ShowVersus(MatchMode m)
        {
            HideScreens();
            GameFlow.Enter(FlowState.Setup);
            SetHud(false);
            PlayFlow.InModeFlow = true;
            Versus.Bind(m);
            Versus.Show();
        }

        /// <summary>px lane F: the first PLAY NOW's class pick. false: not now (a load is under way).</summary>
        public bool ShowStarterPick()
        {
            if (Loading) return false;
            HideScreens();
            GameFlow.Enter(FlowState.Setup);
            SetHud(false);
            PlayFlow.InModeFlow = false;
            Starter.Show();
            return true;
        }

        /// <summary>Home lobby: the ready screen for a launch (rosters, map, objective, a skippable 3 s countdown).</summary>
        public void ShowReady(PlayLaunch launch)
        {
            if (launch == null) return;
            HideScreens();
            GameFlow.Enter(FlowState.Setup);
            SetHud(false);
            PlayFlow.InModeFlow = true;
            Ready.Bind(launch);
            Ready.Show();
        }

        /// <summary>Match setup; fromResults: its Back returns to the results (Change class).</summary>
        public void ShowSetup(bool fromResults = false)
        {
            HideScreens();
            GameFlow.Enter(FlowState.Setup);
            SetHud(false);
            Setup.FromResults = fromResults;
            Setup.Show();
        }

        /// <summary>Back from Change class: the same results again.</summary>
        public void ReturnToResults()
        {
            HideScreens();
            GameFlow.Enter(FlowState.Results);
            SetHud(false);
            Results.Show();
        }

        /// <summary>Opens the pause menu's own settings page (on tab) from the main menu; its Back returns here.</summary>
        public void OpenSettings(PauseMenu.Tab tab, string returnId)
        {
            PauseMenu pm = GetComponent<PauseMenu>();
            if (pm == null) return;
            HideScreens();
            _settingsBridge = true;
            _bridgePage = PauseMenu.Page.Settings;
            _settingsReturnId = returnId;
            if (Input != null && Input.PauseHandler == _onPause) Input.PauseHandler = null;
            pm.Pause();
            pm.ShowSettings(tab);
        }

        /// <summary>
        /// Opens one of the pause menu's extra pages (the Codex) from the main menu, the way OpenSettings opens the
        /// settings page; its Back returns here. False when the menu has no page with that label.
        /// </summary>
        public bool OpenPausePage(string label, string returnId)
        {
            PauseMenu pm = GetComponent<PauseMenu>();
            if (pm == null) return false;
            if (Input != null && Input.PauseHandler == _onPause) Input.PauseHandler = null;
            pm.Pause();
            int index = pm.ExtraPageIndex(label);
            if (index < 0)
            {
                pm.Resume();
                return false;
            }
            HideScreens();
            _settingsBridge = true;
            _bridgePage = PauseMenu.Page.Extra;
            _settingsReturnId = returnId;
            pm.ShowExtra(index);
            return true;
        }

        PauseMenu.Page _bridgePage = PauseMenu.Page.Settings;

        /// <summary>Opens a registered menu screen (Barracks, Codex...); its onClosed brings the main menu back.</summary>
        public void OpenRegistered(MenuEntry e)
        {
            if (e == null || e.ScreenType == null) return;
            Component c = GetComponent(e.ScreenType);
            if (c == null) c = gameObject.AddComponent(e.ScreenType);
            if (!(c is IMenuScreen screen)) return;
            HideScreens();
            _external = c as MonoBehaviour;
            string id = e.Id;
            screen.Open(() =>
            {
                _external = null;
                ShowMenu(id);
            });
        }

        /// <summary>Results' PLAY AGAIN (focused, one press): the same setup on a new seed, with the short loading screen.</summary>
        /// <summary>Play again: the class he was playing when the match ended (a class changed on the pause page included, and one
        /// picked there still waiting for his next life), so the next spawn, the pause page and the results page agree.</summary>
        public void PlayAgain()
        {
            World w = Driver != null ? Driver.World : null;
            // a class picked on the pause page of a full match waits in ClassSwitch until his next life, and the whistle may come first;
            // a sandbox match changes the class there and then (PauseMenu.ApplyPick), so nothing waits there
            bool held = CriticalMass.Runtime.Spectator.ClassSwitch.HasPending && (w == null || !DemoHooks.On(w));
            MatchSetupChoice again = AgainSetup(GameFlow.LastSetup, w, held ? CriticalMass.Runtime.Spectator.ClassSwitch.Pending : (CriticalMass.Sim.Config.ClassId?)null);
            if (again.Class != GameFlow.LastSetup.Class)
            {
                // the pause page's pick was confirmed there (it stored it already); the match's own record now follows it
                ClassSelect.SelectedClass = again.Class;
                CriticalMass.Runtime.Spectator.ClassSwitch.Clear();
            }
            GameFlow.LastSetup = again;
            GameFlow.BeginMatch(again, true);
        }

        /// <summary>The setup Play again starts (pure): the last one, with the class the local fighter ends as (a pick waiting for his next
        /// life first, as the pause page's restart does). A duel keeps its classes: its rematch is the same pairing. held: a class
        /// picked on the pause page that the rules have not taken yet (ClassSwitch); it comes first, as SpectatorMode.RejoinClass.</summary>
        public static MatchSetupChoice AgainSetup(MatchSetupChoice last, World w, CriticalMass.Sim.Config.ClassId? held = null)
        {
            if (w == null || w.ActorCount <= LocalSeat.Actor || last.Mode == MatchMode.Duel) return last;
            Actor a = w.Actors[LocalSeat.Actor];
            last.Class = held ?? a.PendingClass ?? a.Cls;
            return last;
        }

        public void ToMainMenu() => GameFlow.ReturnTo(FlowState.Menu);

        // ---- reload with a fade ----

        public void FadeThenLoad(string scenePath)
        {
            if (_loadPath != null) return;
            _loadPath = scenePath;
            _resultsTidy.Stop();
            long t0 = LoadTimer.Now();
            LoadSteps.Asked(GameFlow.State.ToString(), t0);
            HideScreens();
            LoadSteps.Part(LoadSteps.Hide, t0);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            float from = _fade != null ? _fade.color.a : 0f, to = CurtainAlpha(Menus.LoadingScreen.IsOpen);
            StartFade(from, to);
            // a1 PA: the loading screen already covers the screen and the curtain stays clear: there is nothing to fade, so the
            // 0.16 s were a wait with the bar empty. The old world is still released a frame before the load, as before.
            if (NothingToFade(from, to)) _fadeStart = Time.unscaledTime - FadeSeconds;
        }

        /// <summary>a1 PA: a fade from clear to clear draws nothing, so it need not take its time (pure; tests).</summary>
        public static bool NothingToFade(float from, float to) => from <= 0.001f && to <= 0.001f;

        // ---- a1 PA: tidy the heap behind the results page, as the menu does behind its picture ----

        readonly HeapTidy _resultsTidy = new HeapTidy(HeapTidy.ResultsSliceNs, HeapTidy.ResultsMaxSlices);
        bool _resultsTidied;

        /// <summary>
        /// A fresh start comes from a menu whose picture covered the backdrop, where MenuCover had already run HeapTidy; Play again
        /// comes from eight minutes of match with nothing handed back, and the load's own clean-up (the scene change unloads what
        /// nothing uses, with a full collection) then had all of it to do while the picture stood still and the bar was empty.
        /// The results page gives one-millisecond slices a frame their time (HeapTidy.ResultsSliceNs: a weak machine's frame there
        /// carries a third of what it did), once a results page; a frame with a press skips its slice, and leaving the page stops them.
        /// </summary>
        void TidyBehindResults()
        {
            if (!UnityEngine.Scripting.GarbageCollector.isIncremental) return;
            if (!_resultsTidied && Time.unscaledTime - _resultsAt >= ResultsDelaySeconds + 1f)
            {
                _resultsTidied = true;
                _resultsTidy.Begin();
            }
            // a1-hunt M1: a frame with a press in it is his, not the collector's (the press is answered in a light frame); the press
            // that leaves the page stops it for good (FadeThenLoad)
            if (_resultsTidy.Busy && !CriticalMass.Runtime.Menus.AttractMode.AnyInput()) _resultsTidy.Step(UnityEngine.Scripting.GarbageCollector.CollectIncremental);
        }

        /// <summary>How dark the curtain gets for a load: full, or clear when the loading screen (opaque) already covers the
        /// scene change. The dark curtain used to hide the loading screen, so a match start was an empty navy picture (pure).</summary>
        public static float CurtainAlpha(bool loadingScreenOpen) => loadingScreenOpen ? 0f : 1f;

        void StartFade(float from, float to)
        {
            EnsureFade();
            _fadeFrom = from;
            _fadeTo = to;
            _fadeStart = Time.unscaledTime;
            _fadeCanvas.enabled = true;
            SetFadeAlpha(from);
        }

        void EnsureFade()
        {
            if (_fade != null) return;
            var go = new GameObject("Flow Fade", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(transform, false);
            _fadeCanvas = go.AddComponent<Canvas>();
            _fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _fadeCanvas.sortingOrder = 100;
            _fade = MenuUi.Rt(go.transform, "Fade").gameObject.AddComponent<Image>();
            MenuUi.Stretch(_fade.rectTransform);
            _fade.raycastTarget = true;
            SetFadeAlpha(0f);
            _fadeCanvas.enabled = false;
        }

        void SetFadeAlpha(float a)
        {
            if (_fade != null) _fade.color = CMTokens.WithAlpha(CMTokens.VoidNavy.Color, a);
        }

        void UpdateFade()
        {
            if (_fadeCanvas == null || !_fadeCanvas.enabled) return;
            float k = Mathf.Clamp01((Time.unscaledTime - _fadeStart) / FadeSeconds);
            SetFadeAlpha(Mathf.Lerp(_fadeFrom, _fadeTo, k));
            if (k < 1f) return;
            if (_loadPath != null)
            {
                if (_loadIssued) return;   // the load happens at the start of the next frame
                // perf/start-hitch-1: the old world art (1262 renderers, about 1.5M triangles of combined meshes) is torn
                // down one frame before the load, under the full fade, so its destroy is not part of the load frame.
                if (!_worldReleased)
                {
                    _worldReleased = true;
                    LoadSteps.Part(LoadSteps.Fade, LoadSteps.AskedAt);
                    long r0 = LoadTimer.Now();
                    CriticalMass.Runtime.View.Dressing.WorldView.ReleaseAllForLoad();
                    LoadSteps.Part(LoadSteps.Release, r0);
                    LoadSteps.Mark(LoadTimer.Now());   // its destroys run at this frame's end: counted until the next frame
                    return;
                }
                LoadSteps.Part(LoadSteps.Destroys, LoadSteps.MarkAt);
                _loadIssued = true;
                _fadeInNext = true;
                LoadTimer.LoadIssued();
                long l0 = LoadTimer.Now();
                SceneManager.LoadScene(_loadPath);
                LoadSteps.Part(LoadSteps.LoadCall, l0);
                LoadSteps.Mark(LoadTimer.Now());
                return;
            }
            if (_fadeTo <= 0f) _fadeCanvas.enabled = false;
        }

        // ---- per frame ----

        bool OnPause()
        {
            if (_loadPath != null) return true;
            if (MatchEnding.On) return true;   // "Time!" is up: any key skips it (MatchEnding), none opens the pause menu
            // The loading screen covers the match: the press is swallowed (no pause menu under it).
            if (Menus.LoadingScreen.IsOpen) return true;
            // The story intro is on screen (WATCH INTRO from Home): it owns Esc (a deliberate skip); Home must not go Back
            // underneath it.
            if (CriticalMass.Runtime.Menus.StoryIntro.IsPlaying) return true;
            if (_external != null)
            {
                if (_external is IMenuBack back) back.Back();
                return true;
            }
            if (GetComponent<TitleScreen>() != null) return true;   // the title takes every key itself
            FlowScreen s = Visible;
            if (s != null) s.Back();
            return true;
        }

        void Update()
        {
            UpdateFade();
            if (Driver == null || Driver.World == null || _loadPath != null) return;
            FlowState st = GameFlow.State;
            ManagePause(st);
            World w = Driver.World;
            switch (st)
            {
                case FlowState.Match:
                case FlowState.Off:
                    WatchMatchEnd(w, st);
                    break;
                case FlowState.Title:
                case FlowState.Menu:
                case FlowState.Setup:
                    // The backdrop is about to run out: a fresh one on the same screen (never a frozen, finished world).
                    if (Driver.Request != null && Driver.Request.Backdrop && !_settingsBridge && _external == null &&
                        (w.Match.Phase == MatchPhase.Ended || w.Match.Time >= w.Config.MatchSeconds - 3))
                    {
                        if (HoldsBackdrop(MenuLook.On, st)) Driver.TimeScale = 0;
                        else GameFlow.RenewBackdrop();
                    }
                    break;
                case FlowState.Results:
                    TidyBehindResults();   // a1 PA
                    if (GameFlow.Autoplay && !CriticalMass.Runtime.Game.MatchVideo.Active && Time.unscaledTime - _resultsAt >= GameFlow.AutoplayResultsSeconds) PlayAgain();   // b13: the match video holds the results
                    else if (!Results.IsVisible && _external == null) Results.Show();   // never left without a screen
                    break;
            }
        }

        /// <summary>
        /// Whether a backdrop match that runs out just stands still (pure; tests). The demo's pages are whole pictures: nobody
        /// sees the match behind them, and the load of a new one took the page, the chosen line and every press of that moment
        /// away from a player who had left the menu or the class page open for a quarter of an hour.
        /// </summary>
        public static bool HoldsBackdrop(bool paintedPages, FlowState st) => paintedPages && (st == FlowState.Menu || st == FlowState.Setup);

        /// <summary>
        /// Who takes the Pause press (pure; tests): the flow (its screens' Back) outside a match, and also while the
        /// loading screen covers a match (polish-audit-1: Escape or Start during loading toggled the pause menu UNDER the
        /// opaque loading screen, where Enter or A then pressed its invisible items, and the match opened paused).
        /// The settings bridge always leaves it to the pause menu.
        /// </summary>
        public static bool FlowOwnsPause(FlowState st, bool settingsBridge, bool loadingOpen) =>
            !settingsBridge && (loadingOpen || (st != FlowState.Match && st != FlowState.Off));

        void ManagePause(FlowState st)
        {
            if (Input == null) return;
            bool mine = MatchEnding.On || FlowOwnsPause(st, _settingsBridge, Menus.LoadingScreen.IsOpen);
            if (mine) Input.PauseHandler = _onPause;
            else if (Input.PauseHandler == _onPause) Input.PauseHandler = null;   // the pause menu takes it back
        }

        void WatchMatchEnd(World w, FlowState st)
        {
            if (w.Match.Phase != MatchPhase.Ended)
            {
                EndedAt = -1f;
                if (st == FlowState.Match) Results.Rehearse(w);
                return;
            }
            if (st == FlowState.Off && SimDriverBehaviour.CaptureMode) return;
            if (EndedAt < 0f)
            {
                EndedAt = Time.unscaledTime;
                ResultsScreen.Prepare(w);
                if (DemoHud.Active) MatchEnding.Begin();
                return;
            }
            if (!MatchEnding.On)
            {
                if (Time.unscaledTime - EndedAt >= ResultsDelaySeconds) ShowResults();
                return;
            }
            // the demo: "Time!", a slow breath, the winners cheer, then the page
            bool boxes = !MatchEnding.BoxesAway;
            MatchEnding.Tick((float)Driver.FrameDt, Menus.StoryIntro.SkipAnyKeyDown());
            if (boxes && MatchEnding.BoxesAway) SetHud(false);
            if (MatchEnding.Over) ShowResults();
        }

        /// <summary>The match is over: close the pause menu, hide the HUD, show why it ended.</summary>
        public void ShowResults()
        {
            World w = Driver != null ? Driver.World : null;
            if (w == null) return;
            MatchEnding.Stop();
            PauseMenu pm = GetComponent<PauseMenu>();
            if (pm != null && pm.IsOpen) pm.Resume();
            _settingsBridge = false;
            HideScreens();
            GameFlow.Enter(FlowState.Results);
            SetHud(false);
            MatchStats stats = MatchStatsRecorder.Current;
            if (stats == null || stats.ActorCount != w.ActorCount) stats = MatchStats.Begin(w);
            stats.Finish(w);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Results.Bind(w, stats, stats.Summarize(w));
            double bound = clock.Elapsed.TotalMilliseconds;
            Results.Show();
            MeasuredLine.Log("[CM.Results] page: filled in " + bound.ToString("0.0") + " ms, shown in " + (clock.Elapsed.TotalMilliseconds - bound).ToString("0.0") + " ms");
            _resultsAt = Time.unscaledTime;
        }

        void LateUpdate()
        {
            if (_titleNext)
            {
                _titleNext = false;
                if (GameFlow.State == FlowState.Title && GetComponent<TitleScreen>() == null) TitleScreen.Show(gameObject, Hud);
            }
            if (!_settingsBridge) return;
            PauseMenu pm = GetComponent<PauseMenu>();
            if (pm != null && pm.IsOpen && pm.CurrentPage == _bridgePage) return;
            // The settings page's Back (Escape, B or its button) lands on the pause root: resume and return to the menu
            // in the same frame, so the pause root is never drawn behind the main menu.
            _settingsBridge = false;
            if (pm != null && pm.IsOpen) pm.Resume();
            ShowMenu(_settingsReturnId);
        }
    }

    /// <summary>
    /// a1-faster-start PA: one "[CM.Load]" line per match start naming each step that runs before the loading bar can move (the
    /// bar waits for LoadingScreen.WatchBuilt, which the new scene's FlowDirector calls): the screens hidden, the fade, the old
    /// world's art released, its destroys at that frame's end, the load call, the old scene's teardown (up to sceneUnloaded) and
    /// the new scene until the bar is free (its boot build has its own "[CM.Load] boot build" line). Statics: it spans the load.
    /// </summary>
    public static class LoadSteps
    {
        public const string Hide = "screens hidden", Fade = "fade", Release = "old world released", Destroys = "its destroys",
            LoadCall = "load call", Teardown = "old scene torn down", NewScene = "new scene to the bar";
        static readonly string[] Names = { Hide, Fade, Release, Destroys, LoadCall, Teardown, NewScene };
        static readonly double[] Ms = new double[Names.Length];
        static string _from;
        static bool _on;
        public static long AskedAt { get; private set; }
        public static long MarkAt { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            _on = false;
            SceneManager.sceneUnloaded -= OnUnloaded;
            SceneManager.sceneUnloaded += OnUnloaded;
        }

        static double ToMs(long t0, long t1) => (t1 - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        public static void Asked(string from, long t)
        {
            _from = from;
            _on = true;
            AskedAt = MarkAt = t;
            for (int i = 0; i < Ms.Length; i++) Ms[i] = 0;
        }

        public static void Mark(long t) { if (_on) MarkAt = t; }

        public static void Part(string name, long t0)
        {
            if (!_on) return;
            int i = System.Array.IndexOf(Names, name);
            if (i >= 0) Ms[i] += ToMs(t0, LoadTimer.Now());
        }

        static void OnUnloaded(Scene s)
        {
            if (!_on) return;
            Part(Teardown, MarkAt);
            Mark(LoadTimer.Now());
        }

        public static void BarFree(long t)
        {
            if (!_on) return;
            _on = false;
            int i = System.Array.IndexOf(Names, NewScene);
            Ms[i] = ToMs(MarkAt, t);
            if (!Application.isEditor) Debug.Log(Line(_from, Names, Ms, ToMs(AskedAt, t)));
        }

        /// <summary>The line (pure; tests).</summary>
        public static string Line(string from, string[] names, double[] ms, double total)
        {
            var sb = new System.Text.StringBuilder("[CM.Load] before the bar can move (from ").Append(from).Append("): ");
            for (int i = 0; i < names.Length && i < ms.Length; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(names[i]).Append(' ').Append(ms[i].ToString("0", System.Globalization.CultureInfo.InvariantCulture)).Append(" ms");
            }
            return sb.Append("; total ").Append(total.ToString("0", System.Globalization.CultureInfo.InvariantCulture)).Append(" ms").ToString();
        }

        public static string[] StepNames => (string[])Names.Clone();
    }
}
