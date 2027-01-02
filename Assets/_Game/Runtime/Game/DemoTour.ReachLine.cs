using System.Collections;
using CriticalMass.Runtime.Hud;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart reach-line: the last stretch of a match, staged by setting the clock and the hill seconds (as
    /// DemoTour.Pages and DemoTour.KaijuSide do), with everybody frozen so nobody scores by himself. First match: 85 s left and the
    /// player's side 38 ahead (catchable), then behind by 38, then level, then 100 ahead (out of reach: MATCH POINT with the switch on,
    /// the leader's calm line). Second match: the player's side 150 behind from before the late window, so the small win shows, in
    /// progress, and done (its beat). Third: the kaiju knocked down with 100 s left (down for less than the match: today's words) and
    /// then with 30 s left while it is still down (the honest card); last, 27 s left and 5 ahead (today MATCH POINT, with the switch
    /// none). Without and with -reachLine the names are the same:
    /// compare-films.py reach-line reach-line-on.
    /// </summary>
    public sealed partial class DemoTour
    {
        IEnumerator ReachLineStops()
        {
            if (!InSandbox()) { Miss("reach-close", "no match to film it in"); yield break; }
            yield return Press("roster.freeze", "FROZEN");
            TeamId mine = Me.Team;
            yield return BeginClip("reach-line");
            yield return Reach("reach-close-ahead", mine, 85, 238, 200);
            yield return Reach("reach-close-behind", mine, 83, 200, 238);
            yield return Reach("reach-level", mine, 81, 200, 200);
            yield return Reach("reach-out-match-point", mine, 79, 300, 200, 0.6);
            yield return Until(() => false, 2.5);
            yield return Shoot("reach-out-leader", () => !ReachLine.On || ReachLine.Words.Length > 0, "no line");
            Scene(!ReachLine.On || ReachLine.Words.Length > 0, "reach-out-leader: no line with the switch on");
            EndClip();

            yield return FreshMatch();
            if (!InSandbox()) { Miss("small-win-shown", "no second match"); yield break; }
            yield return Press("roster.freeze", "FROZEN");
            mine = Me.Team;
            yield return BeginClip("small-win");
            // before the window opens, so the match's timeline holds the gap the results page will measure from
            yield return Reach("small-win-shown", mine, 92, 100, 250, 3.5);
            Add(mine, 6);
            yield return Until(() => false, 1.2);
            yield return Shoot("small-win-progress", () => !ReachLine.On || ReachLine.Words.Length > 0, "no line");
            Add(mine, 10);
            yield return Until(() => false, 0.25);
            yield return Shoot("small-win-done", () => !ReachLine.On || ReachLine.Words.Length > 0, "no line");
            yield return Until(() => false, 1.5);
            EndClip();

            yield return FreshMatch();
            if (!InSandbox()) { Miss("card-down-less", "no third match"); yield break; }
            TeamId theirs = mine == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
            yield return ReadyEgg(theirs);
            if (DemoHooks.CorruptionOpen(World)) yield return Press("kaiju.hatch", "HATCH NOW");
            yield return Until(() => World.Match.Hatched, 5);
            yield return Until(() => false, 9);   // he is out, and awake
            Kaiju k = World.Kaiju;
            StandAt(0, k.X + 4.5, k.Z + 4.5);
            yield return BeginClip("card-down");
            World.Match.Time = World.Config.MatchSeconds - 100;
            Kaiju.DamageKaiju(World, 0, k.MaxHp * 10);
            yield return Until(() => false, 2);
            yield return Shoot("card-down-less", () => k.KoIn > 0 && k.KoIn < World.Config.MatchSeconds - World.Match.Time, "it is up, or down past the whistle");
            Scene(k.KoIn > 0, "card-down-less: the kaiju did not go down");
            World.Match.Time = World.Config.MatchSeconds - 30;
            yield return Until(() => false, 2);
            yield return Shoot("card-down-past-whistle", () => k.KoIn > World.Config.MatchSeconds - World.Match.Time, "it gets up before the whistle");
            EndClip();
            // 27 s left and 5 ahead: today MATCH POINT; with the switch it is catchable, so no MATCH POINT
            yield return BeginClip("match-point-close");
            yield return Reach("match-point-close", mine, 27, 105, 100, 0.8);
            yield return Until(() => false, 1.5);
            EndClip();
            yield return Press("roster.freeze", "MOVING");
        }

        /// <summary>The clock at left seconds and the player's side and the other at these hill seconds; a picture after a moment.</summary>
        IEnumerator Reach(string name, TeamId mine, double left, double ours, double others, double wait = 1.5)
        {
            if (!Playing) { Miss(name, "the match is over"); yield break; }
            World.Match.Time = World.Config.MatchSeconds - left;
            World.Match.HillSeconds.Azure = mine == TeamId.Azure ? ours : others;
            World.Match.HillSeconds.Crimson = mine == TeamId.Azure ? others : ours;
            yield return Until(() => false, wait);
            yield return Shoot(name, () => !ReachLine.On || ReachLine.Words.Length > 0 || !ReachLine.InWindow(World), "no line");
        }

        /// <summary>The player's side wins back seconds of the gap (the film's stand-in for holding the hill while nobody moves).</summary>
        void Add(TeamId mine, double seconds)
        {
            if (mine == TeamId.Azure) World.Match.HillSeconds.Azure += seconds;
            else World.Match.HillSeconds.Crimson += seconds;
        }
    }
}
