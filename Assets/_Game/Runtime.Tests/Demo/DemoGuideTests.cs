using System.Text.RegularExpressions;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Input;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The words of the guided first match, the "Free play" clock box and the line that says why a score stands still.
    /// When each step comes is tested without the engine: Sim.Tests/Demo/GuidedMatchTests.cs.</summary>
    public sealed class DemoGuideTests
    {
        [SetUp]
        public void SetUp()
        {
            DemoHud.Override = true;
            DemoMessages.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            DemoMessages.Clear();
            DemoHud.Override = null;
        }

        static string Say(GuideStep s) => DemoGuide.Words(s, ControlDevice.KeyboardMouse);

        [Test]
        public void TheLinesAreTheAgreedOnes()
        {
            Assert.AreEqual("Knock over the stone pillar", Say(GuideStep.Pillar));
            foreach (GuideStep s in new[] { GuideStep.Follow, GuideStep.Stand, GuideStep.HoldToTheEnd }) Assert.AreEqual("Stand on the hill", Say(s), "one goal, one wording");
            foreach (GuideStep s in new[] { GuideStep.Gather, GuideStep.Feed }) Assert.AreEqual("Hold E at a bush, then feed the egg", Say(s));
            Assert.AreEqual("Take your biomass to the egg so it joins your team", Say(GuideStep.Throw));
            Assert.AreEqual("Press F: dig the bridge away", Say(GuideStep.DigNow));
            Assert.AreEqual("It chose Azure. Stand on the hill", DemoGuide.Chose(KaijuState.Azure, TeamId.Azure));
            Assert.AreEqual("It chose Crimson. Keep away from it", DemoGuide.Chose(KaijuState.Crimson, TeamId.Azure));
            Assert.AreEqual("It chose nobody. Stand on the hill", DemoGuide.Chose(KaijuState.Neutral, TeamId.Azure));
            Assert.AreEqual("Keep out of its reach", DemoGuide.Chose(KaijuState.Berserk, TeamId.Azure));
            Assert.AreEqual("It chose Azure. Keep away from it", DemoGuide.Chose(KaijuState.Azure, TeamId.Crimson), "for a Crimson player it is the other way round");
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
                    if (step == GuideStep.Hatch && !s.Hatched) continue;
                    string line = DemoHudWords.Line(step, s), at = s.Cls + " " + s.Team + " " + s.Kaiju + " " + s.Carry + " " + step;
                    Assert.IsNotEmpty(line, at);
                    Assert.LessOrEqual(line.Length, 56, line);
                    if (s.Hatched) Assert.IsFalse(line.Contains("egg") || line.Contains("bush"), at + ": " + line);
                }
        }

        [Test]
        public void WhatIHoldIsExplained()
        {
            HudState s = State(false, -1, TeamId.Azure);
            s.Hatched = false; s.Kaiju = KaijuState.Egg; s.UntilHatch = 100; s.Carry = CarryKind.Biomass; s.CarryAmount = 5;
            foreach (GuideStep step in new[] { GuideStep.None, GuideStep.Pillar, GuideStep.Stand, GuideStep.Throw, GuideStep.Feed })
                Assert.AreEqual("Take your biomass to the egg so it joins your team", DemoHudWords.Line(step, s), step.ToString());
            s.Carry = CarryKind.Corruption;
            Assert.AreEqual("Take the dark crystals to the egg to turn it wild", DemoHudWords.Line(GuideStep.None, s));
            s.BerserkLocked = true;
            Assert.AreEqual("Stand on the hill", DemoHudWords.Line(GuideStep.None, s), "it is wild already, and crystals cannot be put down");
            s.Carry = CarryKind.Biomass;
            Assert.AreEqual(DemoGuide.NoUse, DemoHudWords.Line(GuideStep.None, s), "nobody wins a wild one with food");
            s.BerserkLocked = false; s.Hatched = true; s.Kaiju = KaijuState.Azure;
            Assert.AreEqual(DemoGuide.NoUse, DemoHudWords.Line(GuideStep.None, s));
            Assert.AreEqual("Nothing eats this now. X drops it", DemoGuide.NoUseWords("X"));
            s.Kaiju = KaijuState.Crimson; s.KaijuNear = true;
            Assert.AreEqual(DemoHudWords.KeepOffCrimson, DemoHudWords.Line(GuideStep.None, s), "danger first");
            s.Alive = false;
            Assert.AreEqual("", DemoHudWords.Line(GuideStep.None, s), "knocked out: the page says what he can do");
        }

        [Test]
        public void AFarmerFeedsUntilHisTeamLeadsAndNobodyStartsTooLate()
        {
            HudState s = State(false, -1, TeamId.Azure);
            s.Hatched = false; s.Kaiju = KaijuState.Egg; s.UntilHatch = 100; s.Cls = ClassId.Farmer;
            Assert.AreEqual(DemoGuide.FeedTheEgg, DemoHudWords.Line(GuideStep.None, s));
            s.AllegianceAzure = 5;
            Assert.AreEqual("Stand on the hill", DemoHudWords.Line(GuideStep.None, s), "fed more than they did");
            s.Team = TeamId.Crimson;
            Assert.AreEqual(DemoGuide.FeedTheEgg, DemoHudWords.Line(GuideStep.None, s));
            s.UntilHatch = DemoHudWords.TooLateToFeed;
            Assert.AreEqual("Push Azure off the hill", DemoHudWords.Line(GuideStep.None, s));
            Assert.AreEqual("Push Azure off the hill", DemoHudWords.Line(GuideStep.Feed, s), "the guide does not send him either");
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
                    if (s == GuideStep.None || s == GuideStep.Hatch) continue;
                    string words = DemoGuide.Words(s, d);
                    Assert.IsFalse(string.IsNullOrEmpty(words), s.ToString());
                    Assert.IsFalse(Regex.IsMatch(words, "[{}]"), words);
                    Assert.LessOrEqual(words.Length, 72, words);
                }
        }

        static HudState State(bool freePlay, int blocked, TeamId mine) => new HudState
        {
            HasPlayer = true, Alive = true, Hp = 80, MaxHp = 100, Team = mine, Hill = HillState.Azure, ClockRemaining = 0, FreePlay = freePlay,
            ScoreAzure = 41, ScoreCrimson = 58, HillShareAzure = 0.4f, Kaiju = KaijuState.Azure, Hatched = true, KaijuBlocksHill = blocked,
        };

        [Test]
        public void TheScoreThatStandsStillIsExplained()
        {
            Assert.AreEqual("No score: your kaiju is on the hill. Guard the hill", DemoHudWords.Line(GuideStep.None, State(false, 0, TeamId.Azure)));
            Assert.AreEqual("No score for Azure: its kaiju is on the hill. Keep away", DemoHudWords.Line(GuideStep.None, State(false, 0, TeamId.Crimson)));
            Assert.AreEqual("No score for Crimson: its kaiju is on the hill. Keep away", DemoHudWords.Line(GuideStep.DigNow, State(false, 1, TeamId.Azure)));
            Assert.AreEqual("It chose Azure. Stand on the hill", DemoHudWords.Line(GuideStep.Hatch, State(false, 0, TeamId.Azure)), "whose it is comes first");
            Assert.AreEqual("Stand on the hill", DemoHudWords.Line(GuideStep.None, State(false, -1, TeamId.Azure)));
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
