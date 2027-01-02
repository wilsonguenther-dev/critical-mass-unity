using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Input;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CriticalMass.Runtime.Menu
{
    /// <summary>
    /// DG-30 streamer and accessibility options: hide names, clean HUD (settings only since lane I, 2026-11-22: the H key
    /// is the J K L layout's Interact and hid the whole HUD on a player's first interact), subtitles, UI scale 80 to 130 %, intense
    /// flashing (b15: OFF by default, so at most 3 flashes per second and no full-screen invert unless a player opts in) and
    /// camera shake 0 to 100 (default 0). Stored in PlayerPrefs like
    /// GameSettings, shown as the ACCESS tab of the settings page (PauseMenu.AddTab, registered before the menu builds).
    /// GORE intensity lives on the Game tab and is repeated here (GameSettings.Gore, the same key). View side only: nothing here reaches the sim.
    /// <para>Readers: the HUD scale and the clean HUD are applied here (AccessibilityApplier); names (scoreboard, kill
    /// feed, bot names), subtitles (announcer), flashes and shake are read by the systems that draw them, through the
    /// properties below and FlashLimiter.</para>
    /// </summary>
    public static class SettingsExtras
    {
        public const string HideNamesKey = "cm.access.hideNames";
        public const string CleanHudKey = "cm.access.cleanHud";
        public const string SubtitlesKey = "cm.access.subtitles";
        public const string UiScaleKey = "cm.access.uiScale";
        /// <summary>For a television seen from a sofa (Hud.Style.TvSize). On from the start on a console, off everywhere else.</summary>
        public const string TvSizeKey = "cm.access.tvSize";
        /// <summary>Legacy key of the old opt-in "reduce flashing" switch (no longer read; see IntenseFlashingKey).</summary>
        public const string ReduceFlashingKey = GameSettings.ReduceFlashingKey;
        /// <summary>b15 safe defaults: INTENSE FLASHING, the opt-in (1 on, default 0).</summary>
        public const string IntenseFlashingKey = GameSettings.IntenseFlashingKey;
        public const string ShakeAmountKey = GameSettings.ShakeScaleKey;
        /// <summary>Reduce motion: one key for every reader (StoryIntro, AttractMode, FeelGate, big moments, world reactions).</summary>
        public const string ReduceMotionKey = GameSettings.ReduceMotionKey;
        /// <summary>Batch 12 item P: fog of war on / off (default on; drawn only in the Full profile, never Classic).</summary>
        public const string FogOfWarKey = "cm.access.fogOfWar";

        /// <summary>Lane I (2026-11-22): set once this version has cleared a clean-HUD flag stored by the old H key, so nobody
        /// stays stuck with no HUD (a versioned one-shot migration; the value is the migration version).</summary>
        public const string CleanHudMigrationKey = "cm.access.cleanHudMigrated";
        public const int CleanHudMigrationVersion = 1;

        public static readonly string[] AllKeys = { HideNamesKey, CleanHudKey, SubtitlesKey, UiScaleKey, TvSizeKey, IntenseFlashingKey, ShakeAmountKey, ReduceMotionKey, View.Moments.BigMomentsSettings.ModeKey, FogOfWarKey };

        /// <summary>UI scale choices in percent, screen order.</summary>
        public static readonly int[] UiScaleOptions = { 80, 90, 100, 110, 120, 130 };
        public const int DefaultUiScale = 100;
        /// <summary>The flash ceiling while intense flashing is off (the default).</summary>
        public const int ReducedFlashesPerSecond = 3;
        public const string TabName = "ACCESS";

        /// <summary>Raised after any of these options changes.</summary>
        public static event Action Changed;

        /// <summary>Hide player and bot names wherever the game shows them (default off; on in the demo, whose match screen shows none until asked).</summary>
        public static bool HideNames { get => GetB(HideNamesKey, Demo.DemoBuild.On && Hud.MatchScreenTwo.On); set => SetB(HideNamesKey, value); }
        /// <summary>Hide the match HUD for clean footage (default off; this settings row only, no key in a match).</summary>
        public static bool CleanHud { get => GetB(CleanHudKey, false); set => SetB(CleanHudKey, value); }
        /// <summary>Show subtitles for spoken lines (default on).</summary>
        public static bool Subtitles { get => GetB(SubtitlesKey, true); set => SetB(SubtitlesKey, value); }
        /// <summary>Bigger small words and an empty outer edge, for a television (default off).</summary>
        public static bool TvSize { get => GetB(TvSizeKey, CriticalMass.Runtime.Menu.Sofa.ClosesItsOwnGamesHere); set => SetB(TvSizeKey, value); }
        /// <summary>Full-screen and HUD flashes limited to ReducedFlashesPerSecond, no invert frame (b15: the default; false
        /// only after the player turns INTENSE FLASHING on).</summary>
        public static bool ReduceFlashing { get => GameSettings.ReduceFlashing; set { GameSettings.ReduceFlashing = value; Changed?.Invoke(); } }
        /// <summary>INTENSE FLASHING opted into (default off): flashes above 3 a second and the full-screen invert frame.</summary>
        public static bool IntenseFlashing { get => GameSettings.IntenseFlashing; set { GameSettings.IntenseFlashing = value; Changed?.Invoke(); } }
        /// <summary>Reduce motion (default off): fades instead of slides, a quarter of the world sway, no shake.</summary>
        public static bool ReduceMotion { get => GameSettings.ReduceMotion; set { GameSettings.ReduceMotion = value; Changed?.Invoke(); } }

        /// <summary>Fog of war (default on): outside what your team sees, a haze hides ground detail and enemy fighters, and
        /// the maps grey out. View only (Runtime/View/Fog); the Classic profile, spectators and the results never show it.</summary>
        public static bool FogOfWar { get => GetB(FogOfWarKey, true); set => SetB(FogOfWarKey, value); }

        /// <summary>Flashes allowed per second: 3 by default (WCAG 2.3.1, see View.Moments.FlashSafety); no limit only with
        /// INTENSE FLASHING on.</summary>
        public static int MaxFlashesPerSecond => ReduceFlashing ? ReducedFlashesPerSecond : int.MaxValue;

        /// <summary>HUD scale in percent, one of UiScaleOptions (default 100).</summary>
        public static int UiScalePercent
        {
            get
            {
                int v = CmPrefs.GetInt(UiScaleKey, DefaultUiScale);
                return Array.IndexOf(UiScaleOptions, v) >= 0 ? v : DefaultUiScale;
            }
            set
            {
                CmPrefs.SetInt(UiScaleKey, Array.IndexOf(UiScaleOptions, value) >= 0 ? value : DefaultUiScale);
                Save();
            }
        }

        /// <summary>HUD scale as a multiplier (0.8 .. 1.3).</summary>
        public static float UiScale => UiScalePercent / 100f;

        /// <summary>
        /// Camera shake amount 0..100 (default 0, no shake). Writing it also keeps the older on/off flag
        /// (GameSettings.CameraShake, cm.shake) in step: on when the amount is above 0.
        /// </summary>
        public static int ShakeAmount
        {
            get => Mathf.Clamp(CmPrefs.GetInt(ShakeAmountKey, 0), 0, 100);
            set { GameSettings.ShakeScale = Mathf.Clamp(value, 0, 100) / 100f; Changed?.Invoke(); }   // one writer: GameSettings keeps cm.shake in step
        }

        /// <summary>Camera shake as a 0..1 multiplier for the camera effects.</summary>
        public static float Shake01 => ShakeAmount / 100f;

        /// <summary>Restores every default of this tab (the Game tab's reset covers GameSettings).</summary>
        public static void ResetAll()
        {
            for (int i = 0; i < AllKeys.Length; i++) CmPrefs.DeleteKey(AllKeys[i]);
            AimHelpSettings.ResetAll();
            GameSettings.CameraShake = false;   // also raises GameSettings.Changed, so FeelGate reloads the cleared keys
            Save();
        }

        public static void StepUiScale(int d)
        {
            int i = Array.IndexOf(UiScaleOptions, UiScalePercent);
            if (i < 0) i = Array.IndexOf(UiScaleOptions, DefaultUiScale);
            UiScalePercent = UiScaleOptions[Mathf.Clamp(i + d, 0, UiScaleOptions.Length - 1)];
        }

        static readonly string[] PercentText = { "80%", "90%", "100%", "110%", "120%", "130%" };

        public static string UiScaleText()
        {
            int i = Array.IndexOf(UiScaleOptions, UiScalePercent);
            return i >= 0 ? PercentText[i] : "100%";
        }

        static string OnOff(bool b) => b ? "ON" : "OFF";

        /// <summary>
        /// Lane I: run once per install of this version (BeforeSceneLoad): a CleanHud flag left ON by the old hard-coded H
        /// toggle is cleared, then the migration key is stored, so a player who turns CLEAN HUD on from now on keeps it.
        /// Returns true when it cleared a stored hidden-HUD flag.
        /// </summary>
        public static bool MigrateCleanHudOnce()
        {
            if (CmPrefs.GetInt(CleanHudMigrationKey, 0) >= CleanHudMigrationVersion) return false;
            bool was = CleanHud;
            CmPrefs.DeleteKey(CleanHudKey);
            CmPrefs.SetInt(CleanHudMigrationKey, CleanHudMigrationVersion);
            CmPrefs.Save();
            if (was) Changed?.Invoke();
            return was;
        }

        /// <summary>Lane I: the keys this page still reads straight from the keyboard in a match (none: CLEAN HUD is settings only).</summary>
        public static readonly string[] HardCodedMatchKeys = new string[0];

        static string Aim(AimDevice d) => AimHelpSettings.Label(AimHelpSettings.Get(d));

        /// <summary>The comfort page of TV size: what makes the game easier to see and to bear, the size of the words first.</summary>
        public static List<MenuItem> BuildComfort(PauseMenu menu, RectTransform tab)
        {
            var items = new List<MenuItem>();
            int row = 0;
            items.Add(menu.Stepper(tab, row++, "TV SIZE", () => OnOff(TvSize), d => TvSize = !TvSize));
            items.Add(menu.Stepper(tab, row++, "COLOUR-BLIND TEAMS", PauseMenu.ColoursText, PauseMenu.StepColours));
            items.Add(menu.Stepper(tab, row++, "SUBTITLES", () => OnOff(Subtitles), d => Subtitles = !Subtitles));
            items.Add(menu.Slider(tab, row++, "CAMERA SHAKE", () => Shake01, v => ShakeAmount = Mathf.RoundToInt(v * 100f)));
            items.Add(menu.Stepper(tab, row++, "REDUCE FLASHING", () => OnOff(!IntenseFlashing), d => IntenseFlashing = !IntenseFlashing));
            items.Add(menu.Stepper(tab, row++, "REDUCE MOTION", () => OnOff(ReduceMotion), d => ReduceMotion = !ReduceMotion));
            items.Add(menu.Stepper(tab, row++, "BIG MOMENTS", () => View.Moments.BigMomentsSettings.Label(View.Moments.BigMomentsSettings.Mode),
                d => View.Moments.BigMomentsSettings.Mode = View.Moments.BigMomentsSettings.Step(View.Moments.BigMomentsSettings.Mode, d)));
            items.Add(menu.Stepper(tab, row++, "FIGHTER NAMES", () => OnOff(!HideNames), d => HideNames = !HideNames));
            items.Add(menu.Stepper(tab, row++, "HUD SIZE", UiScaleText, StepUiScale));
            items.Add(menu.Stepper(tab, row++, "AIM HELP: CONTROLLER", () => Aim(AimDevice.Controller), d => AimHelpSettings.Step(AimDevice.Controller, d)));
            items.Add(menu.Stepper(tab, row++, "AIM HELP: MOUSE", () => Aim(AimDevice.Mouse), d => AimHelpSettings.Step(AimDevice.Mouse, d)));
            items.Add(menu.Stepper(tab, row++, "AIM HELP: KEYS ONLY", () => Aim(AimDevice.Keys), d => AimHelpSettings.Step(AimDevice.Keys, d)));
            return items;
        }

        /// <summary>The ACCESS tab (PauseMenu.ExtraTab.Build): its lines, a reset button and a note.</summary>
        public static List<MenuItem> BuildTab(PauseMenu menu, RectTransform tab)
        {
            var items = new List<MenuItem>();
            bool demo = Demo.DemoBuild.On;
            int row = 0;
            items.Add(menu.Stepper(tab, row++, "HIDE NAMES", () => OnOff(HideNames), d => HideNames = !HideNames));
            items.Add(menu.Stepper(tab, row++, "CLEAN HUD", () => OnOff(CleanHud), d => CleanHud = !CleanHud));
            items.Add(menu.Stepper(tab, row++, "SUBTITLES", () => OnOff(Subtitles), d => Subtitles = !Subtitles));
            items.Add(menu.Stepper(tab, row++, "UI SCALE", UiScaleText, StepUiScale));
            items.Add(menu.Stepper(tab, row++, "TV SIZE", () => OnOff(TvSize), d => TvSize = !TvSize));
            // b15 safe defaults: the row names what ON does (more and brighter flashes); OFF is the safe default.
            items.Add(menu.Stepper(tab, row++, "INTENSE FLASHING", () => OnOff(IntenseFlashing), d => IntenseFlashing = !IntenseFlashing));
            items.Add(menu.Stepper(tab, row++, "REDUCE MOTION", () => OnOff(ReduceMotion), d => ReduceMotion = !ReduceMotion));
            items.Add(menu.Slider(tab, row++, "CAMERA SHAKE", () => Shake01, v => ShakeAmount = Mathf.RoundToInt(v * 100f)));
            // Big moments (screen takeovers): full, reduced (corner callouts only), off.
            if (!demo) items.Add(menu.Stepper(tab, row++, "BIG MOMENTS", () => View.Moments.BigMomentsSettings.Label(View.Moments.BigMomentsSettings.Mode),
                d => View.Moments.BigMomentsSettings.Mode = View.Moments.BigMomentsSettings.Step(View.Moments.BigMomentsSettings.Mode, d)));
            // Owner, 2026-11-14: GORE intensity (the Game tab's row, same setting): FULL, REDUCED, OFF (b15: OFF default).
            if (!demo) items.Add(menu.Stepper(tab, row++, "GORE", () => global::CriticalMass.Runtime.View.Effects.GoreGate.Label(GameSettings.Gore), d => GameSettings.Gore = global::CriticalMass.Runtime.View.Effects.GoreGate.Step(GameSettings.Gore, d)));
            // Batch 12 item P: fog of war, ON default (Full profile only; Classic never shows it).
            if (!demo) items.Add(menu.Stepper(tab, row++, "FOG OF WAR", () => OnOff(FogOfWar), d => FogOfWar = !FogOfWar));
            // Lane I (master plan call 8): aim help per device class. Mouse LOW, controller and keys HIGH by default.
            items.Add(menu.Stepper(tab, row++, "AIM HELP: MOUSE", () => Aim(AimDevice.Mouse), d => AimHelpSettings.Step(AimDevice.Mouse, d)));
            items.Add(menu.Stepper(tab, row++, "AIM HELP: CONTROLLER", () => Aim(AimDevice.Controller), d => AimHelpSettings.Step(AimDevice.Controller, d)));
            items.Add(menu.Stepper(tab, row++, "AIM HELP: KEYS ONLY", () => Aim(AimDevice.Keys), d => AimHelpSettings.Step(AimDevice.Keys, d)));
            float y = PauseMenu.LineY(items.Count) + 10f;
            MenuItem reset = MenuUi.Item(tab, "Reset Access", PauseMenu.ContentX, y, 460f, 56f, "RESET THESE OPTIONS",
                MenuItem.Kind.Button, 24, true, CMTokens.Display);
            reset.Submitted = () =>
            {
                ResetAll();
                menu.RefreshAll();
                menu.SetStatus("Streamer and accessibility options are back to their defaults.", false);
            };
            items.Add(reset);
            menu.Note(tab, items.Count, "CLEAN HUD hides the match HUD until you turn it off here. AIM HELP turns your swing toward the enemy in front of you; it never moves the camera. Intense flashing can affect people with photosensitive epilepsy." + (demo ? "" : " GORE is also on the Game tab."), PauseMenu.LineW - 16f, 108f);
            return items;
        }

        // Registered before any scene loads, so the pause menu (built on its Start) already has the tab.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            MigrateCleanHudOnce();
            PauseMenu.AddTab(new PauseMenu.ExtraTab { Name = TabName, Build = BuildTab });
        }

        // Integration batch 2: installed by GameBootstrap through the DG-01 overlay registry ([GameOverlay]); Attach stays for tests.
        /// <summary>Adds the applier to the game object (the one the pause menu lives on); null when there is no game.</summary>
        public static AccessibilityApplier Attach(Scene scene)
        {
            PauseMenu menu = MenuInstaller.Attach(scene);
            if (menu == null) return null;
            AccessibilityApplier a = menu.GetComponent<AccessibilityApplier>();
            return a != null ? a : menu.gameObject.AddComponent<AccessibilityApplier>();
        }

        static bool GetB(string k, bool d) => CmPrefs.GetInt(k, d ? 1 : 0) != 0;

        static void SetB(string k, bool v)
        {
            CmPrefs.SetInt(k, v ? 1 : 0);
            Save();
        }

        static void Save()
        {
            CmPrefs.Save();
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Holds flashes to SettingsExtras.MaxFlashesPerSecond: call TryFlash(now) before starting a flash and skip it on
    /// false. One instance per flashing element; no allocation after construction.
    /// </summary>
    public sealed class FlashLimiter
    {
        readonly float[] _times = new float[SettingsExtras.ReducedFlashesPerSecond];
        int _next;
        int _count;

        /// <summary>True when a flash may start at <paramref name="now"/> (seconds, any monotonic clock); records it.</summary>
        public bool TryFlash(float now) => TryFlash(now, SettingsExtras.ReduceFlashing);

        public bool TryFlash(float now, bool limit)
        {
            if (limit && _count >= _times.Length)
            {
                // The oldest of the last three flashes must be at least one second old.
                float oldest = _times[_next];
                if (now - oldest < 1f) return false;
            }
            _times[_next] = now;
            _next = (_next + 1) % _times.Length;
            if (_count < _times.Length) _count++;
            return true;
        }
    }

    /// <summary>
    /// Applies the options that need no other system's help: the clean HUD (the settings row; lane I removed the H key) hides the match HUD
    /// canvas, and the UI scale scales the four HUD clusters about their screen-corner anchors. Runs after the HUD's own
    /// LateUpdate. It only acts on changes it made, so another screen that hides the HUD (title, menus) is not fought.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    [CriticalMass.Runtime.Flow.GameOverlay(Order = 22, Scope = CriticalMass.Runtime.Flow.OverlayScope.Always)]   // installed once by GameBootstrap through the overlay registry
    public sealed class AccessibilityApplier : MonoBehaviour
    {
        GameHud _hud;
        HumanInputSource _input;
        bool _hiddenByUs;
        float _appliedScale = 1f;

        void LateUpdate()
        {
            if (_hud == null) _hud = GetComponent<GameHud>();
            if (_input == null) _input = GetComponent<HumanInputSource>();
            bool title = GetComponent<TitleScreen>() != null;
            // Lane I (2026-11-22): no key toggles the clean HUD in a match any more (H is the J K L layout's Interact).

            if (_hud == null || _hud.Canvas == null) return;
            if (!title)
            {
                bool clean = SettingsExtras.CleanHud;
                if (clean && _hud.Canvas.enabled)
                {
                    _hud.Canvas.enabled = false;
                    _hiddenByUs = true;
                }
                else if (!clean && _hiddenByUs)
                {
                    _hud.Canvas.enabled = true;
                    _hiddenByUs = false;
                }
            }

            float s = SettingsExtras.UiScale;
            if (Mathf.Abs(s - _appliedScale) > 1e-4f)
            {
                _appliedScale = s;
                RectTransform[] clusters = _hud.Clusters;
                var v = new Vector3(s, s, 1f);
                for (int i = 0; i < clusters.Length; i++) if (clusters[i] != null) clusters[i].localScale = v;
            }
        }

        /// <summary>The HUD scale last applied (tests).</summary>
        public float AppliedScale => _appliedScale;
    }
}
