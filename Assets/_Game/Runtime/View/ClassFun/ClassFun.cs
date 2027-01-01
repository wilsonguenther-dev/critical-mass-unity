using System;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Sim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.View
{
    /// <summary>
    /// What is special about each class, shown the moment it matters: the Warrior who counts double on the hill, the blast that
    /// caught several, the friend who was saved, the load that streams into the egg, the Builder who hits harder by his own walls.
    /// The rules have all of it already; this only shows and sounds it, in a sandbox match. Off until the owners say yes.
    /// </summary>
    public static class ClassFun
    {
        public const string Flag = "-classFun";
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;

        static bool _on, _parsed;

        public static bool On
        {
            get
            {
                if (!_parsed) { _on = Default || Parse(Environment.GetCommandLineArgs()); _parsed = true; }
                return _on;
            }
        }

        public static bool Parse(string[] args) => args != null && Array.IndexOf(args, Flag) >= 0;

        /// <summary>Tests and films.</summary>
        public static void Set(bool on) { _on = on; _parsed = true; }

        // ---- the numbers, all in one place

        /// <summary>Warrior: the hill must change hands this soon after his step; one sign this often; the ring's sweep; the chip.</summary>
        public const double StepWindow = 0.5, SameWarriorEvery = 10;
        public const float SweepSeconds = 0.3f, ChipSeconds = 1.5f, SecondBeat = 0.17f;
        /// <summary>Healer: under this share of health a friend is nearly gone; the save counts if he still stands this much later.</summary>
        public const double SaveUnder = 0.3, StillUpSeconds = 5;
        public const float SavedSeconds = 1f, BarFlash = 0.5f, GlintSeconds = 0.3f;
        /// <summary>Demolitionist: how long a body pops, and when the blast is worth words.</summary>
        public const float PopSeconds = 0.4f, BlastWordsSeconds = 3f;
        public const int BlastWordsFrom = 3;
        /// <summary>Farmer: one piece every so often, all of them in no more than StreamSeconds; a full load is FullLoad pieces.</summary>
        public const float PieceEvery = 0.05f, StreamSeconds = 1f, FlySeconds = 0.35f;
        public const int FullLoad = 20;
        /// <summary>Builder: how strongly the ground is tinted, how fast it comes and goes, how much bigger his number is.</summary>
        public const float PatchAlpha = 0.15f, PatchFade = 0.3f, HomeNumber = 1.25f;

        // ---- small sums (pure; tests)

        /// <summary>Seconds between two pieces of a load: the whole stream, the last flight with it, fits in StreamSeconds.</summary>
        public static float PieceGap(int pieces) => pieces <= 1 ? 0f : Math.Min(PieceEvery, (StreamSeconds - FlySeconds) / (pieces - 1));

        /// <summary>The note of piece k of n: one octave from the first to the last; a single piece has the lowest.</summary>
        public static float PieceNote(int k, int n) => 0.8f * (float)Math.Pow(2.0, n <= 1 ? 0 : Math.Min(1.0, k / (double)(n - 1)));

        /// <summary>How far the ring at the egg swells: 2% a piece, never over 40%.</summary>
        public static float PulseSize(int pieces) => 1f + Math.Min(0.4f, 0.02f * Math.Max(0, pieces));

        /// <summary>"+N" at the egg: 100% for one piece, 180% for a full load.</summary>
        public static float FedSize(int pieces) => 1f + 0.8f * Math.Min(1f, Math.Max(0, pieces - 1) / (float)(FullLoad - 1));

        /// <summary>A blast's extra layer: 0 as it is today, 1 for two bodies, 2 for three or more.</summary>
        public static int BlastLayer(int hurt) => hurt >= BlastWordsFrom ? 2 : hurt == 2 ? 1 : 0;

        // ---- words

        public const string Double = "x2", Saved = "Saved";

        public static string Blast(int hurt) => "Blast! " + NumberCache.Int(hurt) + " hit";

        /// <summary>The Healer's own line on the results page; null when nobody was saved.</summary>
        public static string SavedLine(int friends) => friends <= 0 ? null : friends == 1 ? "You saved 1 friend." : "You saved " + NumberCache.Int(friends) + " friends.";

        // ---- what the rules say right now (read only)

        /// <summary>The share of the reduced-healing time that is left on a friend near this Healer, 0 when there is none to show.</summary>
        public static float WoundLeft(World w, int healer, int friend)
        {
            if (w == null || healer < 0 || healer >= w.ActorCount || friend < 0 || friend >= w.ActorCount || friend == healer) return 0f;
            Actor h = w.Actors[healer], f = w.Actors[friend];
            if (!h.Alive || h.Cls != ClassId.Healer || !f.Alive || f.Team != h.Team || !CombatFeel.Wounded(w, friend)) return 0f;
            double dx = w.X[friend] - w.X[healer], dz = w.Z[friend] - w.Z[healer], reach = CombatFeel.MendRange(w.Config);
            if (dx * dx + dz * dz > reach * reach) return 0f;
            int whole = Math.Max(1, CombatFeel.Ticks(w, CombatFeel.Cfg(w).WoundedSeconds));
            return (float)Math.Max(0.02, Math.Min(1.0, (w.Depth.Feel.WoundedUntil[friend] - w.Tick + 1) / (double)whole));
        }

        /// <summary>A living Builder within reach of his own team's walls: his blows land harder there.</summary>
        public static bool AtHome(World w, int id) =>
            w != null && id >= 0 && id < w.ActorCount && w.Actors[id].Alive && w.Actors[id].Cls == ClassId.Builder && CombatFeel.On(w) && CombatFeel.NearHome(w, id);

        /// <summary>Friends this fighter saved in the match that is on, or was just played.</summary>
        public static int SavedBy(int id) => id >= 0 && id < Saves.Length ? Saves[id] : 0;
        internal static int[] Saves = Array.Empty<int>();
    }
}
