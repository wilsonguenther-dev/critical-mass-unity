using UnityEngine;

namespace CriticalMass.Runtime.Menu
{
    /// <summary>
    /// How the bold menus and the match boards mark the chosen item. The owners said yes to the new look on
    /// 2026-12-31; the one before it is <see cref="Default"/> = false, or a film started with -without boldFocus.
    /// <para>Off, the picture before it: a gold bar at the left end of what is pointed at, a cream ring for the keys and a
    /// controller only (20 px, 11 on small buttons, 9 on the match boards), nothing grows, and the open tab is gold.</para>
    /// <para>On: one 6 px cream outline for every device, the chosen item 4 % larger, and the open tab underlined.</para>
    /// Only the look: how a controller walks the pages is the same with both.
    /// </summary>
    public static class BoldFocus
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = true;

        /// <summary>The new look is in use. Changed only by tests, in the Editor and by a film's command line (FilmLooks), before a screen is built.</summary>
        public static bool On = Default;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => On = Game.FilmLooks.InUse(Default, Game.FilmLooks.Focus);
    }
}
