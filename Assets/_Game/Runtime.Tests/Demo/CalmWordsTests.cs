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
            Crimson = new ChipSay(2, ChipWhy.None), Both = new ChipSay(3, ChipWhy.None), Blocked = new ChipSay(0, ChipWhy.Blocked);

        static float Until(ChipHold h, ChipSay now, float most = 10f)
        {
            float t = 0f;
            while (t < most && !h.Shown.Equals(now)) { h.Step(now, false, Dt); t += Dt; }
            return t;
        }

        /// <summary>Who scores changes at once (the ring and the goal line say it too); why he scores waits, and a step over the edge of the ring is no news.</summary>
        [Test]
        public void WhoScoresChangesAtOnceAndOnlyTheReasonWaits()
        {
            var h = new ChipHold();
            h.Step(Azure, false, Dt);
            Assert.AreEqual(Azure, h.Shown, "the first line waits for nothing");
            Assert.AreEqual(ChipHold.HoldSeconds, Until(h, MoreAzure), 0.05f, "the same team scores");
            Assert.AreEqual(ChipHold.HoldSeconds, Until(h, TwiceAzure), 0.05f);
            foreach (ChipSay next in new[] { Nobody, Crimson, Both, Nobody, Blocked, Nobody, TwiceAzure, Crimson, Azure }) Assert.AreEqual(next, h.Step(next, false, Dt), "the ring shows it already");

            for (float t = 0f; t < 3f; t += Dt) h.Step(Azure, false, Dt);
            for (float t = 0f; t < 20f; t += Dt) Assert.AreEqual(Azure, h.Step((int)(t / 0.2f) % 2 == 0 ? MoreAzure : Azure, false, Dt), "in and out of the ring");
            Assert.AreEqual(ChipHold.SureSeconds, Until(h, TwiceAzure), 0.05f, "it has stood long enough");
            Assert.AreEqual(Nobody, h.Step(Nobody, true, Dt), "the hill opens, the last seconds, the end: at once");
        }

        /// <summary>It flickers: then the ring, the line under the score and the goal line wait together, and nothing untrue stands longer than a second.</summary>
        [Test]
        public void AFlickeringHillIsCalmedForTheWholeScreenTogether()
        {
            var c = new HillCalm();
            double t = 0;
            void For(double seconds, HillState h) { for (double e = t + seconds; t < e - 1e-9;) { t += Dt; c.Step(h, -1, t); } }
            For(3, HillState.Azure);
            For(Dt, HillState.Contested);
            Assert.AreEqual(HillState.Contested, c.Hill, "one change is shown at once");
            For(1.5, HillState.Contested);
            For(Dt, HillState.Crimson);
            Assert.AreEqual(HillState.Crimson, c.Hill, "and the next one");
            int changes = 0;
            HillState was = c.Hill;
            for (int k = 0; k < 50; k++)
            {
                For(0.1, k % 2 == 0 ? HillState.Azure : HillState.Crimson);
                if (c.Hill != was) changes++;
                was = c.Hill;
            }
            Assert.LessOrEqual(changes, 3, "ten changes a second for five seconds");
            For(HillCalm.SteadySeconds + 2 * Dt, HillState.Azure);
            Assert.AreEqual(HillState.Azure, c.Hill, "as soon as it stands");
            double wrong = 0, longest = 0;
            for (int k = 0; k < 100; k++)
            {
                HillState now = k % 2 == 0 ? HillState.Neutral : HillState.Contested;
                For(0.1, now);
                wrong = c.Hill == HillState.Azure ? wrong + 0.1 : 0;
                longest = Math.Max(longest, wrong);
            }
            Assert.LessOrEqual(longest, HillCalm.UntrueSeconds + 0.11);
            c.Step(HillState.Crimson, 1, t);
            Assert.AreEqual(HillState.Crimson, c.Hill, "the clock stands: somebody set it for a picture");
            Assert.AreEqual(1, c.Blocks);
            c.Step(HillState.Neutral, -1, 2);
            Assert.AreEqual(HillState.Neutral, c.Hill, "another match");
        }

        /// <summary>Three whole matches, frame by frame. The line may change often when the hill does, but it never says another side than the ring, the crown or the goal line.</summary>
        [Test]
        public void InWholeMatchesTheWordsAndTheRingNeverSayTwoThings([Values(1, 2, 3)] int seed)
        {
            World w = Demo(seed, (ClassId)((seed - 1) % 6));
            var s = new HudState();
            var h = new ChipHold();
            InputFrame scratch = SimInput.EmptyInput();
            double dt = 1.0 / w.Config.SimHz, since = 0, untrue = 0, longest = 0;
            int raw = 0, ring = 0;
            HillState rawWas = default, ringWas = default;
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
                    if (since < 0.3 && !turn) quick++;
                    Assert.IsTrue(turn || since >= ChipHold.HoldSeconds - 0.05 || say.Side != said.Side || k < 2, "a line that was still true went after " + since);
                    said = say;
                    since = 0;
                }
                late = MatchScreenTwo.Late(s);
                Assert.AreEqual(s.Hill, HillSays.Hill(w), "the ring asks the same source");
                if (s.HillOpensIn <= 0 && !s.Ended)
                {
                    Assert.AreEqual(now.Side, say.Side, "the line under the score and the ring");
                    string goal = DemoHudWords.Goal(s.Hill, s.Team, false);
                    if (say.Why != ChipWhy.Blocked) Assert.AreEqual(say.Scores == (s.Team == TeamId.Azure ? 1 : 2), goal == DemoHudWords.OnTheHill, "the line under the score and the goal line");
                }
                if (w.Match.HillState != rawWas) raw++;
                if (s.Hill != ringWas) ring++;
                rawWas = w.Match.HillState;
                ringWas = s.Hill;
                untrue = s.Hill != w.Match.HillState ? untrue + dt : 0;
                longest = Math.Max(longest, untrue);
                if (s.HillOpensIn <= 0) Assert.AreEqual(MatchScreenTwo.Chip(s, say), MatchScreenTwo.Chip(s, h.Shown));
            }
            Assert.IsTrue(s.Ended, "the whole match");
            double minutes = w.Match.Time / 60;
            TestContext.WriteLine("changes a minute: " + (before / minutes).ToString("0.0") + " -> " + (after / minutes).ToString("0.0") + ", the hill " + (raw / minutes).ToString("0.0") + " -> " + (ring / minutes).ToString("0.0") + ", under 0.3 s " + quick + ", longest untrue " + longest.ToString("0.00") + " s");
            Assert.LessOrEqual(longest, HillCalm.UntrueSeconds + 0.05);
            Assert.LessOrEqual(ring, raw);
            Assert.LessOrEqual(after, before, "calmer: " + before + " -> " + after);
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

        /// <summary>"Hold E at a glowing bulb" stood through blows, for a Farmer and for a Warrior.</summary>
        [Test]
        public void InAFightNobodyIsSentToABulb()
        {
            FirstMinutes.Override = null;
            foreach (ClassId c in ClassIds.All)
                foreach (bool off in new[] { false, true })
                    foreach (bool at in new[] { false, true })
                        foreach (bool fed in new[] { false, true })
                            foreach (GuideStep step in new[] { GuideStep.None, GuideStep.Follow, GuideStep.Stand, GuideStep.Gather, GuideStep.Feed, GuideStep.Bush })
                            {
                                HudState s = Carrying(c);
                                s.Carry = CarryKind.None; s.CarryAmount = 0;
                                s.OffHill = off; s.AtBulb = at; s.HasFed = fed; s.InAFight = true;
                                string line = DemoHudWords.Line(step, s), why = c + " " + step + (off ? " away" : " on the hill");
                                Assert.IsFalse(line.Contains("bulb"), why + ": " + line);
                                Assert.AreEqual(c == ClassId.Farmer && off ? string.Empty : DemoHudWords.Goal(s.Hill, s.Team, false, off), line, why);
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

        // ---------------------------------------------------------------- one truth, and nothing that is refused

        /// <summary>The news said "Now nobody has it", and its box "It fights for Crimson".</summary>
        [Test]
        public void TheBoxAndTheNewsSayTheSameOfAKaijuThatIsDown([Values] bool rule)
        {
            try
            {
                SecondHalf.Override = rule;
                foreach (KaijuState k in new[] { KaijuState.Azure, KaijuState.Crimson })
                {
                    bool nobody = DemoHudWords.Fell(k).Contains("nobody has it");
                    Assert.AreEqual(rule, nobody);
                    Assert.AreEqual(nobody ? "Nobody has it now" : MatchScreenTwo.EggLine(k, true), MatchScreenTwo.SideLine(k, true));
                    Assert.AreEqual(MatchScreenTwo.EggLine(k, true), MatchScreenTwo.SideLine(k, false), "it is up");
                }
                Assert.AreEqual("It fights everyone", MatchScreenTwo.SideLine(KaijuState.Berserk, true));
            }
            finally { SecondHalf.Override = null; }
        }

        [Test]
        public void TheDashIsNotNamedWhileThereIsNoRoomForIt()
        {
            var l = new MoveLessons();
            MoveHint For(double seconds, bool room) { MoveHint m = MoveHint.None; for (double t = 0; t < seconds; t += Dt) m = l.Step(true, true, false, true, Dt, false, room); return m; }
            Assert.AreEqual(MoveHint.None, For(5, false), "no room: it does not begin");
            Assert.AreEqual(MoveHint.Dash, For(1, true));
            Assert.AreEqual(MoveHint.None, For(Dt, false), "he has run up to a wall");
            Assert.AreEqual(MoveHint.Dash, For(0.5, true), "and away from it");
            Assert.AreEqual(1, l.Shown(MoveHint.Dash), "the same time still");
            For(MoveLessons.LeaveSeconds + 0.1, false);
            Assert.AreEqual(MoveHint.None, l.Now);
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
