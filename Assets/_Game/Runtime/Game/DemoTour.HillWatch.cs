using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart hill-watch: the wait after a knock-out. The player is knocked out far from the hill, near it, on it, and far
    /// again with reduced motion, by an enemy standing beside him, while three enemies stand on the hill so its line has something to
    /// count. Pictures at 1 s, 2.5 s, in the middle of the glide, at rest on the hill with its line, and when he is up again. Without and
    /// with -hillWatch the names are the same: compare-films.py hill-watch hill-watch-on. The knock-out goes in by the rules' own way
    /// (Damage.ApplyDamage from that enemy), so the board and the camera see the fighter who did it.
    /// </summary>
    public sealed partial class DemoTour
    {
        /// <summary>The moments after the knock-out (match seconds); 3.2 is the middle of the glide, 4.5 at rest with the line.</summary>
        static readonly double[] WatchAt = { 1.0, 2.5, 3.2, 4.5 };
        /// <summary>How far from the hill's middle the player stands (u): near is just outside the disc, on is inside it.</summary>
        const double WatchNear = 7, WatchOn = 1, WatchBeside = 1.5, WatchPadGap = 5;
        const int WatchOnHill = 3;

        IEnumerator HillWatchStops()
        {
            if (!InSandbox()) { Miss("watch-far", "no match to film it in"); yield break; }
            yield return Press("roster.others", "CLEAR");   // nobody of his own side in the way
            var theirs = new List<int>();
            bool[] before = new bool[World.ActorCount];
            for (int i = 1; i < World.ActorCount; i++) before[i] = World.Actors[i].Alive;
            yield return Press("roster.enemies", "ADD ALL");
            yield return Press("roster.freeze", "FROZEN");
            for (int i = 1; i < World.ActorCount && i < before.Length; i++)
                if (World.Actors[i].Alive && !before[i] && World.Actors[i].Team != Me.Team) theirs.Add(i);
            if (theirs.Count <= WatchOnHill) { Miss("watch-far", "not enough fighters of the other side"); yield break; }
            bool? was = FeelGate.ReduceMotionOverride;
            try
            {
                foreach (string where in new[] { "far", "near", "on", "far-still" })
                {
                    FeelGate.ReduceMotionOverride = where == "far-still" ? true : was;
                    yield return WatchOnce(where, theirs);
                }
            }
            finally
            {
                FeelGate.ReduceMotionOverride = was;
            }
            yield return Press("roster.enemies", "REMOVE ALL");
            yield return Press("roster.freeze", "MOVING");
        }

        /// <summary>The first walkable spot at about this far from the hill's middle toward his own pad.</summary>
        static void WatchSpot(double far, out double x, out double z)
        {
            double hx = World.Map.Hill.X, hz = World.Map.Hill.Z;
            var pad = World.Map.Pads[(int)Me.Team];
            double dx = pad.X - hx, dz = pad.Z - hz, d = System.Math.Sqrt(dx * dx + dz * dz);
            double ux = d > 1e-6 ? dx / d : 1, uz = d > 1e-6 ? dz / d : 0;
            if (far > d) far = d;
            for (double k = far; k >= 0; k -= 0.5)
            {
                x = hx + ux * k;
                z = hz + uz * k;
                if (Terraform.WalkableAt(World.Map, x, z)) return;
            }
            x = hx;
            z = hz;
        }

        IEnumerator WatchOnce(string where, List<int> theirs)
        {
            string name = "watch-" + where;
            yield return Up();
            if (!Playing) { Miss(name, "the match is over"); yield break; }
            var pad = World.Map.Pads[(int)Me.Team];
            double dpx = pad.X - World.Map.Hill.X, dpz = pad.Z - World.Map.Hill.Z;
            double far = where.StartsWith("far") ? System.Math.Sqrt(dpx * dpx + dpz * dpz) - WatchPadGap : where == "near" ? WatchNear : WatchOn;
            WatchSpot(far, out double px, out double pz);
            int by = theirs[0];
            var theirPad = World.Map.Pads[(int)World.Actors[by].Team];
            for (int i = 1; i < theirs.Count; i++)
            {
                int id = theirs[i];
                if (i <= WatchOnHill) StandAt(id, World.Map.Hill.X + (i - 2) * 1.5, World.Map.Hill.Z - 1.5);   // on the hill, for its line
                else StandAt(id, theirPad.X, theirPad.Z);   // the rest out of the picture
            }
            // his protection runs out, then he and the one who knocks him out stand side by side
            yield return Until(() => false, World.Config.Respawn.ProtectionSeconds + 0.5);
            StandAt(0, px, pz);
            StandAt(by, px + WatchBeside, pz);
            _lens = FindAnyObjectByType<CameraFollowTarget>();
            if (_lens != null) _lens.CutHome();
            yield return Until(() => false, 1);
            yield return BeginClip(name);
            Damage.ApplyDamage(World, 0, Me.MaxHp * 4 + Me.Hp, by, World.X[by], World.Z[by]);
            yield return Until(() => !Me.Alive, 0.5);
            if (Me.Alive) { EndClip(); Miss(name, "he stayed on his feet"); yield break; }
            double from = World.Match.Time, done = 0;
            foreach (double at in WatchAt)
            {
                yield return Until(() => false, at - done);
                done = at;
                yield return Shoot($"{name}-{at * 10:00}", () => !Me.Alive, "he was up already at " + (World.Match.Time - from));
            }
            yield return Until(() => Me.Alive, 8);
            yield return Until(() => false, 0.3);
            yield return Shoot(name + "-up", () => Me.Alive, "he did not come back");
            Scene(Me.Alive, $"{name}: he went down and did not come back");
            yield return Until(() => false, 1);
            EndClip();
        }
    }
}
