using System.Collections;
using System.Collections.Generic;
using System.IO;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Atmosphere;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -worldTour -backdropCams (with -autoplay): what lies beyond the map, as the third-person camera sees it: from both bases, the hill and
    /// a bridge, looking north, east, south and west, day, dusk and night; then the match camera at the rim, where the land just past the
    /// edge comes into the picture. A second launch with -backdrop2 writes the same names, so tools/look/compare-films.py lays the two
    /// side by side. The camera uses the third-person numbers (FollowCamera), not that mode itself.
    /// </summary>
    public sealed partial class WorldTour
    {
        public const string BackdropCamsFlag = "-backdropcams";

        /// <summary>A place to stand (Sim units).</summary>
        public static readonly (string name, float x, float z)[] Stands =
        {
            ("azure-base", 17.5f, 37.5f), ("crimson-base", 94.5f, 37.5f), ("hill", 56f, 40f), ("bridge", 56f, 26.8f),
        };

        /// <summary>Degrees from north toward east.</summary>
        public static readonly (string name, float yaw)[] Ways = { ("north", 0f), ("east", 90f), ("south", 180f), ("west", 270f) };

        /// <summary>The match camera where the rim of the map is in its picture.</summary>
        public static readonly Cam[] RimCams =
        {
            new Cam("rim-north-west", 9f, 9f), new Cam("rim-north", 56f, 8f), new Cam("rim-west", 8f, 36f), new Cam("rim-east", 104f, 36f),
        };

        static readonly TimeOfDay[] AllTimes = { TimeOfDay.Day, TimeOfDay.Dusk, TimeOfDay.Night };

        static bool BackdropCams => Asked(BackdropCamsFlag);

        bool _stand;
        Vector3 _standAt;
        Quaternion _standTurn;

        void LateUpdate()
        {
            UnityEngine.Camera cam = _stand ? UnityEngine.Camera.main : null;
            if (cam == null) return;
            cam.transform.SetPositionAndRotation(_standAt, _standTurn);
            cam.fieldOfView = FollowCamera.FovDefault;
        }

        IEnumerator Backdrops()
        {
            foreach (Cam c in RimCams)
            {
                Aim(c);
                yield return AtAllTimes(c.Name);
            }
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam == null) { Miss("backdrop", "no main camera"); yield break; }
            Behaviour brain = null;
            foreach (Behaviour b in cam.GetComponents<Behaviour>()) if (b != null && b.GetType().Name == "CinemachineBrain") brain = b;
            if (brain != null) brain.enabled = false;
            float far = cam.farClipPlane, near = cam.nearClipPlane, fov = cam.fieldOfView;
            cam.farClipPlane = Mathf.Max(far, 600f);
            cam.nearClipPlane = 0.1f;
            foreach ((string name, float x, float z) s in Stands)
                foreach ((string name, float yaw) w in Ways)
                {
                    _standTurn = Quaternion.Euler((float)FollowCamera.ThirdPitch, w.yaw, 0f);
                    _standAt = SimSpace.ToWorld(s.x, GroundHeight.At(World.Map, s.x, s.z) + FollowCamera.ThirdPivotHeight, s.z)
                               - _standTurn * Vector3.forward * (float)FollowCamera.ThirdDistance;
                    _stand = true;
                    yield return AtAllTimes("third-" + s.name + "-" + w.name);
                    if (s.name == "hill") yield return Flow(new Cam("third-hill-" + w.name, s.x, s.z, true));
                }
            _stand = false;
            cam.farClipPlane = far;
            cam.nearClipPlane = near;
            cam.fieldOfView = fov;
            if (brain != null) brain.enabled = true;
            WorldBeyond wb = WorldBeyond.Current;
            if (wb != null) Debug.Log($"{LogTag} backdrop2 {(Backdrop2.On ? "on" : "off")}, quality {RenderTier.Level}: near land {wb.Triangles} triangles in {wb.Draws} draws, horizon {wb.HorizonTriangles} in {wb.HorizonDraws}");
        }

        IEnumerator AtAllTimes(string name)
        {
            foreach (TimeOfDay t in AllTimes)
            {
                SetTime(t);
                yield return new WaitForSecondsRealtime(0.8f);
                yield return new WaitForEndOfFrame();
                _step++;
                string id = _step.ToString("00") + "-" + name + "-" + t.ToString().ToLowerInvariant();
                string why = Picture(Path.Combine(GamePaths.DataDir, "world-" + id + ".png"));
                Note(id, why == null, why);
            }
            SetTime(TimeOfDay.Day);
        }
    }
}
