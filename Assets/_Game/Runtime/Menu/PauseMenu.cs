using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.Spectator;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using B = CriticalMass.Runtime.Input.HumanInputState.HumanButton;

namespace CriticalMass.Runtime.Menu
{
    /// <summary>
    /// The pause menu and settings page (controls-v1). Opens whenever HumanInputState.Paused is true (Escape or Start, the
    /// existing Pause action) and closes when it is false, so pausing stays exactly the sim pause that existed before: the
    /// driver adds no ticks while paused and Fill writes neutral frames. While open it takes the Pause press as "back"
    /// (HumanInputSource.PauseHandler); B on a controller is "back" too. Keyboard (arrows, Enter), mouse (hover, click,
    /// drag) and controller (stick or d-pad, A) all drive the same focus through the EventSystem.
    /// Pages: root (Resume, Settings, Restart match, Quit to title, Quit game) and Settings with four tabs (Controls with
    /// interactive rebinding, Audio, Video, Game). Built in code, like the HUD, on a Screen Space - Camera canvas above it.
    /// <para>2026-11-12 (spectator and readable prompts): the root page adds SPECTATE / REJOIN AS (class), CHANGE CLASS (a
    /// class page, or DG-10's ClassSelect when in the build; the pick applies on the next respawn) and SWITCH TEAM (a
    /// confirm page, then the match restarts on the other side). Hints are drawn as glyphs (PromptStrip) and the Controls
    /// tab cells show each binding's glyph beside its name.</para>
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        public enum Page { Root, Settings, Extra, Class, Confirm }
        public enum Tab { Controls, Audio, Video, Game }

        /// <summary>What the next PauseMenu does after a scene reload (Restart match, Quit to title).</summary>
        public enum AfterReload { None, Play, Title }

        public static AfterReload PendingAfterReload;

        // ---- extension points (DG-25, DG-30): other features add a settings tab or a root-page entry without editing
        // this file. Register before the menu builds (a BeforeSceneLoad RuntimeInitializeOnLoadMethod); registration is
        // keyed by name, so registering again after a play-mode restart (domain reload is off) is a no-op. ----

        /// <summary>A settings tab added after the four built-in ones.</summary>
        public sealed class ExtraTab
        {
            /// <summary>Tab button text (short, upper case).</summary>
            public string Name;
            /// <summary>Builds the tab's lines on the empty, stretched tab page (use Stepper, Slider, Note and the layout
            /// constants) and returns its focusable lines top to bottom; the menu chains them for keyboard and controller.</summary>
            public Func<PauseMenu, RectTransform, List<MenuItem>> Build;
            /// <summary>Sort key among the extra tabs (lower first, ties keep registration order): ACCESS 0, WORLD 10.</summary>
            public int Order;
            /// <summary>The demo build leaves this tab out.</summary>
            public bool NotInDemo;
        }

        /// <summary>A root-page entry that opens a page of its own (Back returns to the root page).</summary>
        public sealed class ExtraPage
        {
            /// <summary>Root-page button text.</summary>
            public string Label;
            /// <summary>Title shown above the page.</summary>
            public string Title;
            /// <summary>Builds the page once, on an empty page stretched over the 1920x1080 layout space; returns what to focus first.</summary>
            public Func<PauseMenu, RectTransform, Selectable> Build;
            /// <summary>Runs every time the page opens (refresh its contents here).</summary>
            public Action Opened;
        }

        public static readonly List<ExtraTab> ExtraTabs = new List<ExtraTab>();
        public static readonly List<ExtraPage> ExtraPages = new List<ExtraPage>();

        public static void AddTab(ExtraTab tab)
        {
            if (tab == null || string.IsNullOrEmpty(tab.Name)) return;
            for (int i = 0; i < ExtraTabs.Count; i++) if (ExtraTabs[i].Name == tab.Name) { ExtraTabs[i] = tab; return; }
            // Stable insert by Order, so registration order (RuntimeInitializeOnLoad order is unspecified) cannot move a tab.
            int at = ExtraTabs.Count;
            while (at > 0 && ExtraTabs[at - 1].Order > tab.Order) at--;
            ExtraTabs.Insert(at, tab);
        }

        public static void AddPage(ExtraPage page)
        {
            if (page == null || string.IsNullOrEmpty(page.Label)) return;
            for (int i = 0; i < ExtraPages.Count; i++) if (ExtraPages[i].Label == page.Label) { ExtraPages[i] = page; return; }
            ExtraPages.Add(page);
        }

        public HumanInputSource Input;
        public Canvas Canvas { get; private set; }
        public bool IsOpen { get => _isOpen; private set { _isOpen = value; AnyOpen = value; if (!value) Opaque = SettingsShown = false; } }
        bool _isOpen;
        /// <summary>b15 view polish (item 4): the pause menu is open (MenuGate).</summary>
        public static bool AnyOpen { get; private set; }
        /// <summary>hunt 2 (F1): the pause page is open and fully faded in, so nothing behind it moves where he can see it
        /// (FrameGovernor lands an owed scenery rebuild only then).</summary>
        public static bool Opaque { get; private set; }
        /// <summary>hunt 2 (T3): its settings page is the one shown (the quality line lives only as long as that page).</summary>
        public static bool SettingsShown { get; private set; }
        public Page CurrentPage { get; private set; } = Page.Root;
        public Tab CurrentTab { get; private set; } = Tab.Controls;
        /// <summary>A rebinding is waiting for a key or button.</summary>
        public bool IsRebinding => _rebind != null;
        /// <summary>The root page's SPECTATE / REJOIN AS, CHANGE CLASS and SWITCH TEAM lines (tests, captures).</summary>
        public MenuItem SpectateItem => _spectate;
        public MenuItem ChangeClassItem => _changeClass;
        public MenuItem SwitchTeamItem => _switchTeam;
        /// <summary>The last conflict warning ("" when none).</summary>
        public string Status => _status != null ? _status.text : string.Empty;

        const float RebindTimeoutSeconds = 8f;
        const float AfterRebindQuietSeconds = 0.3f;

        RectTransform _root;
        GameObject _rootPage, _settingsPage;
        GameObject[] _tabPages = new GameObject[4];
        MenuItem[] _tabButtons = new MenuItem[4];
        readonly List<ExtraPage> _extraDefs = new List<ExtraPage>();
        readonly List<GameObject> _extraPages = new List<GameObject>();
        readonly List<Selectable> _extraFirst = new List<Selectable>();
        /// <summary>Settings tabs: the four built-in ones plus ExtraTabs registered before the menu built.</summary>
        public int TabCount => _tabPages.Length;
        /// <summary>Index into the menu's extra pages of the open one (-1 when none).</summary>
        public int CurrentExtra { get; private set; } = -1;
        /// <summary>Index of the extra page with this root-page label (-1 when absent).</summary>
        public int ExtraPageIndex(string label)
        {
            for (int i = 0; i < _extraDefs.Count; i++) if (_extraDefs[i].Label == label) return i;
            return -1;
        }
        GameObject _classPage, _confirmPage;
        MenuItem _spectate, _changeClass, _switchTeam, _confirmYes;
        readonly MenuItem[] _classItems = new MenuItem[ClassIds.All.Count];
        MenuItem _classBack;
        Text _rootNote, _confirmTitle;
        PromptStrip _hintStrip;
        bool _external;
        MenuItem _resume;
        /// <summary>Sofa: the line of the pause list that opened the page on show; B or Back comes back to it.</summary>
        Selectable _rootOpener;
        Text _status, _hint, _title;
        readonly List<CellRef> _cells = new List<CellRef>();
        readonly List<Action> _refreshers = new List<Action>();
        InputActionRebindingExtensions.RebindingOperation _rebind;
        CellRef _rebindCell;
        float _rebindStarted;
        float _quietUntil;
        bool _built;
        // Polish pass 1: the shared motion (UiMotion fade in and out) and the text-size setting (UiTextScale).
        CanvasGroup _group;
        UiTextScale _textScale;
        float _openedAt, _closedAt;
        bool _closing;

        /// <summary>The text-size setting as applied to the menu (tests).</summary>
        public UiTextScale TextScale => _textScale;

        sealed class CellRef
        {
            public MenuItem Item;
            public RebindSlot Slot;
            public ControlRow Row;
            public InputGlyphView Glyph;
        }

        void Awake()
        {
            if (Input == null) Input = GetComponent<HumanInputSource>();
        }

        void OnEnable()
        {
            if (Input == null) Input = GetComponent<HumanInputSource>();
            if (Input != null) Input.PauseHandler = OnPausePressed;
            ControlBindings.BindingsChanged += RefreshCells;
        }

        void OnDisable()
        {
            if (Input != null && Input.PauseHandler == (Func<bool>)OnPausePressed) Input.PauseHandler = null;
            ControlBindings.BindingsChanged -= RefreshCells;
            CancelRebind();
            if (_isOpen) AnyOpen = Opaque = SettingsShown = false;   // a destroyed scene's menu never leaves the gate shut
        }

        // perf/start-hitch-1: timed for the scene-start report (LoadTimer).
        void Start() { long t0 = CriticalMass.Runtime.Game.LoadTimer.Now(); StartBody(); CriticalMass.Runtime.Game.LoadTimer.Part("PauseMenu.Start", t0); }

        void StartBody()
        {
            Build();
            AfterReload pending = PendingAfterReload;
            PendingAfterReload = AfterReload.None;
            TitleScreen title = GetComponent<TitleScreen>();
            if (pending == AfterReload.Play && title != null) title.Hide();
            if (pending == AfterReload.Title && title == null)
            {
                GameHud hud = GetComponent<GameHud>();
                TitleScreen.Show(gameObject, hud);
            }
        }

        // ---- open, close, back ----

        bool OnPausePressed()
        {
            // The title screen takes every key itself; the press that dismisses it must not also open the menu.
            if (GetComponent<TitleScreen>() != null) return true;
            // Integration batch 4 (known defect: the station panel's Escape chained through to pause): an open station
            // panel takes the press and closes, whichever of the two holds HumanInputSource.PauseHandler right now.
            if (!IsOpen && Hud.Mechanics.StationPanel.IsOpen)
            {
                Hud.Mechanics.StationPanel.Close();
                return true;
            }
            if (!IsOpen) return false;
            // DG-14: the controls card opened from this menu closes first (back to the entry that opened it).
            if (ControlsCardScreen.IsOpen)
            {
                ControlsCardScreen.Hide();
                return true;
            }
            if (_external)
            {
                ClassSwitch.CloseExternalPicker();
                EndExternal(null);
                return true;
            }
            if (IsRebinding || Time.unscaledTime < _quietUntil) return true;
            // Sofa: the controller's menu button closes the pause from any of its pages, as it opened it; Escape (the same
            // action on the keys) still goes back one page at a time.
            Gamepad start = Gamepad.current;
            if (StartCloses(start != null && start.startButton.wasPressedThisFrame)) Resume();
            else Back();
            return true;
        }

        /// <summary>Sofa: a pause press closes the whole menu (pure; tests): the controller's menu button does, Escape goes Back.</summary>
        public static bool StartCloses(bool padStartThisFrame) => padStartThisFrame;

        /// <summary>Settings, class or confirm page: back to the root page. Root: resume the match.</summary>
        public void Back()
        {
            if (CurrentPage != Page.Root) ShowRoot();
            else Resume();
        }

        public void Resume()
        {
            if (Input != null && Input.State.Paused) Input.State.ButtonDown(B.Pause);
            Close();
        }

        /// <summary>Opens the menu by pausing (as the Pause key does).</summary>
        public void Pause()
        {
            if (Input != null && !Input.State.Paused) Input.State.ButtonDown(B.Pause);
            Open();
        }

        void Open()
        {
            Build();
            IsOpen = true;
            _closing = false;
            Canvas.enabled = true;
            _openedAt = Time.unscaledTime;
            if (_group != null)
            {
                _group.alpha = UiMotion.Reduced ? 1f : 0f;
                _group.blocksRaycasts = true;
                _group.interactable = true;
            }
            _rootOpener = null;   // a new pause starts on RESUME, whatever page the last one closed on
            CurrentPage = Page.Root;
            ShowRoot();
        }

