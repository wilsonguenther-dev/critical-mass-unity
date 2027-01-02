using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The banner when the lead changes hands, and the one line that says what the egg is for. Both come with HatchMoment. Pure but for Tick.
    /// </summary>
    public static class LeadNews
    {
        /// <summary>From one such banner to the next (match seconds), and how many points ahead is a lead.</summary>
        public const double Every = 10, Ahead = 1;
        public const float Seconds = 3f, EggSeconds = 5f;
        public const string EggIsFor = "Feed the egg most: its kaiju fights for your team";

        static readonly string[] Takes = { "Azure takes the lead", "Crimson takes the lead" };
        public static string Words(TeamId t) => Takes[t == TeamId.Azure ? 0 : 1];

        /// <summary>Remembers who led last and when it was said.</summary>
        public struct Watch
        {
            int _led;
            double _said;
            bool _any;

            /// <summary>diff: Azure's points less Crimson's. The side to name now, or null. The first lead of a match is nobody's loss and is not
            /// named; a lead that changes back before its turn comes is not either.</summary>
            public TeamId? Step(double diff, double now)
            {
                int leads = diff >= Ahead ? 1 : diff <= -Ahead ? -1 : 0;
                if (leads == 0 || leads == _led) return null;
                if (_led == 0) { _led = leads; return null; }
                if (_any && now - _said < Every) return null;
                _led = leads;
                _said = now;
                _any = true;
                return leads > 0 ? TeamId.Azure : TeamId.Crimson;
            }
        }

        static Watch _watch;
        static World _for;
        static int _tick;
        static bool _eggTold;

        internal static void Tick(World w)
        {
            View.Demo.HatchMoment.See(w);
            if (!ReferenceEquals(w, _for) || w.Tick < _tick) { _for = w; _watch = default; _eggTold = false; }
            _tick = w.Tick;
            if (!View.Demo.HatchMoment.Now || w.Match.Phase != MatchPhase.Playing) return;
            TeamId? leads = _watch.Step(w.Match.HillSeconds.Azure - w.Match.HillSeconds.Crimson, w.Match.Time);
            if (leads.HasValue) DemoMessages.Say(Words(leads.Value), Urgency.News, Seconds, null, Game.Shout.LeadChange);
            if (_eggTold || w.Match.Hatched || !(View.Demo.HatchMoment.Left(w, 0) < View.Demo.HatchStory.StirFrom)) return;
            _eggTold = true;
            if (View.Demo.HatchMoment.Leans(w) == KaijuState.Berserk) return;   // it will be nobody's, and that has its own banner
            DemoMessages.Say(EggIsFor, Urgency.Tip, EggSeconds, Ui.UiIcons.EggFor(Ui.UiIcons.Egg, View.Art.NewKaijuEgg.Purple(w)));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _for = null; _watch = default; _eggTold = false; _tick = 0; }
    }
}
