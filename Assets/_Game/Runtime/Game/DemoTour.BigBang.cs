using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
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

        /// <summary>So far up the screen from the row's middle the TNT is thrown, and so far behind that middle he stands.</summary>
        const double BangAhead = 1.5, BangBehind = 2;
        /// <summary>The pictures after the TNT lands, and after the bang, in seconds of the match counted from the tick each was heard: the same
        /// moments in every run, however long a picture takes to save.</summary>
        const double RingAfter = 0.3, FlashAfter = 0.08, NumbersAfter = 0.23, LastAfter = 2.23;

        IEnumerator BangStop(string name, bool third)
        {
            _lens = FindAnyObjectByType<CameraFollowTarget>();
            double rx = HumanInputState.ScreenRightX, rz = HumanInputState.ScreenRightZ, ux = HumanInputState.ScreenUpX, uz = HumanInputState.ScreenUpZ;
            List<TourPlaces.Spot> rows = TourPlaces.Rows(World, 5, 2, rx, rz);
            // The blast's own wall test (SegmentClear, read only), asked before anyone stands there: no wall between the throw and each of the three.
            int walled = rows.RemoveAll(s => BangInTheWay(s, rx, rz, ux, uz) != null);
            if (_lens == null || rows.Count == 0)
            {
                Miss(name, $"no camera or no open floor for five ({walled} places had a wall between)");
                Scene(false, $"{name}: no open floor for five with nothing between the TNT and them ({walled} places had a wall between)");
                yield break;
            }
            yield return Become(ClassId.Demolitions);
            yield return Up();
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            var foes = new List<int>();
            for (int id = 1; id < World.ActorCount; id++)
                if (World.Actors[id].Alive && World.Actors[id].Team != Me.Team && !DemoHooks.Benched(World, id) && !DemoHooks.IsSpare(World, id)) foes.Add(id);
            if (foes.Count < BangPlaces.Length) { Miss(name, foes.Count + " enemies are in this match"); Scene(false, $"{name}: {foes.Count} enemies are in this match"); yield break; }

            // The camera: from above, the clearest of those places; in third person, from behind him at each in turn until nothing stands
            // between the lens and the three (the camera's own test, GroundView.AnythingInWay).
            int inWay = int.MaxValue;
            TourPlaces.Spot at = rows[0];
            if (third)
            {
                _lens.CutHome();
                for (int k = 0; k < rows.Count && k < 6; k++)
                {
                    BangStage(rows[k], foes, rx, rz, ux, uz);
                    yield return LookFromBehind(rows[k].X + BangAhead * ux, rows[k].Z + BangAhead * uz);
                    int n = LensInWay(rows[k].X + BangAhead * ux, rows[k].Z + BangAhead * uz);
                    if (n < inWay) { inWay = n; at = rows[k]; }
                    if (n == 0) break;
                }
            }
            else
            {
                yield return LookClear(rows, 5, 2.5);
                inWay = _inWay;
                at = _spot;
                _lens.CutHome();
            }
            double bx = at.X + BangAhead * ux, bz = at.Z + BangAhead * uz;
            BangStage(at, foes, rx, rz, ux, uz);
            if (third) yield return LookFromBehind(bx, bz);
            Debug.Log($"{LogTag} {name}: thrown at ({F(bx)}, {F(bz)}), {walled} places left out for a wall between, {inWay} things before the lens");
            yield return Until(() => Demolitions.TntWaitTicks(World, 0) == 0, 20);
            yield return BeginClip(name);
            for (int i = 0; i < 6 && !third; i++) { MouseAt(bx, bz); yield return Frames(3); }
            int had = World.EventHead, hurt = -1, landed = -1, banged = -1;
            double lx = bx, lz = bz;
            bool lies = false;
            Me.Facing = Math.Atan2(uz, ux);
            yield return Tap(Key.F);
            bool Heard(bool blast)
            {
                for (; had < World.EventHead; had++)
                {
                    SimEvent e = World.Events[had % World.EventCapacity];
                    if (e.A != 0) continue;
                    if (e.Type == SimEventType.TntLanded && landed < 0) { lies = true; landed = World.Tick; lx = e.X; lz = e.Z; }
                    if (e.Type == SimEventType.Explosion && banged < 0) { hurt = (int)e.Value; banged = World.Tick; }
                }
                return blast ? hurt >= 0 : lies;
            }
            yield return Until(() => Heard(false), 3);
            yield return After(landed, RingAfter);
            yield return Shoot(name + "-ring", () => lies && !Heard(true), "no TNT lies there");
            // where it really lies: the same wall test the blast makes, to each of the three
            string wall = null;
            for (int k = 0; k < BangPlaces.Length && wall == null; k++)
                if (!SegmentClear.Clear(World.Map, lx, lz, World.X[foes[k]], World.Z[foes[k]])) wall = $"a wall between where the TNT lies ({F(lx)}, {F(lz)}) and enemy {k + 1}";
            yield return Until(() => Heard(true), 4);
            yield return After(banged, FlashAfter);
            yield return Shoot(name + "-flash", () => hurt >= 0, "it did not go off");
            yield return After(banged, NumbersAfter);
            yield return Shoot(name + "-numbers", () => hurt == BangPlaces.Length, $"the blast hurt {hurt}");
            yield return After(banged, LastAfter);
            EndClip();
            Scene(hurt == BangPlaces.Length && wall == null && inWay == 0,
                $"{name}: the blast hurt {hurt} of {BangPlaces.Length}, {wall ?? "no wall between"}, {inWay} things before the lens");
        }

        /// <summary>Him behind the throw and the three across it, still and whole; the rest of the other side out at the shrine.</summary>
        static void BangStage(TourPlaces.Spot s, List<int> foes, double rx, double rz, double ux, double uz)
        {
            double bx = s.X + BangAhead * ux, bz = s.Z + BangAhead * uz;
            StandAt(0, s.X - BangBehind * ux, s.Z - BangBehind * uz);
            Whole(0);
            for (int k = 0; k < foes.Count; k++)
            {
                if (k >= BangPlaces.Length) { StandAt(foes[k], World.Map.Shrine.X + 3 * rx, World.Map.Shrine.Z + 3 * rz); continue; }
                StandAt(foes[k], bx + BangPlaces[k] * rx, bz + BangPlaces[k] * rz);
                Whole(foes[k]);
            }
        }

        /// <summary>Null when the TNT thrown from this row's middle has open ground under it and under him and the three, and the blast's
        /// wall test (SegmentClear, read only) finds nothing between him and the throw or between the throw and each of the three; else why.</summary>
        static string BangInTheWay(TourPlaces.Spot s, double rx, double rz, double ux, double uz)
        {
            double bx = s.X + BangAhead * ux, bz = s.Z + BangAhead * uz, px = s.X - BangBehind * ux, pz = s.Z - BangBehind * uz;
            if (!OpenUnder(bx, bz) || !OpenUnder(px, pz)) return "no open ground under the throw or under him";
            if (!SegmentClear.Clear(World.Map, px, pz, bx, bz)) return "a wall between him and the throw";
            for (int k = 0; k < BangPlaces.Length; k++)
            {
                double fx = bx + BangPlaces[k] * rx, fz = bz + BangPlaces[k] * rz;
                if (!OpenUnder(fx, fz)) return $"no open ground under enemy {k + 1}";
                if (!SegmentClear.Clear(World.Map, bx, bz, fx, fz)) return $"a wall between the throw and enemy {k + 1}";
            }
            return null;
        }

        /// <summary>How many things stand between the lens and this place, by the camera's own test.</summary>
        static int LensInWay(double x, double z)
        {
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            return cam != null && GroundView.Current != null ? GroundView.Current.AnythingInWay(cam.transform.position, x, z, 3, 2.5) : 0;
        }

        /// <summary>Until so many match seconds after the tick something was heard (none heard: at once).</summary>
        IEnumerator After(int tick, double seconds)
        {
            if (tick < 0) yield break;
            int end = tick + (int)Math.Round(seconds * World.Config.SimHz);
            yield return Until(() => World.Tick >= end, seconds + 1);
        }
    }
}
