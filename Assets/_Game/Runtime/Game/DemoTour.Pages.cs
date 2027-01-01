using System;
using System.Collections;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Menus;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// The end of the -wholeMatch film: a second match his team is sure to win, the results page of it until the fighter has turned all the
    /// way round, and then the same page for each class, won and lost.
    /// </summary>
    public sealed partial class DemoTour
    {
        /// <summary>The longest the page of a win is filmed: his entrance and one round are 12 to 14 s.</summary>
        const int RoundMostSeconds = 20;

        /// <summary>The match PLAY AGAIN started. CLEAR THE MATCH BOTS, the demo's own button, leaves nobody else on the field, and he goes and
        /// stands on the hill: only Azure scores. The clock runs out by itself.</summary>
        IEnumerator SecondMatch()
        {
            if (!Playing) { Miss("results-of-a-win", "there was no second match to win"); yield break; }
            double end = World.Config.MatchSeconds;
            HillDef hill = World.Map.Hill;
            yield return Press("roster.others", "CLEAR");
            yield return Up();
            yield return Become(ClassId.Warrior);
            bool near() => end - World.Match.Time <= 8;
            bool there()
            {
                double dx = World.X[0] - hill.X, dz = World.Z[0] - hill.Z;
                return Me.Alive && dx * dx + dz * dz < hill.R * hill.R * 0.64;
            }
            while (Playing && !near())
            {
                yield return Up();
                if (Playing && !there()) yield return Go(TourRoute.Around(World, hill.X, hill.Z, 0, hill.R * 0.6), Math.Max(1, Math.Min(60, end - World.Match.Time - 8)));
                yield return Until(() => near() || !there(), end, true);
                yield return null;
            }
            if (!Playing) { Miss("results-of-a-win", "the second match was over before its last seconds"); yield break; }
            yield return BeginClip("second-match-end");
            yield return Until(() => false, 20);
            yield return WaitFor(PageUp, 15f);
            World w = World;
            if (w != null) Debug.Log($"{LogTag} second match: {w.Match.Winner}; Azure {F(w.Match.HillSeconds.Azure)} s, Crimson {F(w.Match.HillSeconds.Crimson)} s, the match's bots {(DemoHooks.OtherBotsCleared(w) ? "away" : "STILL THERE")}");
            yield return FilmPage("results-of-a-win", PageUp(), true);
            yield return EveryPage();
        }

        static bool PageUp() => GameFlow.State == FlowState.Results && D.Results.IsVisible;

        /// <summary>The page at the game's own speed, in the same film as the last seconds and the whistle: twelve seconds, and after a win until
        /// he has been all the way round and faces us again. Then the frame times and a still.</summary>
        IEnumerator FilmPage(string picture, bool up, bool mustWin = false)
        {
            ResultStage stage = D != null && D.Results != null ? D.Results.Stage : null;
            bool won = up && World != null && ResultStage.Won(World.Match.Winner, Me.Team), away = false, round = false;
            for (int f = 0; f < (won ? RoundMostSeconds : PageSeconds) * FilmFps && !(round && f >= PageSeconds * FilmFps); f++)
            {
                yield return null;
                if (!won) continue;
                away |= stage.Yaw < -180f;
                round |= away && stage.Yaw > -1f;
            }
            EndClip();
            string figure = stage != null ? stage.State.ToString() : "no page";
            string words = $"figure {figure}, {(World != null ? Me.Cls + ", " + World.Match.Winner : "no match")}{(won ? round ? ", he turned all the way round" : ", he did NOT turn all the way round" : "")}";
            Debug.Log($"{LogTag} {picture}: {words}; {PageTimes.Words()}");
            yield return Shoot(picture, () => up && (!mustWin || won) && (!won || round), up ? words : "no results screen came");
        }

        /// <summary>The numbers of a staged page add up: the loser held the hill for six tenths of the winner's time, and every fighter for a
        /// share of his own team's, never for more than all of it. Whole seconds, as the page shows them.</summary>
        public static void StagePage(World w, bool azureWon, double more)
        {
            more = Math.Round(more);
            double less = Math.Round(more * 0.6);
            w.Match.HillSeconds.Azure = azureWon ? more : less;
            w.Match.HillSeconds.Crimson = azureWon ? less : more;
            var share = new[] { 0.3, 0.25, 0.2, 0.15, 0.1 };
            var at = new int[2];
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                int k = at[(int)a.Team & 1]++;
                a.HillSeconds = k < share.Length ? Math.Floor(w.Match.HillSeconds[a.Team] * share[k]) : 0;
            }
        }

        /// <summary>The page once for each class, won and lost. The match is over and only pictures follow, so the film changes his class and
        /// the score in it and opens the page the way the whistle does.</summary>
        IEnumerator EveryPage()
        {
            if (!PageUp()) { Miss("every-page", "there was no results page"); yield break; }
            MatchState m = World.Match;
            double more = Math.Max(m.HillSeconds.Azure, m.HillSeconds.Crimson);
            foreach (bool won in new[] { true, false })
                foreach (ClassId c in ClassIds.All)
                {
                    string name = "page-" + Name(c) + (won ? "-won" : "-lost");
                    bool azure = won == (Me.Team == TeamId.Azure);
                    Me.Cls = c;
                    StagePage(World, azure, more);
                    m.Winner = azure ? MatchResult.Azure : MatchResult.Crimson;
                    ResultStage stage = D.Results.Stage;
                    stage.Release();
                    ResultStage.Prepare(c, m.Winner);   // his files first: the page waits a second and a half for them, then shows a painting
                    yield return WaitFor(() => !ResultFigure.Loading, 15f);
                    D.ShowResults();
                    bool shown() => PageUp() && stage.State == ResultStage.Showing.Live && D.Results.Summary.Winner == m.Winner && D.Results.Stats.Actors[0].Cls == c;
                    yield return WaitFor(() => stage.State == ResultStage.Showing.Still || stage.State == ResultStage.Showing.Live && stage.Seconds > 1.0, 10f);
                    if (won) yield return Shoot(name + "-cheer", shown, "figure " + stage.State);
                    string stands = won ? ResultStage.VictoryLoop : ResultStage.DefeatLoop;
                    yield return WaitFor(() => stage.State != ResultStage.Showing.Live || stage.Clip == stands, 12f);
                    yield return Shoot(name, () => shown() && stage.Clip == stands, $"figure {stage.State}, clip {stage.Clip}");
                }
        }
    }
}
