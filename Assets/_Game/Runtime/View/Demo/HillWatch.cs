using System;
using CriticalMass.Runtime.Hud;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.View.Demo
{
    /// <summary>Where the picture of the wait is, with the hill switch: on the one who got you, on the way to the hill, or resting there.</summary>
    public enum HillPhase { Fighter, Glide, Rest }

    /// <summary>
    /// The switch for looking at the hill before you come back (idea A-1), its numbers and its words. On: for the first
    /// <see cref="FighterSeconds"/> of the wait the picture follows the one who knocked you out exactly as without it; then it glides,
    /// slowly and eased at both ends, to the hill and rests there, and one line on the knocked-out board says how the hill stands
    /// right then ("Azure holds the hill: Azure 3, Crimson 1"), kept up to date while it rests. With reduced motion it is a cut in
    /// place of the glide. When you get up the picture is back over you as without it. Off: the wait exactly as it was. View and
    /// words only: it reads the World and never writes it, and no timer or rule changes. It waits for a yes:
    /// <see cref="Default"/> = false. A game started with -hillWatch has it; tests, pictures and the Editor set <see cref="Override"/>.
    /// </summary>
    public static class HillWatch
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;
        public const string Flag = "-hillWatch";
        /// <summary>Tests, pictures and the Editor: on or off whatever the start line says. Read every frame, so it may change in a match.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => Override ?? _asked;

        // ---- the numbers, all in one place (wall seconds and sim units)

        /// <summary>The first part of the wait, on the one who got you: unchanged.</summary>
        public const double FighterSeconds = 2.5;
        /// <summary>The fastest the picture moves over the ground, at the middle of the glide (u per second). A fighter walks about
        /// 4.3 u a second, so the glide never goes faster than about two walks; on average it goes about one.</summary>
        public const double TopSpeed = 10;
        /// <summary>The shortest and the longest glide (s). The longest, after FighterSeconds and with RestAtLeast after it, still ends a
        /// tenth of a second inside the usual 5 s wait, so the frame the plan is made on may come a little late.</summary>
        public const double LeastSeconds = 0.8, MostSeconds = 1.4;
        /// <summary>After arriving the line must stay up at least this long, or the view does not leave the fighter at all (s).</summary>
        public const double RestAtLeast = 1.0;
        /// <summary>The hill is this near the picture already (u): it stays where it is and only the line comes.</summary>
        public const double StayWithin = 4;
        /// <summary>The top speed of <see cref="Ease"/> as a share of its average speed.</summary>
        public const double PeakShare = 1.875;
        /// <summary>The longest way a glide goes (u). From farther the picture starts with a cut to this far from the hill.</summary>
        public const double MostTravel = TopSpeed * MostSeconds / PeakShare;

        // ---- small sums (pure; tests)

        /// <summary>0..1 along the way for 0..1 of the time: still at both ends, no jolt at either (speed and its change start and end at 0).</summary>
        public static double Ease(double u)
        {
            u = u < 0 ? 0 : u > 1 ? 1 : u;
            return u * u * u * (u * (u * 6 - 15) + 10);
        }

        /// <summary>How long a glide over this way takes (s): as long as the top speed needs, never shorter than LeastSeconds nor longer than MostSeconds.</summary>
        public static double Seconds(double travel)
        {
            double s = PeakShare * Math.Max(0, travel) / TopSpeed;
            return s < LeastSeconds ? LeastSeconds : s > MostSeconds ? MostSeconds : s;
        }

        /// <summary>Which part of the wait this is. leaves: the plan made at FighterSeconds goes to the hill; seconds: its glide (0 for a cut or a stay).</summary>
        public static HillPhase PhaseAt(bool on, bool leaves, double since, double seconds)
        {
            if (!on || !leaves || since < FighterSeconds) return HillPhase.Fighter;
            return since < FighterSeconds + seconds ? HillPhase.Glide : HillPhase.Rest;
        }

        // ---- the words

        public const string Nobody = "Nobody is on the hill", Yours = "Your team holds the hill", Holds = " holds the hill", Tied = "Even: nobody scores", NoScore = "Nobody scores";

        /// <summary>The line for the hill as the rules see it: who scores from it now (state), then the fighters on it (bodies, the holder's
        /// side first, else yours; a side with nobody there is left out). stopped: the holder's own kaiju stops its points.</summary>
        public static string Words(TeamId mine, HillState state, int azure, int crimson, bool stopped = false)
        {
            if (azure <= 0 && crimson <= 0) return Nobody;
            TeamId theirs = mine == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
            string head;
            TeamId first = mine;
            if (state == HillState.Azure || state == HillState.Crimson)
            {
                TeamId owner = state == HillState.Azure ? TeamId.Azure : TeamId.Crimson;
                head = stopped ? NoScore : owner == mine ? Yours : DemoHudWords.TeamName(owner) + Holds;
                first = owner;
            }
            else head = state == HillState.Contested ? Tied : NoScore;
            TeamId second = first == mine ? theirs : mine;
            int a = Count(first, azure, crimson), b = Count(second, azure, crimson);
            string counts = a > 0 && b > 0 ? Part(first, a) + ", " + Part(second, b) : a > 0 ? Part(first, a) : Part(second, b);
            return head + ": " + counts;
        }

        static int Count(TeamId t, int azure, int crimson) => t == TeamId.Azure ? azure : crimson;
        static string Part(TeamId t, int n) => DemoHudWords.TeamName(t) + " " + n;

        // ---- the live line (built only when the hill changes)

        static string _line = string.Empty;
        static int _azure = -1, _crimson = -1;
        static HillState _state;
        static bool _stopped;
        static TeamId _mine;

        /// <summary>The line for the board; empty when the switch is off or the picture is not at the hill.</summary>
        public static string Line => On ? _line : string.Empty;

        /// <summary>The hill of w right now, for the player of this side; a new string only when something in it changed.</summary>
        public static void Read(World w, TeamId mine)
        {
            int azure = (int)w.Match.HillCount.Azure, crimson = (int)w.Match.HillCount.Crimson;
            HillState state = w.Match.HillState;
            bool stopped = Comeback.KaijuBlocking(w) >= 0;
            if (_line.Length > 0 && stopped == _stopped && azure == _azure && crimson == _crimson && state == _state && mine == _mine) return;
            _azure = azure;
            _crimson = crimson;
            _state = state;
            _stopped = stopped;
            _mine = mine;
            _line = Words(mine, state, azure, crimson, stopped);
        }

        /// <summary>The wait is over, or the picture is not at the hill: no line.</summary>
        public static void Clear()
        {
            _line = string.Empty;
            _azure = _crimson = -1;
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            Clear();
            _asked = Default || Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// One wait's way to the hill (pure): made once, at the first frame from <see cref="HillWatch.FighterSeconds"/> on, from where the
    /// picture is then. Near enough: it stays. Reduced motion: a cut. Far: a cut to <see cref="HillWatch.MostTravel"/> from the hill,
    /// then the glide. Too little of the wait or of the match left to arrive and read the line: it does not leave the fighter.
    /// </summary>
    public sealed class HillPlan
    {
        public bool Decided { get; private set; }
        /// <summary>The picture goes to the hill this wait.</summary>
        public bool Leaves { get; private set; }
        /// <summary>It starts with a cut (reduced motion, or a far hill).</summary>
        public bool Cut { get; private set; }
        /// <summary>The glide's length (s); 0 for a cut or a stay.</summary>
        public double Seconds { get; private set; }
        public double FromX { get; private set; }
        public double FromZ { get; private set; }
        public double ToX { get; private set; }
        public double ToZ { get; private set; }

        public void Reset()
        {
            Decided = Leaves = Cut = false;
            Seconds = 0;
        }

        /// <summary>(lookX, lookZ): where the picture is now; (hillX, hillZ): where it rests on the hill; the seconds left of the wait and of the match.</summary>
        public void Decide(double lookX, double lookZ, double hillX, double hillZ, bool reduced, double waitLeft, double matchLeft)
        {
            Decided = true;
            double dx = hillX - lookX, dz = hillZ - lookZ, d = Math.Sqrt(dx * dx + dz * dz);
            ToX = hillX;
            ToZ = hillZ;
            FromX = lookX;
            FromZ = lookZ;
            Cut = false;
            Seconds = 0;
            if (d <= HillWatch.StayWithin) { ToX = lookX; ToZ = lookZ; }   // the hill is in the picture: no move
            else if (reduced) { Cut = true; FromX = hillX; FromZ = hillZ; }
            else
            {
                if (d > HillWatch.MostTravel)
                {
                    Cut = true;
                    FromX = hillX - dx / d * HillWatch.MostTravel;
                    FromZ = hillZ - dz / d * HillWatch.MostTravel;
                    d = HillWatch.MostTravel;
                }
                Seconds = HillWatch.Seconds(d);
            }
            Leaves = Math.Min(waitLeft, matchLeft) >= Seconds + HillWatch.RestAtLeast;
        }

        /// <summary>The picture's point t seconds after it left the fighter.</summary>
        public void Point(double t, out double x, out double z)
        {
            double k = Seconds > 0 ? HillWatch.Ease(t / Seconds) : 1;
            x = FromX + (ToX - FromX) * k;
            z = FromZ + (ToZ - FromZ) * k;
        }
    }
}
