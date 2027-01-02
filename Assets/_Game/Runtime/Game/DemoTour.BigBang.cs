using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart big-bang: a TNT thrown into three enemies who stand still, one in its middle and one near each edge, from above and then in third
    /// person: the ring while it lies there, the flash, the numbers and what is left of them. Without and with -bigBang the names are the same.
    /// </summary>
    public sealed partial class DemoTour
    {
        /// <summary>Where the three stand from the middle of the throw, across the screen (u). The blast reaches 2.</summary>
        static readonly double[] BangPlaces = { 0, -1.6, 1.6 };

        IEnumerator BigBangStops()
        {
            foreach (bool third in new[] { false, true })
            {
                string name = third ? "big-bang-third" : "big-bang-above";
                yield return FreshMatch();
                if (!InSandbox()) { Miss(name, "no match to film it in"); yield break; }
                CameraView? was = GroundView.ViewOverride;
                try
                {
                    GroundView.ViewOverride = third ? CameraView.ThirdPerson : CameraView.TopDown;
                    yield return Until(() => GroundView.ActiveView == GroundView.ViewOverride, 3);
                    yield return BangStop(name, third);
                }
                finally { LetLookGo(was); }
                if (InSandbox() && DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            }
        }

        IEnumerator BangStop(string name, bool third)
        {
            _lens = FindAnyObjectByType<CameraFollowTarget>();
            double rx = HumanInputState.ScreenRightX, rz = HumanInputState.ScreenRightZ, ux = HumanInputState.ScreenUpX, uz = HumanInputState.ScreenUpZ;
            List<TourPlaces.Spot> rows = TourPlaces.Rows(World, 5, 2, rx, rz);
            if (_lens == null || rows.Count == 0) { Miss(name, "no camera or no open floor for five"); yield break; }
            yield return Become(ClassId.Demolitions);
            yield return Up();
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            var foes = new List<int>();
            for (int id = 1; id < World.ActorCount; id++)
                if (World.Actors[id].Alive && World.Actors[id].Team != Me.Team && !DemoHooks.Benched(World, id) && !DemoHooks.IsSpare(World, id)) foes.Add(id);
            if (foes.Count < BangPlaces.Length) { Miss(name, foes.Count + " enemies are in this match"); yield break; }
            yield return LookClear(rows, 5, 2.5);
            double bx = _spot.X + 1.5 * ux, bz = _spot.Z + 1.5 * uz;
            _lens.CutHome();
            StandAt(0, _spot.X - 2 * ux, _spot.Z - 2 * uz);
            Whole(0);
            for (int k = 0; k < foes.Count; k++)
            {
                if (k >= BangPlaces.Length) { StandAt(foes[k], World.Map.Shrine.X + 3 * rx, World.Map.Shrine.Z + 3 * rz); continue; }
                StandAt(foes[k], bx + BangPlaces[k] * rx, bz + BangPlaces[k] * rz);
                Whole(foes[k]);
            }
            if (third) yield return LookFromBehind(bx, bz);
            yield return Until(() => Demolitions.TntWaitTicks(World, 0) == 0, 20);
            yield return BeginClip(name);
            for (int i = 0; i < 6 && !third; i++) { MouseAt(bx, bz); yield return Frames(3); }
            int had = World.EventHead, hurt = -1;
            bool lies = false;
            yield return Tap(Key.F);
            bool Heard(bool blast)
            {
                for (; had < World.EventHead; had++)
                {
                    SimEvent e = World.Events[had % World.EventCapacity];
                    if (e.A != 0) continue;
                    if (e.Type == SimEventType.TntLanded) lies = true;
                    if (e.Type == SimEventType.Explosion) hurt = (int)e.Value;
                }
                return blast ? hurt >= 0 : lies;
            }
            yield return Until(() => Heard(false), 3);
            yield return Until(() => false, 0.3);
            yield return Shoot(name + "-ring", () => lies && !Heard(true), "no TNT lies there");
            yield return Until(() => Heard(true), 4);
            yield return Until(() => false, 0.08);
            yield return Shoot(name + "-flash", () => hurt >= 0, "it did not go off");
            yield return Until(() => false, 0.15);
            yield return Shoot(name + "-numbers", () => hurt == BangPlaces.Length, $"the blast hurt {hurt}");
            yield return Until(() => false, 2);
            EndClip();
        }
    }
}
