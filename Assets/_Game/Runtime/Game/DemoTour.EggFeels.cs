using System.Collections;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart egg-feels: feeding the egg, as the feeder and everybody round him sees it. A load of ten by the player's side and
    /// one by the other side early on, one in the last half minute, and the hatch by its own clock; from above, then again in third person.
    /// Without and with -eggFeels the names are the same: compare-films.py egg-feels egg-feels-on. A load goes in by the rules' own way
    /// (SimResources.ApplyDelivery) from a fighter standing at the egg, so the pieces have hands to fly from.
    /// </summary>
    public sealed partial class DemoTour
    {
        /// <summary>A load of ten, where the feeder stands (beside the egg, inside its reach) and where the other side's feeder stands.</summary>
        const int FeelsLoad = 10;
        const double FeelsAside = 1, FeelsStand = 2.8, FeelsOtherAside = 1.6, FeelsOtherStand = 2.4;

        IEnumerator EggFeelsStops()
        {
            foreach (bool third in new[] { false, true })
            {
                string name = third ? "feels-third" : "feels-above";
                if (third) yield return FreshMatch();
                if (!InSandbox()) { Miss(name, "no match to film it in"); yield break; }
                yield return FeelsOnce(name, third);
            }
        }

        static string Side(TeamId t) => t == TeamId.Azure ? "azure" : "crimson";

        /// <summary>The moments of one load, as it flies, goes in, is counted and has settled.</summary>
        IEnumerator FeelsShots(string name)
        {
            double was = 0;
            foreach (double at in new[] { 0.2, 0.5, 1.2, 2.5 })
            {
                yield return Until(() => false, at - was);
                was = at;
                yield return Shoot($"{name}-{at * 10:00}", () => !World.Match.Hatched, "it has hatched already");
            }
        }

        /// <summary>A load of ten from fighter id of this side, the way a delivery goes in.</summary>
        static void FeelsFeed(int id, TeamId side) => SimResources.ApplyDelivery(World, side, CarryKind.Biomass, FeelsLoad, id, BiomassType.Plant);

        IEnumerator FeelsOnce(string name, bool third)
        {
            yield return Press("roster.others", "CLEAR");   // nobody else feeds it
            TeamId mine = Me.Team, theirs = mine == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
            double at = World.Config.HatchSeconds, ex = World.Map.Shrine.X, ez = World.Map.Shrine.Z;
            CameraView? was = GroundView.ViewOverride;
            try
            {
                StandAt(0, ex - FeelsAside, ez + FeelsStand);
                if (third) yield return LookFromBehind(ex, ez);
                else { _lens = FindAnyObjectByType<CameraFollowTarget>(); if (_lens != null) _lens.CutHome(); }
                yield return Until(() => World.Match.Time >= 14, 20);
                yield return Shoot(name + "-nobody", () => !World.Match.Hatched, "it has hatched already");

                // the player's own side
                yield return BeginClip(name + "-" + Side(mine));
                StandAt(0, ex - FeelsAside, ez + FeelsStand);
                FeelsFeed(0, mine);
                yield return FeelsShots(name + "-" + Side(mine));
                EndClip();

                // the other side: one of theirs, standing still at the egg
                int other = -1;
                bool[] before = new bool[World.ActorCount];
                for (int i = 1; i < World.ActorCount; i++) before[i] = World.Actors[i].Alive;
                yield return Press("roster.enemies", "ADD ALL");
                yield return Press("roster.freeze", "FROZEN");
                for (int i = 1; i < World.ActorCount && i < before.Length; i++)
                    if (World.Actors[i].Alive && !before[i] && World.Actors[i].Team == theirs) { other = i; break; }
                if (other < 0) Miss(name + "-" + Side(theirs), "no fighter of the other side to feed it");
                else
                {
                    var pad = World.Map.Pads[(int)theirs];
                    for (int i = 1; i < World.ActorCount && i < before.Length; i++)
                        if (i != other && World.Actors[i].Alive && !before[i]) StandAt(i, pad.X, pad.Z);   // the rest out of the picture
                    StandAt(other, ex + FeelsOtherAside, ez + FeelsOtherStand);
                    yield return BeginClip(name + "-" + Side(theirs));
                    yield return Until(() => false, 0.5);
                    FeelsFeed(other, theirs);
                    yield return FeelsShots(name + "-" + Side(theirs));
                    EndClip();
                }
                yield return Press("roster.enemies", "REMOVE ALL");
                yield return Press("roster.freeze", "MOVING");

                // the last half minute
                yield return Until(() => World.Match.Hatched || at - World.Match.Time <= 22, at, true);
                if (World.Match.Hatched) { Miss(name + "-near", "it had hatched before the film was ready"); yield break; }
                StandAt(0, ex - FeelsAside, ez + FeelsStand);
                if (third) yield return LookFromBehind(ex, ez);
                yield return BeginClip(name + "-near");
                yield return Until(() => false, 0.5);
                yield return Shoot(name + "-near-before", () => EggFeels.Near(at - World.Match.Time), "not in the last stretch: " + (at - World.Match.Time));
                FeelsFeed(0, mine);
                yield return FeelsShots(name + "-near");
                EndClip();

                // the hatch, from where the hatch films stand
                yield return Until(() => World.Match.Hatched || at - World.Match.Time <= 4, at, true);
                StandAt(0, ex - (third ? ThirdAside : 1), ez + (third ? ThirdStand : MomentStand));
                if (third) yield return LookFromBehind(ex, ez);
                else HatchShot.Watch(true);
                yield return BeginClip(name + "-hatch");
                yield return Until(() => World.Match.Hatched || at - World.Match.Time <= 0.35, 5);
                yield return Shoot(name + "-hatch-before", () => !World.Match.Hatched, "it hatched early");
                yield return Until(() => World.Match.Hatched, 4);
                Scene(World.Match.Hatched, $"{name}: the egg did not hatch in front of the lens");
                double from = World.Match.Time;
                foreach (double since in new[] { 0.1, 0.5, 1.0, 2.0 })
                {
                    yield return Until(() => LookAlong(World.Match.Time - from >= since), 4);
                    yield return Shoot($"{name}-hatch-{since * 10:00}-after", () => World.Match.Hatched, "it did not hatch");
                }
                yield return Until(() => LookAlong(World.Match.Time - from >= 4), 5);
                EndClip();
            }
            finally
            {
                HatchShot.Watch(false);
                LetLookGo(was);
            }
        }
    }
}
