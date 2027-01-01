// Demo tools: how a WALKING fighter gets along a wall and round its corners in a sandbox match. The switch and the numbers are
// SlideDemoConfig (Demo/DemoHooks.Slide.cs); while it is off nothing here is called.
using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;

namespace CriticalMass.Sim.Core
{
    public static partial class Collide
    {
        /// <summary>True only inside MoveActor for an own walking step of a fighter the sandbox rule is on for.</summary>
        private static bool _round;

        /// <summary>How the first stretch of a wall ended: the trace ran out on it, the wall ended (a corner to go round), or another wall stood in the way.</summary>
        private const int EndNone = 0, EndOpen = 1, EndPocket = 2;

        /// <summary>
        /// A walking sub-step (sx, sz) from (px, pz) that a wall stopped. The walls are cells, so a round wall is a flight of little
        /// stairs: pushed at one, a body stands in a notch with nothing to slide along, and a few degrees off straight it keeps a few
        /// hundredths of its pace. Here the body follows the wall's outline instead, with its own square kept clear of every blocked
        /// cell: to the side it leans to; to the other side only round a corner it merely brushes, or out of a notch. How fast: by
        /// how far that way leads where it wants to go (never faster than its own step). A push straight at a wall still stops.
        /// False = nothing better than the plain push-out.
        /// </summary>
        private static bool RoundWall(World w, double px, double pz, double sx, double sz, double r, bool xHit, bool zHit, ref double lx, ref double lz)
        {
            bool climb = TerrainHeight.ClimbSeen;   // the looks below are not steps: only the step itself may say "this is a ledge to climb"
            bool found = RoundWallCore(w, px, pz, sx, sz, r, xHit, zHit, climb, ref lx, ref lz);
            TerrainHeight.ClimbSeen = climb;
            return found;
        }

