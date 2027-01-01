// Demo tools, lane 2 (carry limit, carry slowdown, throw). Lane 2 owns this whole file and edits no other file in Sim.
// What each method is for and when it runs: docs/demo/HOOKS.md.
using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Config
{
    /// <summary>Lane 2's knobs (DemoConfig.Biomass). An array needs its own line in Clone.</summary>
    public sealed class BiomassDemoConfig
    {
        /// <summary>Walk speed is divided by 1 + this x units carried. There is no minimum speed.</summary>
        public double SlowPerUnit = 0.08;
        /// <summary>The same for the Farmer, who carries best.</summary>
        public double FarmerSlowPerUnit = 0.05;
        /// <summary>Units a tap throws (fewer when the thrower holds fewer). Holding throws everything.</summary>
        public int TapUnits = 5;
        /// <summary>How far one unit flies, u; divided by 1 + RangeDropPerUnit x units, and never under ThrowMinRange.</summary>
        public double ThrowRange = 8;
        public double RangeDropPerUnit = 0.02;
        public double ThrowMinRange = 2.5;
        /// <summary>Flight speed, u per second, and the shortest flight in ticks.</summary>
        public double FlightSpeed = 14;
        public int FlightMinTicks = 9;
        /// <summary>A pile is picked up by a fighter whose edge is this close to its middle, u.</summary>
        public double PickupRange = 0.8;
        /// <summary>Ticks after landing before anybody can pick a pile up, and after a throw before the thrower can.</summary>
        public int SettleTicks = 6;
        public int OwnerWaitTicks = 45;
        /// <summary>And the thrower must have moved this far from where he threw, u: a pile that fell at his feet (a throw at a cliff
        /// or a wall is short) does not jump back into the hands that threw it.</summary>
        public double OwnerStepAway = 0.5;
        /// <summary>Piles that come to rest closer than this become one, u.</summary>
        public double MergeRange = 1;

        public BiomassDemoConfig Clone() => (BiomassDemoConfig)MemberwiseClone();
    }
}

namespace CriticalMass.Sim.Core
{
    /// <summary>Lane 2's sim state (World.Demo.Biomass): public fields only, arrays sized in Init. After adding a field, regenerate
    /// Net/StateHash.Generated.cs (docs/demo/HOOKS.md).</summary>
    public sealed class BiomassDemoState
    {
        /// <summary>Piles on the ground and in the air. Past this many, new biomass joins the nearest pile.</summary>
        public const int PileCapacity = 48;

        /// <summary>Units in the pile; 0 = a free slot.</summary>
        public int[] PileUnits = new int[PileCapacity];
        /// <summary>Where it lies, or will land.</summary>
        public double[] PileX = new double[PileCapacity];
        public double[] PileZ = new double[PileCapacity];
        /// <summary>Where it was thrown from (the resting place itself for a dropped load).</summary>
        public double[] PileFromX = new double[PileCapacity];
        public double[] PileFromZ = new double[PileCapacity];
        /// <summary>World.Tick it left the hands and World.Tick it lands. In the air while Tick is under PileLandTick.</summary>
        public int[] PileThrownTick = new int[PileCapacity];
        public int[] PileLandTick = new int[PileCapacity];
        /// <summary>The thrower, or -1 for a dropped load, and the tick from which the thrower may pick it up again.</summary>
        public int[] PileOwner = new int[PileCapacity];
        public int[] PileOwnerTick = new int[PileCapacity];
        /// <summary>1 = the fighter stood at the end of the last tick.</summary>
        public byte[] WasAlive = Array.Empty<byte>();
        /// <summary>Throws made this match.</summary>
        public int Throws;

        public void Init(World w) => WasAlive = new byte[w.X.Length];   // the capacity: the fighter count is only set by InitWorld

        public void Reset(World w)
        {
            for (int k = 0; k < PileCapacity; k++) Free(k);
            for (int i = 0; i < WasAlive.Length; i++) WasAlive[i] = (byte)(i < w.ActorCount && w.Actors[i].Alive ? 1 : 0);
            Throws = 0;
        }

        internal void Free(int k)
        {
            PileUnits[k] = 0;
            PileX[k] = PileZ[k] = PileFromX[k] = PileFromZ[k] = 0;
            PileThrownTick[k] = PileLandTick[k] = PileOwnerTick[k] = 0;
            PileOwner[k] = -1;
        }
    }

