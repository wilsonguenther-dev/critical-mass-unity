using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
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
            BoldFocus.On = BoldFocus.Default;
            MenuLook.WoodMenus = MenuLook.WoodMatch = false;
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
        [TestCase("MOUSE (3RD PERSON)", "Mouse (3rd person)")]
        [TestCase("SECOND 2ND, F2, R1", "Second 2nd, F2, R1")]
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
            foreach (string p in BoldLook.Pictures()) Assert.IsNotNull(Resources.Load<Texture2D>(WoodSprites.Folder + p), p);
            foreach (ClassId c in ClassIds.All)
                foreach (string part in new[] { ClassRack.Figure(c), ClassRack.Head(c), ClassRack.Face(c) })
                    Assert.IsTrue(WoodSprites.Parts.ContainsKey(part), part);
        }

        [Test]
        public void EveryLetterOnTheMenusIsInItsTypefaceAndNoneIsTiny([Values] bool wood)
        {
            MenuLook.WoodMenus = wood;
            Font letters = CMTokens.Font(wood ? CMTokens.Chunky : CMTokens.Lean);
            Assert.IsNotNull(letters, "the menu typeface loads");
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
                    if (t.font != letters) continue;
                    painted++;
                    foreach (char ch in t.text)
                        Assert.IsTrue(ch == '\n' || ch >= ' ' && ch <= '~' || "·×…–—‘’“”•°é".IndexOf(ch) >= 0, "'" + ch + "' in '" + t.text + "'");
                }
            Assert.Greater(painted, 20, "the menus wear the look");
        }

        [Test]
        public void ANormalBuildWearsNoneOfIt()
        {
            DemoBuild.On = false;
            PauseMenu p = Host().AddComponent<PauseMenu>();
            p.Build();
            Assert.IsEmpty(p.Canvas.GetComponentsInChildren<ButtonSkin>(true));
            Assert.IsFalse(p.Canvas.GetComponentsInChildren<Text>(true).Any(t => t.font == CMTokens.Font(CMTokens.Chunky) || t.font == CMTokens.Font(CMTokens.Lean)));
            GameObject results = Host(), loading = Host(), select = Host();
            results.AddComponent<ResultsScreen>().EnsureBuilt();
            Call(loading.AddComponent<LoadingScreen>(), "Build");
            select.AddComponent<ClassSelect>().Build();
            foreach (GameObject go in new[] { results, loading, select })
            {
                Assert.IsEmpty(go.GetComponentsInChildren<ButtonSkin>(true));
                Assert.IsEmpty(go.GetComponentsInChildren<BoldShape>(true));
                Assert.IsFalse(go.GetComponentsInChildren<Image>(true).Any(i => i.sprite != null), "no painted part");
            }
        }

        static void Call(object on, string method) =>
            on.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(on, null);

        internal static GameObject RespawnPage(ClassSelect c) =>
            ((RectTransform)typeof(ClassSelect).GetField("_respawnPage", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(c)).gameObject;

        // ---- the screens around a fight ----

        [Test]
        public void TheKnockedOutBoardLeavesTheFightInView([Values] bool wood)
        {
            MenuLook.WoodMatch = wood;
            ClassSelect c = Host().AddComponent<ClassSelect>();
            c.Build();
            GameObject page = RespawnPage(c);
            page.SetActive(true);
            Assert.IsEmpty(page.GetComponentsInChildren<Image>(true).Where(i => i.sprite == null), "no wash");
            var corners = new Vector3[4];
            var top = (RectTransform)page.transform;
            foreach (Graphic part in page.GetComponentsInChildren<Graphic>(true).Where(g => g is Image || g is BoldShape))
            {
                part.rectTransform.GetWorldCorners(corners);
                float y = top.rect.yMax - top.InverseTransformPoint(corners[1]).y;
                Assert.Greater(y, 455f, part.name + " stays in the lower part of the screen");
            }
            // The six classes, each a tile of its own (its skin draws the focus ring, not the old card's ClassTile.Ring) with its
            // face and its key's number, and no ring before anybody points at one.
            ClassTile[] tiles = page.GetComponentsInChildren<ClassTile>(true);
            CollectionAssert.AreEqual(ClassIds.All, tiles.Select(t => t.Class));
            for (int i = 0; i < tiles.Length; i++)
            {
                ClassTile t = tiles[i];
                var skin = t.GetComponent<ButtonSkin>();
                Assert.IsNotNull(skin, t.name);
                Assert.IsNotNull(t.Painted, t.name + " shows the focus");
                Assert.IsNotNull(t.Submitted, t.name + " can be picked");
                Assert.IsFalse(skin.Pointed, t.name);
                if (wood) Assert.IsFalse(t.transform.Find("Ring").gameObject.activeSelf, t.name);
                else Assert.AreEqual(0f, ((MatchSkin)skin).Plate.RingPx, t.name);
                Assert.IsNotNull(t.transform.Find("Head").GetComponent<Image>().sprite, t.name);
                Assert.AreEqual((i + 1).ToString(), t.transform.Find("Number").GetComponent<Text>().text);
            }
        }

        [Test]
        public void TheResultsAreOnePageWithoutTabsAndPlayAgainIsTheGoldButton([Values] bool wood)
        {
            MenuLook.WoodMenus = wood;
            ResultsScreen r = Host().AddComponent<ResultsScreen>();
            r.EnsureBuilt();
            Assert.IsNotNull(r.Board);
            r.ShowTab(ResultsTab.Rewards);
            Assert.AreEqual(ResultsTab.Summary, r.ActiveTab, "there is no other page to go to");
            foreach (ResultsTab tab in new[] { ResultsTab.Summary, ResultsTab.Story, ResultsTab.Rewards, ResultsTab.Achievements, ResultsTab.Highlights })
                Assert.IsNull(r.TabItem(tab), tab.ToString());
            Assert.AreEqual(3, r.GetComponentsInChildren<MenuItem>(true).Length, "play again, change class, home");
            Assert.IsFalse(r.ChangeClassItem.GetComponentInChildren<ButtonSkin>(true).Gold);
            Assert.IsFalse(r.MainMenuItem.GetComponentInChildren<ButtonSkin>(true).Gold);
            Assert.IsTrue(r.PlayAgainItem.GetComponentInChildren<ButtonSkin>(true).Gold, "PLAY AGAIN is the gold button");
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
        public void AButtonLiftsWhenPointedAtSinksWhenPressedAndTurnsGoldWhenChosen([Values] bool wood)
        {
            MenuLook.WoodMenus = wood;
            PauseMenu p = Host().AddComponent<PauseMenu>();
            p.Build();
            ButtonSkin resume = p.RootItems[0].GetComponentInChildren<ButtonSkin>(true), other = p.RootItems[1].GetComponentInChildren<ButtonSkin>(true);
            Assert.IsTrue(resume.Gold, "one gold button on a page: the one to press");
            Assert.IsFalse(other.Gold);
            other.Paint(false, false, false);
            Assert.AreEqual(0f, other.Shift);
            other.Paint(true, false, false);
            Assert.AreEqual(wood ? WoodSkin.Lift : BoldSkin.Lift, other.Shift);
            Assert.IsTrue(other.Pointed);
            other.Paint(true, true, false);
            Assert.AreEqual(wood ? -WoodSkin.Press : -BoldSkin.Press, other.Shift);
            other.SetChosen(true);
            Assert.IsTrue(other.Gold, "chosen is gold");
        }

        // ---- the bold look and its switch ----

        [Test]
        public void TheBoldMenusHaveNoWoodInThemAndTheSwitchBringsItBack([Values] bool wood)
        {
            MenuLook.WoodMenus = wood;
            GameObject main = Host(), pause = Host(), results = Host(), credits = Host(), loading = Host();
            main.AddComponent<MainMenu>().EnsureBuilt();
            pause.AddComponent<PauseMenu>().Build();
            results.AddComponent<ResultsScreen>().EnsureBuilt();
            Call(credits.AddComponent<Credits>(), "Build");
            Call(loading.AddComponent<LoadingScreen>(), "Build");
            foreach (GameObject go in new[] { main, pause, results, credits, loading })
            {
                int planks = go.GetComponentsInChildren<Image>(true).Count(i => i.sprite != null && !i.sprite.name.StartsWith("hud-"));
                int plates = go.GetComponentsInChildren<BoldShape>(true).Length;
                Assert.IsTrue(wood ? planks > 0 && plates == 0 : planks == 0 && plates > 0, $"{go.transform.GetChild(0).name}: {planks} planks, {plates} plates");
            }
            Assert.IsFalse(MenuLook.Building);
            Assert.IsFalse(MenuLook.Bold, "no screen leaves the look open");
        }

        [Test]
        public void EverythingShownDuringAMatchFollowsItsOwnSwitch([Values] bool wood)
        {
            MenuLook.WoodMatch = wood;
            MenuLook.WoodMenus = !wood;   // the menus' switch says the opposite and changes nothing here
            ClassSelect c = Host().AddComponent<ClassSelect>();
            c.Build();
            GameObject board = Host();
            board.AddComponent<Hud.Scoreboard>().Build();
            foreach (GameObject go in new[] { RespawnPage(c), Panel(Sandbox()).gameObject, board })
            {
                Text[] words = go.GetComponentsInChildren<Text>(true);
                Assert.AreEqual(wood, go.GetComponentsInChildren<BoldShape>(true).Length == 0, go.name);
                Assert.AreEqual(wood, !words.Any(t => t.font == CMTokens.Font(CMTokens.Lean)), go.name);
                Assert.AreEqual(wood, words.Any(t => t.font == CMTokens.Font(CMTokens.Chunky)), go.name);
                string[] timber = { "wood-", "gold-", "red-", "board-", "tile-", "paper", "nail", "panel", "hud-tray" };
                Assert.AreEqual(wood, go.GetComponentsInChildren<Image>(true).Any(i => i.sprite != null && timber.Any(p => i.sprite.name.StartsWith(p))), go.name + " painted parts");
            }
        }

        [Test]
        public void ABoldButtonShowsARingForTheKeysAndNoneForTheMouse()
        {
            Assert.IsTrue(BoldFocus.Default, "the owners said yes to the new outline; this is the look before it");
            BoldFocus.On = false;
            bool was = MenuItem.PointerNavigated;
            ControlDevice device = ControlBindings.ActiveDevice;
            try
            {
                ControlBindings.SetActiveDevice(ControlDevice.KeyboardMouse);
                PauseMenu p = Host().AddComponent<PauseMenu>();
                p.Build();
                BoldSkin s = p.RootItems[1].GetComponent<BoldSkin>();
                s.Paint(false, false, false);
                Assert.AreEqual(0f, s.Plate.RingPx);
                Assert.IsFalse(s.Plate.Marked);
                MenuItem.PointerNavigated = false;
                s.Paint(true, false, false);
                Assert.AreEqual(20f, s.Plate.RingPx, "keys and controller");
                Assert.IsFalse(s.Plate.Thin);
                Assert.IsTrue(s.Plate.Marked);
                MenuItem.PointerNavigated = true;
                s.Paint(true, false, false);
                Assert.AreEqual(0f, s.Plate.RingPx, "the mouse shows where it is by itself");
                Assert.IsTrue(s.Plate.Marked);
                s.Paint(true, true, false);
                Assert.IsTrue(s.Plate.Marked);
                Assert.AreEqual(Vector3.one, s.transform.localScale, "nothing grows or shrinks");
                s.Paint(true, false, true);
                Assert.AreEqual(0f, s.Shift, "a resting button does not move");
                Assert.IsFalse(s.Plate.Marked);
                MenuItem.PointerNavigated = false;
                p.ShowSettings(PauseMenu.Tab.Audio);
                BoldSkin tab = p.Canvas.GetComponentsInChildren<BoldSkin>(true).First(t => t.Tab);
                tab.Paint(true, false, false);
                Assert.AreEqual(11f, tab.Plate.RingPx, "a small button has a small ring");
            }
            finally
            {
                MenuItem.PointerNavigated = was;
                ControlBindings.SetActiveDevice(device);
            }
        }

        [Test]
        public void OneCreamOutlineMarksTheChosenItemWithEveryDeviceAndGoldNeverDoes([Values] bool pointer)
        {
            bool was = MenuItem.PointerNavigated;
            BoldFocus.On = true;
            try
            {
                PauseMenu p = Host().AddComponent<PauseMenu>();
                p.Build();
                MenuItem.PointerNavigated = pointer;
                BoldSkin s = p.RootItems[1].GetComponent<BoldSkin>();
                s.Paint(false, false, false);
                Assert.AreEqual(0f, s.Plate.RingPx);
                Assert.AreEqual(1f, s.transform.localScale.x);
                s.Paint(true, false, false);
                Assert.AreEqual(BoldShape.RingWide, s.Plate.RingPx);
                Assert.IsFalse(s.Gold);
                Assert.IsFalse(s.Plate.Marked);
                float grown = s.transform.localScale.x;
                Assert.Greater(grown, 1f);
                Assert.LessOrEqual(grown, ButtonSkin.Grown);
                s.Paint(true, true, false);
                Assert.AreEqual(ButtonSkin.Pushed, s.transform.localScale.x, 1e-4f);
                s.Paint(true, false, true);
                Assert.AreEqual(0f, s.Shift, "a resting button does not move");
                Assert.AreEqual(0f, s.Plate.RingPx);
            }
            finally { MenuItem.PointerNavigated = was; }
        }

        [Test]
        public void AnOpenTabIsGoldOrWithTheNewLookUnderlined([Values] bool look)
        {
            BoldFocus.On = look;
            PauseMenu p = Host().AddComponent<PauseMenu>();
            p.Build();
            p.ShowSettings(PauseMenu.Tab.Audio);
            BoldSkin[] tabs = p.Canvas.GetComponentsInChildren<BoldSkin>(true).Where(s => s.Tab).ToArray();
            Assert.GreaterOrEqual(tabs.Length, 4);
            Assert.AreEqual(look ? 1 : 0, tabs.Count(s => s.Plate.Under > 0f));
            Assert.AreEqual(look ? 0 : 1, tabs.Count(s => s.Gold));
        }

        [Test]
        public void EveryLetterOfTheBoldLookStandsOutFourAndAHalfTimes()
        {
            foreach (BoldPaint p in new[] { BoldLook.Navy, BoldLook.Pointed, BoldLook.Pressed, BoldLook.Azure, BoldLook.Crimson })
                Assert.GreaterOrEqual(Contrast(BoldLook.Cream, p.Face), 4.5f);
            foreach (BoldPaint p in new[] { BoldLook.Gold, BoldLook.GoldPointed, BoldLook.GoldPressed })
                Assert.GreaterOrEqual(Contrast(BoldLook.OnGold, p.Facet), 4.5f);
            Assert.GreaterOrEqual(Contrast(BoldLook.Resting, BoldLook.NotReady.Face), 4.5f);
            Assert.GreaterOrEqual(Contrast(BoldLook.Heading, BoldLook.Navy.Face), 4.5f);
            // the match: its buttons, its boards and the quiet, icy and orange words
            Assert.GreaterOrEqual(Contrast(BoldLook.Cream, MatchSkin.ButtonPaint.Face), 4.5f);
            Assert.GreaterOrEqual(Contrast(MatchSkin.RestLetters, MatchSkin.RestPaint.Face), 4.5f);
            foreach (Color c in new[] { BoldLook.Cream, BoldLook.Soft, BoldLook.Danger, Hud.DemoHudLook.Ice, Hud.DemoHudLook.Low })
                Assert.GreaterOrEqual(Contrast(c, BoldLook.Navy.Face), 4.5f, c.ToString());
        }

        static float Contrast(Color a, Color b)
        {
            float x = Light(a), y = Light(b);
            return (Mathf.Max(x, y) + 0.05f) / (Mathf.Min(x, y) + 0.05f);
        }

        static float Light(Color c) => 0.2126f * Linear(c.r) + 0.7152f * Linear(c.g) + 0.0722f * Linear(c.b);
        static float Linear(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);

        [Test]
        public void TheHillFillsEveryWindowWithoutBeingStretched()
        {
            const float Picture = 2544f / 1080f;
            foreach (float window in new[] { 4f / 3f, 1.6f, 1366f / 768f, 16f / 9f, 21f / 9f, 32f / 9f })
                foreach (Vector3 look in new[] { new Vector3(0.19f, 0f, 1f), new Vector3(0.67f, 0f, 1f), new Vector3(0.41f, 1f, 1.1f) })
                {
                    Rect r = HillView.Part(window, Picture, look);
                    Assert.AreEqual(window, r.width * Picture / r.height, 0.001f, "not stretched at " + window);
                    Assert.IsTrue(r.x >= 0f && r.y >= 0f && r.x + r.width <= 1.0001f && r.y + r.height <= 1.0001f, "no empty edge at " + window);
                }
        }

        [Test]
        public void APlateAndItsSideAreOneOutline()
        {
            var plate = new List<Vector2> { new Vector2(-1f, 0f), new Vector2(9f, 0f), new Vector2(11f, 10f), new Vector2(1f, 10f) };
            var hull = new List<Vector2>();
            BoldShape.Sweep(plate, 3f, hull);
            CollectionAssert.AreEquivalent(new[] { new Vector2(-1f, -3f), new Vector2(9f, -3f), new Vector2(11f, 7f), new Vector2(11f, 10f), new Vector2(1f, 10f), new Vector2(-1f, 0f) }, hull, "the right edge leans out, so its lower copy shows");
        }

        /// <summary>From 1 to 99 parts of a hundred: each team's words are inside its own colour, clear of the border, and off each other.</summary>
        [Test]
        public void TheHillBarsWordsStandClearInTheirOwnColourAtEverySplit([Values] bool wood)
        {
            MenuLook.WoodMenus = wood;
            ResultsScreen r = Host().AddComponent<ResultsScreen>();
            r.EnsureBuilt();
            Transform page = r.Board.AzureSeconds.transform.parent;
            RectTransform Part(string name) => (RectTransform)page.Find(name);
            for (int a = 0; a <= 100; a++)
            {
                r.Board.Bind(a > 50 ? MatchResult.Azure : a < 50 ? MatchResult.Crimson : MatchResult.Draw, a * 4.66, (100 - a) * 4.66, KaijuState.Egg, ClassId.Miner, TeamId.Azure, 9);
                Rect bar = Of(Part("Hill Bar"));
                Rect line = Of(Part("Hill Bar Cut"));
                float cut = line.center.x, share = bar.width * a / 100f;
                if (a >= 45 && a <= 55) Assert.AreEqual(share, cut - bar.xMin, 6f, a + ": the cut is where the seconds say while the words allow it");
                if (a != 50) Assert.AreEqual(a > 50, cut > bar.center.x, a + ": the longer part is the winner's");
                foreach (bool azure in new[] { true, false })
                {
                    Text t = azure ? r.Board.AzureSeconds : r.Board.CrimsonSeconds;
                    StringAssert.IsMatch(azure ? "^Azure [0-9]+ seconds?$" : "^Crimson [0-9]+ seconds?$", t.text);
                    Rect words = Words(t, azure), home = azure ? Rect.MinMaxRect(bar.xMin, bar.yMin, cut, bar.yMax) : Rect.MinMaxRect(cut, bar.yMin, bar.xMax, bar.yMax);
                    const float clear = ResultsBoard.Clear - 1f;
                    Assert.GreaterOrEqual(words.xMin - home.xMin, clear, a + " left");
                    Assert.GreaterOrEqual(home.xMax - words.xMax, clear, a + " right");
                }
            }
            Assert.AreEqual(0.5f, ResultsBoard.Share(0.3, 0.4), "nobody held it: the bar is cut in the middle");

            void Says(double azure, double crimson, string a, string c)
            {
                r.Board.Bind(MatchResult.Azure, azure, crimson, KaijuState.Egg, ClassId.Miner, TeamId.Azure, 9);
                Assert.AreEqual((a, c), (r.Board.AzureSeconds.text, r.Board.CrimsonSeconds.text));
            }
            Says(210, 190, "Azure 210 seconds", "Crimson 190 seconds");
            Says(267, 137, "Azure 267 seconds", "Crimson 137 seconds");
            Says(114, 321, "Azure 114 seconds", "Crimson 321 seconds");
            Says(466, 0, "Azure 466 seconds", "Crimson 0 seconds");
            Says(0, 0, "Azure 0 seconds", "Crimson 0 seconds");
            Says(300, 1, "Azure 300 seconds", "Crimson 1 second");
        }

        static Rect Of(RectTransform t) => new Rect(t.anchoredPosition.x - t.sizeDelta.x * t.pivot.x, t.anchoredPosition.y - t.sizeDelta.y * t.pivot.y, t.sizeDelta.x, t.sizeDelta.y);

        /// <summary>Where a line's letters are, from its box, its alignment and its measured width.</summary>
        static Rect Words(Text t, bool left)
        {
            Rect box = Of(t.rectTransform);
            float w = Hud.Ui.TextFit.WidthOf(t, t.text, t.fontSize);
            return new Rect(left ? box.xMin : box.xMax - w, box.yMin, w, box.height);
        }

        [Test]
        public void AControlsCellSaysItsKeyOnce()
        {
            GlyphSpec key = PauseMenu.OneKey(InputGlyphs.ForPath("<Keyboard>/w"), "W", false, out string words);
            Assert.AreEqual("W", key.Cap);
            Assert.AreEqual("", words);
            Assert.AreEqual("L Shift", PauseMenu.OneKey(InputGlyphs.ForPath("<Keyboard>/leftShift"), "L SHIFT", false, out words).Cap, "left and right are two keys");
            Assert.AreEqual("", words);
            PauseMenu.OneKey(InputGlyphs.ForPath("<Keyboard>/upArrow"), "UP", false, out words);
            Assert.AreEqual("", words, "the arrow is drawn on the cap");
            Assert.IsNull(PauseMenu.OneKey(InputGlyphs.ForPath("<Mouse>/leftButton"), "LEFT CLICK", false, out words).Cap);
            Assert.AreEqual("LEFT CLICK", words, "a mouse has no letters on it");
            Assert.IsNull(PauseMenu.OneKey(InputGlyphs.ForPath("<Gamepad>/leftStick"), "L STICK", false, out words).Cap);
            Assert.AreEqual("L STICK", words);
            PauseMenu.OneKey(InputGlyphs.ForPath("<Keyboard>/x"), "X", true, out words);
            Assert.AreEqual("THROW", words, "that key does something else in this match");
        }

        [Test]
        public void TheControlsPageIsLargeEnoughToReadAndScrollsByWholeRows()
        {
            PauseMenu p = Host().AddComponent<PauseMenu>();
            p.Build();
            p.ShowSettings(PauseMenu.Tab.Controls);
            Hud.Ui.InputGlyphView[] caps = p.Canvas.GetComponentsInChildren<Hud.Ui.InputGlyphView>(true).Where(g => g.GetComponentInParent<MenuItem>(true) != null).ToArray();
            Assert.Greater(caps.Length, 20);
            foreach (Hud.Ui.InputGlyphView g in caps)
            {
                Assert.GreaterOrEqual(g.Height, PauseMenu.BoldGlyphH);
                if (g.Cap.gameObject.activeSelf) Assert.GreaterOrEqual(g.Cap.fontSize, MenuLook.SmallestType, g.Cap.text);
            }
            ScrollToSelected rows = p.Canvas.GetComponentsInChildren<ScrollToSelected>(true)[0];
            float pitch = PauseMenu.BoldRowH + PauseMenu.BoldRowGap;
            Assert.AreEqual(pitch, rows.Step);
            float far = rows.Scroll.content.sizeDelta.y - rows.Scroll.viewport.sizeDelta.y;
            Assert.AreEqual(ScrollToSelected.Whole(far, pitch), far, 0.01f, "the end of the page is a whole row too");
            Assert.AreEqual(136f, ScrollToSelected.Whole(120f, 68f));
        }

        [Test]
        public void AFaceIsReadFromTheClassesOwnStill()
        {
            var part = new Vector3(0.5f, 0.2f, 0.4f);
            Assert.AreEqual(new Vector2(0.5f, 0.8f), BoldFace.Uv(new Vector2(0.5f, 0.5f), part, 600f, 760f));
            Assert.AreEqual(1f, BoldFace.Uv(new Vector2(0.5f, 1f), part, 600f, 760f).y, 0.0001f);
            foreach (ClassId c in ClassIds.All)
            {
                Texture2D t = BoldLook.Load(BoldLook.Figure(c));
                foreach (float x in new[] { -0.08f, 1.08f })
                    foreach (float y in new[] { 0f, 1f })
                    {
                        Vector2 uv = BoldFace.Uv(new Vector2(x, y), BoldLook.HeadOf(c), t.width, t.height);
                        Assert.IsTrue(uv.x >= 0f && uv.x <= 1f && uv.y >= 0f && uv.y <= 1.001f, c + ": the tile looks past the picture " + uv);
                    }
            }
        }

        [Test]
        public void TheResultsShowAStillOfEveryClassUntilTheTurningFigureIsThere()
        {
            ResultsScreen r = Host().AddComponent<ResultsScreen>();
            r.EnsureBuilt();
            foreach (ClassId c in ClassIds.All)
            {
                Assert.IsTrue(r.Board.ShowStill(c), c.ToString());
                Assert.IsNotNull(r.Board.StageImage.texture, c.ToString());
                Rect at = ResultsBoard.BoldStage;
                Assert.LessOrEqual(r.Board.StageImage.rectTransform.sizeDelta.x, at.width + 20f, c.ToString());
            }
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
        public void TheFocusFollowsWhatTheEyeSees([Values] bool wood)
        {
            MenuLook.WoodMenus = wood;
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
