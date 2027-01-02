using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The switch for the race round the egg; it waits for the owners' yes, because it changes the approved egg box. A yes is one line:
    /// <see cref="Default"/> = true. On: the box shows one bar in both teams' colours with both numbers in it, each team's name over its own
    /// end and "leads" beside the one in front; when the lead flips it says so, and so does the line of news; in the last ten seconds it says
    /// who gets the kaiju now. Off: "Azure fed it more", as approved. It needs <see cref="MatchScreenTwo"/>. View only.
    /// </summary>
    public static class EggRace
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;
        public const string Flag = "-eggRace";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool? _asked;
        public static bool On => MatchScreenTwo.On && (Override ?? (_asked ?? (_asked = FilmLooks.InUse(Default, Flag))).Value);

        /// <summary>The box is this much taller than the approved 118: the race has a row of its own.</summary>
        public const float BoxH = 150f;
        public const float BarX = 100f, BarY = 74f, BarW = 222f, BarH = 28f;
        /// <summary>The shorter part always has room for its own number (one load of food counts 10, so there are three figures).</summary>
        public const float Least = 66f;
        /// <summary>How long the box says that the lead has flipped (match seconds).</summary>
        public const double FlipSeconds = 3;
        public const float NewsSeconds = 2.5f;

        /// <summary>Azure's part of the bar.</summary>
        public static float Part(double azure, double crimson) =>
            azure + crimson > 0 ? Mathf.Clamp((float)(BarW * azure / (azure + crimson)), Least, BarW - Least) : BarW * 0.5f;

        /// <summary>The number in a team's part. Two that round to the same while one is ahead are told apart in tenths.</summary>
        public static string Number(double mine, double other)
        {
            int a = Mathf.RoundToInt((float)mine);
            return mine == other || a != Mathf.RoundToInt((float)other) ? NumberCache.Int(a) : mine.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }

        static readonly string[] Leads = { "Azure leads", "Crimson leads" }, Front = { "Azure in front!", "Crimson in front!" },
            Gets = { "Azure gets it now", "Crimson gets it now" }, News = { "Azure is ahead at the egg", "Crimson is ahead at the egg" };
        public const string NobodyGets = "Nobody gets it now", Wild = "It will attack all";

        /// <summary>Over a team's end of the bar. now = whose the egg would be this moment, by the rules' own answer.</summary>
        public static string Name(TeamId t, KaijuState now) => now == Of(t) ? Leads[(int)t] : DemoHudWords.TeamName(t);

        static KaijuState Of(TeamId t) => t == TeamId.Azure ? KaijuState.Azure : KaijuState.Crimson;

        /// <summary>The one sentence that takes the place of the two names, or null. last = the last ten seconds.</summary>
        public static string Line(KaijuState now, bool last, TeamId? flipped)
        {
            if (now == KaijuState.Berserk) return Wild;
            if (last) return now == KaijuState.Azure ? Gets[0] : now == KaijuState.Crimson ? Gets[1] : NobodyGets;
            return flipped.HasValue ? Front[(int)flipped.Value] : null;
        }

        public static string Ahead(TeamId t) => News[(int)t];

        /// <summary>Whose the egg would be now, from what the box knows; the same order as the rules (Kaiju.ResolveHatch).</summary>
        public static KaijuState Now(double azure, double crimson, bool locked) =>
            locked ? KaijuState.Berserk : azure > crimson ? KaijuState.Azure : crimson > azure ? KaijuState.Crimson : KaijuState.Neutral;

        /// <summary>Sees the lead go from one team to the other. The first lead of a match is nobody's loss and is no flip.</summary>
        public struct Flip
        {
            int _lead;
            double _at, _seen;
            bool _any;

            /// <summary>Who has just come to the front, for FlipSeconds, or null.</summary>
            public TeamId? Step(double azure, double crimson, double now)
            {
                if (now < _seen) this = default;   // another match
                _seen = now;
                int l = azure > crimson ? 1 : crimson > azure ? 2 : 0;
                if (l != 0 && l != _lead)
                {
                    if (_lead != 0) { _any = true; _at = now; }
                    _lead = l;
                }
                return _any && l == _lead && now - _at < FlipSeconds ? (TeamId?)(l == 1 ? TeamId.Azure : TeamId.Crimson) : null;
            }
        }

        static LeadNews.Watch _watch;
        static World _for;
        static int _tick;

        /// <summary>Once a frame: a flip is said on the line of news too, where the player looks while he fights; at most once in
        /// LeadNews.Every seconds, and never after it has flipped back.</summary>
        public static void Tick(World w)
        {
            if (!ReferenceEquals(w, _for) || w.Tick < _tick) { _for = w; _watch = default; }
            _tick = w.Tick;
            KaijuState now = !On || w.Match.Hatched || w.Match.Phase != MatchPhase.Playing ? KaijuState.Egg : Kaiju.ResolveHatch(w.Match);
            if (now != KaijuState.Azure) DemoMessages.Drop(News[0]);
            if (now != KaijuState.Crimson) DemoMessages.Drop(News[1]);
            if (now != KaijuState.Azure && now != KaijuState.Crimson) return;
            TeamId? t = _watch.Step(w.Match.Allegiance.Azure - w.Match.Allegiance.Crimson, w.Match.Time);
            if (t.HasValue) DemoMessages.Say(Ahead(t.Value), Urgency.News, NewsSeconds, UiIcons.EggFor(UiIcons.Egg, View.Art.NewKaijuEgg.Purple(w)), Shout.LeadChange);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Override = null; _asked = null; _for = null; _watch = default; _tick = 0; }
    }
}
