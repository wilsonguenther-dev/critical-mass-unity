using System.Text.RegularExpressions;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The words of the guide, the "Free play" clock box and the line that says why a score stands still.
    /// When each step comes is tested without the engine: Sim.Tests/Demo/GuidedMatchTests.cs.</summary>
    public sealed class DemoGuideTests
    {
        [SetUp]
        public void SetUp()
        {
            DemoHud.Override = true;
            FirstMinutes.Override = true;   // the new look; what runs without it: WithoutTheSwitch...
            DemoMessages.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            DemoMessages.Clear();
            DemoHud.Override = null;
            FirstMinutes.Override = null;
            GuideHatch.Override = null;
        }

        [Test]
        public void WithoutTheSwitchTheWordsAreTheApprovedOnes()
        {
            FirstMinutes.Override = null;
            Assert.IsFalse(FirstMinutes.Default, "the owners see pictures first");
            Assert.IsFalse(FirstMinutes.On);
            var s = new HudState { HasPlayer = true, Alive = true, Carry = CarryKind.Biomass, CarryAmount = 5, UntilHatch = 100 };
            Assert.AreEqual("Take your biomass to the egg", DemoHudWords.Line(GuideStep.None, s));
            s.Carry = CarryKind.Corruption;
            Assert.AreEqual("Take the dark crystals to the egg to turn it wild", DemoHudWords.Line(GuideStep.None, s));
            s.AtEgg = true;   // there the line has to name the button, switch or no switch: without it nobody found out how to feed the egg
            Assert.AreEqual(DemoGuide.HoldToFeed, DemoHudWords.Line(GuideStep.None, s));
            s.Carry = CarryKind.Biomass;
            Assert.AreEqual(DemoGuide.HoldToFeed, DemoHudWords.Line(GuideStep.Throw, s));
            s.AtEgg = false;
            s.Carry = CarryKind.Biomass;
            s.Hatched = true;
            Assert.AreEqual(DemoGuide.NoUse, DemoHudWords.Line(GuideStep.None, s), "a repair, so it is there without the switch");
            Assert.AreEqual("You are on the hill: your team scores", Say(GuideStep.Stand));
            Assert.AreEqual("Two teams. One hill. One egg.", CriticalMass.Runtime.Menus.LoadingScreen.DemoStory);
            GuideHatch.Override = true;
            Assert.IsFalse(GuideHatch.On, "he speaks the new first minutes");
            FirstMinutes.Override = true;
            Assert.IsTrue(GuideHatch.On);
        }

        [Test]
        public void TheHillOpensLateOnlyAfterAYesAndThenItIsSaid()
        {
            Assert.IsFalse(HillOpens.Default, "a rule of the match: the owners decide");
            try
            {
                var rules = new CriticalMass.Runtime.Flow.MatchRules { Sandbox = true };
                GameConfig cfg = GameConfig.CreateDefault();
                HillOpens.Override = false;
                rules.ApplyTo(cfg);
                Assert.AreEqual(0, cfg.Depth.Demo.HillOpensAfter);
                cfg = GameConfig.CreateDefault();
                HillOpens.Override = true;
                rules.ApplyTo(cfg);
                Assert.AreEqual(DemoRules.HillOpensAfter, cfg.Depth.Demo.HillOpensAfter);
            }
            finally { HillOpens.Override = null; }
            var s = new HudState { HasPlayer = true, Alive = true, UntilHatch = 100, HillOpensIn = 4, ClockRemaining = 400 };
            Assert.AreEqual("The hill opens in 4", DemoHudWords.Line(GuideStep.Stand, s), "he is there and nothing counts yet");
            Assert.AreEqual("The hill opens in 4", MatchScreenTwo.Chip(s));
            Assert.AreSame(HillOpens.In(4), HillOpens.In(4), "built once");
            s.OffHill = true;
            Assert.AreEqual("Go to the hill", DemoHudWords.Line(GuideStep.Follow, s), "on his way there the line stays");
            s.HillOpensIn = 0;
            s.OffHill = false;
            Assert.AreNotEqual("The hill opens in 4", DemoHudWords.Line(GuideStep.Stand, s));
        }

        static string Say(GuideStep s) => DemoGuide.Words(s, ControlDevice.KeyboardMouse);

        [Test]
        public void TheLinesAreTheAgreedOnes()
        {
            foreach ((GuideStep step, string words) in new[]
            {
                (GuideStep.Crown, "Follow the crown marker to the hill"), (GuideStep.Ring, "Get on the hill. A Warrior counts as two"), (GuideStep.Scores, "Your team scores every second here"),
                (GuideStep.Bush, "Hold E to pick up biomass"), (GuideStep.Throw, "Biomass. Take it to the egg"),
                (GuideStep.Bridge, "Walk to the marked bridge"), (GuideStep.Dig, "Press F to dig it away"), (GuideStep.PutBack, "Press F again to put it back"),
                (GuideStep.ThrowTnt, "Press F to throw TNT"), (GuideStep.LandTnt, "Land it on the marked ground"), (GuideStep.ThrowAgain, "Press F to throw again at the mark"), (GuideStep.Crater, "Holes stop anyone walking through"),
                (GuideStep.Wall, "Press F to build a wall"), (GuideStep.Stack, "Press F again to stack it"), (GuideStep.Walls, null), (GuideStep.BreakOwn, "Wall in your way? Step up and swing"),
                (GuideStep.Friends, "Stay close to your team"), (GuideStep.Heal, "Left click a hurt teammate to heal"), (GuideStep.KeepUp, "Heal your team: that's your job"),
                (GuideStep.Pillar, "Hit the pillar: it falls into a slope to climb"), (GuideStep.Follow, "Go to the hill"), (GuideStep.Stand, "Standing on the hill scores"),
                (GuideStep.HillWins, null), (GuideStep.EggNews, null),
                (GuideStep.Gather, "Hold E to pick up biomass, then feed the egg"), (GuideStep.Feed, "Hold E to pick up biomass, then feed the egg"),
            })
                Assert.AreEqual(words, Say(step), step.ToString());
            Assert.AreEqual("You're the Demolitionist, on Azure", DemoGuide.Who(ClassId.Demolitions, TeamId.Azure));
            Assert.AreEqual("You're the Warrior, on Crimson", DemoGuide.Who(ClassId.Warrior, TeamId.Crimson));
            Assert.AreEqual("Hold E to feed the egg", DemoGuide.HoldWords(ControlDevice.KeyboardMouse));
            Assert.AreEqual("Turn the mouse wheel, then F puts it back", DemoGuide.PutBackWords(ControlDevice.KeyboardMouse, false), "after one square his tool still digs");
            Assert.AreEqual("It chose Azure. On the hill it stops your points", DemoGuide.Chose(KaijuState.Azure, TeamId.Azure), "the rule, once before it matters");
            try
            {
                KaijuHillRule.Override = false;
                Assert.AreEqual("It chose Azure. Now hold the hill", DemoGuide.Chose(KaijuState.Azure, TeamId.Azure), "without the rule nothing of it is said");
            }
            finally { KaijuHillRule.Override = null; }
            Assert.AreEqual("It chose Crimson. Hit it together to knock it down", DemoGuide.Chose(KaijuState.Crimson, TeamId.Azure));
            Assert.AreEqual("It chose nobody. Now hold the hill", DemoGuide.Chose(KaijuState.Neutral, TeamId.Azure));
            Assert.AreEqual("The kaiju is wild. Keep away from it", DemoGuide.Chose(KaijuState.Berserk, TeamId.Azure));
            Assert.AreEqual("It chose Azure. Hit it together to knock it down", DemoGuide.Chose(KaijuState.Azure, TeamId.Crimson), "for a Crimson player it is the other way round");
        }

        /// <summary>A first-time player read "F1: corruption to 100, then Hatch now" as his goal. Nothing he can see may speak of our tools.</summary>
        [Test]
        public void NoGoalTipOrBannerSpeaksOfTheDemoTools()
        {
            var tools = new Regex(@"\bF1\b|\bF2\b|D-pad left|demo (tools|controls|board)|corruption to|hatch (it |the egg )?now|raise corruption", RegexOptions.IgnoreCase);
            var all = new System.Collections.Generic.List<string>();
            foreach (ControlDevice d in System.Enum.GetValues(typeof(ControlDevice)))
            {
                foreach (GuideStep s in System.Enum.GetValues(typeof(GuideStep))) all.Add(DemoGuide.Words(s, d));
                foreach (ClassId c in ClassIds.All) foreach (bool hatched in new[] { false, true }) all.Add(CriticalMass.Runtime.Onboarding.ClassGoals.Tip(c, d, hatched));
                all.Add(DemoGuide.FeedWords(d));
            }
            foreach (HudState s in Moments())
                foreach (GuideStep step in System.Enum.GetValues(typeof(GuideStep))) all.Add(DemoHudWords.Line(step, s));
            foreach (CriticalMass.Runtime.Audio.AnnouncerLine l in CriticalMass.Runtime.Audio.AnnouncerLines.Table) { all.Add(l.Text); all.Add(DemoHudWords.Spoken(l.Trigger, l.Text)); }
            foreach (CriticalMass.Runtime.Flow.MatchMode m in System.Enum.GetValues(typeof(CriticalMass.Runtime.Flow.MatchMode))) all.Add(CriticalMass.Runtime.Flow.PlayModes.Info(m).Line);
            foreach (string s in all) if (s != null) Assert.IsFalse(tools.IsMatch(s), s);
        }

        /// <summary>A normal match in moments: every class, both teams, each hill, before and after the hatch, each load.</summary>
        static System.Collections.Generic.IEnumerable<HudState> Moments()
        {
            foreach (ClassId c in ClassIds.All)
                foreach (TeamId t in new[] { TeamId.Azure, TeamId.Crimson })
                    foreach (HillState h in System.Enum.GetValues(typeof(HillState)))
                        foreach (KaijuState k in System.Enum.GetValues(typeof(KaijuState)))
                            foreach (CarryKind carry in new[] { CarryKind.None, CarryKind.Biomass, CarryKind.Corruption })
                                yield return new HudState
                                {
                                    HasPlayer = true, Alive = true, Hp = 80, MaxHp = 100, Team = t, Cls = c, Hill = h, Kaiju = k, Hatched = k != KaijuState.Egg, UntilHatch = k == KaijuState.Egg ? 120 : 0,
                                    Carry = carry, CarryAmount = carry == CarryKind.None ? 0 : 5, KaijuBlocksHill = -1, ClockRemaining = 200,
                                };
        }

        [Test]
        public void EveryMomentOfAMatchHasOneGoalThatCanBeDoneNow()
        {
            foreach (HudState s in Moments())
                foreach (GuideStep step in System.Enum.GetValues(typeof(GuideStep)))
                {
                    if (step == GuideStep.Quiet || (step != GuideStep.None && s.Hatched != (step == GuideStep.Hatch))) continue;   // after the hatch only its line and the ordinary goal
                    string line = DemoHudWords.Line(step, s), at = s.Cls + " " + s.Team + " " + s.Kaiju + " " + s.Carry + " " + step;
                    Assert.IsNotEmpty(line, at);
                    Assert.LessOrEqual(line.Length, 56, line);
                    if (s.Hatched) Assert.IsFalse(line.Contains("egg") || line.Contains("bulb"), at + ": " + line);
                }
        }

        /// <summary>The Farmer's goal went away after six seconds, because his team had already fed the egg more, and a player who was looking for
        /// the bulb was told to stand on the hill. Now the goal of every class is its line until it is done once; what is more urgent goes first.</summary>
        [Test]
        public void TheGoalOfHisClassStaysUntilItIsDone()
        {
            foreach (ClassId c in ClassIds.All)
            {
                HudState s = State(false, -1, TeamId.Azure);
                s.Hatched = false; s.Kaiju = KaijuState.Egg; s.UntilHatch = 100; s.Cls = c; s.OffHill = true; s.AllegianceAzure = 80; s.GoalOpen = true;
                string goal = CriticalMass.Runtime.Onboarding.ClassGoals.Line(c, CriticalMass.Runtime.Input.ControlDevice.KeyboardMouse);
                Assert.AreEqual(goal, DemoHudWords.Line(GuideStep.None, s), c.ToString());
                Assert.AreEqual(DemoAsks.OfClass(c), DemoHudWords.AskOf(DemoHudWords.Line(GuideStep.None, s), c), c + ": the mark is for what the line says");
                s.GoalOpen = false;
                if (c == ClassId.Farmer)   // his job is the egg, round after round: done means that he has fed it, and then it wants more until it is safe
                {
                    s.HasFed = true;
                    Assert.AreEqual(DemoGuide.FetchMore, DemoHudWords.Line(GuideStep.None, s), "Farmer, done: the next round");
                    s.EggSafe = true;
                }
                Assert.AreEqual(DemoHudWords.GoToTheHill, DemoHudWords.Line(GuideStep.None, s), c + ", done");
                s.HasFed = s.EggSafe = false;
                Assert.AreEqual(DemoAsk.None, DemoHudWords.AskOf(DemoHudWords.GoToTheHill, c));
                s.GoalOpen = true;
                s.Carry = CarryKind.Biomass; s.CarryAmount = 3;
                Assert.AreEqual(DemoHudWords.TakeToTheEgg, DemoHudWords.Line(GuideStep.None, s), c + " holds something: that first");
                s.Carry = CarryKind.None; s.CarryAmount = 0;
                if (c == ClassId.Farmer) continue;
                s.OffHill = false; s.Hill = HillState.Crimson;
                Assert.AreEqual(DemoHudWords.PushCrimson, DemoHudWords.Line(GuideStep.None, s), c + " stands on a hill that is not his team's: that first");
            }
        }

        [Test]
        public void NobodyIsSentToABulbWhenNoneHasAnything()
        {
            HudState s = State(false, -1, TeamId.Azure);
            s.Hatched = false; s.Kaiju = KaijuState.Egg; s.UntilHatch = 100; s.Cls = ClassId.Farmer; s.GoalOpen = true; s.NoBulb = true;
            foreach (GuideStep step in new[] { GuideStep.None, GuideStep.Bush, GuideStep.Gather, GuideStep.Feed }) Assert.AreEqual(DemoHudWords.Goal(s.Hill, s.Team, false), DemoHudWords.Line(step, s), step.ToString());
        }

        /// <summary>The word in the line, the name of the mark and the picture on it are of the same thing.</summary>
        [Test]
        public void TheMarkIsCalledWhatTheLineCallsIt()
        {
            StringAssert.Contains(DemoMarks.GoalName(DemoAsk.FeedTheEgg).ToLowerInvariant(), DemoGuide.FeedTheEgg);
            StringAssert.Contains(DemoMarks.GoalName(DemoAsk.OpenTheHillWall).ToLowerInvariant(), DemoGuide.GoalLine(ClassId.Miner));
            StringAssert.Contains(DemoMarks.GoalName(DemoAsk.HealAFriend).ToLowerInvariant(), DemoGuide.GoalLine(ClassId.Healer));
            Assert.AreEqual(DemoMarks.Bush, DemoMarks.GoalName(GuideStep.Gather));
            foreach (string l in CriticalMass.Runtime.Game.MatchWords.ShortGoals) StringAssert.DoesNotContain("bush", l);
        }

        [Test]
        public void AThrowThatLiesOnTheGroundIsTheLineUntilItIsPickedUp()
        {
            HudState s = State(false, -1, TeamId.Azure);
            s.Hatched = false; s.Kaiju = KaijuState.Egg; s.UntilHatch = 100; s.Carry = CarryKind.None; s.CarryAmount = 0;
            s.Loose = DemoHooks.LooseLoad.MissedTheEgg;
            foreach (GuideStep step in new[] { GuideStep.None, GuideStep.Stand, GuideStep.Gather }) Assert.AreEqual(DemoHudWords.Missed, DemoHudWords.Line(step, s));
            s.Loose = DemoHooks.LooseLoad.OnTheGround;
            Assert.AreEqual(DemoHudWords.OnTheGround, DemoHudWords.Line(GuideStep.None, s));
            s.BerserkLocked = true;
            Assert.AreEqual(DemoHudWords.Goal(s.Hill, s.Team, false), DemoHudWords.Line(GuideStep.None, s), "nothing to win with it any more");
        }

        [Test]
        public void WhatIHoldIsExplained()
        {
            HudState s = State(false, -1, TeamId.Azure);
            s.Hatched = false; s.Kaiju = KaijuState.Egg; s.UntilHatch = 100; s.Carry = CarryKind.Biomass; s.CarryAmount = 5;
            foreach (GuideStep step in new[] { GuideStep.None, GuideStep.Pillar, GuideStep.Stand, GuideStep.Throw, GuideStep.Feed })
                Assert.AreEqual("Biomass. Take it to the egg", DemoHudWords.Line(step, s), step.ToString());
            s.Carry = CarryKind.Corruption;
            Assert.AreEqual("Dark crystal. It turns the egg wild", DemoHudWords.Line(GuideStep.None, s));
            s.AtEgg = true;
            Assert.AreEqual(DemoGuide.HoldToFeed, DemoHudWords.Line(GuideStep.None, s), "he stands at the egg");
            s.Carry = CarryKind.Biomass;
            Assert.AreEqual(DemoGuide.HoldToFeed, DemoHudWords.Line(GuideStep.Throw, s));
            s.AtEgg = false;
            s.Carry = CarryKind.Corruption;
            s.BerserkLocked = true;
            Assert.AreEqual(DemoHudWords.Goal(s.Hill, s.Team, false), DemoHudWords.Line(GuideStep.None, s), "it is wild already, and crystals cannot be put down");
            s.Carry = CarryKind.Biomass;
            Assert.AreEqual(DemoGuide.NoUse, DemoHudWords.Line(GuideStep.None, s), "nobody wins a wild one with food");
            s.BerserkLocked = false; s.Hatched = true; s.Kaiju = KaijuState.Azure;
            Assert.AreEqual(DemoGuide.NoUse, DemoHudWords.Line(GuideStep.None, s));
            Assert.AreEqual("Biomass is no use now. X throws it down", DemoGuide.NoUseWords("X"));
            s.Kaiju = KaijuState.Crimson; s.KaijuNear = true;
            Assert.AreEqual(DemoHudWords.HitCrimsons, DemoHudWords.Line(GuideStep.None, s), "danger first");
            s.Alive = false;
            Assert.AreEqual("", DemoHudWords.Line(GuideStep.None, s), "knocked out: the page says what he can do");
        }

        [Test]
        public void AFarmerFeedsUntilTheEggIsSafeAndNobodyStartsTooLate()
        {
            HudState s = State(false, -1, TeamId.Azure);
            s.Hatched = false; s.Kaiju = KaijuState.Egg; s.UntilHatch = 100; s.Cls = ClassId.Farmer;
            Assert.AreEqual(DemoGuide.FeedTheEgg, DemoHudWords.Line(GuideStep.None, s));
            s.AllegianceAzure = 5;
            Assert.AreEqual(DemoGuide.FeedTheEgg, DemoHudWords.Line(GuideStep.None, s), "one piece more than they did is no reason to stop");
            s.EggSafe = true;
            Assert.AreEqual(DemoHudWords.Goal(s.Hill, s.Team, false), DemoHudWords.Line(GuideStep.None, s), "they cannot catch up any more");
            s.Team = TeamId.Crimson; s.EggSafe = false;
            Assert.AreEqual(DemoGuide.FeedTheEgg, DemoHudWords.Line(GuideStep.None, s));
            s.UntilHatch = DemoHudWords.TooLateToFeed;
            Assert.AreEqual("Fight Azure off the hill", DemoHudWords.Line(GuideStep.None, s));
            Assert.AreEqual("Fight Azure off the hill", DemoHudWords.Line(GuideStep.Feed, s), "the guide does not send him either");
        }

        /// <summary>"Go to the hill" stood there while a Farmer stood at a bulb, and while he carried.</summary>
        [Test]
        public void AFarmersLineIsHisJobFromTheFirstSecondToTheHatch()
        {
            FirstMinutes.Override = null;
            HudState s = State(false, -1, TeamId.Azure);
            s.Hatched = false; s.Kaiju = KaijuState.Egg; s.UntilHatch = 230; s.Cls = ClassId.Farmer; s.OffHill = true; s.GoalOpen = true;
            string Now(GuideStep step = GuideStep.Follow) => DemoHudWords.Line(step, s);
            Assert.AreEqual(DemoGuide.FeedTheEgg, Now(), "on his way");
            s.OnPad = s.Still = true;
            Assert.AreEqual(DemoGuide.FeedTheEgg, Now(), "the mark leads him out of his base");
            Assert.AreEqual(DemoAsk.FeedTheEgg, DemoHudWords.AskOf(Now(), s.Cls));
            s.OnPad = s.Still = false; s.AtBulb = true; s.AllegianceAzure = 50; s.GoalOpen = false;
            Assert.AreEqual(DemoGuide.FeedTheEgg, Now(), "at the bulb nobody calls him away, whoever has fed it more");
            s.Carry = CarryKind.Biomass;
            for (int n = 1; n < DemoHudWords.Armful; n++) { s.CarryAmount = n; Assert.AreEqual(DemoGuide.FillArms, Now(), n + ": he does not know yet how much he can carry"); }
            s.InAFight = true;
            Assert.AreNotEqual(DemoGuide.FillArms, Now(), "not while he is hit");
            s.InAFight = false; s.UntilHatch = DemoHudWords.FillUntil;
            Assert.AreEqual(DemoHudWords.TakeToTheEgg, Now(), "no time for more");
            s.UntilHatch = 230; s.CarryAmount = DemoHudWords.Armful;
            Assert.AreEqual(DemoHudWords.TakeToTheEgg, Now());
            s.HasFilled = true;   // from then on he decides himself
            for (int n = 1; n < DemoHudWords.WorthTheWalk; n++) { s.CarryAmount = n; Assert.AreEqual(DemoGuide.FeedTheEgg, Now(), n + " is not worth the walk"); }
            s.CarryAmount = DemoHudWords.WorthTheWalk;
            Assert.AreEqual(DemoHudWords.TakeToTheEgg, Now());
            s.AtBulb = false; s.CarryAmount = 1;
            Assert.AreEqual(DemoHudWords.TakeToTheEgg, Now(), "he has left the bulb: what he has goes to the egg");
            s.AtEgg = true;
            Assert.AreEqual(DemoGuide.HoldToFeed, Now());
            s.AtEgg = false; s.Carry = CarryKind.None; s.CarryAmount = 0; s.HasFed = true;
            foreach (GuideStep step in new[] { GuideStep.Follow, GuideStep.Stand, GuideStep.None }) Assert.AreEqual(DemoGuide.FetchMore, Now(step), "he has fed it: the next round, not the hill");
            Assert.AreEqual(DemoAsk.FeedTheEgg, DemoHudWords.AskOf(Now(), s.Cls), "and the mark is at the next bulb");
            s.InAFight = true;
            Assert.AreEqual(string.Empty, Now(), "a fight on his way does not send him to the hill, and the bulb waits for its end");
            s.OffHill = false;
            Assert.AreEqual(DemoHudWords.OnTheHill, Now(GuideStep.None), "on the hill the bulbs wait for the end of the fight");
            s.InAFight = false;
            Assert.AreEqual(DemoGuide.FetchMore, Now(GuideStep.None));
            s.OffHill = s.EggSafe = true;
            Assert.AreEqual(DemoHudWords.GoToTheHill, Now(GuideStep.None), "they cannot catch up at the egg");
            s.EggSafe = false; s.HillSlips = true;
            Assert.AreEqual(DemoHudWords.GoToTheHill, Now(GuideStep.None), "they run away with the hill");
            s.AtBulb = true;
            Assert.AreEqual(DemoGuide.FetchMore, Now(GuideStep.None), "but nobody calls him away from the bulb he stands at");
            s.AtBulb = s.HillSlips = false; s.UntilHatch = DemoHudWords.TooLateToFeed;
            Assert.AreEqual(DemoHudWords.GoToTheHill, Now(GuideStep.None), "he would come too late");
            s.UntilHatch = 230;
            Assert.AreEqual(DemoGuide.FetchMore, Now(GuideStep.Stand));
            s.OffHill = false;
            Assert.AreEqual(DemoHudWords.OnTheHill, Now(GuideStep.Stand), "he stands there and it scores");
            s.OffHill = true; s.Hatched = true; s.Kaiju = KaijuState.Azure; s.UntilHatch = 0;
            Assert.AreEqual(DemoHudWords.GoToTheHill, Now(GuideStep.None), "after the hatch the hill");
            s.Hatched = false; s.Kaiju = KaijuState.Egg; s.UntilHatch = 230; s.GoalOpen = true; s.Wins = true; s.ClockRemaining = 478;
            Assert.AreEqual(DemoHudWords.Wins(TeamId.Azure, 478), Now(), "what wins is still the first thing said");
            s.Wins = false;
            foreach (ClassId c in ClassIds.All)
            {
                if (c == ClassId.Farmer) continue;
                s.Cls = c;
                Assert.AreEqual(DemoHudWords.GoToTheHill, Now(), c + ": what he is best at is done there");
            }
        }

        /// <summary>Both take hold once and let go later, so the line does not go to and fro with every piece and every point.</summary>
        [Test]
        public void TheHillCallsAFarmerLateAndDoesNotFlicker()
        {
            Assert.IsFalse(HudState.IsEggSafe(false, 150, 60, 60), "nine pieces ahead and a minute to go");
            Assert.IsTrue(HudState.IsEggSafe(false, 220, 60, 60));
            Assert.IsTrue(HudState.IsEggSafe(true, 220, 80, 60), "two pieces for them do not change it back");
            Assert.IsFalse(HudState.IsEggSafe(true, 220, 100, 60), "four do");
            Assert.IsFalse(HudState.IsHillSlipping(false, 20, 49));
            Assert.IsTrue(HudState.IsHillSlipping(false, 20, 50));
            Assert.IsTrue(HudState.IsHillSlipping(true, 30, 50));
            Assert.IsFalse(HudState.IsHillSlipping(true, 31, 50));
            StringAssert.Contains("biomass", DemoGuide.FetchMore);
        }

        [Test]
        public void TheWordsAboutTheViewComeOnlyWhenTheyHelp()
        {
            const double Never = double.PositiveInfinity;
            Assert.IsFalse(ViewHintGate.Show, "the faint line of the full game is not drawn in the demo match");
            Assert.IsFalse(ViewHintGate.Due(3, Never, false), "first how to walk");
            Assert.IsTrue(ViewHintGate.Due(ViewHintGate.FirstAt + 1, Never, false));
            Assert.IsFalse(ViewHintGate.Due(60, Never, false));
            Assert.IsTrue(ViewHintGate.Due(60, 1, false), "he has just changed it");
            Assert.IsFalse(ViewHintGate.Due(60, ViewHintGate.ChangeSeconds, false));
            Assert.IsFalse(ViewHintGate.Due(ViewHintGate.FirstAt + 1, 1, true), "a controller has no F5");
            ViewHintGate.Forget();
            Assert.AreEqual(Never, ViewHintGate.SinceChange(1, 10f), "the first look is no change");
            Assert.AreEqual(0, ViewHintGate.SinceChange(0, 12f), 1e-4);
            Assert.AreEqual(3, ViewHintGate.SinceChange(0, 15f), 1e-4);
            ViewHintGate.Forget();
        }

        [Test]
        public void EveryStepHasWordsOnEveryDevice()
        {
            foreach (ControlDevice d in System.Enum.GetValues(typeof(ControlDevice)))
                foreach (GuideStep s in System.Enum.GetValues(typeof(GuideStep)))
                {
                    if (s == GuideStep.None || s == GuideStep.Hatch || s == GuideStep.Quiet || s == GuideStep.Who) continue;
                    if (s == GuideStep.Walls || s == GuideStep.HillWins || s == GuideStep.EggNews) { Assert.IsNull(DemoGuide.Words(s, d), s + ": said elsewhere or never"); continue; }
                    string words = DemoGuide.Words(s, d);
                    Assert.IsFalse(string.IsNullOrEmpty(words), s.ToString());
                    Assert.IsFalse(Regex.IsMatch(words, "[{}]"), words);
                    Assert.LessOrEqual(words.Length, 72, words);
                }
        }

        /// <summary>Every line in the letters of the goal line, at the normal size and at TV size, with every device: whole, in its room.</summary>
        [Test]
        public void EveryLineFitsTheGoalLineOnEveryScreen([Values] bool tv, [Values] bool pad)
        {
            ControlDevice d = pad ? ControlDevice.Gamepad : ControlDevice.KeyboardMouse;
            CriticalMass.Runtime.Hud.Style.TvSize.Override = tv;
            var go = new GameObject("Line", typeof(RectTransform));
            try
            {
                Text t = DemoHudUi.Words(go.transform, "Goal", CMTokens.Ui, DemoHudView.LineWordsPx, Color.white, TextAnchor.MiddleCenter, 0f, 0f, 2000f);
                var all = new System.Collections.Generic.List<string> { DemoGuide.HoldWords(d), DemoGuide.NoUseWords("X"), DemoGuide.PutBackWords(d, false), DemoHudWords.TakeCrystals, DemoHudWords.Missed, DemoHudWords.OnTheGround };
                foreach (GuideStep s in System.Enum.GetValues(typeof(GuideStep))) if (DemoGuide.Words(s, d) is string w) all.Add(w);
                foreach (ClassId c in ClassIds.All) foreach (TeamId team in new[] { TeamId.Azure, TeamId.Crimson }) all.Add(DemoGuide.Who(c, team));
                foreach (bool panel in new[] { false, true })
                    foreach (string w in all)
                    {
                        HudText.Set(t, w);
                        Assert.LessOrEqual(t.preferredWidth + 60f, DemoHudLayout.LineRoom(panel), w);
                    }
            }
            finally
            {
                CriticalMass.Runtime.Hud.Style.TvSize.Override = null;
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>The lines are built once each. One built with the switch on must not stay when it goes off, or the other way round.</summary>
        [Test]
        public void TheLineFollowsTheSwitchOfTheFirstMinutes()
        {
            for (int k = 0; k < 2; k++)
            {
                FirstMinutes.Override = true;
                Assert.AreEqual("Standing on the hill scores", DemoGuide.Line(GuideStep.Stand, KaijuState.Egg, TeamId.Azure));
                FirstMinutes.Override = false;
                Assert.AreEqual("You are on the hill: your team scores", DemoGuide.Line(GuideStep.Stand, KaijuState.Egg, TeamId.Azure));
                Assert.AreSame(DemoGuide.Line(GuideStep.Gather, KaijuState.Egg, TeamId.Azure), DemoGuide.Line(GuideStep.Gather, KaijuState.Egg, TeamId.Azure), "nothing is built per frame");
            }
        }

        /// <summary>Words too wide for their box are drawn smaller, down to 70 %, and cut after that. On the normal screen every line stands at its
        /// full size; at TV size and beside the demo board none may be cut.</summary>
        [Test]
        public void NoGoalAndNoClassGoalIsCutInItsBox([Values] bool tv, [Values] bool panel, [Values] bool jobs)
        {
            const float GoalAir = 60f, NewsAir = 52f, Smallest = 0.7f;
            FirstMinutes.Override = jobs;
            CriticalMass.Runtime.Hud.Style.TvSize.Override = tv;
            var go = new GameObject("Line", typeof(RectTransform));
            try
            {
                Text goal = DemoHudUi.Words(go.transform, "Goal", CMTokens.Ui, DemoHudView.LineWordsPx, Color.white, TextAnchor.MiddleCenter, 0f, 0f, 2000f);
                Text news = DemoHudUi.Words(go.transform, "News", CMTokens.Lean, 34, Color.white, TextAnchor.MiddleCenter, 0f, 0f, 2000f);
                float room = DemoHudLayout.LineRoom(panel), share = tv || panel ? Smallest : 1f;
                void Fits(Text t, string line, float air)
                {
                    HudText.Set(t, line);
                    Assert.LessOrEqual(t.preferredWidth * share + air, room, line);
                }
                var goals = new System.Collections.Generic.HashSet<string>
                {
                    DemoHudWords.NoScoreOurs, DemoHudWords.NoScoreAzure, DemoHudWords.NoScoreCrimson, DemoHudWords.WildHill, DemoHudWords.KeepOut, DemoHudWords.HitAzures, DemoHudWords.HitCrimsons,
                    DemoHudWords.TakeToTheEgg, DemoHudWords.TakeCrystals, DemoHudWords.Missed, DemoHudWords.OnTheGround, DemoHudWords.PushAzure, DemoHudWords.PushCrimson, DemoGuide.NoUseWords("Right stick"), HillOpens.In(15),
                    DemoHudWords.StayOnTheHill, DemoHudWords.OnTheHill, DemoHudWords.Wins(TeamId.Azure, 480), DemoHudWords.Wins(TeamId.Crimson, 900),
                    DemoHudWords.BulbsAre, FirstLines.EggBeat, FirstLines.OurPoints, DemoGuide.Chose(KaijuState.Azure, TeamId.Azure), DemoGuide.Chose(KaijuState.Crimson, TeamId.Crimson),
                };
                goals.Add(FirstLines.YouFed);
                goals.Add(YoungNews.Line);
                foreach (TeamId t in new[] { TeamId.Azure, TeamId.Crimson }) goals.Add(GuardNest.Line(t));
                foreach (ClassId c in ClassIds.All) foreach (HillFree.Use u in System.Enum.GetValues(typeof(HillFree.Use))) { string l = HillFree.Line(c, u); if (l != null) goals.Add(l); }
                foreach (string line in new[] { DemoHudWords.GoToTheHill, DemoHudWords.HealingSpot, "It chose Crimson. " + DemoHudWords.NowTheHill }) Fits(goal, line, GoalAir + DemoHudView.WayRoom);
                foreach (HudState s in Moments())
                    foreach (GuideStep step in System.Enum.GetValues(typeof(GuideStep))) goals.Add(DemoHudWords.Line(step, s));
                foreach (string line in goals) Fits(goal, line, GoalAir);
                foreach (ClassId c in ClassIds.All)
                {
                    foreach (ControlDevice d in System.Enum.GetValues(typeof(ControlDevice))) Fits(news, CriticalMass.Runtime.Onboarding.ClassGoals.Line(c, d), NewsAir);
                    Fits(news, CriticalMass.Runtime.Onboarding.ClassGoals.DoneLine(c), NewsAir);
                }
            }
            finally
            {
                CriticalMass.Runtime.Hud.Style.TvSize.Override = null;
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheFirstThreeSecondsAreQuietAndThenEverythingComesIn()
        {
            Assert.AreEqual(0f, DemoGuide.Shows(GuideStep.Quiet, 1));
            Assert.AreEqual(0f, DemoGuide.Shows(GuideStep.Who, GuidedMatch.QuietFor));
            Assert.AreEqual(1f, DemoGuide.Shows(GuideStep.Who, GuidedMatch.QuietFor + DemoGuide.ComeIn), 1e-4f);
            Assert.AreEqual(1f, DemoGuide.Shows(GuideStep.None, 0), "the guide is off");
            Assert.AreEqual("", DemoHudWords.Line(GuideStep.Quiet, State(false, -1, TeamId.Azure)));
            Assert.IsTrue(CriticalMass.Runtime.Menu.GameSettings.GuideOn, "on unless somebody switches it off");
            CollectionAssert.Contains(CriticalMass.Runtime.Menu.GameSettings.AllKeys, CriticalMass.Runtime.Menu.GameSettings.GuideKey);
        }

        [Test]
        public void WhatHeHoldsShowsTheWayOnlyWhileTheEggTakesIt()
        {
            Assert.IsTrue(GuideGroundView.ShowsTheWay(CarryKind.Biomass, 1, true, false, false));
            Assert.IsTrue(GuideGroundView.ShowsTheWay(CarryKind.Corruption, 1, true, false, false));
            Assert.IsFalse(GuideGroundView.ShowsTheWay(CarryKind.Biomass, 1, true, true, false), "the egg is gone");
            Assert.IsFalse(GuideGroundView.ShowsTheWay(CarryKind.Biomass, 1, true, false, true), "it will hatch wild whatever he brings");
            Assert.IsFalse(GuideGroundView.ShowsTheWay(CarryKind.Biomass, 1, false, false, false));
            Assert.IsFalse(GuideGroundView.ShowsTheWay(CarryKind.None, 0, true, false, false));
            Assert.Greater(GuideGroundView.DotSize(1f), GuideGroundView.DotSize(6f), "it fades out with the distance");
        }

        [Test]
        public void TheHatchlingWaitsForAYesAndStandsClearOfTheBoxes([Values] bool tv)
        {
            Assert.IsFalse(GuideHatch.Default);
            Assert.IsFalse(GuideHatch.On);
            Assert.AreEqual("Nice", GuideHatch.Praise(1));
            Assert.AreEqual("That's it", GuideHatch.Praise(2));
            CriticalMass.Runtime.Hud.Style.TvSize.Override = tv;
            try
            {
                foreach (bool upper in new[] { false, true })
                    foreach (DemoBox b in new[] { DemoBox.Load, DemoBox.Player, DemoBox.Wood, DemoBox.Score, DemoBox.Line, DemoBox.Prompt, DemoBox.Kaiju, DemoBox.Map })
                        Assert.IsFalse(MascotGuide.DemoSeat(upper).Overlaps(DemoHudLayout.Of(b, true, false)), (upper ? "upper " : "lower ") + b);
            }
            finally { CriticalMass.Runtime.Hud.Style.TvSize.Override = null; }
        }

        static HudState State(bool freePlay, int blocked, TeamId mine) => new HudState
        {
            HasPlayer = true, Alive = true, Hp = 80, MaxHp = 100, Team = mine, Hill = HillState.Azure, ClockRemaining = 0, FreePlay = freePlay,
            ScoreAzure = 41, ScoreCrimson = 58, HillShareAzure = 0.4f, Kaiju = KaijuState.Azure, Hatched = true, KaijuBlocksHill = blocked,
        };

        [Test]
        public void TheScoreThatStandsStillIsExplained()
        {
            Assert.AreEqual("No points until your kaiju leaves the hill", DemoHudWords.Line(GuideStep.None, State(false, 0, TeamId.Azure)));
            Assert.AreEqual("No points for Azure: its kaiju is on the hill", DemoHudWords.Line(GuideStep.None, State(false, 0, TeamId.Crimson)));
            Assert.AreEqual("No points for Crimson: its kaiju is on the hill", DemoHudWords.Line(GuideStep.None, State(false, 1, TeamId.Azure)));
            Assert.AreEqual("It chose Azure. On the hill it stops your points", DemoHudWords.Line(GuideStep.Hatch, State(false, 0, TeamId.Azure)), "whose it is comes first");
            Assert.AreEqual("You are on the hill: your team scores", DemoHudWords.Line(GuideStep.None, State(false, -1, TeamId.Azure)));
        }

        [Test]
        public void TheClockBoxSaysFreePlayInsideItsBox()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = 2 });
            var root = new GameObject("Root", typeof(RectTransform));
            try
            {
                var go = new GameObject("View");
                go.transform.SetParent(root.transform, false);
                DemoHudView v = go.AddComponent<DemoHudView>();
                v.Build(root.transform);
                Text clock = null;
                foreach (Text t in v.Box(DemoBox.Score).GetComponentsInChildren<Text>(true)) if (t.name == "Clock") clock = t;
                Assert.IsNotNull(clock);
                v.Apply(w, State(true, -1, TeamId.Azure), false, false, 0.016f);
                Assert.AreEqual("Free play", clock.text);
                Assert.LessOrEqual(clock.preferredWidth, 148f, "between the two scores");
                v.Apply(w, State(false, -1, TeamId.Azure), false, false, 0.016f);
                Assert.AreEqual("0:00", clock.text, "a new match has its clock back");
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
