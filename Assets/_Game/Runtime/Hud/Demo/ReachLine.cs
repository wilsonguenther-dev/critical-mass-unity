using System;
using CriticalMass.Runtime.Audio.Sound;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>What the reach line is saying (the wording, which has some hysteresis; the truth under it has none).</summary>
    public enum ReachSay { None, Level, Behind, HoldOn, Wins }

    /// <summary>
    /// The reach line (idea: the last 90 seconds). One short line under the score, in the results page's own late window
    /// (EndStory: the last LateMost seconds, or LateShare of a shorter match), that tells the truth by plain arithmetic of the
    /// scoring as it is: a hill second is one point to the side that owns the hill (Sim/Core/Hill.cs), nobody scores on an empty or
    /// contested hill, and in the demo nothing else adds to a score (Comeback's rally credit is the only rule that could, and the
    /// line says nothing when it is on). The trailing side can add at most one point per second left and the side ahead never
    /// loses any; so the match is out of reach when the gap is more than the seconds left plus the draw margin
    /// (Match.DecideWinner). While it can be caught: "Crimson needs 38 s of hill". Once it cannot: MATCH POINT (MomentTriggers asks
    /// <see cref="MatchPoint"/>), the side ahead reads "Out of reach. Hold on: 40 s" and everybody else "Out of reach: Azure wins".
    /// View and words only: it reads the World and never writes it; no rule, score, timer or computer player changes.
    /// It waits for a yes: <see cref="Default"/> = false. A game started with -reachLine has it; tests, pictures and the Editor set
    /// <see cref="Override"/>, which is read every frame, so it may change in a match.
    /// </summary>
    public static class ReachLine
    {
        /// <summary>The owners' yes.</summary>
        public const bool Default = false;
        public const string Flag = "-reachLine";
        /// <summary>Tests, pictures and the Editor: on or off whatever the start line says. Read every frame, so it may change in a match.</summary>
        public static bool? Override;
        static bool _asked = Default;
        public static bool On => Override ?? _asked;

        // ---- the numbers, all in one place

        /// <summary>The wording's hysteresis (hill seconds): a side is named as behind once it trails by LevelOut, and the line says
        /// level again only when the gap is LevelIn or less, so a hill that changes hands every second does not make it flicker.</summary>
        public const double LevelIn = 0.5, LevelOut = 1.0;
        /// <summary>Its letters: no smaller than the match screen's reading floor (TvSize.Words, DemoHudView.LineWordsPx).</summary>
        public const int WordsPx = 28, LeastPx = 26;
        public const float BoxW = 600f, BoxH = 40f, Gap = 6f, PulseSeconds = 0.6f, PulseGrow = 0.14f;

        // ---- small sums (pure; tests)

        /// <summary>The results page's late window for a match of this length (sim seconds).</summary>
        public static double Window(double matchSeconds) => Math.Min(EndStory.LateMost, EndStory.LateShare * Math.Max(0, matchSeconds));

        /// <summary>The most hill seconds one side can still add with left sim seconds to go: one a tick, and the tick the whistle
        /// blows on still counts (Match.MatchSystem runs after the hill).</summary>
        public static double MostGain(double left, double simHz)
        {
            if (!(left > 0)) return 0;
            if (!(simHz > 0)) return left;
            return Math.Ceiling(left * simHz - 1e-6) / simHz;
        }

        /// <summary>The side ahead wins whatever happens now: even if the side behind holds every second left, it stays more than
        /// the draw margin ahead. gap = Azure minus Crimson, either sign.</summary>
        public static bool OutOfReach(double gap, double left, double simHz, double drawEps) => Math.Abs(gap) - MostGain(left, simHz) > drawEps;

        /// <summary>Who the words name as behind: 0 Azure, 1 Crimson, -1 level. gap = Azure minus Crimson.</summary>
        public static int Behind(int said, double gap)
        {
            int now = gap >= LevelOut ? 1 : gap <= -LevelOut ? 0 : -1;
            if (said == 1 && gap > LevelIn) return 1;
            if (said == 0 && gap < -LevelIn) return 0;
            return now;
        }

        /// <summary>Seconds of hill the side behind needs to draw level: whole seconds on the clock, at least 1.</summary>
        public static int Needs(double gap, double pace) => Math.Max(1, (int)Math.Ceiling(Math.Abs(gap) / (pace > 0 ? pace : 1) - 1e-6));

        /// <summary>The arithmetic holds for these rules: nothing but a held hill adds to a score.</summary>
        public static bool Known(World w) => w != null && w.Config != null && !HudState.NoHillIn(w.Config) &&
                                             !(Comeback.On(w) && w.Config.Depth.Comeback.RallyOn);

        /// <summary>The line's time: a match that ends by itself, inside its late window, still being played.</summary>
        public static bool InWindow(World w) =>
            Known(w) && !DemoHooks.FreePlay(w) && w.Match.Phase == MatchPhase.Playing &&
            w.Config.MatchSeconds - w.Match.Time <= Window(w.Config.MatchSeconds);

        /// <summary>MomentTriggers with the switch on: MATCH POINT only when it is truly out of reach, inside the line's window.
        /// lead: +1 Azure, -1 Crimson.</summary>
        public static bool MatchPoint(World w, out int lead)
        {
            lead = 0;
            if (!InWindow(w)) return false;
            double gap = w.Match.HillSeconds.Azure - w.Match.HillSeconds.Crimson;
            if (!OutOfReach(gap, w.Config.MatchSeconds - w.Match.Time, w.Config.SimHz, w.Config.DrawEpsilonSeconds)) return false;
            lead = gap > 0 ? 1 : -1;
            return true;
        }

        // ---- the words: each built once

        public const string LevelWords = "Level: the hill decides it";
        static readonly string[] WinsWords = { "Out of reach: Azure wins", "Out of reach: Crimson wins" };
        static readonly string[,] NeedsWords = new string[2, 1000];
        static readonly string[] HoldWords = new string[1000];

        static int Cap(int n, int size) => n < 0 ? 0 : n >= size ? size - 1 : n;
        public static string NeedsLine(int behind, int seconds) =>
            NeedsWords[behind, Cap(seconds, 1000)] ??= DemoHudWords.TeamName((TeamId)behind) + " needs " + Cap(seconds, 1000) + " s of hill";
        public static string HoldLine(int seconds) => HoldWords[Cap(seconds, 1000)] ??= "Out of reach. Hold on: " + Cap(seconds, 1000) + " s";
        public static string WinsLine(int lead) => WinsWords[lead > 0 ? 0 : 1];

        /// <summary>The whole choice (pure; tests): what to say to a player of team mine (-1: nobody's), the line's side and number.</summary>
        public static ReachSay Say(bool inWindow, bool outOfReach, int behind, int lead, int mine)
        {
            if (!inWindow) return ReachSay.None;
            if (!outOfReach) return behind < 0 ? ReachSay.Level : ReachSay.Behind;
            int loser = lead > 0 ? 1 : 0;
            return mine >= 0 && mine != loser ? ReachSay.HoldOn : ReachSay.Wins;
        }

        // ---- the line on the screen

        static ReachLineView _view;
        static int _behind = -1;
        static World _world;

        /// <summary>Every frame, from DemoHudView after the line under the score was laid: one call in.</summary>
        public static void Show(DemoHudView hud, World w, HudState s)
        {
            if (hud == null) return;
            if (!On || w == null || s == null)
            {
                if (_view != null) _view.Hide();
                return;
            }
            if (!ReferenceEquals(_world, w)) { _world = w; _behind = -1; }
            if (_view == null || !_view.Of(hud)) _view = ReachLineView.Make(hud);
            bool window = InWindow(w) && !HudZones.FullPanelHeld;
            if (!window) { _view.Hide(); return; }

            GameConfig c = w.Config;
            MatchState m = w.Match;
            double gap = m.HillSeconds.Azure - m.HillSeconds.Crimson, left = c.MatchSeconds - m.Time;
            _behind = Behind(_behind, gap);
            bool out_ = OutOfReach(gap, left, c.SimHz, c.DrawEpsilonSeconds);
            int lead = gap > 0 ? 1 : -1, mine = s.HasPlayer ? (int)s.Team : -1;
            ReachSay say = Say(true, out_, _behind, lead, mine);
            string words;
            Color colour;
            switch (say)
            {
                case ReachSay.Level: words = LevelWords; colour = DemoHudLook.Cream; break;
                case ReachSay.Behind: words = NeedsLine(_behind, Needs(gap, MatchSpeed.DisplayPace)); colour = CMTokens.TeamInk((TeamId)_behind); break;
                case ReachSay.HoldOn: words = HoldLine((int)Math.Ceiling(s.ClockRemaining - 1e-6)); colour = CMTokens.TeamInk((TeamId)mine); break;
                case ReachSay.Wins: words = WinsLine(lead); colour = CMTokens.TeamInk(lead > 0 ? TeamId.Azure : TeamId.Crimson); break;
                default: _view.Hide(); return;
            }
            _view.Set(hud, words, colour);
        }

        /// <summary>The words on the line now ("" = none), for tests and pictures.</summary>
        public static string Words => _view != null && _view.Shown ? _view.Said : string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Override = null;
            _view = null;
            _world = null;
            _behind = -1;
            _asked = Default || Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, Flag, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>The reach line's plate and words: its own small canvas under the match screen's safe root, laid just under the line
    /// under the score (or where that line would be when it is empty), so it never covers the score, the clock or the news.</summary>
    public sealed class ReachLineView : MonoBehaviour
    {
        DemoHudView _hud;
        RectTransform _rt;
        Text _words;
        float _pulseAt = -100f, _scale = -1f, _y = float.NaN;
        string _said;
        public bool Shown => _rt != null && _rt.gameObject.activeSelf;
        public string Said => _said ?? string.Empty;
        public bool Of(DemoHudView hud) => this != null && ReferenceEquals(_hud, hud);

        public static ReachLineView Make(DemoHudView hud)
        {
            RectTransform score = hud.Box(DemoBox.Score);
            Transform safe = score != null ? score.parent : hud.transform;
            RectTransform rt = MenuUi.Rt(safe, "Reach Line");
            rt.gameObject.AddComponent<Canvas>();   // its own batch, as the boxes have
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(ReachLine.BoxW, ReachLine.BoxH);
            ReachLineView v = rt.gameObject.AddComponent<ReachLineView>();
            v._hud = hud;
            v._rt = rt;
            DemoHudUi.Plate(rt, "Plate", 0f, 0f, ReachLine.BoxW, ReachLine.BoxH, 0.92f, 7f, 2f);
            v._words = DemoHudUi.Words(rt, "Words", CMTokens.Ui, ReachLine.WordsPx, DemoHudLook.Cream, TextAnchor.MiddleCenter,
                ReachLine.BoxW * 0.5f, 29f, ReachLine.BoxW - 24f, "", 1.8f);
            ContainedText.Of(v._words)?.Configure(ReachLine.WordsPx, ReachLine.LeastPx, 1);
            HudKeepOut.Add(rt);
            rt.gameObject.SetActive(false);
            return v;
        }

        public void Hide()
        {
            if (_rt != null && _rt.gameObject.activeSelf) _rt.gameObject.SetActive(false);
        }

        public void Pulse() => _pulseAt = Time.unscaledTime;

        int _frame = -10;

        /// <summary>No word from the match screen for a whole frame (its kaiju box was not laid): the line goes, it never stands stale.</summary>
        void LateUpdate()
        {
            if (_frame < Time.frameCount - 1) Hide();
        }

        public void Set(DemoHudView hud, string words, Color colour)
        {
            if (_rt == null) return;
            _frame = Time.frameCount;
            if (!_rt.gameObject.activeSelf) _rt.gameObject.SetActive(true);
            Place(hud);
            if (!ReferenceEquals(_said, words))
            {
                _said = words;
                HudText.Set(_words, words);
            }
            DemoHudUi.Colour(_words, colour);
            float t = (Time.unscaledTime - _pulseAt) / ReachLine.PulseSeconds;
            float grow = t >= 0f && t < 1f ? 1f + ReachLine.PulseGrow * Mathf.Sin(t * Mathf.PI) : 1f;
            if (_words.rectTransform.localScale.x != grow) _words.rectTransform.localScale = new Vector3(grow, grow, 1f);
        }

        /// <summary>Under the line under the score when it shows, in its place when it does not; as large as that line is drawn.</summary>
        void Place(DemoHudView hud)
        {
            RectTransform line = hud.Box(DemoBox.Line);
            float z = DemoHudLayout.Zoom(DemoBox.Line), y;
            if (line != null)
            {
                float top = -line.anchoredPosition.y;
                y = top + (line.gameObject.activeSelf ? line.sizeDelta.y * line.localScale.y + ReachLine.Gap : 0f);
            }
            else y = DemoHudLayout.LineY;
            if (z != _scale) { _scale = z; _rt.localScale = new Vector3(z, z, 1f); }
            if (y != _y) { _y = y; _rt.anchoredPosition = new Vector2(0f, -y); }
        }
    }
}
