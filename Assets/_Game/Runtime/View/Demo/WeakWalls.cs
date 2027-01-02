using CriticalMass.Runtime.Game;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// What can be broken carries one sign, the same on a wall of the map, a Builder's wall and a pillar that can be knocked over (WallDamage.WeakSign);
    /// rock beside them that never breaks loses the joints of laid stone (Dressing.GrownStone). It waits for the owners' yes; a yes is one line:
    /// <see cref="Default"/> = true. View only, and made with the meshes when the world is built: nothing of it is made or asked during a match.
    /// </summary>
    public static class WeakWalls
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;

        static bool? _on;
        public static bool On => _on ?? (_on = Default || FilmLooks.Asked(FilmLooks.Weak)).Value;
        /// <summary>Tests and pictures, before a world is built.</summary>
        public static void Set(bool on) => _on = on;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests() => _on = null;
    }
}
