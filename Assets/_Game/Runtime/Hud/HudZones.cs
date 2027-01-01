using UnityEngine;

namespace CriticalMass.Runtime.Hud
{
    /// <summary>Screen zones of the match HUD (polish pass 1). Every overlay that draws during a match lives in one.</summary>
    public enum HudZone
    {
        /// <summary>Match and Kaiju clusters: the clock, scores, hill bar and Kaiju meter. Nothing else draws here.</summary>
        TopBand,
        /// <summary>
        /// Centre lane under the top band, shared by priority: the autopilot banner (and its respawn notice), the lockout
        /// warning, event banners and the Kaiju callout. One thing at a time; the highest priority wins.
        /// </summary>
        Callout,
        /// <summary>Right column under the Kaiju cluster: the kill feed.</summary>
        Feed,
        /// <summary>Right column under the kill feed: big-moment stingers.</summary>
        Stinger,
        /// <summary>Right column under the stingers: achievement toasts.</summary>
        Toast,
        /// <summary>Left, above the player card: the mascot's tutorial bubble (its upper spot sits under the centre lane).</summary>
        Guide,
        /// <summary>
        /// Centre, below the middle: the death recap and the "you are the ..." line. It runs beside the mascot's column and
        /// overlaps its right edge, so the mascot takes part in this lane's priority (it steps back while either shows).
        /// </summary>
        Lower,
        /// <summary>Bottom-left player card (bible p15 cluster 03).</summary>
        PlayerCard,
        /// <summary>Bottom-right minimap (bible p15 cluster 04).</summary>
        Minimap,
        /// <summary>online-rooms-2: top-left, under the automated-run plate and left of the centre lane: online chat (online matches only).</summary>
        Chat,
    }

    /// <summary>Who wins a shared zone when two things want it in the same frame. Higher value wins.</summary>
    public enum HudPriority
    {
        Tip = 0,
        Guide = 1,
        KaijuCallout = 2,
        Intro = 3,
        Banner = 4,
        Lockout = 5,
        Recap = 6,
        Autopilot = 7,
        Takeover = 8,
    }

    /// <summary>
    /// Polish pass 1, HUD declutter: the zones of the 1920x1080 reference space (top-left origin, y down, the space every
    /// HUD canvas scales uniformly from) and a tiny priority arbiter for the shared ones. Always on screen is only what a
    /// player reads every second (TopBand, PlayerCard, Minimap); everything else appears in its own zone when relevant, and
    /// when two things want the same zone the lower priority one waits (it stays built, its group goes transparent).
    /// <para>Use: an overlay that is showing calls <see cref="Hold"/> every frame; one that shares a zone asks
    /// <see cref="Blocked"/> before drawing. A hold lasts the frame it was made and the next one, so update order never
    /// makes two overlays flicker. Fixed arrays, no allocation, view only (nothing reaches the sim).</para>
    /// </summary>
    public static class HudZones
    {
        public const float RefW = HudLayout.RefW, RefH = HudLayout.RefH, M = HudLayout.Margin;

