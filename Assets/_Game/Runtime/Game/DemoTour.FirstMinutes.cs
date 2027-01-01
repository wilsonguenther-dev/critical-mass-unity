using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Hud;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart first-minutes: the first 40 seconds of a match for each class, with real keys and with sound, played by
    /// somebody who does what the line says where the mark is. The log has every line with the second it came up. It is the same
    /// film with and without -firstMinutes; with -guideHatch as well the hatchling is in the corner.
    /// </summary>
    public sealed partial class DemoTour
    {
        const double FirstSeconds = 40;

        IEnumerator FirstMinutesStops()
        {
            foreach (ClassId cls in ClassIds.All)
            {
                yield return Become(cls);
                DemoGuide.NewPlayer();
                yield return FreshMatch();
                string name = "first-minutes-" + Name(cls);
                if (!InSandbox() || Me.Cls != cls) { Miss(name, "no match with this class"); continue; }
                yield return BeginClip(name);
                GuideStep was = GuideStep.None;
                while (Playing && World.Match.Time < FirstSeconds)
                {
                    if (DemoGuide.Step != was)
                    {
                        was = DemoGuide.Step;
                        Debug.Log($"{LogTag} {name} {F(World.Match.Time)} s: {was}");
                    }
                    yield return DoAsToldOnce();
                }
                EndClip();
                SetMoveKeys(false, false, false, false);
                yield return Shoot(name + "-after", () => !FirstMinutes.On || cls == ClassId.Healer || DemoGuide.JobsDone > 0, "the first job was not finished in " + F(FirstSeconds) + " s");
            }
        }

        /// <summary>One thing towards the line that is up now; never longer than a few seconds, so the next line is not missed.</summary>
        IEnumerator DoAsToldOnce()
        {
            GuideStep step = DemoGuide.Step;
            double x = World.Map.Shrine.X, z = World.Map.Shrine.Z;
            bool egg = step == GuideStep.Throw, mark = DemoGuide.Ground(World, out double mx, out double mz);
            if (mark && !egg) { x = mx; z = mz; }
            if (!Me.Alive || (!mark && !egg)) { yield return Until(() => DemoGuide.Step != step, 0.3); yield break; }
            double far = egg ? World.Config.KaijuFeed.ShrineInteractRange - 0.3 : step == GuideStep.ThrowTnt || step == GuideStep.LandTnt || step == GuideStep.ThrowAgain ? 4.4
                : step == GuideStep.Bush || step == GuideStep.Gather ? 1.6 : step == GuideStep.Bridge || step == GuideStep.Dig || step == GuideStep.PutBack ? 1.95 : step == GuideStep.Crown || step == GuideStep.Follow ? 0.8 : 2.2;
            double dx = x - World.X[0], dz = z - World.Z[0];
            if (dx * dx + dz * dz > far * far) yield return Go(Around(x, z, far), step == GuideStep.Friends || step == GuideStep.Heal ? 2 : 15);
            if (DemoGuide.Step != step && !egg) yield break;
            switch (step)
            {
                case GuideStep.Bush:
                case GuideStep.Gather:
                case GuideStep.Throw:
                    Hold(Key.E, true);
                    yield return Until(() => DemoGuide.Step != step, 6);
                    Hold(Key.E, false);
                    break;
                case GuideStep.PutBack:
                    if (Terraform.ModeOf(World, 0) != TerraformMode.Place) { yield return Until(() => false, 1); yield return Tap(Key.R); }
                    yield return UseTool((int)x, (int)z, () => DemoGuide.Step != step);
                    break;
                case GuideStep.Dig:
                case GuideStep.ThrowTnt:
                case GuideStep.LandTnt:
                case GuideStep.ThrowAgain:
                case GuideStep.Wall:
                case GuideStep.Stack:
                    yield return Until(() => false, 0.8);   // he reads it first
                    yield return UseTool((int)x, (int)z, () => DemoGuide.Step != step);
                    break;
                case GuideStep.Pillar:
                case GuideStep.Heal:
                    MouseAt(x, z);
                    Mouse(true);
                    yield return Until(() => DemoGuide.Step != step, 1);
                    Mouse(false);
                    break;
                default:
                    yield return Until(() => DemoGuide.Step != step, 0.5);
                    break;
            }
        }

        /// <summary>The squares one can stand on within this reach of a point, and not on the point's own square.</summary>
        List<PointXZ> Around(double x, double z, double reach)
        {
            var l = new List<PointXZ>();
            int r = (int)Math.Ceiling(reach);
            for (int oz = -r; oz <= r; oz++)
                for (int ox = -r; ox <= r; ox++)
                {
                    double cx = Math.Floor(x) + ox + 0.5, cz = Math.Floor(z) + oz + 0.5, d = (cx - x) * (cx - x) + (cz - z) * (cz - z);
                    if (d <= reach * reach && (ox != 0 || oz != 0 || reach < 1) && MapGrid.IsWalkable(World.Map, (int)cx, (int)cz)) l.Add(new PointXZ(cx, cz));
                }
            return l;
        }
    }
}
