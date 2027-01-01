using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The old hatchling in the corner, as the guide's face. It waits for the owners' yes: <see cref="Default"/> = true is the yes; a
    /// run started with -firstMinutes -guideHatch has him for a film: he speaks the new first minutes, so he needs their switch too. He says the goal line's own words while the goal line hides, and points where
    /// the mark is. In a fight he steps back and the words are on the goal line again, so nothing is ever said in two places. He is
    /// never in the world. After the hatch he says goodbye and is gone for that match.
    /// </summary>
    public static class GuideHatch
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;
        public const string Flag = "-guideHatch";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => (Override ?? _asked) && FirstMinutes.On;

        public const string Hello = "Hi, I'm Hatch. Follow my arrow", Nice = "Nice", ThatsIt = "That's it", NotMe = "Not me. That one's the kaiju", Bye = "You've got it. I'll stay quiet";
        /// <summary>He comes at this second of the first match; a word of praise, and a sentence of his own, stay this long.</summary>
        public const double HelloAt = 1;
        public const float PraiseSeconds = 1.2f, SaySeconds = 4f, NotMeAfter = 6f;

        static bool _met;
        static World _world;
        static GuideStep _was;
        static int _jobs, _praised;
        static float _own, _hatchFor;
        static string _ownWords;
        static bool _notMe;

        /// <summary>The next player has not met him.</summary>
        internal static void NewPlayer() { _met = false; _praised = 0; }

        /// <summary>The words of praise for the n-th finished job, counted from 1. Pure.</summary>
        public static string Praise(int n) => n % 2 == 1 ? Nice : ThatsIt;

        /// <summary>Builds him at loading, so that nothing is built in the match.</summary>
        internal static void Ready(GameObject host)
        {
            if (!On) return;
            MascotGuide m = MascotGuide.Ensure(host);
            if (m == null) return;
            m.AcceptsToggle = false;
            m.SetHint(string.Empty);
        }

        /// <summary>One frame: he says line if he may. What comes back is what is left for the goal line.</summary>
        internal static string Speak(World w, HudState s, string line, UnityEngine.Camera cam, float dt)
        {
            MascotGuide m = On ? MascotGuide.Instance : null;
            if (m == null) return line;
            GuideStep step = DemoGuide.Step;
            if (w != _world || (step == GuideStep.Quiet && _was != GuideStep.Quiet))
            {
                _world = w;
                _jobs = 0;
                _own = _hatchFor = 0f;
                _notMe = false;
                _was = GuideStep.None;
            }
            bool danger = DemoHudWords.Danger(s) != null, over = _was == GuideStep.Hatch && step == GuideStep.None && s.Alive;
            if (step == GuideStep.Quiet && !_met && w.Match.Time >= HelloAt) { _met = true; Own(Hello, (float)(GuidedMatch.QuietFor - HelloAt)); }
            if (DemoGuide.JobsDone > _jobs) { _jobs = DemoGuide.JobsDone; Own(Praise(++_praised), PraiseSeconds); m.React(MascotReaction.Cheer); }
            if (step == GuideStep.Hatch && !danger && !_notMe && (_hatchFor += dt) >= NotMeAfter) { _notMe = true; Own(NotMe, SaySeconds); }
            if (over) { Own(Bye, SaySeconds); m.React(MascotReaction.Proud); }
            _was = step;
            _own = danger ? 0f : Mathf.Max(0f, _own - dt);
            string words = _own > 0f ? _ownWords : step == GuideStep.None || step == GuideStep.Quiet ? string.Empty : line;
            if (words.Length == 0 || !s.Alive) { m.Hide(); return line; }
            m.SayText(words);
            Point(m, w, s, cam);
            // he says it, so the line is empty; while he is stepped back, or says something of his own after the guide, it is not
            return MascotGuide.SteppedBack || step == GuideStep.None ? line : string.Empty;
        }

        /// <summary>A full-screen moment, the knock-out page or the end has the screen.</summary>
        internal static void StepAside() { if (On && MascotGuide.Instance != null) MascotGuide.Instance.Hide(); }

        static void Own(string words, float seconds) { _ownWords = words; _own = seconds; }

        static void Point(MascotGuide m, World w, HudState s, UnityEngine.Camera cam)
        {
            if (cam == null) return;
            Vector3 me = cam.WorldToScreenPoint(SimSpace.ToWorld(s.PlayerX, GroundHeight.At(w.Map, s.PlayerX, s.PlayerZ) + 1.0, s.PlayerZ));
            m.AvoidScreenPoint(me);
            if (!DemoGuide.Ground(w, out double x, out double z)) { m.StopPointing(); return; }
            Vector3 to = cam.WorldToScreenPoint(SimSpace.ToWorld(x, GroundHeight.At(w.Map, x, z) + 1.0, z));
            if (to.z < 0f) to = new Vector3(2f * me.x - to.x, 2f * me.y - to.y, 0f);   // behind the camera the picture is upside down
            m.PointToward(new Vector2(to.x - me.x, to.y - me.y));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _asked = Default || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), Flag) >= 0;
            _world = null;
            _was = GuideStep.None;
            _jobs = 0;
            _own = _hatchFor = 0f;
            _notMe = false;
            NewPlayer();
        }
    }
}
