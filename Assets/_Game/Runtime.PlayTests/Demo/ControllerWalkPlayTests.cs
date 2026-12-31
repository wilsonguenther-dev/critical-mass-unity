using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Interact;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Config;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CriticalMass.Runtime.PlayTests.Demo
{
    /// <summary>The whole demo with a controller and nothing else: every page is opened, worked and left with its buttons.</summary>
    public sealed class ControllerWalkPlayTests
    {
        const string BootScene = "Assets/_Game/Scenes/Boot.unity";
        Gamepad _pad;
        int _notice;
        InputSettings.BackgroundBehavior _background;
        InputSettings.EditorInputBehaviorInPlayMode _editor;

        [SetUp]
        public void SetUp()
        {
            SystemEvents.LogAudioResets = false;
            GameFlow.ResetForTests();
            DemoBuild.On = true;
            GameFlow.ForceEnabled = true;
            GameFlow.Autoplay = false;
            SimDriverBehaviour.CaptureMode = false;
            PauseMenu.PendingAfterReload = PauseMenu.AfterReload.None;
            _notice = CmPrefs.GetInt(PhotosensitivityNotice.SeenKey, 0);
            CmPrefs.SetInt(PhotosensitivityNotice.SeenKey, 1);
            InputSettings s = InputSystem.settings;
            _background = s.backgroundBehavior;
            _editor = s.editorInputBehaviorInPlayMode;
            s.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            s.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _pad = InputSystem.AddDevice<Gamepad>();
            _pad.MakeCurrent();
        }

        [TearDown]
        public void TearDown()
        {
            if (_pad != null) InputSystem.RemoveDevice(_pad);
            _pad = null;
            InputSystem.settings.backgroundBehavior = _background;
            InputSystem.settings.editorInputBehaviorInPlayMode = _editor;
            CmPrefs.SetInt(PhotosensitivityNotice.SeenKey, _notice);
            ControlBindings.SetActiveDevice(ControlDevice.KeyboardMouse);
            GameFlow.ResetForTests();
            GameFlow.ForceEnabled = false;
            DemoBuild.On = false;
            PauseMenu.PendingAfterReload = PauseMenu.AfterReload.None;
            SystemEvents.LogAudioResets = true;
        }

        static SimDriverBehaviour Driver() => UnityEngine.Object.FindAnyObjectByType<SimDriverBehaviour>();

        static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            float t0 = Time.realtimeSinceStartup;
            seconds = TestClock.Budget(seconds);
            while (!done())
            {
                if (Time.realtimeSinceStartup - t0 > seconds) Assert.Fail(what);
                yield return null;
            }
        }

        IEnumerator Send(GamepadState s)
        {
            InputSystem.QueueStateEvent(_pad, s);
            yield return null;
        }

        /// <summary>Down for two frames, up for two; a menu that has just opened first gets the moment it takes to listen.</summary>
        IEnumerator Tap(GamepadButton b)
        {
            while (Time.unscaledTime < MenuItem.SubmitBlockedUntil) yield return null;
            yield return Send(new GamepadState().WithButton(b));
            yield return null;
            yield return Send(new GamepadState());
            yield return null;
        }

        static GameObject At => EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;

        static void OneIsChosen(string page)
        {
            Assert.IsNotNull(At, page + ": something is chosen");
            Assert.IsTrue(At.activeInHierarchy, page + ": and it is on the page");
            Assert.AreEqual(ControlDevice.Gamepad, ControlBindings.ActiveDevice, page);
            Assert.IsFalse(CursorAutoHide.CursorWanted(ControlBindings.ActiveScheme), page + ": no mouse pointer");
        }

        /// <summary>Walks a column to an item with the cross.</summary>
        IEnumerator Walk(Selectable to)
        {
            for (int way = 0; way < 2; way++)
                for (int i = 0; i < 12 && At != to.gameObject; i++)
                {
                    GameObject was = At;
                    yield return Tap(way == 0 ? GamepadButton.DpadUp : GamepadButton.DpadDown);
                    if (At == was) break;   // the end of the list
                }
            Assert.AreSame(to.gameObject, At, "the cross reaches " + to.name);
        }

        IEnumerator BootToMenu()
        {
            SceneManager.LoadScene(BootScene);
            yield return null;
            yield return Until(() => Driver() != null && Driver().World != null && FlowDirector.Current != null && !FlowDirector.Current.Loading, 20f, "the game did not start");
            for (int i = 0; i < 20 && GameFlow.State != FlowState.Menu; i++)
            {
                yield return Tap(GamepadButton.South);
                yield return new WaitForSecondsRealtime(0.25f);
            }
            Assert.AreEqual(FlowState.Menu, GameFlow.State, "a button leaves the title");
            yield return Until(() => FlowDirector.Current.MainMenu.IsVisible && At != null, 3f, "the menu");
        }

        IEnumerator ToMatch(SimDriverBehaviour before)
        {
            yield return Until(() => Driver() != null && Driver() != before && Driver().World != null && GameFlow.State == FlowState.Match, 30f, "the match did not load");
            for (int i = 0; i < 60 && LoadingScreen.IsOpen; i++)
            {
                yield return Tap(GamepadButton.South);
                yield return new WaitForSecondsRealtime(0.25f);
            }
            Assert.IsFalse(LoadingScreen.IsOpen, "the loading screen goes");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheMenusFromTheTitleToTheMatch()
        {
            yield return BootToMenu();
            MainMenu menu = FlowDirector.Current.MainMenu;
            OneIsChosen("main menu");
            foreach (MenuEntry e in menu.Entries)
            {
                if (e.Id == OverlayRegistry.Quit) continue;
                MenuItem it = menu.Item(e.Id);
                yield return Walk(it);
                yield return Tap(GamepadButton.South);
                yield return Until(() => !menu.IsVisible || ControlsCardScreen.IsOpen, 3f, e.Label + " opens");
                yield return null;
                PauseMenu pm = Driver().GetComponent<PauseMenu>();
                if (pm.IsOpen)
                    for (int t = 0; t < pm.TabCount; t++)
                    {
                        OneIsChosen(e.Label + ", tab " + pm.CurrentTab);
                        for (int k = 0; k < 3; k++) yield return Tap(GamepadButton.DpadDown);
                        OneIsChosen(e.Label + ", a line of " + pm.CurrentTab);
                        yield return Tap(GamepadButton.RightShoulder);
                    }
                for (int k = 0; k < 4 && !(menu.IsVisible && !ControlsCardScreen.IsOpen); k++)
                {
                    yield return Tap(GamepadButton.East);
                    yield return new WaitForSecondsRealtime(0.2f);
                }
                Assert.IsTrue(menu.IsVisible, "B leaves " + e.Label);
                yield return Until(() => At == it.gameObject, 2f, "back on " + e.Label);
            }

            yield return Walk(menu.PlayItem);
            yield return Tap(GamepadButton.South);
            yield return Until(() => ClassSelect.SetupOpen && At != null, 3f, "class select opens");
            OneIsChosen("class select");
            GameObject first = At;
            yield return Tap(GamepadButton.DpadRight);
            Assert.AreNotSame(first, At, "the cross walks the classes");
            yield return Tap(GamepadButton.East);
            yield return Until(() => !ClassSelect.SetupOpen && menu.IsVisible, 3f, "B leaves class select");
            yield return Walk(menu.PlayItem);
            yield return Tap(GamepadButton.South);
            yield return Until(() => ClassSelect.SetupOpen && At != null, 3f, "class select opens again");
            SimDriverBehaviour before = Driver();
            for (int i = 0; i < 3 && ClassSelect.SetupOpen; i++) yield return Tap(GamepadButton.South);
            yield return ToMatch(before);
        }

        static IEnumerator WaitTicks(SimDriverBehaviour d, int ticks, Func<bool> done, string what)
        {
            for (int i = 0; i < ticks && !done(); i++)
            {
                d.StepTicks(1);
                yield return null;
            }
            Assert.IsTrue(done(), what);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheMatchItsBoardsAndTheResults()
        {
            GameFlow.QueueMatch(PlayModes.ToChoice(MatchMode.Sandbox, MatchSetupChoice.Default, 5));
            SceneManager.LoadScene(BootScene);
            yield return null;
            yield return ToMatch(null);
            SimDriverBehaviour d = Driver();
            World w = d.World;
            d.HumanAutopilot = false;
            d.TimeScale = 0;
            d.StepTicks((int)Math.Ceiling(3.0 * w.Config.SimHz));
            yield return Send(new GamepadState { leftStick = new Vector2(0f, 1f) });
            yield return Send(new GamepadState());
            Assert.AreEqual(ControlDevice.Gamepad, ControlBindings.ActiveDevice);

            // the map
            yield return Tap(GamepadButton.DpadUp);
            Assert.IsTrue(FullMap.IsOpen, "the cross up opens the map");
            FullMapView map = HudInteract.Instance.Map;
            float zoom = map.Zoom;
            InputSystem.QueueStateEvent(_pad, new GamepadState { rightTrigger = 1f });
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.Greater(map.Zoom, zoom, "RT zooms");
            yield return Send(new GamepadState());
            yield return Tap(GamepadButton.East);
            Assert.IsFalse(FullMap.IsOpen, "B closes the map");

            // no pointer for a controller
            yield return Tap(GamepadButton.DpadDown);
            Assert.IsFalse(HudInteract.Instance.HudFocus);

            // the scoreboard, while View is held
            Scoreboard board = UnityEngine.Object.FindAnyObjectByType<Scoreboard>();
            InputSystem.QueueStateEvent(_pad, new GamepadState().WithButton(GamepadButton.Select));
            yield return Until(() => board.IsOpen, 2f, "View shows the scoreboard");
            InputSystem.QueueStateEvent(_pad, new GamepadState());
            yield return Until(() => !board.IsOpen, 2f, "and hides it");

            // pause and back
            PauseMenu pm = d.GetComponent<PauseMenu>();
            yield return Tap(GamepadButton.Start);
            Assert.IsTrue(pm.IsOpen, "Menu pauses");
            yield return null;
            OneIsChosen("pause");
            yield return Tap(GamepadButton.East);
            yield return Until(() => !pm.IsOpen, 2f, "B goes back to the match");

            // the demo controls: another class
            yield return new WaitForSecondsRealtime(0.2f);
            yield return Tap(GamepadButton.DpadLeft);
            Assert.IsTrue(DemoPanel.IsOpen, "the cross left opens the demo controls");
            DemoPanelView view = d.GetComponent<DemoPanelView>();
            yield return null;
            Assert.IsNotNull(view.At, "one button is chosen");
            StringAssert.StartsWith("Class ", view.At.name);
            ClassId was = w.Actors[0].Cls;
            yield return Tap(was == ClassId.Healer ? GamepadButton.DpadLeft : GamepadButton.DpadRight);
            ClassId want = view.At.Button.Class;
            Assert.AreNotEqual(was, want);
            yield return Tap(GamepadButton.South);
            yield return WaitTicks(d, 600, () => w.Actors[0].Cls == want && w.Actors[0].Alive, "A plays as the chosen class");
            yield return Tap(GamepadButton.East);
            Assert.IsFalse(DemoPanel.IsOpen, "B closes the demo controls");

            // knocked out: choose a class and come back
            Damage.ApplyDamage(w, 0, 1e6, -1, w.X[0], w.Z[0]);
            yield return WaitTicks(d, 60, () => KnockedOutBoard.Shown, "the knocked-out board");
            yield return Tap(GamepadButton.DpadRight);
            yield return Tap(GamepadButton.DpadRight);
            OneIsChosen("knocked out");
            var tile = At.GetComponent<ClassTile>();
            Assert.IsNotNull(tile, "a class is chosen");
            ClassId next = tile.Class;
            yield return Tap(GamepadButton.South);
            yield return WaitTicks(d, 60 * 30, () => w.Actors[0].Alive, "back in the match");
            Assert.AreEqual(next, w.Actors[0].Cls);
            Assert.IsFalse(DemoPanel.IsOpen);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheResultsAndBackToTheMenu()
        {
            GameFlow.QueueMatch(PlayModes.ToChoice(MatchMode.Sandbox, MatchSetupChoice.Default, 5));
            SceneManager.LoadScene(BootScene);
            yield return null;
            yield return ToMatch(null);
            SimDriverBehaviour d = Driver();
            World w = d.World;
            d.TimeScale = 0;
            d.StepTicks(30);
            w.Match.Time = w.Config.MatchSeconds - 2.0 / w.Config.SimHz;
            w.Match.HillSeconds.Set(40, 20);
            d.StepTicks(4);
            Assert.AreEqual(MatchPhase.Ended, w.Match.Phase);
            ResultsScreen r = FlowDirector.Current.Results;
            yield return Until(() => r.IsVisible, 15f, "the results");
            yield return Tap(GamepadButton.DpadRight);
            yield return Until(() => At != null, 3f, "one button is chosen");
            OneIsChosen("results");
            var seen = new HashSet<GameObject> { At };
            for (int i = 0; i < 4; i++) { yield return Tap(GamepadButton.DpadRight); seen.Add(At); }
            for (int i = 0; i < 4; i++) { yield return Tap(GamepadButton.DpadLeft); seen.Add(At); }
            foreach (MenuItem it in new[] { r.PlayAgainItem, r.ChangeClassItem, r.MainMenuItem }) Assert.IsTrue(seen.Contains(it.gameObject), it.name + " is reached");
            for (int i = 0; i < 4 && At != r.MainMenuItem.gameObject; i++) yield return Tap(GamepadButton.DpadRight);
            for (int i = 0; i < 4 && At != r.MainMenuItem.gameObject; i++) yield return Tap(GamepadButton.DpadLeft);
            yield return Tap(GamepadButton.South);
            yield return Until(() => GameFlow.State == FlowState.Menu && FlowDirector.Current != null && FlowDirector.Current.MainMenu.IsVisible, 30f, "home again");
        }
    }
}