    public static partial class DemoHooks
    {
        /// <summary>The most the panel can put on one fighter. Gathering and picking up have no limit.</summary>
        public const int PanelMaxLoad = 100000;

        // ================================================================== read by the view

        /// <summary>Everything fighter id carries, in units.</summary>
        public static int CarryLoad(World w, int id) => w.Actors[id].CarryAmount + w.Actors[id].CarryMeat;

        /// <summary>The walk speed multiplier for fighter id's load: 1 with empty hands, always smaller for one unit more.</summary>
        public static double CarrySpeed(World w, int id) => CarrySpeedAt(w, w.Actors[id].Cls, CarryLoad(w, id));

        /// <summary>The same for any class and load.</summary>
        public static double CarrySpeedAt(World w, ClassId cls, int units)
        {
            if (w.Demo == null || units <= 0) return 1.0;
            BiomassDemoConfig b = Cfg(w).Biomass;
            return 1.0 / (1.0 + (cls == ClassId.Farmer ? b.FarmerSlowPerUnit : b.SlowPerUnit) * units);
        }

        /// <summary>Decimal places a percentage needs so that one unit more always changes the number on screen.</summary>
        public static int CarrySpeedDecimals(World w, ClassId cls, int units)
        {
            double step = 100 * (CarrySpeedAt(w, cls, units) - CarrySpeedAt(w, cls, units + 1));
            int d = 0;
            while (d < 6 && step < 1) { step *= 10; d++; }
            return d;
        }

        /// <summary>Units a throw would let go of now: amount 0 or less = all. 0 = nothing to throw, or down.</summary>
        public static int ThrowUnits(World w, int id, int amount)
        {
            Actor a = w.Actors[id];
            if (w.Demo == null || !a.Alive || a.StandUp > 0 || a.Carry != CarryKind.Biomass || a.CarryAmount <= 0) return 0;
            return amount <= 0 || amount > a.CarryAmount ? a.CarryAmount : amount;
        }

        /// <summary>A throw goes into the egg when its line passes this near to the egg's middle, u: about 6 degrees at full range.</summary>
        public const double EggAimSlack = 0.75;

        /// <summary>There is an egg that still takes what it is given.</summary>
        static bool EggTakes(World w) => w.Demo != null && !w.Match.Hatched && w.Kaiju.State == KaijuState.Egg;

        /// <summary>Fighter id stands at the egg with something he may feed it: holding the button feeds it, and does nothing else.</summary>
        public static bool FeedsHere(World w, int id)
        {
            Actor a = w.Actors[id];
            if (!EggTakes(w) || !a.Alive || a.StandUp > 0 || a.CarryAmount <= 0 || !Roles.MayDeliver(w, a, a.Carry)) return false;
            double dx = w.X[id] - w.Map.Shrine.X, dz = w.Z[id] - w.Map.Shrine.Z, r = w.Config.KaijuFeed.ShrineInteractRange;
            return dx * dx + dz * dz <= r * r;
        }

        static double ThrowReach(World w, int units)
        {
            BiomassDemoConfig b = Cfg(w).Biomass;
            double range = b.ThrowRange / (1 + b.RangeDropPerUnit * units);
            return range < b.ThrowMinRange ? b.ThrowMinRange : range;
        }

        /// <summary>Would units thrown by fighter id toward (x, z) go into the egg? He stands beside it, as near as for feeding by hand: then always, wherever he points.
        /// From further away: it is in reach, and he points at it, or past it with the line of the throw on it. A throw that is meant to fall short of it is not for the egg.</summary>
        public static bool ThrowFeeds(World w, int id, int units, double x, double z)
        {
            if (!EggTakes(w) || !Roles.MayFeed(w, w.Actors[id].Cls)) return false;
            ShrineDef egg = w.Map.Shrine;
            double ex = egg.X - w.X[id], ez = egg.Z - w.Z[id], far = Math.Sqrt(ex * ex + ez * ez);
            if (far <= w.Config.KaijuFeed.ShrineInteractRange) return true;
            if (far > ThrowReach(w, units) + egg.SolidR) return false;
            double dx = x - w.X[id], dz = z - w.Z[id], d = Math.Sqrt(dx * dx + dz * dz);
            if (!double.IsFinite(d) || d < 1e-6)
            {
                dx = JsMath.Cos(w.Actors[id].Facing);
                dz = JsMath.Sin(w.Actors[id].Facing);
            }
            else
            {
                if ((x - egg.X) * (x - egg.X) + (z - egg.Z) * (z - egg.Z) <= egg.SolidR * egg.SolidR) return true;
                if (d < far - egg.SolidR) return false;
                dx /= d;
                dz /= d;
            }
            return ex * dx + ez * dz > 0 && Math.Abs(ex * dz - ez * dx) <= EggAimSlack;
        }

