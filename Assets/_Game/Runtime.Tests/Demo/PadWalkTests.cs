using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>A player with only a controller is never stuck and no press of theirs is lost; the first page and the credits.</summary>
    public sealed class PadWalkTests
    {
        GameObject _go;
        bool _demo;

        [SetUp]
        public void SetUp()
        {
            _demo = DemoBuild.On;
            DemoBuild.On = true;
            _go = new GameObject("Pad walk", typeof(RectTransform));
        }

        [TearDown]
        public void TearDown()
        {
            TvSize.Override = null;
            MenuItem.SubmitBlockedUntil = 0f;
            Object.DestroyImmediate(_go);
            DemoBuild.On = _demo;
        }

        [Test]
        public void ANewPressOnAPageThatIsOpeningIsKeptAndTheOneThatOpenedItIsNot()
        {
            Assert.IsTrue(EarlyPress.Keeps(10f, 10.2f, 105, 100), "a new press in the first moments");
            Assert.IsFalse(EarlyPress.Keeps(10f, 10.3f, 100, 100), "the press that opened the page");
            Assert.IsFalse(EarlyPress.Keeps(10f, 10.3f, 101, 100), "or the same one a frame later");
            Assert.IsFalse(EarlyPress.Keeps(10.4f, 10.3f, 110, 100), "the page listens: nothing to keep");
            Assert.IsFalse(EarlyPress.Keeps(10f, float.MaxValue, 105, 100), "a new button is being chosen");
            Assert.IsFalse(EarlyPress.Keeps(10f, 10.2f, 105, int.MaxValue), "a page that came by itself");
        }

        [Test]
        public void TheEndPageDropsWhatWasPressedInTheFight()
        {
            MenuItem.SubmitBlockedUntil = Time.unscaledTime + 0.3f;
            Assert.AreEqual(Time.frameCount, MenuItem.BlockedSince);
            MenuItem.DropEarlyPresses();
            Assert.IsFalse(EarlyPress.Keeps(0f, 0.2f, int.MaxValue, MenuItem.BlockedSince));
        }

        [Test]
        public void NoPageOfTheDemoIsTakenAwayByTheMatchBehindIt()
        {
            Assert.IsTrue(FlowDirector.HoldsBackdrop(true, FlowState.Menu));
            Assert.IsTrue(FlowDirector.HoldsBackdrop(true, FlowState.Setup));
            Assert.IsFalse(FlowDirector.HoldsBackdrop(true, FlowState.Title), "the match is the title's picture");
            Assert.IsFalse(FlowDirector.HoldsBackdrop(false, FlowState.Menu), "and the menu's in the other build");
        }

        [Test]
        public void TheMatchStopsForTheControllerThatWasPlaying()
        {
            Assert.IsTrue(SystemEvents.LeavesThePlayer(0, true));
            Assert.IsTrue(SystemEvents.LeavesThePlayer(0, false));
            Assert.IsTrue(SystemEvents.LeavesThePlayer(1, true), "the other one lies on the table");
            Assert.IsFalse(SystemEvents.LeavesThePlayer(1, false), "the one on the table went");
        }

        // ---- the first page

        [Test]
        public void TheFirstPageSaysWhatToPressInTheWordsOfWhatIsThere()
        {
            Assert.AreEqual(PhotosensitivityNotice.PromptPad, PhotosensitivityNotice.PromptFor(ControlDevice.Gamepad, true, true));
            Assert.AreEqual(PhotosensitivityNotice.PromptPad, PhotosensitivityNotice.PromptFor(ControlDevice.KeyboardMouse, true, false), "a console");
            Assert.AreEqual(PhotosensitivityNotice.PromptEither, PhotosensitivityNotice.PromptFor(ControlDevice.KeyboardMouse, true, true));
            Assert.AreEqual(PhotosensitivityNotice.PromptKeyboard, PhotosensitivityNotice.PromptFor(ControlDevice.KeyboardMouse, false, true));
        }

        [Test]
        public void TheFirstPageShowsTheWayOnFromItsFirstFrame()
        {
            Assert.IsTrue(PhotosensitivityNotice.Show(_go, null));
            try
            {
                Text prompt = _go.GetComponentsInChildren<Text>(true).Single(t => t.name == "Prompt");
                Assert.AreEqual(1f, prompt.color.a, 1e-3f);
                Assert.GreaterOrEqual(prompt.fontSize, 26);
                Assert.IsNotEmpty(prompt.text);
            }
            finally
            {
                int seen = CriticalMass.Runtime.CmPrefs.GetInt(PhotosensitivityNotice.SeenKey, 0);
                _go.GetComponent<PhotosensitivityNotice>().Dismiss();
                CriticalMass.Runtime.CmPrefs.SetInt(PhotosensitivityNotice.SeenKey, seen);
            }
        }

        // ---- the credits

        Credits Open()
        {
            Credits c = _go.AddComponent<Credits>();
            foreach (string m in new[] { "Build", "RefreshSound" }) typeof(Credits).GetMethod(m, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(c, null);
            return c;
        }

        static List<string> Words(Credits c) => c.Canvas.GetComponentsInChildren<Text>(false).Select(t => t.text).Where(s => !string.IsNullOrEmpty(s)).ToList();

        [Test]
        public void TheCreditsNameEverybodyInLettersForASofa()
        {
            Credits c = Open();
            List<string> words = Words(c);
            CollectionAssert.Contains(words, CreditsContent.Creator.Name);
            foreach (CreditLine p in CreditsContent.Team)
            {
                CollectionAssert.Contains(words, p.Name);
                CollectionAssert.Contains(words, p.Role);
            }
            foreach (CreditLine f in CreditsContent.Fonts)
            {
                CollectionAssert.Contains(words, f.Role);
                CollectionAssert.Contains(words, CreditsContent.MakerOf(f.Name));
            }
            CollectionAssert.Contains(words, CreditsContent.FontLicence);
            CollectionAssert.Contains(words, CreditsContent.MovementMaker);
            CollectionAssert.Contains(words, CreditsContent.MovementSet);
            foreach (string maker in CreditsContent.SoundMakers(c.Packs)) Assert.IsTrue(words.Any(s => s.Contains(maker)), maker);
            foreach (Text t in c.Canvas.GetComponentsInChildren<Text>(false))
            {
                if (string.IsNullOrEmpty(t.text) || t.name == "Cap") continue;
                Assert.GreaterOrEqual(t.fontSize, 26, t.name + " '" + t.text + "'");
                Assert.IsFalse(t.text.Contains(".nl") || t.text.Contains(".org") || t.text.Contains(".com"), "no address: " + t.text);
            }
        }

        [Test]
        public void TheMakerIsReadOffTheCopyrightLine()
        {
            Assert.AreEqual("Font Diner", CreditsContent.MakerOf("Copyright (c) 2012, Font Diner"));
            Assert.AreEqual("Bungee Project Authors", CreditsContent.MakerOf("Copyright 2023 The Bungee Project Authors"));
        }

        [Test]
        public void TheLicencesPageHoldsEverythingTheLicencesAskFor()
        {
            Credits c = Open();
            c.ShowLicences(true);
            Assert.IsTrue(c.OnLicences);
            string page = string.Join("\n", Words(c));
            string fonts = Path.Combine(Application.dataPath, "_Game", "Resources", "UI", "Fonts");
            foreach (CreditLine f in CreditsContent.Fonts)
            {
                StringAssert.Contains(f.Name, page, "its copyright line");
                StringAssert.Contains(File.ReadAllLines(Directory.GetFiles(fonts, f.Role.Replace(" ", "") + "*OFL.txt").Single())[0].Trim(), page, "whole, as it ships");
            }
            foreach (string part in new[] { "openfontlicense.org", "PREAMBLE", "Permission is hereby granted, free of charge", "5) The Font Software", "TERMINATION", "AS IS", "DEALINGS IN THE FONT SOFTWARE" })
                StringAssert.Contains(part, page);
            StringAssert.Contains("KayKit Adventurers 1.0, by Kay Lousberg (www.kaylousberg.com). Base movements. Public domain (CC0 1.0).", page);
            Assert.IsNotEmpty(c.Packs);
            foreach (SoundPack p in c.Packs)
            {
                StringAssert.Contains(p.Name, page);
                StringAssert.Contains(p.Licence, page);
                StringAssert.Contains(p.Page, page);
            }
            StringAssert.DoesNotContain(TextFit.Ellipsis.ToString(), page, "nothing is cut short");
            foreach (Text t in c.Canvas.GetComponentsInChildren<Text>(false))
                if (t.name.StartsWith("Part ")) Assert.GreaterOrEqual(t.fontSize, 26, t.text.Substring(0, Mathf.Min(40, t.text.Length)));
            c.ShowLicences(false);
            Assert.IsFalse(c.OnLicences);
        }

        [Test]
        public void TheLicencesAreReadWithAStickAndStopAtBothEnds()
        {
            Assert.Greater(Credits.ReadOn(100f, -1f, 0.1f, 900f), 100f, "down reads on");
            Assert.Less(Credits.ReadOn(100f, 1f, 0.05f, 900f), 100f);
            Assert.AreEqual(0f, Credits.ReadOn(10f, 1f, 1f, 900f));
            Assert.AreEqual(900f, Credits.ReadOn(890f, -1f, 1f, 900f));
        }

        // ---- prompts at TV SIZE

        [TestCase(ControlDevice.KeyboardMouse)]
        [TestCase(ControlDevice.Gamepad)]
        public void AtTvSizeAPromptGrowsAsAWhole(ControlDevice device)
        {
            // a1-screens-2: with the setting off a page already has the reading floor (24 at 1080p), so "goes back" means back
            // to the line the player has with the setting off, not to the size it was built at; and the keys and the words
            // grow by one factor, so the keys keep their size against the words
            TvSize.Override = false;
            var space = (RectTransform)_go.transform;
            space.sizeDelta = new Vector2(1920f, 1080f);
            PromptStrip s = PromptStrip.Make(space, "Hint", 30f, 20, Color.white);
            MenuUi.Place(s.Rect, 260f, 1016f, 1400f, 44f);
            bool pad = device == ControlDevice.Gamepad;
            s.SetHint(pad ? "A SELECT   ·   B BACK" : "ENTER SELECT   ·   ESC BACK", device);
            TvSpace tv = TvSpace.Add(space);
            float off = s.Width, offGrow = s.LaidGrow;
            Assert.AreEqual(TvSize.ReadFloor(1f, false) / 20f, offGrow, 1e-3f, "off: the reading floor, by one factor");
            TvSize.Override = true;
            tv.Refresh();
            Assert.Greater(s.Width, off);
            Assert.Greater(s.LaidGrow, offGrow);
            Assert.LessOrEqual(s.Width, 1400f + 0.5f, "inside its box across");
            foreach (InputGlyphView g in s.GetComponentsInChildren<InputGlyphView>())
            {
                Assert.Greater(g.Height, 30f, "the key grows");
                Assert.AreEqual(30f * s.LaidGrow, g.Height, 0.01f, "the key grows by the line's one factor");
                Assert.LessOrEqual(g.Height, 44f + 0.01f, "inside its box down");
                Assert.LessOrEqual(TextFit.WidthOf(g.Cap, g.Cap.text, g.Cap.fontSize), g.GlyphWidth, g.Cap.text + " is on its key");
                Assert.LessOrEqual(g.Cap.fontSize, g.Height * 0.6f);
            }
            foreach (Text t in s.GetComponentsInChildren<Text>())
            {
                if (t.GetComponentInParent<InputGlyphView>() != null || t.text.Trim().Length == 0) continue;
                Assert.AreEqual(Mathf.RoundToInt(20f * s.LaidGrow), t.fontSize, "'" + t.text + "' grows by the same factor");
            }
            TvSize.Override = false;
            tv.Refresh();
            Assert.AreEqual(off, s.Width, 0.5f, "and goes back");
            Assert.AreEqual(offGrow, s.LaidGrow, 1e-3f);
        }

        // ---- the whole way from the sofa

        [Test]
        public void APressLineSaysButtonToAControllerAndKeyToTheKeys()
        {
            Assert.AreEqual(Sofa.PressAnyButton, Sofa.PressWords(ControlDevice.Gamepad));
            Assert.AreEqual(Sofa.PressAnyKey, Sofa.PressWords(ControlDevice.KeyboardMouse));
        }

        [Test]
        public void AConsoleClosesItsOwnGames()
        {
            Assert.IsTrue(Sofa.ClosesItsOwnGames(true, DeviceType.Console));
            Assert.IsTrue(Sofa.ClosesItsOwnGames(false, DeviceType.Console), "an app build running on a console");
            Assert.IsTrue(Sofa.ClosesItsOwnGames(true, DeviceType.Desktop));
            Assert.IsFalse(Sofa.ClosesItsOwnGames(false, DeviceType.Desktop), "a computer keeps its QUIT");
        }

        [Test]
        public void TheKnockedOutLineAndTheModelNoteNameTheControllerToAControllerPlayer()
        {
            foreach (CriticalMass.Sim.Config.ClassId c in CriticalMass.Sim.Config.ClassIds.All)
            {
                string pad = ClassSelect.RespawnLine(c, ControlDevice.Gamepad), keys = ClassSelect.RespawnLine(c, ControlDevice.KeyboardMouse);
                StringAssert.DoesNotContain("1-", pad, "no number keys for a controller");
                StringAssert.Contains("1-" + CriticalMass.Sim.Config.ClassIds.All.Count, keys);
                StringAssert.StartsWith("NEXT LIFE: ", pad);
            }
            foreach (string pointerWord in new[] { "CLICK", "DRAG", "MOUSE" })
                StringAssert.DoesNotContain(pointerWord, ClassSelect.PreviewWords(ControlDevice.Gamepad));
            Assert.AreEqual(ClassSelect.PreviewKeys, ClassSelect.PreviewWords(ControlDevice.KeyboardMouse));
        }

        [Test]
        public void APausePageGivesTheFocusBackToTheLineThatOpenedIt()
        {
            RectTransform page = MenuUi.Rt(_go.transform, "Page"), other = MenuUi.Rt(_go.transform, "Other");
            Button first = MenuUi.Rt(page, "First").gameObject.AddComponent<Button>();
            Button opener = MenuUi.Rt(page, "Settings").gameObject.AddComponent<Button>();
            Button elsewhere = MenuUi.Rt(other, "Elsewhere").gameObject.AddComponent<Button>();
            Assert.AreSame(opener, PauseMenu.ReturnFocus(opener, page, first));
            Assert.AreSame(first, PauseMenu.ReturnFocus(null, page, first), "nothing opened it: the first line");
            Assert.AreSame(first, PauseMenu.ReturnFocus(elsewhere, page, first), "never a line of another page");
            opener.interactable = false;
            Assert.AreSame(first, PauseMenu.ReturnFocus(opener, page, first), "a line that cannot be used any more");
            opener.interactable = true;
            opener.gameObject.SetActive(false);
            Assert.AreSame(first, PauseMenu.ReturnFocus(opener, page, first), "a line that went away");
        }

        [Test]
        public void TheMenuButtonClosesThePauseFromAnyPageAndEscapeGoesBackOne()
        {
            Assert.IsTrue(PauseMenu.StartCloses(true));
            Assert.IsFalse(PauseMenu.StartCloses(false));
        }

        /// <summary>Screens a main-menu line opens that read B and Escape themselves (the rest take the pause press as Back).</summary>
        static readonly string[] OwnBack = { "Credits", "CreatorsTourMenuScreen" };

        [Test]
        public void EveryScreenTheMenuOpensHasAWayBack()
        {
            var bad = new List<string>();
            foreach (System.Type t in typeof(IMenuScreen).Assembly.GetTypes())
            {
                if (t.IsAbstract || t.IsInterface || !typeof(IMenuScreen).IsAssignableFrom(t)) continue;
                if (!typeof(IMenuBack).IsAssignableFrom(t) && !OwnBack.Contains(t.Name)) bad.Add(t.FullName);
            }
            Assert.IsEmpty(bad, "screens with no Back: " + string.Join(", ", bad));
        }

        [Test]
        public void OnEveryDemoPageTheStickStaysOnThePageAndNoItemIsAnIsland()
        {
            var bad = new List<string>();
            int pages = 0;
            ScreenContainmentTests.EachDemoPage((page, host) =>
            {
                Selectable[] all = host.GetComponentsInChildren<Selectable>(false).Where(x => x.IsInteractable() && x.isActiveAndEnabled).ToArray();
                if (all.Length == 0) return;
                pages++;
                FlowScreen screen = host.GetComponent<FlowScreen>();
                if (screen != null)
                {
                    MenuItem first = screen.DefaultItem;
                    if (first == null || !first.transform.IsChildOf(host.transform)) bad.Add(page + ": no first focus of its own");
                }
                if (all.Length < 2) return;
                foreach (Selectable x in all)
                {
                    Selectable[] next = { x.FindSelectableOnUp(), x.FindSelectableOnDown(), x.FindSelectableOnLeft(), x.FindSelectableOnRight() };
                    foreach (Selectable n in next)
                        if (n != null && !n.transform.IsChildOf(host.transform)) bad.Add(page + ": " + x.name + " leads off the page to " + n.name);
                    if (next.All(n => n == null || n == x)) bad.Add(page + ": " + x.name + " has no way on in any direction");
                }
            });
            Assert.IsEmpty(bad, string.Join("\n", bad));
            Assert.Greater(pages, 5, "the demo's pages were walked");
        }

        [Test]
        public void BCancelsTheWaitForANewKeyButNotForANewControllerButton()
        {
            Assert.IsTrue(PauseMenu.PadCancelsRebind(ControlDevice.KeyboardMouse), "a key is chosen: B can never be the answer");
            Assert.IsFalse(PauseMenu.PadCancelsRebind(ControlDevice.Gamepad), "a controller button is chosen: B may be the answer");
            StringAssert.Contains("B CANCELS", PauseMenu.RebindHint(true, ControlDevice.KeyboardMouse));
            StringAssert.Contains("WAIT 8 S", PauseMenu.RebindHint(true, ControlDevice.Gamepad));
            StringAssert.Contains("ESC CANCELS", PauseMenu.RebindHint(false, ControlDevice.KeyboardMouse));
            // the pad's words become glyphs: B is a key word of the hint line
            Assert.IsFalse(InputGlyphs.ForToken("B", ControlDevice.Gamepad).IsEmpty);
        }
        [Test]
        public void ASettingsTabsLinesLeadUpAndRoundToItsOwnTabButton()
        {
            MenuItem tab = new GameObject("Own tab", typeof(RectTransform)).AddComponent<MenuItem>();
            tab.transform.SetParent(_go.transform, false);
            var lines = new List<MenuItem>();
            for (int i = 0; i < 3; i++)
            {
                MenuItem it = new GameObject("Line " + i, typeof(RectTransform)).AddComponent<MenuItem>();
                it.transform.SetParent(_go.transform, false);
                lines.Add(it);
            }
            PauseMenu.ChainLines(lines, tab);
            Assert.AreSame(tab, lines[0].navigation.selectOnUp, "up from the first line: its own tab, never CONTROLS");
            Assert.AreSame(lines[1], lines[0].navigation.selectOnDown);
            Assert.AreSame(lines[0], lines[1].navigation.selectOnUp);
            Assert.AreSame(tab, lines[2].navigation.selectOnDown, "down from the last line: round to its own tab");
        }
        [Test]
        public void APlainHintLineShowsTheControllersOwnButtonsWhileAControllerIsInUse()
        {
            Text label = new GameObject("Hint", typeof(RectTransform)).AddComponent<Text>();
            label.transform.SetParent(_go.transform, false);
            PromptStrip strip = PromptStrip.PadHint(label, null, "A SELECT   ·   LB / RB PAGE   ·   B BACK", ControlDevice.Gamepad, 30f);
            Assert.IsNotNull(strip);
            Assert.IsFalse(label.enabled, "the letters give way to the glyphs");
            Assert.IsTrue(strip.gameObject.activeSelf);
            Assert.GreaterOrEqual(strip.GetComponentsInChildren<InputGlyphView>(true).Length, 4, "A, LB, RB and B are glyphs");
            Assert.AreSame(strip, PromptStrip.PadHint(label, strip, "ENTER SELECT   ·   ESC BACK", ControlDevice.KeyboardMouse, 30f));
            Assert.IsTrue(label.enabled, "with the keys the line shows as before");
            Assert.IsFalse(strip.gameObject.activeSelf);
        }
        [Test]
        public void ThePlayAsRowsNeverAskAControllerForNumberKeys()
        {
            StringAssert.DoesNotContain("1 to 6", CriticalMass.Runtime.Demo.Rows.RosterRows.SwitchWords(true));
            StringAssert.Contains("1 to 6", CriticalMass.Runtime.Demo.Rows.RosterRows.SwitchWords(false));
        }
        [Test]
        public void TheControllersPauseCannotBeMovedAwayAndAnOldSaveOfItIsDropped()
        {
            ControlRow row = System.Array.Find(ControlBindings.Rows, r => r.Label == "Pause menu");
            Assert.IsFalse(row.Gamepad[0].Rebindable, "the menu button always opens the pause menu");
            Assert.IsTrue(row.Keyboard[0].Rebindable, "the key may still move");

            var asset = ScriptableObject.CreateInstance<UnityEngine.InputSystem.InputActionAsset>();
            try
            {
                var map = UnityEngine.InputSystem.InputActionSetupExtensions.AddActionMap(asset, ControlBindings.MapName);
                var pause = UnityEngine.InputSystem.InputActionSetupExtensions.AddAction(map, "Pause", UnityEngine.InputSystem.InputActionType.Button);
                UnityEngine.InputSystem.InputActionSetupExtensions.AddBinding(pause, "<Keyboard>/escape", groups: ControlBindings.KeyboardGroup);
                UnityEngine.InputSystem.InputActionSetupExtensions.AddBinding(pause, "<Gamepad>/start", groups: ControlBindings.GamepadGroup);
                UnityEngine.InputSystem.InputActionRebindingExtensions.ApplyBindingOverride(pause, 1, "<Gamepad>/buttonNorth");
                UnityEngine.InputSystem.InputActionRebindingExtensions.ApplyBindingOverride(pause, 0, "<Keyboard>/p");
                string json = ControlBindings.SaveJson(asset);
                ControlBindings.LoadJson(asset, json);
                Assert.AreEqual("<Gamepad>/start", pause.bindings[1].effectivePath, "an old save that moved it is dropped");
                Assert.AreEqual("<Keyboard>/p", pause.bindings[0].effectivePath, "the key keeps its change");
            }
            finally
            {
                Object.DestroyImmediate(asset);
            }
        }
        [Test]
        public void ThePictureQualityGoesInForceWhenHeLeavesItsLineNeverWhileHeSteps()
        {
            int count = 4;
            int first = PauseMenu.QualityPickAfter(-1, null, 1, count);
            int second = PauseMenu.QualityPickAfter(-1, first, 1, count);
            Assert.AreNotEqual(first, second, "each step moves on from the choice on the line, not from the one in force");
            Assert.AreEqual(CriticalMass.Runtime.Game.AutoQuality.NextChoice(first, 1, count), second);
            Assert.IsFalse(PauseMenu.QualityLands(second, true), "still on its line: nothing is rebuilt");
            Assert.IsTrue(PauseMenu.QualityLands(second, false), "off the line (or the page gone): it goes in force");
            Assert.IsFalse(PauseMenu.QualityLands(null, false), "nothing chosen: nothing to do");
        }
    }
}
