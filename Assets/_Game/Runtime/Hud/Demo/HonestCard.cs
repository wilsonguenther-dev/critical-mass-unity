using System;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The kaiju's card never promises it gets up again when the whistle comes first. Always on: a false sentence is a plain
    /// repair. Down for longer than the match has left (or exactly as long: it would get up on the whistle itself, as
    /// DemoHooks.DownToTheEnd says in the sim) the card says "The match ends first" and its clock stops at the match's own clock;
    /// in every other case the words and the clock are today's. Pure; DemoHudView asks it.
    /// </summary>
    public static class HonestCard
    {
        /// <summary>It is down, the match ends by itself, and the whistle comes before it gets up (or with it).</summary>
        public static bool DownToTheEnd(double downFor, double clockLeft, bool freePlay) => !freePlay && downFor > 0 && downFor >= clockLeft;

        /// <summary>The note under "Down for": today's "Then it gets up again" unless the match ends first.</summary>
        public static string Note(double downFor, double clockLeft, bool freePlay) =>
            DownToTheEnd(downFor, clockLeft, freePlay) ? DemoHudWords.NotBack : DemoHudWords.WillBeBack;

        /// <summary>The seconds the card counts down: never past the whistle.</summary>
        public static double Clock(double downFor, double clockLeft, bool freePlay) =>
            DownToTheEnd(downFor, clockLeft, freePlay) ? Math.Max(0, clockLeft) : downFor;
    }
}
