using System;

namespace CriticalMass.Runtime.View.Anim
{
    /// <summary>
    /// How the grown kaiju walks while it wakes up and as corruption takes it (Art/Kaiju/Grown). Two numbers pick the clips:
    /// awake 0 (stumbling) .. 0.5 (half awake) .. 1 (its own walk), then corruption 0 .. 0.5 .. 1. Neighbours are mixed. To keep the
    /// feet from sliding all mixed walks are at the same share of their loop, never at the same second: a stumbling loop holds two
    /// ordinary strides and a corrupted loop three, so the ordinary Walk is counted twice or three times beside them.
    /// Plain numbers, no engine calls, no garbage: view only, the sim's speed goes in and nothing comes back.
    /// </summary>
    public sealed class KaijuGait
    {
        public const string WakeIdle = "WakeIdle", WakeWalk = "WakeWalk", WakeWalkHalf = "WakeWalkHalf",
            CorruptIdle = "CorruptIdle", CorruptIdleHalf = "CorruptIdleHalf", CorruptWalk = "CorruptWalk", CorruptWalkHalf = "CorruptWalkHalf";

        /// <summary>The story clips; a model without them walks as before.</summary>
        public static readonly string[] StoryClips = { WakeIdle, WakeWalk, WakeWalkHalf, CorruptIdle, CorruptIdleHalf, CorruptWalk, CorruptWalkHalf };

        public static readonly string[] Walks = { WakeWalk, WakeWalkHalf, "Walk", CorruptWalkHalf, CorruptWalk };
        public static readonly string[] Idles = { WakeIdle, "Idle", CorruptIdleHalf, CorruptIdle };
        /// <summary>Index of the ordinary Walk in Walks.</summary>
        public const int Plain = 2;
        /// <summary>Ground speed of each walk clip at rate 1 and the model's own size, units a second (the artist's numbers).</summary>
        public static readonly double[] ClipSpeed = { 3.0, 3.0, 3.0, 3.0, 3.0 };

        /// <summary>When a foot lands in each walk, as a share of its loop (measure_kaiju_adult.py); LandingFoot 0 left, 1 right.</summary>
        public static readonly double[][] Landings =
        {
            new[] { 0.200, 0.441, 0.755, 0.950 }, new[] { 0.205, 0.450, 0.730, 0.955 }, new[] { 0.413, 0.913 },
            new[] { 0.134, 0.315, 0.467, 0.634, 0.808, 0.971 }, new[] { 0.130, 0.322, 0.460, 0.623, 0.812, 0.971 },
        };
        public static int LandingFoot(int i) => i & 1;

        /// <summary>It stumbles this long after the grown kaiju first appears, then wakes up over WakeSeconds.</summary>
        public const double StumbleSeconds = 4, WakeSeconds = 4;
        /// <summary>Once awake, its moves catch up with the corruption already in it over this long (0 to 100).</summary>
        public const double CorruptEaseSeconds = 3;

        public static double Awake(double sinceFirstSeen) => Clamp01((sinceFirstSeen - StumbleSeconds) / WakeSeconds);
        /// <summary>The same with HatchMoment, from the end of its roar on: each step a little firmer.</summary>
        public static double Firm(double sinceRoar) => Clamp01(sinceRoar / WakeSeconds);

        readonly double[] _seconds = new double[5];
        /// <summary>The weights of Walks and of Idles now; each set adds up to 1.</summary>
        public readonly double[] Walk = new double[5];
        public readonly double[] Idle = new double[4];
        /// <summary>Times the ordinary Walk is counted in one shared loop: 2 beside a stumbling clip, 3 beside a corrupted one, else 1.</summary>
        public int Strides { get; private set; } = 1;
        /// <summary>Where the shared loop is, 0 to 1, now and before the last Step.</summary>
        public double Share { get; private set; }
        public double LastShare { get; private set; }
        /// <summary>How fast the clips play: ground speed over the mix's own speed.</summary>
        public double Rate { get; private set; }

        public void SetLength(int walk, double seconds) => _seconds[walk] = seconds;

        /// <summary>A new match: from the start of the stride.</summary>
        public void Reset()
        {
            Share = LastShare = 0;
            Strides = 1;
        }

        int Repeats(int walk) => walk == Plain ? Strides : 1;

        /// <summary>Chooses the clips. Waking comes first: corruption counts only when it is fully awake.</summary>
        public void Choose(double awake, double corruption)
        {
            awake = Clamp01(awake);
            corruption = awake < 1 ? 0 : Clamp01(corruption);
            Array.Clear(Walk, 0, Walk.Length);
            Array.Clear(Idle, 0, Idle.Length);
            int strides;
            if (awake < 1)
            {
                strides = 2;
                int first = awake < 0.5 ? 0 : 1;
                double u = awake * 2 - first;
                Walk[first] = 1 - u;
                Walk[first + 1] = u;
                Idle[0] = 1 - awake;
                Idle[1] = awake;
            }
            else
            {
                strides = corruption > 0 ? 3 : 1;
                int second = corruption < 0.5 ? 0 : 1;
                double u = corruption * 2 - second;
                Walk[Plain + second] = 1 - u;
                Walk[Plain + second + 1] = u;
                Idle[1 + second] = 1 - u;
                Idle[2 + second] = u;
            }
            if (strides == Strides) return;
            // The shared loop gets longer or shorter while only the ordinary Walk is playing: keep that clip exactly where it is.
            Share = Frac(Share * Strides) / strides;
            LastShare = Frac(LastShare * Strides) / strides;
            Strides = strides;
        }

        /// <summary>Ground speed of the mix at rate 1 and the model's own size.</summary>
        public double Speed { get { double t = LoopSeconds; return t > 0 ? LoopMetres / t : ClipSpeed[Plain]; } }

        /// <summary>Length of one shared loop at rate 1.</summary>
        public double LoopSeconds
        {
            get
            {
                double t = 0;
                for (int i = 0; i < Walk.Length; i++) t += Walk[i] * Repeats(i) * _seconds[i];
                return t;
            }
        }

        /// <summary>Metres the body travels in one shared loop, at the model's own size.</summary>
        public double LoopMetres
        {
            get
            {
                double m = 0;
                for (int i = 0; i < Walk.Length; i++) m += Walk[i] * Repeats(i) * _seconds[i] * ClipSpeed[i];
                return m;
            }
        }

        /// <summary>Moves on by dt seconds over the ground at groundSpeed (units a second at the model's own size). Between minRate and
        /// maxRate the feet hold their place on the ground exactly.</summary>
        public void Step(double dt, double groundSpeed, double minRate, double maxRate)
        {
            double loop = LoopSeconds, metres = LoopMetres;
            LastShare = Share;
            if (loop <= 0 || metres <= 0) return;
            Rate = Math.Max(minRate, Math.Min(maxRate, groundSpeed * loop / metres));
            Share = Frac(Share + dt * Rate / loop);
        }

        /// <summary>Seconds into a walk clip now.</summary>
        public double Seconds(int walk) => Frac(Share * Repeats(walk)) * _seconds[walk];

        /// <summary>The share of that clip's own loop now and before the last Step (for the footfalls).</summary>
        public double ShareOf(int walk) => Frac(Share * Repeats(walk));
        public double LastShareOf(int walk) => Frac(LastShare * Repeats(walk));

        /// <summary>The walk with the most weight.</summary>
        public int Main
        {
            get
            {
                int best = Plain;
                for (int i = 0; i < Walk.Length; i++) if (Walk[i] > Walk[best]) best = i;
                return best;
            }
        }

        static double Frac(double x) => x - Math.Floor(x);
        static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
    }
}
