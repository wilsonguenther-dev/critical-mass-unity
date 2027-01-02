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

        /// <summary>The error line of a part whose scene did not come about. The reason stays on one line.</summary>
        public static string Line(string part, string why) =>
            $"{FailedTag} {part}: {(string.IsNullOrEmpty(why) ? "no reason given" : why.Replace('\n', ' ').Replace('\r', ' '))}";
    }
}
