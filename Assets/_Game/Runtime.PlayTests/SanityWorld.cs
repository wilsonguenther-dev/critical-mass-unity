using System;
using System.Collections;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using AnimLod = CriticalMass.Runtime.View.Anim.AnimLod;
using Object = UnityEngine.Object;

namespace CriticalMass.Runtime.PlayTests
{
    /// <summary>
    /// ci/playmode-triage (P-04): wall-clock WAIT budgets in PlayMode tests (how long a navigation or load may take), scaled
    /// for slow machines. The Mac gate passes nothing (scale 1, budgets unchanged); unity-ci.yml passes
    /// <c>-cmTestTimeScale 4</c> because a 4-core GitHub runner frames several times slower than the owner's Mac. Only for
    /// waits whose length is not what the test checks; a product promise ("results within a second") is never scaled.
    /// </summary>
    internal static class TestClock
    {
        static float? _scale;

        public static float Scale
        {
            get
            {
                if (_scale.HasValue) return _scale.Value;
                float s = 1f;
                string[] args = Environment.GetCommandLineArgs();
                for (int i = 0; i + 1 < args.Length; i++)
                    if (args[i] == "-cmTestTimeScale" &&
                        float.TryParse(args[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) && v >= 1f)
                        s = v;
                _scale = s;
                return s;
            }
        }

        /// <summary>A wait budget in wall seconds on this machine.</summary>
        public static float Budget(float seconds) => seconds * Scale;
    }

    /// <summary>
    /// Gameplay sanity suite: the real Boot game with the wall clock stopped (TimeScale 0, as SmokeTests and
    /// HumanInputPlayTests), so a test advances exactly the sim ticks it steps and reads the views it would see on screen.
    /// With manual input the HumanInputSource component is disabled (its Update would overwrite the move and aim every
    /// frame) and the test writes its HumanInputState directly; SimDriverBehaviour still fills actor 0's frame from it.
    /// Read-only on the views; it writes the sim only through the input state, World.ForceHatch and Damage.ApplyDamage.
    /// </summary>
    internal sealed class SanityWorld
    {
        public const string BootScene = "Assets/_Game/Scenes/Boot.unity";

        public SimDriverBehaviour Driver;
        public ActorViews Views;
        public HumanInputSource Source;
        public GameHud Hud;
        public World W => Driver.World;
        public GameConfig Cfg => Driver.Config;
        public HumanInputState HumanInput => Source.State;

        /// <summary>
        /// Loads Boot (actor 0 as humanClass when given, through the game flow's own match request), stops the clock and
        /// settles settleSeconds of sim time with no input so the spawn crowd has left the pad.
        /// </summary>
        /// <summary>
        /// b13 r3 (AnimationPass moonwalk noise): the match seed every sanity world plays. QueueMatch without a seed drew
        /// GameFlow.NewSeed() from the wall clock, so every run was a different match (a different crowd and a different
        /// stretch of ground in front of actor 0): NoMoonwalkingInEightDirectionsWithAFixedAim read "moving screen up" 0.103,
        /// 0.234 and 0.261 u/u on the same commit, and "up-left" 0.000, 1.220 and 2.203 u/u. A fixed seed makes every
        /// sanity measurement repeatable; a test that wants another match passes its own seed.
        /// </summary>
        public const int SanitySeed = 4242;

        /// <summary>Set by a test whose run stopped without a word: every step of Load is then logged, so the last line in the log names
        /// what never came back. (A Timeout cannot: it only looks between frames.) Off again in Reset.</summary>
        public static bool Trace;

        public static void Say(string step)
        {
            if (Trace) Debug.Log("[CM.TestStep] " + step);
        }

