using System;
using System.Collections;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart hatch-moment: the egg's last half minute and its hatch by its own clock, nobody presses anything. From above for
    /// each side and for a wild one, then once more as a player standing there sees it in third person. Without and with -hatchMoment the
    /// names are the same, so tools/look/compare-films.py lays the two side by side.
    /// </summary>
    public sealed partial class DemoTour
    {
        /// <summary>Seconds of film before the hatch and after it, and how far from the egg the player stands.</summary>
        const double MomentBefore = 31, MomentAfter = 17, MomentStand = 4.5;

        IEnumerator HatchMomentStops()
        {
            bool first = true;
            foreach ((string name, TeamId? side, bool third) in new (string, TeamId?, bool)[]
                { ("egg-azure", TeamId.Azure, false), ("egg-crimson", TeamId.Crimson, false), ("egg-wild", null, false), ("egg-azure-third", TeamId.Azure, true) })
            {
                if (!first) yield return FreshMatch();
                first = false;
                if (!InSandbox()) { Miss(name, "no match to film it in"); yield break; }
                yield return HatchByItself(name, side, third);
            }
        }

        IEnumerator HatchByItself(string name, TeamId? side, bool third)
        {
            yield return ReadyEgg(side);
            double at = World.Config.HatchSeconds;
            yield return Until(() => World.Match.Hatched || at - World.Match.Time <= MomentBefore + 2, at + 60, true);
            if (World.Match.Hatched) { Miss(name, "it had hatched before the film was ready"); yield break; }
            double ex = World.Map.Shrine.X, ez = World.Map.Shrine.Z, px = ex - 1, pz = ez + MomentStand;
            CameraView? was = GroundView.ViewOverride;
            try
            {
                StandAt(0, px, pz);
                if (third)
                {
                    GroundView.ViewOverride = CameraView.ThirdPerson;
                    yield return Until(() => GroundView.ActiveView == CameraView.ThirdPerson, 3);
                    if (GroundView.Current != null) GroundView.Current.Aim(GroundCamera.YawToward(px, pz, ex, ez, 0), 8);
                }
                else HatchShot.Watch(true);
                yield return BeginClip(name);
                foreach (double left in new[] { 20.0, 9.5, 3.4, 0.35 })
                {
                    yield return Until(() => World.Match.Hatched || at - World.Match.Time <= left, MomentBefore + 2);
                    yield return Shoot($"{name}-{left:0}-before", () => !World.Match.Hatched, "it hatched early");
                }
                yield return Until(() => World.Match.Hatched, 4);
                double from = World.Match.Time;
                bool hatched = World.Match.Hatched;
                foreach (double since in new[] { 0.1, 0.5, 1.0, 1.9, 3.2, 6.0 })
                {
                    yield return Until(() => World.Match.Time - from >= since, 8);
                    yield return Shoot($"{name}-{since * 10:00}-after", () => hatched, "it did not hatch");
                }
                yield return Until(() => World.Match.Time - from >= MomentAfter, MomentAfter + 1);
                EndClip();
            }
            finally
            {
                HatchShot.Watch(false);
                GroundView.ViewOverride = was;
            }
            KaijuState want = !side.HasValue ? KaijuState.Berserk : side.Value == TeamId.Azure ? KaijuState.Azure : KaijuState.Crimson;
            yield return Shoot(name + "-whose", () => World.Kaiju.State == want, "it is " + World.Kaiju.State);
        }
    }
}