        void Close()
        {
            CancelRebind();
            if (_external)
            {
                ClassSwitch.CloseExternalPicker();
                _external = false;
            }
            LandQuality();   // D9: a picture quality still being chosen is put in force as the page closes (B, Esc or the menu button)
            FlushSettings();   // DG-53: saved once when the menu closes, not on every slider tick
            IsOpen = false;
            // A short fade out (input goes back to the game at once); Reduce motion closes at once.
            _closedAt = Time.unscaledTime;
            _closing = Canvas != null && Canvas.enabled && _group != null && !UiMotion.Reduced;
            if (_group != null)
            {
                _group.blocksRaycasts = false;
                _group.interactable = false;
            }
            if (!_closing && Canvas != null) Canvas.enabled = false;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        void FlushSettings()
        {
            if (!GameSettings.Flush() && _settingsPage != null) SetStatus("Settings could not be saved.", true);
        }

        // ---- controls-1: press-again confirmation for restart and quit ----

        public const float ConfirmSeconds = 3f;
        MenuItem _armed;
        string _armedLabel;
        float _armedAt;

        /// <summary>The item waiting for its confirming second press (tests).</summary>
        public MenuItem ArmedItem => _armed;

        void ConfirmThen(MenuItem item, string label, Action act)
        {
            if (_armed == item && Time.unscaledTime - _armedAt <= ConfirmSeconds)
            {
                Disarm();
                act();
                return;
            }
            Disarm();
            _armed = item;
            _armedLabel = label;
            _armedAt = Time.unscaledTime;
            HudText.Set(item.Label, "PRESS AGAIN: " + label);
            SetStatus(label.Substring(0, 1) + label.Substring(1).ToLowerInvariant() + "? Press it again to confirm.", true);
        }

        void Disarm()
        {
            if (_armed != null && _armed.Label != null) HudText.Set(_armed.Label, _armedLabel);
            _armed = null;
        }

        void Update()
        {
            if (Input == null) return;
            if (Input.PauseHandler == null) Input.PauseHandler = OnPausePressed;
            ControlBindings.Sample();
            if (_armed != null && (Time.unscaledTime - _armedAt > ConfirmSeconds || !IsOpen ||
                                   (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != _armed.gameObject))) Disarm();
            bool paused = Input.State.Paused;
            if (paused && !IsOpen) Open();
            else if (!paused && IsOpen) Close();
            if (!IsOpen)
            {
                if (_closing)
                {
                    float a = UiMotion.Exit(Time.unscaledTime - _closedAt);
                    _group.alpha = a;
                    if (a <= 0f)
                    {
                        _closing = false;
                        Canvas.enabled = false;
                    }
                }
                return;
            }
            if (_group != null && _group.alpha < 1f) _group.alpha = UiMotion.Reduced ? 1f : UiMotion.Enter(Time.unscaledTime - _openedAt);
            // D9: the picture quality is put in force when he leaves its line (or its tab), never while he steps through the choices
            if (QualityLands(_qualityPick, EventSystem.current != null && _qualityItem != null &&
                             EventSystem.current.currentSelectedGameObject == _qualityItem.gameObject && _qualityItem.gameObject.activeInHierarchy)) LandQuality();
            Opaque = _group == null || _group.alpha >= 0.999f;
            SettingsShown = CurrentPage == Page.Settings;
            UpdateScale();
            UpdateHint();

            if (_rebind != null)
            {
                if (Time.unscaledTime - _rebindStarted > RebindTimeoutSeconds) _rebind.Cancel();
                // Pad walk: a key or mouse button is being chosen (controller presses cannot be the answer), so B cancels it.
                else if (PadCancelsRebind(_rebindCell != null ? _rebindCell.Slot.Device : ControlDevice.Gamepad) &&
                         Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame) _rebind.Cancel();
                return;
            }
            if (Time.unscaledTime < _quietUntil) return;
            if (ControlsCardScreen.IsOpen)
            {
                Gamepad cardPad = Gamepad.current;
                if (cardPad != null && cardPad.buttonEast.wasPressedThisFrame) ControlsCardScreen.Hide();
                return;
            }
            if (_external) return;   // DG-10's class picker has the input until it closes
            EventSystem es = EventSystem.current;
            if (es != null && !es.sendNavigationEvents) es.sendNavigationEvents = true;

            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                if (pad.buttonEast.wasPressedThisFrame) Back();
                else if (CurrentPage == Page.Settings && pad.leftShoulder.wasPressedThisFrame) ShowTab(Beside(-1));
                else if (CurrentPage == Page.Settings && pad.rightShoulder.wasPressedThisFrame) ShowTab(Beside(1));
            }
            // Nothing focused (the mouse clicked empty space): any navigation key puts the focus back.
            // With a controller it is never away: an A with nothing chosen would do nothing.
            if (es != null && es.currentSelectedGameObject == null && (ControlBindings.ActiveDevice == ControlDevice.Gamepad || NavigationPressed())) SelectFirst();
        }

