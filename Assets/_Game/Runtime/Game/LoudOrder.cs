using CriticalMass.Runtime.Audio;
using CriticalMass.Runtime.View.Moments;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>Everything in a match that may shout, on the screen or in sound. The order is the ranking: the first is the most important.</summary>
    public enum Shout
    {
        None, Result, Hatch, KaijuStrike, MyEnd, EggWarning, KaijuNews, LastMinute, MyKill, HillTurn, LeadChange, MyFeat, HillContested, Rule,
        TheirFeat,
    }

    /// <summary>What a shout does when a louder one has the moment.</summary>
    public enum Late
    {
        /// <summary>It comes on time, only quieter: the player has to know it now.</summary>
        Quieter,
        /// <summary>It waits for its turn and is said then.</summary>
        Waits,
        /// <summary>It waits as long as it is news; then it is not said. What it told is on the screen all the time (Still).</summary>
        Goes,
    }

    public readonly struct LoudRow
    {
        public readonly Shout What;
        /// <summary>The one thing that is loud in this moment.</summary>
        public readonly string Loud;
        /// <summary>How long nothing below it may start at full strength (seconds).</summary>
        public readonly float Holds;
        public readonly Late Late;
        /// <summary>The level of its own sound while something above it has the moment (1 = never made quieter, 0 = not played).</summary>
        public readonly float Under;
        /// <summary>Where the player still finds it when it came second.</summary>
        public readonly string Still;
        /// <summary>The level of its own sound when nothing else is going on: below 1 it never has the moment by its sound alone.</summary>
        public readonly float Alone;
        /// <summary>The voice says it only when it has been true for this long (seconds).</summary>
        public readonly float Settles;

        public LoudRow(Shout what, string loud, float holds, Late late, float under, string still, float alone = 1f, float settles = 0f)
        { What = what; Loud = loud; Holds = holds; Late = late; Under = under; Still = still; Alone = alone; Settles = settles; }
    }

    /// <summary>
    /// One loud thing at a time, for eye and ear together. The voice, the banner line and the sounds that announce something each keep
    /// order among themselves (AnnouncerQueue, DemoMessages, MomentQueue); all of them ask here before they start, so that news about
    /// two different things never comes in the same second. Things about the same moment (the bell and the voice for a hill) come together.
    /// <para>Not in the table, because they are the fight itself and not news about it: blows, blasts, swings, footsteps, the numbers and
    /// bars at the fighters, the heartbeat, the rings and prompts on the ground, the guide line. They keep their level; a louder moment
    /// already turns them down a little (DuckMix, HatchMix).</para>
    /// No allocation; the clock is handed in (unscaled seconds).
    /// </summary>
    public static class LoudOrder
    {
        public static readonly LoudRow[] Rows =
        {
            new LoudRow(Shout.None, "", 0f, Late.Quieter, 1f, ""),
            new LoudRow(Shout.Result, "the result voice and its music", 3f, Late.Quieter, 1f, "the end screen"),
            new LoudRow(Shout.Hatch, "the crack and the roar, then the voice", 1.5f, Late.Waits, 1f, "the kaiju box"),
            new LoudRow(Shout.KaijuStrike, "the blow on the ground", 1f, Late.Quieter, 1f, "the ring on the ground"),
            new LoudRow(Shout.MyEnd, "the sound of my own knock-out", 1.5f, Late.Quieter, 1f, "the knock-out page"),
            new LoudRow(Shout.EggWarning, "the yellow banner", 1.5f, Late.Waits, 1f, "the count in the kaiju box"),
            new LoudRow(Shout.KaijuNews, "the voice with its banner", 1.5f, Late.Waits, 0.6f, "the kaiju box"),
            new LoudRow(Shout.LastMinute, "the voice with its banner", 1.5f, Late.Waits, 1f, "the clock"),
            new LoudRow(Shout.MyKill, "the sting", 1f, Late.Quieter, 0.6f, "the two notes, the mark and the words at the fighter"),
            new LoudRow(Shout.HillTurn, "the voice after its bell", 1.5f, Late.Goes, 0.5f, "the goal line and the hill's colour"),
            new LoudRow(Shout.LeadChange, "the yellow banner", 1.5f, Late.Waits, 1f, "the score"),
            new LoudRow(Shout.MyFeat, "the sting, the voice or the banner for it", 1.5f, Late.Goes, 0f, "the words at the fighter"),
            // two thirds of these are over within 0.8 s: the bell stays under the bell of a real turn, the voice waits to see whether it lasts
            new LoudRow(Shout.HillContested, "the voice, once it has lasted", 1.5f, Late.Goes, 0.4f, "the goal line and the hill's colour", 0.55f, 0.8f),
            new LoudRow(Shout.Rule, "the voice with its banner", 1.5f, Late.Goes, 1f, "how to play"),
            new LoudRow(Shout.TheirFeat, "a small sting", 1f, Late.Goes, 0f, "nothing on the sandbox screen: it never had words there, so its sting told nobody anything", 0f),
        };

        /// <summary>Tests and the counting run compare with and without.</summary>
        public static bool Off;

        static Shout _now;
        static double _from, _until;

        /// <summary>What has the moment (None: it is quiet).</summary>
        public static Shout Holding(double now) => now < _until && now > _from - 1 ? _now : Shout.None;   // a clock that jumped back holds nothing

        /// <summary>May it start at full strength now? Yes when nothing above it has the moment.</summary>
        public static bool Free(Shout s, double now)
        {
            if (Off || s == Shout.None) return true;
            Shout h = Holding(now);
            return h == Shout.None || s <= h;
        }

        /// <summary>It starts: it has the moment, unless something above it does. True when it is the loud one.</summary>
        public static bool Start(Shout s, double now)
        {
            if (s == Shout.None) return true;
            if (!Free(s, now)) return false;
            double end = now + Rows[(int)s].Holds;
            if (Holding(now) != s || end > _until) _until = end;
            _now = s;
            _from = now;
            return true;
        }

        /// <summary>The level of its own sound if it starts now. A hill that turns again while its last turn is still being told rings softer.</summary>
        public static float Level(Shout s, double now)
        {
            if (Off || s == Shout.None) return 1f;
            if (!Free(s, now)) return Rows[(int)s].Under;
            return s == Shout.HillTurn && Holding(now) == s && now - _from > SameMoment ? Rows[(int)s].Under : Rows[(int)s].Alone;
        }

        /// <summary>Bell, voice and banner of one thing start within this many seconds.</summary>
        public const double SameMoment = 0.25;

        /// <summary>Its sound starts: a sound that is never the loud one does not take the moment.</summary>
        public static void Rings(Shout s, double now) { if (Level(s, now) >= 1f) Start(s, now); }

        /// <summary>The voice may start this line, age seconds after it became true.</summary>
        public static bool MaySay(AnnouncerTrigger t, double age, double now) { Shout s = Of(t); return Off || Free(s, now) && age >= Rows[(int)s].Settles - 1e-6; }

        public static bool Waits(Shout s) => Rows[(int)s].Late == Late.Waits;

        public static void Clear() { _now = Shout.None; _from = _until = 0; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Clear(); Off = false; }

        // ---- who is who

        public static Shout Of(AnnouncerTrigger t)
        {
            switch (t)
            {
                case AnnouncerTrigger.Victory:
                case AnnouncerTrigger.Defeat:
                case AnnouncerTrigger.Draw: return Shout.Result;
                case AnnouncerTrigger.HatchAzure:
                case AnnouncerTrigger.HatchCrimson:
                case AnnouncerTrigger.HatchNeutral:
                case AnnouncerTrigger.BerserkHatch: return Shout.Hatch;
                case AnnouncerTrigger.EggSoon:
                case AnnouncerTrigger.BerserkLocked:
                case AnnouncerTrigger.KaijuKnockedOut:
                case AnnouncerTrigger.KaijuRecovers: return Shout.KaijuNews;
                case AnnouncerTrigger.FinalMinute: return Shout.LastMinute;
                case AnnouncerTrigger.HillTaken:
                case AnnouncerTrigger.HillTakenByEnemy:
                case AnnouncerTrigger.HillLost: return Shout.HillTurn;
                case AnnouncerTrigger.HillContested: return Shout.HillContested;
                case AnnouncerTrigger.MultiKo2:
                case AnnouncerTrigger.MultiKo3:
                case AnnouncerTrigger.MultiKo4:
                case AnnouncerTrigger.SecretHillAlone: return Shout.MyFeat;
                default: return Shout.Rule;   // the start, the first knock-out, the rally, a kaiju on the hill
            }
        }

        public static Shout Of(MomentId id, bool mine)
        {
            switch (id)
            {
                case MomentId.None: return Shout.None;
                case MomentId.Hatch: return Shout.Hatch;
                case MomentId.AllegianceTurns:
                case MomentId.Berserk:
                case MomentId.Quake:
                case MomentId.KaijuDown: return Shout.KaijuNews;
                case MomentId.Turnaround:
                case MomentId.AtTheWire:
                case MomentId.Finisher: return Shout.Result;
                case MomentId.MatchPoint: return Shout.LastMinute;
                default: return mine ? Shout.MyFeat : Shout.TheirFeat;
            }
        }

        /// <summary>A sound of the table (SoundTable) that announces something; every other one is the fight itself.</summary>
        public static Shout Of(string cue)
        {
            switch (cue)
            {
                case "match_time": return Shout.Result;
                case "kaiju_hatch": return Shout.Hatch;
                case "kaiju_slam": return Shout.KaijuStrike;
                case "my_death": return Shout.MyEnd;
                case "kaiju_ko":
                case "berserk_lock":
                case "sting_kaiju": return Shout.KaijuNews;
                case "kill_sting": return Shout.MyKill;
                case "hill_captured":
                case "hill_lost": return Shout.HillTurn;
                case "hill_contested": return Shout.HillContested;
                default: return Shout.None;
            }
        }
    }
}
