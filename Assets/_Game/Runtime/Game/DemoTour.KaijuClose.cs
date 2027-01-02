using System.Collections;
using CriticalMass.Runtime.Camera;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart kaiju-close: the hatched kaiju of each side a few steps before the lens in third person, from the front and from his side,
    /// and from above. Nothing to switch: lay the film of an older build beside it.
    /// </summary>
    public sealed partial class DemoTour
    {
        IEnumerator KaijuCloseStops()
        {
            bool first = true;
            foreach (TeamId side in new[] { TeamId.Azure, TeamId.Crimson })
            {
                string name = side == TeamId.Azure ? "close-azure" : "close-crimson";
                if (!first) yield return FreshMatch();
                first = false;
                if (!InSandbox()) { Miss(name, "no match to film it in"); yield break; }
                yield return ReadyEgg(side);
                if (DemoHooks.CorruptionOpen(World)) yield return Press("kaiju.hatch", "HATCH NOW");
                yield return Until(() => World.Match.Hatched, 5);
                yield return Until(() => false, 9);   // he is out, and awake
                Kaiju k = World.Kaiju;
                KaijuState want = side == TeamId.Azure ? KaijuState.Azure : KaijuState.Crimson;
                CameraView? was = GroundView.ViewOverride;
                try
                {
                    StandAt(0, k.X + 4.5, k.Z + 4.5);
                    yield return Until(() => false, 1);
                    yield return Shoot(name + "-above", () => k.State == want && k.KoIn <= 0, "it is " + k.State);
                    foreach ((string from, double dx, double dz) in new[] { ("front", 0.5, 3.4), ("beside", 3.4, 0.5) })
                    {
                        StandAt(0, k.X + dx, k.Z + dz);
                        yield return LookFromBehind(k.X, k.Z);
                        yield return Shoot(name + "-" + from, () => k.State == want && k.KoIn <= 0, "it is " + k.State);
                    }
                }
                finally { LetLookGo(was); }
            }
        }
    }
}
