using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart falls-feet: the foot of two falls and the rock that hangs beside it: in the match camera, in third person from across the gap, and
    /// from near by outside.
    /// </summary>
    public sealed partial class DemoTour
    {
        /// <summary>How far under its lip the middle of a fall's foot is, with the points of the rock beside it (u).</summary>
        const float FootDown = 4.5f;

        IEnumerator FallsFeetStops()
        {
            WorldView view = FindAnyObjectByType<WorldView>();
            WorldPlan plan = view != null ? view.Plan : null;
            if (plan == null) { Miss("falls-feet", "the world is not dressed"); yield break; }
            yield return Press("roster.others", "CLEAR");
            yield return Press("roster.enemies", "REMOVE ALL");
            List<WaterLight.Pour> falls = WaterLight.Pours(plan, WaterLight.Yaw);
            if (falls.Count < WaterFeet) Miss("falls-feet", falls.Count + " falls face the camera");
            try
            {
                GroundView.ViewOverride = CameraView.ThirdPerson;
                yield return Until(() => GroundView.ActiveView == CameraView.ThirdPerson, 3);
                for (int i = 0; i < falls.Count && i < WaterFeet; i++)
                {
                    string name = "falls-" + (i + 1) + "-third";
                    WaterLight.Pour f = falls[i];
                    if (AcrossFrom(World, f, out PointXZ p)) yield return WaterView(name, p.X, p.Z, f.Lip.x, -f.Lip.z, "the fall and its foot from across the gap");
                    else Miss(name, "no floor across the gap");
                }
            }
            finally { GroundView.ViewOverride = null; }
            yield return Until(() => !GroundView.PlayActive, 3);
            if (_lens == null) _lens = FindAnyObjectByType<CameraFollowTarget>();
            if (_lens == null) { Miss("falls-feet", "no match camera"); yield break; }
            for (int i = 0; i < falls.Count && i < WaterFeet; i++)
            {
                string name = "falls-" + (i + 1);
                Vector3 foot = falls[i].Lip + new Vector3(falls[i].Out.x, 0f, falls[i].Out.y) * 0.8f + Vector3.down * FootDown;
                _lens.SetShot(foot.x, -foot.z, (float)CameraHeading.UnityYaw(CameraHeading.Active));
                yield return Until(() => false, 1);
                yield return Shoot(name + "-above", () => true, "the match camera");
                _lens.SetCloseShot(foot, 20f, 10f);
                yield return Until(() => false, 1);
                yield return BeginClip(name + "-close");
                yield return Until(() => false, 3);
                EndClip();
                yield return Shoot(name + "-close", () => true, "the foot, the mist and the points of the rock");
                _lens.CutHome();
            }
        }

        /// <summary>Floor on the far side of the gap a fall pours into, as straight before it as there is.</summary>
        static bool AcrossFrom(World w, WaterLight.Pour f, out PointXZ at)
        {
            double x = f.Lip.x, z = -f.Lip.z, ox = f.Out.x, oz = -f.Out.y;
            for (int k = 0; k <= 8; k++)
                for (double d = 5; d <= 18; d += 0.5)
                {
                    double side = (k + 1) / 2 * (k % 2 == 0 ? 1.5 : -1.5);
                    at = new PointXZ(x + ox * d - oz * side, z + oz * d + ox * side);
                    if (Stands(w, at.X, at.Z)) return true;
                }
            at = default;
            return false;
        }
    }
}