        public IEnumerator Load(ClassId? humanClass = null, bool manualInput = true, bool autopilot = false, double settleSeconds = 3, int seed = SanitySeed)
        {
            if (humanClass.HasValue)
                GameFlow.QueueMatch(new MatchSetupChoice { Team = TeamId.Azure, Class = humanClass.Value, TeamSize = 16, Pace = 2 }, seed);
            // ci/playmode-triage (P-05): until TimeScale is 0 below, the driver runs the sim on unscaled frame time (Pace 2,
            // up to the tick cap per frame), so the two load frames advanced the world by however long they took: a few
            // ticks on the Mac, dozens on a slow runner, and every sanity test started from a different state there
            // (FacingSanity read 35..156 degrees on the same three samples across runs). A fixed frame time makes the load
            // frames identical on every machine; it is off again once the clock is stopped (and in Reset()).
            Time.captureDeltaTime = 1f / 60f;
            Say("load: the scene");
            SceneManager.LoadScene(BootScene);
            yield return null;
            Say("load: first frame done");
            yield return null;
            Say("load: second frame done, world built in " + CriticalMass.Runtime.View.Dressing.WorldView.BuildProgress.ToString("P0"));
            Driver = Object.FindAnyObjectByType<SimDriverBehaviour>();
            Assert.IsNotNull(Driver, "Boot did not build a SimDriverBehaviour");
            Driver.TimeScale = 0;
            Time.captureDeltaTime = 0f;   // only the load frames need it; the stopped sim clock holds from here
            LoadTick = Driver.World != null ? Driver.World.Tick : -1;
            Driver.HumanAutopilot = autopilot;
            Views = Driver.GetComponent<ActorViews>();
            Source = Driver.GetComponent<HumanInputSource>();
            Hud = Driver.GetComponent<GameHud>();
            Assert.IsNotNull(Views, "Boot did not build ActorViews");
            Assert.IsNotNull(Source, "Boot did not build HumanInputSource");
            if (humanClass.HasValue)
                Assert.AreEqual(humanClass.Value, W.Actors[0].Cls, "the queued match did not make actor 0 a " + humanClass.Value);
            if (manualInput)
            {
                Source.enabled = false;
                Source.State.Reset();
                // ci/playmode-triage (P-01): the test IS the player here, so the human-control watchdog is off too. With
                // the input reader disabled on purpose, HumanControlGuard reports a LOCKOUT error after 2 s of WALL time
                // and its idle autopilot takes actor 0 after 45 s of wall time; both are unscaled clocks that the stopped
                // sim clock does not stop. On the Mac a sanity test finishes inside those 2 s; on a 4-core GitHub runner one
                // synchronous Tick(55) frame took 7.2 s, and RunningRaisesFootfalls / HudShows... failed on the "unhandled"
                // LOCKOUT log. HumanControlPlayTests (which keeps the reader on) still covers the guard.
                HumanControlGuard guard = Driver.GetComponent<HumanControlGuard>();
                if (guard != null) guard.enabled = false;
            }
            Say("load: settling the match");
            if (settleSeconds > 0) Driver.StepTicks((int)Math.Ceiling(settleSeconds * Cfg.SimHz));
            yield return null;
            // fix/builder-strafe-1: since perf/start-hitch-1 (57b693f) ActorViews builds its spare fighter models two per
            // frame after the load instead of all in Start. Under -nographics nothing is ever visible, so a fighter that
            // respawned into a late spare was never evaluated again (FacingSanity, Builder actor 29: "evaluated 3, skipped 19": stale legs
            // from its last Run pose under a StrafeR blend, 45 degrees off). The sim clock is stopped here, so waiting for
            // the spares changes no tick.
            Say("load: waiting for the spare models");
            for (int f = 0; f < 240 && Views.SparesPending; f++) yield return null;
            Sync();
            Say("load: done");
        }

        /// <summary>
        /// Every fighter is posed on every view update (test-only; see Sync): only the game's throttle is off, the models keep
        /// the animator settings the game gave them, so a body the engine would not pose fails here too.
        /// </summary>
        public static void AnimateAll()
        {
            AnimLod.Enabled = false;
        }

        /// <summary>Back to the flow's first-boot state (QueueMatch changed it); call from every TearDown.</summary>
        public static void Reset()
        {
            Trace = false;
            Time.captureDeltaTime = 0f;
            AnimLod.Enabled = true;
            GameFlow.ResetForTests();
        }

        /// <summary>The sim tick at which Load stopped the clock (before the settle): equal on every machine (P-05).</summary>
        public int LoadTick = -1;

        /// <summary>One view update now (the frame's LateUpdate does the same; this lets a test sample every tick).</summary>
        /// <summary>
        /// Sync the views. The PlayMode gate runs -nographics, where no camera renders, so the animation level of detail
        /// (AnimLod) would stop posing every model; the sanity checks measure bones, so the throttle is off here.
        /// </summary>
        public void Sync()
        {
            Views.Sync(0f);
            AnimateAll();
            Views.Sync(0f);
        }

        /// <summary>n sim ticks, the views synced after each (poses advance with sim time).</summary>
        public void Tick(int n = 1)
        {
            for (int i = 0; i < n; i++)
            {
                Driver.StepTicks(1);
                Sync();
            }
        }

        public int Ticks(double seconds) => (int)Math.Ceiling(seconds * Cfg.SimHz);

        // ------------------------------------------------------------------ where things are

