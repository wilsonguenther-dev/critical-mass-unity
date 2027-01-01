namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// When the egg box says what its "Wild 4%" is, in the place of its last line: the first time the number moves in a match, and again when it has risen by a
    /// good piece. Four players in a row could not say whose share it was. Pure: no World and no engine.
    /// </summary>
    public sealed class WildNews
    {
        public const double ReadSeconds = 8;
        /// <summary>Food moves it by a point or two; a load of dark crystals by many.</summary>
        public const int Jump = 10;

        int _told;
        double _left, _last;

        /// <summary>One frame: does the line say it now? shown = the box is there and he is alive to read it.</summary>
        public bool Step(int number, bool shown, double matchTime)
        {
            if (matchTime < _last) { _told = 0; _left = 0; }   // another match
            double dt = matchTime - _last;
            _last = matchTime;
            if (!shown || number <= 0) return false;
            if (_left > 0) _left -= dt;
            if (_told == 0 || number >= _told + Jump)
            {
                _told = number;
                _left = ReadSeconds;
            }
            return _left > 0;
        }
    }
}
