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
            TvSize.Override = true;
            var space = (RectTransform)_go.transform;
            space.sizeDelta = new Vector2(1920f, 1080f);
            PromptStrip s = PromptStrip.Make(space, "Hint", 30f, 20, Color.white);
            MenuUi.Place(s.Rect, 260f, 1016f, 1400f, 44f);
            bool pad = device == ControlDevice.Gamepad;
            s.SetHint(pad ? "A SELECT   ·   B BACK" : "ENTER SELECT   ·   ESC BACK", device);
            float small = s.Width;
            TvSpace tv = TvSpace.Add(space);
            Assert.Greater(s.Width, small);
            foreach (InputGlyphView g in s.GetComponentsInChildren<InputGlyphView>())
            {
                Assert.Greater(g.Height, 30f, "the key grows");
                Assert.LessOrEqual(TextFit.WidthOf(g.Cap, g.Cap.text, g.Cap.fontSize), g.GlyphWidth, g.Cap.text + " is on its key");
                Assert.LessOrEqual(g.Cap.fontSize, g.Height * 0.6f);
            }
            TvSize.Override = false;
            tv.Refresh();
            Assert.AreEqual(small, s.Width, 0.5f, "and goes back");
        }
    }
}
