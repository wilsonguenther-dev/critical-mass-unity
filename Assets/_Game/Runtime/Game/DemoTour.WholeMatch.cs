using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menus;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -wholeMatch (player build, automation only): presses PLAY and plays that one match to the whistle, the results and PLAY
    /// AGAIN, with the tour's own keyboard and mouse, then lets the next match run out by itself for a results page of a loss. Nothing sets the match's state: no demo board, no commands. Every moment in
    /// <see cref="Moments"/> ends as REACHED or NOT REACHED in the log.
    /// <list type="bullet">
    /// <item>tour-NN-moment/fNNN.jpg (15 a second) and sound.wav: one film of each moment, at the game's own speed.</item>
    /// <item>match-frames.csv: every frame of the match, its real milliseconds (without the film's own work), the match clock, the
    /// clock's speed and the moment being filmed. frames-whole-match.csv: the same match in the frame recorder's columns.</item>
    /// </list>
    /// Between moments the match clock runs <c>-fastClock N</c> times faster (default 4, 1 = never); the rules and the ticks are
    /// the same, more of them run each frame. Each change is logged. Sound: the run is muted like every automated run unless
    /// <c>-soundVolume 1</c> is given; the mix goes to the films, not to the speakers.
    /// </summary>
    public sealed partial class DemoTour
    {
        public const string WholeFlag = "-wholematch", FastFlag = "-fastclock";
        const float WholeRunLimit = 2700f;
        const int ClipFrames = 40 * FilmFps;
        /// <summary>The results page is filmed this long: long enough for the turning figure to come and go round.</summary>
        const int PageSeconds = 12;

        /// <summary>Everything the film has to show, in the order it is tried.</summary>
        public static readonly string[] Moments =
        {
            "pillar-ramp", "pillar-climbed", "gather-by-hand", "throw", "feed-egg", "carry-crystal", "feed-crystal", "hill-score",
            "egg-hatches-by-itself", "bridge-dug", "bridge-refilled", "pillar-wall", "knocked-out", "back-in-the-fight",
            "last-seconds", "results", "play-again",
        };

        readonly HashSet<string> _told = new HashSet<string>();
        readonly Dictionary<string, string> _why = new Dictionary<string, string>();
        readonly Dictionary<SimEventType, int> _mine = new Dictionary<SimEventType, int>();
        readonly TourRoute _route = new TourRoute();
        SimDriverBehaviour _match;
        bool _arrived, _wantFast;
        double _normal = 1, _refused;
        int _fast = 4, _eventHead, _matchNumber;

        IEnumerator WholeMatch()
        {
            yield return Shoot("match-start", InSandbox, "PLAY did not lead to a sandbox match");
            if (InSandbox())
            {
                Follow(Driver);
                FrameRecorder.Begin();
                Debug.Log($"{LogTag} whole match: the rules say {Clock(World.Config.MatchSeconds)}, the egg at {Clock(World.Config.HatchSeconds)}; " +
                          $"{World.ActorCount} fighters, seed {(Driver.Request != null ? Driver.Request.Seed : 0)}, clock x{F(_normal)}, up to x{_fast} between moments");
                yield return Clip("match-start", 3f);
                yield return Ramp();
                yield return Try("gather-by-hand", GatherAndThrow, 3);
                yield return Try("throw", GatherAndThrow, 2);
                yield return Try("feed-egg", FeedEgg, 3);
                yield return Try("carry-crystal", CarryCrystal, 3);
                yield return Try("feed-crystal", FeedCrystal, 2);
                yield return Try("hill-score", HillScore, 4);
                yield return OwnTimerHatch();
                yield return Try("gather-by-hand", GatherAndThrow, 3);   // these do not need the egg: once more if they were missed
                yield return Try("throw", GatherAndThrow, 2);
                yield return Try("hill-score", HillScore, 4);
                yield return Try("bridge-refilled", Bridge, 4);
                yield return Try("pillar-wall", Wall, 5);
                yield return Try("knocked-out", KnockedOut, 4);
                yield return LastSeconds();
                Debug.Log($"{LogTag} whole match timing: " + FrameRecorder.End(Path.Combine(GamePaths.DataDir, "frames-whole-match.csv")));
                yield return ResultsPart();
                yield return Again();
                yield return SecondMatch();
            }
        }

        /// <summary>Whatever ended the run: every moment has its line in the log and the files are closed.</summary>
        void CloseWholeMatch()
        {
            foreach (string m in Moments)
                if (!_told.Contains(m)) Tell(m, false, _why.TryGetValue(m, out string why) ? why : "its turn never came");
            StopRecorder();
        }

        // ---------------------------------------------------------------- the moments

        IEnumerator Ramp()
        {
            int k = TourRoute.Pillar(World, 0);
            if (k < 0) { Why("pillar-ramp", "no pillar stands"); yield break; }
            yield return Go(TourRoute.PillarStand(World, k, Topple.Ramp), 40);
            if (!_arrived) { Why("pillar-ramp", "he did not get to the pillar"); yield break; }
            yield return BeginClip("pillar-ramp");
            yield return Smash(k);
            bool ramp = World.Topple.Fallen[k] == Topple.Ramp && TourRoute.Strip(World, k, Topple.Ramp, Cell.Bridge) > 0;
            Tell("pillar-ramp", ramp, PillarWhy(k));
            if (ramp)
            {
                yield return Go(TourRoute.RampEnd(World, k), 15);
                Tell("pillar-climbed", _arrived, "he did not get to the far end of the ramp");
                yield return Until(() => false, 1);
            }
            else Why("pillar-climbed", "there was no ramp");
            EndClip();
        }

        IEnumerator Wall()
        {
            int k = TourRoute.Pillar(World, 0);
            if (k < 0) { Why("pillar-wall", "no pillar was left standing"); yield break; }
            yield return Go(TourRoute.PillarStand(World, k, Topple.Block), 90);
            if (!_arrived) { Why("pillar-wall", "he did not get to the pillar"); yield break; }
            yield return BeginClip("pillar-wall");
            yield return Smash(k);
            bool wall = World.Topple.Fallen[k] == Topple.Block && TourRoute.Strip(World, k, Topple.Block, Cell.Wall) > 0;
            if (wall) Tell("pillar-wall", true, "");
            else Why("pillar-wall", PillarWhy(k));
            yield return Until(() => false, 1);
            EndClip();
        }

        /// <summary>Hits pillar k with the mouse button until it falls, then waits for it to land.</summary>
        IEnumerator Smash(int k)
        {
            DecorationDef d = World.Map.Decorations[k];
            for (int i = 0; i < 14 && Playing && Me.Alive && World.Topple.Fallen[k] == Topple.Standing; i++)
            {
                MouseAt(d.Cx + 0.5, d.Cz + 0.5);
                yield return Frames(2);
                Mouse(true);
                yield return Frames(3);
                Mouse(false);
                yield return Until(() => World.Topple.Fallen[k] != Topple.Standing, 1.2);
            }
            double land = World.Config.Abilities.Topple.FallTicks / 30.0 + 0.4;
            yield return Until(() => false, land);
        }

        string PillarWhy(int k) => $"the pillar is {(World.Topple.Fallen[k] == Topple.Standing ? "still up" : World.Topple.Fallen[k] == Topple.Ramp ? "a ramp" : "a wall")}, last refusal {F(_refused)}{(Me.Alive ? "" : ", he was knocked out")}";

        IEnumerator GatherAndThrow()
        {
            yield return Become(ClassId.Farmer);
            yield return GoToNode(NodeKind.Biomass, "gather-by-hand");
            if (!_arrived) yield break;
            yield return BeginClip("gather-by-hand");
            int had = Mine(SimEventType.Gather);
            Hold(Key.E, true);
            yield return Until(() => !Me.Alive || Mine(SimEventType.Gather) >= had + 2, 12);
            Hold(Key.E, false);
            if (Mine(SimEventType.Gather) > had) Tell("gather-by-hand", true, "");
            else Why("gather-by-hand", "holding E gave nothing");
            yield return Until(() => false, 0.5);
            EndClip();
            if (_told.Contains("throw") || !Me.Alive || Me.Carry != CarryKind.Biomass) yield break;
            yield return BeginClip("throw");
            MouseToward(World.Map.Hill.X, World.Map.Hill.Z, 5);
            yield return Until(() => false, 0.3);
            int load = Me.CarryAmount;
            Hold(Key.X, true);
            yield return Frames(3);
            Hold(Key.X, false);
            yield return Until(() => Me.CarryAmount < load, 2);
            bool thrown = Me.Alive && Me.CarryAmount < load;
            yield return Until(() => false, 1.5);
            EndClip();
            if (thrown) Tell("throw", true, "");
            else Why("throw", "X threw nothing");
        }

        IEnumerator FeedEgg()
        {
            if (World.Match.Hatched) { Why("feed-egg", "the egg had hatched"); yield break; }
            if (Me.Carry != CarryKind.Biomass)
            {
                yield return GoToNode(NodeKind.Biomass, "feed-egg");
                if (!_arrived) yield break;
                Hold(Key.E, true);
                yield return Until(() => !Me.Alive || Me.CarryAmount >= 2, 12);
                Hold(Key.E, false);
            }
            yield return HandIn("feed-egg", SimEventType.DeliverBiomass);
        }

        IEnumerator CarryCrystal()
        {
            if (World.Match.Hatched) { Why("carry-crystal", "the egg had hatched"); yield break; }
            yield return Become(ClassId.Warrior);
            yield return GoToNode(NodeKind.Corruption, "carry-crystal");
            if (!_arrived) yield break;
            // A crystal needs empty hands: hold X throws everything, away from the crystals so that he does not pick it up again.
            for (int i = 0; i < 4 && Playing && Me.Alive && Me.Carry == CarryKind.Biomass; i++)
            {
                MouseToward(World.Map.Hill.X, World.Map.Hill.Z, 6);
                yield return Until(() => false, 0.2);
                Hold(Key.X, true);
                yield return Until(() => BiomassThrow.All, 1.5);
                Hold(Key.X, false);
                yield return Until(() => Me.Carry != CarryKind.Biomass, 1);
            }
            yield return BeginClip("carry-crystal");
            Hold(Key.E, true);
            yield return Until(() => !Me.Alive || Me.Carry == CarryKind.Corruption, 10);
            Hold(Key.E, false);
            bool got = Me.Alive && Me.Carry == CarryKind.Corruption;
            if (got)
            {
                _keepClock = true;
                yield return Go(NearShrine(), 3);
                _keepClock = false;
            }
            EndClip();
            if (got && Me.Alive && Me.Carry == CarryKind.Corruption) Tell("carry-crystal", true, "");
            else Why("carry-crystal", !Me.Alive ? "he was knocked out" : got ? "he lost it on the way" : $"holding E gave no crystal (he carries {Me.Carry} {Me.CarryAmount})");
        }

        IEnumerator FeedCrystal()
        {
            if (World.Match.Hatched) { Why("feed-crystal", "the egg had hatched"); yield break; }
            if (Me.Carry != CarryKind.Corruption)
            {
                yield return Become(ClassId.Warrior);
                yield return GoToNode(NodeKind.Corruption, "feed-crystal");
                if (!_arrived) yield break;
                Hold(Key.E, true);
                yield return Until(() => !Me.Alive || Me.Carry == CarryKind.Corruption, 10);
                Hold(Key.E, false);
            }
            yield return HandIn("feed-crystal", SimEventType.DeliverCorruption);
        }

        /// <summary>Walks to the egg with what he carries and holds E there.</summary>
        IEnumerator HandIn(string moment, SimEventType delivered)
        {
            yield return Go(NearShrine(), 60);
            if (!_arrived) { Why(moment, Me.Alive ? "he did not get to the egg" : "he was knocked out on the way"); yield break; }
            yield return BeginClip(moment);
            int had = Mine(delivered);
            MouseAt(World.Map.Shrine.X, World.Map.Shrine.Z);
            Hold(Key.E, true);
            yield return Until(() => !Me.Alive || World.Match.Hatched || Mine(delivered) > had, 8);
            Hold(Key.E, false);
            yield return Until(() => false, 1);
            EndClip();
            if (Mine(delivered) > had) Tell(moment, true, "");
            else Why(moment, World.Match.Hatched ? "the egg hatched first" : Me.Alive ? "holding E at the egg fed nothing" : "he was knocked out at the egg");
        }

        IEnumerator HillScore()
        {
            HillDef hill = World.Map.Hill;
            yield return Go(TourRoute.Around(World, hill.X, hill.Z, 0, hill.R * 0.6), 60);
            if (!_arrived) { Why("hill-score", "he did not get to the hill"); yield break; }
            yield return BeginClip("hill-score");
            double from = World.Match.HillSeconds[Me.Team];
            yield return Until(() => !Me.Alive || World.Match.HillSeconds[Me.Team] >= from + 3, 25);
            double won = World.Match.HillSeconds[Me.Team] - from, dx = World.X[0] - hill.X, dz = World.Z[0] - hill.Z;
            EndClip();
            if (Me.Alive && won >= 3 && dx * dx + dz * dz < hill.R * hill.R) Tell("hill-score", true, "");
            else Why("hill-score", Me.Alive ? $"the team gained {F(won)} s in 25" : "he was knocked out on the hill");
        }

        IEnumerator OwnTimerHatch()
        {
            double at = World.Config.HatchSeconds;
            if (World.Match.Hatched) { Why("egg-hatches-by-itself", "it had hatched before the film was ready"); yield break; }
            yield return Until(() => World.Match.Hatched || at - World.Match.Time <= 30, at + 60, true);
            for (int i = 0; i < 3 && Playing && !World.Match.Hatched; i++)
            {
                yield return Up();
                yield return Go(TourRoute.Around(World, World.Map.Shrine.X, World.Map.Shrine.Z, 2.2, 3.4, (x, z) => x < World.Map.Shrine.X - 1.4), Math.Max(4, at - World.Match.Time - 5));
                if (_arrived) break;
            }
            yield return Until(() => World.Match.Hatched || at - World.Match.Time <= 5, 60, true);
            yield return BeginClip("egg-hatches-by-itself");
            yield return Until(() => World.Match.Hatched, 12);
            double when = World.Match.Time;
            bool hatched = World.Match.Hatched && Math.Abs(when - at) < 1.5;
            double dx = World.X[0] - World.Map.Shrine.X, dz = World.Z[0] - World.Map.Shrine.Z, away = Math.Sqrt(dx * dx + dz * dz);
            yield return Until(() => false, 6);
            EndClip();
            Tell("egg-hatches-by-itself", hatched && away < 8, hatched ? $"it hatched, but he was {F(away)} u away" : $"at {Clock(when)} it had {(World.Match.Hatched ? "" : "not ")}hatched; its timer says {Clock(at)}");
        }

        IEnumerator Bridge()
        {
            yield return Become(ClassId.Miner);
            if (!TourRoute.BridgeSquare(World, 0, out int bx, out int bz)) { Why("bridge-dug", "no bridge square may be dug"); yield break; }
            yield return Go(TourRoute.DigStand(World, bx, bz), 40);
            if (!_arrived) { Why("bridge-dug", "he did not get to the bridge"); yield break; }
            yield return BeginClip("bridge");
            var dug = new List<(int X, int Z)>();
            int cx = bx, cz = bz, most = Terraform.CarryMax(World.Config);
            for (bool more = true; more && dug.Count < most && Playing && Me.Alive;)
            {
                int i = cz * World.Map.Width + cx;
                yield return UseTool(cx, cz, () => World.Map.Cells[i] == Cell.Void);
                if (World.Map.Cells[i] != Cell.Void) break;
                dug.Add((cx, cz));
                more = TourRoute.NextSquare(World, 0, dug, out cx, out cz);
            }
            if (dug.Count > 0) Tell("bridge-dug", true, "");
            else Why("bridge-dug", $"F dug nothing, last refusal {F(_refused)}");
            yield return Until(() => false, 1);
            int back = 0;
            if (dug.Count > 0 && Me.Alive)
            {
                if (Terraform.ModeOf(World, 0) != TerraformMode.Place) yield return Tap(Key.R);   // a full load turns the tool by itself
                for (int i = dug.Count - 1; i >= 0 && Playing && Me.Alive; i--)
                {
                    (int x, int z) = dug[i];
                    yield return UseTool(x, z, () => MapGrid.IsWalkable(World.Map, x, z));
                    if (MapGrid.IsWalkable(World.Map, x, z)) back++;
                }
            }
            yield return Until(() => false, 1);
            EndClip();
            Debug.Log($"{LogTag} bridge: {dug.Count} squares dug, {back} put back");
            if (dug.Count > 0 && back == dug.Count) Tell("bridge-refilled", true, "");
            else Why("bridge-refilled", $"{back} of {dug.Count} squares were put back, last refusal {F(_refused)}");
        }

        /// <summary>F on one square, again when the rules were not ready for it.</summary>
        IEnumerator UseTool(int cx, int cz, Func<bool> done)
        {
            for (int i = 0; i < 3 && Playing && Me.Alive && !done(); i++)
            {
                MouseAt(cx + 0.5, cz + 0.5);
                yield return Until(() => Terraform.WaitTicks(World, Me.Team) == 0, 3);
                MouseAt(cx + 0.5, cz + 0.5);
                yield return Frames(2);
                yield return Tap(Key.F);
                yield return Until(done, 1);
            }
        }

        IEnumerator KnockedOut()
        {
            yield return Become(ClassId.Farmer);
            double enough = Me.MaxHp * 0.85;
            int until = World.Tick + 120 * 30;
            while (Playing && Me.Alive && Me.Hp > enough && World.Tick < until)
            {
                int foe = TourRoute.Enemy(World, 0);
                int was = World.Tick;
                if (foe >= 0) yield return Go(TourRoute.Around(World, World.X[foe], World.Z[foe], 0, 1.6), 2);
                if (World.Tick - was < 15) yield return Until(() => false, 0.5, true);
            }
            if (!Playing || !Me.Alive || Me.Hp > enough) { Why("knocked-out", "nobody hurt him in time, or it was over before the film began"); yield break; }
            yield return BeginClip("knocked-out");
            for (int i = 0; i < 12 && Playing && Me.Alive; i++)
            {
                int foe = TourRoute.Enemy(World, 0);
                _keepClock = true;
                if (foe >= 0) yield return Go(TourRoute.Around(World, World.X[foe], World.Z[foe], 0, 1.6), 1);
                _keepClock = false;
                yield return Until(() => !Me.Alive, 1);
            }
            if (Me.Alive) { EndClip(); Why("knocked-out", "he stayed on his feet"); yield break; }
            Tell("knocked-out", true, "");
            yield return Until(() => Me.Alive, 25);
            bool back = Me.Alive;
            yield return Until(() => false, 1.5);
            EndClip();
            Tell("back-in-the-fight", back, "he did not come back in 25 s");
        }

        IEnumerator LastSeconds()
        {
            double end = World.Config.MatchSeconds;
            yield return Until(() => end - World.Match.Time <= 45, end, true);
            HillDef hill = World.Map.Hill;
            yield return Up();
            yield return Become(ClassId.Warrior);   // the figure that turns on the results page is his
            if (Playing && Me.Cls != ClassId.Warrior) Debug.Log($"{LogTag} he is still a {Me.Cls}: the results page shows that class");
            if (Playing) yield return Go(TourRoute.Around(World, hill.X, hill.Z, 0, hill.R * 0.6), Math.Max(3, end - World.Match.Time - 12));
            yield return Until(() => end - World.Match.Time <= 10, 60, true);
            yield return BeginClip("last-seconds");
            bool saw = Playing;
            yield return Until(() => false, 20);
            yield return Frames(20);
            World w = _match != null ? _match.World : null;
            bool over = w != null && w.Match.Phase == MatchPhase.Ended;
            Tell("last-seconds", saw && over, saw ? "the whistle did not come" : "the match was over before the film began");
            if (over) Debug.Log($"{LogTag} the match ended at {Clock(w.Match.Time)} of {Clock(end)}: Azure {F(w.Match.HillSeconds[TeamId.Azure])} s, Crimson {F(w.Match.HillSeconds[TeamId.Crimson])} s, {w.Match.Winner}");
        }

        IEnumerator ResultsPart()
        {
            yield return WaitFor(() => GameFlow.State == FlowState.Results && D.Results.IsVisible, 15f);
            bool up = GameFlow.State == FlowState.Results && D.Results.IsVisible;
            yield return FilmPage("results-screen", up);
            Tell("results", up, "no results screen came");
        }

        /// <summary>The page at the game's own speed, in the same film as the last seconds and the whistle; then the frame times.</summary>
        IEnumerator FilmPage(string picture, bool up)
        {
            yield return Frames(PageSeconds * FilmFps);
            EndClip();
            string figure = D != null && D.Results != null ? D.Results.Stage.State.ToString() : "no page";
            Debug.Log($"{LogTag} {picture}: figure {figure}, {(World != null ? Me.Cls + ", " + World.Match.Winner : "no match")}; {PageTimes.Words()}");
            yield return Shoot(picture, () => up, "no results screen came");
        }

        /// <summary>The match PLAY AGAIN started, to its end with nobody at the keys: with one fighter fewer his team mostly loses, and
        /// the losing page gets its film. How it went is said in the log; the rules decide, so nothing here has to be REACHED.</summary>
        IEnumerator SecondMatch()
        {
            if (!Playing) yield break;
            double end = World.Config.MatchSeconds;
            yield return Until(() => end - World.Match.Time <= 8, end, true);
            if (!Playing) { Debug.Log($"{LogTag} second match: it was over before its last seconds"); yield break; }
            yield return BeginClip("second-match-end");
            yield return Until(() => false, 20);
            yield return WaitFor(() => GameFlow.State == FlowState.Results && D.Results.IsVisible, 15f);
            bool up = GameFlow.State == FlowState.Results && D.Results.IsVisible;
            World w = World;
            bool lost = w != null && w.Match.Winner.ToString() != Me.Team.ToString();
            if (w != null) Debug.Log($"{LogTag} second match: {(lost ? "his team did not win" : "his team won again, so there is no film of a loss")}; Azure {F(w.Match.HillSeconds[TeamId.Azure])} s, Crimson {F(w.Match.HillSeconds[TeamId.Crimson])} s, {w.Match.Winner}");
            yield return FilmPage(lost ? "results-of-a-loss" : "results-second-match", up);
        }

        IEnumerator Again()
        {
            SimDriverBehaviour was = _match;
            if (GameFlow.State != FlowState.Results) { Why("play-again", "there was no results screen to press it on"); yield break; }
            yield return Tap(Key.Enter);
            yield return WaitFor(() => GameFlow.State != FlowState.Results, 5f);
            if (GameFlow.State == FlowState.Results)
            {
                Debug.Log($"{LogTag} ENTER on the results did not press PLAY AGAIN; pressing the button itself");
                if (D.Results.PlayAgainItem != null) D.Results.PlayAgainItem.Submitted?.Invoke();
            }
            yield return WaitFor(() => Driver != null && Driver != was && InSandbox() && World.Match.Time > 0.3, 90f);
            bool fresh = Driver != null && Driver != was && InSandbox() && !World.Match.Hatched && World.Match.Time < 30;
            if (fresh)
            {
                Follow(Driver);
                yield return Clip("play-again", 3f);
            }
            Tell("play-again", fresh, "no new match came");
            if (fresh && !_told.Contains("pillar-wall")) yield return Try("pillar-wall", Wall, 2);   // the near pillar stands again
        }

        // ---------------------------------------------------------------- telling

        void Tell(string moment, bool ok, string why)
        {
            if (!_told.Add(moment)) return;
            Note("moment " + moment, ok, why, World != null ? $"match {Clock(World.Match.Time)}, " + Numbers() : "no match");
        }

        void Why(string moment, string why)
        {
            _why[moment] = why;
            Debug.Log($"{LogTag} {moment}: not yet, {why} (match {(World != null ? Clock(World.Match.Time) : "-")})");
        }

        IEnumerator Try(string moment, Func<IEnumerator> act, int times)
        {
            for (int i = 0; i < times && Playing && !_told.Contains(moment); i++)
            {
                yield return Up();
                // The egg does not wait: what is still missing before it is said so, and the hatch is filmed.
                if (!World.Match.Hatched && !_told.Contains("egg-hatches-by-itself") && World.Config.HatchSeconds - World.Match.Time < 60) break;
                yield return act();
                SetMoveKeys(false, false, false, false);
                Hold(Key.E, false);
                Mouse(false);
                EndClip();
            }
        }

        static string Clock(double s) => ((int)s / 60).ToString(CultureInfo.InvariantCulture) + ":" + ((int)s % 60).ToString("00", CultureInfo.InvariantCulture);

        // ---------------------------------------------------------------- playing

        bool Playing => _match != null && Driver == _match && World != null && World.Match.Phase != MatchPhase.Ended;

        /// <summary>From now on this is the match: its events are counted and its clock is ours to hurry.</summary>
        void Follow(SimDriverBehaviour d)
        {
            if (_match != null) _match.Ticked -= Count;
            _match = d;
            _matchNumber++;
            _eventHead = d.World.EventHead;
            _normal = d.TimeScale;
            PageTimes.Clear();
            _wantFast = false;
            d.Ticked += Count;
        }

        /// <summary>What the rules say this player did (the match's own event list).</summary>
        void Count(World w)
        {
            if (w.EventHead < _eventHead) _eventHead = 0;
            for (; _eventHead < w.EventHead; _eventHead++)
            {
                SimEvent e = w.Events[_eventHead % World.EventCapacity];
                if (e.A != 0) continue;
                if ((e.Type == SimEventType.Topple || e.Type == SimEventType.Terraform) && e.Value < 0) { _refused = e.Value; continue; }
                _mine[e.Type] = Mine(e.Type) + 1;
            }
        }

        int Mine(SimEventType t) => _mine.TryGetValue(t, out int n) ? n : 0;

        /// <summary>Waits in match time. fast: nothing is happening, so the clock may hurry.</summary>
        IEnumerator Until(Func<bool> ok, double matchSeconds, bool fast = false)
        {
            if (!Playing) yield break;
            int end = World.Tick + (int)Math.Ceiling(matchSeconds * World.Config.SimHz);
            if (fast) Hurry(true);
            while (Playing && World.Tick < end && !ok()) yield return null;
            if (fast) Hurry(false);
        }

        IEnumerator Up()
        {
            if (Playing && !Me.Alive) yield return Until(() => Me.Alive, 30, true);
        }

        IEnumerator Become(ClassId c)
        {
            if (Playing && Me.Cls != c) yield return Tap(Key.Digit1 + (int)c);
            yield return Until(() => Me.Cls == c, 3);
        }

        bool _keepClock;   // a walk inside a film stays at the game's speed

        /// <summary>Walks with W A S D along the ground to the nearest of these squares. _arrived says whether he got there.</summary>
        IEnumerator Go(List<PointXZ> goals, double matchSeconds)
        {
            _arrived = false;
            if (!Playing || !Me.Alive) yield break;
            _route.Start(World, 0, goals);
            if (!_route.Possible) { Debug.Log($"{LogTag} no way there from ({F(World.X[0])}, {F(World.Z[0])}), {goals.Count} places"); yield break; }
            int end = World.Tick + (int)Math.Ceiling(matchSeconds * World.Config.SimHz);
            if (!Filming && !_keepClock) Hurry(true);
            while (Playing && Me.Alive && World.Tick < end)
            {
                if (_route.Step(World, 0, out double dx, out double dz, out bool jump)) { _arrived = true; break; }
                double d = Math.Sqrt(dx * dx + dz * dz);
                if (d > 1e-6)
                {
                    double right = (dx * HumanInputState.ScreenRightX + dz * HumanInputState.ScreenRightZ) / d;
                    double up = (dx * HumanInputState.ScreenUpX + dz * HumanInputState.ScreenUpZ) / d;
                    SetMoveKeys(up > 0.38, right < -0.38, up < -0.38, right > 0.38);
                }
                if (jump) Hold(Key.Space, true);
                yield return null;
                if (jump) Hold(Key.Space, false);
            }
            SetMoveKeys(false, false, false, false);
            Hurry(false);
            yield return Frames(3);
        }

        IEnumerator GoToNode(NodeKind kind, string moment)
        {
            int n = TourRoute.Node(World, 0, kind);
            _arrived = false;
            if (n < 0) { Why(moment, "every " + kind + " place was empty"); yield return Until(() => false, 5, true); yield break; }
            yield return Go(TourRoute.Around(World, World.Nodes[n].X, World.Nodes[n].Z, 0.8, 1.8), 60);
            if (!_arrived) Why(moment, Me.Alive ? "he did not get to the " + kind + " place" : "he was knocked out on the way");
        }

        static List<PointXZ> NearShrine() => TourRoute.Around(World, World.Map.Shrine.X, World.Map.Shrine.Z, 1.9, 2.7);

        /// <summary>The cursor this far from the player toward a place.</summary>
        void MouseToward(double x, double z, double far)
        {
            double dx = x - World.X[0], dz = z - World.Z[0], d = Math.Max(1e-6, Math.Sqrt(dx * dx + dz * dz));
            MouseAt(World.X[0] + dx / d * far, World.Z[0] + dz / d * far);
        }

        void Hurry(bool on)
        {
            on &= _fast > 1 && !Filming;
            if (on == _wantFast) return;
            _wantFast = on;
            if (Playing) Debug.Log($"{LogTag} clock {(on ? "SPED UP x" + _fast : "back to normal")} at {Clock(World.Match.Time)}");
        }

        /// <summary>Real milliseconds of the frames around the whistle: the match's last 3 s, what lies between, the page's first 3 s.
        /// A frame is always 1/30 s of play here, so 3 s are 90 frames however long they took.</summary>
        public static class PageTimes
        {
            public const int Kept = 3 * FilmFps;
            static readonly List<double> Last = new List<double>(Kept + 1), Between = new List<double>(64), First = new List<double>(Kept);

            public static void Clear()
            {
                Last.Clear();
                Between.Clear();
                First.Clear();
            }

            public static void Match(double ms)
            {
                if (Last.Count == Kept) Last.RemoveAt(0);
                Last.Add(ms);
            }

            public static void After(double ms, bool page)
            {
                if (!page && First.Count == 0) Between.Add(ms);
                else if (First.Count < Kept) First.Add(ms);
            }

            public static string Words() =>
                $"frame times: last 3 s of the match {Line(Last)}; whistle to page {Line(Between)}; first 3 s of the page {Line(First)}";

            static string Line(List<double> ms)
            {
                if (ms.Count == 0) return "no frames";
                double sum = 0, worst = 0;
                int slow = 0;
                foreach (double m in ms)
                {
                    sum += m;
                    worst = Math.Max(worst, m);
                    if (m > 1000.0 / FilmFps) slow++;
                }
                return string.Format(CultureInfo.InvariantCulture, "{0} frames, {1:0.0} ms on average, {2:0.0} at worst, {3} over {4:0} ms", ms.Count, sum / ms.Count, worst, slow, 1000.0 / FilmFps);
            }
        }

        // ---------------------------------------------------------------- the recorder

        bool _recorderOn, _audioOn;
        int _rate, _channels, _clip, _clipKept, _frame;
        string _clipDir, _clipName;
        FileStream _wav;
        long _wavBytes;
        float _peak;
        double _clipFrom, _frameFrom, _worst;
        string _worstAt = "";
        StreamWriter _rows;

        bool Filming => _clipDir != null;

        /// <summary>From here on every drawn frame is 1/30 s of play and the game's sound goes to the recorder, not the speakers.</summary>
        void StartRecorder()
        {
            string speed = Word(FastFlag);
            if (int.TryParse(speed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) _fast = Mathf.Clamp(n, 1, 5);   // more than five ticks a frame and he overshoots his corners
            Time.captureFramerate = FilmFps;
            _rate = AudioSettings.outputSampleRate;
            _channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            try { _audioOn = (AudioSettings.speakerMode == AudioSpeakerMode.Mono || AudioSettings.speakerMode == AudioSpeakerMode.Stereo) && AudioRenderer.Start(); }
            catch (Exception e) { Debug.LogWarning($"{LogTag} the sound recorder did not start: {e.Message}"); }
            FrameRecorder.Install();
            _rows = new StreamWriter(Path.Combine(GamePaths.DataDir, "match-frames.csv"), false, new UTF8Encoding(false));
            _rows.WriteLine("frame,real_ms,match,tick,match_s,clock_speed,filming");
            _recorderOn = true;
            _frameFrom = Time.realtimeSinceStartupAsDouble;
            Debug.Log($"{LogTag} recorder: sound {(_audioOn ? _rate + " Hz x" + _channels : "OFF")}, volume {F(AudioListener.volume)}{(AudioListener.volume > 0f ? "" : " (MUTED: pass -soundVolume 1, or the films are silent)")}");
            StartCoroutine(RecordLoop());
        }

        IEnumerator RecordLoop()
        {
            var end = new WaitForEndOfFrame();
            while (_recorderOn)
            {
                yield return end;
                if (!_recorderOn) yield break;
                double ms = (Time.realtimeSinceStartupAsDouble - _frameFrom) * 1000.0;
                try { Record(ms); }
                catch (Exception e)
                {
                    Debug.LogWarning($"{LogTag} the recorder stopped: {e.Message}");
                    StopRecorder();
                }
                _frameFrom = Time.realtimeSinceStartupAsDouble;   // the film's own work is not the game's
            }
        }

        void Record(double ms)
        {
            if (Playing)
            {
                double want = _normal * (_wantFast ? _fast : 1);
                if (_match.TimeScale != want) _match.TimeScale = want;
                if (Pause != null && Pause.IsOpen) Pause.Resume();   // a hidden window that loses focus pauses the match
                _rows.WriteLine(string.Join(",", (_frame++).ToString(CultureInfo.InvariantCulture), ms.ToString("0.0", CultureInfo.InvariantCulture), _matchNumber.ToString(CultureInfo.InvariantCulture), World.Tick.ToString(CultureInfo.InvariantCulture),
                    World.Match.Time.ToString("0.00", CultureInfo.InvariantCulture), F(want / _normal), _clipName ?? ""));
                PageTimes.Match(ms);
                if (World.Match.Time > 5 && ms > _worst) { _worst = ms; _worstAt = Clock(World.Match.Time); }
            }
            else if (_match != null && Driver == _match) PageTimes.After(ms, D != null && D.Results != null && D.Results.IsVisible);
            if (_audioOn)
            {
                int n = AudioRenderer.GetSampleCountForCaptureFrame();
                if (n > 0)
                {
                    var mix = new NativeArray<float>(n * _channels, Allocator.Temp);
                    if (AudioRenderer.Render(mix) && _wav != null) Write(mix);
                    mix.Dispose();
                }
            }
            if (!Filming) return;
            if (_clip < ClipFrames && _clip % 2 == 0) Grab(null, Path.Combine(_clipDir, "f" + (_clipKept++).ToString("000", CultureInfo.InvariantCulture) + ".jpg"));
            _clip++;
            // Real time follows the film, so words that fade by the wall clock fade at their own speed.
            double wait = _clipFrom + _clip / (double)FilmFps - Time.realtimeSinceStartupAsDouble;
            if (wait > 0.001) Thread.Sleep((int)(Math.Min(wait, 0.1) * 1000));
        }

        void Write(NativeArray<float> mix)
        {
            if (_clip >= ClipFrames) return;
            var b = new byte[mix.Length * 2];
            for (int i = 0; i < mix.Length; i++)
            {
                float v = Mathf.Clamp(mix[i], -1f, 1f);
                _peak = Mathf.Max(_peak, Mathf.Abs(v));
                short s = (short)(v * 32767f);
                b[i * 2] = (byte)s;
                b[i * 2 + 1] = (byte)(s >> 8);
            }
            _wav.Write(b, 0, b.Length);
            _wavBytes += b.Length;
        }

        /// <summary>The 44 bytes in front of 16-bit sound (pure; tests).</summary>
        public static byte[] WavHeader(int rate, int channels, long bytes)
        {
            using var m = new MemoryStream(44);
            using var w = new BinaryWriter(m, Encoding.ASCII);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write((int)(36 + bytes));
            w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)channels);
            w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write((int)bytes);
            w.Flush();
            return m.ToArray();
        }

        IEnumerator BeginClip(string name)
        {
            EndClip();
            Hurry(false);
            yield return FullSize();
            yield return Frames(2);
            _step++;
            _clip = _clipKept = 0;
            _peak = 0f;
            _wavBytes = 0;
            string dir = FilmDir(Id(name));
            if (_audioOn)
            {
                _wav = new FileStream(Path.Combine(dir, "sound.wav"), FileMode.Create, FileAccess.Write);
                _wav.Write(WavHeader(_rate, _channels, 0), 0, 44);
            }
            _clipName = Id(name);
            _clipFrom = Time.realtimeSinceStartupAsDouble;
            _clipDir = dir;
        }

        void EndClip()
        {
            if (!Filming) return;
            string sound = "no sound track";
            if (_wav != null)
            {
                _wav.Position = 0;
                _wav.Write(WavHeader(_rate, _channels, _wavBytes), 0, 44);
                _wav.Dispose();
                _wav = null;
                sound = $"{F(_wavBytes / (double)(_rate * _channels * 2))} s of sound, loudest {F(_peak)}{(_peak < 0.001f ? " SILENT" : "")}";
            }
            Debug.Log($"{LogTag} {_clipName} film: {_clipKept} pictures at 15 a second{(_clip > ClipFrames ? " (cut at 40 s)" : "")}, {sound}, normal speed");
            _clipDir = _clipName = null;
        }

        IEnumerator Clip(string name, float seconds)
        {
            yield return BeginClip(name);
            yield return Frames(Mathf.CeilToInt(seconds * FilmFps));
            EndClip();
        }

        void StopRecorder()
        {
            if (!_recorderOn) return;
            _recorderOn = false;
            EndClip();
            if (_match != null) _match.Ticked -= Count;
            if (_audioOn) { try { AudioRenderer.Stop(); } catch (Exception) { } }
            _audioOn = false;
            _rows.Dispose();
            Debug.Log($"{LogTag} slowest frame of the match after its first 5 s: {F(_worst)} ms at {_worstAt}; every frame is in match-frames.csv");
        }
    }
}
