using System.IO;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using NUnit.Framework;
using UnityEngine.Experimental.Rendering;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>DG-05 crash safety: frame cap, safe start, atomic files, the error-loop guard and the asset flags (pure parts).</summary>
    public sealed class FrameGovernorTests
    {

        [Test]
        public void CapIsAlwaysVsyncLockedAtTheNearestRateAtOrAboveTheCap()
        {
            Assert.AreEqual((1, -1), FrameGovernor.FrameSettings(60, 60));
            Assert.AreEqual((2, -1), FrameGovernor.FrameSettings(60, 120));
            Assert.AreEqual((1, -1), FrameGovernor.FrameSettings(120, 120));
            Assert.AreEqual((2, -1), FrameGovernor.FrameSettings(30, 60));
            Assert.AreEqual((2, -1), FrameGovernor.FrameSettings(60, 144), "perf-smooth-1: 72 Hz on a 144 Hz panel, locked, no tearing");
            Assert.AreEqual((2, -1), FrameGovernor.FrameSettings(60, 165), "82.5 Hz on 165");
            Assert.AreEqual((1, -1), FrameGovernor.FrameSettings(60, 75), "75 on 75");
            Assert.AreEqual((1, -1), FrameGovernor.FrameSettings(144, 144));
            Assert.AreEqual((1, -1), FrameGovernor.FrameSettings(144, 120), "a cap above the display runs at the display rate");
            Assert.AreEqual((1, -1), FrameGovernor.FrameSettings(120, 60), "a cap above the display runs at the display rate");
            Assert.AreEqual((1, -1), FrameGovernor.FrameSettings(120, 144));
            Assert.AreEqual((4, -1), FrameGovernor.FrameSettings(30, 240), "never more than 4");
            Assert.AreEqual((0, -1), FrameGovernor.FrameSettings(FramePolicy.Unlimited, 144), "UNLIMITED: vsync off, no target");
            Assert.AreEqual((1, -1), FrameGovernor.FrameSettings(0, 144), "0 = display rate");
            Assert.AreEqual((1, -1), FrameGovernor.FrameSettings(60, double.NaN), "unknown refresh counts as 60 Hz");
            Assert.AreEqual((1, -1), FrameGovernor.FrameSettings(60, 59.94));
        }

        [Test]
        public void PrefsAreSanitisedAndMenusNeverExceedSixty()
        {
            Assert.AreEqual(FramePolicy.DefaultCap, FrameGovernor.SanitiseCap(999));
            Assert.AreEqual(FramePolicy.DefaultCap, FrameGovernor.SanitiseCap(-2));
            Assert.AreEqual(0, FramePolicy.DefaultCap, "perf-smooth-1: default OFF = vsync on, one frame per refresh");
            Assert.AreEqual(FramePolicy.Unlimited, FrameGovernor.SanitiseCap(-1), "perf-smooth-1: UNLIMITED is a choice");
            Assert.AreEqual(144, FrameGovernor.SanitiseCap(144));
            Assert.AreEqual(60, FrameGovernor.EffectiveCap(FramePolicy.Unlimited, true), "menus never unlimited");
            Assert.AreEqual(60, FramePolicy.BackgroundCap(FramePolicy.Unlimited, false), "unfocused never unbounded");
            Assert.AreEqual(FramePolicy.TitleCap, FramePolicy.TitleCapFor(FramePolicy.Unlimited));
            Assert.AreEqual(20, FramePolicy.TitleCap, "perf-60hz-32p: idle title at 20 fps (idle CPU budget)");
            Assert.AreEqual((3, -1), FrameGovernor.FrameSettings(FramePolicy.TitleCap, 60), "vsync 3 on a 60 Hz panel");
            Assert.AreEqual(60, FramePolicy.EffectiveCap(FramePolicy.Unlimited, false, true), "battery caps unlimited at 60");
            Assert.AreEqual(30, FrameGovernor.SanitiseCap(30));
            Assert.AreEqual(0, FrameGovernor.SanitiseCap(0));
            Assert.AreEqual(60, FrameGovernor.EffectiveCap(120, true));
            Assert.AreEqual(60, FrameGovernor.EffectiveCap(0, true));
            Assert.AreEqual(30, FrameGovernor.EffectiveCap(30, true));
            Assert.AreEqual(120, FrameGovernor.EffectiveCap(120, false));
            Assert.AreEqual(0, FrameGovernor.EffectiveCap(0, false));
        }

        [Test]
        public void FirstLaunchPicksLowForIntegratedOrSmallMachines()
        {
            Assert.AreEqual((1, FrameGovernor.LowRenderScale, "integrated graphics"),
                FrameGovernor.PickQuality("Intel(R) UHD Graphics 620", 1536, 16384, 6, 3));
            Assert.AreEqual((1, FrameGovernor.LowRenderScale, "integrated graphics"),
                FrameGovernor.PickQuality("AMD Radeon(TM) Graphics", 512, 16384, 6, 3));
            Assert.AreEqual((2, FramePolicy.MidRenderScale, "8 GB memory"),
                FrameGovernor.PickQuality("NVIDIA GeForce GTX 1650", 4096, 6144, 6, 3), "DG-50: 8 GB or less is mid tier");
            Assert.AreEqual((1, FrameGovernor.LowRenderScale, "under 6 GB memory"),
                FrameGovernor.PickQuality("NVIDIA GeForce GTX 1650", 4096, 4096, 6, 3));
            Assert.AreEqual((3, 1f, "capable machine"), FrameGovernor.PickQuality("Apple M4 Pro", 18432, 24576, 6, 3));
            Assert.AreEqual((3, 1f, "capable machine"), FrameGovernor.PickQuality("NVIDIA GeForce RTX 3060", 12288, 16384, 6, 3));
            Assert.IsFalse(FrameGovernor.IsIntegrated("AMD Radeon RX Vega 64", 8192));
            Assert.IsTrue(FrameGovernor.IsIntegrated("Microsoft Basic Render Driver", 0));
        }

        [Test]
        public void WindowNeverExceedsTheNativeDisplay()
        {
            Assert.AreEqual((1920, 1080), FrameGovernor.ClampToNative(1920, 1080, 3024, 1964));
            Assert.AreEqual((1440, 810), FrameGovernor.ClampToNative(1920, 1080, 1440, 900));
            Assert.AreEqual((1280, 720), FrameGovernor.ClampToNative(1920, 1080, 1280, 720));
            Assert.AreEqual((1920, 1080), FrameGovernor.ClampToNative(1920, 1080, 0, 0), "unknown display: unchanged");
        }

        [Test]
        public void SavesAreAtomicVersionedAndFallBackToTheBackup()
        {
            string dir = Path.Combine(Path.GetTempPath(), "cm-dg05-safefile-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string p = Path.Combine(dir, "machine-profile.json");
                Assert.IsNull(SafeFile.ReadVersioned(p, 1, out string why));
                Assert.AreEqual("missing", why);

                SafeFile.WriteAtomic(p, SafeFile.Versioned(1, "level=3\n"), true);
                SafeFile.WriteAtomic(p, SafeFile.Versioned(1, "level=1\n"), true);
                Assert.IsFalse(File.Exists(p + ".tmp"));
                Assert.AreEqual("level=1\n", SafeFile.ReadVersioned(p, 1, out why));
                Assert.IsNull(why);
                Assert.AreEqual("level=3\n", SafeFile.ReadVersioned(p + ".bak", 1, out _));

                File.WriteAllText(p, "\u0000garbage");   // corrupt: the backup is read instead
                Assert.AreEqual("level=3\n", SafeFile.ReadVersioned(p, 1, out why));
                Assert.IsNull(why);

                File.Delete(p + ".bak");
                Assert.IsNull(SafeFile.ReadVersioned(p, 1, out why), "corrupt and no backup: defaults");
                StringAssert.StartsWith("corrupt", why);

                File.WriteAllText(p, SafeFile.Versioned(2, "level=1\n"));
                Assert.IsNull(SafeFile.ReadVersioned(p, 1, out why), "another format version is not read as this one");
                StringAssert.Contains("format version 2", why);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Test]
        public void GuardFindsTheTypesInBothUnityStackFormats()
        {
            CollectionAssert.AreEqual(new[] { "CriticalMass.Runtime.View.ActorViews", "UnityEngine.Debug" },
                AutoplayArgs.StackTypeNames("CriticalMass.Runtime.View.ActorViews.LateUpdate () (at Assets/_Game/Runtime/View/ActorViews.cs:40)\n" +
                                            "UnityEngine.Debug:LogException(Exception)\n"));
            CollectionAssert.AreEqual(new[] { "CriticalMass.Runtime.Hud.GameHud" },
                AutoplayArgs.StackTypeNames("CriticalMass.Runtime.Hud.GameHud:Update()\n\n"));
            Assert.AreEqual(0, AutoplayArgs.StackTypeNames(null).Count);
        }

        [Test]
        public void MultiMatchFlagsAndPerMatchReportPaths()
        {
            AutoplayArgs.Options o = AutoplayArgs.Parse(new[] { "-autoplay", "-autoplayMatches", "3", "-autoplayTitleSeconds", "12" });
            Assert.AreEqual(3, o.Matches);
            Assert.AreEqual(12.0, o.TitleSeconds);
            AutoplayArgs.Options d = AutoplayArgs.Parse(new string[0]);
            Assert.AreEqual(1, d.Matches);
            Assert.AreEqual(1.0, d.TitleSeconds);
            Assert.AreEqual("/a/perf.json", AutoplayArgs.PerfPathFor("/a/perf.json", 1));
            Assert.AreEqual("/a/perf-m3.json", AutoplayArgs.PerfPathFor("/a/perf.json", 3));
        }

        [Test]
        public void TexturesOver2048OrUncompressedAreFlaggedRenderTargetsAreNot()
        {
            Assert.IsTrue(PerfOverlay.FlagTexture(4096, 1024, true, false));
            Assert.IsTrue(PerfOverlay.FlagTexture(512, 512, false, false));
            Assert.IsFalse(PerfOverlay.FlagTexture(2048, 2048, true, false));
            Assert.IsFalse(PerfOverlay.FlagTexture(3840, 2160, false, true));
            Assert.AreEqual(1024L * 1024 * 4, PerfOverlay.TextureBytes(1024, 1024, GraphicsFormat.R8G8B8A8_SRGB, 1, 1));
            Assert.AreEqual(1024L * 1024 * 4 * 4 / 3, PerfOverlay.TextureBytes(1024, 1024, GraphicsFormat.R8G8B8A8_SRGB, 11, 1));
        }

        [Test]
        public void TitleCapTripCanNeverCarryTheTimerIntoTheMatch()
        {
            // c378cac: 60 fps against the title's vsync-3 cap of 20 trips the guard; the match's cap is judged afresh.
            var t = new TimedCapGuard();
            for (int i = 0; i < 300; i++) t.Feed(1.0 / 60, FramePolicy.TitleCap, true, 60);
            Assert.IsTrue(t.ForceTimed, "60 fps against a vsync-3 cap of 20: not holding");
            t.Feed(1.0 / 60, 0, true, 60);
            Assert.IsFalse(t.ForceTimed, "the match's cap is judged afresh");
            Assert.AreEqual((1, -1), t.Settings(0, 60));
            // and a smooth match after the title never trips it again
            for (int i = 0; i < 1200; i++) t.Feed(1.0 / 60, 0, true, 60);
            Assert.IsFalse(t.ForceTimed);
        }

        /// <summary>fix/pacing-guard-1: a timed fallback, then the return to vsync, leaves exactly the vsync state: vsync on,
        /// no target, no limiter, interval 1. Vsync and a timed target can never be set together.</summary>
        [Test]
        public void TimedFallbackThenVsyncLeavesExactlyTheVsyncState()
        {
            var t = new TimedCapGuard();
            for (int i = 0; i < 300; i++) t.Feed(1.0 / 60, 60, true, 60);   // 60 fps against vsync 1 at 60: holding
            Assert.IsFalse(t.ForceTimed);
            PacingState vsyncState = PacingState.For(t.Settings(60, 60));
            for (int i = 0; i < 600; i++) t.Feed(1.0 / 200, 60, true, 60);  // 200 fps against 60 for 3 s: vsync not holding
            Assert.IsTrue(t.ForceTimed);
            PacingState timed = PacingState.For(t.Settings(60, 60));
            Assert.AreEqual(0, timed.VSync);
            Assert.AreEqual(60, timed.Target);
            Assert.IsTrue(timed.Timed);
            t.Reset();   // a scene load, a display change or a new cap
            PacingState back = PacingState.For(t.Settings(60, 60));
            Assert.AreEqual(vsyncState, back, "back to exactly the vsync state");
            Assert.AreEqual(1, back.VSync);
            Assert.AreEqual(-1, back.Target, "no timed target left with vsync on");
            Assert.IsFalse(back.Limiter);
            Assert.AreEqual(1, back.Interval);
            Assert.AreEqual(-1, PacingState.For(1, 60).Target, "vsync and a timed target never mix");
            Assert.AreEqual("vsync=1 target=-1 limiter=none interval=1", back.ToString());
        }

        /// <summary>fix/pacing-guard-1: a new cap's very first settings are judged afresh (no frame of the old cap's timer).</summary>
        [Test]
        public void ANewCapsFirstFrameIsNeverPacedByTheOldTrip()
        {
            var t = new TimedCapGuard();
            for (int i = 0; i < 300; i++) t.Feed(1.0 / 60, FramePolicy.TitleCap, true, 60);
            Assert.IsTrue(t.ForceTimed);
            Assert.AreEqual((1, -1), t.Settings(60, 60), "the first frame at the new cap is vsync already");
        }

        /// <summary>fix/pacing-guard-1: running fast while the window is hidden or unfocused is "not presenting", not
        /// "vsync broken": the overrun trip stays off; 1 s stalled presents still switch to the timer.</summary>
        [Test]
        public void AHiddenWindowNeverTripsTheOverrunGuardButStallsStillDo()
        {
            var t = new TimedCapGuard();
            for (int i = 0; i < 600; i++) t.Feed(1.0 / 60, FramePolicy.TitleCap, true, 60, presenting: false);
            Assert.IsFalse(t.ForceTimed, "60 fps against 20 in a hidden window: the window is not presenting, pacing stays");
            Assert.AreEqual(FramePolicy.FrameSettings(FramePolicy.TitleCap, 60), t.Settings(FramePolicy.TitleCap, 60));
            for (int i = 0; i < TimedCapGuard.StallFrames; i++) t.Feed(1.0, FramePolicy.TitleCap, true, 60, presenting: false);
            Assert.IsTrue(t.ForceTimed, "stalled presents still switch to the timer");
        }

        // ---- the frame cap in every place a player can be (FramePolicy.CapNow)

        static CapFacts At(bool match, bool battery, int limit = 0, bool paused = false, bool focused = true, bool safe = false) => new CapFacts
        {
            Match = match, Menu = !match, OnBattery = battery, Limit = limit, Paused = paused, Focused = focused, Safe = safe,
        };

        /// <summary>Everything that can happen around a match, in every mix: the game itself never holds one below 60. (A board, the
        /// full map, being down or a class switch are not facts at all: they cannot reach the cap.)</summary>
        [Test]
        public void NothingTheGameDecidesHoldsAMatchBelowSixty()
        {
            foreach (int limit in new[] { 0, FramePolicy.Unlimited, 60, 120, 144 })
                for (int mix = 0; mix < 32; mix++)
                {
                    CapFacts f = At(true, (mix & 1) != 0, limit, (mix & 2) != 0, (mix & 4) != 0, (mix & 8) != 0);
                    f.Resting = f.Menu = (mix & 16) != 0;   // a menu's leftovers must not reach a match either
                    (int cap, string why) = FramePolicy.CapNow(f);
                    Assert.IsTrue(cap == 0 || cap == FramePolicy.Unlimited || cap >= 60, "limit " + limit + " mix " + mix + ": " + cap + ", " + why);
                    if (f.OnBattery) Assert.AreEqual(60, cap, "on battery exactly 60");
                    StringAssert.Contains("match", why);
                    foreach (double hz in new[] { 60.0, 75.0, 90.0, 120.0, 144.0, 165.0 })
                    {
                        (int v, _) = FramePolicy.FrameSettings(cap, hz);
                        if (cap >= 0) Assert.GreaterOrEqual(hz / v, 59.9, "cap " + cap + " on " + hz + " Hz");
                    }
                }
        }

        [Test]
        public void MenusRestOnBatteryAndOnlyThePlayersOwnChoiceSlowsAMatch()
        {
            Assert.AreEqual((30, "a menu"), FramePolicy.CapNow(At(false, true)));
            Assert.AreEqual((60, "a menu"), FramePolicy.CapNow(At(false, false)));
            Assert.AreEqual((30, "a menu"), FramePolicy.CapNow(At(false, false, safe: true)));
            CapFacts rest = At(false, false);
            rest.Resting = true;
            Assert.AreEqual((FramePolicy.TitleCap, "a menu nobody touches"), FramePolicy.CapNow(rest));
            Assert.AreEqual((30, "a match, held at the player's own limit"), FramePolicy.CapNow(At(true, false, 30)));
            CapFacts away = At(true, false, focused: false);
            away.SavePower = true;
            Assert.AreEqual(FramePolicy.SavePowerBackgroundFps, FramePolicy.CapNow(away).cap, "save power in background is his own switch, off by default");
            Assert.AreEqual((60, "a match"), FramePolicy.CapNow(At(true, true)));
            Assert.AreEqual((60, "a match with the pause page open"), FramePolicy.CapNow(At(true, true, paused: true)), "pausing on battery used to drop to 30 and back");
            Assert.AreEqual("the screen's own rate, because: a match, on mains power", FramePolicy.CapLine(0, "a match", At(true, false)));
            Assert.AreEqual("60 frames a second, because: a match with the pause page open, on battery, window not in front",
                FramePolicy.CapLine(60, "a match with the pause page open", At(true, true, paused: true, focused: false)));
        }

        [Test]
        public void AMatchIsAMatchWhateverIsLeftOfTheMenus()
        {
            foreach (bool title in new[] { false, true })
                foreach (bool painted in new[] { false, true })
                {
                    Assert.IsTrue(FrameGovernor.MatchOnScreen(FlowState.Match, title, painted));
                    Assert.IsTrue(FrameGovernor.MatchOnScreen(FlowState.Results, title, painted));
                    foreach (FlowState menu in new[] { FlowState.Title, FlowState.Menu, FlowState.Setup })
                        Assert.IsFalse(FrameGovernor.MatchOnScreen(menu, title, painted), menu.ToString());
                    Assert.AreEqual(!title && !painted, FrameGovernor.MatchOnScreen(FlowState.Off, title, painted));
                }
        }

        /// <summary>A 120 Hz screen that really refreshes 60 times a second (low-power mode): two refreshes a frame would be 30.</summary>
        [Test]
        public void AScreenSlowerThanItSaysStillGivesSixty()
        {
            var t = new TimedCapGuard();
            Assert.AreEqual((2, -1), t.Settings(60, 120));
            for (int i = 0; i < 150; i++) t.Feed(1.0 / 30, 60, true, 120);   // 5 s at 30
            Assert.IsTrue(t.EveryRefresh);
            Assert.AreEqual((1, -1), t.Settings(60, 120), "every refresh: 60 on that screen");
            for (int i = 0; i < 600; i++) t.Feed(1.0 / 60, 60, true, 120);
            Assert.AreEqual((1, -1), t.Settings(60, 120), "it stays");
            for (int i = 0; i < 600; i++) t.Feed(1.0 / 120, 60, true, 120);   // the screen is back at 120: over the cap
            Assert.AreEqual((0, 60), t.Settings(60, 120), "then a timed 60, never 30");
            Assert.AreEqual((1, -1), t.Settings(0, 120), "a new cap starts clean");

            var fine = new TimedCapGuard();
            for (int i = 0; i < 1200; i++) fine.Feed(1.0 / 60, 60, true, 120);
            Assert.IsFalse(fine.EveryRefresh, "a screen that holds 60 keeps every second refresh");
            var menu = new TimedCapGuard();
            for (int i = 0; i < 600; i++) menu.Feed(1.0 / 10, FramePolicy.TitleCap, true, 120);
            Assert.IsFalse(menu.EveryRefresh, "a resting menu is left alone");
        }
    }
}
