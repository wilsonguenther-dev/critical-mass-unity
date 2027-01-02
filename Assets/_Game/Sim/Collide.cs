using System;
using System.Collections.Generic;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;

namespace CriticalMass.Sim.Core
{
    /// <summary>
    /// Collision (browser collide.ts): actor squares against the grid, then soft actor-actor separation.
    /// <para>CM-32: an AIRBORNE actor (Actor.AirLen &gt; 0, Jump.cs) also passes over in-map VOID cells (a gap), never over
    /// walls, water, intact breakables, barricades or the map edge. Landing is guarded by Jump.cs with FootprintClear.</para>
    /// <para>DG-02 / CM-33 (browser branch cm/CM-33 at 003c970, D-069): DIAGONAL bridges are walked against a straight
    /// rail, not the cell staircase. The cell raster is unchanged. A grounded actor may also stand where its circle lies
    /// within BridgeHalfWidth - r (+ DeckPad) of a diagonal span's centre segment, the axis cells under it are walkable and
    /// every blocked cell its square touches is in-map VOID (the staircase notches under the drawn deck). Near a diagonal
    /// span a step the box rule would block is accepted when it lands on that deck, else slid along the rail. Off every
    /// rail capture zone, and for any step the box rule does not block from a box-legal start, the result is bit-identical
    /// to the plain push-out.</para>
    /// </summary>
    public static partial class Collide
    {
        /// <summary>Push-out margin so a resting actor sits strictly clear of blocked cells (far above the Float32 ulp).</summary>
        private const double Skin = 1e-3;

        /// <summary>Cell-range tolerance, applied outward: an edge within RangeEps of a cell boundary touches the next cell.</summary>
        private const double RangeEps = 1e-6;

        /// <summary>Max distance per collision sub-step (well under one cell, so no tunnelling).</summary>
        private const double MaxSubstep = 0.4;

        /// <summary>
        /// CM-33: deck band pad beyond BridgeHalfWidth - r. DERIVED: much more than the Float32 ulp at x &lt; 128 (7.6e-6),
        /// so a rail target set exactly on the band edge always tests as on the deck; much less than the view's deck margin.
        /// </summary>
        public const double DeckPad = 0.01;

        /// <summary>CM-33: lateral reach beyond BridgeHalfWidth within which a blocked step is slid along a diagonal rail. [guess]</summary>
        public const double RailCapture = 1.0;

        /// <summary>Browser MAX_RADIUS: the largest of the warrior, farmer and miner radii, read from the world's config.</summary>
        private static double MaxRadius(GameConfig c)
        {
            return Math.Max(c.Class(ClassId.Warrior).Radius, Math.Max(c.Class(ClassId.Farmer).Radius, c.Class(ClassId.Miner).Radius));
        }

        private static int[] Neighbours = new int[64];

        /// <summary>Collision radius of actor id (its class radius).</summary>
        public static double ActorRadius(World w, int id)
        {
            return w.Config.Class(w.Actors[id].Cls).Radius;
        }

        /// <summary>True when cell (cx, cz) blocks the actor: any non-walkable cell.</summary>
        private static bool CellBlocks(World w, int cx, int cz, bool air)
        {
            MapDef map = w.Map;
            // b15 terrain height: a walkable cell too far above the mover blocks it (TerrainHeight.SweepStep set the mover).
            if (MapGrid.IsWalkable(map, cx, cz)) return map.Lift != null && TerrainHeight.BlocksMover(map, cz * map.Width + cx);
            // CM-32: airborne actors pass over in-map VOID. CM b13: and over a short wall (Cell.LowWall); walking does not.
            return !(air && MapGrid.InBounds(map, cx, cz) && (map.Cells[cz * map.Width + cx] == Cell.Void || map.Cells[cz * map.Width + cx] == Cell.LowWall   // b13-hook
                || DemoHooks.JumpsStone(w, cx, cz) || DemoHooks.HopsTall(w, DemoHooks.Mover, cx, cz)));   // demo-hook
        }

        private static bool RowBlocked(World w, int cx, double z, double r, bool air)
        {
            int z0 = JsMath.FloorToInt(z - r - RangeEps);
            int z1 = JsMath.FloorToInt(z + r + RangeEps);
            for (int cz = z0; cz <= z1; cz++) if (CellBlocks(w, cx, cz, air)) return true;
            return false;
        }

        private static bool ColBlocked(World w, int cz, double x, double r, bool air)
        {
            int x0 = JsMath.FloorToInt(x - r - RangeEps);
            int x1 = JsMath.FloorToInt(x + r + RangeEps);
            for (int cx = x0; cx <= x1; cx++) if (CellBlocks(w, cx, cz, air)) return true;
            return false;
        }

        /// <summary>
        /// CM-32: true when actor id may stand centred at (x, z): the box rule (its square touches only walkable cells) or
        /// a diagonal deck (CM-33). Jump.cs lands an actor only where this holds; DG-02 coyote time reads it for support.
        /// </summary>
        public static bool FootprintClear(World w, int id, double x, double z)
        {
            return ActorFits(w, x, z, ActorRadius(w, id));
        }

        /// <summary>The plain box rule: the square of half side r centred at (x, z) touches only walkable cells.</summary>
        private static bool BoxFits(World w, double x, double z, double r)
        {
            int x0 = JsMath.FloorToInt(x - r - RangeEps);
            int x1 = JsMath.FloorToInt(x + r + RangeEps);
            int z0 = JsMath.FloorToInt(z - r - RangeEps);
            int z1 = JsMath.FloorToInt(z + r + RangeEps);
            for (int cz = z0; cz <= z1; cz++) for (int cx = x0; cx <= x1; cx++) if (!MapGrid.IsWalkable(w.Map, cx, cz)) return false;
            return true;
        }

        /// <summary>CM-33: every non-walkable cell the square touches is in-map VOID (no wall, water, breakable, barricade or edge).</summary>
        private static bool OnlyVoidBlocks(World w, double x, double z, double r)
        {
            MapDef map = w.Map;
            int x0 = JsMath.FloorToInt(x - r - RangeEps);
            int x1 = JsMath.FloorToInt(x + r + RangeEps);
            int z0 = JsMath.FloorToInt(z - r - RangeEps);
            int z1 = JsMath.FloorToInt(z + r + RangeEps);
            for (int cz = z0; cz <= z1; cz++)
            {
                for (int cx = x0; cx <= x1; cx++)
                {
                    if (MapGrid.IsWalkable(map, cx, cz)) continue;
                    if (!MapGrid.InBounds(map, cx, cz) || map.Cells[cz * map.Width + cx] != Cell.Void) return false;
                }
            }
            return true;
        }

        /// <summary>CM-33: the axis cells under the body (along a - r, a, a + r, clamped to the span) are walkable: the deck is intact.</summary>
        private static bool AxisSupported(World w, BridgeSpan s, double a, double r)
        {
            for (int k = -1; k <= 1; k++)
            {
                double t = a + k * r;
                if (t < 0) t = 0;
                else if (t > s.Len) t = s.Len;
                if (!MapGrid.IsWalkable(w.Map, JsMath.FloorToInt(s.X0 + s.Ux * t), JsMath.FloorToInt(s.Z0 + s.Uz * t))) return false;
            }
            return true;
        }

