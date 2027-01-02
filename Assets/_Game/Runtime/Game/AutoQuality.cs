using System;
using System.Globalization;

namespace CriticalMass.Runtime.Game
{
    /// <summary>What the machine says about itself (nothing personal: no names, no folders).</summary>
    public readonly struct MachineFacts
    {
        public readonly string Gpu;
        public readonly int GpuMb, RamMb, Cores;

        public MachineFacts(string gpu, int gpuMb, int ramMb, int cores)
        {
            Gpu = gpu ?? "";
            GpuMb = gpuMb;
            RamMb = ramMb;
            Cores = cores;
        }
    }

    /// <summary>A short look at the real picture: typical (median) milliseconds. GpuMs 0 = this machine cannot tell.</summary>
    public readonly struct FrameLook
    {
        public readonly double FrameMs, GpuMs, PacedMs;
        public readonly int Frames;

        /// <summary>pacedMs: how long one frame lasts when everything is on time (the frame limit in force).</summary>
        public FrameLook(double frameMs, double gpuMs, double pacedMs, int frames)
        {
            FrameMs = frameMs;
            GpuMs = gpuMs;
            PacedMs = pacedMs;
            Frames = frames;
        }
    }

    /// <summary>
    /// "Automatic" picture quality (pure rules, tests; FrameGovernor applies them). There are five steps, from few pixels at
    /// Very Low to High. The machine's own description gives the first step; a short look at real frames behind the menu
    /// picture may raise it; a match that ran slowly lowers it before the next one (a1-quality-menu: only frames of a running
    /// match lower it, see <see cref="QualityCheck.CountsFrame"/>). A step that was too slow is not tried again, so the choice
    /// can only settle, not swing; a step lowered in a running match is remembered; one the old build lowered elsewhere is forgotten once (<see cref="QualityCheck.ReadBack"/>).
    /// Choosing Automatic again in Settings forgets that. In a match the level never changes: only the sharpness may drop (<see cref="SlowWatch"/>).
    /// <para>The step says how many pixels to draw, not a share of the screen: a small laptop screen keeps every pixel.</para>
    /// </summary>
    public static class AutoQuality
    {
        public const int Steps = 5, LowStep = 2, MediumStep = 3, HighStep = 4;

        static readonly int[] Levels = { FramePolicy.LevelVeryLow, FramePolicy.LevelLow, FramePolicy.LevelLow, FramePolicy.LevelMedium, FramePolicy.LevelHigh };
        /// <summary>0.55, 0.64, 0.75, 0.91 and all of a 1920x1080 screen's width and height.</summary>
        static readonly double[] Dots = { 640_000, 860_000, 1_170_000, 1_750_000, FramePolicy.HighPixelBudget };
        /// <summary>What the next step up costs the graphics chip, times this one. Low to Medium was 1.55 on the M1 (7.7 to
        /// 11.9 ms); the others are the pixel ratios with a margin.</summary>
        static readonly double[] CostUp = { 1.35, 1.4, 1.7, 1.5 };

        /// <summary>A fight costs more than the still scene behind the menu or the loading screen (an assumption, on the safe side).</summary>
        public const double FightCost = 1.3;
        /// <summary>A step is too slow when a fight would take longer than this a frame: 30 a second needs 33.3.</summary>
        public const double SlowMs = 30.0;
        /// <summary>A better step must leave a fight at 60 a second.</summary>
        public const double RoomMs = 15.0;
        /// <summary>Later than this many frame slots = the picture did not keep up.</summary>
        public const double LateFactor = 1.35;
        /// <summary>The fewest frames a look may judge.</summary>
        public const int MinFrames = 8;

        public static int Clamp(int step) => Math.Max(0, Math.Min(Steps - 1, step));
        public static int LevelOf(int step) => Levels[Clamp(step)];
        public static double DotsOf(int step) => Dots[Clamp(step)];

        /// <summary>The pixels of a level the player chose.</summary>
        public static double DotsForLevel(int level) =>
            level <= FramePolicy.LevelVeryLow ? Dots[0] : level == FramePolicy.LevelLow ? Dots[LowStep] : level == FramePolicy.LevelMedium ? Dots[MediumStep] : Dots[HighStep];

        /// <summary>The first step, before anything was drawn, and why in a few words.</summary>
        public static (int step, string reason) FirstGuess(MachineFacts m)
        {
            (int level, _, string why) = FramePolicy.PickQuality(m.Gpu, m.GpuMb, m.RamMb, 6, FramePolicy.LevelHigh);
            if (FramePolicy.IsSoftwareRenderer(m.Gpu)) return (0, "no graphics chip");
            if (level <= FramePolicy.LevelLow)
                return m.Cores > 0 && m.Cores <= 4 ? (LowStep - 1, why + ", small processor") : (LowStep, why);
            if (level == FramePolicy.LevelMedium) return (MediumStep, why);
            if (!FramePolicy.IsKnownFastMaker(m.Gpu)) return (MediumStep, "unknown graphics");
            if (!m.Gpu.ToLowerInvariant().Contains("apple"))   // a Mac's graphics memory is its own memory
            {
                if (m.GpuMb > 0 && m.GpuMb <= 2200) return (LowStep, "2 GB graphics card");
                if (m.GpuMb > 0 && m.GpuMb <= 4500) return (MediumStep, "4 GB graphics card");
            }
            return (HighStep, why);
        }

