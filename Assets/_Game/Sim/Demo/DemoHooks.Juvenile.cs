// Demo tools, lane 3 (young kaiju, corruption number). Lane 3 owns this whole file and edits no other file in Sim.
// What each method is for and when it runs: docs/demo/HOOKS.md.
//
// THE YOUNG KAIJU is its own small creature. It shares no state and no code path with the kaiju that hatches from the egg
// (World.Kaiju): it cannot be hit, fed, targeted or blocked, and nothing else in the sim reads it. It strolls between open
// spots, stops, looks about, looks toward the next spot, and goes.
//
// THE CORRUPTION NUMBER is Match.Instability, held to 0 to 100 for the panel. In a sandbox match one rule is added: while the
// egg has not hatched, the wild lock follows the number both ways, so lowering it below the line calms the egg again.
using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Config
{
    /// <summary>Lane 3's knobs (DemoConfig.Juvenile). An array needs its own line in Clone.</summary>
    public sealed class JuvenileDemoConfig
    {
        /// <summary>The young kaiju walks the map in a sandbox match.</summary>
        public bool On = true;
        /// <summary>Young kaiju walking speed, units per second (the grown one walks 2.6, an empty fighter 3.61 or more, times DemoRules.WalkPace).</summary>
        public double MoveSpeed = 2.4;
        /// <summary>Fastest the young kaiju turns, degrees per second; it eases in and out of every turn.</summary>
        public double TurnDegPerSec = 120;
        /// <summary>Shortest stop between two walks, seconds.</summary>
        public double PauseMinSeconds = 1.2;
        /// <summary>Longest stop between two walks, seconds. Turning to the next spot comes on top; together they stay under 6.</summary>
        public double PauseMaxSeconds = 2.6;

        public JuvenileDemoConfig Clone() => (JuvenileDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    /// <summary>What the young kaiju is doing.</summary>
    public enum JuvenileMode
    {
        /// <summary>Standing: idling, looking about or calling (JuvenileDemoState.Gesture).</summary>
        Pause,
        /// <summary>Turning on the spot toward the way it will walk: the fair warning.</summary>
        Turn,
        Walk,
    }

    /// <summary>What it does during a stop (the view picks the clip).</summary>
    public enum JuvenileGesture { Idle, LookAround, Roar, Grumble }

    /// <summary>Lane 3's sim state (World.Demo.Juvenile): public fields only, arrays sized in Init. After adding a field, regenerate
    /// Net/StateHash.Generated.cs (docs/demo/HOOKS.md).</summary>
    public sealed class JuvenileDemoState
    {
        /// <summary>There is a young kaiju in this match.</summary>
        public bool Present;
        public double X, Z, PrevX, PrevZ;
        /// <summary>Sim facing, radians.</summary>
        public double Facing, PrevFacing;
        /// <summary>Walking speed now, u/s, and turning speed now, rad/s (signed); both ease in and out.</summary>
        public double Speed, TurnSpeed;
        public JuvenileMode Mode;
        public JuvenileGesture Gesture;
        /// <summary>Ticks in this mode, and for a pause how long it lasts.</summary>
        public int ModeTicks, PauseTicks;
        /// <summary>The spot it is at or going to (JuvenileWalk.Stops), and the last one it reached (-1 = none).</summary>
        public int Goal, LastStop;
        /// <summary>Visits per area (JuvenileWalk.AreaCount).</summary>
        public int[] Visits = new int[JuvenileWalk.AreaCount];
        /// <summary>Numbers drawn so far from its own seeded sequence. The world's random source is left alone, so the young
        /// kaiju never changes what anybody else rolls.</summary>
        public int Draws;
        /// <summary>Ticks since it last got anywhere, measured from an anchor point.</summary>
        public int StuckTicks;
        public double AnchorX, AnchorZ;
        /// <summary>The last tick it hopped (the ground under it went away, or its path was cut), and hops so far.</summary>
        public int HopTick, Hops;
        /// <summary>The last tick somebody's swing reached it, and who swung (-1 = nobody yet).</summary>
        public int GrumbleTick, GrumbleBy;
        /// <summary>Its own walkable grid and path. The type is the big kaiju's, the object is not.</summary>
        public KaijuNav Nav;

        public void Init(World w)
        {
            int n = w.Map.Width * w.Map.Height;
            Nav = new KaijuNav
            {
                Clear = w.Map.WithCells(new byte[n]),
                Field = new FlowField { Dist = new double[n] },
                Region = new int[0], RegionQueue = new int[0], Squeeze = new byte[0],
                Ignore = new double[0], HitBy = new double[0],
            };
        }

        public void Reset(World w)
        {
            Array.Clear(Visits, 0, Visits.Length);
            Nav.ClearGridVersion = -1;
            Nav.FieldWallVersion = -1;
            Nav.Field.Version = -1;
            Nav.GoalCx = Nav.GoalCz = Nav.StandCx = Nav.StandCz = -1;
            Speed = TurnSpeed = 0;
            Mode = JuvenileMode.Pause;
            Gesture = JuvenileGesture.LookAround;
            ModeTicks = StuckTicks = Draws = Hops = 0;
            Goal = LastStop = JuvenileWalk.StartStop;
            HopTick = GrumbleTick = -100000;
            GrumbleBy = -1;
            Present = DemoHooks.Cfg(w).Juvenile.On;
            JuvenileWalk.Place(w, this);
        }
    }

    /// <summary>Where the young kaiju may walk and how it does. Pure sim: no clock, no outside randomness, never writes anything
    /// but its own state.</summary>
    public static class JuvenileWalk
    {
        /// <summary>Body radius against walls and edges. The same 0.7 the big kaiju squeezes to, the widest that fits the narrow
        /// diagonal bridges.</summary>
        public const double BodyR = 0.7;
        /// <summary>It keeps this far outside the hill ring's scoring circle, the shrine wall, a base and a bush.</summary>
        public const double HillGap = 1.0, ShrineKeepOut = 5.6, BaseKeepOut = 11.0, BushKeepOut = 1.3;
        /// <summary>Its path cells keep this much further out, so a straight step between two of them never clips a kept-out circle.</summary>
        const double PathPad = 0.25;
        /// <summary>A stretch of walking before it wants a breather, seconds (random in between).</summary>
        public const double StrollMin = 7, StrollMax = 12;
        public const double AccelU = 3.0, BrakeU = 6.0, TurnAccelDeg = 360;
        /// <summary>No progress for this long and it goes somewhere else.</summary>
        public const double StuckSeconds = 2.0;
        /// <summary>A swing makes it stop and grumble at most this often, so it can never be pinned.</summary>
        public const double GrumbleSeconds = 1.2, GrumbleEvery = 8.0, GrumbleWalkFirst = 1.0;

        const int LookAheadCells = 7;
        const double ArriveR = 0.35, WalkFacing = 0.35, SharpTurn = 0.7;

        /// <summary>A spot on open ground. Side: -1 west, 0 middle, 1 east.</summary>
        public readonly struct Stop
        {
            public readonly double X, Z;
            public readonly int Area, Side;
            public Stop(double x, double z, int area, int side) { X = x; Z = z; Area = area; Side = side; }
        }

        public const int AreaCount = 8, StartStop = 0;

        /// <summary>Hand-picked, mirrored west to east like the map. Two spots in each courtyard.</summary>
        public static readonly Stop[] Stops =
        {
            new Stop(56.5, 63.5, 0, 0),                                 // the south island, among the purple bushes
            new Stop(51.5, 14.5, 1, 0), new Stop(60.5, 14.5, 1, 0),     // the lawn in front of the shrine wall
            new Stop(28.5, 14.5, 2, -1), new Stop(27.5, 21.5, 2, -1),   // north-west courtyard
            new Stop(83.5, 14.5, 3, 1), new Stop(84.5, 21.5, 3, 1),     // north-east courtyard
            new Stop(28.5, 52.5, 4, -1), new Stop(27.5, 59.5, 4, -1),   // south-west courtyard
            new Stop(83.5, 52.5, 5, 1), new Stop(84.5, 59.5, 5, 1),     // south-east courtyard
            new Stop(42.5, 42.5, 6, -1),                                // west of the hill wall
            new Stop(69.5, 42.5, 7, 1),                                 // east of the hill wall
        };

        // Scratch for one call; never state.
        static readonly PointXZ[] OneGoal = new PointXZ[1];
        static readonly double[] StopDist = new double[Stops.Length];
        static FlowField _reach;

        static int Ticks(World w, double seconds) => (int)Math.Round(seconds * w.Config.SimHz);

        static double Draw(World w, JuvenileDemoState s)
        {
            s.Draws++;
            return SimResources.SeedUniform(unchecked(w.Opts.Seed * 31 + s.Draws * 7919 + 17));
        }

        // ================================================================== where it may stand

        /// <summary>Somewhere it stays out of whatever the ground is: the hill's circle, the shrine, a base, a bush.</summary>
        public static bool KeepsOut(World w, double x, double z, double pad = 0)
        {
            MapDef m = w.Map;
            if (Near(x, z, m.Hill.X, m.Hill.Z, w.Config.Hill.Radius + HillGap + pad)) return true;
            if (Near(x, z, m.Shrine.X, m.Shrine.Z, ShrineKeepOut + pad)) return true;
            for (int t = 0; t < m.Pads.Length; t++) if (Near(x, z, m.Pads[t].X, m.Pads[t].Z, BaseKeepOut + pad)) return true;
            for (int i = 0; i < m.BiomassNodes.Length; i++) if (Near(x, z, m.BiomassNodes[i].X, m.BiomassNodes[i].Z, BushKeepOut + pad)) return true;
            for (int i = 0; i < m.CorruptionNodes.Length; i++) if (Near(x, z, m.CorruptionNodes[i].X, m.CorruptionNodes[i].Z, BushKeepOut + pad)) return true;
            return false;
        }

        static bool Near(double x, double z, double ax, double az, double r) => (x - ax) * (x - ax) + (z - az) * (z - az) < r * r;

        /// <summary>A circle of radius r at (x, z) touches no wall, water or hole.</summary>
        public static bool Fits(MapDef map, double x, double z, double r)
        {
            int z1 = JsMath.FloorToInt(z + r), x1 = JsMath.FloorToInt(x + r);
            for (int gz = JsMath.FloorToInt(z - r); gz <= z1; gz++)
                for (int gx = JsMath.FloorToInt(x - r); gx <= x1; gx++)
                {
                    if (MapGrid.IsWalkable(map, gx, gz)) continue;
                    double nx = x < gx ? gx : x > gx + 1 ? gx + 1.0 : x, nz = z < gz ? gz : z > gz + 1 ? gz + 1.0 : z;
                    if ((x - nx) * (x - nx) + (z - nz) * (z - nz) < r * r) return false;
                }
            return true;
        }

        /// <summary>The closest it ever steps to a wall or an edge. Its path keeps BodyR and it aims along lines with AimR, so the
        /// difference is room to swing wide in a bend without stopping. (The diagonal bridges are stair steps with a finger's
        /// width to spare at BodyR.)</summary>
        public const double WalkR = 0.5;
        const double AimR = 0.6, AimPad = 0.12;

        /// <summary>It can walk this straight line without leaving its ground.</summary>
        static bool LineFits(World w, double x0, double z0, double x1, double z1, double r, double pad)
        {
            double dx = x1 - x0, dz = z1 - z0, len = Math.Sqrt(dx * dx + dz * dz);
            int n = (int)Math.Ceiling(len / 0.25);
            for (int i = 1; i <= n; i++)
            {
                double x = x0 + dx * i / n, z = z0 + dz * i / n;
                if (!Fits(w.Map, x, z, r) || KeepsOut(w, x, z, pad)) return false;
            }
            return true;
        }

        static bool IsClear(JuvenileDemoState s, int cx, int cz)
        {
            MapDef c = s.Nav.Clear;
            return MapGrid.InBounds(c, cx, cz) && c.Cells[cz * c.Width + cx] == Cell.Floor;
        }

        /// <summary>Rebuilds its walkable cells when the ground changed. True = it did.</summary>
        static bool Refresh(World w, JuvenileDemoState s)
        {
            if (s.Nav.ClearGridVersion == w.GridVersion) return false;
            MapDef map = w.Map;
            byte[] cells = s.Nav.Clear.Cells;
            for (int cz = 0; cz < map.Height; cz++)
                for (int cx = 0; cx < map.Width; cx++)
                {
                    // A stack or a pit two levels off the ground reads as a wall or a hole to it.
                    int lift = map.Lift != null ? map.Lift[cz * map.Width + cx] : 0;
                    bool ok = lift < 2 && lift > -2 && MapGrid.ClearanceOk(map, cx, cz, BodyR) && !KeepsOut(w, cx + 0.5, cz + 0.5, PathPad);
                    cells[cz * map.Width + cx] = ok ? Cell.Floor : Cell.Void;
                }
            s.Nav.ClearGridVersion = w.GridVersion;
            s.Nav.FieldWallVersion = -1;
            return true;
        }

        static bool NearestClear(JuvenileDemoState s, double x, double z, double within, FlowField reach, out int bx, out int bz)
        {
            MapDef c = s.Nav.Clear;
            double best = within * within;
            bx = bz = -1;
            int r = (int)Math.Min(Math.Ceiling(within), Math.Max(c.Width, c.Height));
            int x0 = JsMath.FloorToInt(x), z0 = JsMath.FloorToInt(z);
            for (int cz = Math.Max(0, z0 - r); cz <= Math.Min(c.Height - 1, z0 + r); cz++)
                for (int cx = Math.Max(0, x0 - r); cx <= Math.Min(c.Width - 1, x0 + r); cx++)
                {
                    int i = cz * c.Width + cx;
                    if (c.Cells[i] != Cell.Floor || (reach != null && double.IsPositiveInfinity(reach.Dist[i]))) continue;
                    double dx = cx + 0.5 - x, dz = cz + 0.5 - z, d = dx * dx + dz * dz;
                    if (d >= best) continue;
                    best = d;
                    bx = cx;
                    bz = cz;
                }
            return bx >= 0;
        }

        // ================================================================== start, hop

        /// <summary>The match start: on its first spot, looking at the hill, about to look around.</summary>
        internal static void Place(World w, JuvenileDemoState s)
        {
            Stop p = Stops[StartStop];
            s.X = p.X;
            s.Z = p.Z;
            Refresh(w, s);
            if (NearestClear(s, p.X, p.Z, 6, null, out int cx, out int cz)) { s.X = cx + 0.5; s.Z = cz + 0.5; }
            else s.Present = false;   // a map without this ground has no young kaiju
            s.PrevX = s.AnchorX = s.X;
            s.PrevZ = s.AnchorZ = s.Z;
            s.Facing = s.PrevFacing = JsMath.Atan2(w.Map.Hill.Z - s.Z, w.Map.Hill.X - s.X);
            s.PauseTicks = Ticks(w, DemoHooks.Cfg(w).Juvenile.PauseMaxSeconds);
        }

        /// <summary>One jump to safe ground. The view draws the arc; the sim never leaves it over a hole.</summary>
        static void Hop(World w, JuvenileDemoState s, double x, double z)
        {
            s.X = x;
            s.Z = z;
            s.Speed = 0;
            s.HopTick = w.Tick;
            s.Hops++;
            s.AnchorX = x;
            s.AnchorZ = z;
            s.StuckTicks = 0;
            s.Nav.FieldWallVersion = -1;
        }

        // ================================================================== where next

        /// <summary>Picks the next spot: the areas it has seen least, the side it has seen least, not too far, with a little luck.
        /// skip = a spot it just failed to reach. False when no other spot can be walked to.</summary>
        static bool Choose(World w, JuvenileDemoState s, int skip)
        {
            Refresh(w, s);
            if (!NearestClear(s, s.X, s.Z, 2.5, null, out int cx, out int cz)) return false;
            OneGoal[0] = new PointXZ(cx + 0.5, cz + 0.5);
            _reach = FlowField.ComputeFlowField(s.Nav.Clear, OneGoal, _reach);
            int west = 0, east = 0, least = int.MaxValue;
            for (int i = 0; i < Stops.Length; i++)
            {
                StopDist[i] = GoalCell(s, i, out int gx, out int gz) ? _reach.Dist[gz * w.Map.Width + gx] : double.PositiveInfinity;
                least = Math.Min(least, s.Visits[Stops[i].Area]);
            }
            for (int a = 0; a < AreaCount; a++)
            {
                int side = SideOfArea(a);
                if (side < 0) west += s.Visits[a];
                else if (side > 0) east += s.Visits[a];
            }
            int best = -1;
            double bestScore = double.PositiveInfinity;
            for (int i = 0; i < Stops.Length; i++)
            {
                double luck = Draw(w, s);   // drawn for every spot, so the sequence never depends on the ground
                if (i == skip || i == s.LastStop || double.IsPositiveInfinity(StopDist[i])) continue;
                if (s.LastStop >= 0 && Stops[i].Area == Stops[s.LastStop].Area) continue;
                Stop p = Stops[i];
                double score = 3 * (s.Visits[p.Area] - least) + StopDist[i] / 35 + luck;
                score += 2 * (p.Side < 0 ? west - east : p.Side > 0 ? east - west : 0);
                if (score >= bestScore) continue;
                bestScore = score;
                best = i;
            }
            if (best < 0) return false;
            s.Goal = best;
            s.Nav.FieldWallVersion = -1;
            return true;
        }

        public static int SideOfArea(int area)
        {
            for (int i = 0; i < Stops.Length; i++) if (Stops[i].Area == area) return Stops[i].Side;
            return 0;
        }

        static bool GoalCell(JuvenileDemoState s, int stop, out int cx, out int cz) =>
            NearestClear(s, Stops[stop].X, Stops[stop].Z, 2.0, null, out cx, out cz);

        /// <summary>The path to its spot is current. False = it cannot walk there any more.</summary>
        static bool Route(World w, JuvenileDemoState s)
        {
            KaijuNav nav = s.Nav;
            Refresh(w, s);
            if (nav.FieldWallVersion != w.GridVersion)
            {
                if (!GoalCell(s, s.Goal, out nav.GoalCx, out nav.GoalCz)) return false;
                OneGoal[0] = new PointXZ(nav.GoalCx + 0.5, nav.GoalCz + 0.5);
                FlowField.ComputeFlowField(nav.Clear, OneGoal, nav.Field, w.GridVersion);
                nav.FieldWallVersion = w.GridVersion;
                nav.StandCx = nav.StandCz = -1;   // a new path starts from where it is
            }
            return NearestClear(s, s.X, s.Z, 2.5, nav.Field, out _, out _);
        }

        /// <summary>The point it walks at now (Nav.StandCx, StandCz): the farthest cell along its path that a straight line reaches.
        /// Cutting the corners off the grid path is what makes it stroll instead of zigzag. A point is only ever traded for one
        /// farther on that is just as safe, so there is always a safe line ahead.</summary>
        static void Aim(World w, JuvenileDemoState s, out double ax, out double az)
        {
            KaijuNav nav = s.Nav;
            int cx = nav.StandCx, cz = nav.StandCz;
            if (!IsClear(s, cx, cz) || double.IsPositiveInfinity(nav.Field.Dist[cz * w.Map.Width + cx]) || !LineFits(w, s.X, s.Z, cx + 0.5, cz + 0.5, WalkR, 0))
                StartPoint(w, s, out cx, out cz);
            int bx = cx, bz = cz;
            // Looking farther ahead three ticks in a row changes nothing worth its cost.
            bool look = s.ModeTicks % 3 == 0 || (bx + 0.5 - s.X) * (bx + 0.5 - s.X) + (bz + 0.5 - s.Z) * (bz + 0.5 - s.Z) < 1;
            for (int k = 0; look && k < LookAheadCells; k++)
            {
                if (!FlowField.SampleFlowDir(nav.Field, nav.Clear, cx + 0.5, cz + 0.5, out double dx, out double dz)) break;
                cx += dx > 0.1 ? 1 : dx < -0.1 ? -1 : 0;
                cz += dz > 0.1 ? 1 : dz < -0.1 ? -1 : 0;
                if (!LineFits(w, s.X, s.Z, cx + 0.5, cz + 0.5, AimR, AimPad)) continue;
                bx = cx;
                bz = cz;
            }
            nav.StandCx = bx;
            nav.StandCz = bz;
            ax = bx + 0.5;
            az = bz + 0.5;
        }

        /// <summary>The nearest cell of its path it can step to from here.</summary>
        static void StartPoint(World w, JuvenileDemoState s, out int bx, out int bz)
        {
            MapDef c = s.Nav.Clear;
            int x0 = JsMath.FloorToInt(s.X), z0 = JsMath.FloorToInt(s.Z);
            double best = double.PositiveInfinity;
            bx = x0;
            bz = z0;
            for (int cz = z0 - 2; cz <= z0 + 2; cz++)
                for (int cx = x0 - 2; cx <= x0 + 2; cx++)
                {
                    if (!IsClear(s, cx, cz) || double.IsPositiveInfinity(s.Nav.Field.Dist[cz * c.Width + cx])) continue;
                    double dx = cx + 0.5 - s.X, dz = cz + 0.5 - s.Z, d = dx * dx + dz * dz;
                    if (d >= best || !LineFits(w, s.X, s.Z, cx + 0.5, cz + 0.5, WalkR, 0)) continue;
                    best = d;
                    bx = cx;
                    bz = cz;
                }
        }

        // ================================================================== one tick

        internal static void Step(World w, JuvenileDemoState s, double dt)
        {
            s.PrevX = s.X;
            s.PrevZ = s.Z;
            s.PrevFacing = s.Facing;
            // Frozen with the bots and the big kaiju: it stands, and the time does not count as a stop.
            // (HoldKaiju lets go for the one tick a frozen egg is hatched by hand; that is not for this one.)
            if (DemoHooks.BotsFrozen(w) || DemoHooks.HoldKaiju(w)) { s.Speed = s.TurnSpeed = 0; return; }
            KeepOnGround(w, s);
            s.ModeTicks++;
            switch (s.Mode)
            {
                case JuvenileMode.Pause:
                    Coast(w, s, dt);
                    EaseTurn(w, s, 0, dt);
                    if (s.ModeTicks >= s.PauseTicks) SetOff(w, s, -1);
                    return;
                case JuvenileMode.Turn:
                {
                    Coast(w, s, dt);
                    if (!Route(w, s)) { SetOff(w, s, s.Goal); return; }
                    Aim(w, s, out double ax, out double az);
                    double err = PhysicsFeel.AngleDelta(JsMath.Atan2(az - s.Z, ax - s.X), s.Facing);
                    EaseTurn(w, s, err, dt);
                    // A beat of looking that way even when it already faces it.
                    if (s.ModeTicks >= Ticks(w, 0.4) && s.Speed <= 0 && Math.Abs(err) < WalkFacing) Enter(s, JuvenileMode.Walk, Ticks(w, StrollMin + (StrollMax - StrollMin) * Draw(w, s)));
                    return;
                }
                default:
                    Walk(w, s, dt);
                    return;
            }
        }

        static void Enter(JuvenileDemoState s, JuvenileMode mode, int ticks)
        {
            s.Mode = mode;
            s.ModeTicks = 0;
            s.PauseTicks = ticks;
            s.StuckTicks = 0;
            s.AnchorX = s.X;
            s.AnchorZ = s.Z;
        }

        /// <summary>A stop is over (or the way is shut): turn toward the next spot. Mid-stroll it keeps the spot it had.</summary>
        static void SetOff(World w, JuvenileDemoState s, int skip)
        {
            bool onTheWay = s.Goal != s.LastStop && skip < 0 && Route(w, s);
            if (!onTheWay && !Choose(w, s, skip) && !(skip >= 0 && Choose(w, s, -1))) JumpToOpenGround(w, s);
            Enter(s, JuvenileMode.Turn, 0);
        }

        /// <summary>No spot can be walked to from here (its bridge was dug away, or it was walled in): one jump to the nearest
        /// ground that leads somewhere.</summary>
        static void JumpToOpenGround(World w, JuvenileDemoState s)
        {
            int best = -1;
            double bestD = double.PositiveInfinity;
            for (int i = 0; i < Stops.Length; i++)
            {
                if (i == s.LastStop || (s.LastStop >= 0 && Stops[i].Area == Stops[s.LastStop].Area) || !GoalCell(s, i, out _, out _)) continue;
                double dx = Stops[i].X - s.X, dz = Stops[i].Z - s.Z, d = dx * dx + dz * dz;
                if (d < bestD) { bestD = d; best = i; }
            }
            if (best < 0) return;
            s.Goal = best;
            GoalCell(s, best, out int gx, out int gz);
            OneGoal[0] = new PointXZ(gx + 0.5, gz + 0.5);
            _reach = FlowField.ComputeFlowField(s.Nav.Clear, OneGoal, _reach);
            if (NearestClear(s, s.X, s.Z, 200, _reach, out int cx, out int cz)) Hop(w, s, cx + 0.5, cz + 0.5);
        }

        static void Walk(World w, JuvenileDemoState s, double dt)
        {
            if (!Route(w, s)) { SetOff(w, s, s.Goal); Coast(w, s, dt); return; }
            double gx = s.Nav.GoalCx + 0.5 - s.X, gz = s.Nav.GoalCz + 0.5 - s.Z, toGoal = Math.Sqrt(gx * gx + gz * gz);
            if (toGoal < ArriveR)
            {
                s.LastStop = s.Goal;
                s.Visits[Stops[s.Goal].Area]++;
                Rest(w, s);
                Coast(w, s, dt);
                return;
            }
            // A breather half way, on open ground only: a bridge is for crossing.
            if (s.ModeTicks >= s.PauseTicks && toGoal > 5 && Fits(w.Map, s.X, s.Z, 2.0)) { Rest(w, s); Coast(w, s, dt); return; }

            Aim(w, s, out double ax, out double az);
            double dx = ax - s.X, dz = az - s.Z, len = Math.Sqrt(dx * dx + dz * dz);
            double want = len > 1e-6 ? JsMath.Atan2(dz, dx) : s.Facing;
            double err = PhysicsFeel.AngleDelta(want, s.Facing);
            EaseTurn(w, s, err, dt);
            err = PhysicsFeel.AngleDelta(want, s.Facing);

            // Slower into a bend, and it stops to turn when the bend is sharp.
            double bend = Math.Abs(err), max = DemoHooks.Cfg(w).Juvenile.MoveSpeed;
            double goal = bend >= SharpTurn ? 0 : max * (1 - 0.8 * bend / SharpTurn);
            goal = Math.Min(goal, Math.Sqrt(2 * AccelU * toGoal) + 0.3);
            s.Speed = goal > s.Speed ? Math.Min(goal, s.Speed + AccelU * dt) : Math.Max(goal, s.Speed - BrakeU * dt);
            StepAlong(w, s, ax, az, dt);

            double px = s.X - s.AnchorX, pz = s.Z - s.AnchorZ;
            if (px * px + pz * pz > 0.25) { s.AnchorX = s.X; s.AnchorZ = s.Z; s.StuckTicks = 0; }
            else if (++s.StuckTicks >= Ticks(w, StuckSeconds))
            {
                if (NearestClear(s, s.X, s.Z, 2.5, null, out int cx, out int cz)) Hop(w, s, cx + 0.5, cz + 0.5);
                SetOff(w, s, s.Goal);
            }
        }

        static void Rest(World w, JuvenileDemoState s)
        {
            JuvenileDemoConfig c = DemoHooks.Cfg(w).Juvenile;
            double u = Draw(w, s), kind = Draw(w, s);
            Enter(s, JuvenileMode.Pause, Ticks(w, c.PauseMinSeconds + (c.PauseMaxSeconds - c.PauseMinSeconds) * u));
            s.Gesture = kind < 0.6 ? JuvenileGesture.LookAround : kind < 0.8 ? JuvenileGesture.Idle : JuvenileGesture.Roar;
            // A call is only worth making with time to finish it.
            if (s.Gesture == JuvenileGesture.Roar) s.PauseTicks = Ticks(w, c.PauseMaxSeconds);
        }

        /// <summary>One tick's step toward (ax, az), never past it. It goes the way it faces, so a bend is an arc and the feet do
        /// not slide; but only where a safe straight line to that point is left afterwards. Where there is none (the inside of a
        /// bridge corner) it keeps to the line it is on. Either way it can never paint itself into a corner.</summary>
        static void StepAlong(World w, JuvenileDemoState s, double ax, double az, double dt)
        {
            double dx = ax - s.X, dz = az - s.Z, len = Math.Sqrt(dx * dx + dz * dz), step = Math.Min(s.Speed * dt, len);
            if (step < 1e-9) { s.Speed = 0; return; }
            double nx = s.X + JsMath.Cos(s.Facing) * step, nz = s.Z + JsMath.Sin(s.Facing) * step;
            if (len > 0.5 && Math.Abs(PhysicsFeel.AngleDelta(JsMath.Atan2(dz, dx), s.Facing)) < 1.2 &&
                Fits(w.Map, nx, nz, WalkR) && !KeepsOut(w, nx, nz) && LineFits(w, nx, nz, ax, az, WalkR, 0))
            {
                s.X = nx;
                s.Z = nz;
                return;
            }
            nx = s.X + dx / len * step;
            nz = s.Z + dz / len * step;
            if (!Fits(w.Map, nx, nz, WalkR) || KeepsOut(w, nx, nz)) { s.Speed = 0; return; }
            s.X = nx;
            s.Z = nz;
        }

        /// <summary>The last steps into a stop, on along the line it was walking: it slows down over them instead of freezing in
        /// mid stride.</summary>
        static void Coast(World w, JuvenileDemoState s, double dt)
        {
            s.Speed = Math.Max(0, s.Speed - BrakeU * dt);
            if (s.Speed <= 0) return;
            double ax = s.Nav.StandCx + 0.5, az = s.Nav.StandCz + 0.5;
            // Stopped by a swing when that point was already behind it: on the way it faces, never backwards.
            if (Math.Abs(PhysicsFeel.AngleDelta(JsMath.Atan2(az - s.Z, ax - s.X), s.Facing)) >= 1.2)
            {
                ax = s.X + JsMath.Cos(s.Facing) * 0.6;
                az = s.Z + JsMath.Sin(s.Facing) * 0.6;
            }
            StepAlong(w, s, ax, az, dt);
        }

        /// <summary>Turns toward err (radians still to go) with weight: it speeds up, and slows down in time to stop on the mark.</summary>
        static void EaseTurn(World w, JuvenileDemoState s, double err, double dt)
        {
            const double rad = Math.PI / 180;
            double max = DemoHooks.Cfg(w).Juvenile.TurnDegPerSec * rad, acc = TurnAccelDeg * rad;
            double want = Math.Min(max, Math.Sqrt(2 * acc * Math.Abs(err))) * (err < 0 ? -1 : 1);
            if (Math.Abs(err) < 1e-9) want = 0;
            double d = want - s.TurnSpeed, cap = acc * dt;
            s.TurnSpeed += d > cap ? cap : d < -cap ? -cap : d;
            double step = s.TurnSpeed * dt;
            if (err != 0 && Math.Abs(step) >= Math.Abs(err) && step * err > 0) { step = err; s.TurnSpeed = err / dt; }
            s.Facing = PhysicsFeel.AngleDelta(s.Facing + step, 0);
        }

        /// <summary>The ground changed under it. Over a hole or in a wall: hop to the nearest safe spot at once. Only brushing
        /// one: shuffle clear.</summary>
        internal static void KeepOnGround(World w, JuvenileDemoState s)
        {
            bool stands = MapGrid.IsWalkable(w.Map, JsMath.FloorToInt(s.X), JsMath.FloorToInt(s.Z)) && Fits(w.Map, s.X, s.Z, BodyR * 0.6);
            if (stands) return;
            Refresh(w, s);
            if (NearestClear(s, s.X, s.Z, 200, null, out int cx, out int cz)) Hop(w, s, cx + 0.5, cz + 0.5);
        }

        /// <summary>Somebody's swing reached it. Nothing is lost and nothing is blocked; it stops, grumbles and looks at them.</summary>
        public static void FeelSwings(World w, JuvenileDemoState s)
        {
            if (w.Tick - s.GrumbleTick < Ticks(w, GrumbleEvery)) return;
            // Only just off again: it keeps going, else two stops run together. The next swing gets the grumble.
            if (s.Mode == JuvenileMode.Walk && s.ModeTicks < Ticks(w, GrumbleWalkFirst)) return;
            for (int id = 0; id < w.ActorCount; id++)
            {
                Actor a = w.Actors[id];
                if (!a.Alive || a.SwingTick <= 0 || w.Tick != a.SwingTick + a.SwingWindup) continue;
                ClassConfig c = w.Config.Class(a.Cls);
                if (c.AttackDamage <= 0) continue;
                double dx = s.X - w.X[id], dz = s.Z - w.Z[id], reach = c.AttackRange + BodyR;
                if (dx * dx + dz * dz > reach * reach) continue;
                if (Math.Abs(PhysicsFeel.AngleDelta(JsMath.Atan2(dz, dx), a.SwingFacing)) > c.AttackArcDeg * Math.PI / 360) continue;
                s.GrumbleTick = w.Tick;
                s.GrumbleBy = id;
                // A stop it was already making carries on; only a walk is interrupted.
                if (s.Mode == JuvenileMode.Walk) Enter(s, JuvenileMode.Pause, Ticks(w, GrumbleSeconds));
                s.Gesture = JuvenileGesture.Grumble;
                return;
            }
        }
    }

    public static partial class DemoHooks
    {
        /// <summary>The top of the corruption number.</summary>
        public const int CorruptionMax = 100;

        /// <summary>The young kaiju of this match, or null.</summary>
        public static JuvenileDemoState YoungKaiju(World w)
        {
            JuvenileDemoState s = w != null && w.Demo != null ? w.Demo.Juvenile : null;
            return s != null && s.Present ? s : null;
        }

        /// <summary>The number on screen, 0 to 100, always a whole number. 100 means the line is crossed, never "nearly".</summary>
        public static int CorruptionNumber(World w)
        {
            double line = SimResources.BerserkLine(w), v = line > 0 ? w.Match.Instability / line * CorruptionMax : CorruptionMax;
            return v >= CorruptionMax ? CorruptionMax : v > 0 ? (int)Math.Floor(v + 1e-6) : 0;
        }

        /// <summary>The number can still be changed: nothing it does matters once the egg has hatched.</summary>
        public static bool CorruptionOpen(World w) => !w.Match.Hatched && w.Kaiju.State == KaijuState.Egg;

        static void JuvenileRules(GameConfig cfg) { }

        static void JuvenileApply(World w, DemoCommand c)
        {
            if ((c.Kind != DemoCommandKind.SetCorruption && c.Kind != DemoCommandKind.AddCorruption) || !CorruptionOpen(w)) return;
            double unit = SimResources.BerserkLine(w) / CorruptionMax;
            if (!(unit > 0)) return;
            double now = Math.Min(CorruptionMax, Math.Max(0, w.Match.Instability / unit));
            double next = c.Kind == DemoCommandKind.SetCorruption ? c.Amount : now + c.Amount;
            w.Match.Instability = Math.Min(CorruptionMax, Math.Max(0, next)) * unit;
            FollowTheLine(w);
        }

        /// <summary>Before the hatch the wild lock is exactly "the number is at the line". At it the lock goes on through the game's
        /// own path (with its event); below it the lock comes off.</summary>
        static void FollowTheLine(World w)
        {
            if (!CorruptionOpen(w)) return;
            if (w.Match.Instability >= SimResources.BerserkLine(w)) SimResources.LockBerserk(w);
            else w.Match.BerserkLocked = false;
        }

        static void JuvenileStep(World w, double dt)
        {
            JuvenileDemoState s = YoungKaiju(w);
            if (s != null) JuvenileWalk.Step(w, s, dt);
        }

        static void JuvenileEndStep(World w)
        {
            FollowTheLine(w);
            JuvenileDemoState s = YoungKaiju(w);
            if (s == null) return;
            JuvenileWalk.KeepOnGround(w, s);   // a dig or a blast this very tick
            if (!HoldKaiju(w)) JuvenileWalk.FeelSwings(w, s);
        }
    }
}