        /// <summary>
        /// CM-33: the diagonal span whose deck carries a circle of radius r at (x, z), else null: the centre within
        /// BridgeHalfWidth - r + DeckPad of the span's centre segment, the deck intact under it and only VOID among the
        /// blocked cells its square touches. First match in table order (deterministic).
        /// </summary>
        public static BridgeSpan DeckSpanAt(World w, double x, double z, double r)
        {
            double band = SkybreakBasinMap.BridgeHalfWidth - r + DeckPad;
            bool voidChecked = false;
            IReadOnlyList<BridgeSpan> spans = BridgeSpans.Diagonal;
            for (int k = 0; k < spans.Count; k++)
            {
                BridgeSpan s = spans[k];
                if (BridgeSpans.Distance(s, x, z) > band) continue;
                if (!AxisSupported(w, s, BridgeSpans.Along(s, x, z), r)) continue;
                if (!voidChecked)
                {
                    if (!OnlyVoidBlocks(w, x, z, r)) return null;
                    voidChecked = true;
                }
                return s;
            }
            return null;
        }

        /// <summary>CM-33: true when a grounded circle of radius r may stand at (x, z): the box rule, or on a diagonal deck.</summary>
        public static bool ActorFits(World w, double x, double z, double r)
        {
            return BoxFits(w, x, z, r) || DeckSpanAt(w, x, z, r) != null;
        }

        /// <summary>
        /// CM-33: the diagonal span whose rail captures (x, z): along within [-BridgeHalfWidth, Len + BridgeHalfWidth] and
        /// |lateral| at most BridgeHalfWidth + RailCapture; the smallest |lateral| wins, ties to the first in table order.
        /// </summary>
        private static BridgeSpan RailSpanAt(double x, double z)
        {
            double hw = SkybreakBasinMap.BridgeHalfWidth;
            BridgeSpan best = null;
            double bestL = hw + RailCapture;
            IReadOnlyList<BridgeSpan> spans = BridgeSpans.Diagonal;
            for (int k = 0; k < spans.Count; k++)
            {
                BridgeSpan s = spans[k];
                double a = BridgeSpans.Along(s, x, z);
                if (a < -hw || a > s.Len + hw) continue;
                double l = Math.Abs(BridgeSpans.Lateral(s, x, z));
                if (l < bestL || (best == null && l <= bestL))
                {
                    best = s;
                    bestL = l;
                }
            }
            return best;
        }

        /// <summary>
        /// DG-02 (not in the browser; fixes the browser branch's own failing "-60..+60 deg" case): a blocked step from a
        /// box-legal start, heading along the span (|along part| at least RailAlongFraction of the step), tries the rail
        /// before the plain slide (lx, lz) when the start is OFF the deck band, or when the plain slide keeps less than half
        /// of the step's along part. Without it the plain slide drags a body walking 15 to 60 degrees off the axis down the
        /// staircase beside the deck into a riser corner, where it oscillates (rail pull up, plain slide down) and never
        /// crosses, or slides it backwards along the island edge at a bridge mouth. A step across the axis keeps the plain slide.
        /// </summary>
        private static bool RailFirst(BridgeSpan s, double x, double z, double lx, double lz, double sx, double sz, double r)
        {
            double aStep = sx * s.Ux + sz * s.Uz;
            if (Math.Abs(aStep) < RailAlongFraction * BridgeSpans.Hypot(sx, sz)) return false;
            double band = SkybreakBasinMap.BridgeHalfWidth - r;
            if (Math.Abs(BridgeSpans.Lateral(s, x, z)) > band + DeckPad) return true;
            double plainAlong = (lx - x) * s.Ux + (lz - z) * s.Uz;
            return (aStep > 0 ? plainAlong : -plainAlong) < 0.5 * Math.Abs(aStep);
        }

        /// <summary>
        /// DG-02 (not in the browser): a free step heading along the span (RailFirst's along test) from the band edge or
        /// beyond, over the chasm part (axis cell BRIDGE), whose end would sit further from the axis (the staircase beside a diagonal deck),
        /// keeps its along part and no outward lateral part: the body rides the rail line instead of drifting down the
        /// staircase into a riser corner. False (use the free step) anywhere else, or when that end does not fit.
        /// </summary>
        private static bool NoOutwardDrift(World w, BridgeSpan s, double x, double z, double tx, double tz, double sx, double sz, double r, out double ox, out double oz)
        {
            ox = tx;
            oz = tz;
            double aStep = sx * s.Ux + sz * s.Uz;
            if (Math.Abs(aStep) < RailAlongFraction * BridgeSpans.Hypot(sx, sz)) return false;
            double band = SkybreakBasinMap.BridgeHalfWidth - r;
            double l0 = BridgeSpans.Lateral(s, x, z);
            double lt = BridgeSpans.Lateral(s, tx, tz);
            if (Math.Abs(lt) <= band + DeckPad || Math.Abs(lt) <= Math.Abs(l0) || Math.Abs(l0) < band) return false;
            // Over the chasm part only (the axis cell under the body is BRIDGE), never on a landing.
            double a0 = BridgeSpans.Along(s, x, z);
            if (MapGrid.CellAt(w.Map, s.X0 + s.Ux * a0, s.Z0 + s.Uz * a0) != Cell.Bridge) return false;
            double qx = JsMath.F32(x + s.Ux * aStep);
            double qz = JsMath.F32(z + s.Uz * aStep);
            if (!ActorFits(w, qx, qz, r)) return false;
            ox = qx;
            oz = qz;
            return true;
        }

        /// <summary>DG-02: the share of a blocked step the off-band rail pull may use while keeping the along part (0.6 leaves 0.8). [guess]</summary>
        public const double RailPullShare = 0.6;

        /// <summary>DG-02: cos 65 degrees rounded down; steps within about 65 degrees of the axis count as heading along it. [guess]</summary>
        public const double RailAlongFraction = 0.42;

        /// <summary>
        /// CM-33: the rail's answer to a blocked sub-step (sx, sz) from (x, z) on span s (false = no motion). On the band
        /// the step keeps its along-axis part and its lateral end is clamped to the band edge. Outside the band the centre is
        /// pulled toward it by at most the step's length, keeping as much of the along-axis part as the rest of that length
        /// allows (keepAlong false: the pull alone).
        /// </summary>
        private static bool RailTarget(World w, BridgeSpan s, double x, double z, double sx, double sz, double r, bool keepAlong, out double ox, out double oz)
        {
            ox = x;
            oz = z;
            double band = SkybreakBasinMap.BridgeHalfWidth - r;
            double l0 = BridgeSpans.Lateral(s, x, z);
            double aStep = sx * s.Ux + sz * s.Uz;
            double lStep = sz * s.Ux - sx * s.Uz;
            double da;
            double dl;
            if (Math.Abs(l0) <= band + DeckPad)
            {
                double lt = l0 + lStep;
                if (lt > band) lt = band;
                else if (lt < -band) lt = -band;
                dl = lt - l0;
                da = _round && lt != l0 + lStep ? RailPace(w, s, x, z, aStep, dl, sx, sz) : aStep;   // demo-hook
            }
            else
            {
                double len = BridgeSpans.Hypot(sx, sz);
                // DG-02: with keepAlong the pull takes at most RailPullShare of the step, so the along part survives (the
                // browser pulled by the whole step first, which left 3-tick stalls beside the deck at 30 degrees).
                double pull = Math.Min(Math.Abs(l0) - band, keepAlong ? RailPullShare * len : len);
                dl = l0 > 0 ? -pull : pull;
                double room = Math.Sqrt(Math.Max(0, len * len - pull * pull));
                da = !keepAlong ? 0 : aStep > room ? room : aStep < -room ? -room : aStep;
            }
            if (dl == 0 && da == 0) return false;
            ox = JsMath.F32(x + s.Ux * da - s.Uz * dl);
            oz = JsMath.F32(z + s.Uz * da + s.Ux * dl);
            return true;
        }

