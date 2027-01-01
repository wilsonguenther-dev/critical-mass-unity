using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>What the three lines say: only what happens to the player, and whom the kaiju knocks out. Every line is built once.</summary>
    public static class DemoFeed
    {
        public const int Lines = 3, Classes = 6;
        public const float Seconds = 4f;
        static readonly string[,] ByMe = new string[2, Classes], OnMe = new string[2, Classes], ByKaiju = new string[2, Classes];
        public const string KaijuOnMe = "The kaiju knocked you out", Alone = "You were knocked out", KaijuByMe = "You knocked out the kaiju", KaijuDown = DemoHudWords.KaijuDown;

        /// <summary>The line for an event, or null when it is none of the player's business.</summary>
        public static string Line(in CombatEvent e, int me)
        {
            if (e.Kind == CombatEventKind.KaijuKnockout) return e.Other == me ? KaijuByMe : KaijuDown;
            if (e.Kind != CombatEventKind.Knockout) return null;
            bool kaiju = KillSource.IsKaiju(e.Other);
            if (e.Actor == me) return kaiju ? KaijuOnMe : e.OtherIsActor && e.Other != me ? Get(OnMe, e.OtherTeam, e.OtherClass) : Alone;
            return kaiju ? Get(ByKaiju, e.ActorTeam, e.ActorClass) : e.Other == me ? Get(ByMe, e.ActorTeam, e.ActorClass) : null;
        }

        static string Get(string[,] set, TeamId t, ClassId c)
        {
            if (ByMe[0, 0] == null) Warm();
            return set[(int)t & 1, Mathf.Clamp((int)c, 0, Classes - 1)];
        }

        /// <summary>Puts every line together, while the game loads.</summary>
        public static void Warm()
        {
            for (int t = 0; t < 2; t++)
                for (int c = 0; c < Classes; c++)
                {
                    string who = DemoHudWords.TeamName((TeamId)t) + " " + KillWords.ClassName((ClassId)c);
                    OnMe[t, c] = who + " knocked you out";
                    ByKaiju[t, c] = "The kaiju knocked out " + who;
                    ByMe[t, c] = "You knocked out " + who;
                }
        }
    }

    /// <summary>MatchScreenTwo: three small lines under the kaiju box, the newest on top, each for four seconds.</summary>
    [GameOverlay(Order = 64, Scope = OverlayScope.MatchOnly)]
    [DefaultExecutionOrder(207)]
    public sealed class DemoFeedView : MonoBehaviour
    {
        const float W = 600f, H = 36f, Pitch = 40f;
        readonly RectTransform[] _row = new RectTransform[DemoFeed.Lines];
        readonly CanvasGroup[] _fade = new CanvasGroup[DemoFeed.Lines];
        readonly Text[] _words = new Text[DemoFeed.Lines];
        readonly MaskableGraphic[] _plate = new MaskableGraphic[DemoFeed.Lines];
        readonly string[] _line = new string[DemoFeed.Lines];
        readonly float[] _age = new float[DemoFeed.Lines];
        Canvas _canvas;
        SimDriverBehaviour _driver;
        CombatLog _log;

        /// <summary>The line in a row, null when it is empty (tests).</summary>
        public string Row(int i) => _line[i];

        void Start()
        {
            if (!DemoHud.Active || !MatchScreenTwo.On) { enabled = false; return; }
            _driver = GetComponent<SimDriverBehaviour>();
            Build(transform);
        }

        public void Build(Transform parent)
        {
            if (_canvas != null) return;
            DemoFeed.Warm();
            _canvas = FeedUi.MakeCanvas(parent, "Demo Feed", DemoHudView.SortingOrder);
            _tv = TvSize.On;
            RectTransform root = FeedUi.SafeRoot(_canvas.transform);
            for (int i = 0; i < DemoFeed.Lines; i++)
            {
                RectTransform rt = _row[i] = FeedUi.Anchored(root, "Line " + i, new Vector2(1f, 1f), RowAt(i).x, RowAt(i).y, W, H);
                _fade[i] = rt.gameObject.AddComponent<CanvasGroup>();
                _plate[i] = DemoHudUi.Plate(rt, "Plate", 0f, 0f, W, H, 0.85f, 7f, 2f);
                _words[i] = DemoHudUi.Words(rt, "Words", CMTokens.Ui, 26, DemoHudLook.Cream, TextAnchor.MiddleRight, W - 14f, 27f, W - 28f, "", 0f);
                rt.gameObject.SetActive(false);
            }
        }

        bool _tv;

        /// <summary>From the top right corner: under the egg box; at TV size under the line of news too, which comes near it.</summary>
        public static Vector2 RowAt(int i)
        {
            Rect box = DemoHudLayout.Of(DemoBox.Kaiju, false, false);
            float y = TvSize.On ? DemoHudLayout.Of(DemoBox.Line, false, false).yMax + 10f : box.y + 128f;
            if (EggRace.On) y = Mathf.Max(y, box.yMax + 10f);
            return new Vector2(box.xMax - HudLayout.RefW, -(y + i * Pitch));
        }

        void OnDestroy()
        {
            if (_log != null) _log.Log.Emitted -= On;
        }

        void On(CombatEvent e) => Add(DemoFeed.Line(e, LocalSeat.Actor));

        /// <summary>A new line on top; the oldest one leaves.</summary>
        public void Add(string line)
        {
            if (line == null) return;
            for (int i = DemoFeed.Lines - 1; i > 0; i--) { _line[i] = _line[i - 1]; _age[i] = _age[i - 1]; }
            _line[0] = line;
            _age[0] = 0f;
            for (int i = 0; i < DemoFeed.Lines; i++) 
            {
                if (_words[i] == null || _line[i] == null) continue;
                HudText.Set(_words[i], _line[i]);
                float w = Mathf.Min(W, ContainedText.NaturalWidth(_words[i]) + 30f);   // the plate ends where the words do
                MenuUi.Place(_plate[i].rectTransform, W - w, 0f, w, H);
            }
        }

        void Update()
        {
            if (_log == null)
            {
                _log = GetComponent<CombatLog>();
                if (_log == null) return;
                _log.Log.Emitted += On;
            }
            if (_tv != TvSize.On)
            {
                _tv = TvSize.On;
                for (int i = 0; i < DemoFeed.Lines; i++) _row[i].anchoredPosition = RowAt(i);
            }
            bool hide = DemoHud.PanelOpen || HudZones.FullPanelHeld || GameFlow.State == FlowState.Results;
            for (int i = 0; i < DemoFeed.Lines; i++)
            {
                if (_line[i] != null && (_age[i] += Time.deltaTime) >= DemoFeed.Seconds) _line[i] = null;
                bool on = _line[i] != null && !hide;
                if (_row[i].gameObject.activeSelf != on) _row[i].gameObject.SetActive(on);
                if (on) _fade[i].alpha = Mathf.Clamp01((DemoFeed.Seconds - _age[i]) / 0.3f);
            }
            if (_line[0] != null) FeedUi.Refresh(_canvas);
        }
    }
}
