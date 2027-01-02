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

        IEnumerator TallWallStop(string name, bool third)
        {
            double ux = HumanInputState.ScreenUpX, uz = HumanInputState.ScreenUpZ;
            _lens = FindAnyObjectByType<CameraFollowTarget>();
            List<TourPlaces.Spot> rows = TourPlaces.Rows(World, 3, 2, HumanInputState.ScreenRightX, HumanInputState.ScreenRightZ);
            rows.RemoveAll(s =>
            {
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++)
                    if (BuilderWalls.CellRefusal(World, (int)System.Math.Floor(s.X + ux * 2.2) + a, (int)System.Math.Floor(s.Z + uz * 2.2) + b) == BuilderWalls.RefusedKeepOut) return true;
                return false;
            });
            if (_lens == null || rows.Count == 0) { Miss(name, "no camera or no open floor"); yield break; }
            yield return LookClear(rows, 3, 2.5);
            TourPlaces.Spot at = _spot;
            _lens.CutHome();
            yield return Press("roster.others", "CLEAR");
            yield return Become(ClassId.Builder);
            yield return Press("roster.enemy1", "+ WARRIOR");
            int foe = DemoHooks.EnemySlot(World, ClassId.Warrior);
            yield return Until(() => foe >= 0 && World.Actors[foe].Alive, 15);
            if (foe < 0 || !World.Actors[foe].Alive) { Miss(name, "no enemy came in"); yield break; }
            yield return Up();
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            StandAt(foe, World.Map.Shrine.X + 3, World.Map.Shrine.Z + 3);
            StandAt(0, at.X, at.Z);

            IEnumerator Build()
            {
                if (!third) MouseAt(at.X + ux * 2.2, at.Z + uz * 2.2);
                yield return Seconds(0.3f);
                Hold(Key.F, true);
                yield return Frames(2);
                Hold(Key.F, false);
                yield return Seconds(1.2f);
            }

            yield return Seconds(1f);
            yield return BeginClip(name + "-build");
            yield return Build();
            yield return Shoot(name + "-one-press", () => WallStones(out _, out _) == 3, "no wall went up");
            yield return Build();
            int tall = WallStones(out double wx, out double wz);
            yield return Shoot(name + "-two-presses", () => tall > 0, "the wall is gone");
            EndClip();
            Debug.Log($"{LogTag} {name}: rule {(DemoHooks.TallWalls(World) ? "on" : "off")}, {tall} squares, {TallStones()} of them tall, at ({F(wx)}, {F(wz)})");
            if (tall == 0) yield break;

            // somebody comes at it: from the far side, with the Builder behind it
            double sx = wx - at.X >= 0 ? 1 : -1;
            yield return BeginClip(name + "-comes");
            StandAt(foe, wx + sx * 4, wz);
            World.Actors[foe].Hp = World.Actors[foe].MaxHp;
            if (DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            float from = Time.realtimeSinceStartup, took = -1f;
            bool shot = false;
            while (Time.realtimeSinceStartup - from < 7f && Me.Alive)
            {
                Me.Hp = Me.MaxHp;
                double left = (World.X[foe] - wx) * sx;
                if (!shot && left < 1.3) { shot = true; yield return Shoot(name + "-at-it", () => true, ""); }
                if (left < -0.6 && took < 0) took = Time.realtimeSinceStartup - from;
                if (took >= 0 && Time.realtimeSinceStartup - from > took + 1f) break;
                yield return null;
            }
            EndClip();
            Debug.Log($"{LogTag} {name}: the Warrior was past it after {(took < 0 ? "more than 7" : took.ToString("0.0"))} s");
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            StandAt(foe, World.Map.Shrine.X + 3, World.Map.Shrine.Z + 3);

            // he himself goes over his own
            StandAt(0, at.X, at.Z);
            yield return Seconds(0.5f);
            yield return BeginClip(name + "-own-jump");
            Hold(Key.W, true);
            yield return Seconds(0.15f);
            Hold(Key.Space, true);
            yield return Seconds(0.25f);
            yield return Shoot(name + "-over", () => Me.AirLen > 0, "he does not jump");
            Hold(Key.Space, false);
            yield return Seconds(0.5f);
            Hold(Key.W, false);
            EndClip();

            // and the other side's wall falls to blows: the same stones, painted over by the film
            StandAt(0, at.X, at.Z);
            TeamId theirs = Me.Team == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
            foreach (Barricade b in World.Barricades) if (b.Active) b.Team = theirs;
            yield return Become(ClassId.Warrior);
            int cell = (int)System.Math.Floor(wz) * World.Map.Width + (int)System.Math.Floor(wx);
            StandAt(0, wx - sx * 1.15, wz);
            if (!third) MouseAt(wx, wz);
            yield return Seconds(0.5f);
            yield return BeginClip(name + "-breaks");
            int swings = 0;
            bool Down() => World.Map.Cells[cell] != Cell.LowWall && World.Map.Cells[cell] != Cell.Barricade && (World.Map.Lift == null || World.Map.Lift[cell] == 0);
            for (; swings < 10 && !Down(); swings++)
            {
                int before = Me.SwingTick;
                Mouse(true);
                yield return WaitFor(() => Me.SwingTick != before, 2f);
                Mouse(false);
                yield return Seconds(0.9f);
                if (swings == 1) yield return Shoot(name + "-cracks", () => true, "");
            }
            yield return Shoot(name + "-down", Down, $"it still stands after {swings} swings");
            EndClip();
            Debug.Log($"{LogTag} {name}: {swings} swings, down {Down()}");
            foreach (Barricade b in World.Barricades) if (b.Active) b.Ttl = 0;
            yield return Seconds(0.5f);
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