        /// <summary>
        /// Easy movement (2026-11-12): the last answer to a blocked sub-step (sx, sz) heading along span s (RailFirst's along
        /// test) from (x, z): the centre moves toward the axis by at most RailPullShare of the step's length and keeps as
        /// much of the along part as the rest of the length allows. False for a step across the axis or a centre on the
        /// axis. Reached only where every earlier rule left the person-steered actor standing still (human-only path, so
        /// bot-only matches stay bit-identical).
        /// </summary>
        private static bool InwardTarget(BridgeSpan s, double x, double z, double sx, double sz, out double ox, out double oz)
        {
            ox = x;
            oz = z;
            double len = BridgeSpans.Hypot(sx, sz);
            double aStep = sx * s.Ux + sz * s.Uz;
            if (len == 0 || Math.Abs(aStep) < RailAlongFraction * len) return false;
            double l0 = BridgeSpans.Lateral(s, x, z);
            if (l0 == 0) return false;
            double pull = Math.Min(Math.Abs(l0), RailPullShare * len);
            double dl = l0 > 0 ? -pull : pull;
            double room = Math.Sqrt(Math.Max(0, len * len - pull * pull));
            double da = aStep > room ? room : aStep < -room ? -room : aStep;
            ox = JsMath.F32(x + s.Ux * da - s.Uz * dl);
            oz = JsMath.F32(z + s.Uz * da + s.Ux * dl);
            return true;
        }

        /// <summary>
        /// DG-97 (S10): an axis step into blocked line `line` (a column when alongX, else a row) that clips only the end cell
        /// of the body's span by at most CornerNudgeMax: shift the cross coordinate `other` off that cell by the overlap (at
        /// most `stepLen`) when the shifted body clears the line, so the body slides round the corner. False = still blocked.
        /// </summary>
        private static bool CornerNudge(World w, int line, bool alongX, double r, double stepLen, double along, double blockedAlong, ref double other, bool steered)
        {
            bool feel = PhysicsFeel.On(w);   // b16 [4]: grazes up to 0.35 u are rounded, over several ticks when deeper than a step
            // b16 combine: not at a bridge. On a deck or at its mouth the wide rounding slid a body that grazed the mouth corner
            // round it onto the island beside the mouth, where it stood against the edge (CreatorAcceptance Need4: B7 back and
            // B8 forward at +-60 degrees stalled at tick 17; Sim repro BridgeCrossingSweepTests...AcceptanceCrossingAt60Degrees:
            // only "corner nudge 0.1" and "physics feel off" crossed). There the plain rule's 0.1 u keeps the body in the band.
            // The person-steered actor only (as the CM-33 rail below): bots path on the flow field, and with this on for them too
            // Farmers pressed into the shrine-bridge gate posts at 56:13 for 16 s (sim run 44955420622, 11 hard flags).
            if (feel && steered && NearBridge(alongX ? along : other, alongX ? other : along)) feel = false;
            double max = feel ? PhysicsFeel.Cfg(w).CornerNudgeMax : w.Config.Physics.CornerNudgeMax;
            int lo = JsMath.FloorToInt(other - r - RangeEps);
            int hi = JsMath.FloorToInt(other + r + RangeEps);
            bool loB = alongX ? CellBlocks(w, line, lo, false) : CellBlocks(w, lo, line, false);
            bool hiB = alongX ? CellBlocks(w, line, hi, false) : CellBlocks(w, hi, line, false);
            for (int c = lo + 1; c < hi; c++) if (alongX ? CellBlocks(w, line, c, false) : CellBlocks(w, c, line, false)) return false;
            double shift;
            if (loB && !hiB) shift = (lo + 1) - (other - r) + Skin;
            else if (hiB && !loB) shift = -((other + r) - hi + Skin);
            else return false;
            if (Math.Abs(shift) > max + Skin + 1e-6) return false; // 1e-6: Float32 positions
            if (Math.Abs(shift) > stepLen + Skin)
            {
                if (!feel) return false;
                // b16 [4]: deeper than this step: the forward part stops at the face (the caller clamps it to blockedAlong) and the
                // body slides sideways by the step length, if that spot is clear. The next ticks finish the slide and walk on.
                double part = JsMath.F32(other + (shift > 0 ? stepLen : -stepLen));
                if (alongX ? BoxFits(w, blockedAlong, part, r) : BoxFits(w, part, blockedAlong, r)) other = part;
                return false;
            }
            double moved = JsMath.F32(other + shift);
            if (!(alongX ? BoxFits(w, along, moved, r) : BoxFits(w, moved, along, r))) return false;
            other = moved;
            return true;
        }

        /// <summary>b16 combine: within the deck band plus one cell of any bridge span (its mouths included: the distance is to the
        /// span segment). Bridges are fixed map geometry (BridgeSpans.All), so this is a pure function of the position.</summary>
        private static bool NearBridge(double x, double z)
        {
            double reach = SkybreakBasinMap.BridgeHalfWidth + 1.0;
            IReadOnlyList<BridgeSpan> spans = BridgeSpans.All;
            for (int k = 0; k < spans.Count; k++)
                if (BridgeSpans.Distance(spans[k], x, z) <= reach) return true;
            return false;
        }

        /// <summary>b16 [12]: cos 45 and cos 75 degrees (literal constants, no trig call).</summary>
        private const double Cos45 = 0.70710678118654757, Cos75 = 0.25881904510252074;

        /// <summary>
        /// b16 [12]: an own walking sub-step (sx, sz) from (px, pz) that one wall stopped on one axis (xHit: the x part) while
        /// the other axis moved freely keeps PhysicsFeelConfig.WallSlideKeep of its length along the wall when it heads within
        /// WallSlideFullDeg of the wall, blending back to the plain projection by WallSlideFadeDeg (no jump in speed at any
        /// angle). The extra part moves through the grid on that axis only (walls stop it; never more than the sub-step).
        /// </summary>
        private static void SlideAlongWall(World w, double px, double pz, double sx, double sz, double r, bool xHit, ref double lx, ref double lz)
        {
            double step = Math.Sqrt(sx * sx + sz * sz);
            double along = Math.Abs(xHit ? sz : sx);
            if (step < 1e-9 || along < 1e-9) return;
            // The free axis must have moved by exactly its own part (no corner nudge, no block on it).
            if (xHit ? lz != JsMath.F32(pz + sz) : lx != JsMath.F32(px + sx)) return;
            PhysicsFeelConfig c = PhysicsFeel.Cfg(w);
            double cosA = along / step;   // cosine of the angle between the step and the wall
            double cosFull = c.WallSlideFullDeg == 45 ? Cos45 : JsMath.Cos(c.WallSlideFullDeg * Math.PI / 180);
            double cosFade = c.WallSlideFadeDeg == 75 ? Cos75 : JsMath.Cos(c.WallSlideFadeDeg * Math.PI / 180);
            double keep = c.WallSlideKeep;
            if (cosA < cosFull)
            {
                if (cosA <= cosFade || cosFull <= cosFade) return;
                double t = (cosFull - cosA) / (cosFull - cosFade);
                keep += (cosA - keep) * t;
            }
            if (keep <= cosA) return;
            double extra = step * keep - along;
            if (xHit) AxisMove(w, lx, ref lz, false, sz > 0 ? extra : -extra, r);
            else AxisMove(w, lz, ref lx, true, sx > 0 ? extra : -extra, r);
        }

