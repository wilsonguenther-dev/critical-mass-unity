using CriticalMass.Runtime.Game;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The switch for the way to the hill in the world itself; it waits for the owners' yes, because it changes what the world looks like. A yes is
    /// one line: <see cref="Default"/> = true. On: large painted arrowheads lie on the ground from his feet along the way to the hill, and a tall banner in the
    /// colour of whoever holds it stands at the hill, until he has been there once; then only the mark at the screen's edge is left. They come back when
    /// he gets no nearer for HillLead.Patience seconds while the line sends him there. Off: the line with its arrow and the mark alone. View only (HillTrailView).
    /// </summary>
    public static class HillTrail
    {
        public const bool Default = false;
        public const string Flag = "-hillTrail";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool? _asked;
        public static bool On => Override ?? (_asked ?? (_asked = FilmLooks.InUse(Default, Flag))).Value;

        /// <summary>Is it on the ground now? It waits for the line: whoever is sent to a bulb or away from a wild kaiju has no second way under his feet. Pure.</summary>
        public static bool Due(bool on, bool playing, bool alive, bool shows, bool leads) => on && playing && alive && shows && leads;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _asked = null;
        }
    }
}
