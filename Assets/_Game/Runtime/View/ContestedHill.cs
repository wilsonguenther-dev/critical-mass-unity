using System;

namespace CriticalMass.Runtime.View
{
    /// <summary>
    /// Both teams stand on the hill and nobody scores: the ring carries both teams' colours in turn, the sign HitLooks2 already has for it,
    /// without the rest of HitLooks2. Today the ring of a contested hill looks like the ring of an empty one, and its warm stone reads as
    /// gold, which is the player's own colour. A new look, so it waits for a yes: OFF unless the game is started with
    /// <c>-contestedHill</c>. It is read while the world is made: a change shows with the next match.
    /// </summary>
    public static class ContestedHill
    {
        public const string Flag = "-contestedHill";
        /// <summary>The owners' yes: true turns it on for everyone.</summary>
        public const bool Default = false;

        static bool _on, _parsed;
        public static bool On
        {
            get
            {
                if (!_parsed) { _on = Default || Parse(Environment.GetCommandLineArgs()); _parsed = true; }
                return _on;
            }
        }
        public static bool Parse(string[] args) => args != null && Array.IndexOf(args, Flag) >= 0;
        /// <summary>The films and the tests; the world must be built again afterwards.</summary>
        public static void Set(bool on) { _on = on; _parsed = true; }

        /// <summary>The ring has the sign: by this switch or with all of HitLooks2.</summary>
        public static bool Shown => On || HitLooks2.On;
    }
}
