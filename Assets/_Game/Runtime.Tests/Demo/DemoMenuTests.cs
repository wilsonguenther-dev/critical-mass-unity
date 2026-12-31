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
            CollectionAssert.AreEquivalent(new[] { "PLAY", "CONTROLS", "SETTINGS", "CREDITS", "QUIT" }, shown.Select(i => i.Label.text).ToArray());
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
        public void ThePauseMenuShowsOnlyTheSixAllowedLines()
        {
            PauseMenu p = Host().AddComponent<PauseMenu>();
            p.Build();
            CollectionAssert.AreEqual(new[] { "RESUME", "CHANGE CLASS", "DEMO CONTROLS", "SETTINGS", "RESTART", "QUIT" },
                p.RootItems.Select(i => i.Label.text).ToArray());
            Assert.IsNull(p.SpectateItem);
            Assert.IsNull(p.SwitchTeamItem);
            Assert.AreSame(p.RootItems[1], p.ChangeClassItem);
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
    }
}
