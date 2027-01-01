using System.Collections;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart find-the-hill: the first minute of somebody who does not know where the hill is: on the healing spot, standing about, on the bridge, on
    /// the hill and back in his base; from above, then in third person. Without and with -hillTrail the names are the same.
    /// </summary>
    public sealed partial class DemoTour
    {
        IEnumerator FindTheHillStops()
        {
            foreach (bool third in new[] { false, true })
            {
                string name = third ? "find-hill-third" : "find-hill-above";
                yield return FreshMatch();
                if (!InSandbox()) { Miss(name, "no match to film it in"); yield break; }
                CameraView? was = GroundView.ViewOverride;
                try
                {
                    if (third)
                    {
                        GroundView.ViewOverride = CameraView.ThirdPerson;
                        yield return Until(() => GroundView.ActiveView == CameraView.ThirdPerson, 3);
                    }
                    double px = World.X[0], pz = World.Z[0];
                    yield return BeginClip(name);
                    yield return Until(() => World.Match.Time >= 2.5, 3);
                    yield return Shoot(name + "-what-wins", () => HillLead.OnPad(World, 0), "he does not stand on the healing spot");
                    yield return Until(() => World.Match.Time >= 7, 6);
                    yield return Shoot(name + "-healing-spot", () => HillGuide.Leads && !HillGuide.Been, "the line does not lead to the hill");
                    yield return Until(() => HillGuide.Still, 8);
                    yield return Shoot(name + "-stands-about", () => HillGuide.Still, "he has not stood still");
                    yield return Go(Around(World.Map.Hill.X, World.Map.Hill.Z, 2), 5);
                    yield return Shoot(name + "-on-the-way", () => HillGuide.Metres > 3, "he is there already");
                    yield return Go(Around(World.Map.Hill.X, World.Map.Hill.Z, 2), 20);
                    yield return Until(() => false, 1);
                    yield return Shoot(name + "-on-the-hill", () => HillGuide.Been, "he has not got there");
                    StandAt(0, px, pz);
                    yield return Until(() => false, 1.5);
                    yield return Shoot(name + "-back", () => !HillGuide.Shows, "the way is shown to somebody who knows it");
                    EndClip();
                }
                finally { GroundView.ViewOverride = was; }
            }
        }
    }
}
