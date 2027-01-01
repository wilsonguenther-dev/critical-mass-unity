using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The one switch for changes to the size, the place or the look of the approved match screen. The owners said yes on
    /// 2026-12-31; the screen before it is <see cref="Default"/> = false, or a film started with -without matchScreenTwo. On:
    /// a quiet first ten seconds, who scores under the score, a gold clock at the end, two lines in the egg box, a gold bar for
    /// the player, no names over the others until they are asked for, three lines of knock-outs that are about the player, the
    /// painted picture under the corner map, and a scoreboard with four columns.
    /// </summary>
    public static class MatchScreenTwo
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = true;

        public const string Flag = "-matchScreenTwo";
        /// <summary>Tests and pictures: on or off whatever the start line says.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => Override ?? _asked;

        /// <summary>The map, the egg box and the demo tools tag wait this long; the tag goes again a little later.</summary>
        public const double QuietSeconds = 10, TagSeconds = 5, FadeSeconds = 0.4;
        /// <summary>From here the clock is gold and the line under the score says who leads.</summary>
        public const double LastSeconds = 30;
        public const float ClockGrows = 1.25f;

        /// <summary>How much of a box shows at this moment of the match, 0 to 1. Pure.</summary>
        public static float Shows(DemoBox b, double matchTime, bool freePlay)
        {
            if (freePlay || (b != DemoBox.Map && b != DemoBox.Kaiju && b != DemoBox.Tag)) return 1f;
            float come = Mathf.Clamp01((float)((matchTime - QuietSeconds) / FadeSeconds));
            return b != DemoBox.Tag ? come : come * Mathf.Clamp01((float)((QuietSeconds + TagSeconds - matchTime) / FadeSeconds));
        }

        /// <summary>Fades a box that is on (its owner switches it off at nothing, so it takes no space from the markers).</summary>
        internal static void Fade(RectTransform box, float a)
        {
            if (box == null) return;
            if (!box.TryGetComponent(out CanvasGroup g))
            {
                if (a >= 1f) return;
                g = box.gameObject.AddComponent<CanvasGroup>();
            }
            if (g.alpha != a) g.alpha = a;
        }

        // Why the points go up: who is on the hill. "Crimson is scoring" did not say it, and somebody in his base thought that he was on it.
        static readonly string[] Scoring = { "Nobody is on the hill", "Azure is on the hill and scores", "Crimson is on the hill and scores", "Both teams are on the hill: no points" };
        /// <summary>The same behind "Azure leads by 12.", where there is less room.</summary>
        static readonly string[] Holds = { "Nobody is on the hill", "Azure is on the hill", "Crimson is on the hill", "Both are on the hill" };
        /// <summary>Both teams are in the ring and one of them scores all the same: why. By heads, or, with as many heads or fewer, by a Warrior (MechRules.HillWeight).</summary>
        static readonly string[] More = { "More Azure on the hill: they score", "More Crimson on the hill: they score" },
            Double = { "Warriors count twice: Azure scores", "Warriors count twice: Crimson scores" };
        static readonly string[,,] Leads = new string[4, 2, 1000];
        static readonly string[] Tied = new string[4];

        /// <summary>The line under the score: who scores now, and in the last seconds also who leads. Each is built once.</summary>
        public static string Chip(HudState s) => Chip(s, Say(s));

        /// <summary>What the line says of the hill, without the words: who scores, and why. ChipHold holds it, so that the words stand long enough to be read.</summary>
        public static ChipSay Say(HudState s)
        {
            int i = s.Hill == HillState.Azure ? 1 : s.Hill == HillState.Crimson ? 2 : s.Hill == HillState.Contested ? 3 : 0;
            if (s.KaijuBlocksHill >= 0 && s.KaijuBlocksHill + 1 == i) i = 0;
            bool late = Late(s);
            return new ChipSay(i, late ? ChipWhy.None : i == 0 && s.KaijuBlocksHill >= 0 ? ChipWhy.Blocked : Why(s, i));
        }

        /// <summary>The last seconds: the line also says who leads.</summary>
        public static bool Late(HudState s) => !s.FreePlay && s.ClockRemaining <= LastSeconds;

        /// <summary>The words for it. The numbers in them (who leads by how much, when the hill opens) are always those of now.</summary>
        public static string Chip(HudState s, ChipSay say)
        {
            if (s.HillOpensIn > 0) return HillOpens.In(s.HillOpensIn);
            int i = say.Who;
            if (!Late(s)) return say.Why == ChipWhy.Blocked ? "Nobody is scoring" : say.Why == ChipWhy.More ? More[i - 1] : say.Why == ChipWhy.Double ? Double[i - 1] : Scoring[i];
            int by = Mathf.Min(999, Mathf.Abs(s.ScoreAzure - s.ScoreCrimson));
            if (by == 0) return Tied[i] ??= "Tied. " + Holds[i];
            int t = s.ScoreAzure > s.ScoreCrimson ? 0 : 1;
            return Leads[i, t, by] ??= DemoHudWords.TeamName((TeamId)t) + " leads by " + NumberCache.Int(by) + ". " + Holds[i];
        }

        static ChipWhy Why(HudState s, int i)
        {
            if ((i != 1 && i != 2) || s.OnHillAzure <= 0 || s.OnHillCrimson <= 0) return ChipWhy.None;
            int heads = s.OnHillAzure - s.OnHillCrimson, counted = s.CountedAzure - s.CountedCrimson;
            if (i == 2) { heads = -heads; counted = -counted; }
            return heads > 0 ? ChipWhy.More : counted > 0 ? ChipWhy.Double : ChipWhy.None;
        }

        /// <summary>The egg box's two lines.</summary>
        public static string EggLine(KaijuState k, bool hatched, bool down = false)
        {
            if (!hatched || k == KaijuState.Egg) return DemoHudWords.HatchesIn;
            if (down) return DemoHudWords.DownFor;
            switch (k)
            {
                case KaijuState.Azure: return "It fights for Azure";
                case KaijuState.Crimson: return "It fights for Crimson";
                case KaijuState.Berserk: return "It fights everyone";
                default: return "It has no side";
            }
        }

        /// <summary>The second line of the box once it has hatched: whose it is. One that is down and comes back only much later is nobody's, as the news said.</summary>
        public static string SideLine(KaijuState k, bool down) => down && DemoHudWords.Nobodys(k) ? DemoHudWords.NobodyNow : EggLine(k, true);

        public static string FedLine(double azure, double crimson) =>
            azure > crimson ? "Azure fed it more" : crimson > azure ? "Crimson fed it more" : azure > 0 ? "Feed it more to win" : "Nobody has fed it yet";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _asked = (Default || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), Flag) >= 0) && !Game.FilmLooks.Without(Flag);
        }
    }
}
