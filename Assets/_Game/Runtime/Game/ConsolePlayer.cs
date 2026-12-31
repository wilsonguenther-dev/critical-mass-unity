namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// The living-room console player (tools/console). Constants, so on Windows, macOS and in the Editor every check of
    /// <see cref="On"/> is compiled away and those players stay as they were.
    /// </summary>
    public static class ConsolePlayer
    {
#if UNITY_WSA && !UNITY_EDITOR
        public const bool On = true;
#else
        public const bool On = false;
#endif
        /// <summary>The picture the game asks for, on every television.</summary>
        public const int Width = 1920, Height = 1080;
        /// <summary>The frame limit until the player picks another one in Settings.</summary>
        public const int FrameCap = 30;
    }
}
