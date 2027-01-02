using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Interact;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The demo with a controller: who owns which button, how a board is walked, and what the prompts say.</summary>
    public sealed class ControllerTests
    {
        readonly List<GameObject> _made = new List<GameObject>();
        bool _demo;
        ControlDevice _device;
        bool _pointer;

        [SetUp]
        public void SetUp()
        {
            _demo = DemoBuild.On;
            _pointer = MenuItem.PointerNavigated;
            _device = ControlBindings.ActiveDevice;
            DemoBuild.On = true;
        }

        [TearDown]
        public void TearDown()
        {
            TvSize.Override = null;
            BoldFocus.On = BoldFocus.Default;
            MenuItem.PointerNavigated = _pointer;
            ControlBindings.SetActiveDevice(_device);
            DemoBuild.On = _demo;
            foreach (GameObject go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        GameObject Host()
        {
            var go = new GameObject("Controller test", typeof(RectTransform));
            _made.Add(go);
            return go;
        }

        // ---- walking a board

        static readonly Rect[] Board =
        {
            new Rect(0f, 100f, 90f, 40f), new Rect(100f, 100f, 90f, 40f), new Rect(200f, 100f, 90f, 40f),   // three on top
            new Rect(0f, 50f, 140f, 40f), new Rect(150f, 50f, 140f, 40f),                                   // two under them
            new Rect(0f, 0f, 290f, 40f),                                                                    // one wide
        };

        static int Go(int from, int dx, int dy, bool[] usable = null)
        {
            float column = float.NaN;
            return BoardSteer.Next(Board, usable ?? Enumerable.Repeat(true, Board.Length).ToArray(), Board.Length, from, dx, dy, ref column);
        }

        [Test]
        public void ABoardIsWalkedLineByLineAndStopsAtItsEdge()
        {
            Assert.AreEqual(1, Go(0, 1, 0));
            Assert.AreEqual(2, Go(2, 1, 0), "nothing further right");
            Assert.AreEqual(0, Go(0, 0, 1), "nothing higher");
            Assert.AreEqual(3, Go(0, 0, -1));
            Assert.AreEqual(4, Go(2, 0, -1));
            Assert.AreEqual(5, Go(5, 0, -1), "nothing lower");
            Assert.AreEqual(2, Go(0, 1, 0, new[] { true, false, true, true, true, true }), "a resting button is passed over");
            float column = float.NaN;
            bool[] all = Enumerable.Repeat(true, Board.Length).ToArray();
            int at = 2;
            for (int i = 0; i < 2; i++) at = BoardSteer.Next(Board, all, Board.Length, at, 0, -1, ref column);
            Assert.AreEqual(5, at);
            for (int i = 0; i < 2; i++) at = BoardSteer.Next(Board, all, Board.Length, at, 0, 1, ref column);
            Assert.AreEqual(2, at, "up again comes back to the column it left");
        }

        [Test]
        public void EveryButtonOfTheDemoControlsCanBeReached()
        {
            World w = MenuLookTests.Sandbox();
            DemoPanelRows.Build();
            DemoPanelView v = Host().AddComponent<DemoPanelView>();
            v.Build(new DemoPanelContext { World = w }, null);
            v.Show(true);
            Canvas.ForceUpdateCanvases();
            float now = 10f;
            v.Walk(0, 0, now);
            Assert.IsNotNull(v.At, "a button is chosen at once");
            Assert.IsTrue(v.At.Reached);
            var seen = new HashSet<DemoPanelKey> { v.At };
            // up to the top, then along every line and down one, the way a thumb would
            for (int i = 0; i < 40; i++) Step(v, 0, 1, ref now, seen);
            for (int line = 0; line < 40; line++)
            {
                for (int i = 0; i < 8; i++) Step(v, -1, 0, ref now, seen);
                for (int i = 0; i < 8; i++) Step(v, 1, 0, ref now, seen);
                for (int i = 0; i < 8; i++) Step(v, -1, 0, ref now, seen);
                Step(v, 0, -1, ref now, seen);
            }
            string missed = string.Join(", ", v.Keys.Where(k => k.Usable && k.gameObject.activeInHierarchy && !seen.Contains(k)).Select(k => k.name));
            Assert.IsEmpty(missed);
            Assert.AreEqual(1, v.Keys.Count(k => k.Reached) + (v.CloseKey.Reached && !v.Keys.Contains(v.CloseKey) ? 1 : 0), "one chosen button");
            v.LeavePad();
            Assert.IsNull(v.At);
            Assert.AreEqual(0, v.Keys.Count(k => k.Reached));
        }

        static void Step(DemoPanelView v, int dx, int dy, ref float now, HashSet<DemoPanelKey> seen)
        {
            v.Walk(dx, dy, now);
            seen.Add(v.At);
            now += 1f;
            v.Walk(0, 0, now);
            now += 1f;
        }

        // ---- the chosen item is seen, with either look

        /// <summary>The plates of a page with a ring that is seen as cream.</summary>
        static int Rings(GameObject page) => page.GetComponentsInChildren<BoldShape>(false).Count(s => s.CreamPx >= 2.5f);

        [Test]
        public void OnEveryPageTheOneItemAControllerIsOnIsSeen([Values] bool look)
        {
            BoldFocus.On = look;
            var bad = new List<string>();
            int seen = 0;
            ScreenContainmentTests.EachDemoPage((page, host) =>
            {
                ControlBindings.SetActiveDevice(ControlDevice.KeyboardMouse);
                MenuItem.PointerNavigated = true;   // the mouse was used last, and lies somewhere, hidden
                ControlBindings.SetActiveDevice(ControlDevice.Gamepad);
                Selectable[] all = host.GetComponentsInChildren<Selectable>(false).Where(s => s.IsInteractable()).ToArray();
                var none = new BaseEventData(null);
                foreach (Selectable s in all) s.OnDeselect(none);
                if (Rings(host) != 0) bad.Add(page + ": a ring on an item that is not chosen");
                foreach (Selectable s in all)
                {
                    s.OnSelect(none);
                    seen++;
                    bool plain = s is MenuItem m && m.Skin == null && m.Body != null && m.Body.RimPx >= MenuItem.FocusRingPx;
                    if (!plain && Rings(host) != 1) bad.Add(page + ": " + s.name + " shows " + Rings(host) + " rings");
                    s.OnDeselect(none);
                }
            });
            Assert.IsEmpty(bad, string.Join("\n", bad));
            Assert.Greater(seen, 60, "the pages have their items");
        }

        [Test]
        public void TheDemoControlsShowTheButtonAControllerIsOnAlsoWhileItIsHeld([Values] bool look)
        {
            BoldFocus.On = look;
            MenuItem.PointerNavigated = true;
            ControlBindings.SetActiveDevice(ControlDevice.Gamepad);
            DemoPanelRows.Build();
            GameObject host = Host();
            DemoPanelView v = host.AddComponent<DemoPanelView>();
            v.Build(new DemoPanelContext { World = MenuLookTests.Sandbox() }, null);
            v.Show(true);
            Canvas.ForceUpdateCanvases();
            Assert.AreEqual(0, Rings(host));
            v.Walk(0, 0, 10f);
            Assert.IsTrue(v.At.Skin.Gold, "it starts on the class you play, which is gold");
            Assert.AreEqual(1, Rings(host));
            v.Walk(1, 0, 11f);
            Assert.IsFalse(v.At.Skin.Gold);
            Assert.AreEqual(1, Rings(host));
            v.At.PadDown(11f);
            Assert.AreEqual(1, Rings(host), "held down");
            v.At.PadUp(true);
            Assert.AreEqual(1, Rings(host));
            v.LeavePad();
            Assert.AreEqual(0, Rings(host));
        }

        [Test]
        public void TheKnockedOutBoardShowsTheClassAControllerIsOnGoldOrNot([Values] bool look, [Values] bool tv)
        {
            BoldFocus.On = look;
            TvSize.Override = tv;
            MenuItem.PointerNavigated = true;
            ControlBindings.SetActiveDevice(ControlDevice.Gamepad);
            ClassSelect c = Host().AddComponent<ClassSelect>();
            c.Build();
            GameObject page = MenuLookTests.RespawnPage(c);
            page.SetActive(true);
            c.Board.Open(MenuLookTests.Sandbox(), 0);
            c.Board.Tick(4, ClassId.Miner, "Watching Fern", false);
            var none = new BaseEventData(null);
            foreach (Selectable t in c.Board.Tiles) t.OnDeselect(none);
            foreach (Selectable t in c.Board.Tiles)
            {
                t.OnSelect(none);
                Assert.AreEqual(1, Rings(page), t.name);
                t.OnDeselect(none);
            }
            c.Board.Close();
        }

        [Test]
        public void AClassUnderTheMouseGetsItsRingWhenAControllerIsPickedUp([Values] bool look)
        {
            BoldFocus.On = look;
            ControlBindings.SetActiveDevice(ControlDevice.KeyboardMouse);
            MenuItem.PointerNavigated = true;
            GameObject host = Host();
            host.AddComponent<ClassSelect>().Build();
            ClassSelect.ShowSetup(TeamId.Azure);
            Selectable tile = host.GetComponentsInChildren<ClassTile>(false).First();
            var none = new BaseEventData(null);
            foreach (Selectable s in host.GetComponentsInChildren<Selectable>(false)) s.OnDeselect(none);
            tile.OnSelect(none);
            Assert.AreEqual(look ? 1 : 0, Rings(host), "one outline for every device, or the mouse shows where it is by itself");
            ControlBindings.SetActiveDevice(ControlDevice.Gamepad);
            Assert.AreEqual(1, Rings(host));
        }

        // ---- one job per button

        [Test]
        public void ABoardOnScreenTakesTheCrossAndTheBumpers()
        {
            Assert.AreEqual(InputContextKind.PadBoard, InputContext.Resolve(false, false, true));
            Assert.AreEqual(InputContextKind.MapOpen, InputContext.Resolve(true, false, true), "the map lies over it");
            Assert.AreEqual(InputContextKind.Play, InputContext.Resolve(false, false, false));
            Assert.IsFalse(InputContext.HudOwnsDpad(InputContextKind.PadBoard));
            Assert.IsFalse(InputContext.DigSwitchOwnsWheel(InputContextKind.PadBoard));
            Assert.IsTrue(InputContext.BoardTakesPad(false, false, false), "down: the board has the controller");
            Assert.IsFalse(InputContext.BoardTakesPad(true, false, false), "he stands and the row only stays: camera, tools and map are his");
            Assert.IsTrue(InputContext.BoardTakesPad(true, false, true), "he turns to the faces");
            Assert.IsTrue(InputContext.BoardTakesPad(true, true, false), "a face is chosen");
        }

        [Test]
        public void TheBThatClosesAPageDoesNotThrow()
        {
            Assert.IsTrue(BiomassThrow.PressCounts(true, true));
            Assert.IsFalse(BiomassThrow.PressCounts(true, false));
            Assert.IsFalse(BiomassThrow.PressCounts(false, true));
        }

        // ---- the device used last

        [Test]
        public void ANudgedMouseDoesNotTakeThePromptsButAHandDoes()
        {
            var m = new ControlBindings.MouseNudge();
            Assert.IsFalse(m.Moved(new Vector2(5f, 0f), 1f));
            Assert.IsFalse(m.Moved(new Vector2(-5f, 0f), 1.02f), "there and back is a desk");
            Assert.IsFalse(m.Moved(new Vector2(11f, 0f), 2f));
            Assert.IsFalse(m.Moved(new Vector2(11f, 0f), 2.2f), "too slow to be one movement");
            Assert.IsTrue(m.Moved(new Vector2(4f, 0f), 2.25f));
            Assert.AreEqual(0.25f, ControlBindings.StickUseThreshold);
        }

        [Test]
        public void TheMapNamesTheButtonsOfTheDeviceInUse()
        {
            var host = Host();
            var map = new FullMapView();
            map.Build((RectTransform)host.transform, 2);
            map.SetHints(ControlDevice.Gamepad, "D-PAD UP", "");
            string pad = Words(host);
            StringAssert.Contains("L STICK", pad.ToUpperInvariant());
            StringAssert.Contains("B  CLOSE", pad.ToUpperInvariant());
            StringAssert.DoesNotContain("WHEEL", pad.ToUpperInvariant());
            map.SetHints(ControlDevice.KeyboardMouse, "M", "");
            string keys = Words(host).ToUpperInvariant();
            StringAssert.Contains("WHEEL", keys);
            // the controller's glyph strip (PromptStrip.PadHint) keeps its words but is switched off with the keys (PromptStrip.cs:102),
            // so count what an open map shows: enabled labels under active objects (the map's own closed root aside)
            StringAssert.DoesNotContain("STICK", ShownWords(host).ToUpperInvariant());
            StringAssert.Contains("CORRUPTION", keys, "the same bar as in the match, not five marks");
        }

        static string Words(GameObject host) => string.Join("|", host.GetComponentsInChildren<Text>(true).Select(t => t.text));

        static string ShownWords(GameObject host) => string.Join("|", host.GetComponentsInChildren<Text>(true).Where(t => t.enabled && ShownUnder(host.transform, t.transform)).Select(t => t.text));

        /// <summary>Every object from t up to the host's own child is switched on (that top child is the map's root, closed in the test).</summary>
        static bool ShownUnder(Transform host, Transform t)
        {
            for (; t != null && t.parent != host && t != host; t = t.parent) if (!t.gameObject.activeSelf) return false;
            return true;
        }

        // ---- knocked out

        [Test]
        public void TheKnockedOutBoardShowsTheCrossAndOneRingWithAController([Values] bool tv, [Values] bool look)
        {
            BoldFocus.On = look;
            TvSize.Override = tv;
            ControlBindings.SetActiveDevice(ControlDevice.KeyboardMouse);
            ClassSelect c = Host().AddComponent<ClassSelect>();
            c.Build();
            GameObject page = MenuLookTests.RespawnPage(c);
            page.SetActive(true);
            World w = MenuLookTests.Sandbox();
            c.Board.Open(w, 0);
            c.Board.Tick(4, ClassId.Miner, "Watching Fern", false);
            Assert.IsTrue(Shown(page, "Keys"));
            Assert.IsFalse(Shown(page, "Pad Keys"));
            ControlBindings.SetActiveDevice(ControlDevice.Gamepad);
            c.Board.Tick(4, ClassId.Miner, "Watching Fern", false);
            Assert.IsFalse(Shown(page, "Keys"));
            Assert.IsTrue(Shown(page, "Pad Keys"));
            Assert.LessOrEqual(page.GetComponentsInChildren<MatchSkin>().Count(s => s.Plate.RingPx > 0f), 1);
            Assert.AreEqual(tv && look ? 0 : 1, c.Board.Tiles.Count(t => t.GetComponent<ButtonSkin>().Gold), "at TV size with the new outline gold is not a choice");
            Assert.AreEqual(tv ? "Back as: Miner" : KnockedOutWords.Pick, Find(page, "Pick").GetComponent<Text>().text);
            Assert.AreEqual(tv ? 1 : 0, page.GetComponentsInChildren<Text>().Count(t => t.name == "Now" && t.enabled));
            c.Board.Close();
        }

        static Transform Find(GameObject page, string name) => page.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

        static bool Shown(GameObject page, string name)
        {
            Transform t = Find(page, name);
            var g = t.GetComponent<Graphic>();
            return t.gameObject.activeInHierarchy && (g == null || g.enabled);
        }

        // ---- settings

        [Test]
        public void TvSizeSortsTheSettingsAndLeavesThemAloneWhenOff([Values] bool tv)
        {
            TvSize.Override = tv;
            PauseMenu p = Host().AddComponent<PauseMenu>();
            p.Build();
            string tabs = string.Join(" ", p.Canvas.GetComponentsInChildren<MenuItem>(true).Where(i => i.name.StartsWith("Tab "))
                .OrderBy(i => ((RectTransform)i.transform).anchoredPosition.x).Select(i => i.name.Substring(4)));
            StringAssert.StartsWith(tv ? "COMFORT CONTROLS SOUND PICTURE" : "CONTROLS AUDIO VIDEO GAME", tabs);
            Assert.AreEqual(tv ? PauseMenu.Tab.Game : PauseMenu.Tab.Audio, PauseMenu.FirstTab);
            if (!tv) return;
            foreach (string row in new[] { "SUBTITLES", "REDUCE MOTION", "COLOUR-BLIND TEAMS", "TIME OF DAY", "TV SIZE", "CAMERA SHAKE" })
                Assert.AreEqual(1, p.Canvas.GetComponentsInChildren<MenuItem>(true).Count(i => i.name == row), row);
        }

        // ---- no maker's name

        [Test]
        public void NoPageNamesAMakerOfControllers()
        {
            var bad = new List<string>();
            ScreenContainmentTests.EachDemoPage((page, host) =>
            {
                foreach (Text t in host.GetComponentsInChildren<Text>(true))
                {
                    string s = t.text.ToLowerInvariant();
                    foreach (string maker in new[] { "x" + "box", "play" + "station", "nin" + "tendo", "dual" + "sense" })
                        if (s.Contains(maker)) bad.Add(page + ": " + t.text);
                }
            });
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }
    }
}
