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
    /// -demoTour -tourPart clear-knot: one of each class in a knot on the hill, then a pair, from above and in third person, everybody standing still, so
    /// that the pictures without and with -clearKnot, -playerOnTop or -findMe show the same moment. The knot comes twice, the second time with the sides changed round the
    /// player. Without the switch it also takes away one thing at a time in the same frame (why-*): what makes the knot hard to read?
    /// </summary>
    public sealed partial class DemoTour
    {
        /// <summary>Where they stand from the player, across and up the screen (u). He is the sixth.</summary>
        static readonly (ClassId Cls, double Right, double Up)[] KnotPlaces =
        {
            (ClassId.Farmer, -1.15, 0.5), (ClassId.Builder, 1.15, 0.35), (ClassId.Demolitions, 0.35, 1.1), (ClassId.Miner, -0.7, -0.95), (ClassId.Healer, 0.95, -0.95),
        };

        PointXZ[] _knotHome = Array.Empty<PointXZ>();   // where everybody was when the match was there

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
            try
            {
                foreach (bool third in new[] { false, true })
                {
                    string at = third ? "third" : "above";
                    if (third) yield return LookFromBehind(World.Map.Hill.X + HumanInputState.ScreenUpX * 4, World.Map.Hill.Z + HumanInputState.ScreenUpZ * 4);
                    else GroundView.ViewOverride = CameraView.TopDown;
                    yield return KnotPicture("knot-" + at + "-six", third, KnotPlaces.Length, false);
                    if (!third && !ClearKnot.On && !PlayerOnTop.On && !FindMe.On) yield return KnotWhy();
                    _slow = 1;
                    yield return KnotPicture("knot-" + at + "-six-changed", third, KnotPlaces.Length, true);
                    _slow = 1;
                    yield return KnotPicture("knot-" + at + "-pair", third, 1, false);
                    _slow = 1;
                }
            }
            finally
            {
                _slow = 1;
                LetLookGo(view);
            }
        }

        /// <summary>The player and the first n of the places; in third person the knot stands before him. The clock stands still when it returns.</summary>
        IEnumerator KnotPicture(string name, bool third, int n, bool changed)
        {
            double ux = HumanInputState.ScreenUpX, uz = HumanInputState.ScreenUpZ, rx = HumanInputState.ScreenRightX, rz = HumanInputState.ScreenRightZ;
            HillDef hill = World.Map.Hill;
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
            void Stand()
            {
                StandAt(LocalSeat.Actor, hill.X, hill.Z);
                for (int k = 0; k < n; k++)
                {
                    double right = KnotPlaces[k].Right, ahead = KnotPlaces[k].Up + (third ? 3.4 : 0);
                    StandAt(who[k], hill.X + rx * right + ux * ahead, hill.Z + rz * right + uz * ahead);
                }
            }
            float until = Time.realtimeSinceStartup + 3f;   // the camera has to arrive
            while (Time.realtimeSinceStartup < until) { Stand(); yield return Frames(2); }
            _slow = 0;
            Stand();
            yield return Frames(4);
            yield return Shoot(name, () => Me.Alive, "he is down");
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
