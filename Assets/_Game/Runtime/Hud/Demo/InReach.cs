using System;
using CriticalMass.Runtime.Input;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// Whom an attack pressed now would land on (ReachSign: also if he walks away while I swing). <see cref="Foe"/> is always asked, by the one prompt "In reach: hit now"
    /// (MoveHints). The mark on him in the world waits for the owners' yes, because it changes the look of a fight they approved: <see cref="Default"/> = true is the yes, and
    /// a game started with -inReach has it. Then the line round his whole body is light and thick and comes with a short pop (ActorViews), his ring on the ground is closed
    /// with four points toward him (UnitRings), and the two small corner frames (HitMarker), which stood inside his body, are gone. No sound, no number, one enemy at a time.
    /// </summary>
    public static class InReach
    {
        public const bool Default = false;
        public const string Flag = "-inReach";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => Override ?? _asked;

        /// <summary>The line round him, in pixels at 1080p (every fighter's own is 2 to 3.5): as it comes, and as it stays.</summary>
        public const float PopPx = 8f, LinePx = 4.5f, PopSeconds = 0.14f;
        /// <summary>How light his team's colour gets in it: he stays one of them, and it is not the cream round me.</summary>
        public const float Light = 0.6f;

        static readonly ReachSign Sign = new ReachSign();
        static readonly Func<int, bool> Hidden = CriticalMass.Runtime.View.Fog.FogOfWar.Hides;
        static World _world;
        static int _tick = -1, _me = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _asked = Default || Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));
            _world = null;
            Sign.Forget();
        }

        /// <summary>The enemy my next blow would land on, -1 none. Who does not aim with his own hand (a film's autopilot, a menu) has none.</summary>
        public static int Foe(World w, int me)
        {
            if (w == null || me < 0 || me >= w.ActorCount || !AimAssist.HasAim) { Sign.Forget(); _tick = -1; return -1; }
            if (w != _world || me != _me) { _world = w; _me = me; _tick = -1; Sign.Forget(); }
            if (w.Tick == _tick) return Sign.Foe;
            _tick = w.Tick;
            return Sign.Step(w, me, AimHitTest.FacingFor(w.X[me], w.Z[me], AimAssist.AimX, AimAssist.AimZ, w.Actors[me].Facing), AimAssist.Strength > 0f, Hidden);
        }

        /// <summary>Whom the world marks: nobody while the switch is off.</summary>
        public static int Marked(World w, int me) => On ? Foe(w, me) : -1;

        /// <summary>How thick the line is so many seconds after it came. Pure.</summary>
        public static float LineAt(float age, bool calm) => calm || age >= PopSeconds ? LinePx : Mathf.Lerp(PopPx, LinePx, age / PopSeconds);

        public static Color LineColour(Color team) => new Color(Mathf.Lerp(team.r, 1f, Light), Mathf.Lerp(team.g, 1f, Light), Mathf.Lerp(team.b, 1f, Light), 1f);
    }
}
