using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View;
using CriticalMass.Sim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The first start: the class page before the first match and the healing spot's own look (both wait for the owners), and the two places where a newcomer
    /// looked for words and found none: the six faces on the knocked-out board and the pause page.</summary>
    public sealed class FirstStartTests
    {
        readonly List<GameObject> _made = new List<GameObject>();
        bool _demo;
        ControlDevice _device;

        [SetUp]
        public void SetUp() { _demo = DemoBuild.On; _device = ControlBindings.ActiveDevice; }

        [TearDown]
        public void TearDown()
        {
            HealSpot.Override = ClassFirst.Override = ClassFirst.First = null;
            TvSize.Override = null;
            DemoBuild.On = _demo;
            ControlBindings.SetActiveDevice(_device);   // a controller left behind drew its letters on every later page
            foreach (GameObject go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        GameObject Host()
        {
            var go = new GameObject("First Start");
            _made.Add(go);
            return go;
        }

        /// <summary>A match under the demo's rules, without the game around it.</summary>
        static World Match()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            return World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = 2, HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior });
        }

        static string Face(ClassId c) => KnockedOutWords.Says(c, KillWords.ClassNames[(int)c]);

        // ---- the switches

        [Test]
        public void BothWaitForTheOwners()
        {
            Assert.IsFalse(HealSpot.Default);
            Assert.IsFalse(ClassFirst.Default);
            Assert.AreEqual("-healSpot", HealSpot.Flag);
            Assert.AreEqual("-classFirst", ClassFirst.Flag);
        }

        [Test]
        public void OnlyTheVeryFirstPlayStopsAtThePageAndNeverAStartByItself()
        {
            foreach (bool on in new[] { false, true })
                foreach (bool first in new[] { false, true })
                    foreach (bool byItself in new[] { false, true })
                        Assert.AreEqual(on && first && !byItself, ClassFirst.IsDue(on, first, byItself), on + " " + first + " " + byItself);
        }

        // ---- the healing spot

        static readonly Color32 Glow = new Color32(127, 240, 250, 191), Dark = new Color32(14, 142, 158, 128), Slab = new Color32(63, 74, 74, 0);

        /// <summary>A few points of every part of the pad, at the distances they have in the model, in any size.</summary>
        static void Pad(float size, out Vector3[] v, out Color32[] c)
        {
            var at = new List<Vector3>();
            var col = new List<Color32>();
            void put(float r, float y, Color32 k)
            {
                for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4f; at.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r) * size); col.Add(k); }
            }
            put(0.868f, 0.13f, Glow); put(0.98f, 0.1f, Dark);                          // the cross
            put(1.9f, 0.11f, Dark); put(1.98f, 0.12f, Glow); put(2.4f, 0.12f, Glow); put(2.456f, 0.11f, Dark);   // the ring
            put(3.8f, 0.1f, Glow); put(4.53f, 0.2f, Dark);                              // the crystals at the rim
            put(1.87f, 0.1f, Slab);
            v = at.ToArray();
            c = col.ToArray();
        }

        [TestCase(1f)]
        [TestCase(0.01f)]
        [TestCase(1.4f)]
        public void TheRingIsStoneTheCrossIsGreenAndTheCrystalsKeepTheTeam(float size)
        {
            Pad(size, out Vector3[] v, out Color32[] c);
            var was = (Vector3[])v.Clone();
            HealSpot.Paint(v, c);
            for (int i = 0; i < v.Length; i++)
            {
                int part = i / 8;
                float r = new Vector2(v[i].x, v[i].z).magnitude / size;
                if (part < 2)
                {
                    Assert.IsFalse(HealSpot.IsTeams(c[i]), "the cross is the same on both sides");
                    Assert.Less(r, 1.87f, "it stays on the dark slabs, inside the ring");
                    Assert.Greater(v[i].y, was[i].y, "and lies on them");
                }
                else if (part < 6)
                {
                    Assert.IsFalse(HealSpot.IsTeams(c[i]), "no ring in a team's colour");
                    Assert.AreEqual(0, c[i].a, "and it does not shine");
                    Assert.AreEqual(was[i], v[i]);
                }
                else
                {
                    Assert.AreEqual(part == 6 ? Glow : part == 7 ? Dark : Slab, c[i]);
                    Assert.AreEqual(was[i], v[i]);
                }
            }
            Assert.AreEqual(64, c[0].a, "the cross shines by itself");
            Color32 green = CMTokens.ParseHex(HealSpot.Green);
            Assert.AreEqual((green.r, green.g, green.b), (c[0].r, c[0].g, c[0].b));
        }

        static float Hue(string hex)
        {
            Color.RGBToHSV(CMTokens.ParseHex(hex), out float h, out _, out _);
            return h * 360f;
        }

        [Test]
        public void TheGreenIsNeitherTheLimeOfTheEggNorATeam()
        {
            foreach (string other in new[] { Palette.Biomass, Palette.Corruption, Palette.Azure, Palette.Crimson })
                Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(Hue(HealSpot.Green), Hue(other))), 30f, other);
            Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(Hue(HealSpot.Green), Hue(Palette.Biomass))), 60f, "the lime is as far away as yellow is from red");
        }

        [Test]
        public void TheCrossesRiseOnlyWhileItReallyHeals()
        {
            World w = Match();
            Actor a = w.Actors[0];
            var pad = w.Map.Pads[(int)a.Team];
            w.X[0] = pad.X;
            w.Z[0] = pad.Z;
            a.Hp = a.MaxHp;
            Assert.IsFalse(HealSpot.Heals(w, 0), "he is well");
            a.Hp = a.MaxHp * 0.5;
            Assert.IsTrue(HealSpot.Heals(w, 0));
            double hp = a.Hp;
            Heal.HealSystem(w);
            Assert.Greater(a.Hp, hp, "and the rule says so too");
            var theirs = w.Map.Pads[1 - (int)a.Team];
            w.X[0] = theirs.X;
            w.Z[0] = theirs.Z;
            Assert.IsFalse(HealSpot.Heals(w, 0), "the other team's spot heals nobody of his");
            w.X[0] = pad.X + w.Config.Heal.ZoneRadius + 0.5;
            w.Z[0] = pad.Z;
            Assert.IsFalse(HealSpot.Heals(w, 0), "beside it");
            w.X[0] = pad.X;
            a.Alive = false;
            Assert.IsFalse(HealSpot.Heals(w, 0));
        }

        [Test]
        public void TheCrossesRiseGrowAndShrink()
        {
            for (int k = 0; k < HealSpotView.Each; k++)
            {
                Assert.Greater(HealSpotView.Spot(0.9f, k).y, HealSpotView.Spot(0.1f, k).y);
                Assert.Greater(HealSpotView.Full(HealSpotView.Way(0f, k)), 0f, "with less motion every one of them still stands there");
                for (int j = 0; j < k; j++) Assert.AreNotEqual(HealSpotView.Way(0.3f, k), HealSpotView.Way(0.3f, j));
            }
            Assert.AreEqual(0f, HealSpotView.Full(0f));
            Assert.AreEqual(0f, HealSpotView.Full(1f));
        }

        // ---- the six faces

        [Test]
        public void EveryFaceHasItsNameAndOneShortSentence()
        {
            Assert.AreEqual("Healer: heals the team", Face(ClassId.Healer));
            Assert.AreEqual("Warrior: holds the hill", Face(ClassId.Warrior));
            foreach (ClassId c in ClassIds.All)
            {
                string s = Face(c);
                StringAssert.StartsWith(KillWords.ClassNames[(int)c] + ": ", s);
                StringAssert.DoesNotContain("\n", s);
                StringAssert.DoesNotContain("  ", s);
                Assert.LessOrEqual(s.Length, 45, s);
            }
            Assert.LessOrEqual(36f + KnockedOutBoard.PickW + KnockedOutBoard.KeysW + 36f, KnockedOutBoard.W, "the two lines do not meet");
        }

        [Test]
        public void TheSixNamesStandUnderTheirFacesInsideTheBox()
        {
            DemoBuild.On = true;
            ClassSelect c = Host().AddComponent<ClassSelect>();
            c.Build();
            Text[] all = MenuLookTests.RespawnPage(c).GetComponentsInChildren<Text>(true);
            foreach (ClassId k in ClassIds.All)
            {
                Assert.AreEqual(KillWords.ClassName(k), all.Single(t => t.name == "Name " + k).text);
                Text does = all.Single(t => t.name == "Does " + k);
                Assert.AreEqual(KnockedOutWords.Does[(int)k], does.text);
                StringAssert.DoesNotContain(" ", does.text);
            }
            Assert.LessOrEqual(KnockedOutBoard.ClassY + KnockedOutBoard.RowH, 1064f);
            Assert.LessOrEqual(KnockedOutBoard.TvClassY + KnockedOutBoard.RowH, 1064f);
            Assert.LessOrEqual(KnockedOutBoard.Y + 250f, KnockedOutBoard.ClassY);
            Assert.LessOrEqual(KnockedOutBoard.TvY + 250f - KnockedOutBoard.TvUp, KnockedOutBoard.TvClassY);
        }

        [Test]
        public void TheFaceUnderTheMouseSaysWhoItIs([Values] bool tv)
        {
            DemoBuild.On = true;
            TvSize.Override = tv;
            ControlBindings.SetActiveDevice(ControlDevice.KeyboardMouse);
            ClassSelect c = Host().AddComponent<ClassSelect>();
            c.Build();
            GameObject page = MenuLookTests.RespawnPage(c);
            page.SetActive(true);
            c.Board.Open(MenuLookTests.Sandbox(), 0);
            c.Board.Tick(4, ClassId.Warrior, "", false);
            Text line = page.GetComponentsInChildren<Text>(true).First(t => t.name == "Pick");
            string opens = line.text;
            Assert.AreEqual(tv ? "Back as: Warrior" : KnockedOutWords.Pick, opens);
            c.Board.Tiles[0].Painted(true);
            Assert.AreEqual(opens, line.text, "the page opens with the invitation, not with the class he has");
            foreach (ClassTile t in c.Board.Tiles)
            {
                t.Painted(true);
                t.Pointed();
                Assert.AreEqual(KnockedOutWords.Says(t.Class), line.text, "his own face too");
                t.Unpointed();
                Assert.AreEqual(opens, line.text, "nothing is pointed at: not a word about a class he has not chosen");
            }
            c.Board.Open(MenuLookTests.Sandbox(), 0);
            Assert.AreEqual(opens, line.text, "the next time it starts again");
            c.Board.Close();
        }

        /// <summary>"Farmer: carries the most" stood over a golden Builder: the keys he walks with, still held, had moved the focus by one face.</summary>
        [Test]
        public void TheWordsBelongToTheGoldenFaceWhateverTheWalkingKeysDo([Values] bool tv)
        {
            DemoBuild.On = true;
            TvSize.Override = tv;
            ControlBindings.SetActiveDevice(ControlDevice.KeyboardMouse);
            ClassSelect c = Host().AddComponent<ClassSelect>();
            c.Build();
            GameObject page = MenuLookTests.RespawnPage(c);
            page.SetActive(true);
            Text line = page.GetComponentsInChildren<Text>(true).First(t => t.name == "Pick");
            c.Board.Open(MenuLookTests.Sandbox(), 0);
            c.Board.Tick(4, ClassId.Builder, "", false);
            string opens = line.text;
            foreach (ClassTile t in c.Board.Tiles)
            {
                Assert.IsNull(t.FindSelectableOnLeft(), t.name + ": A is for walking");
                Assert.IsNull(t.FindSelectableOnRight(), t.name + ": and so is D");
                t.Painted(true);
                Assert.AreEqual(opens, line.text, t.name);
            }
            c.Board.Tick(4, ClassId.Healer, "", false);
            Assert.AreEqual(KnockedOutWords.Says(ClassId.Healer), line.text, "he chose: the line says whom");
            c.Board.Tiles[1].Painted(true);
            Assert.AreEqual(KnockedOutWords.Says(ClassId.Healer), line.text);

            ControlBindings.SetActiveDevice(ControlDevice.Gamepad);
            c.Board.Open(MenuLookTests.Sandbox(), 0);
            c.Board.Tick(4, ClassId.Builder, "", false);
            Assert.AreSame(c.Board.Tiles[3], c.Board.Tiles[4].FindSelectableOnLeft(), "a controller's cross goes from face to face");
            c.Board.Tiles[4].Painted(true);
            c.Board.Tiles[3].Painted(true);
            Assert.AreEqual(KnockedOutWords.Says(ClassId.Demolitions), line.text, "and the words go with its ring");
            c.Board.Close();
        }

        /// <summary>Two of three newcomers could not read the six classes before the board was gone.</summary>
        [Test]
        public void AfterTheFirstTimeTheRowOfClassesStaysAlone([Values] bool tv)
        {
            DemoBuild.On = true;
            TvSize.Override = tv;
            ControlBindings.SetActiveDevice(ControlDevice.KeyboardMouse);
            ClassSelect c = Host().AddComponent<ClassSelect>();
            c.Build();
            GameObject page = MenuLookTests.RespawnPage(c);
            page.SetActive(true);
            Text Find(string name) => page.GetComponentsInChildren<Text>(true).First(t => t.name == name);
            c.Board.Open(MenuLookTests.Sandbox(), 0);
            c.Board.Tick(1, ClassId.Warrior, "", false);
            Assert.IsTrue(Find("Seconds").gameObject.activeInHierarchy);
            Assert.AreEqual(!tv, Find("Title").gameObject.activeInHierarchy);
            c.Board.Stay();
            Assert.IsFalse(Find("Seconds").gameObject.activeInHierarchy, "he is back: no seconds");
            Assert.IsFalse(Find("Title").gameObject.activeInHierarchy, "nor is he knocked out");
            Assert.IsTrue(Find("Pick").gameObject.activeInHierarchy);
            Assert.AreEqual(KnockedOutWords.ForNow, Find("Pick").text, "here he changes on the spot, so not a word of a next time");
            Assert.LessOrEqual(Find("Pick").preferredWidth, KnockedOutBoard.PickW, "it fits beside the keys");
            Assert.IsTrue(KnockedOutBoard.Shown, "his own card, which lies there, rests");
            c.Board.Tiles[3].Pointed();
            Assert.AreEqual(KnockedOutWords.Says(ClassId.Demolitions), Find("Pick").text, "he can read what each one does");
            c.Board.Open(MenuLookTests.Sandbox(), 0);
            Assert.IsTrue(Find("Seconds").gameObject.activeInHierarchy, "the next time as before");
            Assert.AreEqual(!tv, Find("Title").gameObject.activeInHierarchy);
            c.Board.Close();
        }

        [Test]
        public void TheMinersButtonIsTheBarricadeInTheDemo()
        {
            World w = Match();
            Assert.IsFalse(w.Config.Depth.Hut.On, "with the hut his button would be the haul");
            Assert.IsTrue(w.Config.Depth.Build.On, "and the Builder builds with his");
            Assert.AreEqual("Barricade", ControlsCard.AbilityOf(ClassId.Miner));
            Assert.AreEqual("Build", ControlsCard.AbilityOf(ClassId.Builder));
        }

        // ---- what happened to him, in words

        [Test]
        public void TheFirstShieldSaysWhatItIsAndThatItComesBack()
        {
            var watch = new SelfNews.ShieldWatch();
            Assert.AreEqual(0, watch.Step(true, 0));
            Assert.AreEqual(1, watch.Step(true, 4));
            Assert.AreEqual(0, watch.Step(true, 2));
            Assert.AreEqual(2, watch.Step(true, 0));
            Assert.AreEqual(0, watch.Step(true, 4), "the second time he knows");
            Assert.AreEqual(0, watch.Step(true, 0));
            watch = default;
            Assert.AreEqual(0, watch.Step(false, 4), "no shield, no word");
            watch.Step(true, 4);
            Assert.AreEqual(0, watch.Step(false, 0), "he was knocked out with it up: nothing was used up");
            Assert.AreEqual("Shield up: blocks hits from the front", SelfNews.ShieldUp);
            Assert.AreEqual("Shield down: ready again in 7 seconds", SelfNews.ShieldDown(7));
            Assert.AreEqual("Shield down: ready again in 1 second", SelfNews.ShieldDown(1));
        }

        [Test]
        public void WhoIsBackReadsWhoKnockedHimOut()
        {
            Assert.AreEqual("Crimson Miner knocked you out. You are back", SelfNews.Back(9, DamageCause.Melee, "Crimson Miner"));
            Assert.AreEqual("The kaiju knocked you out. You are back", SelfNews.Back(-1, DamageCause.KaijuSlam, "The kaiju"));
            Assert.AreEqual("You fell. You are back", SelfNews.Back(9, DamageCause.Fall, "A long fall"));
            Assert.AreEqual("A pillar fell on you. You are back", SelfNews.Back(-1, DamageCause.Crush, "Falling stone"));
            Assert.IsNull(SelfNews.Back(-1, DamageCause.None, "An accident"));
            Assert.AreEqual("The egg ate 8", SelfNews.EggAte(8));
        }

        [Test]
        public void TheWordBlockedSaysWhoseHitItWas()
        {
            Assert.AreEqual("Blocked", ActionTags.Whose("Blocked", false, false), "the full game keeps its word");
            Assert.AreEqual("They blocked your hit", ActionTags.Whose("Blocked", true, false));
            Assert.AreEqual("You blocked it", ActionTags.Whose("Blocked", true, true));
            Assert.AreEqual("Dodged", ActionTags.Whose("Dodged", true, false));
            foreach (string s in new[] { ActionTags.HeBlocked, ActionTags.IBlocked }) Assert.AreEqual(WorldWords.Rank(ActionTags.Blocked), WorldWords.Rank(s));
        }

        [Test]
        public void TheKaijusBarAndItsWordKeepOffTheBoxes()
        {
            var health = new Rect(20f, 20f, 550f, 130f);
            Vector2 at = KaijuMoments.ClearOfBox(new Vector2(320f, 185f), health, 1080f);   // his picture: the bar over the box, the word under it
            Assert.AreEqual(320f, at.x);
            Assert.Greater(at.y - 54f, health.yMax);
            Assert.AreEqual(at, KaijuMoments.ClearOfBox(at, health, 1080f), "there it stays");
            var clock = new Rect(700f, 980f, 500f, 90f);
            Assert.Less(KaijuMoments.ClearOfBox(new Vector2(900f, 1000f), clock, 1080f).y + 28f, clock.yMin);
            var far = new Vector2(1000f, 600f);
            Assert.AreEqual(far, KaijuMoments.ClearOfBox(far, health, 1080f));
        }

        // ---- the pause page and the page behind it

        [Test]
        public void TheEightLinesOfThePausePageHaveRoom()
        {
            CollectionAssert.Contains(PauseMenu.DemoRoot, "CONTROLS");
            Assert.GreaterOrEqual(PauseMenu.DemoStride, PauseMenu.DemoHigh + 8f);
            Assert.GreaterOrEqual(PauseMenu.DemoTop + PauseMenu.DemoStride, 226f + 122f + 8f, "under RESUME");
            Assert.LessOrEqual(PauseMenu.DemoTop + (PauseMenu.DemoRoot.Length - 1) * PauseMenu.DemoStride + PauseMenu.DemoHigh, 990f, "over the note");
        }

        [Test]
        public void TheControlsPageNamesWhatHisOwnButtonDoes()
        {
            System.Func<ClassId?> was = ControlsCard.Plays;
            try
            {
                ControlsCard.Plays = () => null;
                Assert.AreEqual("Class ability", ControlsCard.Words("Class ability"), "no match, no class");
                ControlsCard.Plays = () => ClassId.Warrior;
                Assert.AreEqual("Shield up", ControlsCard.Words("Class ability"));
                Assert.AreEqual("Jump", ControlsCard.Words("Jump"));
                CollectionAssert.AllItemsAreUnique(ClassIds.All.Select(ControlsCard.AbilityOf).ToArray());
                foreach (ClassId c in ClassIds.All) Assert.LessOrEqual(ControlsCard.AbilityOf(c).Length, 14, c + ": it fits the column");
            }
            finally { ControlsCard.Plays = was; }
        }
    }
}