        /// <summary>Pile k was thrown into the egg. No other pile can lie there: nobody can stand in it.</summary>
        static bool ForTheEgg(World w, int k) => w.Demo.Biomass.PileX[k] == w.Map.Shrine.X && w.Demo.Biomass.PileZ[k] == w.Map.Shrine.Z;

        /// <summary>What fighter id threw and nobody has picked up yet.</summary>
        public enum LooseLoad { None, OnTheGround, MissedTheEgg }

        /// <summary>It is news for this long after it landed, s.</summary>
        public const int LooseSeconds = 12;

        /// <summary>Does something fighter id threw lie on the ground, and did he throw it toward the egg?</summary>
        public static LooseLoad Loose(World w, int id)
        {
            if (!EggTakes(w)) return LooseLoad.None;
            BiomassDemoState s = w.Demo.Biomass;
            int last = -1;
            for (int k = 0; k < BiomassDemoState.PileCapacity; k++)
                if (s.PileUnits[k] > 0 && s.PileOwner[k] == id && !ForTheEgg(w, k) && w.Tick - s.PileLandTick[k] < LooseSeconds * w.Config.SimHz
                    && (last < 0 || s.PileLandTick[k] > s.PileLandTick[last])) last = k;
            if (last < 0) return LooseLoad.None;
            double ex = w.Map.Shrine.X - s.PileFromX[last], ez = w.Map.Shrine.Z - s.PileFromZ[last], far = Math.Sqrt(ex * ex + ez * ez);
            double dx = s.PileX[last] - s.PileFromX[last], dz = s.PileZ[last] - s.PileFromZ[last], d = Math.Sqrt(dx * dx + dz * dz);
            bool toward = far <= Cfg(w).Biomass.ThrowRange * 1.5 && ex * dx + ez * dz > 0.7 * far * d;
            return toward ? LooseLoad.MissedTheEgg : LooseLoad.OnTheGround;
        }

        /// <summary>
        /// Where units thrown by fighter id toward (x, z) land. A point with no number = straight ahead, at full range. A throw at the egg
        /// lands in it (ThrowFeeds). Any other spot is ground somebody can stand on: a throw over the edge is pulled back to the last
        /// ground on its line. The view draws its arc to this very point.
        /// </summary>
        public static void ThrowLanding(World w, int id, int units, double x, double z, out double lx, out double lz)
        {
            if (ThrowFeeds(w, id, units, x, z))
            {
                lx = w.Map.Shrine.X;
                lz = w.Map.Shrine.Z;
                return;
            }
            BiomassDemoConfig b = Cfg(w).Biomass;
            double ox = w.X[id], oz = w.Z[id], range = ThrowReach(w, units);
            double dx = x - ox, dz = z - oz, d = Math.Sqrt(dx * dx + dz * dz);
            if (!double.IsFinite(d) || d < 1e-6)
            {
                dx = JsMath.Cos(w.Actors[id].Facing);
                dz = JsMath.Sin(w.Actors[id].Facing);
                d = range;
            }
            else
            {
                dx /= d;
                dz /= d;
                if (d > range) d = range;
                if (d < b.ThrowMinRange) d = b.ThrowMinRange;
            }
            for (; d > 0; d -= 0.25)
            {
                lx = ox + dx * d;
                lz = oz + dz * d;
                if (Terraform.WalkableAt(w.Map, lx, lz)) return;
            }
            NearestGround(w, ox, oz, out lx, out lz);
        }

