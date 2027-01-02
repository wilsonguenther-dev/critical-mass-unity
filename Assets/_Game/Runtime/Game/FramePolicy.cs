using System;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// hunt 2 (T2, T3, F3): the quality line has its own slot beside the one-line notice (a failed save's warning is never pushed
    /// out by it), lasts only while the page it was raised on is still the one shown, and sits under a menu's title band. Pure.
    /// </summary>
    public static class QualityNotice
    {
        public const float Seconds = 3f;

        /// <summary>Which page is shown: the flow state, and the pause menu closed, open, or on its settings page.</summary>
        public static int Page(int flowState, bool pauseOpen, bool settingsShown) => flowState * 4 + (settingsShown ? 2 : pauseOpen ? 1 : 0);

        public static bool Stays(float now, float until, int pageThen, int pageNow) => now < until && pageThen == pageNow;

        /// <summary>Lines joined under each other; a null or empty one adds nothing.</summary>
        public static string Add(string notice, string line) =>
            string.IsNullOrEmpty(line) ? notice : string.IsNullOrEmpty(notice) ? line : notice + "\n" + line;

        public static int Lines(string notice)
        {
            if (string.IsNullOrEmpty(notice)) return 0;
            int n = 1;
            for (int i = 0; i < notice.Length; i++) if (notice[i] == '\n') n++;
            return n;
        }

        /// <summary>Top of the box in screen pixels (s: the height over 1080): under the title band while a menu is up, else near the top.</summary>
        public static float Top(bool menuUp, float s) => (menuUp ? CriticalMass.Runtime.Hud.Style.UiScale.TitleBandH + CriticalMass.Runtime.Hud.Style.UiScale.S2 : 18f) * s;

        /// <summary>hunt 3 (G4): on the pause menu's settings page, where the quality line is raised, under the band lies its tab row
        /// (PanelY + 30, y 170 to 230 in the 1080 frame, in both looks). There the box stands at the foot of the screen instead, under
        /// the panel (PanelY + PanelH = 1010) and over the key-hint strip (1020 to 1056): clear of the title and the tabs.
        /// screenH and height in screen pixels.</summary>
        public static float Top(bool menuUp, bool settingsUp, float s, float screenH, float height) =>
            settingsUp ? screenH - height - 12f * s : Top(menuUp, s);
    }

    /// <summary>
    /// The pure rules behind FrameGovernor and SessionKeeper (no engine calls, so EditMode tests cover every branch):
    /// frame caps (DG-49), the timed-cap safety net, battery caps, the pixel budget and first-launch quality pick
    /// (DG-50), the fullscreen toggle debounce (DG-52), queued frames (DG-56), the thermal parser and the safe-mode
    /// policy (DG-62).
    /// </summary>
    public static class FramePolicy
    {
        // Quality level indices in ProjectSettings/QualitySettings.asset (Very Low, Low, Medium, High, Very High, Ultra).
        public const int LevelVeryLow = 0, LevelLow = 1, LevelMedium = 2, LevelHigh = 3;

        /// <summary>perf-smooth-1: the default limit is OFF, i.e. vsync on and one frame per display refresh (60 on a 60 Hz
        /// screen, 120 on a 120 Hz one). A 60 cap on a 120 Hz screen means vsync every 2 refreshes, and on this Mac 87% of
        /// the frames over 33 ms were that 2-refresh slot holding a slightly late frame for a whole extra 60 Hz frame
        /// (3.7% of frames at High; locked to the display: 0.02%). The 30/60/120/144 choices keep the whole-divisor rule.</summary>
        public const int DefaultCap = 0;
        public const int MenuCap = 60;
        public const int BatteryMenuCap = 30;
        /// <summary>The idle title screen (a live 16v16 backdrop match behind the logo): 20 fps (vsync 3 on 60 Hz). perf-60hz-32p:
        /// at 30 it cost 59 to 61% of a core on the 8 GB M1 Air against the 35% idle budget (main thread 27%, render thread
        /// 15%, job workers and audio the rest). The story film and the attract tour over the title keep the menu rate.</summary>
        public const int TitleCap = 20;
        public const int BatteryMatchCap = 60;
        public const int SavePowerBackgroundFps = 15;
        public const int MinBackgroundFps = 30;
        public const int NoVsyncTarget = 240;
        public const double TimedCapRatio = 1.5;
        public const double TimedCapWindowSeconds = 2.0;

        /// <summary>The pixel budget at default settings (1080p-equivalent) and at High and above.</summary>
        public const double DefaultPixelBudget = 2_100_000;
        public const double HighPixelBudget = 3_700_000;
        /// <summary>Medium's first-launch render scale: 0.85 with the sharpness switch "upscale" on (batch 12 AB), 0.75 with
        /// -sharpOff upscale. URP keeps upscaling bilinear here (FSR needs camera post-processing: SharpSwitches).</summary>
        public static float MidRenderScale => SharpSwitches.MidRenderScaleFor(SharpSwitches.Upscale);
        public const float LowRenderScale = 0.75f;
        public const float SafeRenderScale = 0.7f;
        public const float MinRenderScale = 0.4f;

        /// <summary>A long frame (seconds) that counts the session as unclean: Windows resets a GPU that stalls 2 s (TDR).</summary>
        public const double GpuStallSeconds = 1.5;

        /// <summary>perf-smooth-1: the "Unlimited" frame-rate choice (vsync off, no target).</summary>
        public const int Unlimited = -1;

        /// <summary>The frame-rate limit choices (cm.fpsCap) in screen order: 0 = OFF (no limit, locked to the display by
        /// vsync), Unlimited = vsync off with no target.</summary>
        public static readonly int[] CapChoices = { 30, 60, 120, 144, 0, Unlimited };

        /// <summary>
        /// vSyncCount and targetFrameRate for a cap (0 = display rate, Unlimited = none) on a display of refreshHz, vsync on.
        /// perf-smooth-1 rule: always vsync-locked (no tearing, even frame spacing), at the display rate divided by the
        /// largest whole number that keeps the rate at or above the cap (1 to 4): 60 on 60 and 120 Hz, 72 on 144 Hz, 82.5 on
        /// 165 Hz, 75 on 75 Hz; a cap above the display runs at the display rate. The old timed cap (vsync off, target 60 on
        /// 144 Hz) tore and paced unevenly on fixed-refresh panels.
        /// </summary>
        public static (int vSync, int target) FrameSettings(int cap, double refreshHz)
        {
            if (cap == Unlimited) return (0, -1);
            if (cap <= 0) return (1, -1);
            if (double.IsNaN(refreshHz) || refreshHz < 20) refreshHz = 60;
            int n = (int)Math.Floor(refreshHz / cap + 0.02);
            return (Math.Max(1, Math.Min(4, n)), -1);
        }

        /// <summary>A cap read from PlayerPrefs: one of CapChoices; anything else is 60.</summary>
        public static int SanitiseCap(int v) => Array.IndexOf(CapChoices, v) >= 0 ? v : DefaultCap;

        /// <summary>true for "no limit" choices (0 and Unlimited): menus, battery and the title count them as above any cap.</summary>
        static bool NoLimit(int cap) => cap == 0 || cap == Unlimited;

        /// <summary>The cap in force: title, pause and menus never above 60 (0 and Unlimited count as above).</summary>
        public static int EffectiveCap(int prefCap, bool menuLike) =>
            menuLike && (NoLimit(prefCap) || prefCap > MenuCap) ? MenuCap : prefCap;

        /// <summary>DG-49: on battery, menus at 30 and matches at 60 or below.</summary>
        public static int EffectiveCap(int prefCap, bool menuLike, bool onBattery)
        {
            int cap = EffectiveCap(prefCap, menuLike);
            if (!onBattery) return cap;
            int limit = menuLike ? BatteryMenuCap : BatteryMatchCap;
            return NoLimit(cap) || cap > limit ? limit : cap;
        }

        /// <summary>The title screen's cap: never above TitleCap (0 = display rate counts as above).</summary>
        public static int TitleCapFor(int cap) => NoLimit(cap) || cap > TitleCap ? TitleCap : cap;

        /// <summary>DG-51: unfocused, keep the normal cap (never below 30); "save power in background" brings back 15.</summary>
        public static int BackgroundCap(int foregroundCap, bool savePower)
        {
            if (savePower) return SavePowerBackgroundFps;
            if (foregroundCap == 0) return foregroundCap;
            if (foregroundCap == Unlimited) return MenuCap;   // unfocused never runs unbounded
            return Math.Max(MinBackgroundFps, foregroundCap);
        }

        /// <summary>
        /// The one answer to "how many frames a second now, and why" (pure; tests). While a match is on screen, played or
        /// watched, nothing the game decides by itself holds it below 60: not the battery, not the pause page or any board over
        /// it, not a window that lost the focus, not the light settings after a crash. 30 and 20 are for real menus. Only the
        /// player's own choices go lower: a 30 limit, or "save power in background".
        /// </summary>
        public static (int cap, string why) CapNow(in CapFacts f)
        {
            int cap;
            string why;
            if (f.Match)
            {
                cap = EffectiveCap(f.Limit, f.Paused, false);
                if (f.OnBattery && (NoLimit(cap) || cap > BatteryMatchCap)) cap = BatteryMatchCap;
                if (f.Safe && (NoLimit(cap) || cap > MenuCap)) cap = MenuCap;
                why = f.Limit > 0 && f.Limit < MenuCap ? "a match, held at the player's own limit" : f.Paused ? "a match with the pause page open" : "a match";
            }
            else
            {
                int limit = f.Safe && (NoLimit(f.Limit) || f.Limit > BatteryMenuCap) ? BatteryMenuCap : f.Limit;
                cap = EffectiveCap(limit, f.Menu, f.OnBattery);
                why = "a menu";
                if (f.Resting)
                {
                    cap = TitleCapFor(cap);
                    why = "a menu nobody touches";
                }
            }
            if (f.Focused) return (cap, why);
            return (BackgroundCap(cap, f.SavePower), f.SavePower ? "a window in the background, with the player's save power switch on" : why);
        }

        /// <summary>The log line for a cap: the number, what is on screen, the power and the light settings.</summary>
        public static string CapLine(int cap, string why, in CapFacts f) =>
            CapWords(cap) + ", because: " + why + (f.OnBattery ? ", on battery" : ", on mains power") + (f.Safe ? ", light settings after a crash" : "") + (f.Focused ? "" : ", window not in front");

        /// <summary>The log's words for a cap.</summary>
        public static string CapWords(int cap) => cap == 0 ? "the screen's own rate" : cap == Unlimited ? "no limit" : cap + " frames a second";

        /// <summary>DG-56: frames the CPU may queue ahead of the GPU: 1 at Low and below and in safe mode, else 2.</summary>
        public static int MaxQueuedFrames(int level, bool safe) => safe || level <= LevelLow ? 1 : 2;

        /// <summary>DG-50: which pipeline asset a quality level uses (0 Low, 1 Medium, 2 High).</summary>
        public static int PipelineTier(int level) => level <= LevelLow ? 0 : level == LevelMedium ? 1 : 2;

        /// <summary>The pixel budget of a quality level.</summary>
        public static double PixelBudget(int level) => level >= LevelHigh ? HighPixelBudget : DefaultPixelBudget;

        /// <summary>DG-50 pixel cap: min(chosen, sqrt(budget / (w x h))), floored to 0.01, never below MinRenderScale.</summary>
        public static float RenderScaleFor(float chosen, double budgetPixels, int width, int height)
        {
            if (float.IsNaN(chosen) || chosen <= 0) chosen = 1f;
            chosen = Math.Min(chosen, 1f);
            if (width <= 0 || height <= 0 || budgetPixels <= 0) return chosen;
            double cap = Math.Sqrt(budgetPixels / ((double)width * height));
            double s = Math.Min(chosen, cap);
            s = Math.Floor(s * 100.0) / 100.0;
            return (float)Math.Max(MinRenderScale, s);
        }

        // ── perf/fullscreen-cost-1: dynamic render scale ──
        // The playthrough walk (2026-11-14, 8 GB M1 Air, Medium, vsync 60): 6.7 % of match frames took 33 ms or more at
        // 1920x1080 against 0.9 % at 1440x900, with the same game work: the cost is per pixel. During a match the governor
        // trims the 3D render scale in small steps while frames miss the display and the GPU is the busy side, and gives
        // the pixels back once frames have been on time for a while. Only between the level's floor and the scale the
        // player (or the first-launch pick) chose; High keeps native pixels. Floors: Medium 0.8 (1080p then costs about
        // what 1440x900 costs, where the walk was smooth), Low and below 0.7.

        /// <summary>One step of the dynamic scale.</summary>
        public const float DynamicStep = 0.05f;
        /// <summary>The measurement window (seconds).</summary>
        public const double DynamicWindowSeconds = 2.0;
        /// <summary>Never two changes closer than this (seconds): a change re-sizes the camera targets once.</summary>
        public const double DynamicHoldSeconds = 4.0;
        /// <summary>On-time seconds before one step back up (doubles after a quick bounce, up to DynamicRecoverMaxSeconds).</summary>
        public const double DynamicRecoverSeconds = 10.0, DynamicRecoverMaxSeconds = 80.0;
        /// <summary>Step down when at least this share of the window's frames missed the display...</summary>
        public const double DynamicMissShareDown = 0.03;
        /// <summary>...and the GPU took at least this share of the frame budget on those frames (else it is the CPU's fault and
        /// fewer pixels would not help). Step up only when the GPU's mean share is at or under DynamicGpuShareUp.</summary>
        public const double DynamicGpuShareDown = 0.6, DynamicGpuShareUp = 0.5;
        /// <summary>A frame counts as missed when it took longer than this many display intervals.</summary>
        public const double DynamicMissFactor = 1.45;

        /// <summary>The lowest dynamic scale of a quality level (High and above: 1 = off).</summary>
        public static float DynamicFloor(int level) => level >= LevelHigh ? 1f : level == LevelMedium ? 0.8f : 0.7f;

        /// <summary>
        /// The next dynamic scale (pure; tests). missShare: share of the window's frames that missed the display. gpuShare:
        /// GPU milliseconds over the frame budget (on the missed frames when there were any, else the window mean); 0 or less
        /// = unknown (no frame timing on this machine): then down on misses alone, up after twice the calm time.
        /// sinceChange: seconds since the last change. calmSeconds: seconds without a missed frame.
        /// </summary>
        public static float NextDynamicScale(float current, float floor, float ceiling, double missShare, double gpuShare,
            double sinceChange, double calmSeconds, double recoverSeconds)
        {
            if (float.IsNaN(ceiling) || ceiling <= 0f) ceiling = 1f;
            floor = Math.Min(floor, ceiling);
            if (float.IsNaN(current)) current = ceiling;
            current = Math.Max(floor, Math.Min(ceiling, current));
            if (sinceChange < DynamicHoldSeconds) return current;
            bool gpuKnown = gpuShare > 0;
            if (missShare >= DynamicMissShareDown && (!gpuKnown || gpuShare >= DynamicGpuShareDown) && current > floor + 1e-4f)
                return Math.Max(floor, StepRound(current - DynamicStep));
            bool calm = gpuKnown ? calmSeconds >= recoverSeconds && gpuShare <= DynamicGpuShareUp : calmSeconds >= 2 * recoverSeconds;
            if (calm && current < ceiling - 1e-4f) return Math.Min(ceiling, StepRound(current + DynamicStep));
            return current;
        }

        /// <summary>Rounds to the step grid (0.05), so repeated steps never drift.</summary>
        static float StepRound(float v) => (float)(Math.Round(v / DynamicStep) * DynamicStep);

        /// <summary>The recover time after a step down: doubled when the scale had gone up less than two windows of calm
        /// ago (a bounce), back to the base after a long stay; never above the maximum.</summary>
        public static double NextRecoverSeconds(double recover, double secondsSinceStepUp)
        {
            if (secondsSinceStepUp < DynamicRecoverSeconds) return Math.Min(DynamicRecoverMaxSeconds, recover * 2);
            if (secondsSinceStepUp > DynamicRecoverMaxSeconds) return DynamicRecoverSeconds;
            return recover;
        }

        /// <summary>true for graphics built into the processor (Intel, AMD, Qualcomm) and software renderers; Apple silicon
        /// counts as capable. The names are the ones the makers print: "Radeon 780M" and "Arc(TM) 140V GPU" are built in,
        /// "Radeon RX 7600S" and "Arc(TM) A770" are cards.</summary>
        public static bool IsIntegrated(string gpuName, int gpuMemoryMb)
        {
            string g = (gpuName ?? "").ToLowerInvariant();
            if (g.Contains("apple")) return false;
            if (g.Contains("intel")) return !System.Text.RegularExpressions.Regex.IsMatch(g, @"\b(a[3-7]\d0m?|b5\d0)\b");
            if (g.Contains("radeon(tm) graphics") || g.Contains("radeon graphics") || (g.Contains("vega") && !g.Contains("rx vega"))) return true;
            if (g.Contains("radeon") && !g.Contains(" rx ") && System.Text.RegularExpressions.Regex.IsMatch(g, @"\b[6-9]\d0m\b|\b80[4-6]0s\b|\br\d graphics\b")) return true;
            if (g.Contains("adreno") || g.Contains("qualcomm") || g.Contains("snapdragon")) return true;
            if (IsSoftwareRenderer(gpuName)) return true;
            return gpuMemoryMb > 0 && gpuMemoryMb < 1024;
        }

        /// <summary>true when the processor draws the picture itself (no driver, a remote or virtual screen).</summary>
        public static bool IsSoftwareRenderer(string gpuName)
        {
            string g = (gpuName ?? "").ToLowerInvariant();
            return g.Contains("microsoft basic render") || g.Contains("llvmpipe") || g.Contains("swiftshader") || g.Contains("warp");
        }

        /// <summary>true when the name is from a maker whose separate cards (or Macs) we know.</summary>
        public static bool IsKnownFastMaker(string gpuName)
        {
            string g = (gpuName ?? "").ToLowerInvariant();
            return g.Contains("nvidia") || g.Contains("geforce") || g.Contains("quadro") || g.Contains("radeon") || g.Contains("apple") || g.Contains("intel");
        }

        /// <summary>true for the base Apple M1 and M2 (no Pro, Max or Ultra in the name).</summary>
        public static bool IsBaseAppleM1M2(string gpuName)
        {
            string g = (gpuName ?? "").ToLowerInvariant();
            if (!(g.Contains("apple m1") || g.Contains("apple m2"))) return false;
            return !(g.Contains("pro") || g.Contains("max") || g.Contains("ultra"));
        }

        /// <summary>
        /// DG-50 first-launch pick: (quality level, render scale, reason). Never above High. Integrated Intel and AMD:
        /// Low at 0.75. Under 6 GB: Low at 0.75. 8 GB or less (systemMemoryMb at or under 8704) or a base M1 or M2: Medium
        /// at 0.75. Otherwise High at 1.0.
        /// </summary>
        public static (int level, float scale, string reason) PickQuality(string gpuName, int gpuMemoryMb, int systemMemoryMb,
            int levelCount, int defaultLevel)
        {
            int max = Math.Max(0, levelCount - 1);
            int Clamp(int l) => Math.Max(0, Math.Min(l, max));
            if (IsIntegrated(gpuName, gpuMemoryMb)) return (Clamp(LevelLow), LowRenderScale, "integrated graphics");
            if (systemMemoryMb > 0 && systemMemoryMb < 6 * 1024) return (Clamp(LevelLow), LowRenderScale, "under 6 GB memory");
            if (systemMemoryMb > 0 && systemMemoryMb <= 8704) return (Clamp(LevelMedium), MidRenderScale, "8 GB memory");
            if (IsBaseAppleM1M2(gpuName)) return (Clamp(LevelMedium), MidRenderScale, "base Apple M1 or M2");
            return (Clamp(Math.Min(LevelHigh, defaultLevel < 0 ? LevelHigh : Math.Max(defaultLevel, LevelHigh))), 1f, "capable machine");
        }

        /// <summary>A window size never above the display's size, aspect kept (also shrinks a saved size, DG-52).</summary>
        public static (int w, int h) ClampToNative(int w, int h, int nativeW, int nativeH)
        {
            if (nativeW <= 0 || nativeH <= 0 || (w <= nativeW && h <= nativeH)) return (w, h);
            double s = Math.Min((double)nativeW / w, (double)nativeH / h);
            return (Math.Max(640, Math.Min(nativeW, (int)(w * s + 1e-6))), Math.Max(360, Math.Min(nativeH, (int)(h * s + 1e-6))));
        }

        /// <summary>
        /// polish-audit-1: the window size after the player (or the OS) switched a full-screen window to a window with
        /// Alt+Enter or the title-bar control. The engine keeps the full display size, so the window's title bar and edges
        /// sit under the taskbar or off the screen; the game sizes it to a 16:9 window of about two thirds of the display
        /// (never under 1280x720 unless the display is smaller, never larger than the display). A window that is already
        /// clearly smaller than the display is left alone: (0, 0) means "keep it".
        /// </summary>
        public static (int w, int h) WindowAfterExternalToggle(int w, int h, int nativeW, int nativeH)
        {
            if (nativeW <= 0 || nativeH <= 0) return (0, 0);
            if (w < nativeW * 0.9 || h < nativeH * 0.9) return (0, 0);
            double tw = nativeW * 2.0 / 3.0, th = tw * 9.0 / 16.0;
            if (th > nativeH * 2.0 / 3.0) { th = nativeH * 2.0 / 3.0; tw = th * 16.0 / 9.0; }
            if (tw < 1280) { tw = 1280; th = 720; }
            (int cw, int ch) = ClampToNative((int)Math.Round(tw), (int)Math.Round(th), nativeW, nativeH);
            return (cw, ch);
        }

        /// <summary>
        /// polish-audit-1: true when the window mode changed without the game asking for it (Alt+Enter, the macOS
        /// full-screen control): the stored "Display" setting must follow, or Settings shows FULL SCREEN over a window and
        /// the next launch silently undoes the player's choice. A change the game itself requested within the last
        /// 3 seconds (RequestWindow) is not external.
        /// </summary>
        public static bool IsExternalModeChange(bool modeChanged, bool requestedThisMode, double secondsSinceRequest) =>
            modeChanged && !(requestedThisMode && secondsSinceRequest >= 0 && secondsSinceRequest <= 3.0);

        /// <summary>
        /// DG-62 safe-mode policy: safe only when the unclean run lasted under 60 s (a crash at startup) or after two unclean
        /// runs in a row (uncleanStreak counts the previous run). -safe always wins.
        /// </summary>
        public static (bool safe, string reason) SafeModeDecision(bool safeFlag, bool previousUnclean, double previousRunSeconds,
            int uncleanStreak)
        {
            if (safeFlag) return (true, "-safe");
            if (!previousUnclean) return (false, "");
            if (previousRunSeconds >= 0 && previousRunSeconds < 60) return (true, "the last session stopped during startup");
            if (uncleanStreak >= 2) return (true, "two sessions in a row ended unexpectedly");
            return (false, "");
        }

        /// <summary>Thermal state from macOS `pmset -g therm` output: 0 nominal, 2 serious (pure; tests).</summary>
        public static int ParsePmsetTherm(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                string key = line.Substring(0, eq).Trim().ToLowerInvariant();
                if (!int.TryParse(line.Substring(eq + 1).Trim(), out int v)) continue;
                if (key == "cpu_speed_limit" && v < 80) return 2;
                if ((key.Contains("thermal warning level") || key.Contains("performance warning level")) && v > 0) return 2;
            }
            return 0;
        }
    }

    /// <summary>What decides the frame cap (FramePolicy.CapNow).</summary>
    public struct CapFacts
    {
        /// <summary>The player's own limit (cm.fpsCap: 0 = the screen's rate, FramePolicy.Unlimited = none).</summary>
        public int Limit;
        /// <summary>A real match is on screen, played or watched, whatever is drawn over it.</summary>
        public bool Match;
        /// <summary>The pause page is over the match.</summary>
        public bool Paused;
        /// <summary>Not a match: the title (or another capped menu) is in front, and nobody has touched it for a while.</summary>
        public bool Menu, Resting;
        public bool OnBattery, Safe, Focused, SavePower;
    }

    /// <summary>
    /// fix/pacing-guard-1: the whole frame-pacing state, owned in one place so modes cannot mix. Vsync mode (VSync &gt; 0) always
    /// has no target (-1); timed mode (VSync 0) has its target; no frame limiter is ever used; the render-frame interval is
    /// always 1. FrameGovernor writes every field of it at once (QualitySettings.vSyncCount, Application.targetFrameRate,
    /// OnDemandRendering.renderFrameInterval) and logs "[CM.Pace] state ..." whenever it changes and at match start.
    /// </summary>
    public readonly struct PacingState : IEquatable<PacingState>
    {
        public readonly int VSync, Target, Interval;
        public readonly bool Limiter;

        PacingState(int vSync, int target)
        {
            VSync = Math.Max(0, Math.Min(4, vSync));
            Target = VSync > 0 ? -1 : target;   // vsync mode never keeps a timed target: the two never run together
            Interval = 1;
            Limiter = false;
        }

        /// <summary>The one constructor: vsync and target as the cap rules gave them; a target with vsync on is dropped.</summary>
        public static PacingState For(int vSync, int target) => new PacingState(vSync, target);
        public static PacingState For((int vSync, int target) s) => new PacingState(s.vSync, s.target);
        public bool Timed => VSync == 0 && Target > 0;
        public bool Equals(PacingState o) => VSync == o.VSync && Target == o.Target && Interval == o.Interval && Limiter == o.Limiter;
        public override bool Equals(object o) => o is PacingState p && Equals(p);
        public override int GetHashCode() => (VSync * 397) ^ (Target * 31) ^ Interval;
        public override string ToString() => "vsync=" + VSync + " target=" + Target + " limiter=" + (Limiter ? "on" : "none") + " interval=" + Interval;
    }

    /// <summary>
    /// DG-49 safety net: when the measured frame rate stays above 1.5 times the cap for 2 s while vsync is meant to hold it
    /// (display asleep, window hidden, a panel that ignores vSyncCount 2), switch to a timed cap (vsync off, target = cap).
    /// perf-60hz-32p: the display-rate default (cap 0) is covered too (its cap is the refresh rate; batch 6 left it
    /// unguarded), and so is the opposite failure: vsync presents that stall for the drawable timeout (about 1 s: a sleeping
    /// or occluded display; the Air ran 50 such frames a minute with its panel off). StallFrames frames of StallSeconds or
    /// more inside StallWindowSeconds while vsync is on switch to the timed cap as well.
    /// </summary>
    public sealed class TimedCapGuard
    {
        /// <summary>The drawable-timeout signature: a vsync frame of 0.9 to 1.25 s (CAMetalLayer gives up after about 1 s).
        /// Loading frames are not in that band five times in 20 s.</summary>
        public const double StallSeconds = 0.9, StallMaxSeconds = 1.25;
        public const int StallFrames = 5;
        public const double StallWindowSeconds = 20.0;
        double _age;
        int _frames;
        int _cap = -2;
        double _stallAge;
        int _stalls;
        int _slowWindows;

        /// <summary>A panel that refreshes slower than it says (a 120 Hz Mac screen in low-power mode runs at 60): counting two
        /// refreshes a frame then gives 30. After this many slow windows in a row every refresh is used. A machine that is
        /// merely slow gains too: its late frames wait for the next refresh, not the one after.</summary>
        public const int SlowPanelWindows = 2;
        public const double SlowPanelShare = 0.75;
        /// <summary>true once every refresh is used although the cap would allow every second one (until the cap changes).</summary>
        public bool EveryRefresh { get; private set; }

        /// <summary>true once the timed cap took over (until Reset).</summary>
        public bool ForceTimed { get; private set; }

        /// <summary>Why the timed cap took over ("" while it has not).</summary>
        public string Why { get; private set; } = "";

        public void Reset()
        {
            ForceTimed = false;
            Why = "";
            _age = 0;
            _frames = 0;
            _stallAge = 0;
            _stalls = 0;
            _slowWindows = 0;
            EveryRefresh = false;
        }

        /// <summary>
        /// One frame of dt seconds at this cap; vsyncActive: vsync is what holds the cap now; refreshHz: the display.
        /// fix/pacing-guard-1: presenting = the window is on screen and in front (not the hidden automation window, not
        /// unfocused). macOS gives a hidden or occluded window no vsync, so running faster than the cap there means "window
        /// not presenting", not "vsync broken": the overrun trip is off while not presenting (the Air: the hidden 20 fps
        /// title tripped it, and every match after that paced badly). The stall trip (1 s presents) still works.
        /// </summary>
        public void Feed(double dt, int cap, bool vsyncActive, double refreshHz = 60, bool presenting = true)
        {
            Rearm(cap);
            if (cap < 0 || ForceTimed) return;
            if (double.IsNaN(refreshHz) || refreshHz < 20) refreshHz = 60;
            double rate = cap > 0 ? cap : refreshHz;
            if (vsyncActive)
            {
                _stallAge += Math.Max(0, dt);
                if (dt >= StallSeconds && dt <= StallMaxSeconds) _stalls++;
                if (_stalls >= StallFrames)
                {
                    ForceTimed = true;
                    Why = "vsync presents stalled (" + _stalls + " frames of about 1 s: display asleep or window occluded)";
                    return;
                }
                if (_stallAge >= StallWindowSeconds)
                {
                    _stallAge = 0;
                    _stalls = 0;
                }
            }
            if (!presenting)
            {
                _age = 0;
                _frames = 0;
                return;
            }
            FeedRate(dt, rate, vsyncActive, cap >= FramePolicy.BatteryMatchCap && !EveryRefresh && FramePolicy.FrameSettings(cap, refreshHz).vSync > 1);
        }

        /// <summary>fix/pacing-guard-1: a new cap is judged afresh, before its first frame's settings are read (Settings calls
        /// it too, so the first frame of a new cap is never paced by the old cap's trip).</summary>
        void Rearm(int cap)
        {
            if (cap != _cap)
            {
                // perf-60hz-32p: a new cap is judged afresh. The timed cap used to stick across caps: on the Air the 20 fps
                // title (vsync 3, hidden window) tripped it and the whole match then ran on a 60 timer (5.6% of frames at
                // 33 ms or more against 0.16% on vsync 1).
                _cap = cap;
                ForceTimed = false;
                Why = "";
                _age = 0;
                _frames = 0;
                _stallAge = 0;
                _stalls = 0;
                _slowWindows = 0;
                EveryRefresh = false;
            }
        }

        void FeedRate(double dt, double rate, bool vsyncActive, bool skipsRefreshes)
        {
            _age += Math.Max(0, dt);
            _frames++;
            if (_age < FramePolicy.TimedCapWindowSeconds) return;
            double fps = _frames / _age;
            if (vsyncActive && fps > rate * FramePolicy.TimedCapRatio)
            {
                ForceTimed = true;
                Why = "vsync not holding (" + Math.Round(fps) + " fps against " + Math.Round(rate) + ")";
            }
            _slowWindows = vsyncActive && skipsRefreshes && fps < rate * SlowPanelShare ? _slowWindows + 1 : 0;
            if (_slowWindows >= SlowPanelWindows) EveryRefresh = true;
            _age = 0;
            _frames = 0;
        }

        /// <summary>The frame settings for a cap with the guard applied (cap 0 timed at the display rate).</summary>
        public (int vSync, int target) Settings(int cap, double refreshHz)
        {
            Rearm(cap);
            (int v, int t) = FramePolicy.FrameSettings(cap, refreshHz);
            if (EveryRefresh && !ForceTimed && v > 1) return (1, -1);
            if (!ForceTimed || cap < 0) return (v, t);
            if (cap > 0) return (0, cap);
            if (double.IsNaN(refreshHz) || refreshHz < 20) refreshHz = 60;
            return (0, (int)Math.Round(refreshHz));
        }
    }

    /// <summary>DG-52: at least MinGapSeconds between fullscreen or window-size changes.</summary>
    public sealed class ToggleDebouncer
    {
        public const double MinGapSeconds = 1.0;
        double _last = double.NegativeInfinity;

        public int Fired { get; private set; }

        /// <summary>true when a change may run now (and records it).</summary>
        public bool TryFire(double nowSeconds)
        {
            if (nowSeconds - _last < MinGapSeconds) return false;
            _last = nowSeconds;
            Fired++;
            return true;
        }
    }

    /// <summary>
    /// DG-60 the fixed-step accumulator with a catch-up cap: at most MaxTicksPerFrame ticks per frame (scaled up with the
    /// time scale so a fast autoplay still keeps pace); at the cap the rest of the backlog is dropped and counted. The sim
    /// never reads the clock: the same inputs give the same world, only fewer ticks per wall second after a hitch.
    /// </summary>
    public sealed class SimClock
    {
        public const int MaxTicksPerFrame = 4;
        /// <summary>The input clamp on one frame's wall time, seconds (DG-05's spiral guard, kept).</summary>
        public const double MaxDelta = 0.25;

        double _acc;

        public double Accumulator => _acc;
        public double DroppedSimSeconds { get; private set; }
        public long DroppedTicks { get; private set; }
        public int LastTicks { get; private set; }

        /// <summary>The tick cap for a time scale and step: 4 at the game's pace; more when one 30 fps frame needs more.</summary>
        public static int TickCap(double timeScale, double dt)
        {
            if (dt <= 0) return MaxTicksPerFrame;
            int need = (int)Math.Ceiling(timeScale * (1.0 / 30.0) / dt);
            return Math.Max(MaxTicksPerFrame, need + 1);
        }

        /// <summary>Adds one frame and returns how many ticks to run now.</summary>
        public int Advance(double unscaledDt, double timeScale, double dt, bool paused)
        {
            if (!paused && unscaledDt > 0 && timeScale > 0) _acc += Math.Min(unscaledDt, MaxDelta) * timeScale;
            int cap = TickCap(timeScale, dt);
            int n = 0;
            while (_acc >= dt && n < cap)
            {
                _acc -= dt;
                n++;
            }
            if (_acc >= dt)
            {
                long extra = (long)Math.Floor(_acc / dt);
                DroppedTicks += extra;
                DroppedSimSeconds += extra * dt;
                _acc -= extra * dt;
            }
            LastTicks = n;
            return n;
        }

        public double Alpha(double dt) => dt > 0 ? _acc / dt : 0;
    }

    /// <summary>
    /// Triangle budget per quality level (integrator smoke 2026-11-12: 4.47 M triangles at High against a 1 M budget; every
    /// CMToon mesh draws three times: lit, inverted-hull outline, shadow caster). Scenery (WorldView's combined groups) is
    /// where the cut is safe; characters keep outline and shadow at every level (readability in a 16v16 crowd).
    /// Low: scenery without outline and without shadow casting. Medium: scenery outline kept, no scenery shadows.
    /// High and above: everything. FrameGovernor sets the level in players; the editor stays at High.
    /// </summary>
    public static class RenderTier
    {
        public static int Level { get; private set; } = FramePolicy.LevelHigh;
        public static event Action Changed;

        /// <summary>(scenery outline, scenery shadows) for a quality level (pure; tests).</summary>
        public static (bool sceneryOutline, bool sceneryShadows) Policy(int level) =>
            level <= FramePolicy.LevelLow ? (false, false) : level == FramePolicy.LevelMedium ? (true, false) : (true, true);

        /// <summary>a1-calm-drop: why the tier last changed and at what moment, for the scenery's "[CM.Load] scenery rebuilt" line.</summary>
        public static string LastWhy { get; private set; } = "the start";
        public static string LastWhere { get; private set; } = "the start";

        public static void Set(int level) => Set(level, "the start", "the start");

        public static void Set(int level, string why, string where)
        {
            if (level == Level) return;
            LastWhy = why;
            LastWhere = where;
            Level = level;
            Changed?.Invoke();
        }
    }

    /// <summary>a1-calm-drop: a quiet moment, when nobody sees a frame that stands still for the scenery to be rebuilt. The knocked-out
    /// wait is not one: the match goes on behind its page (ClassSelect's respawn page has no wash and no backdrop), and a standing
    /// picture there is the hill he watches standing still.</summary>
    public enum QuietMoment { None = 0, NewMatch, LoadingCard, Results, Pause, Menu }

    /// <summary>
    /// a1-calm-drop: the tier waits for a quiet moment. A quality level the governor decides (a drop for heat, a step back up when it
    /// cools) is applied at once where it costs no rebuild (the Unity quality level: its shadows and pipeline asset; the render
    /// scale; the frames queued); the tier (RenderTier: the scenery's levels of detail and clutter, its outlines and shadows, the
    /// ambient life) is what rebuilds the scenery, and it waits while he stands in a fight. It lands at the first quiet moment, once;
    /// a second decision while one is owed replaces it (the newest level is the one owed); the player's own choice is never held.
    /// Pure; tests.
    /// </summary>
    public sealed class TierWait
    {
        /// <summary>The tier owed, -1 none.</summary>
        public int Owed { get; private set; } = -1;
        /// <summary>How many decisions the owed one stands for (a drop and a second drop: 2).</summary>
        public int Merged { get; private set; }

        /// <summary>A level was decided while the tier in force is tier. Returns the tier to set now, or -1: nothing to set now
        /// (it is the tier already, or it waits for a quiet moment).</summary>
        public int Ask(int level, int tier, QuietMoment now, bool player)
        {
            if (level == tier) { Owed = -1; Merged = 0; return -1; }   // back where it is: nothing is owed any more
            if (player || now != QuietMoment.None) { Owed = -1; Merged = 0; return level; }
            Owed = level;
            Merged++;
            return -1;
        }

        /// <summary>Every frame: the owed tier to set at this quiet moment, or -1. It is handed out once.</summary>
        public int Land(QuietMoment now)
        {
            if (Owed < 0 || now == QuietMoment.None) return -1;
            int l = Owed;
            Owed = -1;
            Merged = 0;
            return l;
        }

        /// <summary>Which quiet moment this is (pure): the old scene gone and the new one not built (a new match), the opaque loading
        /// card, the results page, the pause page, a menu; otherwise none (a match on screen, his knocked-out wait, a fading card).</summary>
        public static QuietMoment Moment(bool betweenScenes, bool cardOpaque, bool results, bool paused, bool matchOnScreen)
        {
            if (betweenScenes) return QuietMoment.NewMatch;
            if (cardOpaque) return QuietMoment.LoadingCard;
            if (results) return QuietMoment.Results;
            if (paused) return QuietMoment.Pause;
            return matchOnScreen ? QuietMoment.None : QuietMoment.Menu;
        }

        /// <summary>hunt 3 (G2): is the match still seen (pure)? In a match (or none), and while the results page fades in over the
        /// last picture of it: until that page is fully shown it is neither results nor a menu.</summary>
        public static bool MatchSeen(bool inMatch, bool resultsState, bool resultsShown) => inMatch || resultsState && !resultsShown;

        /// <summary>The moment in words, for the log.</summary>
        public static string Words(QuietMoment m)
        {
            switch (m)
            {
                case QuietMoment.NewMatch: return "between two scenes, before the next match is built";
                case QuietMoment.LoadingCard: return "behind the loading card";
                case QuietMoment.Results: return "on the results page";
                case QuietMoment.Pause: return "on the pause page";
                case QuietMoment.Menu: return "on a menu";
                default: return "in the match";
            }
        }
    }

    /// <summary>Counters the F3 overlay, the heartbeat and the perf report read (written on the main thread only).</summary>
    public static class RuntimeCounters
    {
        public static double SimDroppedSeconds;
        public static long SimDroppedTicks;
        public static long HudEventsDropped;
        public static int ThermalDrops;
        public static int DisplayChanges;

        public static void Reset()
        {
            SimDroppedSeconds = 0;
            SimDroppedTicks = 0;
            HudEventsDropped = 0;
        }
    }
}
