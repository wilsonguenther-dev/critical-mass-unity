using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// The game's own time measurements in the log: "[CM.Results] ..." and "[CM.Freeze] ...". Written by every player (the films and the
    /// Windows run are judged by them), never in the editor, the way the [CM.Load] and [CM.Pace] lines always were: there they time the
    /// test machine, and a test that allows no unexpected line would fail on them. For measurements only; a fault goes to Debug.Log* itself.
    /// </summary>
    public static class MeasuredLine
    {
        /// <summary>Whether such a line is written here (pure).</summary>
        public static bool WrittenIn(bool editor) => !editor;

        public static void Log(string line)
        {
            if (WrittenIn(Application.isEditor)) Debug.Log(line);
        }

        public static void Warn(string line)
        {
            if (WrittenIn(Application.isEditor)) Debug.LogWarning(line);
        }
    }
}
