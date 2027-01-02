using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View.Affordance;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart cracked-stone: a Miner strikes a wall of the hill and one at the shrine with his own button, from above and in third person: whole,
    /// one blow (nearly through: two break it), broken, each seen from beside the place; and what he sees where he strikes, as it is and at TV size.
    /// </summary>
    public sealed partial class DemoTour
    {
        IEnumerator CrackedStoneStops()
        {
            yield return Press("roster.others", "CLEAR");
            yield return Become(ClassId.Miner);
            yield return Up();
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            CameraView? was = GroundView.ViewOverride;
            try
            {
                foreach (bool third in new[] { false, true })
                    foreach (bool shrine in new[] { false, true })
                    {
                        string name = "cracked-" + (shrine ? "shrine" : "hill") + (third ? "-third" : "-above");
                        List<TourPlaces.Spot> walls = TourPlaces.MapWalls(World, shrine, HumanInputState.ScreenUpX, HumanInputState.ScreenUpZ);   // whole ones only: each view has its own
                        if (walls.Count == 0) { Miss(name, "no whole wall with room before it"); continue; }
                        yield return CrackOne(name, walls[0], third);
                    }
            }
            finally
            {
                Mouse(false);
                TvSize.Override = null;
                LetLookGo(was);
            }
        }

        IEnumerator CrackOne(string name, TourPlaces.Spot at, bool third)
        {
            int cell = at.Cz * World.Map.Width + at.Cx;
            byte Wall() => World.Map.Cells[cell];
            double ox = (at.StandX - at.X) / 1.15, oz = (at.StandZ - at.Z) / 1.15;
            var bars = FindAnyObjectByType<TerrainAffordanceView>();

            IEnumerator Stand(double back, double aside, float seconds)
            {
                double x = at.X + ox * back - oz * aside, z = at.Z + oz * back + ox * aside;
                StandAt(0, x, z);
                if (third) yield return LookFromBehind(at.X, at.Z);
                else { GroundView.AimAt = null; GroundView.ViewOverride = CameraView.TopDown; }
                float until = Time.realtimeSinceStartup + seconds;   // the camera has to arrive
                while (Time.realtimeSinceStartup < until)
                {
                    StandAt(0, x, z);
                    if (!third) MouseAt(at.X, at.Z);
                    yield return Frames(2);
                }
            }

            IEnumerator Aside(string what, byte want)
            {
                yield return Stand(third ? 3 : 2.3, third ? 1 : 1.5, 1.2f);
                yield return Shoot(name + "-" + what, () => Wall() == want, "the wall is " + Wall() + ", not " + want);
            }

            IEnumerator Strike()
            {
                byte before = Wall();
                yield return Stand(1.15, 0, 0.8f);
                for (int k = 0; k < 4 && Wall() == before; k++)
                {
                    Mouse(true);
                    yield return Frames(4);
                    Mouse(false);
                    yield return WaitFor(() => Wall() != before, 1.2f);
                }
                yield return Seconds(0.3f);
            }

            yield return Aside("1-whole", Cell.BreakableIntact);
            yield return Strike();
            bool Clear() => bars != null && bars.BarLabel.Length > 0 && DemoHudView.YouRect.width > 0f && !bars.BarRect.Overlaps(DemoHudView.YouRect);
            yield return Shoot(name + "-bar", Clear, "no bar, or it lies over his own sign");
            TvSize.Override = true;
            yield return Frames(6);
            yield return Shoot(name + "-bar-tv", Clear, "no bar, or it lies over his own sign at TV size");
            TvSize.Override = null;
            yield return Aside("2-one-blow", Cell.BreakableCracked);
            yield return Strike();
            yield return Aside("3-broken", Cell.BreakableDestroyed);
        }
    }
}
