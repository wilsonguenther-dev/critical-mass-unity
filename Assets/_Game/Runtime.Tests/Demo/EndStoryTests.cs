using System;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Menus;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>
    /// The end page's story: the facts read from a match's record, the rule that picks the main reason, the praise lines
    /// (always one, true, fitted to the class), the one tip, the class to try, and the new counters MatchStats keeps for it.
    /// </summary>
    public sealed class EndStoryTests
    {
        [SetUp] public void SetUp() => EndStory.ForgetTried();
        [TearDown] public void TearDown() => EndStory.ForgetTried();

        /// <summary>A timeline with one sample a second; az and cr give each team's hill seconds at second t.</summary>
        static MatchTimeline Line(int seconds, Func<int, double> az, Func<int, double> cr, double length = 480)
        {
            MatchTimeline tl = MatchTimeline.Begin(length);
            for (int t = 0; t <= seconds; t++) tl.Observe(t, az(t), cr(t));
            tl.Close(seconds, az(seconds), cr(seconds));
            return tl;
        }

        static void Hatch(MatchTimeline tl, double at, KaijuState side, double az, double cr) =>
            tl.AddMark(new TimelineMark { Kind = TimelineMarkKind.Hatch, Time = at, Code = (int)side, Azure = az, Crimson = cr, Team = TeamId.Azure });

        static EndFacts Facts(MatchResult r, double az, double cr, TeamId mine = TeamId.Azure) => new EndFacts
        {
            Winner = r, Mine = mine, Azure = az, Crimson = cr, EndTime = 480, MatchSeconds = 480, WinnerLeadFrom = double.NaN, HatchAt = double.NaN,
        };

        static ActorStats Me(ClassId c, TeamId t = TeamId.Azure, int id = 0) => new ActorStats { Id = id, Cls = c, Team = t };

        // ---------------------------------------------------------------- the facts

        [Test]
        public void TheFactsComeFromTheRecordOverTime()
        {
            // Crimson leads early, Azure runs away after a hatch at 200 s, then Crimson wins back some late
            Func<int, double> az = t => t < 200 ? t * 0.2 : t < 400 ? 40 + (t - 200) * 0.9 : 220 + (t - 400) * 0.1;
            Func<int, double> cr = t => t < 200 ? t * 0.4 : t < 400 ? 80 + (t - 200) * 0.05 : 90 + (t - 400) * 0.8;
            MatchTimeline tl = Line(480, az, cr);
            Hatch(tl, 200, KaijuState.Azure, az(200), cr(200));
            EndFacts f = EndStory.Read(tl, MatchResult.Azure, TeamId.Azure, az(480), cr(480), 480, 480, true, 40, 10);
            Assert.IsTrue(f.Hatched);
            Assert.AreEqual(KaijuState.Azure, f.Kaiju);
            Assert.AreEqual(200, f.HatchAt, 1e-6);
            Assert.AreEqual(az(200) - cr(200), f.WinnerLeadAtHatch, 1e-6, "Azure was 40 behind at the hatch");
            Assert.IsFalse(f.Early);
            Assert.AreEqual(90, f.LateWindow, 1e-6);
            Assert.Greater(f.LoserWonBackLate, 15, "Crimson won back time in the last 90 s");
            Assert.IsTrue(f.HasSwing);
            Assert.AreEqual(TeamId.Azure, f.SwingTeam);
            Assert.LessOrEqual(f.SwingTo - f.SwingFrom, EndStory.SwingWindow + 1e-6);
            Assert.GreaterOrEqual(f.SwingFrom, 200 - 1, "the biggest swing is in Azure's run");
            Assert.AreEqual(EndReason.KaijuSwung, EndStory.Reason(f), "behind at the hatch, far ahead after it");
        }

        [Test]
        public void AMatchThatStoppedBeforeItsClockIsEarlyAndSaysWhen()
        {
            MatchTimeline tl = Line(150, t => t * 0.5, t => t * 0.2);
            EndFacts f = EndStory.Read(tl, MatchResult.Azure, TeamId.Azure, 75, 30, 150, 480, true, 0, 0);
            Assert.IsTrue(f.Early);
            StringAssert.Contains("2:30", EndStory.Small(EndStory.Reason(f), f));
            EndFacts none = EndStory.Read(null, MatchResult.Azure, TeamId.Azure, 75, 30, 480, 480, false, 0, 0);
            Assert.IsFalse(none.Hatched);
            Assert.IsFalse(none.HasSwing, "no record over time: nothing over time is said");
        }

        // ---------------------------------------------------------------- the reason

        [Test]
        public void EveryReasonHasItsRule()
        {
            Assert.AreEqual(EndReason.NobodyHeld, EndStory.Reason(Facts(MatchResult.Draw, 0.2, 0.1)));
            // decided by less than half a second each: a winner is named above, so the story never says nobody held it
            EndFacts tiny = Facts(MatchResult.Azure, 0.4, 0.2);
            Assert.AreEqual(EndReason.Whisker, EndStory.Reason(tiny));
            Assert.AreNotEqual("Nobody held the hill.", EndStory.Big(EndStory.Reason(tiny), tiny));
            Assert.AreEqual(EndReason.Draw, EndStory.Reason(Facts(MatchResult.Draw, 100, 100)));

            EndFacts egg = Facts(MatchResult.Crimson, 100, 200);
            egg.Hatched = true; egg.Kaiju = KaijuState.Crimson; egg.FeedKnown = true; egg.FedCrimson = 30; egg.FedAzure = 0;
            Assert.AreEqual(EndReason.EggNeverFed, EndStory.Reason(egg));
            egg.FeedKnown = false;
            Assert.AreNotEqual(EndReason.EggNeverFed, EndStory.Reason(egg), "unknown feeding is never claimed");

            EndFacts swung = Facts(MatchResult.Crimson, 100, 160);
            swung.Hatched = true; swung.Kaiju = KaijuState.Crimson; swung.WinnerLeadAtHatch = -5;
            Assert.AreEqual(EndReason.KaijuSwung, EndStory.Reason(swung));
            swung.WinnerLeadAtHatch = 50;   // already far ahead: the kaiju did not swing it
            Assert.AreNotEqual(EndReason.KaijuSwung, EndStory.Reason(swung));
            swung.Kaiju = KaijuState.Berserk; swung.WinnerLeadAtHatch = -5;
            Assert.AreNotEqual(EndReason.KaijuSwung, EndStory.Reason(swung), "a wild kaiju is nobody's");

            EndFacts back = Facts(MatchResult.Azure, 150, 130);
            back.WinnerWorstDeficit = 30; back.WinnerLeadFrom = 300;
            Assert.AreEqual(EndReason.CameBack, EndStory.Reason(back));

            EndFacts push = Facts(MatchResult.Azure, 200, 150);
            push.LoserWonBackLate = 25;
            Assert.AreEqual(EndReason.PushFellShort, EndStory.Reason(push));

            Assert.AreEqual(EndReason.Whisker, EndStory.Reason(Facts(MatchResult.Azure, 120.4, 120.1)));
            Assert.AreEqual(EndReason.Whisker, EndStory.Reason(Facts(MatchResult.Crimson, 117, 120)));
            Assert.AreEqual(EndReason.FarLonger, EndStory.Reason(Facts(MatchResult.Azure, 300, 100)));
            Assert.AreEqual(EndReason.FarLonger, EndStory.Reason(Facts(MatchResult.Azure, 466, 0)));
            Assert.AreEqual(EndReason.HeldLonger, EndStory.Reason(Facts(MatchResult.Azure, 200, 150)));
        }

        [Test]
        public void TheLinesSpeakFromThePlayersSideAndCarryTheScore()
        {
            EndFacts win = Facts(MatchResult.Azure, 300, 100, TeamId.Azure), loss = Facts(MatchResult.Azure, 300, 100, TeamId.Crimson);
            Assert.AreEqual("You held the hill far longer.", EndStory.Big(EndReason.FarLonger, win));
            Assert.AreEqual("Azure held the hill far longer.", EndStory.Big(EndReason.FarLonger, loss));
            StringAssert.Contains("300 to 100", EndStory.Small(EndReason.FarLonger, win));
            EndFacts close = Facts(MatchResult.Crimson, 190.1, 190.4, TeamId.Crimson);
            Assert.AreEqual("Won by a whisker.", EndStory.Big(EndReason.Whisker, close));
            StringAssert.Contains("190.4 to 190.1", EndStory.Small(EndReason.Whisker, close), "tenths when the whole numbers tie");
        }

        [Test]
        public void EveryLineIsShortPlainAndFilledForEveryResultAndClass()
        {
            var results = new[] { MatchResult.Azure, MatchResult.Crimson, MatchResult.Draw };
            foreach (EndReason r in Enum.GetValues(typeof(EndReason)))
            foreach (MatchResult res in results)
            foreach (TeamId mine in new[] { TeamId.Azure, TeamId.Crimson })
            {
                EndFacts f = Facts(res, 200, res == MatchResult.Draw ? 200 : 150, mine);
                if (res == MatchResult.Crimson) { f.Azure = 150; f.Crimson = 200; }
                f.HatchAt = 212; f.WinnerWorstDeficit = 20; f.LoserWonBackLate = 20;
                string big = EndStory.Big(r, f), small = EndStory.Small(r, f);
                Assert.IsFalse(string.IsNullOrEmpty(big) || string.IsNullOrEmpty(small), r + " " + res);
                Assert.LessOrEqual(big.Length, 34, big);
                Assert.LessOrEqual(small.Length, 60, small);
                Assert.IsFalse(big.Contains("{") || small.Contains("{") || small.Contains("NaN"), small);
            }
            foreach (EndTip t in Enum.GetValues(typeof(EndTip)))
            {
                string s = EndStory.TipLine(t, ClassId.Demolitions);
                if (t == EndTip.None) { Assert.IsNull(s); continue; }
                Assert.LessOrEqual(s.Length, 50, s);
            }
        }

        // ---------------------------------------------------------------- praise

        [Test]
        public void AHeavyLossStillFindsSomethingGood()
        {
            EndFacts f = Facts(MatchResult.Crimson, 0, 466, TeamId.Azure);
            var picked = new EndPraise[3];
            foreach (ClassId c in Enum.GetValues(typeof(ClassId)))
            {
                ActorStats me = Me(c);
                me.Deaths = 9;
                int n = EndStory.Praise(me, new[] { me }, 1, f, true, picked);
                Assert.AreEqual(1, n, c.ToString());
                Assert.AreEqual(EndPraise.SawItThrough, picked[0]);
                Assert.AreEqual("You played it out to the last second.", EndStory.Line(picked[0], me, new[] { me }, 1, f, true));
            }
            f.Early = true;
            ActorStats miner = Me(ClassId.Miner);
            Assert.AreEqual("You gave the Miner a go.", EndStory.Line(EndPraise.SawItThrough, miner, new[] { miner }, 1, f, true));
        }

        [Test]
        public void PraiseFitsTheClassAndComparesWithTheTeam()
        {
            EndFacts f = Facts(MatchResult.Azure, 200, 100);
            ActorStats farmer = Me(ClassId.Farmer), mate = Me(ClassId.Warrior, TeamId.Azure, 1), enemy = Me(ClassId.Farmer, TeamId.Crimson, 2);
            farmer.Feeds = 6; farmer.Biomass = 30; farmer.Kills = 1; farmer.HillSeconds = 40; farmer.Deaths = 2;
            mate.Feeds = 2; mate.HillSeconds = 80; mate.Kills = 4;
            enemy.Feeds = 20;   // another team's numbers do not count against him
            ActorStats[] all = { farmer, mate, enemy };
            var picked = new EndPraise[3];
            int n = EndStory.Praise(farmer, all, 3, f, true, picked);
            Assert.AreEqual(3, n);
            Assert.AreEqual(EndPraise.Feeds, picked[0], "a Farmer's job first");
            Assert.AreEqual("You fed the egg 6 times, best on your team.", EndStory.Line(picked[0], farmer, all, 3, f, true));
            Assert.AreEqual("You held the hill for 40 seconds.", EndStory.Line(EndPraise.Hill, farmer, all, 3, f, true), "not the most: no claim");

            ActorStats warrior = Me(ClassId.Warrior);
            warrior.Kills = 5; warrior.BestMulti = 2; warrior.Deaths = 1;
            n = EndStory.Praise(warrior, new[] { warrior }, 1, f, true, picked);
            Assert.AreEqual(EndPraise.MultiKO, picked[0]);
            for (int i = 1; i < n; i++) Assert.AreNotEqual(EndPraise.KnockOuts, picked[i], "a double knock-out already says it");

            ActorStats healer = Me(ClassId.Healer);
            healer.Saves = 2; healer.HealingDone = 340;
            EndStory.Praise(healer, new[] { healer }, 1, f, true, picked);
            Assert.AreEqual(EndPraise.Saves, picked[0]);
            Assert.AreEqual(EndPraise.Heals, picked[1]);
        }

        [Test]
        public void ANumberThatIsNotKnownIsNeverSaid()
        {
            EndFacts f = Facts(MatchResult.Azure, 200, 100);
            ActorStats me = Me(ClassId.Warrior);
            me.LongestLife = 300; me.Deaths = 1; me.KaijuDamage = 90;
            Assert.AreEqual(0, EndStory.Value(me, EndPraise.LongestLife, f, false));
            Assert.AreEqual(0, EndStory.Value(me, EndPraise.KaijuDamage, f, false));
            Assert.AreEqual(300, EndStory.Value(me, EndPraise.LongestLife, f, true));
            Assert.AreEqual("You stayed up 5 minutes in one go.", EndStory.Line(EndPraise.LongestLife, me, new[] { me }, 1, f, true));
            me.HillSeconds = 0.4;
            Assert.AreEqual(0, EndStory.Value(me, EndPraise.Hill, f, true), "under a whole second is nothing to say");
            Assert.AreEqual(0, EndStory.Value(me, EndPraise.NeverDown, f, true), "he went down once");
        }

        [Test]
        public void ALossShowsTwoTrueLinesWheneverTwoAreTrue()
        {
            EndFacts loss = Facts(MatchResult.Crimson, 20, 466, TeamId.Azure);
            var picked = new EndPraise[2];

            // a Warrior crushed: no knock-out, 3 s on the hill, 40 damage, down seven times
            ActorStats warrior = Me(ClassId.Warrior);
            warrior.HillSeconds = 3; warrior.Damage = 40; warrior.Deaths = 7;
            Assert.AreEqual(2, EndStory.Praise(warrior, new[] { warrior }, 1, loss, true, picked));
            CollectionAssert.AreEquivalent(new[] { EndPraise.Hill, EndPraise.Damage }, picked, "two small true facts, no filler");
            Assert.AreEqual("You held the hill for 3 seconds.", EndStory.Line(EndPraise.Hill, warrior, new[] { warrior }, 1, loss, true));

            // a Farmer who fed once and did nothing else: the fact, then "played it out", which is true of a full match
            ActorStats farmer = Me(ClassId.Farmer);
            farmer.Feeds = 1; farmer.Biomass = 5; farmer.Deaths = 3;
            Assert.AreEqual(2, EndStory.Praise(farmer, new[] { farmer }, 1, loss, true, picked));
            Assert.AreEqual(EndPraise.Feeds, picked[0]);
            Assert.AreEqual(EndPraise.SawItThrough, picked[1]);

            // a Healer with a little healing and one life of 45 s
            ActorStats healer = Me(ClassId.Healer);
            healer.HealingDone = 12; healer.Deaths = 2; healer.LongestLife = 45;
            Assert.AreEqual(2, EndStory.Praise(healer, new[] { healer }, 1, loss, true, picked));
            CollectionAssert.AreEquivalent(new[] { EndPraise.Heals, EndPraise.LongestLife }, picked);

            // a strong fact still comes before a small one
            ActorStats builder = Me(ClassId.Builder);
            builder.StructuresBuilt = 4; builder.HillSeconds = 2; builder.Deaths = 1;
            EndStory.Praise(builder, new[] { builder }, 1, loss, true, picked);
            Assert.AreEqual(EndPraise.Built, picked[0]);
            Assert.AreEqual(EndPraise.Hill, picked[1]);

            // nothing at all: only the one true line; with a life unknown (events missed) it is not claimed
            ActorStats idle = Me(ClassId.Miner);
            idle.Deaths = 4; idle.LongestLife = 100;
            Assert.AreEqual(2, EndStory.Praise(idle, new[] { idle }, 1, loss, true, picked), "the long life is true");
            Assert.AreEqual(1, EndStory.Praise(idle, new[] { idle }, 1, loss, false, picked), "unknown life: one line, never padded");
            Assert.AreEqual(EndPraise.SawItThrough, picked[0]);
        }

        // ---------------------------------------------------------------- the tip and the class to try

        [Test]
        public void TheTipIsTiedToWhatWentWrong()
        {
            EndFacts lossKaiju = Facts(MatchResult.Crimson, 100, 160, TeamId.Azure);
            ActorStats warrior = Me(ClassId.Warrior);
            warrior.Kills = 3;
            Assert.AreEqual(EndTip.FeedEarly, EndStory.Tip(EndReason.KaijuSwung, lossKaiju, warrior, true));
            Assert.AreEqual(EndTip.HoldWhenAhead, EndStory.Tip(EndReason.CameBack, lossKaiju, warrior, true));
            Assert.AreEqual(EndTip.PushEarlier, EndStory.Tip(EndReason.PushFellShort, lossKaiju, warrior, true));
            Assert.AreEqual(EndTip.StandInCircle, EndStory.Tip(EndReason.HeldLonger, lossKaiju, warrior, true));

            ActorStats farmer = Me(ClassId.Farmer);
            Assert.AreEqual(EndTip.JobFarmer, EndStory.Tip(EndReason.HeldLonger, lossKaiju, farmer, true), "his own job first");
            EndFacts shortMatch = lossKaiju;
            shortMatch.EndTime = 60;
            Assert.AreEqual(EndTip.StandInCircle, EndStory.Tip(EndReason.HeldLonger, shortMatch, farmer, true), "no time to do the job: no telling off");

            EndFacts win = Facts(MatchResult.Azure, 300, 100, TeamId.Azure);
            Assert.AreEqual(EndTip.TryClass, EndStory.Tip(EndReason.FarLonger, win, warrior, true));
            Assert.AreEqual(EndTip.None, EndStory.Tip(EndReason.FarLonger, win, warrior, false), "nothing went wrong and nothing is left to try");
            Assert.AreEqual("Next time: try the Healer.", EndStory.TipLine(EndTip.TryClass, ClassId.Healer));
        }

        [Test]
        public void TheClassToTryIsOneNotPlayedYet()
        {
            Assert.IsTrue(EndStory.Untried(0, ClassId.Farmer, out ClassId c));
            Assert.AreEqual(StarterPick.Order[1], c, "the next in the pick order, never the one just played");
            EndStory.Remember(ClassId.Farmer);
            EndStory.Remember(ClassId.Warrior);
            Assert.IsTrue(EndStory.Untried(EndStory.Tried, ClassId.Warrior, out c));
            Assert.AreEqual(ClassId.Miner, c);
            foreach (ClassId k in StarterPick.Order) EndStory.Remember(k);
            Assert.IsFalse(EndStory.Untried(EndStory.Tried, ClassId.Warrior, out _));
        }

        [Test]
        public void ChangeClassSuggestsAClassButKeepsOnlyAConfirmedOne()
        {
            bool hadKey = CmPrefs.HasKey(ClassSelect.PrefsKey);
            int had = CmPrefs.GetInt(ClassSelect.PrefsKey, 0);
            MatchSetupChoice last = GameFlow.LastSetup;
            var host = new GameObject("End Story Class Select");
            try
            {
                host.AddComponent<ClassSelect>().Build();
                ClassSelect.SelectedClass = ClassId.Builder;   // the class kept from before
                MatchSetupChoice played = MatchSetupChoice.Default;
                played.Class = ClassId.Farmer;                 // the class just played
                GameFlow.LastSetup = played;

                bool backed = false;
                ClassId? confirmed = null;
                ClassSelect pick = ResultsScreen.OpenChangeClass(TeamId.Azure, ClassId.Healer, c => confirmed = c, () => backed = true);
                Assert.AreEqual(ClassId.Healer, pick.Focused, "the untried class is the focused suggestion");
                Assert.AreEqual(ClassId.Builder, ClassSelect.SelectedClass, "opening on a suggestion keeps nothing");
                pick.Back();   // Escape / B: the BACK button exists only in the demo build's look, the path is the same
                Assert.IsTrue(backed);
                Assert.IsNull(confirmed);
                Assert.AreEqual(ClassId.Builder, ClassSelect.SelectedClass, "backing out leaves the kept class exactly as it was");
                Assert.AreEqual(ClassId.Farmer, GameFlow.LastSetup.Class, "Play again after backing out is the class just played");

                pick = ResultsScreen.OpenChangeClass(TeamId.Azure, ClassId.Healer, c => confirmed = c, () => backed = true);
                Assert.AreEqual(ClassId.Builder, ClassSelect.SelectedClass);
                pick.ConfirmItem.Submitted();
                Assert.AreEqual(ClassId.Healer, confirmed);
                Assert.AreEqual(ClassId.Healer, ClassSelect.SelectedClass, "a confirmed class is the one kept");
            }
            finally
            {
                ClassSelect.Hide();
                UnityEngine.Object.DestroyImmediate(host);
                if (hadKey) CmPrefs.SetInt(ClassSelect.PrefsKey, had); else CmPrefs.DeleteKey(ClassSelect.PrefsKey);
                GameFlow.LastSetup = last;
            }
        }

        /// <summary>Words that name something the demo turns off (DemoRules.ApplySandbox): the hut, its levels, banking ore.</summary>
        static readonly string[] OffInTheDemo = { "hut", "ore", "bank" };

        static void NamesNothingOff(string line, string what)
        {
            if (line == null) return;
            string low = " " + line.ToLowerInvariant().Replace(".", " ").Replace(",", " ").Replace("!", " ").Replace(":", " ") + " ";
            foreach (string word in OffInTheDemo) Assert.IsFalse(low.Contains(" " + word + " "), what + ": \"" + line + "\" names " + word);
        }

        [Test]
        public void NoTipOrPraiseNamesWhatTheDemoTurnsOff()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            Assert.IsFalse(DepthRules.On(cfg, cfg.Depth.Hut.On), "the demo's hut is off");
            var results = new[] { MatchResult.Azure, MatchResult.Crimson, MatchResult.Draw };
            var picked = new EndPraise[24];
            foreach (ClassId c in Enum.GetValues(typeof(ClassId)))
            foreach (MatchResult res in results)
            foreach (bool busy in new[] { false, true })
            {
                EndFacts f = EndStory.Read(null, res, TeamId.Azure, 200, res == MatchResult.Draw ? 200 : 100, 480, 480, true, 20, 20, cfg);
                Assert.IsFalse(f.HutOn);
                ActorStats me = Me(c);
                if (busy)
                {
                    // every counter filled, the hut's too (a stray event must still not make the page name the hut)
                    me.Kills = 4; me.BestMulti = 2; me.HillSeconds = 90; me.Feeds = 5; me.Biomass = 20; me.HealingDone = 200; me.Saves = 2;
                    me.StructuresBuilt = 3; me.StructuresBlown = 2; me.MultiHits = 2; me.OreBanked = 9; me.HutLevelsFunded = 2; me.KaijuKOs = 1;
                    me.KaijuDamage = 80; me.Damage = 300; me.WallsOpened = 2; me.Deaths = 1; me.LongestLife = 200;
                }
                ActorStats[] all = { me };
                int n = EndStory.Praise(me, all, 1, f, true, picked);
                for (int i = 0; i < n; i++)
                {
                    Assert.AreNotEqual(EndPraise.Ore, picked[i]);
                    Assert.AreNotEqual(EndPraise.HutLevels, picked[i]);
                    NamesNothingOff(EndStory.Line(picked[i], me, all, 1, f, true), c + " praise");
                }
                foreach (EndReason r in Enum.GetValues(typeof(EndReason)))
                foreach (bool hasTry in new[] { false, true })
                {
                    EndTip t = EndStory.Tip(r, f, me, hasTry);
                    Assert.AreNotEqual(EndTip.JobMiner, t, c + " " + r);
                    NamesNothingOff(EndStory.TipLine(t, ClassId.Miner), c + " tip");
                }
            }
            // with the hut on (a full match) the Miner's banking is a real job again
            EndFacts on = Facts(MatchResult.Crimson, 100, 200);
            on.HutOn = true;
            Assert.AreEqual(EndTip.JobMiner, EndStory.Tip(EndReason.HeldLonger, on, Me(ClassId.Miner), true));
        }

        [Test]
        public void PlayAgainStartsAsTheClassPlayedAtTheEnd()
        {
            World w = World.CreateWorld(new WorldOptions { Seed = 7, TeamSize = 5, HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = GameConfig.CreateDefault() });
            MatchSetupChoice last = MatchSetupChoice.Default;
            last.Class = ClassId.Warrior;   // the class the match started with
            last.Mode = MatchMode.Sandbox;
            Assert.AreEqual(ClassId.Warrior, FlowDirector.AgainSetup(last, w).Class, "nothing changed: the same class");
            w.Actors[LocalSeat.Actor].Cls = ClassId.Miner;   // changed on the pause page in the middle of the match
            MatchSetupChoice again = FlowDirector.AgainSetup(last, w);
            Assert.AreEqual(ClassId.Miner, again.Class, "Play again is the class he ended the match as");
            Assert.AreEqual(last.Team, again.Team);
            Assert.AreEqual(last.Mode, again.Mode);
            w.Actors[LocalSeat.Actor].PendingClass = ClassId.Healer;   // picked, waiting for his next life
            Assert.AreEqual(ClassId.Healer, FlowDirector.AgainSetup(last, w).Class, "a confirmed pick still waiting comes first, as the pause page's restart");
            Assert.AreEqual(ClassId.Builder, FlowDirector.AgainSetup(last, w, ClassId.Builder).Class, "a pause-page pick the whistle came before comes first");
            Assert.AreEqual(ClassId.Healer, FlowDirector.AgainSetup(last, w, null).Class, "nothing held: as before");
            last.Mode = MatchMode.Duel;
            Assert.AreEqual(ClassId.Warrior, FlowDirector.AgainSetup(last, w).Class, "a duel's rematch keeps its pairing");
            Assert.AreEqual(ClassId.Warrior, FlowDirector.AgainSetup(last, w, ClassId.Builder).Class, "a duel keeps its pairing whatever is held");
            last.Mode = MatchMode.Sandbox;
            Assert.AreEqual(ClassId.Warrior, FlowDirector.AgainSetup(last, null).Class, "no world: the last setup as it was");
        }

        [Test]
        public void TheLookChangesAreOffByDefault()
        {
            Assert.IsFalse(ResultsBoard.StoryGraph, "the score-over-time picture waits for the owners");
            Assert.IsFalse(MatchEnding.WinnerBeat, "the winner's plate under Time! waits for the owners");
        }

        // ---------------------------------------------------------------- the counters MatchStats keeps for the page

        [Test]
        public void AWallIsOpenedOnceByTheOneWhoseBlowTookTheFirstSquare()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Seed = 7, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Miner, Config = cfg });
            byte[] wall = MatchStats.CrackedWalls(w.Map, out bool[] opened);
            var squares = new System.Collections.Generic.Dictionary<int, System.Collections.Generic.List<int>>();
            for (int i = 0; i < wall.Length; i++)
            {
                Assert.AreEqual(w.Map.Cells[i] == Cell.BreakableIntact, wall[i] != 0, "square " + i);
                if (wall[i] == 0) continue;
                if (!squares.TryGetValue(wall[i], out var l)) squares[wall[i]] = l = new System.Collections.Generic.List<int>();
                l.Add(i);
            }
            Assert.AreEqual(6, squares.Count, "four by the hill, two at the egg's yard");
            CollectionAssert.DoesNotContain(opened, true);

            MatchStats s = MatchStats.Begin(w);
            ulong before = CriticalMass.Net.StateHash.Of(w);
            void Break(int who, int cell, byte to) => World.PushEvent(w, SimEventType.WallBreak, who, cell, cell % w.Map.Width + 0.5, cell / w.Map.Width + 0.5, to);
            var big = new System.Collections.Generic.List<System.Collections.Generic.List<int>>();
            foreach (var l in squares.Values) if (l.Count == 3) big.Add(l);
            Assert.AreEqual(4, big.Count);
            Break(0, big[0][0], Cell.BreakableCracked);
            s.Consume(w);
            Assert.AreEqual(0, s.Actors[0].WallsOpened, "cracked is not open");
            Break(0, big[0][1], Cell.BreakableDestroyed);
            Break(3, big[0][0], Cell.BreakableDestroyed);
            Break(0, big[0][2], Cell.BreakableDestroyed);
            Break(3, big[1][0], Cell.BreakableDestroyed);
            Break(-1, big[2][0], Cell.BreakableDestroyed);
            Break(0, big[2][1], Cell.BreakableDestroyed);
            Break(0, big[3][0], Cell.BreakableDestroyed);
            s.Consume(w);
            s.Finish(w);
            Assert.AreEqual(2, s.Actors[0].WallsOpened, "the first and the fourth; the third was open already");
            Assert.AreEqual(1, s.Actors[3].WallsOpened);
            ulong after = CriticalMass.Net.StateHash.Of(w);
            s.Actors[0].WallsOpened = 99;
            Assert.AreEqual(after, CriticalMass.Net.StateHash.Of(w), "the count stands outside the checksum");
            Assert.AreNotEqual(0UL, before);
        }

        /// <summary>The same match with the record kept and without it ends in the same state, checksum for checksum.</summary>
        [Test]
        public void KeepingTheRecordChangesNothingInTheMatch()
        {
            ulong Play(bool keep)
            {
                GameConfig cfg = GameConfig.CreateDefault();
                DemoRules.ApplySandbox(cfg);
                World w = World.CreateWorld(new WorldOptions { Seed = 2, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = ClassId.Miner, Config = cfg });
                MatchStats s = keep ? MatchStats.Begin(w) : null;
                InputFrame scratch = SimInput.EmptyInput();
                ulong sum = 0;
                for (int t = 0; t < 3000; t++)
                {
                    CriticalMass.Sim.Bots.MatchTick.Advance(w, null, scratch);
                    s?.Consume(w);
                    if (t % 300 == 299) sum = sum * 31 + CriticalMass.Net.StateHash.Of(w);
                }
                return sum;
            }
            Assert.AreEqual(Play(false), Play(true));
        }

        [Test]
        public void EveryClassIsPraisedForTheWallsItOpened()
        {
            EndFacts f = Facts(MatchResult.Crimson, 100, 200);
            foreach (ClassId c in Enum.GetValues(typeof(ClassId)))
            {
                ActorStats me = Me(c);
                me.Deaths = 2;
                var all = new[] { me };
                var picked = new EndPraise[2];
                me.WallsOpened = 1;
                EndStory.Praise(me, all, 1, f, true, picked);
                Assert.AreEqual(EndPraise.WallsOpened, picked[0], c.ToString());
                Assert.AreEqual("You opened 1 wall.", EndStory.Line(EndPraise.WallsOpened, me, all, 1, f, true));
                me.WallsOpened = 3;
                Assert.AreEqual("You opened 3 walls.", EndStory.Line(EndPraise.WallsOpened, me, all, 1, f, true));
                EndStory.Praise(me, all, 1, f, false, picked);
                CollectionAssert.DoesNotContain(picked, EndPraise.WallsOpened, "events were missed: the number could be too small");
                me.WallsOpened = 0;
                EndStory.Praise(me, all, 1, f, true, picked);
                CollectionAssert.DoesNotContain(picked, EndPraise.WallsOpened, "no wall, no word");
            }
            ActorStats miner = Me(ClassId.Miner);
            miner.Deaths = 2; miner.WallsOpened = 2; miner.Kills = 3; miner.HillSeconds = 60;
            var two = new EndPraise[2];
            EndStory.Praise(miner, new[] { miner }, 1, f, true, two);
            Assert.AreEqual(EndPraise.WallsOpened, two[0], "it is a Miner's job");
            ActorStats warrior = Me(ClassId.Warrior);
            warrior.Deaths = 2; warrior.WallsOpened = 2; warrior.Kills = 3; warrior.HillSeconds = 60;
            EndStory.Praise(warrior, new[] { warrior }, 1, f, true, two);
            CollectionAssert.DoesNotContain(two, EndPraise.WallsOpened, "a Warrior hears of his own job first");
        }

        [Test]
        public void StatsCountFeedsKaijuDamageAndTheLongestLife()
        {
            World w = World.CreateWorld(new WorldOptions { Seed = 7, TeamSize = 5, HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = GameConfig.CreateDefault() });
            w.Match.Time = 0;
            MatchStats s = MatchStats.Begin(w);
            int me = 0, enemy = 6;
            w.Match.Time = 10;
            World.PushEvent(w, SimEventType.DeliverBiomass, me, -1, 0, 0, 3);
            World.PushEvent(w, SimEventType.DeliverBiomass, me, -1, 0, 0, 2);
            World.PushEvent(w, SimEventType.KaijuDamaged, me, -1, 0, 0, 24);
            s.Consume(w);
            w.Match.Time = 70;
            World.PushEvent(w, SimEventType.Death, me, enemy, 0, 0, 30);   // down after 70 s
            s.Consume(w);
            w.Match.Time = 80;
            World.PushEvent(w, SimEventType.Respawn, me, -1, 0, 0, 0);
            s.Consume(w);
            w.Match.Time = 100;
            World.PushEvent(w, SimEventType.Death, me, enemy, 0, 0, 30);   // 20 s
            s.Consume(w);
            ActorStats a = s.Actors[me];
            Assert.AreEqual(2, a.Feeds);
            Assert.AreEqual(24, a.KaijuDamage, 1e-9);
            Assert.AreEqual(70, a.LongestLife, 1e-9);
            w.Match.Time = 110;
            World.PushEvent(w, SimEventType.Respawn, me, -1, 0, 0, 0);
            s.Consume(w);
            w.Match.Time = 300;
            s.Finish(w);
            Assert.AreEqual(190, s.Actors[me].LongestLife, 1e-9, "a life still going at the end counts to the end");
            s.Finish(w);
            Assert.AreEqual(190, s.Actors[me].LongestLife, 1e-9, "twice is the same");
        }
    }
}
