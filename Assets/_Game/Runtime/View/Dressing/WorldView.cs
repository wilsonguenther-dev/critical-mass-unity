using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Game;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.Rendering;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>
    /// The dressed world (2026-11-12): builds the WorldDresser plan from the running Sim's map and the bases layouts,
    /// and draws it as one combined mesh per 16 x 16 cell chunk per look material (sky and clouds in one group), so the
    /// thousands of kit pieces cost a few hundred draws. Read-only on the Sim: it reads World.Map and GridVersion and never
    /// writes. The grey-box GridChunkMeshView keeps drawing every cell this view does not cover (Draws), and any covered
    /// cell whose type changed since the plan; ground chunks re-mesh when cells dig or place; breakable wall pieces swap
    /// intact / cracked / destroyed from their cells. Without the kit catalog (art not imported) it draws nothing and the
    /// grey box stays whole.
    /// Art refresh 2 (2026-11-12): kit pieces combine per 32 x 32 cell group (GroupSize) per material, which cut the
    /// renderer count; a dig or place re-plans the world (WorldDresser.Plan is a pure function of the map) and rebuilds
    /// only the groups whose placements changed (ChangedGroups), so lips, cliffs and ledges follow the new edge; the hill
    /// site's team materials take the colours of the team holding the hill (MatchState.HillState, HillSwatch).
    /// World reactions (2026-11-12): pieces that move (WorldKit.SwayKind: grass, flowers, bushes, trees, banners, bridge
    /// decks, waterfalls) combine onto a sway clone of their look material (_SwayOn 1, _WaterFlow 1 for water) and every
    /// vertex carries UV5 = (pivot world x, pivot world z, weight, kind): weight = height squared within the piece for
    /// foliage and trees, distance from the pole for banners, sin(pi t) along the deck for bridges. Still pieces (ledges,
    /// ground cells, cliffs) keep the plain material and pay nothing. Sway group bounds grow 0.6 u each way.
    /// Scenery LODs (2026-11-12 triangle budget): groups are 16 x 16 cells (the sky too, so off-screen chunks are frustum
    /// culled), and every group is combined once per level of detail it needs at the current quality (SceneryLod: the
    /// lighter kit files *_lod1 / *_lod2, tiny pieces culled at level 2); LateUpdate shows one level per chunk from the
    /// ground distance between the camera's look point and the chunk (SceneryLod.Pick, with hysteresis). Small clutter is
    /// thinned by quality and only large pieces cast shadows. A quality change rebuilds the groups once. Still one material
    /// per combined mesh (SRP Batcher), UV5 sway data per vertex as before (LOD meshes keep the source bounds).
    /// </summary>
    public sealed class WorldView : MonoBehaviour
    {
        public const int ChunkSize = 16;
        /// <summary>Cells per side of one combined kit group (ground chunks stay ChunkSize).</summary>
        public const int GroupSize = 16;
        /// <summary>Sky groups (clouds, sky rocks) use their own keys: SkyKeyBase + the ground key of their position.</summary>
        public const int SkyKeyBase = 1 << 16;

        private static bool[] _dressed;
        private static byte[] _dressedTypes;

        /// <summary>Bumped whenever the covered-cell mask changes (the grey-box view rebuilds its chunks).</summary>
        public static int DressVersion { get; private set; }

        /// <summary>True when the dressed world draws cell i of its current type.</summary>
        public static bool Draws(int i, byte currentType) =>
            _dressed != null && i >= 0 && i < _dressed.Length && _dressed[i] && CriticalMass.Runtime.View.WallDamage.DamageLook.DressedStillCovers(_dressedTypes[i], currentType);

        /// <summary>The dressed world draws the ground, a dug and refilled cell included (else the grid view does).</summary>
        public static bool PaintsGround => _dressed != null && _groundMade;
        private static bool _groundMade;

        /// <summary>The plan the view drew (tests and the capture read it).</summary>
        public WorldPlan Plan { get; private set; }
        public int Triangles { get; private set; }
        public int Renderers { get; private set; }

        private SimDriverBehaviour _driver;
        private Sim.Core.World _world;
        private MapDef _map;
        private int _seenGridVersion;
        private byte[] _cells;
        /// <summary>b15 Editor review r3: the lift seen at the last grid change (a dig lowers the lift and keeps the cell Floor).</summary>
        private sbyte[] _lift;
        private Transform _root;
        private WorldKitCatalog _catalog;
        private readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        private readonly Dictionary<Mesh, MeshData> _meshData = new Dictionary<Mesh, MeshData>();
        private readonly Dictionary<int, GameObject> _groundChunks = new Dictionary<int, GameObject>();
        private readonly List<(WorldBreakable b, MeshFilter mf, string state)> _breakables = new List<(WorldBreakable, MeshFilter, string)>();
        /// <summary>wall-damage-1: per-cell pieces of each breakable section (null = the old whole-section swap), and their materials.</summary>
        private readonly List<CriticalMass.Runtime.View.WallDamage.BreakableCellSet> _cellSets = new List<CriticalMass.Runtime.View.WallDamage.BreakableCellSet>();
        private readonly List<Material[]> _cellMats = new List<Material[]>();
        private Material _ground;
        private Texture2D _field;
        private readonly Dictionary<int, Chunk> _groups = new Dictionary<int, Chunk>();

        /// <summary>One spatial chunk of combined kit groups: its objects, its renderers per level of detail (with whether
        /// each may cast), the level it shows and its world bounds (the LOD distance is measured to them).</summary>
        private sealed class Chunk
        {
            public readonly List<GameObject> Objects = new List<GameObject>();
            public readonly List<MeshRenderer>[] ByLevel = { new List<MeshRenderer>(), new List<MeshRenderer>(), new List<MeshRenderer>() };
            /// <summary>The chunk's one shadow-only renderer (null when nothing in it is large enough to cast).</summary>
            public MeshRenderer Shadow;
            public int ShadowTris;
            public Bounds Bounds;
            public bool HasBounds;
            public int Shown = -1;
            public readonly int[] Tris = new int[SceneryLod.Levels];
        }

        // Scenery LODs: the quality the groups were built for (levels and clutter density).
        private int _builtQuality = -1;
        private int _groundTris;
        private UnityEngine.Camera _cam;

        /// <summary>Chunks drawn at each level right now (tests and the perf report).</summary>
        public readonly int[] ChunksAtLevel = new int[SceneryLod.Levels];

        /// <summary>Triangles combined per level over all chunks at the current quality (memory, not what is drawn).</summary>
        public readonly int[] TrianglesAtLevel = new int[SceneryLod.Levels];

        /// <summary>Kit chunks (16 x 16 cells, sky separate) the view built.</summary>
        public int ChunkCount => _groups.Count;

        /// <summary>Wall time of the last whole-world build (the match-start hitch's biggest part), ms.</summary>
        public double LastBuildMs { get; private set; }

        private readonly List<Material> _hillMats = new List<Material>();
        private readonly Dictionary<Material, Material> _swayMats = new Dictionary<Material, Material>();

        /// <summary>Per-part sway data baked into UV5 by MakeGroup (kind 0 = still).</summary>
        private struct SwayInfo
        {
            public float PivotX, PivotZ, SpanA, SpanB;
            public int Span;
            public byte Kind;
            public float Owner;
            public WorldPolish2.Tone Tone;
        }

        /// <summary>The sway clone of a look material (_SwayOn 1; water also flows). Hill-tinted materials never sway.</summary>
        private Material SwayMaterial(Material src, byte kind)
        {
            if (src == null || kind == 0 || _hillMats.Contains(src) || !src.HasProperty("_SwayOn")) return src;
            if (_swayMats.TryGetValue(src, out Material m) && m != null) return m;
            m = new Material(src) { name = src.name + " (sway)" };
            m.SetFloat("_SwayOn", 1f);
            if (kind == 7 && m.HasProperty("_WaterFlow")) m.SetFloat("_WaterFlow", 1f);
            if (!WorldSwitches.On(WorldSwitch.Leaves) && src.name.StartsWith("WorldFoliage", StringComparison.Ordinal))
            {
                m.SetColor("_MidRatio", WorldKit.LeafRatioOld(1));
                m.SetColor("_ShadowRatio", WorldKit.LeafRatioOld(2));
            }
            _swayMats[src] = m;
            return m;
        }
        private HillState _hillShown = (HillState)(-1);
        private bool _hillBlind;
        // DG-58: the bases file is parsed once per world build (it was re-read and re-parsed on every dig), the dirty-chunk
        // set is reused, and digs are merged into at most one re-plan every ReplanEveryFrames frames.
        public const int ReplanEveryFrames = 6;
        private BasesFile _bases;
        private readonly HashSet<int> _dirtyChunks = new HashSet<int>();
        private bool _replanPending;
        private int _lastReplanFrame = -1000;

        /// <summary>How many times this view parsed the bases file (DG-58 test: once per world build).</summary>
        public int BasesParses { get; private set; }

        /// <summary>World re-plans run since the view was created (tests).</summary>
        public int Replans { get; private set; }

        /// <summary>The hill tint shown now (tests read it).</summary>
        public HillState HillShown => _hillShown;

        // Render tier (2026-11-12 triangle budget): the materials and renderers the scenery uses, so a quality change can
        // drop the scenery outline pass and scenery shadow casting without touching the characters.
        private readonly HashSet<Material> _sceneryMats = new HashSet<Material>();
        /// <summary>The plan in use carries the environment v4 clutter (QualityTable.ExtraClutter at the time it was made).</summary>
        private bool _clutterOn;
        public bool ClutterOn => _clutterOn;

        /// <summary>Scenery triangles drawn once (the perf report's world_triangles; outline and shadow passes multiply it).</summary>
        public static int LastTriangles { get; private set; }

        /// <summary>a1-calm-drop: the last rebuild's milliseconds in one frame (the "[CM.Load] scenery rebuilt" line; -1 none).</summary>
        public static double LastRebuildMs { get; private set; } = -1;

        private void OnEnable() => RenderTier.Changed += ApplyTier;
        private void OnDisable() => RenderTier.Changed -= ApplyTier;

        /// <summary>Applies RenderTier.Policy to every scenery renderer and material (players only for materials: they are
        /// shared project assets in the editor).</summary>
        private void ApplyTier()
        {
            if (_building != null) return;   // the running build re-checks the tier when it finishes
            if (_replanning != null)
            {
                _makeParent = _staging;
                while (_replanning.MoveNext()) { }   // finish a running re-plan first (rare: a quality change mid-dig)
                _makeParent = null;
                _replanning = null;
            }
            // Environment v4 clutter follows the quality level: re-plan (only the groups that differ are rebuilt).
            if (Plan != null && QualityTable.ExtraClutter(RenderTier.Level) != _clutterOn) _replanPending = true;
            // Scenery LODs: another quality level needs other levels of detail or another clutter density: rebuild once.
            if (Plan != null && _root != null && NeedsRebuild(_builtQuality, RenderTier.Level))
            {
                var took = System.Diagnostics.Stopwatch.StartNew();
                int from = _builtQuality, had = _groups.Count;
                var keys = new List<int>(_groups.Keys);
                foreach (int g in keys) DestroyGroup(g);
                BuildGroups(null);
                for (int k = 0; k < _breakables.Count; k++) _breakables[k] = (_breakables[k].b, _breakables[k].mf, null);
                if (_map != null) SyncBreakables();
                // a1-calm-drop: every rebuild in one line, to be measured (the frame it stands still)
                LastRebuildMs = took.Elapsed.TotalMilliseconds;
                Debug.Log($"[CM.Load] scenery rebuilt in one frame: {LastRebuildMs:0} ms, quality {from} to {_builtQuality}, {had} groups to {_groups.Count}, " +
                          $"{Triangles} triangles; why: {RenderTier.LastWhy}; where: {RenderTier.LastWhere}");
            }
            (bool outline, bool shadows) = RenderTier.Policy(RenderTier.Level);
            if (!Application.isEditor)
                foreach (Material m in _sceneryMats)
                    if (m != null && m.GetShaderPassEnabled("SRPDefaultUnlit") != outline) m.SetShaderPassEnabled("SRPDefaultUnlit", outline);
            foreach (Chunk ch in _groups.Values)
                if (ch.Shadow != null) ch.Shadow.enabled = shadows;
            if (_skirtObjects.Count > 0 && IslandSkirt.Heavy && IslandSkirt.Plain != PlainRock) BuildSkirt();   // the heavy rock is plain on Low, painted above
            foreach (GameObject go in _skirtObjects)   // b15 island skirt: scenery shadows follow the tier like the chunks
            {
                var r = go != null ? go.GetComponent<MeshRenderer>() : null;
                if (r != null) r.shadowCastingMode = shadows && !IslandSkirt.Heavy ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
        }

        static bool PlainRock => RenderTier.Level <= FramePolicy.LevelLow;

        /// <summary>True when groups built for quality "built" are wrong for quality "now" (levels built or clutter
        /// density differ).</summary>
        public static bool NeedsRebuild(int built, int now)
        {
            if (built < 0) return true;
            if (RenderTier.Policy(built).sceneryShadows != RenderTier.Policy(now).sceneryShadows) return true;   // shadow proxies are built only where scenery casts
            if (SceneryLod.ClutterDensity(built) != SceneryLod.ClutterDensity(now)) return true;
            for (int l = 0; l < SceneryLod.Levels; l++)
                if (SceneryLod.Builds(built, l) != SceneryLod.Builds(now, l)) return true;
            return false;
        }

        /// <summary>
        /// Shows one level of detail per chunk: the ground distance from the camera's look point to the chunk's bounds
        /// picks it (SceneryLod.Pick with hysteresis); a level the current quality did not build falls back to the nearest
        /// one that was built. Renderers of the other levels are disabled (they are not culled, drawn or shadowed). No
        /// allocations: it walks the chunk table once per frame.
        /// </summary>
        private void UpdateLods()
        {
            if (_groups.Count == 0) return;
            if (_cam == null || !_cam.isActiveAndEnabled) _cam = UnityEngine.Camera.main;
            // No camera yet (or a capture without one tagged MainCamera): every chunk shows the finest level built.
            bool haveCam = _cam != null;
            Vector3 look = haveCam ? SceneryLod.LookPoint(_cam.transform.position, _cam.transform.forward) : Vector3.zero;
            int q = _builtQuality;
            for (int l = 0; l < SceneryLod.Levels; l++) ChunksAtLevel[l] = 0;
            int shown = 0;
            foreach (Chunk ch in _groups.Values)
            {
                int want = SceneryLod.Pick(q, haveCam && ch.HasBounds ? SceneryLod.GroundDistance(look, ch.Bounds) : 0f, ch.Shown);
                int show = BuiltLevel(q, want);
                if (show != ch.Shown)
                {
                    for (int l = 0; l < SceneryLod.Levels; l++)
                    {
                        List<MeshRenderer> rs = ch.ByLevel[l];
                        for (int i = 0; i < rs.Count; i++)
                            if (rs[i] != null) rs[i].enabled = l == show;
                    }
                    ch.Shown = show;
                }
                ChunksAtLevel[show]++;
                shown += ch.Tris[show];
            }
            LastTriangles = shown + _groundTris + SkirtTriangles;
        }

        private readonly List<MeshRenderer> _wallParts = new List<MeshRenderer>();
        private ShrineEgg _egg;

        private readonly Dictionary<Renderer, StoneCells> _ranges = new Dictionary<Renderer, StoneCells>();

        /// <summary>The ranges a big group's mesh is sorted in (StoneGhost).</summary>
        public bool CellsOf(Renderer r, out StoneCells cells) => _ranges.TryGetValue(r, out cells);

        private readonly Dictionary<Renderer, HashSet<float>> _pieces = new Dictionary<Renderer, HashSet<float>>();
        private readonly HashSet<Renderer> _onlyPieces = new HashSet<Renderer>();

        /// <summary>The groups drawn now that hold the piece with this number (FadeOwner), added to a list (PieceGhost).</summary>
        public void ShownWith(float owner, List<Renderer> into)
        {
            foreach (KeyValuePair<Renderer, HashSet<float>> g in _pieces)
                if (g.Key != null && g.Key.enabled && g.Key.gameObject.activeInHierarchy && g.Value.Contains(owner) && !into.Contains(g.Key)) into.Add(g.Key);
        }

        public void EggForTests(ShrineEgg egg) => _egg = egg;

        /// <summary>Whatever draws the egg: the old one is made of pieces, the painted one is a body with bones. False without an egg.</summary>
        public bool ShownEgg(List<Renderer> into, out Vector3 at)
        {
            at = Vector3.zero;
            if (_egg == null || !_egg.isActiveAndEnabled) return false;
            at = _egg.transform.position;
            _egg.GetComponentsInChildren(false, into);
            for (int i = into.Count - 1; i >= 0; i--) if (!into[i].enabled) into.RemoveAt(i);
            return true;
        }

        private void Parts(Component of, List<Renderer> into)
        {
            of.GetComponentsInChildren(false, _wallParts);
            for (int i = 0; i < _wallParts.Count; i++) if (_wallParts[i].enabled && !into.Contains(_wallParts[i])) into.Add(_wallParts[i]);
        }

        /// <summary>The scenery groups and breakable walls drawn now that reach into this box (StoneGhost); leaves, which sway, are not stone, nor is a
        /// group of nothing but pieces that go as a whole (PieceGhost).</summary>
        public void ShownScenery(Bounds box, List<Renderer> into)
        {
            foreach (KeyValuePair<int, Chunk> g in _groups)
            {
                Chunk ch = g.Value;
                if (g.Key >= SkyKeyBase || ch.Shown < 0 || !ch.HasBounds || !ch.Bounds.Intersects(box)) continue;
                List<MeshRenderer> rs = ch.ByLevel[ch.Shown];
                for (int i = 0; i < rs.Count; i++)
                    if (rs[i] != null && rs[i].enabled && rs[i].bounds.Intersects(box) && !_swayMats.ContainsValue(rs[i].sharedMaterial) && !_onlyPieces.Contains(rs[i]) && !into.Contains(rs[i])) into.Add(rs[i]);
            }
            for (int k = 0; k < _breakables.Count; k++)
            {
                MeshFilter mf = _breakables[k].mf;
                if (mf == null || !box.Contains(new Vector3(mf.transform.position.x, box.center.y, mf.transform.position.z))) continue;
                Parts(mf, into);
            }
        }

        /// <summary>The nearest level to "want" that quality q builds (pure; tests).</summary>
        public static int BuiltLevel(int q, int want)
        {
            if (SceneryLod.Builds(q, want)) return want;
            for (int d = 1; d < SceneryLod.Levels; d++)
            {
                if (want + d < SceneryLod.Levels && SceneryLod.Builds(q, want + d)) return want + d;
                if (want - d >= 0 && SceneryLod.Builds(q, want - d)) return want - d;
            }
            return 0;
        }

        // Physics audit DG-80 (R-M8): small props (WorldLook.Prop: barrels, crates, braziers, light pools, pebbles) never cast
        // at any level (QualityTable.PropShadows); structures, bases, crystals, trees and cliff fringes keep casting where
        // RenderTier allows scenery shadows.
        private static bool CastsShadows(Material mat) =>
            mat != null && Enum.TryParse(mat.name.StartsWith("World", StringComparison.Ordinal) ? mat.name.Substring(5).Split(' ')[0] : "", out WorldLook look) &&
            WorldKit.CastsShadows(look) && (look != WorldLook.Prop || QualityTable.Current.PropShadows);

        // perf/start-hitch-1: timed for the scene-start report (LoadTimer).
        private void Start() { long t0 = CriticalMass.Runtime.Game.LoadTimer.Now(); StartBody(); CriticalMass.Runtime.Game.LoadTimer.Part("WorldView.Start", t0); }

        private void StartBody()
        {
            _driver = GetComponent<SimDriverBehaviour>();
            if (_driver == null) _driver = FindAnyObjectByType<SimDriverBehaviour>();
            _live = this;
        }

        private static WorldView _live;

        /// <summary>
        /// integrator b15: the live world view has not taken its driver's new world yet. It starts the build in LateUpdate,
        /// after the driver's Update, so without this the load frame could run a tick before Building turns on
        /// (PerfSmoothPlayTests "no sim tick ran while the world built" read 1 on the combined candidate). Holds one frame at
        /// most: the next LateUpdate always starts the build. View timing only; the match is the same. Sliced builds only.
        /// </summary>
        public static bool AwaitsWorld(Sim.Core.World w)
        {
            // Only where the build is sliced (players; the editor with SliceInEditor): the editor's one-frame build never
            // spans a tick, and holding there moved two editor PlayMode measurements by one frame (unity-ci 44843284722).
            if (Application.isEditor && !SliceInEditor) return false;
            WorldView v = _live;
            return w != null && v != null && v.isActiveAndEnabled && v._building == null && v._driver != null
                   && ReferenceEquals(v._driver.World, w) && (!ReferenceEquals(w, v._world) || !ReferenceEquals(w.Map, v._map));
        }

        private void LateUpdate() { var cost = CriticalMass.Runtime.Game.FrameCost.Enter(); LateUpdateCost(); CriticalMass.Runtime.Game.FrameCost.Exit(CriticalMass.Runtime.Game.FrameCost.Slot.World, cost); }

        void LateUpdateCost()
        {
            if (_driver == null || _driver.World == null) return;
            Sim.Core.World w = _driver.World;
            CriticalMass.Runtime.Game.FrameRecorder.Loading = false;
            CriticalMass.Runtime.View.WallDamage.BreakableCellSet.TickShake(w);
            if (_building == null && (w != _world || w.Map != _map))
            {
                _replanning = null;   // a new world: a running re-plan of the old one is dropped (Clear destroys its objects)
                _replanPending = false;
                _building = BuildSteps(w);
                _buildWallStart = Time.realtimeSinceStartupAsDouble;
                LastBuildMs = 0;
                LastBuildFrames = 0;
                LastBuildWorstSliceMs = 0;
                Building = true;
                BuildProgress = 0f;
            }
            if (_building != null)
            {
                CriticalMass.Runtime.Game.FrameRecorder.Loading = true;
                double budget = Application.isEditor && !SliceInEditor ? double.PositiveInfinity : BuildSliceMs(Menus.LoadingScreen.Opaque);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                bool done = CriticalMass.Runtime.Game.FrameBudget.Run(_building, budget, StepClock());
                double slice = sw.Elapsed.TotalMilliseconds;
                LastBuildMs += slice;
                LastBuildFrames++;
                if (slice > LastBuildWorstSliceMs)
                {
                    LastBuildWorstSliceMs = slice;
                    LastBuildWorstStage = _piece != null ? _stage + " " + _piece : _stage;
                }
                BuildProgress = done ? 1f : Mathf.Clamp01((float)_buildDone / Math.Max(1, _buildTotal));
                if (!done) return;
                _building = null;
                Building = false;
                if (NeedsRebuild(_builtQuality, RenderTier.Level) || QualityTable.ExtraClutter(RenderTier.Level) != _clutterOn) ApplyTier();
                if (!Application.isEditor)
                    Debug.Log($"[CM.Load] world art built in {LastBuildMs:0} ms of work over {LastBuildFrames} frames " +
                              $"({(Time.realtimeSinceStartupAsDouble - _buildWallStart) * 1000.0:0} ms wall, slowest frame's slice " +
                              $"{LastBuildWorstSliceMs:0.0} ms, in {LastBuildWorstStage}): {Renderers} renderers, {Triangles} triangles, quality {_builtQuality}; stages {LastStages}");
                return;
            }
            if (Plan == null) return;
            // Behind a menu picture no camera shows the world: nothing to pick a detail level for.
            if (_replanning == null && !_replanPending && CriticalMass.Runtime.Flow.MenuCover.WorldHidden) return;
            UpdateLods();
            if (w.Match != null) ApplyHill(CriticalMass.Runtime.Hud.HillSays.Colour(w));   // never another side than the words
            if (_replanning != null)
            {
                // the new groups are made under a hidden staging parent, so the old ones draw alone until the swap
                if (_staging == null)
                {
                    _staging = new GameObject("Replan Staging").transform;
                    _staging.SetParent(_root, false);
                    _staging.gameObject.SetActive(false);
                }
                _makeParent = _staging;
                try
                {
                    if (FrameBudget.Run(_replanning, ReplanBudgetMs, StepClock())) _replanning = null;
                }
                finally
                {
                    _makeParent = null;
                }
            }
            if (_replanPending && Time.frameCount - _lastReplanFrame >= ReplanEveryFrames) RequestReplan();
            if (_shadeTask != null) TakeShade();
            else if (_shadeStale) StartShade();
            TerrainEdits.Sync(w);   // b14: pits, fills and placed cells (planning cells, ground chunk holes)
            if (w.GridVersion == _seenGridVersion) return;
            _seenGridVersion = w.GridVersion;
            HashSet<int> dirtyChunks = _dirtyChunks;
            dirtyChunks.Clear();
            bool breakables = false;
            byte[] cells = w.Map.Cells;
            for (int i = 0; i < cells.Length; i++)
            {
                if (cells[i] == _cells[i]) continue;
                bool wasLand = WorldDresser.Solid(_cells[i]), isLand = WorldDresser.Solid(cells[i]);
                _cells[i] = cells[i];
                if (wasLand != isLand) dirtyChunks.Add(ChunkOf(i % _map.Width + 0.5, i / _map.Width + 0.5));
                breakables = true;
            }
            // b15 Editor review r3: a dig lowers the lift and leaves the cell Floor, so the land-ness test above never fired
            // and the ground chunk kept its flat tile over the pit (the hole was drawn under it; only the earth lip showed).
            // A lift change rebuilds that chunk (BuildGroundChunk skips TerrainEdits cells) and re-plans its dressing.
            sbyte[] lift = w.Map.Lift;
            if (lift != null)
            {
                if (_lift == null || _lift.Length != lift.Length) _lift = new sbyte[lift.Length];
                for (int i = 0; i < lift.Length; i++)
                {
                    if (lift[i] == _lift[i]) continue;
                    _lift[i] = lift[i];
                    dirtyChunks.Add(ChunkOf(i % _map.Width + 0.5, i / _map.Width + 0.5));
                }
            }
            foreach (int c in dirtyChunks) BuildGroundChunk(c);
            if (breakables || dirtyChunks.Count > 0) _shadeStale = true;   // world finish 4: a block was dug, placed, built or broken
            if (dirtyChunks.Count > 0)
            {
                if (Time.frameCount - _lastReplanFrame >= ReplanEveryFrames) RequestReplan();
                else _replanPending = true;   // merged with the next digs into one re-plan
            }
            if (breakables) SyncBreakables();
        }

        // perf-smooth-1: in a match a dig re-plans on a worker thread (on a copy of the grid) and rebuilds the changed groups a
        // few milliseconds a frame, then swaps them in at once; it was 55 to 105 ms in one frame (the in-match hitches the
        // frame recorder attributed to WorldView). The editor and tests keep the one-frame Replan.
        private IEnumerator _replanning;
        private Transform _staging, _makeParent;
        public const double ReplanBudgetMs = 3.0;
        private static readonly System.Diagnostics.Stopwatch StepWatch = new System.Diagnostics.Stopwatch();
        private static readonly Func<double> StepClockFn = () => StepWatch.Elapsed.TotalMilliseconds;

        private static Func<double> StepClock()
        {
            StepWatch.Restart();
            return StepClockFn;
        }

        /// <summary>A re-plan is running over frames (tests).</summary>
        public bool Replanning => _replanning != null;

        private void RequestReplan()
        {
            if (Application.isEditor && !SliceInEditor)
            {
                Replan();
                return;
            }
            if (_replanning != null)
            {
                _replanPending = true;
                return;
            }
            _replanPending = false;
            _lastReplanFrame = Time.frameCount;
            Replans++;
            _replanning = ReplanSteps();
        }

        private IEnumerator ReplanSteps()
        {
            _clutterOn = QualityTable.ExtraClutter(RenderTier.Level);
            // b14 terrain look: plan from the painted cell wherever a dig, crater, fill or place touched the grid (no new rim
            // and no cliff into the sky around a pit), then drop the dressing standing on those cells (TerrainEdits).
            MapDef snap = _map.WithCells(TerrainEdits.PlanningCells(_map, out bool[] edited));
            byte[] now = (byte[])_map.Cells.Clone();   // b14 review: the current cells for FilterPlan (water on placed ground, rims at pits)
            WorldPlan old = Plan;
            bool clutter = _clutterOn;
            BasesFile bases = _bases;
            WorldKitCatalog cat = _catalog;
            double yaw = MatchYaw();
            var task = System.Threading.Tasks.Task.Run(() =>
            {
                WorldPlan p = WorldDresser.Plan(snap, bases, cat.Centroid, cat.Body, clutter);
                TerrainEdits.FilterPlan(p, edited, now);
                WorldDresser.FaceCrown(p, yaw);
                return (p, ChangedGroups(old, p));
            });
            while (!task.IsCompleted) yield return null;
            WorldPlan next;
            HashSet<int> changed;
            if (task.IsFaulted)
            {
                Debug.LogWarning("[CM.World] re-plan on a worker failed, planning on the main thread: " + task.Exception?.GetBaseException().Message);
                next = WorldDresser.Plan(snap, bases, cat.Centroid, cat.Body, clutter);
                TerrainEdits.FilterPlan(next, edited, now);
                WorldDresser.FaceCrown(next, yaw);
                changed = ChangedGroups(old, next);
            }
            else (next, changed) = task.Result;
            Plan = next;
            var fresh = new Dictionary<int, Chunk>();
            IEnumerator steps = BuildGroupsSteps(changed, fresh);
            while (steps.MoveNext()) yield return null;
            foreach (int g in changed) DestroyGroup(g);
            foreach (var kv in fresh)
            {
                foreach (GameObject go in kv.Value.Objects)
                    if (go != null) go.transform.SetParent(_root, false);
                _groups[kv.Key] = kv.Value;
            }
            if (IslandSkirt.Signature(Plan.Rim) != _skirtSig) BuildSkirt();
            _dressed = Plan.Dressed;
            _dressedTypes = Plan.CellsAtPlan;
            _shadeStale = true;
            DressVersion++;
            UpdateLods();
        }

        /// <summary>A dig or place changed land: plan again on the current grid and rebuild the groups that differ.</summary>
        private void Replan()
        {
            _replanPending = false;
            _lastReplanFrame = Time.frameCount;
            Replans++;
            _clutterOn = QualityTable.ExtraClutter(RenderTier.Level);
            WorldPlan next = PlanEdited();
            HashSet<int> changed = ChangedGroups(Plan, next);
            Plan = next;
            foreach (int g in changed) DestroyGroup(g);
            BuildGroups(changed);
            if (IslandSkirt.Signature(Plan.Rim) != _skirtSig) BuildSkirt();
            _dressed = Plan.Dressed;
            _dressedTypes = Plan.CellsAtPlan;
            _shadeStale = true;
            DressVersion++;
        }

        /// <summary>b14: the plan on the main thread from the planning cells (TerrainEdits), dressing on edited cells dropped.</summary>
        private WorldPlan PlanEdited()
        {
            MapDef planMap = _map.WithCells(TerrainEdits.PlanningCells(_map, out bool[] edited));
            WorldPlan p = WorldDresser.Plan(planMap, _bases, _catalog.Centroid, _catalog.Body, _clutterOn);
            TerrainEdits.FilterPlan(p, edited, _map.Cells);
            WorldDresser.FaceCrown(p, MatchYaw());
            return p;
        }

        private double MatchYaw() => _driver != null && _driver.Config != null
            ? CriticalMass.Runtime.Camera.CameraHeading.UnityYaw(_driver.Config.Render.CameraYawDeg) : WorldDresser.MatchCameraYaw;

        /// <summary>The combined-group key of a sim position (sky placements: -1, one group for the whole sky).</summary>
        public static int GroupOf(double simX, double simZ)
        {
            int gx = Mathf.Clamp((int)Math.Floor(simX) / GroupSize, -1, 62) + 1, gz = Mathf.Clamp((int)Math.Floor(simZ) / GroupSize, -1, 62) + 1;
            return gz * 64 + gx;
        }

        static int GroupOf(WorldPlacement p) => p.Cat == "sky" ? SkyKeyBase + GroupOf(p.SimX, p.SimZ) : GroupOf(p.SimX, p.SimZ);

        /// <summary>The sim-space cell rectangle (x0, z0, x1, z1) a ground group key covers (tests; sky keys map to the
        /// same rectangle as their ground key). Edge keys also take the clamped placements beyond the map.</summary>
        public static (int x0, int z0, int x1, int z1) GroupRect(int key)
        {
            if (key >= SkyKeyBase) key -= SkyKeyBase;
            int gx = key % 64 - 1, gz = key / 64 - 1;
            return (gx * GroupSize, gz * GroupSize, (gx + 1) * GroupSize, (gz + 1) * GroupSize);
        }

        /// <summary>Groups whose placements (piece, position, yaw, team) differ between two plans.</summary>
        public static HashSet<int> ChangedGroups(WorldPlan a, WorldPlan b)
        {
            Dictionary<int, (long sum, int n)> Sig(WorldPlan p)
            {
                var d = new Dictionary<int, (long, int)>();
                foreach (WorldPlacement q in p.Placements)
                {
                    if (q.Piece == "env_ground_cell") continue;
                    Vector3 t = q.Matrix.GetColumn(3);
                    Vector3 f = q.Matrix.GetColumn(2);
                    long h = q.Piece.GetHashCode() * 31L + Mathf.RoundToInt(t.x * 100f) * 7919L + Mathf.RoundToInt(t.y * 100f) * 104729L +
                             Mathf.RoundToInt(t.z * 100f) * 1299709L + Mathf.RoundToInt(f.x * 1000f) * 15485863L + Mathf.RoundToInt(f.z * 1000f) * 32452843L +
                             (long)q.Team * 49979687L;
                    int g = GroupOf(q);
                    d.TryGetValue(g, out (long s, int n) cur);
                    d[g] = (cur.s + h, cur.n + 1);
                }
                return d;
            }
            Dictionary<int, (long, int)> sa = Sig(a), sb = Sig(b);
            var changed = new HashSet<int>();
            foreach (var kv in sa) if (!sb.TryGetValue(kv.Key, out var o) || !o.Equals(kv.Value)) changed.Add(kv.Key);
            foreach (var kv in sb) if (!sa.ContainsKey(kv.Key)) changed.Add(kv.Key);
            return changed;
        }

        /// <summary>The hill site's team colours per hill state (bases kit swatches): neutral grey when nobody or both hold it.</summary>
        public static (string cloth, string glow, string dark) HillSwatch(HillState s)
        {
            switch (s)
            {
                case HillState.Azure: return (WorldKit.BaseAuthoredCloth, WorldKit.BaseAuthoredGlow, WorldKit.BaseAuthoredDark);
                case HillState.Crimson: return (WorldKit.BaseCrimsonCloth, WorldKit.BaseCrimsonGlow, WorldKit.BaseCrimsonDark);
                default: return (WorldKit.BaseNeutralCloth, WorldKit.BaseNeutralGlow, WorldKit.BaseNeutralDark);
            }
        }

        /// <summary>Tints every hill-site material (ring, rim, arcs, horns, banners, breakables) for the hill state.</summary>
        public void ApplyHill(HillState s)
        {
            bool blind = ContestedHill.Shown && CriticalMass.Runtime.Hud.Style.CMTokens.ColourBlindTeams;
            if (s == _hillShown && blind == _hillBlind) return;
            _hillShown = s;
            _hillBlind = blind;
            foreach (Material m in _hillMats) TintHill(m, s);
        }

        /// <summary>Sets one hill-site material's team channels to the hill state's swatch.</summary>
        public static void TintHill(Material m, HillState s)
        {
            if (m == null) return;
            var (cloth, glow, dark) = HillSwatch(s);
            m.SetColor("_TeamCloth", Hex(cloth));
            m.SetColor("_TeamGlow", Hex(glow));
            m.SetColor("_TeamDark", Hex(dark));
            if (!ContestedHill.Shown) return;
            // the ring's turns read the two marker colours (HitLooks2.InTurns); the same where one side holds it, both teams' while contested
            Color painted = m.GetColor("_DefaultGlow");
            (Color first, Color second) = HitLooks2.RingColours(s, Hex(glow));
            m.SetColor("_DefaultMarker", painted);
            m.SetColor("_DefaultMarkerDark", painted);
            m.SetColor("_TeamMarker", first);
            m.SetColor("_TeamMarkerDark", second);
        }

        /// <summary>The hill-site materials ApplyHill tints (tests read them).</summary>
        public IReadOnlyList<Material> HillMaterials => _hillMats;

        private void DestroyGroup(int g)
        {
            if (!_groups.TryGetValue(g, out Chunk ch)) return;
            for (int l = 0; l < SceneryLod.Levels; l++)
                foreach (MeshRenderer r in ch.ByLevel[l])
                {
                    if (r == null) continue;
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) TrianglesAtLevel[l] -= (int)(mf.sharedMesh.GetIndexCount(0) / 3);
                }
            foreach (GameObject go in ch.Objects)
            {
                if (go == null) continue;
                Mesh mesh = go.GetComponent<MeshFilter>().sharedMesh;
                Renderer r = go.GetComponent<Renderer>();
                if (r != null) { Renderers--; _ranges.Remove(r); _pieces.Remove(r); _onlyPieces.Remove(r as MeshRenderer); }
                if (mesh != null)
                {
                    Triangles -= (int)(mesh.GetIndexCount(0) / 3);
                    Destroy(mesh);
                }
                Destroy(go);
            }
            _groups.Remove(g);
        }

        /// <summary>
        /// Combines the plan's kit pieces per chunk, per level of detail the current quality builds and per material; only
        /// the chunks in "only" when it is set. Small clutter is thinned by quality; a piece tiny on screen is left out of
        /// level 2 (SceneryLod.Resolve). The drawn groups never cast: each chunk gets ONE shadow-only proxy instead (the
        /// lightest level of its large casting pieces, one material, so one shadow draw per chunk).
        /// </summary>
        private void BuildGroups(HashSet<int> only)
        {
            IEnumerator e = BuildGroupsSteps(only);
            while (e.MoveNext()) { }
        }

        /// <summary>perf-smooth-1: the group build as steps (one placement, one combined group or one shadow group each), so
        /// the match-start build can run a few milliseconds a frame behind the loading screen.</summary>
        private IEnumerator BuildGroupsSteps(HashSet<int> only, Dictionary<int, Chunk> into = null)
        {
            var bgw = System.Diagnostics.Stopwatch.StartNew();
            int q = RenderTier.Level;
            _builtQuality = q;
            // Low tier cost: the shadow-only proxies are built only where scenery casts (High and above). Below that they
            // were built and then switched off, so they cost meshes and loading steps and drew nothing; a change to a level
            // that casts rebuilds every group (NeedsRebuild), so the proxies come back with it.
            bool shadowsOn = RenderTier.Policy(q).sceneryShadows;
            RetileRoofs(q > FramePolicy.LevelLow);
            var groups = new Dictionary<(int chunk, int level, Material mat), List<(MeshData d, int sub, Matrix4x4 m, SwayInfo sw)>>();
            var shadows = new Dictionary<int, List<(MeshData d, int sub, Matrix4x4 m, SwayInfo sw)>>();
            Func<string, bool> hasFile = n => _catalog.Find(n) != null;
            List<(int chunk, Material mat, MeshData d, int sub, Matrix4x4 m)> parts = new List<(int, Material, MeshData, int, Matrix4x4)>();   // its own: a piece is collected over several frames
            _stage = "collect";
            // World polish 2 adds its own things after the plan's; the plan, and everything that reads it, stays as it was.
            bool polish = WorldPolish2.On;
            foreach (WorldPlacement p in Drawn(polish))
            {
                if (p.Piece == null) { yield return null; continue; }   // the plants are still being worked out on their worker
                _piece = p.Piece;
                if (polish && (WorldPolish2.Drops(p.Piece) || WorldPolish2.Uprooted(p, Plan))) continue;
                if (p.Piece == "env_ground_cell") continue; // drawn per chunk by BuildGroundChunk
                if (p.Piece == ShrineEgg.Piece) continue;   // its own object: it breaks at the hatch
                if (WaterLight.On && p.Piece == WaterLight.Fall) continue;   // poured by the ambient sprites (WaterLight.Pours)
                if (WaterLight.On && _groundPainted && WaterLight.OldLight(p.Piece) && _map.Shrine != null && NearShrine(p)) continue;   // the ground is lit there
                if (p.Piece == "env_cloud_puff" && WorldSwitches.On(WorldSwitch.Clouds)) continue;   // painted soft on the cloud floor (CMQuietClouds)
                if (PoolsPainted && p.Piece == GroundMarks.Puddle) continue;   // painted too, as water
                if (_groundPainted && WorldField.IsPlate(p.Piece)) continue;   // world finish 2: painted into the ground
                if (SkirtDraws(p.Piece)) continue;          // b15: the continuous island skirt replaces the per-cell kit edge
                if (p.Cat == "decor" && CriticalMass.Runtime.View.DecorationView.DrawsKitColumn) continue;   // b15 W04: DecorationView draws (and topples) it
                if (_catalog.Find(p.Piece) == null) continue;
                if (!SceneryLod.KeepClutter(p.Piece, p.SimX, p.SimZ, q)) continue;
                int chunk = GroupOf(p);
                bool layout = p.Piece.StartsWith("cm_layout_", StringComparison.Ordinal);
                if (only != null && !layout && !only.Contains(chunk)) continue;
                Vector3 pivot = p.Matrix.MultiplyPoint3x4(Vector3.zero);
                var sw = new SwayInfo { PivotX = pivot.x, PivotZ = pivot.z, SpanA = p.SpanA, SpanB = p.SpanB, Span = p.Span, Owner = CriticalMass.Runtime.Camera.FadeOwner.Of(p), Kind = layout ? (byte)0 : WorldKit.SwayKind(p.Piece) };
                if (polish) sw.Tone = WorldPolish2.ToneOf(p, _map.Width);
                for (int level = 0; level < SceneryLod.Levels; level++)
                {
                    if (!SceneryLod.Builds(q, level)) continue;
                    int drawn = SceneryLod.Resolve(p.Piece, level, hasFile);
                    if (drawn < 0) continue; // tiny on screen: culled at the far level
                    int crown = SceneryLod.CrownAt(p.Piece, q, level);
                    bool blocks = StoneBlocks.Draws(p.Piece, drawn);
                    IEnumerator some = CollectSteps(p, SceneryLod.LevelPiece(p.Piece, crown >= 0 || blocks ? 0 : drawn), chunk, layout, only, parts, crown, blocks);
                    while (some.MoveNext()) yield return null;
                    foreach (var (pc, mat, d, sub, m) in parts)
                    {
                        Material look = SwayMaterial(mat, sw.Kind);
                        if (!groups.TryGetValue((pc, level, look), out var list)) groups[(pc, level, look)] = list = new List<(MeshData, int, Matrix4x4, SwayInfo)>();
                        list.Add((d, sub, m, sw));
                    }
                }
                // A piece too small for a shadow is a step of its own too: without this the 700 plants of the second polish, which come one
                // after the other, were all one step (build twenty-one: one loading frame of 390 ms).
                int lightest = shadowsOn && SceneryLod.LargeEnoughToCast(p.Piece) ? SceneryLod.Resolve(p.Piece, SceneryLod.ShadowProxyLevel, hasFile) : -1;
                if (lightest < 0) { _buildDone++; yield return null; continue; }
                IEnumerator casts = CollectSteps(p, SceneryLod.LevelPiece(p.Piece, lightest), chunk, layout, only, parts);
                while (casts.MoveNext()) yield return null;
                foreach (var (pc, mat, d, sub, m) in parts)
                {
                    if (!CastsShadows(mat)) continue;
                    if (!shadows.TryGetValue(pc, out var list)) shadows[pc] = list = new List<(MeshData, int, Matrix4x4, SwayInfo)>();
                    list.Add((d, sub, m, default(SwayInfo)));
                }
                _buildDone++;
                yield return null;
            }
            _piece = null;
            _collectMs = bgw.Elapsed.TotalMilliseconds;
            _buildTotal += groups.Count + shadows.Count;
            // perf-smooth-1: every group's vertex streams are computed on worker threads; the main thread only makes the
            // meshes, in the same order as before (one group per step).
            var jobs = new List<GroupJob>(groups.Count + shadows.Count);
            var groupKeys = new List<(int chunk, int level, Material mat)>(groups.Count);
            foreach (var kv in groups)
            {
                (int chunk, int level, Material mat) = kv.Key;
                groupKeys.Add(kv.Key);
                jobs.Add(PrepareGroup("Group " + chunk + " L" + level + " " + mat.name, mat, kv.Value, ShadowCastingMode.Off));
                _stage = "prepare";
                yield return null;   // perf-smooth-1: the per-part matrices of one group per step (was all groups in one step)
            }
            Material caster = ShadowMaterial();
            var shadowKeys = new List<int>(shadows.Count);
            if (caster != null)
                foreach (var kv in shadows)
                {
                    shadowKeys.Add(kv.Key);
                    jobs.Add(PrepareGroup("Shadow " + kv.Key, caster, kv.Value, ShadowCastingMode.ShadowsOnly));
                    yield return null;
                }
            groups.Clear();   // the jobs hold what they need
            shadows.Clear();
            // Only a few jobs ahead of the one being finished, in lists that are used again: every group at once was 150 to 200 MB.
            var ahead = new JobsAhead(jobs.Count, JobWindow, k => ComputeOnWorker(jobs[k]));
            _stage = "finish groups";
            for (int k = 0; k < groupKeys.Count; k++)
            {
                ahead.Reach(k);
                while (!jobs[k].Done) yield return null;
                (int chunk, int level, Material mat) = groupKeys[k];
                GameObject go = FinishGroup(jobs[k]);
                jobs[k] = null;
                Chunk ch = ChunkFor(chunk, go, into);
                var r = go.GetComponent<MeshRenderer>();
                ch.ByLevel[level].Add(r);
                int tris = (int)(go.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3);
                ch.Tris[level] += tris;
                TrianglesAtLevel[level] += tris;
                if (ch.HasBounds) ch.Bounds.Encapsulate(r.bounds);
                else
                {
                    ch.Bounds = r.bounds;
                    ch.HasBounds = true;
                }
                r.enabled = false; // UpdateLods shows one level
                ch.Shown = -1;
                _buildDone++;
                yield return null;
            }
            for (int k = 0; k < shadowKeys.Count; k++)
            {
                int jk = groupKeys.Count + k;
                ahead.Reach(jk);
                while (!jobs[jk].Done) yield return null;
                GameObject go = FinishGroup(jobs[jk]);
                jobs[jk] = null;
                Chunk ch = ChunkFor(shadowKeys[k], go, into);
                ch.Shadow = go.GetComponent<MeshRenderer>();
                ch.ShadowTris = (int)(go.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3);
                ch.Shadow.enabled = shadowsOn;
                _buildDone++;
                yield return null;
            }
            _combineMs = bgw.Elapsed.TotalMilliseconds - _collectMs;
            _streams = new StreamPool();
            UpdateLods();
        }

        /// <summary>The plan's things, then the second polish's plants. They are worked out on a worker while the plan's things are collected
        /// (BuildSteps starts it); should they not be ready by then, a thing without a name says "wait a frame".</summary>
        private IEnumerable<WorldPlacement> Drawn(bool polish)
        {
            foreach (WorldPlacement p in Plan.Placements) yield return p;
            if (!polish) yield break;
            if (_extras == null && _extrasTask != null)
            {
                while (!_extrasTask.IsCompleted) yield return default;
                _extras = _extrasTask.Result;   // rethrows a worker exception here, on the main thread
                _extrasTask = null;
            }
            _extras ??= WorldPolish2.Extras(Plan, _map);
            foreach (WorldPlacement p in _extras) yield return p;
        }

        private Chunk ChunkFor(int key, GameObject go, Dictionary<int, Chunk> into = null)
        {
            into = into ?? _groups;
            if (!into.TryGetValue(key, out Chunk ch)) into[key] = ch = new Chunk();
            ch.Objects.Add(go);
            return ch;
        }

        /// <summary>The look material every shadow proxy uses (a structure: it has the toon ShadowCaster pass).</summary>
        private static Material ShadowMaterial() => Resources.Load<Material>(WorldKit.ResourcePath(WorldLook.Structure));

        /// <summary>A mesh of fewer points is done at once: handing it over costs more.</summary>
        private const int BesideFrom = 400;

        /// <summary>The meshes of one placement drawn with the file "file" (a level of its piece): chunk, team-resolved
        /// material, mesh data, sub-mesh and world matrix per part. Layouts draw only their cm_district_* children, each in
        /// the chunk of its own centre. In steps: a mesh seen for the first time is read in one and worked on beside the main thread, for one
        /// wall of a base is more than a third of its district, and a district in one frame is a loading picture that stands still.</summary>
        private IEnumerator CollectSteps(WorldPlacement p, string file, int chunk, bool layout, HashSet<int> only,
            List<(int chunk, Material mat, MeshData d, int sub, Matrix4x4 m)> into, int crown = -1, bool blocks = false)
        {
            into.Clear();
            GameObject model = _catalog.Find(file);
            if (model == null) yield break;
            foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (layout && !mf.name.Contains("cm_district_")) continue; // listed items are placed on their own
                Mesh mesh = mf.sharedMesh;
                if (mesh != null && mesh.vertexCount >= BesideFrom && mesh.isReadable && !_meshData.ContainsKey(mesh))
                {
                    MeshData raw = Read(mesh);
                    Action<MeshData> finish = Finishing(mesh.name);
                    yield return null;
                    var work = System.Threading.Tasks.Task.Run(() => finish(raw));
                    while (!work.IsCompleted) yield return null;
                    work.GetAwaiter().GetResult();   // rethrows a worker exception here, on the main thread
                    if (!_meshData.ContainsKey(mesh)) _meshData[mesh] = raw;
                }
                MeshData d = Data(mesh);
                if (d == null) continue;
                var r = mf.GetComponent<MeshRenderer>();
                Material[] mats = r != null ? r.sharedMaterials : new Material[0];
                Matrix4x4 local = model.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                Matrix4x4 m = p.Matrix * local;
                int pieceChunk = chunk;
                if (layout)
                {
                    Vector3 c = m.MultiplyPoint3x4(mesh.bounds.center);
                    pieceChunk = GroupOf(c.x, -c.z);
                    if (only != null && !only.Contains(pieceChunk)) continue;
                }
                for (int s = 0; s < d.Subs.Length; s++)
                {
                    Material mat = Resolve(s < mats.Length ? mats[s] : null, p.Team);
                    if (mat == null) continue;
                    int grown = _crowns.Count;
                    MeshData leaves = crown >= 0 && (mats[s].name.StartsWith("WorldFoliage", StringComparison.Ordinal) || p.Piece == "env_stump") ? Crown(mesh, d, s, crown, SceneryLod.CrownShape(p.SimX, p.SimZ), Sim.Core.DemoHooks.On(_world) ? CrownMesh.InTheDemo(CrownMesh.KindOf(p.Piece).Value) : CrownMesh.KindOf(p.Piece).Value) : null;
                    if (_crowns.Count > grown) yield return null;   // a crown grown now
                    if (blocks && !_stones.ContainsKey((mesh, s)))
                    {
                        int sub = s;
                        var work = System.Threading.Tasks.Task.Run(() => MakeStones(d, sub));
                        while (!work.IsCompleted) yield return null;
                        MeshData made = work.GetAwaiter().GetResult();
                        if (!_stones.ContainsKey((mesh, s))) _stones[(mesh, s)] = made;
                    }
                    MeshData stones = blocks ? _stones[(mesh, s)] : null;
                    if (leaves != null) into.Add((pieceChunk, mat, leaves, 0, m));
                    else if (stones != null) into.Add((pieceChunk, mat, stones, 0, m));
                    else into.Add((pieceChunk, mat, d, s, m));
                }
            }
        }

        /// <summary>
        /// perf/start-hitch-1: tears down the world art one frame before a scene load (FlowDirector, under the full fade),
        /// so the destroy of about 1262 renderers and their combined meshes is not part of the load frame. The view stops
        /// (disabled); the scene load then destroys the component itself. One allocation per load (the find).
        /// </summary>
        public static void ReleaseAllForLoad()
        {
            long t0 = LoadTimer.Now();
            WorldView[] views = FindObjectsByType<WorldView>(FindObjectsSortMode.None);
            foreach (WorldView v in views) v.ReleaseForLoad();
            if (!Application.isEditor && views.Length > 0)
                Debug.Log($"[CM.Load] old world art released before the load in {(LoadTimer.Now() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0.0} ms (destroys run at this frame's end)");
        }

        void ReleaseForLoad()
        {
            enabled = false;
            if (ReferenceEquals(_live, this)) _live = null;
            _replanning = null;
            if (_building != null)
            {
                _building = null;
                Building = false;
                BuildProgress = 1f;
            }
            Clear();
            DropCopies();
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(_live, this)) _live = null;   // integrator b15: a static to a dead view would keep its assets loaded
            _replanning = null;
            if (_building != null)
            {
                _building = null;
                Building = false;
                BuildProgress = 1f;
            }
            Clear();
            DropCopies();
            if (_field != null) Destroy(_field);
            _field = null;
            if (_shadeTex != null) Destroy(_shadeTex);
            _shadeTex = null;
        }

        /// <summary>
        /// DG-58: destroys everything this view created, not only the root object: every combined group and ground-chunk
        /// mesh, every cloned material (team and hill clones) and the ground material (which pointed at the old field
        /// texture), so play-again and world rebuilds never leak.
        /// </summary>
        private void Clear()
        {
            var groupKeys = new List<int>(_groups.Keys);
            foreach (int g in groupKeys) DestroyGroup(g);
            foreach (GameObject chunk in _groundChunks.Values)
            {
                if (chunk == null) continue;
                MeshFilter mf = chunk.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
            }
            foreach (Material m in _mats.Values)
                if (m != null) Destroy(m);
            _mats.Clear();
            foreach (Material m in _swayMats.Values)
                if (m != null) Destroy(m);
            _swayMats.Clear();   // world finish 3: made from this build's copies, so they go with them
            _hillMats.Clear();
            _sceneryMats.Clear();
            if (_ground != null) Destroy(_ground);
            _ground = null;
            _replanPending = false;
            if (_root != null) Destroy(_root.gameObject);
            _root = null;
            _groundChunks.Clear();
            _groundTris = 0;
            DestroySkirt();
            _builtQuality = -1;
            for (int l = 0; l < SceneryLod.Levels; l++) TrianglesAtLevel[l] = ChunksAtLevel[l] = 0;
            _breakables.Clear();
            _cellSets.Clear();
            _cellMats.Clear();
            CriticalMass.Runtime.View.WallDamage.BreakableCellSet.ClearAll();
            _extras = null;
            _extrasTask = null;
            foreach (KeyValuePair<Mesh, Mesh> kv in _roofed) if (kv.Value != kv.Key) Destroy(kv.Value);
            _roofed.Clear();
            _groups.Clear();

            _hillShown = (HillState)(-1);
            _dressed = null;
            _dressedTypes = null;
            DressVersion++;
        }

        /// <summary>Capture runs (WorldTour): makes the world again with the switches as they are now. The next LateUpdate starts the same
        /// sliced build a new match gets; Building says when it is done.</summary>
        public void Rebuild()
        {
            if (_building == null) _world = null;
        }

        private int ChunkOf(double simX, double simZ)
        {
            int cx = Mathf.Clamp((int)Math.Floor(simX) / ChunkSize, 0, 63), cz = Mathf.Clamp((int)Math.Floor(simZ) / ChunkSize, 0, 63);
            return cz * 64 + cx;
        }

        /// <summary>perf-smooth-1: the last build's stage times ([CM.Load]).</summary>
        public static string LastStages = "";
        private double _collectMs, _combineMs;

        private void Build(Sim.Core.World w)
        {
            IEnumerator e = BuildSteps(w);
            while (e.MoveNext()) { }
        }

        // perf-smooth-1: the match-start build in steps behind the loading screen (players); progress for the loading bar.
        private int _buildDone, _buildTotal = 1;
        private IEnumerator _building;
        private double _buildWallStart;

        /// <summary>Main-thread milliseconds the world build may use per frame in a player (the loading screen stays smooth).
        /// The editor and tests build in one frame (PlayMode tests read the world a few frames after load).</summary>
        public static double BuildBudgetMs = 6.0;

        /// <summary>a1-faster-start S3: the slice while the loading screen is fully opaque (nobody can see a long frame there; the bar
        /// and its dots still move every frame). The same steps in the same order, only more of them a frame.</summary>
        public const double OpaqueBuildBudgetMs = 20.0;

        /// <summary>The world build's slice for this frame (pure; tests): the big one behind the opaque loading screen, else the small one.</summary>
        public static double BuildSliceMs(bool loadingScreenOpaque) => loadingScreenOpaque ? OpaqueBuildBudgetMs : BuildBudgetMs;

        /// <summary>A world build is running (the sim waits: SimDriverBehaviour, the loading screen bar: BuildProgress).</summary>
        public static bool Building { get; private set; }

        /// <summary>The running build's progress 0..1 (1 when none runs).</summary>
        public static float BuildProgress { get; private set; } = 1f;

        /// <summary>Frames the last build took and its slowest frame's build work, ms (the loading budget's proof).</summary>
        public int LastBuildFrames { get; private set; }
        public double LastBuildWorstSliceMs { get; private set; }

        /// <summary>The build stage the slowest frame's slice ended in ([CM.Load]).</summary>
        public string LastBuildWorstStage { get; private set; } = "";

        private string _stage = "";

        private IEnumerator BuildSteps(Sim.Core.World w)
        {
            _buildDone = 0;
            _buildTotal = 1;
            _stage = "clear";
            if (_groups.Count > 0)
            {
                var oldKeys = new List<int>(_groups.Keys);   // the previous world's groups go a few per frame
                for (int i = 0; i < oldKeys.Count; i++)
                {
                    DestroyGroup(oldKeys[i]);
                    if ((i & 7) == 7) yield return null;
                }
            }
            Clear();
            _stage = "catalog";
            _world = w;
            _map = w.Map;
            _seenGridVersion = w.GridVersion;
            _cells = (byte[])_map.Cells.Clone();
            _lift = _map.Lift != null ? (sbyte[])_map.Lift.Clone() : null;
            _catalog = WorldKitCatalog.Load();
            if (_catalog == null || _catalog.Names.Length == 0) yield break;
            WorldFinish.ApplyLife();
            var st = System.Diagnostics.Stopwatch.StartNew();
            _bases = BasesFile.Load();
            BasesParses++;
            _clutterOn = QualityTable.ExtraClutter(RenderTier.Level);
            // perf-smooth-1: the planner reads every piece's centroid and body from the kit meshes (cached on the catalog
            // after the first build: 0.5 s cold); warm them one piece a step first, so the plan itself is one short step.
            _buildTotal = 2 + _catalog.Names.Length;
            _stage = "kit warm";
            foreach (string piece in _catalog.Names)
            {
                if (string.IsNullOrEmpty(piece)) continue;
                _catalog.Centroid(piece);
                _catalog.Body(piece);
                if (WorldSwitches.On(WorldSwitch.Shade)) _catalog.Foot(piece);
                _buildDone++;
                yield return null;
            }
            double tLoad = st.Elapsed.TotalMilliseconds;
            yield return null;
            _stage = "plan";
            TerrainEdits.Sync(w);
            WaterLight.Yaw = (float)MatchYaw();
            Plan = PlanEdited();
            BridgeGive.Use(Plan.Spans);
            double tPlan = st.Elapsed.TotalMilliseconds;
            _stage = "field start";
            int chunksX0 = (_map.Width + ChunkSize - 1) / ChunkSize, chunksZ0 = (_map.Height + ChunkSize - 1) / ChunkSize;
            _buildTotal = _buildDone + 2 + Plan.Placements.Count + chunksX0 * chunksZ0 + Plan.Breakables.Count / 16 + 1;
            _buildDone++;
            yield return null;
            _root = new GameObject("World Art").transform;
            _root.SetParent(transform, false);
            if (_field != null) Destroy(_field);
            _field = null;
            // perf-smooth-1: the field texture's pixels (about 0.5 s of pure math) are computed on a worker thread while
            // the groups build; the texture is made on the main thread before the ground needs it.
            // World finish 2: the painted ground takes the layout's flat plates into the map too. Only High's plan lists them; every
            // level gets them painted, because painted they cost nothing (the extra plan is made on the worker as well).
            WorldPlan fieldPlan = Plan;
            _groundPainted = WorldFinish.GroundPainted;
            bool paint = _groundPainted, listed = _clutterOn;
            MapDef paintMap = _map.WithCells((byte[])_map.Cells.Clone());
            BasesFile paintBases = _bases;
            StartShade();
            if (WorldPolish2.On) _extrasTask = System.Threading.Tasks.Task.Run(() => WorldPolish2.Extras(fieldPlan, paintMap));   // pure arithmetic on the plan
            var fieldTask = System.Threading.Tasks.Task.Run(() =>
            {
                Color[] fpx = WorldField.Compute(fieldPlan, out int fc, out int fr);
                if (paint) WorldField.Paint(fpx, fc, fr, (listed ? fieldPlan : WorldDresser.Plan(paintMap, paintBases, null, null, true)).Placements);
                return (fpx, fc, fr);
            });
            double tField = st.Elapsed.TotalMilliseconds;
            Triangles = 0;
            Renderers = 0;
            _skirtCounted = false;   // b15: the counters restart; the old skirt (if any) is no longer in them
            _buildDone++;
            yield return null;

            IEnumerator groupSteps = BuildGroupsSteps(null);
            while (groupSteps.MoveNext()) yield return null;
            double tGroups = st.Elapsed.TotalMilliseconds;
            _stage = "field wait";
            while (!fieldTask.IsCompleted || (_shadeTask != null && !_shadeTask.IsCompleted)) yield return null;
            _stage = "field apply";
            {
                var (fpx, fc, fr) = fieldTask.Result;   // rethrows a worker exception here, on the main thread
                _field = WorldField.FromPixels(fpx, fc, fr);
                GroundKinds.Remember(fpx, fc, fr);   // what dust and pieces are made of
                BindField();
                TakeShade();
            }
            double tFieldWait = st.Elapsed.TotalMilliseconds - tGroups;
            yield return null;
            tGroups += tFieldWait;
            int chunksX = (_map.Width + ChunkSize - 1) / ChunkSize, chunksZ = (_map.Height + ChunkSize - 1) / ChunkSize;
            for (int cz = 0; cz < chunksZ; cz++)
            for (int cx = 0; cx < chunksX; cx++)
            {
                BuildGroundChunk(cz * 64 + cx);
                _buildDone++;
                yield return null;
            }
            BuildSkirt();
            yield return null;
            double tGround = st.Elapsed.TotalMilliseconds;
            LastStages = $"catalog+bases+kit warm {tLoad:0}, plan {tPlan - tLoad:0}, field start {tField - tPlan:0} (then waited {tFieldWait:0}), groups {tGroups - tField:0} (collect {_collectMs:0}, combine {_combineMs:0}), ground {tGround - tGroups:0} ms";
            foreach (WorldPlacement p in Plan.Placements)
                if (p.Piece == ShrineEgg.Piece) _egg = ShrineEgg.Build(_root, _catalog.Find(p.Piece), p.Matrix, src => Resolve(src, p.Team), _driver, Art.ArtMapping.PaintedEggFor(_driver != null ? _driver.World : null));
            foreach (WorldBreakable b in Plan.Breakables)
            {
                var go = new GameObject("Breakable " + b.Family);
                go.transform.SetParent(_root, false);
                Vector3 pos = b.Matrix.GetColumn(3);
                go.transform.SetPositionAndRotation(pos, b.Matrix.rotation);
                var mf = go.AddComponent<MeshFilter>();
                go.AddComponent<MeshRenderer>();
                _breakables.Add((b, mf, null));
                // One piece per Sim cell, cut from the whole and the broken model. A struck one is the whole one with cracks: the model of a cracked
                // wall has other stones, and the wall seemed to change its material.
                CriticalMass.Runtime.View.WallDamage.BreakableCellSet set = null;
                Material[] cellMats = null;
                if (_map != null)
                {
                    Mesh bmI = StateMesh(b.Family + "intact", out cellMats), bmD = StateMesh(b.Family + "destroyed", out _);
                    bmI = Roofed(bmI);
                    if (cellMats != null) for (int q = 0; q < cellMats.Length; q++) cellMats[q] = Resolve(cellMats[q], b.Team);
                    set = CriticalMass.Runtime.View.WallDamage.BreakableCellSet.TryBuild(b.Cells, _map.Width, bmI, null, bmD, go.transform, _map.Cells.Length,
                        _driver != null && _driver.World != null && _driver.World.Config.Abilities.MinerWallBreak.HitsPerState <= 1 ? CriticalMass.Runtime.View.WallDamage.MeshPieces.LastStep : CriticalMass.Runtime.View.WallDamage.MeshPieces.AllSteps);
                }
                _cellSets.Add(set);
                _cellMats.Add(cellMats);
                if (_breakables.Count % 16 == 0) _buildDone++;
                yield return null;   // one section a step
            }
            SyncBreakables();
            _dressed = Plan.Dressed;
            _dressedTypes = Plan.CellsAtPlan;
            // perf-smooth-1: the build leaves tens of MB of garbage (combine buffers, mesh copies). Collect it now, in
            // incremental slices behind the loading screen, so no stop-the-world collection lands in the match.
            _streams = new StreamPool();
            if (!Application.isEditor && UnityEngine.Scripting.GarbageCollector.isIncremental)
            {
                _stage = "gc settle";
                for (int k = 0; k < GcSettleMaxSteps && UnityEngine.Scripting.GarbageCollector.CollectIncremental(GcSettleSliceNs); k++)
                    yield return null;
            }
            _buildDone = _buildTotal;
            DressVersion++;
        }

        /// <summary>perf-smooth-1: the post-build incremental collection: 3 ms slices, at most 240 of them.</summary>
        public const ulong GcSettleSliceNs = 3_000_000;
        public const int GcSettleMaxSteps = 240;
        /// <summary>Tests: slice the build in the editor too (the editor and PlayMode tests build in one frame otherwise).</summary>
        public static bool SliceInEditor;

        /// <summary>The level-0 mesh of a bases piece and a copy of its materials (null when the catalog lacks it).</summary>
        private Mesh StateMesh(string piece, out Material[] mats)
        {
            mats = null;
            GameObject model = _catalog != null ? _catalog.Find(piece) : null;
            MeshFilter src = model != null ? model.GetComponentInChildren<MeshFilter>(true) : null;
            MeshRenderer sr = src != null ? src.GetComponent<MeshRenderer>() : null;
            if (sr != null) mats = sr.sharedMaterials;
            return src != null ? src.sharedMesh : null;
        }

        private void SyncBreakables()
        {
            byte[] cells = _map.Cells;
            for (int k = 0; k < _breakables.Count; k++)
            {
                var (b, mf, state) = _breakables[k];
                // wall-damage-1: a section cut into cells draws each cell from its own type (never the whole-section rule).
                CriticalMass.Runtime.View.WallDamage.BreakableCellSet set = k < _cellSets.Count ? _cellSets[k] : null;
                if (set != null && _driver != null && _driver.World != null && _driver.World.Map == _map)
                {
                    bool first = state != "cells";
                    if (first)
                    {
                        mf.sharedMesh = null;
                        _breakables[k] = (b, mf, "cells");
                    }
                    set.Sync(_driver.World, _cellMats[k], first);
                    continue;
                }
                int intact = 0, cracked = 0, destroyed = 0;
                foreach (int i in b.Cells)
                {
                    if (cells[i] == Cell.BreakableIntact) intact++;
                    else if (cells[i] == Cell.BreakableCracked) cracked++;
                    else destroyed++;
                }
                string s = b.Cells.Count == 0 || intact == b.Cells.Count ? "intact" : (intact == 0 && cracked == 0 ? "destroyed" : "cracked");
                if (s == state) continue;
                // Scenery LODs: at a quality that never draws level 0 (Low and below) breakables use their level 1 file.
                GameObject model = SceneryLod.Builds(RenderTier.Level, 0) ? null : _catalog.Find(SceneryLod.LevelPiece(b.Family + s, 1));
                if (model == null) model = _catalog.Find(b.Family + s);
                MeshFilter src = model != null ? model.GetComponentInChildren<MeshFilter>(true) : null;
                mf.sharedMesh = src != null ? src.sharedMesh : null;
                var r = mf.GetComponent<MeshRenderer>();
                MeshRenderer sr = src != null ? src.GetComponent<MeshRenderer>() : null;
                if (sr != null)
                {
                    Material[] mats = sr.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = Resolve(mats[i], b.Team);
                    r.sharedMaterials = mats;
                }
                _breakables[k] = (b, mf, s);
            }
        }

        /// <summary>Ground of one chunk: env_ground_cell on every land cell at its height (current grid).</summary>
        private void BuildGroundChunk(int chunk)
        {
            if (_root == null) return;
            if (_groundChunks.TryGetValue(chunk, out GameObject old) && old != null)
            {
                Mesh oldMesh = old.GetComponent<MeshFilter>().sharedMesh;
                if (oldMesh != null) _groundTris -= (int)(oldMesh.GetIndexCount(0) / 3);
                Destroy(oldMesh);
                Destroy(old);
            }
            _groundChunks.Remove(chunk);
            GameObject model = _catalog.Find("env_ground_cell");
            MeshFilter mf = model != null ? model.GetComponentInChildren<MeshFilter>(true) : null;
            MeshData d = mf != null ? Data(mf.sharedMesh) : null;
            _groundMade = d != null;
            if (d == null) return;
            int x0 = (chunk % 64) * ChunkSize, z0 = (chunk / 64) * ChunkSize;
            var list = new List<(MeshData, int, Matrix4x4, SwayInfo)>();
            for (int cz = z0; cz < Math.Min(z0 + ChunkSize, _map.Height); cz++)
            for (int cx = x0; cx < Math.Min(x0 + ChunkSize, _map.Width); cx++)
            {
                int i = cz * _map.Width + cx;
                if (!WorldDresser.Solid(_map.Cells[i])) continue;
                TerrainEdits.Kind kind = TerrainEdits.KindAt(_map, i);   // b14: a placed block draws its own top; earth put back is ground again
                if (kind != TerrainEdits.Kind.None && kind != TerrainEdits.Kind.Filled) continue;
                list.Add((d, 0, Matrix4x4.Translate(new Vector3(cx + 0.5f, (float)_map.Height01[i], -(cz + 0.5f))), default(SwayInfo)));
            }
            if (list.Count == 0) return;
            GameObject ground = MakeGroup("Ground " + chunk, GroundMaterial(), list);
            _groundChunks[chunk] = ground;
            _groundTris += (int)(ground.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3);
        }

        private Material GroundMaterial()
        {
            if (_ground != null) return _ground;
            var baseMat = Resources.Load<Material>(WorldKit.ResourcePath(WorldLook.Ground));
            if (baseMat == null) return null;
            _ground = new Material(baseMat) { name = "WorldGround (field)" };
            _ground.SetVector("_FieldRect", new Vector4(0, 0, _map.Width, _map.Height));
            BindField();
            if (_groundPainted) WorldFinish.BindGround(_ground);
            if (WorldPolish2.On)
            {
                _ground.SetFloat("_Polish2", 1f);
                _ground.SetVector("_P2Court", WorldPolish2.Court);
                _ground.SetVector("_P2Garden", WorldPolish2.Garden);
                _ground.SetVector("_P2TrackN", WorldPolish2.TrackNorth);
                _ground.SetVector("_P2TrackS", WorldPolish2.TrackSouth);
                _ground.SetVector("_P2Fight", WorldPolish2.Fight);
                _ground.SetVector("_P2FightEgg", WorldPolish2.FightEgg);
            }
            return _ground;
        }

        /// <summary>This build's ground is the painted one (decided once a build, so the plates and the ground always agree).</summary>
        private bool _groundPainted;
        private bool PoolsPainted => _groundPainted && WorldSwitches.On(WorldSwitch.Water);

        /// <summary>World finish, step 1: gives the ground its path and shade map. The corner triangles ask for the ground material
        /// while the groups build, before the worker has finished the map; the material then kept an empty one for the whole match
        /// (no roads, no worn edges), so the map is bound again when it arrives.</summary>
        private void BindField()
        {
            if (_ground != null && _field != null && WorldSwitches.On(WorldSwitch.Paths)) _ground.SetTexture("_FieldTex", _field);
            if (_ground == null || _shadeTex == null) return;
            bool shade = WorldSwitches.On(WorldSwitch.Shade);
            if (shade || PoolsPainted) _ground.SetTexture("_ContactTex", _shadeTex);
            _ground.SetFloat("_ContactAmount", shade ? 1f : 0f);
            _ground.SetFloat("_PoolAmount", PoolsPainted ? 1f : 0f);
        }

        // World finish 4: the contact shade. Brought up to date on a worker whenever a cell changes, only where it changed and without
        // new buffers; the main thread uploads its 504 KB (the pools with it) only when something did, so a dug pit uploads nothing and a
        // placed block or a broken wall moves its seam within a few frames.
        private readonly GroundMap _shade = new GroundMap();
        private byte[] _shadeCells = Array.Empty<byte>();
        private sbyte[] _shadeLift;
        private System.Threading.Tasks.Task<bool> _shadeTask;
        private bool _shadeStale;
        private Texture2D _shadeTex;
        /// <summary>Seams worked out since the view was made (tests).</summary>
        public int ShadeUpdates { get; private set; }
        /// <summary>How many of them changed anything and went to the graphics card.</summary>
        public int ShadeUploads { get; private set; }
        public Texture2D ShadeShown => _shadeTex;

        private void StartShade()
        {
            bool shade = WorldSwitches.On(WorldSwitch.Shade), water = PoolsPainted;
            if (!shade && !water) { _shadeStale = false; return; }
            if (_shadeTask != null) { _shadeStale = true; return; }
            _shadeStale = false;
            WorldPlan plan = Plan;
            // The worker reads copies of the grid (kept; nothing else touches them while a task runs).
            if (_shadeCells.Length != _map.Cells.Length) _shadeCells = new byte[_map.Cells.Length];
            Array.Copy(_map.Cells, _shadeCells, _shadeCells.Length);
            if (_map.Lift == null) _shadeLift = null;
            else
            {
                if (_shadeLift == null || _shadeLift.Length != _map.Lift.Length) _shadeLift = new sbyte[_map.Lift.Length];
                Array.Copy(_map.Lift, _shadeLift, _shadeLift.Length);
            }
            byte[] cells = _shadeCells;
            sbyte[] lift = _shadeLift;
            bool lamps = WaterLight.On;
            double[] height = _map.Height01;
            WorldKitCatalog cat = _catalog;
            _shadeTask = System.Threading.Tasks.Task.Run(() => _shade.Update(plan, cells, lift, height, cat.KnownFoot, shade, water, lamps));
        }

        /// <summary>Puts a finished seam on the ground (nothing while it is still being worked out).</summary>
        private void TakeShade()
        {
            if (_shadeTask == null || !_shadeTask.IsCompleted) return;
            System.Threading.Tasks.Task<bool> done = _shadeTask;
            _shadeTask = null;
            if (done.IsFaulted)
            {
                Debug.LogWarning("[CM.World] contact shade failed: " + done.Exception?.GetBaseException().Message);
                _shade.Forget();
                return;
            }
            int cols = _map.Width * ContactShade.TexelsPerUnit, rows = _map.Height * ContactShade.TexelsPerUnit;
            if (_shade.Pixels.Length != cols * rows * 4) { _shadeStale = true; return; }   // of the map before this one
            if (_shadeTex != null && (_shadeTex.width != cols || _shadeTex.height != rows)) { Destroy(_shadeTex); _shadeTex = null; }
            bool fresh = _shadeTex == null;
            if (fresh) _shadeTex = new Texture2D(cols, rows, TextureFormat.RGBA32, false, true) { name = "ContactShade", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            ShadeUpdates++;
            if (!done.Result && !fresh) return;   // the same as before: nothing to upload
            _shadeTex.LoadRawTextureData(_shade.Pixels);
            _shadeTex.Apply(false, false);
            ShadeUploads++;
            BindField();
        }

        /// <summary>The ground material and its path map of the running view (tests).</summary>
        public Material GroundShown => _ground;
        public Texture2D FieldShown => _field;

        /// <summary>The material for a kit slot and team, with the paint grain of its look (world finish 3). A look material is an
        /// asset, so it is copied once a build; the copy is drawn instead of it, never as well, so no material is added.</summary>
        private Material Resolve(Material src, WorldTeam team)
        {
            Material m = ResolveTeam(src, team);
            if (m == null || m == _ground) return m;
            if (!Enum.TryParse(src.name.StartsWith("World", StringComparison.Ordinal) ? src.name.Substring(5) : "", out WorldLook look)) return m;
            float amount = WorldSwitches.On(WorldSwitch.Grain) ? WorldFinish.GrainOf(look) : 0f;
            Vector4 finish = WorldFinish.FinishOf(look);
            if (amount <= 0f && finish == Vector4.zero) return m;
            if (m != src)
            {
                WorldFinish.AddGrain(m, amount);   // a team copy: ours already
                WorldFinish.AddFinish(m, finish);
                return m;
            }
            string key = src.name + "|grain";
            if (_mats.TryGetValue(key, out Material own) && own != null) return own;
            own = new Material(src) { name = src.name + " (grain)" };
            bool grained = WorldFinish.AddGrain(own, amount), finished = WorldFinish.AddFinish(own, finish);
            if (!grained && !finished)
            {
                Destroy(own);
                return m;
            }
            _mats[key] = own;
            return own;
        }

        /// <summary>The look material, a team clone where the look swaps team.</summary>
        private Material ResolveTeam(Material src, WorldTeam team)
        {
            if (src == null) return null;
            if (!Enum.TryParse(src.name.StartsWith("World", StringComparison.Ordinal) ? src.name.Substring(5) : "", out WorldLook look)) return src;
            if (look == WorldLook.Ground) return GroundMaterial();
            bool hill = team == WorldTeam.Hill && (look == WorldLook.Base || look == WorldLook.BaseFlat);
            bool swap = look != WorldLook.Pool && WorldKit.TeamSwapped(look) && (team == WorldTeam.Crimson || hill || (team == WorldTeam.Neutral && (look == WorldLook.Base || look == WorldLook.BaseFlat)));
            if (!swap) return src;
            string key = src.name + "|" + team;
            if (_mats.TryGetValue(key, out Material m) && m != null) return m;
            m = new Material(src) { name = src.name + " " + team };
            if (hill)
            {
                // Hill: its own material per look, tinted by ApplyHill from the Sim's hill state (neutral until then).
                TintHill(m, _hillShown);
                _hillMats.Add(m);
                _mats[key] = m;
                return m;
            }
            if (look == WorldLook.GlowDecal) m.SetFloat("_SwapTeam", 1f);
            else if (look == WorldLook.Crystal)
            {
                m.SetColor("_TeamCloth", Hex(WorldKit.EnvCrimsonCloth));
                m.SetColor("_TeamGlow", Hex(WorldKit.EnvCrimsonGlow));
                m.SetColor("_TeamDark", Hex(WorldKit.EnvCrimsonDark));
            }
            else
            {
                bool crimson = team == WorldTeam.Crimson;
                m.SetColor("_TeamCloth", Hex(crimson ? WorldKit.BaseCrimsonCloth : WorldKit.BaseNeutralCloth));
                m.SetColor("_TeamGlow", Hex(crimson ? WorldKit.BaseCrimsonGlow : WorldKit.BaseNeutralGlow));
                m.SetColor("_TeamDark", Hex(crimson ? WorldKit.BaseCrimsonDark : WorldKit.BaseNeutralDark));
            }
            _mats[key] = m;
            return m;
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }

        // ------------------------------------------------------------------------------------------- b15 island skirt
        private readonly List<GameObject> _skirtObjects = new List<GameObject>();
        private long _skirtSig = long.MinValue;
        private bool _skirtCounted;
        private readonly IslandSkirt _skirt = new IslandSkirt();

        /// <summary>Triangles of the island skirt drawn now, and the wall time of its last build (ms).</summary>
        public int SkirtTriangles { get; private set; }
        public double SkirtBuildMs { get; private set; }
        /// <summary>The skirt's builder after the last build (tests read its stats).</summary>
        public IslandSkirt Skirt => _skirt;

        /// <summary>True for a kit edge piece the island skirt draws instead (env_cliff_*, env_lip_rim_*; IslandSkirt.On).
        /// The plan keeps them as its record of the rim (tests, captures), the view does not draw them.</summary>
        public static bool SkirtDraws(string piece) =>
            IslandSkirt.On && (piece.StartsWith("env_cliff_", StringComparison.Ordinal) || piece.StartsWith("env_lip_rim_", StringComparison.Ordinal));

        /// <summary>Builds the continuous island skirt from the plan's rim, one renderer per ground chunk it touches.</summary>
        /// <summary>The rock of the island sides: the terrain-edit material (dug and placed blocks), with more grain on its big faces.</summary>
        private Material SkirtMaterial()
        {
            Material blocks = CriticalMass.Runtime.View.TerrainEditMesh.Material();
            WorldFinish.AddGrain(blocks, WorldFinish.BlockGrain);
            WorldFinish.AddFinish(blocks, WorldFinish.RockFinish(false));
            if (!WorldSwitches.On(WorldSwitch.Grain) && !WorldSwitches.On(WorldSwitch.Cliff)) return blocks;
            const string key = "cliff|grain";
            if (_mats.TryGetValue(key, out Material own) && own != null) return own;
            own = new Material(blocks) { name = "Cliff (grain)" };
            WorldFinish.AddGrain(own, WorldFinish.CliffGrain);
            WorldFinish.AddFinish(own, WorldFinish.RockFinish(true));
            _mats[key] = own;
            return own;
        }

        private void BuildSkirt()
        {
            DestroySkirt();
            if (!IslandSkirt.On || Plan == null || _root == null) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            IslandSkirt.Heavy = WorldPolish2.On;
            IslandSkirt.Plain = PlainRock;
            _skirt.Build(Plan);
            _skirtSig = IslandSkirt.Signature(Plan.Rim);
            Material mat = SkirtMaterial();
            ShadowCastingMode cast = RenderTier.Policy(RenderTier.Level).sceneryShadows && !IslandSkirt.Heavy ? ShadowCastingMode.On : ShadowCastingMode.Off;   // nothing lies under the heavy rock to catch its shadow
            foreach (var kv in _skirt.Parts)
            {
                if (kv.Value.T.Count == 0) continue;
                var mesh = new Mesh { name = "Island skirt " + kv.Key };
                IslandSkirt.Upload(kv.Value, mesh);
                mesh.UploadMeshData(true);
                var go = new GameObject("Island skirt " + kv.Key);
                go.transform.SetParent(_root, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = cast;
                _skirtObjects.Add(go);
                SkirtTriangles += kv.Value.Tris;
                Triangles += kv.Value.Tris;
                Renderers++;
            }
            _skirtCounted = true;
            SkirtBuildMs = sw.Elapsed.TotalMilliseconds;
        }

        private void DestroySkirt()
        {
            foreach (GameObject go in _skirtObjects)
            {
                if (go == null) continue;
                MeshFilter mf = go.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
                Destroy(go);
            }
            if (_skirtCounted) { Triangles -= SkirtTriangles; Renderers -= _skirtObjects.Count; }
            _skirtCounted = false;
            _skirtObjects.Clear();
            SkirtTriangles = 0;
            _skirtSig = long.MinValue;
        }

        // ------------------------------------------------------------------------------------------- combining
        private sealed class MeshData
        {
            public Vector3[] V, N;
            public Color32[] C;   // closer: 4 bytes a vertex in the combined groups, not 16 (glTF colours are 0..1)
            public Vector2[] UV;
            public List<Vector3> UV2 = new List<Vector3>(), UV3 = new List<Vector3>();
            public int[][] Subs;
            /// <summary>Mesh-local bounds (sway weights are relative to the piece).</summary>
            public Vector3 Min, Max;
            /// <summary>Grown plants: the mesh-local x and z each point swings round (its clump) and its weight; null = the piece's own pivot and SwayWeight.</summary>
            public Vector3[] Sway;
            /// <summary>World polish 2: the loose part each point belongs to (bridge pieces only, made on first use); null = none.</summary>
            public int[] Part;
            /// <summary>The box round the team cloth (sway kind 8): an emblem sewn on it is inside, the pole and rod are not.</summary>
            public Vector3 ClothMin = Vector3.one * 1e9f, ClothMax = Vector3.one * -1e9f;
        }

        /// <summary>UV5 weight of one mesh-local vertex for a sway kind (0 root .. 1 free tip).</summary>
        private static float SwayWeight(MeshData d, int i, in SwayInfo sw)
        {
            Vector3 v = d.V[i];
            if (sw.Kind == 8) return ClothWeight(d.ClothMin, d.ClothMax, v);
            switch (sw.Kind)
            {
                case 1:
                case 2:
                case 3:
                {
                    float h = Mathf.Clamp01((v.y - d.Min.y) / Mathf.Max(1e-3f, d.Max.y - d.Min.y));
                    return h * h;
                }
                case 4:
                case 6:
                {
                    // Banner / lantern: away from the pole (mesh origin) and down from the top hinge for the lantern.
                    float r = Mathf.Max(1e-3f, Mathf.Max(Mathf.Max(Mathf.Abs(d.Min.x), Mathf.Abs(d.Max.x)), Mathf.Max(Mathf.Abs(d.Min.z), Mathf.Abs(d.Max.z))));
                    float k = Mathf.Clamp01(new Vector2(v.x, v.z).magnitude / r);
                    if (sw.Kind == 6) k = Mathf.Clamp01((d.Max.y - v.y) / Mathf.Max(1e-3f, d.Max.y - d.Min.y));
                    return k * k;
                }
                case 5:
                {
                    if (sw.SpanB <= sw.SpanA) return 1f; // a deck cell not under a span: the local pressure alone shapes the dip
                    float a = Mathf.Clamp01((v.z - d.Min.z) / Mathf.Max(1e-3f, d.Max.z - d.Min.z));
                    if (WorldDresser.FacesLayout) a = 1f - a;   // the tile's own +z now looks back along the deck
                    return Mathf.Sin(Mathf.PI * Mathf.Lerp(sw.SpanA, sw.SpanB, a));
                }
                case 7:
                    return Mathf.Clamp01((v.y - d.Min.y) / Mathf.Max(1e-3f, d.Max.y - d.Min.y));   // no motion: the foam reads the height
                default:
                    return 0f;
            }
        }

        /// <summary>World finish 6: the bevels' corners marked in UV0 (WornEdges); only materials with worn edges read it.</summary>
        private static void MarkWorn(MeshData d)
        {
            if (!WornEdges.Find(d.V, d.Subs, out List<int> from, out List<bool> marked)) return;
            int n = d.V.Length;
            var uv = new Vector2[from.Count];
            for (int i = 0; i < uv.Length; i++) uv[i] = marked[i] ? new Vector2(WornEdges.Mark, 0f) : d.UV.Length > from[i] ? d.UV[from[i]] : Vector2.zero;
            T[] Copy<T>(T[] a) { if (a.Length != n) return a; var b = new T[from.Count]; for (int i = 0; i < b.Length; i++) b[i] = a[from[i]]; return b; }
            d.V = Copy(d.V); d.N = Copy(d.N); d.C = Copy(d.C); d.UV = uv;
            if (d.UV2.Count == n) for (int i = n; i < from.Count; i++) d.UV2.Add(d.UV2[from[i]]);
            if (d.UV3.Count == n) for (int i = n; i < from.Count; i++) d.UV3.Add(d.UV3[from[i]]);
        }

        /// <summary>World polish 2: what it adds, worked out once a world (a dig only leaves out what stood on the dug cell).</summary>
        private List<WorldPlacement> _extras;
        private System.Threading.Tasks.Task<List<WorldPlacement>> _extrasTask;
        /// <summary>What the build is collecting now (LastBuildWorstStage names it).</summary>
        private string _piece;

        private readonly Dictionary<Mesh, Mesh> _roofed = new Dictionary<Mesh, Mesh>();

        /// <summary>A breakable's own model with the detail on its roofs and the marks for worn edges (a copy, made once), or the model itself when it has none.</summary>
        private Mesh Roofed(Mesh src)
        {
            if (src == null || !src.isReadable || !WorldSwitches.On(WorldSwitch.Edges)) return src;
            if (_roofed.TryGetValue(src, out Mesh made)) return made;
            var d = new MeshData { V = src.vertices, N = src.normals, C = src.colors32, UV = src.uv, Subs = new int[src.subMeshCount][] };
            src.GetUVs(2, d.UV2);
            src.GetUVs(3, d.UV3);
            for (int k = 0; k < d.Subs.Length; k++) d.Subs[k] = src.GetTriangles(k);
            int old = d.V.Length;
            bool seated = WorldPolish2.On && WorldPolish2.HasWalk(src.name) && SeatBlocks(d, src.name);
            MarkWorn(d);   // the light edges of the stones beside it
            if (CapDetail.Wanted(src.name)) DetailRoofs(d, WorldPolish2.On && WorldPolish2.TilesRoof(src.name) ? src.name : null);
            if (d.V.Length == old && !seated) return _roofed[src] = src;
            made = new Mesh { name = src.name, indexFormat = d.V.Length > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : src.indexFormat };
            made.SetVertices(d.V);
            made.SetNormals(d.N);
            made.SetColors(d.C);
            if (d.UV.Length == d.V.Length) made.SetUVs(0, d.UV);
            if (d.UV2.Count == d.V.Length) made.SetUVs(2, d.UV2);
            if (d.UV3.Count == d.V.Length) made.SetUVs(3, d.UV3);
            made.subMeshCount = d.Subs.Length;
            for (int k = 0; k < d.Subs.Length; k++) made.SetTriangles(d.Subs[k], k);
            made.RecalculateBounds();
            return _roofed[src] = made;
        }

        private static bool SeatBlocks(MeshData d, string name)
        {
            var all = new List<int>();
            foreach (int[] s in d.Subs) all.AddRange(s);
            int[] tris = all.ToArray();
            bool changed = WorldPolish2.Seat(d.V, d.C, tris) > 0;
            if (WorldPolish2.IsRound(name)) changed |= WorldPolish2.LayRound(d.V, d.N, d.UV3, d.C, tris) > 0;
            return changed;
        }

        /// <summary>Which loose part (a plank, a post) each point of a model belongs to.</summary>
        private static int[] PartsOf(MeshData d)
        {
            var all = new List<int>();
            foreach (int[] s in d.Subs) all.AddRange(s);
            int[] of = ShrineEgg.Islands(d.V, all.ToArray(), out _);
            WorldPolish2.MarkDeck(d.V, of);
            return of;
        }

        private static void DetailRoofs(MeshData d, string tiled = null)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var c = new List<Color32>();
            int old = d.V.Length;
            for (int s = 0; s < d.Subs.Length; s++)
            {
                int from = v.Count;
                if (CapDetail.Add(d.V, d.N, d.C, d.Subs[s], v, n, c, tiled, RenderTier.Level > FramePolicy.LevelLow) == 0) continue;
                var t = new List<int>(d.Subs[s]);
                for (int k = from; k < v.Count; k++) t.Add(old + k);
                d.Subs[s] = t.ToArray();
            }
            if (v.Count == 0) return;
            T[] Join<T>(T[] a, List<T> b) { if (a.Length != old) return a; var j = new T[old + b.Count]; a.CopyTo(j, 0); b.CopyTo(j, old); return j; }
            Vector3[] was = d.V;
            d.N = Join(d.N, n); d.C = Join(d.C, c); d.UV = Join(d.UV, new List<Vector2>(new Vector2[v.Count]));
            if (d.UV2.Count == old) d.UV2.AddRange(new Vector3[v.Count]);
            if (d.UV3.Count == old) d.UV3.AddRange(n);
            d.V = Join(was, v);
        }

        private readonly Dictionary<(Mesh, int, int, int, CrownMesh.Kind), MeshData> _crowns = new Dictionary<(Mesh, int, int, int, CrownMesh.Kind), MeshData>();

        /// <summary>World finish 5: the grown crown of one leaf sub-mesh (made once), or null when it has nothing to grow.</summary>
        private MeshData Crown(Mesh mesh, MeshData d, int sub, int detail, int shape, CrownMesh.Kind kind)
        {
            var key = (mesh, sub, detail, shape, kind);
            if (_crowns.TryGetValue(key, out MeshData k)) return k;
            CrownMesh.Shape s = CrownMesh.Grow(d.V, d.N, d.C, d.UV3.ToArray(), d.Subs[sub], (CrownMesh.Detail)detail, shape, kind);
            if (s != null) k = new MeshData { V = s.V, N = s.N, C = s.C, UV = Array.Empty<Vector2>(), UV3 = new List<Vector3>(s.Line), Subs = new[] { s.T }, Min = d.Min, Max = d.Max, Sway = s.Sway };
            return _crowns[key] = k;
        }

        private readonly Dictionary<(Mesh, int), MeshData> _stones = new Dictionary<(Mesh, int), MeshData>();

        /// <summary>World finish: one sub-mesh of a stone building as plain blocks (kept in _stones), or null when it has no stones. No engine call (any thread).</summary>
        private static MeshData MakeStones(MeshData d, int sub)
        {
            CrownMesh.Shape s = StoneBlocks.Make(d.V, d.N, d.C, d.Subs[sub]);
            return s == null ? null : new MeshData { V = s.V, N = s.N, C = s.C, UV = Array.Empty<Vector2>(), UV3 = new List<Vector3>(s.Line), Subs = new[] { s.T }, Min = d.Min, Max = d.Max, ClothMin = d.ClothMin, ClothMax = d.ClothMax };
        }

        /// <summary>The team cloth of the bases kit, light and dark (vertex colour mask codes 8 and 4).</summary>
        public static bool IsCloth(Color32 c) => c.a >= 240 || (c.a >= 112 && c.a <= 143);

        /// <summary>World finish 7: 0 off the cloth and where it meets its rod .. 1 at its free foot.</summary>
        public static float ClothWeight(Vector3 min, Vector3 max, Vector3 v)
        {
            const float slack = 0.015f;
            if (max.y - min.y < 0.05f || v.x < min.x - slack || v.x > max.x + slack || v.y < min.y - slack || v.y > max.y + slack || v.z < min.z - slack || v.z > max.z + slack) return 0f;
            return Mathf.Clamp01((max.y - v.y) / (max.y - min.y));
        }

        private bool _tilesFine;

        /// <summary>World polish 2: Low has fewer tiles on a roof, so a change to or from it makes the tiled models again.</summary>
        private void RetileRoofs(bool fine)
        {
            if (!WorldPolish2.On || fine == _tilesFine) return;
            _tilesFine = fine;
            foreach (Mesh m in new List<Mesh>(_meshData.Keys))
                if (m != null && CapDetail.Wanted(m.name) && WorldPolish2.TilesRoof(m.name)) _meshData.Remove(m);
        }

        private MeshData Data(Mesh mesh)
        {
            if (mesh == null) return null;
            if (_meshData.TryGetValue(mesh, out MeshData d)) return d;
            if (!mesh.isReadable)
            {
                _meshData[mesh] = null;
                return null;
            }
            d = Read(mesh);
            Finishing(mesh.name)(d);
            _meshData[mesh] = d;
            return d;
        }

        /// <summary>The mesh as it is in the file (engine calls: main thread).</summary>
        private static MeshData Read(Mesh mesh)
        {
            var d = new MeshData { V = mesh.vertices, N = mesh.normals, C = mesh.colors32, UV = mesh.uv, Subs = new int[mesh.subMeshCount][] };
            d.Min = mesh.bounds.min;
            d.Max = mesh.bounds.max;
            mesh.GetUVs(2, d.UV2);
            mesh.GetUVs(3, d.UV3);
            for (int s = 0; s < d.Subs.Length; s++) d.Subs[s] = mesh.GetTriangles(s);
            return d;
        }

        /// <summary>What is done to a mesh with this name before it is drawn. The switches are asked here, on the main thread; what comes back only
        /// reckons on the arrays it is given and may run on any.</summary>
        private Action<MeshData> Finishing(string name)
        {
            bool pad = name.StartsWith(ClearFloor.StartPad, StringComparison.Ordinal), clear = WorldSwitches.On(WorldSwitch.Clear), edges = WorldSwitches.On(WorldSwitch.Edges),
                pool = PoolsPainted && name.StartsWith(GroundMarks.Shrine, StringComparison.Ordinal), water = WaterLight.On, heal = HealSpot.On && pad,
                seat = WorldPolish2.On && WorldPolish2.HasWalk(name), ring = ContestedHill.Shown && name.StartsWith(HitLooks2.HillRing, StringComparison.Ordinal),
                moss = clear && StoneMoss.Wanted(name), roofs = edges && CapDetail.Wanted(name), grown = Demo.WeakWalls.On && GrownStone.Wanted(name);
            string tiled = WorldPolish2.On && WorldPolish2.TilesRoof(name) ? name : null;
            return d =>
            {
                for (int i = 0; i < d.C.Length; i++)
                    if (IsCloth(d.C[i])) { d.ClothMin = Vector3.Min(d.ClothMin, d.V[i]); d.ClothMax = Vector3.Max(d.ClothMax, d.V[i]); }
                if (pool) { DropOldPool(d); if (water) WaterLight.CalmBasin(d.V, d.C); }
                if (heal) HealSpot.Paint(d.V, d.C);
                if (clear && pad) CalmPad(d.C);
                if (seat) SeatBlocks(d, name);
                if (grown) { var all = new List<int>(); foreach (int[] s in d.Subs) all.AddRange(s); GrownStone.Settle(d.V, d.C, all.ToArray()); }
                if (ring) HitLooks2.InTurns(d.V, d.C);
                if (edges) MarkWorn(d);
                if (moss) StoneMoss.Settle(d.V, d.C, d.UV, d.Subs);
                if (roofs) DetailRoofs(d, tiled);
            };
        }

        /// <summary>World finish: half the light of the start pad's glow (the shader scales the team's glow by the painted brightness), so
        /// the brightest ring on the map is the hill's.</summary>
        private static void CalmPad(Color32[] c)
        {
            const float half = 0.73f;   // of the painted value: half of it in light
            for (int i = 0; i < c.Length; i++)
                if (c[i].a >= 176 && c[i].a <= 207) c[i] = new Color32((byte)(c[i].r * half), (byte)(c[i].g * half), (byte)(c[i].b * half), c[i].a);
        }

        private bool NearShrine(in WorldPlacement p)
        {
            Vector3 at = p.Matrix.GetColumn(3);
            double dx = at.x - _map.Shrine.X, dz = -at.z - _map.Shrine.Z;
            return dx * dx + dz * dz < WaterLight.OldLightReach * WaterLight.OldLightReach;
        }

        /// <summary>World finish: the shrine's flat blue disc and its white ring; the pool is painted into the ground there.</summary>
        private static void DropOldPool(MeshData d)
        {
            for (int s = 0; s < d.Subs.Length; s++)
            {
                int[] t = d.Subs[s];
                var keep = new List<int>(t.Length);
                for (int k = 0; k + 2 < t.Length; k += 3)
                    if (!GroundMarks.IsOldPool(d.V[t[k]], d.V[t[k + 1]], d.V[t[k + 2]]) && !(WaterLight.On && WaterLight.BasinUnderside(d.V[t[k]], d.V[t[k + 1]], d.V[t[k + 2]]))) { keep.Add(t[k]); keep.Add(t[k + 1]); keep.Add(t[k + 2]); }
                if (keep.Count < t.Length) d.Subs[s] = keep.ToArray();
            }
        }

        /// <summary>perf-smooth-1: one combined mesh's inputs and outputs. Prepare (main thread) fills the inputs, Compute
        /// (pure arithmetic, any thread) the vertex streams, Finish (main thread) makes the mesh and the GameObject.</summary>
        private sealed class GroupJob
        {
            public string Name;
            public Material Mat;
            public ShadowCastingMode? Casting;
            public bool SwayMat, Sways, WaterLight;
            public (MeshData d, int sub, Matrix4x4 m, Matrix4x4 nm, SwayInfo sw)[] Parts;
            /// <summary>The vertex streams (a set of the view's pool from the start of Compute to the end of Finish).</summary>
            public GroupStreams S;
            /// <summary>A big still group's triangles sorted by place; null for the others.</summary>
            public StoneCells Cells;
            /// <summary>The first point of each part: a part's points lie together.</summary>
            public int[] First;
            /// <summary>The numbers of the pieces in it that may go (FadeOwner); null for none.</summary>
            public HashSet<float> Pieces;
            /// <summary>Something in it is nobody's: stone, ground.</summary>
            public bool Stone;
            public volatile bool Done;
            public Exception Error;
        }

        private static GroupJob PrepareGroup(string name, Material mat, List<(MeshData d, int sub, Matrix4x4 m, SwayInfo sw)> parts,
            ShadowCastingMode? casting)
        {
            var job = new GroupJob
            {
                Name = name, Mat = mat, Casting = casting, WaterLight = WaterLight.On,
                // UV5 only on groups whose material reads it (the sway clones): still groups carry no extra channel.
                SwayMat = mat != null && mat.HasProperty("_SwayOn") && mat.GetFloat("_SwayOn") > 0.5f,
                Parts = new (MeshData, int, Matrix4x4, Matrix4x4, SwayInfo)[parts.Count],
            };
            for (int k = 0; k < parts.Count; k++)
            {
                var (d, sub, m, sw) = parts[k];
                if (sw.Tone.Kind == WorldPolish2.Planks && d.Part == null) d.Part = PartsOf(d);
                job.Parts[k] = (d, sub, m, m.inverse.transpose, sw);   // Matrix4x4.inverse is an engine call: main thread
            }
            return job;
        }

        /// <summary>The vertex streams of a group: plain arithmetic on cached arrays, no engine call (safe off the main thread).</summary>
        private static void ComputeGroup(GroupJob job)
        {
            try
            {
                // Closer (batch 4): sized up front (the lists regrew a dozen times per group: part of the match-start hitch).
                int indices = 0;
                foreach (var part in job.Parts) indices += part.d.Subs[part.sub].Length;
                int verts = indices / 2 + 16;
                GroupStreams s = job.S;
                s.Begin(verts, indices, job.SwayMat);
                List<Vector4> uv5 = job.SwayMat ? s.UV5 : null;
                bool sways = false;
                List<Vector3> v = s.V, n = s.N, uv2 = s.UV2;
                List<Vector4> uv3 = s.UV3;
                List<Color32> c = s.C;
                List<Vector2> uv = s.UV;
                List<int> tri = s.Tri;
                Dictionary<int, int> map = s.Map;
                job.First = new int[job.Parts.Length];
                int nth = 0;
                foreach (var (d, sub, m, nm, sw) in job.Parts)
                {
                    map.Clear();
                    job.First[nth++] = v.Count;
                    job.Stone |= sw.Owner < 1.5f;
                    if (sw.Owner > 1.5f && job.Casting != ShadowCastingMode.ShadowsOnly) (job.Pieces ??= new HashSet<float>()).Add(sw.Owner);
                    foreach (int i in d.Subs[sub])
                    {
                        if (!map.TryGetValue(i, out int j))
                        {
                            j = v.Count;
                            map[i] = j;
                            v.Add(m.MultiplyPoint3x4(d.V[i]));
                            n.Add(d.N.Length > i ? nm.MultiplyVector(d.N[i]).normalized : Vector3.up);
                            Color32 paintC = d.C.Length > i ? d.C[i] : new Color32(255, 255, 255, 255);
                            c.Add(sw.Tone.Kind == 0 ? paintC : WorldPolish2.Shade(sw.Tone, d.Part != null ? d.Part[i] : 0, paintC, n[j].y));
                            uv.Add(d.UV.Length > i ? d.UV[i] : Vector2.zero);
                            uv2.Add(d.UV2.Count > i && d.UV2[i].sqrMagnitude > 0.25f ? nm.MultiplyVector(d.UV2[i]).normalized : Vector3.zero);
                            Vector3 line = d.UV3.Count > i ? nm.MultiplyVector(d.UV3[i]).normalized : n[j];
                            uv3.Add(new Vector4(line.x, line.y, line.z, sw.Owner));
                            if (uv5 != null)
                            {
                                bool own = d.Sway != null && sw.Kind > 0;
                                float wgt = own ? d.Sway[i].z : SwayWeight(d, i, in sw), px = sw.PivotX, pz = sw.PivotZ;
                                if (own)
                                {
                                    Vector3 round = m.MultiplyPoint3x4(new Vector3(d.Sway[i].x, 0f, d.Sway[i].y));
                                    px = round.x;
                                    pz = round.z;
                                }
                                if (sw.Kind == 5 && BridgeGive.On) wgt = BridgeGive.Weight(sw.Span - 1, v[j].x, -v[j].z);   // the very number the feet use
                                if (wgt > 0f) sways = true;
                                uv5.Add(new Vector4(px, pz, wgt, sw.Kind == 5 && job.WaterLight ? 5f + 0.4f * WaterLight.Rope(d.V[i]) : sw.Kind));
                            }
                        }
                        tri.Add(j);
                    }
                }
                job.Sways = sways;
                if (!job.SwayMat && job.Casting != ShadowCastingMode.ShadowsOnly) job.Cells = StoneCells.Sort(v, tri);
            }
            catch (Exception e) { job.Error = e; }
            finally { job.Done = true; }
        }

        /// <summary>Groups computed ahead of the one the main thread is finishing.</summary>
        public const int JobWindow = 16;

        /// <summary>The working lists of this view's group builds (main thread); a new, empty pool once a build is done.</summary>
        private StreamPool _streams = new StreamPool();

        /// <summary>Runs one job's Compute on a worker thread (never the main thread), in lists handed to it here.</summary>
        private void ComputeOnWorker(GroupJob job)
        {
            job.S = _streams.Take();
            System.Threading.Tasks.Task.Run(() => ComputeGroup(job));
        }

        /// <summary>The copies of the kit's meshes go with the view: the next match's view makes its own.</summary>
        private void DropCopies()
        {
            _meshData.Clear();
            _crowns.Clear();
            _stones.Clear();
            _streams = new StreamPool();
        }

        /// <summary>One combined mesh: positions, normals, UV2 (foam extrusion) and UV3 (outline direction) transformed.</summary>
        private GameObject MakeGroup(string name, Material mat, List<(MeshData d, int sub, Matrix4x4 m, SwayInfo sw)> parts,
            ShadowCastingMode? casting = null)
        {
            GroupJob job = PrepareGroup(name, mat, parts, casting);
            job.S = _streams.Take();
            ComputeGroup(job);
            return FinishGroup(job);
        }

        /// <summary>Gives the mesh, whose sub-mesh 0 is already all of its triangles, the leaves of its ranges as sub-meshes of their own (StoneCells).
        /// The only place that sets a sub-mesh beyond the first by hand: at no moment do two of them share an index.</summary>
        public static void LayParts(Mesh mesh, List<int> tri, StoneCells cells)
        {
            const MeshUpdateFlags asIs = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
            List<(int start, int count)> at = cells.Layout();
            mesh.subMeshCount = 2;
            mesh.SetTriangles(tri, 1, false);   // the second copy, as one; the first leaf then shrinks it, the others lie behind that one
            mesh.subMeshCount = cells.Parts;
            for (int i = 0; i < cells.All.Count; i++)
            {
                StoneCells.Range q = cells.All[i];
                if (q.Part > 0) mesh.SetSubMesh(q.Part, new SubMeshDescriptor(at[q.Part].start, at[q.Part].count) { bounds = q.Box, firstVertex = q.FirstVertex, vertexCount = q.Vertices }, asIs);
            }
        }

        /// <summary>Tests: every group as it is made, before its mesh leaves for the graphics card: name, points, triangles, the first point of each part and the
        /// box its own piece stood in (the file's, moved to its place; null for a grown crown, which is not in the file).</summary>
        public static Action<string, List<Vector3>, List<int>, int[], Bounds?[]> GroupForTests;

        private static Bounds?[] PartBoxes(GroupJob job)
        {
            var boxes = new Bounds?[job.Parts.Length];
            for (int k = 0; k < boxes.Length; k++)
            {
                MeshData d = job.Parts[k].d;
                if (d.Sway != null) continue;
                var box = new Bounds(job.Parts[k].m.MultiplyPoint3x4(d.Min), Vector3.zero);
                for (int c = 1; c < 8; c++) box.Encapsulate(job.Parts[k].m.MultiplyPoint3x4(new Vector3((c & 1) == 0 ? d.Min.x : d.Max.x, (c & 2) == 0 ? d.Min.y : d.Max.y, (c & 4) == 0 ? d.Min.z : d.Max.z)));
                boxes[k] = box;
            }
            return boxes;
        }

        /// <summary>The mesh and GameObject of a computed group (main thread).</summary>
        private GameObject FinishGroup(GroupJob job)
        {
            if (job.Error != null) throw new InvalidOperationException("world group " + job.Name + " failed", job.Error);
            string name = job.Name;
            Material mat = job.Mat;
            ShadowCastingMode? casting = job.Casting;
            GroupStreams s = job.S;
            List<Vector3> v = s.V, n = s.N, uv2 = s.UV2;
            List<Vector4> uv3 = s.UV3;
            List<Color32> c = s.C;
            List<Vector2> uv = s.UV;
            List<Vector4> uv5 = job.SwayMat ? s.UV5 : null;
            List<int> tri = s.Tri;
            bool sways = job.Sways;
            GroupForTests?.Invoke(name, v, tri, job.First, PartBoxes(job));
            var mesh = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetColors(c);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(2, uv2);
            mesh.SetUVs(3, uv3);
            if (uv5 != null) mesh.SetUVs(5, uv5);
            mesh.SetTriangles(tri, 0, true);
            if (sways)
            {
                Bounds b = mesh.bounds;
                b.Expand(1.2f); // the sway clamps at 0.6 u: never culled while bent
                mesh.bounds = b;
            }
            if (job.Cells != null) LayParts(mesh, tri, job.Cells);
            mesh.UploadMeshData(true);
            var go = new GameObject(name);
            go.transform.SetParent(_makeParent != null ? _makeParent : _root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            bool casts = CastsShadows(mat) && RenderTier.Policy(RenderTier.Level).sceneryShadows;
            if (job.Cells != null) _ranges[r] = job.Cells;
            if (job.Pieces != null) _pieces[r] = job.Pieces;
            if (job.Pieces != null && !job.Stone) _onlyPieces.Add(r);
            r.shadowCastingMode = casting ?? (casts ? ShadowCastingMode.On : ShadowCastingMode.Off);
            if (mat != _ground && casting != ShadowCastingMode.ShadowsOnly && _sceneryMats.Add(mat) && !Application.isEditor)
                mat.SetShaderPassEnabled("SRPDefaultUnlit", RenderTier.Policy(RenderTier.Level).sceneryOutline);
            Triangles += tri.Count / 3;
            job.S = null;
            _streams.Give(s);   // the mesh has its own copy

            Renderers++;
            return go;
        }
    }
}
