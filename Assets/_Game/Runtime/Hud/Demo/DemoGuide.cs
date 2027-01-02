using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Onboarding;
using CriticalMass.Runtime.Spectator;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The guide on screen: the words for GuidedMatch's step (Sim/Demo), shown on the goal line, and the mark at the screen's edge
    /// that shows the way. Every match is guided until the egg has hatched, whoever played before (GameSettings.GuideOn switches it
    /// off). What the player has done himself in two matches is passed over, until somebody goes back to the title. It only reads the World.
    /// </summary>
    public static class DemoGuide
    {
        static GuidedMatch _guide;
        static readonly GuideMemory Memory = new GuideMemory();
        static bool _egg, _told, _wasOn, _switchFirst;
        /// <summary>How long the banner for the last ten seconds of the egg stays.</summary>
        public const float EggWarningSeconds = 2f;
        /// <summary>The map, the boxes and the player's card come in over this long after the quiet seconds.</summary>
        public const double ComeIn = 0.4;
        /// <summary>Each built once; a set for FirstMinutes off and one for on, because some of the words differ.</summary>
        static readonly string[,] Lines = new string[2, (int)GuideStep.Hatch + 1];
        static readonly string[,] WhoLines = new string[6, 2];
        static World _seen;
        static readonly GoalMark Way = new GoalMark();
        static readonly string[] GoalLines = new string[6];

        /// <summary>He has not done the goal of his class yet and can do it now: then it is his line whenever nothing is more urgent.</summary>
        public static bool GoalOpen { get; private set; }
        /// <summary>He has fed the egg himself in this match.</summary>
        public static bool HasFed => _guide != null && _guide.HasFed;
        /// <summary>This player has once carried DemoHudWords.Armful pieces, in this match or an earlier one.</summary>
        public static bool HasFilled { get; private set; }
        /// <summary>The goal the line on the screen names now; the screen sets it with the line, so the mark never leads elsewhere than the words.</summary>
        public static DemoAsk Goal { get; internal set; }
        /// <summary>The goal the mark is for; None = it is the guide's step that has the mark.</summary>
        public static DemoAsk MarkAsk => HasOwnMark(Step) ? DemoAsk.None : Goal;

        static bool HasOwnMark(GuideStep s) => s == GuideStep.Pillar || s == GuideStep.Bridge || s == GuideStep.Dig || s == GuideStep.ThrowTnt || s == GuideStep.LandTnt || s == GuideStep.ThrowAgain ||
            s == GuideStep.Wall || s == GuideStep.PutBack || s == GuideStep.Stack || s == GuideStep.Friends || s == GuideStep.Heal;

        /// <summary>The step whose ring, arrow and picture the mark has.</summary>
        public static GuideStep MarkStep => MarkAsk == DemoAsk.FeedTheEgg ? GuideStep.Gather : MarkAsk == DemoAsk.OpenTheHillWall ? GuideStep.Pillar : MarkAsk == DemoAsk.HealAFriend ? GuideStep.Heal : Step;

        /// <summary>What the mark is called at the edge of the screen.</summary>
        public static string MarkName => MarkAsk != DemoAsk.None ? DemoMarks.GoalName(MarkAsk) : DemoMarks.GoalName(Step);

        /// <summary>The goal of a class in the words of its tip.</summary>
        public static string GoalLine(ClassId cls) => GoalLines[(int)cls] ??= CriticalMass.Runtime.Onboarding.ClassGoals.Line(cls, ControlBindings.ActiveDevice);

        /// <summary>What the goal line should talk about; None = the ordinary goal.</summary>
        public static GuideStep Step => _guide == null ? GuideStep.None : _guide.Step;

        /// <summary>The first seconds of a match: only his fighter, the score and the clock.</summary>
        public static bool Quiet => Step == GuideStep.Quiet;

        /// <summary>He is being told who he is or does his first job: no tip and no news may take the line.</summary>
        public static bool OnTheJob => _guide != null && _guide.OnTheJob;

        /// <summary>The first half minute, and the hill is the one thing to do: no tip, no news and no other mark.</summary>
        public static bool OneThing => _guide != null && _guide.OneThing;

        /// <summary>How many first jobs he has finished in this match.</summary>
        public static int JobsDone => _guide == null ? 0 : _guide.JobsDone;

        /// <summary>How much of the map, the boxes and the player's card shows, 0 to 1. Pure.</summary>
        public static float Shows(GuideStep s, double matchTime) =>
            s == GuideStep.Quiet ? 0f : s == GuideStep.Who ? Mathf.Clamp01((float)((matchTime - GuidedMatch.QuietFor) / ComeIn)) : 1f;

        /// <summary>One look at the match, once a frame while the match screen is on.</summary>
        internal static void Tick(SimDriverBehaviour d, World w)
        {
            DemoMessages.KeepFree = false;
            GoalOpen = false;
            if (d.IsReplay || SpectatorMode.IsSpectating || (d.Request != null && d.Request.Backdrop) || (GameFlow.State != FlowState.Match && GameFlow.State != FlowState.Off)) return;
            bool on = GameSettings.GuideOn;
            if (on && !_wasOn) { Memory.Forget(); HasFilled = false; FirstLines.NewPlayer(); }   // switched on again: somebody wants to be shown everything
            _wasOn = on;
            if (!on) _guide = null;
            else
            {
                _guide ??= new GuidedMatch();
                if (_guide.IsNew(w)) _guide.Begin(w, Memory, FirstMinutes.On);
                _guide.Tick(w, LocalSeat.Actor, GoalDue(w, LocalSeat.Actor));
                _switchFirst = _guide.Step == GuideStep.PutBack && Terraform.ModeOf(w, LocalSeat.Actor) != TerraformMode.Place;
            }
            int me = LocalSeat.Actor;
            if (me >= 0 && me < w.ActorCount && w.Actors[me].Carry == CarryKind.Biomass && w.Actors[me].CarryAmount >= DemoHudWords.Armful) HasFilled = true;
            GoalOpen = on && GoalDue(w, me);
            LeadNews.Tick(w);
            EggRace.Tick(w);
            SelfNews.Tick(w, me);
            bool egg = !w.Match.Hatched;
            if (w != _seen || (egg && !_egg)) { _seen = w; _told = false; }
            double until = MatchSpeed.ToReal(w.Config.HatchSeconds - w.Match.Time);
            DemoMessages.KeepFree = egg && until > GuidedMatch.EggWarning && until <= GuidedMatch.EggWarning + DemoMessages.BannerGap;
            DemoMessages.KeepFree |= LastMinute.Tick(w);
            if (!egg || until < GuidedMatch.EggWarning - EggWarningSeconds) DemoMessages.Drop(EggWarning);   // the box counts on; "in 10" is only true now
            if (_egg && !egg) DemoMessages.DropTips();   // how to feed it is of no use any more
            _egg = egg;
            if (_told || !WarnNow(egg, until)) return;
            _told = true;
            DemoMessages.Say(EggWarning, Urgency.Alarm, EggWarningSeconds, Ui.UiIcons.EggFor(Ui.UiIcons.EggCracking, View.Art.NewKaijuEgg.Purple(w)), Shout.EggWarning);
        }

        /// <summary>The goal of his class: not done yet, and there is something to do it with. A Farmer's is open in every match until he has fed the egg himself:
        /// that another Farmer has fed it is no reason to call him away from the bulb.</summary>
        static bool GoalDue(World w, int me)
        {
            if (me < 0 || me >= w.ActorCount) return false;
            ClassId cls = w.Actors[me].Cls;
            bool open = cls == ClassId.Farmer ? !_guide.HasFed : !CriticalMass.Runtime.Onboarding.ClassGoals.IsDone(CriticalMass.Runtime.Progression.Profile.Current, cls);
            return open && DemoAsks.Now(DemoAsks.OfClass(cls), w, me);
        }

        /// <summary>Back at the title: the next player has done nothing yet, and may not know how to look around.</summary>
        public static void NewPlayer()
        {
            Memory.Forget();
            HasFilled = false;
            Camera.CameraTurnHint.Forget();
            MoveHints.Forget();
            DigWords.Forget();
            FirstLines.NewPlayer();
            GuardNest.NewPlayer();
            GuideHatch.NewPlayer();
        }

        /// <summary>The banner for the egg's last ten seconds comes with the box's own 10, from the same timer, or not at all. Pure.</summary>
        public static bool WarnNow(bool egg, double until) => egg && until <= GuidedMatch.EggWarning && until > GuidedMatch.EggWarning - EggWarningSeconds;

        /// <summary>Where the step is to be done, for the mark at the screen's edge. False: nowhere, or it has its own mark.</summary>
        public static bool Place(World w, out double x, out double z)
        {
            x = z = 0;
            if (MarkAsk != DemoAsk.None) return Way.Look(w, LocalSeat.Actor, MarkAsk, out x, out z);
            return Step != GuideStep.None && !_guide.IsNew(w) && _guide.Place(w, LocalSeat.Actor, out x, out z);
        }

        /// <summary>The same for the ring on the ground, where the hill's edge counts too.</summary>
        public static bool Ground(World w, out double x, out double z)
        {
            if (Place(w, out x, out z)) return true;
            return FirstMinutes.On && Step != GuideStep.None && !_guide.IsNew(w) && _guide.Ground(w, LocalSeat.Actor, out x, out z);
        }

        /// <summary>The mark's picture: the tool for it.</summary>
        public static string Picture(ClassId cls, TeamId team) => Picture(MarkStep, cls, team);

        public static string Picture(GuideStep step, ClassId cls, TeamId team)
        {
            int t = team == TeamId.Crimson ? 1 : 0;
            switch (step)
            {
                case GuideStep.Bush:
                case GuideStep.Gather: return Ui.UiIcons.Biomass;
                case GuideStep.Pillar:
                case GuideStep.Friends:
                case GuideStep.Heal: return GameHud.DemoAttackIcon((int)cls, t, false);
                case GuideStep.ThrowTnt:
                case GuideStep.ThrowAgain:
                case GuideStep.LandTnt: return GameHud.DemoAttackIcon((int)cls, t, true);
                default: return Ui.UiIcons.Ability[(int)cls, t];
            }
        }

        /// <summary>The match is gone: nothing is left on the line.</summary>
        internal static void Leave() { _guide = null; Goal = DemoAsk.None; GoalOpen = false; _egg = DemoMessages.KeepFree = false; }

        /// <summary>The keys were changed or another device is in use.</summary>
        internal static void KeysChanged()
        {
            System.Array.Clear(Lines, 0, Lines.Length);
            System.Array.Clear(GoalLines, 0, GoalLines.Length);
            _noUse = _feed = _more = _fill = _hold = _putBack = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _guide = null;
            _seen = null;
            Goal = DemoAsk.None;
            GoalOpen = false;
            _egg = _told = _wasOn = _switchFirst = false;
            Memory.Forget();
            KeysChanged();
        }

        // ---------------------------------------------------------------- the words

        public const string EggWarning = "The egg opens in 10 seconds";

        static string _noUse, _feed, _more, _fill, _hold, _putBack;

        /// <summary>For whoever holds biomass no egg can take any more.</summary>
        public static string NoUse => _noUse ??= NoUseWords(BiomassThrow.ButtonWords);
        public const string NothingEats = "No egg now";
        public static string NoUseWords(string throwKey) => NothingEats + ". " + throwKey + " throws it away";

        /// <summary>Empty hands and an egg to feed: the same words as the Farmer's tip.</summary>
        public static string FeedTheEgg => _feed ??= FeedWords(ControlBindings.ActiveDevice);
        public static string FeedWords(ControlDevice device) => TrialText.FillPlain(MatchWords.ShortGoals[(int)ClassId.Farmer], device);

        /// <summary>A Farmer's next round, once he has fed it: the same bulb and the same button.</summary>
        public static string FetchMore => _more ??= MoreWords(ControlBindings.ActiveDevice);
        public static string MoreWords(ControlDevice device) => TrialText.FillPlain("The egg wants more. Hold {Interact} at the biomass", device);

        /// <summary>At the bulb with a few pieces: nobody finds out by himself that he can carry ten.</summary>
        public static string FillArms => _fill ??= FillWords(ControlBindings.ActiveDevice);
        public static string FillWords(ControlDevice device) => TrialText.FillPlain("Keep holding {Interact}: fill your arms first", device);

        /// <summary>He stands at the egg with something it takes.</summary>
        public static string HoldToFeed => _hold ??= HoldWords(ControlBindings.ActiveDevice);
        public static string HoldWords(ControlDevice device) => TrialText.FillPlain("Hold {Interact} to feed the egg", device);

        /// <summary>Which class he is, and for which team.</summary>
        public static string Who(ClassId cls, TeamId team) =>
            WhoLines[(int)cls, team == TeamId.Crimson ? 1 : 0] ??= "You're the " + KillWords.ClassNames[(int)cls] + ", on " + DemoHudWords.TeamName(team);

        /// <summary>The goal line for a step, or null when the ordinary goal line should show. Each is built once per set of keys.</summary>
        /// <summary>A Healer on the pad before anybody has scored: how he heals, the one thing his class page did not tell him (three classes: "how do I heal?").
        /// He holds the attack on a teammate; it takes the place of what the pad is, which every other class still reads there.</summary>
        public static string HealOnPad(ControlDevice device)
        {
            string key = TrialText.Glyph("Attack", device);
            if (string.Equals(key, "LEFT CLICK", System.StringComparison.OrdinalIgnoreCase)) return HealOnPadMouse;
            if (key != _padKey) { _padKey = key; _padLine = "Hold " + TrialText.Plain(key) + " on a teammate to heal"; }
            return _padLine;
        }
        public const string HealOnPadMouse = "Hold the left button on a teammate to heal";
        static string _padKey, _padLine;

        public static string Line(GuideStep s, KaijuState kaiju, TeamId mine, ClassId cls = ClassId.Warrior)
        {
            if (s == GuideStep.None || s == GuideStep.Quiet) return null;
            if (s == GuideStep.Hatch) return Chose(kaiju, mine);
            if (s == GuideStep.Who) return Who(cls, mine);
            if (s == GuideStep.PutBack && _switchFirst) return _putBack ??= PutBackWords(ControlBindings.ActiveDevice, ControlBindings.KeyboardOnly);
            return Lines[FirstMinutes.On ? 1 : 0, (int)s] ??= Words(s, ControlBindings.ActiveDevice);
        }

        /// <summary>A Miner can carry three squares, so after the first one his tool still digs: he has to turn it round first.</summary>
        public static string PutBackWords(ControlDevice device, bool keyboardOnly) =>
            TrialText.FillPlain(device == ControlDevice.Gamepad ? "Press {Switch}, then {DigPlace} to put it back"
                : keyboardOnly ? "Press " + InputGlyphs.ForAction("SwitchDigPlace").Words + ", then {DigPlace} to put it back" : "Turn the mouse wheel, then {DigPlace} puts it back", device);

        /// <summary>Whose it is, and what to do about it.</summary>
        public static string Chose(KaijuState k, TeamId mine)
        {
            switch (k)
            {
                case KaijuState.Azure: return mine == TeamId.Azure ? "It chose Azure. " + DemoHudWords.NowTheHill : "It chose Azure. " + DemoHudWords.KnockItDown;
                case KaijuState.Crimson: return mine == TeamId.Crimson ? "It chose Crimson. " + DemoHudWords.NowTheHill : "It chose Crimson. " + DemoHudWords.KnockItDown;
                case KaijuState.Berserk: return DemoHudWords.KeepOut;
                default: return "It chose nobody. " + DemoHudWords.NowTheHill;
            }
        }

        /// <summary>The words of a step for a device. Never a key of the demo tools, and never what they set.</summary>
        public static string Words(GuideStep s, ControlDevice device)
        {
            switch (s)
            {
                case GuideStep.Crown: return "Follow the crown marker to the hill";
                case GuideStep.Ring: return "Stand on the hill. A Warrior counts as two";
                case GuideStep.Scores: return "Your team scores every second here";
                case GuideStep.Bush: return TrialText.FillPlain("Glowing bulbs are biomass. Hold {Interact} at one", device);
                case GuideStep.Bridge: return "Walk to the marked bridge";
                case GuideStep.Dig: return TrialText.FillPlain("Press {DigPlace} to dig it away", device);
                case GuideStep.PutBack: return TrialText.FillPlain("Press {DigPlace} again to put it back", device);
                case GuideStep.ThrowTnt: return TrialText.FillPlain("Press {DigPlace} to throw TNT", device);
                case GuideStep.LandTnt: return "Land it on the marked ground";
                case GuideStep.ThrowAgain: return TrialText.FillPlain("Press {DigPlace} to throw again at the mark", device);
                case GuideStep.Crater: return "Holes stop anyone walking through";
                case GuideStep.Wall: return TrialText.FillPlain("Press {DigPlace} to build a wall", device);
                case GuideStep.Stack: return TrialText.FillPlain("Press {DigPlace} again to stack it", device);
                case GuideStep.Walls: return "Walls block them. Ladders climb up";
                case GuideStep.BreakOwn: return "Wall in your way? Step up and swing";
                case GuideStep.Friends: return "Stay close to your team";
                case GuideStep.Heal:
                    string key = TrialText.Glyph("Attack", device);
                    return string.Equals(key, "LEFT CLICK", System.StringComparison.OrdinalIgnoreCase) ? "Left click a hurt teammate to heal" : "Press " + TrialText.Plain(key) + " at a hurt teammate to heal";
                case GuideStep.KeepUp: return "Heal your team: that's your job";
                case GuideStep.Pillar: return "Hit the pillar: it falls into a slope you can climb";
                case GuideStep.Follow: return DemoHudWords.GoToTheHill;
                case GuideStep.Stand: return FirstMinutes.On ? "Standing on the hill scores" : DemoHudWords.OnTheHill;
                case GuideStep.HillWins: return "Most hill time at the end wins";
                case GuideStep.EggNews: return "Feed the egg most: its kaiju fights for your team";
                case GuideStep.Gather:
                case GuideStep.Feed: return FeedWords(device);
                case GuideStep.Throw: return DemoHudWords.TakeToTheEgg;
                default: return null;
            }
        }
    }
}
