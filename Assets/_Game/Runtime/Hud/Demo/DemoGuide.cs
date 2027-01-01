using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Onboarding;
using CriticalMass.Runtime.Spectator;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The guided first match on screen: the words for GuidedMatch's step (Sim/Demo), shown on the goal line, and the mark at the
    /// screen's edge that shows the way. The first match since the game was started is guided until the egg has hatched; a match
    /// started again before that is guided again. Every match after it is the second match. It only reads the World.
    /// </summary>
    public static class DemoGuide
    {
        static GuidedMatch _guide;
        static bool _firstOver, _egg;
        /// <summary>How long the banner for the last ten seconds of the egg stays.</summary>
        public const float EggWarningSeconds = 2f;
        static bool _told;
        static readonly string[] Lines = new string[(int)GuideStep.BoardHatch + 1];

        /// <summary>What the goal line should talk about; None = the ordinary goal.</summary>
        public static GuideStep Step => _guide == null || Ignored(_guide.Step, _stepSeconds) ? GuideStep.None : _guide.Step;

        /// <summary>The demo controls are an offer, not the goal: after this long without a try the line is the hill's again.</summary>
        public const double OfferSeconds = 20;
        static double _stepSeconds;
        static int _stepTick;
        static GuideStep _stepSeen;

        /// <summary>Has the player let the offer pass? The steps of the guided match itself stay until they are done. Pure.</summary>
        public static bool Ignored(GuideStep s, double seconds) => (s == GuideStep.Board || s == GuideStep.BoardHatch) && seconds >= OfferSeconds;

        /// <summary>How long the step has stood, in match seconds (a pause does not count); a new step starts again.</summary>
        static void Age(World w, bool fresh)
        {
            if (fresh || _guide.Step != _stepSeen || w.Tick < _stepTick) _stepSeconds = 0;
            else _stepSeconds += (w.Tick - _stepTick) / (double)w.Config.SimHz;
            _stepSeen = _guide.Step;
            _stepTick = w.Tick;
        }

        /// <summary>One look at the match, once a frame while the match screen is on.</summary>
        internal static void Tick(SimDriverBehaviour d, World w)
        {
            DemoMessages.KeepFree = false;
            if (d.IsReplay || SpectatorMode.IsSpectating || (d.Request != null && d.Request.Backdrop) || (GameFlow.State != FlowState.Match && GameFlow.State != FlowState.Off)) return;
            _guide ??= new GuidedMatch();
            bool fresh = _guide.IsNew(w);
            if (fresh)
            {
                _guide.Begin(w, _firstOver);
                _told = false;
            }
            _guide.Tick(w, LocalSeat.Actor);
            Age(w, fresh);
            LeadNews.Tick(w);
            _firstOver |= _guide.Over;
            double until = MatchSpeed.ToReal(w.Config.HatchSeconds - w.Match.Time);
            bool egg = !w.Match.Hatched;
            DemoMessages.KeepFree = egg && until > GuidedMatch.EggWarning && until <= GuidedMatch.EggWarning + DemoMessages.BannerGap;
            if (!egg || until < GuidedMatch.EggWarning - EggWarningSeconds) DemoMessages.Drop(EggWarning);   // the box counts on; "in 10" is only true now
            if (_egg && !egg) DemoMessages.DropTips();   // how to feed it is of no use any more
            _egg = egg;
            if (_told || !WarnNow(egg, until)) return;
            _told = true;
            DemoMessages.Say(EggWarning, Urgency.Alarm, EggWarningSeconds, Ui.UiIcons.EggFor(Ui.UiIcons.EggCracking, View.Art.NewKaijuEgg.Purple(w)));
        }

        /// <summary>The banner for the egg's last ten seconds comes with the box's own 10, from the same timer, or not at all. Pure.</summary>
        public static bool WarnNow(bool egg, double until) => egg && until <= GuidedMatch.EggWarning && until > GuidedMatch.EggWarning - EggWarningSeconds;

        /// <summary>Where the step is to be done, for the mark at the screen's edge. False: nowhere, or it has its own mark.</summary>
        public static bool Place(World w, out double x, out double z)
        {
            x = z = 0;
            return Step != GuideStep.None && !_guide.IsNew(w) && _guide.Place(w, LocalSeat.Actor, out x, out z);
        }

        /// <summary>The mark's picture: the tool for it.</summary>
        public static string Picture(ClassId cls, TeamId team)
        {
            int t = team == TeamId.Crimson ? 1 : 0;
            return Step == GuideStep.Gather ? Ui.UiIcons.Biomass : Step == GuideStep.Pillar ? GameHud.DemoAttackIcon((int)cls, t, false) : Ui.UiIcons.Ability[(int)ClassId.Miner, t];
        }

        /// <summary>The match is gone: nothing is left on the line.</summary>
        internal static void Leave() { _guide = null; _egg = DemoMessages.KeepFree = false; }

        /// <summary>The keys were changed or another device is in use.</summary>
        internal static void KeysChanged() => System.Array.Clear(Lines, 0, Lines.Length);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _guide = null; _firstOver = _egg = false; _told = false; _stepTick = 0; _stepSeconds = 0; KeysChanged(); }

        // ---------------------------------------------------------------- the words

        /// <summary>What opens the demo controls on a controller, in words.</summary>
        public const string PadBoard = "D-pad left";
        public const string EggWarning = "The egg hatches in 10";
        /// <summary>The offer to try the demo controls, after the name of the button that opens them.</summary>
        public const string TryCorruption = ": raise corruption to 100 and the kaiju goes wild", TryHatch = ": hatch the egg now. The kaiju will be wild";

        /// <summary>The goal line for a step, or null when the ordinary goal line should show. Each is built once per set of keys.</summary>
        public static string Line(GuideStep s, KaijuState kaiju, TeamId mine)
        {
            if (s == GuideStep.None) return null;
            if (s == GuideStep.Hatch) return Chose(kaiju, mine);
            return Lines[(int)s] ??= Words(s, ControlBindings.ActiveDevice, BiomassThrow.ButtonWords);
        }

        /// <summary>Whose it is, and what to do about it.</summary>
        public static string Chose(KaijuState k, TeamId mine)
        {
            switch (k)
            {
                case KaijuState.Azure: return mine == TeamId.Azure ? "It chose Azure. " + DemoHudWords.StandOnTheHill : "It chose Azure. Keep away from it";
                case KaijuState.Crimson: return mine == TeamId.Crimson ? "It chose Crimson. " + DemoHudWords.StandOnTheHill : "It chose Crimson. Keep away from it";
                case KaijuState.Berserk: return DemoHudWords.KeepOut;
                default: return "It chose nobody";
            }
        }

        /// <summary>The words of a step for a device. throwKey: the throw is not one of the bindable actions.</summary>
        public static string Words(GuideStep s, ControlDevice device, string throwKey)
        {
            switch (s)
            {
                case GuideStep.Pillar: return "Knock over the stone pillar";
                case GuideStep.Follow:   // the crown with its name shows the way
                case GuideStep.Stand:
                case GuideStep.HoldToTheEnd: return DemoHudWords.StandOnTheHill;
                case GuideStep.Gather: return TrialText.Fill("Hold {Interact} at a bush. ", device) + throwKey + " throws it";
                case GuideStep.Throw: return throwKey + " throws it";
                case GuideStep.Feed: return TrialText.Fill("Take biomass to the egg. Hold {Interact}", device);
                // the number keys change the class; a controller has none, and picks it on the demo controls
                case GuideStep.Dig: return TrialText.Fill(device == ControlDevice.Gamepad ? "D-pad left: pick the Miner, then {DigPlace}: dig the bridge away" : "Press 3, then {DigPlace}: dig the bridge away", device);
                case GuideStep.DigNow: return TrialText.Fill("Press {DigPlace}: dig the bridge away", device);
                case GuideStep.Board: return (device == ControlDevice.Gamepad ? PadBoard : "F1") + TryCorruption;
                case GuideStep.BoardHatch: return (device == ControlDevice.Gamepad ? PadBoard : "F1") + TryHatch;
                default: return null;
            }
        }
    }
}
