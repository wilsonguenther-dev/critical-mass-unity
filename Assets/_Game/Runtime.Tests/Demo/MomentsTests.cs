using System.IO;
using System.Linq;
using CriticalMass.Runtime.Audio.Sound;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Interact;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The demo's moments and words: keys with letters on them, the last ten seconds, lines that know where the player
    /// is, marks with names, and a page that adds up.</summary>
    public sealed class MomentsTests
    {
        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            DemoHud.Override = true;
            DemoBuild.On = true;
            MatchScreenTwo.Override = false;
            _root = new GameObject("Root", typeof(RectTransform));
        }

        [TearDown]
        public void TearDown()
        {
            MatchEnding.Stop();
            MatchScreenTwo.Override = null;
            TvSize.Override = null;
            DemoHud.Override = null;
            DemoBuild.On = false;
            MenuLook.WoodMatch = MenuLook.WoodMenus = false;
            Object.DestroyImmediate(_root);
        }

        // ---- no key box is ever empty

        [Test]
        public void EveryKeyBoxHasALetterThatCanBeSeen([Values] bool wood, [Values] bool menu)
        {
            MenuLook.WoodMatch = MenuLook.WoodMenus = wood;
            using (menu ? MenuLook.BeginMenu() : MenuLook.Begin())
            {
                var key = new DemoKey(_root.transform, "Key", 1.4f, 1f);
                foreach (string cap in new[] { "W", "A", "S", "D", "E", "Space" })
                {
                    key.Set(new GlyphSpec(GlyphKind.Key, GlyphMark.None, cap, cap, Color.white));
                    Text t = key.Rt.GetComponentsInChildren<Text>(true).Single(x => x.name == "Letter");
                    Assert.IsTrue(t.gameObject.activeSelf, cap);
                    Assert.AreEqual(cap, t.text);
                    Assert.Greater(t.color.a, 0.9f, cap);
                    Assert.Less(t.color.grayscale, 0.4f, cap + ": a dark letter on the light cap");
                }
            }
        }

        [Test]
        public void AKeyWithoutAPicturePrintsItsName()
        {
            GlyphSpec s = DemoKey.NeverEmpty(new GlyphSpec(GlyphKind.Key, GlyphMark.None, null, "E", Color.white));
            Assert.AreEqual("E", s.Cap);
            s = DemoKey.NeverEmpty(new GlyphSpec(GlyphKind.None, GlyphMark.None, null, "Num 5", Color.white));
            Assert.AreEqual((GlyphKind.Key, "Num 5"), (s.Kind, s.Cap));
            Assert.IsTrue(DemoKey.NeverEmpty(GlyphSpec.Empty).IsEmpty, "nothing bound: no box at all");
        }

        // ---- the end of a match

        [Test]
        public void TheLastTenSecondsAreCountedAsTheClockShowsThem()
        {
            Assert.AreEqual(0, MatchEnding.Count(10.4));
            Assert.AreEqual(10, MatchEnding.Count(10));
            Assert.AreEqual(10, MatchEnding.Count(9.2));
            Assert.AreEqual(1, MatchEnding.Count(0.4));
            Assert.AreEqual(0, MatchEnding.Count(0));
        }

        [Test]
        public void ThePictureSlowsForABreathAndIsAtFullSpeedAgainBeforeThePage()
        {
            Assert.AreEqual(MatchEnding.SlowPace, MatchEnding.PaceAt(0f, false));
            Assert.AreEqual(1f, MatchEnding.PaceAt(MatchEnding.FullSpeedAt, false));
            for (float t = 0f; t < MatchEnding.Seconds; t += 0.05f) Assert.AreEqual(1f, MatchEnding.PaceAt(t, true), "reduced motion: never slow");
            Assert.AreEqual(1f, MatchEnding.SizeAt(0f, 1.5f, 0.2f, true), "and nothing drops onto the screen");
        }

        [Test]
        public void TheEndingRunsItsTimeAndANewPressSkipsIt()
        {
            MatchEnding.Begin();
            Assert.IsTrue(MatchEnding.On);
            Assert.Less(Time.timeScale, 1f + 1e-4f);
            for (float t = 0f; t < MatchEnding.Seconds - 0.1f; t += 0.05f) MatchEnding.Tick(0.05f, false);
            Assert.IsFalse(MatchEnding.Over);
            for (int i = 0; i < 4; i++) MatchEnding.Tick(0.05f, false);
            Assert.IsTrue(MatchEnding.Over);
            MatchEnding.Stop();
            Assert.AreEqual(1f, Time.timeScale);

            MatchEnding.Begin();
            for (int i = 0; i < 10; i++) MatchEnding.Tick(0.05f, true);   // still swinging at the whistle
            Assert.IsFalse(MatchEnding.Over);
            for (int i = 0; i < 6; i++) MatchEnding.Tick(0.05f, false);
            MatchEnding.Tick(0.05f, true);
            MatchEnding.Tick(0.05f, true);
            Assert.IsTrue(MatchEnding.Over);
        }

        [Test]
        public void TheNumberAndTheWordAreMadeBeforeTheMatch()
        {
            var v = _root.AddComponent<MatchEndingView>();
            v.Build(_root.transform);
            int made = _root.GetComponentsInChildren<Transform>(true).Length;
            v.Show(10, -1f, false, 0.016f);
            Assert.AreEqual(10, v.Shown);
            v.Show(1, -1f, false, 0.016f);
            v.Show(0, 0f, false, 0.016f);
            Assert.IsTrue(v.WordShown);
            Assert.AreEqual(0, v.Shown);
            Assert.AreEqual(made, _root.GetComponentsInChildren<Transform>(true).Length, "nothing is built in the match");
        }

        [Test]
        public void TheEndHasItsOwnSoundsNoLouderThanTheRestOfTheScreen()
        {
            Assert.AreEqual("match-count", MatchEnding.TickOf(10));
            Assert.AreEqual("match-count-last", MatchEnding.TickOf(1));
            foreach (string name in new[] { "match-count", "match-count-last", "match-time" })
            {
                CueDef c = SoundTable.Cue(SoundTable.NamedCue(name));
                Assert.AreEqual(SoundBus.Ui, c.Bus, name);
                Assert.AreEqual(0, c.Files.Length, name + " is a recipe");
                Assert.LessOrEqual(c.Gain, SoundTable.Cue(SoundTable.IndexOf("hill_lost")).Gain, name);
                Assert.Less(SynthRecipes.Find(c.Synth[0]).Length, 1f, name);
            }
            SynthRecipe tick = SynthRecipes.Find("match_tick"), last = SynthRecipes.Find("match_tick_last");
            Assert.That(last.Layers[1].F0 / tick.Layers[1].F0, Is.InRange(1.1f, 1.4f), "a little higher");
        }

        [Test]
        public void TheCornerMapIsPaintedOnlyWithTheSwitch([Values] bool two)
        {
            MatchScreenTwo.Override = two;
            var hud = new GameObject("Hud").AddComponent<GameHud>();
            hud.transform.SetParent(_root.transform, false);
            hud.Build();
            hud.Refresh(MenuLookTests.Sandbox(), 0f);   // the demo dresses its map with the first picture
            Assert.AreEqual(two, hud.MapPainted);
        }

        [Test]
        public void TheLineTheChipAndThePromptNeverMeet([Values] bool tv, [Values] bool two, [Values] bool panel)
        {
            TvSize.Override = tv;
            MatchScreenTwo.Override = two;
            Rect line = DemoHudLayout.Of(DemoBox.Line, false, panel), prompt = DemoHudLayout.Of(DemoBox.Prompt, false, panel);
            Rect score = DemoHudLayout.Of(DemoBox.Score, false, panel), chip = DemoHudLayout.Chip();
            Assert.IsFalse(line.Overlaps(prompt), "line and prompt");
            Assert.IsFalse(line.Overlaps(score), "line and score");
            if (two) Assert.IsFalse(line.Overlaps(chip), "line " + line + " and chip " + chip);
            Assert.IsFalse(prompt.Overlaps(chip), "prompt and chip");
            Assert.IsFalse(MatchEndingView.NumberAt.Overlaps(line) && !panel, "the last seconds and the line");
            if (tv) Assert.GreaterOrEqual(chip.yMin, TvSize.EdgeY);
        }

        // ---- the goal line knows where I am

        static HudState State() => new HudState
        {
            HasPlayer = true, Alive = true, Hp = 80, MaxHp = 100, Team = TeamId.Azure, Hill = HillState.Azure, ClockRemaining = 120,
            Kaiju = KaijuState.Egg, KaijuBlocksHill = -1, UntilHatch = 90,
        };

        [Test]
        public void NobodyIsToldToHoldAHillFromFarAway()
        {
            HudState s = State();
            Assert.AreEqual("Goal: hold the hill", DemoHudWords.Line(GuideStep.None, s));
            s.OffHill = true;
            foreach (HillState h in System.Enum.GetValues(typeof(HillState)))
            {
                s.Hill = h;
                string line = DemoHudWords.Line(GuideStep.None, s);
                StringAssert.DoesNotContain("Goal: hold", line);
                Assert.IsTrue(line.Contains("go ") || line.Contains("get "), line);
            }
        }

        [Test]
        public void AWildKaijuComesBeforeTheHill()
        {
            HudState s = State();
            s.Hatched = true;
            s.Kaiju = KaijuState.Berserk;
            s.WildOnHill = true;
            Assert.AreEqual(DemoHudWords.WildHill, DemoHudWords.Line(GuideStep.None, s));
            s.KaijuNear = true;
            foreach (GuideStep g in new[] { GuideStep.None, GuideStep.HoldToTheEnd, GuideStep.Feed })
                StringAssert.DoesNotContain("hill", DemoHudWords.Line(g, s).ToLowerInvariant());
            s.Kaiju = KaijuState.Azure;
            s.KaijuNear = false;
            Assert.IsNull(DemoHudWords.Danger(s), "my own kaiju is no danger");
        }

        [Test]
        public void DarkCrystalsAreNeverCalledBiomassOrCorruption()
        {
            foreach (string s in new[] { DemoHudWords.DarkCrystals, DemoHudWords.CrystalSource, DemoHudWords.PickUpCrystals })
            {
                StringAssert.Contains("dark crystals", s.ToLowerInvariant());
                StringAssert.DoesNotContain("biomass", s.ToLowerInvariant());
                StringAssert.DoesNotContain("corruption", s.ToLowerInvariant());
            }
            Assert.AreNotEqual(UiIcons.DarkCrystal, UiIcons.Corruption);
            CollectionAssert.Contains(UiIcons.All().ToArray(), UiIcons.DarkCrystal);
        }

        // ---- fewer marks, each with a name

        [Test]
        public void AMarkComesOnlyWhenItMattersAndHasAName()
        {
            HudState s = State();
            Assert.IsFalse(DemoMarks.KaijuMatters(s, GuideStep.None, 5));
            s.UntilHatch = 12;
            Assert.IsTrue(DemoMarks.KaijuMatters(s, GuideStep.None, 90));
            Assert.AreEqual("Egg", DemoMarks.KaijuName(s));
            s.Hatched = true;
            s.Kaiju = KaijuState.Berserk;
            Assert.IsFalse(DemoMarks.KaijuMatters(s, GuideStep.None, 60));
            Assert.AreEqual("Wild kaiju", DemoMarks.KaijuName(s));
            Assert.IsFalse(DemoMarks.YoungMatters(10, false, DemoMarks.Most));
            Assert.IsFalse(DemoMarks.YoungMatters(60, false, 0));
            Assert.IsTrue(DemoMarks.YoungMatters(60, true, 0), "a watched one always");
            foreach (GuideStep g in System.Enum.GetValues(typeof(GuideStep))) Assert.IsNotEmpty(DemoMarks.GoalName(g));
        }

        [Test]
        public void NothingIsWrittenAcrossTheKaiju()
        {
            var eye = new Vector3(0f, 19f, -13f);
            Assert.IsTrue(KaijuCover.Hides(eye, new Vector3(0f, 1f, 4f), Vector3.zero, 3f, 7f), "behind it");
            Assert.IsFalse(KaijuCover.Hides(eye, new Vector3(0f, 1f, -5f), Vector3.zero, 3f, 7f), "in front of it");
            Assert.IsFalse(KaijuCover.Hides(eye, new Vector3(9f, 1f, 4f), Vector3.zero, 3f, 7f), "beside it");
        }

        [Test]
        public void NamesOnTheMapStepAsideOrWait()
        {
            var view = new Vector2(400f, 400f);
            Vector2 half = new Vector2(20f, 20f), size = new Vector2(80f, 26f), own = new Vector2(0f, -36f);
            var laid = new Rect[8];
            Assert.AreEqual(0, MapNames.Pick(Vector2.zero, own, size, half, laid, 0, view, out Rect first));
            laid[0] = first;
            int spot = MapNames.Pick(new Vector2(10f, 5f), own, size, half, laid, 1, view, out Rect second);
            Assert.Greater(spot, 0);
            Assert.IsFalse(first.Overlaps(second));
            laid[0] = new Rect(-200f, -200f, 400f, 400f);
            Assert.AreEqual(-1, MapNames.Pick(Vector2.zero, own, size, half, laid, 1, view, out _), "no room: it waits");
        }

        [Test]
        public void AnAttackerOutOfThePictureHasAnArrowForASecondAndAHalf()
        {
            Assert.IsFalse(DamageDirection.OutOfPicture(new Vector3(500f, 500f, 20f), 1920f, 1080f));
            Assert.IsTrue(DamageDirection.OutOfPicture(new Vector3(-1f, 500f, 20f), 1920f, 1080f));
            Assert.IsTrue(DamageDirection.OutOfPicture(new Vector3(500f, 500f, -1f), 1920f, 1080f));
            Assert.AreEqual(1f, DamageDirection.EdgeAlpha(0f));
            Assert.AreEqual(0f, DamageDirection.EdgeAlpha(1.5f));
            Assert.AreEqual(64f, DamageDirection.EdgePx);
        }

        // ---- the results line

        [Test]
        public void ACloseMatchIsToldInTenths()
        {
            Assert.IsTrue(ResultsWords.Close(MatchResult.Azure, 190.4, 190.1));
            Assert.AreEqual("Azure held it 0.3 seconds longer.", ResultsWords.HillLine(MatchResult.Azure, 190.4, 190.1));
            Assert.AreEqual("190.4", ResultsWords.Number(190.4, true));
            Assert.AreEqual("190.1", ResultsWords.Number(190.1, true));
            Assert.IsFalse(ResultsWords.Close(MatchResult.Draw, 190.4, 190.4));
            Assert.IsFalse(ResultsWords.Close(MatchResult.Azure, 200, 190));
        }

        [Test]
        public void TheYouLineIsAboutMyOwnJob()
        {
            Assert.AreEqual("You healed 640 health.", ResultsWords.YouLine(new ActorStats { Cls = ClassId.Healer, HealingDone = 640, HillSeconds = 12 }));
            Assert.AreEqual("You fed the egg 9 biomass.", ResultsWords.YouLine(new ActorStats { Cls = ClassId.Farmer, Biomass = 9 }));
            Assert.AreEqual("You built 1 thing.", ResultsWords.YouLine(new ActorStats { Cls = ClassId.Builder, StructuresBuilt = 1 }));
            Assert.AreEqual(ResultsWords.YouLine(31), ResultsWords.YouLine(new ActorStats { Cls = ClassId.Healer, HillSeconds = 31 }), "no healing done: the hill");
            Assert.AreEqual("You knocked out 2 fighters.", ResultsWords.YouLine(new ActorStats { Cls = ClassId.Warrior, Kills = 2 }));
        }

        // ---- the picture while I wait

        [Test]
        public void TheWaitNeverShowsAnEmptySky()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = 2 });
            double ux = HumanInputState.ScreenUpX, uz = HumanInputState.ScreenUpZ;
            double floor = System.Math.Min(WatchView.Fair, WatchView.Ground(w.Map, w.Map.Hill.X, w.Map.Hill.Z, ux, uz));
            Assert.Greater(floor, 0.3, "the hill itself is ground");
            for (int z = 0; z < w.Map.Height; z += 5)
                for (int x = 0; x < w.Map.Width; x += 5)
                {
                    WatchView.Steady(w.Map, x, z, ux, uz, out double sx, out double sz);
                    Assert.GreaterOrEqual(WatchView.Ground(w.Map, sx, sz, ux, uz), floor - 1e-9, x + ", " + z);
                }
            WatchView.Steady(w.Map, w.Map.Hill.X, w.Map.Hill.Z, ux, uz, out double hx, out double hz);
            Assert.AreEqual(w.Map.Hill.X, hx, 1e-6);
            Assert.AreEqual(w.Map.Hill.Z, hz, 1e-6);
        }

        // ---- the demo's own settings and its package

        [Test]
        public void TheDemoKeepsItsOwnSettingsAndFolder()
        {
            Assert.AreEqual("demo.cm.x", CmPrefs.NameFor("cm.x", true));
            Assert.AreEqual("cm.x", CmPrefs.NameFor("cm.x", false));
            string old = Path.Combine(Path.GetTempPath(), "Critical Mass"), own = GamePaths.DemoRoot(old);
            Assert.AreNotEqual(old, own);
            Assert.IsFalse(GamePaths.IsInside(own, old), "beside it, not in it");
        }

        [Test]
        public void OnlyADemoBuildIsPacked()
        {
            Assert.AreEqual("1", BuildInfo.Parse(BuildInfo.Serialize("1.0.1", "abc", false, "now", "x", false, true))["demo"]);
            Assert.AreEqual("0", BuildInfo.Parse(BuildInfo.Serialize("1.0.1", "abc", false, "now", "x", false))["demo"]);
            string sh = File.ReadAllText(Path.Combine(Application.dataPath, "../tools/release/package-demo.sh"));
            Assert.AreEqual(3, sh.Split(new[] { "demo_only" }, System.StringSplitOptions.None).Length - 1, "made once, asked for the Mac and for Windows");
        }

        // ---- the switch

        [Test]
        public void TheSecondMatchScreenIsOffUntilTheOwnersSayYes()
        {
            MatchScreenTwo.Override = null;
            Assert.IsFalse(MatchScreenTwo.Default, "the owners' yes is this one line");
            Assert.IsFalse(MatchScreenTwo.On);
            Assert.AreEqual(106f, DemoHudLayout.LineY);
        }

        [Test]
        public void TheSecondMatchScreenIsBuiltAndSaysWhoScores()
        {
            MatchScreenTwo.Override = true;
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = 2 });
            var v = new GameObject("View").AddComponent<DemoHudView>();
            v.transform.SetParent(_root.transform, false);
            v.Build(_root.transform);
            HudState s = State();
            v.Apply(w, s, false, false, 0.016f);
            Assert.IsFalse(v.Box(DemoBox.Kaiju).gameObject.activeSelf, "a quiet start");
            Text chip = v.Box(DemoBox.Score).Find("Who Scores/Words").GetComponent<Text>();
            Assert.AreEqual("Azure is scoring", chip.text);
            s.ClockRemaining = 20;
            s.ScoreAzure = 40;
            s.ScoreCrimson = 43;
            Assert.AreEqual("Crimson leads by 3. Azure is scoring", MatchScreenTwo.Chip(s));
            Assert.AreSame(MatchScreenTwo.Chip(s), MatchScreenTwo.Chip(s), "built once");
            Assert.AreEqual(0f, MatchScreenTwo.Shows(DemoBox.Map, 5, false));
            Assert.AreEqual(1f, MatchScreenTwo.Shows(DemoBox.Map, 11, false));
            Assert.AreEqual(1f, MatchScreenTwo.Shows(DemoBox.Map, 5, true), "free play has no quiet start");
            Assert.AreEqual(0f, MatchScreenTwo.Shows(DemoBox.Tag, 20, false));
        }

        [Test]
        public void TheThreeLinesAreOnlyAboutMeAndTheKaiju()
        {
            CombatEvent Out(int who, int by) => new CombatEvent { Kind = CombatEventKind.Knockout, Actor = who, Other = by, ActorTeam = TeamId.Crimson, OtherTeam = TeamId.Crimson, ActorClass = ClassId.Miner, OtherClass = ClassId.Miner };
            Assert.AreEqual("You knocked out Crimson Miner", DemoFeed.Line(Out(5, 0), 0));
            Assert.AreEqual("Crimson Miner knocked you out", DemoFeed.Line(Out(0, 5), 0));
            Assert.AreEqual("The kaiju knocked out Crimson Miner", DemoFeed.Line(Out(5, KillSource.KaijuSlam), 0));
            Assert.AreEqual(DemoFeed.Alone, DemoFeed.Line(Out(0, -1), 0));
            Assert.IsNull(DemoFeed.Line(Out(5, 6), 0), "none of my business");
        }
    }
}
