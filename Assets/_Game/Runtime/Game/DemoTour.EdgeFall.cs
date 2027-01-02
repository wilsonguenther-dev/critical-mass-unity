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
                    Hold(Key.W, false);
                    LetLookGo(was);
                }
            }
            yield return FreshMatch();
            if (!InSandbox()) { Miss("fall-stomp", "no match to film it in"); yield break; }
            try { yield return StompStop("fall-stomp"); }
            finally { if (_lens != null) _lens.CutHome(); }
        }

        // ---------------------------------------------------------------- the leap

        IEnumerator LeapStop(string name, bool third)
        {
            yield return Press("roster.others", "CLEAR");   // nobody at him: the fall is nobody's, and he comes back beside the spot
            yield return Up();
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            GroundView.ViewOverride = CameraView.TopDown;
            yield return Until(() => GroundView.ActiveView == CameraView.TopDown, 3);
            double ux = HumanInputState.ScreenUpX, uz = HumanInputState.ScreenUpZ;   // W walks this way from above; in third person the lens is turned to it
            double reach = Jump.AirTicks(World.Config) * World.Config.Class(Me.Cls).MoveSpeed / World.Config.SimHz + 0.5;
            if (!RimSpot(ux, uz, reach, out double rx, out double rz))
            {
                Miss(name, "no rim up the screen with open sky beyond a jump");
                Scene(false, name + ": no rim up the screen with open sky beyond a jump");
                yield break;
            }
            StandAt(0, rx, rz);
            Whole(0);
            Me.SpawnProtect = 0;
            if (third) yield return LookFromBehind(rx + ux * 4, rz + uz * 4);
            else yield return Until(() => false, 0.6);
            yield return BeginClip(name);
            Hold(Key.W, true);
            yield return Until(() => false, 0.5);   // to the rim, leaning on it
            yield return Shoot(name + "-rim", () => Me.Alive, "he is down");
            int head = World.EventHead;
            yield return Tap(Key.Space);
            yield return Until(() => false, 0.15);
            bool offered = DemoHooks.LeapOffered(World, 0);   // the sim's own verdict: the first press was refused, and the next one that way leaps
            int from = World.Tick;
            yield return Tap(Key.Space);
            yield return Until(() => false, 0.1);
            Hold(Key.W, false);
            bool down = false, byFall = false;
            double fx = rx, fz = rz;
            void Heard()
            {
                for (; head < World.EventHead; head++)
                {
                    SimEvent e = World.Events[head % World.EventCapacity];
                    if (e.Type != SimEventType.Death || e.A != 0 || down) continue;
                    down = true;
                    byFall = e.Cause == DamageCause.Fall;
                    fx = e.X;
                    fz = e.Z;
                }
            }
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
            bool on = DemoHooks.EdgeOn(World), island = !SkyAt(World.X[0], World.Z[0]);
            string why = TourChecks.LeapCameAbout(on, down, byFall, Me.Alive, off, FallBeside, island);
            if (why == null && on && !offered) why = "the first press did not offer the leap";
            Debug.Log($"{LogTag} {name}: rule {(on ? "on" : "off")}, rim ({F(rx)}, {F(rz)}), offered {offered}, down {down}, by a fall {byFall}, back {F(off)} u from the rim");
            Scene(why == null, $"{name}: {why}");
        }

        /// <summary>The first rim, outward from the hill, with open sky straight up the screen from it out past a jump (TourChecks.Rim on the rule's own sky).</summary>
        bool RimSpot(double ux, double uz, double reach, out double x, out double z)
        {
            HillDef hill = World.Map.Hill;
            double keep = World.Config.Hill.Radius + 2;
            List<(int X, int Z)> found = TourChecks.FirstOpen((int)Math.Floor(hill.X), (int)Math.Floor(hill.Z), Math.Max(World.Map.Width, World.Map.Height), 1, 0, (cx, cz) =>
            {
                double px = cx + 0.5, pz = cz + 0.5;
                return (px - hill.X) * (px - hill.X) + (pz - hill.Z) * (pz - hill.Z) > keep * keep && TourChecks.Rim(SkyAt, GroundAt, px, pz, ux, uz, reach);
            });
            x = found.Count > 0 ? found[0].X + 0.5 : 0;
            z = found.Count > 0 ? found[0].Z + 0.5 : 0;
            return found.Count > 0;
        }

        /// <summary>Open sky as the rule counts it (EdgeDemoState.OpenSky when the match began, and empty now), in both runs alike. Off the map is sky.</summary>
        bool SkyAt(double x, double z)
        {
            int cx = (int)Math.Floor(x), cz = (int)Math.Floor(z);
            if (!MapGrid.InBounds(World.Map, cx, cz)) return true;
            int c = cz * World.Map.Width + cx;
            return c < _sky.Length && _sky[c] && World.Map.Cells[c] == Cell.Void;
        }

        static bool GroundAt(double x, double z)
        {
            int cx = (int)Math.Floor(x), cz = (int)Math.Floor(z);
            return OpenUnder(x, z) && World.Map.Cells[cz * World.Map.Width + cx] != Cell.Bridge;
        }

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
            double kd = p.SlamKnockCentre + (p.SlamKnockEdge - p.SlamKnockCentre) * (d / R), push = kd * Damage.KaijuThrow(World);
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
