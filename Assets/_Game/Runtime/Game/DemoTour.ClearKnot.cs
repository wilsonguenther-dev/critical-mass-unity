using System.Collections.Generic;
using System.Collections;
using System;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.B13;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Runtime.View.Fog;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim;
using UnityEngine.InputSystem;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart clear-knot: one of each class in a knot on open ground by the hill, then a pair, from above and in third person, everybody standing
    /// still, so that the pictures without and with -clearKnot, -playerOnTop or -findMe show the same moment. In every picture he holds his shield up and one
    /// friend stands right behind an enemy as the lens sees them, his back to the lens: the back and pack that -clearKnot colours are what tells them apart. The knot comes twice, the second time with the sides changed round the
    /// player. Without the switch it also takes away one thing at a time in the same frame (why-*): what makes the knot hard to read?
    /// </summary>
    public sealed partial class DemoTour
    {
        /// <summary>Where they stand from the player, across and up the screen (u). He is the sixth. The first two are the pair: whichever of them is
        /// an enemy stands before him, the friend KnotBehind further along the line from the lens, so that the enemy is between the lens and the friend.</summary>
        static readonly (ClassId Cls, double Right, double Up)[] KnotPlaces =
        {
            (ClassId.Farmer, 0, 1.2), (ClassId.Builder, 0, 2.15), (ClassId.Demolitions, -1.3, 0.7), (ClassId.Miner, -0.8, -0.9), (ClassId.Healer, 1.25, 0.3),
        };
        /// <summary>How far behind the enemy, along the line from the lens, the friend stands; and how far ahead the knot stands in third person.</summary>
        const double KnotBehind = 0.95, KnotAheadThird = 3.4;

        PointXZ[] _knotHome = Array.Empty<PointXZ>();   // where everybody was when the match was there
        PointXZ _knotAt;   // the middle of the knot: open ground, the same in every run of one map

        IEnumerator ClearKnotStop()
        {
            SimDriverBehaviour was = Driver;
            FogConfig.CaptureOverride = false;   // everybody is drawn
            MatchSetupChoice c = PlayNow.SandboxChoice();   // the match the demo plays: its fighters, its rules, F2
            (c.Team, c.Class) = (TeamId.Azure, ClassId.Warrior);
            GameFlow.BeginMatchWithSeed(c, 7, true);
            bool up() => Driver != null && Driver != was && World != null && GameFlow.State == FlowState.Match && !LoadingScreen.IsOpen && !WorldView.Building && World.Match.Time > 1;
            yield return WaitFor(up, 120f);
            if (!up()) { Miss("clear-knot", "no match began"); yield break; }
            if (!_recorderOn) StartRecorder();
            Follow(Driver);
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(UnityEngine.InputSystem.Key.F2);
            _knotHome = new PointXZ[World.ActorCount];
            for (int id = 0; id < _knotHome.Length; id++) _knotHome[id] = new PointXZ(World.X[id], World.Z[id]);
            CameraView? view = GroundView.ViewOverride;
            GroundView.ViewOverride = CameraView.TopDown;
            yield return Until(() => GroundView.ActiveView == CameraView.TopDown, 3);
            if (!KnotGround(HumanInputState.ScreenRightX, HumanInputState.ScreenRightZ, HumanInputState.ScreenUpX, HumanInputState.ScreenUpZ, out _knotAt))
            {
                Miss("clear-knot", "no open ground for the knot");
                LetLookGo(view);
                yield break;
            }
            try
            {
                foreach (bool third in new[] { false, true })
                {
                    string at = third ? "third" : "above";
                    StandAt(LocalSeat.Actor, _knotAt.X, _knotAt.Z);
                    if (third) yield return LookFromBehind(_knotAt.X + HumanInputState.ScreenUpX * 4, _knotAt.Z + HumanInputState.ScreenUpZ * 4);
                    else GroundView.ViewOverride = CameraView.TopDown;
                    yield return KnotPicture("knot-" + at + "-six", third, KnotPlaces.Length, false);
                    if (!third && !ClearKnot.On && !PlayerOnTop.On && !FindMe.On) yield return KnotWhy();
                    _slow = 1;
                    yield return KnotPicture("knot-" + at + "-six-changed", third, KnotPlaces.Length, true);
                    _slow = 1;
                    yield return KnotPicture("knot-" + at + "-pair", third, 2, false);
                    _slow = 1;
                }
            }
            finally
            {
                _slow = 1;
                Hold(UnityEngine.InputSystem.Key.Q, false);
                LetLookGo(view);
            }
        }

        /// <summary>Open ground for the knot, nearest the hill first: every place of it, from above and in third person, and the friend's place behind the
        /// enemy, on walkable flat ground.</summary>
        static bool KnotGround(double rx, double rz, double ux, double uz, out PointXZ at)
        {
            foreach (TourPlaces.Spot s in TourPlaces.Rows(World, 3, 1.3, rx, rz))
            {
                bool fits = OpenUnder(s.X, s.Z);
                foreach (double lift in new[] { 0, KnotAheadThird })
                    foreach ((ClassId _, double right, double up) in KnotPlaces)
                        fits &= OpenUnder(s.X + rx * right + ux * (up + lift), s.Z + rz * right + uz * (up + lift));
                if (!fits) continue;
                at = new PointXZ(s.X, s.Z);
                return true;
            }
            at = default;
            return false;
        }

        /// <summary>The player and the first n of the places; in third person the knot stands before him. The clock stands still when it returns.</summary>
        IEnumerator KnotPicture(string name, bool third, int n, bool changed)
        {
            double ux = HumanInputState.ScreenUpX, uz = HumanInputState.ScreenUpZ, rx = HumanInputState.ScreenRightX, rz = HumanInputState.ScreenRightZ;
            var who = new int[n];
            var taken = new HashSet<int> { LocalSeat.Actor };
            TeamId mine = World.Actors[LocalSeat.Actor].Team;
            for (int k = 0; k < n; k++)
            {
                bool foe = (k % 2 == 0) != changed;   // his own side and the other by turns
                who[k] = -1;
                for (int id = 0; id < World.ActorCount && who[k] < 0; id++)
                    if (!taken.Contains(id) && World.Actors[id].Alive && World.Actors[id].Cls == KnotPlaces[k].Cls && (World.Actors[id].Team != mine) == foe) who[k] = id;
                if (who[k] >= 0) taken.Add(who[k]);
            }
            for (int k = 0; k < n; k++)   // five fight on each side and bots seldom build: one who is not needed changes his class
            {
                if (who[k] >= 0) continue;
                bool foe = (k % 2 == 0) != changed;
                for (int id = 0; id < World.ActorCount && who[k] < 0; id++)
                    if (!taken.Contains(id) && World.Actors[id].Alive && !DemoHooks.IsSpare(World, id) && (World.Actors[id].Team != mine) == foe) who[k] = id;
                int one = who[k];
                if (one < 0) { Miss(name, "nobody left for the " + KnotPlaces[k].Cls); yield break; }
                taken.Add(one);
                DemoHooks.Queue(World, new DemoCommand(DemoCommandKind.SwitchClass, 0, KnotPlaces[k].Cls, one));
                yield return WaitFor(() => World.Actors[one].Alive && World.Actors[one].Cls == KnotPlaces[k].Cls, 10f);
                if (World.Actors[one].Cls != KnotPlaces[k].Cls) { Miss(name, "no " + KnotPlaces[k].Cls + " on that side"); yield break; }
            }
            for (int id = 0; id < World.ActorCount; id++)   // whoever stood in the picture before goes home
                if (!taken.Contains(id) && id < _knotHome.Length) StandAt(id, _knotHome[id].X, _knotHome[id].Z);
            int me = LocalSeat.Actor, front = -1, back = -1;
            if (n >= 2) (front, back) = World.Actors[who[0]].Team != mine ? (who[0], who[1]) : (who[1], who[0]);
            void Stand()
            {
                double cx = _knotAt.X, cz = _knotAt.Z, lift = third ? KnotAheadThird : 0;
                StandAt(me, cx, cz);
                World.Actors[me].Facing = Math.Atan2(uz, ux);
                for (int k = 2; k < n; k++)
                {
                    double right = KnotPlaces[k].Right, ahead = KnotPlaces[k].Up + lift;
                    StandAt(who[k], cx + rx * right + ux * ahead, cz + rz * right + uz * ahead);
                }
                if (n == 1) StandAt(who[0], cx + rx * KnotPlaces[0].Right + ux * (KnotPlaces[0].Up + lift), cz + rz * KnotPlaces[0].Right + uz * (KnotPlaces[0].Up + lift));
                if (front < 0) return;
                // the enemy before him; the friend right behind the enemy on the line from the lens, his back to it
                double fx = cx + ux * (KnotPlaces[0].Up + lift), fz = cz + uz * (KnotPlaces[0].Up + lift), dx = ux, dz = uz;
                UnityEngine.Camera cam = UnityEngine.Camera.main;
                if (cam != null)
                {
                    SimSpace.ToSim(cam.transform.position, out double lx, out double lz);
                    double len = Math.Sqrt((fx - lx) * (fx - lx) + (fz - lz) * (fz - lz));
                    if (len > 0.5) { dx = (fx - lx) / len; dz = (fz - lz) / len; }
                }
                StandAt(front, fx, fz);
                World.Actors[front].Facing = Math.Atan2(-dz, -dx);
                StandAt(back, fx + dx * KnotBehind, fz + dz * KnotBehind);
                World.Actors[back].Facing = Math.Atan2(dz, dx);
            }
            Hold(UnityEngine.InputSystem.Key.Q, true);   // his shield up: it is raised while the clock still runs
            float until = Time.realtimeSinceStartup + 3f;   // the camera has to arrive
            while (Time.realtimeSinceStartup < until) { Stand(); yield return Frames(2); }
            _slow = 0;
            Stand();
            yield return Frames(4);
            bool shield = View.B17.MovesRead.GuardHeld(World, me), hidden = false;
            UnityEngine.Camera lens = UnityEngine.Camera.main;
            if (front >= 0 && lens != null)
            {
                SimSpace.ToSim(lens.transform.position, out double lx, out double lz);
                hidden = TourChecks.Behind(lx, lz, World.X[front], World.Z[front], World.X[back], World.Z[back], 0.5, 2);
            }
            yield return Shoot(name, () => Me.Alive, "he is down");
            Scene(shield && hidden, $"{name}: shield {(shield ? "up" : "down")}, {(front < 0 ? "no pair" : hidden ? "a friend behind an enemy" : "the friend is not behind the enemy from the lens")}");
        }

        /// <summary>The same stopped frame with one thing taken away: the team colour from above, the line, the ring, the light on the edge, the shadow; and with
        /// two of them in the white of a blow.</summary>
        IEnumerator KnotWhy()
        {
            var fighters = new List<Renderer>();
            foreach (SkinnedMeshRenderer r in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
                if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_LineInside") && r.sharedMaterial.GetColor("_LineInside").a > 0.5f) fighters.Add(r);
            var block = new MaterialPropertyBlock();
            IEnumerator Without(string name, Action<MaterialPropertyBlock> set, Func<Renderer, bool> which = null)
            {
                block.Clear();
                set(block);
                foreach (Renderer r in fighters) if (r != null && (which == null || which(r))) r.SetPropertyBlock(block);
                yield return Frames(3);
                yield return Shoot("why-" + name, () => fighters.Count > 0, "no fighter is drawn");
                foreach (Renderer r in fighters) if (r != null) r.SetPropertyBlock(null);
            }
            yield return Without("no-tint", b => b.SetFloat("_TeamTopTint", 0f));
            yield return Without("no-line", b => { b.SetFloat("_OutlinePx", 0f); b.SetVector("_LineBody", new Vector4(0f, 1f, 0f, 0f)); });
            yield return Without("no-edge-light", b => b.SetFloat("_RimStrength", 0.001f));
            Vector3 me = SimSpace.ToWorld(World.X[LocalSeat.Actor], 0, World.Z[LocalSeat.Actor]), right = UnityEngine.Camera.main.transform.right;
            yield return Without("white-of-a-blow", b => b.SetVector("_HitFlash", View.Anim.HitFeelTuning.HitFlashVector(false)), r => Vector3.Dot(r.bounds.center - me, right) > 0.6f);

            UnitRings rings = FindAnyObjectByType<UnitRings>();
            Transform drawn = rings != null ? rings.transform.Find("Unit Rings") : null;
            Renderer ring = drawn != null ? drawn.GetComponent<Renderer>() : null;
            if (ring != null)
            {
                ring.forceRenderingOff = true;
                yield return Frames(3);
                yield return Shoot("why-no-ring", () => true, "");
                ring.forceRenderingOff = false;
            }
            else Skip("why-no-ring", "no rings are drawn");

            var lights = new List<(Light Light, LightShadows Was)>();
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) lights.Add((l, l.shadows));
            foreach ((Light l, LightShadows _) in lights) l.shadows = LightShadows.None;
            yield return Frames(3);
            yield return Shoot("why-no-shadow", () => lights.Count > 0, "no sun");
            foreach ((Light l, LightShadows s) in lights) l.shadows = s;
            yield return Frames(3);
        }
    }
}