        // ---- zone rects (reference px, top-left origin) ----
        /// <summary>The match cluster (clock, scores, hill bar and its word) and the Kaiju cluster, as one band.</summary>
        public static readonly Rect TopBand = new Rect(HudLayout.RefRect(HudCluster.Match).x, 0f,
            HudLayout.RefRect(HudCluster.Kaiju).xMax - HudLayout.RefRect(HudCluster.Match).x, 136f);
        /// <summary>Top of the centre lane: 12 px under the top band (the hill word ends at 130).</summary>
        public const float AlertTop = 148f;
        public const float CalloutTop = AlertTop, CalloutH = 188f;
        /// <summary>The centre lane: Banner (1032 wide plus its two discs) and the 1040 autopilot banner, clear of the feed.
        /// fix/hud-containment-3: 1090 wide (ends at 1494, the banner's badge disc edge), 2 px clear of the feed at 1496; at
        /// 1092 the two edges met exactly and the 4:3 shape (scale 0.5333) rounded them into each other.</summary>
        public static readonly Rect Callout = new Rect(404f, CalloutTop, 1090f, CalloutH);
        public const float ColumnW = 600f;
        public static readonly Rect Feed = new Rect(RefW - M - 400f, 136f, 400f, 46f * 5);
        public static readonly Rect Stinger = new Rect(RefW - M - 560f, 380f, 560f, 140f);
        public const float ToastTop = 540f;
        public static readonly Rect Toast = new Rect(RefW - M - ColumnW, ToastTop, ColumnW, 96f);
        public const float GuideUpperY = CalloutTop + CalloutH + 8f;
        public static readonly Rect Guide = new Rect(M, GuideUpperY, 620f, RefH - M - HudLayout.PlayerSize.y - M - GuideUpperY);
        public static readonly Rect Lower = new Rect(550f, 640f, 820f, 196f);
        public static Rect PlayerCard => HudLayout.RefRect(HudCluster.Player);
        public static Rect Minimap => HudLayout.RefRect(HudCluster.Minimap);

        // ---- owner walk 1: the named pieces that used to pick their own spots (every one is checked by the collision test) ----
        /// <summary>Top of the centre lane's residents: the job line, the team stock and the map-event bar sit here.</summary>
        /// <remarks>fix/hud-containment-5 (owner: three things centre-top at once): one order, top down, with one gap
        /// (StackGap 12): the top band (clock, scores, hill bar, its word, ends at 128), the job line, the stock chips, the
        /// map-event bar. Each enters over StackIn, leaves over StackOut, and steps back at once for anything that holds
        /// the centre lane.</remarks>
        public const float StackGap = 12f, StackIn = 0.2f, StackOut = 0.25f;
        public const float JobY = 140f, JobW = 760f, JobH = 40f;
        public const float StockY = JobY + JobH + StackGap, StockH = 40f, StockChipW = 150f, StockChipGap = 10f, StockW = 3f * StockChipW + 2f * StockChipGap;   // fix/hud-containment-3: 470 (was 342; WATER clipped)
        public const float EventY = StockY + StockH + StackGap, EventW = 560f, EventH = 38f;
        /// <summary>
        /// The job line, stock and event bar live INSIDE the centre lane (the lane's lowest-priority residents): they show
        /// while nothing else holds the lane and step back for the banner, the Kaiju callout, the autopilot banner and the
        /// takeovers (they used to stay under the banner and peek out above it).
        /// </summary>
        public static readonly Rect Job = new Rect((RefW - JobW) * 0.5f, JobY, JobW, EventY + EventH - JobY);
        /// <summary>Coin counter: right column, 12 px above the minimap frame (it used to sit on the minimap's top edge).</summary>
        public const float CoinsW = 168f, CoinsH = 52f, PowerW = 330f, PowerH = 68f, ColumnGap = 12f;
        public static Rect Coins => new Rect(RefW - M - CoinsW, Minimap.y - ColumnGap - CoinsH, CoinsW, CoinsH);
        /// <summary>Power-up timer: left of the coin counter, bottoms aligned.</summary>
        public static Rect Power => new Rect(Coins.x - ColumnGap - PowerW, Minimap.y - ColumnGap - PowerH, PowerW, PowerH);
        // ---- left stack (hud-containment-1). Bottom up: player card, class kit, coin chip, ping feed. The kit, the coin chip
        // and the ping feed used to share one spot above the player card, so teammate calls ("Vale: Help!") printed over
        // the kit's skill rows and the coin chip sat on the kit. Each now has its own slot; the kit grows up from the
        // bottom of its slot by its row count, so a short kit (TEAM BUILD BANK) leaves no empty panel.
        /// <summary>The class kit's largest size (title, two skill rows, the bank line).</summary>
        public const float KitW = 380f, KitMaxH = 44f + 2f * 54f + 34f;
        /// <summary>The class kit / team build bank slot: left column, 12 px above the player card.</summary>
        public static Rect Kit => new Rect(M, PlayerCard.y - ColumnGap - KitMaxH, KitW, KitMaxH);
        /// <summary>The coin chip of the match rewards: left column, 12 px above the class kit slot.</summary>
        public const float CoinChipW = 168f, CoinChipH = 46f;
        public static Rect CoinChip => new Rect(M, Kit.y - ColumnGap - CoinChipH, CoinChipW, CoinChipH);
        /// <summary>The ping / team line feed: left column, above the coin chip (four 30 px lines, newest at the bottom).</summary>
        public const float PingLineH = 30f, PingLineW = 520f;
        public static Rect PingFeed => new Rect(28f, CoinChip.y - ColumnGap - 4 * PingLineH, PingLineW, 4 * PingLineH);
        /// <summary>The ping feed's bottom, px from the bottom of the reference space (its lines are anchored bottom-left).</summary>
        public static float PingFeedBottom => RefH - PingFeed.yMax;

