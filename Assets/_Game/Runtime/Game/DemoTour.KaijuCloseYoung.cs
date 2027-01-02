using System.Collections;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart young-close: the egg, the baby out of it and the young kaiju that walks the map, each a few steps before the lens in third
    /// person and once from above. Nothing to switch: lay the film of an older build beside it.
    /// </summary>
    public sealed partial class DemoTour
    {
        IEnumerator YoungCloseStops()
        {
            if (!InSandbox()) { Miss("close-egg", "no match to film it in"); yield break; }
            yield return ReadyEgg(TeamId.Crimson);
            double ex = World.Map.Shrine.X, ez = World.Map.Shrine.Z;
            CameraView? was = GroundView.ViewOverride;
            try
            {
                StandAt(0, ex + 1, ez + 4.5);
                yield return Until(() => false, 1);
                yield return Shoot("close-egg-above", () => !World.Match.Hatched, "it has hatched");
                yield return LookFromBehind(ex, ez);
                yield return Shoot("close-egg-third", () => !World.Match.Hatched, "it has hatched");
                if (DemoHooks.CorruptionOpen(World)) yield return Press("kaiju.hatch", "HATCH NOW");
                yield return Until(() => World.Match.Hatched, 5);
                double from = World.Match.Time;
                bool hatched = World.Match.Hatched;
                foreach (double since in new[] { 2.0, 4.0, 6.0 })
                {
                    yield return Until(() => LookAlong(World.Match.Time - from >= since), 8);
                    HatchWalk.Shown(World, Driver.Alpha, out double x, out double z);
                    StandAt(0, x + 0.5, z + 3.2);
                    yield return LookFromBehind(x, z);
                    yield return Shoot($"close-baby-{since:0}", () => hatched, "it did not hatch");
                }
                LetLookGo(was);

                JuvenileDemoState young = DemoHooks.YoungKaiju(World);
                yield return Until(() => young != null && young.Present && JuvenileView.Shown, 30);
                if (young == null || !JuvenileView.Shown) { Miss("close-young", "there is no young kaiju in this match"); yield break; }
                StandAt(0, young.X + 3.5, young.Z + 3.5);
                yield return Until(() => false, 1);
                yield return Shoot("close-young-above", () => JuvenileView.Shown, "it is away");
                foreach ((string side, double dx, double dz) in new[] { ("front", 0.5, 3.0), ("beside", 3.0, 0.5) })
                {
                    StandAt(0, young.X + dx, young.Z + dz);
                    yield return LookFromBehind(young.X, young.Z);
                    yield return Shoot("close-young-" + side, () => JuvenileView.Shown, "it is away");
                }
            }
            finally { LetLookGo(was); }
        }
    }
}
