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
        /// <summary>How fast the picture may stand back while it glides: at the middle of the glide the distance grows by at most this
        /// share of itself a second (it grows evenly in proportion, so the first metres do not feel faster than the last).</summary>
        public const double PullRate = 1.45;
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
        public static double Seconds(double travel) => Seconds(travel, 1);

        /// <summary>The same, when the picture also stands back to pull times its distance: long enough for both to stay calm.</summary>
        public static double Seconds(double travel, double pull)
        {
            double s = Math.Max(PeakShare * Math.Max(0, travel) / TopSpeed, pull > 1 ? PeakShare * Math.Log(pull) / PullRate : 0);
            return s < LeastSeconds ? LeastSeconds : s > MostSeconds ? MostSeconds : s;
        }

        // ---- standing back (the camera's distance while the picture is at the hill; 1 everywhere else)

        static double _back = 1;
        static bool _pullSeen;

        /// <summary>The camera asks this every frame it watches (CameraFollowTarget, the integrator's one-line hook): times its distance.
        /// Once it has asked, the framing knows it may stand back; until then it only moves the hill up.</summary>
        public static double Pull()
        {
            _pullSeen = true;
            return On ? _back : 1;
        }

        /// <summary>The camera's hook is in: the picture may stand back.</summary>
        public static bool PullSeen => _pullSeen;

        /// <summary>KnockOutWatch, every frame of the wait: how far back the picture stands now.</summary>
        public static void SetBack(double back) => _back = back > 1 ? back : 1;

        // ---- the free part of the picture (set by the knocked-out board while it is up; screen shares from the top)

        /// <summary>Over this the match's top panels stand; under this the board. The defaults are the 1080 layout's.</summary>
        public static double FreeTop { get; private set; } = HillFrame.TopPanelsRef / 1080.0;
        public static double FreeBottom { get; private set; } = HillFrame.BoardTopRef / 1080.0;

        /// <summary>The board, where it is on the screen now.</summary>
        public static void Free(double top, double bottom)
        {
            if (bottom - top < 0.05) return;   // nothing sensible measured: keep what was
            FreeTop = top;
            FreeBottom = bottom;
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

        /// <summary>The picture is at the hill, or on its way there, and the board says how the hill stands.</summary>
        public static bool AtHill => On && _line.Length > 0;

        /// <summary>Is fighter i drawn though the fog hides them? Only while the picture is at the hill, and only who stands in the ring: the ones the board counts
        /// ("Crimson 3" over an empty hill read as a mistake). Their bodies and the ring at their feet; not their health, not their name, not the map.</summary>
        public static bool Shows(World w, int i) => AtHill && w != null && i >= 0 && i < w.ActorCount && w.Actors[i].Alive && Hill.Inside(w, i);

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
            _back = 1;
            _pullSeen = false;
            FreeTop = HillFrame.TopPanelsRef / 1080.0;
            FreeBottom = HillFrame.BoardTopRef / 1080.0;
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
        /// <summary>How far back the picture stands at the hill (times the camera's distance; 1 = as it is).</summary>
        public double Back { get; private set; } = 1;
        public double FromX { get; private set; }
        public double FromZ { get; private set; }
        public double ToX { get; private set; }
        public double ToZ { get; private set; }

        public void Reset()
        {
            Decided = Leaves = Cut = false;
            Seconds = 0;
            Back = 1;
        }

        /// <summary>(lookX, lookZ): where the picture is now; (hillX, hillZ): where it rests on the hill; the seconds left of the wait and of the match.</summary>
        public void Decide(double lookX, double lookZ, double hillX, double hillZ, bool reduced, double waitLeft, double matchLeft) =>
            Decide(lookX, lookZ, hillX, hillZ, reduced, waitLeft, matchLeft, 1);

        /// <summary>The same, standing back to back times the distance at the hill (eased with the glide; at once with a cut).</summary>
        public void Decide(double lookX, double lookZ, double hillX, double hillZ, bool reduced, double waitLeft, double matchLeft, double back)
        {
            Decided = true;
            Back = back > 1 ? back : 1;
            bool pulls = Back > 1 + 1e-9;
            double dx = hillX - lookX, dz = hillZ - lookZ, d = Math.Sqrt(dx * dx + dz * dz);
            ToX = hillX;
            ToZ = hillZ;
            FromX = lookX;
            FromZ = lookZ;
            Cut = false;
            Seconds = 0;
            if (reduced) { Cut = d > 1e-9 || pulls; FromX = hillX; FromZ = hillZ; }
            else if (d <= HillWatch.StayWithin && !pulls) { ToX = lookX; ToZ = lookZ; }   // the hill is in the picture: no move
            else
            {
                if (d > HillWatch.MostTravel)
                {
                    Cut = true;
                    FromX = hillX - dx / d * HillWatch.MostTravel;
                    FromZ = hillZ - dz / d * HillWatch.MostTravel;
                    d = HillWatch.MostTravel;
                }
                Seconds = HillWatch.Seconds(d, Back);
            }
            Leaves = Math.Min(waitLeft, matchLeft) >= Seconds + HillWatch.RestAtLeast;
        }

        /// <summary>How far back the picture stands t seconds after it left the fighter.</summary>
        public double BackAt(double t) => Math.Exp(Math.Log(Back) * (Seconds > 0 ? HillWatch.Ease(t / Seconds) : 1));

        /// <summary>The picture's point t seconds after it left the fighter.</summary>
        public void Point(double t, out double x, out double z)
        {
            double k = Seconds > 0 ? HillWatch.Ease(t / Seconds) : 1;
            x = FromX + (ToX - FromX) * k;
            z = FromZ + (ToZ - FromZ) * k;
        }
    }

    /// <summary>
    /// Where the hill goes in the picture so the board does not cover it (pure): the whole disc of the hill and the fighters standing on its
    /// rim, with a margin, between the match's top panels and the top of the knocked-out board. The camera is the match's own (pitch,
    /// field of view, distance; it never turns); only where it looks and, once the camera's hook is in, how far back it stands change.
    /// </summary>
    public static class HillFrame
    {
        /// <summary>The bottom of the match's top panels and the top of the board's title plank, in the 1080 layout (px); the board at TV size.</summary>
        public const double TopPanelsRef = 170, BoardTopRef = 472, BoardTopTvRef = 602;
        /// <summary>Space kept free above and below the hill (a share of the screen's height), and a fighter's height (u).</summary>
        public const double Margin = 0.02, FighterTall = 1.9;
        /// <summary>The farthest the picture stands back (times the distance).</summary>
        public const double MostBack = 2.9, BackStep = 0.05;
        const int Around = 24;

        /// <summary>The top and the bottom of the hill in the picture (shares of the height from the top), and its widest side (a share of the
        /// half width). c: how far up the screen (u, along the ground) the hill's middle lies from the point the camera looks at; r: its
        /// radius; d: the camera's distance; aspect: width over height.</summary>
        public static void Span(double c, double r, double d, double aspect, out double top, out double bottom, out double side)
        {
            double p = CriticalMass.Runtime.Camera.GameplayCamera.PitchDeg * Math.PI / 180, cp = Math.Cos(p), sp = Math.Sin(p);
            double t = Math.Tan(CriticalMass.Runtime.Camera.GameplayCamera.FovDeg * Math.PI / 360);
            top = double.MaxValue;
            bottom = double.MinValue;
            side = 0;
            for (int i = 0; i < Around; i++)
            {
                double k = 2 * Math.PI * i / Around, a = c + r * Math.Cos(k), b = r * Math.Sin(k);
                for (int j = 0; j < 2; j++)
                {
                    double y = j == 0 ? 0 : FighterTall, z = d + a * cp - y * sp;
                    if (z < 1e-3) z = 1e-3;
                    double up = (a * sp + y * cp) / (z * t), across = Math.Abs(b / (z * t * aspect));
                    double f = 0.5 - up * 0.5;
                    if (f < top) top = f;
                    if (f > bottom) bottom = f;
                    if (across > side) side = across;
                }
            }
        }

        /// <summary>The c at which the hill's middle height sits at mid (a share of the height from the top).</summary>
        public static double Centre(double mid, double r, double d, double aspect)
        {
            double lo = -0.5 * d, hi = 1.5 * d;
            for (int i = 0; i < 50; i++)
            {
                double c = (lo + hi) * 0.5;
                Span(c, r, d, aspect, out double top, out double bottom, out _);
                if ((top + bottom) * 0.5 > mid) lo = c; else hi = c;
            }
            return (lo + hi) * 0.5;
        }

        /// <summary>The hill in the free band [freeTop, freeBottom]: its place c (as in Span) and how far back the picture stands (1 when it may not).
        /// True when all of it fits with the margins.</summary>
        public static bool Solve(double aspect, double freeTop, double freeBottom, double r, double distance, bool mayStandBack, out double c, out double back)
        {
            double mid = (freeTop + freeBottom) * 0.5, room = freeBottom - freeTop - 2 * Margin;
            for (back = 1; ; back += BackStep)
            {
                double d = distance * back;
                c = Centre(mid, r, d, aspect);
                Span(c, r, d, aspect, out double top, out double bottom, out double side);
                if (bottom - top <= room && side <= 1 - 2 * Margin) return true;
                if (!mayStandBack || back + BackStep > MostBack + 1e-9) return false;
            }
        }

        /// <summary>The free band for a screen of w x h with the board's top at boardTopRef in the 1080 layout: the layout is scaled by
        /// min(w/1920, h/1080) and stands in the middle (HudLayout), so it is the same share of the height at 1280, 1920 and the wide screens.</summary>
        public static void Band(double w, double h, double boardTopRef, out double top, out double bottom)
        {
            double k = Math.Min(w / 1920.0, h / 1080.0), y0 = (h - 1080.0 * k) * 0.5;
            top = (y0 + TopPanelsRef * k) / h;
            bottom = (y0 + boardTopRef * k) / h;
        }
    }
}
