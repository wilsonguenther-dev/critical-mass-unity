using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart zoom-above -zoomAbove: the view from above at its near end, in the middle and at its far end (ViewZoom): on the hill
    /// with everybody, at the four ends of the map, before the egg, on a bridge, behind a tree, beside the hatched kaiju. Then the player's own
    /// hand on the wheel and on the keys, with the pointer on one place. The log says for every picture how tall a fighter is, and for the hill
    /// what a frame cost.
    /// </summary>
    public sealed partial class DemoTour
    {
        static readonly (string Name, double At)[] ZoomEnds = { ("near", -1), ("middle", 0), ("far", 1) };
        readonly FrameTiming[] _zoomTiming = new FrameTiming[1];

        IEnumerator ZoomAboveStops()
        {
            if (!ViewZoom.On) { Skip("zoom-above", "start with " + ViewZoom.Flag); yield break; }
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam == null) { Miss("zoom-above", "no camera"); yield break; }
            CameraView? was = GroundView.ViewOverride;
            GroundCamera.Basis(360 - World.Config.Render.CameraYawDeg, out double ux, out double uz, out double rx, out double rz);
            try
            {
                GroundView.ViewOverride = CameraView.TopDown;
                yield return Until(() => !GroundView.IsActive, 3);

                foreach ((string end, double at) in ZoomEnds)
                {
                    HillParty();   // the same start for each of the three
                    ViewZoom.Film(at);
                    yield return Until(() => false, 1);
                    yield return Shoot("zoom-hill-" + end, () => Me.Alive, "he is down");
                    yield return ZoomCost("hill, " + end);
                }
                yield return ZoomByHand(ux, uz);

                yield return Press("roster.others", "CLEAR");
                yield return Press("roster.enemies", "REMOVE ALL");
                yield return Up();
                foreach ((string side, double dx, double dz) in new[] { ("top", ux, uz), ("right", rx, rz), ("bottom", -ux, -uz), ("left", -rx, -rz) })
                {
                    if (!Furthest(World, dx, dz, out PointXZ p)) { Miss("zoom-edge-" + side, "nowhere to stand"); continue; }
                    yield return ZoomPlace("edge-" + side, p.X, p.Z);
                }
                if (World.Map.Shrine != null && StandNear(World, World.Map.Shrine.X, World.Map.Shrine.Z + 7, 2.5, out PointXZ egg)) yield return ZoomPlace("egg", egg.X, egg.Z);
                List<TourPlaces.Spot> bridges = TourPlaces.Bridges(World);
                if (bridges.Count > 0) yield return ZoomPlace("bridge", bridges[0].X, bridges[0].Z);
                WorldView view = FindAnyObjectByType<WorldView>();
                bool tree = false;
                if (view != null && view.Plan != null)
                    foreach (WorldPlacement t in view.Plan.Placements)
                    {
                        double x = t.Matrix.m03 + ux * 1.8, z = -t.Matrix.m23 + uz * 1.8;   // it stands between him and the lens
                        if (t.Cat != "tree" || !Stands(World, x, z)) continue;
                        tree = true;
                        yield return ZoomPlace("tree", x, z);
                        break;
                    }
                if (!tree) Miss("zoom-tree", "no tree with room behind it");

                yield return ReadyEgg(TeamId.Azure);
                if (DemoHooks.CorruptionOpen(World)) yield return Press("kaiju.hatch", "HATCH NOW");
                yield return Until(() => World.Match.Hatched, 5);
                yield return Until(() => false, 9);
                if (World.Match.Hatched) yield return ZoomPlace("kaiju", World.Kaiju.X + ux * 3.5, World.Kaiju.Z + uz * 3.5);   // he stands before the player
                else Miss("zoom-kaiju", "it did not hatch");
            }
            finally
            {
                ViewZoom.EndFilm();
                GroundView.ViewOverride = was;
            }
        }

        IEnumerator ZoomPlace(string place, double x, double z)
        {
            foreach ((string end, double at) in ZoomEnds)
            {
                ViewZoom.Film(at);
                StandAt(0, x, z);
                yield return Until(() => false, 1);
                StandAt(0, x, z);
                yield return Shoot("zoom-" + place + "-" + end, () => Me.Alive, "he is down");
                Debug.Log($"{LogTag} zoom {place}, {end}: {ZoomTall()}");
            }
        }

        /// <summary>Everybody who is there, round the hill, the two sides facing each other.</summary>
        static void HillParty()
        {
            foreach (int side in new[] { -1, 1 })
            {
                List<PointXZ> places = TourPlaces.Crowd(World, side, 16);
                int k = 0;
                for (int id = 0; id < World.ActorCount && k < places.Count; id++)
                {
                    if (!World.Actors[id].Alive || DemoHooks.Benched(World, id) || (World.Actors[id].Team == TeamId.Azure) != (side < 0)) continue;
                    StandAt(id, places[k].X, places[k].Z);
                    World.Actors[id].Hp = World.Actors[id].MaxHp;
                    k++;
                }
            }
        }

        /// <summary>The floor that lies furthest this way.</summary>
        static bool Furthest(World w, double dx, double dz, out PointXZ at)
        {
            at = default;
            double best = double.MinValue;
            for (int cz = 0; cz < w.Map.Height; cz++)
                for (int cx = 0; cx < w.Map.Width; cx++)
                {
                    double x = cx + 0.5, z = cz + 0.5, far = x * dx + z * dz;
                    if (far <= best || !Stands(w, x, z)) continue;
                    best = far;
                    at = new PointXZ(x, z);
                }
            return best > double.MinValue;
        }

        /// <summary>How tall the player's fighter stands on a screen of 1080 lines, from feet to head.</summary>
        static string ZoomTall()
        {
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            double y = GroundHeight.At(World.Map, World.X[0], World.Z[0]);
            float feet = cam.WorldToScreenPoint(SimSpace.ToWorld(World.X[0], y, World.Z[0])).y, head = cam.WorldToScreenPoint(SimSpace.ToWorld(World.X[0], y + World.Config.Render.CharacterHeight, World.Z[0])).y;
            return $"{ViewZoom.Now:0.00} of the distance, he is {(head - feet) * 1080f / Mathf.Max(1, cam.pixelHeight):0} px tall at 1080p";
        }

        /// <summary>Two seconds of frames: the middle of their times.</summary>
        IEnumerator ZoomCost(string what)
        {
            var main = new List<double>(256);
            var gpu = new List<double>(256);
            float until = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < until && main.Count < 256)
            {
                yield return null;
                if (FrameTimingManager.GetLatestTimings(1, _zoomTiming) == 0) continue;
                main.Add(_zoomTiming[0].cpuMainThreadFrameTime);
                gpu.Add(_zoomTiming[0].gpuFrameTime);
            }
            main.Sort();
            gpu.Sort();
            string cost = main.Count == 0 ? "no frame times on this machine" : $"main thread {main[main.Count / 2]:0.00} ms, graphics {gpu[gpu.Count / 2]:0.00} ms (middle of {main.Count} frames)";
            Debug.Log($"{LogTag} zoom {what}: {ZoomTall()}; {cost}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
        }

        /// <summary>One clip: the wheel out to the end and a turn more, in by the keys, and back; the pointer rests on one place on the ground and the
        /// log says how far from it he aims.</summary>
        IEnumerator ZoomByHand(double ux, double uz)
        {
            HillParty();
            ViewZoom.Film(0);
            yield return Until(() => false, 0.6);
            yield return BeginClip("zoom-by-hand");
            yield return ZoomAim("middle", ux, uz);
            for (int i = 0; i < ViewZoom.Notches + 1; i++) { Wheel(-1); yield return Until(() => false, 0.25); }
            yield return ZoomAim("far, by the wheel", ux, uz);
            bool far = ViewZoom.Goal == 1;
            for (int i = 0; i < 2 * ViewZoom.Notches + 1; i++) { yield return Tap(Key.Equals); yield return Until(() => false, 0.1); }
            yield return ZoomAim("near, by the keys", ux, uz);
            bool near = ViewZoom.Goal == -1;
            for (int i = 0; i < ViewZoom.Notches; i++) { Wheel(-1); yield return Until(() => false, 0.25); }
            yield return Until(() => false, 1);
            EndClip();
            yield return Shoot("zoom-by-hand", () => far && near && ViewZoom.Goal == 0, $"far {far}, near {near}, at the end {ViewZoom.Goal:0.00}");
        }

        void Wheel(float notches) =>
            InputSystem.QueueStateEvent(_pointer, new MouseState { position = _cursor, scroll = new Vector2(0f, notches) }.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, _left));

        IEnumerator ZoomAim(string at, double ux, double uz)
        {
            yield return Until(() => false, 0.6);
            double x = World.X[0] + ux * 4, z = World.Z[0] + uz * 4;
            MouseAt(x, z);
            yield return Frames(3);
            double level = GroundHeight.At(World.Map, x, z) - GroundHeight.At(World.Map, World.X[0], World.Z[0]);
            double off = AimAssist.RawHasAim ? Math.Sqrt((AimAssist.RawAimX - x) * (AimAssist.RawAimX - x) + (AimAssist.RawAimZ - z) * (AimAssist.RawAimZ - z)) : double.NaN;
            Debug.Log($"{LogTag} zoom aim, {at}: {ZoomTall()}; he aims {off:0.00} u from the place under the pointer (its ground lies {level:0.0} u higher)");
        }
    }
}
