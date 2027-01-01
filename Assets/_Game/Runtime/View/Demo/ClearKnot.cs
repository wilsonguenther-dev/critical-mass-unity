using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Config;
using UnityEngine;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>
    /// A knot of fighters that can be read from above. It waits for the owners' yes; a yes is one line: <see cref="Default"/> = true.
    /// On: a painted fighter keeps his own colours on face, hair, hat and weapon, which say what he is; his pack and the broad of his back lean to
    /// his team's colour, and his cloth, his glow, the line round him, his ring and his bar are as they were. Off: team colour laid over everything
    /// that faces up. View only. Who lies over whom is <see cref="PlayerOnTop"/>.
    /// </summary>
    public static class ClearKnot
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;

        static bool? _on;
        public static bool On => _on ?? (_on = Default || FilmLooks.Asked(FilmLooks.Knot)).Value;
        /// <summary>Tests and pictures.</summary>
        public static void Set(bool on) => _on = on;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetForTests() => _on = null;

        /// <summary>Team colour over what faces up (ArtMaterials.ForTeam): none on a fighter with a painted picture, which marks his cloth itself.</summary>
        public static float TopTint(bool painted, float asItWas) => On && painted ? 0f : asItWas;

        /// <summary>The team's share on packs and backs. Blue takes more: over leather and wood it greys before it is blue.</summary>
        public const float BackAzure = 0.65f, BackCrimson = 0.45f;
        public static float BackTint(TeamId team, bool painted) => !On || !painted ? 0f : team == TeamId.Azure ? BackAzure : BackCrimson;

        /// <summary>Resources path of the picture that says where his pack and his back are; beside his base map, with the same places.</summary>
        public static string BackOf(string baseMap) => baseMap == null || !baseMap.EndsWith("_Base") ? null : baseMap.Substring(0, baseMap.Length - 5) + "_Back";
    }
}