        /// <summary>Where pile k is now, and how far through its flight (1 = on the ground).</summary>
        public static double PileAt(World w, int k, double tick, out double x, out double z)
        {
            BiomassDemoState s = w.Demo.Biomass;
            double len = s.PileLandTick[k] - s.PileThrownTick[k];
            double p = len > 0 ? (tick - s.PileThrownTick[k]) / len : 1;
            p = p < 0 ? 0 : p > 1 ? 1 : p;
            x = s.PileFromX[k] + (s.PileX[k] - s.PileFromX[k]) * p;
            z = s.PileFromZ[k] + (s.PileZ[k] - s.PileFromZ[k]) * p;
            return p;
        }

        // ================================================================== hooks

        static void BiomassRules(GameConfig cfg) { }

        static void BiomassApply(World w, DemoCommand c)
        {
            if (c.Actor < 0 || c.Actor >= w.ActorCount || !w.Actors[c.Actor].Alive) return;
            Actor a = w.Actors[c.Actor];
            switch (c.Kind)
            {
                case DemoCommandKind.SetBiomass: SetLoad(a, CarryKind.Biomass, c.Amount); return;
                case DemoCommandKind.AddBiomass:
                    // Taking away works on whatever is held; adding makes the load biomass, as setting does.
                    bool other = a.CarryAmount > 0 && a.Carry != CarryKind.Biomass;
                    if (other && c.Amount <= 0) SetLoad(a, a.Carry, (long)a.CarryAmount + c.Amount);
                    else SetLoad(a, CarryKind.Biomass, (other ? 0L : a.CarryAmount) + c.Amount);
                    return;
                case DemoCommandKind.ThrowBiomass: if (c.Amount >= 0) Throw(w, c.Actor, c.Amount, c.X, c.Z); return;
            }
        }

        /// <summary>The panel's limit never takes away what was gathered: a load already past it can only stay or shrink.</summary>
        static void SetLoad(Actor a, CarryKind kind, long units)
        {
            long max = Math.Max(PanelMaxLoad, a.CarryAmount);
            a.CarryAmount = (int)(units < 0 ? 0 : units > max ? max : units);
            a.Carry = a.CarryAmount > 0 ? kind : CarryKind.None;
        }

        static void BiomassStep(World w, double dt) { }

        static void BiomassEndStep(World w)
        {
            BiomassDemoState s = w.Demo.Biomass;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                ShortenDash(w, i);
                if (a.Alive)
                {
                    // One load, one number: meat picked up this tick joins the biomass in the arms.
                    if (a.CarryMeat > 0 && (a.CarryAmount <= 0 || a.Carry == CarryKind.Biomass))
                    {
                        a.Carry = CarryKind.Biomass;
                        a.CarryAmount += a.CarryMeat;
                        a.CarryMeat = 0;
                    }
                    else if (a.CarryMeat > 0)   // corruption gathered on the same tick: the two never share the arms
                    {
                        Drop(w, i, a.CarryMeat);
                        a.CarryMeat = 0;
                    }
                    // After the hatch nobody can hand biomass in, so a bot puts it down instead of dragging it about.
                    if (w.Match.Hatched && !a.IsHuman && a.Carry == CarryKind.Biomass && a.CarryAmount > 0)
                    {
                        Drop(w, i, a.CarryAmount);
                        SetLoad(a, CarryKind.None, 0);
                    }
                }
                else
                {
                    int lost = 0;
                    if (s.WasAlive[i] != 0 && a.LostCargo.Kind == CarryKind.Biomass) lost = a.LostCargo.Amount;   // Damage.cs moved it there this tick
                    if (a.Carry == CarryKind.Biomass && a.CarryAmount > 0)   // taken off the field some other way, load still in the arms
                    {
                        lost += a.CarryAmount;
                        SetLoad(a, CarryKind.None, 0);
                    }
                    lost += a.CarryMeat;
                    a.CarryMeat = 0;
                    if (lost > 0) Drop(w, i, lost);
                }
                s.WasAlive[i] = (byte)(a.Alive ? 1 : 0);
            }
            for (int k = 0; k < BiomassDemoState.PileCapacity; k++)
                if (s.PileUnits[k] > 0) StepPile(w, s, k);
        }