        /// <summary>b16 [12]: move `moving` (x when alongX, else z) by delta with the plain grounded push-out against the grid at the
        /// fixed other coordinate; never backwards.</summary>
        private static void AxisMove(World w, double fixedC, ref double moving, bool alongX, double delta, double r)
        {
            double n = JsMath.F32(moving + delta);
            if (alongX)
            {
                if (delta > 0)
                {
                    int cx = JsMath.FloorToInt(n + r + RangeEps);
                    if (RowBlocked(w, cx, fixedC, r, false)) n = JsMath.F32(cx - r - Skin);
                }
                else
                {
                    int cx = JsMath.FloorToInt(n - r - RangeEps);
                    if (RowBlocked(w, cx, fixedC, r, false)) n = JsMath.F32(cx + 1 + r + Skin);
                }
            }
            else
            {
                if (delta > 0)
                {
                    int cz = JsMath.FloorToInt(n + r + RangeEps);
                    if (ColBlocked(w, cz, fixedC, r, false)) n = JsMath.F32(cz - r - Skin);
                }
                else
                {
                    int cz = JsMath.FloorToInt(n - r - RangeEps);
                    if (ColBlocked(w, cz, fixedC, r, false)) n = JsMath.F32(cz + 1 + r + Skin);
                }
            }
            if (delta > 0 ? n <= moving : n >= moving) return;
            moving = n;
        }

        /// <summary>b16 [12]: true only inside MoveActor called with walk (an actor's own walking step): the wall slide keeps its speed.</summary>
        private static bool _walkSlide;

        /// <summary>Move actor id by (dx, dz) against the grid, sliding along walls. Does not touch other actors.
        /// b16 [12]: walk marks an actor's own walking step (Movement), whose wall slide keeps its speed under PhysicsFeel.</summary>
        public static void MoveActor(World w, int id, double dx, double dz, bool air = false, bool walk = false)
        {
            DemoHooks.Mover = id;   // demo-hook
            if (!(dx == dx) || !(dz == dz)) return; // NaN guard
            TerrainHeight.ClimbSeen = false;   // b15: did this move meet a climbable ledge?
            _walkSlide = walk && !air && PhysicsFeel.On(w);
            _round = _walkSlide && DemoHooks.SlidesRound(w, id);   // demo-hook
            SweepActor(w, id, w.X[id], w.Z[id], dx, dz, air, out double x, out double z);
            _walkSlide = false;
            _round = false;
            if (TerrainHeight.ClimbSeen) TerrainHeight.NoteClimb(w, id);
            w.X[id] = JsMath.F32(x);
            w.Z[id] = JsMath.F32(z);
        }

        /// <summary>The pure core of MoveActor: sweep actor id's square from (x0, z0) by (dx, dz); touches no world state.</summary>
        public static void SweepActor(World w, int id, double x0, double z0, double dx, double dz, bool air, out double x, out double z)
        {
            DemoHooks.Mover = id;   // demo-hook
            x = x0;
            z = z0;
            if (!(dx == dx) || !(dz == dz)) return; // NaN guard
            double r = ActorRadius(w, id);
            double big = Math.Max(Math.Abs(dx), Math.Abs(dz));
            int steps = big > MaxSubstep ? (int)Math.Ceiling(big / MaxSubstep) : 1;
            double sx = dx / steps;
            double sz = dz / steps;
            double px = x0;
            double pz = z0;
            bool lift = w.Map.Lift != null;   // b15 terrain height (null in Classic / PhysicsOnly: nothing below changes)
            if (lift) TerrainHeight.SweepBegin(w, id, air);
            for (int s = 0; s < steps; s++)
            {
                if (lift) TerrainHeight.SweepStep(w.Map, px, pz, r);
                // The plain axis-separated push-out (resolve X, then Z): bit-identical to the pre-CM-33 sweep.
                double lx = px;
                double lz = pz;
                bool corners = !air && !_round && Phys.On(w, w.Config.Physics.CornerRounding); // DG-97 (S10): slide round convex corners
                bool steered = corners && w.Actors[id].IsHuman && !Bots.BotBrain.ActorZeroOnAutopilot(w);   // b16 combine: bridge-mouth rounding
                bool xHit = false, zHit = false;   // b16 [12]: which axis the wall stopped
                if (sx != 0)
                {
                    lx = JsMath.F32(lx + sx);
                    if (sx > 0)
                    {
                        int cx = JsMath.FloorToInt(lx + r + RangeEps);
                        if (RowBlocked(w, cx, lz, r, air) && !(corners && CornerNudge(w, cx, true, r, Math.Abs(sx), lx, JsMath.F32(cx - r - Skin), ref lz, steered))) { lx = JsMath.F32(cx - r - Skin); xHit = true; }
                    }
                    else
                    {
                        int cx = JsMath.FloorToInt(lx - r - RangeEps);
                        if (RowBlocked(w, cx, lz, r, air) && !(corners && CornerNudge(w, cx, true, r, Math.Abs(sx), lx, JsMath.F32(cx + 1 + r + Skin), ref lz, steered))) { lx = JsMath.F32(cx + 1 + r + Skin); xHit = true; }
                    }
                }
                if (sz != 0)
                {
                    lz = JsMath.F32(lz + sz);
                    if (sz > 0)
                    {
                        int cz = JsMath.FloorToInt(lz + r + RangeEps);
                        if (ColBlocked(w, cz, lx, r, air) && !(corners && CornerNudge(w, cz, false, r, Math.Abs(sz), lz, JsMath.F32(cz - r - Skin), ref lx, steered))) { lz = JsMath.F32(cz - r - Skin); zHit = true; }
                    }
                    else
                    {
                        int cz = JsMath.FloorToInt(lz - r - RangeEps);
                        if (ColBlocked(w, cz, lx, r, air) && !(corners && CornerNudge(w, cz, false, r, Math.Abs(sz), lz, JsMath.F32(cz + 1 + r + Skin), ref lx, steered))) { lz = JsMath.F32(cz + 1 + r + Skin); zHit = true; }
                    }
                }
                // CM-33: grounded, inside a diagonal rail's capture zone: the deck and the rail (see the class summary).
                // DG-02: the person-steered actor only (the human, not on autopilot). Bots path on the flow field over the
                // unchanged raster; the browser branch gave every actor the rail and its own bot test then failed (hill
                // presence 0.49 of the 0.70 floor, also 0.49 in this port), so bots keep the plain push-out, as on main.
                BridgeSpan rs = air || !w.Actors[id].IsHuman || Bots.BotBrain.ActorZeroOnAutopilot(w) ? null : RailSpanAt(px, pz);
                if (rs == null)
                {
                    if (!air && Phys.On(w, true) && (lx != JsMath.F32(px + sx) || lz != JsMath.F32(pz + sz))
                        && !BoxFits(w, px, pz, r) && DeckSpanAt(w, px, pz, r) != null)
                    {
                        // A bot standing on a diagonal deck (it landed a jump there): the plain push-out would snap it a
                        // whole cell into the VOID beside the deck. Step only to where it may stand (deck or box rule).
                        double fx = JsMath.F32(px + sx), fz = JsMath.F32(pz + sz);
                        if (ActorFits(w, fx, fz, r)) { px = fx; pz = fz; }
                        else if (ActorFits(w, fx, pz, r)) px = fx;
                        else if (ActorFits(w, px, fz, r)) pz = fz;
                        continue;
                    }
                    // b16 [12]: an own walking step along a wall keeps most of its speed (the projection kept cos of the angle).
                    if (_round && (xHit || zHit)) RoundWall(w, px, pz, sx, sz, r, xHit, zHit, ref lx, ref lz);   // demo-hook
                    else if (_walkSlide && xHit != zHit) SlideAlongWall(w, px, pz, sx, sz, r, xHit, ref lx, ref lz);
                    px = lx;
                    pz = lz;
                    continue;
                }
                bool startBox = BoxFits(w, px, pz, r);
                if (!startBox && DeckSpanAt(w, px, pz, r) == null)
                {
                    // The grid changed under a deck-standing actor (a removed span): the plain rule. The browser logs this
                    // once per episode; the Sim has no logger (conventions 11).
                    px = lx;
                    pz = lz;
                    continue;
                }
                double tx = JsMath.F32(px + sx);
                double tz = JsMath.F32(pz + sz);
                bool pushed = lx != tx || lz != tz;
                if (!pushed && (startBox || ActorFits(w, tx, tz, r)))
                {
                    if (NoOutwardDrift(w, rs, px, pz, tx, tz, sx, sz, r, out double qx, out double qz))
                    {
                        px = qx;
                        pz = qz;
                        continue;
                    }
                    px = tx;
                    pz = tz;
                    continue;
                }
                if (pushed && DeckSpanAt(w, tx, tz, r) != null)
                {
                    px = tx;
                    pz = tz;
                    continue;
                }
                // demo-hook: beside a bridge a wall is still a wall (the hill's gate towers); and so is the land's edge to one who
                // is not on his way over the bridge; who is keeps the rail rules below.
                if (_round && startBox && (xHit || zHit) && (AcrossRail(rs, sx, sz) || HitsSolid(w, px, pz, sx, sz, r, xHit, zHit)) && RoundWall(w, px, pz, sx, sz, r, xHit, zHit, ref lx, ref lz))
                {
                    px = lx;
                    pz = lz;
                    continue;
                }
                if (pushed && startBox && (lx != px || lz != pz) && !RailFirst(rs, px, pz, lx, lz, sx, sz, r))
                {
                    // A box-legal start the plain rule still moves: keep the plain slide (walls, island edges).
                    if (_round && AcrossRail(rs, sx, sz) && (xHit || zHit)) RoundWall(w, px, pz, sx, sz, r, xHit, zHit, ref lx, ref lz);   // demo-hook
                    px = lx;
                    pz = lz;
                    continue;
                }
                double rx, rz;
                if (_round && AcrossRail(rs, sx, sz) && StepAside(w, px, pz, sx, sz, r, out rx, out rz))   // demo-hook
                {
                    px = rx;
                    pz = rz;
                    continue;
                }
                if (RailTarget(w, rs, px, pz, sx, sz, r, true, out rx, out rz) && ActorFits(w, rx, rz, r))
                {
                    px = rx;
                    pz = rz;
                    continue;
                }
                if (RailTarget(w, rs, px, pz, sx, sz, r, false, out rx, out rz) && ActorFits(w, rx, rz, r))
                {
                    px = rx;
                    pz = rz;
                    continue;
                }
                // Easy movement (2026-11-12, the owner's "diagonal bridge corner"): at a mouth the deck's round end meets the
                // island's staircase, so a body on the band edge whose step heads along the span fits neither the band-clamped
                // rail target nor the box. Pull it toward the axis while keeping the along part; it walks off the corner.
                if (InwardTarget(rs, px, pz, sx, sz, out rx, out rz) && ActorFits(w, rx, rz, r))
                {
                    px = rx;
                    pz = rz;
                    continue;
                }
                if (startBox)
                {
                    // demo-hook: beside the bridge's mouth, at the land's edge, where no rail rule has an answer: along the edge to the bridge.
                    if (_round && !AcrossRail(rs, sx, sz) && BesideMouth(w, rs, px, pz, sx, sz, r, xHit, zHit, out rx, out rz)) { lx = rx; lz = rz; }
                    else if (_round && (xHit || zHit) && (AcrossRail(rs, sx, sz) || (lx == px && lz == pz))) RoundWall(w, px, pz, sx, sz, r, xHit, zHit, ref lx, ref lz);
                    px = lx;
                    pz = lz;
                }
                else if (_round && StepAside(w, px, pz, sx, sz, r, out rx, out rz))   // demo-hook
                {
                    px = rx;
                    pz = rz;
                }
                // else: a deck-standing actor whose step and rail slide are both blocked (a wall or barricade on the deck) stays.
            }
            x = px;
            z = pz;
        }

