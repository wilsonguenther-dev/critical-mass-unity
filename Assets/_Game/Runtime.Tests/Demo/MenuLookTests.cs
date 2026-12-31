using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The demo build's painted menus: words, letters, pictures, button states, the order the focus moves in, and a
    /// demo panel that shows every registered row. Where words sit is ScreenContainmentTests.</summary>
    public sealed class MenuLookTests
    {
        readonly List<GameObject> _made = new List<GameObject>();
        ClassId _class;

        [SetUp]
        public void SetUp()
        {
            _class = ClassSelect.SelectedClass;
            DemoBuild.On = true;
        }

        [TearDown]
        public void TearDown()
        {
            DemoBuild.On = false;
            foreach (GameObject go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
            ClassSelect.SelectedClass = _class;
            DemoPanelRows.Build();
        }

        GameObject Host()
        {
            var go = new GameObject("Menu Look Host", typeof(RectTransform));
            _made.Add(go);
            return go;
        }

        internal static World Sandbox()
        {
            MatchSetupChoice choice = PlayModes.ToChoice(MatchMode.Sandbox, MatchSetupChoice.Default, 5);
            return World.CreateWorld(MatchRequest.From(choice, 7).ToWorldOptions(GameConfig.CreateDefault()));
        }

        // ---- words ----

        [TestCase("CHANGE CLASS", "Change class")]
        [TestCase("PLAY AS DEMOLITIONIST", "Play as Demolitionist")]
        [TestCase("PRESS AGAIN: QUIT", "Press again: quit")]
        [TestCase("W A S D / ARROWS", "W A S D / arrows")]
        [TestCase("ADD A BOT", "Add a bot")]
        [TestCase("L SHIFT", "L Shift")]
        [TestCase("ENTER   PRESS      ESC   BACK", "Enter   Press      Esc   Back")]
        [TestCase("31 SOUNDS   ·   CC0 1.0", "31 sounds   ·   CC0 1.0")]
        [TestCase("FREEZE BOTS (F2)", "Freeze bots (F2)")]
        [TestCase("MVP", "MVP")]
        [TestCase("KO", "KO")]
        [TestCase("+10", "+10")]
        [TestCase("At 100 it turns on everyone.", "At 100 it turns on everyone.")]
        [TestCase("", "")]
        public void LoudWordsAreWrittenAsASentence(string said, string shown) => Assert.AreEqual(shown, MenuWords.Sentence(said));

        // ---- what a player can meet in a demo match ----

        [Test]
        public void ADemoMatchHasNoRelicsAndNoStoryCardUnlessItsSwitchIsOn()
        {
            World demo = Sandbox();
            Assert.IsFalse(Codex.RelicField.InMatch(demo));
            demo.Config.Depth.Demo.StoryRelics = true;
            Assert.IsTrue(Codex.RelicField.InMatch(demo), "the code is only switched off");
            World normal = World.CreateWorld(new WorldOptions { Config = GameConfig.CreateDefault(), Seed = 7, TeamSize = 1 });
            Assert.IsTrue(Codex.RelicField.InMatch(normal), "the full game keeps them");
        }

        [Test]
        public void NoNavyBoxAndNoShoutingOnTheScoreboardTheTipsAndTheNotices()
        {
            GameObject board = Host();
            var scores = board.AddComponent<Hud.Scoreboard>();
            scores.Build();
            Calm(board, "scoreboard");

            GameObject tips = Host();
            var tip = new Hud.Interact.Tooltip();
            tip.Build(tips.transform);
            tip.Show(this, "THE HILL", "Stand here to score.", "M", Vector2.zero, new Rect(-960f, -540f, 1920f, 1080f));
            Calm(tips, "tooltip");

            GameObject cards = Host();
            var card = new Hud.Interact.InfoCard();
            card.Build((RectTransform)cards.transform);
            card.Open("health", "HEALTH", "FARMER", new[] { "You heal at your base." }, "ESC  CLOSE");
            Calm(cards, "card");

            GameObject who = Host();
            var presence = who.AddComponent<Spectator.PlayerPresence>();
            typeof(Spectator.PlayerPresence).GetMethod("Build", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(presence, null);
            Calm(who, "notices");
        }

        [Test]
        public void TheEndScreenHasNoSeedAndNoMatchSizeInTheDemo()
        {
            Assert.AreEqual("", ResultsScreen.FooterWords(620455693, 5, 1, true));
            StringAssert.Contains("SEED 620455693", ResultsScreen.FooterWords(620455693, 16, 1, false));
            GameObject host = Host();
            var page = new ResultsBoard((RectTransform)host.transform);
            page.Bind(MatchResult.Azure, 200, 120, KaijuState.Azure, ClassId.Farmer, TeamId.Azure, 40);
            foreach (Text t in host.GetComponentsInChildren<Text>(true))
            {
                StringAssert.DoesNotMatch(@"(?i)\bseed\b|\d+\s*v\s*\d+", t.text, t.name);
            }
        }

        /// <summary>No box in the old navy, and no line of words in capitals only (names of keys and short codes may be).</summary>
        static void Calm(GameObject root, string what)
        {
            foreach (VectorShape s in root.GetComponentsInChildren<VectorShape>(true))
            {
                if (s.Hidden) continue;
                Assert.IsFalse(Near(s.FillColor, CMTokens.PanelNavy.Color) || Near(s.FillColor, CMTokens.VoidNavy.Color), what + ": " + s.name + " is navy");
            }
            foreach (Text t in root.GetComponentsInChildren<Text>(true))
                if (t.text.Count(char.IsLetter) > 4) Assert.IsTrue(t.text.Any(char.IsLower), what + ": " + t.text);
        }

        static bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;

        // ---- letters and pictures ----

        [Test]
        public void EveryPictureOfTheLookIsThereAndNamedOnce()
        {
            foreach (string part in WoodSprites.Parts.Keys) Assert.IsNotNull(WoodSprites.Get(part), part);
            foreach (string b in WoodSprites.Backdrops) Assert.IsNotNull(Resources.Load<Texture2D>(WoodSprites.Folder + b), b);
            foreach (ClassId c in ClassIds.All)
                foreach (string part in new[] { ClassRack.Figure(c), ClassRack.Head(c), ClassRack.Face(c) })
                    Assert.IsTrue(WoodSprites.Parts.ContainsKey(part), part);
        }

        [Test]
        public void EveryLetterOnTheMenusIsInItsTypefaceAndNoneIsTiny()
        {
            Assert.IsNotNull(CMTokens.Font(CMTokens.Chunky), "the menu typeface loads");
            MainMenu home = Host().AddComponent<MainMenu>();
            home.EnsureBuilt();
            PauseMenu pause = Host().AddComponent<PauseMenu>();
            pause.Build();
            ClassSelect pick = Host().AddComponent<ClassSelect>();
            pick.Build();
            DemoPanelView panel = Panel(Sandbox());
            int painted = 0;
            foreach (Canvas c in new[] { home.Canvas, pause.Canvas, pick.Canvas, panel.Canvas })
                foreach (Text t in c.GetComponentsInChildren<Text>(false))
                {
                    if (t.text.Length == 0) continue;
                    Assert.GreaterOrEqual(t.fontSize, 12, t.name + " '" + t.text + "'");
                    if (t.font != CMTokens.Font(CMTokens.Chunky)) continue;
                    painted++;
                    foreach (char ch in t.text)
                        Assert.IsTrue(ch == '\n' || ch >= ' ' && ch <= '~' || "·×…–—‘’“”•°é".IndexOf(ch) >= 0, "'" + ch + "' in '" + t.text + "'");
                }
            Assert.Greater(painted, 30, "the menus wear the look");
        }

        [Test]
        public void ANormalBuildWearsNoneOfIt()
        {
            DemoBuild.On = false;
            PauseMenu p = Host().AddComponent<PauseMenu>();
            p.Build();
            Assert.IsEmpty(p.Canvas.GetComponentsInChildren<WoodSkin>(true));
            Assert.IsFalse(p.Canvas.GetComponentsInChildren<Text>(true).Any(t => t.font == CMTokens.Font(CMTokens.Chunky)));
            GameObject results = Host(), loading = Host(), select = Host();
            results.AddComponent<ResultsScreen>().EnsureBuilt();
            Call(loading.AddComponent<LoadingScreen>(), "Build");
            select.AddComponent<ClassSelect>().Build();
            foreach (GameObject go in new[] { results, loading, select })
            {
                Assert.IsEmpty(go.GetComponentsInChildren<WoodSkin>(true));
                Assert.IsFalse(go.GetComponentsInChildren<Image>(true).Any(i => i.sprite != null), "no painted part");
            }
        }

        static void Call(object on, string method) =>
            on.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(on, null);

        internal static GameObject RespawnPage(ClassSelect c) =>
            ((RectTransform)typeof(ClassSelect).GetField("_respawnPage", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(c)).gameObject;

        // ---- the screens around a fight ----

        [Test]
        public void TheKnockedOutBoardIsPaintedAndLeavesTheFightInView()
        {
            ClassSelect c = Host().AddComponent<ClassSelect>();
            c.Build();
            GameObject page = RespawnPage(c);
            page.SetActive(true);
            Assert.IsEmpty(page.GetComponentsInChildren<Image>(true).Where(i => i.sprite == null), "no wash");
            var corners = new Vector3[4];
            var top = (RectTransform)page.transform;
            foreach (Image part in page.GetComponentsInChildren<Image>(true))
            {
                part.rectTransform.GetWorldCorners(corners);
                float y = top.rect.yMax - top.InverseTransformPoint(corners[1]).y;
                Assert.Greater(y, 455f, part.name + " stays in the lower part of the screen");
            }
            // The six classes, each a plank of its own (WoodSkin draws the focus ring, not the old card's ClassTile.Ring) with its
            // face and its key's number, and no ring before anybody points at one.
            ClassTile[] tiles = page.GetComponentsInChildren<ClassTile>(true);
            CollectionAssert.AreEqual(ClassIds.All, tiles.Select(t => t.Class));
            for (int i = 0; i < tiles.Length; i++)
            {
                ClassTile t = tiles[i];
                var skin = t.GetComponent<WoodSkin>();
                Assert.IsNotNull(skin, t.name);
                Assert.IsNotNull(t.Painted, t.name + " shows the focus");
                Assert.IsNotNull(t.Submitted, t.name + " can be picked");
                Assert.IsFalse(skin.Pointed, t.name);
                Assert.IsFalse(t.transform.Find("Ring").gameObject.activeSelf, t.name);
                Assert.IsNotNull(t.transform.Find("Head").GetComponent<Image>().sprite, t.name);
                Assert.AreEqual((i + 1).ToString(), t.transform.Find("Number").GetComponent<Text>().text);
            }
        }

        [Test]
        public void TheResultsAreOnePageWithoutTabsAndPlayAgainIsTheGoldPlank()
        {
            ResultsScreen r = Host().AddComponent<ResultsScreen>();
            r.EnsureBuilt();
            Assert.IsNotNull(r.Board);
            r.ShowTab(ResultsTab.Rewards);
            Assert.AreEqual(ResultsTab.Summary, r.ActiveTab, "there is no other page to go to");
            foreach (ResultsTab tab in new[] { ResultsTab.Summary, ResultsTab.Story, ResultsTab.Rewards, ResultsTab.Achievements, ResultsTab.Highlights })
                Assert.IsNull(r.TabItem(tab), tab.ToString());
            Assert.AreEqual(3, r.GetComponentsInChildren<MenuItem>(true).Length, "play again, change class, home");
            Assert.IsFalse(r.ChangeClassItem.GetComponentInChildren<WoodSkin>(true).Gold);
            Assert.IsFalse(r.MainMenuItem.GetComponentInChildren<WoodSkin>(true).Gold);
            Assert.IsTrue(r.PlayAgainItem.GetComponentInChildren<WoodSkin>(true).Gold, "PLAY AGAIN is the gold plank");
        }

        [Test]
        public void ClassSelectHasNoHowToPlayPage()
        {
            ClassSelect c = Host().AddComponent<ClassSelect>();
            c.Build();
            ClassSelect.ShowSetup(TeamId.Azure);
            foreach (UnityEngine.UI.Text t in c.GetComponentsInChildren<UnityEngine.UI.Text>(true)) StringAssert.DoesNotContain("how to play", t.text.ToLowerInvariant());
            typeof(ClassSelect).GetMethod("OpenHowTo", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(c, null);
            Assert.IsFalse(CriticalMass.Runtime.Menus.Characters.CharactersScreen.IsOpenNow);
        }

        // ---- button states ----

        [Test]
        public void AButtonLiftsWhenPointedAtSinksWhenPressedAndTurnsGoldWhenChosen()
        {
            PauseMenu p = Host().AddComponent<PauseMenu>();
            p.Build();
            WoodSkin resume = p.RootItems[0].GetComponentInChildren<WoodSkin>(true), other = p.RootItems[1].GetComponentInChildren<WoodSkin>(true);
            Assert.IsTrue(resume.Gold, "one gold button on a page: the one to press");
            Assert.IsFalse(other.Gold);
            other.Paint(false, false, false);
            Assert.AreEqual(0f, other.Shift);
            other.Paint(true, false, false);
            Assert.AreEqual(WoodSkin.Lift, other.Shift);
            Assert.IsTrue(other.Pointed);
            other.Paint(true, true, false);
            Assert.AreEqual(-WoodSkin.Press, other.Shift);
        }

        // ---- the order the focus moves in ----

        static void GoesDown(IReadOnlyList<Selectable> items, string where)
        {
            for (int i = 0; i + 1 < items.Count; i++)
            {
                Assert.AreSame(items[i + 1], items[i].navigation.selectOnDown, where + ": down from " + items[i].name);
                Assert.AreSame(items[i], items[i + 1].navigation.selectOnUp, where + ": up from " + items[i + 1].name);
            }
        }

        [Test]
        public void TheFocusFollowsWhatTheEyeSees()
        {
            MainMenu home = Host().AddComponent<MainMenu>();
            home.EnsureBuilt();
            var signs = home.Canvas.GetComponentsInChildren<MenuItem>(false).OrderByDescending(i => i.transform.position.y).ToArray();
            Assert.AreSame(home.PlayItem, signs[0]);
            GoesDown(signs, "main menu");

            PauseMenu pause = Host().AddComponent<PauseMenu>();
            pause.Build();
            GoesDown(pause.RootItems.ToArray(), "pause");

            GameObject at = Host();
            at.AddComponent<ClassSelect>().Build();
            ClassSelect pick = ClassSelect.ShowSetup(TeamId.Azure);
            Assert.AreEqual(ClassIds.All.Count, pick.Rack.Tiles.Count);
            for (int i = 0; i < pick.Rack.Tiles.Count; i++)
            {
                Navigation n = pick.Rack.Tiles[i].navigation;
                if (i + 1 < pick.Rack.Tiles.Count) Assert.AreSame(pick.Rack.Tiles[i + 1], n.selectOnRight, "right from column " + i);
                Assert.AreSame(pick.ConfirmItem, n.selectOnDown, "down from column " + i);
            }
            pick.FocusClass(ClassId.Miner);
            Assert.AreEqual(ClassId.Miner, pick.Rack.Chosen);
            Assert.AreEqual("Play as Miner", pick.ConfirmItem.Label.text);
            Assert.AreSame(pick.Rack.Tiles[(int)ClassId.Miner], pick.ConfirmItem.navigation.selectOnUp, "up goes back to the chosen class");
            Assert.AreSame(pick.BackItem, pick.ConfirmItem.navigation.selectOnRight);
            Assert.AreSame(pick.ConfirmItem, pick.BackItem.navigation.selectOnLeft);
        }

        // ---- the demo panel ----

        DemoPanelView Panel(World w, System.Action close = null)
        {
            DemoPanelRows.Build();
            DemoPanelView v = Host().AddComponent<DemoPanelView>();
            v.Build(new DemoPanelContext { World = w }, close);
            v.Show(true);
            return v;
        }

        [Test]
        public void ThePanelHasAKeyForEveryButtonOfEveryRowAndFitsTheScreen()
        {
            DemoPanelView v = Panel(Sandbox());
            DemoPanelButton[] all = DemoPanelRows.All.SelectMany(r => r.Buttons).Where(b => !b.Reading).ToArray();
            CollectionAssert.AreEquivalent(all, v.Keys.Where(k => k.Button != null).Select(k => k.Button).ToArray());
            Assert.LessOrEqual(v.ContentEnd, 1080f, "all of it shows without scrolling");
            Assert.IsEmpty(v.Canvas.GetComponentsInChildren<ScrollRect>(true));
        }

        [Test]
        public void ThePanelNeverTakesTheKeyboardOrTheControllerFromTheFight()
        {
            Assert.IsEmpty(Panel(Sandbox()).Canvas.GetComponentsInChildren<Selectable>(true));
        }

        [Test]
        public void AClickPressesARestingKeyDoesNotAndTheCrossCloses()
        {
            World w = Sandbox();
            int closed = 0;
            DemoPanelView v = Panel(w, () => closed++);
            DemoPanelContext c = new DemoPanelContext { World = w };
            var click = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
            DemoPanelKey empty = v.Keys.Single(k => k.Button != null && k.Button.Label(c) == "EMPTY");
            Assert.IsFalse(empty.Usable, "nothing to empty");
            empty.OnPointerClick(click);
            Assert.AreEqual(0, w.Demo.QueueCount);
            v.Keys.Single(k => k.Button != null && k.Button.Label(c) == "HATCH NOW").OnPointerClick(click);
            Assert.AreEqual(1, w.Demo.QueueCount);
            v.CloseKey.OnPointerClick(click);
            Assert.AreEqual(1, closed);
        }

        [Test]
        public void HoldingPlusTenSetsFiveHundredBiomassInUnderThreeSeconds()
        {
            World w = Sandbox();
            DemoPanelView v = Panel(w);
            var c = new DemoPanelContext { World = w };
            int me = c.Player;
            DemoPanelKey Key(string words) => v.Keys.Single(k => k.Button?.Hold != null && k.Button.Label(c) == words);   // corruption has a +10 too
            var left = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
            InputFrame still = SimInput.EmptyInput(), scratch = SimInput.EmptyInput();

            // Holds one key at 60 pictures and 30 match ticks a second until the load is what we want; returns the seconds it took.
            float Hold(DemoPanelKey k, int want)
            {
                k.OnPointerEnter(left);
                k.OnPointerDown(left);
                float from = Time.unscaledTime;
                int frame = 0;
                for (; frame < 600 && DemoHooks.CarryLoad(w, me) != want; frame++)
                {
                    k.Step(from + frame / 60f);
                    if (frame % 2 == 1) MatchTick.Advance(w, still, scratch);
                }
                k.OnPointerUp(left);
                k.OnPointerClick(left);
                MatchTick.Advance(w, still, scratch);
                Assert.AreEqual(want, DemoHooks.CarryLoad(w, me), "letting go adds nothing more");
                return frame / 60f;
            }

            Assert.Less(Hold(Key("+10"), 500), 3f);
            Assert.Less(Hold(Key("-10"), 0), 3f);
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SetBiomass, 3, actor: me));
            MatchTick.Advance(w, still, scratch);
            v.Refresh();
            Assert.Less(Hold(Key("+10"), 500), 3f, "it finds the round number from any start");

            // a quick press is still one step
            DemoPanelKey one = Key("+1");
            one.OnPointerEnter(left);
            one.OnPointerDown(left);
            one.Step(Time.unscaledTime);
            one.OnPointerUp(left);
            one.OnPointerClick(left);
            MatchTick.Advance(w, still, scratch);
            Assert.AreEqual(501, DemoHooks.CarryLoad(w, me));
        }

        [Test]
        public void ThePanelMarksTheClassInPlay()
        {
            World w = Sandbox();
            DemoPanelView v = Panel(w);
            DemoPanelKey[] tiles = v.Keys.Where(k => k.name.StartsWith("Class ")).ToArray();
            Assert.AreEqual(ClassIds.All.Count, tiles.Length);
            Assert.AreEqual(w.Actors[new DemoPanelContext { World = w }.Player].Cls, tiles.Single(k => k.Skin.Gold).Button.Class);
        }
    }
}
