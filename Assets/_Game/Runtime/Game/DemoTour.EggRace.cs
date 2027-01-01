using System.Collections;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View;
using CriticalMass.Sim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart egg-race: who is winning the egg, as a player sees it: early, while the lead flips and flips back, in the last ten
    /// seconds and when it flips in them, then the box after the hatch; from above, then again in third person. At the end of the first match
    /// the last minute. Without and with -eggRace the names are the same: compare-films.py egg-race egg-race-on.
    /// </summary>
    public sealed partial class DemoTour
    {
        IEnumerator EggRaceStops()
        {
            foreach (bool third in new[] { false, true })
            {
                string name = third ? "race-third" : "race-above";
                if (third) yield return FreshMatch();
                if (!InSandbox()) { Miss(name, "no match to film it in"); yield break; }
                yield return RaceOnce(name, third);
                if (!third) yield return LastMinuteStop();
            }
        }

        /// <summary>For the film only: a load of food for the egg, by the rules' own way.</summary>
        static void Meal(TeamId side, int pieces) => SimResources.ApplyDelivery(World, side, CarryKind.Biomass, pieces);

        static KaijuState Leaning => Kaiju.ResolveHatch(World.Match);

        IEnumerator RaceOnce(string name, bool third)
        {
            yield return Press("roster.others", "CLEAR");   // nobody else feeds it
            double at = World.Config.HatchSeconds, ex = World.Map.Shrine.X, ez = World.Map.Shrine.Z, px = ex - 1, pz = ez + MomentStand;
            CameraView? was = GroundView.ViewOverride;
            _lens = FindAnyObjectByType<CameraFollowTarget>();
            try
            {
                StandAt(0, px, pz);
                if (third)
                {
                    GroundView.ViewOverride = CameraView.ThirdPerson;
                    yield return Until(() => GroundView.ActiveView == CameraView.ThirdPerson, 3);
                    if (GroundView.Current != null) GroundView.Current.Aim(GroundCamera.YawToward(px, pz, ex, ez, 0), 8);
                }
                else if (_lens != null) _lens.CutHome();
                yield return Until(() => World.Match.Time >= 14, 20);   // the box and the news are there
                yield return Shoot(name + "-nobody", () => !World.Match.Hatched, "it has hatched already");
                Meal(TeamId.Azure, 12);
                Meal(TeamId.Crimson, 5);
                yield return Until(() => false, 1);
                yield return Shoot(name + "-early", () => Leaning == KaijuState.Azure, "it leans to " + Leaning);

                yield return BeginClip(name + "-flip");
                yield return Until(() => false, 1);
                Meal(TeamId.Crimson, 10);
                yield return Until(() => false, 0.8);
                yield return Shoot(name + "-flipping", () => Leaning == KaijuState.Crimson, "it leans to " + Leaning);
                yield return Until(() => false, 4);
                yield return Shoot(name + "-flipped", () => Leaning == KaijuState.Crimson, "it leans to " + Leaning);
                Meal(TeamId.Azure, 9);
                yield return Until(() => false, 4);
                EndClip();

                yield return Until(() => World.Match.Hatched || at - World.Match.Time <= 11, at, true);
                StandAt(0, px, pz);
                yield return BeginClip(name + "-last-ten");
                yield return Until(() => World.Match.Hatched || at - World.Match.Time <= 8.5, 4);
                yield return Shoot(name + "-last-ten", () => !World.Match.Hatched && Leaning == KaijuState.Azure, "it leans to " + Leaning);
                yield return Until(() => World.Match.Hatched || at - World.Match.Time <= 5, 5);
                Meal(TeamId.Crimson, 12);
                yield return Until(() => World.Match.Hatched || at - World.Match.Time <= 4, 3);
                yield return Shoot(name + "-last-flip", () => !World.Match.Hatched && Leaning == KaijuState.Crimson, "it leans to " + Leaning);
                yield return Until(() => World.Match.Hatched, 8);
                yield return Until(() => false, 6);
                yield return Shoot(name + "-hatched", () => World.Kaiju.State == KaijuState.Crimson, "it is " + World.Kaiju.State);
                EndClip();
            }
            finally { GroundView.ViewOverride = was; }
        }

        IEnumerator LastMinuteStop()
        {
            double end = World.Config.MatchSeconds;
            yield return Up();
            StandAt(0, World.Map.Hill.X, World.Map.Hill.Z);
            yield return Until(() => end - World.Match.Time <= 64, end, true);
            yield return Until(() => end - World.Match.Time <= 58.5, 7);
            yield return Shoot("last-minute", () => DemoMessages.Text == LastMinute.Words, "the line says: " + DemoMessages.Text);
        }
    }
}
