using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Interact;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The screen says one thing once: one bar for the kaiju and for a wall, one key for an action, no egg to feed after the hatch.</summary>
    public sealed class OneVoiceTests
    {
        [Test]
        public void TheKaijuHasNoBarAmongTheFightersBars()
        {
            var go = new GameObject("World Layer", typeof(RectTransform));
            try
            {
                var bars = new HealthBars((RectTransform)go.transform);
                int fighters = 0;
                foreach (Transform t in bars.Root)
                {
                    StringAssert.DoesNotContain("Kaiju", t.name, "KaijuMoments draws his one bar");
                    if (t.name.StartsWith("Unit Bar")) fighters++;
                }
                Assert.AreEqual(HealthBars.MaxBars, fighters, "one for each fighter");
                Assert.AreEqual(HealthBars.MaxBars + HealthBars.MaxStructures, bars.Root.childCount);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void HisBarHangsOverTheKaijuThatIsDrawnNotOverTheRulesPlace()
        {
            World w = MenuLookTests.Sandbox();
            w.Kaiju.X = w.Kaiju.PrevX = w.Map.Shrine.X + 8;
            w.Kaiju.Z = w.Kaiju.PrevZ = w.Map.Shrine.Z + 2;
            Vector3 egg = SimSpace.ToWorld(w.Map.Shrine.X, 1.5, w.Map.Shrine.Z), rules = SimSpace.ToWorld(w.Kaiju.X, 0, w.Kaiju.Z);
            var walk = new HatchWalk();
            walk.Step(w, 100, 100.5, egg, rules, false, _ => 0f);
            Assert.IsTrue(walk.Away);
            Vector3 at = KaijuMoments.BarPoint(w, 1);
            Assert.AreEqual(walk.At.x, at.x, 1e-3f);
            Assert.AreEqual(walk.At.z, at.z, 1e-3f);
            Assert.Greater(at.y, walk.At.y + 1f, "over his head");
            walk.Step(w, 100, 100 + HatchWalk.ArrivesAt + 0.1, egg, rules, false, _ => 0f);
            at = KaijuMoments.BarPoint(w, 1);
            Assert.AreEqual(rules.x, at.x, 1e-3f, "then it is the rules' place");
            Assert.AreEqual(rules.z, at.z, 1e-3f);
        }

        [Test]
        public void AWallHasOneBar()
        {
            Assert.IsFalse(HealthBars.StandsIn(true, true, 1f), "the bar with the hits left is there");
            Assert.IsFalse(HealthBars.StandsIn(true, false, 0f), "it is about to come up");
            Assert.IsTrue(HealthBars.StandsIn(true, false, 0.5f), "it never came");
            Assert.IsTrue(HealthBars.StandsIn(false, false, 0f), "those bars are switched off");
        }

        [Test]
        public void WalkingWithTheMouseStillDoesNotChangeTheKeysThatPromptsName()
        {
            var a = new AimDeviceArbiter();
            a.NoteKeys(0.1);
            Assert.AreEqual(AimResolver.Mode.Keys, a.Decide(0.1, AimResolver.Mode.Pointer), "the keys aim");
            Assert.IsFalse(a.KeysChosen, "the very first step on W A S D is no choice against the mouse");
            a.NotePointerMoved(1);
            a.NoteKeys(1 + AimDeviceArbiter.PointerHoldSeconds + 0.1);
            Assert.AreEqual(AimResolver.Mode.Keys, a.Decide(1 + AimDeviceArbiter.PointerHoldSeconds + 0.1, AimResolver.Mode.Pointer));
            Assert.IsFalse(a.KeysChosen, "a long walk is none either");
            a.NoteKeys(4, attack: true);
            Assert.IsTrue(a.KeysChosen, "J is");
            a.NotePointerMoved(5);
            Assert.IsFalse(a.KeysChosen, "the mouse is in the hand again");
            a.NoteKeys(8, arrows: true);
            Assert.IsTrue(a.KeysChosen, "the arrows are where the mouse hand is");
            a.Reset();
            Assert.IsFalse(a.KeysChosen);
        }

        [Test]
        public void NothingOnTheMapOrTheCarryCardFeedsAHatchedEgg([Values] bool demo, [Values] bool dark)
        {
            StringAssert.Contains("no egg", FullMapView.SourceWords(dark, true, demo));
            StringAssert.Contains("NO EGG", FullMapView.SourceHover(dark, true, demo));
            StringAssert.DoesNotContain("no egg", FullMapView.SourceWords(dark, false, demo));
            StringAssert.DoesNotContain("NO EGG", FullMapView.SourceHover(dark, false, demo));
            StringAssert.Contains("no egg", DemoHudWords.CarryAfter);
            StringAssert.DoesNotContain("egg", DemoHudWords.CarrySlows);
        }

        [Test]
        public void OnTheHillWithThemThereIsOneThingToDo()
        {
            Assert.AreEqual("Push Crimson off the hill", DemoHudWords.Goal(HillState.Crimson, TeamId.Azure, false));
            Assert.AreEqual("Push Crimson off the hill", DemoHudWords.Goal(HillState.Contested, TeamId.Azure, false));
            Assert.AreEqual("Push Azure off the hill", DemoHudWords.Goal(HillState.Contested, TeamId.Crimson, false));
            Assert.AreEqual("You are on the hill. Stay in the ring", DemoHudWords.Goal(HillState.Neutral, TeamId.Azure, false));
            Assert.AreEqual("You are on the hill: your team scores", DemoHudWords.Goal(HillState.Azure, TeamId.Azure, false));
            Assert.AreEqual(string.Empty, DemoHudWords.Goal(HillState.Azure, TeamId.Azure, true));
        }
    }
}
