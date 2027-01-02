using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Demo;
using CriticalMass.Runtime.Flow;
using CriticalMass.Runtime.Game;

using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.View.Mechanics;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>
    /// The sandbox match screen (approved pictures 1 to 3): score and clock, one line of news over the goal, the kaiju box, the
    /// load, the player card, the YOU tag over the player's own head, and one prompt. The map is GameHud's own, dressed to match.
    /// Every box is its own small canvas, so a change draws one box again and not the screen. Words, bars and pictures are set
    /// only when what they show has changed; with nothing changing a frame builds no text and allocates nothing.
    /// It reads the World and never writes it. A normal match never builds it.
    /// </summary>
    [GameOverlay(Order = 62, Scope = OverlayScope.MatchOnly)]
    [DefaultExecutionOrder(205)]   // after GameHud (the numbers) and the helpers that ask for the prompt
    public sealed class DemoHudView : MonoBehaviour
    {
        public const int SortingOrder = 12;
        static readonly string[] CardFace = { "card-warrior", "card-farmer", "card-miner", "card-demolitions", "card-builder", "card-healer" };

        SimDriverBehaviour _driver;
        GameHud _hud;
        Canvas _canvas;
        RectTransform _safe;
        readonly RectTransform[] _box = new RectTransform[DemoHudLayout.Boxes];
        int _tier = -1;
        bool _keysChanged = true;

        /// <summary>How often a box's words or pictures were set again (tests, and the count reported per frame).</summary>
        public int Changes { get; private set; }
        public Canvas Canvas => _canvas;
        public RectTransform Box(DemoBox b) => _box[(int)b];

        // ---------------------------------------------------------------- life

        void Awake()
        {
            _driver = GetComponent<SimDriverBehaviour>();
            _hud = GetComponent<GameHud>();
            DemoHud.Bind(_driver);
        }

        void Start()
        {
            if (!DemoHud.Active) { enabled = false; return; }
            DemoMessages.Clear();
            DemoPrompts.Clear();
            Build(transform);
            GuideHatch.Ready(gameObject);
        }

        void OnEnable()
        {
            ControlBindings.BindingsChanged += KeysChanged;
            ControlBindings.ActiveDeviceChanged += DeviceChanged;
        }

        void OnDisable()
        {
            ControlBindings.BindingsChanged -= KeysChanged;
            ControlBindings.ActiveDeviceChanged -= DeviceChanged;
        }

        void OnDestroy() { YouRect = default; State(null); DemoHud.Unbind(_driver); DemoGuide.Leave(); }

        void KeysChanged() => _keysChanged = true;
        void DeviceChanged(ControlDevice d) => _keysChanged = true;

        void LateUpdate()
        {
            if (_canvas == null || _hud == null || _driver == null || _driver.World == null) return;
            World w = _driver.World;
            bool on = _hud.Canvas != null && _hud.Canvas.enabled && DemoHud.Active;
            if (_canvas.gameObject.activeSelf != on) _canvas.gameObject.SetActive(on);   // not Canvas.enabled: the boxes' own canvases would go on by themselves
            // a full-screen moment or the knock-out page has the player's eyes: the line waits, nothing is used up
            bool held = !on || HudZones.FullPanelHeld || HudZones.Blocked(HudZone.Callout, HudPriority.Autopilot);
            DemoMessages.Tick(Time.unscaledTime, held);
            if (!on) { YouRect = default; return; }
            SetTier(FeedUi.Refresh(_canvas));
            DemoGuide.Tick(_driver, w);
            HillGuide.Tick(w, LocalSeat.Actor);
            Apply(w, _hud.State, DemoHud.PanelOpen, held || w.Match.Phase == MatchPhase.Ended, Time.unscaledDeltaTime);
            Follow(w);
        }

        // ---------------------------------------------------------------- build

        /// <summary>Builds every box under parent (tests and the picture tool call it without a match).</summary>
        public void Build(Transform parent)
        {
            if (_canvas != null) return;
            _canvas = FeedUi.MakeCanvas(parent, "Match Screen", SortingOrder);
            _world = MenuUi.Rt(_canvas.transform, "Over The Player");
            MenuUi.Stretch(_world);
            _safe = FeedUi.SafeRoot(_canvas.transform);
            BuildScore(Make(DemoBox.Score));
            BuildLine(Make(DemoBox.Line));
            BuildKaiju(Make(DemoBox.Kaiju));
            BuildLoad(Make(DemoBox.Load));
            BuildPlayer(Make(DemoBox.Player));
            BuildTag(Make(DemoBox.Tag));
            BuildPrompt(Make(DemoBox.Prompt));
            BuildWood(Make(DemoBox.Wood));
            if (MovesCorner.On) BuildMoves(Make(DemoBox.Moves));
            // the open demo board belongs to another canvas; this keeps markers and name tags off it
            _panelSpace = MenuUi.Rt(_safe, "Demo Board Space");
            Put(_panelSpace, DemoHudLayout.PanelBoard);
            _panelSpace.gameObject.SetActive(false);
            HudKeepOut.Add(_panelSpace);
            BuildYou();
            if (GuardNest.On) _nest = new NestMark(_world);
        }

        NestMark _nest;

        RectTransform Make(DemoBox b)
        {
            RectTransform rt = MenuUi.Rt(_safe, b + " Box");
            rt.gameObject.AddComponent<Canvas>();   // its own batch
            _box[(int)b] = rt;
            Place(b, DemoHudLayout.Approved(b, false, false), false);
            HudZones.RegisterPanel(rt);
            HudKeepOut.Add(b == DemoBox.Prompt ? PromptSpace(rt) : rt);
            return rt;
        }

        /// <summary>The prompt is read as a sentence, so a marker keeps further away from its ends than from a box's.</summary>
        static RectTransform PromptSpace(RectTransform prompt)
        {
            RectTransform rt = MenuUi.Rt(prompt, "Space");
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-DemoHudLayout.PromptAir, 0f);
            rt.offsetMax = new Vector2(DemoHudLayout.PromptAir, 0f);
            return rt;
        }

        RectTransform _panelSpace;

        /// <summary>A box of this size at its approved place, or where TV size has it.</summary>
        void Place(DemoBox b, Rect r, bool panel)
        {
            RectTransform rt = _box[(int)b];
            Put(rt, DemoHudLayout.Seat(b, r, panel));
            rt.sizeDelta = r.size;
            float z = DemoHudLayout.Zoom(b);
            if (rt.localScale.x != z) rt.localScale = new Vector3(z, z, 1f);
        }

        bool _tv, _tvPanel;

        /// <summary>TV size was switched: every box again.</summary>
        void Seat(bool panel)
        {
            if (_tv == TvSize.On && (!_tv || _tvPanel == panel)) return;
            _tv = TvSize.On;
            _tvPanel = panel;
            foreach (DemoBox b in new[] { DemoBox.Score, DemoBox.Load, DemoBox.Player, DemoBox.Tag, DemoBox.Wood }) Place(b, DemoHudLayout.Approved(b, false, panel), panel);
            if (_box[(int)DemoBox.Moves] != null) Place(DemoBox.Moves, DemoHudLayout.Approved(DemoBox.Moves, false, panel), panel);
            Put(_panelSpace, DemoHudLayout.PanelBoard);
            _messageSeen = -1;          // the line, the kaiju and the prompt are laid with their words
            _kaijuMode = -1;
            _promptKeysStale = true;
        }

        /// <summary>Holds a reference rect to its nearest side of the screen, as HudEdgeMarkers.ToSpace does.</summary>
        static void Put(RectTransform rt, Rect r)
        {
            const float cx = HudLayout.RefW * 0.5f, cy = HudLayout.RefH * 0.5f;
            float ax = r.xMin < cx && r.xMax > cx ? 0.5f : r.center.x < cx ? 0f : 1f, ay = r.center.y < cy ? 1f : 0f;
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = r.size;
            rt.anchoredPosition = new Vector2(r.x - ax * HudLayout.RefW, (1f - ay) * HudLayout.RefH - r.y);
        }

        // ---- the two looks: the same words in the same places; the bold letters are narrower, so they are a little larger

        static bool Bold => DemoHudLook.Bold;
        static int Size(int bold, int wood) => Bold ? bold : wood;
        static float At(float bold, float wood) => Bold ? bold : wood;
        /// <summary>The first words of a box: the big letters in the bold look, the small ones' face in the wood.</summary>
        static Typeface Head => Bold ? CMTokens.Lean : CMTokens.Ui;

        /// <summary>Words on a box: flat on the bold plates, with an ink edge on the wood.</summary>
        static Text Label(Transform p, string name, Typeface face, int size, TextAnchor a, float x, float y, float w, string s = "", float outline = -1f) =>
            DemoHudUi.Words(p, name, face, size, DemoHudLook.Cream, a, x, y, w, s, Bold ? 0f : outline);

        void SetTier(int tier)
        {
            if (tier == _tier) return;
            _tier = tier;
            UiIcons.WarmKaiju(tier);
            foreach (HudIcon i in new[] { _crest[0], _crest[1], _crown, _messageIcon, _kaijuIcon, _loadIcon, _heart, _attack, _ability, _dig, _woodIcon }) i?.SetTier(tier);
        }

        void Icon(HudIcon i, string name)
        {
            if (ReferenceEquals(i.Name, name)) return;
            i.Set(name, _tier < 0 ? 2 : _tier);
            Changes++;
        }

        void Set(Text t, string s)
        {
            if ((ContainedText.Of(t)?.Source ?? t.text) == s) return;
            HudText.Set(t, s);
            Changes++;
        }

        // ---------------------------------------------------------------- score and clock

        readonly HudIcon[] _crest = new HudIcon[2];
        readonly Text[] _score = new Text[2];
        HudIcon _crown;
        Text _clock;
        DemoBar _push;
        VectorShape _pushBack;
        int _holder = -2;
        bool _freePlay;

        void BuildScore(RectTransform rt)
        {
            _ = new DemoTray(rt, 492f, 80f);
            for (int t = 0; t < 2; t++)
            {
                float px = t == 0 ? 10f : 324f;
                if (Bold) BoldLook.Flat(rt, "Team " + t, t == 0 ? BoldLook.Azure : BoldLook.Crimson, px + 3f, 7f, 152f, 66f);
                else DemoHudUi.Shape(rt, "Team " + t, ShapeKind.Chamfer, px, 9f, 158f, 62f, CMTokens.WithAlpha(CMTokens.Team((TeamId)t), 0.34f), 7f);
                _crest[t] = HudIcon.Make(rt, "Crest " + t, 0f, 0f, 48f, 54f);
                _score[t] = DemoHudUi.Words(rt, "Score " + t, DemoHudLook.Letters, Size(54, 46), DemoHudLook.Cream, TextAnchor.MiddleCenter, px + (t == 0 ? 103f : 55f), At(58f, 55f), 100f, "", At(2.5f, -1f));
            }
            _crown = HudIcon.Make(rt, "Crown", 0f, 0f, 50f, 38f);
            _clock = Label(rt, "Clock", DemoHudLook.Letters, Size(46, 38), TextAnchor.MiddleCenter, 246f, 48f, 140f);
            _push = new DemoBar(rt, "Push", 186f, 58f, 120f, 10f, CMTokens.Azure.Color, 3f);
            _pushBack = _push.Back;
            if (YourNumber.On) _mine = DemoHudUi.Words(rt, "Mine", CMTokens.Chunky, MinePx, DemoHudLook.You, TextAnchor.MiddleCenter, MineX[0], MineY, 64f, DemoHudWords.You, 2.5f);
            if (MatchScreenTwo.On) BuildChip(rt);
        }

        // which number is mine (YourNumber, off): the word from the sign over his head, in its colour, beside the plate of his team and over the "+1"
        Text _mine;
        int _mineSeen = -1;
        public const int MinePx = 24;
        public const float MineY = 20f;
        public static readonly float[] MineX = { -34f, 526f };

        void ApplyMine(HudState s)
        {
            if (_mine == null) return;
            int t = s.NoHill || !s.HasPlayer ? 2 : s.Team == TeamId.Azure ? 0 : 1;
            if (t == _mineSeen) return;
            _mineSeen = t;
            Changes++;
            DemoHudUi.Show(_mine, t < 2);
            if (t < 2) DemoHudUi.At(_mine, CMTokens.Chunky, MinePx, MineX[t], MineY, 64f);
        }

        // ---- MatchScreenTwo: who scores, a point that rises, and a clock that says the end is near

        RectTransform _chip;
        MaskableGraphic _chipPlate;
        HudIcon _chipCrest;
        Text _chipWords;
        readonly Text[] _plus = new Text[2];
        readonly int[] _scoreSeen = { -1, -1 };
        float _plusAge = 1f;
        int _plusTeam;
        bool _late;
        const float ChipW = DemoHudLayout.ChipW, ChipH = DemoHudLayout.ChipH, PlusSeconds = 0.7f;

        void BuildChip(RectTransform rt)
        {
            _chip = MenuUi.Rt(rt, "Who Scores");
            MenuUi.Place(_chip, DemoHudLayout.ChipX, DemoHudLayout.ChipY, ChipW, ChipH);
            _chipPlate = DemoHudUi.Plate(_chip, "Plate", 0f, 0f, ChipW, ChipH, 0.92f, 7f, 2f);
            _chipCrest = HudIcon.Make(_chip, "Crest", 12f, 4f, 23f, 26f);
            _chipWords = Label(_chip, "Words", CMTokens.Ui, 22, TextAnchor.MiddleLeft, 14f, 24f, ChipW - 28f, "", 1.8f);
            HudKeepOut.Add(_chip);
            for (int t = 0; t < 2; t++)
            {
                _plus[t] = DemoHudUi.Words(rt, "Point " + t, DemoHudLook.Letters, 40, CMTokens.TeamInk((TeamId)t), TextAnchor.MiddleCenter, t == 0 ? -34f : 526f, 54f, 64f, "+1", 2.5f);
                DemoHudUi.Show(_plus[t], false);
            }
        }

        readonly ChipHold _chipHold = new ChipHold();

        void ApplyChip(World w, HudState s, float dt)
        {
            if (_chip == null) return;
            DemoHudUi.Show(_chip, !s.NoHill);
            ChipSay say = _chipHold.Step(w, s, dt);
            string words = MatchScreenTwo.Chip(s, say);
            if ((ContainedText.Of(_chipWords)?.Source ?? _chipWords.text) != words)
            {
                Changes++;
                HudText.Set(_chipWords, words);
                // the crest of whom the words name; when a team's own kaiju stops its points, the team that stands there
                int t = s.HillOpensIn > 0 || say.Why == ChipWhy.Blocked ? (s.Hill == HillState.Azure ? 0 : s.Hill == HillState.Crimson ? 1 : -1) : say.Scores - 1;
                DemoHudUi.Show(_chipCrest.Image, t >= 0);
                if (t >= 0) Icon(_chipCrest, UiIcons.Crest[t]);
                float x = t >= 0 ? 44f : 16f, wide = Mathf.Min(ContainedText.NaturalWidth(_chipWords) + 2f, ChipW - x - 16f), all = x + wide + 16f;
                MenuUi.Place(_chip, 246f - all * 0.5f, 84f, all, ChipH);
                MenuUi.Place(_chipPlate.rectTransform, 0f, 0f, all, ChipH);
                DemoHudUi.At(_chipWords, CMTokens.Ui, 22, x, 24f, wide);
            }
            bool late = !s.FreePlay && !s.Ended && s.ClockRemaining <= MatchScreenTwo.LastSeconds;
            if (late != _late)
            {
                _late = late;
                Changes++;
                DemoHudUi.At(_clock, DemoHudLook.Letters, Mathf.RoundToInt(Size(46, 38) * (late ? MatchScreenTwo.ClockGrows : 1f)), 246f, late ? 51f : 48f, 156f);
                DemoHudUi.Colour(_clock, late ? BoldLook.Heading : DemoHudLook.Cream);
            }
            // while I stand on the hill, each second I win is seen to land on my side
            for (int t = 0; t < 2; t++)
            {
                int now = t == 0 ? s.ScoreAzure : s.ScoreCrimson;
                if (_scoreSeen[t] >= 0 && now == _scoreSeen[t] + 1 && s.HasPlayer && s.Alive && !s.OffHill && (int)s.Team == t) { _plusTeam = t; _plusAge = 0f; }
                _scoreSeen[t] = now;
            }
            _plusAge += dt;
            for (int t = 0; t < 2; t++)
            {
                bool on = t == _plusTeam && _plusAge < PlusSeconds;
                DemoHudUi.Show(_plus[t], on);
                if (!on) continue;
                float k = _plusAge / PlusSeconds;
                _plus[t].canvasRenderer.SetAlpha(Mathf.Clamp01((1f - k) * 2.5f));
                _plus[t].rectTransform.localPosition = new Vector3(_plus[t].rectTransform.localPosition.x, PlusY(t) + (UiMotion.Reduced ? 0f : 18f * k), 0f);
            }
        }

        readonly float[] _plusY = { float.NaN, float.NaN };
        float PlusY(int t) => float.IsNaN(_plusY[t]) ? _plusY[t] = _plus[t].rectTransform.localPosition.y : _plusY[t];

        void ApplyScore(HudState s)
        {
            Set(_score[0], s.NoHill ? string.Empty : NumberCache.Int(s.ScoreAzure));
            Set(_score[1], s.NoHill ? string.Empty : NumberCache.Int(s.ScoreCrimson));
            if (s.FreePlay != _freePlay)
            {
                _freePlay = s.FreePlay;
                Changes++;
                DemoHudUi.At(_clock, DemoHudLook.Letters, _freePlay ? Size(32, 26) : Size(46, 38), 246f, _freePlay ? At(46f, 44f) : 48f, 140f);
            }
            Set(_clock, s.FreePlay ? DemoHudWords.FreePlay : DemoHudWords.Clock(s.ClockRemaining));
            int holder = s.HillColour == HillState.Azure ? 0 : s.HillColour == HillState.Crimson ? 1 : -1;
            if (holder != _holder)
            {
                _holder = holder;
                Changes++;
                for (int t = 0; t < 2; t++)
                {
                    float cx = t == 0 ? 40f : 452f;
                    if (t == holder) MenuUi.Place(_crest[t].Rt, cx - 20f, 28f, 40f, 46f);
                    else MenuUi.Place(_crest[t].Rt, cx - 24f, 14f, 48f, 54f);
                    if (t == holder) MenuUi.Place(_crown.Rt, cx - 25f, 5f, 50f, 38f);
                }
                DemoHudUi.Show(_crown.Image, holder >= 0);
            }
            Icon(_crest[0], UiIcons.Crest[0]);
            Icon(_crest[1], UiIcons.Crest[1]);
            Icon(_crown, UiIcons.Crown);
            bool held = s.ScoreAzure + s.ScoreCrimson > 0;
            _pushBack.SetFill(held ? CMTokens.Crimson.Color : DemoHudLook.BarBack);
            _push.Set(held ? s.HillShareAzure : 0f);
            DemoHudUi.Show(_push.Rt, !s.NoHill);
        }

        // ---------------------------------------------------------------- the one line: the goal, or a message over it

        MaskableGraphic _ribbon, _paper;
        Urgency _levelSeen;
        Text _goal, _message;
        HudIcon _messageIcon;
        int _messageSeen = -1;
        string _goalSeen;
        bool _linePanel;

        /// <summary>The words on the line now ("" = none), for tests.</summary>
        public string LineWords { get; private set; } = string.Empty;
        LeftoverTold _leftover;

        /// <summary>The goal and the prompt: no smaller than the smallest letters a player has to read.</summary>
        public const int LineWordsPx = 26;

        void BuildLine(RectTransform rt)
        {
            _ribbon = DemoHudUi.Plate(rt, "Ribbon", 0f, 0f, 100f, DemoHudLayout.GoalH, At(0.8f, 0.72f), 9f, 0f);
            _goal = Label(rt, "Goal", CMTokens.Ui, LineWordsPx, TextAnchor.MiddleCenter, 0f, 28f, 700f, "", 2f);
            BuildWay(rt);
            if (Bold) _paper = BoldLook.Flat(rt, "Paper", BoldLook.Gold, 0f, 0f, 200f, 46f, 14f, 4f);
            else _paper = WoodSprites.Put(rt, "Paper", "paper", 0f, 0f, 200f, DemoHudLayout.MessageH);
            _messageIcon = HudIcon.Make(rt, "Picture", 16f, 5f, 40f, 44f);
            _message = DemoHudUi.Words(rt, "Message", Head, Size(34, 28), Bold ? BoldLook.OnGold : DemoHudLook.Dark, TextAnchor.MiddleCenter, 0f, At(37f, 36f), 700f, "", 0f);
        }

        /// <summary>MatchScreenTwo's first seconds: the goal stays, only an alarm or the answer to a press takes its place.</summary>
        bool _quietStart, _quietSeen, _jobStart, _jobSeen;

        bool MayShow(Urgency level) => DemoMessages.MayShow(level, DemoGuide.Quiet, _quietStart || _jobStart);

        // ---- beside "Go to the hill": how far, and an arrow that turns with the way

        const float WayFarW = 78f, WayArrowW = 46f;
        /// <summary>The room the metres and the arrow take beside the words.</summary>
        public const float WayRoom = WayFarW + WayArrowW + 4f;
        RectTransform _wayTurn;
        Text _wayFar;
        bool _wayAsked, _wayShown;

        void BuildWay(RectTransform rt)
        {
            _wayFar = Label(rt, "Way Metres", Head, Size(30, 24), TextAnchor.MiddleCenter, 0f, 28f, WayFarW, "", 2f);
            _wayFar.color = DemoHudLook.You;
            _wayTurn = MenuUi.Rt(rt, "Way Arrow");
            DemoHudUi.Shape(_wayTurn, "Shaft Edge", ShapeKind.RoundRect, -20f, -8f, 24f, 16f, DemoHudLook.Ink, 4f);
            DemoHudUi.Shape(_wayTurn, "Head Edge", ShapeKind.TriangleRight, -3f, -18f, 27f, 36f, DemoHudLook.Ink);
            DemoHudUi.Shape(_wayTurn, "Shaft", ShapeKind.RoundRect, -17f, -5f, 21f, 10f, DemoHudLook.You, 2f);
            DemoHudUi.Shape(_wayTurn, "Head", ShapeKind.TriangleRight, 0f, -13f, 20f, 26f, DemoHudLook.You);
        }

        void PointTheWay(World w)
        {
            Set(_wayFar, DemoHudWords.Metres(HillGuide.Metres));
            _wayTurn.localRotation = Quaternion.Euler(0f, 0f, HillGuide.Angle(_canvas.worldCamera, w, LocalSeat.Actor, _driver != null ? _driver.Alpha : 1.0));
        }

        /// <summary>The arrow beside the line, in degrees from "to the right"; not a number when there is none (tests, films).</summary>
        public float WayArrow => _wayShown ? _wayTurn.localEulerAngles.z : float.NaN;

        readonly GoalHold _goalHold = new GoalHold();

        void ApplyLine(string goal, bool panel, bool hidden, bool way = false)
        {
            DemoHudUi.Show(_box[(int)DemoBox.Line], !hidden && (goal.Length > 0 || (DemoMessages.Text != null && MayShow(DemoMessages.Level))));
            if (hidden || (DemoMessages.Version == _messageSeen && DemoMessages.Level == _levelSeen && ReferenceEquals(goal, _goalSeen) && panel == _linePanel && _quietStart == _quietSeen && _jobStart == _jobSeen && way == _wayAsked)) return;
            _wayAsked = way;
            _quietSeen = _quietStart;
            _jobSeen = _jobStart;
            _messageSeen = DemoMessages.Version;
            _levelSeen = DemoMessages.Level;
            _goalSeen = goal;
            _linePanel = panel;
            Changes++;
            string m = MayShow(DemoMessages.Level) ? DemoMessages.Text : null;
            bool news = m != null;
            DemoHudUi.Show(_ribbon, !news && goal.Length > 0);
            DemoHudUi.Show(_goal, !news && goal.Length > 0);
            DemoHudUi.Show(_paper, news);
            DemoHudUi.Show(_message, news);
            string icon = DemoMessages.Icon;
            DemoHudUi.Show(_messageIcon.Image, news && icon != null);
            _wayShown = way && !news;
            DemoHudUi.Show(_wayFar, _wayShown);
            DemoHudUi.Show(_wayTurn, _wayShown);
            LineWords = m ?? goal;
            if (LineWords.Length == 0) return;
            Text t = news ? _message : _goal;
            HudText.Set(t, LineWords);
            float max = DemoHudLayout.LineRoom(panel), beside = _wayShown ? WayRoom : 0f, room = !news ? 56f + beside : icon != null ? 94f : 48f;
            float words = Mathf.Min(ContainedText.NaturalWidth(t) + 4f, max - room), w = words + room;
            Place(DemoBox.Line, new Rect((HudLayout.RefW - w) * 0.5f, DemoHudLayout.LineY, w, news ? DemoHudLayout.MessageH : DemoHudLayout.GoalH), panel);
            if (!news)
            {
                if (Bold) MenuUi.Place(_ribbon.rectTransform, 3f, 1f, w - 6f, 38f);
                else MenuUi.Place(_ribbon.rectTransform, 0f, 0f, w, DemoHudLayout.GoalH);
                DemoHudUi.At(_goal, CMTokens.Ui, LineWordsPx, (w - beside) * 0.5f, 28.5f, words);
                if (!_wayShown) return;
                float x = (w - beside) * 0.5f + words * 0.5f;
                DemoHudUi.At(_wayFar, Head, Size(30, 24), x + 8f + WayFarW * 0.5f, 28.5f, WayFarW);
                MenuUi.Place(_wayTurn, x + 8f + WayFarW + WayArrowW * 0.5f, DemoHudLayout.GoalH * 0.5f, 0f, 0f);
                return;
            }
            if (_paper is BoldShape plate) WearNews(plate, w, _levelSeen >= Urgency.Alarm);
            else
            {
                WoodSprites.Part p = WoodSprites.Parts["paper"];
                MenuUi.Place(_paper.rectTransform, -p.L, -p.T, w + p.L + p.R, DemoHudLayout.MessageH + p.T + p.B);
            }
            DemoHudUi.At(_message, Head, Size(34, 28), (icon != null ? 70f : 24f) + words * 0.5f, At(37f, 36f), words);
            if (icon != null) Icon(_messageIcon, icon);
        }

        /// <summary>News is gold. An alarm wears the orange ring of the egg box, so danger looks the same everywhere.</summary>
        void WearNews(BoldShape plate, float w, bool alarm)
        {
            MenuUi.Place(plate.rectTransform, 5f, 3f, w - 10f, 46f);
            float ring = alarm ? 4f : 0f;
            if (plate.Frame == ring) return;
            plate.Frame = ring;
            plate.Paint = alarm ? BoldLook.Navy.Clear(0.92f).Edged(BoldLook.Danger) : BoldLook.Gold;
            plate.SetVerticesDirty();
            _message.color = alarm ? BoldLook.Cream : BoldLook.OnGold;
        }

        // ---------------------------------------------------------------- the kaiju

        DemoTray _kaijuTray;
        HudIcon _kaijuIcon;
        Text _kaijuWords, _kaijuTime, _corruptWord, _corruptNumber, _kaijuNote, _fed;
        DemoBar _corruptBar;
        readonly VectorShape[] _notch = new VectorShape[9];
        int _kaijuMode = -1;
        /// <summary>HatchMoment: one bar in two colours under "who fed it more", as long as what each side fed it.</summary>
        VectorShape _tugBack, _tugAzure, _tugCrimson;
        float _tugY, _tugW, _tugH;

        /// <summary>The second and the last line of the egg box: as large as its width lets the longest of them be.</summary>
        const int BoxWordsPx = 22;

        void BuildKaiju(RectTransform rt)
        {
            _kaijuTray = new DemoTray(rt, 340f, 146f, 18f);
            _kaijuIcon = HudIcon.Make(rt, "Kaiju", 8f, 13f, 84f, 96f);
            _kaijuWords = Label(rt, "When", Head, 20, TextAnchor.MiddleLeft, 100f, 31f, 220f);
            _kaijuTime = Label(rt, "Time", Head, 24, TextAnchor.MiddleRight, 324f, 31f, 110f);
            _fed = Label(rt, "Fed", CMTokens.Ui, BoxWordsPx, TextAnchor.MiddleLeft, 100f, 56f, 230f, "", 1.7f);
            _corruptWord = Label(rt, "Corruption", Head, Size(27, 22), TextAnchor.MiddleLeft, 100f, 66f, 136f, DemoHudWords.Corruption);
            _corruptNumber = Label(rt, "Number", DemoHudLook.Letters, 34, TextAnchor.MiddleRight, 324f, 68f, 90f);
            _corruptBar = new DemoBar(rt, "Corruption Bar", 100f, 76f, 222f, 14f, DemoHudLook.Corrupt, 3f, ShapeKind.RoundRect, false, true);
            _corruptBar.Shine.SetFill(CMTokens.WithAlpha(CMTokens.ParseHex("#E3B8FF"), 0.7f));
            for (int k = 0; k < _notch.Length; k++) _notch[k] = DemoHudUi.Shape(_corruptBar.Rt, "Notch " + k, ShapeKind.Chamfer, 222f * (k + 1) / 10f - 1f, 0f, 2f, 14f, CMTokens.WithAlpha(DemoHudLook.Ink, 0.75f), 0f);
            _tugBack = DemoHudUi.Shape(rt, "Tug", ShapeKind.Chamfer, 0f, 0f, 222f, 6f, DemoHudLook.Ink, 0f);
            _tugAzure = DemoHudUi.Shape(rt, "Tug Azure", ShapeKind.Chamfer, 0f, 0f, 111f, 6f, CMTokens.Team(TeamId.Azure), 0f);
            _tugCrimson = DemoHudUi.Shape(rt, "Tug Crimson", ShapeKind.Chamfer, 0f, 0f, 111f, 6f, CMTokens.Team(TeamId.Crimson), 0f);
            _kaijuNote = Label(rt, "Note", CMTokens.Ui, BoxWordsPx, TextAnchor.MiddleRight, 324f, 112f, 240f, "", 1.7f);
            _eggAsk = Label(rt, "Ask", CMTokens.Ui, BoxWordsPx, TextAnchor.MiddleLeft, 100f, 86f, 226f, "", 1.7f);
            _eggAsk.color = DemoHudLook.Bio;
            _wildWord = Label(rt, "Wild", CMTokens.Ui, 20, TextAnchor.MiddleLeft, 100f, 117f, 48f, DemoHudWords.WildWord, 1.7f);
            DemoHudUi.Show(_eggAsk, false);
            DemoHudUi.Show(_wildWord, false);
        }

        readonly WildNews _wildNews = new WildNews();

        void ApplyKaiju(World w, HudState s, int corruption, PerTeam fed, bool panel, double matchTime)
        {
            ReachLine.Show(this, w, s);   // -reachLine: one line under the score in the last stretch (ReachLine.cs)
            bool shows = !s.NoKaiju && (panel || _eggShows > 0f);
            DemoHudUi.Show(_box[(int)DemoBox.Kaiju], shows);
            if (!shows) return;
            MatchScreenTwo.Fade(_box[(int)DemoBox.Kaiju], panel ? 1f : _eggShows);
            bool egg = !s.Hatched || s.Kaiju == KaijuState.Egg, hot = egg && s.UntilHatch <= DemoHudWords.HotSeconds, wild = s.Kaiju == KaijuState.Berserk, down = !egg && s.KaijuDownFor > 0, clock = egg || down;
            int mode = (panel ? 1 : 0) | (hot ? 2 : 0) | (egg ? 4 : 0) | (wild ? 8 : 0) | (down ? 16 : 0) | (EggRace.On ? 32 : 0);
            if (mode != _kaijuMode)
            {
                _kaijuMode = mode;
                Changes++;
                Rect r = DemoHudLayout.Approved(DemoBox.Kaiju, hot, panel);
                Place(DemoBox.Kaiju, r, panel);
                _kaijuTray.Fit(r.width, r.height, panel ? 14f : 18f);
                bool alarm = hot || wild, big = hot && !panel;
                _kaijuTray.Alarm(alarm);
                Typeface time = big ? DemoHudLook.Letters : Head;
                float right = At(322f, 324f);
                bool told = clock;   // an egg, or a kaiju that is down: a second line and a last one. After that his head, his side and his corruption say it all
                float line = !told ? (panel ? 55f : 78f) : panel ? 25f : hot ? 36f : 31f, by = panel ? 59f : hot ? 82f : told ? 70f : 78f;
                MenuUi.Place(_kaijuIcon.Rt, panel ? 18f : 8f, panel ? 17f : hot ? 32f : 25f, panel ? 58f : 84f, panel ? 66f : 96f);
                DemoHudUi.At(_fed, CMTokens.Ui, panel ? 18 : BoxWordsPx, 100f, line + (hot && !panel ? 30f : panel ? 25f : 26f), 230f);
                DemoHudUi.At(_kaijuWords, Head, big ? Size(28, 22) : Size(26, 20), 100f, line + At(1f, 0f), clock ? 130f : 224f);
                _kaijuTime.font = CMTokens.Font(time);
                DemoHudUi.At(_kaijuTime, time, big ? Size(44, 36) : Size(32, 24), right, big ? At(42f, 40f) : line + At(2f, 0f), 120f);
                DemoHudUi.At(_corruptWord, Head, panel ? Size(24, 20) : Size(27, 22), 100f, by + (panel ? At(19f, 17f) : At(21f, 20f)), 136f);
                DemoHudUi.At(_corruptNumber, DemoHudLook.Letters, panel ? Size(34, 28) : hot ? Size(46, 40) : Size(42, 34), right, by + (panel ? At(20f, 19f) : At(23f, 22f)), 90f);
                float bh = panel ? 10f : 14f;
                MenuUi.Place(_corruptBar.Rt, 100f, by + (panel ? 25f : 30f), 222f, bh);
                _corruptBar.Size(222f, bh, 3f);
                for (int k = 0; k < _notch.Length; k++) MenuUi.Place(_notch[k].rectTransform, 222f * (k + 1) / 10f - 1f, 0f, 2f, bh);
                DemoHudUi.At(_kaijuNote, CMTokens.Ui, BoxWordsPx, right, by + 67f, 240f);
                DemoHudUi.Show(_kaijuNote, !panel && told);
                DemoHudUi.Show(_kaijuTime, clock);
                DemoHudUi.Colour(_kaijuWords, hot ? DemoHudLook.Low : DemoHudLook.Cream);
                DemoHudUi.Colour(_kaijuTime, hot ? DemoHudLook.Low : DemoHudLook.Cream);
                DemoHudUi.Colour(_corruptWord, alarm ? DemoHudLook.CorruptWord : DemoHudLook.Cream);
                DemoHudUi.Colour(_corruptNumber, alarm ? DemoHudLook.CorruptNumber : DemoHudLook.Cream);
                _corruptBar.Fill.SetFill(alarm ? DemoHudLook.CorruptHot : DemoHudLook.Corrupt);
                _tugY = line + (hot && !panel ? 30f : 25f) + 12f;
                _tugW = 222f;
                _tugH = panel ? 4f : 6f;
                // Once it has hatched its corruption can change nothing any more (DemoHooks.CorruptionOpen), so the number goes with the egg.
                DemoHudUi.Show(_corruptBar.Rt, egg);
                DemoHudUi.Show(_corruptNumber, egg);
                if (MatchScreenTwo.On) TwoLines(egg, clock, panel);
                else { DemoHudUi.Show(_fed, told); DemoHudUi.Show(_corruptWord, egg); }
            }
            Icon(_kaijuIcon, DemoHudWords.KaijuIcon(s.Kaiju, s.Hatched, hot, View.Art.NewKaijuEgg.Purple(corruption)));
            Set(_kaijuWords, MatchScreenTwo.On ? MatchScreenTwo.EggLine(s.Kaiju, s.Hatched, down, s.HasPlayer ? s.Team : (TeamId?)null) : down ? DemoHudWords.DownFor : DemoHudWords.Kaiju(s.Kaiju, s.Hatched));
            if (egg) Set(_kaijuTime, hot ? DemoHudWords.Sec(Mathf.CeilToInt((float)System.Math.Max(0, s.UntilHatch))) : DemoHudWords.Clock(s.UntilHatch));
            else if (down) Set(_kaijuTime, DemoHudWords.Clock(HonestCard.Clock(s.KaijuDownFor, s.ClockRemaining, s.FreePlay)));
            Set(_fed, MatchScreenTwo.On ? (egg ? MatchScreenTwo.FedLine(fed.Azure, fed.Crimson, s.HasPlayer ? s.Team : (TeamId?)null) : MatchScreenTwo.SideLine(s.Kaiju, down, s.HasPlayer ? s.Team : (TeamId?)null)) : down && DemoHudWords.Nobodys(s.Kaiju) ? DemoHudWords.NobodyNow : down ? DemoHudWords.Kaiju(s.Kaiju, true) : DemoHudWords.Fed(s.Kaiju, s.Hatched, fed.Azure, fed.Crimson));
            Tug(egg && View.Demo.HatchMoment.Now && !EggRace.On, fed.Azure, fed.Crimson);
            Race(egg && EggRace.On, s, fed.Azure, fed.Crimson, hot, matchTime);
            bool three = egg && MatchScreenTwo.On && !EggRace.On && !panel;
            DeliveredTally[] brought = w.Match.Delivered;   // who fed it dark crystals: the line names the side, not only the number
            bool wildNews = _wildNews.Step(corruption, three && s.Alive && s.HasPlayer && !s.BerserkLocked, matchTime,
                brought?[(int)TeamId.Azure]?.Corruption ?? 0, brought?[(int)TeamId.Crimson]?.Corruption ?? 0);
            if (three)
            {
                Set(_eggAsk, wildNews ? _wildNews.Line : DemoHudWords.ForTheEgg(s));
                DemoHudUi.Colour(_eggAsk, wildNews ? DemoHudLook.CorruptWord : DemoHudLook.Bio);
            }
            Set(_corruptNumber, three ? DemoHudWords.Percent(corruption) : NumberCache.Int(corruption));
            _corruptBar.Set(corruption / (float)DemoHooks.CorruptionMax);
            Set(_kaijuNote, down ? HonestCard.Note(s.KaijuDownFor, s.ClockRemaining, s.FreePlay) : DemoHudWords.Note(s.Kaiju, s.Hatched, corruption));
        }

        void Tug(bool on, double azure, double crimson)
        {
            float share = View.Effects.FxScene.EggShare(azure, crimson);
            DemoHudUi.Show(_tugBack, on);
            DemoHudUi.Show(_tugAzure, on && share > 0.01f);
            DemoHudUi.Show(_tugCrimson, on && share >= 0f && share < 0.99f);
            if (!on) return;
            float cut = _tugW * Mathf.Clamp01(share);
            MenuUi.Place(_tugBack.rectTransform, 100f, _tugY, _tugW, _tugH);
            MenuUi.Place(_tugAzure.rectTransform, 100f, _tugY, Mathf.Max(0f, cut - 1f), _tugH);
            MenuUi.Place(_tugCrimson.rectTransform, 101f + cut, _tugY, Mathf.Max(0f, _tugW - cut - 1f), _tugH);
        }

        float _eggShows = 1f, _tagShows = 1f;

        /// <summary>"Egg opens" and "10 sec" side by side in 222: the widths of their boxes, which do not touch, and letters that fill them.</summary>
        public const int EggWordsPx = 27, EggTimePx = 34, EggNumberPx = 30;
        public const float EggWordsW = 124f, EggTimeW = 92f, EggNumberY = 109f, TugTop = 77f;

        /// <summary>MatchScreenTwo: a picture, two lines and one bar. The egg: when it hatches and who fed it more; the kaiju: whom
        /// it fights for and its corruption. The number stands at the end of its bar.</summary>
        void TwoLines(bool egg, bool clock, bool panel)
        {
            bool race = egg && EggRace.On;
            bool more = egg && !race && !panel;   // a third line: who has to do what
            float h = race ? EggRace.BoxH : more ? 146f : 118f;
            Rect r = DemoHudLayout.Approved(DemoBox.Kaiju, false, panel);
            r.height = h;
            Place(DemoBox.Kaiju, r, panel);
            _kaijuTray.Fit(r.width, h, 18f);
            MenuUi.Place(_kaijuIcon.Rt, 8f, (h - 96f) * 0.5f, 84f, 96f);
            // after the hatch there is no bar under the words: one line stands in the middle, two share the box
            float up = egg ? 38f : clock ? 48f : 69f;
            DemoHudUi.At(_kaijuWords, Head, clock ? Size(EggWordsPx, 23) : Size(29, 21), 100f, up, clock ? EggWordsW : 224f);
            DemoHudUi.At(_kaijuTime, DemoHudLook.Letters, Size(EggTimePx, 26), At(322f, 324f), up + 3f, EggTimeW);
            DemoHudUi.At(_fed, CMTokens.Ui, 22, 100f, up + 32f, 226f);
            DemoHudUi.Show(_fed, clock && !race);   // the egg: who fed it more; a kaiju that is down: whose it is
            DemoHudUi.Show(_corruptWord, false);
            DemoHudUi.Show(_kaijuNote, false);
            DemoHudUi.At(_corruptNumber, DemoHudLook.Letters, Size(34, 28), At(322f, 324f), race ? 131f : 99f, 64f);
            MenuUi.Place(_corruptBar.Rt, 100f, race ? 116f : 84f, 158f, 14f);
            _corruptBar.Size(158f, 14f, 3f);
            for (int k = 0; k < _notch.Length; k++) MenuUi.Place(_notch[k].rectTransform, 158f * (k + 1) / 10f - 1f, 0f, 2f, 14f);
            DemoHudUi.Show(_eggAsk, more);
            DemoHudUi.Show(_wildWord, more);
            if (more) { ThreeLines(View.Demo.HatchMoment.Now); return; }
            if (!egg || race || !View.Demo.HatchMoment.Now) return;
            // Room for the two-colour bar between the words and the corruption.
            DemoHudUi.At(_kaijuWords, Head, clock ? Size(EggWordsPx, 23) : Size(29, 21), 100f, 32f, clock ? EggWordsW : 224f);
            DemoHudUi.At(_fed, CMTokens.Ui, 22, 100f, 60f, 226f);
            MenuUi.Place(_corruptBar.Rt, 100f, 92f, 158f, 14f);
            DemoHudUi.At(_corruptNumber, DemoHudLook.Letters, Size(EggNumberPx, 26), At(322f, 324f), EggNumberY, 64f);   // under the two-colour bar: it covered the top of a "100"
            _tugY = TugTop;
        }

        Text _eggAsk, _wildWord;

        /// <summary>The egg's box: when it hatches, who fed it more, what to do about it, and how near it is to hatching wild, by its name and in per cent.</summary>
        void ThreeLines(bool tug)
        {
            DemoHudUi.At(_kaijuWords, Head, Size(30, 23), 100f, 30f, 134f);
            DemoHudUi.At(_kaijuTime, DemoHudLook.Letters, Size(38, 30), At(322f, 324f), 33f, 96f);
            DemoHudUi.At(_fed, CMTokens.Ui, 22, 100f, 58f, 232f);
            _tugY = 71f;
            DemoHudUi.At(_eggAsk, CMTokens.Ui, 22, 100f, tug ? 92f : 86f, 232f);
            const float X = 152f, W = 102f, Y = 109f;
            MenuUi.Place(_corruptBar.Rt, X, Y, W, 14f);
            _corruptBar.Size(W, 14f, 3f);
            for (int k = 0; k < _notch.Length; k++) MenuUi.Place(_notch[k].rectTransform, W * (k + 1) / 10f - 1f, 0f, 2f, 14f);
            DemoHudUi.At(_wildWord, CMTokens.Ui, 20, 100f, Y + 8f, 48f);
            DemoHudUi.At(_corruptNumber, DemoHudLook.Letters, Size(28, 22), At(324f, 325f), Y + 9f, 66f);
        }

        // ---------------------------------------------------------------- the race round the egg (EggRace)

        VectorShape _raceBack, _raceAzure, _raceCrimson;
        readonly Text[] _raceNumber = new Text[2], _raceName = new Text[2];
        Text _raceLine;
        EggRace.Flip _flip;
        double _raceA = -1, _raceC = -1;
        bool _raceRing;

        /// <summary>Built when it is first wanted: with the switch off the box has nothing new in it.</summary>
        void BuildRace()
        {
            RectTransform rt = _box[(int)DemoBox.Kaiju];
            const float x = EggRace.BarX, y = EggRace.BarY, w = EggRace.BarW, h = EggRace.BarH;
            _raceBack = DemoHudUi.Shape(rt, "Race", ShapeKind.Chamfer, x, y, w, h, DemoHudLook.Ink, 0f, 3f);
            _raceAzure = DemoHudUi.Shape(rt, "Race Azure", ShapeKind.Chamfer, x, y, w * 0.5f, h, CMTokens.Team(TeamId.Azure), 0f);
            _raceCrimson = DemoHudUi.Shape(rt, "Race Crimson", ShapeKind.Chamfer, x + w * 0.5f, y, w * 0.5f, h, CMTokens.Team(TeamId.Crimson), 0f);
            _raceNumber[0] = Label(rt, "Race Azure Number", DemoHudLook.Letters, 26, TextAnchor.MiddleLeft, x + 9f, y + 23f, 78f);
            _raceNumber[1] = Label(rt, "Race Crimson Number", DemoHudLook.Letters, 26, TextAnchor.MiddleRight, x + w - 9f, y + 23f, 78f);
            _raceName[0] = Label(rt, "Race Azure Name", CMTokens.Ui, 22, TextAnchor.MiddleLeft, x, y - 8f, 140f, "", 1.7f);
            _raceName[1] = Label(rt, "Race Crimson Name", CMTokens.Ui, 22, TextAnchor.MiddleRight, x + w, y - 8f, 150f, "", 1.7f);
            _raceLine = Label(rt, "Race Line", CMTokens.Ui, 24, TextAnchor.MiddleLeft, x, y - 8f, 234f, "", 1.8f);   // "Crimson gets it now" is 229 wide
        }

        void Race(bool on, HudState s, double azure, double crimson, bool last, double time)
        {
            TeamId? flipped = _flip.Step(azure, crimson, time);
            if (_raceBack == null)
            {
                if (!on) return;
                BuildRace();
            }
            KaijuState now = EggRace.Now(azure, crimson, s.BerserkLocked);
            string line = EggRace.Line(now, last, flipped);
            DemoHudUi.Show(_raceBack, on);
            DemoHudUi.Show(_raceAzure, on);
            DemoHudUi.Show(_raceCrimson, on);
            DemoHudUi.Show(_raceLine, on && line != null);
            for (int t = 0; t < 2; t++)
            {
                DemoHudUi.Show(_raceNumber[t], on);
                DemoHudUi.Show(_raceName[t], on && line == null);
            }
            if (!on) return;
            if (line != null) Set(_raceLine, line);
            else for (int t = 0; t < 2; t++) Set(_raceName[t], EggRace.Name((TeamId)t, now));
            bool ring = flipped.HasValue && now != KaijuState.Berserk;
            if (ring != _raceRing)   // the whole bar is framed in light while the flip is news
            {
                _raceRing = ring;
                _raceBack.OutlineColor = ring ? DemoHudLook.Cream : DemoHudLook.Ink;
                _raceBack.SetVerticesDirty();
                Changes++;
            }
            if (azure == _raceA && crimson == _raceC) return;
            _raceA = azure;
            _raceC = crimson;
            Changes++;
            HudText.Set(_raceNumber[0], EggRace.Number(azure, crimson));
            HudText.Set(_raceNumber[1], EggRace.Number(crimson, azure));
            float cut = EggRace.Part(azure, crimson);
            MenuUi.Place(_raceAzure.rectTransform, EggRace.BarX, EggRace.BarY, cut - 2f, EggRace.BarH);
            MenuUi.Place(_raceCrimson.rectTransform, EggRace.BarX + cut + 2f, EggRace.BarY, EggRace.BarW - cut - 2f, EggRace.BarH);
        }

        // ---------------------------------------------------------------- the load

        HudIcon _loadIcon;
        Text _loadNumber, _speed;
        DemoBar _loadBar;
        int _loadSeen = -1;
        ClassId _loadClass;
        Text _loadWord;
        bool _loadDark;

        void BuildLoad(RectTransform rt)
        {
            _ = new DemoTray(rt, 404f, 64f, 12f);
            _loadIcon = HudIcon.Make(rt, "Biomass", 10f, 7f, 44f, 50f);
            _loadWord = Label(rt, "Carrying", Head, Size(25, 20), TextAnchor.MiddleLeft, 62f, At(35f, 33f), At(96f, 90f), DemoHudWords.Carrying);
            _loadNumber = Label(rt, "Load", DemoHudLook.Letters, Size(44, 36), TextAnchor.MiddleLeft, At(160f, 154f), At(38f, 36f), 84f);
            _speed = Label(rt, "Pace", Head, Size(26, 21), TextAnchor.MiddleRight, At(389f, 388f), At(35f, 33f), 150f);
            _loadBar = new DemoBar(rt, "Load Bar", 62f, 44f, 326f, 10f, DemoHudLook.Bio, 3f);
        }

        void ApplyLoad(World w, HudState s, int load)
        {
            // food nothing eats any more: the line has said so and how to drop it, and then the box goes with the prompt
            DemoHudUi.Show(_box[(int)DemoBox.Load], load > 0 && !(s.Carry == CarryKind.Biomass && _leftover.Done));
            bool dark = s.Carry == CarryKind.Corruption;
            if (load <= 0 || (load == _loadSeen && s.Cls == _loadClass && dark == _loadDark)) return;
            _loadSeen = load;
            if (dark != _loadDark)   // dark crystals say what they are, in longer words
            {
                _loadDark = dark;
                DemoHudUi.At(_loadWord, Head, Size(25, 20), 62f, At(35f, 33f), dark ? At(150f, 146f) : At(96f, 90f));
                HudText.Set(_loadWord, dark ? DemoHudWords.DarkCrystals : DemoHudWords.Carrying);
                DemoHudUi.At(_loadNumber, DemoHudLook.Letters, Size(44, 36), At(dark ? 220f : 160f, dark ? 214f : 154f), At(38f, 36f), 84f);
            }
            _loadClass = s.Cls;
            Changes++;
            Icon(_loadIcon, dark ? UiIcons.DarkCrystal : UiIcons.Biomass);
            HudText.Set(_loadNumber, NumberCache.Int(load));
            HudText.Set(_speed, DemoHudWords.Pace(DemoHooks.CarrySpeed(w, LocalSeat.Actor), dark));
            bool heavy = load >= 20;
            DemoHudUi.Colour(_speed, heavy ? DemoHudLook.Low : DemoHudLook.Cream);
            _loadBar.Fill.SetFill(heavy ? DemoHudLook.Low : DemoHudLook.Bio);
            // With the new loads it fills as the load grows (the speed is the number above it); without them it shows the speed, as before.
            _loadBar.Set(View.Anim.CarriedLoads.On ? CarryWeightHud.LoadShare(load) : (float)DemoHooks.CarrySpeed(w, LocalSeat.Actor));
        }

        // ---------------------------------------------------------------- the player card

        Image _face;
        VectorShape _faceBack;
        BoldShape _tile;
        BoldFace _tileFace;
        /// <summary>The part of the class's picture that shows in the leaning tile (BoldFace.Part).</summary>
        static readonly Vector3 CardPart = new Vector3(0.514f, 0.495f, 0.914f);
        HudIcon _heart, _attack, _ability;
        Text _hp, _lowWord, _attackWait, _abilityWait;
        VectorShape _attackShade, _abilityShade;
        DemoBar _hpBar;
        DemoKey _attackKey, _abilityKey;
        float _hpShown = -1f, _hpLost, _hpHold;
        int _cardSeen = -1;
        float _shakeX;

        void BuildPlayer(RectTransform rt)
        {
            _ = new DemoTray(rt, 548f, 124f, 18f);
            if (Bold)
            {
                _tile = BoldLook.Flat(rt, "Face Back", BoldLook.Azure, 15f, 14f, 96f, 96f, 0f, 3f, 0f);
                RectTransform face = MenuUi.Rt(rt, "Face");
                MenuUi.Place(face, 15f, 14f, 96f, 96f);
                _tileFace = face.gameObject.AddComponent<BoldFace>();
                _tileFace.raycastTarget = false;
                _tileFace.Chip = 0f;
                _tileFace.Slope = BoldLook.MatchLean;
            }
            else
            {
                _faceBack = DemoHudUi.Shape(rt, "Face Back", ShapeKind.RoundRect, 14f, 14f, 98f, 98f, CMTokens.Azure.Color, 12f);
                _face = WoodSprites.Put(rt, "Face", CardFace[0], 10f, 11f);
            }
            _heart = HudIcon.Make(rt, "Heart", At(124f, 122f), 14f, 46f, 42f);
            _hp = Label(rt, "Health", DemoHudLook.Letters, Size(56, 46), TextAnchor.MiddleLeft, 176f, At(55f, 53f), 110f);
            _lowWord = Label(rt, "Low", Head, Size(34, 26), TextAnchor.MiddleRight, At(350f, 352f), At(52f, 48f), 70f, DemoHudWords.Low);
            _lowWord.color = DemoHudLook.Low;
            _hpBar = new DemoBar(rt, "Health Bar", 126f, 72f, 226f, 30f, CMTokens.Azure.Color, 4f, ShapeKind.RoundRect, true, true);
            _attack = HudIcon.Make(rt, "Attack", 372f, 10f, 80f, 80f);
            _ability = HudIcon.Make(rt, "Skill", 458f, 10f, 80f, 80f);
            _attackShade = DemoHudUi.Shape(rt, "Attack Wait", ShapeKind.Circle, 377f, 15f, 70f, 70f, CMTokens.WithAlpha(DemoHudLook.Ink, 0.72f));
            _abilityShade = DemoHudUi.Shape(rt, "Skill Wait", ShapeKind.Circle, 463f, 15f, 70f, 70f, CMTokens.WithAlpha(DemoHudLook.Ink, 0.72f));
            _attackWait = DemoHudUi.Words(rt, "Attack Seconds", DemoHudLook.Letters, Size(50, 42), DemoHudLook.Cream, TextAnchor.MiddleCenter, 412f, At(67f, 65f), 76f, "", At(3f, -1f));
            _abilityWait = DemoHudUi.Words(rt, "Skill Seconds", DemoHudLook.Letters, Size(50, 42), DemoHudLook.Cream, TextAnchor.MiddleCenter, 498f, At(67f, 65f), 76f, "", At(3f, -1f));
            _dig = HudIcon.Make(rt, "Dig", DigX, DigY, DigSize, DigSize);
            _digShade = DemoHudUi.Shape(rt, "Dig Wait", ShapeKind.Circle, DigX + 3f, DigY + 3f, DigSize - 6f, DigSize - 6f, CMTokens.WithAlpha(DemoHudLook.Ink, 0.3f));   // small: as dark as the others nobody could tell what it is
            _digWait = DemoHudUi.Words(rt, "Dig Seconds", DemoHudLook.Letters, Size(34, 28), DemoHudLook.Cream, TextAnchor.MiddleCenter, DigX + 44f, At(62f, 60f), DigSize, "", At(3f, -1f));
            DemoHudUi.Show(_dig.Image, false);
            DemoHudUi.Show(_digShade, false);
            DemoHudUi.Show(_digWait, false);
            _attackKey = new DemoKey(rt, "Attack Key", 0.86f);
            _abilityKey = new DemoKey(rt, "Skill Key", 0.86f);
        }

        // The dig key's wait (DigKeyWait): a small picture between the health and the swing, there only while it counts. "Low!" makes room for it.
        const float DigSize = 52f, DigX = 312f, DigY = 11f;   // 312: "Low!" beside it stays clear of a health of two figures
        HudIcon _dig;
        VectorShape _digShade;
        Text _digWait;
        bool _digShown;

        void ApplyDig(HudState s, float left)
        {
            bool on = left > 0.05f;
            if (on) Icon(_dig, DigKeyWait.Icon(s.Cls, s.Team == TeamId.Crimson ? 1 : 0));
            DemoHudUi.Show(_dig.Image, on);
            Wait(_digShade, _digWait, left);
            if (on == _digShown) return;
            _digShown = on;
            DemoHudUi.At(_lowWord, Head, on ? Size(26, 22) : Size(34, 26), on ? DigX - 6f : At(350f, 352f), At(52f, 48f), 70f);
        }

        void ApplyPlayer(HudState s, bool low, string attackIcon, float attackWait, float shake, float dt)
        {
            if (!s.HasPlayer) return;
            int team = s.Team == TeamId.Crimson ? 1 : 0, cls = Mathf.Clamp((int)s.Cls, 0, CardFace.Length - 1);
            int card = cls * 4 + team * 2 + (low ? 1 : 0);
            if (card != _cardSeen)
            {
                if (_cardSeen >= 0 && _cardSeen / 4 != cls) DemoMessages.DropTips();
                _cardSeen = card;
                Changes++;
                string face = WoodSprites.For(CardFace[cls], s.Team);
                if (_tile != null)
                {
                    Sprite s0 = WoodSprites.Get(face);
                    _tileFace.Show(s0 != null ? s0.texture : null, CardPart);
                    _tile.Paint = team == 1 ? BoldLook.Crimson : BoldLook.Azure;
                    _tile.SetVerticesDirty();
                }
                else
                {
                    WoodSprites.Set(_face, face);
                    _faceBack.SetFill(team == 1 ? DemoHudLook.FaceCrimson : DemoHudLook.FaceAzure);
                }
                Icon(_heart, UiIcons.Heart[team]);
                Icon(_ability, UiIcons.Ability[cls, team]);
                DemoHudUi.Show(_lowWord, low);
                DemoHudUi.Colour(_hp, DemoHudLook.Cream);   // the word beside it and the bar are the warning: the number has to be read
                _hpBar.Fill.SetFill(low ? DemoHudLook.Low : CMTokens.Team(s.Team));
                _hpBar.Shine.SetFill(CMTokens.WithAlpha(CMTokens.ParseHex(low ? "#FFD3A8" : team == 0 ? "#C9F8FF" : "#FFD0CC"), 0.7f));
            }
            Icon(_attack, attackIcon);
            float hp = s.Alive ? s.Hp01 : 0f;
            if (_hpShown < 0f) _hpShown = _hpLost = hp;
            HealthBars.Step(ref _hpShown, ref _hpLost, ref _hpHold, hp, dt);
            _hpBar.Set(_hpShown);
            _hpBar.SetLost(_hpLost);
            Set(_hp, NumberCache.Int(Mathf.CeilToInt(s.Alive ? s.Hp : 0f)));
            Wait(_attackShade, _attackWait, attackWait);
            Wait(_abilityShade, _abilityWait, s.AbilityCd01 > 0f ? s.AbilityCdSeconds : 0f);
            if (shake != _shakeX)   // the skill pressed too early shakes its picture
            {
                _shakeX = shake;
                MenuUi.Place(_ability.Rt, 458f + shake, 10f, 80f, 80f);
            }
        }

        void Wait(VectorShape shade, Text seconds, float left)
        {
            bool on = left > 0.05f;
            DemoHudUi.Show(shade, on);
            DemoHudUi.Show(seconds, on);
            if (on) Set(seconds, NumberCache.Int(Mathf.CeilToInt(left)));
        }

        // ---------------------------------------------------------------- the demo tools tag and the Builder's wood

        void BuildTag(RectTransform rt)
        {
            if (Bold) DemoHudUi.Plate(rt, "Plate", 1f, 0f, 182f, 32f, 0.9f, 0f, 3f);
            else DemoHudUi.Plate(rt, "Plate", -2f, -2f, 188f, 38f, 0.8f, 7f, 2f);
            _tagKey = DemoHudUi.Words(rt, "Key", Head, Size(24, 18), Bold ? BoldLook.Gold.Face : DemoHudLook.You, TextAnchor.MiddleCenter, 27f, 24f, 40f, "F1", 0f);
            Label(rt, "Words", CMTokens.Ui, 18, TextAnchor.MiddleLeft, 48f, At(23f, 24f), 130f, DemoHudWords.DemoTools, 1.5f);
            _tagPad = new DemoKey(rt, "Pad Key", 0.8f);
            DemoHudUi.Show(_tagPad.Rt, false);
        }

        Text _tagKey;
        DemoKey _tagPad;

        /// <summary>The key that opens the demo controls, on the device used last.</summary>
        void TagKey()
        {
            bool pad = ControlBindings.ActiveDevice == ControlDevice.Gamepad;
            DemoHudUi.Show(_tagKey, !pad);
            DemoHudUi.Show(_tagPad.Rt, pad);
            if (!pad) return;
            _tagPad.Set(InputGlyphs.ForPath(Menus.DemoPanel.PadPath));
            _tagPad.At(27f - _tagPad.Width * 0.5f, 3f);
        }

        HudIcon _woodIcon;
        Text _wood;

        void BuildWood(RectTransform rt)
        {
            _ = new DemoTray(rt, 236f, 48f, 12f);
            _woodIcon = HudIcon.Make(rt, "Wood", 12f, 6f, 36f, 36f);
            Label(rt, "Words", Head, Size(23, 20), TextAnchor.MiddleLeft, 58f, At(32f, 31f), 120f, "Team wood");
            _wood = Label(rt, "Count", DemoHudLook.Letters, Size(38, 30), TextAnchor.MiddleRight, At(218f, 220f), At(37f, 34f), 50f);
        }

        void ApplyWood(World w, HudState s)
        {
            bool on = s.HasPlayer && s.Alive && s.Cls == ClassId.Builder;
            DemoHudUi.Show(_box[(int)DemoBox.Wood], on);
            if (!on) return;
            Icon(_woodIcon, UiIcons.Wood);
            Set(_wood, NumberCache.Int(BuilderBank.Whole(w, s.Team)));
        }

        // ---------------------------------------------------------------- the jump and the dash beside the swing and the skill (MovesCorner)

        DemoKey _jumpKey, _dashKey;
        Text _jumpWord, _dashWord, _dashWait;

        void BuildMoves(RectTransform rt)
        {
            _ = new DemoTray(rt, 200f, 72f, 14f);
            _jumpKey = new DemoKey(rt, "Jump Key", 0.8f);
            _dashKey = new DemoKey(rt, "Dash Key", 0.8f);
            _jumpWord = Label(rt, "Jump", CMTokens.Ui, 24, TextAnchor.MiddleLeft, 0f, 29f, 60f, MovesCorner.Jump, 2f);
            _dashWord = Label(rt, "Dash", CMTokens.Ui, 24, TextAnchor.MiddleLeft, 0f, 60f, 60f, MovesCorner.Dash, 2f);
            _dashWait = Label(rt, "Dash Seconds", DemoHudLook.Letters, Size(28, 24), TextAnchor.MiddleRight, 188f, 61f, 24f);
        }

        /// <summary>The keys in use now, one under the other, and the two words behind the wider one.</summary>
        void MoveKeys()
        {
            if (_jumpKey == null) return;
            _jumpKey.Set(InputGlyphs.ForAction("Jump"));
            _dashKey.Set(InputGlyphs.ForAction("Dodge"));
            _jumpKey.At(12f, 7f);
            _dashKey.At(12f, 38f);
            float x = 22f + Mathf.Max(_jumpKey.Width, _dashKey.Width), wide = Mathf.Max(30f, 164f - x);
            DemoHudUi.At(_jumpWord, CMTokens.Ui, 24, x, 29f, wide);
            DemoHudUi.At(_dashWord, CMTokens.Ui, 24, x, 60f, wide);
        }

        void ApplyMoves(World w, HudState s)
        {
            RectTransform rt = _box[(int)DemoBox.Moves];
            if (rt == null) return;
            bool on = s.HasPlayer && !Menus.KnockedOutBoard.Shown;
            DemoHudUi.Show(rt, on);
            if (!on) return;
            float left = s.Alive && Dodge.On(w) ? (float)MatchSpeed.ToReal((w.Dodges.Ready[LocalSeat.Actor] - w.Tick) / (double)w.Config.SimHz) : 0f;
            bool wait = left > 0.05f;
            DemoHudUi.Show(_dashWait, wait);
            if (wait) Set(_dashWait, NumberCache.Int(Mathf.CeilToInt(left)));
            DemoHudUi.Colour(_dashWord, wait ? CMTokens.WithAlpha(DemoHudLook.Cream, 0.55f) : DemoHudLook.Cream);
        }

        // ---------------------------------------------------------------- the one prompt

        struct Piece
        {
            public string Words;
            public GlyphSpec Key;
        }

        const int Words = 4, Keys = 4;
        DemoTray _promptTray;
        readonly Text[] _promptWords = new Text[Words];
        readonly DemoKey[] _promptKeys = new DemoKey[Keys];
        readonly Piece[] _pieces = new Piece[Words + Keys];
        readonly GlyphSpec[] _move = new GlyphSpec[Keys];
        int _pieceN;
        DemoBar _progress;
        int _promptKind = -1, _promptCount = -1;
        string _promptText, _promptAction;

        /// <summary>The prompt as one line ("Hold E pick up biomass"), "" when there is none (tests).</summary>
        public string PromptLine { get; private set; } = string.Empty;

        void BuildPrompt(RectTransform rt)
        {
            _promptTray = new DemoTray(rt, DemoHudLayout.PromptMax, DemoHudLayout.PromptH, 12f);
            for (int i = 0; i < Words; i++) _promptWords[i] = Label(rt, "Words " + i, CMTokens.Ui, LineWordsPx, TextAnchor.MiddleLeft, 0f, 36f, DemoHudLayout.PromptMax, "", 2f);
            for (int i = 0; i < Keys; i++) _promptKeys[i] = new DemoKey(rt, "Key " + i);
            _progress = new DemoBar(rt, "Progress", 22f, 45f, 100f, 5f, DemoHudLook.Bio, 2f);
        }

        int _feedTicks;
        float _shortPressAt = -100f;

        /// <summary>Which prompt there is, most useful first: a throw being aimed, the egg he stands at with a load, a blow that lands, a jump or a dash that helps now (each twice at most), a station, a bush, the load, how to walk (once), the ground.</summary>
        void ApplyPrompt(World w, HudState s, int load, bool hidden)
        {
            int kind = 0, count = -1;
            string text = null, action = null;
            float progress = -1f;
            int me = LocalSeat.Actor;
            bool pad = ControlBindings.ActiveDevice == ControlDevice.Gamepad;
            bool view = ViewHintGate.Due(w.Match.Time, ViewHintGate.SinceChange((int)(Camera.GroundView.ViewOverride ?? GameSettings.CameraView), Time.unscaledTime), pad);
            bool turn = CameraTurnHint.Due && !CriticalMass.Runtime.View.Demo.HatchMoment.NoHints(w, 1);
            HandJob hand = s.HasPlayer ? DemoAsks.AtHand(w, me) : HandJob.None;
            int feeding = s.HasPlayer ? w.Actors[me].DeliverTicks : 0;
            if (_feedTicks > 0 && feeding <= 0 && load > 0) _shortPressAt = Time.unscaledTime;   // he let go too soon, or a blow started his wind-up again (at most its 0.4 s; he keeps the biomass: Delivery.InterruptDelivery); only a knock-out drops it
            _feedTicks = feeding;
            bool walk = FirstMinutes.On && GameSettings.GuideOn ? w.Match.Time < GuidedMatch.QuietFor + DemoHudWords.MoveSeconds : DemoHudWords.MoveDue(w.Match.Time, LineWords);
            bool still = GameSettings.GuideOn && !hidden && s.HasPlayer && s.Alive && !DemoGuide.Quiet && !BiomassThrow.Aiming && hand == HandJob.None && !DemoPrompts.Station.Fresh && !walk && _stateAsk == null
                && !(turn && w.Match.Time < CameraTurnHint.FirstSeconds) && !CriticalMass.Runtime.View.Demo.HatchMoment.NoHints(w, 1);
            MoveHint move = MoveHints.Step(w, me, still, !view && !ViewHintGate.ComesSoon(w.Match.Time, pad), Time.deltaTime);
            if (hidden || !s.HasPlayer || !s.Alive || DemoGuide.Quiet || Menus.KnockedOutBoard.Shown) kind = 0;
            else if (BiomassThrow.Aiming) { kind = BiomassThrow.All ? 1 : 2; count = BiomassThrow.Units; }   // round 2: feeding has one prompt, Hold E; a throw is a throw
            else if (hand == HandJob.FeedBiomass || hand == HandJob.FeedCrystals)
            {
                kind = feeding <= 0 && Time.unscaledTime - _shortPressAt < 3f ? 13 : 12; action = "Interact"; text = DemoHudWords.ToFeed;
                if (feeding > 0) progress = Mathf.Clamp01(feeding / (float)Delivery.WindupTicks(w.Config));
            }
            else if (move == MoveHint.Hit) { kind = 15; action = "Attack"; text = MoveHints.Words; }
            else if (move != MoveHint.None) { kind = 14; action = move == MoveHint.Jump ? "Jump" : "Dodge"; text = MoveHints.Words; }
            else if (view && !(CameraTurnHint.Due && w.Match.Time < CameraTurnHint.FirstSeconds) && load == 0 && !DemoPrompts.Station.Fresh && hand == HandJob.None) { kind = 11; text = ViewHintGate.Words; }
            else if (DemoPrompts.Station.Fresh)
            {
                kind = 3; text = DemoPrompts.Station.Words; action = DemoPrompts.Station.Action; progress = DemoPrompts.Station.Progress;
                if (load > 0 && s.Carry == CarryKind.Biomass && progress < 0f && text.Length <= ShortWords) count = DemoHooks.Cfg(w).Biomass.TapUnits;   // at the base he may bank it or throw it
            }
            else if (hand != HandJob.None) { kind = 4; action = "Interact"; text = hand == HandJob.PickUpCrystals ? DemoHudWords.PickUpCrystals : s.NewToFood ? DemoHudWords.PickUpBulbs : DemoHudWords.PickUpBiomass; }
            else if (DemoAsks.DigsForNothing(w, me)) { kind = 8; text = DemoGuide.NothingEats; }
            else if (load > 0 && s.Carry == CarryKind.Biomass && !_leftover.Done) { kind = 5; count = DemoHooks.Cfg(w).Biomass.TapUnits; }
            else if (walk && FirstMinutes.On && GameSettings.GuideOn) { kind = 9; text = DemoHudWords.JustMoveWith; }
            else if (walk) { kind = 9; text = DemoHudWords.MoveWith[s.Team == TeamId.Crimson ? 1 : 0]; }
            else if (turn && w.Match.Time < CameraTurnHint.FirstSeconds) { kind = 10; text = TurnWords(); }
            else if (DemoPrompts.Ground.Fresh)
            {
                kind = DemoPrompts.Ground.Action == null ? 3 : DemoPrompts.Ground.Hold ? 7 : 6; text = DemoPrompts.Ground.Words; action = DemoPrompts.Ground.Action; count = DemoPrompts.Ground.Count;
            }
            else if (Time.unscaledTime - BiomassThrow.EmptyPressAt < 2.5f) { kind = 8; text = load > 0 && s.Carry == CarryKind.Corruption ? Player.WhyNot.CrystalsStay : Player.WhyNot.NothingToThrow; }
            else if (turn) { kind = 10; text = TurnWords(); }
            if (kind == 10) CameraTurnHint.Showed(Time.deltaTime);
            SetPrompt(kind, text, action, count, progress);
        }

        static string TurnWords() => CameraTurnHint.Words(ControlBindings.ActiveDevice, ControlBindings.KeyboardOnly, GroundView.TurnKeysFree);

        /// <summary>Draws the prompt again when it says something else (or the keys were changed).</summary>
        public void SetPrompt(int kind, string text, string action, int count, float progress)
        {
            DemoHudUi.Show(_box[(int)DemoBox.Prompt], kind != 0);
            if (kind != 0) _progress.Set(progress);
            DemoHudUi.Show(_progress.Rt, progress >= 0f);
            if (kind == _promptKind && count == _promptCount && !_promptKeysStale && ReferenceEquals(text, _promptText) && ReferenceEquals(action, _promptAction)) return;
            _promptKind = kind; _promptCount = count; _promptText = text; _promptAction = action; _promptKeysStale = false;
            Changes++;
            _pieceN = 0;
            string n = count >= 0 ? NumberCache.Int(count) : null;
            switch (kind)
            {
                case 1: Say(text != null ? "Let go " + text + ": " + n : "Let go to throw all " + n); break;
                case 2: Say(text != null ? "Let go " + text + ": " + n : "Let go to throw " + n); break;
                case 3:
                    if (action != null) Key(InputGlyphs.ForAction(action));
                    Say(MenuWords.Sentence(text));
                    if (count >= 0) ThrowWords(n, "     ");
                    break;
                case 4: Say("Hold"); Key(InputGlyphs.ForAction(action)); Say(text ?? DemoHudWords.PickUpBiomass); break;
                case 12:
                case 13: Say(kind == 12 ? "Hold" : DemoHudWords.KeepHolding); Key(InputGlyphs.ForAction(action)); Say(text); break;
                case 5: ThrowWords(n, ""); break;
                case 6:
                case 7:
                    if (kind == 7) Say("Hold");
                    Key(InputGlyphs.ForAction(action));
                    Say(MenuWords.Sentence(text) + (n != null ? ": " + n : string.Empty));
                    break;
                case 8: Say(text); break;
                case 14: Key(InputGlyphs.ForAction(action)); Say(text); break;
                case 15: Say(MoveHints.ReachWords); Key(InputGlyphs.ForAction(action)); Say(text); break;
                case 11: Key(InputGlyphs.ForPath(ViewHintGate.KeyPath)); Say(text); break;
                case 9:
                    Say(text);
                    int moves = InputGlyphs.MoveGlyphs(ControlBindings.ActiveDevice, _move);
                    for (int i = 0; i < moves; i++) Key(_move[i]);
                    break;
                case 10:
                    if (ReferenceEquals(text, CameraTurnHint.WithStick)) Key(InputGlyphs.ForPath("<Gamepad>/rightStick"));
                    Say(text);
                    if (ReferenceEquals(text, CameraTurnHint.WithKeys)) { Key(InputGlyphs.TurnLeft); Key(InputGlyphs.TurnRight); }
                    break;
            }
            LayPrompt();
        }

        /// <summary>The longest station words that leave room for the throw keys beside them.</summary>
        const int ShortWords = 16;

        void ThrowWords(string n, string before)
        {
            if (before.Length > 0) _pieces[_pieceN - 1].Words += before + "Tap"; else Say("Tap");
            Key(ThrowKey());
            Say("throw " + n + "   Hold");
            Key(ThrowKey());
            Say("throw all");
        }

        bool _promptKeysStale;

        static GlyphSpec ThrowKey() => InputGlyphs.ForPath(ControlBindings.ActiveDevice == ControlDevice.Gamepad ? BiomassThrow.PadPath : BiomassThrow.KeyPath);

        void Say(string s) => _pieces[_pieceN++] = new Piece { Words = s };
        void Key(GlyphSpec k) => _pieces[_pieceN++] = new Piece { Key = k };

        void LayPrompt()
        {
            const float Gap = 10f, Pad = 22f;
            int t = 0, k = 0;
            float x = Pad;
            PromptLine = string.Empty;
            for (int i = 0; i < _pieceN; i++)
            {
                if (_pieces[i].Words != null)
                {
                    Text label = _promptWords[t++];
                    DemoHudUi.Show(label, true);
                    HudText.Set(label, _pieces[i].Words);
                    float wide = Mathf.Min(ContainedText.NaturalWidth(label) + 2f, DemoHudLayout.PromptMax - Pad - x);
                    DemoHudUi.At(label, CMTokens.Ui, LineWordsPx, x, 36.5f, wide);
                    x += wide + Gap;
                    PromptLine += (i > 0 ? " " : "") + _pieces[i].Words;
                    continue;
                }
                DemoKey key = _promptKeys[k++];
                key.Set(_pieces[i].Key);
                DemoHudUi.Show(key.Rt, key.Width > 0f);
                key.At(x, 10f);
                if (key.Width > 0f) x += key.Width + Gap;
                PromptLine += (i > 0 ? " " : "") + _pieces[i].Key.Words;
            }
            for (; t < Words; t++) DemoHudUi.Show(_promptWords[t], false);
            for (; k < Keys; k++) DemoHudUi.Show(_promptKeys[k].Rt, false);
            float w = Mathf.Min(DemoHudLayout.PromptMax, x - Gap + Pad);
            Place(DemoBox.Prompt, new Rect((HudLayout.RefW - w) * 0.5f, 974f, w, DemoHudLayout.PromptH), DemoHud.PanelOpen);
            _promptTray.Fit(w, DemoHudLayout.PromptH);
            MenuUi.Place(_progress.Rt, Pad, 45f, Mathf.Max(10f, w - 2f * Pad), 5f);
            _progress.Size(Mathf.Max(10f, w - 2f * Pad), 5f, 2f);
        }

        // ---------------------------------------------------------------- YOU, over the player's own head for the whole match

        RectTransform _world, _you, _youTag, _state;
        MaskableGraphic _statePlate;
        VectorShape _statePie;
        Text _stateText;
        static string _stateAsked;
        static int _stateAt;
        /// <summary>Said last frame or in this one; else nobody says it any more (the HUD that does has stopped), and it goes.</summary>
        static string _stateAsk => StateStands(Time.frameCount, _stateAt) ? _stateAsked : null;
        /// <summary>Words that have to be said again every frame: do they still stand? Pure.</summary>
        public static bool StateStands(int frame, int saidIn) => frame - saidIn <= 1;
        static float _stateLeft = -1f;
        string _stateSeen;
        bool _statePied;
        float _stateW, _youSize;
        DemoBar _youBar;
        VectorShape _youFill;
        Vector2 _youAt;

        /// <summary>The height of the YOU tag over the head, and all of it with its bar this frame (canvas units, y up; no width
        /// when it is not shown). Bars, names and numbers of others keep off it.</summary>
        public const float YouH = 58f;
        /// <summary>The tag is full size while a new player looks for himself, then it makes room for whoever stands behind it.</summary>
        public const float YouSmall = 0.8f;
        public const double YouFullSeconds = 10;
        /// <summary>The chip over the tag, and its letters.</summary>
        public const float StateH = 34f, StateAir = 6f;
        public const int StateSize = 20;
        /// <summary>The chip over the tag grows at TV size like the boxes at the edge.</summary>
        public static float StateZoom => DemoHudLayout.Zoom(DemoBox.Player);

        /// <summary>The tag's size at this moment of the match. Pure.</summary>
        public static float YouSizeAt(double matchTime) => Mathf.Lerp(1f, YouSmall, (float)((matchTime - YouFullSeconds) / 0.4));

        /// <summary>What has happened to me ("Stunned"), or null; left01: how much of it is left, under 0 = no clock.</summary>
        public static void State(string words, float left01 = -1f)
        {
            _stateAsked = words;
            _stateAt = Time.frameCount;
            _stateLeft = left01;
        }

        /// <summary>The words on the chip now, "" when it is away (tests).</summary>
        public string StateWords => _state != null && _state.gameObject.activeSelf ? _stateText.text : string.Empty;

        /// <summary>Does a teammate's name give way to my tag: it touches it, or his head is behind it. All in one space, y up. Pure.</summary>
        public static bool HidesName(Rect you, Rect name, Vector2 head)
        {
            var room = new Rect(you.x - 10f, you.y - 10f, you.width + 20f, you.height + 44f);
            return room.Overlaps(name) || room.Contains(head);
        }

        public static Rect YouRect { get; private set; }
        /// <summary>The middle of the right end of my own bar, in the same units; only while YouRect has a size.</summary>
        public static Vector2 YouBarEnd { get; private set; }

        void BuildYou()
        {
            _you = MenuUi.Rt(_world, "You");
            _you.anchorMin = _you.anchorMax = Vector2.zero;
            _you.pivot = new Vector2(0f, 1f);
            _you.sizeDelta = Vector2.zero;
            _you.gameObject.AddComponent<Canvas>();   // it follows the player every frame: moving it draws nothing again
            _youTag = MenuUi.Rt(_you, "Tag And Bar");
            MenuUi.Place(_youTag, 0f, 0f, 0f, 0f);   // its point is the head: it grows and shrinks from there
            RectTransform sign = MenuUi.Rt(_youTag, "Sign");   // the sign without the bar: it steps back for him who swings at me
            MenuUi.Place(sign, 0f, 0f, 0f, 0f);
            _youSign = sign.gameObject.AddComponent<CanvasGroup>();
            _youSign.blocksRaycasts = false;
            WoodSprites.Put(sign, "Tag", "hud-you", -38f, -54f);
            DemoHudUi.Words(sign, "Word", CMTokens.Chunky, 27, DemoHudLook.Dark, TextAnchor.MiddleCenter, 0f, -29f, 74f, DemoHudWords.You, 0f);
            _youBar = new DemoBar(_youTag, "Bar", -46f, 2f, 92f, 13f, CMTokens.Azure.Color, 3f, ShapeKind.RoundRect, true);
            _youFill = _youBar.Fill;
            _state = MenuUi.Rt(_you, "State");
            _statePlate = DemoHudUi.Plate(_state, "Plate", 0f, 0f, 120f, StateH, At(0.9f, 0.8f), 7f, 2f);
            _statePie = DemoHudUi.Shape(_state, "Time Left", ShapeKind.Pie, 10f, 6f, 22f, 22f, DemoHudLook.Low, 11f);
            _statePie.EmptyColor = DemoHudLook.BarBack;
            _statePie.RoundPie = true;
            _stateText = Label(_state, "Words", CMTokens.Ui, StateSize, TextAnchor.MiddleLeft, 12f, 24f, 200f, "", 1.5f);
            _state.gameObject.SetActive(false);
            _you.gameObject.SetActive(false);
        }

        /// <summary>The tag's tip sits just over the head. px: canvas units from the bottom left.</summary>
        public void PlaceYou(bool on, Vector2 px, TeamId team, bool low, float size = 1f)
        {
            DemoHudUi.Show(_you, on);
            if (!on) { YouRect = default; return; }
            if (size != _youSize) { _youSize = size; _youTag.localScale = new Vector3(size, size, 1f); }
            float zoom = StateZoom;
            bool state = ApplyState(size, zoom);
            float half = Mathf.Max(46f * size, state ? _stateW * zoom * 0.5f : 0f);
            px = UnderLine(px, YouH * size + (state ? StateAir + StateH * zoom : 0f), 46f * size, _lineArea);
            YouRect = new Rect(px.x - half, px.y - 18f * size, 2f * half, (YouH + 18f) * size + (state ? StateAir + StateH * zoom : 0f));
            YouBarEnd = new Vector2(px.x + 49f * size, px.y - 8.5f * size);
            if ((px - _youAt).sqrMagnitude > 0.01f) { _youAt = px; _you.anchoredPosition = px; }
            _youFill.SetFill(low ? DemoHudLook.Low : MatchScreenTwo.On ? BoldLook.Gold.Face : CMTokens.Team(team));   // gold is me
            _youBar.Set(_hpShown);
            _youBar.SetLost(_hpLost);
        }

        Rect _lineArea;
        CanvasGroup _youSign;
        float _youShown = 1f;

        /// <summary>In third person he who swings at me stands right behind my sign: it steps back until the blow is over (SwingAtMe). The bar stays.</summary>
        void StepBack(World w)
        {
            bool aimed = View.Effects.SwingAtMe.On && Player.PxProject.ThirdPerson && View.Effects.SwingAtMe.Any(w, LocalSeat.Actor);
            float to = Mathf.MoveTowards(_youShown, aimed ? View.Effects.SwingAtMe.YouShare : 1f, Time.unscaledDeltaTime * (aimed ? 15f : 5f));
            if (to == _youShown) return;
            _youShown = to;
            _youSign.alpha = to;
        }


        /// <summary>The message line and my own tag are never written over each other: while the line stands over his head the tag hangs under
        /// it, at most its own height lower. at: the tag's tip; high: how far it reaches over it; line: what the line covers; y up (pure).</summary>
        public static Vector2 UnderLine(Vector2 at, float high, float half, Rect line)
        {
            if (line.width <= 0f || at.x + half <= line.xMin || at.x - half >= line.xMax || at.y >= line.yMax || at.y + high <= line.yMin) return at;
            float y = line.yMin - high - 4f;
            return at.y - y > high + 20f ? at : new Vector2(at.x, y);
        }

        /// <summary>The chip sits over the tag, so it is never on the fighter.</summary>
        bool ApplyState(float size, float zoom)
        {
            bool on = !string.IsNullOrEmpty(_stateAsk), pie = _stateLeft >= 0f;
            DemoHudUi.Show(_state, on);
            if (!on) return false;
            if (_stateAsk != _stateSeen || pie != _statePied)
            {
                _stateSeen = _stateAsk;
                _statePied = pie;
                Changes++;
                HudText.Set(_stateText, _stateAsk);
                float x = pie ? 40f : 14f, words = Mathf.Min(ContainedText.NaturalWidth(_stateText) + 2f, 260f);
                _stateW = x + words + 14f;
                DemoHudUi.At(_stateText, CMTokens.Ui, StateSize, x, 24f, words);
                MenuUi.Place(_statePlate.rectTransform, 0f, 0f, _stateW, StateH);
                DemoHudUi.Show(_statePie, pie);
            }
            if (pie) _statePie.Fill01 = _stateLeft;
            if (_state.localScale.x != zoom) _state.localScale = new Vector3(zoom, zoom, 1f);
            MenuUi.Place(_state, -_stateW * zoom * 0.5f, -YouH * size - StateAir - StateH * zoom, _stateW, StateH);
            return true;
        }

        void Follow(World w)
        {
            int me = LocalSeat.Actor;
            StepBack(w);
            UnityEngine.Camera cam = _canvas.worldCamera;
            Vector2 px = default;
            RectTransform line = _box[(int)DemoBox.Line];
            float fit = Mathf.Max(1e-4f, _canvas.scaleFactor);
            _lineArea = default;
            if (line != null && line.gameObject.activeInHierarchy)
            {
                Rect r = HudZones.ScreenRectOf(line, _canvas);
                _lineArea = new Rect(r.x / fit, r.y / fit, r.width / fit, r.height / fit);
            }
            _nest?.Show(w, w.Match.Phase == MatchPhase.Playing ? GuardNest.Marked : -1, _canvas, _driver.Alpha);
            bool on = cam != null && me >= 0 && me < w.ActorCount && w.Actors[me].Alive && w.Match.Phase == MatchPhase.Playing && !CriticalMass.Runtime.View.Demo.HatchMoment.FaceToFace(w, _driver.Alpha) &&
                      PxProject.Screen(cam, PxProject.Actor(w, me, _driver.Alpha, HealthBars.Lift), 0f, out px);
            PlaceYou(on, px / Mathf.Max(1e-4f, _canvas.scaleFactor), on ? w.Actors[me].Team : TeamId.Azure, _hud.PlayerHud != null && _hud.PlayerHud.Hurt.Low, CriticalMass.Runtime.View.Demo.FindMe.Sign(YouSizeAt(w.Match.Time), CriticalMass.Runtime.View.Demo.FindMe.Share(w)));
        }

        // ---------------------------------------------------------------- one frame

        float _come = 1f;

        /// <summary>The guide's quiet seconds: the map, the egg, the card and the load wait. While he does his first job, or has the hill as his one thing to do, only an answer
        /// or an alarm may take the line from it.</summary>
        void ApplyGuide(World w)
        {
            bool job = DemoGuide.OnTheJob || DemoGuide.OneThing;
            if (!MatchScreenTwo.On) { _eggShows = _tagShows = 1f; _quietStart = false; }
            _jobStart = job;
            float come = DemoGuide.Shows(DemoGuide.Step, w.Match.Time);
            _eggShows = Mathf.Min(_eggShows, come);
            _tagShows = Mathf.Min(_tagShows, come);
            if (come == _come) return;
            _come = come;
            MatchScreenTwo.Fade(_box[(int)DemoBox.Player], come);
            MatchScreenTwo.Fade(_box[(int)DemoBox.Load], come);
            MatchScreenTwo.Fade(_box[(int)DemoBox.Wood], come);
            MatchScreenTwo.Fade(_box[(int)DemoBox.Moves], come);
        }

        /// <summary>Everything the boxes show. quiet = no line and no prompt (a full-screen moment, or the match is over).</summary>
        public void Apply(World w, HudState s, bool panel, bool quiet, float dt)
        {
            int load = DemoHooks.CarryLoad(w, LocalSeat.Actor);
            string attack = UiIcons.Attack[Mathf.Clamp((int)s.Cls, 0, 5), s.Team == TeamId.Crimson ? 1 : 0];
            float wait = 0f, shake = 0f;
            bool low = s.Alive && s.HasPlayer && s.Hp01 < HurtEdge.LowEnter;
            if (_hud != null)
            {
                _hud.AttackSlot(s, out attack, out wait);
                shake = _hud.DeniedShake;
                if (_hud.PlayerHud != null) low = _hud.PlayerHud.Hurt.Low;
            }
            if (_keysChanged)
            {
                _keysChanged = false;
                _promptKeysStale = true;
                DemoGuide.KeysChanged();
                DigWords.KeysChanged();
                DemoMessages.DropTips();   // a tip names the keys that were in use when it was said
                TagKey();
                _attackKey.Set(InputGlyphs.ForAction("Attack"));
                _abilityKey.Set(InputGlyphs.ForAction("Ability"));
                _attackKey.At(412f - _attackKey.Width * 0.5f, 81f);
                _abilityKey.At(498f - _abilityKey.Width * 0.5f, 81f);
                MoveKeys();
            }
            if (MatchScreenTwo.On)
            {
                _eggShows = MatchScreenTwo.Shows(DemoBox.Kaiju, w.Match.Time, s.FreePlay);
                _tagShows = MatchScreenTwo.Shows(DemoBox.Tag, w.Match.Time, s.FreePlay);
                _quietStart = !s.FreePlay && w.Match.Time < MatchScreenTwo.QuietSeconds;
            }
            ApplyGuide(w);
            Seat(panel);
            ApplyScore(s);
            ApplyMine(s);
            ApplyChip(w, s, dt);
            s.GoalOpen = DemoGuide.GoalOpen;
            s.HasFed = DemoGuide.HasFed;
            s.HasFilled = DemoGuide.HasFilled;
            s.NewToFood = GameSettings.GuideOn && !FirstMinutes.On && !DemoGuide.HasFed;
            s.Still = HillGuide.Still;
            s.Wins = DemoHudWords.WinsNow(w.Match.Time, FirstMinutes.On && GameSettings.GuideOn);
            string line = _goalHold.Step(w, s, DemoGuide.Step, DemoHudWords.Line(DemoGuide.Step, s, _leftover.Done), dt);
            string asked = line;
            line = FirstLines.Speak(w, s, line, quiet, dt);
            if (ReferenceEquals(line, asked)) line = DigWords.Speak(w, s, line, quiet, dt);
            line = HillFree.Speak(w, s, line, quiet, dt);
            line = GuardNest.Speak(w, s, line, quiet, dt);
            line = YoungNews.Speak(w, s, line, !quiet && ReferenceEquals(line, asked), _canvas.worldCamera, dt);
            DemoGuide.Goal = quiet || !s.HasPlayer || !s.Alive ? DemoAsk.None : DemoHudWords.AskOf(line, s.Cls);
            _leftover.Step(DemoHudWords.Leftover(s), !quiet && DemoMessages.Text == null && line == DemoGuide.NoUse, dt);
            if (quiet) GuideHatch.StepAside();
            line = quiet ? line : GuideHatch.Speak(w, s, line, _canvas.worldCamera, dt);
            bool away = HillGuide.Has && s.HasPlayer && (s.OffHill || s.BesideHill), way = away && DemoHudWords.LeadsToTheHill(line);
            HillGuide.Leads = way || (away && ReferenceEquals(line, DemoHudWords.Wins(s.Team, s.ClockRemaining)));
            ApplyLine(line, panel, quiet, way);
            if (_wayShown && !quiet) PointTheWay(w);
            ApplyKaiju(w, s, DemoHooks.CorruptionNumber(w), w.Match.Allegiance, panel, w.Match.Time);
            ApplyLoad(w, s, load);
            ApplyPlayer(s, low, attack, wait, shake, dt);
            ApplyDig(s, s.HasPlayer && wait <= 0f ? DigKeyWait.Seconds(w, LocalSeat.Actor) : 0f);
            DemoHudUi.Show(_box[(int)DemoBox.Player], !Menus.KnockedOutBoard.Shown);   // it lies where the board is
            ApplyMoves(w, s);
            ApplyPrompt(w, s, load, quiet);
            ApplyWood(w, s);
            DemoHudUi.Show(_box[(int)DemoBox.Tag], DemoHudLayout.Shown(DemoBox.Tag, panel) && _tagShows > 0f);
            if (_tagShows > 0f) MatchScreenTwo.Fade(_box[(int)DemoBox.Tag], _tagShows);
            DemoHudUi.Show(_panelSpace, panel);
        }
    }
}
