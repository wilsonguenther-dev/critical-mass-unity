using CriticalMass.Runtime.Audio;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The end of a demo match, from the whistle to the results page: "Time!" lands, the picture slows down for a breath, the
    /// winners cheer, then the page comes. Any new press skips it. The sim has already stopped when this starts (SimStep does
    /// nothing after the end, and its clock runs on unscaled time), so slowing Unity's own clock slows only water, cloth, hair
    /// and particles. FlowDirector runs it; MatchEndingView draws it.
    /// </summary>
    public static class MatchEnding
    {
        public const float Seconds = 2.5f;
        /// <summary>A press counts from here on: a player who was still swinging at the whistle sees it land first.</summary>
        public const float SkipFrom = 0.7f;
        /// <summary>Everybody stands as the whistle found him until here, and the picture is back at full speed there.</summary>
        public const float HoldSeconds = 0.5f, FullSpeedAt = 0.8f;
        public const float SlowPace = 0.2f;
        /// <summary>The boxes of the match go when the words have landed (a few frames in, so their last numbers are counted).</summary>
        public const float BoxesUntil = 0.12f;
        /// <summary>The clock is counted down from this second.</summary>
        public const int CountFrom = 10;
        /// <summary>From here down the number is gold.</summary>
        public const int GoldFrom = 3;
        public const string Word = "Time!";
        /// <summary>Switch, OFF by default (it adds to an approved moment): under "Time!" the winner's name lands on a plate
        /// of the winner's colour once the held pose is over, so the last second says who won before the page does.</summary>
        public static bool WinnerBeat = false;
        /// <summary>The winner's plate comes at the end of the held pose.</summary>
        public const float WinnerFrom = HoldSeconds;

        static float _t = -1f;
        static bool _pressed, _over, _calm;
        static SkipGate _gate;

        /// <summary>Seconds since the whistle; under 0 = no match is ending.</summary>
        public static float T => _t;
        public static bool On => _t >= 0f;
        public static bool Over => _over;
        public static bool BoxesAway => _t >= BoxesUntil;
        /// <summary>The fighters are held in their last pose.</summary>
        public static bool Holding => On && !_calm && _t < HoldSeconds;
        /// <summary>How fast the picture runs now, 1 = as always.</summary>
        public static float Pace => On ? PaceAt(_t, _calm) : 1f;

        /// <summary>Pure: slow from the first frame, back to full speed as the cheering starts. Reduced motion: never slow.</summary>
        public static float PaceAt(float t, bool calm) =>
            calm || t < 0f || t >= FullSpeedAt ? 1f : t < HoldSeconds ? SlowPace : Mathf.SmoothStep(SlowPace, 1f, (t - HoldSeconds) / (FullSpeedAt - HoldSeconds));

        /// <summary>The number to show with this much on the clock, 0 = none. It is the number the clock shows. Pure.</summary>
        public static int Count(double remaining)
        {
            if (!(remaining > 0) || remaining > CountFrom) return 0;
            return (int)System.Math.Ceiling(remaining - 1e-6);
        }

        /// <summary>The sound of a second: a stone tick, and a little higher for the last one.</summary>
        public static string TickOf(int n) => n == 1 ? "match-count-last" : "match-count";

        /// <summary>How large the words are t seconds after they came: they drop onto the screen. Pure.</summary>
        public static float SizeAt(float t, float from, float seconds, bool calm)
        {
            if (calm || t >= seconds) return 1f;
            float k = 1f - Mathf.Clamp01(t / seconds);
            return 1f + (from - 1f) * k * k;
        }

        public static void Begin()
        {
            _t = 0f;
            _pressed = _over = false;
            _calm = UiMotion.Reduced;
            _gate = new SkipGate(SkipFrom);
            Time.timeScale = Pace;
        }

        /// <summary>One frame. down: any key or button is held. A press ends it one frame later, so the same press never
        /// reaches the page.</summary>
        public static void Tick(float dt, bool down)
        {
            if (!On) return;
            _t += Mathf.Max(0f, dt);
            _over = _pressed || _t >= Seconds;
            _pressed |= _gate.Update(_t, down);
            Time.timeScale = Pace;
        }

        public static void Stop()
        {
            if (!On) return;
            _t = -1f;
            _over = _pressed = false;
            Time.timeScale = 1f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _t = -1f; _over = _pressed = _calm = false; Time.timeScale = 1f; }
    }

    /// <summary>
    /// Draws the last ten seconds as one large number under the goal line, and "Time!" after them. Everything is made while the
    /// game loads; in the match only the number's words change, once a second.
    /// </summary>
    [GameOverlay(Order = 63, Scope = OverlayScope.MatchOnly)]
    [DefaultExecutionOrder(206)]   // after DemoHudView
    public sealed class MatchEndingView : MonoBehaviour
    {
        /// <summary>Where they stand, in the 1920 x 1080 reference. The number keeps clear of the line of news above it.</summary>
        public static readonly Rect NumberBox = new Rect(877f, 176f, 166f, 132f), WordBox = new Rect(600f, 330f, 720f, 214f),
            WinnerBox = new Rect(640f, 566f, 640f, 124f);
        const float NumberDrop = 0.18f, WordDrop = 0.16f;

        SimDriverBehaviour _driver;
        Canvas _canvas;
        CanvasGroup _wordFade;
        RectTransform _number, _word, _winner;
        BoldShape _winnerPlate;
        Text _winnerWords;
        MatchResult _winnerShown = MatchResult.None;
        Text _digits;
        int _shown;
        float _since;

        /// <summary>The number on the screen, 0 = none (tests).</summary>
        public int Shown => _shown;
        public bool WordShown => _word != null && _word.gameObject.activeSelf;

        void Awake() => _driver = GetComponent<SimDriverBehaviour>();

        void Start()
        {
            if (!DemoHud.Active) { enabled = false; return; }
            Build(transform);
        }

        /// <summary>The number stands under the line of news, wherever that is.</summary>
        public static Rect NumberAt
        {
            get
            {
                Rect r = NumberBox;
                r.y += DemoHudLayout.Of(DemoBox.Line, false, false).yMax - 160f;
                return r;
            }
        }

        bool _tv;

        public void Build(Transform parent)
        {
            if (_canvas != null) return;
            _canvas = FeedUi.MakeCanvas(parent, "Match Ending", DemoHudView.SortingOrder + 1);
            RectTransform space = MenuUi.Rt(_canvas.transform, "Space");
            space.anchorMin = space.anchorMax = new Vector2(0.5f, 1f);
            space.pivot = new Vector2(0.5f, 1f);
            space.sizeDelta = new Vector2(HudLayout.RefW, HudLayout.RefH);

            _number = Group(space, "Last Seconds", NumberAt);
            BoldLook.Flat(_number, "Plate", BoldLook.Navy.Clear(0.92f), 6f, 4f, NumberBox.width - 12f, NumberBox.height - 8f, 26f, 5f, 4f);
            _digits = DemoHudUi.Words(_number, "Number", DemoHudLook.Letters, 96, DemoHudLook.Cream, TextAnchor.MiddleCenter, NumberBox.width * 0.5f - 2f, 98f, 150f, "10", 0f);
            HudKeepOut.Add(_number);   // no marker slides under it

            _word = Group(space, "Time", WordBox);
            _wordFade = _word.gameObject.AddComponent<CanvasGroup>();
            BoldLook.Plate(_word, "Plate", BoldLook.Gold, 20f, 10f, WordBox.width - 40f, WordBox.height - 34f, 16f, 46f, 8f);
            DemoHudUi.Words(_word, "Word", DemoHudLook.Letters, 168, DemoHudLook.Bold ? BoldLook.OnGold : DemoHudLook.Dark, TextAnchor.MiddleCenter, WordBox.width * 0.5f, 156f, 640f, MatchEnding.Word, 0f);

            if (!MatchEnding.WinnerBeat) return;
            _winner = Group(space, "Winner", WinnerBox);
            _winnerPlate = BoldLook.Plate(_winner, "Plate", BoldLook.Navy, 14f, 8f, WinnerBox.width - 28f, WinnerBox.height - 16f, 12f, 30f, 6f);
            _winnerWords = DemoHudUi.Words(_winner, "Word", DemoHudLook.Letters, 80, DemoHudLook.Cream, TextAnchor.MiddleCenter, WinnerBox.width * 0.5f, 88f, 580f, "", 0f);
        }

        /// <summary>The winner's plate (WinnerBeat only): the winner's colour and name, from the end of the held pose.</summary>
        public void ShowWinner(float t, MatchResult winner, bool calm)
        {
            if (_winner == null) return;
            bool on = t >= MatchEnding.WinnerFrom;
            DemoHudUi.Show(_winner, on);
            if (!on) return;
            if (winner != _winnerShown)
            {
                _winnerShown = winner;
                _winnerPlate.Paint = winner == MatchResult.Azure ? BoldLook.Azure : winner == MatchResult.Crimson ? BoldLook.Crimson : BoldLook.Navy;
                _winnerPlate.SetVerticesDirty();
                HudText.Set(_winnerWords, CriticalMass.Runtime.Menus.ResultsWords.Title(winner));
            }
            Scale(_winner, MatchEnding.SizeAt(t - MatchEnding.WinnerFrom, 1.3f, WordDrop, calm));
        }

        /// <summary>A group that grows from its own middle.</summary>
        static RectTransform Group(RectTransform space, string name, Rect r)
        {
            RectTransform rt = MenuUi.Rt(space, name);
            rt.gameObject.AddComponent<Canvas>();   // its size changes for a few frames: only it is drawn again
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = r.size;
            rt.anchoredPosition = new Vector2(r.center.x, -r.center.y);
            rt.gameObject.SetActive(false);
            return rt;
        }

        void LateUpdate()
        {
            World w = _driver != null ? _driver.World : null;
            if (_canvas == null || w == null) return;
            if (_tv != TvSize.On)
            {
                _tv = TvSize.On;
                _number.anchoredPosition = new Vector2(NumberAt.center.x, -NumberAt.center.y);
            }
            bool playing = w.Match.Phase == MatchPhase.Playing && !HudZones.FullPanelHeld && GameFlow.State != FlowState.Results;
            int n = playing ? MatchEnding.Count(Match.GetMatchClock(w).Remaining) : 0;
            if (n > 0 || MatchEnding.On) FeedUi.Refresh(_canvas);
            Show(n, MatchEnding.T, UiMotion.Reduced, Time.unscaledDeltaTime);
            if (_winner != null)
            {
                MatchResult r = w.Match.Winner != MatchResult.None ? w.Match.Winner
                    : Match.DecideWinner(w.Match.HillSeconds.Azure, w.Match.HillSeconds.Crimson, w.Config.DrawEpsilonSeconds);
                ShowWinner(MatchEnding.T, r, UiMotion.Reduced);
            }
        }

        /// <summary>n: the second to show, 0 = none. t: seconds since the whistle, under 0 = not yet.</summary>
        public void Show(int n, float t, bool calm, float dt)
        {
            if (n != _shown)
            {
                // counted once, however the clock got here; a match picked up in the middle does not start with a bang
                bool tick = n > 0 && (_shown == 0 || n < _shown);
                _shown = n;
                _since = 0f;
                DemoHudUi.Show(_number, n > 0);
                if (n > 0)
                {
                    HudText.Set(_digits, NumberCache.Int(n));
                    DemoHudUi.Colour(_digits, n <= MatchEnding.GoldFrom ? BoldLook.Heading : DemoHudLook.Cream);
                }
                if (tick && Application.isPlaying) Sound(MatchEnding.TickOf(n), UiCue.Step);
            }
            else _since += dt;
            if (n > 0) Scale(_number, MatchEnding.SizeAt(_since, 1.3f, NumberDrop, calm));

            bool word = t >= 0f;
            if (word != WordShown)
            {
                DemoHudUi.Show(_word, word);
                if (word && Application.isPlaying) Sound("match-time", UiCue.Confirm);
            }
            if (!word) return;
            Scale(_word, MatchEnding.SizeAt(t, 1.55f, WordDrop, calm));
            _wordFade.alpha = Mathf.Clamp01(t / (calm ? 0.25f : 0.08f));
        }

        static void Scale(RectTransform rt, float s)
        {
            if (rt.localScale.x != s) rt.localScale = new Vector3(s, s, 1f);
        }

        /// <summary>The moment's own sound once the sound table has one by that name; until then a sound the game already has.</summary>
        static void Sound(string name, UiCue until)
        {
            if (!CriticalMass.Runtime.Audio.Sound.SoundDirector.PlayNamed(name)) UiSound.Play(until);
        }
    }
}