        static bool NavigationPressed()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame ||
                               kb.tabKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) return true;
            Gamepad pad = Gamepad.current;
            return pad != null && (pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame ||
                                   pad.leftStick.ReadValue().sqrMagnitude > 0.25f);
        }

        void UpdateHint()
        {
            if (_hint == null) return;
            bool pad = ControlBindings.ActiveDevice == ControlDevice.Gamepad;
            string s;
            if (IsRebinding) s = RebindHint(pad, _rebindCell != null ? _rebindCell.Slot.Device : ControlDevice.Gamepad);
            else if (CurrentPage == Page.Settings)
                s = pad ? "A SELECT   ·   B BACK   ·   LB / RB TABS   ·   LEFT / RIGHT CHANGE" : "ENTER SELECT   ·   ESC BACK   ·   LEFT / RIGHT CHANGE";
            else if (CurrentPage == Page.Extra) s = pad ? "A SELECT   ·   B BACK" : "ENTER SELECT   ·   ESC BACK";
            else if (CurrentPage == Page.Class || CurrentPage == Page.Confirm)
                s = pad ? "A SELECT   ·   B BACK" : "ENTER SELECT   ·   ESC BACK";
            else s = pad ? "A SELECT   ·   B RESUME" : "ENTER SELECT   ·   ESC RESUME";
            HudText.Set(_hint, s);
            // Drawn: the key words become glyphs (the text above stays as the hidden plain line).
            if (_hintStrip != null) _hintStrip.SetHint(s, ControlBindings.ActiveDevice);
        }

        // ---- pages ----

        public void ShowRoot()
        {
            Build();
            CancelRebind();
            Selectable back = _rootOpener;   // set only while a page opened from the list is on show (RememberRootFocus)
            _rootOpener = null;
            if (CurrentPage == Page.Settings) FlushSettings();   // DG-53: the settings page closed: one save
            CurrentPage = Page.Root;
            SetExtraPage(-1);
            _rootPage.SetActive(true);
            _settingsPage.SetActive(false);
            _classPage.SetActive(false);
            _confirmPage.SetActive(false);
            HudText.Set(_title, Online.OnlineMatch.InMatch ? "MENU" : "PAUSED");   // online-rooms-4: an online match never pauses
            LayTitle(true);
            RefreshRootLabels();
            Select(ReturnFocus(back, _rootPage != null ? _rootPage.transform : null, _resume));
            UpdateHint();
        }

        /// <summary>
        /// Sofa: the item a page gives the focus back to when the page it opened closes (pure; tests): the one that opened it
        /// when it is still on that page and usable, else the page's first item.
        /// </summary>
        public static Selectable ReturnFocus(Selectable opener, Transform page, Selectable first)
        {
            if (opener != null && page != null && opener.transform.IsChildOf(page) && opener.gameObject.activeInHierarchy && opener.IsInteractable())
                return opener;
            return first;
        }

        /// <summary>Sofa: a page is about to open over the pause list: remember the line that opened it.</summary>
        void RememberRootFocus()
        {
            if (CurrentPage != Page.Root || _rootPage == null || !_rootPage.activeSelf) return;
            GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (sel != null && sel.transform.IsChildOf(_rootPage.transform)) _rootOpener = sel.GetComponent<Selectable>();
        }

        public void ShowSettings(Tab tab = Tab.Controls)
        {
            Build();
            RememberRootFocus();
            CurrentPage = Page.Settings;
            SetExtraPage(-1);
            _rootPage.SetActive(false);
            _settingsPage.SetActive(true);
            _classPage.SetActive(false);
            _confirmPage.SetActive(false);
            HudText.Set(_title, "SETTINGS");
            LayTitle(false);
            ShowTab(tab);
        }

        /// <summary>Opens extra page <paramref name="index"/> (see ExtraPageIndex).</summary>
        public void ShowExtra(int index)
        {
            Build();
            RememberRootFocus();
            if (index < 0 || index >= _extraPages.Count) return;
            CancelRebind();
            CurrentPage = Page.Extra;
            _rootPage.SetActive(false);
            _settingsPage.SetActive(false);
            _classPage.SetActive(false);
            _confirmPage.SetActive(false);
            SetExtraPage(index);
            HudText.Set(_title, _extraDefs[index].Title ?? string.Empty);
            LayTitle(false);
            try { _extraDefs[index].Opened?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
            Select(_extraFirst[index]);
            UpdateHint();
        }

        void SetExtraPage(int index)
        {
            CurrentExtra = index;
            for (int i = 0; i < _extraPages.Count; i++) _extraPages[i].SetActive(i == index);
        }

        public void ShowTab(Tab tab)
        {
            CancelRebind();
            if ((int)tab < 0 || (int)tab >= TabCount) tab = Tab.Controls;
            CurrentTab = tab;
            for (int i = 0; i < TabCount; i++)
            {
                _tabPages[i].SetActive(i == (int)tab);
                _tabButtons[i].SetChosen(i == (int)tab);
                VectorShape s = _tabButtons[i].Body;
                s.SetRim(i == (int)tab ? CMTokens.ToolBrass.Color : CMTokens.WarmCream.Color);
                s.RimPx = i == (int)tab ? 4f : 2f;
                s.SetVerticesDirty();
            }
            SetStatus(string.Empty, false);
            RefreshAll();
            Select(_tabButtons[(int)tab]);
            UpdateHint();
        }

        static void Select(Selectable s)
        {
            if (s == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(null);
            s.Select();
        }

        void SelectFirst()
        {
            if (CurrentPage == Page.Root) Select(_resume);
            else if (CurrentPage == Page.Extra && CurrentExtra >= 0) Select(_extraFirst[CurrentExtra]);
            else if (CurrentPage == Page.Class) Select(FirstClassItem());
            else if (CurrentPage == Page.Confirm) Select(_confirmYes);
            else Select(_tabButtons[(int)CurrentTab]);
        }

        // ---- actions ----

        /// <summary>DG-14: the one-screen controls card over the menu; the focus comes back here when it closes.</summary>
        public void ShowControls() => ControlsCardScreen.Show();

        public void RestartMatch()
        {
            World w = CurrentWorld();
            if (w != null && DemoHooks.On(w))
            {
                if (PendingAfterReload != AfterReload.None) return;   // a second click while the new match loads
                KeepDemoClass(w);
            }
            RecordLeave();
            PendingAfterReload = AfterReload.Play;
            ReloadBoot();
        }

        /// <summary>b16: leaving a running match is a loss. Leaving or restarting a sandbox match is part of showing the game:
        /// it is never recorded at all.</summary>
        static void RecordLeave()
        {
            if (PlayModes.SessionMode == MatchMode.Sandbox) return;
            CriticalMass.Runtime.Progression.MatchRewardTracker.RecordLeave();
        }

        /// <summary>A sandbox restart plays the class on screen now, however it was picked, and drops any pick still waiting.</summary>
        static void KeepDemoClass(World w)
        {
            Actor a = w.Actors[LocalSeat.Actor];
            ClassId cls = a.PendingClass ?? a.Cls;
            GameFlow.LastSetup.Class = cls;
            ClassSelect.SelectedClass = cls;
            ClassSwitch.Clear();
        }

        public void QuitToTitle()
        {
            RecordLeave();
            PendingAfterReload = AfterReload.Title;
            ReloadBoot();
        }

        static void ReloadBoot()
        {
            CriticalMass.Runtime.Game.LoadTimer.LoadIssued();   // perf/start-hitch-1
            SceneManager.LoadScene(GameBootstrap.BootScenePath);
        }

        public static void QuitGame()
        {
            RecordLeave();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---- spectate, change class, switch team (2026-11-12) ----

        World CurrentWorld()
        {
            SimDriverBehaviour d = GetComponent<SimDriverBehaviour>();
            return d != null ? d.World : null;
        }

        /// <summary>Root labels that depend on the match: SPECTATE or REJOIN AS (class); the pending class note.</summary>
        void RefreshRootLabels()
        {
            if (_spectate != null)
            {
                string cls = KillWords.ClassName(SpectatorMode.RejoinClass()).ToUpperInvariant();
                HudText.Set(_spectate.Label, SpectatorMode.IsSpectating ? "REJOIN AS " + cls : "SPECTATE");
                _spectate.interactable = SpectatorMode.Current != null;
            }
            if (_rootNote != null)
                HudText.Set(_rootNote, ClassSwitch.HasPending
                    ? "YOU'LL RESPAWN AS THE " + KillWords.ClassName(ClassSwitch.Pending).ToUpperInvariant()
                    : SpectatorMode.IsSpectating && SpectatorMode.Current.RejoinPending ? "BACK IN THE FIGHT AT YOUR RESPAWN" : "");
        }

        /// <summary>Spectate (actor 0 plays itself, free camera) or rejoin; resumes the match either way.</summary>
        public void ToggleSpectate()
        {
            if (SpectatorMode.Current == null) return;
            SpectatorMode.Toggle();
            Resume();
        }

        TeamId MyTeam() { World w = CurrentWorld(); return w != null && w.ActorCount > LocalSeat.Actor ? w.Actors[LocalSeat.Actor].Team : TeamId.Azure; }

        /// <summary>The class picker: DG-10's ClassSelect when in the build, else the class page. Applies on the next respawn.</summary>
        public void ShowClassPicker()
        {
            World w = CurrentWorld();
            TeamId team = w != null && w.ActorCount > 0 ? w.Actors[LocalSeat.Actor].Team : TeamId.Azure;
            RememberRootFocus();   // the picker's B comes back to CHANGE CLASS, not to RESUME
            if (ClassSwitch.ExternalPickerAvailable)
            {
                _external = true;
                if (Canvas != null) Canvas.enabled = false;
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                if (ClassSwitch.OpenExternalPicker(team, c => EndExternal(c), () => EndExternal(null))) return;
                _external = false;
                if (Canvas != null) Canvas.enabled = true;
            }
            ShowClassPage();
        }

        void EndExternal(ClassId? picked)
        {
            if (!_external) return;
            _external = false;
            bool now = picked.HasValue && ApplyPick(picked.Value);
            if (IsOpen && Canvas != null) Canvas.enabled = true;
            if (IsOpen) ShowRoot();
            if (now) Resume();   // a sandbox match changes class at once: show it
        }

        public void ShowClassPage()
        {
            Build();
            RememberRootFocus();
            CurrentPage = Page.Class;
            SetExtraPage(-1);
            _rootPage.SetActive(false);
            _settingsPage.SetActive(false);
            _confirmPage.SetActive(false);
            _classPage.SetActive(true);
            HudText.Set(_title, "CHANGE CLASS");
            LayTitle(false);
            World w = CurrentWorld();
            ClassId now = SpectatorMode.RejoinClass();
            for (int i = 0; i < _classItems.Length; i++)
            {
                MenuItem it = _classItems[i];
                if (it == null) continue;
                bool chosen = (int)now == i;
                it.SetChosen(chosen);
                it.Body.SetRim(chosen ? Brass : Cream);
                it.Body.RimPx = chosen ? 4f : 2f;
                it.Body.SetVerticesDirty();
            }
            Select(FirstClassItem((int)now));
            UpdateHint();
        }

        MenuItem FirstClassItem(int prefer = -1)
        {
            if (prefer >= 0 && prefer < _classItems.Length && _classItems[prefer] != null && _classItems[prefer].interactable)
                return _classItems[prefer];
            for (int i = 0; i < _classItems.Length; i++)
                if (_classItems[i] != null && _classItems[i].interactable) return _classItems[i];
            return _classBack;
        }

        /// <summary>Holds cls for the next respawn and returns to the root page with a line saying so.</summary>
        public void PickClass(ClassId cls)
        {
            bool now = ApplyPick(cls);
            ShowRoot();
            if (now) Resume();
        }

        /// <summary>true: a sandbox match, where the class changes on the next tick; false: held for the next respawn.</summary>
        bool ApplyPick(ClassId cls)
        {
            World w = CurrentWorld();
            if (w == null || !DemoHooks.On(w))
            {
                ClassSwitch.Request(w, cls);
                return false;
            }
            ClassSelect.SelectedClass = cls;
            return DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SwitchClass, 0, cls, LocalSeat.Actor));
        }

        public void ShowSwitchTeam()
        {
            Build();
            RememberRootFocus();
            CurrentPage = Page.Confirm;
            SetExtraPage(-1);
            _rootPage.SetActive(false);
            _settingsPage.SetActive(false);
            _classPage.SetActive(false);
            _confirmPage.SetActive(true);
            HudText.Set(_title, "SWITCH TEAM");
            LayTitle(false);
            HudText.Set(_confirmTitle, "SWITCH TO " + (OtherTeam() == TeamId.Azure ? "AZURE" : "CRIMSON") + "?");
            Select(_confirmYes);
            UpdateHint();
        }

        TeamId OtherTeam()
        {
            World w = CurrentWorld();
            TeamId mine = w != null && w.ActorCount > 0 ? w.Actors[LocalSeat.Actor].Team : Flow.GameFlow.LastSetup.Team;
            return mine == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
        }

        /// <summary>Restarts the match on the other side (same class, size and pace; a new seed), playing.</summary>
        public void ConfirmSwitchTeam()
        {
            Flow.MatchSetupChoice c = Flow.GameFlow.LastSetup;
            World w = CurrentWorld();
            c.Team = OtherTeam();
            if (w != null && w.ActorCount > 0) c.Class = SpectatorMode.RejoinClass();
            SpectatorMode.SpectateNextMatch = false;
            Flow.GameFlow.BeginMatch(c);
        }

        void BuildClassPage(RectTransform space)
        {
            RectTransform page = MenuUi.Rt(space, "Class Page");
            MenuUi.Stretch(page);
            _classPage = page.gameObject;
            MenuUi.Panel(page, "Panel", 560f, 160f, 800f, 700f);
            MenuUi.Label(page, "Line", CMTokens.Ui, UiScale.TypeBody, Cream, TextAnchor.MiddleCenter, 560f, 186f, 800f, 40f,
                "YOUR NEW CLASS APPLIES WHEN YOU NEXT RESPAWN", 2f);
            var items = new List<MenuItem>();
            for (int i = 0; i < _classItems.Length; i++)
            {
                ClassId cls = (ClassId)i;
                string name = KillWords.ClassName(cls).ToUpperInvariant();
                MenuItem it = MenuUi.Item(page, "Class " + name, 700f, 250f + i * 84f, 520f, 70f, name, MenuItem.Kind.Button, UiScale.TypeHeading, true,
                    CMTokens.Display);
                it.Body.Radius = 16f;
                it.Submitted = () => PickClass(cls);
                _classItems[i] = it;
                if (!Menus.MatchSetup.Playable.Contains(cls))
                {
                    // Not playable in this build: hidden, not a dead COMING SOON row (all six are playable since batch 3).
                    it.interactable = false;
                    it.gameObject.SetActive(false);
                    continue;
                }
                items.Add(it);
            }
            _classBack = MenuUi.Item(page, "Back", 760f, MenuLook.Bold ? 770f : 690f + 60f, 400f, 70f, "BACK", MenuItem.Kind.Button, UiScale.TypeButton, true, CMTokens.Display);
            _classBack.Submitted = ShowRoot;
            items.Add(_classBack);
            Chain(items);
            _classPage.SetActive(false);
        }

        void BuildConfirmPage(RectTransform space)
        {
            RectTransform page = MenuUi.Rt(space, "Confirm Page");
            MenuUi.Stretch(page);
            _confirmPage = page.gameObject;
            MenuUi.Panel(page, "Panel", 560f, 300f, 800f, 420f);
            _confirmTitle = MenuUi.Fit(MenuUi.Label(page, "Question", CMTokens.Display, UiScale.TypeDisplay, Cream, TextAnchor.MiddleCenter, 560f, 340f, 800f, 70f,
                "SWITCH TEAM?", 3f), 44);
            MenuUi.Label(page, "Line", CMTokens.Ui, UiScale.TypeBody, Cream, TextAnchor.MiddleCenter, 560f, 420f, 800f, 40f,
                "THE MATCH RESTARTS WITH YOU ON THE OTHER SIDE", 2f);
            _confirmYes = MenuUi.Item(page, "Yes", 620f, 560f, 330f, 80f, "YES, SWITCH", MenuItem.Kind.Button, UiScale.TypeHeading, true, CMTokens.Display);
            _confirmYes.Submitted = ConfirmSwitchTeam;
            MenuItem no = MenuUi.Item(page, "No", 970f, 560f, 330f, 80f, "NO", MenuItem.Kind.Button, UiScale.TypeHeading, true, CMTokens.Display);
            no.Submitted = ShowRoot;
            _confirmYes.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = no, selectOnRight = no };
            no.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = _confirmYes, selectOnRight = _confirmYes };
            _confirmPage.SetActive(false);
        }

        // ---- build ----

        static Color Navy => CMTokens.VoidNavy.Color;
        static Color Cream => CMTokens.WarmCream.Color;
        static Color Brass => CMTokens.ToolBrass.Color;

        public void Build()
        {
            if (_built) return;
            _built = true;
            EnsureEventSystem(transform);

            var go = new GameObject("Pause Menu Canvas", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(transform, false);
            Canvas = go.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.sortingOrder = 40;
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            Canvas.worldCamera = cam;
            Canvas.planeDistance = cam != null ? Mathf.Max(0.4f, cam.nearClipPlane * 1.3f) : 0.4f;
            go.AddComponent<GraphicRaycaster>();
            _group = go.AddComponent<CanvasGroup>();
            _root = (RectTransform)go.transform;

            // Full-screen Void Navy wash; it also catches clicks so nothing behind the menu reacts.
            var wash = MenuUi.Rt(_root, "Wash").gameObject.AddComponent<Image>();
            MenuUi.Stretch(wash.rectTransform);
            wash.color = CMTokens.WithAlpha(Navy, 0.62f);
            wash.raycastTarget = true;

            // Layout space: 1920x1080 reference, centred (the canvas scale factor is min(w/1920, h/1080)).
            RectTransform space = MenuUi.Rt(_root, "Space");
            space.anchorMin = space.anchorMax = new Vector2(0.5f, 0.5f);
            space.pivot = new Vector2(0.5f, 0.5f);
            space.sizeDelta = new Vector2(HudLayout.RefW, HudLayout.RefH);

            TvSpace.Add(space);
            // 2026-11-12 (UI rough spots): the title used to sit on the HUD's score and clock (top 128 px). A solid title
            // band now covers that strip while the menu is open, so the title reads on calm space and never on the clock.
            using MenuLook.Scope look = MenuLook.BeginMenu();
            if (MenuLook.On)
            {
                wash.enabled = false;
                _gate = MenuLook.Backdrop(_root, "bg-pause");
                _wall = MenuLook.Backdrop(_root, "bg-wall");
                _gate.transform.SetSiblingIndex(1);
                _wall.transform.SetSiblingIndex(2);
                if (MenuLook.Bold)
                {
                    _footer = BoldLook.Footer(space).gameObject;
                    _title = BoldLook.Title(space, "PAUSED", out _titleBar);
                }
                else
                {
                    RectTransform ropes = MenuUi.Rt(space, "Ropes");
                    MenuUi.Stretch(ropes);
                    WoodSprites.Put(ropes, "Rope L", "rope", 712f, -32f);
                    WoodSprites.Put(ropes, "Rope R", "rope", 1192f, -32f);
                    _titlePlank = MenuUi.Rt(space, "Title Sign");
                    _titleBig = Hang(640f, 60f, 640f, 128f, "wood-l");
                    _titleSmall = Hang(610f, 18f, 700f, 96f, "wood-m");
                }
            }
            Image band = MenuUi.Rt(space, "Title Band").gameObject.AddComponent<Image>();
            band.rectTransform.anchorMin = new Vector2(0f, 1f);
            band.rectTransform.anchorMax = new Vector2(1f, 1f);
            band.rectTransform.pivot = new Vector2(0.5f, 1f);
            band.rectTransform.sizeDelta = new Vector2(4000f, UiScale.TitleBandH);   // wider than any aspect's margin
            band.rectTransform.anchoredPosition = Vector2.zero;
            band.color = CMTokens.WithAlpha(Navy, 0.94f);
            band.raycastTarget = false;
            band.enabled = !MenuLook.On;
            if (_titleBar == null)
            {
                _title = MenuUi.Label(space, "Title", CMTokens.Display, UiScale.TypeTitle, Cream, TextAnchor.MiddleCenter, 460f, 20f, 1000f, 96f, "PAUSED", 4f);
                MenuUi.Fit(_title, UiScale.TypeHeading);
            }
            LayTitle(true);
            _hint = MenuUi.Label(space, "Hint", CMTokens.Ui, UiScale.TypeSmall, Cream, TextAnchor.MiddleCenter, 260f, 1020f, 1400f, 36f, "", 2f);
            _hint.gameObject.SetActive(false);   // drawn by _hintStrip; kept as the plain line
            _hintStrip = PromptStrip.Make(space, "Hint Prompts", 30f, 20, Cream);
            _hintStrip.Sentences = MenuLook.On;
            MenuUi.Place(_hintStrip.Rect, 260f, 1016f, 1400f, 44f);

            _extraDefs.Clear();
            _extraDefs.AddRange(ExtraPages);
            BuildRoot(space);
            BuildSettings(space);
            BuildExtraPages(space);
            BuildClassPage(space);
            BuildConfirmPage(space);
            Canvas.enabled = false;
            _textScale = UiTextScale.Capture(space);
            UpdateScale();
        }

        // ---- the demo build's look: two walls and a hanging title sign
        RawImage _gate, _wall;
        RectTransform _titlePlank;
        GameObject _titleBig, _titleSmall;
        // ---- the bold look: the title's bar, a bar for the key hints and the fighter you play
        BoldShape _titleBar;
        GameObject _footer;
        RawImage _fighter;

        GameObject Hang(float x, float y, float w, float h, string part)
        {
            RectTransform rt = MenuUi.Rt(_titlePlank, part);
            MenuUi.Stretch(_titlePlank);
            MenuUi.Stretch(rt);
            WoodSprites.Put(rt, "Plank", part, x, y, w, h);
            MenuLook.Nails(rt, x, y, w, h);
            return rt.gameObject;
        }

        /// <summary>The first page wears the big sign and the wall with the banner and the egg; every other page needs the room.</summary>
        void LayTitle(bool root)
        {
            if (_titleBar != null)
            {
                _gate.gameObject.SetActive(root);
                _wall.gameObject.SetActive(!root);
                MenuUi.Place(_titleBar.rectTransform, -2400f, root ? 30f : 14f, 3140f, 104f);
                MenuUi.Place(_title.rectTransform, 62f, root ? 30f : 14f, 900f, 104f);
                BoldLook.FitTitle(_title, _titleBar);
                _footer.SetActive(!root);
                if (_hintStrip != null) _hintStrip.gameObject.SetActive(!root);
                if (root && _fighter != null) BoldLook.Swap(_fighter, BoldLook.Figure(ClassSelect.SelectedClass, MyTeam()), 1330f, 968f, 790f);
                return;
            }
            if (_titlePlank == null) return;
            _gate.gameObject.SetActive(root);
            _wall.gameObject.SetActive(!root);
            _titleBig.SetActive(root);
            _titleSmall.SetActive(!root);
            if (root) MenuUi.Place(_title.rectTransform, 684f, 60f, 552f, 128f);
            else MenuUi.Place(_title.rectTransform, 654f, 18f, 612f, 96f);
            ContainedText.Of(_title)?.Configure(root ? 100 : 74, 30, 1);
            ContainedText.Of(_title)?.Reapply();
            // the approved first page has no hint line; the settings keep theirs (it names the keys that change a value)
            if (_hintStrip != null) _hintStrip.gameObject.SetActive(!root);
        }

        /// <summary>Canvas scale for the camera's current pixel size (the capture tool calls it after retargeting).</summary>
        public void UpdateScale()
        {
            if (Canvas == null) return;
            UnityEngine.Camera cam = Canvas.worldCamera;
            if (cam == null)
            {
                cam = UnityEngine.Camera.main;
                if (cam != null) Canvas.worldCamera = cam;
            }
            float w = cam != null ? cam.pixelWidth : Screen.width, h = cam != null ? cam.pixelHeight : Screen.height;
            if (w < 1 || h < 1) return;
            float s = HudLayout.Scale(w, h);
            if (Mathf.Abs(Canvas.scaleFactor - s) > 1e-4f) Canvas.scaleFactor = s;
            if (_textScale != null) _textScale.Apply(UiTextScale.Setting);
        }

        /// <summary>The UI needs one EventSystem with the Input System's UI module (keyboard, mouse, controller).</summary>
        public static EventSystem EnsureEventSystem(Transform parent)
        {
            EventSystem es = EventSystem.current != null ? EventSystem.current : FindAnyObjectByType<EventSystem>();
            if (es != null) return es;
            var go = new GameObject("EventSystem");
            go.transform.SetParent(parent, false);
            es = go.AddComponent<EventSystem>();
            InputSystemUIInputModule m = go.AddComponent<InputSystemUIInputModule>();
            m.AssignDefaultActions();
            AddSpaceSubmit(m);
            return es;
        }

        /// <summary>
        /// controls-1: SPACE confirms in every menu as well as ENTER (the default UI actions bind Submit to ENTER only), so a
        /// keyboard player in either hand position presses with the thumb. Added once; a failure leaves ENTER working.
        /// </summary>
        public static void AddSpaceSubmit(InputSystemUIInputModule m)
        {
            InputAction submit = m != null && m.submit != null ? m.submit.action : null;
            if (submit == null) return;
            foreach (InputBinding b in submit.bindings)
                if (string.Equals(b.path, "<Keyboard>/space", StringComparison.OrdinalIgnoreCase)) return;
            InputActionMap map = submit.actionMap;
            bool on = map != null ? map.enabled : submit.enabled;
            try
            {
                if (map != null) map.Disable();
                else submit.Disable();
                submit.AddBinding("<Keyboard>/space");
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[CM.Controls] SPACE could not be added to the menus' confirm ({e.GetType().Name})");
            }
            finally
            {
                if (on)
                {
                    if (map != null) map.Enable();
                    else submit.Enable();
                }
            }
        }

        public const string DemoControls = "DEMO CONTROLS", DemoRestart = "RESTART";
        /// <summary>The demo build's whole pause menu, top to bottom.</summary>
        public static readonly string[] DemoRoot = { "RESUME", "CHANGE CLASS", DemoControls, GuideRow, "CONTROLS", "SETTINGS", DemoRestart, "QUIT" };
        /// <summary>The demo's lines under RESUME: from y on, one every so much, each so high.</summary>
        public const float DemoTop = 275f, DemoStride = 88f, DemoHigh = 78f;
        const string GuideRow = "GUIDE";
        static string GuideWords => GameSettings.GuideOn ? "Guide: On" : "Guide: Off";

        /// <summary>The root page's lines, top to bottom (tests).</summary>
        public IReadOnlyList<MenuItem> RootItems => _rootItems;
        readonly List<MenuItem> _rootItems = new List<MenuItem>();

        /// <summary>DEMO CONTROLS: back to the match with the panel open (the panel never shows over a paused match).</summary>
        void OpenDemoPanel()
        {
            Resume();
            DemoPanel panel = GetComponent<DemoPanel>();
            if (panel != null) panel.SetOpen(true);
        }

        MenuItem _guideItem;

        /// <summary>The demo's guide, on or off, where a presenter finds it. The Game page has the same row.</summary>
        void SwitchGuide()
        {
            GameSettings.GuideOn = !GameSettings.GuideOn;
            HudText.Set(_guideItem.Label, GuideWords);
        }

        void BuildRoot(RectTransform space)
        {
            RectTransform page = MenuUi.Rt(space, "Root Page");
            MenuUi.Stretch(page);
            _rootPage = page.gameObject;
            // DG-01: How to play (the guided match, when an item registers its start) and Controls joined the list.
            // Integration batch 2: extra pages (the Codex) follow SETTINGS; the stride tightens so 8 entries fit one panel.
            bool howTo = Flow.OverlayRegistry.TutorialStart() != null;
            // 2026-11-12: Spectate / Rejoin, Change class and Switch team joined the list.
            var labels = new List<string> { "RESUME", "SPECTATE", "CHANGE CLASS", "SWITCH TEAM", "HOW TO PLAY", "CONTROLS", "SETTINGS" };
            var acts = new List<Action>
            {
                Resume, ToggleSpectate, ShowClassPicker, ShowSwitchTeam,
                () => { if (Flow.OverlayRegistry.StartTutorial()) Resume(); }, ShowControls, // DG-14: the one-screen controls card
                () => ShowSettings(FirstTab),
            };
            if (!howTo)
            {
                // 2026-11-12: no guided match registered: the line is left out rather than shown as COMING SOON.
                labels.RemoveAt(4);
                acts.RemoveAt(4);
            }
            bool demo = DemoBuild.On;
            if (demo)
            {
                labels = new List<string>(DemoRoot);
                acts = new List<Action> { Resume, ShowClassPicker, OpenDemoPanel, SwitchGuide, ShowControls, () => ShowSettings(FirstTab), RestartMatch, QuitToTitle };
            }
            for (int e = 0; !demo && e < _extraDefs.Count; e++)
            {
                int k = e;
                labels.Add(_extraDefs[e].Label);
                acts.Add(() => ShowExtra(k));
            }
            // online-rooms-4: online there is no restart (it would start an offline match on this machine only); leaving
            // hands this seat to a bot for everyone else.
            if (demo)
            {
            }
            else if (Online.OnlineMatch.InMatch)
            {
                labels.AddRange(new[] { "QUIT TO TITLE", "QUIT GAME" });
                acts.AddRange(new Action[] { QuitToTitle, QuitGame });
            }
            else
            {
                labels.AddRange(new[] { "RESTART MATCH", "QUIT TO TITLE", "QUIT GAME" });
                acts.AddRange(new Action[] { RestartMatch, QuitToTitle, QuitGame });
            }
            // The list stays centred in one panel: 10 lines at 72 px (PR #35's layout), tighter when extra pages add lines.
            int n = labels.Count;
            float stride = n <= 10 ? 72f : 66f, itemH = n <= 10 ? 62f : 58f;
            float total = (n - 1) * stride + itemH;
            // The panel starts under the title band (UiScale.TitleBandH) with one 16 px step of air.
            float y0 = Mathf.Max(UiScale.TitleBandH + UiScale.S4 + 28f, 540f - total * 0.5f);
            bool bold = MenuLook.Bold;
            if (bold)
            {
                BoldLook.Ground(page, "Fighter Ground", 1330f, 964f, 600f, 54f);
                _fighter = BoldLook.Stand(page, "Fighter", BoldLook.Figure(ClassId.Warrior), 1330f, 968f, 790f);
            }
            else if (demo)
            {
                WoodSprites.Board(page, 600f, 190f, 720f, 834f);
                WoodSprites.Put(page, "Strap L", "iron", 618f, 176f, 40f, 862f);
                WoodSprites.Put(page, "Strap R", "iron", 1262f, 176f, 40f, 862f);
                for (int k = 0; k < 4; k++) WoodSprites.Put(page, "Rivet " + k, "nail", k % 2 == 0 ? 628f : 1272f, k < 2 ? 250f : 944f);
            }
            else MenuUi.Panel(page, "Panel", 640f, y0 - 28f, 640f, total + 56f);
            var items = new List<MenuItem>();
            for (int i = 0; i < n; i++)
            {
                float y = i == 0 ? 226f : DemoTop + i * DemoStride;
                MenuItem it = demo
                    ? MenuUi.Item(page, labels[i], bold ? 170f + MenuLook.Slide(y, 226f) : 690f, y, 540f, i == 0 ? 122f : DemoHigh, labels[i], MenuItem.Kind.Button,
                        i == 0 ? 78 : 52, true, CMTokens.Display, i == 0 ? "gold-l" : null)
                    : MenuUi.Item(page, labels[i], 700f, y0 + i * stride, 520f, itemH, labels[i], MenuItem.Kind.Button,
                    n <= 10 ? 28 : 26, true, CMTokens.Display);
                it.Body.Radius = 16f;
                it.Submitted = acts[i];
                // controls-1 hygiene: restart and the two quits ask once ("press again") so one stray ENTER, SPACE or A
                // never throws a match away.
                if (labels[i] == "RESTART MATCH" || labels[i] == "QUIT TO TITLE" || labels[i] == "QUIT GAME" || labels[i] == "QUIT")
                {
                    MenuItem me = it;
                    Action act = acts[i];
                    string label = labels[i];
                    it.Submitted = () => ConfirmThen(me, label, act);
                }
                if (labels[i] == "SPECTATE") _spectate = it;
                if (labels[i] == "CHANGE CLASS") _changeClass = it;
                if (labels[i] == GuideRow) { _guideItem = it; HudText.Set(it.Label, GuideWords); }
                if (labels[i] == "SWITCH TEAM") _switchTeam = it;
                items.Add(it);
            }
            // Under the panel, never inside its last line.
            _rootNote = MenuUi.Fit(MenuUi.Label(page, "Note", CMTokens.Ui, UiScale.TypeBody, Brass, TextAnchor.MiddleCenter, 520f,
                bold ? 1000f : demo ? 1041f : Mathf.Min(y0 + total + 28f + UiScale.S3, 1016f - 40f), 880f, 36f, "", 2f), UiScale.TypeMin);
            if (bold) BoldLook.OnPicture(_rootNote);
            Chain(items);
            _rootItems.AddRange(items);
            _resume = items[0];
        }

        /// <summary>Explicit up/down navigation through items. A list ends: the last item does not jump to the first.</summary>
        static void Chain(IList<MenuItem> items)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var n = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? items[i - 1] : null,
                    selectOnDown = i + 1 < items.Count ? items[i + 1] : null,
                };
                items[i].navigation = n;
            }
        }

        public const float PanelX = 280f, PanelY = 140f, PanelW = 1360f, PanelH = 870f;
        public const float ContentX = PanelX + 40f, ContentY = PanelY + 110f;
        /// <summary>The clipped area a settings tab scrolls in (hud-containment-1): under the tab row, above the status line.</summary>
        public const float TabViewX = PanelX + 20f, TabViewTop = ContentY - 10f, TabViewW = PanelW - 40f, TabViewBottom = PanelY + PanelH - 78f;

        /// <summary>TV size sorts the demo's settings by what a player looks for: Comfort first, then Controls, Sound, Picture.</summary>
        static bool Drawers => DemoBuild.On && TvSize.On;
        bool _drawers;

        /// <summary>The page the settings open on.</summary>
        public static Tab FirstTab => Drawers ? Tab.Game : Tab.Audio;

        /// <summary>Where a tab stands in the row: the comfort page, which keeps the Game tab's number, comes first.</summary>
        int PlaceOf(int tab) => !_drawers || tab > 3 ? tab : (tab + 1) % 4;

        /// <summary>The next tab to the right or left in the row.</summary>
        Tab Beside(int d)
        {
            int place = (PlaceOf((int)CurrentTab) + d + TabCount) % TabCount;
            for (int i = 0; i < TabCount; i++) if (PlaceOf(i) == place) return (Tab)i;
            return CurrentTab;
        }

        void BuildSettings(RectTransform space)
        {
            RectTransform page = MenuUi.Rt(space, "Settings Page");
            MenuUi.Stretch(page);
            _settingsPage = page.gameObject;
            MenuUi.Panel(page, "Panel", PanelX, PanelY, PanelW, PanelH);
            _drawers = Drawers;
            var extraTabs = ExtraTabs.FindAll(t => (!DemoBuild.On || !t.NotInDemo) && !(_drawers && t.Name == SettingsExtras.TabName));
            var tabNames = new List<string> { "CONTROLS", _drawers ? "SOUND" : "AUDIO", _drawers ? "PICTURE" : "VIDEO", _drawers ? "COMFORT" : "GAME" };
            for (int e = 0; e < extraTabs.Count; e++) tabNames.Add(extraTabs[e].Name);
            int tabs = tabNames.Count;
            _tabPages = new GameObject[tabs];
            _tabButtons = new MenuItem[tabs];
            _tabFirst = new MenuItem[tabs];
            // Four tabs keep the original layout; more share the row up to the Back button.
            float tabStride = tabs <= 4 ? 250f : 1060f / tabs, tabW = tabs <= 4 ? 230f : tabStride - 14f;
            for (int i = 0; i < tabs; i++)
            {
                int k = i;
                MenuItem t = MenuUi.Item(page, "Tab " + tabNames[i], ContentX + PlaceOf(i) * tabStride, PanelY + 30f, tabW, 60f, tabNames[i],
                    MenuItem.Kind.Button, tabs <= 4 ? 26 : 22, true, CMTokens.Display);
                t.Submitted = () => ShowTab((Tab)k);
                _tabButtons[i] = t.AsTab();
            }
            MenuItem back = MenuUi.Item(page, "Back", PanelX + PanelW - 40f - 200f, PanelY + 30f, 200f, 60f, "BACK",
                MenuItem.Kind.Button, UiScale.TypeButton, true, CMTokens.Display);
            back.Submitted = ShowRoot;

            // Pad walk: each tab's lines lead up and round to that tab's own button (ChainInTab reads _chainTab).
            _chainTab = 0;
            _tabPages[0] = BuildControls(page);
            _chainTab = 1;
            _tabPages[1] = BuildAudio(page);
            _chainTab = 2;
            _tabPages[2] = BuildVideo(page);
            _chainTab = 3;
            _tabPages[3] = BuildGame(page);
            for (int e = 0; e < extraTabs.Count; e++)
            {
                _chainTab = 4 + e;
                _tabPages[4 + e] = BuildExtraTab(page, extraTabs[e]);
            }
            _chainTab = 0;
            // hud-containment-1: a tab taller than the panel scrolls inside it (above the status line), never past its edge
            for (int i = 0; i < tabs; i++)
                if (_tabPages[i] != null)
                    ContainedScroll.Contain((RectTransform)_tabPages[i].transform, TabViewX, MenuLook.Bold ? (i == 0 ? GridTop : ContentY) - BoldViewLead : i == 0 ? GridTop - 6f : TabViewTop, TabViewW, TabViewBottom,
                        !MenuLook.Bold ? 0f : i == 0 ? _grid.RowH + _grid.RowGap : LinePitch);
            HeadControls((RectTransform)_tabPages[0].transform);

            _status = MenuUi.Label(page, "Status", CMTokens.Ui, UiScale.TypeBody, Brass, TextAnchor.MiddleLeft, ContentX, PanelY + PanelH - 70f,
                900f, 40f, "", 2f);

            // Tab row: left/right across tabs and Back, down into the active tab's first line.
            var row = new List<Selectable>(_tabButtons) { back };
            if (_drawers)
                for (int i = 0; i < tabs; i++) row[PlaceOf(i)] = _tabButtons[i];
            for (int i = 0; i < row.Count; i++)
            {
                var n = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = row[(i + row.Count - 1) % row.Count],
                    selectOnRight = row[(i + 1) % row.Count],
                };
                row[i].navigation = n;
            }
            for (int i = 0; i < tabs; i++)
            {
                MenuItem first = _tabFirst[i] != null ? _tabFirst[i] : FirstItem(_tabPages[i]);   // pad walk: the line its first line leads up from
                Navigation n = _tabButtons[i].navigation;
                n.selectOnDown = first;
                _tabButtons[i].navigation = n;
            }
        }

        GameObject BuildExtraTab(RectTransform parent, ExtraTab def)
        {
            RectTransform tab = MenuUi.Rt(parent, def.Name + " Tab");
            MenuUi.Stretch(tab);
            List<MenuItem> items = null;
            try { items = def.Build != null ? def.Build(this, tab) : null; }
            catch (Exception e) { Debug.LogException(e); }
            if (items != null && items.Count > 0) ChainInTab(items);
            return tab.gameObject;
        }

        void BuildExtraPages(RectTransform space)
        {
            _extraPages.Clear();
            _extraFirst.Clear();
            for (int i = 0; i < _extraDefs.Count; i++)
            {
                RectTransform page = MenuUi.Rt(space, _extraDefs[i].Label + " Page");
                MenuUi.Stretch(page);
                Selectable first = null;
                try { first = _extraDefs[i].Build != null ? _extraDefs[i].Build(this, page) : null; }
                catch (Exception e) { Debug.LogException(e); }
                page.gameObject.SetActive(false);
                _extraPages.Add(page.gameObject);
                _extraFirst.Add(first);
            }
        }

        static MenuItem FirstItem(GameObject page)
        {
            MenuItem[] all = page.GetComponentsInChildren<MenuItem>(true);
            return all.Length > 0 ? all[0] : null;
        }

        public void SetStatus(string s, bool warning)
        {
            if (_status == null) return;
            _status.color = warning ? CMTokens.ToolBrass.Color : CMTokens.WarmCream.Color;
            HudText.Set(_status, s);
        }

        // ---- Controls tab ----

        // Easy movement: rows 36 + 3 (were 40 + 4) so the Walk to pointer row and the two movement toggles fit above Reset.
        // Integration batch 2: the two toggles sit on Reset's line (420 px each, left of it), which leaves the list its height.
        const float RowH = 36f, RowGap = 3f, LabelW = 330f, CellW = 210f, CellGap = 14f, ToggleH = 46f, ToggleW = 420f;

        // Integration batch 2: 19 rows (Walk to pointer, Map, Ping, HUD cursor and Minimap zoom joined) at 30 + 3 px take the room 14 rows
        // took at 40 + 4 px, so the list still ends above the status line.
        const float CtlRowH = 30f, CtlRowGap = 3f;
        // controls-1: five columns (keys W A S D hand, keys arrow hand, mouse, controller, controller 2) and 24 rows at
        // 26 + 2 px, so the list still ends above the toggles and Reset. feat/ground-camera: 25 rows (Camera view) at
        // 25 + 2 px take the height the 24 rows took (675 px against 672).
        const int GridCols = 5, KeyCols = 3;
        // fix/hud-containment-4 (by eye: "a tiny cramped grid with unreadable text in a big panel"): rows at the type scale
        // (TypeSmall words, 28 px glyphs, 46 px rows), the five binding columns grouped under KEYBOARD AND MOUSE and
        // CONTROLLER, the action column on the left; the tab scrolls inside the panel (ContainedScroll) when it is taller.
        public const float GridRowH = 46f, GridRowGap = 6f, GridCellW = 180f, GridCellGap = 10f, GridGlyphH = 28f, GridHeadH = 32f;
        public const int GridType = UiScale.TypeSmall;
        public static float GridColX(int c) => ContentX + LabelW + c * (GridCellW + GridCellGap);

        /// <summary>The grid as this build shows it. The bold menus: taller rows, one key per cell, and no column that is empty from
        /// top to bottom, so the others get its room.</summary>
        struct GridLayout
        {
            public bool OneKey;
            public float RowH, RowGap, CellW, GlyphH;
            public int Type;
            public float[] X;   // a column's left edge; below 0 = not shown
        }

        GridLayout _grid;
        MenuItem[] _gridFirst;
        MenuItem _gridNext;
        /// <summary>The first row starts here; the heads over it stay put while the rows scroll.</summary>
        const float GridTop = ContentY + 2f * GridHeadH + 10f;
        public const float BoldRowH = 56f, BoldRowGap = 12f, BoldGlyphH = 42f;

        static GridLayout LayGrid()
        {
            var g = new GridLayout { OneKey = MenuLook.Bold, RowH = GridRowH, RowGap = GridRowGap, CellW = GridCellW, GlyphH = GridGlyphH, Type = GridType, X = new float[GridCols] };
            for (int c = 0; c < GridCols; c++) g.X[c] = GridColX(c);
            if (!g.OneKey) return g;
            g.RowH = BoldRowH;
            g.RowGap = BoldRowGap;
            g.GlyphH = BoldGlyphH;
            g.Type = UiScale.TypeBody;
            var used = new bool[GridCols];
            int n = 0;
            foreach (ControlRow row in ControlBindings.Rows)
            {
                if (ControlBindings.LeftOut(row.Label)) continue;
                foreach (RebindSlot s in row.Keyboard) used[Mathf.Clamp((int)s.Column, 0, GridCols - 1)] = true;
                foreach (RebindSlot s in row.Gamepad) used[Mathf.Clamp((int)s.Column, 0, GridCols - 1)] = true;
            }
            foreach (bool u in used) if (u) n++;
            const float gap = 12f;
            g.CellW = (LineW - LabelW - (n - 1) * gap) / Mathf.Max(1, n);
            float x = ContentX + LabelW;
            for (int c = 0; c < GridCols; c++)
            {
                g.X[c] = used[c] ? x : -1f;
                if (used[c]) x += g.CellW + gap;
            }
            return g;
        }

        /// <summary>The heads over the grid and VIEW CONTROLS in the corner beside them: outside the part that scrolls.</summary>
        void HeadControls(RectTransform tab)
        {
            GridLayout g = _grid;
            // a1-screens-3: under KEYBOARD AND MOUSE the two key columns need no "KEYS:"; with it "Keys: W A S D" (about 193 units at
            // the 720p floor of 27) could not reach the floor in its 180-unit head and shrank to about 25 (16.8 px)
            string[] heads = { "W A S D", "ARROWS", "MOUSE", "CONTROLLER", "CONTROLLER 2" };
            for (int side = 0; side < 2; side++)
            {
                int first = -1, last = -1;
                for (int c = side == 0 ? 0 : KeyCols; c < (side == 0 ? KeyCols : GridCols); c++)
                {
                    if (g.X[c] < 0f) continue;
                    if (first < 0) first = c;
                    last = c;
                    MenuUi.Fit(MenuUi.Label(tab, "Head " + c, CMTokens.Ui, g.Type, Brass, TextAnchor.MiddleCenter, g.X[c], ContentY + GridHeadH + 2f,
                        g.CellW, GridHeadH, heads[c], 2f), UiScale.TypeMin);
                }
                if (first < 0 || (g.OneKey && first == last)) continue;   // one column needs no second head over its own
                MenuUi.Fit(MenuUi.Label(tab, side == 0 ? "Group Keyboard" : "Group Controller", CMTokens.Display, g.Type, Brass, TextAnchor.MiddleCenter, g.X[first], ContentY,
                    g.X[last] + g.CellW - g.X[first], GridHeadH, side == 0 ? "KEYBOARD AND MOUSE" : "CONTROLLER", 2f), UiScale.TypeMin);
            }
            // DG-14: VIEW CONTROLS at the top of the tab, in the empty corner above the action labels.
            MenuItem view = MenuUi.Item(tab, "View Controls", ContentX, ContentY, LabelW - 20f, 2f * GridHeadH + 2f, "VIEW CONTROLS",
                MenuItem.Kind.Button, g.Type, true, CMTokens.Display);
            view.Submitted = ShowControls;
            view.transform.SetAsFirstSibling();   // the tab row leads down to it
            MenuItem firstCell = _gridFirst != null ? _gridFirst[0] ?? _gridFirst[KeyCols] : _gridNext;
            view.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = _tabButtons[0], selectOnDown = firstCell };
            for (int c = 0; _gridFirst != null && c < GridCols; c++)
            {
                if (_gridFirst[c] == null) continue;
                Navigation n = _gridFirst[c].navigation;
                n.selectOnUp = view;
                _gridFirst[c].navigation = n;
            }
        }

        GameObject BuildControls(RectTransform parent)
        {
            RectTransform tab = MenuUi.Rt(parent, "Controls Tab");
            MenuUi.Stretch(tab);
            GridLayout g = _grid = LayGrid();
            float y = GridTop;

            InputActionAsset asset = InputSystem.actions;
            var grid = new List<MenuItem[]>();
            for (int r = 0; r < ControlBindings.Rows.Length; r++)
            {
                ControlRow row = ControlBindings.Rows[r];
                if (ControlBindings.LeftOut(row.Label)) continue;
                MenuUi.Fit(MenuUi.Label(tab, "Row " + row.Label, CMTokens.Ui, g.Type, Cream, TextAnchor.MiddleLeft, ContentX + 8f, y, LabelW - 20f, g.RowH,
                    row.Label.ToUpperInvariant(), 2f), UiScale.TypeMin);
                var line = new MenuItem[GridCols];
                var slots = new List<RebindSlot>(row.Keyboard);
                slots.AddRange(row.Gamepad);
                for (int si = 0; si < slots.Count; si++)
                {
                    RebindSlot slot = slots[si];
                    int c = Mathf.Clamp((int)slot.Column, 0, GridCols - 1);
                    if (line[c] != null) continue;
                    MenuItem cell = MenuUi.Item(tab, $"Cell {row.Label} {c}", g.X[c], y, g.CellW, g.RowH, "-",
                        MenuItem.Kind.Button, g.Type, true, CMTokens.Mono);
                    var cref = new CellRef { Item = cell, Slot = slot, Row = row };
                    // The binding's glyph beside its name (a mouse with the button lit, a keycap, a controller button).
                    cref.Glyph = InputGlyphView.Make(cell.transform, "Glyph", g.GlyphH);
                    cref.Glyph.Rect.anchoredPosition = new Vector2(8f, 0f);
                    cell.Submitted = () => StartRebind(cref);
                    if (!slot.Rebindable) cell.interactable = false;
                    _cells.Add(cref);
                    line[c] = cell;
                }
                grid.Add(line);
                y += g.RowH + g.RowGap;
            }
            // The toggles and Reset follow the grid (inside the scroll when the grid is taller than the panel), never under it.
            float after = Mathf.Max(y + 14f, PanelY + PanelH - 78f);
            MenuItem reset = MenuUi.Item(tab, "Reset Controls", PanelX + PanelW - 40f - 340f, after, 340f, 56f,
                "RESET TO DEFAULTS", MenuItem.Kind.Button, UiScale.TypeBody, true, CMTokens.Display);
            reset.Submitted = () =>
            {
                ControlBindings.ResetAll(InputSystem.actions);
                SetStatus("Every control is back to its default.", false);
            };

            // Easy movement toggles (GameSettings, kept between launches; HumanInputSource applies them at once).
            y = after + 5f;
            // The demo's match steers by itself never (HitFeelDemo), so its page has no line for that.
            MenuItem assist = DemoBuild.On ? null : MoveToggle(tab, "Movement Assist", ContentX, y, () => GameSettings.MovementAssist,
                v => GameSettings.MovementAssist = v, "MOVEMENT ASSIST",
                "Movement assist on: one key follows a bridge it points along, and you slide past corners.",
                "Movement assist off: you move exactly where the keys point.");
            MenuItem keys = MoveToggle(tab, "Keys Follow Map", DemoBuild.On ? ContentX : ContentX + ToggleW + 20f, y, () => GameSettings.KeysFollowMap,
                v => GameSettings.KeysFollowMap = v, "KEYS FOLLOW THE MAP",
                "Keys follow the map: W, A, S and D move along the map's grid instead of the screen.",
                "Keys follow the screen: W moves up the screen.");
            if (assist == null) assist = keys;
            MenuItem speed = null;
            if (DemoBuild.On)
            {
                speed = MenuUi.Item(tab, "Camera Speed", ContentX + ToggleW + 20f, y, ToggleW, ToggleH, "CAMERA SPEED", MenuItem.Kind.Button, MenuLook.Bold ? UiScale.TypeBody : UiScale.TypeSmall, true, CMTokens.Display);
                Action say = () => HudText.Set(speed.Label, "CAMERA SPEED   " + SpeedText());
                speed.Submitted = () =>
                {
                    StepSpeed();
                    say();
                    SetStatus(Camera.GroundView.TurnKeysFree ? "Third person: the mouse, the right stick or the keys , and . turn the camera." : "Third person: the mouse or the right stick turns the camera.", false);
                };
                _refreshers.Add(say);
                say();
            }

            WireGrid(grid, reset);
            _gridFirst = grid.Count > 0 ? grid[0] : null;
            _gridNext = reset;
            // The grid's bottom edge now leads to the toggles, the toggles to Reset.
            MenuItem lastLeft = null, lastRight = null;
            for (int r = grid.Count - 1; r >= 0 && (lastLeft == null || lastRight == null); r--)
            {
                if (lastLeft == null) lastLeft = grid[r][0] ?? grid[r][1] ?? grid[r][2];
                if (lastRight == null) lastRight = grid[r][3] ?? grid[r][4];
            }
            for (int r = 0; r < grid.Count; r++)
            {
                for (int c = 0; c < GridCols; c++)
                {
                    MenuItem it = grid[r][c];
                    if (it == null || it.navigation.selectOnDown != reset) continue;
                    Navigation n = it.navigation;
                    n.selectOnDown = c < KeyCols ? assist : speed ?? keys;
                    it.navigation = n;
                }
            }
            assist.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnUp = lastLeft ?? (Selectable)_tabButtons[0], selectOnDown = reset, selectOnRight = keys,
            };
            keys.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnUp = lastRight ?? lastLeft ?? (Selectable)_tabButtons[0], selectOnDown = reset,
                selectOnLeft = assist, selectOnRight = speed,
            };
            if (speed != null)
                speed.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = lastRight ?? lastLeft ?? (Selectable)_tabButtons[0], selectOnDown = reset, selectOnLeft = keys };
            Navigation rn = reset.navigation;
            rn.selectOnUp = speed ?? keys;
            reset.navigation = rn;
            _refreshers.Add(RefreshCells);
            return tab.gameObject;
        }

        /// <summary>An ON/OFF button for a movement setting: submit flips it, the label shows the state.</summary>
        MenuItem MoveToggle(RectTransform tab, string name, float x, float y, Func<bool> get, Action<bool> set, string label,
            string onStatus, string offStatus)
        {
            MenuItem it = MenuUi.Item(tab, name, x, y, ToggleW, ToggleH, label, MenuItem.Kind.Button, MenuLook.Bold ? UiScale.TypeBody : UiScale.TypeSmall, true, CMTokens.Display);
            Action refresh = () => HudText.Set(it.Label, label + (get() ? "   ON" : "   OFF"));
            it.Submitted = () =>
            {
                set(!get());
                refresh();
                SetStatus(get() ? onStatus : offStatus, false);
            };
            _refreshers.Add(refresh);
            refresh();
            return it;
        }

        /// <summary>Explicit grid navigation: up/down within a column (skipping gaps), left/right within a row.</summary>
        void WireGrid(List<MenuItem[]> grid, MenuItem reset)
        {
            int rows = grid.Count;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < GridCols; c++)
                {
                    MenuItem it = grid[r][c];
                    if (it == null) continue;
                    var n = new Navigation { mode = Navigation.Mode.Explicit };
                    n.selectOnUp = Find(grid, r, c, -1) ?? (Selectable)_tabButtons[0];
                    n.selectOnDown = Find(grid, r, c, 1) ?? reset;
                    for (int d = c - 1; d >= 0 && n.selectOnLeft == null; d--) n.selectOnLeft = grid[r][d];
                    for (int d = c + 1; d < GridCols && n.selectOnRight == null; d++) n.selectOnRight = grid[r][d];
                    it.navigation = n;
                }
            }
            MenuItem last = null;
            for (int r = rows - 1; r >= 0 && last == null; r--) last = grid[r][0] ?? grid[r][KeyCols];
            reset.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = last, selectOnDown = _tabButtons[0] };
        }

        static MenuItem Find(List<MenuItem[]> grid, int r, int c, int dir)
        {
            for (int i = r + dir; i >= 0 && i < grid.Count; i += dir)
            {
                if (grid[i][c] != null) return grid[i][c];
                // A gap in this column: the nearest filled cell of that row.
                for (int d = 1; d < GridCols; d++)
                {
                    if (c - d >= 0 && grid[i][c - d] != null) return grid[i][c - d];
                    if (c + d < GridCols && grid[i][c + d] != null) return grid[i][c + d];
                }
            }
            return null;
        }

        void RefreshCells()
        {
            InputActionAsset asset = InputSystem.actions;
            InputActionMap map = ControlBindings.Map(asset);
            for (int i = 0; i < _cells.Count; i++)
            {
                CellRef c = _cells[i];
                if (c == _rebindCell && _rebind != null) continue;
                InputAction a = map != null ? map.FindAction(c.Slot.Action, false) : null;
                int idx = ControlBindings.FindBindingIndex(a, c.Slot);
                if (_grid.OneKey)
                {
                    ShowOneKey(c, a, idx);
                    continue;
                }
                float left = 0f;
                if (c.Glyph != null)
                {
                    string path = a != null && idx >= 0 ? a.bindings[idx].effectivePath : null;
                    GlyphSpec g = InputGlyphs.ForPath(path);
                    c.Glyph.gameObject.SetActive(!g.IsEmpty);
                    if (!g.IsEmpty) { c.Glyph.Set(g); left = 8f + c.Glyph.GlyphWidth + 6f; }
                }
                // integration/batch-10: the words start after the glyph (a centred "DOUBLE-TAP VIEW" ran into the View cap).
                MenuUi.Place(c.Item.Label.rectTransform, left, 0f, GridCellW - left, GridRowH);
                // Demo tools: in that match X and B throw biomass, so the cell says so instead of promising the ability or the guard.
                bool throws = a != null && idx >= 0 && CriticalMass.Runtime.Menus.ControlsCard.Throws(a.bindings[idx].effectivePath);
                HudText.Set(c.Item.Label, throws ? "THROW" : ControlBindings.Display(a, idx));
            }
        }

        /// <summary>
        /// The one thing a cell says (pure): a key or button with its name on it stands alone; a picture without a name (the
        /// mouse, a stick, the d-pad) has its words beside it.
        /// </summary>
        public static GlyphSpec OneKey(GlyphSpec g, string name, bool throws, out string words)
        {
            bool twice = name.StartsWith("DOUBLE-TAP", StringComparison.Ordinal);
            bool arrow = g.Kind == GlyphKind.Key && g.Mark != GlyphMark.None;
            bool named = arrow || (!string.IsNullOrEmpty(g.Cap) && g.Kind != GlyphKind.Stick);
            words = throws ? "THROW" : twice ? "DOUBLE-TAP" : named ? string.Empty : name;
            // "L Shift" and "R Shift" are two keys: the cap has the binding's own name
            string cap = arrow || !named ? null : g.Kind == GlyphKind.Key && !twice ? MenuWords.Sentence(name) : g.Cap;
            Color face = g.Kind == GlyphKind.Bumper || g.Kind == GlyphKind.Trigger || g.Kind == GlyphKind.SmallButton ? CMTokens.WarmCream.Color : g.Face;
            return new GlyphSpec(g.Kind, g.Mark, cap, g.Words, face);
        }

        void ShowOneKey(CellRef c, InputAction a, int idx)
        {
            string path = a != null && idx >= 0 ? a.bindings[idx].effectivePath : null;
            GlyphSpec g = OneKey(InputGlyphs.ForPath(path), ControlBindings.Display(a, idx),
                path != null && CriticalMass.Runtime.Menus.ControlsCard.Throws(path), out string words);
            Text t = c.Item.Label;
            const float gap = 10f, edge = 12f;
            float gw = g.IsEmpty ? 0f : c.Glyph.Set(g), space = gw > 0f && words.Length > 0 ? gap : 0f;
            float ww = words.Length > 0 ? Mathf.Min(TextFit.WidthOf(t, MenuWords.Sentence(words), _grid.Type) + 8f, _grid.CellW - 2f * edge - gw - space) : 0f;
            float left = (_grid.CellW - gw - space - ww) * 0.5f;
            c.Glyph.gameObject.SetActive(!g.IsEmpty);
            c.Glyph.Rect.anchoredPosition = new Vector2(left, 0f);
            MenuUi.Place(t.rectTransform, left + gw + space, 0f, Mathf.Max(1f, ww), _grid.RowH);
            HudText.Set(t, words);
        }

        void StartRebind(CellRef cell)
        {
            if (_rebind != null || !cell.Slot.Rebindable) return;
            InputActionAsset asset = InputSystem.actions;
            InputActionMap map = ControlBindings.Map(asset);
            InputAction action = map != null ? map.FindAction(cell.Slot.Action, false) : null;
            int index = ControlBindings.FindBindingIndex(action, cell.Slot);
            if (index < 0) return;

            map.Disable();
            _rebindCell = cell;
            _rebindStarted = Time.unscaledTime;
            MenuItem.SubmitBlockedUntil = float.MaxValue;
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = false;
            if (_grid.OneKey)
            {
                cell.Glyph.gameObject.SetActive(false);
                MenuUi.Place(cell.Item.Label.rectTransform, 0f, 0f, _grid.CellW, _grid.RowH);
            }
            HudText.Set(cell.Item.Label, "PRESS...");
            SetStatus($"{cell.Row.Label}: press the new {(cell.Slot.Device == ControlDevice.Gamepad ? "button" : "key")}.", false);

            var op = action.PerformInteractiveRebinding(index)
                .WithCancelingThrough("<Keyboard>/escape")
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .WithControlsExcluding("<Mouse>/scroll")
                .WithControlsExcluding("<Pointer>/position")
                .WithControlsExcluding("<Pointer>/delta")
                .WithControlsExcluding("<Keyboard>/anyKey")
                .OnMatchWaitForAnother(0.1f);
            if (cell.Slot.Device == ControlDevice.Gamepad) op.WithControlsHavingToMatchPath("<Gamepad>");
            else op.WithControlsHavingToMatchPath("<Keyboard>").WithControlsHavingToMatchPath("<Mouse>");
            op.OnComplete(o => FinishRebind(action, index, false))
              .OnCancel(o => FinishRebind(action, index, true));
            _rebind = op;
            op.Start();
        }

        /// <summary>
        /// Pad walk: B on a controller cancels the wait for a new key or mouse button: that wait only takes the keyboard and
        /// the mouse, so B can never be the answer. A controller button being chosen may be B itself, so it waits out its
        /// time (pure; tests).
        /// </summary>
        public static bool PadCancelsRebind(ControlDevice slot) => slot != ControlDevice.Gamepad;

        /// <summary>The hint line while a new binding is being chosen: what to press and how to cancel, for the device in use (pure; tests).</summary>
        public static string RebindHint(bool padInUse, ControlDevice slot)
        {
            if (!padInUse) return "PRESS A KEY OR MOUSE BUTTON   ·   ESC CANCELS";
            return PadCancelsRebind(slot) ? "PRESS A KEY OR MOUSE BUTTON   ·   B CANCELS" : "PRESS A BUTTON   ·   WAIT 8 S TO CANCEL";
        }

        void FinishRebind(InputAction action, int index, bool cancelled)
        {
            InputActionRebindingExtensions.RebindingOperation op = _rebind;
            _rebind = null;
            CellRef cell = _rebindCell;
            _rebindCell = null;
            op?.Dispose();
            if (action != null && action.actionMap != null) action.actionMap.Enable();
            _quietUntil = Time.unscaledTime + AfterRebindQuietSeconds;
            MenuItem.SubmitBlockedUntil = _quietUntil;
            if (cancelled) SetStatus("Unchanged.", false);
            else
            {
                List<string> clash = ControlBindings.Conflicts(action, index);
                string key = ControlBindings.Display(action, index);
                if (clash.Count > 0) SetStatus($"Warning: {key} is also bound to {string.Join(", ", clash)}.", true);
                else SetStatus($"{(cell != null ? cell.Row.Label : action.name)} is now {key}.", false);
                ControlBindings.Persist(action.actionMap.asset);
            }
            RefreshCells();
            if (cell != null) Select(cell.Item);
        }

        void CancelRebind()
        {
            if (_rebind != null) _rebind.Cancel();
        }

        // ---- Audio, Video, Game tabs ----

        public const float LineH = 64f, LineGap = 14f, LineW = PanelW - 80f;
        /// <summary>A bold page of a few lines has them larger, so it fills its panel; a long one shows nine whole lines at a time.</summary>
        const float RoomyH = 96f, RoomyGap = 22f, BoldLineGap = 12f;
        /// <summary>The scrolling view starts this far over a line: past the side of the plate above it, so no sliver of that one shows.</summary>
        const float BoldViewLead = 4f;
        static bool _roomy;
        static float TallH => _roomy ? RoomyH : LineH;
        static int LineType => _roomy ? UiScale.TypeLead : UiScale.TypeButton;
        /// <summary>From one line's top to the next one's, and where a line starts, on the page that is being built.</summary>
        public static float LinePitch => TallH + (_roomy ? RoomyGap : MenuLook.Bold ? BoldLineGap : LineGap);
        public static float LineY(int line) => ContentY + line * LinePitch;

        GameObject BuildAudio(RectTransform parent)
        {
            RectTransform tab = MenuUi.Rt(parent, "Audio Tab");
            MenuUi.Stretch(tab);
            var items = new List<MenuItem>
            {
                Slider(tab, 0, "MASTER VOLUME", () => GameSettings.MasterVolume, v => GameSettings.MasterVolume = v),
                Slider(tab, 1, "MUSIC", () => GameSettings.MusicVolume, v => GameSettings.MusicVolume = v),
                Slider(tab, 2, "EFFECTS", () => GameSettings.EffectsVolume, v => GameSettings.EffectsVolume = v),
                // controls-1 round 2: mute switches keep the slider where it was.
                Stepper(tab, 3, "MUTE MUSIC", () => GameSettings.MuteMusic ? "ON" : "OFF", d => GameSettings.MuteMusic = !GameSettings.MuteMusic),
                Stepper(tab, 4, "MUTE SOUND EFFECTS", () => GameSettings.MuteEffects ? "ON" : "OFF", d => GameSettings.MuteEffects = !GameSettings.MuteEffects),
                Stepper(tab, 5, "MUTE WHEN IN BACKGROUND", () => GameSettings.MuteInBackground ? "ON" : "OFF", d => GameSettings.MuteInBackground = !GameSettings.MuteInBackground),
                // b15: the announcer's own level, and LESS SOUND (your own sounds, threats and big moments only; a lighter score)
                Slider(tab, 6, "ANNOUNCER", () => GameSettings.AnnouncerVolume, v => GameSettings.AnnouncerVolume = v),
                Stepper(tab, 7, "LESS SOUND", () => GameSettings.LessSound ? "ON" : "OFF", d => GameSettings.LessSound = !GameSettings.LessSound),
            };
            Note(tab, 8, "A mute keeps the slider's level. Less sound keeps your own sounds, threats and the big events.");
            ChainInTab(items);
            return tab.gameObject;
        }

        GameObject BuildVideo(RectTransform parent)
        {
            RectTransform tab = MenuUi.Rt(parent, "Video Tab");
            MenuUi.Stretch(tab);
            var items = new List<MenuItem>
            {
                Stepper(tab, 0, "RESOLUTION", ResolutionText, StepResolution),
                Stepper(tab, 1, "DISPLAY", () => GameSettings.FullScreen ? "FULL SCREEN" : "WINDOWED",
                    d => GameSettings.FullScreen = !GameSettings.FullScreen),
                Stepper(tab, 2, "VERTICAL SYNC", () => GameSettings.VSync ? "ON" : "OFF", d => GameSettings.VSync = !GameSettings.VSync),
                (_qualityItem = Stepper(tab, 3, "PICTURE QUALITY", QualityText, StepQuality)),
                Stepper(tab, 4, "FRAME RATE LIMIT", FpsCapText, StepFpsCap),
                Stepper(tab, 5, "SAVE POWER IN BACKGROUND", () => GameSettings.BackgroundThrottle ? "ON" : "OFF",
                    d => GameSettings.BackgroundThrottle = !GameSettings.BackgroundThrottle),
                // feat/follow-camera-1: the third- and first-person views' follow, look sensitivity and lens.
                Stepper(tab, 6, "CAMERA FOLLOW", FollowText, StepFollow),
                Stepper(tab, 7, "LOOK SENSITIVITY", SensText, StepSens),
                Stepper(tab, 8, "FIELD OF VIEW", FovText, StepFov),
                // fix/px-combat-camera: third person frames a melee fight over the shoulder (on by default); some players
                // hate camera assistance, so it has a switch and a strength.
                Stepper(tab, 9, "COMBAT CAMERA", () => GameSettings.CombatCamera ? "ON" : "OFF", d => GameSettings.CombatCamera = !GameSettings.CombatCamera),
                Slider(tab, 10, "COMBAT CAMERA STRENGTH", () => GameSettings.CombatCameraStrength, v => GameSettings.CombatCameraStrength = v),
            };
            if (_drawers)
            {
                items.AddRange(DemoGameRows(tab, items.Count, false));
                items.Add(Stepper(tab, items.Count, "FOG OF WAR", () => SettingsExtras.FogOfWar ? "ON" : "OFF", d => SettingsExtras.FogOfWar = !SettingsExtras.FogOfWar));
                items.Add(Stepper(tab, items.Count, "CLEAN HUD", () => SettingsExtras.CleanHud ? "ON" : "OFF", d => SettingsExtras.CleanHud = !SettingsExtras.CleanHud));
                items.Add(ResetSettings(tab, LineY(items.Count) + 12f));
                ChainInTab(items);
                return tab.gameObject;
            }
            // DG-62: the safe-start notice lives here, neutral, never on the title screen.
            string safe = CriticalMass.Runtime.Game.FrameGovernor.SafeNotice;
            Note(tab, 11, safe ?? (GameSettings.CanChangeWindow ? "Changes apply at once, picture quality when you leave its line. All are kept for next time." :
                "Video settings are saved here and apply in the built game."));
            ChainInTab(items);
            return tab.gameObject;
        }

        GameObject BuildGame(RectTransform parent)
        {
            RectTransform tab = MenuUi.Rt(parent, "Game Tab");
            MenuUi.Stretch(tab);
            if (DemoBuild.On)
            {
                _roomy = MenuLook.Bold && !_drawers;
                try { if (_drawers) ChainInTab(SettingsExtras.BuildComfort(this, tab)); else BuildDemoGame(tab); }
                finally { _roomy = false; }
                return tab.gameObject;
            }
            var items = new List<MenuItem>
            {
                // Camera shake, reduce flashing and reduce motion live on the ACCESS tab (one source of truth, SettingsExtras).
                Stepper(tab, 0, "DAMAGE NUMBERS", () => GameSettings.DamageNumbers ? "ON" : "OFF", d => GameSettings.DamageNumbers = !GameSettings.DamageNumbers),
                // Owner, 2026-11-14: GORE intensity FULL (default) / REDUCED / OFF, one switch (View.Effects.GoreGate), live in a match.
                Stepper(tab, 1, "GORE", () => global::CriticalMass.Runtime.View.Effects.GoreGate.Label(GameSettings.Gore), d => GameSettings.Gore = global::CriticalMass.Runtime.View.Effects.GoreGate.Step(GameSettings.Gore, d)),
                // Owner, 2026-11-13: the story intro plays at every launch; this turns that off, WATCH INTRO plays it now.
                Stepper(tab, 2, "PLAY INTRO AT EVERY LAUNCH", () => GameSettings.IntroAtLaunch ? "ON" : "OFF", d => GameSettings.IntroAtLaunch = !GameSettings.IntroAtLaunch),
                // controls-1 round 2: blue / amber teams for colour-blind players (HUD, rings, team text).
                Stepper(tab, 3, "COLOUR-BLIND TEAMS", () => GameSettings.ColourBlindTeams ? "BLUE / AMBER" : "OFF", d => GameSettings.ColourBlindTeams = !GameSettings.ColourBlindTeams),
                Stepper(tab, 4, "INTRO SUBTITLES", () => GameSettings.IntroSubtitles ? "ON" : "OFF", d => GameSettings.IntroSubtitles = !GameSettings.IntroSubtitles),
                // Arena night life 1: the map's time of day (also on the READY screen); applies at once, in a match too.
                Stepper(tab, 5, "TIME OF DAY", () => View.Atmosphere.TimeOfDaySettings.Label(View.Atmosphere.TimeOfDaySettings.Choice),
                    View.Atmosphere.TimeOfDaySettings.Step),
                // feat/ground-camera: play from behind the fighter (experimental); F5 / double-tap View flips it in a match.
                // feat/camera-creator-angle: the high camera's heading (creator's angle, red base bottom-left, or the classic
                // diamond; applies from the next match) and the experimental ground camera, in one cycle.
                Stepper(tab, 6, "CAMERA", CameraText, StepCamera),
                // b16 CANCEL (test feature, on by default): off = your cancel presses (feint / hit-cancel) do nothing.
                Stepper(tab, 7, "CANCEL BUTTON (FEINT)", () => GameSettings.CancelButton ? "ON" : "OFF", d => GameSettings.CancelButton = !GameSettings.CancelButton),
            };
            MenuItem watch = MenuUi.Item(tab, "Watch Intro", ContentX, LineY(GameTabLines) + 12f, 420f, 56f,
                "WATCH INTRO", MenuItem.Kind.Button, UiScale.TypeBody, true, CMTokens.Display);
            watch.Submitted = WatchIntro;
            items.Add(watch);
            items.Add(ResetSettings(tab, LineY(GameTabLines) + 80f));
            // DG-64: a zip of the logs a tester can send us (no upload; the decision ledger rules out crash services).
            MenuItem report = MenuUi.Item(tab, "Problem Report", ContentX, LineY(GameTabLines) + 148f, 420f, 56f,
                "SAVE A PROBLEM REPORT", MenuItem.Kind.Button, UiScale.TypeBody, true, CMTokens.Display);
            report.Submitted = () =>
            {
                string zip = CriticalMass.Runtime.Game.SupportReport.Export(null, out string error);
                if (zip == null)
                {
                    SetStatus("The problem report could not be saved: " + error + ".", true);
                    return;
                }
                SetStatus("Problem report saved: " + System.IO.Path.GetFileName(zip) + " (shown in its folder).", false);
                CriticalMass.Runtime.Game.SupportReport.Reveal(zip);
            };
            items.Add(report);
            ChainInTab(items);
            return tab.gameObject;
        }

        /// <summary>The demo's Game tab: only the lines that change something in its match.</summary>
        void BuildDemoGame(RectTransform tab)
        {
            List<MenuItem> items = DemoGameRows(tab, 0, true);
            items.Add(ResetSettings(tab, LineY(items.Count) + 12f));
            ChainInTab(items);
        }

        List<MenuItem> DemoGameRows(RectTransform tab, int line, bool colours)
        {
            var items = new List<MenuItem>
            {
                Stepper(tab, line++, "DAMAGE NUMBERS", () => GameSettings.DamageNumbers ? "ON" : "OFF", d => GameSettings.DamageNumbers = !GameSettings.DamageNumbers),
                Stepper(tab, line++, "GUIDE", () => GameSettings.GuideOn ? "ON" : "OFF", d => GameSettings.GuideOn = !GameSettings.GuideOn),
            };
            if (colours) items.Add(Stepper(tab, line++, "COLOUR-BLIND TEAMS", ColoursText, StepColours));
            items.Add(Stepper(tab, line++, "TIME OF DAY", () => View.Atmosphere.TimeOfDaySettings.Label(View.Atmosphere.TimeOfDaySettings.Choice), View.Atmosphere.TimeOfDaySettings.Step));
            items.Add(Stepper(tab, line, "CAMERA", CameraText, StepCamera));
            return items;
        }

        public static string ColoursText() => GameSettings.ColourBlindTeams ? "BLUE / AMBER" : "OFF";
        public static void StepColours(int d) => GameSettings.ColourBlindTeams = !GameSettings.ColourBlindTeams;

        MenuItem ResetSettings(RectTransform tab, float y)
        {
            MenuItem reset = MenuUi.Item(tab, "Reset Settings", ContentX, y, _roomy ? 520f : 420f, _roomy ? 84f : 56f, "RESET ALL SETTINGS", MenuItem.Kind.Button, _roomy ? UiScale.TypeHeading : UiScale.TypeBody, true, CMTokens.Display);
            reset.Submitted = () =>
            {
                _qualityPick = null;   // D9: a choice still on its line gives way to the defaults
                GameSettings.ResetAll();
                View.Atmosphere.TimeOfDaySettings.Reset();
                CriticalMass.Runtime.Game.SupportReport.ResetDataFiles();   // DG-64: the data files and the keys together
                RefreshAll();
                SetStatus("Audio, video and game settings are back to their defaults.", false);
            };
            return reset;
        }

        /// <summary>Stepper lines on the Game tab (the three buttons sit under them).</summary>
        // batch 7: 7 lines (colour-blind, subtitles, time of day, camera); the three buttons sit 68 apart so Problem Report
        // ends at y 1000, inside the panel (PanelY 140 + PanelH 870 = 1010).
        const int GameTabLines = 8;

        /// <summary>CAMERA line (feat/follow-camera-1): TOP-DOWN: CREATOR ANGLE / TOP-DOWN: CLASSIC DIAMOND / THIRD PERSON /
        /// FIRST PERSON. F5 in a match cycles TOP-DOWN, THIRD PERSON, FIRST PERSON (the top-down heading is kept).</summary>
        public static string CameraText() => CameraIndex() switch
        {
            3 => "FIRST PERSON",
            2 => "THIRD PERSON",
            1 => "TOP-DOWN: CLASSIC DIAMOND",
            _ => "TOP-DOWN: CREATOR ANGLE",
        };

        static int CameraIndex()
        {
            CriticalMass.Runtime.Camera.CameraView v = GameSettings.CameraView;
            if (v == CriticalMass.Runtime.Camera.CameraView.FirstPerson) return 3;
            if (v == CriticalMass.Runtime.Camera.CameraView.ThirdPerson) return 2;
            return CriticalMass.Runtime.Camera.CameraHeading.ClassicChosen ? 1 : 0;
        }

        public static void StepCamera(int d)
        {
            int n = CriticalMass.Runtime.Camera.FollowCamera.FirstPersonEnabled ? 4 : 3;   // b16: FIRST PERSON hidden while the switch is off
            int i = ((CameraIndex() + (d >= 0 ? 1 : -1)) % n + n) % n;
            GameSettings.CameraView = i == 3 ? CriticalMass.Runtime.Camera.CameraView.FirstPerson
                : i == 2 ? CriticalMass.Runtime.Camera.CameraView.ThirdPerson : CriticalMass.Runtime.Camera.CameraView.TopDown;
            if (i < 2) CriticalMass.Runtime.Camera.CameraHeading.ClassicChosen = i == 1;
        }

        /// <summary>CAMERA FOLLOW line (Video tab): AUTO (default), MANUAL, and each with up and down the other way round. The mouse, the
        /// trackpad and the right stick turn the camera in all four.</summary>
        public static string FollowText() => !GameSettings.CameraManual ? GameSettings.CameraInvertY ? "AUTO, INVERT Y" : "AUTO, BEHIND YOU"
            : GameSettings.CameraInvertY ? "MANUAL, INVERT Y" : "MANUAL, MOUSE OR STICK";

        public static void StepFollow(int d)
        {
            int i = (GameSettings.CameraManual ? 2 : 0) + (GameSettings.CameraInvertY ? 1 : 0);
            i = ((i + (d >= 0 ? 1 : -1)) % 4 + 4) % 4;
            GameSettings.CameraManual = i >= 2;
            GameSettings.CameraInvertY = i % 2 == 1;
        }

        /// <summary>CAMERA SPEED on the demo's Controls tab: the LOOK SENSITIVITY of the Video tab in four words.</summary>
        public static readonly string[] SpeedNames = { "SLOW", "NORMAL", "FAST", "VERY FAST" };
        public static readonly float[] Speeds = { 0.5f, 1f, 1.75f, 2.5f };

        static int SpeedIndex()
        {
            int best = 0;
            for (int i = 1; i < Speeds.Length; i++)
                if (Mathf.Abs(Speeds[i] - GameSettings.CameraSensitivity) < Mathf.Abs(Speeds[best] - GameSettings.CameraSensitivity)) best = i;
            return best;
        }

        public static string SpeedText() => SpeedNames[SpeedIndex()];
        public static void StepSpeed() => GameSettings.CameraSensitivity = Speeds[(SpeedIndex() + 1) % Speeds.Length];

        static string SensText() => GameSettings.CameraSensitivity.ToString("0.00") + "x";
        static void StepSens(int d) => GameSettings.CameraSensitivity = Mathf.Clamp(GameSettings.CameraSensitivity + (d >= 0 ? 0.25f : -0.25f), 0.25f, 3f);
        static string FovText() => GameSettings.CameraFov + " DEGREES";
        static void StepFov(int d) => GameSettings.CameraFov = GameSettings.CameraFov + (d >= 0 ? 1 : -1) * CriticalMass.Runtime.Camera.FollowCamera.FovStep;

        /// <summary>Settings > WATCH INTRO: closes the menu and plays the story intro (on the title, Home or setup; never over a
        /// live match, where the menu says so instead).</summary>
        public void WatchIntro()
        {
            FlowState st = CriticalMass.Runtime.Flow.GameFlow.State;
            if (st == FlowState.Match || st == FlowState.Results)
            {
                SetStatus("The intro can be watched from the title or Home.", false);
                return;
            }
            if (_external)
            {
                ClassSwitch.CloseExternalPicker();
                EndExternal(null);
            }
            if (IsOpen) Resume();
            // Next frame: the settings bridge puts Home back this frame, so the film freezes Home (not an empty screen).
            StartCoroutine(PlayIntroNextFrame());
        }

        static System.Collections.IEnumerator PlayIntroNextFrame()
        {
            yield return null;
            StoryIntro.Play();
        }

        static string ShakeText()
        {
            if (GameSettings.ReduceMotion) return "OFF (REDUCE MOTION)";
            float v = GameSettings.ShakeScale;
            return v <= 0f ? "OFF" : v < 0.75f ? "LIGHT" : "FULL";
        }

        static void StepShake(int d)
        {
            float[] steps = GameSettings.ShakeSteps;
            float v = GameSettings.ShakeScale;
            int at = 0;
            for (int i = 0; i < steps.Length; i++) if (Mathf.Abs(steps[i] - v) < Mathf.Abs(steps[at] - v)) at = i;
            int n = steps.Length;
            GameSettings.ShakeScale = steps[((at + (d < 0 ? -1 : 1)) % n + n) % n];
        }

        /// <summary>The settings tab whose lines are being built now (BuildSettings sets it): ChainInTab leads them to its button.</summary>
        int _chainTab;

        /// <summary>Each settings tab's first chained line: down from the tab's button goes there.</summary>
        MenuItem[] _tabFirst;

        void ChainInTab(List<MenuItem> items)
        {
            bool known = _tabButtons != null && _chainTab >= 0 && _chainTab < _tabButtons.Length;
            ChainLines(items, known ? _tabButtons[_chainTab] : null);
            if (known && items.Count > 0 && _tabFirst != null && _chainTab < _tabFirst.Length && _tabFirst[_chainTab] == null) _tabFirst[_chainTab] = items[0];
        }

        /// <summary>
        /// Pad walk: a tab's lines in a column, up from the first and down from the last to the tab's OWN button (it was always
        /// the CONTROLS button, whose down led into a hidden page and did nothing). Pure; tests.
        /// </summary>
        public static void ChainLines(IList<MenuItem> items, Selectable ownTab)
        {
            for (int i = 0; i < items.Count; i++)
            {
                var n = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i == 0 ? ownTab : items[i - 1],
                    selectOnDown = i + 1 < items.Count ? items[i + 1] : ownTab,
                };
                items[i].navigation = n;
            }
        }

        public void Note(RectTransform tab, int line, string text) => Note(tab, line, text, LineW);

        /// <summary>A note of a given width (batch 8: the WORLD tab's note shares its row with the reset button).</summary>
        public void Note(RectTransform tab, int line, string text, float width) => Note(tab, line, text, width, 36f);

        /// <summary>A note tall enough for a long text (the ACCESS tab's was cut off with an ellipsis on one line).</summary>
        public void Note(RectTransform tab, int line, string text, float width, float height)
        {
            MenuUi.Label(tab, "Note", CMTokens.Ui, UiScale.TypeSmall, CMTokens.WithAlpha(Cream, 0.8f), TextAnchor.MiddleLeft, ContentX + 8f,
                LineY(line) + 10f, width, height, text, 2f);
        }

        public MenuItem Slider(RectTransform tab, int line, string label, Func<float> get, Action<float> set)
        {
            float y = LineY(line), h = TallH;
            MenuItem it = MenuUi.Item(tab, label, ContentX, y, LineW, h, label, MenuItem.Kind.Slider, LineType, false, CMTokens.Display);
            LabelColumn(it);
            VectorShape bar = MenuUi.Shape(it.transform, "Bar", ShapeKind.RoundRect, ColBarX, h * 0.5f - 14f, ColBarW, 28f, MenuLook.Bold ? BoldLook.Gold.Face : CMTokens.Biomass.Color, -1f);
            bar.EmptyColor = MenuLook.Trough;
            bar.RimPx = 0f;
            it.Bar = bar;
            it.Value = MenuUi.Label(it.transform, "Value", CMTokens.Mono, UiScale.TypeBody, MenuItem.IdleText, TextAnchor.MiddleRight, LineW - 20f - ColNumberW, 0f, ColNumberW, h, "", 2f);   // numbers right-aligned in a fixed slot
            Action refresh = () =>
            {
                float v = get();
                bar.Fill01 = v;
                HudText.Set(it.Value, Mathf.RoundToInt(v * 100f) + "%");
            };
            it.Stepped = d =>
            {
                set(Mathf.Clamp01(Mathf.Round((get() + d * 0.05f) * 20f) / 20f));
                refresh();
            };
            it.SetFromPointer = v =>
            {
                set(Mathf.Round(v * 20f) / 20f);
                refresh();
            };
            _refreshers.Add(refresh);
            return it;
        }

        // ---- settings row columns (hud-containment-2), the same in every tab: the label column, the "<" arrow, the value
        // column, the ">" arrow (steppers) or the bar and the number (sliders). The row label used to span the whole row,
        // so a long one ("PLAY INTRO AT LAUNCH") ran under the "<" arrow. Now it lives in its column: it wraps to a
        // second line, shrinks, then ends with an ellipsis (TextFit).
        public const float ColLabelX = 18f, ColLabelW = 386f, ColArrowLX = 420f, ColArrowW = 40f, ColValueX = 460f, ColValueW = 640f,
            ColArrowRX = ColValueX + ColValueW, ColBarX = 440f, ColBarW = 660f, ColNumberW = 140f;

        /// <summary>Puts a row's own label into the label column.</summary>
        static void LabelColumn(MenuItem it)
        {
            if (it == null || it.Label == null) return;
            float x = ColLabelX + (MenuLook.Bold ? 14f : 0f);   // clear of the gold bar of a line that is pointed at
            MenuUi.Place(it.Label.rectTransform, x, 0f, ColLabelX + ColLabelW - x, TallH);
            MenuUi.Fit(it.Label, UiScale.TypeMin);
        }

        public MenuItem Stepper(RectTransform tab, int line, string label, Func<string> text, Action<int> step)
        {
            float y = LineY(line), h = TallH;
            MenuItem it = MenuUi.Item(tab, label, ContentX, y, LineW, h, label, MenuItem.Kind.Stepper, LineType, false, CMTokens.Display);
            LabelColumn(it);
            it.Value = MenuUi.Fit(MenuUi.Label(it.transform, "Value", CMTokens.Ui, LineType, MenuItem.IdleText, TextAnchor.MiddleCenter, ColValueX, 0f, ColValueW, h, "", 2f), UiScale.TypeMin);
            MenuUi.Label(it.transform, "Left", CMTokens.Display, LineType, Brass, TextAnchor.MiddleCenter, ColArrowLX, 0f, ColArrowW, h, "<", 2f);
            MenuUi.Label(it.transform, "Right", CMTokens.Display, LineType, Brass, TextAnchor.MiddleCenter, ColArrowRX, 0f, ColArrowW, h, ">", 2f);
            Action refresh = () => HudText.Set(it.Value, text());
            it.Stepped = d =>
            {
                step(d);
                refresh();
            };
            _refreshers.Add(refresh);
            return it;
        }

        public void RefreshAll()
        {
            for (int i = 0; i < _refreshers.Count; i++) _refreshers[i]();
        }

        static string ResolutionText()
        {
            Vector2Int r = GameSettings.Resolution;
            if (r.x <= 0 || r.y <= 0) r = new Vector2Int(Screen.width, Screen.height);
            return $"{r.x} x {r.y}";
        }

        static void StepResolution(int d)
        {
            List<Vector2Int> opts = GameSettings.ResolutionOptions();
            Vector2Int cur = GameSettings.Resolution;
            if (cur.x <= 0 || cur.y <= 0) cur = new Vector2Int(Screen.width, Screen.height);
            int i = opts.IndexOf(cur);
            if (i < 0) i = opts.Count - 1;
            i = (i + d + opts.Count) % opts.Count;
            GameSettings.Resolution = opts[i];
        }

        /// <summary>"60 FPS", "OFF" (0: the display's rate) or "UNLIMITED" (-1: vsync off).</summary>
        public static string FpsCapText()
        {
            int v = GameSettings.FpsCap;
            return v == 0 ? "OFF" : v == CriticalMass.Runtime.Game.FramePolicy.Unlimited ? "UNLIMITED" : v + " FPS";
        }

        static void StepFpsCap(int d)
        {
            int[] o = GameSettings.FpsCapOptions;
            int i = Array.IndexOf(o, GameSettings.FpsCap);
            if (i < 0) i = 1;
            GameSettings.FpsCap = o[(i + d + o.Length) % o.Length];
        }

        /// <summary>"Automatic (Medium)", or the level the player chose.</summary>
        string QualityText()
        {
            string t = CriticalMass.Runtime.Game.AutoQuality.ChoiceText(_qualityPick ?? GameSettings.Quality, CriticalMass.Runtime.Game.FrameGovernor.AutomaticLevel, QualitySettings.names);
            return DemoBuild.On ? t : t.ToUpperInvariant();
        }

        // ---- D9 (integrator): the picture quality applies when he leaves the line or the page, never while he steps ----
        // One path for every device: the arrows (keys, controller, or a click on them) only move the choice shown on the line; the
        // existing apply (GameSettings.Quality, which hands it to FrameGovernor.ChooseQuality) runs once, when the focus leaves the
        // line, the tab changes or the page closes. A click applying at once would let the mouse rebuild the scenery at every step
        // and show a choice the pad would not have in force yet, so the two paths would disagree.

        /// <summary>The quality shown on its line and not yet in force (null: none).</summary>
        int? _qualityPick;
        MenuItem _qualityItem;

        /// <summary>The quality still being chosen (tests).</summary>
        public int? QualityPick => _qualityPick;

        void StepQuality(int d) => _qualityPick = QualityPickAfter(GameSettings.Quality, _qualityPick, d,
            CriticalMass.Runtime.Game.AutoQuality.ChoiceCount(QualitySettings.names.Length, DemoBuild.On));

        /// <summary>One step from the choice on the line (the one in force when none is pending). Pure; tests.</summary>
        public static int QualityPickAfter(int inForce, int? pick, int d, int count) =>
            CriticalMass.Runtime.Game.AutoQuality.NextChoice(pick ?? inForce, d, count);

        /// <summary>Does a pending choice go in force now: only once the focus is off its line. Pure; tests.</summary>
        public static bool QualityLands(int? pick, bool onItsLine) => pick.HasValue && !onItsLine;

        /// <summary>Hands the pending choice to the existing apply, once (nothing when it is the one in force).</summary>
        void LandQuality()
        {
            if (!_qualityPick.HasValue) return;
            int q = _qualityPick.Value;
            _qualityPick = null;
            if (q != GameSettings.Quality) GameSettings.Quality = q;
        }
    }

    /// <summary>
    /// Attaches the pause menu and the HUD prompt switcher to the game GameBootstrap builds, on boot and after every scene
    /// load, without editing the bootstrap (GameBootstrap.Build is idempotent: it returns the existing game).
    /// </summary>
    public static class MenuInstaller
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Attach(scene);

        /// <summary>Adds PauseMenu and HudPrompts to the game's HumanInputSource object; returns the menu (null: no game).</summary>
        public static PauseMenu Attach(Scene scene)
        {
            GameBootstrap.Build(scene);
            HumanInputSource input = UnityEngine.Object.FindAnyObjectByType<HumanInputSource>();
            if (input == null) return null;
            GameObject go = input.gameObject;
            PauseMenu menu = go.GetComponent<PauseMenu>();
            if (menu == null)
            {
                menu = go.AddComponent<PauseMenu>();
                menu.Input = input;
            }
            if (go.GetComponent<HudPrompts>() == null) go.AddComponent<HudPrompts>();
            return menu;
        }
    }
}