        private static bool RoundWallCore(World w, double px, double pz, double sx, double sz, double r, bool xHit, bool zHit, bool ledge, ref double lx, ref double lz)
        {
            SlideDemoConfig c = DemoHooks.Cfg(w).Slide;
            double step = Math.Sqrt(sx * sx + sz * sz);
            if (step < 1e-9) return false;
            double ux = sx / step, uz = sz / step;
            // Up against whatever stopped it.
            double x = px, z = pz;
            if (xHit) AxisMove(w, z, ref x, true, sx, r);
            if (zHit) AxisMove(w, x, ref z, false, sz, r);
            int dx = sx > 0 ? 1 : -1, dz = sz > 0 ? 1 : -1;
            bool onX = xHit && FaceBlocked(w, x, z, dx, 0, r), onZ = zHit && FaceBlocked(w, x, z, 0, dz, r);
            if (!onX && !onZ) return false;
            int tx, tz, nx, nz;   // the way to go along the wall, and the way into it
            double lead;
            bool round = false;   // the way leads round a corner (not just along the wall)
            if (onX && onZ)
            {
                // In a notch: back out along the one wall or the other, whichever leads on.
                TraceWall(w, x, z, 0, -dz, dx, 0, r, c.Look, ux, uz, out _, out _, out double a, out int endA, out double leadA, out _);
                TraceWall(w, x, z, -dx, 0, 0, dz, r, c.Look, ux, uz, out _, out _, out double b, out int endB, out double leadB, out _);
                if (endA != EndOpen || a > c.NotchReach) leadA = 0;
                if (endB != EndOpen || b > c.NotchReach) leadB = 0;
                if (leadA >= leadB) { tx = 0; tz = -dz; nx = dx; nz = 0; lead = leadA; }
                else { tx = -dx; tz = 0; nx = 0; nz = dz; lead = leadB; }
                round = true;
            }
            else
            {
                nx = onX ? dx : 0;
                nz = onX ? 0 : dz;
                tx = onX ? 0 : dx;
                tz = onX ? dz : 0;
                if (onX ? sz == 0 : sx == 0) { tx = onX ? 0 : 1; tz = onX ? 1 : 0; }
                double with = ux * tx + uz * tz;   // 0 = straight at the wall, 1 = along it
                TraceWall(w, x, z, tx, tz, nx, nz, r, c.Look, ux, uz, out _, out _, out double near, out int end, out double leadWith, out double onWith);
                TraceWall(w, x, z, -tx, -tz, nx, nz, r, c.Look, ux, uz, out _, out _, out double far, out int endBack, out double leadBack, out double onBack);
                lead = Math.Max(with, end == EndOpen ? leadWith : 0);
                bool lean = with <= c.BrushMaxLean;
                // Straight on, the two sides are equals: the nearer corner.
                double reach = with < c.LeanFrom ? c.StraightReach : c.BrushReach;
                bool brushWith = end == EndOpen && near <= reach, brushBack = lean && endBack == EndOpen && far <= reach && !(brushWith && near <= far);
                bool stair = near + far <= c.NotchReach;   // one stair of a round wall: closed at one end, open at the other
                // Back out of a stair only when that gets him further than its closed end does: from both ends of one stair the same answer,
                // or he trembles on the spot between two of them.
                if (end == EndPocket && endBack == EndOpen && stair && leadBack >= c.LeanFrom && onBack > onWith + 1e-3 || brushBack && leadBack > lead)
                {
                    tx = -tx;
                    tz = -tz;
                    lead = leadBack;
                    round = true;
                }
                else if (!brushWith && with < c.LeanFrom && !(stair && endBack == EndPocket)) lead = with;   // straight at a wall, its corner out of reach: stop
                // Pushing at a ledge it can climb: let it climb, unless it only brushes the corner.
                if (ledge && !brushWith && !brushBack && with < c.ClimbLean) return false;
            }
            if (lead < c.LeanFrom) return false;
            double keep = PaceAlong(c, lead);
            if (round && keep < c.KeepRound) keep = c.KeepRound;
            double budget = step * keep - Math.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
            double plain = (lx - px) * ux + (lz - pz) * uz;
            if (budget <= 0) return false;
            TraceWall(w, x, z, tx, tz, nx, nz, r, budget, ux, uz, out double ox, out double oz, out _, out _, out _, out _);
            if (!BoxFits(w, ox, oz, r)) return false;
            // The plain push-out already did as well on the same side (a corner it has just passed): keep it.
            if ((lx - px) * tx + (lz - pz) * tz >= 0 && plain >= (ox - px) * ux + (oz - pz) * uz && plain >= step * keep * lead) return false;
            lx = ox;
            lz = oz;
            return true;
        }

        /// <summary>The share of his pace a body keeps along a wall that leads `lead` (1 = exactly, 0 = not at all) where he wants to go.</summary>
        private static double PaceAlong(SlideDemoConfig c, double lead)
        {
            double keep = lead < c.LeanFrom ? 0
                : lead >= c.LeanFull ? c.Keep
                : lead >= c.LeanGood ? c.KeepGood + (c.Keep - c.KeepGood) * (lead - c.LeanGood) / (c.LeanFull - c.LeanGood)
                : c.KeepGood * (lead - c.LeanFrom) / (c.LeanGood - c.LeanFrom);
            return keep > lead ? keep : lead;
        }

        /// <summary>Along the rail of a slanting bridge (aStep: the step's own part along it, dl: what is left of its part across): the same share as along a wall,
        /// and round the bridge's end, when that is as near as a corner he goes round.</summary>
        private static double RailPace(World w, BridgeSpan s, double x, double z, double aStep, double dl, double sx, double sz)
        {
            double len = Math.Sqrt(sx * sx + sz * sz);
            SlideDemoConfig c = DemoHooks.Cfg(w).Slide;
            double keep = PaceAlong(c, Math.Abs(aStep) / len), a = BridgeSpans.Along(s, x, z), end = aStep < 0 ? a : s.Len - a;
            if (keep < c.KeepRound && end <= c.StraightReach && Math.Abs(aStep) > 1e-6 * len) keep = c.KeepRound;
            double along = len * keep;
            double room = Math.Sqrt(Math.Max(0, len * len - dl * dl));
            if (along > room) along = Math.Max(room, Math.Abs(aStep));
            return aStep < 0 ? -along : along;
        }

