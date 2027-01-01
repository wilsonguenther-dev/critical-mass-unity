using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Input;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart camera-hands: the third-person camera as a player feels it. Every turn logs how far the camera has come round
    /// after 0.25, 0.5 and 1 s, and is missed when it is not behind him after a second. The player's own view setting is not touched.
    /// </summary>
    public sealed partial class DemoTour
    {
        const double LaneGap = 3;
        const int LaneSpots = 5;

        IEnumerator CameraHandsStops()
        {
            yield return Press("roster.others", "CLEAR");
            yield return Press("roster.enemies", "REMOVE ALL");
            double rx = HumanInputState.ScreenRightX, rz = HumanInputState.ScreenRightZ;
            List<TourPlaces.Spot> lanes = TourPlaces.Rows(World, LaneSpots, LaneGap, rx, rz);
            if (lanes.Count == 0) { Miss("camera-hands", "no open floor to walk along"); yield break; }
            double half = LaneGap * (LaneSpots - 1) * 0.5;
            double x = lanes[0].X - rx * half, z = lanes[0].Z - rz * half, along = GroundCamera.YawToward(0, 0, rx, rz, 0);
            try
            {
                GroundView.ViewOverride = CameraView.ThirdPerson;
                yield return Until(() => GroundView.ActiveView == CameraView.ThirdPerson, 3);
                yield return Shoot("camera-third-person", () => GroundView.ActiveView == CameraView.ThirdPerson, "third person did not come on");
                yield return CameraTurn("camera-turn-45", x, z, along, 45, Key.W, Key.D);
                yield return CameraTurn("camera-turn-90", x, z, along, 90, Key.D);
                yield return CameraTurn("camera-turn-180", x, z, along, 180, Key.S);
                yield return CameraByHand(x, z, along);
                yield return CameraStrafe(x, z, along, rx, rz);
                GroundView.ViewOverride = CameraView.TopDown;
                yield return Until(() => !GroundView.PlayActive, 3);
                yield return Until(() => false, 0.5);
                yield return CameraTopDown(x, z);
            }
            finally
            {
                GroundView.ViewOverride = null;
                SetMoveKeys(false, false, false, false);
                Hold(Key.Comma, false);
                Hold(Key.Period, false);
            }
        }

        static double YawOff(double want) => GroundCamera.DeltaAngle(GroundView.AimYaw, want);

        /// <summary>Turns the camera with the two keys until it looks this way.</summary>
        IEnumerator LookAlong(double yaw)
        {
            int end = World.Tick + (int)(4 * World.Config.SimHz);
            while (Playing && World.Tick < end && Math.Abs(YawOff(yaw)) > 4)
            {
                bool right = YawOff(yaw) > 0;
                if (_down.Contains(Key.Period) != right) Hold(Key.Period, right);
                if (_down.Contains(Key.Comma) == right) Hold(Key.Comma, !right);
                yield return null;
            }
            Hold(Key.Period, false);
            Hold(Key.Comma, false);
            yield return Until(() => false, CameraHands.AfterHandSide + 0.2);   // his hand is long still
        }

        /// <summary>He walks ahead, then another way: along the lane.</summary>
        IEnumerator CameraTurn(string name, double x, double z, double along, double turn, params Key[] keys)
        {
            StandAt(0, x, z);
            yield return LookAlong(along - turn);
            yield return BeginClip(name);
            SetMoveKeys(true, false, false, false);
            yield return Until(() => false, 0.3);
            double from = GroundView.AimYaw;
            SetMoveKeys(Array.IndexOf(keys, Key.W) >= 0, Array.IndexOf(keys, Key.A) >= 0, Array.IndexOf(keys, Key.S) >= 0, Array.IndexOf(keys, Key.D) >= 0);
            var got = new double[3];
            double[] wait = { 0.25, 0.25, 0.5 };
            for (int i = 0; i < 3; i++)
            {
                yield return Until(() => false, wait[i]);
                got[i] = Math.Abs(GroundCamera.DeltaAngle(from, GroundView.AimYaw));
            }
            Debug.Log(string.Format(CultureInfo.InvariantCulture, "{0} {1}: {2:0} degrees after 0.25 s, {3:0} after 0.5 s, {4:0} after 1 s", LogTag, name, got[0], got[1], got[2]));
            yield return Shoot(name + "-after", () => got[2] >= turn * 0.9 && got[2] <= turn + 3, $"the camera came {F(got[2])} of {F(turn)} degrees round in a second");
            SetMoveKeys(true, false, false, false);   // ahead is ahead on the screen he sees now
            yield return Until(() => false, 0.4);
            SetMoveKeys(false, false, false, false);
            EndClip();
        }

        IEnumerator CameraByHand(double x, double z, double along)
        {
            StandAt(0, x, z);
            yield return LookAlong(along);
            yield return BeginClip("camera-by-hand");
            SetMoveKeys(true, false, false, false);
            yield return Until(() => false, 0.4);
            double from = GroundView.AimYaw;
            Hold(Key.Period, true);
            yield return Until(() => false, 0.5);
            Hold(Key.Period, false);
            double right = GroundCamera.DeltaAngle(from, GroundView.AimYaw);
            yield return Until(() => false, 0.3);
            Hold(Key.Comma, true);
            yield return Until(() => false, 0.5);
            Hold(Key.Comma, false);
            double back = GroundCamera.DeltaAngle(from, GroundView.AimYaw);
            SetMoveKeys(false, false, false, false);
            yield return Shoot("camera-by-hand-after", () => right > 30 && Math.Abs(back) < 15, $"{F(right)} degrees to the right, then {F(back)} from where it began");
            EndClip();
        }

        /// <summary>Side to side before an enemy: the camera stays on him.</summary>
        IEnumerator CameraStrafe(double x, double z, double along, double rx, double rz)
        {
            yield return Press("roster.enemy1", "+ WARRIOR");
            int foe = DemoHooks.EnemySlot(World, ClassId.Warrior);
            yield return Until(() => foe >= 0 && World.Actors[foe].Alive, 15);
            if (foe < 0) { Miss("camera-strafe", "no enemy came in"); yield break; }
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            StandAt(0, x + rx * LaneGap, z + rz * LaneGap);
            StandAt(foe, x + rx * 2.4 * LaneGap, z + rz * 2.4 * LaneGap);
            yield return LookAlong(along);
            yield return BeginClip("camera-strafe");
            double from = GroundView.AimYaw, most = 0;
            for (int i = 0; i < 4; i++)
            {
                SetMoveKeys(false, i % 2 == 1, false, i % 2 == 0);
                yield return Until(() => { most = Math.Max(most, Math.Abs(GroundCamera.DeltaAngle(from, GroundView.AimYaw))); return false; }, 0.5);
            }
            SetMoveKeys(false, false, false, false);
            yield return Shoot("camera-strafe-after", () => most < 5, $"the camera swung {F(most)} degrees");
            EndClip();
            if (DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            yield return Press("roster.enemies", "REMOVE ALL");
        }

        /// <summary>The owner's rule: the top-down fight camera never turns, whichever way he walks and whatever his hand does.</summary>
        IEnumerator CameraTopDown(double x, double z)
        {
            StandAt(0, x, z);
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam == null) { Miss("camera-top-down", "no camera"); yield break; }
            yield return BeginClip("camera-top-down");
            float from = cam.transform.eulerAngles.y, most = 0f;
            Hold(Key.Period, true);
            for (int i = 0; i < 4; i++)
            {
                SetMoveKeys(i == 0, i == 1, i == 2, i == 3);
                yield return Until(() => { most = Mathf.Max(most, Mathf.Abs(Mathf.DeltaAngle(from, cam.transform.eulerAngles.y))); return false; }, 0.5);
            }
            Hold(Key.Period, false);
            SetMoveKeys(false, false, false, false);
            yield return Shoot("camera-top-down-after", () => most < 0.1f, $"the camera turned {F(most)} degrees");
            EndClip();
        }
    }
}