        /// <summary>A dodge covers a fixed distance, so a heavy carrier could dash out of the slowdown. On the tick a dash starts, its
        /// path is drawn in by the same speed multiplier, and so is the speed it ends with. The dash still stops at anything not clear.</summary>
        static void ShortenDash(World w, int id)
        {
            DodgeState d = w.Dodges;
            if (d == null || id >= d.Start.Length || d.Start[id] < 0) return;
            int at = w.Tick - d.Start[id];
            if (at != 0 && at != d.Len[id] - 1) return;
            double k = CarrySpeed(w, id);
            if (k >= 1) return;
            if (at != 0)
            {
                w.Vx[id] = JsMath.F32(w.Vx[id] * k);
                w.Vz[id] = JsMath.F32(w.Vz[id] * k);
                return;
            }
            int b = id * d.Stride;
            double x = d.PathX[b], z = d.PathZ[b];
            for (int i = 1; i <= d.Len[id]; i++)
            {
                double nx = JsMath.F32(x + (d.PathX[b + i] - x) * k), nz = JsMath.F32(z + (d.PathZ[b + i] - z) * k);
                if (i == 1)
                {
                    // The first step is already taken: step back along it, unless something else has moved the fighter since.
                    if (w.X[id] != d.PathX[b + 1] || w.Z[id] != d.PathZ[b + 1] || !Collide.FootprintClear(w, id, nx, nz)) return;
                    w.X[id] = nx;
                    w.Z[id] = nz;
                }
                d.PathX[b + i] = nx;
                d.PathZ[b + i] = nz;
            }
        }

        static double BiomassSpeedScale(World w, int id) => CarrySpeed(w, id);

        /// <summary>No limit for the player. Bots keep their class limit, so none of them turns into a snail. Corruption keeps its limit
        /// for everyone: it is not biomass, and it cannot be thrown.</summary>
        static double BiomassCarryCap(World w, int id, double cap)
        {
            Actor a = w.Actors[id];
            return a.IsHuman && (a.CarryAmount <= 0 || a.Carry != CarryKind.Corruption) ? int.MaxValue : cap;
        }

        /// <summary>Meat joins the one load at the end of the tick, so a bot may only take what its class limit still has room for.</summary>
        static int BiomassMeatCap(World w, int id, int cap)
        {
            Actor a = w.Actors[id];
            if (a.IsHuman) return int.MaxValue - a.CarryAmount;
            int room = (int)w.Config.Class(a.Cls).CarryCapacity - a.CarryAmount;
            return room < 0 ? 0 : room < cap ? room : cap;
        }

        /// <summary>A biomass bush never runs out in a sandbox match.</summary>
        static int BiomassNodeCost(World w, int id, ResourceNode node) => node.Kind == NodeKind.Biomass ? 0 : 1;

        // ================================================================== piles

        static void Throw(World w, int id, int amount, double x, double z)
        {
            int units = ThrowUnits(w, id, amount);
            if (units <= 0) return;
            BiomassDemoState s = w.Demo.Biomass;
            BiomassDemoConfig b = Cfg(w).Biomass;
            ThrowLanding(w, id, units, x, z, out double lx, out double lz);
            Actor a = w.Actors[id];
            SetLoad(a, CarryKind.Biomass, (long)a.CarryAmount - units);
            a.GatherProgress = 0;
            Delivery.CancelDelivery(a);
            s.Throws++;
            int k = FreePile(s);
            if (k < 0 && lx == w.Map.Shrine.X && lz == w.Map.Shrine.Z) { SimResources.ApplyDelivery(w, a.Team, CarryKind.Biomass, units, id); return; }
            if (k < 0) { AddToNearest(s, lx, lz, units); return; }
            double dx = lx - w.X[id], dz = lz - w.Z[id];
            int flight = Math.Max(Durations.T30(w.Config, b.FlightMinTicks), (int)Math.Ceiling(Math.Sqrt(dx * dx + dz * dz) / b.FlightSpeed * w.Config.SimHz));
            s.PileUnits[k] = units;
            s.PileFromX[k] = w.X[id];
            s.PileFromZ[k] = w.Z[id];
            s.PileX[k] = lx;
            s.PileZ[k] = lz;
            s.PileThrownTick[k] = w.Tick;
            s.PileLandTick[k] = w.Tick + flight;
            s.PileOwner[k] = id;
            s.PileOwnerTick[k] = w.Tick + Durations.T30(w.Config, b.OwnerWaitTicks);
        }

