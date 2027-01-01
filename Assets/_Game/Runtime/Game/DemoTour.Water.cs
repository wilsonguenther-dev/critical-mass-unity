using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart water: the water from as near as a player gets to it. In third person: every fall from behind its stream, the egg's
    /// water, the end of a bridge, a tree beside the camera. From near by outside: the foot of two falls.
    /// </summary>
    public sealed partial class DemoTour
    {
        const double WaterStep = 0.25;
        const int WaterFalls = 4, WaterFeet = 2;

        /// <summary>Floor he can stand on, with a little room round it.</summary>
        static bool Stands(World w, double x, double z) => TourPlaces.All(w, x, z, 0.5, t => t == Cell.Floor);

        /// <summary>The nearest such place to this one, no further off than reach; false when there is none.</summary>
        static bool StandNear(World w, double x, double z, double reach, out PointXZ at)
        {
            at = default;
            double best = reach * reach;
            bool any = false;
            for (double dz = -reach; dz <= reach; dz += WaterStep)
                for (double dx = -reach; dx <= reach; dx += WaterStep)
                {
                    double d = dx * dx + dz * dz;
                    if (d > best || !Stands(w, x + dx, z + dz)) continue;
                    best = d;
                    any = true;
                    at = new PointXZ(x + dx, z + dz);
                }
            return any;
        }

        /// <summary>He stands there and looks at a place over his shoulder, in the camera a player has.</summary>
        IEnumerator WaterView(string name, double standX, double standZ, double atX, double atZ, string said)
        {
            if (!StandNear(World, standX, standZ, 2.5, out PointXZ p)) { Miss(name, "nowhere to stand"); yield break; }
            StandAt(0, p.X, p.Z);
            Me.Facing = Math.Atan2(atZ - p.Z, atX - p.X);
            yield return LookAlong(GroundCamera.YawToward(p.X, p.Z, atX, atZ, 0));
            StandAt(0, p.X, p.Z);
            yield return Until(() => false, 0.8);
            yield return Shoot(name, () => GroundView.ActiveView == CameraView.ThirdPerson, $"{said}; stands {p.X:0.0} {p.Z:0.0}, looks at {atX:0.0} {atZ:0.0}");
        }

        IEnumerator WaterStops()
        {
            WorldView view = FindAnyObjectByType<WorldView>();
            WorldPlan plan = view != null ? view.Plan : null;
            if (plan == null) { Miss("water", "the world is not dressed"); yield break; }
            yield return Press("roster.others", "CLEAR");
            yield return Press("roster.enemies", "REMOVE ALL");
            List<WaterLight.Pour> falls = WaterLight.Pours(plan, WaterLight.Yaw);
            try
            {
                GroundView.ViewOverride = CameraView.ThirdPerson;
                yield return Until(() => GroundView.ActiveView == CameraView.ThirdPerson, 3);
                for (int i = 0; i < falls.Count && i < WaterFalls; i++)
                {
                    WaterLight.Pour f = falls[i];
                    double x = f.Lip.x, z = -f.Lip.z, ox = f.Out.x, oz = -f.Out.y;
                    yield return WaterView("water-stream-" + (i + 1), x - ox * 3.5 - oz * 1.5, z - oz * 3.5 + ox * 1.5, x, z, "the stream down to the edge");
                }
                if (World.Map.Shrine != null)
                {
                    double x = World.Map.Shrine.X, z = World.Map.Shrine.Z;
                    yield return WaterView("water-egg", x, z + 7, x, z, "the water before the egg");
                    yield return WaterView("water-egg-side", x + 5, z + 4, x, z + 1.5, "the same from the side");
                }
                List<TourPlaces.Spot> bridges = TourPlaces.Bridges(World);
                if (bridges.Count > 0)
                {
                    BridgeWay(bridges[0].X, bridges[0].Z, out double ux, out double uz);
                    yield return WaterView("water-bridge-rail", bridges[0].X - ux * 3, bridges[0].Z - uz * 3, bridges[0].X + ux * 4 - uz, bridges[0].Z + uz * 4 + ux, "one rail on each side, whole");
                }
                yield return WaterTree(plan);
            }
            finally
            {
                GroundView.ViewOverride = null;
                Hold(Key.Comma, false);
                Hold(Key.Period, false);
            }
            yield return Until(() => !GroundView.PlayActive, 3);
            if (_lens == null) _lens = FindAnyObjectByType<CameraFollowTarget>();   // no other part has looked for it when this one runs alone
            if (_lens == null) { Miss("water-foot", "no match camera"); yield break; }
            for (int i = 0; i < falls.Count && i < WaterFeet; i++)
            {
                Vector3 foot = falls[i].Lip + new Vector3(falls[i].Out.x, 0f, falls[i].Out.y) * 0.8f + Vector3.down * 2.5f;
                _lens.SetShot(foot.x, -foot.z, (float)CameraHeading.UnityYaw(CameraHeading.Active));
                _lens.SetCloseShot(foot, 32f, 12f);   // lower, and the next island stands in the way
                yield return Until(() => false, 1);
                yield return BeginClip("water-foot-" + (i + 1));
                yield return Until(() => false, 3);
                EndClip();
                yield return Shoot("water-foot-" + (i + 1), () => true, "the foot ends in cloud");
            }
            _lens.CutHome();
        }

        /// <summary>A tree beside the camera and nearer to it than he is: it is taken out of the way.</summary>
        IEnumerator WaterTree(WorldPlan plan)
        {
            foreach (WorldPlacement p in plan.Placements)
            {
                if (p.Cat != "tree") continue;
                double tx = p.Matrix.m03, tz = -p.Matrix.m23;
                for (int k = 0; k < 16; k++)
                {
                    double a = k * Math.PI / 8, dx = Math.Cos(a), dz = Math.Sin(a);
                    double x = tx + dx * 2.4 - dz * 1.8, z = tz + dz * 2.4 + dx * 1.8;   // he is ahead of it and to one side; the lens stands 4.4 behind him
                    if (!Stands(World, x, z) || !Stands(World, x + dx * 2, z + dz * 2)) continue;
                    yield return WaterView("water-tree-beside", x, z, x + dx * 8, z + dz * 8, p.Piece + " beside the lens");
                    Debug.Log($"{LogTag} {(GroundView.Current != null ? GroundView.Current.FadeVolumes : 0)} things taken out of the way beside {p.Piece}");
                    yield break;
                }
            }
            Miss("water-tree-beside", "no tree with room beside it");
        }
    }
}
