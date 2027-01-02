using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart egg-trail: the way to the egg. The first seconds with empty hands (the hill's mark and, with the switch, the egg's
    /// beside it); a load of ten on his healing spot (stone), by the nearest bulb of his side (grass), and on his walk to the egg (the bridge on
    /// the way); at the egg; then two feeds of his own and a new load: the dots are gone, he knows the way. From above, then in third person.
    /// Without and with -eggTrail the names are the same: compare-films.py egg-trail egg-trail-on. Without the switch the shots only ask
    /// for the load; with it they ask for the dots too.
    /// </summary>
    public sealed partial class DemoTour
    {
        const int TrailLoad = 10;

        static bool TrailDrawn()
        {
            GuideGroundView g = FindAnyObjectByType<GuideGroundView>();
            return g != null && g.PathShown;
        }

        /// <summary>He carries and the egg can be won; with the switch the dots are there too (want), or gone (!want).</summary>
        static bool TrailAsked(bool want) =>
            !World.Match.Hatched && DemoHooks.CarryLoad(World, 0) > 0 && (!EggTrail.On || TrailDrawn() == want);

        IEnumerator TrailLoadUp()
        {
            for (int guard = 0; guard < 20 && DemoHooks.CarryLoad(World, 0) < TrailLoad; guard++) yield return Press("biomass.load", "+10");
            yield return Until(() => false, 0.6);
        }

        IEnumerator EggTrailStops()
        {
            foreach (bool third in new[] { false, true })
            {
                string name = third ? "trail-third" : "trail-above";
                yield return FreshMatch();
                if (!InSandbox()) { Miss(name, "no match to film it in"); yield break; }
                EggTrail.ForgetSitting();   // each pass is a first sitting
                yield return Press("roster.others", "CLEAR");   // nobody else in the pictures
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
                    yield return Until(() => World.Match.Time >= 8, 10);   // past the quiet first seconds
                    yield return Shoot(name + "-marks", () => !World.Match.Hatched && DemoHooks.CarryLoad(World, 0) == 0, "he carries something, or it has hatched");

                    yield return TrailLoadUp();
                    yield return Shoot(name + "-stone", () => TrailAsked(true), "no load, or no dots with one");
                    bool stone = TrailAsked(true);

                    int bulb = -1;
                    double best = double.MaxValue;
                    PointXZ[] nodes = World.Map.BiomassNodes ?? new PointXZ[0];
                    for (int i = 0; i < nodes.Length; i++)
                    {
                        double dx = nodes[i].X - px, dz = nodes[i].Z - pz, d = dx * dx + dz * dz;
                        if (d < best) { best = d; bulb = i; }
                    }
                    List<PointXZ> grass = bulb >= 0 ? TourRoute.Around(World, nodes[bulb].X, nodes[bulb].Z, 1.6, 3) : new List<PointXZ>();
                    if (grass.Count == 0) Miss(name + "-grass", "no ground by a bulb");
                    else
                    {
                        StandAt(0, grass[0].X, grass[0].Z);
                        yield return Until(() => false, 0.8);
                        yield return Shoot(name + "-grass", () => TrailAsked(true), "no load, or no dots with one");
                    }

                    List<PointXZ> egg = NearShrine();
                    foreach (int leg in new[] { 1, 2, 3 })
                    {
                        yield return Go(egg, 3);
                        yield return Shoot(name + "-walk-" + leg, () => TrailAsked(true) || _arrived, "no load, or no dots with one");
                    }
                    yield return Go(egg, 20);
                    yield return Until(() => false, 0.6);
                    yield return Shoot(name + "-at-egg", () => _arrived && DemoHooks.CarryLoad(World, 0) > 0, "he did not get to the egg with his load");
                    Scene(stone && _arrived && DemoHooks.CarryLoad(World, 0) > 0,
                        $"{name}: {(stone ? "a load" + (EggTrail.On ? " and its dots" : "") : "no load" + (EggTrail.On ? ", or no dots with one" : ""))} at the start, {(_arrived ? "at the egg" : "never got to the egg")} with a load of {DemoHooks.CarryLoad(World, 0)}");

                    // two feeds of his own, the way a delivery goes in, then a new load on his healing spot
                    SimResources.ApplyDelivery(World, Me.Team, CarryKind.Biomass, TrailLoad, 0, BiomassType.Plant);
                    yield return Until(() => false, 0.3);
                    SimResources.ApplyDelivery(World, Me.Team, CarryKind.Biomass, TrailLoad, 0, BiomassType.Plant);
                    yield return Until(() => false, 0.3);
                    StandAt(0, px, pz);
                    yield return TrailLoadUp();
                    yield return Shoot(name + "-knows-the-way", () => TrailAsked(false) && (!EggTrail.On || EggTrail.FedThisSitting >= EggTrail.Enough),
                        $"the dots are still there after {EggTrail.FedThisSitting} feeds");
                    EndClip();
                }
                finally { GroundView.ViewOverride = was; }
            }
        }
    }
}