        /// <summary>
        /// DG-86 (S5, OD-5): the hatched Kaiju is an immovable disc of PhysicsConfig.KaijuBodyRadius. Every living, grounded
        /// actor overlapping it is pushed straight out through MoveActor (walls stop it); one pinned against a wall slides
        /// round the body instead. No trample damage. One BodyShove event per tick that shoved anyone.
        /// </summary>
        public static void KaijuBody(World w)
        {
            Kaiju k = w.Kaiju;
            if (k.State == KaijuState.Egg || !Phys.On(w, w.Config.Physics.SolidKaiju)) return;
            double body = w.Config.Physics.KaijuBodyRadius;
            int shoved = 0;
            double most = 0;
            // b16 [1] / [7]: the push-out and the slide round the body are capped per tick, and the shoves of every wedged fighter are
            // summed and applied once, capped at KaijuCrowdShoveMax (order-free; fighters no longer lurch the Kaiju).
            bool feel = PhysicsFeel.On(w);
            double stepMax = feel ? PhysicsFeel.Cfg(w).KaijuPinStepMax : double.PositiveInfinity;
            double crowdX = 0, crowdZ = 0;
            if (feel) BeginKaijuMoved(w);
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (!a.Alive || a.AirLen > 0) continue;
                double rr = body + ActorRadius(w, i);
                double dx = w.X[i] - k.X;
                double dz = w.Z[i] - k.Z;
                double d2 = dx * dx + dz * dz;
                if (d2 >= rr * rr) continue;
                double d = Math.Sqrt(d2);
                double ux;
                double uz;
                if (d < 1e-6)
                {
                    ux = -JsMath.Cos(k.Facing);
                    uz = -JsMath.Sin(k.Facing);
                }
                else
                {
                    ux = dx / d;
                    uz = dz / d;
                }
                double push = rr - d;
                double x0 = w.X[i];
                double z0 = w.Z[i];
                double radial = Math.Min(push, stepMax);
                MoveActor(w, i, ux * radial, uz * radial);
                double ex = w.X[i] - k.X;
                double ez = w.Z[i] - k.Z;
                double gone = Math.Sqrt((w.X[i] - x0) * (w.X[i] - x0) + (w.Z[i] - z0) * (w.Z[i] - z0));
                // (b16: a capped push-out that moved freely just goes on next tick; only one a wall held back is "pinned")
                if (ex * ex + ez * ez < (rr - 0.05) * (rr - 0.05) && (!feel || radial >= push || gone < radial - 0.02))
                {
                    // Pinned against a wall: slide round the body (the tangent closer to its own motion, else counter-clockwise).
                    double side = w.Vx[i] * -uz + w.Vz[i] * ux >= 0 ? 1 : -1;
                    double slide = Math.Min(push * 1.5, Math.Max(0, stepMax - gone));
                    MoveActor(w, i, -uz * side * slide, ux * side * slide);
                    ex = w.X[i] - k.X;
                    ez = w.Z[i] - k.Z;
                    double e2 = ex * ex + ez * ez;
                    if (e2 < (rr - 0.05) * (rr - 0.05))
                    {
                        // Still wedged (a wall on both sides): the body gives way by the rest, through its own wall collider.
                        double e = Math.Sqrt(e2);
                        double vx = e > 1e-6 ? ex / e : ux;
                        double vz = e > 1e-6 ? ez / e : uz;
                        if (feel)
                        {
                            crowdX -= vx * (rr - e);
                            crowdZ -= vz * (rr - e);
                        }
                        else Kaiju.ShoveKaiju(w, -vx * (rr - e), -vz * (rr - e));
                    }
                }
                double moved = Math.Sqrt((w.X[i] - x0) * (w.X[i] - x0) + (w.Z[i] - z0) * (w.Z[i] - z0));
                if (moved > most) most = moved;
                if (feel) KMoved[i] += moved;
                shoved++;
            }
            if (feel && (crowdX != 0 || crowdZ != 0))
            {
                double cl = Math.Sqrt(crowdX * crowdX + crowdZ * crowdZ);
                double cap = PhysicsFeel.Cfg(w).KaijuCrowdShoveMax;
                if (cl > cap)
                {
                    crowdX *= cap / cl;
                    crowdZ *= cap / cl;
                }
                Kaiju.ShoveKaiju(w, crowdX, crowdZ);
            }
            if (shoved > 0)
                World.PushEvent(w, SimEventType.BodyShove, Damage.KaijuSource, -1, k.X, k.Z, shoved, null, DamageCause.None, body,
                    JsMath.Cos(k.Facing), JsMath.Sin(k.Facing), most, 0, 0, 0);
        }

