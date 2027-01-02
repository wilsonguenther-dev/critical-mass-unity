using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// What nobody found out by himself, on the goal line, each once in a match and in few words: when the first point falls, that a point is a second on the hill; and once
    /// he has been on the hill and nobody is near, what sleeps in the egg, whom it will fight for, and how it is fed (the line that has the arrow to the next bulb).
    /// A line only runs while it is true and he can read it: what interrupts it makes it wait. Pure; only Speak looks at the game.
    /// </summary>
    public sealed class FirstLines
    {
        /// <summary>For so long each line is read.</summary>
        public const float ScoreFor = 4f, NewsFor = 4f, ShowFor = 7f;
        /// <summary>The hill has the first half minute for itself. Who has not been on it by then hears of the egg all the same after this.</summary>
        public const double HillFirst = GuidedMatch.OneThingFor, HillEnough = 50;
        /// <summary>Whoever heard it in so many matches of this sitting knows it.</summary>
        public const int Enough = 2;

        /// <summary>Beat two of the first sentence (round 2), the first time he picks biomass up: what the egg is for. Beat one is DemoHudWords.Wins.</summary>
        public const string EggBeat = "Feed the egg. Its kaiju fights for the team that feeds it most";
        /// <summary>Who fed the egg before he heard of it (a Farmer: his own line leads him there) learns it then, in place of his line, once.</summary>
        public const string YouFed = EggBeat;
        public const float FedFor = 5f;
        public const string ASecond = "1 point a second", OurPoints = "Your team holds the hill: " + ASecond;
        static readonly string[] TheirPoints = { "Azure holds the hill: " + ASecond, "Crimson holds the hill: " + ASecond };
        /// <summary>Who wins a point now, and what a point is; null while nobody does.</summary>
        public static string Points(HudState s)
        {
            if (s.NoHill || s.HillOpensIn > 0 || (s.Hill != HillState.Azure && s.Hill != HillState.Crimson)) return null;
            int t = s.Hill == HillState.Azure ? 0 : 1;
            return s.KaijuBlocksHill == t || (int)s.Team != t || s.OffHill ? null : OurPoints;   // round 2: on the hill, the first time it is true for him
        }

        /// <summary>The line with the key in it, for tests without the keys; null = the guide's own.</summary>
        public string FeedLine;

        WatchGap _gap;
        float _score, _egg;
        float _fed;
        bool _counted, _beat;
        float _beatFor;
        int _heard;

        /// <summary>Another player.</summary>
        public void Forget() { _heard = 0; _fed = 0f; Again(); }
        void Again() { _score = _egg = _beatFor = 0f; _counted = _beat = false; }

        /// <summary>Can he read about the points now: he sees the match and nothing is more urgent. A fight is no reason to wait: it is on the hill that he wonders. Pure.</summary>
        public static bool FreeForPoints(HudState s) =>
            s.HasPlayer && s.Alive && !s.Ended && !s.FreePlay && !s.Hatched && !s.Wins && !s.KaijuNear && s.ScoreAzure + s.ScoreCrimson > 0;

        /// <summary>Is it time for the egg? It is there to be won, food can still reach it, his hands are empty and nobody is near. Pure.</summary>
        public static bool FreeForEgg(HudState s, double matchTime, double onHill) => !s.HasFed && CalmWithAnEgg(s) && matchTime >= HillFirst && (onHill > 0 || matchTime >= HillEnough);

        /// <summary>He has just picked biomass up and the egg can still be won: the moment the egg beat is true and of use. Pure.</summary>
        public static bool BeatNow(HudState s) => s.HasPlayer && s.Alive && !s.Ended && !s.Wins && !s.KaijuNear && !s.InAFight && DemoHudWords.CanWinTheEgg(s);
        static bool CalmWithAnEgg(HudState s) =>
            s.HasPlayer && s.Alive && !s.Ended && !s.Hatched && !s.NoKaiju && !s.BerserkLocked && !s.NoBulb && !s.Wins && !s.KaijuNear && !s.InAFight && s.CarryAmount <= 0
            && s.UntilHatch > DemoHudWords.TooLateToFeed;

        /// <summary>One frame: the line, or what he has to know now. open: the line can be seen and may be taken.</summary>
        public string Step(World w, HudState s, string line, bool open, double onHill, float dt)
        {
            if (_gap.Lost(w)) Again();
            if (!open) return line;
            if (_score < ScoreFor && FreeForPoints(s) && s.Hill == w.Match.HillState && Points(s) is string points)
            {
                _score += dt;
                return points;
            }
            if (!_beat && s.CarryAmount > 0 && s.Carry == CarryKind.Biomass && BeatNow(s))
            {
                _beatFor += dt;
                if (_beatFor < NewsFor) return EggBeat;
                _beat = true;
            }
            if (!_beat && s.HasFed && _heard == 0 && _egg < 2f * NewsFor && _fed < FedFor && CalmWithAnEgg(s))
            {
                _fed += dt;
                return YouFed;
            }
            if (s.HasFed || s.CarryAmount > 0 || _heard >= Enough) return line;   // his hands are full: his line says what to do with it
            const float all = ShowFor;
            if (_egg >= all || !FreeForEgg(s, w.Match.Time, onHill)) return line;
            _egg += dt;
            if (_egg >= all && !_counted) { _counted = true; _heard++; }
            return FeedLine ?? DemoGuide.FeedTheEgg;
        }

        // ---------------------------------------------------------------- the one on the screen

        static readonly FirstLines Mine = new FirstLines();

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void NewPlayer() => Mine.Forget();

        /// <summary>The first minutes with the first jobs say it in their own steps.</summary>
        internal static string Speak(World w, HudState s, string line, bool quiet, float dt) =>
            Mine.Step(w, s, line, !quiet && GameSettings.GuideOn && !FirstMinutes.On && DemoHooks.On(w) && DemoMessages.Text == null && DemoGuide.Step != GuideStep.Hatch,
                s.HasPlayer ? w.Actors[LocalSeat.Actor].HillSeconds : 0, dt);
    }
}
