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
    /// -demoTour -tourPart weak-walls: a wall of the hill, one at the shrine and a pillar, all of which can be broken, and the rock beside the hill's wall, which
    /// cannot, whole, from above and in third person. Once as it is and once with -weakWalls.
    /// </summary>
    public sealed partial class DemoTour
    {
        IEnumerator WeakWallsStops()
        {
            yield return Press("roster.others", "CLEAR");
            yield return Become(ClassId.Miner);
            yield return Up();
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            CameraView? was = GroundView.ViewOverride;
            try
            {
                foreach (bool third in new[] { false, true })
                    foreach (string what in new[] { "hill", "shrine", "pillar", "rock" })
                    {
                        string name = "weak-" + what + (third ? "-third" : "-above");
                        double upX = HumanInputState.ScreenUpX, upZ = HumanInputState.ScreenUpZ;
                        List<TourPlaces.Spot> at = what == "pillar" ? TourPlaces.Pillars(World, upX, upZ) : what == "rock" ? TourPlaces.Rock(World, upX, upZ) : TourPlaces.MapWalls(World, what == "shrine", upX, upZ);
                        if (at.Count == 0) { Miss(name, "no place with room before it"); continue; }
                        yield return WeakOne(name, at[0], third, what == "pillar" ? 4.2 : 3);
                    }
            }
            finally { LetLookGo(was); }
        }

        IEnumerator WeakOne(string name, TourPlaces.Spot at, bool third, double back)
        {
            double ox = (at.StandX - at.X) / TourPlaces.Stand, oz = (at.StandZ - at.Z) / TourPlaces.Stand, far = third ? back : 2.3, aside = third ? 1 : 1.5;
            double x = at.X + ox * far - oz * aside, z = at.Z + oz * far + ox * aside;
            byte before = World.Map.Cells[at.Cz * World.Map.Width + at.Cx];
            StandAt(0, x, z);
            if (third) yield return LookFromBehind(at.X, at.Z);
            else { GroundView.AimAt = null; GroundView.ViewOverride = CameraView.TopDown; }
            float until = Time.realtimeSinceStartup + 1.4f;   // the camera has to arrive
            while (Time.realtimeSinceStartup < until)
            {
                StandAt(0, x, z);
                if (!third) MouseAt(at.X, at.Z);
                yield return Frames(2);
            }
            yield return Shoot(name, () => World.Map.Cells[at.Cz * World.Map.Width + at.Cx] == before, "it changed while the film looked at it");
            Scene(SegmentClear.Blocks(before) && World.Map.Cells[at.Cz * World.Map.Width + at.Cx] == before,
                $"{name}: the square at ({at.Cx}, {at.Cz}) is {(SegmentClear.Blocks(before) ? "no longer what the film looked at" : "not a wall")}");
        }
    }
}
