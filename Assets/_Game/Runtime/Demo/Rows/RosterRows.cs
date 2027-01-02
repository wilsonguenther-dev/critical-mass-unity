using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Demo.Rows
{
    /// <summary>Lane 1's rows on the demo panel (class, enemies, freeze, health; Order 100 to 199). How to add one: docs/demo/HOOKS.md.</summary>
    public static class RosterRows
    {
        /// <summary>Why the new enemies stand there.</summary>
        public const string WaitWords = "New enemies wait until you close this.";

        internal static bool Pad => ControlBindings.ActiveDevice == ControlDevice.Gamepad;

        /// <summary>How to change class from the PLAY AS rows, for a controller or the keys (pure; tests).</summary>
        public static string SwitchWords(bool pad) => pad ? "Pick one to switch" : "Press 1 to 6 at any time";

        public static void Register()
        {
            // pad walk: both lines follow the device used last (a controller has no number keys; it picks a face here)
            AddPair("roster.play1", "PLAY AS", 100, c => "You are the " + KillWords.ClassName(c.World.Actors[c.Player].Cls) + ". " + SwitchWords(Pad) + ".",
                PlayAs(ClassId.Warrior), PlayAs(ClassId.Farmer)).Note = _ => SwitchWords(Pad);
            AddPair("roster.play2", "PLAY AS", 101, null, PlayAs(ClassId.Miner), PlayAs(ClassId.Demolitions));
            AddPair("roster.play3", "PLAY AS", 102, null, PlayAs(ClassId.Builder), PlayAs(ClassId.Healer));

            AddPair("roster.enemy1", "ENEMIES", 110, _ => "+ adds one a few steps in front of you. - takes it away.",
                Enemy(ClassId.Warrior), Enemy(ClassId.Farmer)).Note = _ => "+ adds one near you";
            AddPair("roster.enemy2", "ENEMIES", 111, null, Enemy(ClassId.Miner), Enemy(ClassId.Demolitions));
            AddPair("roster.enemy3", "ENEMIES", 112, null, Enemy(ClassId.Builder), Enemy(ClassId.Healer));
            AddPair("roster.enemies", "ENEMIES", 113, null,
                new DemoPanelButton("ADD ALL SIX", c => c.Send(new DemoCommand(DemoCommandKind.SpawnAllEnemies, DemoHooks.StandStill)), c => EnemiesIn(c.World) < ClassIds.All.Count),
                new DemoPanelButton("REMOVE ALL", c => c.Send(new DemoCommand(DemoCommandKind.RemoveAllEnemies)), c => EnemiesIn(c.World) > 0));
            AddPair("roster.others", "ENEMIES", 114, null,
                new DemoPanelButton(c => DemoHooks.OtherBotsCleared(c.World) ? "BRING BACK THE MATCH BOTS" : "CLEAR THE MATCH BOTS",
                    c => c.Send(new DemoCommand(DemoCommandKind.ClearOtherBots, DemoHooks.OtherBotsCleared(c.World) ? DemoHooks.BringBotsBack : 0)))).Under = _ => WaitWords;

            foreach (DemoPanelRow r in DemoPanelRows.All)
                if (r.Section == "PLAY AS") r.Look = DemoRowLook.ClassTiles;
                else if (r.Id == "roster.enemy1" || r.Id == "roster.enemy2" || r.Id == "roster.enemy3") r.Look = DemoRowLook.EnemyTiles;

            AddPair("roster.freeze", "BOTS", 120,
                c => DemoHooks.BotsFrozen(c.World) ? "Frozen: all bots, the kaiju and the clock. You can still move." : "All bots are moving.",
                new DemoPanelButton("MOVING", c => Freeze(c.World, false), c => DemoHooks.BotsFrozen(c.World)) { On = c => !DemoHooks.BotsFrozen(c.World) },
                new DemoPanelButton("FROZEN", c => Freeze(c.World, true), c => !DemoHooks.BotsFrozen(c.World)) { On = c => DemoHooks.BotsFrozen(c.World) }).Look = DemoRowLook.Aside;

            AddPair("roster.health", "HEALTH", 130, null,
                new DemoPanelButton("REFILL HEALTH", c => c.Send(new DemoCommand(DemoCommandKind.RefillHealth)))).Look = DemoRowLook.Aside;
        }

        /// <summary>Asks for the class; false when the match is over or this is not a sandbox match.</summary>
        public static bool Play(World w, int player, ClassId cls) => DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SwitchClass, 0, cls, player));

        /// <summary>Stops the bots, the Kaiju and the clock, or sets them going again.</summary>
        public static bool Freeze(World w, bool on) => DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.FreezeBots, on ? 1 : 0));

        static DemoPanelRow AddPair(string id, string section, int order, System.Func<DemoPanelContext, string> text, params DemoPanelButton[] buttons)
        {
            var row = new DemoPanelRow { Id = id, Section = section, Order = order, Text = text, Buttons = buttons };
            DemoPanelRows.Add(row);
            return row;
        }

        static DemoPanelButton PlayAs(ClassId cls)
        {
            string label = ((int)cls + 1) + " " + KillWords.ClassUpper[(int)cls];
            return new DemoPanelButton(label, c => Play(c.World, c.Player, cls),
                c => !c.World.Actors[c.Player].Alive || c.World.Actors[c.Player].Cls != cls)
                { Class = cls, On = c => c.World.Actors[c.Player].Cls == cls };
        }

        static DemoPanelButton Enemy(ClassId cls)
        {
            string add = "+ " + KillWords.ClassUpper[(int)cls], remove = "- " + KillWords.ClassUpper[(int)cls];
            return new DemoPanelButton(c => DemoHooks.EnemyIn(c.World, cls) ? remove : add,
                c => c.Send(new DemoCommand(DemoHooks.EnemyIn(c.World, cls) ? DemoCommandKind.RemoveEnemy : DemoCommandKind.SpawnEnemy, DemoHooks.StandStill, cls)))
                { Class = cls, On = c => DemoHooks.EnemyIn(c.World, cls) };
        }

        static int EnemiesIn(World w)
        {
            int n = 0;
            for (int i = 0; i < ClassIds.All.Count; i++) if (DemoHooks.EnemyIn(w, ClassIds.All[i])) n++;
            return n;
        }
    }

    /// <summary>
    /// Sandbox matches only: 1 to 6 change class and F2 freezes the bots, with the panel open or closed, and a BOTS FROZEN
    /// badge stands beside the open demo controls while they are frozen; a player never sees it. It only asks (DemoHooks.Queue)
    /// and reads; it never writes the World.
    /// </summary>
    [GameOverlay(Order = 98, Scope = OverlayScope.MatchOnly)]
    public sealed class RosterKeys : MonoBehaviour
    {

        SimDriverBehaviour _driver;
        HumanInputSource _input;
        /// <summary>In the same plain letters as the rest of the screen: in the heavy title face the S read as an I at this size.</summary>
        public const string FrozenWords = "BOTS FROZEN";

        Canvas _canvas;
        GameObject _badge;
        Text _hint;
        /// <summary>How to let them go: a controller has no F2 and does it on the demo controls.</summary>
        public const string LetGo = "F2 lets them move", LetGoPad = "Demo tools: pick Moving";

        /// <summary>A presenter's word with a presenter's key in it: only beside the open demo controls (pure; tests).</summary>
        public static bool BadgeDue(bool frozen, bool toolsOpen, bool loading) => frozen && toolsOpen && !loading;

        /// <summary>The badge is on screen (tests).</summary>
        public bool BadgeVisible => _badge != null && _badge.activeSelf;

        void Start()
        {
            _driver = GetComponent<SimDriverBehaviour>();
            _input = GetComponent<HumanInputSource>();
            if (_driver == null || !DemoHooks.On(_driver.World)) enabled = false;
        }

        void Update()
        {
            World w = _driver.World;
            if (w == null || !DemoHooks.On(w)) { ShowBadge(false); return; }
            ShowBadge(BadgeDue(DemoHooks.BotsFrozen(w), DemoPanel.IsOpen, LoadingScreen.IsOpen));
            if ((_input != null && _input.State.Paused) || LoadingScreen.IsOpen || w.Match.Phase == MatchPhase.Ended || Typing()) return;
            Keyboard kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f2Key.wasPressedThisFrame) RosterRows.Freeze(w, !DemoHooks.BotsFrozen(w));
            if (!NumbersAreFree(InputContext.Current, CriticalMass.Runtime.Hud.Mechanics.StationPanel.IsOpen)) return;
            int pick = Picked(kb);
            if (pick >= 0) RosterRows.Play(w, LocalSeat.Actor, ClassIds.All[pick]);
        }

        /// <summary>1 to 6 change class, except where they already do something else: watching (camera spots) and the open base
        /// station (buy).</summary>
        public static bool NumbersAreFree(InputContextKind at, bool stationOpen) => at != InputContextKind.Spectating && !stationOpen;

        static int Picked(Keyboard kb)
        {
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) return 0;
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) return 1;
            if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) return 2;
            if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) return 3;
            if (kb.digit5Key.wasPressedThisFrame || kb.numpad5Key.wasPressedThisFrame) return 4;
            if (kb.digit6Key.wasPressedThisFrame || kb.numpad6Key.wasPressedThisFrame) return 5;
            return -1;
        }

        /// <summary>A number typed into a box on the panel must not change the class.</summary>
        static bool Typing()
        {
            if (DemoPanel.IsOpen && GUIUtility.keyboardControl != 0) return true;
            EventSystem es = EventSystem.current;
            GameObject on = es != null ? es.currentSelectedGameObject : null;
            return on != null && on.GetComponent<InputField>() != null;
        }

        void ShowBadge(bool on)
        {
            if (!on)
            {
                if (_badge != null && _badge.activeSelf) _badge.SetActive(false);
                return;
            }
            if (_canvas == null) BuildBadge();
            FeedUi.Refresh(_canvas);
            var at = (RectTransform)_badge.transform;
            Rect z = DemoHudLayout.Of(DemoBox.Frozen, false, false);
            at.anchoredPosition = new Vector2(z.x, -z.y);
            at.localScale = new Vector3(DemoHudLayout.Zoom(DemoBox.Frozen), DemoHudLayout.Zoom(DemoBox.Frozen), 1f);
            HudText.Set(_hint, RosterRows.Pad ? LetGoPad : LetGo);
            if (!_badge.activeSelf) _badge.SetActive(true);
        }

        /// <summary>Top left, where the approved match screen has it.</summary>
        void BuildBadge()
        {
            _canvas = FeedUi.MakeCanvas(transform, "Bots Frozen Canvas", 21);
            Rect z = DemoHudLayout.Approved(DemoBox.Frozen, false, false);
            RectTransform rt = FeedUi.Anchored(_canvas.transform, "Bots Frozen", new Vector2(0f, 1f), z.x, -z.y, z.width, z.height);
            _badge = rt.gameObject;
            new DemoTray(rt, z.width, z.height, 14f).Ice();
            WoodSprites.Put(rt, "Flake", "hud-flake", 18f, 15f);
            bool bold = DemoHudLook.Bold;
            DemoHudUi.Words(rt, "Title", bold ? CMTokens.Lean : CMTokens.Ui, bold ? 38 : 30, DemoHudLook.Ice, TextAnchor.MiddleLeft, 74f, bold ? 38f : 37f, 212f, FrozenWords, bold ? 0f : -1f);
            _hint = DemoHudUi.Words(rt, "Hint", CMTokens.Ui, 18, DemoHudLook.Cream, TextAnchor.MiddleLeft, 76f, 60f, 210f, LetGo, bold ? 0f : 1.7f);
            HudZones.RegisterPanel(rt);
            HudKeepOut.Add(rt);
        }
    }
}
