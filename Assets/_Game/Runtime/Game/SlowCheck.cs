using System.Diagnostics;
using System.Globalization;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// Times the parts of the governor's half-second check and names the slow one. Most of the short pauses measured on the
    /// 8 GB M1 Air fell on that check, but the frame record could not say which of its questions was slow to be answered.
    /// </summary>
    public sealed class SlowCheck
    {
        public const int Power = 0, Quality = 1, Display = 2, Window = 3;
        static readonly string[] Names = { "title, input and power", "quality", "display", "window" };
        /// <summary>A check this long is written down, at most this many times a run.</summary>
        public const double LimitMs = 8.0;
        public const int MaxLines = 40;

        readonly double[] _ms = new double[Names.Length];
        long _last;
        int _lines;

        public void Begin() => _last = Stopwatch.GetTimestamp();

        public void Mark(int part)
        {
            long now = Stopwatch.GetTimestamp();
            Add(part, (now - _last) * 1000.0 / Stopwatch.Frequency);
            _last = now;
        }

        /// <summary>A part took this long (Mark; tests).</summary>
        public void Add(int part, double ms) => _ms[part] = ms;

        /// <summary>The line to log for a slow check, else null (no text is made then).</summary>
        public string End()
        {
            double sum = 0;
            for (int i = 0; i < _ms.Length; i++) sum += _ms[i];
            if (sum < LimitMs || _lines >= MaxLines) return null;
            _lines++;
            string line = "slow check " + sum.ToString("0.0", CultureInfo.InvariantCulture) + " ms:";
            for (int i = 0; i < _ms.Length; i++)
                line += (i > 0 ? ", " : " ") + Names[i] + " " + _ms[i].ToString("0.0", CultureInfo.InvariantCulture);
            return line;
        }
    }
}
