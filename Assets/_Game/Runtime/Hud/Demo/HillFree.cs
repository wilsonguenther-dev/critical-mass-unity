using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// One fighter on the hill wins the same point a second as five. When a friend stands on it with the player and nobody challenges it, the goal line says so and where he is of
    /// use: feed the egg while the other side has fed more, guard it while one of theirs brings food, or else just that he can go. Alone on it, or challenged, the line is as ever.
    /// It waits for the owners' yes: <see cref="Default"/> = true. View only.
    /// </summary>
    public static class HillFree
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;

        static bool? _on;
        public static bool On => _on ?? (_on = Default || FilmLooks.Asked(FilmLooks.Free)).Value;
        /// <summary>Tests and pictures.</summary>
        public static void Set(bool on) => _on = on;

        /// <summary>In the order of their worth.</summary>
        public enum Use { FeedTheEgg, GuardTheEgg, Go }

        /// <summary>It has been so for this long before it is said; a use stands at least this long unless it is no longer true; who has gone because of it is not called back to
        /// the hill for this long while it stays true; and a carrier who was seen is believed in for this long.</summary>
        public const float Sure = 2.5f, Keep = 5f, Gone = 20f, Seen = 6f;
        /// <summary>An enemy with food this near the egg (u) makes it worth guarding; and with less time than this until it hatches nobody is sent to fetch food (s).</summary>
        public const double NearEgg = 20, TimeToFeed = 40;

        static readonly string[] End = { "Hill is covered. Go get biomass", "Hill is covered. Stop {0}'s carriers", null };   // round 2: the ruled lines; Go has no line
        static readonly string[,] Lines = Build();
        static string[,] Build()
        {
            var l = new string[ClassIds.All.Count, End.Length];
            for (int c = 0; c < l.GetLength(0); c++)
                for (int u = 0; u < End.Length; u++) l[c, u] = End[u] == null ? null : string.Format(End[u], "Crimson");   // [class, use] for an Azure player; Crimson's own in Theirs
            return l;
        }
        public static string Line(ClassId friend, Use use) => Lines[(int)friend, (int)use];
        /// <summary>The same for a player of team mine: the carriers named are the other team's.</summary>
        public static string Line(ClassId friend, Use use, TeamId mine) => mine == TeamId.Crimson && use == Use.GuardTheEgg ? StopAzure : Line(friend, use);
        public const string StopAzure = "Hill is covered. Stop Azure's carriers";
        public static bool SendsToFeed(string line)
        {
            for (int c = 0; c < Lines.GetLength(0); c++) if (ReferenceEquals(line, Lines[c, 0])) return true;
            return false;
        }

        /// <summary>He would hold it without me: my side has it, it counts, nobody of theirs is on it. Pure.</summary>
        public static bool Held(World w, HudState s)
        {
            HillState mine = s.Team == TeamId.Azure ? HillState.Azure : HillState.Crimson;
            return s.HasPlayer && s.Alive && !s.Ended && !s.Wins && !s.NoHill && s.HillOpensIn <= 0 && s.Hill == mine && w.Match.HillState == mine && s.KaijuBlocksHill < 0 && !s.WildOnHill && !s.KaijuNear && !s.InAFight
                && (s.Team == TeamId.Azure ? s.OnHillCrimson : s.OnHillAzure) == 0;
        }

        /// <summary>The friend in the ring: the one named before while he is there, else the one furthest inside; -1 nobody. Pure.</summary>
        public static int Friend(World w, int me, int before)
        {
            bool There(int i) => i != me && i >= 0 && i < w.ActorCount && w.Actors[i].Alive && w.Actors[i].Team == w.Actors[me].Team && !DemoHooks.Benched(w, i) && Hill.Inside(w, i);
            if (There(before)) return before;
            int found = -1;
            double best = double.PositiveInfinity;
            for (int i = 0; i < w.ActorCount; i++)
            {
                if (!There(i)) continue;
                double dx = w.X[i] - w.Map.Hill.X, dz = w.Z[i] - w.Map.Hill.Z, d = dx * dx + dz * dz;
                if (d < best) { best = d; found = i; }
            }
            return found;
        }

        /// <summary>Theirs have fed more, and food fetched now still gets there. Pure.</summary>
        public static bool EggBehind(HudState s) =>
            DemoHudWords.CanWinTheEgg(s) && !s.NoBulb && s.UntilHatch > TimeToFeed && s.CarryAmount <= 0
            && (s.Team == TeamId.Azure ? s.AllegianceAzure < s.AllegianceCrimson : s.AllegianceCrimson < s.AllegianceAzure);

        /// <summary>The line of one player. Pure; only Speak looks at the game.</summary>
        public sealed class Watch
        {
            WatchGap _gap;
            int _friend = -1;
            float _sure, _for, _seen, _gone;
            bool _told;
            Use _use;

            void Again() { _friend = -1; _sure = _for = _gone = 0f; _told = false; _use = Use.Go; }
            public void Forget() { Again(); _seen = 0f; }

            public string Step(World w, int me, HudState s, string line, float dt)
            {
                if (_gap.Lost(w)) Forget();
                _seen = Mathf.Max(0f, _seen - dt);
                if (!Held(w, s) || (_friend = Friend(w, me, _friend)) < 0) { Again(); return line; }
                for (int i = 0; i < w.ActorCount && _seen < Seen; i++) if (GuardNest.Brings(w, me, i, NearEgg)) _seen = Seen;
                _sure += dt;
                if (_sure < Sure) return line;
                bool behind = EggBehind(s), guard = _seen > 0f && !s.Hatched;
                Use best = behind ? Use.FeedTheEgg : guard ? Use.GuardTheEgg : Use.Go;
                bool still = _use == Use.FeedTheEgg ? behind : _use == Use.GuardTheEgg ? guard : _told;
                _for += dt;
                if (best != _use && (!still || (best < _use && _for >= Keep))) { _use = best; _for = 0f; }
                string now = Line(w.Actors[_friend].Cls, _use, w.Actors[_friend].Team);
                if (line == DemoHudWords.OnTheHill) { _told = true; _gone = 0f; return now ?? line; }
                // he went because of it: "Go to the hill" would call him straight back
                if (!_told || line != DemoHudWords.GoToTheHill) return line;
                _gone += dt;
                if (_gone < Gone) return now ?? line;
                _told = false;
                return line;
            }
        }

        // ---------------------------------------------------------------- the one on the screen

        static readonly Watch Mine = new Watch();

        internal static string Speak(World w, HudState s, string line, bool quiet, float dt) =>
            On && !quiet && GameSettings.GuideOn && !FirstMinutes.On && DemoHooks.On(w) && !DemoGuide.OneThing && DemoMessages.Text == null ? Mine.Step(w, LocalSeat.Actor, s, line, dt) : line;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests() { _on = null; Mine.Forget(); }
    }
}
