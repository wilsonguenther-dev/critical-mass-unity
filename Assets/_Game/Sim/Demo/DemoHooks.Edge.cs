// Demo tools: falling off the island. Off by default; while it is off this block is not in the config fingerprint, World.Demo.Edge is null and every
// push, walk and jump stops at the rim as ever. What it changes: docs/demo/HOOKS.md ("Over the edge").
using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Config
{
    /// <summary>The switch and its numbers (DemoConfig.Edge).</summary>
    public sealed class EdgeDemoConfig
    {
        /// <summary>The kaiju's stomp can throw a fighter off the island, and a player can leap off it. Nothing else crosses the rim.</summary>
        public bool On = false;
        /// <summary>An enemy's hit no longer ago than this makes the fall that enemy's knock-out (real s).</summary>
        public double HitSeconds = 5;
        /// <summary>A jump toward open sky is refused and said so; a second press the same way within this, by somebody who stands at the rim and pushes against it, leaps (real s).</summary>
        public double AgainSeconds = 1.5;
        /// <summary>The fall itself, before the wait begins (real s).</summary>
        public double FallSeconds = 1;
        /// <summary>Who leapt with no enemy at him comes back beside the spot, on ground with no sky within this many cells.</summary>
        public int Inland = 2;
        /// <summary>How far a stomp throws whoever it throws over the rim, times its plain push. 1 = only whom the plain push carries over; a fighter that
        /// even this does not carry over is pushed as ever.</summary>
        public double SlamThrow = 1;

        public bool AnyOn => On;

        public EdgeDemoConfig Clone() => (EdgeDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    /// <summary>World.Demo.Edge: null unless the rule is on, so nothing of it is hashed in any other match.</summary>
    public sealed class EdgeDemoState
    {
        /// <summary>Per cell: open sky under it when the match began. Read off the map, so it is not hashed.</summary>
        public bool[] Sky = Array.Empty<bool>();
        /// <summary>Per fighter: the last hit by an enemy fighter and who, and the last one by the kaiju (ticks).</summary>
        public int[] HitTick = Array.Empty<int>(), HitBy = Array.Empty<int>(), BeastTick = Array.Empty<int>();
        /// <summary>Per fighter: when a jump into the open was refused, and which way it went.</summary>
        public int[] ToldTick = Array.Empty<int>();
        public double[] ToldX = Array.Empty<double>(), ToldZ = Array.Empty<double>();
        /// <summary>Per fighter: a stomp is carrying him over the rim.</summary>
        public byte[] Over = Array.Empty<byte>();
        /// <summary>Per fighter: the last ground that held him.</summary>
        public double[] RimX = Array.Empty<double>(), RimZ = Array.Empty<double>();
        /// <summary>Per fighter: when he went over (World.NeverTick: he is not down from a fall), and whether he comes back beside the spot.</summary>
        public int[] FellTick = Array.Empty<int>();
        public byte[] Near = Array.Empty<byte>();

        public void Init(World w)
        {
            int n = w.X.Length;   // the capacity: the fighter count is only set by InitWorld
            HitTick = new int[n]; HitBy = new int[n]; BeastTick = new int[n]; ToldTick = new int[n]; FellTick = new int[n];
            ToldX = new double[n]; ToldZ = new double[n]; RimX = new double[n]; RimZ = new double[n];
            Over = new byte[n]; Near = new byte[n];
        }

        public void Reset(World w)
        {
            for (int i = 0; i < Over.Length; i++) Forget(i);
            Sky = OpenSky(w.Map);
        }

        internal void Forget(int i)
        {
            HitTick[i] = BeastTick[i] = ToldTick[i] = FellTick[i] = World.NeverTick;
            HitBy[i] = -1;
            ToldX[i] = ToldZ[i] = RimX[i] = RimZ[i] = 0;
            Over[i] = Near[i] = 0;
        }

        /// <summary>
        /// Open sky on the untouched map: empty cells that hang together with the emptiness outside the map. It runs on under the bridges, so the gulfs between
        /// the islands count although bridges ring them. A hole somebody digs was ground when the match began, an empty spot with ground all round it
        /// does not hang together with the outside, and water is water: none of the three is sky.
        /// </summary>
        public static bool[] OpenSky(MapDef m)
        {
            int wide = m.Width, n = wide * m.Height, head = 0, tail = 0;
            var open = new bool[n];
            var queue = new int[n];
            for (int c = 0; c < n; c++)
            {
                int x = c % wide, z = c / wide;
                if ((x == 0 || z == 0 || x == wide - 1 || z == m.Height - 1) && Airy(m.Cells[c])) { open[c] = true; queue[tail++] = c; }
            }
            while (head < tail)
            {
                int c = queue[head++], x = c % wide, z = c / wide;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), nz = z + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || nz < 0 || nx >= wide || nz >= m.Height) continue;
                    int d = nz * wide + nx;
                    if (open[d] || !Airy(m.Cells[d])) continue;
                    open[d] = true;
                    queue[tail++] = d;
                }
            }
            return open;
        }

        static bool Airy(byte cell) => cell == Cell.Void || cell == Cell.Bridge;
    }

    public static partial class DemoHooks
    {
        /// <summary>How near the same way the second press has to go (cosine: within 45 degrees).</summary>
        const double SameWay = 0.7;

        static int[] _nearQueue = new int[0], _nearSteps = new int[0];

        /// <summary>This match lets fighters fall off the island.</summary>
        public static bool EdgeOn(World w) => w != null && w.Demo != null && w.Demo.Edge != null;

        /// <summary>Nothing but open sky is under (x, z) now: not a dug hole, not water, not a bridge.</summary>
        public static bool OpenSky(World w, double x, double z)
        {
            if (!EdgeOn(w)) return false;
            int cx = JsMath.FloorToInt(x), cz = JsMath.FloorToInt(z);
            if (!MapGrid.InBounds(w.Map, cx, cz)) return true;
            int c = MapGrid.CellIndex(w.Map, cx, cz);
            return w.Demo.Edge.Sky[c] && w.Map.Cells[c] == Cell.Void;
        }

        static int EdgeTicks(World w, double seconds) => Durations.RealSeconds(w.Config, seconds, w.Dur.Pace);

        static bool Within(World w, int tick, int ticks) => WithinAt(w.Tick, tick, ticks);

        static bool WithinAt(int now, int tick, int ticks) => tick != World.NeverTick && now - tick <= ticks;

        /// <summary>Fighter id went over the rim and his body still falls: the board waits for it.</summary>
        public static bool Falling(World w, int id) =>
            EdgeOn(w) && id >= 0 && id < w.ActorCount && !w.Actors[id].Alive && Within(w, w.Demo.Edge.FellTick[id], EdgeTicks(w, Cfg(w).Edge.FallSeconds) - 1);

        /// <summary>He leapt with no enemy at him, so he comes back beside the spot he leapt from.</summary>
        public static bool BackBeside(World w, int id) => EdgeOn(w) && !w.Actors[id].Alive && w.Demo.Edge.Near[id] != 0;

        /// <summary>A jump of his into the open was refused just now, and the next one that way can leap. Whether it would from where he is now: NextPressLeaps.</summary>
        public static bool LeapOffered(World w, int id) => LeapOfferedAt(w, id, w == null ? 0 : w.Tick);

        static bool LeapOfferedAt(World w, int id, int tick) =>
            EdgeOn(w) && id >= 0 && id < w.ActorCount && w.Actors[id].Alive && WithinAt(tick, w.Demo.Edge.ToldTick[id], EdgeTicks(w, Cfg(w).Edge.AgainSeconds));

        /// <summary>Damage.ApplyHit, a blow of an enemy reached him.</summary>
        internal static void EdgeHit(World w, int id, int source)
        {
            if (!EdgeOn(w)) return;
            EdgeDemoState s = w.Demo.Edge;
            s.FellTick[id] = World.NeverTick;   // he stands again, however he came back
            s.Near[id] = 0;
            if (source >= 0 && source < w.ActorCount) { s.HitTick[id] = w.Tick; s.HitBy[id] = source; }
            else if (source == Damage.KaijuSource || source == Damage.KaijuSlamSource) s.BeastTick[id] = w.Tick;
        }

        /// <summary>Whose knock-out his fall is now: the enemy fighter who hit him last, else the kaiju (Damage.KaijuSource), else nobody's (-1).</summary>
        static int FallCredit(World w, int id)
        {
            EdgeDemoState s = w.Demo.Edge;
            int late = EdgeTicks(w, Cfg(w).Edge.HitSeconds);
            return Within(w, s.HitTick[id], late) ? s.HitBy[id] : Within(w, s.BeastTick[id], late) ? Damage.KaijuSource : -1;
        }

        // ================================================================== the stomp

        /// <summary>Kaiju.Ai, after a stomp has landed on him with this push (u, before his own weight): does it throw him over the rim? The way is walked with the
        /// mover that will carry him, so a wall, a low wall or ground on the other side keeps him here, and his push is then the plain one.</summary>
        internal static void SlamOver(World w, int id, double dirX, double dirZ, double push)
        {
            if (!EdgeOn(w)) return;
            Actor a = w.Actors[id];
            if (!a.Alive || a.StandUp > 0 || a.AirLen > 0 || !(push > 0) || (a.KVx == 0 && a.KVz == 0)) return;
            double dt = 1.0 / w.Config.SimHz, keep = Knock.DecayPerTick(w.Config), stop = w.Config.Physics.KnockStopSpeed;
            double speed = Knock.Effective(w, id, push, w.Kaiju.TelegraphX, w.Kaiju.TelegraphZ) * Cfg(w).Edge.SlamThrow * (1 - keep) / dt;
            double x = w.X[id], z = w.Z[id];
            for (double v = speed; v >= stop && v > 0; v *= keep)
            {
                Collide.SweepActor(w, id, x, z, dirX * v * dt, dirZ * v * dt, true, out x, out z);
                if (!OpenSky(w, x, z)) continue;
                EdgeDemoState s = w.Demo.Edge;
                s.Over[id] = 1;
                s.RimX[id] = w.X[id];
                s.RimZ[id] = w.Z[id];
                a.KVx = JsMath.F32(dirX * speed);   // the stomp's push alone: what a weapon gave him before it does not help him over
                a.KVz = JsMath.F32(dirZ * speed);
                return;
            }
        }

        /// <summary>Knock.Step: a stomp carries him, and for him the rim is no wall. True = his step is done.</summary>
        internal static bool SlamCarries(World w, int id, double dt)
        {
            if (!EdgeOn(w) || w.Demo.Edge.Over[id] == 0) return false;
            EdgeDemoState s = w.Demo.Edge;
            Actor a = w.Actors[id];
            double vx = a.KVx, vz = a.KVz, keep = Knock.DecayPerTick(w.Config), stop = w.Config.Physics.KnockStopSpeed;
            if (Collide.FootprintClear(w, id, w.X[id], w.Z[id])) { s.RimX[id] = w.X[id]; s.RimZ[id] = w.Z[id]; }
            Collide.MoveActor(w, id, vx * dt, vz * dt, true);
            if (OpenSky(w, w.X[id], w.Z[id]))
            {
                double l = Math.Sqrt(vx * vx + vz * vz);
                FallOff(w, id, l > 0 ? vx / l : 0, l > 0 ? vz / l : 0, false);
                return true;
            }
            vx *= keep;
            vz *= keep;
            if (vx * vx + vz * vz < stop * stop)
            {
                // somebody in the way held him: he stays on the last ground that bore him
                vx = vz = 0;
                s.Over[id] = 0;
                if (!Collide.FootprintClear(w, id, w.X[id], w.Z[id])) { w.X[id] = JsMath.F32(s.RimX[id]); w.Z[id] = JsMath.F32(s.RimZ[id]); }
            }
            a.KVx = JsMath.F32(vx);
            a.KVz = JsMath.F32(vz);
            return true;
        }

        // ================================================================== the leap

        /// <summary>He jumps with the speed he has now: nowhere to land, and at the end of it nothing but sky. Which way, as a unit vector.</summary>
        static bool IntoTheOpen(World w, int id, double dt, int unsupported, out double ux, out double uz)
        {
            double vx = w.Vx[id], vz = w.Vz[id], l = Math.Sqrt(vx * vx + vz * vz);
            ux = uz = 0;
            if (!(l > 1e-6) || unsupported > Jump.CoyoteTicks(w.Config)) return false;
            ux = vx / l;
            uz = vz / l;
            double x = w.X[id], z = w.Z[id];
            for (int k = Jump.AirTicks(w.Config); k > 0; k--) Collide.SweepActor(w, id, x, z, vx * dt, vz * dt, true, out x, out z);
            return OpenSky(w, x, z);
        }

        /// <summary>His own step that way does not get him on: he stands at the rim and pushes against it. Who runs along an edge, or jumps about on his way to a
        /// bridge, is not held, and a jump of his is never a leap.</summary>
        static bool HeldByTheRim(World w, int id, double dt, double ux, double uz)
        {
            double vx = w.Vx[id] * dt, vz = w.Vz[id] * dt;
            Collide.SweepActor(w, id, w.X[id], w.Z[id], vx, vz, false, out double x, out double z);
            return (x - w.X[id]) * ux + (z - w.Z[id]) * uz < 0.45 * Math.Sqrt(vx * vx + vz * vz);
        }

        /// <summary>A person decides to leap; a computer fighter never does, nor the one that plays for a player who went away.</summary>
        static bool MayLeap(World w, int id) => w.Actors[id].IsHuman && !(id == 0 && BotBrain.ActorZeroOnAutopilot(w));

        /// <summary>Movement: his press ran out with no place to land. Into the open sky it is the first of the two a leap takes.</summary>
        internal static void JumpIntoTheOpen(World w, int id, double dt)
        {
            if (!EdgeOn(w) || !MayLeap(w, id) || !IntoTheOpen(w, id, dt, w.Actors[id].UnsupportedTicks, out double ux, out double uz)) return;
            EdgeDemoState s = w.Demo.Edge;
            s.ToldTick[id] = w.Tick;
            s.ToldX[id] = ux;
            s.ToldZ[id] = uz;
        }

        /// <summary>Everything a leap takes at this tick but the press itself and that no plain jump is possible: the first press was refused just now, he may leap, no jump
        /// lock holds him, he goes the same way into the open sky, and the rim holds him. slid = a slide had him when this tick began: one that stops at the rim hands the tick
        /// over to the walk, and where it stops nobody knew before, so he could not be warned and a press in that tick is no leap; the next tick is like any other.
        /// The press (Leaps) and the question (NextPressLeaps) both ask here. Reads only.</summary>
        static bool LeapHolds(World w, int id, double dt, int tick, int unsupported, bool slid, out double ux, out double uz)
        {
            ux = uz = 0;
            if (slid || !LeapOfferedAt(w, id, tick) || !MayLeap(w, id) || MovesHooks.JumpLockedAt(w, id, tick)) return false;
            EdgeDemoState s = w.Demo.Edge;
            return IntoTheOpen(w, id, dt, unsupported, out ux, out uz) && ux * s.ToldX[id] + uz * s.ToldZ[id] >= SameWay && HeldByTheRim(w, id, dt, ux, uz);
        }

        /// <summary>
        /// A new press of the jump key in the next step takes this fighter off the island, if he goes on the way he goes now. The same sums as the press itself
        /// (LeapHolds, and Jump.Flight for the plain jump that would come first), asked between two steps. Reads only: the World is as before, and so is what the mover
        /// remembers of its last look. No allocation; cheap while no leap is offered, two looked-ahead jumps while one is, so for one fighter it can be asked every frame.
        /// </summary>
        public static bool NextPressLeaps(World w, int id)
        {
            int tick = w == null ? 0 : w.Tick + 1;   // the step that reads the press counts itself first
            if (!LeapOfferedAt(w, id, tick)) return false;
            Actor a = w.Actors[id];
            // a press in these is a press for later or for nothing: Movement does not come to the jump
            if (w.Match.Phase == MatchPhase.Ended || a.StandUp > 0 || a.AirLen > 0 || a.HitStunTicks > 0 || Dodge.TicksLeft(w, id, true) > 1) return false;
            int mover = Mover, level = TerrainHeight.MoverLevel, up = TerrainHeight.MoverUp, climb = TerrainHeight.MoverClimbUp;
            bool air = TerrainHeight.MoverAir, seen = TerrainHeight.ClimbSeen;
            double dt = SimStep.Dt(w.Config);
            int unsupported = Collide.FootprintClear(w, id, w.X[id], w.Z[id]) ? 0 : a.UnsupportedTicks + 1;
            bool leaps = LeapHolds(w, id, dt, tick, unsupported, MovesHooks.SlideHolds(w, id, tick), out _, out _) && Jump.Flight(w, id, dt, true, tick, out _, out _, out _, out _, out _, out _) == 0;
            Mover = mover;
            TerrainHeight.MoverLevel = level;
            TerrainHeight.MoverUp = up;
            TerrainHeight.MoverClimbUp = climb;
            TerrainHeight.MoverAir = air;
            TerrainHeight.ClimbSeen = seen;
            return leaps;
        }

        /// <summary>Movement, a jump found no place to land: true = it was the second press the same way, and he is off the island.</summary>
        internal static bool Leaps(World w, int id, double dt, bool slid)
        {
            if (!EdgeOn(w)) return false;
            EdgeDemoState s = w.Demo.Edge;
            Actor a = w.Actors[id];
            if (a.JumpBuffer != Jump.BufferTicks(w.Config)) return false;   // a new press, never one still waiting
            if (!LeapHolds(w, id, dt, w.Tick, a.UnsupportedTicks, slid, out double ux, out double uz)) return false;
            s.RimX[id] = w.X[id];
            s.RimZ[id] = w.Z[id];
            FallOff(w, id, ux, uz, true);
            return true;
        }

        // ================================================================== the fall

        /// <summary>He is off the island: a full knock-out. His load goes down with him. The fighter stays at the rim for everybody who asks where he is, so the
        /// picture does not follow him down; only the drawn body falls.</summary>
        static void FallOff(World w, int id, double dirX, double dirZ, bool leap)
        {
            EdgeDemoState s = w.Demo.Edge;
            Actor a = w.Actors[id];
            int credit = leap ? FallCredit(w, id) : Damage.KaijuSource;   // hunt 4 (H1): the 5 s rule is for leaps; thrown by the stomp, the kaiju did it
            w.X[id] = JsMath.F32(s.RimX[id]);
            w.Z[id] = JsMath.F32(s.RimZ[id]);
            w.Vx[id] = JsMath.F32(0);
            w.Vz[id] = JsMath.F32(0);
            double had = a.Hp;
            a.LastAttacker = credit;
            a.LastCause = DamageCause.Fall;
            Delivery.InterruptDelivery(w, id, credit);
            PickBreaks(w, id);
            Damage.Down(w, id, credit);
            a.CarryMeat = 0;
            w.Demo.Biomass.WasAlive[id] = 0;   // no pile at the rim: it is gone
            w.MeatDropped[id] = 1;
            Jump.ClearJump(a);
            a.JumpBuffer = 0;
            Knock.Clear(a);
            s.Over[id] = 0;
            s.ToldTick[id] = World.NeverTick;
            s.FellTick[id] = w.Tick;
            s.Near[id] = 0;
            double wait = a.RespawnIn;
            if (leap && credit == -1 && Beside(w, id, 0, out _, out _, out int steps))
            {
                s.Near[id] = 1;
                wait = Math.Max(wait, steps / w.Config.Class(a.Cls).MoveSpeed);   // never sooner than on foot
            }
            a.RespawnIn = wait + EdgeTicks(w, Cfg(w).Edge.FallSeconds) / (double)w.Config.SimHz;
            World.PushEvent(w, SimEventType.Death, id, credit, w.X[id], w.Z[id], had, null, DamageCause.Fall, 0, dirX, dirZ, 0, 2, 0, 0);
        }

        /// <summary>
        /// The map has two spawn points and both are bases, so the one nearest to a leap is made here: the first ground on foot from where he stood that has no open
        /// sky within Inland cells, off the hill and its ring, and (taken = 1) with nobody on it. steps = how many cells the way there has.
        /// </summary>
        static bool Beside(World w, int id, int taken, out double x, out double z, out int steps)
        {
            MapDef m = w.Map;
            int n = m.Width * m.Height, head = 0, tail = 0;
            if (_nearQueue.Length < n) { _nearQueue = new int[n]; _nearSteps = new int[n]; }
            Array.Clear(_nearSteps, 0, n);
            x = z = 0;
            steps = 0;
            EdgeDemoState s = w.Demo.Edge;
            int sx = JsMath.FloorToInt(s.RimX[id]), sz = JsMath.FloorToInt(s.RimZ[id]);
            if (!MapGrid.InBounds(m, sx, sz)) return false;
            int from = MapGrid.CellIndex(m, sx, sz);
            _nearQueue[tail++] = from;
            _nearSteps[from] = 1;
            while (head < tail)
            {
                int c = _nearQueue[head++], cx = c % m.Width, cz = c / m.Width;
                if (Holds(w, id, cx, cz, taken != 0))
                {
                    x = cx + 0.5;
                    z = cz + 0.5;
                    steps = _nearSteps[c];   // one more than the cells between: the way out of the first one counts
                    return true;
                }
                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + (k == 0 ? 1 : k == 1 ? -1 : 0), nz = cz + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (!MapGrid.IsWalkable(m, nx, nz)) continue;
                    int d = MapGrid.CellIndex(m, nx, nz);
                    if (_nearSteps[d] != 0) continue;
                    _nearSteps[d] = _nearSteps[c] + 1;
                    _nearQueue[tail++] = d;
                }
            }
            return false;
        }

        static bool Holds(World w, int id, int cx, int cz, bool taken)
        {
            MapDef m = w.Map;
            double x = cx + 0.5, z = cz + 0.5, hx = x - m.Hill.X, hz = z - m.Hill.Z, off = w.Config.Hill.Radius + 1;
            if (hx * hx + hz * hz < off * off) return false;
            for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++) if (!MapGrid.IsWalkable(m, cx + dx, cz + dz)) return false;
            int r = Cfg(w).Edge.Inland;
            for (int dz = -r; dz <= r; dz++) for (int dx = -r; dx <= r; dx++) if (OpenSky(w, x + dx, z + dz)) return false;
            if (!taken) return true;
            for (int i = 0; i < w.ActorCount; i++)
            {
                if (i == id || !w.Actors[i].Alive) continue;
                double ax = w.X[i] - x, az = w.Z[i] - z;
                if (ax * ax + az * az < 1) return false;
            }
            return true;
        }

        /// <summary>Respawn.RespawnSystem, after his place in the base is chosen: who leapt with no enemy at him stands beside the spot instead.</summary>
        internal static void EdgeSpawn(World w, int id, ref double x, ref double z)
        {
            if (!EdgeOn(w)) return;
            if (w.Demo.Edge.Near[id] != 0 && Beside(w, id, 1, out double nx, out double nz, out _)) { x = nx; z = nz; }
            w.Demo.Edge.Forget(id);
        }

        /// <summary>SwitchClass, a class picked on the knocked-out board brings him back at once: not out of the air, and not beside the spot he leapt from before
        /// the time is up, or a leap would be a fresh body on the spot.</summary>
        static double WaitsAnyway(World w, int id)
        {
            if (!EdgeOn(w) || w.Demo.Edge.FellTick[id] == World.NeverTick) return 0;
            if (w.Demo.Edge.Near[id] != 0) return w.Actors[id].RespawnIn;
            int left = EdgeTicks(w, Cfg(w).Edge.FallSeconds) - (w.Tick - w.Demo.Edge.FellTick[id]);
            return left > 0 ? left / (double)w.Config.SimHz : 0;
        }
    }
}