        /// <summary>Lane 1 (bench, class pick while knocked out): fighter id is about to leave the field or stand up again, so his
        /// biomass falls now. The end of the tick would miss it: by then he may already be standing with empty hands.</summary>
        internal static void LeaveLoad(World w, int id)
        {
            BiomassDemoState s = w.Demo.Biomass;
            Actor a = w.Actors[id];
            int units = a.CarryMeat + (a.Carry == CarryKind.Biomass ? a.CarryAmount : 0);
            if (!a.Alive && s.WasAlive[id] != 0 && a.LostCargo.Kind == CarryKind.Biomass) units += a.LostCargo.Amount;   // knocked out this very tick
            s.WasAlive[id] = 0;
            a.CarryMeat = 0;
            if (a.Carry == CarryKind.Biomass) SetLoad(a, CarryKind.None, 0);
            if (units > 0) Drop(w, id, units);
        }

        /// <summary>A load falls where fighter id is, or on the nearest ground when that is a hole.</summary>
        static void Drop(World w, int id, int units)
        {
            BiomassDemoState s = w.Demo.Biomass;
            NearestGround(w, w.X[id], w.Z[id], out double x, out double z);
            int k = FreePile(s);
            if (k < 0) { AddToNearest(s, x, z, units); return; }
            s.PileUnits[k] = units;
            s.PileX[k] = s.PileFromX[k] = x;
            s.PileZ[k] = s.PileFromZ[k] = z;
            s.PileThrownTick[k] = s.PileLandTick[k] = w.Tick;
            s.PileOwner[k] = -1;
            s.PileOwnerTick[k] = 0;
        }

        static int FreePile(BiomassDemoState s)
        {
            for (int k = 0; k < BiomassDemoState.PileCapacity; k++) if (s.PileUnits[k] <= 0) return k;
            return -1;
        }

        /// <summary>Every slot is taken: the units join the nearest pile (lowest slot on a tie), never nothing.</summary>
        static void AddToNearest(BiomassDemoState s, double x, double z, int units)
        {
            int best = 0;
            double bestD2 = double.PositiveInfinity;
            for (int k = 0; k < BiomassDemoState.PileCapacity; k++)
            {
                double dx = s.PileX[k] - x, dz = s.PileZ[k] - z, d2 = dx * dx + dz * dz;
                if (d2 >= bestD2) continue;
                bestD2 = d2;
                best = k;
            }
            s.PileUnits[best] += units;
        }

        static void StepPile(World w, BiomassDemoState s, int k)
        {
            BiomassDemoConfig b = Cfg(w).Biomass;
            bool air = w.Tick < s.PileLandTick[k];
            if (ForTheEgg(w, k))
            {
                if (air) return;   // nobody catches what is meant for the egg
                if (EggTakes(w) && s.PileOwner[k] >= 0)
                {
                    SimResources.ApplyDelivery(w, w.Actors[s.PileOwner[k]].Team, CarryKind.Biomass, s.PileUnits[k], s.PileOwner[k]);
                    s.Free(k);
                    return;
                }
                // it hatched while the load was in the air: on the ground beside it, like any other pile
            }
            if (!air)
            {
                // Ground dug, cratered or built on under it: it moves to the nearest place somebody can stand.
                if (!Terraform.WalkableAt(w.Map, s.PileX[k], s.PileZ[k]))
                {
                    NearestGround(w, s.PileX[k], s.PileZ[k], out double gx, out double gz);
                    s.PileX[k] = gx;
                    s.PileZ[k] = gz;
                }
                for (int j = 0; j < BiomassDemoState.PileCapacity; j++)
                {
                    if (j == k || s.PileUnits[j] <= 0 || w.Tick < s.PileLandTick[j]) continue;
                    double dx = s.PileX[j] - s.PileX[k], dz = s.PileZ[j] - s.PileZ[k];
                    if (dx * dx + dz * dz > b.MergeRange * b.MergeRange) continue;
                    // The one that landed last joins the one already there, and keeps its thrower off it a little longer.
                    int from = s.PileLandTick[j] > s.PileLandTick[k] ? j : k, to = from == k ? j : k;
                    s.PileUnits[to] += s.PileUnits[from];
                    if (s.PileOwnerTick[from] > s.PileOwnerTick[to])
                    {
                        s.PileOwner[to] = s.PileOwner[from];
                        s.PileOwnerTick[to] = s.PileOwnerTick[from];
                        s.PileFromX[to] = s.PileFromX[from];
                        s.PileFromZ[to] = s.PileFromZ[from];
                    }
                    s.Free(from);
                    if (from == k) return;
                }
                if (w.Tick < s.PileLandTick[k] + Durations.T30(w.Config, b.SettleTicks)) return;
            }
            HoldOffThrower(w, s, k, b);
            PickUp(w, s, k, air);
        }

