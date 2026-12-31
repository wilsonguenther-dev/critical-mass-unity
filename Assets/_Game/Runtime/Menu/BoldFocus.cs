using UnityEngine;

namespace CriticalMass.Runtime.Menu
{
    /// <summary>
    /// How the bold menus and the match boards mark the chosen item. It waits for the owners' yes. A yes is one line:
    /// <see cref="Default"/> = true.
    /// <para>Off, the approved picture: a gold bar at the left end of what is pointed at, a cream ring for the keys and a
    /// controller only (20 px, 11 on small buttons, 9 on the match boards), nothing grows, and the open tab is gold.</para>
    /// <para>On: one 6 px cream outline for every device, the chosen item 4 % larger, and the open tab underlined.</para>
    /// Only the look: how a controller walks the pages is the same with both.
    /// </summary>
    public static class BoldFocus
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;

        /// <summary>The new look is in use. Changed only by tests and in the Editor, before a screen is built.</summary>
        public static bool On = Default;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => On = Default;
    }
}
