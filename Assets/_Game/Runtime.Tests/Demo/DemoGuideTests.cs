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

        static string Say(GuideStep s) => DemoGuide.Words(s, ControlDevice.KeyboardMouse, "X");

        [Test]
        public void TheLinesAreTheAgreedOnes()
        {
            Assert.AreEqual("Knock over the stone pillar", Say(GuideStep.Pillar));
            Assert.AreEqual("Follow the crown to the hill", Say(GuideStep.Follow));
            Assert.AreEqual("Stand on the hill to score", Say(GuideStep.Stand));
            Assert.AreEqual("Hold E at a bush. X throws it", Say(GuideStep.Gather));
            Assert.AreEqual("Take biomass to the egg. Hold E", Say(GuideStep.Feed));
            Assert.AreEqual("Press 3, then F: dig the bridge away", Say(GuideStep.Dig));
            Assert.AreEqual("Hold the hill to the end", Say(GuideStep.HoldToTheEnd));
            Assert.AreEqual("F1: raise corruption to 100 and the kaiju goes wild", Say(GuideStep.Board));
            Assert.AreEqual("F1: hatch the egg now. The kaiju will be wild", Say(GuideStep.BoardHatch));
            Assert.AreEqual("It chose Azure. Take the hill", DemoGuide.Chose(KaijuState.Azure, TeamId.Azure));
            Assert.AreEqual("It chose Crimson. Keep away from it", DemoGuide.Chose(KaijuState.Crimson, TeamId.Azure));
            Assert.AreEqual("It chose nobody", DemoGuide.Chose(KaijuState.Neutral, TeamId.Azure));
            Assert.AreEqual("Keep out of its reach", DemoGuide.Chose(KaijuState.Berserk, TeamId.Azure));
            Assert.AreEqual("It chose Azure. Keep away from it", DemoGuide.Chose(KaijuState.Azure, TeamId.Crimson), "for a Crimson player it is the other way round");
        }

        [Test]
        public void TheOfferOfTheDemoControlsLeavesTheLineAndTheGuideDoesNot()
        {
            foreach (GuideStep s in System.Enum.GetValues(typeof(GuideStep)))
            {
                Assert.IsFalse(DemoGuide.Ignored(s, DemoGuide.OfferSeconds - 1), s.ToString());
                Assert.AreEqual(s == GuideStep.Board || s == GuideStep.BoardHatch, DemoGuide.Ignored(s, DemoGuide.OfferSeconds), s.ToString());
            }
        }

        [Test]
        public void AControllerNeverReadsF1()
        {
            Assert.AreEqual("D-pad left: raise corruption to 100 and the kaiju goes wild", DemoGuide.Words(GuideStep.Board, ControlDevice.Gamepad, "X"));
            Assert.AreEqual("D-pad left: hatch the egg now. The kaiju will be wild", DemoGuide.Words(GuideStep.BoardHatch, ControlDevice.Gamepad, "X"));
            foreach (GuideStep s in System.Enum.GetValues(typeof(GuideStep)))
                StringAssert.DoesNotContain("F1", DemoGuide.Words(s, ControlDevice.Gamepad, "X") ?? "", s.ToString());
        }

        [Test]
        public void EveryStepHasWordsOnEveryDevice()
        {
            foreach (ControlDevice d in System.Enum.GetValues(typeof(ControlDevice)))
                foreach (GuideStep s in System.Enum.GetValues(typeof(GuideStep)))
                {
                    if (s == GuideStep.None || s == GuideStep.Hatch) continue;
                    string words = DemoGuide.Words(s, d, "X");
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
            Assert.AreEqual("No score: your kaiju is on the hill", DemoHudWords.Line(GuideStep.None, State(false, 0, TeamId.Azure)));
            Assert.AreEqual("No score for Azure: its kaiju is on the hill", DemoHudWords.Line(GuideStep.None, State(false, 0, TeamId.Crimson)));
            Assert.AreEqual("No score for Crimson: its kaiju is on the hill", DemoHudWords.Line(GuideStep.Dig, State(false, 1, TeamId.Azure)));
            Assert.AreEqual("It chose Azure. Take the hill", DemoHudWords.Line(GuideStep.Hatch, State(false, 0, TeamId.Azure)), "whose it is comes first");
            Assert.AreEqual("Goal: hold the hill", DemoHudWords.Line(GuideStep.None, State(false, -1, TeamId.Azure)));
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
