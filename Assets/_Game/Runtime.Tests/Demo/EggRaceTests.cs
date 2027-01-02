using System.Linq;
using CriticalMass.Runtime.Audio;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The race for the egg (EggRace, which waits for a yes), what the kaiju's box and card say after the hatch, and the one
    /// "One minute left".</summary>
    public sealed class EggRaceTests
    {
        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            DemoHud.Override = true;
            DemoBuild.On = true;
            MatchScreenTwo.Override = true;
            TvSize.Override = false;
            DemoMessages.Clear();
            LoudOrder.Clear();
            _root = new GameObject("Root", typeof(RectTransform));
        }

        [TearDown]
        public void TearDown()
        {
            EggRace.Override = null;
            MatchScreenTwo.Override = null;
            TvSize.Override = null;
            DemoHud.Override = null;
            DemoBuild.On = false;
            DemoMessages.Clear();
            LoudOrder.Clear();
            MenuLook.WoodMatch = false;
            Object.DestroyImmediate(_root);
        }

        static World NewWorld()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            return World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = 2 });
        }

        DemoHudView View()
        {
            var v = new GameObject("View").AddComponent<DemoHudView>();
            v.transform.SetParent(_root.transform, false);
            v.Build(_root.transform);
            return v;
        }

        static HudState Egg(double until = 100) => new HudState
        {
            ClockRemaining = 340, Hill = HillState.Azure, UntilHatch = until, HasPlayer = true, Alive = true, Team = TeamId.Azure, Cls = ClassId.Warrior,
            Hp = 80, MaxHp = 100, Kaiju = KaijuState.Egg,
        };

        static string Box(DemoHudView v, World w, HudState s, double azure, double crimson, double time)
        {
            w.Match.Allegiance.Azure = azure;
            w.Match.Allegiance.Crimson = crimson;
            w.Match.Time = time;
            v.Apply(w, s, false, false, 0.016f);
            return string.Join("|", v.Box(DemoBox.Kaiju).GetComponentsInChildren<Text>(false).Select(t => t.text));
        }

        static Text Words(DemoHudView v, string name) => v.Box(DemoBox.Kaiju).GetComponentsInChildren<Text>(true).Single(t => t.name == name);

        // ---- the switch

        [Test]
        public void ItWaitsForAYesAndTheApprovedBoxIsUntouched()
        {
            EggRace.Override = null;
            Assert.IsFalse(EggRace.Default, "the owners see pictures first");
            Assert.IsFalse(EggRace.On);
            DemoHudView v = View();
            World w = NewWorld();
            string box = Box(v, w, Egg(), 50, 25, 100);
            StringAssert.Contains("Your team fed it more", box);
            Assert.IsNull(v.Box(DemoBox.Kaiju).Find("Race"), "nothing new is even built");
            StringAssert.Contains(DemoHudWords.FeedIt, box, "and what to do about it");
            Assert.AreEqual(146f, v.Box(DemoBox.Kaiju).sizeDelta.y, 0.01f, "three lines: who fed it more, what to do, how near it is to hatching wild");
            EggRace.Override = true;
            MatchScreenTwo.Override = false;
            Assert.IsFalse(EggRace.On, "it is a part of the second match screen");
        }

        // ---- the race

        [Test]
        public void TheBoxShowsBothNumbersAndNamesTheLeader([Values] bool wood, [Values] bool tv)
        {
            MenuLook.WoodMatch = wood;
            TvSize.Override = tv;
            EggRace.Override = true;
            DemoHudView v = View();
            World w = NewWorld();
            string box = Box(v, w, Egg(), 250, 120, 100);
            StringAssert.Contains("250|120|Azure leads|Crimson", box);
            StringAssert.DoesNotContain("fed it more", box, "said once");
            StringAssert.Contains("Crimson in front!", Box(v, w, Egg(), 250, 375.5, 130), "for three seconds the change is the news");
            StringAssert.Contains("Azure|Crimson leads", Box(v, w, Egg(), 250, 375.5, 130 + EggRace.FlipSeconds + 0.1), "its name and a word, not only a longer colour");
            foreach (string name in new[] { "Race Azure Number", "Race Crimson Number", "Race Azure Name", "Race Crimson Name" })
            {
                Text t = Words(v, name);
                Assert.LessOrEqual(ContainedText.NaturalWidth(t), t.rectTransform.sizeDelta.x + 0.5f, name + " is not made smaller to fit");
                Assert.GreaterOrEqual(t.fontSize * DemoHudLayout.Zoom(DemoBox.Kaiju), tv ? TvSize.Words : 20f, name);
            }
            Assert.LessOrEqual(ContainedText.NaturalWidth(Words(v, "Race Azure Name")) + ContainedText.NaturalWidth(Words(v, "Race Crimson Name")), EggRace.BarW - 6f, "the two names keep apart");
        }

        [Test]
        public void TheBarIsCutWhereTheNumbersSayAndEachHasRoomForItsOwn()
        {
            Assert.AreEqual(EggRace.BarW * 0.5f, EggRace.Part(0, 0));
            Assert.AreEqual(EggRace.BarW * 0.6f, EggRace.Part(60, 40), 0.01f);
            Assert.AreEqual(EggRace.Least, EggRace.Part(0, 900));
            Assert.AreEqual(EggRace.BarW - EggRace.Least, EggRace.Part(900, 0));
            Assert.AreEqual("50", EggRace.Number(50, 25));
            Assert.AreEqual("50.4", EggRace.Number(50.4, 50.2), "one leads, so they are not the same number");
            Assert.AreEqual("50", EggRace.Number(50, 50));
        }

        [Test]
        public void AFlipIsSaidForAMomentAndTheFirstLeadIsNoFlip()
        {
            EggRace.Override = true;
            DemoHudView v = View();
            World w = NewWorld();
            StringAssert.Contains("Azure leads", Box(v, w, Egg(), 5, 0, 60), "the first lead is nobody's loss");
            StringAssert.Contains("Crimson in front!", Box(v, w, Egg(), 5, 8, 70));
            StringAssert.Contains("Crimson in front!", Box(v, w, Egg(), 5, 8, 70 + EggRace.FlipSeconds - 0.1));
            StringAssert.Contains("Crimson leads", Box(v, w, Egg(), 5, 8, 70 + EggRace.FlipSeconds + 0.1));
            StringAssert.Contains("Azure in front!", Box(v, w, Egg(), 9, 8, 80));
            string tie = Box(v, w, Egg(), 9, 9, 81);
            StringAssert.DoesNotContain("in front", tie);
            StringAssert.DoesNotContain("leads", tie);
        }

        [Test]
        public void InTheLastTenSecondsItSaysWhoGetsItAndThatIsTheRulesAnswer()
        {
            EggRace.Override = true;
            DemoHudView v = View();
            World w = NewWorld();
            StringAssert.Contains("Azure gets it now", Box(v, w, Egg(9), 9, 8, 231));
            StringAssert.Contains("Crimson gets it now", Box(v, w, Egg(8), 9, 12, 232), "a flip is said as what it means");
            StringAssert.Contains(EggRace.NobodyGets, Box(v, w, Egg(7), 12, 12, 233));
            HudState locked = Egg(6);
            locked.BerserkLocked = true;
            StringAssert.Contains(EggRace.Wild, Box(v, w, locked, 30, 12, 234));
            foreach (string s in new[] { "Crimson gets it now", EggRace.NobodyGets, EggRace.Wild, "Crimson in front!" })
            {
                Text t = Words(v, "Race Line");
                HudText.Set(t, s);
                Assert.LessOrEqual(ContainedText.NaturalWidth(t), t.rectTransform.sizeDelta.x + 0.5f, s);
            }
            foreach ((double a, double c, bool wild) in new[] { (3.0, 2.0, false), (2.0, 3.0, false), (2.0, 2.0, false), (0.0, 0.0, false), (9.0, 1.0, true) })
            {
                w.Match.Allegiance.Azure = a;
                w.Match.Allegiance.Crimson = c;
                w.Match.BerserkLocked = wild;
                Assert.AreEqual(Kaiju.ResolveHatch(w.Match), EggRace.Now(a, c, wild));
            }
        }

        [Test]
        public void TheNewsSaysAFlipOnceAndNeverAfterItHasFlippedBack()
        {
            EggRace.Override = true;
            World w = NewWorld();
            w.Match.Phase = MatchPhase.Playing;
            void At(float t, double azure, double crimson)
            {
                w.Match.Time = t;
                w.Match.Allegiance.Azure = azure;
                w.Match.Allegiance.Crimson = crimson;
                DemoMessages.Tick(t, false);
                EggRace.Tick(w);
            }
            DemoMessages.Tick(1000f, false);
            At(1060f, 10, 0);
            Assert.IsNull(DemoMessages.Text, "the first lead is not news");
            At(1070f, 10, 14);
            Assert.AreEqual(EggRace.Ahead(TeamId.Crimson), DemoMessages.Text);
            At(1071f, 18, 14);
            Assert.IsNull(DemoMessages.Text, "it is not true any more");
            At(1072f, 18, 14);
            Assert.IsNull(DemoMessages.Text, "not every second");
            At(1081f, 18, 14);
            Assert.AreEqual(EggRace.Ahead(TeamId.Azure), DemoMessages.Text);
            w.Match.Hatched = true;
            At(1082f, 18, 14);
            Assert.IsNull(DemoMessages.Text, "there is no egg left");
        }

        [Test]
        public void TheTallerBoxCoversNoOtherBox([Values] bool tv, [Values] bool panel)
        {
            TvSize.Override = tv;
            EggRace.Override = true;
            Rect box = DemoHudLayout.Of(DemoBox.Kaiju, false, panel);
            Assert.AreEqual(EggRace.BoxH * DemoHudLayout.Zoom(DemoBox.Kaiju), box.height, 0.01f);
            foreach (DemoBox b in new[] { DemoBox.Frozen, DemoBox.Line, DemoBox.Score, DemoBox.Load, DemoBox.Player, DemoBox.Wood, DemoBox.Map })
                if (DemoHudLayout.Shown(b, panel)) Assert.IsFalse(box.Overlaps(DemoHudLayout.Of(b, false, panel)), b.ToString());
            if (panel) Assert.IsFalse(box.Overlaps(DemoHudLayout.PanelBoard));
            else Assert.LessOrEqual(box.yMax, -DemoFeedView.RowAt(0).y, "the lines of knock-outs stand under it");
        }

        // ---- after the hatch

        [Test]
        public void AfterTheHatchTheBoxHasNoCorruptionAndStillSaysWhoseItIs([Values] bool two, [Values] bool race, [Values] bool panel)
        {
            MatchScreenTwo.Override = two;
            EggRace.Override = race;
            DemoHudView v = View();
            World w = NewWorld();
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SetCorruption, 40));
            SimStep.Step(w);
            w.Match.Time = 100;
            HudState s = Egg();
            v.Apply(w, s, panel, false, 0.016f);
            Assert.AreEqual(two && !race && !panel ? "40%" : "40", Words(v, "Number").text);   // the new match screen alone writes the sign
            Assert.IsTrue(Words(v, "Number").gameObject.activeInHierarchy, "it can still turn the egg wild");
            s.Hatched = true;
            s.Kaiju = KaijuState.Crimson;
            foreach (double down in new[] { 0.0, 20.0 })
            {
                s.KaijuDownFor = down;
                v.Apply(w, s, panel, false, 0.016f);
                Assert.IsFalse(Words(v, "Number").gameObject.activeInHierarchy);
                Assert.IsFalse(Words(v, "Corruption").gameObject.activeInHierarchy);
                Assert.IsFalse(v.Box(DemoBox.Kaiju).Find("Corruption Bar").gameObject.activeInHierarchy);
                string box = string.Join("|", v.Box(DemoBox.Kaiju).GetComponentsInChildren<Text>(false).Select(t => t.text)).ToLowerInvariant();
                StringAssert.Contains("fights for crimson", box, "down or not");
                StringAssert.DoesNotContain("leads", box);
            }
        }

        [Test]
        public void TheCardTheBoxTheBarAndTheNewsNameTheSameSide()
        {
            foreach (KaijuState k in new[] { KaijuState.Azure, KaijuState.Crimson, KaijuState.Berserk, KaijuState.Neutral })
            {
                // it was fed more by Azure, whatever it does now: the food is history, not a second answer
                string card = string.Join("|", DemoHudWords.CardLines(k, true, 50, 25, 40)), box = MatchScreenTwo.EggLine(k, true);
                StringAssert.Contains(box, card);
                StringAssert.DoesNotContain("chose", card);
                StringAssert.DoesNotContain("orruption", card, "it can change nothing any more");
                StringAssert.DoesNotContain("team that fed it more", card);
                StringAssert.Contains(DemoHudWords.CardSub(k).ToLowerInvariant().Replace("has ", ""), card.ToLowerInvariant());
                if (k != KaijuState.Berserk) Assert.AreEqual(DemoHudWords.Kaiju(k, true), DemoHudWords.OverHead(k));
                var q = new CriticalMass.Runtime.View.Moments.MomentRequest { Id = CriticalMass.Runtime.View.Moments.MomentId.AllegianceTurns, Kaiju = k };
                foreach (KaijuState now in new[] { KaijuState.Azure, KaijuState.Crimson })
                    Assert.AreEqual(now == k, DemoHudWords.Moment(q, now, true) != null, "changed sides is said only while the card says that side");
            }
            StringAssert.Contains("Corruption 40", string.Join("|", DemoHudWords.CardLines(KaijuState.Egg, false, 50, 25, 40)), "an egg's still counts");
        }

        // ---- the last minute

        [Test]
        public void TheLastMinuteIsOnTheScreenOnceAndOnTimeHoweverMuchIsSaid([Values] bool busy)
        {
            World w = NewWorld();
            w.Match.Phase = MatchPhase.Playing;
            w.Match.Hatched = true;
            double end = w.Config.MatchSeconds;
            Assert.Greater(end, 100);
            int times = 0;
            double first = -1;
            bool was = false;
            for (double left = 85; left > 20; left -= 0.05)
            {
                w.Match.Time = end - left;
                float now = (float)(5000 - left);
                DemoMessages.KeepFree = false;   // as the guide does, once a frame
                DemoMessages.KeepFree |= LastMinute.Tick(w);
                if (busy) DemoMessages.Say("News " + (int)(left / 3), Urgency.News, 3f, null, Shout.LeadChange);
                DemoMessages.Tick(now, false);
                bool up = DemoMessages.Text == LastMinute.Words;
                if (up && !was) { times++; if (first < 0) first = left; }
                was = up;
            }
            Assert.AreEqual(1, times);
            Assert.That(first, Is.InRange(59.0, 60.0), "with the clock's own 1:00");
            Assert.IsNull(DemoHudWords.Spoken(AnnouncerTrigger.FinalMinute, "One minute left. Make it count."), "the voice does not write it a second time");
        }

        [Test]
        public void AMatchWithoutAWhistleHasNoLastMinute()
        {
            World w = NewWorld();
            w.Match.Phase = MatchPhase.Playing;
            w.Match.Time = w.Config.MatchSeconds - 59;
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.BoardOpened));
            SimStep.Step(w);
            Assert.IsTrue(DemoHooks.FreePlay(w));
            Assert.IsFalse(LastMinute.Tick(w));
            Assert.IsNull(DemoMessages.Text);
        }
    }
}