        /// <summary>The thrower's wait goes on for as long as he stands where he threw.</summary>
        static void HoldOffThrower(World w, BiomassDemoState s, int k, BiomassDemoConfig b)
        {
            int o = s.PileOwner[k];
            if (o < 0 || w.Tick < s.PileOwnerTick[k] || !w.Actors[o].Alive) return;
            double dx = w.X[o] - s.PileFromX[k], dz = w.Z[o] - s.PileFromZ[k];
            if (dx * dx + dz * dz < b.OwnerStepAway * b.OwnerStepAway) s.PileOwnerTick[k] = w.Tick + 1;
        }

        /// <summary>Walking over a pile picks it up: the nearest fighter who may, one a tick, takes all he has room for. In the air
        /// only the thrower's team can catch it.</summary>
        static void PickUp(World w, BiomassDemoState s, int k, bool air)
        {
            PileAt(w, k, w.Tick, out double x, out double z);
            int owner = s.PileOwner[k], best = -1, bestTake = 0;
            double bestD2 = double.PositiveInfinity;
            for (int i = 0; i < w.ActorCount; i++)
            {
                Actor a = w.Actors[i];
                if (!a.Alive || a.StandUp > 0 || (a.CarryAmount > 0 && a.Carry != CarryKind.Biomass)) continue;
                if (i == owner && (air || w.Tick < s.PileOwnerTick[k])) continue;
                if (air && (owner < 0 || w.Actors[owner].Team != a.Team)) continue;
                if (!a.IsHuman && (BotsFrozen(w) || w.Match.Hatched || !Roles.MayFeed(w, a.Cls))) continue;
                double reach = Cfg(w).Biomass.PickupRange + Collide.ActorRadius(w, i), dx = w.X[i] - x, dz = w.Z[i] - z, d2 = dx * dx + dz * dz;
                if (d2 > reach * reach || d2 >= bestD2) continue;
                double room = BiomassCarryCap(w, i, w.Config.Class(a.Cls).CarryCapacity) - a.CarryAmount;
                if (room < 1) continue;
                best = i;
                bestD2 = d2;
                bestTake = room < s.PileUnits[k] ? (int)room : s.PileUnits[k];
            }
            if (best < 0) return;
            Actor t = w.Actors[best];
            t.Carry = CarryKind.Biomass;
            t.CarryAmount += bestTake;
            s.PileUnits[k] -= bestTake;
            if (s.PileUnits[k] <= 0) s.Free(k);
        }

        /// <summary>The point itself when somebody can stand there, else the middle of the nearest such cell (nearest first, then by row
        /// and column).</summary>
        static void NearestGround(World w, double x, double z, out double gx, out double gz)
        {
            MapDef map = w.Map;
            gx = x;
            gz = z;
            if (Terraform.WalkableAt(map, x, z)) return;
            int cx = JsMath.FloorToInt(x), cz = JsMath.FloorToInt(z), far = map.Width + map.Height + Math.Abs(cx) + Math.Abs(cz);
            double best = double.PositiveInfinity;
            for (int r = 1; r <= far && (r - 1.0) * (r - 1.0) <= best; r++)
                for (int j = cz - r; j <= cz + r; j++)
                    for (int i = cx - r; i <= cx + r; i += j == cz - r || j == cz + r ? 1 : 2 * r)
                    {
                        if (!Terraform.WalkableAt(map, i + 0.5, j + 0.5)) continue;
                        double dx = i + 0.5 - x, dz = j + 0.5 - z, d2 = dx * dx + dz * dz;
                        if (d2 >= best) continue;
                        best = d2;
                        gx = i + 0.5;
                        gz = j + 0.5;
                    }
        }
    }
}
