namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// When the egg box says what its "Wild 4%" is, in the place of its last line: the first time the number moves in a match, and again when it has risen by a
    /// good piece. Four players in a row could not say whose share it was. Pure: no World and no engine.
    /// What it says is fixed when it starts (Line): the side that brought dark crystals to the egg since it was last told, or, when nobody
    /// did (food, water or the demo tools moved it), what the number means. A player who watched "Wild" jump could not tell why.
    /// </summary>
    public sealed class WildNews
    {
        public const double ReadSeconds = 8;
        /// <summary>Food moves it by a point or two; a load of dark crystals by many.</summary>
        public const int Jump = 10;

        int _told;
        double _left, _last, _azureAt, _crimsonAt;

        /// <summary>Who brought the dark crystals, in WildMeans's place and no longer than it may be (the egg box's last line).</summary>
        public const string AzureCrystals = "Azure fed crystals", CrimsonCrystals = "Crimson fed crystals", BothCrystals = "Both fed crystals";

        /// <summary>The line for who brought crystals since the last telling; nobody: what the number means.</summary>
        public static string CrystalsFrom(bool azure, bool crimson) =>
            azure && crimson ? BothCrystals : azure ? AzureCrystals : crimson ? CrimsonCrystals : DemoHudWords.WildMeans;

        /// <summary>The words while Step says yes: CrystalsFrom, chosen at the moment the news began.</summary>
        public string Line { get; private set; } = DemoHudWords.WildMeans;

        /// <summary>One frame, with no count of crystals: the line can only say what the number means.</summary>
        public bool Step(int number, bool shown, double matchTime) => Step(number, shown, matchTime, 0, 0);

        /// <summary>One frame: does the line say it now? shown = the box is there and he is alive to read it. azureCrystals and
        /// crimsonCrystals = the dark crystals each side has brought to the egg this match (MatchState.Delivered[side].Corruption).</summary>
        public bool Step(int number, bool shown, double matchTime, double azureCrystals, double crimsonCrystals)
        {
            if (matchTime < _last) { _told = 0; _left = 0; _azureAt = 0; _crimsonAt = 0; }   // another match
            if (azureCrystals < _azureAt) _azureAt = 0;   // the match's count started again
            if (crimsonCrystals < _crimsonAt) _crimsonAt = 0;
            double dt = matchTime - _last;
            _last = matchTime;
            if (!shown || number <= 0) return false;
            if (_left > 0) _left -= dt;
            if (_told == 0 || number >= _told + Jump)
            {
                _told = number;
                _left = ReadSeconds;
                Line = CrystalsFrom(azureCrystals > _azureAt, crimsonCrystals > _crimsonAt);
                _azureAt = azureCrystals;
                _crimsonAt = crimsonCrystals;
            }
            return _left > 0;
        }
    }
}