        /// <summary>Cosines and sines of 20, 40, 60 and 80 degrees (literal constants, no trig call).</summary>
        internal static readonly double[] AsideCos = { 0.93969262078590843, 0.76604444311897801, 0.5, 0.17364817766693041 }, AsideSin = { 0.34202014332566871, 0.64278760968653925, 0.86602540378443871, 0.98480775301220802 };

        /// <summary>Half on a slanting bridge, half on the land's stairs, where no rule above has an answer: the step turned by as little
        /// as gets it to a place he may stand.</summary>
        private static bool StepAside(World w, double px, double pz, double sx, double sz, double r, out double ox, out double oz)
        {
            for (int k = 0; k < AsideCos.Length; k++)
            {
                for (int side = 1; side >= -1; side -= 2)
                {
                    double c = AsideCos[k], s = AsideSin[k] * side;
                    ox = JsMath.F32(px + sx * c - sz * s);
                    oz = JsMath.F32(pz + sx * s + sz * c);
                    if (ActorFits(w, ox, oz, r)) return true;
                }
            }
            ox = px;
            oz = pz;
            return false;
        }

        /// <summary>The step does not head along the bridge (more than 65 degrees off its line, the rail's own measure): he is not crossing it.
        /// Anyone who is keeps the rail rules untouched, or he stalls at its mouth (BridgeCrossingSweepTests under the sandbox rules).</summary>
        private static bool AcrossRail(BridgeSpan s, double sx, double sz) => Math.Abs(sx * s.Ux + sz * s.Uz) < RailAlongFraction * Math.Sqrt(sx * sx + sz * sz);

        /// <summary>Somebody who wants over bridge s stands beside its mouth with the land's edge before him: a step along the edge towards the bridge's line.</summary>
        private static bool BesideMouth(World w, BridgeSpan s, double px, double pz, double sx, double sz, double r, bool xHit, bool zHit, out double ox, out double oz)
        {
            double l0 = BridgeSpans.Lateral(s, px, pz), go = Math.Min(Math.Abs(l0), DemoHooks.Cfg(w).Slide.KeepRound * Math.Sqrt(sx * sx + sz * sz));
            if (xHit)
            {
                ox = px;
                oz = JsMath.F32(pz + (l0 * s.Ux > 0 ? -go : go));
                if (go > 1e-4 && ActorFits(w, ox, oz, r)) return true;
            }
            ox = JsMath.F32(px + (l0 * s.Uz > 0 ? go : -go));
            oz = pz;
            return zHit && go > 1e-4 && ActorFits(w, ox, oz, r);
        }

        /// <summary>What stopped the sub-step is something that stands there (a wall, a crate, a raised block), not the land's edge.</summary>
        private static bool HitsSolid(World w, double px, double pz, double sx, double sz, double r, bool xHit, bool zHit)
        {
            bool climb = TerrainHeight.ClimbSeen, solid = false;
            if (xHit) solid = SolidLine(w, JsMath.FloorToInt(px + sx + (sx > 0 ? r + RangeEps : -r - RangeEps)), pz, r, true);
            if (!solid && zHit) solid = SolidLine(w, JsMath.FloorToInt(pz + sz + (sz > 0 ? r + RangeEps : -r - RangeEps)), px, r, false);
            TerrainHeight.ClimbSeen = climb;
            return solid;
        }

