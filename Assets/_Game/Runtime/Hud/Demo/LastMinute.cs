using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// "One minute left" on the line of news: once a match, when the clock on the screen says 1:00. It comes from that clock and not from the
    /// voice: the voice waits for the line before it, its banner waited for the banner before it on top of that, and with the subtitles
    /// off there was none. The line is kept free for it, as it is for the egg's last ten seconds.
    /// </summary>
    public static class LastMinute
    {
        public const string Words = "One minute left";
        /// <summary>Real seconds on the clock: it is said from here on, and after Gone it would not be true any more.</summary>
        public const double From = 60, Gone = 52;
        public const float Seconds = 4f;

        static World _for;
        static bool _told;

        /// <summary>Once a frame. True while no other banner may start, because this one is close.</summary>
        public static bool Tick(World w)
        {
            if (w.Match.Phase != MatchPhase.Playing || DemoHooks.FreePlay(w) || MatchSpeed.ToReal(w.Config.MatchSeconds) <= From) return false;
            double left = MatchSpeed.ToReal(w.Config.MatchSeconds - w.Match.Time);
            if (!ReferenceEquals(w, _for) || left > From + 1) { _for = w; _told = false; }
            if (left <= Gone) DemoMessages.Drop(Words);
            if (left > From) return left <= From + DemoMessages.BannerGap + 0.5;   // a little more, so that the gap is surely over at 1:00
            if (_told || left <= Gone) return false;
            _told = true;
            DemoMessages.Say(Words, Urgency.Alarm, Seconds, null, Shout.LastMinute);
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _for = null; _told = false; }
    }
}
