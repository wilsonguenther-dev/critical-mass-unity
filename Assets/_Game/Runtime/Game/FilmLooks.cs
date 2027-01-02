using System;
using System.Collections.Generic;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// One look turned on or off for one film by the command line, so that both can be filmed from one build. A look that still waits
    /// for the owners' yes is turned on by its own flag; one that has its yes is taken away with <c>-without</c> and its name, as often
    /// as wanted: <c>-without waterLight -without boldFocus</c>, or <c>-without waterLight,boldFocus</c>. Its old flag may stay; it
    /// changes nothing any more, and -without wins over it.
    /// Both count only when a film runs (-demoTour or -worldTour is there too): a player's own start is never changed by them.
    /// Read once at the start, before a world is built.
    /// </summary>
    public static class FilmLooks
    {
        public const string Egg = "-newEgg", Lime = "-limeCrystals", Fear = "-frightenedBaby", Loads = "-heavyLoads", Focus = "-boldFocus", Hatch = "-hatchMoment", Side = "-kaijuSide", Knot = "-clearKnot", OnTop = "-playerOnTop", Me = "-findMe", Weak = "-weakWalls";
        public const string Number = "-yourNumber", Free = "-hillFree", Nest = "-guardNest";
        public const string WithoutFlag = "-without";

        /// <summary>The looks that have the owners' yes and can be taken away for a film. A name after -without is one of these, without its dash.</summary>
        public static readonly string[] Approved =
        {
            Hud.MatchScreenTwo.Flag, Egg, View.Dressing.WaterLight.Flag, Focus, Fear, Lime, View.Dressing.WorldPolish2.Flag,
        };

        public static bool Asked(string look) => Asked(Environment.GetCommandLineArgs(), look);

        /// <summary>Pure form (tests).</summary>
        public static bool Asked(string[] args, string look) =>
            args != null && Has(args, look) && Film(args);

        /// <summary>This film is to be made without this look (its flag).</summary>
        public static bool Without(string look) => Without(Environment.GetCommandLineArgs(), look);

        /// <summary>Pure form (tests).</summary>
        public static bool Without(string[] args, string look)
        {
            if (args == null || !Film(args)) return false;
            foreach (string name in Names(args)) if (string.Equals(name, look.TrimStart('-'), StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>In use from the start: it has its yes or a film asks for it, and no film is made without it.</summary>
        public static bool InUse(bool yes, string look) => (yes || Asked(look)) && !Without(look);

        /// <summary>The names after -without that no approved look has: a film that misspells one would show what it says it leaves out.</summary>
        public static List<string> Unknown(string[] args)
        {
            var bad = new List<string>();
            if (args == null || !Film(args)) return bad;
            foreach (string name in Names(args))
                if (!Array.Exists(Approved, a => string.Equals(a.TrimStart('-'), name, StringComparison.OrdinalIgnoreCase))) bad.Add(name);
            return bad;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Say()
        {
            List<string> bad = Unknown(Environment.GetCommandLineArgs());
            if (bad.Count > 0) Debug.LogError("[CM.FilmLooks] " + WithoutFlag + ": no look is called '" + string.Join("', '", bad) + "'; this film shows it");
        }

        static IEnumerable<string> Names(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == null || !string.Equals(args[i].Trim(), WithoutFlag, StringComparison.OrdinalIgnoreCase)) continue;
                string names = i + 1 < args.Length && args[i + 1] != null ? args[i + 1].Trim() : "";
                if (names.StartsWith("-", StringComparison.Ordinal)) names = "";   // the next flag: nothing was named
                foreach (string name in names.Split(',')) yield return name.Trim();
            }
        }

        static bool Film(string[] args) => Has(args, DemoTour.Flag) || Has(args, WorldTour.Flag);

        static bool Has(string[] args, string flag) => Array.Exists(args, a => a != null && string.Equals(a.Trim(), flag, StringComparison.OrdinalIgnoreCase));
    }
}
