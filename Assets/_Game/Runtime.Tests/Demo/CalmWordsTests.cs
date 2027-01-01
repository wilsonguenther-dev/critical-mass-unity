using System;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>The words on the match screen stand long enough to be read, come when he can use them, and every press gets an answer.</summary>
    public sealed class CalmWordsTests
    {
        const float Dt = 0.02f;

        static World Demo(int seed, ClassId cls = ClassId.Warrior)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            return World.CreateWorld(new WorldOptions { Config = cfg, Seed = seed, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = cls });
        }

        // ---------------------------------------------------------------- the line under the score

        static readonly ChipSay Nobody = new ChipSay(0, ChipWhy.None), Azure = new ChipSay(1, ChipWhy.None), MoreAzure = new ChipSay(1, ChipWhy.More), TwiceAzure = new ChipSay(1, ChipWhy.Double),
            Crimson = new ChipSay(2, ChipWhy.None), Both = new ChipSay(3, ChipWhy.None);

        static float Until(ChipHold h, ChipSay now, float most = 10f)
        {
            float t = 0f;
            while (t < most && !h.Shown.Equals(now)) { h.Step(now, false, Dt); t += Dt; }
            return t;
        }

        /// <summary>Who scores may cut in after a second, why he scores never, and a step over the edge of the ring is no news.</summary>
        [Test]
        public void OnlyWhoScoresMayCutIn()
        {
            var h = new ChipHold();
            h.Step(Azure, false, Dt);
            Assert.AreEqual(Azure, h.Shown, "the first line waits for nothing");
            Assert.AreEqual(ChipHold.HoldSeconds, Until(h, MoreAzure), 0.05f, "the same team scores");
            Assert.AreEqual(ChipHold.HoldSeconds, Until(h, TwiceAzure), 0.05f);
            foreach (ChipSay next in new[] { Nobody, Crimson, Both, Azure }) Assert.AreEqual(ChipHold.UntrueSeconds, Until(h, next), 0.05f, "the line was untrue");
            Until(h, Both);
            Assert.AreEqual(ChipHold.HoldSeconds, Until(h, Nobody), 0.05f, "nobody scored before, and nobody does now");

            Until(h, Azure);
            for (float t = 0f; t < 3f; t += Dt) h.Step(Azure, false, Dt);
            for (float t = 0f; t < 20f; t += Dt) Assert.AreEqual(Azure, h.Step((int)(t / 0.2f) % 2 == 0 ? MoreAzure : Azure, false, Dt), "in and out of the ring");
            Assert.AreEqual(ChipHold.SureSeconds, Until(h, Crimson), 0.05f, "it has stood long enough");
            Assert.AreEqual(Nobody, h.Step(Nobody, true, Dt), "the hill opens, the last seconds, the end: at once");
        }

        /// <summary>Three whole matches, frame by frame. Before: about thirty changes a minute, half of them within a second.</summary>
        [Test]
        public void InWholeMatchesTheLineIsCalmAndNeverLongUntrue([Values(1, 2, 3)] int seed)
        {
            World w = Demo(seed, (ClassId)((seed - 1) % 6));
            var s = new HudState();
            var h = new ChipHold();
            InputFrame scratch = SimInput.EmptyInput();
            double dt = 1.0 / w.Config.SimHz, since = 0, untrue = 0, longest = 0;
            int before = 0, after = 0, quick = 0;
            ChipSay was = default, said = default;
            bool late = false;
            for (int k = 0; !s.Ended && k < 500 * w.Config.SimHz; k++)
            {
                MatchTick.Advance(w, null, scratch);
                HudBinder.Read(w, 0, s);
                ChipSay now = MatchScreenTwo.Say(s), say = h.Step(w, s, (float)dt);
                if (!now.Equals(was)) before++;
                was = now;
                since += dt;
                if (!say.Equals(said))
                {
                    after++;
                    bool turn = late != MatchScreenTwo.Late(s) || s.Ended || s.HillOpensIn > 0;
                    if (since < ChipHold.UntrueSeconds - 0.05 && !turn) quick++;
                    Assert.IsTrue(turn || since >= ChipHold.HoldSeconds - 0.05 || say.Scores != said.Scores || k < 2, "a line that was still true went after " + since);
                    said = say;
                    since = 0;
                }
                late = MatchScreenTwo.Late(s);
                untrue = say.Scores != now.Scores ? untrue + dt : 0;
                longest = Math.Max(longest, untrue);
                if (s.HillOpensIn <= 0) Assert.AreEqual(MatchScreenTwo.Chip(s, say), MatchScreenTwo.Chip(s, h.Shown));
            }
            Assert.IsTrue(s.Ended, "the whole match");
            double minutes = w.Match.Time / 60;
            TestContext.WriteLine("changes a minute: " + (before / minutes).ToString("0.0") + " -> " + (after / minutes).ToString("0.0") + ", longest untrue " + longest.ToString("0.00") + " s");
            Assert.AreEqual(0, quick, "lines that stood under a second");
            Assert.LessOrEqual(longest, ChipHold.UntrueSeconds + 0.05);
            Assert.Less(after, before * 0.7, "calmer: " + before + " -> " + after);
        }

        // ---------------------------------------------------------------- what he carries can wait

        static HudState Carrying(ClassId c) => new HudState
        {
            HasPlayer = true, Alive = true, Hp = 100, MaxHp = 100, Cls = c, Team = TeamId.Azure, Hill = HillState.Azure, Kaiju = KaijuState.Egg, UntilHatch = 200, KaijuBlocksHill = -1, ClockRemaining = 480,
            Carry = CarryKind.Biomass, CarryAmount = 3,
        };

        [Test]
        public void InAFightNobodyIsSentToTheEgg()
        {
            foreach (ClassId c in ClassIds.All)
            {
                HudState s = Carrying(c);
                Assert.AreEqual(DemoHudWords.TakeToTheEgg, DemoHudWords.Line(GuideStep.None, s), c.ToString());
                s.InAFight = true;
                string hill = DemoHudWords.Goal(s.Hill, s.Team, false);
                Assert.AreEqual(hill, DemoHudWords.Line(GuideStep.None, s), c.ToString());
                s.AtEgg = true;
                Assert.AreEqual(DemoGuide.HoldToFeed, DemoHudWords.Line(GuideStep.None, s), c + ": he stands there, one press is enough");
                s.AtEgg = false;
                s.Carry = CarryKind.None; s.CarryAmount = 0;
                s.Loose = DemoHooks.LooseLoad.MissedTheEgg;
                Assert.AreEqual(hill, DemoHudWords.Line(GuideStep.None, s), c + ": nor to what he threw");
            }
        }

        [Test]
        public void AFightIsAnEnemyNearOrLittleHealth()
        {
            World w = Demo(5);
            for (int i = 1; i < w.ActorCount; i++) w.Actors[i].Alive = false;
            int foe = Array.FindIndex(w.Actors, a => a.Team != w.Actors[0].Team);
            w.X[0] = w.Map.Hill.X; w.Z[0] = w.Map.Hill.Z;
            var s = new HudState();
            bool Fight(double far, double time)
            {
                w.Match.Time = time;
                w.X[foe] = w.X[0] + far; w.Z[foe] = w.Z[0];
                HudBinder.Read(w, 0, s);
                return s.InAFight;
            }
            Assert.IsFalse(Fight(3, 20), "he is knocked out");
            w.Actors[foe].Alive = true;
            Assert.IsFalse(Fight(HudState.FoeNear + 1, 21));
            Assert.IsTrue(Fight(HudState.FoeNear - 1, 22));
            Assert.IsTrue(Fight(HudState.FoeNear + 1, 30), "it lets go later");
            Assert.IsTrue(Fight(HudState.FoeGone + 2, 31), "a moment ago");
            Assert.IsFalse(Fight(HudState.FoeGone + 2, 30 + HudState.FightSeconds));
            w.Actors[0].Hp = w.Actors[0].MaxHp * 0.24;
            Assert.IsTrue(Fight(40, 60), "26 of 110");
            w.Actors[0].Hp = w.Actors[0].MaxHp;
            Assert.IsFalse(Fight(40, 61));
            Assert.IsFalse(Fight(40, 1), "the next match");
        }

        // ---------------------------------------------------------------- a press gets an answer

        [Test]
        public void TheAnswerToAPressIsShownInTheQuietSecondsToo([Values] bool guide, [Values] bool quiet)
        {
            Assert.IsTrue(DemoMessages.MayShow(Urgency.Answer, guide, quiet));
            Assert.AreEqual(!guide, DemoMessages.MayShow(Urgency.Alarm, guide, quiet));
            foreach (Urgency l in new[] { Urgency.Note, Urgency.Tip, Urgency.News }) Assert.AreEqual(!guide && !quiet, DemoMessages.MayShow(l, guide, quiet), l.ToString());
        }

        [Test]
        public void WithEmptyHandsAtTheEggHeIsToldWhatItWants()
        {
            World w = Demo(5);
            w.X[0] = w.Map.Shrine.X; w.Z[0] = w.Map.Shrine.Z;
            Assert.AreEqual(WhyNot.BringBiomass, WhyNot.Press(w, 0, PlayerReasons.ButtonInteract, PlayerReasons.RefusedNoTarget));
            w.Match.Hatched = true;
            Assert.AreNotEqual(WhyNot.BringBiomass, WhyNot.Press(w, 0, PlayerReasons.ButtonInteract, PlayerReasons.RefusedNoTarget));
        }
    }
}
