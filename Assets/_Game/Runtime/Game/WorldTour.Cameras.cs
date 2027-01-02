using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Atmosphere;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -worldTour -worldCams (with -autoplay): water, a fall, the clouds below the island, the base roofs and the egg, each from one camera
    /// that never moves between builds, day and night, and a short film of what flows. A second launch with a look's own flag
    /// (-worldPolish2, -waterLight, -limeCrystals) writes the same names, so tools/look/compare-films.py lays the two side by side. A build
    /// without that look says SKIPPED and quits: it has nothing to compare. With -stressHill as well, the hill with everybody on it comes
    /// after them; the match then stops some seconds later, so fighters stand elsewhere than in a run without it.
    /// </summary>
    public sealed partial class WorldTour
    {
        public const string CamsFlag = "-worldcams";

        /// <summary>One camera: the point it looks at (Sim units); reach 0 = the match camera itself, else from this far, this steep.</summary>
        public readonly struct Cam
        {
            public readonly string Name;
            public readonly float X, Z, Up, Pitch, Reach;
            public readonly bool Film;
            public Cam(string name, float x, float z, bool film = false, float up = 0f, float pitch = 0f, float reach = 0f)
            { Name = name; X = x; Z = z; Film = film; Up = up; Pitch = pitch; Reach = reach; }
        }

        /// <summary>Do not move these: a picture is only worth something beside the same one of an older build.</summary>
        public static readonly Cam[] FixedCams =
        {
            new Cam("cam-water", 16.5f, 32.3f),
            new Cam("cam-water-near", 16.5f, 32.3f, true, 0.2f, 45f, 8f),
            new Cam("cam-fall", 18f, 28.5f),
            new Cam("cam-fall-near", 18f, 28.5f, true, -1f, 32f, 12f),
            new Cam("cam-clouds-below", 31f, 45f, true),
            new Cam("cam-roofs-azure", 19f, 33f),
            new Cam("cam-roofs-crimson", 93f, 33f),
            new Cam("cam-egg", 56f, 8f),
            new Cam("cam-egg-near", 56f, 8f, false, 1.5f, 28f, 11f),
            new Cam("cam-two-falls", 18.5f, 23f, true),
        };

        /// <summary>After the others, so that their numbers stay: the hill, only with -stressHill, which draws every fighter there.</summary>
        public static Cam CrowdCam => new Cam("cam-hill-crowd", Spots[0].x, Spots[0].z);

        /// <summary>Looks with a launch flag, and the class of this game that has them; a build without the class has no such look.</summary>
        public static readonly (string flag, string type)[] LookFlags =
        {
            ("-worldPolish2", "CriticalMass.Runtime.View.Dressing.WorldPolish2"),
            ("-waterLight", "CriticalMass.Runtime.View.Dressing.WaterLight"),
            ("-bridgeGive", "CriticalMass.Runtime.View.BridgeGive"),
            (Hud.MatchScreenTwo.Flag, "CriticalMass.Runtime.Hud.MatchScreenTwo"),
            (Hud.FirstMinutes.Flag, "CriticalMass.Runtime.Hud.FirstMinutes"),
            (Hud.HillTrail.Flag, "CriticalMass.Runtime.Hud.HillTrail"),
            (View.HealSpot.Flag, "CriticalMass.Runtime.View.HealSpot"),
            (Runtime.Flow.ClassFirst.Flag, "CriticalMass.Runtime.Flow.ClassFirst"),
            (FilmLooks.Egg, "CriticalMass.Runtime.Game.FilmLooks"),
            (FilmLooks.Fear, "CriticalMass.Runtime.Game.FilmLooks"),
            ("-pillarMarks", "CriticalMass.Runtime.View.PillarMarks"),
            ("-groundMarks", "CriticalMass.Runtime.View.Reactions.BattleMarks"),
            ("-ghostBlock", "CriticalMass.Runtime.View.B13.GhostBlock"),
            ("-hitLooks2", "CriticalMass.Runtime.View.HitLooks2"),
            (Backdrop2.Flag, "CriticalMass.Runtime.View.Atmosphere.Backdrop2"),
            (LivingWorld.Flag, "CriticalMass.Runtime.View.Atmosphere.LivingWorld"),
        };

        /// <summary>The kaiju's lime crystals while nobody owns him have a switch for tests only: this flag turns it for the pictures.</summary>
        public const string LimeFlag = "-limeCrystals";
        const string LimeType = "CriticalMass.Runtime.View.Art.KaijuLook", LimeMethod = "SetLimeForTests";

        static bool Cams => Asked(CamsFlag);

        static bool Asked(string flag) => Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, flag, StringComparison.OrdinalIgnoreCase));

        /// <summary>Every look asked for on the command line exists in this build (and the lime one is now on).</summary>
        static bool SwitchesAreHere()
        {
            Assembly game = typeof(WorldTour).Assembly;
            foreach ((string flag, string type) in LookFlags)
            {
                if (!Asked(flag) || game.GetType(type) != null) continue;
                Debug.Log($"{LogTag} cameras SKIPPED: this build has no {flag}");
                return false;
            }
            if (FilmLooks.Unknown(Environment.GetCommandLineArgs()).Count > 0)
            {
                Debug.Log($"{LogTag} cameras SKIPPED: {FilmLooks.WithoutFlag} names a look this build does not have");
                return false;
            }
            if (!Asked(LimeFlag) || FilmLooks.Without(LimeFlag)) return true;
            MethodInfo lime = game.GetType(LimeType)?.GetMethod(LimeMethod, BindingFlags.Public | BindingFlags.Static);
            if (lime == null)
            {
                Debug.Log($"{LogTag} cameras SKIPPED: this build has no lime crystals to switch on");
                return false;
            }
            lime.Invoke(null, new object[] { (bool?)true });
            return true;
        }

        IEnumerator Cameras()
        {
            var cams = new List<Cam>(FixedCams);
            if (AutoplayArgs.Current.StressHill) cams.Add(CrowdCam);
            foreach (Cam c in cams)
            {
                Aim(c);
                foreach (TimeOfDay t in Times)
                {
                    SetTime(t);
                    yield return new WaitForSecondsRealtime(0.8f);
                    yield return new WaitForEndOfFrame();
                    _step++;
                    string id = _step.ToString("00") + "-" + c.Name + "-" + t.ToString().ToLowerInvariant();
                    string why = Picture(Path.Combine(GamePaths.DataDir, "world-" + id + ".png"));
                    Note(id, why == null, why);
                }
                SetTime(TimeOfDay.Day);
                if (c.Film) yield return Flow(c);
            }
        }

        void Aim(in Cam c)
        {
            if (c.Reach <= 0f) { _camera.ClearOverride(); _camera.SetOverride(c.X, c.Z); return; }
            _camera.SetShot(c.X, c.Z, (float)CameraHeading.UnityYaw(CameraHeading.Active));
            _camera.SetCloseShot(SimSpace.ToWorld(c.X, GroundHeight.At(World.Map, c.X, c.Z) + c.Up, c.Z), c.Pitch, c.Reach);
        }

        /// <summary>Three seconds of it by day, 15 pictures a second. The match stands still; water, falls and clouds do not.</summary>
        IEnumerator Flow(Cam c)
        {
            const int Fps = 30, Seconds = 3;
            yield return new WaitForSecondsRealtime(0.5f);
            _step++;
            string id = _step.ToString("00") + "-" + c.Name + "-film", dir = Path.Combine(GamePaths.DataDir, "tour-" + id), why = null;
            Directory.CreateDirectory(dir);
            Time.captureFramerate = Fps;
            for (int f = 0; f < Fps * Seconds && why == null; f++)
            {
                yield return new WaitForEndOfFrame();
                if (f % 2 == 0) why = Picture(Path.Combine(dir, "f" + (f / 2).ToString("000") + ".jpg"));
            }
            Time.captureFramerate = 0;
            Note(id, why == null, why);
        }
    }
}
