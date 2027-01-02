using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Input;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart edge-fall: the player leaps off the rim by choice, from above and in third person, and the kaiju's stomp throws a fighter of the other
    /// side off it. Without -edgeFall the same staging shows the rim holding them (the before); with it, the fall, the board and his return beside the spot.
    /// The rim comes from the map itself (EdgeDemoState.OpenSky, the rule's own sky, read in both runs); the throw is proven before the stomp from the slam's
    /// own numbers (Kaiju.Ai's shockwave push and DemoHooks.SlamOver's walk, read only).
    /// </summary>
    public sealed partial class DemoTour
    {
        /// <summary>He comes back "beside the spot" (the rule's own test asks 5 u); the pictures of a leap and of a stomp, in match seconds after the press or
        /// the hit.</summary>
        const double FallBeside = 6, FallAir = 0.25, FallGone = 1.0, FallBoard = 2.0, FallStandsOff = 2.6, StompHit = 0.1, StompPast = 0.7, StompSays = 2.0;

        bool[] _sky = Array.Empty<bool>();

        IEnumerator EdgeFallStops()
        {
            _sky = EdgeDemoState.OpenSky(World.Map);
            bool first = true;
            foreach (bool third in new[] { false, true })
            {
                string name = third ? "fall-leap-third" : "fall-leap-above";
                if (!first) yield return FreshMatch();
                first = false;
                if (!InSandbox()) { Miss(name, "no match to film it in"); yield break; }
                CameraView? was = GroundView.ViewOverride;
                try { yield return LeapStop(name, third); }
                finally
                {
                    Lean(default, false, false);
                    LetLookGo(was);
                }
            }
            yield return FreshMatch();
            if (!InSandbox()) { Miss("fall-stomp", "no match to film it in"); yield break; }
            try { yield return StompStop("fall-stomp"); }
            finally { if (_lens != null) _lens.CutHome(); }
        }

        // ---------------------------------------------------------------- the leap

        /// <summary>He is sent out from above with the two keys of the place; in third person the lens is turned that way and W does it.</summary>
        void Lean(RimStage.Spot s, bool third, bool on)
        {
            Hold(Key.W, on && (third || s.Up > 0));
            Hold(Key.S, on && !third && s.Up < 0);
            Hold(Key.D, on && !third && s.Right > 0);
            Hold(Key.A, on && !third && s.Right < 0);
        }

        /// <summary>He stands at the place, whole. The lens of the third person looks far out the same way, so it does not turn when he takes a step.</summary>
        IEnumerator ToTheRim(RimStage.Spot s, bool third)
        {
            StandAt(0, s.X, s.Z);
            Whole(0);
            if (third) yield return LookFromBehind(s.X + s.Ux * 40, s.Z + s.Uz * 40);
            else yield return Until(() => false, 0.6);
        }

        /// <summary>Until something holds him while he pushes: five ticks running he has hardly moved.</summary>
        IEnumerator UntilHeld(double matchSeconds)
        {
            double x = World.X[0], z = World.Z[0];
            int tick = World.Tick, still = 0;
            yield return Until(() =>
            {
                if (World.Tick == tick) return false;
                double dx = World.X[0] - x, dz = World.Z[0] - z, vx = World.Vx[0], vz = World.Vz[0];
                still = dx * dx + dz * dz < 0.0004 && vx * vx + vz * vz > 1 ? still + 1 : 0;
                x = World.X[0];
                z = World.Z[0];
                tick = World.Tick;
                return still >= 5;
            }, matchSeconds);
        }

        /// <summary>So many presses at most: two do it, and a pair that fell apart is made again.</summary>
        const int LeapPresses = 6;

        IEnumerator LeapStop(string name, bool third)
        {
            yield return Press("roster.others", "CLEAR");   // nobody at him: the fall is nobody's, and he comes back beside the spot
            yield return Up();
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            GroundView.ViewOverride = CameraView.TopDown;
            yield return Until(() => GroundView.ActiveView == CameraView.TopDown, 3);
            // The place: tried with the same keys before the film begins, because a rim he only brushes lets him walk along it (RimStage).
            List<RimStage.Spot> spots = RimStage.Spots(World, _sky);
            RimStage.Spot at = default;
            bool found = false;
            int tried = 0;
            foreach (RimStage.Spot s in spots)
            {
                tried++;
                yield return ToTheRim(s, third);
                Lean(s, third, true);
                yield return UntilHeld(1.5);
                found = RimStage.LeansOut(World, _sky, 0);
                Lean(s, third, false);
                if (!found) continue;
                at = s;
                break;
            }
            if (!found)
            {
                Miss(name, $"no rim holds him over the open sky ({tried} places tried)");
                Scene(false, $"{name}: no rim holds him over the open sky ({tried} places tried)");
                yield break;
            }
            yield return ToTheRim(at, third);
            yield return BeginClip(name);
            Lean(at, third, true);
            yield return UntilHeld(2);
            yield return Shoot(name + "-rim", () => RimStage.LeansOut(World, _sky, 0), "he does not lean out over the sky");

            // The presses: each waits for what the match said to the one before it, in match time, so no machine is too slow for it.
            bool on = DemoHooks.EdgeOn(World), offered = false, down = false, byFall = false;
            int head = World.EventHead, from = World.Tick, refused = 0;
            double rx = World.X[0], rz = World.Z[0], fx = rx, fz = rz;
            void Heard()
            {
                for (; head < World.EventHead; head++)
                {
                    SimEvent e = World.Events[head % World.EventCapacity];
                    if (e.A != 0) continue;
                    if (e.Type == SimEventType.JumpRefused) refused++;
                    if (e.Type != SimEventType.Death || down) continue;
                    down = true;
                    byFall = e.Cause == DamageCause.Fall;
                    fx = e.X;
                    fz = e.Z;
                    from = World.Tick;
                }
            }
            int presses = 0;
            for (; presses < LeapPresses && !down; presses++)
            {
                yield return Until(() => Me.AirLen <= 0 && Me.StandUp <= 0, 2);   // never out of a hop
                int had = refused;
                bool second = had > 0;
                from = World.Tick;
                yield return Tap(Key.Space);
                yield return Until(() => { Heard(); return down || refused > had; }, 0.5);
                offered |= DemoHooks.LeapOffered(World, 0);   // the sim's own verdict: that press was refused, and the next one that way leaps
                if (second && !on) { presses++; break; }   // without the rule the same two presses, and the rim holds him
                if (presses == 0) yield return Shoot(name + "-told", () => refused > 0, "the first press was not refused");
            }
            Lean(at, third, false);
            yield return After(from, FallAir);
            yield return Shoot(name + "-air", () => true, "");
            yield return After(from, FallGone);
            yield return Shoot(name + "-gone", () => true, "");
            yield return After(from, FallBoard);
            yield return Shoot(name + "-board", () => true, "");
            Heard();
            if (down)
            {
                yield return Until(() => Me.Alive, 25, true);
                yield return Until(() => false, 0.6);
            }
            else yield return After(from, FallStandsOff);
            yield return Shoot(name + "-back", () => Me.Alive, "he did not come back");
            EndClip();
            Heard();
            double off = Math.Sqrt((World.X[0] - fx) * (World.X[0] - fx) + (World.Z[0] - fz) * (World.Z[0] - fz));
            bool island = !SkyAt(World.X[0], World.Z[0]);
            string why = TourChecks.LeapCameAbout(on, down, byFall, Me.Alive, off, FallBeside, island);
            if (why == null && refused == 0) why = "no press was refused: he did not jump toward the open sky";
            if (why == null && on && !offered) why = "the first press did not offer the leap";
            Debug.Log($"{LogTag} {name}: rule {(on ? "on" : "off")}, rim ({F(rx)}, {F(rz)}), place {tried} of {spots.Count}, {presses} presses, {refused} refused, offered {offered}, down {down}, by a fall {byFall}, back {F(off)} u from the rim");
            Scene(why == null, $"{name}: {why}");
        }

        bool SkyAt(double x, double z) => RimStage.SkyAt(World, _sky, x, z);

        static bool GroundAt(double x, double z) => RimStage.GroundAt(World, x, z);

        // ---------------------------------------------------------------- the stomp

        static readonly (int X, int Z)[] StompWays = { (0, -1), (1, 0), (0, 1), (-1, 0) };

        IEnumerator StompStop(string name)
        {
            yield return ReadyEgg(TeamId.Azure);
            if (DemoHooks.CorruptionOpen(World)) yield return Press("kaiju.hatch", "HATCH NOW");
            yield return Until(() => World.Match.Hatched, 5);
            Kaiju k = World.Kaiju;
            if (k.State == KaijuState.Egg) { Miss(name, "the egg did not hatch"); Scene(false, name + ": the egg did not hatch"); yield break; }
            yield return Until(() => false, 9);   // he is out, and awake
            yield return Press("roster.others", "CLEAR");
            yield return Press("roster.enemy1", "+ WARRIOR");
            int foe = DemoHooks.EnemySlot(World, ClassId.Warrior);
            yield return Until(() => foe >= 0 && World.Actors[foe].Alive, 15);
            if (foe < 0 || !World.Actors[foe].Alive) { Miss(name, "no enemy came in"); Scene(false, name + ": no enemy came in"); yield break; }
            yield return Until(() => World.Actors[foe].StandUp <= 0, 5);
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);   // held while it is staged; the kaiju too
            yield return Up();

            // the spot: a rim outward from the hill where the slam's own push, from a stomp just inland of him, carries him over open sky
            double R = KaijuTypes.SlamRadius(World), kr = World.Config.Kaiju.Radius;
            double fx = 0, fz = 0, tx = 0, tz = 0, kx = 0, kz = 0, px = 0, pz = 0;
            string last = "no rim on open ground";
            bool found = false;
            HillDef hill = World.Map.Hill;
            foreach ((int cx, int cz) in TourChecks.Rings((int)Math.Floor(hill.X), (int)Math.Floor(hill.Z), Math.Max(World.Map.Width, World.Map.Height)))
            {
                foreach ((int dx, int dz) in StompWays)
                {
                    double x = cx + 0.5, z = cz + 0.5;
                    if (!TourChecks.Rim(SkyAt, GroundAt, x, z, dx, dz, 2)) continue;
                    double sx = -dz, sz = dx;   // aside
                    double ax = x - dx * 0.4, az = z - dz * 0.4, bx = x - dx * (kr + 1.4), bz = z - dz * (kr + 1.4), mx = x - dx * (R + 2) + sx * 3, mz = z - dz * (R + 2) + sz * 3;
                    if (!GroundAt(bx, bz) || !GroundAt(mx, mz) || !GroundAt(ax, az)) continue;
                    StandAt(foe, x, z);
                    if (!ThrownOver(foe, ax, az, out last)) continue;
                    (fx, fz, tx, tz, kx, kz, px, pz) = (x, z, ax, az, bx, bz, mx, mz);
                    found = true;
                    break;
                }
                if (found) break;
            }
            if (!found) { Miss(name, "no rim where the stomp's push carries him off: " + last); Scene(false, $"{name}: no rim where the stomp's push carries him off ({last})"); yield break; }

            _lens = FindAnyObjectByType<CameraFollowTarget>();
            GroundView.ViewOverride = CameraView.TopDown;
            if (_lens != null) _lens.SetOverride((fx + kx) * 0.5, (fz + kz) * 0.5);
            void Pin()
            {
                StandAt(foe, fx, fz);
                Actor f = World.Actors[foe];
                f.Hp = f.MaxHp;
                f.SpawnProtect = 0;
                StandAt(0, px, pz);
                Whole(0);
            }
            Pin();
            k.X = k.PrevX = kx;
            k.Z = k.PrevZ = kz;
            yield return Seconds(1f);   // the camera has to arrive
            yield return BeginClip(name);
            int head = World.EventHead;
            double whole = CriticalMass.Runtime.View.Effects.Telegraphs.SlamTotalSim(World);
            Pin();
            k.Hp = k.MaxHp;
            k.KoIn = 0;
            k.SlamCd = 0;
            k.MeleeWindupIn = 0;
            k.X = k.PrevX = kx;
            k.Z = k.PrevZ = kz;
            k.TelegraphX = tx;
            k.TelegraphZ = tz;
            k.TelegraphIn = whole;
            if (DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);   // a held field holds the kaiju too
            yield return Until(() => { if (k.TelegraphIn > 0) Pin(); return k.TelegraphIn <= whole * 0.5; }, 4);
            yield return Shoot(name + "-windup", () => k.TelegraphIn > 0, "the wind-up was over");
            yield return Until(() => { if (k.TelegraphIn > 0) Pin(); return k.TelegraphIn <= 0; }, 4);
            int struck = World.Tick;
            yield return After(struck, StompHit);
            yield return Shoot(name + "-hit", () => k.SlamCd > 0, "it did not strike");
            yield return After(struck, StompPast);
            yield return Shoot(name + "-past", () => true, "");
            yield return After(struck, StompSays);
            yield return Shoot(name + "-says", () => true, "");
            EndClip();
            bool down = false, byFall = false, kaijus = false;
            for (; head < World.EventHead; head++)
            {
                SimEvent e = World.Events[head % World.EventCapacity];
                if (e.Type != SimEventType.Death || e.A != foe || down) continue;
                down = true;
                byFall = e.Cause == DamageCause.Fall;
                kaijus = e.B == Damage.KaijuSource;
            }
            bool on = DemoHooks.EdgeOn(World), island = !SkyAt(World.X[foe], World.Z[foe]);
            string why = TourChecks.ThrowCameAbout(on, down, byFall, kaijus, island);
            Debug.Log($"{LogTag} {name}: rule {(on ? "on" : "off")}, rim ({F(fx)}, {F(fz)}), stomp at ({F(tx)}, {F(tz)}), down {down}, by a fall {byFall}, the kaiju's {kaijus}");
            Scene(why == null, $"{name}: {why}");
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
        }

        /// <summary>The slam's own numbers, read only (Kaiju.Ai's shockwave push and DemoHooks.SlamOver's walk with the mover that will carry him): from a
        /// stomp at (tx, tz), is fighter id where he stands carried over open sky? why: what stops it.</summary>
        bool ThrownOver(int id, double tx, double tz, out string why)
        {
            PhysicsConfig p = World.Config.Physics;
            double R = KaijuTypes.SlamRadius(World), dx = World.X[id] - tx, dz = World.Z[id] - tz, d = Math.Sqrt(dx * dx + dz * dz);
            why = null;
            if (d > R || d < 1e-6) { why = "outside the stomp"; return false; }
            if (!Damage.Knocks(World, DamageCause.KaijuSlam)) { why = "the stomp does not push"; return false; }
            if (Phys.On(World, p.WallsBlockHits) && !SegmentClear.Clear(World.Map, tx, tz, World.X[id], World.Z[id])) { why = "a wall between"; return false; }
            double push = DemoHooks.StompPush(World, d, R);
            double dt = 1.0 / World.Config.SimHz, keep = Knock.DecayPerTick(World.Config), stop = p.KnockStopSpeed;
            double speed = Knock.Effective(World, id, push, tx, tz) * World.Config.Depth.Demo.Edge.SlamThrow * (1 - keep) / dt;
            double ux = dx / d, uz = dz / d, x = World.X[id], z = World.Z[id];
            for (double v = speed; v >= stop && v > 0; v *= keep)
            {
                Collide.SweepActor(World, id, x, z, ux * v * dt, uz * v * dt, true, out x, out z);
                if (SkyAt(x, z)) return true;
            }
            why = $"the push ends on the island at ({x:0.0}, {z:0.0})";
            return false;
        }
    }
}