        /// <summary>The interact prompt ("B Base station"): 12 px under the lower lane (it sat inside it, under the intro line).</summary>
        public const float PromptW = 520f, PromptH = 50f;
        public static Rect Prompt => new Rect((RefW - PromptW) * 0.5f, Lower.yMax + PromptGap, PromptW, PromptH);
        public const float PromptGap = 6f;
        /// <summary>The terrain prompt pill's reserved lane (hud-containment-2): one row under the lower lane and above the
        /// captions, as wide as the bottom band. The pill follows its target only sideways inside this row, so it never
        /// passes over the player card, the minimap, the kit, the feeds or the lower lane (it used to ride the target
        /// anywhere on screen). Anchored bottom-centre: on a taller screen the lower lane (centre-anchored) moves away.</summary>
        public const float PromptLaneH = 58f;
        static int _promptRowFrame = int.MinValue, _fullPanelFrame = int.MinValue;
        /// <summary>fix/hud-containment-4: a full panel (the knock-out recap) is up this frame. Moment banners, teammate
        /// call bubbles and world name tags stay off it.</summary>
        public static void HoldFullPanel() => _fullPanelFrame = Frame;
        /// <summary>A full panel held the screen this frame or the last.</summary>
        public static bool FullPanelHeld => _fullPanelFrame >= Frame - 1;

        // ---- panel mask (fix/hud-containment-4): HUD panels that world labels (name tags, call bubbles) must not draw
        // over. A panel registers its RectTransform once; OverPanel tests a label's screen rect against every active one.
        // Fixed arrays, no allocation; a destroyed panel's slot is reused.
        const int MaxPanels = 64;   // fix/hud-containment-5: every HUD panel, chip and line registers (was 16)
        static readonly RectTransform[] _panels = new RectTransform[MaxPanels];
        static readonly Canvas[] _panelCanvas = new Canvas[MaxPanels];
        static readonly CanvasGroup[] _panelGroup = new CanvasGroup[MaxPanels];
        static int _panelCount;
        static readonly Vector3[] _corners = new Vector3[4];

        /// <summary>Registers a HUD panel that world labels stay off (the player card, the minimap, the kit, the hit recap).</summary>
        public static void RegisterPanel(RectTransform rt)
        {
            if (rt == null) return;
            int free = -1;
            for (int i = 0; i < _panelCount; i++)
            {
                if (_panels[i] == rt) return;
                if (free < 0 && _panels[i] == null) free = i;
            }
            if (free < 0) { if (_panelCount >= MaxPanels) return; free = _panelCount++; }
            _panels[free] = rt;
            _panelCanvas[free] = rt.GetComponentInParent<Canvas>();
            _panelGroup[free] = rt.GetComponent<CanvasGroup>();   // a faded-out line masks nothing
        }

