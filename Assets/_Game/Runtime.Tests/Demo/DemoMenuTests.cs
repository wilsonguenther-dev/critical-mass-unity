using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.Onboarding;
using CriticalMass.Runtime.Spectator;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The demo build's menus: only the allowed lines, PLAY goes to a sandbox match, RESTART is one press and is never
    /// a loss. Play Mode (the reload itself, the title handing over) is checked in a running build.</summary>
    public sealed class DemoMenuTests
    {
        readonly Dictionary<string, int?> _saved = new Dictionary<string, int?>();
        readonly List<GameObject> _made = new List<GameObject>();
        ClassId _class;
        bool _spectate;

        [SetUp]
        public void SetUp()
        {
            _saved.Clear();
            foreach (string k in SetupPrefs.AllKeys.Concat(PlayModes.AllKeys))
            {
                _saved[k] = CmPrefs.HasKey(k) ? CmPrefs.GetInt(k) : (int?)null;
                CmPrefs.DeleteKey(k);
            }
            _class = ClassSelect.SelectedClass;
            _spectate = SpectatorMode.SpectateNextMatch;
            GameFlow.ResetForTests();
            GameFlow.ForceEnabled = true;
            PauseMenu.PendingAfterReload = PauseMenu.AfterReload.None;
            DemoBuild.On = true;
        }

        [TearDown]
        public void TearDown()
        {
            DemoBuild.On = false;
            foreach (GameObject go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
            foreach (KeyValuePair<string, int?> kv in _saved)
            {
                if (kv.Value.HasValue) CmPrefs.SetInt(kv.Key, kv.Value.Value);
                else CmPrefs.DeleteKey(kv.Key);
            }
            CmPrefs.Save();
            ClassSelect.SelectedClass = _class;
            SpectatorMode.SpectateNextMatch = _spectate;
            GameFlow.ResetForTests();
            GameFlow.ForceEnabled = false;
            PauseMenu.PendingAfterReload = PauseMenu.AfterReload.None;
            MatchSpeed.DisplayPace = 1;
        }

        GameObject Host()
        {
            var go = new GameObject("Demo Menu Host");
            _made.Add(go);
            return go;
        }

        // ---- only the allowed lines ----

        [Test]
        public void TheMainMenuListsOnlyTheFiveAllowedLines()
        {
            CollectionAssert.AreEqual(new[] { "PLAY", "CONTROLS", "SETTINGS", "CREDITS", "QUIT" },
                OverlayRegistry.MenuEntries().Select(e => e.Label).ToArray());
            Assert.IsTrue(OverlayRegistry.MenuEntries().All(e => e.Available), "a dead line");
            DemoBuild.On = false;
            string[] normal = OverlayRegistry.MenuEntries().Select(e => e.Id).ToArray();
            CollectionAssert.Contains(normal, OverlayRegistry.Codex);
            CollectionAssert.Contains(normal, OverlayRegistry.Spectate);
            Assert.AreEqual(PlayNow.Label, OverlayRegistry.MenuEntries().First(e => e.Id == OverlayRegistry.PlayNow).Label);
        }

        [Test]
        public void NothingElseOnTheMainMenuCanBeSeenOrReached()
        {
            MainMenu m = Host().AddComponent<MainMenu>();
            m.EnsureBuilt();
            Assert.IsTrue(m.IsDemoMenu);
            MenuItem[] shown = m.Canvas.GetComponentsInChildren<MenuItem>(false);
            CollectionAssert.AreEquivalent(new[] { "Play", "Controls", "Settings", "Credits", "Quit" }, shown.Select(i => i.Label.text).ToArray());
            foreach (MenuItem i in shown)
            {
                Navigation n = i.navigation;
                foreach (Selectable to in new[] { n.selectOnUp, n.selectOnDown, n.selectOnLeft, n.selectOnRight })
                    Assert.IsTrue(to == null || shown.Contains(to as MenuItem), i.name + " leads to a hidden line");
            }
            Assert.IsFalse(m.HiddenExtras.gameObject.activeInHierarchy);
            Assert.AreSame(m.PlayItem, m.DefaultItem);
        }

        [Test]
        public void ThePauseMenuShowsOnlyTheEightAllowedLines()
        {
            PauseMenu p = Host().AddComponent<PauseMenu>();
            p.Build();
            CollectionAssert.AreEqual(new[] { "Resume", "Change class", "Demo controls", "Guide: On", "Controls", "Settings", "Restart", "Quit" },
                p.RootItems.Select(i => i.Label.text).ToArray());
            Assert.IsNull(p.SpectateItem);
            Assert.IsNull(p.SwitchTeamItem);
            Assert.AreSame(p.RootItems[1], p.ChangeClassItem);
            try
            {
                p.RootItems[3].Submitted();
                Assert.IsFalse(GameSettings.GuideOn);
                Assert.AreEqual("Guide: Off", p.RootItems[3].Label.text);
            }
            finally { GameSettings.GuideOn = true; }
            for (int i = 1; i < p.RootItems.Count; i++)
            {
                var above = (RectTransform)p.RootItems[i - 1].transform;
                var below = (RectTransform)p.RootItems[i].transform;
                Assert.Greater(above.anchoredPosition.y, below.anchoredPosition.y, "one under the other");
                Assert.GreaterOrEqual(above.anchoredPosition.y - above.rect.height * 0.5f, below.anchoredPosition.y + below.rect.height * 0.5f, below.name + " does not touch the line over it");
            }
        }

        [Test]
        public void ANormalBuildsPauseMenuKeepsItsLines()
        {
            DemoBuild.On = false;
            PauseMenu p = Host().AddComponent<PauseMenu>();
            p.Build();
            string[] lines = p.RootItems.Select(i => i.Label.text).ToArray();
            CollectionAssert.IsSubsetOf(new[] { "RESUME", "SPECTATE", "CHANGE CLASS", "SWITCH TEAM", "RESTART MATCH", "QUIT TO TITLE", "QUIT GAME" }, lines);
            CollectionAssert.DoesNotContain(lines, "DEMO CONTROLS");
            Assert.IsNotNull(p.SpectateItem);
            Assert.IsNotNull(p.SwitchTeamItem);
        }

        // ---- nothing dead, nothing from another mode ----

        [Test]
        public void SettingsHaveNoLineThatDoesNothingInTheDemo()
        {
            string[] dead = { "feint", "base station", "station:", "ping wheel", "emote", "gore", "guard", "intro", "problem report", "world", "movement assist", "fog of war", "walk to pointer", "hud cursor", "big moments" };
            var before = new System.Collections.Generic.List<PauseMenu.ExtraTab>(PauseMenu.ExtraTabs);
            PauseMenu.AddTab(new PauseMenu.ExtraTab { Name = "ACCESS", Build = SettingsExtras.BuildTab });
            PauseMenu.AddTab(new PauseMenu.ExtraTab { Name = "WORLD", Build = WorldFeedbackSettings.BuildTab, Order = 10, NotInDemo = true });
            PauseMenu p = Host().AddComponent<PauseMenu>();
            try { p.Build(); }
            finally { PauseMenu.ExtraTabs.Clear(); PauseMenu.ExtraTabs.AddRange(before); }
            string[] words = p.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(t => t.text.ToLowerInvariant()).ToArray();
            foreach (string d in dead)
                foreach (string w in words) Assert.IsFalse(w.Contains(d), "'" + w + "' is still there");
            Assert.IsTrue(words.Any(w => w.Contains("damage numbers")));
            Assert.IsTrue(words.Any(w => w.Contains("camera shake")));
            Assert.IsTrue(words.Any(w => w.Contains("time of day")), "it stays");
        }

        [Test]
        public void TheControlsCardLeavesOutWhatTheDemoDoesNotHave()
        {
            string[] demo = ControlsCard.ShownLines();
            foreach (string gone in new[] { "Cancel attack (feint)", "Ping wheel", "Base station" })
            {
                CollectionAssert.DoesNotContain(demo, gone);
                CollectionAssert.Contains(ControlsCard.LineLabels, gone, "the button itself is not deleted");
            }
            CollectionAssert.Contains(demo.Select(ControlsCard.Words).ToArray(), "Throw biomass");
            Assert.IsTrue(CriticalMass.Runtime.Input.ControlBindings.ActionLeftOut("Cancel"));
            Assert.IsFalse(CriticalMass.Runtime.Input.ControlBindings.ActionLeftOut("Interact"));
            DemoBuild.On = false;
            CollectionAssert.AreEqual(ControlsCard.LineLabels, ControlsCard.ShownLines());
            Assert.IsFalse(CriticalMass.Runtime.Input.ControlBindings.ActionLeftOut("Cancel"));
        }

        [Test]
        public void TheDemoNeverAsksForASurvey()
        {
            FeedbackCard.EnabledInEditorForTests = true;
            try
            {
                Assert.IsFalse(FeedbackCard.Active);
                DemoBuild.On = false;
                Assert.IsTrue(FeedbackCard.Active);
            }
            finally { FeedbackCard.EnabledInEditorForTests = false; }
        }

        // ---- PLAY ----

        [Test]
        public void PlaySetsUpASandboxMatchAsTheLastClassAndNeverOffersTheGuidedMatch()
        {
            Assert.AreEqual(ClassId.Warrior, PlayNow.SandboxChoice().Class, "the first time");
            GameFlow.LastSetup.Class = ClassId.Healer;
            MatchSetupChoice c = PlayNow.SandboxChoice();
            Assert.AreEqual(MatchMode.Sandbox, c.Mode);
            Assert.AreEqual(ClassId.Healer, c.Class);
            GameConfig cfg = GameConfig.CreateDefault();
            Assert.IsTrue(DemoHooks.On(World.CreateWorld(MatchRequest.From(c, 11).ToWorldOptions(cfg))));
            Assert.IsFalse(PlayNow.OfferFirst);
        }

        // ---- -sandbox ----

        [Test]
        public void TheSandboxArgumentIsReadBesideTheOthersAndChangesNoneOfThem()
        {
            string[] smoke = { "CriticalMass.exe", "-batchmode", "-nographics", "-autoplay", "-quitAfterMatch", "-autoplaySpeed", "8",
                "-autoplayTimeout", "1500", "-autoplayMatches", "2", "-seed", "7", "-shots", "-perfLog", "p.json" };
            AutoplayArgs.Options without = AutoplayArgs.Parse(smoke);
            Assert.IsFalse(without.Sandbox, "off unless asked for");
            foreach (string flag in new[] { "-sandbox", "-SANDBOX" })
            {
                for (int at = 1; at <= smoke.Length; at++)
                {
                    if (at > 1 && !smoke[at - 1].StartsWith("-") || at == 1 || at == smoke.Length || smoke[at].StartsWith("-"))
                    {
                        List<string> args = smoke.ToList();
                        args.Insert(at, flag);
                        AutoplayArgs.Options with = AutoplayArgs.Parse(args.ToArray());
                        Assert.IsTrue(with.Sandbox);
                        with.Sandbox = false;
                        Assert.AreEqual(without, with, "at " + at);
                    }
                }
            }
        }

        [Test]
        public void TheSandboxArgumentAloneStartsOnceWhenNothingCoversTheTitle()
        {
            AutoplayArgs.Options alone = AutoplayArgs.Parse(new[] { "-sandbox" });
            Assert.IsTrue(AutoplayArgs.SandboxDue(alone, false, 0.2, false));
            Assert.IsFalse(AutoplayArgs.SandboxDue(alone, false, 0.2, true), "the first-launch notice is read first");
            Assert.IsFalse(AutoplayArgs.SandboxDue(alone, true, 9, false), "once: QUIT goes back to the menu and stays there");
            Assert.IsFalse(AutoplayArgs.SandboxDue(alone, false, 0, false));
            Assert.IsFalse(AutoplayArgs.SandboxDue(AutoplayArgs.Parse(new[] { "-sandbox", "-autoplay" }), false, 9, false), "autoplay's title timer starts it");
            Assert.IsFalse(AutoplayArgs.SandboxDue(AutoplayArgs.Parse(new string[0]), false, 9, false));
        }

        [Test]
        public void WithoutATitleTheSandboxMatchIsTheFirstOneBuilt()
        {
            // -batchmode has no title, so no title timer ever started the sandbox and the run played a normal match.
            AutoplayArgs.Options smoke = AutoplayArgs.Parse(new[] { "-batchmode", "-nographics", "-sandbox", "-autoplay", "-quitAfterMatch" });
            Assert.IsTrue(AutoplayArgs.SandboxAtBoot(smoke, false));
            Assert.IsFalse(AutoplayArgs.SandboxAtBoot(smoke, true), "with a title its timer starts it");
            Assert.IsFalse(AutoplayArgs.SandboxAtBoot(AutoplayArgs.Parse(new[] { "-batchmode", "-autoplay" }), false), "off unless asked for");
        }

        // ---- RESTART ----

        [Test]
        public void ThePanelHasOneRestartButtonThatIsAlwaysUsable()
        {
            DemoPanelRows.Build();
            DemoPanelRow row = DemoPanelRows.All.Single(r => r.Id == "match.restart");
            Assert.AreEqual(1, row.Buttons.Length);
            Assert.AreEqual("RESTART", row.Buttons[0].Label(null));
            Assert.IsNull(row.Buttons[0].Enabled);
            Assert.DoesNotThrow(() => row.Buttons[0].Press(new DemoPanelContext()), "no match behind it");
        }

        [Test]
        public void ARestartQueuesTheSameClassInANewSandboxMatchAtTickZero()
        {
            MatchSetupChoice c = PlayNow.SandboxChoice();
            c.Class = ClassId.Miner;
            GameFlow.QueueMatch(c, 77);
            Assert.AreEqual(77, GameFlow.RequestForBuild().Seed);
            PauseMenu.PendingAfterReload = PauseMenu.AfterReload.Play;   // what RestartMatch leaves for the reload
            MatchRequest r = GameFlow.RequestForBuild();
            Assert.AreEqual(MatchMode.Sandbox, r.Mode);
            Assert.AreEqual(ClassId.Miner, r.Class);
            Assert.AreNotEqual(77, r.Seed);
            World w = World.CreateWorld(r.ToWorldOptions(GameConfig.CreateDefault()));
            Assert.AreEqual(0, w.Tick);
            Assert.AreEqual(0, w.Demo.QueueCount);
        }

        [Test]
        public void SecondsDoNotReadAsDollars()
        {
            Assert.AreEqual("Hill time within 0.1 sec: 1 sec to 1 sec.", MenuWords.Sentence("Hill time within 0.1 s: 1 s to 1 s."));
            Assert.AreEqual("0 sec", MenuWords.Sentence("0 s"));
            Assert.AreEqual("The 2 sides", MenuWords.Sentence("The 2 sides"), "only the lone letter");
        }

        [Test]
        public void ACaptionWaitsForTheClassCardsAndTheIntroLine()
        {
            Assert.IsTrue(CriticalMass.Runtime.Codex.CaptionBar.Waits(false, true, false), "the class cards are on screen");
            Assert.IsTrue(CriticalMass.Runtime.Codex.CaptionBar.Waits(false, false, true), "the intro line has the lower lane");
            Assert.IsTrue(CriticalMass.Runtime.Codex.CaptionBar.Waits(true, true, false), "also for a caption in the top band");
            Assert.IsFalse(CriticalMass.Runtime.Codex.CaptionBar.Waits(true, false, true), "the top band is free of the intro line");
            Assert.IsFalse(CriticalMass.Runtime.Codex.CaptionBar.Waits(false, false, false));
        }

        [Test]
        public void ANameTagSitsWhereItsPixelIsWhateverTheCameraDoes()
        {
            var full = new Rect(0f, 0f, 1920f, 1080f);
            Assert.AreEqual(Vector2.zero, CriticalMass.Runtime.Hud.Interact.InteractUi.PixelToCanvas(new Vector2(960f, 540f), full, 1f));
            Assert.AreEqual(new Vector2(480f, 270f), CriticalMass.Runtime.Hud.Interact.InteractUi.PixelToCanvas(new Vector2(1920f, 1080f), full, 2f));
        }
    }
}
