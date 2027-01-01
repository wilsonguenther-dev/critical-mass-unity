using CriticalMass.Runtime.Game;
using UnityEngine;

namespace CriticalMass.Runtime.View.Art
{
    /// <summary>
    /// The switch for the egg on the shrine, sandbox matches only. On: the painted stone egg, which cracks, bursts and turns purple with
    /// the corruption. Off: the blue one, exactly as it was; the painted one is then never built or drawn. It waits for the owners'
    /// yes. A yes is one line: <see cref="Default"/> = true. Its small pictures (egg box, map, messages, results) go with it: NewMenuPictures.Uses.
    /// </summary>
    public static class NewKaijuEgg
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;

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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => On = Default || FilmLooks.Asked(FilmLooks.Egg);
    }
}
