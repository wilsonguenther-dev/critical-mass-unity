using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Input;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// DG-05, hardened by DG-49 to DG-52, DG-56 and DG-62 (2026-11-12 panel). Installs itself (DontDestroyOnLoad) and only
    /// touches engine settings, never game or Sim state. The pure rules live in FramePolicy (tests).
    /// <para>One owner: this is the ONLY code that writes QualitySettings.vSyncCount, Application.targetFrameRate and
    /// QualitySettings.maxQueuedFrames. GameSettings stores the player's choices and calls Reapply.</para>
    /// <para>Frame cap: cm.fpsCap (30, 60, 120, 0 = display rate; default 60) through vsync when it divides the display,
    /// else a timed cap; menus at 60; on battery menus at 30 and matches at 60 (a match, paused or not, is never held lower); -novsync = vsync off with a 240
    /// target, never unlimited; if the measured rate stays over 1.5x the cap for 2 s, a timed cap takes over.</para>
    /// <para>Background (DG-51): an unfocused window keeps drawing at the normal cap (never below 30) with sound on, so a
    /// streamer who clicks chat never shows a frozen or silent game; "save power in background" (cm.bgThrottle, default
    /// off) brings back 15 fps.</para>
    /// <para>Pixels (DG-50): render scale = min(chosen, sqrt(budget / screen pixels)), budget 2.1 MP (3.7 MP at High and
    /// above), applied to the level's pipeline asset in the player only (the editor never runs this, so project files
    /// never change). Heat: a serious thermal state (macOS pmset, checked every 2 min off the main thread) drops one level.</para>
    /// <para>Displays (DG-52): a change of window size, display count or refresh rate re-reads the display, re-applies the
    /// cap and the pixel budget. Window mode and size changes go through RequestWindow: at least 1 s apart, never
    /// exclusive fullscreen, never larger than the display.</para>
    /// <para>Safe mode (DG-62): SessionKeeper decides (a crash at startup, or two unclean sessions in a row, or -safe);
    /// safe mode selects the Low asset at 0.7 scale; the notice lives in Settings (SafeNotice), not on the title.</para>
    /// <para>Quality: the player's choice, or "Automatic" (AutoQuality, FrameGovernor.Automatic.cs).</para>
    /// Files (DATA = GamePaths.DataDir): machine-profile.json (+ .bak, atomic, versioned); see SessionKeeper for the rest.
    /// </summary>
    public sealed partial class FrameGovernor : MonoBehaviour
    {
        public const string PrefFpsCap = "cm.fpsCap";
        public const string PrefBgThrottle = "cm.bgThrottle";
        public const string PrefVSync = "cm.video.vsync";
        public const string PrefQuality = "cm.video.quality";
        public const int DefaultCap = FramePolicy.DefaultCap;
        public const int MenuCap = FramePolicy.MenuCap;
        public const int BackgroundFps = FramePolicy.SavePowerBackgroundFps;
        public const float LowRenderScale = FramePolicy.LowRenderScale;
        public const float SafeRenderScale = FramePolicy.SafeRenderScale;
        public const int ProfileVersion = 2;
        public const string ProfileFile = "machine-profile.json";
        public const string MarkerFile = SessionKeeper.MarkerFile;
        public const int NoVsyncTarget = FramePolicy.NoVsyncTarget;

        /// <summary>Set by any menu while it is open: the frame cap drops to 60 (MenuCap).</summary>
        public static bool MenuOpen;

        public static bool SafeMode => SessionKeeper.SafeMode;
        public static string SafeReason => SessionKeeper.SafeReason;

        /// <summary>The neutral line the settings page shows when this session started in lighter settings (null otherwise).</summary>
        public static string SafeNotice => SessionKeeper.SafeMode
            ? (SessionKeeper.SafeReason == "-safe" ? "Started with light video settings (-safe)."
                : "This session started with lighter video settings after an unexpected exit. Choose a quality level to change it.")
            : null;

        /// <summary>The online headless peer (batch mode only, where this component never runs its own loop) asks here
        /// for short frames, so this file stays the one writer of targetFrameRate (integration batch 10).</summary>
        public static void SetHeadlessPeerFrameRate(int fps) { if (Application.isBatchMode) Application.targetFrameRate = fps; }

        public static int AppliedVSync { get; private set; }
        public static int AppliedTarget { get; private set; }
        public static int AppliedCap { get; private set; }
        public static float AppliedRenderScale { get; private set; } = 1f;
        /// <summary>perf/fullscreen-cost-1: the dynamic render scale in force (1 = none); the applied scale is the smaller of
        /// this and the chosen scale. -noDynamicScale turns it off (old behaviour, for back-to-back comparisons).</summary>
        public static float AppliedDynamicScale { get; private set; } = 1f;
        public static int DynamicChanges { get; private set; }
        public const string NoDynamicScaleFlag = "-noDynamicScale";
        public static int AppliedQueuedFrames { get; private set; }
        /// <summary>true while the title screen is up (read by SimDriverBehaviour's backdrop throttle).</summary>
        public static bool TitleUp { get; private set; }
        /// <summary>perf-60hz-32p: the title is up and idle (no story film, no attract tour over it): the backdrop's LOD1,
        /// half-rate poses and the 20 fps title cap apply.</summary>
        public static bool IdleTitle { get; private set; }

        /// <summary>The quality the run asked for (-quality or the stored choice); the perf gate compares it with the real one.</summary>
        public static string RequestedQuality { get; private set; } = "";

        static GameObject _host;
        static bool _reapply;
        static readonly ToggleDebouncer WindowDebounce = new ToggleDebouncer();
        static (int w, int h, FullScreenMode mode)? _pendingWindow;
        static string _notice;
        static float _noticeUntil;

        /// <summary>The settings page saved a frame setting: re-read them on the next frame.</summary>
        public static void Reapply() => _reapply = true;

        static int _forceLevel = -1;

        /// <summary>perf-smooth-1 measurement only (autoplay -autoplayPacing): null or "rule" = the frame cap rule; "display" =
        /// vsync every refresh, no cap; "timed60" = vsync off, a timed 60.</summary>
        public static string PacingOverride;

        /// <summary>perf-60hz-32p: why the frame pacing in force was chosen (perf report "pacing_reason", Player.log).</summary>
        public static string PacingReason { get; private set; }

        /// <summary>perf-smooth-1 (autoplay -autoplayQualities): run the next match at this level, as -quality NAME would.</summary>
        public static void ForceRunQuality(string name)
        {
            int l = QualityArg(new[] { "-quality", name }, QualitySettings.names);
            if (l < 0) return;
            _forceLevel = l;
            _reapply = true;
            if (l != QualitySettings.GetQualityLevel()) QualitySettings.SetQualityLevel(l, true);
            RenderTier.Set(l);   // now, so the next scene's world builds at this tier
        }

        /// <summary>A short line at the top of the screen for a few seconds ("Settings could not be saved").</summary>
        public static void ShowNotice(string text, float seconds = 6f)
        {
            _notice = text;
            _noticeUntil = Time.realtimeSinceStartup + seconds;
        }

        /// <summary>
        /// DG-52: change the window. Exclusive fullscreen becomes borderless; the size is clamped to the display; changes
        /// closer than 1 s apart are held and the newest runs when the gap has passed. Player builds only.
        /// </summary>
        public static void RequestWindow(int w, int h, FullScreenMode mode)
        {
            if (Application.isEditor || Application.isBatchMode) return;
            if (mode == FullScreenMode.ExclusiveFullScreen || mode == FullScreenMode.MaximizedWindow) mode = FullScreenMode.FullScreenWindow;
            (w, h) = FramePolicy.ClampToNative(w, h, Display.main.systemWidth, Display.main.systemHeight);
            _pendingWindow = (w, h, mode);
        }

        string _dataDir;
        bool _focused = true, _title, _inputPaused, _onBattery;
        float _checkAge = 10f;
        int _prefCap = DefaultCap, _prefBg, _prefVSync = 1, _baseLevel = -1, _seenW, _seenH, _seenDisplays;
        double _seenHz;
        float _chosenScale = 1f;
        // perf/fullscreen-cost-1: dynamic render scale state (no allocation per frame).
        float _dynScale = 1f;
        double _dynWindow, _dynSinceChange = 100.0, _dynCalm, _dynSinceUp = 1000.0, _dynRecover = FramePolicy.DynamicRecoverSeconds, _dynGpuSum, _dynGpuMissSum;
        int _dynFrames, _dynMisses, _dynGpuN, _dynGpuMissN;
        int _dynOff = -1;
        float _titleUpFor;
        int _argCap = -1;   // -fpsCap N (measurement runs: the floor profile uses 30); -1 = none
        readonly TimedCapGuard _guard = new TimedCapGuard();
        HumanInputSource _input;
        FrameGovernorGui _gui;
        Thread _thermalThread;
        volatile int _thermal;
        volatile bool _stopThermal;
        int _rateChecks;
        readonly SlowCheck _slow = new SlowCheck();
        bool _thermalDropped;
        float _coolSince;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            Application.runInBackground = true;   // DG-51; ProjectSetup sets the same
            if (_host != null) return;
            _host = new GameObject("CriticalMass FrameGovernor");
            DontDestroyOnLoad(_host);
            _host.AddComponent<FrameGovernor>();
        }

        // ── pure parts kept for DG-05 callers and tests (FramePolicy holds the rules) ──

        public static (int vSync, int target) FrameSettings(int cap, double refreshHz) => FramePolicy.FrameSettings(cap, refreshHz);
        public static int SanitiseCap(int v) => FramePolicy.SanitiseCap(v);
        public static int EffectiveCap(int prefCap, bool menuLike) => FramePolicy.EffectiveCap(prefCap, menuLike);
        public static bool IsIntegrated(string gpuName, int gpuMemoryMb) => FramePolicy.IsIntegrated(gpuName, gpuMemoryMb);
        public static (int level, float scale, string reason) PickQuality(string gpuName, int gpuMemoryMb, int systemMemoryMb, int levelCount, int defaultLevel) =>
            FramePolicy.PickQuality(gpuName, gpuMemoryMb, systemMemoryMb, levelCount, defaultLevel);
        public static (int w, int h) ClampToNative(int w, int h, int nativeW, int nativeH) => FramePolicy.ClampToNative(w, h, nativeW, nativeH);

        /// <summary>The level asked for by -quality NAME|INDEX, or -1 (pure; tests).</summary>
        public static int QualityArg(string[] args, string[] names)
        {
            if (args == null || names == null) return -1;
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (!string.Equals(args[i], "-quality", StringComparison.OrdinalIgnoreCase)) continue;
                string v = args[i + 1];
                if (int.TryParse(v, out int n)) return n >= 0 && n < names.Length ? n : -1;
                for (int k = 0; k < names.Length; k++)
                    if (string.Equals(names[k], v, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(names[k].Replace(" ", ""), v, StringComparison.OrdinalIgnoreCase)) return k;
            }
            return -1;
        }

        // ── lifecycle ──

        void Awake()
        {
            _gui = gameObject.AddComponent<FrameGovernorGui>();
            _gui.enabled = false;
            if (Application.isEditor)
            {
                enabled = false;   // frame caps, settings and files belong to players; the editor and its tests keep their own
                return;
            }
            SessionKeeper.EnsureStarted();
            if (SessionKeeper.SecondInstance)
            {
                enabled = false;
                Application.Quit(0);
                return;
            }
            _me = this;
            _pretendHot = GamePaths.HasFlag(PretendHotFlag);
            _dataDir = GamePaths.DataDir;
            if (SessionKeeper.ToolRun) return;
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (string.Equals(args[i], "-fpsCap", StringComparison.OrdinalIgnoreCase) && int.TryParse(args[i + 1], out int c))
                    _argCap = SanitiseCap(c);
            ApplyQuality();
            ClampWindow();
            ReadDisplay();
            StartThermal();
            Debug.Log($"[CM.Governor] quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} requested={RequestedQuality} " +
                      $"renderScale={AppliedRenderScale:0.##} safe={SafeMode}{(SafeMode ? " (" + SafeReason + ")" : "")} " +
                      $"gpu=\"{SystemInfo.graphicsDeviceName}\" api={SystemInfo.graphicsDeviceType} vram={SystemInfo.graphicsMemorySize}MB " +
                      $"ram={SystemInfo.systemMemorySize}MB refresh={Screen.currentResolution.refreshRateRatio.value:0.#}Hz " +
                      $"screen={Screen.width}x{Screen.height} mode={Screen.fullScreenMode} displays={Display.displays.Length} data={_dataDir}");
        }

        void OnDestroy()
        {
            _stopThermal = true;
            PowerWatch.Stop();
        }

        static UniversalRenderPipelineAsset CurrentAsset() =>
            QualitySettings.renderPipeline as UniversalRenderPipelineAsset ?? GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;

        void ApplyQuality()
        {
            string[] names = QualitySettings.names;
            int level;
            float scale;
            if (SafeMode)
            {
                level = Math.Min(FramePolicy.LevelLow, names.Length - 1);
                scale = SafeRenderScale;
                _choice = GamePaths.Isolated ? -1 : CmPrefs.GetInt(PrefQuality, -1);   // only a new choice ends the light settings
                RequestedQuality = names[level];
            }
            else
            {
                LoadAutomatic();
                // The player's own choice wins, except in an isolated measurement run (-dataDir): the owner's choice must not leak in.
                int chosen = GamePaths.Isolated ? -1 : CmPrefs.GetInt(PrefQuality, -1);
                _choice = chosen >= 0 && chosen < names.Length ? chosen : -1;
                level = _choice >= 0 ? _choice : AutoQuality.LevelOf(_auto.Step);
                _dots = _choice >= 0 ? AutoQuality.DotsForLevel(_choice) : AutoQuality.DotsOf(_auto.Step);
                _appliedStep = _auto.Step;
                scale = 0f;
                int arg = QualityArg(Environment.GetCommandLineArgs(), names);
                if (arg >= 0)
                {
                    level = arg;
                    scale = level <= FramePolicy.LevelLow ? LowRenderScale : 1f;
                    _fixedByRun = true;
                }
                level = Mathf.Clamp(level, 0, names.Length - 1);
                RequestedQuality = names[level];
                if (Automatic) LogAutomatic("at start");
            }
            _baseLevel = level;
            _fixedScale = scale;
            SetLevel(level);
        }

        /// <summary>
        /// Puts a quality level in force. a1-calm-drop: what costs no rebuild applies at once (the Unity quality level, with its
        /// shadows and pipeline asset; the render scale, whose pixel budget and floor follow the level; the frames queued). The tier
        /// (RenderTier), which rebuilds the scenery, follows at once too unless mayWait: then, while he stands in a fight, it waits
        /// for a quiet moment (TierWait; LandTier). player: his own choice on a settings page, never held: the line that says so
        /// goes up first, and the whole change (the quality level's own expensive changes and the rebuild) is made one frame later,
        /// so the line is on the screen before the frame that stands still.
        /// </summary>
        void SetLevel(int level, bool mayWait = false, bool player = false)
        {
            level = Mathf.Clamp(level, 0, QualitySettings.names.Length - 1);
            if (player && !_playerNow && (level != QualitySettings.GetQualityLevel() || level != RenderTier.Level))
            {
                _playerLevel = level;
                _playerAt = Time.frameCount + 1;
                _qualityUntil = Time.realtimeSinceStartup + QualityNotice.Seconds;
                _qualityPage = PageNow();
                return;
            }
            if (level != QualitySettings.GetQualityLevel()) QualitySettings.SetQualityLevel(level, true);
            QuietMoment now = mayWait ? QuietNow() : QuietMoment.None;
            int tier = _tierWait.Ask(level, RenderTier.Level, now, player || !mayWait);
            if (tier >= 0)
                RenderTier.Set(tier, player ? "the player's own choice" : mayWait ? "the automatic drop" : "the start, a new match or the loading card",
                    player ? "at once, with the line on the screen" : mayWait ? TierWait.Words(now) : "at once");
            else if (_tierWait.Owed >= 0)
                Debug.Log($"[CM.Quality] {QualitySettings.names[level]} at once (render scale, shadows); the scenery's level waits for a quiet moment, not in the fight (owed: {_tierWait.Merged})");
            ApplyPixels();
            int queued = FramePolicy.MaxQueuedFrames(level, SafeMode);
            if (QualitySettings.maxQueuedFrames != queued) QualitySettings.maxQueuedFrames = queued;
            AppliedQueuedFrames = queued;
            if (SafeMode && CurrentAsset() is UniversalRenderPipelineAsset a) a.shadowDistance = Mathf.Min(a.shadowDistance, 40f);
            _guard.Reset();
        }

        /// <summary>
        /// perf/fullscreen-cost-1: measures the match frames (missed display intervals, GPU share from the frame timings
        /// SessionKeeper already captures) over 2 s windows and steps the dynamic scale with FramePolicy.NextDynamicScale.
        /// Matches only (not the title, menus, pause, loading or an unfocused window); a change re-applies the pixels once.
        /// </summary>
        void TickDynamicScale(float dt)
        {
            if (_dynOff < 0)
            {
                _dynOff = 0;
                foreach (string a in Environment.GetCommandLineArgs())
                    if (string.Equals(a, NoDynamicScaleFlag, StringComparison.OrdinalIgnoreCase)) _dynOff = 1;
            }
            int level = QualitySettings.GetQualityLevel();
            bool active = _dynOff == 0 && !SafeMode && level < FramePolicy.LevelHigh && SessionKeeper.Phase == "match" &&
                          !_title && !_inputPaused && !MenuOpen && !Menus.LoadingScreen.IsOpen && !FirstRunWarm.Running;   // first-run-warm-2: warm-up frames never move the render scale
            if (!active || dt <= 0f || dt > 0.25f)
            {
                // A hitch (over 250 ms) is not a pixel problem; anything off-match starts a fresh window.
                _dynWindow = 0; _dynFrames = _dynMisses = _dynGpuN = _dynGpuMissN = 0; _dynGpuSum = _dynGpuMissSum = 0;
                return;
            }
            double hz = _seenHz > 20 ? _seenHz : 60.0;
            double interval = AppliedVSync > 0 ? AppliedVSync / hz : AppliedTarget > 0 ? 1.0 / AppliedTarget : 1.0 / hz;
            bool missed = dt > interval * FramePolicy.DynamicMissFactor;
            float gpu = SessionKeeper.GpuFrameMs;
            _dynFrames++;
            if (missed) _dynMisses++;
            if (gpu > 0f)
            {
                _dynGpuSum += gpu; _dynGpuN++;
                if (missed) { _dynGpuMissSum += gpu; _dynGpuMissN++; }
            }
            _dynWindow += dt;
            if (_dynWindow < FramePolicy.DynamicWindowSeconds) return;

            double budgetMs = interval * 1000.0;
            double missShare = _dynFrames > 0 ? (double)_dynMisses / _dynFrames : 0;
            double gpuShare = _dynGpuMissN > 0 ? _dynGpuMissSum / _dynGpuMissN / budgetMs : _dynGpuN > 0 ? _dynGpuSum / _dynGpuN / budgetMs : 0;
            _dynCalm = _dynMisses == 0 ? _dynCalm + _dynWindow : 0;
            _dynSinceChange += _dynWindow;
            _dynSinceUp += _dynWindow;
            float floor = FramePolicy.DynamicFloor(level), ceiling = Mathf.Min(1f, _chosenScale);
            float now = Mathf.Clamp(_dynScale, Mathf.Min(floor, ceiling), ceiling);
            float next = FramePolicy.NextDynamicScale(now, floor, ceiling, missShare, gpuShare, _dynSinceChange, _dynCalm, _dynRecover);
            if (Mathf.Abs(next - now) > 0.001f)
            {
                if (next < now) _dynRecover = FramePolicy.NextRecoverSeconds(_dynRecover, _dynSinceUp);
                else { _dynSinceUp = 0; _dynCalm = 0; }
                Debug.Log($"[CM.Governor] dynamic scale {now:0.00} -> {next:0.00} (missed {missShare * 100:0.0}%, gpu {gpuShare * 100:0}% of {budgetMs:0.0} ms, next recover {_dynRecover:0} s)");
                _dynScale = next >= ceiling - 0.001f ? 1f : next;
                _dynSinceChange = 0;
                DynamicChanges++;
                ApplyPixels();
            }
            _dynWindow = 0; _dynFrames = _dynMisses = _dynGpuN = _dynGpuMissN = 0; _dynGpuSum = _dynGpuMissSum = 0;
        }

        void ApplyPixels()
        {
            int level = QualitySettings.GetQualityLevel();
            _chosenScale = _fixedScale > 0f ? Mathf.Clamp(_fixedScale, FramePolicy.MinRenderScale, 1f) : FramePolicy.RenderScaleFor(1f, _dots, Screen.width, Screen.height);
            float dyn = Mathf.Max(_dynScale, FramePolicy.DynamicFloor(level));
            AppliedDynamicScale = dyn < 1f ? dyn : 1f;
            float s = FramePolicy.RenderScaleFor(Mathf.Min(_chosenScale, dyn), FramePolicy.PixelBudget(level), Screen.width, Screen.height);
            UniversalRenderPipelineAsset a = CurrentAsset();
            // Player only (Awake disables this component in the editor): the asset in a player is an in-memory object,
            // so the project's .asset file can never change.
            if (a != null && Mathf.Abs(a.renderScale - s) > 0.001f) a.renderScale = s;
            AppliedRenderScale = s;
        }

        static void ClampWindow()
        {
            int nw = Display.main.systemWidth, nh = Display.main.systemHeight;
            (int w, int h) = FramePolicy.ClampToNative(Screen.width, Screen.height, nw, nh);
            FullScreenMode mode = Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen ? FullScreenMode.FullScreenWindow : Screen.fullScreenMode;
            if (SafeMode && mode == FullScreenMode.Windowed) (w, h) = FramePolicy.ClampToNative(w, h, 1280, 720);
            if (w != Screen.width || h != Screen.height || mode != Screen.fullScreenMode) RequestWindow(w, h, mode);
        }

        FullScreenMode? _seenMode;
        FullScreenMode _requestedMode = FullScreenMode.FullScreenWindow;
        double _requestedAt = double.NegativeInfinity;

        /// <summary>
        /// polish-audit-1: Alt+Enter (allowFullscreenSwitch) or the OS changed the window mode behind the settings page:
        /// store the new mode as the player's "Display" choice, and give a new window a sensible size instead of the full
        /// display size (title bar under the taskbar). Player builds only (this component is off in the editor).
        /// </summary>
        void WatchExternalModeChange()
        {
            FullScreenMode now = Screen.fullScreenMode;
            if (_seenMode == null) { _seenMode = now; return; }
            bool changed = now != _seenMode.Value;
            _seenMode = now;
            if (!FramePolicy.IsExternalModeChange(changed, now == _requestedMode, Time.realtimeSinceStartupAsDouble - _requestedAt)) return;
            bool full = now != FullScreenMode.Windowed;
            if (!GamePaths.Isolated) CriticalMass.Runtime.Menu.GameSettings.RememberFullScreen(full);   // never the owner's prefs from a -dataDir run
            Debug.Log($"[CM.Governor] window mode changed outside the game ({now}): Display setting stored as {(full ? "full screen" : "windowed")}");
            if (full) return;
            (int w, int h) = FramePolicy.WindowAfterExternalToggle(Screen.width, Screen.height, Display.main.systemWidth, Display.main.systemHeight);
            if (w > 0 && h > 0) RequestWindow(w, h, FullScreenMode.Windowed);
        }

        void ReadDisplay()
        {
            _seenW = Screen.width;
            _seenH = Screen.height;
            _seenDisplays = Display.displays.Length;
            _seenHz = Screen.currentResolution.refreshRateRatio.value;
        }

        void OnApplicationFocus(bool focus)
        {
            _focused = focus;
            SessionKeeper.NoteFocus(focus);
        }

        void OnApplicationPause(bool pause)
        {
            if (pause) _focused = false;
            SessionKeeper.NotePause(pause);
        }

        // ── heat (macOS: pmset off the main thread, every 2 minutes; other platforms: none, UNVERIFIED API) ──

        void StartThermal()
        {
            if (Application.platform != RuntimePlatform.OSXPlayer || GamePaths.HasFlag("-noThermal")) return;
            _thermalThread = new Thread(() =>
            {
                while (!_stopThermal)
                {
                    try
                    {
                        var psi = new ProcessStartInfo("/usr/bin/pmset", "-g therm")
                        {
                            UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true,
                        };
                        using (Process p = Process.Start(psi))
                        {
                            string text = p.StandardOutput.ReadToEnd();
                            if (!p.WaitForExit(2000)) p.Kill();
                            _thermal = FramePolicy.ParsePmsetTherm(text);
                        }
                    }
                    catch (Exception)
                    {
                        return;   // no pmset: no heat signal, never an error
                    }
                    for (int i = 0; i < 120 && !_stopThermal; i++) Thread.Sleep(1000);
                }
            }) { IsBackground = true, Name = "CM thermal" };
            _thermalThread.Start();
        }

        // ── a1-calm-drop: the tier that rebuilds the scenery waits for a moment nobody sees ──

        /// <summary>The one line on the screen while his own quality change rebuilds the scenery (sentence case, the reading floor).</summary>
        public const string QualityLine = "Changing the picture quality...";

        readonly TierWait _tierWait = new TierWait();
        int _playerLevel = -1, _playerAt;
        static float _qualityUntil = -1f;
        static int _qualityPage;
        static int PageNow() => QualityNotice.Page((int)Flow.GameFlow.State, CriticalMass.Runtime.Menu.PauseMenu.AnyOpen, CriticalMass.Runtime.Menu.PauseMenu.SettingsShown);
        bool _playerNow;
        static FrameGovernor _me;

        static QuietMoment QuietNow()
        {
            Flow.FlowState f = Flow.GameFlow.State;
            // hunt 2 (F1): results and pause count only once their page is fully faded in; closed before that, the rebuild stays owed
            // to the next quiet moment (the next match is built at it between scenes in any case).
            // hunt 3 (G2): while it fades in the state is already Results, so it must count as the match still seen, not as a menu.
            bool inResults = f == Flow.FlowState.Results;
            bool results = inResults && Flow.FlowDirector.Current != null && Flow.FlowDirector.Current.Results.FullyShown;
            return TierWait.Moment(false, Menus.LoadingScreen.Opaque, results, CriticalMass.Runtime.Menu.PauseMenu.Opaque,
                TierWait.MatchSeen(f == Flow.FlowState.Match || f == Flow.FlowState.Off, inResults, results));
        }

        /// <summary>Every frame: his own change one frame after its line; an owed tier at the first quiet moment, once.</summary>
        void LandTier(QuietMoment now)
        {
            if (_playerLevel >= 0)
            {
                if (Time.frameCount < _playerAt && now != QuietMoment.NewMatch) return;
                int p = _playerLevel;
                _playerLevel = -1;
                _playerNow = true;
                try { SetLevel(p, player: true); }
                finally { _playerNow = false; }
                return;
            }
            int t = _tierWait.Land(now);
            if (t >= 0) RenderTier.Set(t, "the automatic drop, owed since the fight", TierWait.Words(now));
        }

        /// <summary>The old scene is gone and the next is not built: whatever is owed lands now, so the next world is built at it once.</summary>
        static void LandBetweenScenes()
        {
            if (_me != null && _me.enabled) _me.LandTier(QuietMoment.NewMatch);
        }

        /// <summary>a1-calm-drop, to see it: -pretendHot makes the machine report a serious thermal state from a minute after the start
        /// (any platform), so the drop and its owed rebuild can be watched in a match. Never on without the flag.</summary>
        public const string PretendHotFlag = "-pretendHot";
        bool _pretendHot;

        void UpdateThermal()
        {
            // hunt 2 (T1): his own pick waits a frame for its line (SetLevel, player). Until it is in force a heat step would be taken
            // from the level he is leaving and then overwritten by his pick; the next check (0.5 s) steps down from his pick instead.
            // LandTier puts the pick in force next frame whatever happens here, so nothing is stranded.
            if (_playerLevel >= 0) return;
            bool hot = _thermal >= 2 || _pretendHot && Time.realtimeSinceStartup > 60f;
            if (hot && !_thermalDropped && _baseLevel > 0)
            {
                _thermalDropped = true;
                RuntimeCounters.ThermalDrops++;
                Debug.LogWarning("[CM.Governor] the machine reports a serious thermal state; one quality step lower until it cools");
                SetLevel(QualitySettings.GetQualityLevel() - 1, mayWait: true);
                _coolSince = -1f;
            }
            else if (!hot && _thermalDropped)
            {
                if (_coolSince < 0) _coolSince = Time.realtimeSinceStartup;
                else if (Time.realtimeSinceStartup - _coolSince > 300f)
                {
                    _thermalDropped = false;
                    SetLevel(QualitySettings.GetQualityLevel() + 1, mayWait: true);
                }
            }
        }

        // ── per frame ──

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            SessionKeeper.Tick(dt);
            if (SessionKeeper.ToolRun) return;
            _checkAge += dt;
            if (_checkAge >= 0.5f || _reapply)
            {
                bool reapplied = _reapply;
                _checkAge = 0f;
                _reapply = false;
                // An isolated measurement run (-dataDir) never reads the owner's choices: defaults plus its own flags.
                bool own = !GamePaths.Isolated;
                _prefCap = _argCap >= 0 ? _argCap : own ? SanitiseCap(CmPrefs.GetInt(PrefFpsCap, DefaultCap)) : DefaultCap;
                _prefBg = own ? CmPrefs.GetInt(PrefBgThrottle, 0) : 0;
                _prefVSync = own ? CmPrefs.GetInt(PrefVSync, 1) : 1;
                _slow.Begin();
                _title = TitleScreen.IsUp;
                TitleUp = _title;
                // perf/fullscreen-cost-1: once the title has been up 1.5 s, warm the HUD fonts while nobody plays.
                _titleUpFor = _title ? _titleUpFor + 0.5f : 0f;
                if (_titleUpFor >= 1.5f && !CriticalMass.Runtime.Hud.Style.GlyphWarmup.TitleDone) CriticalMass.Runtime.Hud.Style.GlyphWarmup.WarmScene(true);
                if (_input == null) _input = HumanInputSource.Latest;
                _inputPaused = _input != null && _input.State != null && _input.State.Paused;
                PowerWatch.Tick(Time.realtimeSinceStartupAsDouble);
                _onBattery = PowerWatch.OnBattery;
                _slow.Mark(SlowCheck.Power);
                SessionKeeper.Phase = _title ? "title" : _inputPaused ? "paused" : MenuOpen ? "menu" : "match";
                if (reapplied && _forceLevel >= 0)
                {
                    _baseLevel = _forceLevel;
                    _fixedScale = _forceLevel <= FramePolicy.LevelLow ? LowRenderScale : 1f;
                    _fixedByRun = true;
                    RequestedQuality = QualitySettings.names[_forceLevel];
                    SetLevel(_forceLevel);
                    _forceLevel = -1;
                }
                else if (reapplied) ReapplyQuality(own);
                _slow.Mark(SlowCheck.Quality);
                // The refresh rate is a question to the window server: every fourth check (2 s) is soon enough.
                bool askRate = reapplied || ++_rateChecks % 4 == 0;
                if (Screen.width != _seenW || Screen.height != _seenH || Display.displays.Length != _seenDisplays ||
                    askRate && Math.Abs(Screen.currentResolution.refreshRateRatio.value - _seenHz) > 0.5)
                {
                    RuntimeCounters.DisplayChanges++;
                    Debug.Log($"[CM.Governor] display changed: {_seenW}x{_seenH}@{_seenHz:0.#} -> {Screen.width}x{Screen.height}@" +
                              $"{Screen.currentResolution.refreshRateRatio.value:0.#} displays {_seenDisplays} -> {Display.displays.Length}");
                    ReadDisplay();
                    ApplyPixels();
                    _guard.Reset();
                }
                _slow.Mark(SlowCheck.Display);
                UpdateThermal();
                WatchExternalModeChange();
                _slow.Mark(SlowCheck.Window);
                string slow = _slow.End();
                if (slow != null) Debug.Log("[CM.Governor] " + slow);
            }

            LandTier(QuietNow());
            TickDynamicScale(dt);
            TickAutomatic(dt);

            if (_pendingWindow.HasValue && WindowDebounce.TryFire(Time.realtimeSinceStartupAsDouble))
            {
                (int w, int h, FullScreenMode mode) = _pendingWindow.Value;
                _pendingWindow = null;
                if (w != Screen.width || h != Screen.height || mode != Screen.fullScreenMode)
                {
                    Screen.SetResolution(w, h, mode);
                    _requestedMode = mode;
                    _requestedAt = Time.realtimeSinceStartupAsDouble;
                }
            }

            AutoplayArgs.Options o = AutoplayArgs.Current;
            bool background = !_focused && !o.Autoplay;
            CapFacts facts = CapFactsNow(!background);
            (int allowed, string capWhy) = FramePolicy.CapNow(facts);
            int cap;
            int vsync, target;
            string reasonGuard = null;
            if (o.Autoplay && o.NoVsync)
            {
                cap = 0;
                vsync = 0;
                target = NoVsyncTarget;   // -novsync: vsync off with a high target, never unbounded (DG-49)
            }
            else
            {
                cap = allowed;
                double hz = Screen.currentResolution.refreshRateRatio.value;
                (vsync, target) = _guard.Settings(cap, hz);
                if (cap == FramePolicy.Unlimited)
                {
                    vsync = 0;   // perf-smooth-1: the player chose UNLIMITED: vsync off, no target
                    target = -1;
                }
                else if (_prefVSync == 0 || (background && _prefBg != 0))
                {
                    vsync = 0;   // vsync off by choice (or the save-power cap): still capped, never unbounded
                    target = cap > 0 ? cap : (double.IsNaN(hz) || hz < 20 ? 60 : (int)Math.Round(hz));
                }
                // fix/pacing-guard-1: a hidden or unfocused window is "not presenting" (macOS gives it no vsync): never a
                // reason to put the session on a timer.
                bool presenting = !AutomationWindow.Active && _focused;
                _guard.Feed(dt, cap, vsync > 0, hz, presenting);
                if (_guard.ForceTimed && cap >= 0 && vsync == 0 && target > 0 && _prefVSync != 0) reasonGuard = _guard.Why;
            }
            string reason = vsync > 0 ? "vsync " + vsync : target > 0 ? "timed " + target : "unlimited";
            if (reasonGuard != null) reason += " (" + reasonGuard + ")";
            if (o.Autoplay && PacingOverride == "display") { vsync = 1; target = -1; reason = "override display"; }
            else if (o.Autoplay && PacingOverride == "timed60") { vsync = 0; target = 60; reason = "override timed60"; }
            // perf-60hz-32p: hidden automation windows keep vsync too. Measured on the Air in one session (build a81efe4,
            // Medium): vsync 1 = 0.67% of frames at 33 ms or more, p95 16.8 ms; a timed 60 (vsync off, targetFrameRate 60) =
            // 7.59%, p95 24.2 ms. A timer is the worse pacer on macOS, hidden or not.
            PacingState pace = PacingState.For(vsync, target);
            ApplyPacing(pace);
            vsync = pace.VSync;
            target = pace.Target;
            AppliedVSync = vsync;
            AppliedTarget = target;
            if (!_capEverLogged || cap != AppliedCap || capWhy != _capWhy || facts.OnBattery != _capOnBattery)
            {
                Debug.Log("[CM.Cap] " + FramePolicy.CapLine(cap, capWhy, facts) + (_capEverLogged ? " (before: " + FramePolicy.CapWords(AppliedCap) + ")" : ""));
                _capEverLogged = true;
                _capWhy = capWhy;
                _capOnBattery = facts.OnBattery;
            }
            AppliedCap = cap;
            if (reason != PacingReason)
            {
                PacingReason = reason;
                Debug.Log($"[CM.Governor] pacing: {reason} (cap {cap}, vSyncCount {vsync}, targetFrameRate {target}, " +
                          $"{Screen.currentResolution.refreshRateRatio.value:0.#} Hz{(AutomationWindow.Active ? ", hidden window" : "")})");
            }

            string notice = null;
            if (_notice != null && Time.realtimeSinceStartup < _noticeUntil) notice = _notice;
            if (_qualityUntil > 0f)
            {
                if (QualityNotice.Stays(Time.realtimeSinceStartup, _qualityUntil, _qualityPage, PageNow())) notice = QualityNotice.Add(notice, QualityLine);
                else _qualityUntil = -1f;
            }
            if (AutoplayArgs.StoppedNotice != null && Time.realtimeSinceStartup < AutoplayArgs.StoppedNoticeUntil)
                notice = (notice != null ? notice + "\n" : "") + AutoplayArgs.StoppedNotice;
            if (SystemEvents.Notice != null) notice = (notice != null ? notice + "\n" : "") + SystemEvents.Notice;
            _gui.Notice = notice;
            if (notice != null) _gui.SettingsUp = CriticalMass.Runtime.Menu.PauseMenu.SettingsShown;
            if (notice != null) _gui.MenuUp = Menus.MenuGate.AnyOpen || Flow.GameFlow.State != Flow.FlowState.Match && Flow.GameFlow.State != Flow.FlowState.Off;
            _gui.enabled = notice != null;
        }

        PacingState _paceLogged;
        bool _paceEverLogged;
        string _paceSeenPhase = "";

        /// <summary>
        /// fix/pacing-guard-1: the one writer of every pacing setting. All of them are written from one PacingState every
        /// frame (only when they differ), so a return to vsync clears the timed target and nothing of a timed mode can
        /// linger: vSyncCount, targetFrameRate, and OnDemandRendering.renderFrameInterval (never used by the game; forced
        /// to 1 so nothing else can leave a frame-skip behind). Logs "[CM.Pace] state ..." on every change and at match start.
        /// </summary>
        void ApplyPacing(PacingState p)
        {
            using var scope = FrameCostMarkers.Pace.Auto();   // fix/frame-cost-1
            if (QualitySettings.vSyncCount != p.VSync) QualitySettings.vSyncCount = p.VSync;
            if (Application.targetFrameRate != p.Target) Application.targetFrameRate = p.Target;
            if (OnDemandRendering.renderFrameInterval != p.Interval) OnDemandRendering.renderFrameInterval = p.Interval;
            string phase = SessionKeeper.Phase ?? "";
            bool matchStart = phase == "match" && _paceSeenPhase != "match" && _paceSeenPhase != "paused";   // closing the pause page starts nothing (only this line ever said so)
            _paceSeenPhase = phase;
            if (_paceEverLogged && p.Equals(_paceLogged) && !matchStart) return;
            _paceEverLogged = true;
            _paceLogged = p;
            Debug.Log("[CM.Pace] state " + p + " (applied vSyncCount " + QualitySettings.vSyncCount + ", targetFrameRate " +
                      Application.targetFrameRate + (matchStart ? ", match start" : "") + (AutomationWindow.Active ? ", hidden window" : "") + ")");
        }

        bool _capEverLogged, _capOnBattery;
        string _capWhy;

        /// <summary>What is on screen now, read every frame: a match must never wait for the next half-second check to leave a menu's rate.</summary>
        CapFacts CapFactsNow(bool focused)
        {
            bool title = TitleScreen.IsUp;
            bool match = MatchOnScreen(Flow.GameFlow.State, title, Flow.MenuCover.MenuUp);
            // perf-60hz-32p: the idle title runs at TitleCap; the story film and the attract tour over it keep the menu rate.
            // A painted main menu in front (the demo build) is paced by its own rest instead, the same for a player and a test run.
            IdleTitle = !match && title && !Menus.StoryIntro.IsPlaying && !Menus.AttractMode.IsTouring && !Flow.MenuCover.MenuUp;
            return new CapFacts
            {
                Limit = _prefCap,
                Match = match,
                Paused = _input != null && _input.State != null && _input.State.Paused,
                Menu = title || MenuOpen,
                Resting = IdleTitle || Flow.MenuCover.AtRest,
                OnBattery = _onBattery, Safe = SafeMode, Focused = focused, SavePower = _prefBg != 0,
            };
        }

        /// <summary>Whether a real match (played, watched, or its results) is what the player looks at, not a menu (pure; tests).
        /// Off = the flow is not running (tools, tests): then it is a match unless a title or a painted menu is up.</summary>
        public static bool MatchOnScreen(Flow.FlowState state, bool title, bool paintedMenu) =>
            state == Flow.FlowState.Match || state == Flow.FlowState.Results || state == Flow.FlowState.Off && !title && !paintedMenu;
    }

    /// <summary>The small notice line at the top of the screen (a stopped system, a failed save); OnGUI only while shown.</summary>
    public sealed class FrameGovernorGui : MonoBehaviour
    {
        public string Notice;
        /// <summary>hunt 2 (F3): a menu with a title band is up: the box goes under the band.</summary>
        public bool MenuUp;
        /// <summary>hunt 3 (G4): the pause menu's settings page: the box goes to the foot of the screen.</summary>
        public bool SettingsUp;
        GUIStyle _style;

        void OnGUI()
        {
            if (string.IsNullOrEmpty(Notice)) return;
            float s = Mathf.Max(0.5f, Screen.height / 1080f);
            if (_style == null) _style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _style.fontSize = Mathf.RoundToInt(Mathf.Max(18f, 24f * s));   // a1-calm-drop: the reading floor (24 at 1080p, 18 at the least)
            float w = 760 * s, line = Mathf.Max(_style.fontSize * 1.3f, 30f * s);
            float h = QualityNotice.Lines(Notice) * line + 14f * s;
            GUI.Box(new Rect((Screen.width - w) / 2f, QualityNotice.Top(MenuUp, SettingsUp, s, Screen.height, h), w, h), Notice, _style);
        }
    }
}
