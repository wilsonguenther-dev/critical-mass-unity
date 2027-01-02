using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Onboarding;
using CriticalMass.Sim.Core;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>DigLesson on the goal line. It waits for a fight, a kaiju, the news, the guide's jobs, the first half minute and the hill.</summary>
    public static class DigWords
    {
        static readonly DigLesson Lesson = new DigLesson();
        static string _hole, _down, _turn;

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Forget() { Lesson.Forget(); KeysChanged(); }

        internal static void KeysChanged() => _hole = _down = _turn = null;

        /// <summary>Is there room for it now? Pure.</summary>
        public static bool Free(HudState s, double matchTime) =>
            s.HasPlayer && s.Alive && !s.Ended && s.OffHill && !s.InAFight && !s.KaijuNear && !s.Wins && s.CarryAmount <= 0 && matchTime >= GuidedMatch.OneThingFor;

        /// <summary>He stands at a hole with a block in hand: that is the moment for it, whatever else he carries and however young the match is. The dig key does
        /// nothing else then (food is thrown with another); while his tool still digs, the words say to turn it first. Pure.</summary>
        public static bool FreeAtAHole(HudState s) => s.HasPlayer && s.Alive && !s.Ended && !s.InAFight && !s.KaijuNear && !s.Wins;

        /// <summary>One frame: the line, or what a Miner has to know now.</summary>
        internal static string Speak(World w, HudState s, string line, bool quiet, float dt)
        {
            bool room = !quiet && GameSettings.GuideOn && !FirstMinutes.On && DemoHooks.On(w) && DemoMessages.Text == null && DemoGuide.Step != GuideStep.Hatch && !DemoGuide.Quiet;
            bool free = room && Free(s, w.Match.Time);
            DigTell tell = Lesson.Step(w, LocalSeat.Actor, free, DemoPrompts.Ground.Fresh, dt, room && FreeAtAHole(s));
            if (tell == DigTell.None) return line;
            ControlDevice d = ControlBindings.ActiveDevice;
            if (tell == DigTell.Hole) return _hole ??= Hole(d);
            if (Terraform.ModeOf(w, LocalSeat.Actor) == TerraformMode.Place) return _down ??= Block(d, false, true);
            return _turn ??= Block(d, ControlBindings.KeyboardOnly, false);
        }

        public static string Hole(ControlDevice device) => TrialText.FillPlain("Press {DigPlace} to dig a hole: nobody walks over it", device);

        /// <summary>He can carry three, so after the first one his tool still digs (ready = it does not): he has to turn it round first.</summary>
        public static string Block(ControlDevice device, bool keyboardOnly, bool ready) =>
            TrialText.FillPlain("Your block fills a hole: " + (ready ? "press {DigPlace}" : device == ControlDevice.Gamepad ? "press {Switch}, then {DigPlace}"
                : keyboardOnly ? "press " + InputGlyphs.ForAction("SwitchDigPlace").Words + ", then {DigPlace}" : "turn the mouse wheel, then {DigPlace}"), device);
    }
}
