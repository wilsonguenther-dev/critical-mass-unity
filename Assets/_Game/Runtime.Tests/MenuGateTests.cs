using System.IO;
using CriticalMass.Runtime.Audio.Sound;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Affordance;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>
    /// b15 view polish, Editor review item 4: the "F DIG" prompt and the sound captions drew over class select and the
    /// profile (screen-space overlay canvases draw over camera-space menus whatever the sorting order). One shared gate,
    /// MenuGate.AnyOpen, hides every in-world prompt and caption while a menu or overlay is open.
    /// </summary>
    public sealed class MenuGateTests
    {
        [TearDown]
        public void Reset() => MenuGate.OverrideForTests = null;

        /// <summary>The hatch's caption came in after the whistle and lay on Play again.</summary>
        [Test]
        public void NothingOfTheMatchIsWrittenOverTheResultsPage()
        {
            foreach (CriticalMass.Runtime.Flow.FlowState s in System.Enum.GetValues(typeof(CriticalMass.Runtime.Flow.FlowState)))
                Assert.AreEqual(s == CriticalMass.Runtime.Flow.FlowState.Results, MenuGate.Covers(s), s + "");

            var host = new GameObject("Captions Under Test");
            bool subtitles = CriticalMass.Runtime.Audio.Announcer.SubtitlesEnabled;
            try
            {
                var captions = new SoundCaptions(host.transform);
                CriticalMass.Runtime.Audio.Announcer.SubtitlesEnabled = true;
                int hatch = System.Array.FindIndex(SoundTable.Cues, c => c.Id == "kaiju_hatch");
                captions.Show(hatch, 0f, 50f, null);
                Assert.IsTrue(captions.Busy(50.1f), "the caption is up");
                captions.Clear();
                Assert.IsFalse(captions.Busy(50.1f), "and gone at once when the page opens");
                foreach (Canvas c in host.GetComponentsInChildren<Canvas>(true)) Assert.IsFalse(c.enabled);

                CriticalMass.Runtime.Hud.ToastLane.Post("VIEW: THIRD PERSON", 50f);
                CriticalMass.Runtime.Hud.DemoMessages.Say("The kaiju chose Azure", CriticalMass.Runtime.Hud.Urgency.Note, 3f);
                CriticalMass.Runtime.Hud.DemoMessages.Say("Azure took the hill", CriticalMass.Runtime.Hud.Urgency.Note, 3f);
                ResultsScreen.HideStrayOverlays();
                Assert.AreEqual(0, CriticalMass.Runtime.Hud.ToastLane.Queued);
                Assert.IsNull(CriticalMass.Runtime.Hud.DemoMessages.Text);
                Assert.AreEqual(0, CriticalMass.Runtime.Hud.DemoMessages.WaitingCount);
            }
            finally
            {
                CriticalMass.Runtime.Audio.Announcer.SubtitlesEnabled = subtitles;
                CriticalMass.Runtime.Hud.ToastLane.Clear();
                CriticalMass.Runtime.Hud.DemoMessages.Clear();
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void CaptionsAndPromptsFollowTheOneGate()
        {
            MenuGate.OverrideForTests = true;
            Assert.IsTrue(SoundCaptions.HiddenNow(false, false), "captions hide under a menu");
            Assert.IsTrue(TerrainAffordanceView.MenuCovers, "the prompt view reads the same gate");
            MenuGate.OverrideForTests = false;
            Assert.IsFalse(SoundCaptions.HiddenNow(false, false), "captions show with no menu open");
            Assert.IsTrue(SoundCaptions.HiddenNow(true, false), "and still hide while paused");
            Assert.IsFalse(TerrainAffordanceView.MenuCovers);
        }

        [Test]
        public void TheNewMenuFlagsAreClosedWithNoMenuInTheScene()
        {
            Assert.IsFalse(ClassSelect.SetupOpen);
            Assert.IsFalse(ProfileMenuScreen.AnyOpen);
            Assert.IsFalse(CriticalMass.Runtime.Menu.PauseMenu.AnyOpen);
        }

        [Test]
        public void EveryInWorldOverlayReadsTheGate()
        {
            string rt = Path.Combine(Application.dataPath, "_Game", "Runtime");
            string[] files =
            {
                Path.Combine(rt, "Audio", "Sound", "SoundDirector.cs"), Path.Combine(rt, "Audio", "Announcer.cs"),
                Path.Combine(rt, "Hud", "TerrainPrompt.cs"), Path.Combine(rt, "View", "Affordance", "TerrainAffordanceView.cs"),
                Path.Combine(rt, "Hud", "Mechanics", "B15RulesHud.cs"),
            };
            foreach (string f in files)
            {
                string src = File.ReadAllText(f);
                Debug.Log($"[b15 menu gate] {Path.GetFileName(f)} reads MenuGate.AnyOpen: {src.Contains("MenuGate.AnyOpen")}");
                StringAssert.Contains("MenuGate.AnyOpen", src, Path.GetFileName(f));
            }
            string gate = File.ReadAllText(Path.Combine(rt, "Menus", "MenuGate.cs"));
            foreach (string must in new[] { "ClassSelect.SetupOpen", "ProfileMenuScreen.AnyOpen", "PauseMenu.AnyOpen", "FeedbackCard.IsShowing", "OverlayGuard.Active" })
                StringAssert.Contains(must, gate, "the gate covers " + must);
        }
    }
}
