using System.Collections;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Hud;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace CriticalMass.Runtime.PlayTests.Demo
{
    /// <summary>The words of the sandbox match screen are still there after the canvas has been rebuilt. Only play mode shows a
    /// label whose first words were wiped (MenuWordsPlayTests has the story).</summary>
    public sealed class DemoHudPlayTests
    {
        GameObject _root;

        [SetUp]
        public void SetUp()
        {
            DemoHud.Override = true;
            DemoMessages.Clear();
            _root = new GameObject("Hud Canvas", typeof(Canvas));
            _root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        }

        [TearDown]
        public void TearDown()
        {
            DemoHud.Override = null;
            MatchScreenTwo.Override = null;
            DemoMessages.Clear();
            Object.Destroy(_root);
        }

        static HudState State(bool hatched) => new HudState
        {
            ClockRemaining = 1032, ScoreAzure = 41, ScoreCrimson = 58, Hill = HillState.Crimson, HillShareAzure = 0.25f, UntilHatch = hatched ? 0 : 72,
            HasPlayer = true, Alive = true, Team = TeamId.Azure, Cls = ClassId.Farmer, Hp = 84, MaxHp = 100, Kaiju = hatched ? KaijuState.Azure : KaijuState.Egg, Hatched = hatched,
            Carry = CarryKind.Biomass, CarryAmount = 3,   // what he carries in the match below
        };

        string Shown()
        {
            string s = "|";
            foreach (Text t in _root.GetComponentsInChildren<Text>(false)) if (t.enabled) s += t.text + "|";
            return s;
        }

        static void Has(string all, params string[] words)
        {
            foreach (string w in words) StringAssert.Contains("|" + w + "|", all);
        }

        [UnityTest]
        public IEnumerator EveryBoxKeepsItsWordsAfterTheCanvasIsRebuilt() => BoxesKeepTheirWords(true);

        [UnityTest]
        public IEnumerator EveryBoxOfTheScreenBeforeItKeepsItsWords() => BoxesKeepTheirWords(false);

        IEnumerator BoxesKeepTheirWords(bool two)
        {
            MatchScreenTwo.Override = two;
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = 2 });
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SetBiomass, 3, actor: 0));
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SetCorruption, 35));
            SimStep.Step(w);
            w.Match.Time = MatchScreenTwo.QuietSeconds + 2;   // the egg box, the tag and the news are all there
            var go = new GameObject("View");
            go.transform.SetParent(_root.transform, false);
            DemoHudView v = go.AddComponent<DemoHudView>();
            v.enabled = false;   // this test is the frame loop
            v.Build(_root.transform);
            v.Apply(w, State(false), false, false, 0.016f);
            v.SetPrompt(5, null, null, 5, -1f);
            yield return null;
            yield return null;
            // The first time he has biomass in his arms the goal line says what the egg is for, whoever has the hill.
            Has(Shown(), "41", "58", "17:12", FirstLines.EggBeat, DemoHudWords.HatchesIn, "1:12", "Nobody has fed it yet", two ? "35%" : "35",
                DemoHudWords.Carrying, "3", "84", "Tap", "throw all");
            string pace = DemoHudWords.Pace(DemoHooks.CarrySpeed(w, LocalSeat.Actor));
            if (pace.Length > 0) Has(Shown(), pace);
            StringAssert.DoesNotContain("Demo tools", Shown(), "a presenter's key is on no player's screen");

            if (two) Has(Shown(), "Crimson holds the hill: fight them off");
            else Has(Shown(), "Corruption", "100%: attacks all");

            // A Farmer with empty hands and an egg to win is sent to a bush, everybody else to the hill that Crimson holds.
            HudState free = State(false);
            free.Carry = CarryKind.None;
            free.CarryAmount = 0;
            v.Apply(w, free, false, false, 0.016f);
            yield return null;
            yield return null;
            Has(Shown(), DemoGuide.FeedTheEgg);
            free.Cls = ClassId.Warrior;
            for (int i = 0; i < 600; i++) v.Apply(w, free, false, false, 0.016f);   // the sentence about biomass stands its few seconds first
            yield return null;
            yield return null;
            Has(Shown(), "Fight Crimson off the hill");

            DemoMessages.Say("CRIMSON TOOK THE HILL", Urgency.News, 4f);
            v.Apply(w, State(true), false, false, 0.016f);
            yield return null;
            yield return null;
            string all = Shown();
            Has(all, "Crimson took the hill", two ? "It fights for your team" : "Fights for Azure");
            StringAssert.DoesNotContain("Corruption", all, "once it has hatched its corruption can change nothing any more, so the number goes with the egg");
            StringAssert.DoesNotContain("The kaiju chose Azure", all, "its first line says whom it fights for, once");
            StringAssert.DoesNotContain("It has hatched", all, "its first line says it");
            StringAssert.DoesNotContain("Goal:", all, "one message at a time");
        }
    }
}
