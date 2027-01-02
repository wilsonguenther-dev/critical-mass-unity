using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>Shared canvas setup for the DG-10/13/14 screens: Screen Space - Camera on Camera.main (so the capture
    /// tool's render includes it), Overlay when there is no camera yet; scale min(w/1920, h/1080) like the HUD.</summary>
    public static class MenuCanvas
    {
        public static Canvas Make(Transform parent, string name, int sortingOrder, out RectTransform space)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            Canvas c = go.AddComponent<Canvas>();
            c.sortingOrder = sortingOrder;
            Attach(c);
            go.AddComponent<GraphicRaycaster>();
            var root = (RectTransform)go.transform;
            space = MenuUi.Rt(root, "Space");
            space.anchorMin = space.anchorMax = new Vector2(0.5f, 0.5f);
            space.pivot = new Vector2(0.5f, 0.5f);
            space.sizeDelta = new Vector2(HudLayout.RefW, HudLayout.RefH);
            TvSpace.Add(space);
            return c;
        }

        public static void Attach(Canvas c)
        {
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam != null)
            {
                if (c.renderMode != RenderMode.ScreenSpaceCamera) c.renderMode = RenderMode.ScreenSpaceCamera;
                if (c.worldCamera != cam)
                {
                    c.worldCamera = cam;
                    c.planeDistance = Mathf.Max(0.36f, cam.nearClipPlane * 1.2f);
                }
            }
            else if (c.worldCamera == null && c.renderMode != RenderMode.ScreenSpaceOverlay) c.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        /// <summary>Re-attaches the camera if it changed and applies the HUD scale; returns the scale.</summary>
        public static float UpdateScale(Canvas c)
        {
            if (c == null) return 1f;
            Attach(c);
            UnityEngine.Camera cam = c.renderMode == RenderMode.ScreenSpaceCamera ? c.worldCamera : null;
            float w = cam != null ? cam.pixelWidth : Screen.width, h = cam != null ? cam.pixelHeight : Screen.height;
            if (w < 1 || h < 1) return c.scaleFactor;
            float s = HudLayout.Scale(w, h);
            if (Mathf.Abs(c.scaleFactor - s) > 1e-4f) c.scaleFactor = s;
            return s;
        }

        /// <summary>A full-screen Void Navy wash that also catches clicks.</summary>
        public static Image Wash(Transform canvasRoot, float alpha)
        {
            Image wash = MenuUi.Rt(canvasRoot, "Wash").gameObject.AddComponent<Image>();
            MenuUi.Stretch(wash.rectTransform);
            wash.color = CMTokens.WithAlpha(CMTokens.VoidNavy.Color, alpha);
            wash.raycastTarget = true;
            wash.transform.SetAsFirstSibling();
            return wash;
        }
    }

    /// <summary>
    /// Class select (DG-10). Two modes on one Screen Space - Camera canvas:
    /// <para>Setup (ShowSetup, called by the game flow's match setup): five class tiles across the top, the focused class's
    /// full card (portrait, role, difficulty, bio, three abilities with key glyphs and cooldowns) and a turntable preview
    /// of its model (drag, or the right stick, turns it; it turns by itself when left alone). Enter / A / click on a tile,
    /// or PLAY AS ..., confirms; Escape / B goes back. The choice is kept (SelectedClass, PlayerPrefs cm.class) and passed
    /// to the callback: the flow builds the match with WorldOptions.HumanClass = it. The world is never touched here.</para>
    /// <para>Respawn (automatic): while actor 0 is knocked out (and the match runs, unpaused, no title), a strip of five
    /// compact cards sits under the HUD's respawn countdown; 1-5, click, or the focus plus Enter / A picks. The pick goes
    /// through HumanInputState.QueueClassPick, the one input path the sim already accepts while dead (Respawn.
    /// RequestClassChange); the "respawning as" line reads the sim's PendingClass back, so it shows what the sim holds.</para>
    /// Glyphs follow the device used last and every rebind. View only, no per-frame allocation.
    /// </summary>
    [CriticalMass.Runtime.Flow.GameOverlay(Order = 30, Scope = CriticalMass.Runtime.Flow.OverlayScope.Always)]   // installed once by GameBootstrap through the overlay registry
    public sealed class ClassSelect : MonoBehaviour
    {
        public enum SelectMode { None, Setup, Respawn }

        public const string PrefsKey = "cm.class";
        public const int SetupSorting = 30, RespawnSorting = 15;

        static ClassSelect _instance;

        public static ClassSelect Instance => _instance;
        public static bool IsOpen => _instance != null && _instance.Mode != SelectMode.None;
        /// <summary>b15 view polish (item 4): the full-screen setup picker is open (MenuGate; the respawn strip is HUD).</summary>
        public static bool SetupOpen => _instance != null && _instance.Mode == SelectMode.Setup;

        /// <summary>The class confirmed in setup last (kept between launches); Warrior until one is chosen.</summary>
        public static ClassId SelectedClass
        {
            get
            {
                int v = CmPrefs.GetInt(PrefsKey, 0);
                return v >= 0 && v < ClassIds.All.Count ? ClassIds.All[v] : ClassId.Warrior;
            }
            set
            {
                CmPrefs.SetInt(PrefsKey, (int)value);
                CmPrefs.Save();
            }
        }

        /// <summary>Setup confirmed a class.</summary>
        public static event Action<ClassId> Confirmed;
        /// <summary>A class was queued on the respawn screen (the sim applies it at the respawn).</summary>
        public static event Action<ClassId> RespawnPicked;

        /// <summary>false: the respawn strip never opens by itself (a later screen can take over).</summary>
        public static bool AutoRespawn = true;

        public SelectMode Mode { get; private set; } = SelectMode.None;
        public Canvas Canvas { get; private set; }
        public ClassId Focused { get; private set; } = ClassId.Warrior;
        public TeamId Team { get; private set; } = TeamId.Azure;
        public IReadOnlyList<ClassCard> SetupTiles => _setupTiles;
        public IReadOnlyList<ClassCard> RespawnTiles => _respawnTiles;
        public ClassCard Detail => _detail;
        /// <summary>The demo build's rack, PLAY AS and BACK (tests); null in a normal build.</summary>
        public ClassRack Rack => _rack;
        /// <summary>The demo build's knocked-out board (tests); null in a normal build.</summary>
        public KnockedOutBoard Board => _board;
        public MenuItem ConfirmItem => _confirm;
        public MenuItem BackItem => _back;

        RectTransform _space, _setupPage, _respawnPage;
        Image _wash;
        readonly List<ClassCard> _setupTiles = new List<ClassCard>(5);
        readonly List<ClassCard> _respawnTiles = new List<ClassCard>(5);
        ClassCard _detail;
        MenuItem _confirm;
        MenuItem _howTo;   // b13-v: SEE HOW TO PLAY opens the CHARACTERS screen on the focused class
        const float HowW = 230f;
        MenuItem _back;    // the demo build's BACK button
        RawImage _backdrop;
        ClassRack _rack;
        KnockedOutBoard _board;   // the demo build's knocked-out screen, in place of the strip of cards
        readonly List<ClassTile> _setupNav = new List<ClassTile>(6);
        Text _hint, _respawnLine, _setupTitle;
        RawImage _previewImage;
        Text _previewNote;
        ClassPreview _preview;
        Action<ClassId> _onConfirm;
        Action _onBack;
        float _scale = 1f;
        float _lastDrag = -10f;
        bool _glyphsDirty = true;
        ClassId _shownPending = (ClassId)(-1);
        SimDriverBehaviour _driver;
        HumanInputSource _input;
        int _nextLook;
        string[] _respawnLines, _respawnLinesPad;

        static readonly string[] Hotkeys = { "1", "2", "3", "4", "5", "6" };

        // ---------------------------------------------------------------- static API

        /// <summary>The screen object; created in the active scene when the installer has not made one.</summary>
        public static ClassSelect Ensure()
        {
            if (_instance != null) return _instance;
            _instance = FindAnyObjectByType<ClassSelect>();
            if (_instance == null) _instance = new GameObject("Class Select").AddComponent<ClassSelect>();
            return _instance;
        }

        /// <summary>Opens setup for a team, focused on SelectedClass. onConfirm gets the chosen class; onBack runs on back.</summary>
        public static ClassSelect ShowSetup(TeamId team, Action<ClassId> onConfirm = null, Action onBack = null) =>
            ShowSetup(team, SelectedClass, onConfirm, onBack);

        /// <summary>Opens setup focused on focus, a suggestion only: SelectedClass is left as it is until a class is confirmed
        /// (ConfirmSetup), so backing out changes nothing that is kept.</summary>
        public static ClassSelect ShowSetup(TeamId team, ClassId focus, Action<ClassId> onConfirm, Action onBack)
        {
            ClassSelect s = Ensure();
            // Owner walk 1: the click that opened this screen (a mode card, a double-click) must not also pick a class.
            MenuItem.SubmitBlockedUntil = Mathf.Max(MenuItem.SubmitBlockedUntil, Time.unscaledTime + CriticalMass.Runtime.Flow.FlowScreen.SubmitGuardSeconds);
            s.OpenSetup(team, focus, onConfirm, onBack);
            return s;
        }

        public static void Hide()
        {
            if (_instance != null) _instance.Close();
        }

        // ---------------------------------------------------------------- lifecycle

        void OnEnable()
        {
            if (_instance == null) _instance = this;
            ControlBindings.ActiveDeviceChanged += OnDevice;
            ControlBindings.BindingsChanged += OnBindings;
        }

        void OnDisable()
        {
            ControlBindings.ActiveDeviceChanged -= OnDevice;
            ControlBindings.BindingsChanged -= OnBindings;
        }

        void OnDestroy()
        {
            _preview?.Dispose();
            _preview = null;
            if (_instance == this) _instance = null;
        }

        void OnDevice(ControlDevice d) => _glyphsDirty = true;
        void OnBindings() => _glyphsDirty = true;

        void FindGame()
        {
            if (_input == null) _input = GetComponent<HumanInputSource>();
            if (_driver == null) _driver = GetComponent<SimDriverBehaviour>();
            if ((_input == null || _driver == null) && Time.frameCount >= _nextLook)
            {
                _nextLook = Time.frameCount + 30;
                if (_driver == null) _driver = FindAnyObjectByType<SimDriverBehaviour>();
                if (_input == null && _driver != null) _input = _driver.GetComponent<HumanInputSource>();
            }
        }

        // ---------------------------------------------------------------- build

        static Color Cream => CMTokens.WarmCream.Color;
        static Color Brass => CMTokens.ToolBrass.Color;

        const float TileW = 300f, TileH = 236f, TileGap = 24f, TileY = 140f;
        const float RTileW = 236f, RTileH = 236f, RTileGap = 16f, RTileY = 668f;
        const float DetailX = 162f, DetailY = 400f, DetailW = 1000f, DetailH = 610f;
        const float PrevX = 1186f, PrevY = 400f, PrevW = 572f, PrevH = 520f;

        public void Build()
        {
            if (Canvas != null) return;
            PauseMenu.EnsureEventSystem(transform);
            Canvas = MenuCanvas.Make(transform, "Class Select Canvas", SetupSorting, out _space);
            _wash = MenuCanvas.Wash(Canvas.transform, 0.9f);

            // ---- setup page
            _setupPage = MenuUi.Rt(_space, "Setup Page");
            MenuUi.Stretch(_setupPage);
            if (MenuLook.On)
            {
                using (MenuLook.BeginMenu()) BuildRack();
            }
            else BuildSetup();
            WireSetupNavigation();

            // ---- respawn page (no wash and no backdrop: the match goes on behind it)
            using (MenuLook.Begin()) BuildRespawn();

            _hint = MenuUi.Label(_space, "Hint", CMTokens.Ui, UiScale.TypeSmall, Cream, TextAnchor.MiddleCenter, 260f, 1028f, 1400f, 36f, "", 2f);
            Canvas.enabled = false;
            _setupPage.gameObject.SetActive(false);
            _respawnPage.gameObject.SetActive(false);
        }

        void BuildRespawn()
        {
            _respawnPage = MenuUi.Rt(_space, "Respawn Page");
            MenuUi.Stretch(_respawnPage);
            if (MenuLook.Building)
            {
                _board = new KnockedOutBoard(_respawnPage, PickRespawn);
                WireRow(new List<ClassTile>(_board.Tiles), null);
                return;
            }
            int nR = ClassIds.All.Count;
            float rx0 = (HudLayout.RefW - (nR * RTileW + (nR - 1) * RTileGap)) * 0.5f;
            _respawnLine = MenuUi.Label(_respawnPage, "Next Life", CMTokens.Ui, UiScale.TypeBody, Cream, TextAnchor.MiddleCenter, rx0, RTileY - 46f, nR * RTileW + (nR - 1) * RTileGap, 36f, "", 3f);
            for (int i = 0; i < ClassIds.All.Count; i++)
            {
                ClassId cls = ClassIds.All[i];
                ClassCard t = ClassCard.Build(_respawnPage, ClassCard.Layout.Tile, rx0 + i * (RTileW + RTileGap), RTileY, RTileW, RTileH, "Respawn Tile " + cls);
                t.Tile.Submitted = () => PickRespawn(cls);
                t.SetHotkey(Hotkeys[i]);
                _respawnTiles.Add(t);
            }
            WireRow(_respawnTiles.ConvertAll(t => t.Tile), null);
            _respawnLines = new string[ClassIds.All.Count];
            _respawnLinesPad = new string[ClassIds.All.Count];
            for (int i = 0; i < _respawnLines.Length; i++)
            {
                _respawnLines[i] = RespawnLine(ClassIds.All[i], ControlDevice.KeyboardMouse);
                _respawnLinesPad[i] = RespawnLine(ClassIds.All[i], ControlDevice.Gamepad);
            }
        }

        /// <summary>The demo build's setup page: the rack of six, PLAY AS and BACK.</summary>
        void BuildRack()
        {
            _backdrop = MenuLook.Backdrop(Canvas.transform, "bg-classes");
            _backdrop.transform.SetSiblingIndex(1);   // over the wash, under the page
            _rack = new ClassRack(_setupPage);
            for (int i = 0; i < _rack.Tiles.Count; i++)
            {
                ClassId cls = ClassIds.All[i];
                _rack.Tiles[i].Focused = () => FocusSetup(cls);
                _rack.Tiles[i].Submitted = () => ConfirmSetup(cls);
                _setupNav.Add(_rack.Tiles[i]);
            }
            _setupTitle = MenuLook.Title(_setupPage, "CHOOSE YOUR CLASS", 560f, 22f, 800f, 104f, 74);
            bool bold = MenuLook.Bold;
            _confirm = MenuUi.Item(_setupPage, "Confirm", 600f, bold ? 950f : 962f, 560f, bold ? 96f : 92f, "PLAY AS WARRIOR", MenuItem.Kind.Button, bold ? 66 : 60, true, CMTokens.Display, "gold-m");
            _confirm.Submitted = () => ConfirmSetup(Focused);
            _back = MenuUi.Item(_setupPage, "Back", bold ? 1204f : 1200f, bold ? 960f : 968f, bold ? 240f : 230f, 80f, "BACK", MenuItem.Kind.Button, bold ? 54 : 50, true, CMTokens.Display);
            _back.Submitted = GoBack;
        }

        /// <summary>Back out of setup without a choice: the one path Escape, B and the BACK button share. The plain look (outside
        /// the demo build) draws no BACK button, so BackItem is null there and this is how code and tests go back.</summary>
        public void Back() => GoBack();

        /// <summary>Escape, B and the BACK button: closes without a choice.</summary>
        void GoBack()
        {
            Action back = _onBack;
            Close();
            back?.Invoke();
        }

        void BuildSetup()
        {
            _setupTitle = MenuUi.Fit(MenuUi.Label(_setupPage, "Title", CMTokens.Display, UiScale.TypeTitle, Cream, TextAnchor.MiddleCenter, 360f, 34f, 1200f, 84f, "CHOOSE YOUR CLASS", 4f), 60);
            // Finisher, batch 4: six classes (Healer joined in batch 3) in one row that fits the screen; the row was laid
            // out for five, so the sixth tile ran off the right edge.
            int nTiles = ClassIds.All.Count;
            float tileW = Mathf.Min(TileW, (HudLayout.RefW - 2f * 80f - (nTiles - 1) * TileGap) / nTiles);
            float x0 = (HudLayout.RefW - (nTiles * tileW + (nTiles - 1) * TileGap)) * 0.5f;
            for (int i = 0; i < ClassIds.All.Count; i++)
            {
                ClassId cls = ClassIds.All[i];
                ClassCard t = ClassCard.Build(_setupPage, ClassCard.Layout.Tile, x0 + i * (tileW + TileGap), TileY, tileW, TileH, "Tile " + cls);
                t.Tile.Focused = () => FocusSetup(cls);
                t.Tile.Submitted = () => ConfirmSetup(cls);
                _setupTiles.Add(t);
                _setupNav.Add(t.Tile);
            }
            _detail = ClassCard.Build(_setupPage, ClassCard.Layout.Detail, DetailX, DetailY, DetailW, DetailH, "Detail");
            VectorShape frame = MenuUi.Panel(_setupPage, "Preview Frame", PrevX, PrevY, PrevW, PrevH);
            _previewImage = MenuUi.Rt(frame.transform, "Preview").gameObject.AddComponent<RawImage>();
            MenuUi.Place(_previewImage.rectTransform, 12f, 12f, PrevW - 24f, PrevH - 24f);
            _previewImage.raycastTarget = true;
            _previewImage.gameObject.AddComponent<ClassPreviewDrag>().Owner = this;
            // Owner walk 1: the model on the class card is a control too: drag turns it, a click opens the Barracks for it.
            _previewNote = MenuUi.Label(frame.transform, "Customise Note", CMTokens.Display, UiScale.TypeSmall, Cream, TextAnchor.MiddleCenter,
                12f, PrevH - 52f, PrevW - 24f, 36f, PreviewWords(ControlDevice.KeyboardMouse), 2f);
            _previewNote.raycastTarget = false;
            _previewNote.color = CMTokens.WithAlpha(Cream, 0.7f);
            _confirm = MenuUi.Item(_setupPage, "Confirm", PrevX, PrevY + PrevH + 20f, PrevW - HowW - 12f, 70f, "PLAY AS WARRIOR", MenuItem.Kind.Button, UiScale.TypeHeading, true, CMTokens.Display);
            _howTo = MenuUi.Item(_setupPage, "How To Play", PrevX + PrevW - HowW, PrevY + PrevH + 20f, HowW, 70f, "SEE HOW TO PLAY", MenuItem.Kind.Button, UiScale.TypeLead, true, CMTokens.Display);
            _howTo.Body.Radius = 16f;
            ClassCard.Fit(_howTo.Label, 14);
            _howTo.Submitted = OpenHowTo;
            _confirm.Body.Radius = 16f;
            ClassCard.Fit(_confirm.Label, 18);
            _confirm.Submitted = () => ConfirmSetup(Focused);
        }

        static void WireRow(List<ClassTile> row, Selectable down)
        {
            for (int i = 0; i < row.Count; i++)
            {
                row[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = row[(i + row.Count - 1) % row.Count],
                    selectOnRight = row[(i + 1) % row.Count],
                    selectOnDown = down,
                };
            }
        }

        void WireSetupNavigation()
        {
            WireRow(_setupNav, _confirm);
            UpdateConfirmUp();
        }

        void UpdateConfirmUp()
        {
            _confirm.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = _setupNav[(int)Focused], selectOnRight = _back != null ? _back : _howTo };
            if (_back != null) _back.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = _setupNav[(int)Focused], selectOnLeft = _confirm };
            if (_howTo != null) _howTo.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = _setupNav[(int)Focused], selectOnLeft = _confirm };
        }

        // ---------------------------------------------------------------- open / close

        void OpenSetup(TeamId team, ClassId initial, Action<ClassId> onConfirm, Action onBack)
        {
            Build();
            CloseRespawn(false);
            Mode = SelectMode.Setup;
            Team = team;
            _onConfirm = onConfirm;
            _onBack = onBack;
            Canvas.sortingOrder = SetupSorting;
            Canvas.enabled = true;
            _wash.enabled = _backdrop == null;
            if (_backdrop != null) _backdrop.enabled = true;
            _setupPage.gameObject.SetActive(true);
            _respawnPage.gameObject.SetActive(false);
            _scale = MenuCanvas.UpdateScale(Canvas);
            for (int i = 0; i < _setupTiles.Count; i++) _setupTiles[i].Bind(ClassIds.All[i], team, _scale);
            if (_preview == null && _rack == null) _preview = new ClassPreview();   // the rack is painted: no turning model
            _preview?.SetActive(true);
            _rack?.Dress(team);
            FocusSetup(initial);
            Select(_setupNav[(int)initial]);
            UpdateHint();
        }

        void FocusSetup(ClassId cls)
        {
            Focused = cls;
            if (_detail != null) _detail.Bind(cls, Team, _scale);
            for (int i = 0; i < _setupNav.Count; i++) _setupNav[i].SetPicked(ClassIds.All[i] == cls);
            _rack?.Choose(cls);
            HudText.Set(_confirm.Label, "PLAY AS " + LoreWords.Class(cls).Name.ToUpperInvariant());
            UpdateConfirmUp();
            if (_preview != null)
            {
                _preview.Show(cls, Team);
                _previewImage.texture = _preview.HasModel ? _preview.Texture : UiIcons.Get(UiIcons.Portrait[(int)cls, (int)Team], 4);
                _previewImage.uvRect = new Rect(0f, 0f, 1f, 1f);
                RectTransform pr = _previewImage.rectTransform;
                float side = Mathf.Min(PrevW - 24f, PrevH - 24f);
                pr.sizeDelta = _preview.HasModel ? new Vector2(PrevW - 24f, PrevH - 24f) : new Vector2(side * 0.8f, side * 0.8f);
            }
        }

        /// <summary>Setup: moves the focus (and the detail card and preview) to cls.</summary>
        public void FocusClass(ClassId cls)
        {
            if (Mode != SelectMode.Setup) return;
            Select(_setupNav[(int)cls]);
            FocusSetup(cls);
        }

        /// <summary>Setup: keeps cls as SelectedClass, closes, then calls the callback and Confirmed.</summary>
        public void ConfirmSetup(ClassId cls)
        {
            if (Mode != SelectMode.Setup) return;
            SelectedClass = cls;
            Action<ClassId> cb = _onConfirm;
            Close();
            cb?.Invoke(cls);
            Confirmed?.Invoke(cls);
        }

        void OpenRespawn()
        {
            Build();
            Mode = SelectMode.Respawn;
            World w = _driver.World;
            Team = w.Actors[LocalSeat.Actor].Team;
            Canvas.sortingOrder = RespawnSorting;
            Canvas.enabled = true;
            _wash.enabled = false;
            if (_backdrop != null) _backdrop.enabled = false;
            _setupPage.gameObject.SetActive(false);
            _respawnPage.gameObject.SetActive(true);
            _scale = MenuCanvas.UpdateScale(Canvas);
            for (int i = 0; i < _respawnTiles.Count; i++) _respawnTiles[i].Bind(ClassIds.All[i], Team, _scale);
            _shownPending = (ClassId)(-1);
            ClassId next = NextClass(w);
            _staying = KnockedOutBoard.Standing = KnockedOutBoard.FaceChosen = false;
            // a pause, the controls card or a loading screen closed the page of this same knock-out: it opens again as it was,
            // with the first knock-out's longer reading time and a class he has picked already
            int deaths = w.Actors[LocalSeat.Actor].Deaths;
            if (!SameKnockOut(ReferenceEquals(w, _outIn), deaths, _outDeaths, w.Tick, _outTick))
            {
                _picked = false;
                _mayStay = _board != null && (!ReferenceEquals(w, _outIn) || w.Tick < _outTick);
                _outIn = w;
                _outTick = w.Tick;
                _outDeaths = deaths;
            }
            _board?.Open(w, LocalSeat.Actor);
            ShowPending(next);
            Select(RespawnTile(next));
            UpdateHint();
        }

        // the first knock-out of a match: five seconds are too short to read six classes for the first time
        World _outIn;
        int _outTick, _outDeaths;
        bool _mayStay, _staying, _picked;
        double _stayHp;

        /// <summary>The page opens again for the knock-out it showed last: the same world, no new knock-out since, and no earlier tick
        /// (a match that started again goes back in time). Pure; tests.</summary>
        public static bool SameKnockOut(bool sameWorld, int deaths, int outDeaths, int tick, int outTick) =>
            sameWorld && deaths == outDeaths && tick >= outTick;

        /// <summary>He is back in the match, and the row of classes stays until he picks one or plays on. When he comes back is the match's own business and no later for it.</summary>
        public bool Staying => _staying;

        void StayOrClose()
        {
            World w = _driver != null ? _driver.World : null;
            EventSystem es = EventSystem.current;
            bool plays = w == null || !ReferenceEquals(w, _outIn) || KnockedOutWords.Plays(w.Inputs[LocalSeat.Actor], es != null && es.IsPointerOverGameObject());
            if (!_mayStay || _picked || plays || !RespawnPage()) { CloseRespawn(true); return; }
            if (!_staying) _stayHp = w.Actors[LocalSeat.Actor].Hp;
            if (KnockedOutWords.Trouble(w, LocalSeat.Actor, _stayHp)) { CloseRespawn(true); return; }
            if (_staying) return;
            _staying = true;
            KnockedOutBoard.Standing = true;
            KnockedOutBoard.FaceChosen = false;
            DeselectIfOurs();   // he stands: a controller's A is his jump again, until he turns to the faces with the D-pad
            _board.Stay();
        }

        ClassTile RespawnTile(ClassId c) => _board != null ? _board.Tiles[(int)c] : _respawnTiles[(int)c].Tile;

        void CloseRespawn(bool deselect)
        {
            if (Mode != SelectMode.Respawn) return;
            Mode = SelectMode.None;
            _staying = KnockedOutBoard.Standing = KnockedOutBoard.FaceChosen = false;
            _board?.Close();
            if (deselect) DeselectIfOurs();
            if (_respawnPage != null) _respawnPage.gameObject.SetActive(false);
            if (Canvas != null) Canvas.enabled = false;
        }

        public void Close()
        {
            if (Mode == SelectMode.None) return;
            if (Mode == SelectMode.Respawn)
            {
                CloseRespawn(true);
                return;
            }
            Mode = SelectMode.None;
            DeselectIfOurs();
            _preview?.SetActive(false);
            _setupPage.gameObject.SetActive(false);
            Canvas.enabled = false;
            _onConfirm = null;
            _onBack = null;
        }

        void DeselectIfOurs()
        {
            EventSystem es = EventSystem.current;
            if (es == null || es.currentSelectedGameObject == null || Canvas == null) return;
            if (es.currentSelectedGameObject.transform.IsChildOf(Canvas.transform)) es.SetSelectedGameObject(null);
        }

        static void Select(Selectable s)
        {
            if (s == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(null);
            s.Select();
        }

        // ---------------------------------------------------------------- respawn picks

        static ClassId NextClass(World w) => w.Actors[LocalSeat.Actor].PendingClass ?? w.Actors[LocalSeat.Actor].Cls;

        /// <summary>In a sandbox match 1 to 6 make him that class there and then, down or standing (RosterKeys); so does a click on its face, or a
        /// controller's A. False: this match has no such command, and the pick waits for the next life.</summary>
        public static bool AtOnce(World w, ClassId cls) => DemoHooks.On(w) && Demo.Rows.RosterRows.Play(w, LocalSeat.Actor, cls);

        /// <summary>Respawn: cls at once (AtOnce), else queued for the next life (HumanInputState.QueueClassPick; the sim accepts it while dead).</summary>
        public void PickRespawn(ClassId cls)
        {
            FindGame();
            if (_input == null) return;
            if (AtOnce(_driver.World, cls))
            {
                _picked = true;   // the row goes as soon as he stands
                Spectator.ClassSwitch.Clear();
                SelectedClass = cls;
                if (_staying) CloseRespawn(true);
                RespawnPicked?.Invoke(cls);
                return;
            }
            if (_staying)   // he stands: the rules take a class only from who is knocked out, so it is kept for then, like a pick in the pause menu
            {
                CloseRespawn(true);
                if (!Spectator.ClassSwitch.Request(_driver.World, cls)) return;
                SelectedClass = cls;
                RespawnPicked?.Invoke(cls);
                return;
            }
            _picked = true;
            Spectator.ClassSwitch.Clear();   // this is his last word, not what he kept for now before
            _input.State.QueueClassPick(cls);
            SelectedClass = cls;
            ShowPending(cls);
            if (Mode == SelectMode.Respawn) Select(RespawnTile(cls));
            RespawnPicked?.Invoke(cls);
        }

        void ShowPending(ClassId cls)
        {
            if (_board != null)
            {
                World w = _driver != null ? _driver.World : null;
                _board.Tick(w != null ? w.Actors[LocalSeat.Actor].RespawnIn : 0, cls, View.Demo.KnockOutWatch.Line, DemoPanel.IsOpen);
                return;
            }
            // the line follows the device used last (a controller player is never told to press 1 to 6)
            HudText.Set(_respawnLine, ControlBindings.ActiveDevice == ControlDevice.Gamepad ? _respawnLinesPad[(int)cls] : _respawnLines[(int)cls]);
            if (cls == _shownPending) return;
            _shownPending = cls;
            for (int i = 0; i < _respawnTiles.Count; i++) _respawnTiles[i].Tile.SetPicked(ClassIds.All[i] == cls);
        }

        /// <summary>Sofa: the knocked-out page's NEXT LIFE line for a device (pure; tests).</summary>
        public static string RespawnLine(ClassId cls, ControlDevice d) =>
            "NEXT LIFE: " + LoreWords.Class(cls).Name.ToUpperInvariant() +
            (d == ControlDevice.Gamepad ? "     D-PAD AND A TO SWITCH" : "     1-" + ClassIds.All.Count + " TO SWITCH");

        // ---------------------------------------------------------------- update

        void UpdateHint()
        {
            if (_hint == null) return;
            bool pad = ControlBindings.ActiveDevice == ControlDevice.Gamepad;
            string s;
            if (Mode == SelectMode.Setup) s = pad ? "A CHOOSE   ·   Y HOW TO PLAY   ·   B BACK   ·   R STICK TURNS" : "ENTER OR CLICK TO CHOOSE   ·   H HOW TO PLAY   ·   ESC BACK   ·   DRAG TO TURN";
            else s = pad ? "D-PAD PICKS   ·   A CONFIRMS" : "1-6 OR CLICK TO PICK";
            // mv-6 readability-3 item 4: on the death screen the NEXT LIFE line already says "1-6 TO SWITCH"; this bottom row
            // sat on the view-mode hints and under the slot row, so under the class moves it is not drawn there
            if (Mode != SelectMode.Setup && CriticalMass.Runtime.Hud.Player.WorldWords.MovesCap) s = string.Empty;
            if (_board != null && Mode == SelectMode.Respawn) s = string.Empty;   // the board says which keys
            if (Mode == SelectMode.Setup && _rack != null) s = string.Empty;   // PLAY and BACK are buttons there, and there is no other page
            HudText.Set(_hint, s);
        }

        /// <summary>Who went over the edge is seen falling first: the board waits until he is gone (DemoHooks.Falling).</summary>
        bool RespawnWanted() => RespawnPage() && !_driver.World.Actors[LocalSeat.Actor].Alive && !DemoHooks.Falling(_driver.World, LocalSeat.Actor);

        bool RespawnPage()
        {
            if (!AutoRespawn || _driver == null || _input == null) return false;
            World w = _driver.World;
            if (w == null || w.ActorCount < 1 || w.Match.Phase == MatchPhase.Ended || CriticalMass.Runtime.Flow.GameFlow.State == CriticalMass.Runtime.Flow.FlowState.Results) return false;
            if (_driver.HumanAutopilot || _input.State.Paused || ControlsCardScreen.IsOpen || LoadingScreen.IsOpen) return false;
            return _driver.GetComponent<TitleScreen>() == null;
        }

        void Update()
        {
            FindGame();
            if (Mode != SelectMode.Setup)
            {
                bool want = RespawnWanted();
                if (want && Mode == SelectMode.None) OpenRespawn();
                else if (want && _staying) { CloseRespawn(true); OpenRespawn(); }   // knocked out again while he was reading
                else if (!want && Mode == SelectMode.Respawn) StayOrClose();
            }
            if (Mode == SelectMode.None) return;
            ControlBindings.Sample();
            float s = MenuCanvas.UpdateScale(Canvas);
            if (_glyphsDirty || Mathf.Abs(s - _scale) > 1e-3f)
            {
                _glyphsDirty = false;
                _scale = s;
                RefreshCards();
                UpdateHint();
            }
            if (Mode == SelectMode.Respawn) UpdateRespawn();
            else UpdateSetup();
        }

        void RefreshCards()
        {
            ControlDevice d = ControlBindings.ActiveDevice;
            List<ClassCard> tiles = Mode == SelectMode.Setup ? _setupTiles : _respawnTiles;
            for (int i = 0; i < tiles.Count; i++) tiles[i].Bind(ClassIds.All[i], Team, _scale);
            if (_detail == null) return;
            if (Mode == SelectMode.Setup) _detail.Bind(Focused, Team, _scale);
            else _detail.RefreshGlyphs(d);
        }

        void UpdateRespawn()
        {
            World w = _driver.World;
            ShowPending(NextClass(w));
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) PickRespawn(ClassId.Warrior);
                else if (kb.digit2Key.wasPressedThisFrame) PickRespawn(ClassId.Farmer);
                else if (kb.digit3Key.wasPressedThisFrame) PickRespawn(ClassId.Miner);
                else if (kb.digit4Key.wasPressedThisFrame) PickRespawn(ClassId.Demolitions);
                else if (kb.digit5Key.wasPressedThisFrame) PickRespawn(ClassId.Builder);
                else if (kb.digit6Key.wasPressedThisFrame) PickRespawn(ClassId.Healer);
            }
            // the demo controls lie over this board and a controller is on them: one chosen item, and one place for its A
            if (DemoPanel.PadDrives) { DeselectIfOurs(); return; }
            EventSystem es = EventSystem.current;
            // controls-1: the keyboard gets the focus too (arrows, W A S D, TAB or ENTER), not only a controller.
            if (es != null && es.currentSelectedGameObject == null &&
                (_staying ? ClassSelectNav.Turns() : (Gamepad.current != null && ControlBindings.ActiveDevice == ControlDevice.Gamepad) || ClassSelectNav.Pressed()))
                Select(RespawnTile(NextClass(w)));
            KnockedOutBoard.FaceChosen = _staying && es != null && es.currentSelectedGameObject != null && es.currentSelectedGameObject.transform.IsChildOf(Canvas.transform);
        }

        void UpdateSetup()
        {
            // Owner walk 1: the Barracks opened from the class card own the input until they close (and the closing press
            // must not also close this screen).
            if (CharacterPanel.IsOpen || CharacterPanel.ClosedFrame >= Time.frameCount - 1) return;
            // b13-v: the CHARACTERS screen opened from here owns the input the same way
            if (Characters.CharactersScreen.IsOpenNow || Characters.CharactersScreen.ClosedFrame >= Time.frameCount - 1) return;
            Keyboard kb = Keyboard.current;
            Gamepad gp = Gamepad.current;
            if ((kb != null && kb.hKey.wasPressedThisFrame) || (gp != null && gp.buttonNorth.wasPressedThisFrame))
            {
                OpenHowTo();
                return;
            }
            if ((kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && gp.buttonEast.wasPressedThisFrame))
            {
                GoBack();
                return;
            }
            // Sofa: the Barracks for the class on show, from a controller too (the demo's painted rack has no model to open)
            if (_rack == null && _previewNote != null && gp != null && gp.buttonWest.wasPressedThisFrame)
            {
                OpenBarracks();
                return;
            }
            if (_previewNote != null) HudText.Set(_previewNote, PreviewWords(ControlBindings.ActiveDevice));
            EventSystem es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject == null && (ControlBindings.ActiveDevice == ControlDevice.Gamepad || ClassSelectNav.Pressed())) Select(_setupNav[(int)Focused]);
            float stick = gp != null ? gp.rightStick.ReadValue().x : 0f;
            // controls-1 round 2 (veteran audit): the preview turns from the keyboard too, Q / E for the left hand and
            // , / . for the right (the mouse drags it, a controller uses the right stick).
            bool turnLeft = kb != null && (kb.qKey.isPressed || kb.commaKey.isPressed);
            bool turnRight = kb != null && (kb.eKey.isPressed || kb.periodKey.isPressed);
            float turn = PreviewTurnInput(turnLeft, turnRight, stick);
            if (turn != 0f)
            {
                _lastDrag = Time.unscaledTime;
                _preview?.Turn(turn * PreviewTurnDegreesPerSecond * Time.unscaledDeltaTime);
            }
            _preview?.Tick(Time.unscaledDeltaTime, Time.unscaledTime - _lastDrag > 1.5f);
        }

        public const string PreviewKeys = "DRAG TO TURN   ·   CLICK TO CUSTOMISE", PreviewPad = "R STICK TURNS   ·   X CUSTOMISE";

        /// <summary>Sofa: the note on the turning model for a device (pure; tests). The Barracks it names opens with a click
        /// or with the west button, so it is never reachable only by pointer.</summary>
        public static string PreviewWords(ControlDevice d) => d == ControlDevice.Gamepad ? PreviewPad : PreviewKeys;

        /// <summary>The preview's turn speed at a full push or a held key, degrees per second.</summary>
        public const float PreviewTurnDegreesPerSecond = 180f;

        /// <summary>
        /// The preview turn input, -1..1 (pure): a held key turns at full speed, the stick past its 0.2 dead zone at its
        /// push; keys win over the stick, two opposite keys cancel.
        /// </summary>
        public static float PreviewTurnInput(bool keyLeft, bool keyRight, float stickX)
        {
            if (keyLeft != keyRight) return keyLeft ? -1f : 1f;
            if (keyLeft) return 0f;
            return Mathf.Abs(stickX) > 0.2f ? Mathf.Clamp(stickX, -1f, 1f) : 0f;
        }

        /// <summary>b13-v: "See how to play": the CHARACTERS screen over this one, on the focused class; back returns here.</summary>
        internal void OpenHowTo()
        {
            // Not in the demo: that page teaches another mode's rules (ore, huts, thrown TNT).
            if (_rack != null || Mode != SelectMode.Setup || CharacterPanel.IsOpen || Characters.CharactersScreen.IsOpenNow) return;
            ClassId cls = Focused;
            Characters.CharactersScreen.ShowFor(cls, () => Select(_setupNav[(int)cls]));
        }

        /// <summary>Owner walk 1: a click on the class card's model opens the Barracks for that class over this screen.</summary>
        internal void OpenBarracks()
        {
            if (Mode != SelectMode.Setup || CharacterPanel.IsOpen) return;
            Barracks.Show(Focused);
        }

        /// <summary>The pointer is over the model (the note brightens).</summary>
        internal void HoverPreview(bool on)
        {
            if (_previewNote != null) _previewNote.color = on ? Brass : CMTokens.WithAlpha(Cream, 0.7f);
        }

        /// <summary>Pointer drag on the preview turns the model (degrees per canvas unit 0.45).</summary>
        internal void Drag(float dx)
        {
            _lastDrag = Time.unscaledTime;
            _preview?.Turn(-dx * 0.45f);
        }

        static class ClassSelectNav
        {
            /// <summary>He turns to the faces while he stands in the match: only keys that do nothing else to his fighter.</summary>
            public static bool Turns()
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && (kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame)) return true;
                Gamepad gp = Gamepad.current;
                return gp != null && (gp.dpad.left.wasPressedThisFrame || gp.dpad.right.wasPressedThisFrame);
            }

            public static bool Pressed()
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && (kb.leftArrowKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame || kb.tabKey.wasPressedThisFrame ||
                                   kb.enterKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame ||
                                   kb.aKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) return true;
                Gamepad gp = Gamepad.current;
                return gp != null && (gp.dpad.left.wasPressedThisFrame || gp.dpad.right.wasPressedThisFrame || gp.leftStick.ReadValue().sqrMagnitude > 0.25f);
            }
        }
    }

    /// <summary>Pointer drag on the setup preview turns the model.</summary>
    public sealed class ClassPreviewDrag : MonoBehaviour, IDragHandler, IBeginDragHandler, IEndDragHandler, IPointerClickHandler,
        IPointerEnterHandler, IPointerExitHandler
    {
        public ClassSelect Owner;
        bool _dragging;
        public void OnBeginDrag(PointerEventData e) => _dragging = true;
        public void OnEndDrag(PointerEventData e) => _dragging = false;
        public void OnDrag(PointerEventData e)
        {
            if (Owner != null) Owner.Drag(e.delta.x);
        }

        /// <summary>Owner walk 1: a click (not the end of a drag) opens the Barracks for the class on show.</summary>
        public void OnPointerClick(PointerEventData e)
        {
            if (_dragging || e.button != PointerEventData.InputButton.Left || Owner == null || Time.unscaledTime < MenuItem.SubmitBlockedUntil) return;
            Owner.OpenBarracks();
        }

        public void OnPointerEnter(PointerEventData e)
        {
            UiCursor.Hover(true);
            if (Owner != null) Owner.HoverPreview(true);
        }

        public void OnPointerExit(PointerEventData e)
        {
            UiCursor.Hover(false);
            if (Owner != null) Owner.HoverPreview(false);
        }

        void OnDisable()
        {
            _dragging = false;
            if (UiCursor.Hovering) UiCursor.Reset();
        }
    }

    /// <summary>
    /// The setup turntable: the class's game model (ArtCatalog, team material) in a small rig far from the play area
    /// (layer 30, its own camera rendering into a RenderTexture), idle-animated and turning. One model per class key at
    /// most (cap 5), made once and reused. Classes without a model show their portrait instead (HasModel false).
    /// </summary>
    public sealed class ClassPreview
    {
        public const int Layer = 30;
        public const int TexW = 1120, TexH = 992;
        static readonly Vector3 Origin = new Vector3(5000f, -800f, 5000f);
        const float AutoTurnDegPerSec = 28f;

        GameObject _rig;
        UnityEngine.Camera _cam;
        RenderTexture _rt;
        Transform _pivot;
        readonly Dictionary<string, ModelView> _models = new Dictionary<string, ModelView>();
        ModelView _current;
        float _yaw = -30f;
        double _idleT;

        public Texture Texture => _rt;
        public bool HasModel => _current != null && _rt != null;

        void EnsureRig()
        {
            if (_rig != null) return;
            _rig = new GameObject("Class Preview Rig");
            _rig.transform.position = Origin;
            _pivot = new GameObject("Pivot").transform;
            _pivot.SetParent(_rig.transform, false);
            var camGo = new GameObject("Preview Camera");
            camGo.transform.SetParent(_rig.transform, false);
            _cam = camGo.AddComponent<UnityEngine.Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Color.Lerp(CMTokens.PanelNavy.Color, CMTokens.VoidNavy.Color, 0.35f);
            _cam.cullingMask = 1 << Layer;
            _cam.fieldOfView = 26f;
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = 60f;
            _rt = PagePicture.Make("Class Preview", TexW, TexH, 24, 4);   // null: the camera stays off and the page shows the portrait
            _cam.targetTexture = _rt;
            _cam.enabled = false;
        }

        public void SetActive(bool on)
        {
            if (on) EnsureRig();
            if (_cam != null) _cam.enabled = on && HasModel;
        }

        public void Show(ClassId cls, TeamId team)
        {
            EnsureRig();
            if (_current != null) _current.SetActive(false);
            _current = null;
            string key = ArtMapping.ClassModel(cls);
            ArtCatalog cat = ArtCatalog.Load();
            ArtEntry e = key != null && cat != null ? cat.Find(key) : null;
            if (e != null && ArtMapping.Spec(key) != null)
            {
                if (!_models.TryGetValue(key, out ModelView m) && _models.Count < ClassIds.All.Count)
                {
                    m = new ModelView(e, _pivot, "Preview " + key);
                    foreach (Renderer r in m.Renderers) r.gameObject.layer = Layer;
                    m.Root.layer = Layer;
                    _models[key] = m;
                }
                if (m != null)
                {
                    m.SetMaterial(ArtMaterials.ForTeam(m.Spec, team));
                    m.SetActive(true);
                    _current = m;
                    Frame(m);
                }
            }
            if (_cam != null) _cam.enabled = HasModel;
        }

        /// <summary>Points the camera at the model's bounds, three-quarter from slightly above.</summary>
        void Frame(ModelView m)
        {
            Bounds b = new Bounds(_pivot.position + Vector3.up, Vector3.one);
            bool any = false;
            foreach (Renderer r in m.Renderers)
            {
                if (!any) b = r.bounds;
                else b.Encapsulate(r.bounds);
                any = true;
            }
            float radius = Mathf.Max(0.5f, b.extents.magnitude);
            float dist = radius / Mathf.Sin(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f;
            Vector3 dir = Quaternion.Euler(14f, 180f, 0f) * Vector3.forward;
            _cam.transform.position = b.center - dir * dist;
            _cam.transform.LookAt(b.center);
        }

        public void Turn(float degrees) => _yaw += degrees;

        /// <summary>Idle pose and turn; autoTurn when nobody is turning it.</summary>
        public void Tick(float dt, bool autoTurn)
        {
            if (_current == null) return;
            if (autoTurn) _yaw += AutoTurnDegPerSec * dt;
            _pivot.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            _idleT += dt;
            _current.BeginPose();
            _current.Pose(ArtMapping.Idle, _idleT, 1f, true);
            _current.Evaluate();
        }

        public void Dispose()
        {
            foreach (ModelView m in _models.Values) m.Dispose();
            _models.Clear();
            _current = null;
            if (_rt != null)
            {
                if (_cam != null) _cam.targetTexture = null;
                PagePicture.Drop(_rt);
                _rt = null;
            }
            if (_rig != null) UnityEngine.Object.Destroy(_rig);
            _rig = null;
        }
    }

    /// <summary>Attaches ClassSelect to the game's HumanInputSource object on boot and after every scene load.</summary>
    public static class ClassSelectInstaller
    {
        // Integration batch 2: installed by GameBootstrap through the DG-01 overlay registry ([GameOverlay]); Attach stays for tests.
        public static ClassSelect Attach(Scene scene)
        {
            GameBootstrap.Build(scene);
            HumanInputSource input = UnityEngine.Object.FindAnyObjectByType<HumanInputSource>();
            if (input == null) return null;
            ClassSelect s = input.GetComponent<ClassSelect>();
            if (s == null) s = input.gameObject.AddComponent<ClassSelect>();
            return s;
        }
    }
}
