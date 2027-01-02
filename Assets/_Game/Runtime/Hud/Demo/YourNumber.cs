using CriticalMass.Runtime.Game;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The gold "YOU" beside the number of the player's own side in the score box. It changes a box the owners approved, so it waits for their yes: <see cref="Default"/> = true.
    /// </summary>
    public static class YourNumber
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;

        static bool? _on;
        public static bool On => _on ?? (_on = Default || FilmLooks.Asked(FilmLooks.Number)).Value;
        /// <summary>Tests and pictures.</summary>
        public static void Set(bool on) => _on = on;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests() => _on = null;
    }
}
