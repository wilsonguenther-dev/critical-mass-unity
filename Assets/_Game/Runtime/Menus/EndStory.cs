using System;
using System.Globalization;
using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Menus
{
    /// <summary>The true main reason a match went the way it did. The first rule that holds wins (EndStory.Reason).</summary>
    public enum EndReason { NobodyHeld, Draw, EggNeverFed, KaijuSwung, CameBack, PushFellShort, Whisker, FarLonger, HeldLonger }

    /// <summary>One thing this player did well. Only a fact with a number above its floor can be said.</summary>
    public enum EndPraise
    {
        None, MultiKO, KnockOuts, Hill, Feeds, Heals, Saves, Built, Blown, BlastHits, Ore, HutLevels, KaijuKO, KaijuDamage,
        NeverDown, LongestLife, Damage, SawItThrough, WallsOpened,
    }

    /// <summary>The one thing to try next, tied to what went wrong.</summary>
    public enum EndTip
    {
        None, JobFarmer, JobHealer, JobBuilder, JobMiner, JobDemolitions, JobWarrior, StandInCircle, FeedEarly, HoldWhenAhead,
        PushEarlier, EverySecond, StayUp, TryClass,
    }

    /// <summary>
    /// The match as the end page reads it, plain numbers gathered once when the page opens (EndStory.Read). Everything here
    /// comes from what the view already recorded (MatchTimeline samples and marks, MatchStats counters); nothing reads or
    /// writes the sim.
    /// </summary>
    public struct EndFacts
    {
        public MatchResult Winner;
        public TeamId Mine;
        /// <summary>Final hill seconds.</summary>
        public double Azure, Crimson;
        /// <summary>The match clock at the end, and the length it was meant to run.</summary>
        public double EndTime, MatchSeconds;
        public bool Early;
        public int LeadChanges;
        /// <summary>The winner's worst deficit in hill seconds, and when it took the lead for good (NaN: never by a mark).</summary>
        public double WinnerWorstDeficit, WinnerLeadFrom;
        public bool Hatched;
        public KaijuState Kaiju;
        /// <summary>When the egg hatched, and the winner's lead then (negative = behind).</summary>
        public double HatchAt, WinnerLeadAtHatch;
        /// <summary>The last stretch of the match looked at for a late push, and the seconds the loser won back in it.</summary>
        public double LateWindow, LoserWonBackLate;
        /// <summary>Biomass each team fed the egg (units); only when the counts are known.</summary>
        public bool FeedKnown;
        /// <summary>What is switched on in THIS match (EndStory.Read from its config): a tip or a praise line only names what is on.
        /// The hut (ore banked, hut levels, the Miner's banking job) is off in the demo (DemoRules.ApplySandbox).</summary>
        public bool HutOn;
        /// <summary>A side had the kaiju, and with this match's rules its seconds on the hill may have given nothing (KaijuHillRule): then the page speaks of
        /// points. Who scored more need not have held the hill longer.</summary>
        public bool InPoints;
        public int FedAzure, FedCrimson;
        /// <summary>The biggest swing inside SwingWindow seconds: from, to, size, and the team it went to.</summary>
        public bool HasSwing;
        public double SwingFrom, SwingTo, SwingSize;
        public TeamId SwingTeam;

        public bool Decided => Winner == MatchResult.Azure || Winner == MatchResult.Crimson;
        public TeamId WinTeam => Winner == MatchResult.Crimson ? TeamId.Crimson : TeamId.Azure;
        public TeamId LoseTeam => WinTeam == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
        public bool IWon => Decided && WinTeam == Mine;
        public double Of(TeamId t) => t == TeamId.Azure ? Azure : Crimson;
        public int FedOf(TeamId t) => t == TeamId.Azure ? FedAzure : FedCrimson;
        /// <summary>The margin the page shows: whole numbers, so it always agrees with the bar.</summary>
        public int Margin => Decided ? ResultsWords.Whole(Of(WinTeam)) - ResultsWords.Whole(Of(LoseTeam)) : 0;
    }

    /// <summary>
    /// The end page's story (pure): the reason, the praise lines, the tip and the class to try, each chosen by rule from
    /// EndFacts and the players' own counters. Nothing is said that the numbers do not show.
    /// </summary>
    public static class EndStory
    {
        // ---- the rules' numbers ----
        /// <summary>The match stopped this many seconds or more before its clock ran out.</summary>
        public const double EarlySlack = 2.0;
        /// <summary>The kaiju swung it: the winner was at most this far ahead when it hatched ...</summary>
        public const double KaijuCloseAtHatch = 10.0;
        /// <summary>... and gained at least this much after, and at least this share of the final margin.</summary>
        public const double KaijuGainLeast = 15.0, KaijuGainShare = 0.6;
        public const double ComebackLeast = MatchTimeline.ComebackSeconds;
        /// <summary>The late window: the last LateMost seconds, or LateShare of a shorter match.</summary>
        public const double LateMost = 90.0, LateShare = 0.3, LatePushLeast = 15.0;
        /// <summary>A margin under this many whole seconds is a whisker.</summary>
        public const int WhiskerUnder = 5;
        /// <summary>The winner held it at least this many times as long: far longer.</summary>
        public const double FarRatio = 2.0;
        public const double SwingWindow = 30.0, SwingLeast = 10.0;

        // ---- praise floors ----
        /// <summary>From here a fact is strong praise; under it (but true) it is still said, behind every strong fact.</summary>
        public const double HillLeast = 5.0, HealLeast = 20.0, DamageLeast = 50.0, LifeLeast = 60.0, NeverDownLeast = 60.0;
        /// <summary>The least a fact needs to be said at all: a whole second on the hill, a whole point healed or dealt, half a
        /// minute of one life. Under these it would read as nothing.</summary>
        public const double LifeSaid = 30.0;
        /// <summary>A fact under its strong floor loses this much of its weight.</summary>
        public const int SmallFact = 3;
        /// <summary>A job tip needs this much match: a player who had no time is not told off.</summary>
        public const double JobTipAfter = 120.0;
        public const int StayUpDeaths = 6;

        public static readonly string[] ClassNames = { "Warrior", "Farmer", "Miner", "Demolitionist", "Builder", "Healer" };
        public static string ClassName(ClassId c) => (int)c >= 0 && (int)c < ClassNames.Length ? ClassNames[(int)c] : "fighter";
        static string TeamName(TeamId t) => t == TeamId.Azure ? "Azure" : "Crimson";
        static string N(int v) => v.ToString(CultureInfo.InvariantCulture);
        static string Clock(double s) => MatchWords.Clock(s);

        // ================================================================ facts

        /// <summary>Does the page count points and not seconds (EndFacts.InPoints)? chose: whose the kaiju was when the egg hatched.</summary>
        public static bool InPoints(KaijuState chose, GameConfig cfg) => (chose == KaijuState.Azure || chose == KaijuState.Crimson) && Hud.KaijuHillRule.Counts(cfg);

        /// <summary>Reads the facts of a finished match. tl may be null (then nothing over time is known and nothing over time is said).</summary>
        public static EndFacts Read(MatchTimeline tl, MatchResult winner, TeamId mine, double azure, double crimson, double endTime,
            double matchSeconds, bool feedKnown, int fedAzure, int fedCrimson, GameConfig cfg = null)
        {
            var f = new EndFacts
            {
                Winner = winner, Mine = mine, Azure = azure, Crimson = crimson, EndTime = endTime, MatchSeconds = matchSeconds,
                Early = matchSeconds > 0 && endTime < matchSeconds - EarlySlack,
                FeedKnown = feedKnown, FedAzure = fedAzure, FedCrimson = fedCrimson,
                HutOn = cfg != null && cfg.Depth != null && cfg.Depth.Hut != null && DepthRules.On(cfg, cfg.Depth.Hut.On),
                WinnerLeadFrom = double.NaN, HatchAt = double.NaN,
            };
            if (tl == null) return f;
            f.LeadChanges = tl.LeadChanges;
            TeamId win = f.WinTeam;
            if (f.Decided)
            {
                f.WinnerWorstDeficit = tl.WorstDeficit[(int)win];
                f.WinnerLeadFrom = tl.FinalLeadOf(win, out _);
            }
            for (int i = 0; i < tl.MarkCount; i++)
            {
                TimelineMark m = tl.Marks[i];
                if (m.Kind != TimelineMarkKind.Hatch) continue;
                f.Hatched = true;
                f.Kaiju = (KaijuState)m.Code;
                f.InPoints = InPoints(f.Kaiju, cfg);
                f.HatchAt = m.Time;
                f.WinnerLeadAtHatch = win == TeamId.Azure ? m.Azure - m.Crimson : m.Crimson - m.Azure;
                break;
            }
            if (tl.Count == 0) return f;
            // the late push: the loser's seconds won back in the last stretch
            f.LateWindow = Math.Min(LateMost, LateShare * Math.Max(0, endTime));
            if (f.Decided && f.LateWindow > 0)
            {
                ValueAt(tl, endTime - f.LateWindow, out double az0, out double cr0);
                double then = win == TeamId.Azure ? az0 - cr0 : cr0 - az0, now = win == TeamId.Azure ? azure - crimson : crimson - azure;
                f.LoserWonBackLate = Math.Max(0, then - now);
            }
            // the biggest swing: the largest change of the gap inside SwingWindow
            double best = 0;
            for (int i = 0; i < tl.Count; i++)
            {
                double d0 = tl.Azure[i] - tl.Crimson[i];
                for (int j = i + 1; j < tl.Count && tl.T[j] - tl.T[i] <= SwingWindow + 1e-6; j++)
                {
                    double d = tl.Azure[j] - tl.Crimson[j] - d0;
                    if (Math.Abs(d) <= Math.Abs(best)) continue;
                    best = d;
                    f.SwingFrom = tl.T[i];
                    f.SwingTo = tl.T[j];
                }
            }
            f.HasSwing = Math.Abs(best) >= SwingLeast;
            f.SwingSize = Math.Abs(best);
            f.SwingTeam = best >= 0 ? TeamId.Azure : TeamId.Crimson;
            return f;
        }

        /// <summary>Both teams' hill seconds at time t: the last sample at or before it (the first sample before the first).</summary>
        public static void ValueAt(MatchTimeline tl, double t, out double azure, out double crimson)
        {
            azure = crimson = 0;
            if (tl == null || tl.Count == 0) return;
            int k = 0;
            for (int i = 0; i < tl.Count && tl.T[i] <= t + 1e-6; i++) k = i;
            azure = tl.Azure[k];
            crimson = tl.Crimson[k];
        }

        // ================================================================ the reason

        /// <summary>The main reason, first rule that holds.</summary>
        public static EndReason Reason(in EndFacts f)
        {
            // "nobody held it" only when nobody won: a match decided by less than a second is a whisker, not nobody's
            if (!f.Decided) return ResultsWords.Whole(f.Azure) == 0 && ResultsWords.Whole(f.Crimson) == 0 ? EndReason.NobodyHeld : EndReason.Draw;
            TeamId win = f.WinTeam, lose = f.LoseTeam;
            KaijuState winKaiju = win == TeamId.Azure ? KaijuState.Azure : KaijuState.Crimson;
            bool kaijuForWinner = f.Hatched && f.Kaiju == winKaiju;
            if (kaijuForWinner && f.FeedKnown && f.FedOf(lose) == 0 && f.FedOf(win) > 0) return EndReason.EggNeverFed;
            double gainAfterHatch = (f.Of(win) - f.Of(lose)) - f.WinnerLeadAtHatch;
            if (kaijuForWinner && f.WinnerLeadAtHatch <= KaijuCloseAtHatch && gainAfterHatch >= KaijuGainLeast &&
                gainAfterHatch >= KaijuGainShare * (f.Of(win) - f.Of(lose))) return EndReason.KaijuSwung;
            if (f.WinnerWorstDeficit >= ComebackLeast && !double.IsNaN(f.WinnerLeadFrom)) return EndReason.CameBack;
            if (f.LoserWonBackLate >= LatePushLeast && f.Margin >= 1) return EndReason.PushFellShort;
            if (f.Margin < WhiskerUnder) return EndReason.Whisker;
            int w = ResultsWords.Whole(f.Of(win)), l = ResultsWords.Whole(f.Of(lose));
            if (w >= FarRatio * l) return EndReason.FarLonger;
            return EndReason.HeldLonger;
        }

        /// <summary>The big line.</summary>
        public static string Big(EndReason r, in EndFacts f)
        {
            bool won = f.IWon;
            string winner = TeamName(f.WinTeam);
            switch (r)
            {
                case EndReason.NobodyHeld: return f.InPoints ? "Nobody scored." : "Nobody held the hill.";
                case EndReason.Draw: return "Tied at the end.";
                case EndReason.EggNeverFed: return won ? TeamName(f.LoseTeam) + " never fed the egg." : "Your team never fed the egg.";
                case EndReason.KaijuSwung: return won ? "Your kaiju swung it." : "Their kaiju swung it.";
                case EndReason.CameBack: return won ? "You came back and won." : winner + " came back to win.";
                case EndReason.PushFellShort: return won ? "You held off their late push." : "Your late push fell short.";
                case EndReason.Whisker: return won ? "Won by a whisker." : "Lost by a whisker.";
                case EndReason.FarLonger: return f.InPoints ? (won ? "You" : winner) + " scored far more points." : won ? "You held the hill far longer." : winner + " held the hill far longer.";
                default: return f.InPoints ? (won ? "You" : winner) + " scored more points." : won ? "You held the hill longer." : winner + " held the hill longer.";
            }
        }

        /// <summary>The small line: the numbers behind the big one, always with the final score.</summary>
        public static string Small(EndReason r, in EndFacts f)
        {
            bool close = ResultsWords.Close(f.Winner, f.Azure, f.Crimson);
            string score = f.Decided
                ? ResultsWords.Number(f.Of(f.WinTeam), close) + " to " + ResultsWords.Number(f.Of(f.LoseTeam), close) + (f.InPoints ? " points." : " on the hill.")
                : f.InPoints ? "Both teams scored " + ResultsWords.Number(f.Azure, false) + "." : "Both teams held it " + ResultsWords.Seconds(f.Azure) + ".";
            string unit = f.InPoints ? " points" : " seconds";
            if (!f.Decided && r != EndReason.NobodyHeld) return score;   // no side won: only the level score is true
            switch (r)
            {
                case EndReason.NobodyHeld:
                    return f.Early ? "It ended at " + Clock(f.EndTime) + ", before anyone scored." : "Stand on the hill to score.";
                case EndReason.Draw: return score;
                case EndReason.EggNeverFed:
                case EndReason.KaijuSwung:
                    return "The egg opened for " + TeamName(f.WinTeam) + " at " + Clock(f.HatchAt) + ". " + score;
                case EndReason.CameBack:
                    return (f.IWon ? "You were " : "You led by ") + N((int)Math.Round(f.WinnerWorstDeficit)) +
                           unit + (f.IWon ? " down. " : ". ") + score;
                case EndReason.PushFellShort:
                    return (f.IWon ? "They cut your lead by " : "You cut their lead by ") + N((int)Math.Round(f.LoserWonBackLate)) + unit + ". " + score;   // round 2: the words of the reach line (ReachLine.WinBackLine), the same goal (LatePushLeast)
                default:
                    return f.Early ? "It ended early, at " + Clock(f.EndTime) + ". " + score : score;
            }
        }

        // ================================================================ praise

        /// <summary>How much a fact means for a class (0 = never said for it).</summary>
        public static int Weight(ClassId c, EndPraise p)
        {
            switch (c)
            {
                case ClassId.Warrior:
                    if (p == EndPraise.MultiKO || p == EndPraise.KaijuKO) return 9;
                    if (p == EndPraise.KnockOuts) return 8;
                    if (p == EndPraise.NeverDown || p == EndPraise.Hill) return 6;
                    if (p == EndPraise.Damage || p == EndPraise.KaijuDamage) return 5;
                    break;
                case ClassId.Farmer:
                    if (p == EndPraise.Feeds) return 9;
                    if (p == EndPraise.Hill) return 6;
                    break;
                case ClassId.Miner:
                    if (p == EndPraise.HutLevels || p == EndPraise.WallsOpened) return 9;
                    if (p == EndPraise.Ore) return 8;
                    break;
                case ClassId.Builder:
                    if (p == EndPraise.Built) return 9;
                    if (p == EndPraise.Hill) return 6;
                    break;
                case ClassId.Healer:
                    if (p == EndPraise.Saves) return 9;
                    if (p == EndPraise.Heals) return 8;
                    if (p == EndPraise.NeverDown) return 5;
                    break;
                case ClassId.Demolitions:
                    if (p == EndPraise.Blown) return 9;
                    if (p == EndPraise.BlastHits) return 8;
                    if (p == EndPraise.KnockOuts) return 6;
                    break;
            }
            switch (p)
            {
                case EndPraise.MultiKO: case EndPraise.KaijuKO: return 8;
                case EndPraise.KnockOuts: case EndPraise.Hill: case EndPraise.Feeds: case EndPraise.Saves: return 5;
                case EndPraise.Heals: case EndPraise.Built: case EndPraise.Blown: case EndPraise.BlastHits: case EndPraise.HutLevels:
                case EndPraise.KaijuDamage: case EndPraise.NeverDown: case EndPraise.WallsOpened: return 4;
                case EndPraise.Ore: case EndPraise.LongestLife: case EndPraise.Damage: return 3;
                case EndPraise.SawItThrough: return 1;
                default: return 0;
            }
        }

        /// <summary>The number behind a fact for one player (0 = nothing to say). lifeKnown: the event record is whole, so
        /// the counters that only events give (longest life, kaiju damage) can be trusted.</summary>
        public static double Value(ActorStats s, EndPraise p, in EndFacts f, bool lifeKnown)
        {
            if (s == null) return 0;
            switch (p)
            {
                case EndPraise.MultiKO: return s.BestMulti >= 2 ? s.BestMulti : 0;
                case EndPraise.KnockOuts: return s.Kills;
                case EndPraise.Hill: return ResultsWords.Whole(s.HillSeconds);
                case EndPraise.Feeds: return s.Feeds;
                case EndPraise.Heals: return ResultsWords.Whole(s.HealingDone);
                case EndPraise.Saves: return s.Saves;
                case EndPraise.Built: return s.StructuresBuilt;
                case EndPraise.Blown: return s.StructuresBlown;
                case EndPraise.BlastHits: return s.MultiHits;
                case EndPraise.WallsOpened: return lifeKnown ? s.WallsOpened : 0;   // with events missed the number could be too small
                case EndPraise.Ore: return f.HutOn ? s.OreBanked : 0;
                case EndPraise.HutLevels: return f.HutOn ? s.HutLevelsFunded : 0;
                case EndPraise.KaijuKO: return s.KaijuKOs;
                case EndPraise.KaijuDamage: return lifeKnown ? ResultsWords.Whole(s.KaijuDamage) : 0;
                case EndPraise.NeverDown: return s.Deaths == 0 && f.EndTime >= NeverDownLeast ? 1 : 0;
                case EndPraise.LongestLife: return lifeKnown && s.Deaths > 0 && s.LongestLife >= LifeSaid ? Math.Floor(s.LongestLife) : 0;
                case EndPraise.Damage: return ResultsWords.Whole(s.Damage);
                case EndPraise.SawItThrough: return 1;
                default: return 0;
            }
        }

        /// <summary>True but under its strong floor: said only behind the strong facts.</summary>
        public static bool Small(ActorStats s, EndPraise p, in EndFacts f, bool lifeKnown)
        {
            double v = Value(s, p, f, lifeKnown);
            switch (p)
            {
                case EndPraise.Hill: return v < HillLeast;
                case EndPraise.Heals: return v < HealLeast;
                case EndPraise.Damage: return v < DamageLeast;
                case EndPraise.LongestLife: return v < LifeLeast;
                default: return false;
            }
        }

        /// <summary>More than every team mate (a team of one has no "most").</summary>
        public static bool TeamBest(ActorStats me, ActorStats[] all, int count, EndPraise p, in EndFacts f, bool lifeKnown)
        {
            if (me == null || all == null || p == EndPraise.NeverDown || p == EndPraise.SawItThrough || p == EndPraise.MultiKO) return false;
            double mine = Value(me, p, f, lifeKnown);
            if (mine <= 0) return false;
            int mates = 0;
            for (int i = 0; i < count && i < all.Length; i++)
            {
                ActorStats o = all[i];
                if (o == null || o == me || o.Team != me.Team) continue;
                mates++;
                if (Value(o, p, f, lifeKnown) >= mine) return false;
            }
            return mates > 0;
        }

        static readonly EndPraise[] Every =
        {
            EndPraise.MultiKO, EndPraise.KnockOuts, EndPraise.Hill, EndPraise.Feeds, EndPraise.Heals, EndPraise.Saves, EndPraise.Built,
            EndPraise.Blown, EndPraise.BlastHits, EndPraise.Ore, EndPraise.HutLevels, EndPraise.KaijuKO, EndPraise.KaijuDamage,
            EndPraise.NeverDown, EndPraise.LongestLife, EndPraise.Damage, EndPraise.SawItThrough, EndPraise.WallsOpened,
        };

        /// <summary>A fact that says less than one already picked.</summary>
        static bool Covered(EndPraise p, EndPraise[] picked, int n)
        {
            for (int i = 0; i < n; i++)
            {
                EndPraise q = picked[i];
                if ((p == EndPraise.KnockOuts && q == EndPraise.MultiKO) || (p == EndPraise.MultiKO && q == EndPraise.KnockOuts) ||
                    (p == EndPraise.Ore && q == EndPraise.HutLevels) || (p == EndPraise.HutLevels && q == EndPraise.Ore) ||
                    (p == EndPraise.KaijuDamage && q == EndPraise.KaijuKO) || (p == EndPraise.KaijuKO && q == EndPraise.KaijuDamage) ||
                    (p == EndPraise.LongestLife && q == EndPraise.NeverDown) || (p == EndPraise.NeverDown && q == EndPraise.LongestLife)) return true;
            }
            return false;
        }

        /// <summary>
        /// Up to picked.Length facts about this player, best first: weight for his class, plus 4 when he did it more than
        /// every team mate. Always at least one (SawItThrough is true of anyone who got here). Returns how many.
        /// </summary>
        public static int Praise(ActorStats me, ActorStats[] all, int count, in EndFacts f, bool lifeKnown, EndPraise[] picked)
        {
            if (picked == null || picked.Length == 0) return 0;
            int n = 0;
            while (n < picked.Length)
            {
                EndPraise best = EndPraise.None;
                int bestScore = 0;
                foreach (EndPraise p in Every)
                {
                    if (Array.IndexOf(picked, p, 0, n) >= 0 || Covered(p, picked, n)) continue;
                    // the fallback is true of anyone who got here: it comes last, and stands as the second line only when nothing else is true
                    if (Value(me, p, f, lifeKnown) <= 0) continue;
                    int w = Weight(me != null ? me.Cls : ClassId.Warrior, p);
                    if (w <= 0) continue;
                    int score = w + (TeamBest(me, all, count, p, f, lifeKnown) ? 4 : 0) - (Small(me, p, f, lifeKnown) ? SmallFact : 0);
                    if (score < 1) score = 1;
                    if (score > bestScore) { bestScore = score; best = p; }
                }
                if (best == EndPraise.None) break;
                picked[n++] = best;
            }
            return n;
        }

        /// <summary>The fact as praise, in one short sentence.</summary>
        public static string Line(EndPraise p, ActorStats me, ActorStats[] all, int count, in EndFacts f, bool lifeKnown)
        {
            if (me == null) return null;
            int v = (int)Math.Round(Value(me, p, f, lifeKnown));
            string most = TeamBest(me, all, count, p, f, lifeKnown) ? ", best on your team." : ".";
            switch (p)
            {
                case EndPraise.MultiKO: return v == 2 ? "A double knock-out!" : v == 3 ? "A triple knock-out!" : N(v) + " knock-outs in a row!";
                case EndPraise.KnockOuts: return (v == 1 ? "You knocked out a fighter" : "You knocked out " + N(v) + " fighters") + most;
                case EndPraise.Hill: return "You held the hill for " + (v == 1 ? "1 second" : N(v) + " seconds") + most;
                case EndPraise.Feeds: return (v == 1 ? "You fed the egg once" : "You fed the egg " + N(v) + " times") + most;
                case EndPraise.Heals: return "You healed " + N(v) + " health" + most;
                case EndPraise.Saves: return v == 1 ? "You saved a teammate who was nearly knocked out." : "You saved " + N(v) + " teammates who were nearly knocked out.";
                case EndPraise.Built: return (v == 1 ? "You built 1 thing for your team" : "You built " + N(v) + " things for your team") + most;
                case EndPraise.Blown: return (v == 1 ? "You blew up one of their builds" : "You blew up " + N(v) + " of their builds") + most;
                case EndPraise.WallsOpened: return (v == 1 ? "You opened 1 wall" : "You opened " + N(v) + " walls") + most;
                case EndPraise.BlastHits: return v == 1 ? "One blast caught two fighters or more." : N(v) + " blasts caught two fighters or more.";
                case EndPraise.Ore: return "You banked " + N(v) + " ore at the hut" + most;
                case EndPraise.HutLevels: return v == 1 ? "Your ore paid for a hut level." : "Your ore paid for " + N(v) + " hut levels.";
                case EndPraise.KaijuKO: return v == 1 ? "You knocked out the kaiju!" : "You knocked out the kaiju " + N(v) + " times!";
                case EndPraise.KaijuDamage: return "You hit the kaiju for " + N(v) + " damage" + most;
                case EndPraise.NeverDown: return "You were never knocked out.";
                case EndPraise.LongestLife:
                    return v >= 120 ? "You stayed up " + N(v / 60) + " minutes in one go." : "You stayed up " + N(v) + " seconds in one go.";
                case EndPraise.Damage: return "You dealt " + N(v) + " damage" + most;
                case EndPraise.SawItThrough: return f.Early ? "You gave the " + ClassName(me.Cls) + " a go." : "You played it out to the last second.";
                default: return null;
            }
        }

        // ================================================================ the tip and the class to try

        /// <summary>The one tip, first rule that holds: his own job undone, then what lost it, then his own numbers, then a class to try.</summary>
        public static EndTip Tip(EndReason r, in EndFacts f, ActorStats me, bool hasClassToTry)
        {
            if (me != null && f.EndTime >= JobTipAfter)
            {
                switch (me.Cls)
                {
                    case ClassId.Farmer: if (me.Feeds == 0 && me.Biomass == 0) return EndTip.JobFarmer; break;
                    case ClassId.Healer: if (ResultsWords.Whole(me.HealingDone) == 0) return EndTip.JobHealer; break;
                    case ClassId.Builder: if (me.StructuresBuilt == 0) return EndTip.JobBuilder; break;
                    // this tip speaks of banking ore, which needs the hut; where it is off (the demo) none is given. The cracked walls he
                    // opened are counted (ActorStats.WallsOpened), but both sides may have taken them all: no fault of his
                    case ClassId.Miner: if (f.HutOn && me.OreBanked == 0) return EndTip.JobMiner; break;
                    case ClassId.Demolitions: if (me.StructuresBlown == 0 && me.Kills == 0) return EndTip.JobDemolitions; break;
                    case ClassId.Warrior: if (me.Kills == 0) return EndTip.JobWarrior; break;
                }
            }
            bool lost = f.Decided && !f.IWon;
            switch (r)
            {
                case EndReason.NobodyHeld: return EndTip.StandInCircle;
                case EndReason.Draw: return EndTip.EverySecond;
                case EndReason.EggNeverFed:
                case EndReason.KaijuSwung: if (lost) return EndTip.FeedEarly; break;
                case EndReason.CameBack: if (lost) return EndTip.HoldWhenAhead; break;
                case EndReason.PushFellShort: if (lost) return EndTip.PushEarlier; break;
                case EndReason.Whisker: if (lost) return EndTip.EverySecond; break;
            }
            if (me != null && me.Deaths >= StayUpDeaths) return EndTip.StayUp;
            if (lost) return EndTip.StandInCircle;
            return hasClassToTry ? EndTip.TryClass : EndTip.None;
        }

        /// <summary>The tip in words, or null for none. Short: it is one line at TV size.</summary>
        public static string TipLine(EndTip t, ClassId tryClass, bool inPoints = false)
        {
            string s;
            switch (t)
            {
                case EndTip.JobFarmer: s = "carry biomass to the egg."; break;
                case EndTip.JobHealer: s = "stay by teammates and heal them."; break;
                case EndTip.JobBuilder: s = "build a wall to guard the hill."; break;
                case EndTip.JobMiner: s = "dig ore and bank it at the hut."; break;
                case EndTip.JobDemolitions: s = "blow up their walls."; break;
                case EndTip.JobWarrior: s = "get in close and swing first."; break;
                case EndTip.StandInCircle: s = "stand on the hill to score."; break;
                case EndTip.FeedEarly: s = "feed the egg early to win the kaiju."; break;
                case EndTip.HoldWhenAhead: s = "stay on the hill when you lead."; break;
                case EndTip.PushEarlier: s = "push for the hill sooner."; break;
                case EndTip.EverySecond: s = inPoints ? "every point counts." : "every second on the hill counts."; break;
                case EndTip.StayUp: s = "back off when your health is low."; break;
                case EndTip.TryClass: s = "try the " + ClassName(tryClass) + "."; break;
                default: return null;
            }
            return "Next time: " + s;
        }

        /// <summary>Classes played this session, one bit each (view side; the nudge only).</summary>
        public static int Tried { get; private set; }

        public static void Remember(ClassId c) => Tried |= 1 << (int)c;

        public static void ForgetTried() => Tried = 0;

        /// <summary>The first class in the pick order that has not been played this session and is not this one; false when none is left.</summary>
        public static bool Untried(int tried, ClassId current, out ClassId next)
        {
            foreach (ClassId c in StarterPick.Order)
            {
                if (c == current || (tried & (1 << (int)c)) != 0) continue;
                next = c;
                return true;
            }
            next = current;
            return false;
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Tried = 0;
    }
}
