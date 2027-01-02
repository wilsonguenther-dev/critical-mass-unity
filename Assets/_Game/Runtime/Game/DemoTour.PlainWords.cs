using System;
using System.Collections;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View;
using CriticalMass.Sim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// Three choices for the owners, each from above, at the normal and at TV size, without and with its switch, the same names:
    /// -tourPart my-number (-yourNumber): the score box for a player of either side;
    /// -tourPart hill-free (-hillFree): a friend holds the hill with him: nothing to do, the egg is behind, food comes to the egg, he walks away, the friend leaves;
    /// -tourPart guard-nest (-guardNest): an enemy brings food to the egg he stands at; and, in both films, what a Farmer reads when he has fed it for the first time.
    /// The film puts people and food in place and keeps the computer players still; the words and the mark are the match's own.
    /// </summary>
    public sealed partial class DemoTour
    {
        static string GoalNow { get { var v = FindAnyObjectByType<DemoHudView>(); return v != null ? v.LineWords : null; } }
        static bool LineEnds(string end) => GoalNow is string l && l.EndsWith(end, StringComparison.Ordinal);

        /// <summary>The match the demo plays, on this side, from above, nobody moves by himself.</summary>
        IEnumerator StillMatch(TeamId team, ClassId cls)
        {
            SimDriverBehaviour was = Driver;
            MatchSetupChoice c = PlayNow.SandboxChoice();
            (c.Team, c.Class) = (team, cls);
            GameFlow.BeginMatchWithSeed(c, 7, true);
            bool up() => Driver != null && Driver != was && World != null && GameFlow.State == FlowState.Match && !LoadingScreen.IsOpen && !WorldView.Building && World.Match.Time > 1;
            yield return WaitFor(up, 120f);
            _arrived = up();
            if (!_arrived) yield break;
            Follow(Driver);
            GroundView.ViewOverride = CameraView.TopDown;
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            TvSize.Override = false;
        }

        /// <summary>Runs the clock while place puts everybody where the film wants him.</summary>
        IEnumerator Placed(Action place, Func<bool> until, double seconds)
        {
            int end = World.Tick + (int)Math.Ceiling(seconds * World.Config.SimHz);
            while (Playing && World.Tick < end && !until()) { place(); yield return Frames(2); }
            place();
        }

        IEnumerator BothSizes(string name, Action place, Func<bool> ok, Func<string> why)
        {
            yield return Shoot(name, ok, why());
            TvSize.Override = true;
            yield return Placed(place, () => false, 0.4);
            yield return Shoot(name + "-tv", ok, why());
            TvSize.Override = false;
        }

        static int Fighter(TeamId side, int nth)
        {
            for (int i = 0; i < World.ActorCount; i++)
                if (i != LocalSeat.Actor && World.Actors[i].Team == side && World.Actors[i].Alive && !DemoHooks.Benched(World, i) && nth-- == 0) return i;
            return -1;
        }

        static TeamId Other(TeamId t) => t == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;

        IEnumerator MyNumberStops()
        {
            CameraView? view = GroundView.ViewOverride;
            try
            {
                foreach (TeamId team in new[] { TeamId.Azure, TeamId.Crimson })
                {
                    string name = "number-" + Side(team);
                    yield return StillMatch(team, ClassId.Warrior);
                    if (!_arrived) { Miss(name, "no match began"); yield break; }
                    void Stand() => StandAt(0, World.Map.Hill.X, World.Map.Hill.Z);
                    double score() => World.Match.HillSeconds[team];
                    yield return Placed(Stand, () => score() >= 12 && World.Match.Time > MatchScreenTwo.QuietSeconds + 2, 60);
                    yield return BothSizes(name, Stand, () => score() > 0, () => "his side has no point yet");
                }
            }
            finally { TvSize.Override = null; GroundView.ViewOverride = view; }
        }

        IEnumerator HillFreeStops()
        {
            CameraView? view = GroundView.ViewOverride;
            try
            {
                yield return StillMatch(TeamId.Azure, ClassId.Warrior);
                if (!_arrived) { Miss("free", "no match began"); yield break; }
                TeamId mine = Me.Team, theirs = Other(mine);
                int friend = Fighter(mine, 0), scout = Fighter(mine, 1), foe = Fighter(theirs, 0);
                if (friend < 0 || scout < 0 || foe < 0) { Miss("free", "too few fighters"); yield break; }
                HillDef hill = World.Map.Hill;
                ShrineDef egg = World.Map.Shrine;
                double me = 0, his = 2.2;
                bool comes = false;
                void Stand()
                {
                    for (int i = 1; i < World.ActorCount; i++)
                    {
                        if (!World.Actors[i].Alive || DemoHooks.Benched(World, i)) continue;
                        TeamId t = World.Actors[i].Team;
                        if (i != friend && i != scout && i != foe) StandAt(i, World.Map.Pads[(int)t].X + i % 4, World.Map.Pads[(int)t].Z);
                    }
                    StandAt(0, hill.X - 1 - me, hill.Z);
                    StandAt(friend, hill.X + his, hill.Z + 1);
                    StandAt(scout, egg.X + 5, egg.Z + 4);
                    StandAt(foe, egg.X + (comes ? 9 : 40), egg.Z);
                    World.Actors[foe].Carry = comes ? CarryKind.Biomass : CarryKind.None;
                    World.Actors[foe].CarryAmount = comes ? 4 : 0;
                }
                IEnumerator Say(string name, string end, double wait)
                {
                    yield return Placed(Stand, () => LineEnds(end), HillFree.On ? wait : 4);
                    yield return BothSizes(name, Stand, () => !HillFree.On || LineEnds(end), () => "the line says: " + GoalNow);
                }
                yield return Placed(Stand, () => World.Match.Time > 62, 62);   // what is said once in a match has been said
                yield return Say("free-go", "You are free to leave it", 20);
                Meal(theirs, 3);
                yield return Say("free-egg-behind", "Feed the egg", 20);
                me = 12;
                yield return Say("free-he-goes", "Feed the egg", 5);
                me = 0;
                Meal(mine, 4);
                comes = true;
                yield return Say("free-food-comes", "Stop them feeding the egg", 20);
                comes = false;
                his = 25;
                yield return Placed(Stand, () => GoalNow == DemoHudWords.OnTheHill, 8);
                yield return Shoot("free-alone", () => GoalNow == DemoHudWords.OnTheHill, "the line says: " + GoalNow);
            }
            finally { TvSize.Override = null; GroundView.ViewOverride = view; }
        }

        IEnumerator GuardNestStops()
        {
            CameraView? view = GroundView.ViewOverride;
            try
            {
                DemoGuide.NewPlayer();
                yield return StillMatch(TeamId.Azure, ClassId.Farmer);
                if (!_arrived) { Miss("nest", "no match began"); yield break; }
                TeamId theirs = Other(Me.Team);
                int foe = Fighter(theirs, 0);
                if (foe < 0) { Miss("nest", "no enemy"); yield break; }
                ShrineDef egg = World.Map.Shrine;
                double far = 40;
                bool food = false;
                void Stand()
                {
                    for (int i = 1; i < World.ActorCount; i++)
                    {
                        if (!World.Actors[i].Alive || DemoHooks.Benched(World, i) || i == foe) continue;
                        TeamId t = World.Actors[i].Team;
                        StandAt(i, World.Map.Pads[(int)t].X + i % 4, World.Map.Pads[(int)t].Z);
                    }
                    StandAt(0, egg.X - 1, egg.Z + 2.8);
                    StandAt(foe, egg.X + far, egg.Z + 1);
                    World.Actors[foe].Carry = food ? CarryKind.Biomass : CarryKind.None;
                    World.Actors[foe].CarryAmount = food ? 6 : 0;
                }
                yield return Placed(Stand, () => World.Match.Time > 20, 20);
                Me.Carry = CarryKind.Biomass;
                Me.CarryAmount = 3;
                Hold(Key.E, true);
                yield return Placed(Stand, () => Me.CarryAmount == 0, 3);
                Hold(Key.E, false);
                yield return Placed(Stand, () => GoalNow == FirstLines.YouFed, 20);
                yield return BothSizes("nest-first-fed", Stand, () => GoalNow == FirstLines.YouFed, () => "the line says: " + GoalNow);
                yield return Placed(Stand, () => GoalNow != FirstLines.YouFed, 8);

                food = true;
                yield return BeginClip("nest-comes");
                int from = World.Tick;
                double since() => (World.Tick - from) / (double)World.Config.SimHz;
                void Walk() { far = Math.Max(4, 17 - 3 * since()); Stand(); }
                yield return Placed(Walk, () => far <= 9, 8);
                yield return Shoot("nest-comes", () => !GuardNest.On || (GuardNest.Marked == foe && GoalNow == GuardNest.Line(theirs)), "marked " + GuardNest.Marked + ", the line says: " + GoalNow);
                yield return Placed(Walk, () => since() > 5, 8);
                EndClip();
                yield return BothSizes("nest-at-the-egg", Stand, () => !GuardNest.On || GuardNest.Marked == foe, () => "marked " + GuardNest.Marked);
                food = false;
                yield return Placed(Stand, () => false, 0.5);
                yield return Shoot("nest-no-food", () => GuardNest.Marked < 0, "he is marked without food");
            }
            finally { Hold(Key.E, false); TvSize.Override = null; GroundView.ViewOverride = view; }
        }
    }
}
