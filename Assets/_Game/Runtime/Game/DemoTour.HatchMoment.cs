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
        /// <summary>The same for a third-person film: so far to the side and in front of the gate that he comes out between him and the egg.</summary>
        const double ThirdAside = 5, ThirdStand = 13;

        /// <summary>Third person, turned to this place. The camera comes round behind a player by itself, so the look has to be held
        /// (GroundView.AimAt); LetLookGo ends it.</summary>
        IEnumerator LookFromBehind(double x, double z)
        {
            GroundView.ViewOverride = CameraView.ThirdPerson;
            GroundView.AimAt = new Vector2((float)x, (float)z);
            yield return Until(() => GroundView.ActiveView == CameraView.ThirdPerson, 3);
            if (GroundView.Current != null) GroundView.Current.Aim(GroundCamera.YawToward(World.X[0], World.Z[0], x, z, 0), 8);
            yield return Until(() => false, 0.5);
        }

        static void LetLookGo(CameraView? was)
        {
            GroundView.AimAt = null;
            GroundView.ViewOverride = was;
        }

        /// <summary>The film looks where he is drawn: at the egg, then along with him out of the gate.</summary>
        static bool LookAlong(bool done)
        {
            if (!GroundView.AimAt.HasValue) return done;
            double x = World.Map.Shrine.X, z = World.Map.Shrine.Z;
            if (World.Match.Hatched) HatchWalk.Shown(World, Driver.Alpha, out x, out z);
            GroundView.AimAt = new Vector2((float)x, (float)z);
            return done;
        }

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
            double ex = World.Map.Shrine.X, ez = World.Map.Shrine.Z, px = ex - (third ? ThirdAside : 1), pz = ez + (third ? ThirdStand : MomentStand);
            CameraView? was = GroundView.ViewOverride;
            try
            {
                StandAt(0, px, pz);
                if (third) yield return LookFromBehind(ex, ez);
                else HatchShot.Watch(true);
                yield return BeginClip(name);
                foreach (double left in new[] { 20.0, 9.5, 3.4, 0.35 })
                {
                    yield return Until(() => World.Match.Hatched || at - World.Match.Time <= left, MomentBefore + 2);
                    yield return Shoot($"{name}-{left:0}-before", () => !World.Match.Hatched, "it hatched early");
                }
                bool notYet = !World.Match.Hatched;
                yield return Until(() => World.Match.Hatched, 4);
                double from = World.Match.Time;
                bool hatched = World.Match.Hatched;
                Scene(notYet && hatched, $"{name}: {(notYet ? "it did not hatch within 4 s of the last picture before" : "it had hatched before the last picture before")}");
                foreach (double since in new[] { 0.1, 0.5, 1.0, 1.9, 2.9, 4.3, 7.3, 7.9, 8.1, 8.6, 9.2, 10.3, 12.0 })
                {
                    yield return Until(() => LookAlong(World.Match.Time - from >= since), 8);
                    yield return Shoot($"{name}-{since * 10:00}-after", () => hatched, "it did not hatch");
                }
                yield return Until(() => LookAlong(World.Match.Time - from >= MomentAfter), MomentAfter + 1);
                EndClip();
            }
            finally
            {
                HatchShot.Watch(false);
                LetLookGo(was);
            }
            KaijuState want = !side.HasValue ? KaijuState.Berserk : side.Value == TeamId.Azure ? KaijuState.Azure : KaijuState.Crimson;
            yield return Shoot(name + "-whose", () => World.Kaiju.State == want, "it is " + World.Kaiju.State);
        }
    }
}
