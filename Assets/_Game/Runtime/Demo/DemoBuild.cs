namespace CriticalMass.Runtime.Demo
{
    /// <summary>
    /// True in the demo player: Build.cs -demoBuild adds the scripting define CM_DEMO_BUILD for that one build. Menus read
    /// <see cref="On"/> to show the short demo menu. It never changes a rule: a match's rules come from its mode.
    /// </summary>
    public static class DemoBuild
    {
#if CM_DEMO_BUILD
        const bool Compiled = true;
#else
        const bool Compiled = false;
#endif
        /// <summary>This is the demo build. Settable so tests and the Editor can look at the demo's menus.</summary>
        public static bool On = Compiled;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay() => On = Compiled;
    }
}
