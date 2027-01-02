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
    /// -demoTour -tourPart tall-walls: what a Builder's wall is worth, from above and then in third person: F and F again on the same spot, a Warrior of the other
    /// side who comes at it, he himself over it, and the other side's wall struck until it falls. Without and with -tallWalls the names are the same.
    /// </summary>
    public sealed partial class DemoTour
    {
        IEnumerator TallWallStops()
        {
            foreach (bool third in new[] { false, true })
            {
                string name = third ? "tall-walls-third" : "tall-walls-above";
                yield return FreshMatch();
                if (!InSandbox()) { Miss(name, "no match to film it in"); yield break; }
                CameraView? was = GroundView.ViewOverride;
                try
                {
                    GroundView.ViewOverride = third ? CameraView.ThirdPerson : CameraView.TopDown;
                    yield return Until(() => GroundView.ActiveView == GroundView.ViewOverride, 3);
                    yield return TallWallStop(name, third);
                }
                finally
                {
                    Mouse(false);
                    Hold(Key.F, false);
                    Hold(Key.W, false);
                    Hold(Key.Space, false);
                    GroundView.ViewOverride = was;
                }
                if (DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            }
        }

        /// <summary>So far up the screen from where he stands he aims the wall: inside his reach.</summary>
        const double WallAhead = 2.2;

        IEnumerator TallWallStop(string name, bool third)
        {
            double ux = HumanInputState.ScreenUpX, uz = HumanInputState.ScreenUpZ;
            _lens = FindAnyObjectByType<CameraFollowTarget>();
            if (_lens == null) { Miss(name, "no camera"); Scene(false, name + ": no camera"); yield break; }
            yield return Press("roster.others", "CLEAR");
            yield return Become(ClassId.Builder);
            yield return Press("roster.enemy1", "+ WARRIOR");
            int foe = DemoHooks.EnemySlot(World, ClassId.Warrior);
            yield return Until(() => foe >= 0 && World.Actors[foe].Alive, 15);
            if (foe < 0 || !World.Actors[foe].Alive) { Miss(name, "no enemy came in"); Scene(false, name + ": no enemy came in"); yield break; }
            yield return Up();
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            StandAt(foe, World.Map.Shrine.X + 3, World.Map.Shrine.Z + 3);

            // The place: outward from him, the first squares the game's own rule lets a wall stand on, with open ground before and beyond it.
            // (The old place came from a row of open floor near the hill: its wall squares lay on stone or inside the hill's keep-out.)
            List<TourPlaces.Spot> open = WallGround(World.X[0], World.Z[0], ux, uz);
            if (open.Count == 0) { Miss(name, "no open ground where the rules let a wall stand"); Scene(false, name + ": no open ground where the rules let a wall stand"); yield break; }
            yield return LookClear(open, 3, 2.5);
            _lens.CutHome();
            var tries = new List<TourPlaces.Spot> { _spot };
            foreach (TourPlaces.Spot s in open) if (s.X != _spot.X || s.Z != _spot.Z) tries.Add(s);

            // Before the press, the same verdict the game gives for his aim now (BuilderWalls.Refusal, read only); a refused place gives way to the next.
            TourPlaces.Spot at = _spot;
            int code = BuilderWalls.RefusedOutside;
            foreach (TourPlaces.Spot s in tries)
            {
                at = s;
                StandAt(0, at.StandX, at.StandZ);
                Me.Facing = Math.Atan2(uz, ux);
                if (!third) MouseAt(at.X, at.Z);
                yield return Until(() => false, 0.4);
                code = BuilderWalls.Refusal(World, 0, World.Inputs[0].AimX, World.Inputs[0].AimZ);
                if (code == 0) break;
            }
            if (code != 0)
            {
                Miss(name + "-one-press", $"the rules refuse a wall at all {tries.Count} places, the last with {code}");
                Scene(false, $"{name}: the rules refuse a wall at all {tries.Count} places tried, the last ({F(at.X)}, {F(at.Z)}) with code {code}");
                yield break;
            }

            // One press that builds. All in match time: a filmed frame is 1/30 s of the match and, on a slow machine, 0.1 s and more of real time, so after 1.2 real
            // seconds only a third of a second of the match was over. Free: his aim has arrived and the rules let him build (the lock after the last piece is over).
            IEnumerator Build()
            {
                StandAt(0, at.StandX, at.StandZ);
                Me.Facing = Math.Atan2(uz, ux);
                if (!third) MouseAt(at.X, at.Z);
                yield return Until(() => false, 0.3);
                yield return Until(() => BuilderWalls.Refusal(World, 0, World.Inputs[0].AimX, World.Inputs[0].AimZ) == 0, 2);
                int lockedTo = World.Walls.ReadyTick[0];   // every piece that is built or raised moves it
                for (int press = 0; press < 3 && World.Walls.ReadyTick[0] == lockedTo; press++)
                {
                    Hold(Key.F, true);
                    yield return Frames(2);
                    Hold(Key.F, false);
                    yield return Until(() => World.Walls.ReadyTick[0] != lockedTo, 0.5);
                }
                yield return Until(() => false, 1.2);
            }

            yield return Until(() => false, 1);
            yield return BeginClip(name + "-build");
            yield return Build();
            int one = WallStones(out _, out _);
            yield return Shoot(name + "-one-press", () => one == 3, "no wall went up");
            yield return Build();
            int tall = WallStones(out double wx, out double wz), raised = TallStones();
            bool rule = DemoHooks.TallWalls(World);
            yield return Shoot(name + "-two-presses", () => tall > 0, "the wall is gone");
            EndClip();
            Debug.Log($"{LogTag} {name}: rule {(rule ? "on" : "off")}, {tall} squares, {raised} of them tall, at ({F(wx)}, {F(wz)})");
            Scene(one == 3 && tall > 0 && (!rule || raised > 0),
                $"{name}: one press stood {one} squares (3 wanted), two presses {tall}, {raised} of them tall with the rule {(rule ? "on" : "off")}, at ({F(at.X)}, {F(at.Z)})");
            if (tall == 0) yield break;

            // somebody comes at it: from the far side, with the Builder behind it
            yield return BeginClip(name + "-comes");
            StandAt(foe, wx + ux * 4, wz + uz * 4);
            World.Actors[foe].Hp = World.Actors[foe].MaxHp;
            if (DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            int from = World.Tick;
            double took = -1, hz = World.Config.SimHz;
            bool shot = false;
            while (Playing && World.Tick - from < 7 * hz && Me.Alive)
            {
                Me.Hp = Me.MaxHp;
                double left = (World.X[foe] - wx) * ux + (World.Z[foe] - wz) * uz;
                if (!shot && left < 1.3) { shot = true; yield return Shoot(name + "-at-it", () => true, ""); }
                if (left < -0.6 && took < 0) took = (World.Tick - from) / hz;
                if (took >= 0 && (World.Tick - from) / hz > took + 1) break;
                yield return null;
            }
            EndClip();
            Debug.Log($"{LogTag} {name}: the Warrior was past it after {(took < 0 ? "more than 7" : took.ToString("0.0"))} s");
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            StandAt(foe, World.Map.Shrine.X + 3, World.Map.Shrine.Z + 3);

            // he himself goes over his own
            StandAt(0, at.StandX, at.StandZ);
            yield return Until(() => false, 0.5);
            yield return BeginClip(name + "-own-jump");
            Hold(Key.W, true);
            yield return Until(() => false, 0.15);
            Hold(Key.Space, true);
            yield return Until(() => Me.AirLen > 0, 1);
            yield return Until(() => false, 0.1);
            yield return Shoot(name + "-over", () => Me.AirLen > 0, "he does not jump");
            Hold(Key.Space, false);
            yield return Until(() => false, 0.5);
            Hold(Key.W, false);
            EndClip();

            // and the other side's wall falls to blows: the same stones, painted over by the film
            StandAt(0, at.StandX, at.StandZ);
            TeamId theirs = Me.Team == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
            foreach (Barricade b in World.Barricades) if (b.Active) b.Team = theirs;
            yield return Become(ClassId.Warrior);
            int cell = (int)System.Math.Floor(wz) * World.Map.Width + (int)System.Math.Floor(wx);
            StandAt(0, wx - ux * 1.15, wz - uz * 1.15);
            if (!third) MouseAt(wx, wz);
            yield return Until(() => false, 0.5);
            yield return BeginClip(name + "-breaks");
            int swings = 0;
            bool Down() => World.Map.Cells[cell] != Cell.LowWall && World.Map.Cells[cell] != Cell.Barricade && (World.Map.Lift == null || World.Map.Lift[cell] == 0);
            for (; swings < 10 && !Down(); swings++)
            {
                int before = Me.SwingTick;
                Mouse(true);
                yield return Until(() => Me.SwingTick != before, 2);
                Mouse(false);
                yield return Until(() => false, 0.9);
                if (swings == 1) yield return Shoot(name + "-cracks", () => true, "");
            }
            yield return Shoot(name + "-down", Down, $"it still stands after {swings} swings");
            EndClip();
            Debug.Log($"{LogTag} {name}: {swings} swings, down {Down()}");
            foreach (Barricade b in World.Barricades) if (b.Active) b.Ttl = 0;
            yield return Until(() => false, 0.5);
        }

        /// <summary>Open ground for a wall, outward from (x, z): a floor square to stand on, the squares of a wall as long as a tall one WallAhead
        /// up the screen from it that pass the game's own rule for one square (BuilderWalls.CellRefusal, read only), and walkable flat ground
        /// between him and it and for 5 u beyond it, for the one who comes at it. X, Z: the wall's middle; Stand: where he stands.</summary>
        static List<TourPlaces.Spot> WallGround(double x, double z, double ux, double uz)
        {
            TourChecks.Across(ux, uz, out int dx, out int dz);
            List<(int X, int Z)> found = TourChecks.FirstOpen((int)Math.Floor(x), (int)Math.Floor(z), 40, 6, 4, (cx, cz) =>
            {
                double sx = cx + 0.5, sz = cz + 0.5, ax = sx + ux * WallAhead, az = sz + uz * WallAhead;
                if (!OpenUnder(sx, sz) || !OpenUnder(sx + ux, sz + uz)) return false;
                int mx = (int)Math.Floor(ax), mz = (int)Math.Floor(az);
                for (int k = -2; k <= 2; k++) if (BuilderWalls.CellRefusal(World, mx + k * dx, mz + k * dz) != 0) return false;
                for (double d = 1; d <= 5; d++) if (!OpenUnder(ax + ux * d, az + uz * d)) return false;
                return true;
            });
            return found.ConvertAll(c => new TourPlaces.Spot(c.X + 0.5 + ux * WallAhead, c.Z + 0.5 + uz * WallAhead, c.X + 0.5, c.Z + 0.5));
        }

        /// <summary>Walkable ground, not raised, under this point.</summary>
        static bool OpenUnder(double x, double z)
        {
            int cx = (int)Math.Floor(x), cz = (int)Math.Floor(z);
            if (!MapGrid.InBounds(World.Map, cx, cz)) return false;
            int i = cz * World.Map.Width + cx;
            return MapGrid.IsWalkableType(World.Map.Cells[i]) && (World.Map.Lift == null || World.Map.Lift[i] == 0);
        }

        /// <summary>The squares of the walls that stand, raised ones too, and their middle.</summary>
        static int WallStones(out double x, out double z)
        {
            int n = 0;
            x = z = 0;
            for (int s = 0; s < World.Barricades.Length; s++)
            {
                if (BuilderWalls.SlotKind(World, s) == 0) continue;
                n++;
                x += World.Barricades[s].Cx + 0.5;
                z += World.Barricades[s].Cz + 0.5;
            }
            if (n > 0) { x /= n; z /= n; }
            return n;
        }

        static int TallStones()
        {
            int n = 0;
            for (int s = 0; s < World.Barricades.Length; s++) if (BuilderWalls.SlotKind(World, s) == BuilderWalls.KindTall) n++;
            return n;
        }
    }
}
