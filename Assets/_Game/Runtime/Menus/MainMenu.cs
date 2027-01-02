using System.Collections.Generic;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Progression;
using CriticalMass.Sim.Config;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>
    /// HOME, the lobby (FlowState.Menu; the type keeps its DG-01 name so every caller of ShowMenu lands here). Left: the
    /// registry's lines as compact tiles (How to play, Barracks, Controls, Settings, Codex, Credits, Quit and anything a
    /// later item registers; lines with no screen are left out, never shown as coming soon), REMATCH when a match was left
    /// through the pause menu, CHANGE MODE, and the big primary button: PLAY with the selected mode and class (opens the
    /// mode select on it), or PLAY AGAIN with the last mode after a match this session (straight to the ready screen).
    /// Centre: the player's fighter on a diorama with the Kaiju egg (HomeStage), turning to the cursor. Top right: the
    /// player card (name, level and its bar, coins, record), where the last match's rewards land. Bottom: a tip from the
    /// words pack beside the mascot. Keyboard, mouse and controller share one focus; Tab or Y opens the mode select from
    /// anywhere on the screen. Back: the title.
    /// </summary>
    public sealed class MainMenu : FlowScreen
    {
        public const float ColX = 96f, ColW = 540f, RailY = 168f, RailStep = 56f, RailH = 50f;
        public const float RematchY = 628f, ChangeY = 742f, PrimaryY = 830f, PrimaryH = 150f;
        public const float StageX = 680f, StageY = 226f, StageW = 1144f, StageH = 640f;
        public const float CardX = 1300f, CardY = 40f, CardW = 524f, CardH = 170f;
        public const float TipSeconds = 9f, LandSeconds = 1.6f;

        /// <summary>Lines the play flow owns (they live on the mode cards, not on the home rail).</summary>
        public static readonly HashSet<string> PlayFlowIds = new HashSet<string> { OverlayRegistry.PlayNow, OverlayRegistry.Play, OverlayRegistry.Spectate };

        readonly Dictionary<string, MenuItem> _items = new Dictionary<string, MenuItem>();
        readonly List<MenuItem> _order = new List<MenuItem>();
        List<MenuEntry> _entries;
        MenuItem _primary, _change, _rematch, _plate;
        FighterHotspot _fighter;
        ClassId _shownClass = ClassId.Warrior;
        TeamId _shownTeam = TeamId.Azure;
        Text _primarySub, _rematchNote, _className, _name, _level, _xp, _coins, _record, _tip, _land;
        /// <summary>b15 item 4: the card's coin diamond (hidden with the count while coins have no sink).</summary>
        VectorShape _coinIcon;
        VectorShape _xpBar;
        PromptStrip _primaryGlyph, _changeGlyph;
        RawImage _stageImage, _mascot;
        HudIcon _portrait;
        readonly HomeStage _stage = new HomeStage();
        HomeOffer _offer;
        IReadOnlyList<string> _tips;
        int _tipIndex;
        float _tipAt, _landAt = -1f;
        int _tier = 2;
        MatchRewards _landing;
        static int _landedForMatch = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => _landedForMatch = -1;

        /// <summary>The rail's lines, in order (tests).</summary>
        public IReadOnlyList<MenuEntry> Entries => _entries;
        public IReadOnlyList<MenuItem> Items => _order;
        public MenuItem PlayItem => _primary;
        public MenuItem ChangeModeItem => _change;
        public MenuItem RematchItem => _rematch;
        /// <summary>Owner walk 1: the fighter on the diorama (hover, click, Enter or A: the Barracks; drag: turn him).</summary>
        public FighterHotspot FighterItem => _fighter;
        /// <summary>Owner walk 1: the class name plate under the fighter (opens class select).</summary>
        public MenuItem ClassPlateItem => _plate;
        /// <summary>The fighter's facing on the diorama (tests).</summary>
        public float FighterYaw => _stage.Yaw;
        /// <summary>The fighter hotspot's rect in the 1920x1080 space (where the model stands on the stage).</summary>
        public const float FighterX = StageX + 560f, FighterY = StageY + 100f, FighterW = 380f, FighterH = 440f;
        public HomeOffer CurrentOffer => _offer;
        public string PrimarySubText => _primarySub != null ? _primarySub.text : null;
        public bool RewardsLanding => _landAt >= 0f;

        /// <summary>The tile of an entry id ("barracks", "settings", ...); "playnow" and "play" are the primary button.</summary>
        public MenuItem Item(string id)
        {
            EnsureBuilt();
            if (id == OverlayRegistry.PlayNow || id == OverlayRegistry.Play) return _primary;
            return _items.TryGetValue(id, out MenuItem it) ? it : null;
        }

        public void FocusEntry(string id) => Focus(Item(id));

        /// <summary>The demo build's menu: PLAY and the registry's few lines over the diorama. The rest (modes, rematch, player
        /// card, tips, the Barracks and class plate) is built under a hidden parent, so nothing else has to know.</summary>
        bool _demo;
        RectTransform _extras;
        public bool IsDemoMenu => _demo;
        /// <summary>The parent of what the demo menu leaves out (tests); null in a normal build.</summary>
        public RectTransform HiddenExtras => _demo ? _extras : null;
        public const string DemoTagline = "Hold the hill. Raise the Kaiju.";

        protected override string HintKeys => _demo ? "ENTER SELECT" : "ENTER SELECT   ·   C CUSTOMISE   ·   TAB CHANGE MODE   ·   ESC TITLE";
        protected override string HintPad => _demo ? "A SELECT" : "A SELECT   ·   X CUSTOMISE   ·   Y CHANGE MODE   ·   B TITLE";
        protected override float WashAlpha => 0.4f;
        protected override string Backdrop => "bg-main";

        protected override void BuildContent(RectTransform space)
        {
            _demo = DemoBuild.On;
            _extras = space;
            if (_demo)
            {
                _extras = MenuUi.Rt(space, "Not In The Demo");
                MenuUi.Stretch(_extras);
                _extras.gameObject.SetActive(false);
                BuildSignpost(space);
                space = _extras;   // everything below is built as before, out of sight: only the signpost above is shown
            }
            VectorShape band = MenuUi.Shape(space, "Column Band", ShapeKind.RoundRect, ColX - 32f, 140f, ColW + 64f, 870f,
                CMTokens.WithAlpha(Navy, 0.6f), 22f);
            band.OutlinePx = 0f;
            band.RimPx = 0f;
            MenuUi.Fit(MenuUi.Label(space, "Wordmark", CMTokens.Display, UiScale.TypeDisplay, Cream, TextAnchor.MiddleLeft, ColX, 40f, 760f, 64f, "CRITICAL MASS", 4f), 46);
            MenuUi.Label(space, "Tagline", CMTokens.Ui, UiScale.TypeBody, CMTokens.WithAlpha(Cream, 0.85f), TextAnchor.MiddleLeft, ColX, 100f, 760f, 32f,
                "16 v 16. Hold the hill. Turn the Kaiju.", 2f);

            // Rail: the registry's lines that lead somewhere (the play lines live on the mode cards).
            FindEntries();
            // Creator acceptance: an eighth line (CREATOR'S TOUR) tightens the step so the rail still ends above REMATCH.
            float railStep = Mathf.Min(RailStep, (RematchY - 12f - RailY - RailH) / Mathf.Max(1, _entries.Count - 1));
            for (int i = 0; !_demo && i < _entries.Count; i++)
            {
                MenuEntry entry = _entries[i];
                MenuItem it = MenuUi.Item(space, "Entry " + entry.Id, ColX, RailY + i * railStep, ColW * 0.78f, RailH, entry.Label,
                    MenuItem.Kind.Button, UiScale.TypeBody, false, CMTokens.Display);
                it.Body.Radius = 14f;
                it.Body.RimPx = 2f;
                it.Submitted = () => Choose(entry);
                _items[entry.Id] = it;
                _order.Add(it);
            }

            _rematch = MenuUi.Item(_extras, "Rematch", ColX, RematchY, ColW, 56f, "REMATCH   ·   SAME SEED", MenuItem.Kind.Button, UiScale.TypeBody, false,
                CMTokens.Display);
            _rematch.Body.Radius = 14f;
            _rematch.Submitted = () => PlayFlow.Rematch(_offer);
            _rematchNote = MenuUi.Label(_extras, "Rematch Note", CMTokens.Ui, UiScale.TypeMin, CMTokens.WithAlpha(Cream, 0.85f), TextAnchor.MiddleLeft,
                ColX + 4f, RematchY + 60f, ColW, 26f, "The match you left can't be resumed. This replays it from the start.", 2f);

            _change = MenuUi.Item(_extras, "Change Mode", ColX, ChangeY, ColW, 60f, "CHANGE MODE", MenuItem.Kind.Button, UiScale.TypeButton, false, CMTokens.Display);
            _change.Body.Radius = 14f;
            _change.Submitted = OpenModes;
            _changeGlyph = Glyphs(_change.transform, ColW - 150f, 60f, 18);

            if (!_demo) BuildPrimary(space);

            BuildStage(space);
            BuildCard(_extras);
            BuildTip(_extras);
            _land = MenuUi.Label(_extras, "Rewards Landing", CMTokens.Display, UiScale.TypeHeading, Brass, TextAnchor.MiddleCenter, 960f, 520f, 700f, 50f, "", 3f);
            _land.enabled = false;
            Wire();
            DefaultFocus = _primary;
        }

        void FindEntries()
        {
            _entries = new List<MenuEntry>();
            List<MenuEntry> all = OverlayRegistry.MenuEntries();
            for (int i = 0; i < all.Count; i++)
                if (all[i].Available && !PlayFlowIds.Contains(all[i].Id) && !(Sofa.ClosesItsOwnGamesHere && all[i].Id == OverlayRegistry.Quit)) _entries.Add(all[i]);   // a console closes its games itself
        }

        void BuildPrimary(RectTransform space)
        {
            _primary = MenuUi.Item(space, "Play", ColX, PrimaryY, ColW, PrimaryH, "PLAY", MenuItem.Kind.Button, UiScale.TypeTitle, false, CMTokens.Display);
            _primary.Body.Radius = 22f;
            _primary.Body.RimPx = 5f;
            _primary.Body.SetRim(Brass);
            RectTransform pl = _primary.Label.rectTransform;
            MenuUi.Place(pl, 28f, 14f, ColW - 56f, 80f);
            _primarySub = MenuUi.Label(_primary.transform, "Sub", CMTokens.Ui, UiScale.TypeBody, Cream, TextAnchor.MiddleLeft, 30f, 94f, ColW - 60f, 36f, "", 2f);
            _primary.Value = _primarySub;   // recoloured with the focus like the label
            _primary.Submitted = PressPrimary;
            _primaryGlyph = Glyphs(_primary.transform, ColW - 170f, 80f, 20);
        }

        /// <summary>Where one line of the demo menu stands: its button, its words in it and their size.</summary>
        readonly struct Spot
        {
            public readonly float X, Y, W, H, Turn, TextX, TextW;
            public readonly int Size;
            public readonly string Part;

            public Spot(string part, float x, float y, float w, float h, float turn, float textX, float textW, int size)
            {
                Part = part; X = x; Y = y; W = w; H = h; Turn = turn; TextX = textX; TextW = textW; Size = size;
            }
        }

        static readonly float[] SignTurn = { 1f, -0.8f, 0.6f, -1f };

        /// <summary>Line i of the menu, PLAY being line 0. The bold column leans: each line starts a little further left.</summary>
        static Spot At(int i)
        {
            if (!MenuLook.Bold)
            {
                if (i == 0) return new Spot("sign-play", 90f, 490f, 560f, 136f, 1f, 110f, 384f, 122);
                bool odd = i % 2 == 0;
                return new Spot(odd ? "sign-b" : "sign-a", odd ? 156f : 130f, 662f + (i - 1) * 99f, 450f, 78f, SignTurn[(i - 1) % SignTurn.Length], 40f, 356f, 50);
            }
            float h = i == 0 ? 140f : 80f, y = i == 0 ? 470f : 644f + (i - 1) * 99f, x = 112f - (y + h * 0.5f - 478f) * BoldShape.Lean;
            return i == 0 ? new Spot("sign-play", x, y, 590f, h, 0f, 48f, 380f, 122) : new Spot(null, x, y, 470f, h, 0f, 48f, 380f, 56);
        }

        /// <summary>The demo build's menu: the logo over PLAY and one button for each line, and the tagline.</summary>
        void BuildSignpost(RectTransform space)
        {
            bool bold = MenuLook.Bold;
            if (bold) BoldLook.Heroes(space);
            else WoodSprites.Put(space, "Post", "post", 330f, 430f, 74f, 700f);
            var logo = MenuUi.Rt(space, "Logo").gameObject.AddComponent<RawImage>();
            logo.texture = Resources.Load<Texture2D>("UI/Logo/critical-mass-bible-logo@2x");
            logo.enabled = logo.texture != null;
            logo.raycastTarget = false;
            if (bold) MenuUi.Place(logo.rectTransform, 70f, 8f, 572f, 446f);
            else MenuUi.Place(logo.rectTransform, 80f, 10f, 590f, 460f);
            var shade = logo.gameObject.AddComponent<Shadow>();
            shade.effectDistance = new Vector2(6f, -12f);
            shade.effectColor = CMTokens.WithAlpha(MenuLook.Ink, 0.35f);
            if (!bold) WoodSprites.Put(space, "Lashing", "knot-wide", 321f, 459f);

            _primary = Sign(space, "Play", At(0), OverlayRegistry.DemoPlayLabel);
            if (bold)
            {
                VectorShape arrow = MenuUi.Shape(_primary.transform, "Arrow", ShapeKind.TriangleRight, 452f, 30f, 72f, 80f, BoldLook.OnGold);
                arrow.OutlinePx = arrow.RimPx = 0f;
                _primary.Skin.Carry(arrow.rectTransform);
            }
            _primary.Submitted = PressPrimary;

            FindEntries();
            for (int i = 0; i < _entries.Count; i++)
            {
                MenuEntry entry = _entries[i];
                MenuItem it = Sign(space, "Entry " + entry.Id, At(i + 1), entry.Label);
                it.Submitted = () => Choose(entry);
                _items[entry.Id] = it;
                _order.Add(it);
            }

            if (bold)
            {
                BoldLook.Plate(space, "Tagline Bar", BoldLook.Navy, 1116f, 976f, 750f, 76f);
                MenuUi.Label(space, "Tagline", CMTokens.Display, 54, MenuLook.Cream, TextAnchor.MiddleCenter, 1140f, 976f, 696f, 76f, DemoTagline);
                return;
            }
            RectTransform paper = MenuUi.Rt(space, "Tagline Paper");
            MenuUi.Place(paper, 1080f, 974f, 760f, 86f);
            paper.localRotation = Quaternion.Euler(0f, 0f, 0.6f);
            WoodSprites.Put(paper, "Paper", "paper", 0f, 0f, 760f, 86f);
            MenuUi.Label(paper, "Tagline", CMTokens.Display, 51, MenuLook.Dark, TextAnchor.MiddleCenter, 24f, 0f, 712f, 82f, DemoTagline);
        }

        static MenuItem Sign(RectTransform space, string name, Spot at, string words)
        {
            MenuItem it = MenuUi.Item(space, name, at.X, at.Y, at.W, at.H, words, MenuItem.Kind.Button, at.Size, !MenuLook.Bold, CMTokens.Display, at.Part);
            MenuUi.Place(it.Label.rectTransform, at.TextX, 0f, at.TextW, at.H);
            it.transform.localRotation = Quaternion.Euler(0f, 0f, at.Turn);
            return it;
        }

        static PromptStrip Glyphs(Transform parent, float x, float h, int size)
        {
            PromptStrip s = PromptStrip.Make(parent, "Glyphs", 30f, size, Cream);
            RectTransform r = s.Rect;
            MenuUi.Place(r, x, 0f, 150f, h);
            s.Align = TextAnchor.MiddleRight;
            return s;
        }

        void BuildStage(RectTransform space)
        {
            MenuUi.Panel(space, "Stage Frame", StageX, StageY, StageW, StageH);
            _stageImage = MenuUi.Rt(space, "Stage").gameObject.AddComponent<RawImage>();
            _stageImage.raycastTarget = false;
            MenuUi.Place(_stageImage.rectTransform, StageX + 8f, StageY + 8f, StageW - 16f, StageH - 16f);
            _stageImage.enabled = false;
            _portrait = HudIcon.Make(space, "Portrait", StageX + StageW * 0.5f - 200f, StageY + 120f, 340f, 340f);
            _portrait.Image.enabled = false;
            // Owner walk 1: the fighter is a control (hover ring + CUSTOMISE chip; click, Enter or A: the Barracks; drag turns
            // him), and the class plate under him opens class select.
            _fighter = FighterHotspot.Make(_extras, "Fighter", FighterX, FighterY, FighterW, FighterH, FighterY + FighterH - 66f, "CUSTOMISE");
            _fighter.Submitted = () => OpenBarracks(_shownClass);
            _fighter.Dragged = _stage.Drag;
            const float plateW = 620f, plateH = 60f;
            _plate = MenuUi.Item(_extras, "Class Plate", StageX + 24f, StageY + StageH - plateH - 16f, plateW, plateH, "", MenuItem.Kind.Button,
                UiScale.TypeHeading, false, CMTokens.Display);
            _plate.Body.Radius = 14f;
            _plate.Body.RimPx = 2f;
            _className = MenuUi.Fit(_plate.Label, 26);
            MenuUi.Place(_className.rectTransform, 20f, 0f, plateW - 230f, plateH);
            _plate.Value = MenuUi.Label(_plate.transform, "Change", CMTokens.Display, UiScale.TypeSmall, Cream, TextAnchor.MiddleRight, plateW - 210f, 0f, 190f, plateH,
                "CHANGE  >", 2f);   // a-screens: CHANGE CLASS did not fit its 190 px at a readable size; the plate names the class
            _plate.Submitted = OpenClassSelect;
        }

        bool _fighterPlaced;

        /// <summary>Moves the fighter's click target onto the model (stage image rect x the fighter's 0..1 rect, padded).</summary>
        void PlaceFighterHotspot()
        {
            if (!_stage.FighterRect01(out Rect r)) return;
            float ix = StageX + 8f, iy = StageY + 8f, iw = StageW - 16f, ih = StageH - 16f;
            float x = ix + r.xMin * iw - 40f, y = iy + r.yMin * ih - 30f, w = r.width * iw + 80f, h = r.height * ih + 60f;
            // keep it inside the stage and clear of the class plate
            float maxY = StageY + StageH - 92f;
            x = Mathf.Clamp(x, ix, ix + iw - 200f);
            y = Mathf.Max(iy, y);
            h = Mathf.Clamp(maxY - y, 200f, h);
            w = Mathf.Clamp(w, 220f, ix + iw - x);
            RectTransform rt = (RectTransform)_fighter.transform;
            MenuUi.Place(rt, x, y, w, h);
            _fighter.Fit(w, h);
            _fighterPlaced = true;
        }

        /// <summary>The Barracks (the locker: cosmetics, class and loadout) for cls; closing it comes back here.</summary>
        public void OpenBarracks(ClassId cls)
        {
            BarracksMenuScreen.NextClass = cls;
            if (_entries != null && Director != null)
                for (int i = 0; i < _entries.Count; i++)
                    if (_entries[i].Id == OverlayRegistry.Barracks)
                    {
                        Choose(_entries[i]);
                        return;
                    }
            BarracksMenuScreen.NextClass = null;
            Barracks.Show(cls);
        }

        /// <summary>The class plate: class select for the class PLAY starts; confirming keeps it for the next match, back returns.</summary>
        public void OpenClassSelect()
        {
            FlowDirector d = Director;
            if (d == null) return;
            TeamId team = _shownTeam;
            d.HideFlowScreens();
            ClassSelect.SelectedClass = _shownClass;
            ClassSelect.ShowSetup(team, picked =>
            {
                if (MatchSetup.Playable.Contains(picked))
                {
                    SetupPrefs.EnsureLoaded();
                    GameFlow.LastSetup.Class = picked;
                    SetupPrefs.Save(GameFlow.LastSetup);
                    ClassSelect.SelectedClass = picked;
                }
                d.ShowMenu();
            }, () => d.ShowMenu());
        }

        /// <summary>Capture hook: the fighter's hover look on or off (the walk has no real pointer).</summary>
        public void CaptureHoverFighter(bool on)
        {
            MenuItem.PointerNavigated = on;
            if (on) _fighter.Select();
            else Focus(DefaultFocus);
        }

        void BuildCard(RectTransform space)
        {
            MenuUi.Panel(space, "Player Card", CardX, CardY, CardW, CardH);
            _name = MenuUi.Label(space, "Player Name", CMTokens.Display, UiScale.TypeHeading, Cream, TextAnchor.MiddleLeft, CardX + 28f, CardY + 16f, 360f, 42f, "", 3f);
            VectorShape badge = MenuUi.Shape(space, "Level Badge", ShapeKind.Hexagon, CardX + CardW - 98f, CardY + 14f, 76f, 76f, Brass, 8f);
            badge.OutlinePx = 4f;
            badge.RimPx = 0f;
            _level = MenuUi.Label(space, "Level", CMTokens.Display, UiScale.TypeHeading, Navy, TextAnchor.MiddleCenter, CardX + CardW - 98f, CardY + 14f, 76f, 76f, "", 0f);
            _xpBar = MenuUi.Shape(space, "XP Bar", ShapeKind.RoundRect, CardX + 28f, CardY + 68f, 370f, 18f, Brass, 9f);
            _xpBar.SetEmpty(CMTokens.MeterEmpty.Color);
            _xpBar.OutlinePx = 3f;
            _xpBar.RimPx = 0f;
            _xp = MenuUi.Label(space, "XP", CMTokens.Ui, UiScale.TypeSmall, CMTokens.WithAlpha(Cream, 0.9f), TextAnchor.MiddleLeft, CardX + 28f, CardY + 90f, 400f, 26f, "", 2f);
            VectorShape coin = MenuUi.Shape(space, "Coin", ShapeKind.Diamond, CardX + 28f, CardY + 126f, 26f, 26f, Brass, 4f);
            coin.OutlinePx = 3f;
            coin.RimPx = 0f;
            _coinIcon = coin;
            _coins = MenuUi.Fit(MenuUi.Label(space, "Coins", CMTokens.Display, UiScale.TypeButton, Cream, TextAnchor.MiddleLeft, CardX + 64f, CardY + 120f, 200f, 38f, "", 3f), 26);
            _record = MenuUi.Label(space, "Record", CMTokens.Ui, UiScale.TypeSmall, CMTokens.WithAlpha(Cream, 0.9f), TextAnchor.MiddleRight, CardX + 240f, CardY + 120f,
                CardW - 268f, 38f, "", 2f);
        }

        void BuildTip(RectTransform space)
        {
            const float y = StageY + StageH + 20f, h = 94f;
            MenuUi.Panel(space, "Tip Strip", StageX, y, StageW, h);
            _mascot = MenuUi.Rt(space, "Mascot").gameObject.AddComponent<RawImage>();
            _mascot.raycastTarget = false;
            MenuUi.Place(_mascot.rectTransform, StageX + 14f, y + 10f, 74f, 74f);
            _mascot.texture = Resources.Load<Texture2D>(MascotGuide.PortraitResource(MascotReaction.Neutral, 2));
            _mascot.enabled = _mascot.texture != null;
            float tx = _mascot.enabled ? StageX + 104f : StageX + 24f;
            MenuUi.Label(space, "Tip Label", CMTokens.Display, UiScale.TypeSmall, Brass, TextAnchor.MiddleLeft, tx, y + 10f, 400f, 28f,
                MascotGuide.MascotName.ToUpperInvariant() + " SAYS", 2f);
            _tip = MenuUi.Label(space, "Tip", CMTokens.Ui, UiScale.TypeBody, Cream, TextAnchor.UpperLeft, tx, y + 40f, StageX + StageW - tx - 24f, 50f, "", 2f);
            _tip.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        /// <summary>Explicit wrapping up/down through rail, rematch (when offered), change mode and the primary button.</summary>
        void Wire()
        {
            var chain = new List<MenuItem>(_order);
            if (!_demo && _rematch.interactable && _rematch.gameObject.activeSelf) chain.Add(_rematch);
            if (!_demo) chain.Add(_change);
            if (_demo) chain.Insert(0, _primary); else chain.Add(_primary);   // Play stands on top of the demo's column
            ChainVertical(chain, _demo);
            if (_demo) return;   // nothing to the right of the column to reach
            if (!_rematch.gameObject.activeSelf) _rematch.navigation = new Navigation { mode = Navigation.Mode.None };
            // Owner walk 1: right from the column reaches the fighter, down from him the class plate, left goes back.
            for (int i = 0; i < chain.Count; i++)
            {
                Navigation n = chain[i].navigation;
                n.selectOnRight = _fighter;
                chain[i].navigation = n;
            }
            _fighter.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnLeft = _primary, selectOnDown = _plate, selectOnUp = _plate, selectOnRight = _plate,
            };
            _plate.navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit, selectOnLeft = _primary, selectOnUp = _fighter, selectOnDown = _fighter, selectOnRight = _fighter,
            };
        }

        protected override void OnShow()
        {
            _offer = PlayModes.Offer();
            MatchSetupChoice basis = SetupPrefs.EnsureLoaded();
            MatchSetupChoice shown = _demo ? Flow.PlayNow.SandboxChoice() : _offer.PlayAgain ? _offer.Setup : PlayFlow.ChoiceFor(_offer.Mode);

            // Primary button: PLAY / PLAY AGAIN with the mode, size and class it starts.
            HudText.Set(_primary.Label, _demo ? OverlayRegistry.DemoPlayLabel : _offer.PrimaryTitle);
            string mode = shown.Mode == MatchMode.Custom ? "CUSTOM MATCH" : PlayModes.Info(shown.Mode).Title;
            string sub = mode + "   ·   " + PlayModes.SizeLabel(shown.TeamSize) +
                         (shown.Mode == MatchMode.Spectate ? "   ·   WATCHING" : "   ·   " + FlowWords.ClassName(shown.Class));
            if (_offer.NextStep) sub = "NEXT: " + sub;
            if (_primarySub != null) HudText.Set(_primarySub, sub);

            bool rematch = _offer.Rematch;
            _rematch.gameObject.SetActive(rematch);
            _rematchNote.enabled = rematch;
            Wire();

            // Diorama: the class this button plays (the egg always), or the class portrait while that class has no model.
            ClassId cls = shown.Mode == MatchMode.Spectate ? basis.Class : shown.Class;
            TeamId team = shown.Team;
            bool model = !_demo && _stage.Show(cls, team);   // the demo menu is a painting: no 3D stage behind it
            _stageImage.texture = _stage.Texture;
            _stageImage.enabled = _stage.Built && _stage.Texture != null;
            _portrait.Set(UiIcons.Portrait[(int)cls, (int)team], _tier);
            _portrait.Image.enabled = !model;
            if (cls != _shownClass || team != _shownTeam) _fighterPlaced = false;
            _shownClass = cls;
            _shownTeam = team;
            HudText.Set(_className, FlowWords.ClassName(cls) + "   ·   " + (team == TeamId.Azure ? "AZURE" : "CRIMSON"));

            RefreshCard(-1, -1);
            if (_tips == null) _tips = LoreWords.Tips();
            if (_tips != null && _tips.Count > 0)
            {
                _tipIndex = (_tipIndex + 1) % _tips.Count;
                HudText.Set(_tip, _tips[_tipIndex]);
            }
            _tipAt = Time.unscaledTime;
            StartLanding();
        }

        /// <summary>The last match's rewards land on the card once, the first time home shows after that match.</summary>
        void StartLanding()
        {
            _landAt = -1f;
            _land.enabled = false;
            if (_demo) return;   // no player card for them to land on
            MatchRewards r = MatchRewardTracker.Last;
            PlayerProfile p = Profile.Current;
            if (r == null || p == null || !r.Stats.Completed || GameFlow.MatchesStarted == _landedForMatch) return;
            if (r.CoinsAfter != p.Coins || r.SkillPointsAfter != p.SkillPoints || (r.Coins <= 0 && r.SkillPoints <= 0)) return;
            _landedForMatch = GameFlow.MatchesStarted;
            _landing = r;
            _landAt = Time.unscaledTime;
            bool coins = CriticalMass.Runtime.Hud.DeadSystemViews.CoinsShown();   // b15 item 4
            if (!coins && r.SkillPoints <= 0) return;
            HudText.Set(_land, (coins ? "+" + r.Coins + " COINS   ·   " : string.Empty) + "+" + r.SkillPoints + " XP" + (r.LevelsGained > 0 ? "   ·   LEVEL UP" : ""));
            _land.enabled = true;
            RefreshCard(r.CoinsBefore, r.SkillPointsBefore);
        }

        /// <summary>The player card; coins and skill points override the profile's while the rewards land (-1: the profile's).</summary>
        void RefreshCard(int coins, int skillPoints)
        {
            PlayerProfile p = Profile.Current;
            if (p == null) return;
            int c = coins >= 0 ? coins : p.Coins;
            int sp = skillPoints >= 0 ? skillPoints : p.SkillPoints;
            LevelProgress lp = Leveling.Progress(sp);
            HudText.Set(_name, string.IsNullOrEmpty(p.PlayerName) ? PlayerProfile.DefaultName : p.PlayerName.ToUpperInvariant());
            HudText.Set(_level, NumberCache.Int(lp.Level));
            _xpBar.Fill01 = lp.Fraction;
            HudText.Set(_xp, lp.IsMax ? "TOP LEVEL" : NumberCache.Int(lp.Into) + " / " + NumberCache.Int(lp.Needed) + " XP TO LEVEL " + NumberCache.Int(lp.Level + 1));
            HudText.Set(_coins, NumberCache.Int(c));
            bool coinsOn = CriticalMass.Runtime.Hud.DeadSystemViews.CoinsShown();   // b15 item 4: coins have no sink
            if (_coins.gameObject.activeSelf != coinsOn) _coins.gameObject.SetActive(coinsOn);
            if (_coinIcon != null && _coinIcon.gameObject.activeSelf != coinsOn) _coinIcon.gameObject.SetActive(coinsOn);
            HudText.Set(_record, NumberCache.Int(p.MatchesPlayed) + " PLAYED   ·   " + NumberCache.Int(p.Wins) + " WON" +
                (p.PracticeMatches > 0 ? "   ·   " + NumberCache.Int(p.PracticeMatches) + " PRACTICE" : string.Empty));   // b16: practice apart
        }

        protected override void OnScale(float scale)
        {
            int tier = UiIcons.TierFor(scale);
            if (tier == _tier) return;
            _tier = tier;
            if (_portrait != null) _portrait.SetTier(tier);
        }

        /// <summary>polish-audit-1: how long the armed QUIT tile waits for the confirming press.</summary>
        public const float QuitConfirmSeconds = 3f;
        public const string QuitConfirmLabel = "CONFIRM QUIT";
        float _quitArmedAt = float.NegativeInfinity;

        /// <summary>The second press quits only inside the confirm window (pure; tests).</summary>
        public static bool QuitArmed(float armedAt, float now) => now - armedAt >= 0f && now - armedAt <= QuitConfirmSeconds;

        /// <summary>The QUIT tile is armed now (tests).</summary>
        public bool QuitConfirming => QuitArmed(_quitArmedAt, Time.unscaledTime);

        void ArmQuit()
        {
            _quitArmedAt = Time.unscaledTime;
            if (_items.TryGetValue(OverlayRegistry.Quit, out MenuItem it) && it != null && it.Label != null) HudText.Set(it.Label, QuitConfirmLabel);
        }

        void DisarmQuitIfDue()
        {
            if (float.IsNegativeInfinity(_quitArmedAt) || QuitArmed(_quitArmedAt, Time.unscaledTime)) return;
            _quitArmedAt = float.NegativeInfinity;
            if (_items.TryGetValue(OverlayRegistry.Quit, out MenuItem it) && it != null && it.Label != null)
            {
                string label = "QUIT";
                for (int i = 0; _entries != null && i < _entries.Count; i++)
                    if (_entries[i].Id == OverlayRegistry.Quit) label = _entries[i].Label;
                HudText.Set(it.Label, label);
            }
        }

        protected override void Tick()
        {
            float dt = Time.unscaledDeltaTime;
            DisarmQuitIfDue();
            bool pad = ControlBindings.ActiveDevice == ControlDevice.Gamepad;
            if (_demo)
            {
                SilenceGuidedOffer();
                return;   // nothing below is on the demo menu
            }
            _primaryGlyph.SetHint(pad ? "A PLAY" : "ENTER PLAY", pad ? ControlDevice.Gamepad : ControlDevice.KeyboardMouse);
            _changeGlyph.SetHint(pad ? "Y MODES" : "TAB MODES", pad ? ControlDevice.Gamepad : ControlDevice.KeyboardMouse);

            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            if (Time.unscaledTime >= MenuItem.SubmitBlockedUntil &&
                ((k != null && k.tabKey.wasPressedThisFrame) || (g != null && g.buttonNorth.wasPressedThisFrame)))
            {
                OpenModes();
                return;
            }
            // Owner walk 1: C (or X on a controller) opens the Barracks for the fighter on show, from anywhere on Home.
            if (Time.unscaledTime >= MenuItem.SubmitBlockedUntil &&
                ((k != null && k.cKey.wasPressedThisFrame) || (g != null && g.buttonWest.wasPressedThisFrame)))
            {
                OpenBarracks(_shownClass);
                return;
            }

            // The fighter turns to the pointer over the stage, or the right stick.
            Vector2 pointer = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            float px = 0f;
            if (_stageImage != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(_stageImage.rectTransform, pointer,
                    Canvas != null ? Canvas.worldCamera : null, out Vector2 local))
            {
                Rect r = _stageImage.rectTransform.rect;
                px = (local.x - r.center.x) / Mathf.Max(1f, r.width * 0.5f);
            }
            float stick = g != null ? g.rightStick.ReadValue().x : 0f;
            _stage.Tick(dt, pointer, px, stick);
            // Owner walk 1: the class portrait shows only while there is no 3D fighter (it was drawn over the model), and the
            // fighter's click target follows the model on the stage.
            bool hasFighter = _stage.HasFighter && _stage.Texture != null;
            if (_portrait.Image.enabled == hasFighter) _portrait.Image.enabled = !hasFighter;
            if (!_fighterPlaced) PlaceFighterHotspot();

            if (_tips != null && _tips.Count > 1 && Time.unscaledTime - _tipAt >= TipSeconds)
            {
                _tipAt = Time.unscaledTime;
                _tipIndex = (_tipIndex + 1) % _tips.Count;
                HudText.Set(_tip, _tips[_tipIndex]);
            }
            TickLanding();
        }

        void TickLanding()
        {
            if (_landAt < 0f || _landing == null) return;
            float k = Mathf.Clamp01((Time.unscaledTime - _landAt) / LandSeconds);
            float e = 1f - (1f - k) * (1f - k);
            // The chip rises from the stage toward the card and fades as it arrives; the numbers count up under it.
            RectTransform rt = _land.rectTransform;
            Vector2 from = new Vector2(960f + 350f, -545f), to = new Vector2(CardX + CardW * 0.5f, -(CardY + CardH + 20f));
            rt.anchoredPosition = Vector2.Lerp(from, to, e);
            Color c = _land.color;
            c.a = k < 0.8f ? 1f : 1f - (k - 0.8f) / 0.2f;
            _land.color = c;
            int coins = Mathf.RoundToInt(Mathf.Lerp(_landing.CoinsBefore, _landing.CoinsAfter, e));
            int sp = Mathf.RoundToInt(Mathf.Lerp(_landing.SkillPointsBefore, _landing.SkillPointsAfter, e));
            RefreshCard(coins, sp);
            if (k >= 1f)
            {
                _landAt = -1f;
                _land.enabled = false;
                RefreshCard(-1, -1);
            }
        }

        bool _offerSilenced;

        /// <summary>Demo build: the first-launch "guided match?" card never covers the menu. Its component waits a quarter second
        /// after the title goes, so switching it off on this menu's first frame is in time.</summary>
        void SilenceGuidedOffer()
        {
            if (_offerSilenced) return;
            Onboarding.TrialBoot boot = GetComponent<Onboarding.TrialBoot>();
            if (boot == null) return;
            boot.enabled = false;
            _offerSilenced = true;
        }

        void PressPrimary()
        {
            if (_demo)
            {
                Flow.PlayNow.Go();
                return;
            }
            if (_offer.PlayAgain) PlayFlow.Again(_offer);
            else OpenModes();
        }

        void OpenModes() => Director.ShowModes(_offer.Mode);

        public override void Hide()
        {
            base.Hide();
            _stage.SetActive(false);
        }

        void OnDestroy() => _stage.Release();

        void Choose(MenuEntry e)
        {
            switch (e.Id)
            {
                case OverlayRegistry.Codex:
                    if (e.ScreenType == null)
                    {
                        Director.OpenPausePage(Codex.CodexPage.Label, e.Id);
                        return;
                    }
                    break;
                case OverlayRegistry.Controls:
                    Director.OpenSettings(PauseMenu.Tab.Controls, e.Id);
                    return;
                case OverlayRegistry.Intro:
                    // The film freezes this screen while it plays and dissolves back into it at the end.
                    StoryIntro.Play();
                    return;
                case OverlayRegistry.Settings:
                    Director.OpenSettings(PauseMenu.FirstTab, e.Id);
                    return;
                case OverlayRegistry.Quit:
                    // polish-audit-1: one stray Enter or A on QUIT closed the game. The first press arms it (the tile
                    // reads CONFIRM QUIT for QuitConfirmSeconds), the second quits.
                    if (QuitArmed(_quitArmedAt, Time.unscaledTime)) PauseMenu.QuitGame();
                    else ArmQuit();
                    return;
                case OverlayRegistry.HowTo:
                    if (e.ScreenType == null)
                    {
                        if (OverlayRegistry.StartTutorial()) Hide();
                        return;
                    }
                    break;
            }
            Director.OpenRegistered(e);
        }

        /// <summary>The title; the demo build has none, so Back rests on QUIT (which still asks once more).</summary>
        public override void Back()
        {
            if (_demo) FocusEntry(OverlayRegistry.Quit);
            else Director.ShowTitle();
        }
    }
}
