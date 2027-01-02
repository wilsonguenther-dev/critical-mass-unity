using System;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>A team gets no points while its own kaiju stands on the hill it holds. Whoever stands there and gets nothing has to read why, and nothing on the screen may
    /// promise a point that does not come.</summary>
    public sealed class KaijuHillRuleTests
    {
        [TearDown]
        public void Back()
        {
            KaijuHillRule.Override = null;
            HillWatch.Override = null;
            HillWatch.Clear();
        }

        static GameConfig Rules()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            KaijuHillRule.ApplyTo(cfg);
            return cfg;
        }

        static World Match()
        {
            GameConfig cfg = Rules();
            return World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior });
        }

        /// <summary>This side holds the hill and a kaiju of this kind stands in its middle.</summary>
        static World Held(TeamId by, KaijuState kaiju)
        {
            World w = Match();
            w.Match.Hatched = true;
            w.Match.Time = 300;
            w.Match.HillState = by == TeamId.Azure ? HillState.Azure : HillState.Crimson;
            w.Kaiju.State = kaiju;
            w.Kaiju.KoIn = 0;
            w.Kaiju.X = w.Map.Hill.X;
            w.Kaiju.Z = w.Map.Hill.Z;
            return w;
        }

        static HudState Stopped(TeamId mine, TeamId whose, double left = 200) => new HudState
        {
            HasPlayer = true, Alive = true, Hp = 100, MaxHp = 100, Team = mine, Hatched = true, ClockRemaining = left, ScoreAzure = 90, ScoreCrimson = 62,
            Hill = whose == TeamId.Azure ? HillState.Azure : HillState.Crimson, Kaiju = whose == TeamId.Azure ? KaijuState.Azure : KaijuState.Crimson, KaijuBlocksHill = (int)whose,
        };

        [Test]
        public void ItIsOnAndOneSwitchTakesItAway()
        {
            Assert.IsTrue(KaijuHillRule.Default);
            Assert.AreEqual("-kaijuHillScores", KaijuHillRule.OffFlag);
            KaijuHillRule.Override = true;
            Assert.IsTrue(Rules().Depth.Demo.KaijuStopsHillScore);
            Assert.IsTrue(KaijuHillRule.Counts(Rules()));
            KaijuHillRule.Override = false;
            Assert.IsFalse(Rules().Depth.Demo.KaijuStopsHillScore);
            Assert.IsFalse(KaijuHillRule.Counts(Rules()));
            Assert.IsFalse(KaijuHillRule.Counts(GameConfig.CreateDefault()), "a match that is not a sandbox");
            Assert.IsFalse(KaijuHillRule.Counts(null));
        }

        /// <summary>The ring, the flag and the crown in a side's colour say that it scores. Only its own kaiju takes that away.</summary>
        [Test]
        public void TheHillWearsNobodysColourWhileNobodyScores()
        {
            KaijuHillRule.Override = true;
            Assert.AreEqual(HillState.Neutral, HillSays.Colour(Held(TeamId.Azure, KaijuState.Azure)));
            Assert.AreEqual(HillState.Neutral, HillSays.Colour(Held(TeamId.Crimson, KaijuState.Crimson)));
            Assert.AreEqual(HillState.Azure, HillSays.Colour(Held(TeamId.Azure, KaijuState.Crimson)), "the other side's kaiju stops nothing");
            Assert.AreEqual(HillState.Azure, HillSays.Colour(Held(TeamId.Azure, KaijuState.Berserk)), "a wild one neither");
            Assert.AreEqual(HillState.Azure, HillSays.Hill(Held(TeamId.Azure, KaijuState.Azure)), "whose people stand there is another question");
            World down = Held(TeamId.Azure, KaijuState.Azure);
            down.Kaiju.KoIn = 5;
            Assert.AreEqual(HillState.Azure, HillSays.Colour(down), "knocked out");
            KaijuHillRule.Override = false;
            Assert.AreEqual(HillState.Azure, HillSays.Colour(Held(TeamId.Azure, KaijuState.Azure)));
        }

        [Test]
        public void TheLineUnderTheScoreSaysWhoseKaijuAndThatThereAreNoPoints()
        {
            Assert.AreEqual("Your kaiju is on the hill: no points", MatchScreenTwo.Chip(Stopped(TeamId.Azure, TeamId.Azure)));
            Assert.AreEqual("Your kaiju is on the hill: no points", MatchScreenTwo.Chip(Stopped(TeamId.Crimson, TeamId.Crimson)));
            Assert.AreEqual("Crimson's kaiju on the hill: no points", MatchScreenTwo.Chip(Stopped(TeamId.Azure, TeamId.Crimson)));
            Assert.AreEqual("Azure's kaiju on the hill: no points", MatchScreenTwo.Chip(Stopped(TeamId.Crimson, TeamId.Azure)));
            HudState s = Stopped(TeamId.Azure, TeamId.Azure, 20);
            Assert.AreEqual("Your team leads by 28. Hill: no points", MatchScreenTwo.Chip(s), "in the last seconds too");
            Assert.AreEqual("Azure leads by 28. Hill: no points", MatchScreenTwo.Chip(Stopped(TeamId.Crimson, TeamId.Azure, 20)));
            s.ScoreCrimson = 90;
            Assert.AreEqual("Tied. Hill: no points", MatchScreenTwo.Chip(s));
        }

        /// <summary>Every step of the guide, on the hill and off it, for both sides: no line says that a stopped side scores.</summary>
        [Test]
        public void NoGoalLinePromisesAPointThatDoesNotCome()
        {
            foreach (TeamId mine in new[] { TeamId.Azure, TeamId.Crimson })
                foreach (TeamId whose in new[] { TeamId.Azure, TeamId.Crimson })
                    foreach (bool off in new[] { false, true })
                        foreach (GuideStep step in Enum.GetValues(typeof(GuideStep)))
                        {
                            HudState s = Stopped(mine, whose);
                            s.OffHill = off;
                            string line = DemoHudWords.Line(step, s) ?? "";
                            StringAssert.DoesNotContain("scores", line, $"{mine}, {whose}'s kaiju, {step}");
                        }
            Assert.AreEqual(DemoHudWords.NoScoreOurs, DemoHudWords.Line(GuideStep.None, Stopped(TeamId.Azure, TeamId.Azure)));
            Assert.AreEqual(DemoHudWords.NoScoreCrimson, DemoHudWords.Line(GuideStep.None, Stopped(TeamId.Azure, TeamId.Crimson)));
            HudState near = Stopped(TeamId.Azure, TeamId.Crimson);
            near.Kaiju = KaijuState.Crimson;
            near.KaijuNear = true;
            Assert.AreEqual(DemoHudWords.NoScoreCrimson, DemoHudWords.Line(GuideStep.None, near), "it stops Crimson's points: nobody is sent to knock it down");
            near.KaijuBlocksHill = -1;
            Assert.AreEqual(DemoHudWords.HitCrimsons, DemoHudWords.Line(GuideStep.None, near), "off the hill it is a danger again");
        }

        /// <summary>The recorder of whole matches knows it too: a promise of points that do not come, and a stop that is none, are both found.</summary>
        [Test]
        public void TheRecorderFindsALineThatIsNotTrue()
        {
            var f = new GoalFacts { Alive = true, Team = TeamId.Azure, Hill = HillState.Azure, Kaiju = KaijuState.Azure };
            string[] claims = { DemoHudWords.OnTheHill, FirstLines.OurPoints }, stops = { DemoHudWords.NoScoreOurs, DemoHudWords.NoScoreCrimson, DemoHudWords.NoScoreAzure };
            foreach (string claim in claims) Assert.IsNull(GoalCheck.Impossible(claim, f), claim);
            foreach (string stop in stops) Assert.IsNotNull(GoalCheck.Impossible(stop, f), stop);
            f.OursStopped = true;
            foreach (string claim in claims) Assert.IsNotNull(GoalCheck.Impossible(claim, f), claim);
            Assert.IsNull(GoalCheck.Impossible(DemoHudWords.NoScoreOurs, f));
            Assert.IsNotNull(GoalCheck.Impossible(DemoHudWords.NoScoreCrimson, f), "it is Azure's that are stopped");
            f.OursStopped = false;
            f.TheirsStopped = true;
            Assert.IsNull(GoalCheck.Impossible(DemoHudWords.NoScoreCrimson, f));
            Assert.IsNotNull(GoalCheck.Impossible(DemoHudWords.NoScoreAzure, f), "that is his own team");

            World w = Held(TeamId.Azure, KaijuState.Azure);
            Assert.IsTrue(GoalFacts.Of(w, 0).OursStopped && !GoalFacts.Of(w, 0).TheirsStopped, "the player is Azure");
            w = Held(TeamId.Crimson, KaijuState.Crimson);
            Assert.IsTrue(GoalFacts.Of(w, 0).TheirsStopped && !GoalFacts.Of(w, 0).OursStopped);
        }

        [Test]
        public void TheWaitAtTheHillSaysItToo()
        {
            Assert.AreEqual("Nobody scores: Azure 3, Crimson 1", HillWatch.Words(TeamId.Azure, HillState.Azure, 3, 1, true));
            HillWatch.Override = true;
            World w = Held(TeamId.Azure, KaijuState.Azure);
            w.Match.HillCount.Azure = 2;
            w.Match.HillCount.Crimson = 0;
            HillWatch.Read(w, TeamId.Azure);
            Assert.AreEqual("Nobody scores: Azure 2", HillWatch.Line);
            w.Kaiju.X += 30;
            HillWatch.Read(w, TeamId.Azure);
            Assert.AreEqual("Your team holds the hill: Azure 2", HillWatch.Line, "it walked off: the line follows");
        }

        /// <summary>A second on the hill may give nothing, so the reach line counts points; the words of seconds stay for a match without the rule.</summary>
        [Test]
        public void TheReachLineCountsPoints()
        {
            Assert.AreEqual("Crimson needs 38 points to tie", ReachLine.PointsLine(1, 37.4));
            Assert.AreEqual("Your team needs 1 point to tie", ReachLine.PointsLine(0, -0.6, 0));
            Assert.AreEqual("Cut their lead by 15 points", ReachLine.WinBack(true));
            Assert.AreEqual(ReachLine.WinBackLine, ReachLine.WinBack(false));
            Assert.AreEqual("Lead cut by 6 of 15 points", ReachLine.SoFar(6, true));
            Assert.AreEqual("Goal reached", ReachLine.SoFar(15, true));
            Assert.AreEqual(ReachLine.SoFarLine(6), ReachLine.SoFar(6, false));
        }

        /// <summary>Who scored more need not have held the hill longer: then the page speaks of points, in both of its halves.</summary>
        [Test]
        public void TheResultsPageCountsPointsOnceASideHadTheKaiju()
        {
            GameConfig on = Rules();
            Assert.IsTrue(EndStory.InPoints(KaijuState.Azure, on));
            Assert.IsTrue(EndStory.InPoints(KaijuState.Crimson, on));
            foreach (KaijuState k in new[] { KaijuState.Egg, KaijuState.Neutral, KaijuState.Berserk }) Assert.IsFalse(EndStory.InPoints(k, on), k.ToString());
            KaijuHillRule.Override = false;
            Assert.IsFalse(EndStory.InPoints(KaijuState.Azure, Rules()));

            EndFacts f = Facts(MatchResult.Azure, 130, 90);
            f.InPoints = true;
            foreach (EndReason r in Enum.GetValues(typeof(EndReason)))
            {
                string page = EndStory.Big(r, f) + " " + EndStory.Small(r, f);
                StringAssert.DoesNotContain("longer", page, r.ToString());
                StringAssert.DoesNotContain("held the hill", page, r.ToString());
                StringAssert.DoesNotContain("held it", page, r.ToString());
                StringAssert.DoesNotContain("seconds", page, r.ToString());
            }
            StringAssert.Contains("130 to 90 points.", EndStory.Small(EndReason.FarLonger, f));
            Assert.AreEqual("You scored far more points.", EndStory.Big(EndReason.FarLonger, f));
            StringAssert.Contains("every point counts", EndStory.TipLine(EndTip.EverySecond, ClassId.Warrior, true));
            Assert.AreEqual("Azure scored 40 points more.", ResultsWords.HillLine(MatchResult.Azure, 130, 90, true));
            Assert.AreEqual("Crimson scored 1 point more.", ResultsWords.HillLine(MatchResult.Crimson, 9, 10, true));
            Assert.AreEqual("Nobody scored.", ResultsWords.HillLine(MatchResult.Draw, 0, 0, true));
        }

        static EndFacts Facts(MatchResult r, double az, double cr) => new EndFacts
        {
            Winner = r, Mine = TeamId.Azure, Azure = az, Crimson = cr, EndTime = 480, MatchSeconds = 480, WinnerLeadFrom = double.NaN, HatchAt = double.NaN,
        };
    }
}
