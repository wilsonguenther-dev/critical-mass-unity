using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Onboarding;
using CriticalMass.Runtime.View.B17;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>
    /// Every line of the demo that asks for something has its ask in DemoAsks, and names the button that does it and no other. That each ask can be
    /// finished is played in Sim.Tests/Demo/GoalsDoableTests.cs, so a new goal that nobody can finish fails in one of the two.
    /// </summary>
    public sealed class DemoAskWordsTests
    {
        [SetUp]
        public void SetUp() { DemoHud.Override = true; DemoMessages.Clear(); }

        [TearDown]
        public void TearDown() { DemoHud.Override = null; FirstMinutes.Override = null; DemoMessages.Clear(); }

        static string Token(AskButton b) => b == AskButton.Attack ? "Attack" : b == AskButton.DigPlace ? "DigPlace" : b == AskButton.Interact ? "Interact" : null;

        /// <summary>The buttons a line for the keyboard names, in the demo's own way to write them.</summary>
        static List<string> Named(string line)
        {
            var l = new List<string>();
            foreach (string t in new[] { "Attack", "DigPlace", "Interact", "Ability", "Jump", "Dodge" })
                if (Regex.IsMatch(line, @"\b" + Regex.Escape(TrialText.Plain(TrialText.Glyph(t, ControlDevice.KeyboardMouse))) + @"\b", RegexOptions.IgnoreCase)) l.Add(t);
            return l;
        }

        [Test]
        public void TheGoalOfAClassNamesTheOneButtonThatDoesIt()
        {
            Assert.AreEqual(ClassIds.All.Count(), MatchWords.ShortGoals.Length);
            Assert.AreEqual(MatchWords.ShortGoals.Length, MatchWords.ShortGoalsDone.Length);
            foreach (ClassId c in ClassIds.All)
            {
                string line = MatchWords.ShortGoals[(int)c];
                string[] tokens = Regex.Matches(line, @"\{(\w+)\}").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value).ToArray();
                CollectionAssert.AreEqual(new[] { Token(DemoAsks.ButtonOf(DemoAsks.OfClass(c))) }, tokens, line);
                StringAssert.StartsWith("Well done: you ", MatchWords.ShortGoalsDone[(int)c]);
                Assert.AreEqual(MatchWords.ShortGoalsDone[(int)c], ClassGoals.DoneLine(c));
                foreach (ControlDevice d in Enum.GetValues(typeof(ControlDevice)))
                {
                    Assert.LessOrEqual(ClassGoals.Line(c, d).Length, 56, ClassGoals.Line(c, d));
                    StringAssert.DoesNotContain("{", ClassGoals.Line(c, d));
                    foreach (string sentence in Regex.Split(ClassGoals.Line(c, d), @"(?<=\.) ")) Assert.IsTrue(char.IsUpper(sentence[0]), ClassGoals.Line(c, d));   // a key's name in front would be small
                }
            }
            DemoHud.Override = false;
            foreach (ClassId c in ClassIds.All) Assert.AreEqual(MatchWords.GoalsDone[(int)c], ClassGoals.DoneLine(c), "the full game keeps its own");
        }

        [Test]
        public void AStepNamesTheButtonOfItsAskAndNoOther([Values] bool jobs)
        {
            FirstMinutes.Override = jobs;
            // these name the blow or the place in words; the button comes with the prompt there, or he has just pressed it
            var inWords = new[] { GuideStep.Pillar, GuideStep.BreakOwn, GuideStep.LandTnt, GuideStep.Throw };
            foreach (GuideStep s in Enum.GetValues(typeof(GuideStep)))
            {
                string line = DemoGuide.Words(s, ControlDevice.KeyboardMouse);
                DemoAsk ask = DemoAsks.OfStep(s);   // throws for a step nobody has thought about
                if (line == null) { Assert.AreEqual(DemoAsk.None, ask, s + " asks for something without words"); continue; }
                string button = Token(DemoAsks.ButtonOf(ask));
                if (button == null || Array.IndexOf(inWords, s) >= 0) CollectionAssert.IsEmpty(Named(line), line);
                else CollectionAssert.AreEqual(new[] { button }, Named(line), line);
            }
        }

        /// <summary>Every goal line there can be, in every moment of a match: it is a step's, a class's, or one of these, and each of these is played.</summary>
        [Test]
        public void EveryGoalLineThereCanBeHasItsAsk([Values] bool jobs)
        {
            FirstMinutes.Override = jobs;
            var known = new Dictionary<string, DemoAsk>
            {
                { DemoHudWords.GoToTheHill, DemoAsk.StandOnTheHill }, { DemoHudWords.HealingSpot, DemoAsk.StandOnTheHill }, { DemoHudWords.OnTheHill, DemoAsk.StandOnTheHill }, { DemoHudWords.StayOnTheHill, DemoAsk.StandOnTheHill }, { DemoHudWords.PushCrimson, DemoAsk.PushThemOff }, { DemoHudWords.PushAzure, DemoAsk.PushThemOff },
                { DemoHudWords.TakeToTheEgg, DemoAsk.FeedTheEgg }, { DemoGuide.HoldToFeed, DemoAsk.FeedTheEgg }, { DemoGuide.FetchMore, DemoAsk.FeedTheEgg }, { DemoGuide.FillArms, DemoAsk.FeedTheEgg }, { DemoHudWords.TakeCrystals, DemoAsk.FeedCrystals }, { DemoGuide.NoUse, DemoAsk.DropTheLoad },
                { DemoHudWords.Missed, DemoAsk.PickItUp }, { DemoHudWords.OnTheGround, DemoAsk.PickItUp },
                { DemoHudWords.KeepOut, DemoAsk.KeepAway }, { DemoHudWords.WildHill, DemoAsk.KeepAway }, { DemoHudWords.HitAzures, DemoAsk.KnockItDown }, { DemoHudWords.HitCrimsons, DemoAsk.KnockItDown },
                { DemoHudWords.NoScoreOurs, DemoAsk.StandOnTheHill }, { DemoHudWords.NoScoreAzure, DemoAsk.StandOnTheHill }, { DemoHudWords.NoScoreCrimson, DemoAsk.StandOnTheHill },
                { "", DemoAsk.None },
            };
            foreach (GuideStep s in Enum.GetValues(typeof(GuideStep))) if (DemoGuide.Words(s, ControlDevice.KeyboardMouse) is string w) known[w] = DemoAsks.OfStep(s);
            foreach (ClassId c in ClassIds.All) foreach (TeamId t in new[] { TeamId.Azure, TeamId.Crimson }) known[DemoGuide.Who(c, t)] = DemoAsk.None;
            foreach (KaijuState k in Enum.GetValues(typeof(KaijuState)))
                foreach (TeamId t in new[] { TeamId.Azure, TeamId.Crimson })
                    known[DemoGuide.Chose(k, t)] = DemoGuide.Chose(k, t).Contains("Keep away") ? DemoAsk.KeepAway : DemoGuide.Chose(k, t).Contains(DemoHudWords.KnockItDown) ? DemoAsk.KnockItDown : DemoAsk.StandOnTheHill;

            foreach (GuideStep step in Enum.GetValues(typeof(GuideStep)))
                foreach (ClassId c in ClassIds.All)
                    foreach (HillState h in Enum.GetValues(typeof(HillState)))
                        foreach (KaijuState k in Enum.GetValues(typeof(KaijuState)))
                            foreach (CarryKind carry in new[] { CarryKind.None, CarryKind.Biomass, CarryKind.Corruption })
                                for (int bits = 0; bits < (carry == CarryKind.None ? 96 : 32); bits++)
                                {
                                    var s = new HudState
                                    {
                                        HasPlayer = true, Alive = true, Hp = 80, MaxHp = 100, Team = TeamId.Azure, Cls = c, Hill = h, Kaiju = k, Hatched = k != KaijuState.Egg, UntilHatch = k == KaijuState.Egg ? 120 : 0,
                                        Carry = carry, CarryAmount = carry == CarryKind.None ? 0 : 5, ClockRemaining = 200,
                                        OffHill = (bits & 1) != 0, AtEgg = (bits & 2) != 0, KaijuNear = (bits & 4) != 0, KaijuBlocksHill = (bits & 8) != 0 ? 0 : -1, Loose = (DemoHooks.LooseLoad)(carry == CarryKind.None ? bits / 16 % 3 : 0), HasFed = bits >= (carry == CarryKind.None ? 48 : 16),
                                    };
                                    string line = DemoHudWords.Line(step, s);
                                    Assert.IsTrue(known.ContainsKey(line), "nobody has said what this line asks for: " + line);
                                }
        }

        /// <summary>The player in GoalsDoableTests who only reads believes DemoAsks.KeyOf. So where it says the line names the button, the line has to; where it
        /// says the prompt does, there has to be one with the button in it; and the picture of the weapon has its button always.</summary>
        [Test]
        public void TheButtonOfEveryAskIsOnTheScreenWhereTheReaderLooks()
        {
            var lines = new Dictionary<DemoAsk, List<string>>();
            void Add(DemoAsk a, string line) { if (!lines.TryGetValue(a, out List<string> l)) lines[a] = l = new List<string>(); l.Add(line); }
            foreach (GuideStep s in Enum.GetValues(typeof(GuideStep))) if (DemoGuide.Words(s, ControlDevice.KeyboardMouse) is string w) Add(DemoAsks.OfStep(s), w);
            foreach (ClassId c in ClassIds.All) Add(DemoAsks.OfClass(c), ClassGoals.Line(c, ControlDevice.KeyboardMouse));
            foreach (DemoAsk a in Enum.GetValues(typeof(DemoAsk)))
            {
                AskButton b = DemoAsks.ButtonOf(a);
                switch (DemoAsks.KeyOf(a))
                {
                    case KeyPlace.Feet: Assert.AreEqual(AskButton.Walk, b, a.ToString()); break;
                    case KeyPlace.Weapon: Assert.AreEqual(AskButton.Attack, b, a.ToString()); break;
                    case KeyPlace.Prompt: Assert.AreEqual(AskButton.Interact, b, a.ToString()); break;
                    case KeyPlace.Line:
                        if (b == AskButton.Throw) { StringAssert.Contains("X", DemoGuide.NoUseWords("X")); break; }
                        Assert.IsTrue(lines[a].Any(l => Named(l).Contains(Token(b))), a + ": no line names its button");
                        break;
                }
            }
            var root = new GameObject("Root", typeof(RectTransform));
            try
            {
                var go = new GameObject("View");
                go.transform.SetParent(root.transform, false);
                DemoHudView v = go.AddComponent<DemoHudView>();
                v.Build(root.transform);
                string key = InputGlyphs.ForAction("Interact").Words;
                v.SetPrompt(12, DemoHudWords.ToFeed, "Interact", -1, -1f);
                Assert.AreEqual("Hold " + key + " to feed the egg", v.PromptLine);
                v.SetPrompt(13, DemoHudWords.ToFeed, "Interact", -1, -1f);
                Assert.AreEqual("Hold " + key + " to feed the egg", v.PromptLine, "one prompt for feeding");
                foreach (string what in new[] { DemoHudWords.PickUpBulbs, DemoHudWords.PickUpBiomass, DemoHudWords.PickUpCrystals })
                {
                    v.SetPrompt(4, what, "Interact", -1, -1f);
                    Assert.AreEqual("Hold " + key + " " + what, v.PromptLine);
                }
                v.SetPrompt(1, null, null, 8, -1f);
                Assert.AreEqual("Let go to throw all 8", v.PromptLine, "a throw is a throw, at the egg too");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        /// <summary>The egg is higher than the ground under it, so a pointer on its picture stands on ground behind it.</summary>
        [Test]
        public void ThePointerOnThePictureOfTheEggIsOnTheEgg()
        {
            const double camX = 0, camZ = 12, up = 16, top = 1.7;   // the egg at 0, 0
            Assert.IsTrue(BiomassThrow.OnTheEgg(0, 0, camX, camZ, up, 0, 0, top));
            Assert.IsTrue(BiomassThrow.OnTheEgg(0, -1.9, camX, camZ, up, 0, 0, top), "its top, seen against the ground behind");
            Assert.IsFalse(BiomassThrow.OnTheEgg(0, -3, camX, camZ, up, 0, 0, top), "the ground behind it");
            Assert.IsFalse(BiomassThrow.OnTheEgg(0, 2, camX, camZ, up, 0, 0, top), "in front of it");
            Assert.IsFalse(BiomassThrow.OnTheEgg(2, -1, camX, camZ, up, 0, 0, top), "beside it");
        }

        [Test]
        public void OnTheHillTheLineSaysPushWhileItDoesNotCount()
        {
            var s = new HudState { HasPlayer = true, Alive = true, Team = TeamId.Azure, UntilHatch = 200, KaijuBlocksHill = -1 };
            foreach (GuideStep step in new[] { GuideStep.None, GuideStep.Stand, GuideStep.Scores })
                foreach (HillState h in new[] { HillState.Crimson, HillState.Contested })
                {
                    s.Hill = h;
                    s.OffHill = false;
                    Assert.AreEqual(DemoHudWords.PushCrimson, DemoHudWords.Line(step, s), step + " " + h);
                    s.OffHill = true;
                    Assert.AreEqual(DemoHudWords.GoToTheHill, DemoHudWords.Line(step, s), "on his way there is one wording");
                }
            s.OffHill = false;
            s.Hill = HillState.Azure;
            Assert.AreEqual(DemoHudWords.OnTheHill, DemoHudWords.Line(GuideStep.Stand, s));
        }

        [Test]
        public void TheGoalsArePlayedAgainstTheEnemyTheDemoStartsWith() =>
            Assert.AreEqual(BotMix.Balanced, CriticalMass.Runtime.Demo.RedsPlay.Usual, "another enemy: change GoalsDoableTests.Demo too, and see that every goal is still finished");

        /// <summary>A hint about a move in the demo is one of these; the moves are off there.</summary>
        [Test]
        public void TheOnlyMoveHintOfTheDemoIsTheTnt()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = 2 });
            foreach (ClassId c in ClassIds.All)
                for (int v = 0; v < (int)MovesHelp.Verb.Count; v++)
                    if (MovesHelp.SwitchOn(w, (MovesHelp.Verb)v, c))
                    {
                        Assert.AreEqual(MovesHelp.Verb.Tnt, (MovesHelp.Verb)v, c + ": say what this hint asks for, and play it in GoalsDoableTests");
                        Assert.AreEqual(ClassId.Demolitions, c);
                        Assert.AreEqual(AskButton.DigPlace, DemoAsks.ButtonOf(DemoAsk.ThrowTnt));
                    }
        }
    }
}
