using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Art
{
    /// <summary>
    /// The switch for the egg on the shrine, sandbox matches only. On: the painted stone egg, which cracks, bursts and turns purple with
    /// the corruption. Off: the blue one, exactly as it was; the painted one is then never built or drawn. The owners said yes on
    /// 2026-12-31; the blue one is <see cref="Default"/> = false, or a film started with -without newEgg. Its small pictures (egg box, map, messages, results) go with it: NewMenuPictures.Uses.
    /// </summary>
    public static class NewKaijuEgg
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = true;

        /// <summary>The painted egg is in use. Changed by tests, and by a film's command line (FilmLooks), before the world is built.</summary>
        public static bool On
        {
            get => _on;
            set
            {
                if (_on == value) return;
                _on = value;
                Menu.NewMenuPictures.Forget();
            }
        }

        static bool _on = Default;

        /// <summary>The corruption (0..1) from which the egg's small pictures are the purple ones. The purple climbs up the egg on the shrine;
        /// here it has covered half of what the match camera sees of it, and the glowing heart.</summary>
        public const double PurpleFrom = 0.5;

        /// <summary>The egg on the shrine of this match is more purple than green. Never with the old egg, which stays as it is.</summary>
        public static bool Purple(World w) => _on && DemoHooks.On(w) && Purple(DemoHooks.CorruptionNumber(w));

        /// <summary>The same for a corruption of 0 to 100 (CorruptionMax), as the egg box counts it.</summary>
        public static bool Purple(int corruption) => _on && corruption >= PurpleFrom * DemoHooks.CorruptionMax;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => On = FilmLooks.InUse(Default, FilmLooks.Egg);
    }
}
