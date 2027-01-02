using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The one switch of the sandbox match screen. While it is on, DemoHudView draws the boxes and DemoMessages the one line of
    /// news, and every older box, tip, caption and banner of the match stays away. A normal match never turns it on.
    /// </summary>
    public static class DemoHud
    {
        static SimDriverBehaviour _driver;

        /// <summary>Tests: on or off whatever is running; null = by the match.</summary>
        public static bool? Override;

        public static bool Active => Override ?? (_driver != null && DemoHooks.On(_driver.World));

        /// <summary>The demo controls panel is open, so the right side of the screen is taken.</summary>
        public static bool PanelOpen => Menus.DemoPanel.IsOpen;

        internal static void Bind(SimDriverBehaviour d) => _driver = d;

        internal static void Unbind(SimDriverBehaviour d)
        {
            if (_driver == d) _driver = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _driver = null; Override = null; }
    }

    /// <summary>The boxes of the sandbox match screen.</summary>
    public enum DemoBox { Score, Line, Kaiju, Load, Player, Map, Tag, Prompt, Frozen, Wood, Moves }

    /// <summary>Where each box sits, in the 1920 x 1080 reference (top-left origin). Every box keeps to its nearest screen side.</summary>
    public static class DemoHudLayout
    {
        public const int Boxes = 11;
        /// <summary>How far a wooden rim is painted outside its box.</summary>
        public const float Rim = 9.5f;
        /// <summary>Widest line of news and widest prompt (they grow with their words up to this).</summary>
        public const float LineMax = 1000f, LineMaxPanel = 780f, PromptMax = 736f;
        /// <summary>The top of the line of news; under MatchScreenTwo the words on who scores stand over it.</summary>
        public static float LineY => MatchScreenTwo.On ? 144f : 106f;
        /// <summary>The words on who scores, on the score box (MatchScreenTwo).</summary>
        public const float ChipX = 246f - ChipW * 0.5f, ChipY = 84f, ChipW = 460f, ChipH = 34f;
        public const float GoalH = 40f, MessageH = 54f, PromptH = 54f, PromptAir = 28f;
        /// <summary>The demo controls board with the title that hangs over it: what may never be covered while it is open.</summary>
        public static Rect PanelBoard => TvSize.On ? new Rect(TvPanelX, 0f, HudLayout.RefW - TvPanelX, HudLayout.RefH) : Board;
        static readonly Rect Board = new Rect(Menus.DemoPanelView.X - 14f, 0f, HudLayout.RefW - Menus.DemoPanelView.X + 14f, HudLayout.RefH);
        const float TvPanelX = HudLayout.RefW - Menus.DemoPanelView.TvEdge - (HudLayout.RefW - Menus.DemoPanelView.X + 14f) * TvSize.Page;

        // ---- TV size: every box stands inside the edge and is drawn larger, the news and the prompt a little, the rest more

        /// <summary>How much larger a box is drawn (1 = as approved).</summary>
        public static float Zoom(DemoBox b) => !TvSize.On || b == DemoBox.Map ? 1f : b == DemoBox.Line || b == DemoBox.Prompt ? 1.1f : 1.3f;   // the news has 27 px letters and more as it is

        /// <summary>Widest line of news, in the box's own units.</summary>
        public static float LineRoom(bool panel) => TvSize.On ? (panel ? 620f : 745f) : panel ? LineMaxPanel : LineMax;

        /// <summary>How far the map comes in from its corner at TV size (x left, y up).</summary>
        public static Vector2 MapShift => TvSize.On ? new Vector2(24f - TvSize.EdgeX, TvSize.EdgeY - 24f) : Vector2.zero;

        /// <summary>Where a box of this size and approved place is drawn, size and all.</summary>
        public static Rect Seat(DemoBox b, Rect r, bool panel)
        {
            if (!TvSize.On) return r;
            const float L = TvSize.EdgeX, T = TvSize.EdgeY, R = HudLayout.RefW - TvSize.EdgeX, B = HudLayout.RefH - TvSize.EdgeY, Air = 9f;
            const float playerTop = B - 124f * 1.3f, loadTop = playerTop - Air - 64f * 1.3f, frozenEnd = T + 74f * 1.3f, mapTop = B - 248f;
            float z = Zoom(b), w = r.width * z, h = r.height * z, mid = HudLayout.RefW * 0.5f;
            switch (b)
            {
                case DemoBox.Score: return new Rect(mid - w * 0.5f, T, w, h);
                case DemoBox.Line: return new Rect(mid - w * 0.5f, T + (MatchScreenTwo.On ? ChipY + ChipH : 80f) * 1.3f + 12f, w, h);
                case DemoBox.Kaiju: return panel ? new Rect(L, frozenEnd + 10f, w, h) : new Rect(R - w, T, w, h);
                case DemoBox.Load: return new Rect(L, loadTop, w, h);
                case DemoBox.Player: return new Rect(L, playerTop, w, h);
                case DemoBox.Map: return new Rect(R - w, mapTop, w, h);
                case DemoBox.Tag: return new Rect(R - w, mapTop - Air - h, w, h);
                // in the middle, over the player's box; a wide one moves right, off the load, or stands over it beside the board
                case DemoBox.Prompt: return panel ? new Rect(Mathf.Min(mid - w * 0.5f, TvPanelX - Air - w), loadTop - Air - h, w, h) : new Rect(Mathf.Max(mid - w * 0.5f, L + 404f * 1.3f + PromptAir + 4f), playerTop - Air - h, w, h);
                case DemoBox.Frozen: return new Rect(L, T, w, h);
                // over the left end of the prompt, under the guide's seat and beside the load; with the board open the prompt stands there, and it goes over both
                case DemoBox.Moves: return panel ? new Rect(L, loadTop - 2f * Air - PromptH * 1.3f - h, w, h) : new Rect(L + 404f * 1.3f + Air, playerTop - 2f * Air - PromptH * 1.1f - h, w, h);
                default: return new Rect(L, loadTop - Air - h, w, h);
            }
        }

        /// <summary>The box at its largest, where it is drawn. hot = the last seconds before the hatch; panel = the demo controls
        /// are open.</summary>
        public static Rect Of(DemoBox b, bool hot, bool panel)
        {
            Rect r = Approved(b, hot, panel);
            if (TvSize.On && b == DemoBox.Line) r.width = LineRoom(panel);
            return Seat(b, r, panel);
        }

        /// <summary>Where the words on who scores are drawn, with their box.</summary>
        public static Rect Chip()
        {
            Rect s = Of(DemoBox.Score, false, false);
            float z = Zoom(DemoBox.Score);
            return new Rect(s.x + ChipX * z, s.y + ChipY * z, ChipW * z, ChipH * z);
        }

        /// <summary>The same in the approved layout.</summary>
        public static Rect Approved(DemoBox b, bool hot, bool panel)
        {
            switch (b)
            {
                case DemoBox.Score: return new Rect(714f, 14f, 492f, 80f);
                case DemoBox.Line:
                {
                    float w = panel ? LineMaxPanel : LineMax;
                    return new Rect((HudLayout.RefW - w) * 0.5f, LineY, w, MessageH);
                }
                case DemoBox.Kaiju: return panel ? new Rect(24f, 118f, 340f, EggRace.On ? EggRace.BoxH : MatchScreenTwo.On ? 118f : 100f)   // the board's title hangs where it was
                     : new Rect(1556f, 14f, 340f, hot ? 162f : EggRace.On ? EggRace.BoxH : 146f);
                case DemoBox.Load: return new Rect(24f, 860f, 404f, 64f);
                case DemoBox.Player: return new Rect(24f, 932f, 548f, 124f);
                case DemoBox.Map: return new Rect(1656f, 808f, 240f, 248f);
                case DemoBox.Tag: return new Rect(1712f, 764f, 184f, 34f);
                case DemoBox.Prompt: return new Rect((HudLayout.RefW - PromptMax) * 0.5f, 974f, PromptMax, PromptH);
                case DemoBox.Frozen: return new Rect(24f, 20f, 300f, 74f);
                case DemoBox.Moves: return new Rect(438f, 852f, 200f, 72f);   // over the swing and the skill, beside the load
                default: return new Rect(24f, 798f, 236f, 48f);
            }
        }

        /// <summary>The map lies behind the open board, so it is switched off with it. The F1 tag is a presenter's word: it is on no
        /// player's screen, and the open board has its own title. The badge over the frozen bots belongs to the board.</summary>
        public static bool Shown(DemoBox b, bool panel) => b != DemoBox.Tag && (b != DemoBox.Moves || MovesCorner.On) && (b == DemoBox.Map ? !panel : b != DemoBox.Frozen || panel);
    }

    /// <summary>
    /// "Nothing eats this now" is news for a moment, not a goal: once it has been read for Seconds the goal line is given back, until
    /// his hands have been empty. The prompt under the fight goes on naming the key that drops it.
    /// </summary>
    public struct LeftoverTold
    {
        public const float Seconds = 3f;
        float _read;

        public bool Done => _read >= Seconds;

        /// <summary>carries: he still holds the leftover. reads: the line is on the screen now (no message lies over it).</summary>
        public void Step(bool carries, bool reads, float dt)
        {
            if (!carries) _read = 0f;
            else if (reads) _read += dt;
        }
    }

    /// <summary>The words of the sandbox match screen (pure; no text is built per frame).</summary>
    public static class DemoHudWords
    {
        /// <summary>The last seconds before the hatch, when the kaiju box turns orange and shows whole seconds.</summary>
        public const double HotSeconds = 10;

        public const string HatchesIn = "Egg opens", Corruption = "Corruption", AtFull = "100%: attacks all";
        /// <summary>The load's box names what is in his arms: "Carrying 2" left open of what.</summary>
        public const string Carrying = "Biomass", Low = "Low!", You = "You", DemoTools = "Demo tools", KaijuOut = "Down";
        /// <summary>A kaiju that was knocked out: the news, and its box with the time until it is back.</summary>
        public const string KaijuDown = "The kaiju is down", KaijuUp = "The kaiju is back up", DownFor = "Down for", WillBeBack = "Then it gets up again",
            BackIn = "Back in ", DownToTheEnd = "Down to the end", NotBack = "Down until the end";
        /// <summary>The news that it was knocked out. With the owners' rule of the second half (SecondHalf) a side's kaiju is gone for most of the rest.</summary>
        public const string NobodyHasIt = KaijuDown + ". Now nobody has it";
        public static string Fell(KaijuState whose) => Nobodys(whose) ? NobodyHasIt : KaijuDown;
        /// <summary>The same in its box while it is down, in the place of the side it fights for.</summary>
        public const string NobodyNow = "Nobody has it now";
        /// <summary>A kaiju of this side that is down now belongs to nobody.</summary>
        public static bool Nobodys(KaijuState whose) => SecondHalf.On && (whose == KaijuState.Azure || whose == KaijuState.Crimson);

        /// <summary>What a load does to my pace, in words; the percentage is on the demo controls. Nothing under a tenth slower: that is not felt.
        /// Under three fifths of his pace he is easy prey. brief: no room for the long words.</summary>
        public const string Slower = "Slows you", MuchSlower = "Very slow";
        public const double SlowerUnder = 0.9, MuchSlowerUnder = 0.6;
        public static string Pace(double speed, bool brief = false) =>
            speed >= SlowerUnder ? string.Empty : speed >= MuchSlowerUnder || brief ? Slower : MuchSlower;

        /// <summary>What has just happened to me, in the small chip over the YOU tag.</summary>
        public const string Stunned = "Stunned", JumpNow = "Jump now: ", GetReady = "Stomp! Jump soon";

        /// <summary>The first prompt of a match, before the keys to walk with. By team.</summary>
        public static readonly string[] MoveWith = { "You are on team Azure. Move with", "You are on team Crimson. Move with" };
        /// <summary>With the guide on, the line at the top says who he is; this one comes after the quiet seconds.</summary>
        public const string JustMoveWith = "Move with";

        /// <summary>How long into a match it may show. It never comes back after a knock-out.</summary>
        public const double MoveSeconds = 6;

        /// <summary>Is the first prompt due? Not when the line at the top already says how to move.</summary>
        public static bool MoveDue(double matchTime, string line) =>
            matchTime < MoveSeconds && (line == null || line.IndexOf("move with", System.StringComparison.OrdinalIgnoreCase) < 0);

        public static string TeamName(TeamId t) => t == TeamId.Azure ? "Azure" : "Crimson";

        /// <summary>The goal of the match for where he is. "Stand on the hill" was said everywhere, and a newcomer who began on the round healing spot of his
        /// base stood there for a whole match. So nobody is told to stand anywhere: away from it he is sent there, with the metres and an arrow (HillGuide), and only in
        /// the ring he reads that he is on it.</summary>
        public const string GoToTheHill = "Go to the hill", HealingSpot = "You heal on this pad. The hill is that way",
            OnTheHill = "You are on the hill: your team scores", StayOnTheHill = "You are on the hill. Stay on it", NowTheHill = "Now hold the hill",
            PushCrimson = "Fight Crimson off the hill", PushAzure = "Fight Azure off the hill";

        /// <summary>What wins, before anything else is asked of him: a newcomer found out on the results page. Then the line goes to what he can do.</summary>
        public const double WinsSeconds = 4.5;
        static readonly string[,] WinsLines = new string[2, 100];
        public static string Wins(TeamId mine, double clock)
        {
            int min = Mathf.Clamp(Mathf.CeilToInt((float)(clock / 60.0) - 0.05f), 1, 99), t = mine == TeamId.Azure ? 0 : 1;
            return WinsLines[t, min] ??= "Hold the hill. Most points wins";   // round 2: beat one of the first sentence, while the hill is marked; the egg is beat two (FirstLines.EggBeat)
        }

        /// <summary>Is it time to say it? From the first second; with the first minutes on after the quiet and who he is. Pure.</summary>
        public static bool WinsNow(double matchTime, bool jobs)
        {
            double since = matchTime - (jobs ? GuidedMatch.QuietFor + GuidedMatch.WhoFor : 0);
            return since >= 0 && since < WinsSeconds;
        }

        /// <summary>Does this line send him to the hill, so that the metres and the arrow belong beside it?</summary>
        public static bool LeadsToTheHill(string line) =>
            line != null && (ReferenceEquals(line, GoToTheHill) || ReferenceEquals(line, HealingSpot) || line.EndsWith(NowTheHill, System.StringComparison.Ordinal));

        /// <summary>What is worth doing now, as one quiet line. Empty where there is no hill to fight for. Who has the hill is said by
        /// the crown on the score, not by another way to say the same goal.</summary>
        public static string Goal(HillState hill, TeamId mine, bool noHill, bool away = false)
        {
            if (noHill) return string.Empty;
            if (away) return GoToTheHill;
            if (hill == HillState.Neutral) return StayOnTheHill;
            return hill == (mine == TeamId.Azure ? HillState.Azure : HillState.Crimson) ? OnTheHill : mine == TeamId.Azure ? PushCrimson : PushAzure;
        }

        /// <summary>The same for a moment on the screen: on the healing spot he is told what it is, and just beside the ring he is not on the hill yet.</summary>
        static string TheHill(HudState s)
        {
            if (s.OffHill && s.OnPad && !s.NoHill) return HealingSpot;
            return Goal(s.Hill, s.Team, s.NoHill, s.OffHill || (s.BesideHill && !Theirs(s)));
        }

        /// <summary>He is at the hill and it does not count: they have as many on it or more.</summary>
        static bool Theirs(HudState s) => !s.NoHill && !s.OffHill && s.Hill != HillState.Neutral && s.Hill != (s.Team == TeamId.Azure ? HillState.Azure : HillState.Crimson);

        /// <summary>The clock box once the demo board has been opened: this match does not end by itself.</summary>
        public const string FreePlay = "Free play";

        /// <summary>Why the score stands still: a team's own kaiju is on the hill it holds. It walks off by itself. Nobody is told to keep away: the hill is still worth taking,
        /// and a kaiju that comes near has its own line (Danger).</summary>
        public const string NoScoreOurs = "No points until your kaiju leaves the hill",
            NoScoreAzure = "Azure's kaiju is on the hill: no points for Azure", NoScoreCrimson = "Crimson's kaiju is on the hill: no points for Crimson";

        public const string KeepOut = "The kaiju is wild. Keep away from it", WildHill = "The wild kaiju is on the hill. Keep out of its reach",
            KnockItDown = "Hit it together to knock it down", HitAzures = "Azure's kaiju is close. " + KnockItDown, HitCrimsons = "Crimson's kaiju is close. " + KnockItDown;

        /// <summary>A kaiju that attacks me and is close, or a wild one on the hill; null when there is none. A side's kaiju can be knocked out and is then
        /// gone for a minute, so the other side is not sent away from it.</summary>
        public static string Danger(HudState s)
        {
            if (s.Kaiju == KaijuState.Berserk) return s.KaijuNear ? KeepOut : s.WildOnHill ? WildHill : null;
            return !s.KaijuNear ? null : s.Kaiju == KaijuState.Azure ? HitAzures : HitCrimsons;
        }

        /// <summary>What to do with a load while there is an egg to take it: where to, and why.</summary>
        public static string TakeToTheEgg => FirstMinutes.On ? "Biomass. Take it to the egg" : "Take your biomass to the egg";
        /// <summary>The first time he holds some: what he saw glow and the game's own word for it are the same thing. Said until he has fed the egg once.</summary>
        public const string BulbsAre = "Take your biomass to the egg";
        static string Take(HudState s) => s.NewToFood ? BulbsAre : TakeToTheEgg;
        public static string TakeCrystals => FirstMinutes.On ? "Dark crystal. It turns the egg wild" : "Take the dark crystals to the egg to turn it wild";

        /// <summary>He threw it and it lies on the ground (HudState.Loose): a throw that missed the egg, and any other.</summary>
        public const string Missed = "Missed. Walk over the biomass to pick it up", OnTheGround = "Walk over your biomass to pick it up";

        /// <summary>The prompt at the egg, behind "Hold" and the button; after a press that was too short it starts with "Keep holding".</summary>
        public const string ToFeed = "to feed the egg", KeepHolding = "Hold";   // round 2: one prompt for feeding, the same after a press too short

        /// <summary>Nobody is sent to a bush in the last seconds before the hatch: he would come too late.</summary>
        public const double TooLateToFeed = 15;

        /// <summary>Is there an egg that food still wins? One that will hatch wild belongs to nobody, whoever fed it.</summary>
        internal static bool CanWinTheEgg(HudState s) => !s.NoKaiju && !s.Hatched && s.Kaiju == KaijuState.Egg && !s.BerserkLocked;

        /// <summary>I carry food and there is no egg left that it could win.</summary>
        public static bool Leftover(HudState s) => s.CarryAmount > 0 && s.Carry == CarryKind.Biomass && !CanWinTheEgg(s);

        /// <summary>What to do with what I carry, or null: empty hands, or crystals that cannot be put down (then the hill), or a
        /// leftover that he has been told about (LeftoverTold).</summary>
        public static string Load(HudState s, bool told = false)
        {
            if (s.CarryAmount <= 0) return null;
            bool egg = CanWinTheEgg(s);
            if (s.Carry == CarryKind.Biomass) return !egg ? (told ? null : DemoGuide.NoUse) : s.AtEgg ? DemoGuide.HoldToFeed : Take(s);
            return s.Carry != CarryKind.Corruption || !egg ? null : s.AtEgg ? DemoGuide.HoldToFeed : TakeCrystals;
        }

        /// <summary>The way to the egg, and the way to what he threw, can wait until the fight is over. Not at the egg itself: there one press is enough.</summary>
        public static bool LoadWaits(HudState s) => s.InAFight && !s.AtEgg && CanWinTheEgg(s) && (s.CarryAmount > 0 || s.Loose != DemoHooks.LooseLoad.None);

        /// <summary>A Farmer's job is the egg, round after round, until it hatches. The hill calls him away from it only when the other side can no longer catch up at
        /// the egg (HudState.EggSafe) or runs away with the hill (HudState.HillSlips); never before he has fed it himself once. While he fights the bulbs wait (Line).</summary>
        static bool FarmerFeeds(HudState s) => s.Cls == ClassId.Farmer && s.HasPlayer && (s.GoalOpen || (!s.EggSafe && !s.HillSlips));

        /// <summary>Empty hands and an egg to feed: what it is about the first time, and after that that it wants more.</summary>
        static string ToTheBulb(HudState s) => s.Cls == ClassId.Farmer && s.HasFed ? DemoGuide.FetchMore : DemoGuide.FeedTheEgg;

        /// <summary>The egg has not hatched and he is a Farmer: his line is the egg from the first second, not the way to the hill. (The first minutes have their own steps.)</summary>
        static bool FarmersEgg(HudState s) => !FirstMinutes.On && s.Cls == ClassId.Farmer && s.HasPlayer && CanWinTheEgg(s);

        /// <summary>At the bulb a Farmer is told to go on until he has this many: one piece is not worth the walk.</summary>
        public const int WorthTheWalk = 3;
        /// <summary>Until he has once carried this many he is told at the bulb to fill his arms: who takes ten each time feeds the egg nearly twice as much in a match as who takes three. Not when the
        /// egg hatches in FillUntil seconds: then what he has goes there.</summary>
        public const int Armful = 8;
        public const double FillUntil = 30;
        static bool FillsHisArms(HudState s) => !s.HasFilled && s.Carry == CarryKind.Biomass && s.CarryAmount > 0 && s.CarryAmount < Armful && s.UntilHatch > FillUntil;

        /// <summary>What the goal line on the screen asks of his class, for the mark that leads there. None: the hill, the egg or nothing.</summary>
        public static DemoAsk AskOf(string line, ClassId cls)
        {
            if (string.IsNullOrEmpty(line)) return DemoAsk.None;
            if (line == DemoGuide.FeedTheEgg || line == DemoGuide.FetchMore || line == DemoGuide.FillArms || HillFree.SendsToFeed(line)) return DemoAsk.FeedTheEgg;   // every class may be sent to feed it
            return line == DemoGuide.GoalLine(cls) ? DemoAsks.OfClass(cls) : DemoAsk.None;
        }

        /// <summary>
        /// The goal line: one thing I can do now. In this order: nothing while I am knocked out (the page has the class to pick),
        /// who the kaiju has just chosen, a kaiju that attacks me, a Farmer at a bulb, what to do with what I carry, a score that stands still, the
        /// guide's step (but before the hatch a Farmer has his egg instead of the way to the hill), a Farmer's egg, the goal of my class until I have done it once (but on a hill that is not ours, pushing them off goes
        /// first), and else the hill, for where I am.
        /// In a fight, or nearly knocked out, nobody is sent to a bulb, away with what he carries or to what he threw (LoadWaits): then the hill, as with empty hands. Only a
        /// Farmer whose job is the egg is not called to a hill he is not on: while he fights there his line is empty.
        /// </summary>
        public static string Line(GuideStep step, HudState s, bool leftoverTold = false)
        {
            if ((s.HasPlayer && !s.Alive) || step == GuideStep.Quiet) return string.Empty;
            if (step == GuideStep.Hatch || step == GuideStep.Who) return DemoGuide.Line(step, s.Kaiju, s.Team, s.Cls);
            // their kaiju on the hill stops THEIR points: nobody is told to knock that one down
            bool stopsThem = s.HasPlayer && s.KaijuBlocksHill >= 0 && s.KaijuBlocksHill != (int)s.Team;
            if (!stopsThem && Danger(s) is string danger) return danger;
            if (s.Wins && s.HasPlayer && !s.NoHill && !s.FreePlay) return Wins(s.Team, s.ClockRemaining);
            bool wait = LoadWaits(s), food = CanWinTheEgg(s) && !s.NoBulb && s.UntilHatch > TooLateToFeed, bulb = food && !s.InAFight, farmer = FarmersEgg(s), one = DemoGuide.OneThing && !farmer;
            if (farmer && bulb && s.AtBulb && FillsHisArms(s)) return DemoGuide.FillArms;
            if (farmer && bulb && s.AtBulb && (s.CarryAmount <= 0 || (s.Carry == CarryKind.Biomass && s.CarryAmount < WorthTheWalk))) return ToTheBulb(s);
            if (!one && !wait && Load(s, leftoverTold) is string load) return load;   // he picks up what lies on the hill by walking over it: that can wait
            if (!one && !wait && s.Loose != DemoHooks.LooseLoad.None && CanWinTheEgg(s)) return s.Loose == DemoHooks.LooseLoad.MissedTheEgg ? Missed : OnTheGround;
            if (s.KaijuBlocksHill >= 0)
                return s.HasPlayer && (int)s.Team == s.KaijuBlocksHill ? NoScoreOurs : s.KaijuBlocksHill == 0 ? NoScoreAzure : NoScoreCrimson;
            if (s.HillOpensIn > 0 && s.HasPlayer && !s.OffHill) return HillOpens.In(s.HillOpensIn);   // he is there before it counts
            if (farmer && bulb && FarmerFeeds(s) && (step == GuideStep.Follow || (step == GuideStep.Stand && s.OffHill))) return ToTheBulb(s);
            bool feed = step == GuideStep.Gather || step == GuideStep.Feed || step == GuideStep.Bush;
            if (farmer && food && s.InAFight && s.OffHill && (FarmerFeeds(s) || s.AtBulb) && (feed || step == GuideStep.None || step == GuideStep.Follow || step == GuideStep.Stand)) return string.Empty;
            bool stand = step == GuideStep.Stand || step == GuideStep.Scores;
            if (step == GuideStep.Follow || (stand && (s.OffHill || s.BesideHill || Theirs(s) || (step == GuideStep.Stand && !FirstMinutes.On)))) return TheHill(s);
            if (step == GuideStep.Bush && bulb) return DemoGuide.Line(step, s.Kaiju, s.Team);
            if (step == GuideStep.EggNews && !CanWinTheEgg(s)) step = GuideStep.None;
            if ((feed || (step == GuideStep.None && FarmerFeeds(s))) && bulb) return ToTheBulb(s);
            // somebody who stands about in his base has not found out what to do: a goal without a mark of its own leads him nowhere, the hill does
            bool lead = s.Still && s.OffHill && !GoalMark.Has(DemoAsks.OfClass(s.Cls));
            if (step == GuideStep.None && s.GoalOpen && s.HasPlayer && !s.NoHill && s.Cls != ClassId.Farmer && !Theirs(s) && !lead) return DemoGuide.GoalLine(s.Cls);
            return (feed || step == GuideStep.Throw ? null : DemoGuide.Line(step, s.Kaiju, s.Team)) ?? TheHill(s);
        }

        /// <summary>A big moment as a plain sentence, or null: a title that names a feat ("Overcharged") tells a first-time
        /// player nothing, so only its sound plays. Nor is there a match point in a match that the clock ends: no single point wins
        /// it, and the clock says how long is left.</summary>
        public static string Moment(View.Moments.MomentId id, KaijuState k, bool hatched = true)
        {
            switch (id)
            {
                case View.Moments.MomentId.Hatch: return News(k);
                case View.Moments.MomentId.Berserk: return hatched ? News(KaijuState.Berserk) : WildEgg;
                case View.Moments.MomentId.AllegianceTurns: return "The kaiju changed teams";
                case View.Moments.MomentId.KaijuDown: return Fell(k);
                default: return null;
            }
        }

        /// <summary>
        /// What a moment says when its turn to speak comes, or null. It may have waited behind other news, so it is held against the
        /// kaiju as it is now. An egg has no side to change: that the other team has fed it more stands in the egg's own box.
        /// </summary>
        public static string Moment(in View.Moments.MomentRequest q, KaijuState now, bool hatched) =>
            q.Id == View.Moments.MomentId.AllegianceTurns && (q.OfTheEgg || !hatched || now != q.Kaiju) ? null : Moment(q.Id, q.Kaiju, hatched);

        public const string WildEgg = "Too much corruption. It's hearing voices.", WentWild = "It's wild and frightened. Get clear!";   // word for word what the voice says, so one event has one banner

        /// <summary>The hatch in one sentence, the same wherever it is said.</summary>
        public static string Chose(KaijuState k)
        {
            switch (k)
            {
                case KaijuState.Azure: return "The kaiju chose Azure";
                case KaijuState.Crimson: return "The kaiju chose Crimson";
                case KaijuState.Berserk: return "The kaiju went wild";
                default: return "The kaiju chose nobody";
            }
        }

        /// <summary>The hatch as news: a wild one comes with what to do about it.</summary>
        public static string News(KaijuState k) => k == KaijuState.Berserk ? WentWild : Chose(k);

        /// <summary>Who is winning the egg: the very numbers the hatch compares. After the hatch, who it chose.</summary>
        public static string Fed(KaijuState k, bool hatched, double azure, double crimson)
        {
            if (hatched && k != KaijuState.Egg) return Chose(k);
            if (azure > crimson) return "Azure has fed it more";
            if (crimson > azure) return "Crimson has fed it more";
            return azure > 0 ? "Both have fed it the same" : "Nobody has fed it yet";
        }

        /// <summary>The last line of the egg's box: what somebody has to do for it, in the words of the goal line, and where the food is.</summary>
        public const string FeedIt = "Bring it biomass", BringIt = "Bring it your biomass", NoFood = "No biomass left", WillBeWild = "It will attack all", WildWord = "Wild";
        /// <summary>What "Wild 4%" is, in the place of that line while it is news (WildNews). Everybody who played asked.</summary>
        public const string WildMeans = "100%: attacks all";
        public static string ForTheEgg(HudState s) => s.BerserkLocked ? WillBeWild : s.CarryAmount > 0 && s.Carry == CarryKind.Biomass ? BringIt : s.NoBulb ? NoFood : FeedIt;

        /// <summary>How near the egg is to hatching wild. "35" beside a bar told nobody anything.</summary>
        static readonly string[] Share = new string[101];
        public static string Percent(int n) { n = Mathf.Clamp(n, 0, 100); return Share[n] ??= n.ToString(System.Globalization.CultureInfo.InvariantCulture) + "%"; }

        /// <summary>Over the egg when you feed it: who did. How much he gave stands at the top ("The egg ate 10"); the egg's own sum beside it (+100) was a second number for one meal.</summary>
        public static string FedPop(TeamId team) => team == TeamId.Azure ? "Azure fed it" : "Crimson fed it";

        /// <summary>The words of the full map and the cards about feeding: "allegiance" is a word no player knows.</summary>
        public const string DarkCrystals = "Dark crystals", CrystalSource = "Dark crystals: can turn it wild";
        /// <summary>At a bulb; before he has fed the egg for the first time in the words of what he sees.</summary>
        public const string PickUpBulbs = "to pick up biomass";
        public const string PickUpBiomass = "to pick up biomass", PickUpCrystals = "to pick up dark crystals";
        public const string FedBy = "FED BY", FeedSource = "Biomass: pick it up, feed the egg", FeedToWin = "FEED IT MORE TO WIN IT", FeedsEgg = "FEEDS THE EGG";
        public const string CarryMeaning = "What you carry. Biomass wins the egg for your team; dark crystals can turn it wild.";
        /// <summary>The same places once the egg has hatched: nothing talks about feeding it any more.</summary>
        public const string NoEggLeft = "There is no egg left to feed.", NoEggHover = "NO EGG TO FEED", CarryAfter = "What you carry. " + NoEggLeft,
            CarrySlows = "What you carry slows you down.";
        /// <summary>The map's list: a green bush and a dark crystal, before and after the hatch.</summary>
        public static string Source(bool dark, bool hatched) => hatched ? (dark ? "Dark crystals: no egg to feed" : "Biomass: no egg to feed") : dark ? CrystalSource : FeedSource;
        public const string CarryCard = "Biomass wins the egg for your team. Dark crystals can turn it wild.";

        /// <summary>The kaiju card's sub line and lines.</summary>
        public static string CardSub(KaijuState k) => Kaiju(k, true).ToUpperInvariant();
        /// <summary>The card about the kaiju. Once it has hatched it says the box's own sentence about whose it is now; what it was fed is told as
        /// what it was, never as the reason, and its corruption, which can change nothing any more, not at all.</summary>
        public static string[] CardLines(KaijuState k, bool hatched, double azure, double crimson, int corruption) => hatched && k != KaijuState.Egg ? new[]
        {
            MatchScreenTwo.EggLine(k, true) + ".",
            "As an egg it was fed " + (int)System.Math.Round(azure) + " by Azure and " + (int)System.Math.Round(crimson) + " by Crimson.",
        } : new[]
        {
            Fed(k, hatched, azure, crimson) + ". Azure " + (int)System.Math.Round(azure) + ", Crimson " + (int)System.Math.Round(crimson) + ".",
            "It fights for the team that fed it more before it hatched.",
            Corruption + " " + corruption + ". " + AtFull + ".",
            "A wild kaiju attacks both teams.",
        };

        /// <summary>The kaiju box's first line: the hatch, then who the kaiju fights for.</summary>
        public static string Kaiju(KaijuState k, bool hatched)
        {
            if (!hatched || k == KaijuState.Egg) return HatchesIn;
            switch (k)
            {
                case KaijuState.Azure: return "Fights for Azure";
                case KaijuState.Crimson: return "Fights for Crimson";
                case KaijuState.Berserk: return "Fights everyone";
                default: return "Has no side";
            }
        }

        /// <summary>The word over its health bar.</summary>
        public static string OverHead(KaijuState k) => k == KaijuState.Berserk ? "Wild" : Kaiju(k, true);

        /// <summary>What the voice says, in the screen's own words where they differ: a corrupted kaiju is wild, nothing else.
        /// The two lines about corruption are read out as they are written: confused and frightened, never angry. Null: only
        /// the voice says it. A banner is for news that comes once a match: who has the hill is on the goal line (and under the
        /// score), the start and the last seconds have their own words.</summary>
        public static string Spoken(Audio.AnnouncerTrigger t, string said)
        {
            switch (t)
            {
                case Audio.AnnouncerTrigger.HatchAzure: return Chose(KaijuState.Azure);
                case Audio.AnnouncerTrigger.HatchCrimson: return Chose(KaijuState.Crimson);
                case Audio.AnnouncerTrigger.HatchNeutral: return Chose(KaijuState.Neutral);
                case Audio.AnnouncerTrigger.KaijuKnockedOut: return SecondHalf.On ? null : KaijuDown;   // with the rule KaijuMoments writes it: it knows whose it was
                case Audio.AnnouncerTrigger.KaijuRecovers: return KaijuUp;
                case Audio.AnnouncerTrigger.MatchStart:
                case Audio.AnnouncerTrigger.HillTaken:
                case Audio.AnnouncerTrigger.HillTakenByEnemy:
                case Audio.AnnouncerTrigger.HillLost:
                case Audio.AnnouncerTrigger.HillContested:
                case Audio.AnnouncerTrigger.KaijuHill:
                case Audio.AnnouncerTrigger.EggSoon:
                case Audio.AnnouncerTrigger.FinalMinute:   // LastMinute writes it, by the clock on the screen
                case Audio.AnnouncerTrigger.MultiKo2:
                case Audio.AnnouncerTrigger.MultiKo3:
                case Audio.AnnouncerTrigger.MultiKo4:
                case Audio.AnnouncerTrigger.Victory:
                case Audio.AnnouncerTrigger.Defeat:
                case Audio.AnnouncerTrigger.Draw: return null;
                default: return said;
            }
        }

        /// <summary>The first knock-out of the match, with the name of who did it; by nobody (a fall, the kaiju): who is out.</summary>
        public static string FirstKnockOut(World w, int by, int who, int me)
        {
            if (by >= 0 && by < w.ActorCount && by != who) return (by == me ? "You" : NameOf(w, by)) + " got the first knock-out";
            return who < 0 || who >= w.ActorCount ? null : who == me ? "You were knocked out first" : NameOf(w, who) + " was knocked out first";
        }

        static string NameOf(World w, int id) => View.Mechanics.DepthNames.OrFallback(id, TeamName(w.Actors[id].Team) + " " + KillWords.ClassName(w.Actors[id].Cls));

        /// <summary>The line under the corruption bar. None after the hatch: the head in the box and its first line say it.</summary>
        public static string Note(KaijuState k, bool hatched, int corruption)
        {
            if (!hatched || k == KaijuState.Egg) return corruption >= DemoHooks.CorruptionMax ? "It will attack all" : AtFull;
            return string.Empty;
        }

        /// <summary>hot: about to hatch; purple: the corruption has turned the egg (NewKaijuEgg.Purple).</summary>
        public static string KaijuIcon(KaijuState k, bool hatched, bool hot, bool purple = false)
        {
            if (!hatched || k == KaijuState.Egg) return Ui.UiIcons.EggFor(hot ? Ui.UiIcons.EggCracking : Ui.UiIcons.Egg, purple);
            return Ui.UiIcons.Adult[k == KaijuState.Azure ? 1 : k == KaijuState.Crimson ? 2 : k == KaijuState.Berserk ? 3 : 0];
        }

        static readonly string[] Times = new string[3600];

        /// <summary>"17:12", "1:12", "0:09"; each is built once.</summary>
        public static string Clock(double seconds)
        {
            int s = Mathf.Clamp((int)System.Math.Ceiling(seconds - 1e-6), 0, Times.Length - 1);
            return Times[s] ??= (s / 60).ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + (s % 60).ToString("00", System.Globalization.CultureInfo.InvariantCulture);
        }

        static readonly string[] Seconds = new string[(int)HotSeconds + 1];

        /// <summary>"8 sec" ("sec", because a lone chunky s beside a number reads as a dollar sign).</summary>
        public static string Sec(int s)
        {
            s = Mathf.Clamp(s, 0, Seconds.Length - 1);
            return Seconds[s] ??= s.ToString(System.Globalization.CultureInfo.InvariantCulture) + " sec";
        }

        static readonly string[] Far = new string[1000];

        /// <summary>"31 m"</summary>
        public static string Metres(double d)
        {
            int m = Mathf.Clamp((int)System.Math.Round(d), 0, Far.Length - 1);
            return Far[m] ??= m.ToString(System.Globalization.CultureInfo.InvariantCulture) + " m";
        }

        static readonly string[] Hard = new string[1000];

        /// <summary>"38!": a hit from behind or on an opening.</summary>
        public static string HardHit(int v)
        {
            v = Mathf.Clamp(v, 0, Hard.Length - 1);
            return Hard[v] ??= v.ToString(System.Globalization.CultureInfo.InvariantCulture) + "!";
        }
    }

    /// <summary>Colours and letters of the match screen that are not team colours. They follow the match's look (MenuLook.WoodMatch).</summary>
    public static class DemoHudLook
    {
        static readonly Color WoodInk = CMTokens.ParseHex("#211522"), WoodCream = CMTokens.ParseHex("#F7F0E3"), WoodTray = CMTokens.ParseHex("#2A1A1C"), WoodBack = CMTokens.ParseHex("#160D12");

        public static bool Bold => Menu.MenuLook.BoldMatch;
        public static Color Ink => Bold ? Menu.BoldLook.Ink : WoodInk;
        public static Color Cream => Bold ? Menu.BoldLook.Cream : WoodCream;
        public static Color Tray => Bold ? Menu.BoldLook.Navy.Face : WoodTray;
        public static Color BarBack => Bold ? Menu.BoldLook.Hollow.Face : WoodBack;
        /// <summary>Numbers and the big words.</summary>
        public static Typeface Letters => Bold ? CMTokens.Lean : CMTokens.Chunky;
        /// <summary>The YOU sign is the same in both looks.</summary>
        public static readonly Color Dark = CMTokens.ParseHex("#3A2010");
        public static readonly Color FaceAzure = CMTokens.ParseHex("#1B6E80"), FaceCrimson = CMTokens.ParseHex("#8A2F38");
        public static readonly Color Low = CMTokens.ParseHex("#FF8A3D"), Heal = CMTokens.ParseHex("#5CE38A"), Hard = CMTokens.ParseHex("#FFA3DC");
        public static readonly Color You = CMTokens.ParseHex("#FFE08A"), Bio = CMTokens.ParseHex("#B7F238"), Ice = CMTokens.ParseHex("#BFEFFF");
        public static readonly Color Corrupt = CMTokens.ParseHex("#8B3FD1"), CorruptHot = CMTokens.ParseHex("#C04BFF"), CorruptWord = CMTokens.ParseHex("#E3C8FF"),
            CorruptNumber = CMTokens.ParseHex("#F0B8FF");
    }
}
