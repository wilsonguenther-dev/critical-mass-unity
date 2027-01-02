using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud.Style;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CriticalMass.Runtime.Hud.Player
{
    /// <summary>
    /// Plan item 9 (session audit P3, hit-feel defect 7): a health bar over EVERY unit in view, always on, replacing the
    /// 4-heart rows that showed for 3 s after a hit. Enemies: chamfered bar in the damage family (PxPalette.Strike) with a
    /// dark outline; allies: rounded bar in their team colour. A hit leaves a white "chunk just lost" segment that holds
    /// ChunkHold s and then drains, so a 10-26% hit is unmistakable; healing rises in green. The local player's target
    /// (aim-assist lock, else the last enemy I hit) gets a FocusScale larger bar and its class word. Hidden under fog and
    /// over HUD panels exactly like the name tags; beyond TagLens.BarMaxDistance in the low views.
    /// Sizes (reference px at 1080p): width = SizeK / camera distance clamped to [MinW, MaxW]: 52 x 7.4 at the third-person
    /// fight distance (8 u), 36 x 5.1 floor (top-down and far), 64 x 9.1 up close; focus x 1.3 (68 x 9.6 at 8 u).
    /// Also: a small bar over a wall or barricade I just hit (2 s, from StructureHit's share left), unless the progress bar with
    /// the hits left is up there. The kaiju has one bar, KaijuMoments' (it follows the kaiju that is drawn). Pooled (32 + 4), no
    /// per-frame allocation. View only; never writes the sim.
    /// </summary>
    public sealed class HealthBars
    {
        /// <summary>Low tier cost: bar moves left out this session because the bar was already exactly there (the log line
        /// "[CM.HudMoves] health bars" at a match end reads it).</summary>
        public static long MovesSkipped, MovesMade;
        bool _movesLogged;

        /// <summary>Low tier cost: puts a bar at a place only when it is not exactly there already (true when it wrote). Every
        /// RectTransform write marks its canvas for re-batching, even when the value is the same; the place a bar ends on
        /// is the same value either way, so what is drawn is the same (pure; tests).</summary>
        public static bool MoveTo(RectTransform rt, Vector2 at)
        {
            Vector2 now = rt.anchoredPosition;
            if (now.x == at.x && now.y == at.y) { MovesSkipped++; return false; }
            rt.anchoredPosition = at;
            MovesMade++;
            return true;
        }

        public const int MaxBars = 32, MaxStructures = 4;
        /// <summary>Fill size at scale 1 (px at 1080p); the frame adds FramePx round it.</summary>
        public const float BaseW = 52f, BaseH = 7.4f, FramePx = 1.5f;
        /// <summary>px x u: width = SizeK / distance from the camera (8 u in the third-person fight = 52 px).</summary>
        public const float SizeK = 416f, MinW = 36f, MaxW = 64f, FocusScale = 1.3f;
        /// <summary>Head lift the bar hangs from (the name tags' 2.65 u) and the gap under the tag (px).</summary>
        public const float Lift = 2.65f, TagHalfPx = 13f, GapPx = 3f;
        public const float ChunkHold = 0.25f, ChunkDrain = 0.9f, HealRise = 1.6f, HealGlowSeconds = 0.45f;
        public const float StructureSeconds = 2f;
        /// <summary>The bar of a wall that fell goes once it has run empty: nothing stands there any more.</summary>
        public const float FallenSeconds = 0.5f;
        /// <summary>The progress bar of the same hit gets this long to come up before this one stands in for it.</summary>
        public const float StandInAfter = 0.1f;
        /// <summary>Focus on the last enemy I hit for this long when the aim assist has no lock.</summary>
        public const double FocusSeconds = 4.0;

        public static float WidthFor(float distance) => Mathf.Clamp(distance > 1e-3f ? SizeK / distance : MaxW, MinW, MaxW);
        public static float HeightFor(float width) => BaseH * width / BaseW;

        /// <summary>
        /// One step of the chunk rule (pure; tests): a drop snaps the fill to the new value and leaves the ghost at the old
        /// one for ChunkHold s, then the ghost drains at ChunkDrain per second; a rise climbs at HealRise per second.
        /// Returns +1 on a drop this step, -1 on the start of a rise, 0 otherwise.
        /// </summary>
        public static int Step(ref float shown, ref float ghost, ref float hold, float target, float dt)
        {
            int ev = 0;
            if (target < shown - 1e-4f)
            {
                if (ghost < shown) ghost = shown;
                shown = target;
                hold = ChunkHold;
                ev = 1;
            }
            else if (target > shown + 1e-4f)
            {
                if (ghost <= shown + 1e-4f) ev = -1;
                shown = Mathf.Min(target, shown + HealRise * dt);
            }
            if (hold > 0f) hold -= dt;
            else if (ghost > shown) ghost = Mathf.Max(shown, ghost - ChunkDrain * dt);
            if (ghost < shown) ghost = shown;
            return ev;
        }

        sealed class Bar
        {
            public RectTransform Rt;
            public CanvasGroup Group;
            public VectorShape Frame, Chunk, Fill;
            public Text Word;
            public float Shown = -1f, Ghost, Hold, Glow, Scale = -1f;
            public bool Enemy, Focus, Visible;
            public VectorShape Stripe;       // ClassFun: how long a wounded friend still takes less healing
            public float Left, Glint;
            public int Team = -1, Look = -1, FillPx = -1, LostPx = -1;
        }

        readonly Bar[] _bars = new Bar[MaxBars];
        readonly Bar[] _walls = new Bar[MaxStructures];
        readonly Vector3[] _wallAt = new Vector3[MaxStructures];
        readonly float[] _wallAge = new float[MaxStructures];
        readonly int[] _wallKind = new int[MaxStructures];
        readonly float[] _wallShare = new float[MaxStructures];
        readonly double[] _wallX = new double[MaxStructures], _wallZ = new double[MaxStructures];
        readonly bool[] _wallNew = new bool[MaxStructures];
        RectTransform _root;
        int _focus = -1;
        int _lastHitByMe = -1;
        double _lastHitByMeAt = -100;

        /// <summary>The actor whose bar is drawn large this frame (-1 none; tests).</summary>
        public int Focus => _focus;
        /// <summary>Bars on screen after the last tick (tests).</summary>
        public int VisibleCount { get; private set; }
        public RectTransform Root => _root;

        // mv-6 readability-4 item 2: the bars placed this frame (canvas units), so a crowd's bars stack instead of overlapping
        readonly Rect[] _placed = new Rect[MaxBars + 1];   // and my own YOU tag
        int _placedN;
        public const float BarGapPx = 3f;

        /// <summary>Moves a bar (centre c, half size) up past every bar placed before it this frame; records it.</summary>
        Vector2 Separate(Vector2 c, Vector2 half, float over = 0f, float wide = 0f)
        {
            // over, wide: room kept for the name that stands on the bar (the sandbox match screen), so no other bar crosses it
            Vector2 low = new Vector2(Mathf.Max(half.x, wide), half.y), size = new Vector2(2f * low.x, 2f * half.y + over);
            for (int pass = 0; pass < 6; pass++)
            {
                bool moved = false;
                for (int i = 0; i < _placedN; i++)
                {
                    Rect me = new Rect(c - low, size);
                    if (!me.Overlaps(_placed[i])) continue;
                    c.y = _placed[i].yMax + half.y + BarGapPx;
                    moved = true;
                }
                if (!moved) break;
            }
            if (_placedN < _placed.Length) _placed[_placedN++] = new Rect(c - low, size);
            return c;
        }

        /// <summary>Pure (tests): the same rule on a list: each box moves up past the ones before it.</summary>
        public static void SeparateAll(Rect[] boxes, int count)
        {
            for (int j = 1; j < count; j++)
                for (int pass = 0; pass < 6; pass++)
                {
                    bool moved = false;
                    for (int i = 0; i < j; i++)
                    {
                        if (!boxes[j].Overlaps(boxes[i])) continue;
                        boxes[j].y = boxes[i].yMax + BarGapPx;
                        moved = true;
                    }
                    if (!moved) break;
                }
        }

        public HealthBars(RectTransform world)
        {
            _root = PxUi.Rt(world, "Unit Bars");
            CriticalMass.Runtime.Menu.MenuUi.Stretch(_root);
            _root.SetAsFirstSibling();   // under every word and number of the world layer
            for (int i = 0; i < MaxBars; i++) _bars[i] = Make(_root, "Unit Bar " + i, BaseW, BaseH, true);
            for (int i = 0; i < MaxStructures; i++)
            {
                _walls[i] = Make(_root, "Wall Bar " + i, BaseW, BaseH - 1.4f, false);
                _walls[i].Fill.SetFill(PxPalette.Structure);
                _wallAge[i] = StructureSeconds;
            }
        }

        static Bar Make(RectTransform parent, string name, float w, float h, bool enemy)
        {
            var b = new Bar();
            b.Rt = PxUi.Centred(parent, name, w + 2f * FramePx, h + 2f * FramePx);
            b.Group = PxUi.Group(b.Rt);
            b.Frame = PxUi.Shape(b.Rt, "Frame", enemy ? ShapeKind.Chamfer : ShapeKind.RoundRect, 0f, 0f, w + 2f * FramePx, h + 2f * FramePx, PxPalette.BarBack, enemy ? 3f : 3.5f, FramePx, 0f);
            b.Chunk = PxUi.Shape(b.Rt, "Chunk", ShapeKind.RoundRect, FramePx, FramePx, w, h, PxPalette.Chunk, 1f, 0f, 0f);
            b.Fill = PxUi.Shape(b.Rt, "Fill", ShapeKind.RoundRect, FramePx, FramePx, w, h, PxPalette.Strike, 1f, 0f, 0f);
            b.Word = PxUi.Label(b.Rt, "Class", CMTokens.Ui, UiScale.TypeMin, PxPalette.StrikeInk, TextAnchor.MiddleCenter, -40f, h + 2f * FramePx + 1f, w + 80f + 2f * FramePx, 20f, 2f);
            b.Word.gameObject.SetActive(false);
            b.Enemy = enemy;
            b.Rt.gameObject.SetActive(false);
            return b;
        }

        /// <summary>A Hit by the local player landed on victim (focus falls back to it).</summary>
        public void OnMyHit(int victim, double time)
        {
            _lastHitByMe = victim;
            _lastHitByMeAt = time;
        }

        /// <summary>StructureHit by me: show (or refresh) the bar of that cell for StructureSeconds.</summary>
        public void OnStructureHit(World w, double x, double z, float share, int kind)
        {
            Vector3 at = PxProject.Point(w, x, z, 1.5f);
            int slot = -1;
            float oldest = -1f;
            for (int i = 0; i < MaxStructures; i++)
            {
                if (_wallAge[i] < StructureSeconds && (_wallAt[i] - at).sqrMagnitude < 0.8f) { slot = i; break; }
                if (_wallAge[i] > oldest) { oldest = _wallAge[i]; slot = i; }
            }
            Bar b = _walls[slot];
            if (_wallAge[slot] >= StructureSeconds || (_wallAt[slot] - at).sqrMagnitude >= 0.8f) { b.Shown = Mathf.Clamp01(share + 0.0001f); b.Ghost = b.Shown; b.Hold = 0f; _wallShare[slot] = b.Shown; }
            // the share before this hit is the bar's current value; the hit's drop goes through the chunk rule
            _wallAt[slot] = at;
            _wallX[slot] = x;
            _wallZ[slot] = z;
            _wallNew[slot] = true;
            _wallAge[slot] = 0f;
            _wallKind[slot] = kind;
            _wallShare[slot] = Mathf.Clamp01(share);
        }

        public void Clear()
        {
            for (int i = 0; i < MaxBars; i++) { _bars[i].Shown = -1f; Hide(_bars[i]); }
            for (int i = 0; i < MaxStructures; i++) { _wallAge[i] = StructureSeconds; Hide(_walls[i]); }
            _lastHitByMe = -1;
            _focus = -1;
        }

        // ---- the sandbox match screen (approved picture 3): the team's own colour, round ends for friends, slanted ends for the
        // other team, one size for everybody and a bigger one for the fighter I am fighting

        public const float DemoW = 58f, DemoH = 9f, DemoFocusW = 92f, DemoFocusH = 13f, DemoEdge = 3f, DemoNameHalf = 36f;

        /// <summary>The fighter whose bar is the bigger one, or -1.</summary>
        public static int DemoTarget { get; private set; } = -1;

        static readonly float[] Tops = new float[MaxBars];
        static readonly Vector2[] Ends = new Vector2[MaxBars];
        /// <summary>The middle of the right end of a fighter's bar this frame (canvas units from the bottom left). False: no bar is drawn for
        /// him. What he carries is written there, beside the bar and never on his face.</summary>
        public static bool DemoEnd(int actor, out Vector2 at)
        {
            at = actor >= 0 && actor < MaxBars ? Ends[actor] : default;
            return actor >= 0 && actor < MaxBars && Tops[actor] > 0f;
        }
        /// <summary>The upper edge of a fighter's bar this frame (canvas units from the bottom), 0 when it has none. His name
        /// sits on it and his damage numbers above that, so the three never share a spot however far a crowd pushed the bar.</summary>
        public static float DemoTop(int actor) => actor >= 0 && actor < MaxBars ? Tops[actor] : 0f;

        public static ShapeKind DemoShape(bool enemy) => enemy ? ShapeKind.Slant : ShapeKind.RoundRect;

        static void DemoLook(Bar b, bool enemy, bool focus)
        {
            int look = (enemy ? 1 : 0) + (focus ? 2 : 0);
            if (look == b.Look) return;
            b.Look = look;
            b.FillPx = b.LostPx = -1;
            b.Scale = 1f;
            b.Rt.localScale = Vector3.one;
            float w = focus ? DemoFocusW : DemoW, h = focus ? DemoFocusH : DemoH;
            b.Rt.sizeDelta = new Vector2(w + 2f * DemoEdge, h + 2f * DemoEdge);
            CriticalMass.Runtime.Menu.MenuUi.Place(b.Frame.rectTransform, 0f, 0f, w + 2f * DemoEdge, h + 2f * DemoEdge);
            foreach (VectorShape s in new[] { b.Frame, b.Chunk, b.Fill })
            {
                s.OwnFinish = true;
                s.Kind = DemoShape(enemy);
                s.Radius = -1f;
                s.Fill01 = 1f;
                s.SetVerticesDirty();
                if (s == b.Frame) continue;
                RectTransform rt = s.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.anchoredPosition = new Vector2(DemoEdge, 0f);
            }
            b.Frame.OutlinePx = DemoEdge;
            b.Frame.OutlineColor = DemoHudLook.Ink;
            b.Frame.SetFill(DemoHudLook.BarBack);
        }

        /// <summary>The filled part keeps its ends at any length; drawn again only when it changes by a whole pixel.</summary>
        static void DemoLength(VectorShape s, float v, bool focus, ref int px)
        {
            float w = focus ? DemoFocusW : DemoW, h = focus ? DemoFocusH : DemoH;
            int n = v <= 0f ? 0 : Mathf.Max(1, Mathf.RoundToInt(Mathf.Clamp01(v) * w));
            if (n == px) return;
            px = n;
            PxUi.Show(s, n > 0);
            if (n > 0) s.rectTransform.sizeDelta = new Vector2(Mathf.Max(n, h * 0.6f), h);
        }

        static readonly float[] SavedAt = new float[MaxBars];

        /// <summary>ClassFun: this fighter was healed when nearly gone: his bar flashes from red to green.</summary>
        public static void FlashSaved(int actor) { if (actor >= 0 && actor < MaxBars) SavedAt[actor] = Time.time + 1e-3f; }

        static readonly Color StripeGrey = new Color(0.78f, 0.8f, 0.84f, 1f);

        /// <summary>ClassFun: the flash of a save, and for a Healer a thin grey line under the bar of a friend who takes less healing
        /// after a blow. It runs out with that time; then one soft glint says: now.</summary>
        static Color ClassLook(Bar b, World w, int me, int i, Color fill, bool focus)
        {
            float left = CriticalMass.Runtime.View.ClassFun.WoundLeft(w, me, i);
            if (left <= 0f && b.Left > 0f && w.Tick > w.Depth.Feel.WoundedUntil[i]) b.Glint = Time.time + CriticalMass.Runtime.View.ClassFun.GlintSeconds;   // he healed again, he did not just walk away
            b.Left = left;
            float glint = Mathf.Clamp01((b.Glint - Time.time) / CriticalMass.Runtime.View.ClassFun.GlintSeconds);
            bool show = left > 0f || glint > 0f;
            if (show && b.Stripe == null)
            {
                b.Stripe = PxUi.Shape(b.Rt, "Less Healing", ShapeKind.RoundRect, DemoEdge, DemoH + 2f * DemoEdge + 1f, DemoW, 4f, StripeGrey, 1f, 0f, 0f);
                b.Stripe.OwnFinish = true;
                b.Stripe.OutlinePx = 1.5f;
                b.Stripe.OutlineColor = DemoHudLook.Ink;
            }
            if (b.Stripe != null)
            {
                PxUi.Show(b.Stripe, show);
                if (show)
                {
                    b.Stripe.Fill01 = left > 0f ? left : 1f;
                    b.Stripe.SetFill(left > 0f ? StripeGrey : CMTokens.WithAlpha(DemoHudLook.Cream, glint));
                }
            }
            float age = Time.time - SavedAt[i], flash = CriticalMass.Runtime.View.ClassFun.BarFlash;
            if (SavedAt[i] <= 0f || age < 0f || age >= flash) return fill;
            float t = age / flash;
            return t < 0.5f ? Color.Lerp(DemoHudLook.Low, DemoHudLook.Heal, t * 2f) : Color.Lerp(DemoHudLook.Heal, fill, t * 2f - 1f);
        }

        static void Hide(Bar b)
        {
            b.Visible = false;
            if (b.Rt.gameObject.activeSelf) b.Rt.gameObject.SetActive(false);
        }

        public void Tick(World w, int me, double alpha, UnityEngine.Camera cam, float scale, float dt)
        {
            bool low = PxProject.ThirdPerson;
            Vector3 cp = cam.transform.position;
            TeamId mine = me >= 0 && me < w.ActorCount ? w.Actors[me].Team : TeamId.Azure;
            int lockT = CriticalMass.Runtime.Input.AimAssist.LockTarget;
            _focus = lockT >= 0 ? lockT : (_lastHitByMe >= 0 && w.Match.Time - _lastHitByMeAt <= FocusSeconds ? _lastHitByMe : -1);
            int n = Mathf.Min(w.ActorCount, MaxBars), shown = 0;
            bool crowd = CrowdTags.On;   // mv-6 readability-4 item 2
            bool demo = DemoHud.Active;
            _placedN = 0;
            DemoTarget = demo ? _focus : -1;
            if (demo && DemoHudView.YouRect.width > 0f) _placed[_placedN++] = DemoHudView.YouRect;   // no bar hides behind my own tag
            System.Array.Clear(Tops, 0, MaxBars);
            for (int i = 0; i < MaxBars; i++)
            {
                Bar b = _bars[i];
                if (i >= n || i == me) { Hide(b); continue; }
                Actor a = w.Actors[i];
                float hp01 = a.MaxHp > 0 ? Mathf.Clamp01((float)(a.Hp / a.MaxHp)) : 0f;
                if (!a.Alive || global::CriticalMass.Runtime.View.Fog.FogOfWar.Hides(i)) { b.Shown = -1f; Hide(b); continue; }
                if (b.Shown < 0f) { b.Shown = b.Ghost = hp01; b.Hold = 0f; }
                int ev = Step(ref b.Shown, ref b.Ghost, ref b.Hold, hp01, dt);
                if (ev < 0) b.Glow = HealGlowSeconds;
                b.Glow = Mathf.Max(0f, b.Glow - dt);

                Vector3 head = CriticalMass.Runtime.Camera.GroundView.TagPoint(w, i, PxProject.Actor(w, i, alpha, Lift), Lift);   // fix/px-combat-camera-2: under his tag while framed
                float dist = (head - cp).magnitude;
                if (low && !TagLens.Show(dist, TagLens.BarMaxDistance)) { Hide(b); continue; }
                if (!PxProject.Screen(cam, head, 0f, out Vector2 p) || HudKeepOut.Contains(p, 24f * scale) || (demo && KaijuCover.Hides(w, cam, head))) { Hide(b); continue; }

                bool enemy = a.Team != mine;
                bool focus = enemy && i == _focus;
                if (demo) { b.Enemy = enemy; DemoLook(b, enemy, focus); }
                else if (enemy != b.Enemy)
                {
                    b.Enemy = enemy;
                    b.Frame.Kind = enemy ? ShapeKind.Chamfer : ShapeKind.RoundRect;
                    b.Frame.SetVerticesDirty();
                }
                if (!b.Rt.gameObject.activeSelf) b.Rt.gameObject.SetActive(true);
                b.Visible = true;
                shown++;
                float k = demo ? 1f : WidthFor(dist) * (focus ? FocusScale : 1f) / BaseW;
                if (Mathf.Abs(b.Scale - k) > 0.01f) { b.Scale = k; b.Rt.localScale = new Vector3(k, k, 1f); }
                float tag = low ? TagLens.Scale(dist) : 1f;
                Vector2 half = demo ? b.Rt.sizeDelta * 0.5f : new Vector2(BaseW * k * 0.5f + FramePx, (BaseH + 2f * FramePx) * k * 0.5f);
                Vector2 barAt = UnitStack.BarCentre(p / scale, tag, 2f * half.y);   // review fix: one layout owner
                bool named = demo && CrowdTags.NameShown(w, me, i);
                if (crowd || demo) barAt = Separate(barAt, half, named ? DamageNumbers.DemoNameRoom : 0f, named ? DemoNameHalf : 0f);   // mv-6
                MoveTo(b.Rt, barAt);   // one write, and none when the bar is already there (was two writes every frame)
                if (demo) { Tops[i] = barAt.y + half.y; Ends[i] = barAt + new Vector2(half.x, 0f); }
                Color fill = enemy && !demo ? PxPalette.Strike : CMTokens.Team(a.Team);
                if (b.Glow > 0f) fill = Color.Lerp(fill, PxPalette.Heal, b.Glow / HealGlowSeconds);
                if (demo && CriticalMass.Runtime.View.ClassFun.On) fill = ClassLook(b, w, me, i, fill, focus);
                b.Fill.SetFill(fill);
                if (demo)
                {
                    DemoLength(b.Fill, b.Shown, focus, ref b.FillPx);
                    DemoLength(b.Chunk, b.Ghost, focus, ref b.LostPx);
                }
                else
                {
                    b.Fill.Fill01 = b.Shown;
                    b.Chunk.Fill01 = b.Ghost;
                }
                PxUi.Alpha(b.Group, focus || demo ? 1f : enemy ? 0.95f : 0.85f);
                if (focus != b.Focus)
                {
                    b.Focus = focus;
                    // review fix round (defect 4, fewer things): no class word under the focus bar; the name tag names him
                    b.Word.gameObject.SetActive(false);
                }
                if (ev > 0) PlayerFeedback.Report(enemy ? FeedbackChannel.EnemyHealthBar : FeedbackChannel.AllyHealthBar, i, b.Shown, b.Fill);
            }
            VisibleCount = shown;
            TickWalls(w, cam, cp, scale, dt, low);
            bool ended = w.Match.Phase == MatchPhase.Ended;
            if (ended && !_movesLogged) Debug.Log("[CM.HudMoves] health bars: moved " + MovesMade + ", left as they were " + MovesSkipped);
            _movesLogged = ended;
        }

        /// <summary>Pure (tests): does a wall's small bar show? Never beside the progress bar of the same wall (progress: those bars
        /// are switched on; there: one stands at this wall now).</summary>
        public static bool StandsIn(bool progress, bool there, float age) => !progress || (!there && age >= StandInAfter);

        void TickWalls(World w, UnityEngine.Camera cam, Vector3 cp, float scale, float dt, bool low)
        {
            for (int i = 0; i < MaxStructures; i++)
            {
                Bar b = _walls[i];
                if (_wallAge[i] >= StructureSeconds) { Hide(b); continue; }
                _wallAge[i] += dt;
                if (_wallShare[i] <= 0f && _wallAge[i] >= FallenSeconds) _wallAge[i] = StructureSeconds;
                int ev = Step(ref b.Shown, ref b.Ghost, ref b.Hold, _wallShare[i], dt);
                float dist = (_wallAt[i] - cp).magnitude;
                if (_wallAge[i] >= StructureSeconds || !PxProject.Screen(cam, _wallAt[i], 0f, out Vector2 p)) { Hide(b); continue; }
                _wallNew[i] |= ev > 0;
                CriticalMass.Runtime.View.Affordance.TerrainAffordanceView other = CriticalMass.Runtime.View.Affordance.TerrainAffordanceView.Instance;
                bool there = other != null && other.BarAt(_wallX[i], _wallZ[i]);
                bool own = StandsIn(other != null && CriticalMass.Runtime.Menu.WorldFeedbackSettings.Progress, there, _wallAge[i]);
                // the ledger hears of a hit when a bar shows it, and which of the two that is
                if (_wallNew[i] && (own || there))
                {
                    _wallNew[i] = false;
                    PlayerFeedback.Report(FeedbackChannel.EnemyHealthBar, -1, b.Shown, own ? b.Fill : other.BarFill, _wallKind[i]);
                }
                if (!own) { Hide(b); continue; }
                if (!b.Rt.gameObject.activeSelf) b.Rt.gameObject.SetActive(true);
                b.Visible = true;
                float k = WidthFor(dist) / BaseW;
                if (Mathf.Abs(b.Scale - k) > 0.01f) { b.Scale = k; b.Rt.localScale = new Vector3(k, k, 1f); }
                MoveTo(b.Rt, p / scale);
                b.Fill.Fill01 = b.Shown;
                b.Chunk.Fill01 = b.Ghost;
                float t = _wallAge[i] / StructureSeconds;
                PxUi.Alpha(b.Group, t < 0.8f ? 1f : (1f - t) / 0.2f);
            }
        }
    }
}
