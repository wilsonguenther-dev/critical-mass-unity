using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Sim.Core
{
    /// <summary>Port of src/sim/combat.ts (09e0904): timers, spawn protection, melee cleave (CM-06).</summary>
    public static class Combat
    {
        /// <summary>Timers that land within this of 0 snap to 0, so a 0.7 s cooldown at 30 Hz is exactly 21 steps despite float drift.</summary>
        public const double TimerEps = 1e-6;

        /// <summary>Module-scope scratch of QueryCircle candidates (browser Int32Array(ACTOR_CAPACITY)).</summary>
        private static int[] Candidates = new int[0];

        /// <summary>v - dt, floored at 0 (and snapped to 0 within TimerEps).</summary>
        public static double TickDown(double v, double dt)
        {
            double r = v - dt;
            return r > TimerEps ? r : 0;
        }

        public static void CombatSystem(World w, double dt)
        {
            GameConfig cfg = w.Config;
            int n = w.ActorCount;
            PadDef[] pads = w.Map.Pads;
            double maxTargetRadius = Math.Max(
                cfg.Class(ClassId.Warrior).Radius,
                Math.Max(cfg.Class(ClassId.Farmer).Radius, cfg.Class(ClassId.Miner).Radius));
            int capacity = World.ActorCapacity(cfg);
            if (Candidates.Length < capacity) Candidates = new int[capacity];
            int[] candidates = Candidates;

            for (int i = 0; i < n; i++)
            {
                Actor a = w.Actors[i];
                a.AttackCd = TickDown(a.AttackCd, dt);
                a.AbilityCd = TickDown(a.AbilityCd, dt);
                a.AbilityActive = TickDown(a.AbilityActive, dt);
                a.SlowTimer = TickDown(a.SlowTimer, dt);
                a.SpawnProtect = TickDown(a.SpawnProtect, dt);
                // Protection cannot be carried out of base: it ends as soon as the actor is beyond pad.r + 1 of its pad centre.
                if (a.SpawnProtect > 0 && a.Alive)
                {
                    PadDef pad = pads[(int)a.Team];
                    double dx = w.X[i] - pad.X;
                    double dz = w.Z[i] - pad.Z;
                    double lim = pad.R + 1;
                    if (dx * dx + dz * dz > lim * lim) a.SpawnProtect = 0;
                }
                a.AnimAction += dt;
            }

            // DG-67 (S4): with FairTrades every swing of this tick is decided first (hits queued in w.Hits, no actor written),
            // then all are applied in queue order, so a lower id never cancels a higher id's swing by killing it first.
            bool fair = Phys.On(w, cfg.Physics.FairTrades);
            bool lane = Phys.On(w, true);
            bool feel = CombatFeel.On(w); // b15 combat feel (Full rules only)
            w.Hits.Count = 0;
            for (int i = 0; i < n; i++)
            {
                Actor a = w.Actors[i];
                // b16 CANCEL (Full rules only): a feint drops the wind-up before its contact tick; a hit-cancel cuts the recovery.
                if (feel) CombatFeel.TakeCancel(w, i);
                // px S1 [1] (Full rules only): the wound-up swing turns toward the current aim (Facing) until a short lock before
                // contact, for every actor (CombatFeelConfig.SwingTrack*). Off: the facing stays locked at the press (DG-69).
                if (feel && a.SwingPending) CombatFeel.TrackSwing(w, i);
                // DG-69: a wound-up swing lands on its contact tick, along the facing locked at the press.
                if (a.SwingPending && w.Tick >= a.SwingTick + a.SwingWindup)
                {
                    a.SwingPending = false;
                    if (a.Alive && a.StandUp <= 0) ResolveSwing(w, i, a.SwingFacing, fair, lane, maxTargetRadius, candidates);
                }
                // b15 combat feel: a press up to BufferSeconds before the swing could start is kept (input buffering).
                bool wants = feel ? CombatFeel.WantsAttack(w, i, w.Inputs[i].Attack) : w.Inputs[i].Attack;
                wants = MovesHooks.WantsAttack(w, i, wants);   // mv-hook: lane 4 (charge hold, heavy release, combo press)
                if (!a.Alive || a.StandUp > 0 || !wants || a.AttackCd > 0 || a.SwingPending) continue;
                if (Dodge.Active(w, i)) continue; // CM b13 J: a dodging actor cannot attack (rule off: never active)
                if (MovesHooks.AttackLocked(w, i)) continue;   // mv-hook: guarding, landing recovery (lane 2), gliding, sliding (lane 3)
                if (lane && a.HitStunTicks > 0) continue; // DG-70: a staggered actor cannot start a swing
                // feat/light-weapons-1: with LightWeapons on, the Demolitions Expert swings her pry bar and the Healer her
                // lantern; off (or Classic) it is DG-22 (CM-38: no regular attack, Travis 2026-11-06) and DG-40 exactly.
                LightWeapon lw = LightWeapons.Of(w, a.Cls);
                // b15 combat feel: the class rows carry every strike (LightWeapons is off under it), so the Demolitions Expert
                // and the Healer swing their own rows.
                if (a.Cls == ClassId.Demolitions && lw == null && !feel) continue;
                // b15: with her TNT ready the attack press is the throw (Demolitions.AttackThrowsNow, before Combat next tick);
                // the pry bar swings only while the TNT cools down (a held press no longer pry-swings the TNT away for good).
                // lane S2: an enemy point-blank inside her pry-bar arc gets the pry bar and the TNT stays ready (Demolitions.PointBlank).
                // class moves T1-1 (lane 4, DemoTntOnDigOnly): a person's Attack is always the pry bar (TNT on F only).
                if (feel && a.Cls == ClassId.Demolitions && MovesHooks.OffenceAttackMayThrow(w, i) && w.Tick >= w.Demolitions.TntReadyTick[i] && !Demolitions.PointBlank(w, i)) continue;
                if (a.Cls == ClassId.Healer)
                {
                    // DG-40 (U-061): the attack press mends a hurt ally FIRST (support first); the lantern swings only when
                    // nobody can be mended, so a Healer among her team heals and a Healer caught alone defends herself.
                    // lane S2: a human Healer whose aim is on an enemy inside her lantern reach swings it (Healer.AimsAtEnemy).
                    // class moves T2-2 (lane 4): a released heavy is the lantern flare, never a mend.
                    if (!(feel && Healer.AimsAtEnemy(w, i)) && !MovesHooks.OffenceHeavyStartingNow(w, i) && Healer.TryMend(w, i))
                    {
                        if (feel) CombatFeel.TookPress(w, i);
                        continue;
                    }
                    if (lw == null && !feel) continue;
                }
                if (feel) CombatFeel.TookPress(w, i);
                ClassConfig cc = cfg.Class(a.Cls);
                double range = lw != null ? lw.Range : cc.AttackRange;
                a.AttackCd = lw != null ? lw.CooldownSeconds : cc.AttackCooldown;
                a.AnimAction = 0;
                a.SpawnProtect = 0; // attacking drops protection
                int windup = lw != null ? w.Dur.LightWindup[(int)a.Cls] : w.Dur.AttackWindup[(int)a.Cls];
                windup = MovesHooks.SwingWindup(w, i, windup);   // mv-hook: LUNGE (lane 2), combo step / heavy (lane 4)
                a.SwingTick = w.Tick;
                a.SwingWindup = windup;
                a.SwingRecovery = lw != null ? w.Dur.LightRecovery[(int)a.Cls] : w.Dur.Recovery[(int)a.Cls];
                a.SwingFacing = a.Facing;
                double fx = JsMath.Cos(a.Facing);
                double fz = JsMath.Sin(a.Facing);
                // DG-16 (view request), DG-69: the swing starts on the press tick: reach point, locked facing, wind-up length.
                // b15 combat feel: the telegraph needs the real hit shape: Radius = reach, Impulse = full arc in degrees.
                double teleArc = cc.AttackArcDeg;
                if (w.Moves != null) MovesHooks.OffenceTelegraph(w, i, ref range, ref teleArc);   // class moves T2-2: a heavy telegraphs its real shape
                if (lane && feel) World.PushEvent(w, SimEventType.AttackStart, i, KindAttack, w.X[i] + fx * range, w.Z[i] + fz * range, a.Facing, null, DamageCause.None, range, fx, fz, teleArc, 0, windup, a.SwingRecovery);
                else if (lane) World.PushEvent(w, SimEventType.AttackStart, i, KindAttack, w.X[i] + fx * range, w.Z[i] + fz * range, a.Facing, null, DamageCause.None, 0, fx, fz, 0, 0, windup, a.SwingRecovery);
                else World.PushEvent(w, SimEventType.AttackStart, i, -1, w.X[i] + fx * range, w.Z[i] + fz * range, a.Facing);
                if (windup > 0) a.SwingPending = true;
                else ResolveSwing(w, i, a.Facing, fair, lane, maxTargetRadius, candidates);
            }
            if (fair) ApplyPendingHits(w);
            // DG-22 (CM-38): mines trigger and due TNT blows on this step's positions, before the meat drop so a blast kill leaves meat.
            Demolitions.DemolitionsBlastSystem(w);
            // CM-35: the last thing combat does: every body killed this step (or since last step's combat) drops its meat once.
            DropCorpseMeat(w);
        }

        /// <summary>Melee kind on AttackStart B (the PR #33 value); abilities use the Kind* codes below.</summary>
        public const int KindAttack = -1;
        public const int KindShield = 1;
        public const int KindRoots = 2;
        public const int KindBarricade = 3;
        public const int KindMine = 4;
        public const int KindBuild = 5;
        public const int KindPulse = 6;
        public const int KindTnt = 7;

        /// <summary>
        /// DG-69 / DG-70 (contract C2): the sim's own answer to "would an attack press held for the NEXT step be accepted", read
        /// between steps: alive, standing, cooldown spent after this step's countdown, no swing still winding up, not staggered
        /// after this step's countdown, a class with an attack or mend. PR #25's InputReadiness mirrors exactly this.
        /// </summary>
        public static bool AttackReady(World w, int id)
        {
            Actor a = w.Actors[id];
            if (!a.Alive || a.StandUp > 0) return false;
            if (a.Cls == ClassId.Demolitions && LightWeapons.Of(w, a.Cls) == null && !CombatFeel.On(w)) return false; // feat/light-weapons-1 (b15: feel rows)
            if (TickDown(a.AttackCd, SimStep.Dt(w.Config)) > 0) return false;
            if (a.SwingPending && w.Tick + 1 < a.SwingTick + a.SwingWindup) return false;
            if (Phys.On(w, true) && a.HitStunTicks > 1) return false;
            return true;
        }

        /// <summary>
        /// One melee swing of actor i along facing, from where it stands now: enemies in reach and arc (queued when fair),
        /// barricades, the Miner's wall break, decorations and the hatched Kaiju. Browser order (CM-06, CM-05, CM-31, CM-08).
        /// </summary>
        private static void ResolveSwing(World w, int i, double facing, bool fair, bool lane, double maxTargetRadius, int[] candidates)
        {
            GameConfig cfg = w.Config;
            Actor a = w.Actors[i];
            ClassConfig cc = cfg.Class(a.Cls);
            // feat/light-weapons-1: a light weapon's own damage, reach and arc (null: the class row, as before).
            LightWeapon lw = LightWeapons.Of(w, a.Cls);
            double baseDmg = lw != null ? lw.Damage : cc.AttackDamage;
            double range = lw != null ? lw.Range : cc.AttackRange;
            double arcDeg = lw != null ? lw.ArcDeg : cc.AttackArcDeg;
            double dmg = baseDmg * Pickups.DamageScale(w, i); // U-066 Might (x 1 without it)
            MovesHooks.SwingShape(w, i, ref range, ref arcDeg, ref dmg);   // mv-hook: lane 4's heavy shape, charge and combo damage
            double ax = w.X[i];
            double az = w.Z[i];
            double fx = JsMath.Cos(facing);
            double fz = JsMath.Sin(facing);
            double cosHalf = JsMath.Cos(arcDeg / 2 * Math.PI / 180);
            double halfRad = arcDeg / 2 * Math.PI / 180;
            bool body = Phys.On(w, cfg.Physics.ArcCoversBody); // DG-100 (S13): the arc reaches the target's body, not just its centre
            int cap = Phys.On(w, true) ? cfg.Physics.CleaveMaxTargets : 0; // OD-10: 0 = no cap
            int hits = 0;
            bool feel = CombatFeel.On(w); // b15 combat feel
            bool walls = Phys.On(w, cfg.Physics.WallsBlockHits); // DG-83: no hits through walls or barricades
            bool report = PlayerSeat.On(w); // lane S2: blocked contacts and structure answers (view-only events)
            int count = SpatialHash.QueryCircle(w.Hash, ax, az, range + maxTargetRadius, candidates);
            for (int k = 0; k < count; k++)
            {
                int j = candidates[k];
                if (j == i) continue;
                Actor t = w.Actors[j];
                if (!t.Alive || t.Team == a.Team) continue;
                // DG-16 passive window: a bot's swing never hurts the human slot yet (lane S2: decided after reach and arc, so a
                // contact inside them can say why; the outcome is the same skip).
                bool passive = !a.IsHuman && t.IsHuman && w.Match.Time < cfg.Bots.PassiveSeconds;
                if (passive && !report) continue;
                double dx = w.X[j] - ax;
                double dz = w.Z[j] - az;
                double reach = range + cfg.Class(t.Cls).Radius;
                double d2 = dx * dx + dz * dz;
                if (d2 > reach * reach) continue;
                if (d2 > 1e-12)
                {
                    double dot = (dx * fx + dz * fz) / Math.Sqrt(d2);
                    if (dot < (body ? WidenedCos(halfRad, cfg.Class(t.Cls).Radius, Math.Sqrt(d2)) : cosHalf) - 1e-9)
                    {
                        // lane S2: a target inside the reach whose dodge carried it out of the arc (it dashed past or through):
                        // DODGED, not a silent miss. px DM: reported by Dodge.SwingDodges below (once per dodged swing).
                        continue;
                    }
                }
                if (passive)
                {
                    World.PushEvent(w, SimEventType.HitBlocked, j, i, w.X[j], w.Z[j], PlayerReasons.BlockedPassive);   // lane S2
                    continue;
                }
                if (walls && !SegmentClear.Clear(w.Map, ax, az, w.X[j], w.Z[j]))
                {
                    if (report) World.PushEvent(w, SimEventType.HitBlocked, j, i, w.X[j], w.Z[j], PlayerReasons.BlockedWall);   // lane S2: a wall between
                    continue;
                }
                if (cap > 0 && hits >= cap) break;
                hits++;
                // b15 combat feel: the per-target multiplier (sunder, Farmer close range, Miner pierce, Builder at home) is read
                // on the queue, before any hit of this tick lands, and the strike applies knock and stagger (CombatFeel).
                double hitDmg = feel ? dmg * CombatFeel.DamageMul(w, i, j, Math.Sqrt(d2)) : dmg;
                if (fair) w.Hits.Add(j, i, hitDmg, ax, az);
                else if (feel)
                {
                    if (w.Moves != null) MovesHooks.OffenceBeforeStrike(w, hitDmg);   // class moves T2-2: charge armour reads the amount
                    double dealt = CombatFeel.ApplyStrike(w, j, hitDmg, i, ax, az);
                    if (w.Moves != null) MovesHooks.OffenceAfterStrike(w, j, i, dealt);   // class moves T2-2: heavy SUNDER, fuse
                }
                else if (Damage.ApplyMelee(w, j, dmg, i, ax, az) > 0) LightWeapons.Shove(w, j, i, ax, az, dmg); // feat/light-weapons-1
            }
            // Structures (CM-05): the same swing chips enemy barricades in its arc; a Miner's pick also breaks breakables.
            int evBefore = w.EventHead; // b15: a swing that only hit a structure (it raised an event) is not a whiff
            int touched = DemoHooks.NearestTouched(w, i, ax, az, fx, fz, range, cosHalf, out int ground);   // demo-hook: -1 and no ground outside a sandbox match
            Barricades.DamageBarricadesInArc(w, i, ax, az, fx, fz, range, cosHalf, feel ? baseDmg * CombatFeel.StructureMul(w, a.Cls) : baseDmg, false, ground, touched);
            if (a.Cls == ClassId.Miner) Abilities.MinerWallBreak(w, i, ax, az, fx, fz, ground, touched);
            // CM-31: the same swing chips knock-down decorations in its arc (any class, bots included).
            Topple.ToppleInArc(w, i, ax, az, fx, fz, range, cosHalf);
            DemoHooks.ChipBlock(w, i, ax, az, fx, fz, range, cosHalf, ground, touched);   // demo-hook: no-op outside a sandbox match

            // CM-08: the same cleave hits the hatched Kaiju within attackRange + kaiju.radius, inside the arc.
            Kaiju kj = w.Kaiju;
            if (kj.State != KaijuState.Egg && kj.KoIn <= 0)
            {
                double dx = kj.X - ax;
                double dz = kj.Z - az;
                double reach = range + cfg.Kaiju.Radius;
                double d2 = dx * dx + dz * dz;
                double kcos = body && d2 > 1e-12 ? WidenedCos(halfRad, cfg.Kaiju.Radius, Math.Sqrt(d2)) : cosHalf;
                if (d2 <= reach * reach && (d2 <= 1e-12 || (dx * fx + dz * fz) / Math.Sqrt(d2) >= kcos - 1e-9)
                    && (!walls || SegmentClear.Clear(w.Map, ax, az, kj.X, kj.Z)))
                {
                    Kaiju.DamageKaiju(w, i, dmg);
                    evBefore = -1; // b15: a Kaiju hit is not a whiff
                }
            }
            bool answered = w.EventHead != evBefore; // b15: a structure (or Kaiju) answered: not a whiff (lane S2: StructureHit counts)
            if (feel) CombatFeel.AfterContact(w, i, hits + (answered ? 1 : 0));
            MovesHooks.AfterContact(w, i, hits + (answered ? 1 : 0));   // mv-hook: lunge done (lane 2), combo / whiff recovery (lane 4)
            // px DM: every enemy that dodged this swing says DODGED once (PERFECT when late); a dodged whiff stays punishable.
            Dodge.SwingDodges(w, i, ax, az, fx, fz, range, halfRad, body, hits + (answered ? 1 : 0), dmg, report);
            // lane S2: a human's swing whose arc and reach held only what no swing can break (rock, the hill ring, own walls,
            // a breakable for a non-Miner) says so once: StructureHit StructureSolid, Value 0. Still a whiff. Bots never raise it.
            if (report && hits == 0 && !answered && PlayerSeat.Human(w, i)) SolidInArc(w, i, ax, az, fx, fz, range, cosHalf);
            // DG-69: the contact tick, even on a whiff.
            if (lane) World.PushEvent(w, SimEventType.AttackContact, i, -1, ax + fx * range, az + fz * range, hits, null, DamageCause.None, 0, fx, fz, 0, 0, 0, 0);
        }

        /// <summary>
        /// Lane S2: the first cell (row-major) whose centre is within range and inside the arc and that no swing of this actor
        /// can damage (Wall, an own-team barricade or wall cell, a breakable when not a Miner) pushes one StructureHit:
        /// A = the attacker, B = StructureSolid, (X, Z) = the cell centre, Value 0, Radius 1.
        /// </summary>
        private static void SolidInArc(World w, int i, double ax, double az, double fx, double fz, double range, double cosHalf)
        {
            Grid.MapDef map = w.Map;
            int x0 = Math.Max(0, JsMath.FloorToInt(ax - range)), x1 = Math.Min(map.Width - 1, JsMath.FloorToInt(ax + range));
            int z0 = Math.Max(0, JsMath.FloorToInt(az - range)), z1 = Math.Min(map.Height - 1, JsMath.FloorToInt(az + range));
            bool miner = w.Actors[i].Cls == ClassId.Miner, ownToo = DemoHooks.BreaksOwnWalls(w, i);   // demo-hook
            for (int cz = z0; cz <= z1; cz++)
            {
                for (int cx = x0; cx <= x1; cx++)
                {
                    byte t = map.Cells[cz * map.Width + cx];
                    bool solid = t == Cell.Wall || (!ownToo && (t == Cell.Barricade || t == Cell.LowWall)) || (!miner && (t == Cell.BreakableIntact || t == Cell.BreakableCracked));
                    if (!solid) continue;
                    double dx = cx + 0.5 - ax, dz = cz + 0.5 - az, d2 = dx * dx + dz * dz;
                    if (d2 > range * range) continue;
                    if (d2 > 1e-12 && (dx * fx + dz * fz) / Math.Sqrt(d2) < cosHalf - 1e-9) continue;
                    World.PushEvent(w, SimEventType.StructureHit, i, PlayerReasons.StructureSolid, cx + 0.5, cz + 0.5, 0, null, DamageCause.Melee, 1);
                    return;
                }
            }
        }

        /// <summary>DG-100 (S13): cosine of the arc half-angle widened by asin(min(1, r / d)) for a target of radius r at distance d.</summary>
        public static double WidenedCos(double halfRad, double r, double d)
        {
            double a = halfRad + JsMath.Asin(Math.Min(1, r / d));
            return a >= Math.PI ? -1 : JsMath.Cos(a);
        }

        /// <summary>DG-67: phase 2, every queued melee hit of the tick in queue order (attacker id, then candidate order).</summary>
        public static void ApplyPendingHits(World w)
        {
            PendingHits h = w.Hits;
            bool feel = CombatFeel.On(w);
            for (int k = 0; k < h.Count; k++)
            {
                if (feel)
                {
                    if (w.Moves != null) MovesHooks.OffenceBeforeStrike(w, h.Amount[k]);   // class moves T2-2: charge armour reads the amount
                    double dealt = CombatFeel.ApplyStrike(w, h.Target[k], h.Amount[k], h.Source[k], h.SrcX[k], h.SrcZ[k]); // b15 combat feel
                    if (w.Moves != null) MovesHooks.OffenceAfterStrike(w, h.Target[k], h.Source[k], dealt);   // class moves T2-2: heavy SUNDER, fuse
                    continue;
                }
                // feat/light-weapons-1: a landed light-weapon hit also shoves (Shove is a no-op for every other swing).
                if (Damage.ApplyMelee(w, h.Target[k], h.Amount[k], h.Source[k], h.SrcX[k], h.SrcZ[k]) > 0)
                    LightWeapons.Shove(w, h.Target[k], h.Source[k], h.SrcX[k], h.SrcZ[k], h.Amount[k]);
            }
            h.Count = 0;
        }

        /// <summary>
        /// CM-35: meat biomass from killed bodies. Every dead actor that has not dropped yet leaves one loose meat orb of
        /// Resources.MeatUnitsPerKill at its corpse (X / Z hold the death position until respawn), lasting
        /// Resources.MeatOrbLifetimeTicks, only while the Kaiju is an egg. MeatDropped makes it once per death whatever killed
        /// the actor; it clears while alive. Allocation-free (a slot of the fixed World.Orbs pool).
        /// </summary>
        public static void DropCorpseMeat(World w)
        {
            int n = w.ActorCount;
            ResourcesConfig res = w.Config.Resources;
            bool egg = w.Kaiju.State == KaijuState.Egg && !w.Match.Hatched;
            byte[] dropped = w.MeatDropped;
            for (int id = 0; id < n; id++)
            {
                Actor a = w.Actors[id];
                if (a.Alive)
                {
                    dropped[id] = 0;
                    continue;
                }
                if (dropped[id] != 0) continue;
                dropped[id] = 1;
                if (!egg || w.Match.Phase == MatchPhase.Ended || res.MeatUnitsPerKill <= 0) continue;
                double ox = w.X[id];
                double oz = w.Z[id];
                double hx = 0;
                double hz = 0;
                bool pop = Phys.On(w, w.Config.Physics.MeatPop);
                if (pop)
                {
                    // DG-100 (S16): a deterministic hop (angle from id and tick) onto walkable ground, so orbs never stack.
                    double dist = w.Config.Physics.MeatPopDistance;
                    double ang = id * 2.39996 + w.Tick;
                    for (int q = 0; q < 4; q++, ang += Math.PI / 2)
                    {
                        double tx = ox + JsMath.Cos(ang) * dist;
                        double tz = oz + JsMath.Sin(ang) * dist;
                        if (!MapGrid.IsWalkable(w.Map, JsMath.FloorToInt(tx), JsMath.FloorToInt(tz))) continue;
                        hx = JsMath.Cos(ang);
                        hz = JsMath.Sin(ang);
                        ox = JsMath.F32(tx);
                        oz = JsMath.F32(tz);
                        break;
                    }
                }
                int slot = World.SpawnLooseOrb(w, ox, oz, (int)res.MeatUnitsPerKill, Durations.T30(w.Config, res.MeatOrbLifetimeTicks), id);
                if (pop) World.PushEvent(w, SimEventType.MeatPop, id, slot, ox, oz, 0, null, DamageCause.None, w.Config.Physics.MeatPopDistance, hx, hz, 0, 0, 0, 0);
            }
        }
    }

    /// <summary>
    /// feat/light-weapons-1 (art lead 2026-11-14, owner approved in principle): light self-defence weapons for the Builder
    /// (MALLET), the Demolitions Expert (PRY BAR) and the Healer (LANTERN). Numbers: DepthConfig.LightWeapons, one block.
    /// A light weapon is the normal melee swing (Combat.CombatSystem / ResolveSwing: wind-up, arc, walls, fair trades, the
    /// usual Hit event, so the view's hit effects and the blood setting apply unchanged) with its own damage, reach, arc,
    /// cooldown and timing, plus a small SHOVE on every landed hit through the DG-70 knock layer (Knock.Push, no stun),
    /// which moves the target even while fighter knockback is off. Healer rules (support first): her press mends first and
    /// swings only when no hurt ally is in mend range; the swing shares her mend cooldown. Off when DepthConfig.Classic is
    /// true or LightWeapons.Enabled is false: then nothing here runs and the world hash is the game before. Deterministic:
    /// plain config reads in id order, no RNG, no allocation; knock velocities go through JsMath.F32 like every other knock.
    /// </summary>
    public static class LightWeapons
    {
        /// <summary>On-screen names of the three light weapons, in ONE place for the owner to rename (HUD, hit recap).</summary>
        public const string BuilderName = "MALLET", DemolitionsName = "PRYBAR", HealerName = "LANTERN";

        /// <summary>Bots: the target body edge allowance on top of a light weapon's reach (the smallest class radius).</summary>
        public const double BotBodyAllowance = 0.4;

        /// <summary>The weapon row of a class in config c, or null for a class without one (rule switches not checked).</summary>
        public static LightWeapon Row(GameConfig c, ClassId cls)
        {
            LightWeaponsConfig L = c.Depth.LightWeapons;
            if (L == null) return null;
            switch (cls)
            {
                case ClassId.Builder: return L.Builder;
                case ClassId.Demolitions: return L.Demolitions;
                case ClassId.Healer: return L.Healer;
                default: return null;
            }
        }

        /// <summary>True when the rule runs in config c (depth lane on and LightWeapons.Enabled).</summary>
        // b15 combat feel supersedes the light weapons: its class rows carry every class's strike.
        public static bool On(GameConfig c) => c.Depth.LightWeapons != null && DepthRules.On(c, c.Depth.LightWeapons.Enabled) && !CombatFeel.On(c);

        public static bool On(World w) => On(w.Config);

        /// <summary>The light weapon class cls swings in world w, or null (rule off, or a class without one).</summary>
        public static LightWeapon Of(World w, ClassId cls) => On(w.Config) ? Row(w.Config, cls) : null;

        /// <summary>
        /// The shove of a landed hit of amount by source on living target, from (srcX, srcZ): Shove u at mass 1 (less the
        /// damage knock already given when fighter knockback is on), through Knock.Effective (mass, a raised shield's front
        /// share) and Knock.Push with no stun. No-op for a source without a light weapon, a dead target or a spent shove.
        /// </summary>
        public static void Shove(World w, int target, int source, double srcX, double srcZ, double amount)
        {
            if (source < 0 || source >= w.ActorCount || target < 0 || target >= w.ActorCount) return;
            Actor s = w.Actors[source];
            LightWeapon lw = Of(w, s.Cls);
            if (lw == null || !(lw.Shove > 0)) return;
            Actor t = w.Actors[target];
            if (!t.Alive) return;
            double dist = lw.Shove;
            if (Phys.On(w, w.Config.Physics.Knockback)) dist -= amount * w.Config.Physics.MeleeKnockPerDamage;
            if (!(dist > 0)) return;
            Knock.Dir(w, target, srcX, srcZ, JsMath.Cos(s.SwingFacing), JsMath.Sin(s.SwingFacing), out double dx, out double dz);
            double eff = Knock.Effective(w, target, dist, srcX, srcZ);
            Knock.Push(w, target, source, dx, dz, eff, 0, Knock.Tier(w.Config, amount, false), DamageCause.Melee);
        }

        /// <summary>
        /// Bots (BotSteer): keep this tick's attack press? Always for a class without a light weapon, and for the Builder
        /// (his swing is the one he always had). A Healer keeps it when it would mend someone; otherwise, like a Demolitions
        /// Expert, only when the aim point (the enemy it steered at) is inside the weapon's reach plus a body allowance, so a
        /// bot swings at close range only and never at air from its stand-off distance.
        /// </summary>
        public static bool BotKeepsPress(World w, int id, double aimX, double aimZ)
        {
            Actor a = w.Actors[id];
            if (CombatFeel.On(w))
            {
                // b15 combat feel: a Healer bot keeps a press that mends; a Healer or Demolitions bot otherwise swings only at a
                // target inside its row's reach (her TNT is thrown by the attack press before Combat, Demolitions.cs).
                if (a.Cls != ClassId.Healer && a.Cls != ClassId.Demolitions) return true;
                if (a.Cls == ClassId.Healer && Healer.MendTarget(w, id, aimX, aimZ) >= 0) return true;
                if (!double.IsFinite(aimX) || !double.IsFinite(aimZ)) return false;
                double fdx = aimX - w.X[id];
                double fdz = aimZ - w.Z[id];
                double fr = w.Config.Class(a.Cls).AttackRange + BotBodyAllowance;
                return fdx * fdx + fdz * fdz <= fr * fr;
            }
            LightWeapon lw = Of(w, a.Cls);
            if (lw == null || a.Cls == ClassId.Builder) return true;
            if (a.Cls == ClassId.Healer && Healer.MendTarget(w, id, aimX, aimZ) >= 0) return true;
            if (!double.IsFinite(aimX) || !double.IsFinite(aimZ)) return false;
            double dx = aimX - w.X[id];
            double dz = aimZ - w.Z[id];
            double reach = lw.Range + BotBodyAllowance;
            return dx * dx + dz * dz <= reach * reach;
        }
    }
}