        /// <summary>
        /// The step after a look at real frames. ceiling: the highest step still allowed (a step found too slow lowers it).
        /// Down when a fight would not hold 30 a second; up one step only when the graphics chip has plenty of room; else stay.
        /// </summary>
        public static (int step, string reason) Judge(int step, int ceiling, FrameLook f)
        {
            step = Clamp(step);
            if (f.Frames < MinFrames || f.FrameMs <= 0) return (step, "not enough frames");
            bool late = f.FrameMs > f.PacedMs * LateFactor;
            double gpu = f.GpuMs * FightCost, frame = f.FrameMs * FightCost;
            if (f.GpuMs > 0 && gpu > SlowMs) return (Math.Max(0, step - 1), "too slow: the picture takes " + Ms(f.GpuMs));
            if (late && frame > SlowMs)
            {
                // Fewer pixels do not help a busy processor: below Low there is nothing to win then.
                bool processor = f.GpuMs > 0 && f.GpuMs < f.FrameMs * 0.5;
                return (processor ? Math.Min(step, Math.Max(LowStep, step - 1)) : Math.Max(0, step - 1),
                    (processor ? "processor busy: a frame takes " : "too slow: a frame takes ") + Ms(f.FrameMs));
            }
            if (f.GpuMs > 0 && !late && step < Math.Min(ceiling, Steps - 1) && gpu * CostUp[step] <= RoomMs)
                return (step + 1, "room to spare: the picture takes " + Ms(f.GpuMs));
            return (step, "runs well: " + (f.GpuMs > 0 ? "the picture takes " + Ms(f.GpuMs) : "a frame takes " + Ms(f.FrameMs)));
        }

        static string Ms(double v) => v.ToString("0.0", CultureInfo.InvariantCulture) + " ms";

        // ---- the choice in Settings: -1 = Automatic ----

        /// <summary>The levels the setting offers after Automatic. The demo leaves out the two that look like High.</summary>
        public static int ChoiceCount(int levels, bool demo) => demo ? Math.Min(levels, FramePolicy.LevelHigh + 1) : levels;

        /// <summary>The next choice: Automatic, then the levels, round and round.</summary>
        public static int NextChoice(int choice, int by, int count)
        {
            if (count <= 0) return -1;
            int at = Math.Max(0, Math.Min(count, choice + 1)), n = count + 1;
            return ((at + by) % n + n) % n - 1;
        }

        /// <summary>"Automatic (Medium)" or "Medium".</summary>
        public static string ChoiceText(int choice, int automaticLevel, string[] names)
        {
            if (names == null || names.Length == 0) return "-";
            if (choice >= 0 && choice < names.Length) return names[choice];
            return "Automatic (" + names[Math.Max(0, Math.Min(names.Length - 1, automaticLevel))] + ")";
        }
    }

    /// <summary>What Automatic remembers between starts (a few lines in machine-profile.json).</summary>
    public struct AutoMemory
    {
        public int Step, Ceiling;
        /// <summary>The first look behind a loading screen has been taken.</summary>
        public bool Checked;
        public string Reason, Gpu;
        public int RamMb;
        /// <summary>a1-quality-menu: the file carried the mark "down_rule=match": it was written by a build in which only a running
        /// match lowers the step, so a lowered step in it was earned in a match. Every write carries the mark.</summary>
        public bool Marked;

        public static AutoMemory Fresh(MachineFacts m)
        {
            (int step, string reason) = AutoQuality.FirstGuess(m);
            return new AutoMemory { Step = step, Ceiling = AutoQuality.Steps - 1, Reason = reason, Gpu = m.Gpu, RamMb = m.RamMb };
        }

        /// <summary>Moves to a judged step. Going down closes the steps above for good.</summary>
        public bool Move(int step, string reason)
        {
            step = Math.Min(AutoQuality.Clamp(step), Ceiling);
            if (step == Step) return false;
            if (step < Step) Ceiling = step;
            else Checked = false;   // a better step proves itself behind the next loading screen
            Step = step;
            Reason = reason;
            return true;
        }

        /// <summary>The player chose Automatic again: the same step, but every step may be tried again.</summary>
        public void Forget()
        {
            Ceiling = AutoQuality.Steps - 1;
            Checked = false;
        }

        /// <summary>a1-quality-menu: the mark every write carries (see Marked).</summary>
        public const string MarkKey = "down_rule", MarkValue = "match";

        public string Write() => "step=" + Step + "\nceiling=" + Ceiling + "\nchecked=" + (Checked ? 1 : 0) + "\nreason=" + Reason + "\ngpu=" + Gpu + "\nram_mb=" + RamMb +
            "\n" + MarkKey + "=" + MarkValue + "\n";

