using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Input
{
    /// <summary>
    /// The throw button's timing (pure; tests): a tap throws a few units, a hold throws the lot. Nothing leaves the hands before
    /// the button is let go, so the arc on screen is always the throw that will happen.
    /// </summary>
    public sealed class ThrowGesture
    {
        /// <summary>Held this long, the throw takes everything.</summary>
        public const double HoldSeconds = 0.35;

        double _since;

        public bool Down { get; private set; }

        /// <summary>The button is down and has been held long enough for everything.</summary>
        public bool All(double now) => Down && now - _since >= HoldSeconds;

        public void Press(double now)
        {
            Down = true;
            _since = now;
        }

        /// <summary>True when a throw should happen now; all = everything.</summary>
        public bool Release(double now, out bool all)
        {
            all = All(now);
            bool threw = Down;
            Down = false;
            return threw;
        }

        /// <summary>Forget the press without throwing (pause, knock-out, lost focus).</summary>
        public void Cancel() => Down = false;
    }

    /// <summary>
    /// Throwing biomass in a sandbox match: X on the keyboard, B on a controller. Both are free there: X is the arrow layout's
    /// second ability key (K and the right mouse button keep the ability), and B is Guard, which is switched off with the
    /// class moves. HumanInputSource steps this once a frame; the throw goes to the sim as a demo command, never as an
    /// InputFrame field. The HUD and the arc read the public state. Outside a sandbox match none of it does anything.
    /// </summary>
    public static class BiomassThrow
    {
        public const string KeyPath = "<Keyboard>/x", PadPath = "<Gamepad>/buttonEast";

        static readonly ThrowGesture Gesture = new ThrowGesture();
        static bool _could;

        /// <summary>A press counts only when the throw was already allowed a frame earlier: the B that closes the pause menu, the
        /// map or the demo controls must not throw as well (pure; tests).</summary>
        public static bool PressCounts(bool pressed, bool allowedLastFrame) => pressed && allowedLastFrame;

        /// <summary>This is a sandbox match, so the two buttons belong to the throw.</summary>
        public static bool On { get; private set; }
        /// <summary>
        /// Do the pages show the two buttons as the throw's (pure)? In the demo build always (PLAY starts nothing else); else while such a match
        /// runs or is being loaded. mode is that of the last match played and stays after it: back in the menu the page went on
        /// calling X and B the throw's, though they had long been the ability's and the guard's again. flow = the game flow is alive.
        /// </summary>
        public static bool Claims(bool demoBuild, bool on, Flow.MatchMode mode, Flow.FlowState state, bool flow) =>
            demoBuild || on || (flow && mode == Flow.MatchMode.Sandbox && state == Flow.FlowState.Match);

        /// <summary>The button is down with something to throw: draw the arc to (LandX, LandZ).</summary>
        public static bool Aiming { get; private set; }
        /// <summary>Held long enough: letting go throws everything.</summary>
        public static bool All { get; private set; }
        /// <summary>Units that letting go now would throw.</summary>
        public static int Units { get; private set; }
        /// <summary>Letting go now throws it into the egg.</summary>
        public static bool AtTheEgg { get; private set; }
        public static double LandX { get; private set; }
        public static double LandZ { get; private set; }
        /// <summary>Time.unscaledTime of the last press with nothing to throw.</summary>
        public static float EmptyPressAt { get; private set; } = -100f;

        /// <summary>The words for the button on the device in use ("X", "B button").</summary>
        public static string ButtonWords => InputGlyphs.ForPath(ControlBindings.ActiveDevice == ControlDevice.Gamepad ? PadPath : KeyPath).Words;

        /// <summary>This control throws right now, so whatever else is bound to it stays quiet.</summary>
        public static bool Takes(InputControl c) =>
            On && c != null && ((c.device is Keyboard && c.name == "x") || (c.device is Gamepad && c.name == "buttonEast"));

        /// <summary>A key prompt must not name this binding, because the key throws right now.</summary>
        public static bool Takes(string bindingPath) =>
            On && (string.Equals(bindingPath, KeyPath, System.StringComparison.OrdinalIgnoreCase) || string.Equals(bindingPath, PadPath, System.StringComparison.OrdinalIgnoreCase));

        /// <summary>One frame, after the aim is known. pointer = the aim is a chosen ground point (mouse, or the third-person view);
        /// otherwise it is only a direction and the throw goes to full range.</summary>
        internal static void Step(World w, int me, bool mayThrow, bool pointer)
        {
            bool was = On;
            On = w != null && me >= 0 && me < w.ActorCount && DemoHooks.On(w);
            if (On != was) ControlBindings.RedrawPrompts();   // the prompts were drawn before the match ran: one may name X for the ability
            Aiming = All = AtTheEgg = false;
            Units = 0;
            if (!On || !mayThrow || !w.Actors[me].Alive || w.Match.Phase == MatchPhase.Ended)
            {
                Gesture.Cancel();
                _could = false;
                return;
            }
            bool could = _could;
            _could = true;
            Keyboard kb = Keyboard.current;
            Gamepad pad = Gamepad.current;
            double now = Time.unscaledTimeAsDouble;
            if (PressCounts((kb != null && kb.xKey.wasPressedThisFrame) || (pad != null && pad.buttonEast.wasPressedThisFrame), could))
            {
                if (DemoHooks.ThrowUnits(w, me, 0) > 0) Gesture.Press(now);
                else EmptyPressAt = Time.unscaledTime;
            }
            if (!Gesture.Down) return;
            int tap = DemoHooks.Cfg(w).Biomass.TapUnits;
            Target(w, me, pointer, out double x, out double z);
            if ((kb != null && kb.xKey.isPressed) || (pad != null && pad.buttonEast.isPressed))
            {
                All = Gesture.All(now);
                Units = DemoHooks.ThrowUnits(w, me, All ? 0 : tap);
                if (Units <= 0) { Gesture.Cancel(); return; }   // handed in, or taken away, while aiming
                Aiming = true;
                DemoHooks.ThrowLanding(w, me, Units, x, z, out double lx, out double lz);
                AtTheEgg = DemoHooks.ThrowFeeds(w, me, Units, x, z);
                LandX = lx;
                LandZ = lz;
            }
            else if (Gesture.Release(now, out bool all))
                DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.ThrowBiomass, all ? 0 : tap, w.Actors[me].Cls, me, x, z));
        }

        /// <summary>The player's own aim, before aim help bends it toward an enemy. No aim = straight ahead.</summary>
        static void Target(World w, int me, bool pointer, out double x, out double z)
        {
            x = z = double.NaN;
            if (!AimAssist.RawHasAim) return;
            double dx = AimAssist.RawAimX - w.X[me], dz = AimAssist.RawAimZ - w.Z[me], d = System.Math.Sqrt(dx * dx + dz * dz);
            if (!(d > 1e-6)) return;
            double k = pointer ? 1 : DemoHooks.Cfg(w).Biomass.ThrowRange / d;
            x = w.X[me] + dx * k;
            z = w.Z[me] + dz * k;
            UnityEngine.Camera cam = pointer ? UnityEngine.Camera.main : null;
            if (cam == null || w.Match.Hatched) return;
            ShrineDef egg = w.Map.Shrine;
            SimSpace.ToSim(cam.transform.position, out double cx, out double cz);
            double ground = GroundHeight.At(w.Map, w.X[me], w.Z[me]);
            if (!OnTheEgg(x, z, cx, cz, cam.transform.position.y - ground, egg.X, egg.Z, GroundHeight.At(w.Map, egg.X, egg.Z) + View.KaijuMoments.RaisedTop(w.Map, egg.X, egg.Z) - ground + View.KaijuMoments.EggHeight)) return;
            x = egg.X;
            z = egg.Z;
        }

        /// <summary>How thick the egg is for the pointer, u.</summary>
        const double EggThick = 1;

        /// <summary>Is the pointer on the picture of the egg? The egg stands up, so what is seen behind it is ground further away: the line from the
        /// pointer's place on the ground (x, z) to the camera (up over that ground) passes the egg somewhere under its top.</summary>
        public static bool OnTheEgg(double x, double z, double camX, double camZ, double up, double eggX, double eggZ, double top)
        {
            if (!(up > 0) || !(top > 0)) return false;
            double most = System.Math.Min(1, top / up), dx = camX - x, dz = camZ - z, l2 = dx * dx + dz * dz;
            double t = l2 > 1e-9 ? ((eggX - x) * dx + (eggZ - z) * dz) / l2 : 0;
            t = t < 0 ? 0 : t > most ? most : t;
            double ox = x + dx * t - eggX, oz = z + dz * t - eggZ;
            return ox * ox + oz * oz <= EggThick * EggThick;
        }

        /// <summary>Forget a half-made throw (focus lost).</summary>
        internal static void Cancel()
        {
            Gesture.Cancel();
            Aiming = false;
        }

        /// <summary>The seat is gone (match over, back to the menu).</summary>
        public static void Clear()
        {
            Cancel();
            On = _could = false;
            Units = 0;
            EmptyPressAt = -100f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetOnPlay()
        {
            Clear();
            EmptyPressAt = -100f;   // the clock begins again at 0
        }
    }
}