        /// <summary>b14-c: cos and sin of 22.5 degrees (literal constants: the ring search turns a unit vector, no trig call).</summary>
        private const double Ring16Cos = 0.92387953251128674, Ring16Sin = 0.38268343236508978;

        /// <summary>b14-c: the ring radii (beyond body + actor radius) the end-of-tick depenetration tries, nearest first.</summary>
        private static readonly double[] DepenetrateRings = { 0.02, 0.35, 0.8, 1.4 };

        /// <summary>
        /// b14-c (Full profile, solid Kaiju): the END-OF-TICK guarantee that no living grounded actor's centre is inside the
        /// hatched Kaiju's body (KaijuBodyRadius). KaijuBody runs in the separation pass BEFORE the Kaiju moves, so the Kaiju's
        /// own walk, a shove it could not resolve (a fighter wedged between it and a wall line), a landing jump or a respawn could
        /// leave a centre inside it until the next tick (the PR #203 soak counted 1 to 11 actor-ticks on 16v16 seed 101). Called
        /// after the Kaiju system and after respawns: (1) the radial push to body + actor radius through the grid (MoveActor:
        /// walls slide it); (2) still inside: the nearest spot on rings around the body (16 directions turned from the actor's own
        /// bearing, radii DepenetrateRings beyond the contact radius) where the actor's box fits the grid. Allocation-free;
        /// Classic and PhysicsOnly untouched (their golden rows never move). Returns the actors moved.
        /// </summary>
        public static int KaijuDepenetrate(World w)
        {
            Kaiju k = w.Kaiju;
            if (k.State == KaijuState.Egg || !w.Match.Hatched || !Phys.On(w, w.Config.Physics.SolidKaiju) || !DepthRules.On(w, true)) return 0;
            double body = w.Config.Physics.KaijuBodyRadius;
            double b2 = body * body;
            int moved = 0;
            // b16 [1]: a give-way (Kaiju.PinGiveWay) moves the Kaiju, which can put it onto a fighter this pass already cleared
            // (1 actor-tick in KaijuDepenetrateTests' six whole matches): one more pass then, with no give-way.
            bool feelPin = PhysicsFeel.On(w);
            for (int pass = 0; pass < (feelPin ? 2 : 1); pass++)
            {
            double kx0 = k.X, kz0 = k.Z;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (!a.Alive || a.AirLen > 0) continue;
                double dx = w.X[i] - k.X;
                double dz = w.Z[i] - k.Z;
                double d2 = dx * dx + dz * dz;
                if (d2 >= b2) continue;
                double d = Math.Sqrt(d2);
                double ux, uz;
                if (d < 1e-6)
                {
                    ux = -JsMath.Cos(k.Facing);
                    uz = -JsMath.Sin(k.Facing);
                }
                else
                {
                    ux = dx / d;
                    uz = dz / d;
                }
                double r = ActorRadius(w, i);
                double rr = body + r;
                // b16 [1]: a fighter the Kaiju walked onto (not one placed deep inside it by a respawn or a landing) is never moved
                // more than KaijuPinStepMax in a tick, and never across the body: its own side, else the Kaiju gives way.
                if (feelPin && pass == 0 && d >= body - PhysicsFeel.Cfg(w).KaijuPinStepMax)
                {
                    if (PinResolve(w, i, ux, uz, d, body, r))
                    {
                        moved++;
                        continue;
                    }
                    // the last resort below starts from where the pin pass left both bodies
                    dx = w.X[i] - k.X;
                    dz = w.Z[i] - k.Z;
                    d = Math.Sqrt(dx * dx + dz * dz);
                    if (d > 1e-6) { ux = dx / d; uz = dz / d; }
                }
                // (the second pass only lifts it out of the body: the Kaiju stepped at most KaijuPinStepMax onto it)
                double to = pass == 1 ? body + 0.02 : rr;
                if (to > d) MoveActor(w, i, ux * (to - d), uz * (to - d));
                moved++;
                double ex = w.X[i] - k.X, ez = w.Z[i] - k.Z;
                if (ex * ex + ez * ez >= b2) continue;
                // Pinned (a wall line behind it): the nearest clear spot on the rings around the body.
                double bestD = double.PositiveInfinity, bx = 0, bz = 0;
                // Spots at his own height first; up on a stack only when there is no other way out of the body.
                for (int high = 0; high < (w.Map.Lift != null ? 2 : 1) && bestD == double.PositiveInfinity; high++)
                for (int ring = 0; ring < DepenetrateRings.Length && bestD == double.PositiveInfinity; ring++)
                {
                    double rad = rr + DepenetrateRings[ring];
                    double cx = ux, cz = uz;
                    for (int s = 0; s < 16; s++)
                    {
                        double px = JsMath.F32(k.X + cx * rad), pz = JsMath.F32(k.Z + cz * rad);
                        if (BoxFits(w, px, pz, r) && (high == 1 || TerrainHeight.PlaceableAt(w, w.X[i], w.Z[i], px, pz, r)))
                        {
                            double qx = px - w.X[i], qz = pz - w.Z[i], q2 = qx * qx + qz * qz;
                            if (q2 < bestD) { bestD = q2; bx = px; bz = pz; }
                        }
                        double nx = cx * Ring16Cos - cz * Ring16Sin;
                        cz = cx * Ring16Sin + cz * Ring16Cos;
                        cx = nx;
                    }
                }
                if (bestD < double.PositiveInfinity)
                {
                    w.X[i] = bx;
                    w.Z[i] = bz;
                }
            }
            if (k.X == kx0 && k.Z == kz0) break;
            }
            return moved;
        }

        /// <summary>b16 [1]: the ring radii (beyond the body radius) a pinned fighter's own-side spot is looked for on.</summary>
        private static readonly double[] PinRings = { 0.02, 0.15, 0.3 };

        /// <summary>
        /// b16 [1] (audit item 1: a fighter pinned in a 2-cell dead end was placed 2.71 u away on the far side of the body):
        /// actor i's centre is d (at least body - 0.5) from the Kaiju's along (ux, uz). (1) The radial push-out toward contact,
        /// at most KaijuPinStepMax, through the grid (walls slide it along them). (2) Still inside the body radius: the nearest
        /// spot just outside it on the fighter's OWN half (bearing within 90 degrees of its own) that its box fits, that is
        /// within KaijuPinStepMax of it and that is not up on a stack beside it (soak seed 26: a Miner against a 3-high stack). (3) None: the fighter holds the Kaiju, which steps back from it by what is missing (at
        /// most KaijuPinStepMax; Kaiju.PinGiveWay). Never a placement through or across the body; false when still inside.
        /// </summary>
        private static bool PinResolve(World w, int i, double ux, double uz, double d, double body, double r)
        {
            Kaiju k = w.Kaiju;
            PhysicsFeelConfig c = PhysicsFeel.Cfg(w);
            // The cap counts from where this pass found it, less what the Kaiju's body push already moved it this tick.
            double stepMax = Math.Max(0, c.KaijuPinStepMax - KaijuMovedThisTick(w, i));
            double x0 = w.X[i], z0 = w.Z[i];
            double push = Math.Min(body + r - d, stepMax);
            if (push > 0) MoveActor(w, i, ux * push, uz * push);
            double ex = w.X[i] - k.X, ez = w.Z[i] - k.Z;
            double e2 = ex * ex + ez * ez;
            if (e2 >= body * body) return true;
            double e = Math.Sqrt(e2);
            double vx = e > 1e-6 ? ex / e : ux, vz = e > 1e-6 ? ez / e : uz;
            double bestD = double.PositiveInfinity, bx = 0, bz = 0;
            double lim2 = stepMax * stepMax;
            for (int ring = 0; ring < PinRings.Length; ring++)
            {
                double rad = body + PinRings[ring];
                double cx = vx, cz = vz;
                for (int s = 0; s < 16; s++)
                {
                    if (cx * vx + cz * vz >= 0)
                    {
                        double px = JsMath.F32(k.X + cx * rad), pz = JsMath.F32(k.Z + cz * rad);
                        double qx = px - x0, qz = pz - z0, q2 = qx * qx + qz * qz;
                        if (q2 <= lim2 && q2 < bestD && BoxFits(w, px, pz, r) && TerrainHeight.PlaceableAt(w, w.X[i], w.Z[i], px, pz, r))
                        {
                            bestD = q2;
                            bx = px;
                            bz = pz;
                        }
                    }
                    double nx = cx * Ring16Cos - cz * Ring16Sin;
                    cz = cx * Ring16Sin + cz * Ring16Cos;
                    cx = nx;
                }
            }
            if (bestD < double.PositiveInfinity)
            {
                w.X[i] = bx;
                w.Z[i] = bz;
                return true;
            }
            double need = Math.Min(body + 0.02 - e, c.KaijuPinStepMax);
            if (need > 0) Kaiju.PinGiveWay(w, -vx * need, -vz * need);
            ex = w.X[i] - k.X;
            ez = w.Z[i] - k.Z;
            // Still inside (neither the fighter nor the Kaiju could move): the caller's ring search, the old last resort.
            return ex * ex + ez * ez >= body * body;
        }

        /// <summary>b16 [1]: per actor, how far the Kaiju's body push (KaijuBody) moved it this tick, so the end-of-tick pass keeps the
        /// whole tick under KaijuPinStepMax. Scratch (grow-once), stamped with the world and tick it belongs to; not state.</summary>
        private static double[] KMoved = new double[0];
        private static int KMovedTick = int.MinValue;
        private static World KMovedWorld;

        private static void BeginKaijuMoved(World w)
        {
            if (KMoved.Length < w.ActorCount) KMoved = new double[w.ActorCount];
            for (int i = 0; i < w.ActorCount; i++) KMoved[i] = 0;
            KMovedTick = w.Tick;
            KMovedWorld = w;
        }

        private static double KaijuMovedThisTick(World w, int i) =>
            ReferenceEquals(KMovedWorld, w) && KMovedTick == w.Tick && i < KMoved.Length ? KMoved[i] : 0;

        /// <summary>Soft actor-actor separation after all moves: each overlapping living pair is pushed apart through MoveActor.</summary>
        public static void SeparateActors(World w)
        {
            SeparatePairs(w);
            KaijuBody(w); // DG-86
        }

        private static double[] SepX = new double[0];
        private static double[] SepZ = new double[0];
        private static double[] SepMoved = new double[0];
        /// <summary>b16: per actor, its one-cell gap axis this tick (PhysicsFeel.GapOf) and the separation it was moved so far this tick.</summary>
        private static byte[] SepGap = new byte[0];
        private static double[] SepAccX = new double[0];
        private static double[] SepAccZ = new double[0];

        /// <summary>
        /// DG-97 (S9, OD-9): order-free relaxed (Jacobi) separation. Each of SeparationIterations passes accumulates every
        /// overlapping pair's push into scratch (split by ClassConfig.Mass; teammates AllyPushShare as hard; a getting-up actor
        /// immovable), scaled by SeparationRelax, then applies them through MoveActor, each actor capped at SeparationMaxStep
        /// per tick over all passes. No id order decides who moves.
        /// </summary>
        private static void SeparateRelaxed(World w)
        {
            int n = w.ActorCount;
            PhysicsConfig p = w.Config.Physics;
            if (SepX.Length < n)
            {
                SepX = new double[n];
                SepZ = new double[n];
                SepMoved = new double[n];
                SepGap = new byte[n];
                SepAccX = new double[n];
                SepAccZ = new double[n];
            }
            if (Neighbours.Length < w.Hash.Capacity) Neighbours = new int[w.Hash.Capacity];
            double reach = 2 * MaxRadius(w.Config);
            bool feelLadder = CombatFeel.On(w) && w.Depth.Feel.LadderCount > 0;
            // b16 [3] [5] [6]: one-cell gap flow, the ally push floor, the opposing-ally pass only in gaps, no backwards overshoot.
            bool feel = PhysicsFeel.On(w);
            PhysicsFeelConfig pf = feel ? PhysicsFeel.Cfg(w) : null;
            bool gapFlow = feel && pf.GapFlow;
            bool noRev = feel && pf.SeparationNoReversal;
            for (int i = 0; i < n; i++)
            {
                SepMoved[i] = 0;
                SepAccX[i] = 0;
                SepAccZ[i] = 0;
                SepGap[i] = feel && w.Actors[i].Alive && w.Actors[i].AirLen == 0 ? PhysicsFeel.GapOf(w, i) : (byte)0;
            }
            for (int iter = 0; iter < p.SeparationIterations; iter++)
            {
                SpatialHash.Rebuild(w.Hash, w.X, w.Z, w.Actors, n);
                for (int i = 0; i < n; i++)
                {
                    SepX[i] = 0;
                    SepZ[i] = 0;
                }
                bool any = false;
                for (int i = 0; i < n; i++)
                {
                    Actor ai = w.Actors[i];
                    if (!ai.Alive || ai.AirLen > 0) continue;
                    double ri = ActorRadius(w, i);
                    int cnt = SpatialHash.QueryCircle(w.Hash, w.X[i], w.Z[i], reach, Neighbours);
                    for (int k = 0; k < cnt; k++)
                    {
                        int j = Neighbours[k];
                        Actor aj = w.Actors[j];
                        if (j <= i || !aj.Alive || aj.AirLen > 0) continue;
                        double rr = ri + ActorRadius(w, j);
                        double ddx = w.X[j] - w.X[i];
                        double ddz = w.Z[j] - w.Z[i];
                        double d2 = ddx * ddx + ddz * ddz;
                        if (d2 >= rr * rr) continue;
                        bool iFixed = ai.StandUp > 0;
                        bool jFixed = aj.StandUp > 0;
                        // b16 [6]: two fighters getting up on the same spawn spot were both immovable and stayed fused (0.85 u in
                        // the crowd match); under the feel rule they share the push like any pair.
                        if (iFixed && jFixed) { if (!feel) continue; iFixed = jFixed = false; }
                        double d = Math.Sqrt(d2);
                        if (d < 1e-6)
                        {
                            double a = (Math.Min(i, j) * 31 + Math.Max(i, j) * 17) * 2.39996;
                            ddx = JsMath.Cos(a);
                            ddz = JsMath.Sin(a);
                            d = 0;
                        }
                        else
                        {
                            ddx /= d;
                            ddz /= d;
                        }
                        double overlap = (rr - d) * p.SeparationRelax;
                        byte gi = SepGap[i], gj = SepGap[j];
                        if (ai.Team == aj.Team)
                        {
                            // b15 combat feel: teammates pass through each other on a ladder lane (two-way traffic, no blocker).
                            if (feelLadder && CombatFeel.AllyPasses(w, i, j)) continue;
                            // b16 [6]: the ally push rises to the full push with depth (no two bodies fused into one model).
                            overlap *= feel ? PhysicsFeel.AllyShare(w, rr - d, p.AllyPushShare) : p.AllyPushShare;
                            // U-071: a retreating bot and an ally heading into it pass (no head-on jam in a one-cell corridor).
                            // b16 [6]: only where they cannot step round each other (in or at the mouth of a one-cell gap).
                            if (p.AllyPassOpposing && (ai.AiState == AiState.Retreat || aj.AiState == AiState.Retreat)
                                && (!feel || !pf.AllyPassInGapsOnly || gi != 0 || gj != 0))
                            {
                                InputFrame fi = w.Inputs[i], fj = w.Inputs[j];
                                double li = fi.MoveX * fi.MoveX + fi.MoveZ * fi.MoveZ, lj = fj.MoveX * fj.MoveX + fj.MoveZ * fj.MoveZ;
                                if (li > 1e-6 && lj > 1e-6 && (fi.MoveX * fj.MoveX + fi.MoveZ * fj.MoveZ) < p.AllyPassDot * Math.Sqrt(li * lj)) continue;
                            }
                        }
                        double mi = p.SeparationByMass ? w.Config.Class(ai.Cls).Mass : 1;
                        double mj = p.SeparationByMass ? w.Config.Class(aj.Cls).Mass : 1;
                        double pushI = jFixed ? overlap : iFixed ? 0 : overlap * mj / (mi + mj);
                        double pushJ = iFixed ? overlap : jFixed ? 0 : overlap - pushI;
                        // b16 [5]: of a pair where only one is in (or walking into) a one-cell gap, that one takes GapLeadShare: the
                        // queue behind it no longer shoves it sideways out of the mouth.
                        if (gapFlow && !iFixed && !jFixed && (gi != 0) != (gj != 0))
                        {
                            pushI = gi != 0 ? overlap * pf.GapLeadShare : overlap * (1 - pf.GapLeadShare);
                            pushJ = overlap - pushI;
                        }
                        double ix = -ddx * pushI, iz = -ddz * pushI, jx = ddx * pushJ, jz = ddz * pushJ;
                        if (gapFlow)
                        {
                            // b16 [5]: in a one-cell gap or at its mouth the push across the passage is dropped (along it only).
                            if (gi == 1) iz = 0; else if (gi == 2) ix = 0;
                            if (gj == 1) jz = 0; else if (gj == 2) jx = 0;
                        }
                        SepX[i] += ix;
                        SepZ[i] += iz;
                        SepX[j] += jx;
                        SepZ[j] += jz;
                        any = true;
                    }
                }
                if (!any) break;
                for (int i = 0; i < n; i++)
                {
                    double sx = SepX[i];
                    double sz = SepZ[i];
                    if (sx == 0 && sz == 0) continue;
                    if (noRev)
                    {
                        // b16 [3]: the push against this body's own step this tick (PrevX -> X before separation) may stop it, never
                        // carry it backwards past where it started (the walk-in, shove-back flip every other tick the shiver gate saw).
                        double ox = w.X[i] - w.PrevX[i] - SepAccX[i], oz = w.Z[i] - w.PrevZ[i] - SepAccZ[i];
                        double ol = Math.Sqrt(ox * ox + oz * oz);
                        if (ol >= 0.02)
                        {
                            double ux = ox / ol, uz = oz / ol;
                            double back = (SepAccX[i] + sx) * ux + (SepAccZ[i] + sz) * uz;
                            if (back < -ol)
                            {
                                sx -= (back + ol) * ux;
                                sz -= (back + ol) * uz;
                                if (sx * sx + sz * sz < 1e-12) continue;
                            }
                        }
                    }
                    double len = Math.Sqrt(sx * sx + sz * sz);
                    double room = p.SeparationMaxStep - SepMoved[i];
                    if (room <= 0) continue;
                    if (len > room)
                    {
                        sx *= room / len;
                        sz *= room / len;
                        len = room;
                    }
                    SepMoved[i] += len;
                    double bx0 = w.X[i], bz0 = w.Z[i];
                    MoveActor(w, i, sx, sz);
                    SepAccX[i] += w.X[i] - bx0;
                    SepAccZ[i] += w.Z[i] - bz0;
                }
            }
        }

        private static void SeparatePairs(World w)
        {
            if (Phys.On(w, w.Config.Physics.RelaxedSeparation))
            {
                SeparateRelaxed(w);
                return;
            }
            int n = w.ActorCount;
            SpatialHash.Rebuild(w.Hash, w.X, w.Z, w.Actors, n);
            if (Neighbours.Length < w.Hash.Capacity) Neighbours = new int[w.Hash.Capacity];
            double reach = 2 * MaxRadius(w.Config);
            for (int i = 0; i < n; i++)
            {
                // CM-32: an airborne actor is over everyone's head: it neither pushes nor is pushed until it lands.
                if (!w.Actors[i].Alive || w.Actors[i].AirLen > 0) continue;
                double ri = ActorRadius(w, i);
                int cnt = SpatialHash.QueryCircle(w.Hash, w.X[i], w.Z[i], reach, Neighbours);
                for (int k = 0; k < cnt; k++)
                {
                    int j = Neighbours[k];
                    if (j <= i || !w.Actors[j].Alive || w.Actors[j].AirLen > 0) continue;
                    double rr = ri + ActorRadius(w, j);
                    double ddx = w.X[j] - w.X[i];
                    double ddz = w.Z[j] - w.Z[i];
                    double d2 = ddx * ddx + ddz * ddz;
                    if (d2 >= rr * rr) continue;
                    double d = Math.Sqrt(d2);
                    if (d < 1e-6)
                    {
                        double a = (i * 31 + j * 17) * 2.39996;
                        ddx = JsMath.Cos(a);
                        ddz = JsMath.Sin(a);
                        d = 0;
                    }
                    else
                    {
                        ddx /= d;
                        ddz /= d;
                    }
                    // CM-20: an actor still getting up (StandUp > 0) is immovable; the other actor takes the full push.
                    bool iFixed = w.Actors[i].StandUp > 0;
                    bool jFixed = w.Actors[j].StandUp > 0;
                    if (iFixed && jFixed) continue;
                    double overlap = rr - d;
                    double pushI = jFixed ? overlap : iFixed ? 0 : overlap * 0.5;
                    double pushJ = overlap - pushI;
                    if (pushI > 0) MoveActor(w, i, -ddx * pushI, -ddz * pushI);
                    if (pushJ > 0) MoveActor(w, j, ddx * pushJ, ddz * pushJ);
                }
            }
        }
    }
}