        /// <summary>What was written, or false when it is damaged or belongs to another machine.</summary>
        public static bool TryRead(System.Collections.Generic.IDictionary<string, string> f, MachineFacts m, out AutoMemory a)
        {
            a = default;
            if (f == null || !f.TryGetValue("step", out string s) || !int.TryParse(s, out int step) ||
                !f.TryGetValue("ceiling", out string c) || !int.TryParse(c, out int ceiling)) return false;
            f.TryGetValue("gpu", out string gpu);
            f.TryGetValue("ram_mb", out string ram);
            if ((gpu ?? "").Trim() != m.Gpu.Trim() || !int.TryParse(ram, out int mb) || Math.Abs(mb - m.RamMb) > 512) return false;
            f.TryGetValue("reason", out string reason);
            f.TryGetValue("checked", out string done);
            f.TryGetValue(MarkKey, out string mark);
            ceiling = AutoQuality.Clamp(ceiling);
            a = new AutoMemory { Step = Math.Min(AutoQuality.Clamp(step), ceiling), Ceiling = ceiling, Checked = done == "1", Reason = reason ?? "", Gpu = m.Gpu, RamMb = m.RamMb,
                Marked = (mark ?? "").Trim() == MarkValue };
            return true;
        }
    }

    /// <summary>Collects a short run of frames and gives their medians. No allocation after it is made.</summary>
    public sealed class FrameSampler
    {
        public const int Capacity = 40;
        /// <summary>The first frames after a change are never typical.</summary>
        public const int Skip = 3;

        readonly double[] _frame = new double[Capacity], _gpu = new double[Capacity];
        int _n, _g, _skip = Skip;

        public int Frames => _n;
        public bool Full => _n >= Capacity;

        public void Reset()
        {
            _n = _g = 0;
            _skip = Skip;
        }

        public void Add(double frameMs, double gpuMs)
        {
            if (_skip > 0) { _skip--; return; }
            if (_n >= Capacity || frameMs <= 0) return;
            _frame[_n++] = frameMs;
            if (gpuMs > 0) _gpu[_g++] = gpuMs;
        }

        public FrameLook Look(double pacedMs) => new FrameLook(Median(_frame, _n), _g * 2 >= _n ? Median(_gpu, _g) : 0, pacedMs, _n);

        static double Median(double[] a, int n)
        {
            if (n == 0) return 0;
            Array.Sort(a, 0, n);
            return a[n / 2];
        }
    }

    /// <summary>
    /// Watches a running match. Two slow windows in a row (10 seconds) mean it is really too slow: then the picture may get one
    /// notch softer, never more than <see cref="MaxSofter"/> times a match and never sharper again in the same match. A match
    /// that was slow for a good part lowers the step for the next one. Single hitches and pauses never count.
    /// </summary>
    public sealed class SlowWatch
    {
        public const double WindowSeconds = 5.0, SlowFrameMs = 36.0, HitchMs = 250.0;
        /// <summary>Share of slow frames that makes a window slow, and a whole match slow.</summary>
        public const double WindowShare = 0.25, MatchShare = 0.10;
        public const int WindowsInARow = 2, MaxSofter = 2;
        /// <summary>A match shorter than this says nothing about the machine.</summary>
        public const double MatchSecondsNeeded = 30.0;
        /// <summary>Pixels kept per notch.</summary>
        public const double SofterShare = 0.75;

        double _window, _match;
        int _frames, _slow, _row, _softer;
        long _matchFrames, _matchSlow;

        public int Softer => _softer;

        public void NewMatch()
        {
            _window = _match = 0;
            _frames = _slow = _row = _softer = 0;
            _matchFrames = _matchSlow = 0;
        }

        /// <summary>a1-quality-menu: a frame that does not count (menu, loading, results, a pause, a match's first seconds): the open
        /// window and the slow windows in a row start again, so frames outside play never add to a later decision. The running
        /// match's own totals (its played frames) stay until NewMatch.</summary>
        public void Rest()
        {
            _window = 0;
            _frames = _slow = _row = 0;
        }

        /// <summary>One frame of play; true when the picture should get softer now. pixelsHelp: the graphics chip is the slow part.</summary>
        public bool Feed(double frameMs, bool pixelsHelp)
        {
            if (frameMs <= 0 || frameMs > HitchMs) return false;
            _frames++;
            _matchFrames++;
            if (frameMs > SlowFrameMs) { _slow++; _matchSlow++; }
            _window += frameMs / 1000.0;
            _match += frameMs / 1000.0;
            if (_window < WindowSeconds) return false;
            bool slow = _slow >= _frames * WindowShare;
            _window = 0;
            _frames = _slow = 0;
            _row = slow ? _row + 1 : 0;
            if (_row < WindowsInARow || !pixelsHelp || _softer >= MaxSofter) return false;
            _row = 0;
            _softer++;
            return true;
        }

        /// <summary>The match so far was too slow for this step.</summary>
        public bool MatchWasSlow => _softer > 0 || (_match >= MatchSecondsNeeded && _matchSlow >= _matchFrames * MatchShare);

        public string Reason => "slow match: " + (_matchFrames > 0 ? (100.0 * _matchSlow / _matchFrames).ToString("0", CultureInfo.InvariantCulture) : "0") + "% of frames under 28 a second";
    }
}
