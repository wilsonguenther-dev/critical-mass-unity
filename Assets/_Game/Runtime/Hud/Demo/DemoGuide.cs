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
        static readonly string[] Lines = new string[(int)GuideStep.HoldToTheEnd + 1];

        /// <summary>What the goal line should talk about; None = the ordinary goal.</summary>
        public static GuideStep Step => _guide == null ? GuideStep.None : _guide.Step;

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
        internal static void KeysChanged()
        {
            System.Array.Clear(Lines, 0, Lines.Length);
            _noUse = _feed = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _guide = null; _firstOver = _egg = false; _told = false; KeysChanged(); }

        // ---------------------------------------------------------------- the words

        public const string EggWarning = "The egg hatches in 10";

        static string _noUse, _feed;

        /// <summary>For whoever holds biomass no egg can take any more.</summary>
        public static string NoUse => _noUse ??= NoUseWords(BiomassThrow.ButtonWords);
        public static string NoUseWords(string throwKey) => "Nothing eats this now. " + throwKey + " drops it";

        /// <summary>Empty hands and an egg to feed: the same words as the Farmer's tip.</summary>
        public static string FeedTheEgg => _feed ??= FeedWords(ControlBindings.ActiveDevice);
        public static string FeedWords(ControlDevice device) => TrialText.Fill(MatchWords.ShortGoals[(int)ClassId.Farmer], device);

        /// <summary>The goal line for a step, or null when the ordinary goal line should show. Each is built once per set of keys.</summary>
        public static string Line(GuideStep s, KaijuState kaiju, TeamId mine)
        {
            if (s == GuideStep.None) return null;
            if (s == GuideStep.Hatch) return Chose(kaiju, mine);
            return Lines[(int)s] ??= Words(s, ControlBindings.ActiveDevice);
        }

        /// <summary>Whose it is, and what to do about it.</summary>
        public static string Chose(KaijuState k, TeamId mine)
        {
            switch (k)
            {
                case KaijuState.Azure: return mine == TeamId.Azure ? "It chose Azure. " + DemoHudWords.StandOnTheHill : "It chose Azure. Keep away from it";
                case KaijuState.Crimson: return mine == TeamId.Crimson ? "It chose Crimson. " + DemoHudWords.StandOnTheHill : "It chose Crimson. Keep away from it";
                case KaijuState.Berserk: return DemoHudWords.KeepOut;
                default: return "It chose nobody. " + DemoHudWords.StandOnTheHill;
            }
        }

        /// <summary>The words of a step for a device. Never a key of the demo tools, and never what they set.</summary>
        public static string Words(GuideStep s, ControlDevice device)
        {
            switch (s)
            {
                case GuideStep.Pillar: return "Knock over the stone pillar";
                case GuideStep.Follow:   // the crown with its name shows the way
                case GuideStep.Stand:
                case GuideStep.HoldToTheEnd: return DemoHudWords.StandOnTheHill;
                case GuideStep.Gather:
                case GuideStep.Feed: return FeedWords(device);
                case GuideStep.Throw: return DemoHudWords.TakeToTheEgg;   // the prompt below names the throw key
                case GuideStep.DigNow: return TrialText.Fill("Press {DigPlace}: dig the bridge away", device);
                default: return null;
            }
        }
    }
}
