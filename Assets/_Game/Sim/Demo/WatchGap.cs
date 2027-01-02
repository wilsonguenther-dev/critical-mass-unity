// Demo tools: for whatever remembers something from one look at the match to the next.
namespace CriticalMass.Sim.Core
{
    /// <summary>
    /// A cue that is not asked for a while cannot see that its moment has passed, so it must not go on from where it was: "Jump now" of one stomp stood at the start of the
    /// next, because nobody had asked in between. This says so at the next look: another match, the same one begun again, or longer than MostSeconds since the last one.
    /// </summary>
    public struct WatchGap
    {
        /// <summary>Real seconds. A slow picture looks a few times a second and is no gap.</summary>
        public const double MostSeconds = 0.5;

        World _w;
        int _tick;

        /// <summary>Once at every look: true = forget what you remember.</summary>
        public bool Lost(World w)
        {
            bool lost = w != _w || w.Tick < _tick || w.Tick - _tick > MostSeconds * w.Config.SimHz * w.Dur.Pace;
            _w = w;
            _tick = w.Tick;
            return lost;
        }
    }
}
