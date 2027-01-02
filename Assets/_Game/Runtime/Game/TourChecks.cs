using System;
using System.Collections.Generic;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// The pure half of how -demoTour stages a scene and says when it did not come about: squares searched outward from a fighter, the axis a
    /// Builder's wall runs along, and the one error line a failed part writes. No World, no Unity: tests call it as it is.
    /// </summary>
    public static class TourChecks
    {
        /// <summary>The fixed start of the line a part whose scene did not come about writes, as an error. tools/look/compare-films.py greps it.</summary>
        public const string FailedTag = "[CM.Tour] PART-FAILED";

        /// <summary>The squares round (cx, cz) out to maxRing, the nearest ring first: the square itself, then each ring walked in the same
        /// order every time (along its bottom edge, up its right, back along its top, down its left), so two runs try the same squares.</summary>
        public static IEnumerable<(int X, int Z)> Rings(int cx, int cz, int maxRing)
        {
            yield return (cx, cz);
            for (int r = 1; r <= maxRing; r++)
            {
                for (int x = cx - r; x < cx + r; x++) yield return (x, cz - r);
                for (int z = cz - r; z < cz + r; z++) yield return (cx + r, z);
                for (int x = cx + r; x > cx - r; x--) yield return (x, cz + r);
                for (int z = cz + r; z > cz - r; z--) yield return (cx - r, z);
            }
        }

        /// <summary>The first squares, nearest first, that pass ok, at most count of them and each at least gap squares (straight line) from the
        /// ones already taken, so the camera can try places that differ.</summary>
        public static List<(int X, int Z)> FirstOpen(int cx, int cz, int maxRing, int count, double gap, Func<int, int, bool> ok)
        {
            var found = new List<(int X, int Z)>();
            if (ok == null || count <= 0) return found;
            foreach ((int x, int z) in Rings(cx, cz, maxRing))
            {
                bool near = false;
                foreach ((int fx, int fz) in found)
                    if ((fx - x) * (fx - x) + (fz - z) * (fz - z) < gap * gap) { near = true; break; }
                if (near || !ok(x, z)) continue;
                found.Add((x, z));
                if (found.Count >= count) break;
            }
            return found;
        }

        /// <summary>The way a Builder's wall runs when he aims along (ux, uz): across the nearer axis, ties to x, as BuilderWalls plans it.</summary>
        public static void Across(double ux, double uz, out int dx, out int dz)
        {
            if (Math.Abs(ux) >= Math.Abs(uz)) { dx = 0; dz = 1; }
            else { dx = 1; dz = 0; }
        }

        /// <summary>The parts with a postcondition, and how many scenes each checks in one run (above and third person are two): a part is failed
        /// when one of them did not come about, and also when fewer were checked, because it stopped before them. Every other part has none yet.</summary>
        public static readonly IReadOnlyDictionary<string, int> Scenes = new Dictionary<string, int>
        {
            { "tall-walls", 2 },   // the wall stands after one press, and is tall after the second with the rule on
            { "big-bang", 2 },     // the blast hurts all three, no wall between where the TNT lies and them, nothing before the lens
            { "egg-trail", 2 },    // a load at the start (and its dots with the switch on), and he reaches the egg with it
            { "egg-feels", 2 },    // the egg hatches in front of the lens
            { "hill-watch", 4 },   // he goes down and comes back, at each of the four places
            { "weak-walls", 8 },   // a wall square at each of the four kinds of place, from above and in third person, unchanged while filmed
            { "reach-line", 2 },   // the line shows with the switch on; the kaiju is down for the card
            { "clear-knot", 6 },   // each knot picture: his shield up, and a friend behind an enemy as the lens sees them
            { "in-reach", 4 },     // the one and the three: an enemy inside his reach as the picture is taken
            { "his-hill-rule", 2 },// that side's kaiju awake on the hill it holds, no point for it with the rule on, and the line says so
            { "kaiju-close", 6 },  // the kaiju awake, in the picture, and as near him as the part puts it
            { "hatch-moment", 4 }, // the egg not hatched at the last picture before, hatched inside the film
            { "edge-fall", 3 },    // the leap from above and in third person, and the stomp's throw: off the island by a fall with -edgeFall, held by the rim without
        };

        /// <summary>A rim to leap or be thrown from along (ux, uz): ground under (x, z) and for two steps back, open sky within one step ahead, and nothing but
        /// sky from there out to reach, so the jump finds no place to land. sky and ground: per point, read off the map.</summary>
        public static bool Rim(Func<double, double, bool> sky, Func<double, double, bool> ground, double x, double z, double ux, double uz, double reach)
        {
            if (sky == null || ground == null) return false;
            if (!ground(x, z) || !ground(x - ux, z - uz) || !ground(x - 2 * ux, z - 2 * uz)) return false;
            double first = -1;
            for (double d = 0.5; d <= 1.0001 && first < 0; d += 0.25) if (sky(x + ux * d, z + uz * d)) first = d;
            if (first < 0) return false;
            for (double d = first + 0.25; d <= reach + 0.0001; d += 0.25) if (!sky(x + ux * d, z + uz * d)) return false;
            return true;
        }

        /// <summary>What the leap left to see; null when it came about. On: he went down by a fall and came back within beside of the rim. Off: the rim held
        /// him: he is up, on the island.</summary>
        public static string LeapCameAbout(bool on, bool down, bool byFall, bool back, double fromRim, double beside, bool onIsland)
        {
            if (!on) return down ? "he went down with the rule off" : onIsland ? null : "he stands over the sky with the rule off";
            if (!down) return "he did not go off the edge";
            if (!byFall) return "he went down, but not by a fall";
            if (!back) return "he did not come back";
            return fromRim <= beside ? null : $"he came back {fromRim:0.0} u from the rim, not beside it";
        }

        /// <summary>What the stomp left to see; null when it came about. On: the fighter went down by a fall, the kaiju's knock-out (no enemy fighter hit him
        /// before). Off: the rim held him.</summary>
        public static string ThrowCameAbout(bool on, bool down, bool byFall, bool kaijus, bool onIsland)
        {
            if (!on) return down ? "he went down with the rule off" : onIsland ? null : "he stands over the sky with the rule off";
            if (!down) return "the stomp did not throw him off";
            if (!byFall) return "he went down, but not by a fall";
            return kaijus ? null : "his fall was not the kaiju's knock-out";
        }

        /// <summary>The one at (bx, bz) stands behind the one at (fx, fz) as a lens at (lx, lz) on the ground sees them: further from the lens along the
        /// line through the front one, at most aside off that line, and at most gap beyond the front one.</summary>
        public static bool Behind(double lx, double lz, double fx, double fz, double bx, double bz, double aside, double gap)
        {
            double dx = fx - lx, dz = fz - lz, len = Math.Sqrt(dx * dx + dz * dz);
            if (len < 1e-6) return false;
            dx /= len;
            dz /= len;
            double along = (bx - fx) * dx + (bz - fz) * dz, off = Math.Abs(-(bx - fx) * dz + (bz - fz) * dx);
            return along > 0.2 && along <= gap && off <= aside;
        }

        /// <summary>A point the camera sees, from its viewport position (Camera.WorldToViewportPoint): in front of the lens and inside the picture.</summary>
        public static bool InView(double vx, double vy, double vz) => vz > 0 && vx >= 0 && vx <= 1 && vy >= 0 && vy <= 1;

        /// <summary>Null when the part has no postcondition or all its scenes were checked; else why it failed. Pure; a failed scene says so itself.</summary>
        public static string Verdict(string part, int checkedScenes)
        {
            if (part == null || !Scenes.TryGetValue(part, out int want) || checkedScenes >= want) return null;
            return $"it stopped before its scene: {checkedScenes} of {want} checked";
        }

        /// <summary>The tour's last summary line: which parts failed.</summary>
        public static string Summary(IReadOnlyCollection<string> failed) =>
            failed == null || failed.Count == 0 ? "[CM.Tour] parts failed: 0" : $"[CM.Tour] parts failed: {failed.Count} ({string.Join(", ", failed)})";

        /// <summary>The part and reason of a PART-FAILED line, as tools/look/compare-films.py reads it: the fixed start, then "part: why".
        /// Unity's log may put a time or other words before it; the line is found anywhere.</summary>
        public static bool TryParse(string line, out string part, out string why)
        {
            part = why = null;
            if (string.IsNullOrEmpty(line)) return false;
            int at = line.IndexOf(FailedTag + " ", StringComparison.Ordinal);
            if (at < 0) return false;
            string rest = line.Substring(at + FailedTag.Length + 1);
            int colon = rest.IndexOf(": ", StringComparison.Ordinal);
            if (colon <= 0 || rest.Substring(0, colon).IndexOf(' ') >= 0) return false;
            part = rest.Substring(0, colon);
            why = rest.Substring(colon + 2).TrimEnd();
            return true;
        }

        /// <summary>The error line of a part whose scene did not come about. The reason stays on one line.</summary>
        public static string Line(string part, string why) =>
            $"{FailedTag} {part}: {(string.IsNullOrEmpty(why) ? "no reason given" : why.Replace('\n', ' ').Replace('\r', ' '))}";
    }
}
