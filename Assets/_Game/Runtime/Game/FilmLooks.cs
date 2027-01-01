using System;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// Looks that wait for the owners' yes, turned on for one film by the command line, so that both can be filmed from one build.
    /// They count only when a film runs (-demoTour or -worldTour is there too): a player's own start is never changed by them.
    /// Read once at the start, before a world is built.
    /// </summary>
    public static class FilmLooks
    {
        public const string Egg = "-newEgg", Lime = "-limeCrystals", Fear = "-frightenedBaby", Loads = "-heavyLoads", Hatch = "-hatchMoment";

        public static bool Asked(string look) => Asked(Environment.GetCommandLineArgs(), look);

        /// <summary>Pure form (tests).</summary>
        public static bool Asked(string[] args, string look) =>
            args != null && Has(args, look) && (Has(args, DemoTour.Flag) || Has(args, WorldTour.Flag));

        static bool Has(string[] args, string flag) => Array.Exists(args, a => a != null && string.Equals(a.Trim(), flag, StringComparison.OrdinalIgnoreCase));
    }
}