        private static bool SolidLine(World w, int line, double other, double r, bool column)
        {
            MapDef map = w.Map;
            int a = JsMath.FloorToInt(other - r - RangeEps), b = JsMath.FloorToInt(other + r + RangeEps);
            for (int i = a; i <= b; i++)
            {
                int cx = column ? line : i, cz = column ? i : line;
                if (MapGrid.InBounds(map, cx, cz) && map.Cells[cz * map.Width + cx] != Cell.Void && CellBlocks(w, cx, cz, false)) return true;
            }
            return false;
        }

        /// <summary>A blocked cell stands directly against the body's side facing (nx, nz).</summary>
        private static bool FaceBlocked(World w, double x, double z, int nx, int nz, double r)
        {
            return nx != 0
                ? RowBlocked(w, JsMath.FloorToInt(x + nx * (r + 2 * Skin)), z, r, false)
                : ColBlocked(w, JsMath.FloorToInt(z + nz * (r + 2 * Skin)), x, r, false);
        }

        /// <summary>Slides the body up to d (at most about 1) along one axis against the grid; the distance it went.</summary>
        private static double Glide(World w, ref double x, ref double z, int tx, int tz, double d, double r)
        {
            double x0 = x, z0 = z;
            for (int half = 0; half < 2; half++)   // half a cell at a time: a whole one could step over a cell
            {
                if (tx != 0) AxisMove(w, z, ref x, true, tx * d * 0.5, r);
                else AxisMove(w, x, ref z, false, tz * d * 0.5, r);
            }
            return Math.Abs(x - x0) + Math.Abs(z - z0);
        }

        /// <summary>
        /// Walks the body's square along the outline of the blocked cells for `length`, hand on the wall: from (x, z), going (tx, tz)
        /// with the wall on its (nx, nz) side; where the wall ends it turns round the corner, where another stands in the way it
        /// turns along that. Out: where it gets to, how long the first stretch was and how it ended, and the best share of the
        /// distance walked that leads along (ux, uz), looked at from one unit on; on = the furthest it gets along (ux, uz).
        /// </summary>
        private static void TraceWall(World w, double x, double z, int tx, int tz, int nx, int nz, double r, double length, double ux, double uz,
            out double ex, out double ez, out double first, out int firstEnd, out double lead, out double on)
        {
            double x0 = x, z0 = z, gone = 0;
            first = 0;
            firstEnd = EndNone;
            lead = 0;
            on = 0;
            for (int leg = 0; leg < 16 && length - gone > 1e-6; leg++)
            {
                double trail = (tx != 0 ? x * tx : z * tz) - r;   // the back edge, counted along the way it goes
                double next = Math.Floor(trail + 1e-4) + 1 - trail + Skin;   // to where the back edge has just left its cell
                double go = Math.Min(next, length - gone);
                double went = Glide(w, ref x, ref z, tx, tz, go, r);
                gone += went;
                on = Math.Max(on, (x - x0) * ux + (z - z0) * uz);
                if (firstEnd == EndNone) first += went;
                bool stopped = went < go - 1e-4;
                bool open = !stopped && go == next && !FaceBlocked(w, x, z, nx, nz, r);
                if (gone >= 1 || stopped || open || length - gone <= 1e-6)
                {
                    double p = ((x - x0) * ux + (z - z0) * uz) / Math.Max(1, gone);
                    if (p > lead) lead = p;
                }
                if (stopped)
                {
                    if (firstEnd == EndNone) firstEnd = EndPocket;
                    int ox = nx, oz = nz;
                    nx = tx;
                    nz = tz;
                    tx = -ox;
                    tz = -oz;
                }
                else if (open)
                {
                    if (firstEnd == EndNone) firstEnd = EndOpen;
                    int ox = tx, oz = tz;
                    tx = nx;
                    tz = nz;
                    nx = -ox;
                    nz = -oz;
                    gone += Glide(w, ref x, ref z, tx, tz, Math.Min(3 * Skin, Math.Max(0, length - gone)), r);   // past the edge: the wall is at its side again
                }
            }
            ex = x;
            ez = z;
        }
    }
}
