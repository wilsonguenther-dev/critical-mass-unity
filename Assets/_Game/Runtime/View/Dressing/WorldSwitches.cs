using System;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>One change of the world finish work (demo/world-look), each with its own off switch.</summary>
    [Flags]
    public enum WorldSwitch
    {
        None = 0,
        /// <summary>Step 1: models face the way the layout means them.</summary>
        Turn = 1,
        /// <summary>Step 1: the ground gets its path map.</summary>
        Paths = 2,
        /// <summary>Step 1: the two darker leaf tones as authored.</summary>
        Leaves = 4,
        /// <summary>Step 2: the painted ground, the flat plates painted in.</summary>
        Ground = 8,
        /// <summary>Step 3: brush strokes and cracks on stone, wood and cliff.</summary>
        Grain = 16,
        /// <summary>Step 4: the soft dark seam where things meet the ground.</summary>
        Shade = 32,
        /// <summary>Step 5: fuller tree and bush crowns (Medium and High).</summary>
        Crowns = 64,
        /// <summary>Step 6: paler, scuffed bevels on stone and wood.</summary>
        Edges = 128,
        /// <summary>Step 6: grass over the cliff lip, rock layers, paler with depth.</summary>
        Cliff = 256,
        /// <summary>Step 6: streaks and foam on the waterfalls.</summary>
        Water = 512,
        /// <summary>Step 6: soft patches in the sea of cloud.</summary>
        Clouds = 1024,
        /// <summary>Step 6: scenery lines in a dark version of their own colour.</summary>
        Lines = 2048,
        /// <summary>Step 7: more sway in leaves and grass, rippling cloth, drifting clouds, grass round the feet on Low.</summary>
        Life = 4096,
        /// <summary>Nothing tall hides a fighter: small stones on the hill, the arch round the egg, low crystals, the fade.</summary>
        Clear = 8192,
        /// <summary>The corruption island looks corrupted, and a purple stain round the egg grows with the corruption number.</summary>
        Corrupt = 16384,
        /// <summary>A fighter's inside lines are dark; only the line round the outside has the team's colour.</summary>
        Fighters = 32768,
        All = Turn | Paths | Leaves | Ground | Grain | Shade | Crowns | Edges | Cliff | Water | Clouds | Lines | Life | Clear | Corrupt | Fighters,
    }

    /// <summary>
    /// World finish: every step is ON by default and can be turned off alone, so a before / after picture or timing run can say
    /// what each one does and costs. Read once from the command line: <c>-worldOff turn,paths,leaves,ground,grain,shade,crowns,edges,cliff,water,clouds,lines,life,clear,corrupt,fighters</c> (any comma list, or
    /// <c>all</c>; a bare <c>-worldOff</c> = all). View only: nothing here reaches the simulation or a checksum.
    /// </summary>
    public static class WorldSwitches
    {
        public const string Flag = "-worldOff";

        private static WorldSwitch _off;
        private static bool _parsed;

        /// <summary>The switches turned off on this run.</summary>
        public static WorldSwitch Off
        {
            get
            {
                if (!_parsed)
                {
                    _off = Parse(Environment.GetCommandLineArgs());
                    _parsed = true;
                }
                return _off;
            }
        }

        public static bool On(WorldSwitch s) => (Off & s) == 0;

        /// <summary>The switches a command line turns off (pure; tests).</summary>
        public static WorldSwitch Parse(string[] args)
        {
            if (args == null) return WorldSwitch.None;
            int i = Array.IndexOf(args, Flag);
            if (i < 0) return WorldSwitch.None;
            if (i + 1 >= args.Length || args[i + 1].StartsWith("-", StringComparison.Ordinal)) return WorldSwitch.All;
            return ParseList(args[i + 1]);
        }

        /// <summary>One comma list (case and spaces ignored; unknown names ignored).</summary>
        public static WorldSwitch ParseList(string list)
        {
            WorldSwitch off = WorldSwitch.None;
            if (string.IsNullOrEmpty(list)) return off;
            foreach (string raw in list.Split(','))
                if (Enum.TryParse(raw.Trim(), true, out WorldSwitch s) && (s & ~WorldSwitch.All) == 0) off |= s;
            return off;
        }

        /// <summary>Tests and capture tools: force the off set. Applies to the next world build.</summary>
        public static void Set(WorldSwitch off)
        {
            _off = off;
            _parsed = true;
            Apply();
        }

        /// <summary>Reads the command line again.</summary>
        public static void ResetForTests()
        {
            _parsed = false;
            Apply();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            WorldDresser.FacesLayout = On(WorldSwitch.Turn);
            WorldDresser.KeepsFloorClear = On(WorldSwitch.Clear);
            if (Off != WorldSwitch.None) Debug.Log("[CM.World] off: " + Off + " (" + Flag + ")");
        }
    }
}
