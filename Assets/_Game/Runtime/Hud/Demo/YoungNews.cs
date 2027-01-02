using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The young kaiju that walks the map looks like a second kaiju, and nothing said what it is. The first time in a match that it is near him and on his screen, in a quiet
    /// moment, the goal line says so, once. What is more urgent makes it wait. Reads the match, writes nothing. Pure; only Speak looks at the game.
    /// </summary>
    public sealed class YoungNews
    {
        /// <summary>True by the rules: its state has no side, it never touches a fighter, and nobody else in the match notices it (DemoHooks.Juvenile.cs; YoungNewsTests, JuvenileTests).</summary>
        public const string Line = "The young kaiju is on nobody's side";
        /// <summary>So long it is read. Cut off before Least it was not read, and comes again; after that it counts.</summary>
        public const float ReadFor = 4f, Least = 2f;
        /// <summary>From here it is near him (u).</summary>
        public const double Near = 12;
        /// <summary>Whoever read it in so many matches of this sitting knows it.</summary>
        public const int Enough = 3;
        /// <summary>The last seconds before the egg opens, before the hill opens and of the match belong to their countdowns.</summary>
        public const double Countdown = DemoHudWords.HotSeconds;

        World _w;
        int _tick, _heard;
        float _read;
        bool _done;

        /// <summary>Another player.</summary>
        public void Forget() { _heard = 0; _read = 0f; _done = false; }

        /// <summary>Nothing is more urgent: he plays, no enemy is near him, no kaiju is after him or stops the points, he is not at the egg with his hands full, and no countdown runs. Pure.</summary>
        public static bool Free(HudState s) =>
            s.HasPlayer && s.Alive && !s.Ended && !s.Wins && !s.InAFight && !s.KaijuNear && !s.WildOnHill && s.KaijuBlocksHill < 0 && s.HillOpensIn <= 0
            && !(s.AtEgg && s.CarryAmount > 0)
            && (s.Hatched || s.NoKaiju || s.UntilHatch > Countdown)
            && (s.FreePlay || s.ClockRemaining > Countdown);

        /// <summary>A point of the picture (0 to 1 each way, depth in front of the lens) where he sees it: not behind him and not on the very edge. Pure.</summary>
        public static bool InSight(Vector3 v) => v.z > 0f && v.x > 0.04f && v.x < 0.96f && v.y > 0.04f && v.y < 0.96f;

        public static bool IsNear(double dx, double dz) => dx * dx + dz * dz <= Near * Near;

        /// <summary>One frame: the line, or what he has to know now. open: the ordinary goal stands there and may give way. met: it is near him and on his screen; that begins the line, and
        /// once begun it is read to its end wherever he looks.</summary>
        public string Step(World w, HudState s, string line, bool open, bool met, float dt)
        {
            // another match, or the same one begun again; a gap in between is no new match, for it is said once
            if (!ReferenceEquals(w, _w) || w.Tick < _tick) { _read = 0f; _done = false; }
            _w = w;
            _tick = w.Tick;
            if (_done || _heard >= Enough) return line;
            if (!open || !Free(s))
            {
                if (_read >= Least) Told();
                else _read = 0f;
                return line;
            }
            if (_read <= 0f && !met) return line;
            _read += dt;
            if (_read >= ReadFor) Told();
            return Line;
        }

        void Told()
        {
            _done = true;
            _heard++;
        }

        // ---------------------------------------------------------------- the one on the screen

        static readonly YoungNews Mine = new YoungNews();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void NewPlayer() => Mine.Forget();

        /// <summary>ordinary: no other sentence has taken the goal line in this frame. While the demo controls are open its name stands over it (JuvenileHud).</summary>
        internal static string Speak(World w, HudState s, string line, bool ordinary, UnityEngine.Camera cam, float dt)
        {
            GuideStep step = DemoGuide.Step;
            bool open = ordinary && GameSettings.GuideOn && !FirstMinutes.On && DemoHooks.On(w) && DemoMessages.Text == null && !DemoHud.PanelOpen && !DemoGuide.OneThing && !DemoGuide.OnTheJob
                && step != GuideStep.Quiet && step != GuideStep.Who && step != GuideStep.Hatch;
            return Mine.Step(w, s, line, open, open && Met(w, s, cam), dt);
        }

        static bool Met(World w, HudState s, UnityEngine.Camera cam)
        {
            if (!s.HasPlayer || cam == null || !JuvenileView.Shown) return false;
            int me = LocalSeat.Actor;
            return IsNear(JuvenileView.DrawnX - w.X[me], JuvenileView.DrawnZ - w.Z[me]) && InSight(cam.WorldToViewportPoint(JuvenileView.Top + Vector3.down * (JuvenileModel.HeightU * 0.5f)));
        }
    }
}