        /// <summary>Actor i's sim position as the views draw it (previous to current tick at the driver's alpha).</summary>
        public void SimPos(int i, out double x, out double z)
        {
            double a = Driver.Alpha;
            x = W.PrevX[i] + (W.X[i] - W.PrevX[i]) * a;
            z = W.PrevZ[i] + (W.Z[i] - W.PrevZ[i]) * a;
        }

        public double Ground(double x, double z) => GroundHeight.At(W.Map, x, z);

        public Vector3 WorldPos(int i)
        {
            SimPos(i, out double x, out double z);
            return SimSpace.ToWorld(x, Ground(x, z), z);
        }

        public double Speed(int i) => Math.Sqrt(W.Vx[i] * W.Vx[i] + W.Vz[i] * W.Vz[i]);

        /// <summary>The active imported model drawn for actor i (ActorViews names it "Actor i Key"), or null.</summary>
        public Transform ActorModel(int i)
        {
            string prefix = "Actor " + i + " ";
            Transform root = Views.transform;
            for (int k = 0; k < root.childCount; k++)
            {
                Transform c = root.GetChild(k);
                if (c.gameObject.activeSelf && c.name.StartsWith(prefix, StringComparison.Ordinal)) return c;
            }
            return null;
        }

        /// <summary>The ArtMapping key of actor i's drawn model, or null.</summary>
        public string ActorModelKey(int i)
        {
            Transform m = ActorModel(i);
            return m == null ? null : m.name.Substring(("Actor " + i + " ").Length);
        }

        /// <summary>The active grey-box capsule drawn for actor i, or null.</summary>
        public Transform ActorCapsule(int i)
        {
            string name = "Actor " + i;
            Transform root = Views.transform;
            for (int k = 0; k < root.childCount; k++)
            {
                Transform c = root.GetChild(k);
                if (c.gameObject.activeSelf && c.name == name) return c;
            }
            return null;
        }

        /// <summary>The active hatched Kaiju model (hatchling or adult), or null.</summary>
        public Transform KaijuModel()
        {
            Transform root = Views.transform;
            for (int k = 0; k < root.childCount; k++)
            {
                Transform c = root.GetChild(k);
                if (c.gameObject.activeSelf && (c.name == "Kaiju Adult" || c.name == "Kaiju Hatchling")) return c;
            }
            return null;
        }

        /// <summary>The body renderer (ModelSpec.Meshes[0]) under a model, or null.</summary>
        public static Renderer Body(Transform model, ModelSpec spec)
        {
            if (model == null || spec == null || spec.Meshes.Length == 0) return null;
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(false))
                if (r.name == spec.Meshes[0]) return r;
            return null;
        }

        public static bool HasModel(string key) => key != null && ArtCatalog.Load()?.Find(key) != null;

        // ------------------------------------------------------------------ screen and sim directions

        /// <summary>A sim ground direction (unit) as screen-axis move intent (right, up): the inverse of HumanInputState.Fill.</summary>
        public static void ToScreenIntent(double dx, double dz, out double right, out double up)
        {
            right = dx * HumanInputState.ScreenRightX + dz * HumanInputState.ScreenRightZ;
            up = dx * HumanInputState.ScreenUpX + dz * HumanInputState.ScreenUpZ;
        }

        /// <summary>A screen-axis move intent (right, up) as the sim ground direction HumanInputState.Fill sends.</summary>
        public static void FromScreenIntent(double right, double up, out double dx, out double dz)
        {
            dx = right * HumanInputState.ScreenRightX + up * HumanInputState.ScreenUpX;
            dz = right * HumanInputState.ScreenRightZ + up * HumanInputState.ScreenUpZ;
        }

        /// <summary>Unit sim direction from actor i to the hill centre (open ground for motion tests).</summary>
        public void TowardHill(int i, out double dx, out double dz)
        {
            dx = W.Map.Hill.X - W.X[i];
            dz = W.Map.Hill.Z - W.Z[i];
            double l = Math.Sqrt(dx * dx + dz * dz);
            if (l < 1e-6) { dx = 1; dz = 0; return; }
            dx /= l;
            dz /= l;
        }

        public static string ScreenWord(int eighth)
        {
            switch (((eighth % 8) + 8) % 8)
            {
                case 0: return "screen right";
                case 1: return "screen up-right";
                case 2: return "screen up";
                case 3: return "screen up-left";
                case 4: return "screen left";
                case 5: return "screen down-left";
                case 6: return "screen down";
                default: return "screen down-right";
            }
        }
    }
}