        /// <summary>rt's rect in screen pixels (bottom-left origin) on its canvas.</summary>
        public static Rect ScreenRectOf(RectTransform rt, Canvas c)
        {
            rt.GetWorldCorners(_corners);
            UnityEngine.Camera cam = c != null && c.renderMode != RenderMode.ScreenSpaceOverlay ? c.worldCamera : null;
            Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, _corners[0]), b = RectTransformUtility.WorldToScreenPoint(cam, _corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        /// <summary>fix/hud-containment-5: a world-anchored bar or label (the Kaiju health bar, the hill marker) slides down
        /// off any HUD panel it would sit on (the top band, the job line, the stock chips), a step at a time. Returns true
        /// when it had to move (callers dim it then). rt's anchoredPosition is y up.</summary>
        public static bool SlideOffPanels(RectTransform rt, Canvas canvas, float step = 24f, int tries = 16)
        {
            bool moved = false;
            for (int i = 0; i < tries && OverPanel(rt, canvas); i++)
            {
                rt.anchoredPosition -= new Vector2(0f, step);
                moved = true;
            }
            return moved;
        }

        /// <summary>A world label (rt on canvas) would draw over an active registered panel.</summary>
        public static bool OverPanel(RectTransform rt, Canvas canvas)
        {
            if (_panelCount == 0 || rt == null) return false;
            Rect me = ScreenRectOf(rt, canvas);
            for (int i = 0; i < _panelCount; i++)
            {
                RectTransform p = _panels[i];
                if (p == null || !p.gameObject.activeInHierarchy) continue;
                Canvas pc = _panelCanvas[i];
                if (pc != null && !pc.enabled) continue;
                CanvasGroup g = _panelGroup[i];
                if (g != null && g.alpha <= 0.01f) continue;
                if (me.Overlaps(ScreenRectOf(p, pc))) return true;
            }
            return false;
        }
        /// <summary>The station prompt is up this frame: the terrain pill, which shares the prompt row, steps back.</summary>
        public static void HoldPromptRow() => _promptRowFrame = Frame;
        /// <summary>The station prompt held the prompt row this frame or the last.</summary>
        public static bool PromptRowHeld => _promptRowFrame >= Frame - 1;
        public static Rect PromptLane => new Rect((RefW - BottomBandW) * 0.5f, Lower.yMax + PromptGap, BottomBandW, PromptLaneH);
        /// <summary>The pill lane on a w x h screen in device pixels (top-left origin), bottom-centre anchored.</summary>
        public static Rect PromptLanePixels(float w, float h)
        {
            float s = HudLayout.Scale(w, h);
            Rect r = PromptLane;
            return new Rect(0.5f * w + (r.x - RefW * 0.5f) * s, h + (r.y - RefH) * s, r.width * s, r.height * s);
        }

        // ---- centre-bottom lane (hud-containment-1), bottom up: announcer subtitles, sound captions (two at most, a queue
        // behind them), the interact prompt. All centred on the screen and no wider than the free band between the player
        // card and the minimap on the narrower side (the 920 px subtitle ran over the player card and the captions sat
        // on the prompt).
        /// <summary>Widest a centred piece of the bottom lane may be (it clears the player card and the minimap by 12 px).</summary>
        public static float BottomBandW => 2f * Mathf.Min(RefW * 0.5f - (PlayerCard.xMax + ColumnGap), (Minimap.x - ColumnGap) - RefW * 0.5f);
        public const float SubtitleH = 60f, CaptionH = 40f, CaptionW = 440f, CaptionGap = 6f;
        public const int CaptionLines = 2;
        public static Rect Subtitles => new Rect((RefW - BottomBandW) * 0.5f, RefH - M - SubtitleH, BottomBandW, SubtitleH);
        /// <summary>Caption line k (0 = lowest), just above the subtitles.</summary>
        public static Rect Caption(int k) => new Rect((RefW - CaptionW) * 0.5f, Subtitles.y - (k + 1) * (CaptionH + CaptionGap), CaptionW, CaptionH);

        /// <summary>The automated-run plate (test runs only): the empty top-left corner, clear of the top band and the
        /// player card (it was a 1240 px strip over the player card, the subtitles and the minimap).</summary>
        public static Rect AutomationPlate => new Rect(M, 8f, HudLayout.RefRect(HudCluster.Match).x - M - ColumnGap, 92f);

        /// <summary>
        /// online-rooms-2: the online chat lane: the last ChatLines lines plus the typing line, top-left between the
        /// automated-run plate (above), the centre callout lane (right) and the mascot's column (below).
        /// </summary>
        public const int ChatLines = 5;
        public const float ChatLineH = 32f, ChatInputH = 38f;
        public static Rect Chat => new Rect(M, AutomationPlate.yMax + 8f, Callout.x - M - 20f, ChatLines * ChatLineH + 6f + ChatInputH);

        /// <summary>A named HUD piece for the collision test: its rect (reference px, top-left origin) and its lane.</summary>
        public struct Piece
        {
            public string Name;
            public Rect Rect;
            /// <summary>Pieces in the same shared lane are never drawn together (the arbiter), so they may overlap.</summary>
            public HudZone Lane;
            public bool Shared;
            public Piece(string n, Rect r, HudZone lane, bool shared) { Name = n; Rect = r; Lane = lane; Shared = shared; }
        }

        /// <summary>Every always-on and optional piece of the match HUD (owner walk 1's single layout table).</summary>
        public static Piece[] Pieces()
        {
            Rect kaiju = HudLayout.RefRect(HudCluster.Kaiju), match = HudLayout.RefRect(HudCluster.Match);
            return new[]
            {
                new Piece("match cluster (clock, scores, hill)", match, HudZone.TopBand, false),
                new Piece("kaiju cluster (egg, rage, hatch timer)", kaiju, HudZone.TopBand, false),
                new Piece("job line + stock + event bar", Job, HudZone.Callout, true),
                new Piece("banner / autopilot / callout lane", Callout, HudZone.Callout, true),
                new Piece("kill feed (5 lines)", new Rect(RefW - KillFeed.Right - KillFeed.LineW, KillFeed.Top, KillFeed.LineW, KillFeed.Pitch * KillFeed.Lines), HudZone.Feed, false),
                new Piece("stingers", Stinger, HudZone.Stinger, false),
                new Piece("achievement toast", Toast, HudZone.Toast, false),
                new Piece("power-up timer", Power, HudZone.Minimap, false),
                new Piece("coin counter", Coins, HudZone.Minimap, false),
                new Piece("minimap", Minimap, HudZone.Minimap, false),
                new Piece("player card", PlayerCard, HudZone.PlayerCard, false),
                new Piece("coin chip", CoinChip, HudZone.PlayerCard, false),
                new Piece("class kit / team build bank (largest)", Kit, HudZone.PlayerCard, false),
                new Piece("automated-run plate", AutomationPlate, HudZone.TopBand, false),
                new Piece("announcer subtitles (widest)", Subtitles, HudZone.Lower, false),
                new Piece("sound caption 1", Caption(0), HudZone.Lower, false),
                new Piece("sound caption 2", Caption(1), HudZone.Lower, false),
                new Piece("ping feed", PingFeed, HudZone.Guide, false),
                new Piece("intro line (you are the ...)", Lower, HudZone.Lower, false),
                new Piece("death recap (centre lane, Recap priority)", new Rect((RefW - DeathRecap.CardW) * 0.5f, DeathRecap.TopY, DeathRecap.CardW, DeathRecap.CardH), HudZone.Callout, true),
                // The station prompt and the terrain pill share the prompt row, one at a time (the pill yields: TerrainAffordanceView).
                new Piece("interact prompt", Prompt, HudZone.Lower, true),
                new Piece("terrain prompt pill lane", PromptLane, HudZone.Lower, true),
                new Piece("hit recap (under the death recap)", Mechanics.MechanicsHud.RecapRect, HudZone.Callout, false),
                new Piece("online chat (5 lines + typing line)", Chat, HudZone.Chat, false),
            };
        }

        /// <summary>The rect of a zone.</summary>
        public static Rect Of(HudZone z)
        {
            switch (z)
            {
                case HudZone.TopBand: return TopBand;
                case HudZone.Callout: return Callout;
                case HudZone.Feed: return Feed;
                case HudZone.Stinger: return Stinger;
                case HudZone.Toast: return Toast;
                case HudZone.Guide: return Guide;
                case HudZone.Lower: return Lower;
                case HudZone.PlayerCard: return PlayerCard;
                default: return Minimap;
            }
        }

        /// <summary>Every zone (tests check that no two overlap, except Guide and Lower, which share a priority).</summary>
        public static readonly HudZone[] All =
        {
            HudZone.TopBand, HudZone.Callout, HudZone.Feed, HudZone.Stinger, HudZone.Toast, HudZone.Guide,
            HudZone.Lower, HudZone.PlayerCard, HudZone.Minimap,
        };

        /// <summary>Where a zone is anchored (normalised, y up, as HudLayout.Anchor): right column right, lanes centre.</summary>
        public static Vector2 AnchorOf(HudZone z)
        {
            switch (z)
            {
                case HudZone.TopBand: case HudZone.Callout: return new Vector2(0.5f, 1f);
                case HudZone.Feed: case HudZone.Stinger: case HudZone.Toast: return new Vector2(1f, 1f);
                case HudZone.Guide: return new Vector2(0f, 1f);
                case HudZone.Lower: return new Vector2(0.5f, 0.5f);
                case HudZone.PlayerCard: return HudLayout.Anchor(HudCluster.Player);
                default: return HudLayout.Anchor(HudCluster.Minimap);
            }
        }

        /// <summary>A zone in device pixels on a w x h screen (top-left origin), keeping its anchor (HudLayout.PixelRect's rule).</summary>
        public static Rect PixelRect(HudZone z, float w, float h)
        {
            float s = HudLayout.Scale(w, h);
            Rect r = Of(z);
            Vector2 a = AnchorOf(z);
            float ax = a.x * RefW, ay = (1f - a.y) * RefH;
            return new Rect(a.x * w + (r.x - ax) * s, (1f - a.y) * h + (r.y - ay) * s, r.width * s, r.height * s);
        }

        /// <summary>Zones that may overlap because they share one priority order (the mascot steps back for the lower lane).</summary>
        public static bool Arbitrated(HudZone a, HudZone b) =>
            (a == HudZone.Guide && b == HudZone.Lower) || (a == HudZone.Lower && b == HudZone.Guide);

        // ---- arbiter ----
        const int Zones = 9, Priorities = 9;
        static readonly int[] _held = NewHeld();

        static int[] NewHeld()
        {
            var a = new int[Zones * Priorities];
            for (int i = 0; i < a.Length; i++) a[i] = int.MinValue;
            return a;
        }

        /// <summary>Tests set a frame number; -1 reads Time.frameCount.</summary>
        public static int FrameOverride = -1;

        static int Frame => FrameOverride >= 0 ? FrameOverride : Time.frameCount;

        /// <summary>The caller is drawing in <paramref name="z"/> this frame at priority <paramref name="p"/>.</summary>
        public static void Hold(HudZone z, HudPriority p) => _held[(int)z * Priorities + (int)p] = Frame;

        /// <summary>Something of higher priority holds <paramref name="z"/> (this frame or the last): wait.</summary>
        public static bool Blocked(HudZone z, HudPriority p)
        {
            int f = Frame, row = (int)z * Priorities;
            for (int q = (int)p + 1; q < Priorities; q++)
                if (_held[row + q] >= f - 1) return true;
            return false;
        }

        /// <summary>Clears every hold (a new match, tests, and a new run: the frames count from 0 again).</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            for (int i = 0; i < _held.Length; i++) _held[i] = int.MinValue;
            _promptRowFrame = int.MinValue;
            _fullPanelFrame = int.MinValue;
        }
    }
}
