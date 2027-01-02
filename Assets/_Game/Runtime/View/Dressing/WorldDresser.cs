using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using CriticalMass.Sim.Maps;
using UnityEngine;

namespace CriticalMass.Runtime.View.Dressing
{
    /// <summary>Who a placed piece belongs to. Hill (art refresh 2): the hill site, tinted at run time by the team that
    /// holds the hill in the Sim (MatchState.HillState), neutral when nobody does.</summary>
    public enum WorldTeam : byte { None, Azure, Crimson, Neutral, Hill }

    /// <summary>One kit piece in the dressed world: the FBX name, its Unity world matrix and what it is.</summary>
    public struct WorldPlacement
    {
        public string Piece;
        public Matrix4x4 Matrix;
        public string Cat;
        public WorldTeam Team;
        /// <summary>Pivot in sim coordinates (x east, z south) and height.</summary>
        public double SimX, SimZ, Y;
        /// <summary>True for pieces the kit lets stand over a walkable cell (the walkable surface itself: ground, bridge decks).</summary>
        public bool Surface;
        /// <summary>World reactions: a bridge deck tile's start and end along its deck (0..1, piers at 0 and 1), else 0.
        /// WorldView bakes the sag weight sin(pi t) from them.</summary>
        public float SpanA, SpanB;
        /// <summary>A bridge's deck tile: which of WorldPlan.Spans it belongs to, counted from 1 (0 = none).</summary>
        public int Span;
    }

    /// <summary>A unit edge of the island outline (rim) or of a step down inside an island (ledge), sim coordinates.</summary>
    public sealed class WorldEdge
    {
        public double Px, Pz, Qx, Qz, Nx, Nz, H, Low;
        public bool Diag, Bridge, Fill;
        public int Cx, Cz;
    }

    /// <summary>A bases-kit breakable wall piece and the Sim breakable cells it draws.</summary>
    public sealed class WorldBreakable
    {
        /// <summary>"cm_hill_breakable_" or "cm_shrine_breakable_"; the state suffix is intact, cracked or destroyed.</summary>
        public string Family;
        public Matrix4x4 Matrix;
        public WorldTeam Team;
        public List<int> Cells = new List<int>();
        /// <summary>Mesh centroid in sim coordinates (the cells are matched to it).</summary>
        public double CentreX, CentreZ;
    }

    /// <summary>The whole dressed world for one map: every placement plus the data the ground field is baked from.</summary>
    public sealed class WorldPlan
    {
        public int Width, Height;
        public readonly List<WorldPlacement> Placements = new List<WorldPlacement>();
        public readonly List<WorldEdge> Rim = new List<WorldEdge>();
        public readonly List<WorldEdge> Ledge = new List<WorldEdge>();
        public readonly List<double[]> PathSegs = new List<double[]>();
        public readonly List<double[]> PathDiscs = new List<double[]>();
        /// <summary>Biomass / Corruption sites: x, z, radius (the dirt mask and the site crystals).</summary>
        public readonly List<double[]> Sites = new List<double[]>();
        public readonly List<WorldBreakable> Breakables = new List<WorldBreakable>();
        /// <summary>Bases-kit pieces left out because they would stand on walkable cells ("site:piece at x,z").</summary>
        public readonly List<string> DroppedBases = new List<string>();
        /// <summary>Adjustments the dresser made to the bases layouts, for the report.</summary>
        public readonly List<string> Notes = new List<string>();
        /// <summary>Cells the dressed world draws (the grey-box view skips them while their type is unchanged).</summary>
        public bool[] Dressed;
        /// <summary>Cell types when the plan was made.</summary>
        public byte[] CellsAtPlan;
        public int FillCount, LedgeFillCount, WaterfallCount, SpanCount;
        /// <summary>Environment v4 placements added by WorldDresser.Clutter (0 unless the plan was made with extraClutter), and
        /// how many bridge deck tiles it swapped to the damaged tile.</summary>
        public int ClutterCount, DamagedSpans;
        /// <summary>The planked bridges: x0, z0, x1, z1, the heights at both ends, length, where on that line the deck starts and ends (0 to 1), half its width.</summary>
        public List<double[]> Spans = new List<double[]>();
        /// <summary>b15 dead space: signposts at side-route bridge mouths, and the light hooks beside them (sim x, z, ground
        /// y, facing x, z) the lighting layer may light; the dresser places no light there.</summary>
        public int RouteSigns;
        public readonly List<double[]> RouteLights = new List<double[]>();

        /// <summary>Order-sensitive FNV-1a 64 of every placement (piece, team, matrix to 1e-4): the determinism fingerprint.</summary>
        public string Hash()
        {
            ulong h = 14695981039346656037UL;
            var sb = new StringBuilder(96);
            foreach (WorldPlacement p in Placements)
            {
                sb.Clear();
                sb.Append(p.Piece).Append('|').Append((int)p.Team);
                for (int i = 0; i < 12; i++) sb.Append('|').Append(Math.Round(p.Matrix[i], 4).ToString("0.####", CultureInfo.InvariantCulture));
                foreach (char c in sb.ToString())
                {
                    h ^= c;
                    h *= 1099511628211UL;
                }
            }
            return h.ToString("x16");
        }

        /// <summary>The committed plan summary (tools/art/world-tsv): fingerprint and counts.</summary>
        public string Summary()
        {
            var sb = new StringBuilder();
            sb.Append("# World dresser plan for Skybreak Basin (Editor/Dressing/WorldBake.cs; regenerate with -executeMethod CriticalMass.Editor.Dressing.WorldBake.Bake)\n");
            sb.Append("hash\t").Append(Hash()).Append('\n');
            sb.Append("placements\t").Append(Placements.Count).Append('\n');
            sb.Append("rim_edges\t").Append(Rim.Count).Append('\n');
            sb.Append("ledge_edges\t").Append(Ledge.Count).Append('\n');
            sb.Append("fills\t").Append(FillCount).Append('\n');
            sb.Append("ledge_fills\t").Append(LedgeFillCount).Append('\n');
            sb.Append("waterfalls\t").Append(WaterfallCount).Append('\n');
            sb.Append("spans\t").Append(SpanCount).Append('\n');
            sb.Append("breakables\t").Append(Breakables.Count).Append('\n');
            sb.Append("dressed_cells\t").Append(CountTrue(Dressed)).Append('\n');
            foreach (var kv in Counts()) sb.Append("piece\t").Append(kv.Key).Append('\t').Append(kv.Value).Append('\n');
            return sb.ToString();
        }

        static int CountTrue(bool[] a) { int n = 0; foreach (bool b in a) if (b) n++; return n; }

        /// <summary>Placement count per piece, sorted by piece name.</summary>
        public SortedDictionary<string, int> Counts()
        {
            var d = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (WorldPlacement p in Placements) d[p.Piece] = d.TryGetValue(p.Piece, out int n) ? n + 1 : 1;
            return d;
        }
    }

    [Serializable] public sealed class BasesItem { public string piece; public float[] pos; public float yaw; }
    [Serializable] public sealed class BasesSite { public string name; public float[] anchorSim; public float[] anchorWorld; public BasesItem[] items; }
    [Serializable] public sealed class BasesFile
    {
        public BasesSite[] sites;
        public const string ResourcePath = "World/bases_placements";
        public static BasesFile Load()
        {
            var t = Resources.Load<TextAsset>(ResourcePath);
            return t == null ? null : JsonUtility.FromJson<BasesFile>(t.text);
        }
        public BasesSite Site(string name) => sites == null ? null : Array.Find(sites, s => s.name == name);
    }

    /// <summary>
    /// The deterministic world dresser (2026-11-12): a C# port of the environment kit v3 placement rules
    /// (env_art/layout2.py place_map, README "How the Unity side places v2 pieces") run on the Sim's own MapDef, plus the
    /// bases kit layouts (bases_placements.json: both team districts, the hill and the shrine). Pure function of the map
    /// and the layouts: same input, same placements in the same order (WorldPlan.Hash). The map-specific art constants
    /// (road hubs, waterfall anchors, keep-outs, team sides) are the kit's, copied below.
    /// </summary>
    public static class WorldDresser
    {
        const double SQ2 = 1.4142135623730951;
        const double STEP = 0.75;
        const double PATH_W = 1.9;
        const double DECK_HALF = 1.42;
        const double TILE = 2.04;
        const double MirrorX = 112;

        // Islands (sim map data, SkybreakBasinMap.Islands): cx, cz, rx, rz, h, mirrored.
        static readonly double[][] Islands =
        {
            new double[] { 10, 36, 9, 11, 0, 1 }, new double[] { 28, 18, 8, 6, 0, 1 }, new double[] { 28, 56, 8, 6, 0, 1 },
            new double[] { 56, 40, 17, 14, 0.75, 0 }, new double[] { 56, 10, 12, 7, 1.5, 0 }, new double[] { 56, 65, 9, 5, 0, 0 },
        };
        static readonly double[][] WaterfallAnchors =
        {
            new double[] { 41.5, 47.0 }, new double[] { 47.0, 52.5 }, new double[] { 25.0, 23.5 }, new double[] { 30.0, 61.5 },
            new double[] { 14.0, 46.5 }, new double[] { 64.0, 15.0 }, new double[] { 98.0, 46.5 }, new double[] { 86.0, 23.5 },
            new double[] { 60.0, 69.5 }, new double[] { 69.0, 50.0 },
        };
        static readonly string[] Small = { "env_pebbles", "env_grass_tuft", "env_flowers", "env_stump", "env_bush" };
        static readonly string[] Trees = { "env_tree_round_l", "env_tree_round_s", "env_tree_tall_l", "env_tree_tall_s" };

        /// <summary>Deterministic integer hash (layout.py h32; unchecked uint arithmetic).</summary>
        public static uint H32(long cx, long cz, long salt = 0)
        {
            unchecked
            {
                uint x = (uint)((cx * 73856093L) ^ (cz * 19349663L) ^ (salt * 83492791L));
                x ^= x >> 13;
                x *= 0x5BD1E995u;
                x ^= x >> 15;
                return x;
            }
        }

        sealed class G
        {
            public MapDef M;
            public int W, H;
            public byte T(int x, int z) => x >= 0 && z >= 0 && x < W && z < H ? M.Cells[z * W + x] : Cell.Void;
            public bool Land(int x, int z) => Solid(T(x, z));
            public double Hh(int x, int z) => M.Height01[z * W + x];
        }

        /// <summary>Cells that draw island ground (layout.py solid_ground).</summary>
        public static bool Solid(byte t) =>
            t == Cell.Floor || t == Cell.Wall || t == Cell.BreakableIntact || t == Cell.BreakableCracked || t == Cell.BreakableDestroyed || t == Cell.Barricade || t == Cell.LowWall;   // b13-hook

        static double YawOf(double dx, double dz) => Math.Atan2(dz, dx) * 180.0 / Math.PI;

        static int PyRound(double v) => (int)Math.Round(v, MidpointRounding.ToEven);

        static WorldPlacement At(string piece, double x, double y, double z, double yaw, string cat, WorldTeam team = WorldTeam.None, bool surface = false) =>
            new WorldPlacement
            {
                Piece = piece, Cat = cat, Team = team, SimX = x, SimZ = z, Y = y, Surface = surface,
                Matrix = Matrix4x4.TRS(new Vector3((float)x, (float)y, (float)-z), Quaternion.Euler(0f, (float)yaw, 0f), Vector3.one),
            };

        /// <param name="bodyOf">A bases piece's vertices 0.3 to 2 u above its base, own frame (WorldKitCatalog.Body): a piece
        /// with one of them more than 0.4 u inside walkable space is left out (WorldPlan.DroppedBases).</param>
        /// <param name="centroidOf">Vertex centroid of a bases piece in its own frame (WorldKitCatalog.Centroid): the hill and shrine
        /// breakables pivot on the site centre, so their cells are found from where the mesh is. Null: the pivot.</param>
        /// <param name="extraClutter">Environment v4 (art landing, 2026-11-12): also run the kit's layout4 rules (Clutter): about
        /// 525 extra pieces on Skybreak Basin (ground patches, grass and flower clumps, ruts, edge stones, fences, torches,
        /// reeds, trees, bones, signpost, bridge anchors, hanging lanterns, floating chunks) and 12 inner bridge tiles swapped
        /// to the damaged tile. Off by default, so the committed plan (tools/art/world-plan.tsv, WorldBake) is unchanged; the
        /// world view turns it on only where QualityTable.ExtraClutter allows it (High and up: the scene was at 4.36 M
        /// triangles against a budget near 2 M).</param>
        public static WorldPlan Plan(MapDef map, BasesFile bases, Func<string, Vector3> centroidOf = null, Func<string, Vector3[]> bodyOf = null,
            bool extraClutter = false)
        {
            // The layout's rules below think in the kit's own frame; the model files arrive half a turn round from it (FacesLayout).
            Func<string, Vector3> rawCentroid = centroidOf;
            Func<string, Vector3[]> rawBody = bodyOf;
            if (FacesLayout && rawCentroid != null) centroidOf = p => TurnsBack(p) ? HalfTurn(rawCentroid(p)) : rawCentroid(p);
            if (FacesLayout && rawBody != null) bodyOf = p => TurnsBack(p) ? HalfTurn(rawBody(p)) : rawBody(p);
            var g = new G { M = map, W = map.Width, H = map.Height };
            var plan = new WorldPlan { Width = g.W, Height = g.H, Dressed = new bool[g.W * g.H], CellsAtPlan = (byte[])map.Cells.Clone() };
            List<int[]> fl = Fills(g);
            List<int[]> lfl = LedgeFills(g);
            var flH = new Dictionary<long, double>();
            foreach (int[] f in fl) flH[Key(f[0], f[1])] = g.Hh(f[0] + f[2], f[1]);
            var lflH = new Dictionary<long, double>();
            foreach (int[] f in lfl) lflH[Key(f[0], f[1])] = g.Hh(f[0] + f[2], f[1]);
            Boundary(g, fl, lfl, plan.Rim, plan.Ledge);
            plan.FillCount = fl.Count;
            plan.LedgeFillCount = lfl.Count;
            MapPaths(map, plan);
            List<double[]> spans = Spans(g);
            plan.SpanCount = spans.Count;
            plan.Spans = spans;

            // 1. Ground cells, bridge cells not under a deck.
            for (int cz = 0; cz < g.H; cz++)
            for (int cx = 0; cx < g.W; cx++)
            {
                byte t = g.T(cx, cz);
                if (g.Land(cx, cz))
                {
                    plan.Placements.Add(At("env_ground_cell", cx + 0.5, g.Hh(cx, cz), cz + 0.5, 0, "ground", surface: true));
                    if (t == Cell.Floor || t == Cell.BreakableDestroyed) plan.Dressed[cz * g.W + cx] = true;
                }
                else if (t == Cell.Bridge)
                {
                    plan.Dressed[cz * g.W + cx] = true;
                    if (!CellUnderSpan(cx, cz, spans))
                        plan.Placements.Add(At("env_bridge_cell", cx + 0.5, g.Hh(cx, cz) - 0.06, cz + 0.5, 0, "bridge", surface: true));
                }
            }
            // 2. Rim and ledge fill triangles.
            foreach (int[] f in fl)
                plan.Placements.Add(At("env_ground_fill_tri", f[0] + 0.5, flH[Key(f[0], f[1])], f[1] + 0.5, YawOf(f[2], f[3]) - 45.0, "ground", surface: true));
            foreach (int[] f in lfl)
                plan.Placements.Add(At("env_ground_fill_tri", f[0] + 0.5, lflH[Key(f[0], f[1])], f[1] + 0.5, YawOf(f[2], f[3]) - 45.0, "ground", surface: true));
            // 3-4. Lips, ledge bands and shadows, cliff skirts, corners.
            EdgePieces(plan.Rim, plan.Ledge, plan.Placements);
            // 5. Waterfalls.
            var wfCells = new HashSet<long>();
            Waterfalls(g, plan.Rim, plan.Placements, wfCells);
            plan.WaterfallCount = wfCells.Count;
            // 6. Bridges.
            BridgeTiles(g, spans, plan.Placements);
            // 7. Decor.
            var skip = new HashSet<long>();
            foreach (int[] f in lfl) skip.Add(Key(f[0], f[1]));
            int decorFrom = plan.Placements.Count;
            Decor(g, map, plan, fl, flH, wfCells, skip);
            Calm(map, plan.Placements, decorFrom);   // b15 W07
            // 8. Knock-down decorations (CM-31): the environment kit's ruin column for a pillar.
            Decorations(g, map, plan.Placements);
            // Sky rocks, cloud puffs and the cloud floor under the arena (layout.py place, v1 kept).
            Sky(plan.Placements);
            RouteMarks(g, plan, spans);   // b15 dead space (WORLD-AUDIT #9): side routes signposted at their bridge mouths
            // Bases kit: districts, hill, shrine; their breakables; the Sim wall cells they cover.
            if (bases != null) Bases(g, map, bases, plan, centroidOf, bodyOf);
            if (extraClutter) Clutter(g, map, plan, fl, flH, spans);
            if (FacesLayout) TurnModels(plan);
            if (KeepsFloorClear) ClearFloor.Apply(plan, map, FacesLayout);
            return plan;
        }

        // ------------------------------------------------------------------------------------------- which way the models face
        /// <summary>
        /// World finish, step 1. The kit files import with Bake Axis Conversion, which lays Blender's (x, y, z) down as Unity's
        /// (x, z, y). The layout rules (this file and bases_placements.json) were written for a kit that arrives as (-x, z, -y):
        /// every model stood half a turn about its own pivot from where the layout meant it. Measured on this map: 0 of 134
        /// corner triangles filled the corner they were cut for (134 of 134 turned), 39 % of the bases' wall points stood on
        /// walkable floor (0 % turned), the shrine's walls only met their Sim cells with the whole site turned round. Plan works
        /// in the layout's frame and turns each finished matrix once, so whoever draws "Matrix x model" is right. The importer
        /// stays as it is. Off (-worldOff turn): the world as it was.
        /// </summary>
        public static bool FacesLayout = true;

        /// <summary>World finish: tall pieces make room for the fighters behind them (ClearFloor). Off only for a before picture.</summary>
        public static bool KeepsFloorClear = true;

        /// <summary>The hill's floor is a disc: only the crown on it has a right way up, so it is turned to the camera (FaceCrown), not
        /// half round like the rest.</summary>
        public const string CrownPiece = "cm_hill_dais";
        /// <summary>The spike and ring that hung over the hill and the egg are left out: from the match camera they read as a grey pyramid
        /// in the way of the fighters. The hill is told by its crown, its coloured ring and the HILL sign, the egg by itself and its sign.</summary>
        public const string FloatingMarker = "cm_marker_diamond";
        public static bool TurnsBack(string piece) => piece != CrownPiece;

        /// <summary>The match camera's Unity yaw unless a setting says otherwise (CameraHeading: the creator's angle, 360 - 135).</summary>
        public const double MatchCameraYaw = 225;

        /// <summary>Turns the hill's crown upright for a camera that looks along unityYaw. Its points lie toward +z in the model, so the
        /// camera's own yaw stands it up. Before, it lay 135 degrees round from the default match camera. Nothing when FacesLayout is off.</summary>
        public static void FaceCrown(WorldPlan plan, double unityYaw)
        {
            if (!FacesLayout) return;
            float s = (float)Math.Sin(unityYaw * Math.PI / 180), c = (float)Math.Cos(unityYaw * Math.PI / 180);
            for (int i = 0; i < plan.Placements.Count; i++)
            {
                WorldPlacement p = plan.Placements[i];
                if (p.Piece != CrownPiece) continue;
                Matrix4x4 m = Matrix4x4.identity;
                m.m00 = c; m.m02 = s; m.m20 = -s; m.m22 = c;
                m.m03 = p.Matrix.m03; m.m13 = p.Matrix.m13; m.m23 = p.Matrix.m23;
                p.Matrix = m;
                plan.Placements[i] = p;
            }
        }

        /// <summary>Half a turn about the pivot (exact: no rounding from a quaternion).</summary>
        public static Vector3 HalfTurn(Vector3 v) => new Vector3(-v.x, v.y, -v.z);

        static Vector3[] HalfTurn(Vector3[] body)
        {
            if (body == null) return null;
            var o = new Vector3[body.Length];
            for (int i = 0; i < o.Length; i++) o[i] = HalfTurn(body[i]);
            return o;
        }

        /// <summary>m x half a turn about the model's own up axis.</summary>
        public static Matrix4x4 HalfTurn(Matrix4x4 m)
        {
            Vector4 x = m.GetColumn(0), z = m.GetColumn(2);
            m.SetColumn(0, new Vector4(-x.x, -x.y, -x.z, -x.w));
            m.SetColumn(2, new Vector4(-z.x, -z.y, -z.z, -z.w));
            return m;
        }

        static void TurnModels(WorldPlan plan)
        {
            for (int i = 0; i < plan.Placements.Count; i++)
            {
                WorldPlacement p = plan.Placements[i];
                if (!TurnsBack(p.Piece)) continue;
                p.Matrix = HalfTurn(p.Matrix);
                plan.Placements[i] = p;
            }
            foreach (WorldBreakable b in plan.Breakables) b.Matrix = HalfTurn(b.Matrix);
            FaceCrown(plan, MatchCameraYaw);
        }

        // ------------------------------------------------------------------------------------------- environment v4 clutter
        const double PAD_R = 3.0;   // env_art/layout.py PAD_R (layout4.PAD_RING)
        static readonly HashSet<string> OccupyingCats = new HashSet<string> { "tree", "rock_big", "crystal", "small", "water", "struct", "deco" };
        static readonly string[] V4Trees = { "env_tree_oak", "env_tree_pine", "env_tree_gnarl" };
        static readonly string[] V4Bones = { "env_kaiju_skull", "env_bone_ribs", "env_kaiju_statue" };

        static double J4(int cx, int cz, long salt, double amp) => ((H32(cx, cz, salt) % 1000) / 1000.0 - 0.5) * 2 * amp;

        static double YawDir(double ux, double uz) => Math.Atan2(uz, ux) * 180.0 / Math.PI;

        static void Grad(WorldPlan plan, double x, double z, out double gx, out double gz)
        {
            const double e = 0.25;
            gx = PathDist(plan, x + e, z) - PathDist(plan, x - e, z);
            gz = PathDist(plan, x, z + e) - PathDist(plan, x, z - e);
            double ln = Math.Sqrt(gx * gx + gz * gz);
            if (ln == 0) ln = 1.0;
            gx /= ln;
            gz /= ln;
        }

        /// <summary>
        /// Environment kit v4 placement rules: a C# port of env_art/layout4.py dress() at art/environment-blender 47e37ac (the
        /// rows of environment-v4/proposed-world-plan-rows.tsv), on this dresser's own plan. Deterministic hashes per cell or
        /// edge; pieces over the 0.3 u step-over height only ever stand on void cells (fill triangles, or past a rim lip), so
        /// nothing new blocks a walkable cell. Appends to plan.Placements and swaps inner span tiles to the damaged tile
        /// (same box and pivot, so the deck sag and the walkable surface are unchanged).
        /// </summary>
        static void Clutter(G g, MapDef map, WorldPlan plan, List<int[]> fl, Dictionary<long, double> flH, List<double[]> spans)
        {
            List<WorldPlacement> pl = plan.Placements;
            int before = pl.Count;
            var occ = new HashSet<long>();
            var trees = new List<double[]>();
            var wfs = new List<double[]>();
            foreach (WorldPlacement p in pl)
            {
                if (p.Piece == "env_waterfall") wfs.Add(new[] { p.SimX, p.SimZ });
                if (p.Cat == null || !OccupyingCats.Contains(p.Cat)) continue;
                occ.Add(Key((int)Math.Floor(p.SimX), (int)Math.Floor(p.SimZ)));
                if (p.Cat == "tree") trees.Add(new[] { p.SimX, p.SimZ });
            }
            var pads = new List<double[]>();
            if (map.Pads != null) foreach (PadDef pd in map.Pads) pads.Add(new[] { pd.X, pd.Z });
            var o = new List<WorldPlacement>();
            Func<int, int, bool> voidN = (cx, cz) => !g.Land(cx + 1, cz) || !g.Land(cx - 1, cz) || !g.Land(cx, cz + 1) || !g.Land(cx, cz - 1);
            Func<double, double, double> padDist = (x, z) =>
            {
                double d = 99;
                foreach (double[] a in pads) d = Math.Min(d, Math.Sqrt((x - a[0]) * (x - a[0]) + (z - a[1]) * (z - a[1])));
                return d;
            };

            // Land cells.
            for (int cz = 0; cz < g.H; cz++)
            for (int cx = 0; cx < g.W; cx++)
            {
                if (!g.Land(cx, cz)) continue;
                double xc = cx + 0.5, zc = cz + 0.5;
                if (Keep(map, xc, zc)) continue;
                double h = g.Hh(cx, cz);
                double x = xc + J4(cx, cz, 301, 0.3), z = zc + J4(cx, cz, 302, 0.3);
                double yaw = H32(cx, cz, 303) % 360;
                double pd = PathDist(plan, xc, zc);
                double dpad = padDist(xc, zc);
                bool taken = occ.Contains(Key(cx, cz));
                if (pd < PATH_W - 0.2)
                {
                    if (H32(cx, cz, 202) % 1000 < 4) o.Add(At("env_puddle", x, h, z, yaw, "ground_decal"));
                    continue;
                }
                if (pd < PATH_W + 1.2)
                {
                    uint r = H32(cx, cz, 204) % 1000;
                    Grad(plan, xc, zc, out double gx, out double gz);
                    double tyaw = YawDir(-gz, gx);
                    if (r < 70) o.Add(At("env_path_ruts", xc, h, zc, Math.Atan2(-gz, -gx) * 180.0 / Math.PI, "ground_decal"));
                    else if (r < 150 && !taken)
                    {
                        double sh = pd - (PATH_W + 0.1);
                        o.Add(At("env_edge_stones", xc - gx * sh + gz * 0.6, h, zc - gz * sh - gx * 0.6, tyaw, "small"));
                    }
                    else if (r < 190) o.Add(At("env_dirt_patch", x, h, z, yaw, "ground_decal"));
                    continue;
                }
                if (PAD_R + 1.5 < dpad && dpad < PAD_R + 6.0)
                {
                    uint r = H32(cx, cz, 231) % 100;
                    if (r < 4 && !taken) { o.Add(At("env_campfire", xc, h, zc, yaw, "small")); occ.Add(Key(cx, cz)); }
                    else if (r < 10 && !taken) { o.Add(At("env_camp_sacks", xc, h, zc, yaw, "small")); occ.Add(Key(cx, cz)); }
                    else if (r < 14) o.Add(At("env_ruin_rubble", x, h, z, yaw, "small"));
                    continue;
                }
                uint q = H32(cx, cz, 201) % 1000;
                bool nearTree = false;
                foreach (double[] t in trees) if (Math.Abs(t[0] - xc) < 2.5 && Math.Abs(t[1] - zc) < 2.5) { nearTree = true; break; }
                if (q < 55) o.Add(At("env_ground_patch_light", x, h, z, yaw, "ground_decal"));
                else if (q < 110) o.Add(At("env_ground_patch_dark", x, h, z, yaw, "ground_decal"));
                else if (q < 130) o.Add(At("env_moss_patch", x, h, z, yaw, "ground_decal"));
                else if (q < 135) o.Add(At("env_puddle", x, h, z, yaw, "ground_decal"));
                else if (taken) continue;
                else if (q < 235) o.Add(At("env_grass_clump", x, h, z, yaw, "small"));
                else if (q < 257) o.Add(At("env_flower_clump_a", x, h, z, yaw, "small"));
                else if (q < 280) o.Add(At("env_flower_clump_b", x, h, z, yaw, "small"));
                else if (q < 295) o.Add(At("env_moss_rocks", x, h, z, yaw, "small"));
                else if (q < 305 || (nearTree && q < 365)) o.Add(At("env_mushrooms", x, h, z, yaw, "small"));
                else if (q < 371) o.Add(At("env_ruin_rubble", x, h, z, yaw, "small"));
                else if (voidN(cx, cz) && H32(cx, cz, 203) % 100 < 10) o.Add(At("env_grass_clump", x, h, z, yaw, "small"));
            }

            var placed = new Dictionary<string, List<double[]>>
            {
                { "env_signpost", new List<double[]>() }, { "env_kaiju_skull", new List<double[]>() },
                { "env_bone_ribs", new List<double[]>() }, { "env_kaiju_statue", new List<double[]>() },
            };
            var spacing = new Dictionary<string, double> { { "env_signpost", 12.0 }, { "env_kaiju_skull", 20.0 }, { "env_bone_ribs", 10.0 }, { "env_kaiju_statue", 25.0 } };
            Func<string, double, double, bool> far = (nm, x, z) =>
            {
                foreach (double[] a in placed[nm]) if (Math.Sqrt((x - a[0]) * (x - a[0]) + (z - a[1]) * (z - a[1])) < spacing[nm]) return false;
                return true;
            };

            // Rim edges (axis-aligned, not bridge ends).
            foreach (WorldEdge e in plan.Rim)
            {
                if (e.Bridge || e.Diag) continue;
                double mx = (e.Px + e.Qx) / 2, mz = (e.Pz + e.Qz) / 2, nx = e.Nx, nz = e.Nz, h = e.H;
                if (Keep(map, mx - nx * 0.5, mz - nz * 0.5)) continue;
                int cx = e.Cx, cz = e.Cz;
                double eyaw = YawDir(e.Qx - e.Px, e.Qz - e.Pz);
                double pd = PathDist(plan, mx - nx * 0.5, mz - nz * 0.5);
                double wfd = 99;
                foreach (double[] w in wfs) wfd = Math.Min(wfd, Math.Sqrt((w[0] - mx) * (w[0] - mx) + (w[1] - mz) * (w[1] - mz)));
                if (wfd < 0.3) continue;
                if (wfd < 2.6 && H32(cx, cz, 215) % 100 < 70)
                {
                    o.Add(At("env_reeds", mx + nx * 0.15, h - 0.06, mz + nz * 0.15, eyaw, "small_tall"));
                    continue;
                }
                if (pd < PATH_W + 2.5 && H32(cx, cz, 211) % 100 < 7) o.Add(At("env_torch", mx + nx * 0.18, h - 0.1, mz + nz * 0.18, eyaw, "light"));
                // b15 (W07/W12): the fence stands on the rim lip (its pivot LipSeat u out over the edge), not on the walkable rim cell.
                // (5 cm along the edge from its start corner, so the pivot is never on the corner a land cell shares.)
                else if (pd < PATH_W + 3.0 && H32(cx / 3, cz / 3, 212) % 100 < 22)
                    o.Add(At("env_fence", e.Px + (e.Qx - e.Px) * 0.05 + nx * LipSeat, h - 0.01, e.Pz + (e.Qz - e.Pz) * 0.05 + nz * LipSeat, eyaw, "dress_tall"));
                else if (H32(cx, cz, 213) % 100 < 4) o.Add(At("env_bush_berry", mx + nx * 0.12, h - 0.04, mz + nz * 0.12, eyaw, "small_tall"));
                else if (pd > PATH_W + 3.0 && H32(cx, cz, 219) % 100 < 6)
                {
                    string nm = V4Bones[H32(cx, cz, 224) % 3];
                    double lx = mx + nx * 0.35, lz = mz + nz * 0.35;
                    // GORE (2026-11-14): skull and ribs are Full only; the hash stream and every other placement stay the same.
                    if ((nm == "env_kaiju_statue" || global::CriticalMass.Runtime.View.Effects.GoreGate.Allows(global::CriticalMass.Runtime.View.Effects.GorePiece.WorldBoneProp)) && far(nm, lx, lz))
                    {
                        placed[nm].Add(new[] { lx, lz });
                        o.Add(At(nm, lx, h - 0.12, lz, nm == "env_kaiju_statue" ? YawDir(nz, -nx) : H32(cx, cz, 225) % 360, "landmark"));
                    }
                }
                else if (pd > PATH_W + 1.5 && !occ.Contains(Key(cx, cz)) && H32(cx, cz, 220) % 100 < 7)
                {
                    // b15: an edge tree's trunk sits over the rim band (Decor's big-prop rule), not 0.3 u inside on the walkable cell.
                    o.Add(At(V4Trees[H32(cx, cz, 223) % 3], mx + nx * 0.3, h, mz + nz * 0.3, H32(cx, cz, 226) % 360, "tree"));
                    occ.Add(Key(cx, cz));
                }
                if (nx + nz > 0.1)
                {
                    uint r = H32(cx, cz, 214) % 100;
                    if (r < 6)
                    {
                        double d = 1.8 + (H32(cx, cz, 216) % 100) / 100.0 * 1.4;
                        double dy = 2.5 + (H32(cx, cz, 217) % 100) / 100.0 * 2.5;
                        o.Add(At(r < 2 ? "env_float_chunk_m" : "env_float_chunk_s", mx + nx * d, h - dy, mz + nz * d, H32(cx, cz, 218) % 360, "sky"));
                    }
                }
            }

            // Fill triangles (void cells beside the rim).
            foreach (int[] f in fl)
            {
                int cx = f[0], cz = f[1];
                double xc = cx + 0.5, zc = cz + 0.5;
                if (Keep(map, xc, zc) || occ.Contains(Key(cx, cz))) continue;
                double h = flH[Key(cx, cz)];
                double x = xc + f[2] * 0.12, z = zc + f[3] * 0.12;
                double yaw = H32(cx, cz, 222) % 360;
                double pd = PathDist(plan, xc, zc);
                double dpad = padDist(xc, zc);
                uint r = H32(cx, cz, 221) % 100;
                if (pd < PATH_W + 3.0)
                {
                    if (r < 10) o.Add(At("env_lantern_post", x, h, z, yaw, "light"));
                    else if (r < 16 && far("env_signpost", x, z))
                    {
                        placed["env_signpost"].Add(new[] { x, z });
                        o.Add(At("env_signpost", x, h, z, 0.0, "dress_tall"));
                        double[] tb = new[] { 56.0, 40.0 };
                        double best = double.PositiveInfinity;
                        foreach (double[] a in pads)
                        {
                            double d = Math.Sqrt((a[0] - x) * (a[0] - x) + (a[1] - z) * (a[1] - z));
                            if (d < best) { best = d; tb = a; }
                        }
                        o.Add(At("env_sign_board_hill", x, h + 1.25, z, YawDir(56.0 - x, 40.0 - z), "dress_tall"));
                        o.Add(At("env_sign_board_shrine", x, h + 1.02, z, YawDir(56.0 - x, 8.0 - z), "dress_tall"));
                        o.Add(At("env_sign_board_base", x, h + 0.79, z, YawDir(tb[0] - x, tb[1] - z), "dress_tall"));
                    }
                    else if (r < 24) o.Add(At("env_banner_worship", x, h, z, yaw, "dress_tall"));
                    else if (r < 28) o.Add(At("env_ruin_altar", x, h, z, yaw, "dress_tall"));
                    else if (r < 34 && dpad < 16) o.Add(At("env_woodpile", x, h, z, yaw, "dress_tall"));
                }
                else
                {
                    if (r < 14) o.Add(At(V4Trees[H32(cx, cz, 223) % 3], x, h, z, yaw, "tree"));
                    else if (r < 20) o.Add(At("env_bush_berry", x, h, z, yaw, "small_tall"));
                    else if (r < 24 && far("env_kaiju_skull", x, z)) { if (global::CriticalMass.Runtime.View.Effects.GoreGate.Allows(global::CriticalMass.Runtime.View.Effects.GorePiece.WorldBoneProp)) { placed["env_kaiju_skull"].Add(new[] { x, z }); o.Add(At("env_kaiju_skull", x, h, z, yaw, "landmark")); } }
                    else if (r < 29 && far("env_bone_ribs", x, z)) { if (global::CriticalMass.Runtime.View.Effects.GoreGate.Allows(global::CriticalMass.Runtime.View.Effects.GorePiece.WorldBoneProp)) { placed["env_bone_ribs"].Add(new[] { x, z }); o.Add(At("env_bone_ribs", x, h, z, yaw, "dress_tall")); } }
                    else if (r < 31 && far("env_kaiju_statue", x, z))
                    {
                        placed["env_kaiju_statue"].Add(new[] { x, z });
                        Grad(plan, xc, zc, out double gx, out double gz);
                        o.Add(At("env_kaiju_statue", x, h, z, Math.Atan2(gx, -gz) * 180.0 / Math.PI, "landmark"));
                    }
                    else if (r < 36) o.Add(At("env_woodpile", x, h, z, yaw, "dress_tall"));
                }
                occ.Add(Key(cx, cz));
            }

            // Bridges: an anchor at both deck ends of every span (a deck tile's frame, one tile long, scaled w across).
            foreach (double[] sp in spans)
            {
                double w = Math.Round(sp[9] / 1.5, 4);
                double x0 = sp[0], z0 = sp[1], x1 = sp[2], z1 = sp[3], ha = sp[4], hb = sp[5], L = sp[6], ta = sp[7], tb = sp[8];
                Func<double, double[]> pt = t => new[] { x0 + (x1 - x0) * t, ha + (hb - ha) * t, z0 + (z1 - z0) * t };
                double dt = TILE / L;
                WorldPlacement a0 = SpanTile(pt(ta), pt(ta + dt), w), a1 = SpanTile(pt(tb), pt(tb - dt), w);
                a0.Piece = a1.Piece = "env_bridge_anchor";
                o.Add(a0);
                o.Add(a1);
            }
            // Deck tiles: a hanging lantern on every third (no damaged tiles since 2026-11-13, see below).
            for (int i = 0; i < before; i++)
            {
                WorldPlacement t = pl[i];
                if (t.Piece != "env_bridge_span" || t.SpanB <= t.SpanA) continue;
                int n = Mathf.Max(1, Mathf.RoundToInt(1f / (t.SpanB - t.SpanA)));
                int k = Mathf.RoundToInt(t.SpanA * n);
                // 2026-11-13 ("the bridges have random holes"): no deck tile is swapped for env_bridge_span_damaged any more.
                // That tile has a missing and a snapped plank, so 14 % of the inner tiles of every span showed a hole the
                // player walks straight over: decoration that reads as a broken, unwalkable deck. An intact deck now looks
                // intact (the damaged piece stays in the kit, unused). DamagedSpans stays 0.
                // b15 (WORLD-AUDIT #22 / W07): the hanging lanterns hung from nothing 0.3 u over the deck (26 floating, all on
                // walkable bridge cells). Bridges are lit at their mouths instead (WorldPlan.RouteLights, the lighting hook).
                if (HangLanterns && k % 3 == 1)
                {
                    Vector3 X = t.Matrix.GetColumn(0), F = (Vector3)t.Matrix.GetColumn(2) * (float)TILE;
                    double w = X.magnitude;
                    double fx = F.x, fz = -F.z, ln = Math.Sqrt(fx * fx + fz * fz);
                    if (ln == 0) ln = 1.0;
                    fx /= ln;
                    fz /= ln;
                    o.Add(At("env_lantern_hang", t.SimX - fz * 1.31 * w + fx * 0.02, t.Y + 0.69, t.SimZ + fx * 1.31 * w + fz * 0.02, YawDir(fx, fz), "light"));
                }
            }
            Calm(map, o, 0);   // b15 W07
            LiftDecals(o);     // b15 #23
            pl.AddRange(o);
            plan.ClutterCount = o.Count;
        }

        static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        // ------------------------------------------------------------------------------------------- outline
        static List<int[]> Fills(G g)
        {
            var o = new List<int[]>();
            for (int cz = 0; cz < g.H; cz++)
            for (int cx = 0; cx < g.W; cx++)
            {
                if (g.T(cx, cz) != Cell.Void) continue;
                int n = 0, bdx = 0, bdz = 0;
                for (int dx = -1; dx <= 1; dx += 2)
                for (int dz = -1; dz <= 1; dz += 2)
                {
                    if (!(g.Land(cx + dx, cz) && g.Land(cx, cz + dz) && g.Land(cx + dx, cz + dz))) continue;
                    double h = g.Hh(cx + dx, cz);
                    if (Math.Abs(g.Hh(cx, cz + dz) - h) < 1e-6 && Math.Abs(g.Hh(cx + dx, cz + dz) - h) < 1e-6) { n++; bdx = dx; bdz = dz; }
                }
                if (n == 1) o.Add(new[] { cx, cz, bdx, bdz });
            }
            return o;
        }

        static List<int[]> LedgeFills(G g)
        {
            var o = new List<int[]>();
            for (int cz = 0; cz < g.H; cz++)
            for (int cx = 0; cx < g.W; cx++)
            {
                if (!MapGrid.IsWalkableType(g.T(cx, cz)) || !g.Land(cx, cz)) continue;
                double hl = g.Hh(cx, cz);
                int n = 0, bdx = 0, bdz = 0;
                for (int dx = -1; dx <= 1; dx += 2)
                for (int dz = -1; dz <= 1; dz += 2)
                {
                    if (!(g.Land(cx + dx, cz) && g.Land(cx, cz + dz) && g.Land(cx + dx, cz + dz))) continue;
                    double hh = g.Hh(cx + dx, cz);
                    if (hh - hl > 0.3 && Math.Abs(g.Hh(cx, cz + dz) - hh) < 1e-6 && Math.Abs(g.Hh(cx + dx, cz + dz) - hh) < 1e-6) { n++; bdx = dx; bdz = dz; }
                }
                if (n == 1) o.Add(new[] { cx, cz, bdx, bdz });
            }
            return o;
        }

        /// <summary>The fill triangle's corner C and the two other points P, Q (layout2.fill_tri).</summary>
        static void FillTri(int[] f, out double[] c, out double[] p, out double[] q)
        {
            int Cx = f[0] + (f[2] > 0 ? 1 : 0), Cz = f[1] + (f[3] > 0 ? 1 : 0);
            c = new double[] { Cx, Cz };
            p = new double[] { Cx, Cz - f[3] };
            q = new double[] { Cx - f[2], Cz };
        }

        static WorldEdge Oriented(double px, double pz, double qx, double qz, double nx, double nz)
        {
            double dx = nz, dz = -nx;
            if ((qx - px) * dx + (qz - pz) * dz < 0) { (px, qx) = (qx, px); (pz, qz) = (qz, pz); }
            return new WorldEdge { Px = px, Pz = pz, Qx = qx, Qz = qz, Nx = nx, Nz = nz };
        }

        /// <summary>The edge of the land alone (WorldPlan.Rim), without the rest of the plan. Pure.</summary>
        public static List<WorldEdge> RimOf(MapDef map)
        {
            var g = new G { M = map, W = map.Width, H = map.Height };
            var rim = new List<WorldEdge>();
            Boundary(g, Fills(g), LedgeFills(g), rim, new List<WorldEdge>());
            return rim;
        }

        static void Boundary(G g, List<int[]> fl, List<int[]> lfl, List<WorldEdge> rim, List<WorldEdge> ledge)
        {
            var fillAt = new Dictionary<long, int[]>();
            foreach (int[] f in fl) fillAt[Key(f[0], f[1])] = f;
            var lfillAt = new Dictionary<long, int[]>();
            foreach (int[] f in lfl) lfillAt[Key(f[0], f[1])] = f;
            int[][] sides = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, 1 }, new[] { 0, -1 } };
            for (int cz = 0; cz < g.H; cz++)
            for (int cx = 0; cx < g.W; cx++)
            {
                if (!g.Land(cx, cz)) continue;
                double h = g.Hh(cx, cz);
                foreach (int[] s in sides)
                {
                    int sx = s[0], sz = s[1], nx = cx + sx, nz = cz + sz;
                    double px, pz, qx, qz;
                    if (sx == 1) { px = cx + 1; pz = cz; qx = cx + 1; qz = cz + 1; }
                    else if (sx == -1) { px = cx; pz = cz; qx = cx; qz = cz + 1; }
                    else if (sz == 1) { px = cx; pz = cz + 1; qx = cx + 1; qz = cz + 1; }
                    else { px = cx; pz = cz; qx = cx + 1; qz = cz; }
                    if (g.Land(nx, nz))
                    {
                        double dh = h - g.Hh(nx, nz);
                        if (dh > 0.3 && lfillAt.TryGetValue(Key(nx, nz), out int[] lf) && ((nx + lf[2] == cx && nz == cz) || (nx == cx && nz + lf[3] == cz))) continue;
                        if (dh > 0.3)
                        {
                            WorldEdge e = Oriented(px, pz, qx, qz, sx, sz);
                            e.H = h; e.Low = g.Hh(nx, nz); e.Cx = cx; e.Cz = cz;
                            ledge.Add(e);
                        }
                        continue;
                    }
                    if (fillAt.TryGetValue(Key(nx, nz), out int[] f) && ((nx + f[2] == cx && nz == cz) || (nx == cx && nz + f[3] == cz))) continue;
                    WorldEdge r = Oriented(px, pz, qx, qz, sx, sz);
                    r.H = h; r.Cx = cx; r.Cz = cz; r.Bridge = g.T(nx, nz) == Cell.Bridge;
                    rim.Add(r);
                }
            }
            foreach (int[] f in fl)
            {
                FillTri(f, out _, out double[] P, out double[] Q);
                WorldEdge e = Oriented(P[0], P[1], Q[0], Q[1], -f[2] / SQ2, -f[3] / SQ2);
                e.H = g.Hh(f[0] + f[2], f[1]); e.Diag = true; e.Cx = f[0]; e.Cz = f[1]; e.Fill = true;
                rim.Add(e);
            }
            foreach (int[] f in lfl)
            {
                FillTri(f, out _, out double[] P, out double[] Q);
                WorldEdge e = Oriented(P[0], P[1], Q[0], Q[1], -f[2] / SQ2, -f[3] / SQ2);
                e.H = g.Hh(f[0] + f[2], f[1]); e.Low = g.Hh(f[0], f[1]); e.Diag = true; e.Cx = f[0]; e.Cz = f[1]; e.Fill = true;
                ledge.Add(e);
            }
        }

        static string PKey(double x, double z, double h) =>
            Math.Round(x, 4).ToString(CultureInfo.InvariantCulture) + "," + Math.Round(z, 4).ToString(CultureInfo.InvariantCulture) + "," +
            Math.Round(h, 4).ToString(CultureInfo.InvariantCulture);

        static List<List<WorldEdge>> Loops(List<WorldEdge> edges)
        {
            var byStart = new Dictionary<string, List<int>>();
            for (int i = 0; i < edges.Count; i++)
            {
                string k = PKey(edges[i].Px, edges[i].Pz, edges[i].H);
                if (!byStart.TryGetValue(k, out List<int> l)) byStart[k] = l = new List<int>();
                l.Add(i);
            }
            var used = new bool[edges.Count];
            var o = new List<List<WorldEdge>>();
            for (int i = 0; i < edges.Count; i++)
            {
                if (used[i]) continue;
                var lp = new List<WorldEdge>();
                int j = i;
                while (j >= 0 && !used[j])
                {
                    used[j] = true;
                    lp.Add(edges[j]);
                    int nxt = -1;
                    if (byStart.TryGetValue(PKey(edges[j].Qx, edges[j].Qz, edges[j].H), out List<int> c))
                        foreach (int k in c) if (!used[k]) { nxt = k; break; }
                    j = nxt;
                }
                o.Add(lp);
            }
            return o;
        }

        static (double, double) Dir(WorldEdge e)
        {
            double dx = e.Qx - e.Px, dz = e.Qz - e.Pz, ln = Math.Sqrt(dx * dx + dz * dz);
            return (Math.Round(dx / ln, 6), Math.Round(dz / ln, 6));
        }

        static List<List<WorldEdge>> Runs(List<WorldEdge> lp, out bool closed)
        {
            int n = lp.Count, start = 0;
            for (int k = 0; k < n; k++)
                if (Dir(lp[k]) != Dir(lp[(k - 1 + n) % n])) { start = k; break; }
            var seq = new List<WorldEdge>(n);
            for (int k = 0; k < n; k++) seq.Add(lp[(start + k) % n]);
            var o = new List<List<WorldEdge>>();
            var cur = new List<WorldEdge> { seq[0] };
            for (int k = 1; k < n; k++)
            {
                WorldEdge e = seq[k], last = cur[cur.Count - 1];
                if (Dir(e) == Dir(last) && PKey(e.Px, e.Pz, e.H) == PKey(last.Qx, last.Qz, last.H)) cur.Add(e);
                else { o.Add(cur); cur = new List<WorldEdge> { e }; }
            }
            o.Add(cur);
            closed = PKey(seq[n - 1].Qx, seq[n - 1].Qz, seq[n - 1].H) == PKey(seq[0].Px, seq[0].Pz, seq[0].H);
            return o;
        }

        static List<int> PartitionUnits(int n, int[] choices, uint salt)
        {
            var o = new List<int>();
            int r = n, i = 0, mx = choices[choices.Length - 1], mn = choices[0];
            var opts = new List<int>();
            while (r > mx)
            {
                opts.Clear();
                foreach (int c in choices) if (r - c == 0 || r - c >= mn) opts.Add(c);
                int pick = opts[(int)(H32(salt & 0xFFFF, i, 41) % (uint)opts.Count)];
                o.Add(pick);
                r -= pick;
                i++;
            }
            if (r > 0) o.Add(r);
            return o;
        }

        static void EdgePieces(List<WorldEdge> rim, List<WorldEdge> ledge, List<WorldPlacement> o)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                bool isRim = pass == 0;
                List<WorldEdge> set = isRim ? rim : ledge;
                foreach (WorldEdge e in set)
                {
                    var d = Dir(e);
                    string pre = isRim ? "env_lip_rim_" : "env_lip_";
                    string nm = !e.Diag
                        ? pre + "straight_" + "abc"[(int)(H32((long)(e.Px * 2), (long)(e.Pz * 2), 3) % 3)]
                        : pre + "diag_" + "ab"[(int)(H32((long)(e.Px * 2), (long)(e.Pz * 2), 5) % 2)];
                    double yaw = YawOf(d.Item1, d.Item2);
                    o.Add(At(nm, e.Px, e.H, e.Pz, yaw, "edge"));
                    if (!isRim)
                    {
                        int steps = Math.Max(1, PyRound((e.H - e.Low) / STEP));
                        string sfx = e.Diag ? "_diag" : "";
                        for (int k = 1; k < steps; k++) o.Add(At("env_ledge_band" + sfx, e.Px, e.H - STEP * k, e.Pz, yaw, "edge"));
                        o.Add(At("env_ledge_shadow" + sfx, e.Px, e.H - STEP * (steps - 1), e.Pz, yaw, "edge"));
                    }
                }
                foreach (List<WorldEdge> lp in Loops(set))
                {
                    List<List<WorldEdge>> rs = Runs(lp, out bool closed);
                    for (int ri = 0; ri < rs.Count; ri++)
                    {
                        List<WorldEdge> run = rs[ri];
                        var d = Dir(run[0]);
                        double yaw = YawOf(d.Item1, d.Item2);
                        if (isRim)
                        {
                            bool ax = !run[0].Diag;
                            List<int> parts = PartitionUnits(run.Count, ax ? new[] { 3, 4, 5, 6 } : new[] { 2, 3, 4 },
                                H32((long)run[0].Px, (long)run[0].Pz, 43));
                            int s = 0;
                            foreach (int k in parts)
                            {
                                o.Add(At("env_cliff_" + (ax ? "s" : "d") + k, run[s].Px, run[0].H, run[s].Pz, yaw, "cliff"));
                                s += k;
                            }
                        }
                        if (ri + 1 < rs.Count || closed)
                        {
                            List<WorldEdge> nxt = rs[(ri + 1) % rs.Count];
                            var d2 = Dir(nxt[0]);
                            WorldEdge last = run[run.Count - 1];
                            bool conv = d2.Item1 * last.Nx + d2.Item2 * last.Nz < -1e-6;
                            if (!conv) continue;
                            double ang = Math.Acos(Math.Max(-1.0, Math.Min(1.0, d.Item1 * d2.Item1 + d.Item2 * d2.Item2))) * 180.0 / Math.PI;
                            if (isRim)
                            {
                                o.Add(At(ang > 60 ? "env_lip_rim_corner90" : "env_lip_rim_corner45", last.Qx, last.H, last.Qz, yaw, "edge"));
                                o.Add(At(ang > 60 ? "env_cliff_corner" : "env_cliff_bend", last.Qx, last.H, last.Qz, yaw, "cliff"));
                            }
                            else if (ang > 60) o.Add(At("env_lip_corner", last.Qx, last.H, last.Qz, yaw, "edge"));
                        }
                    }
                }
            }
        }

        // ------------------------------------------------------------------------------------------- paths
        static double[] NearestIsland(double x, double z, bool withMirror)
        {
            double best = double.PositiveInfinity;
            double[] c = null;
            foreach (double[] isl in Islands)
            {
                int copies = withMirror && isl[5] > 0.5 ? 2 : 1;
                for (int m = 0; m < copies; m++)
                {
                    double mx = m == 0 ? isl[0] : MirrorX - isl[0];
                    double u = (x - mx) / isl[2], v = (z - isl[1]) / isl[3], d = u * u + v * v;
                    if (d < best) { best = d; c = new[] { mx, isl[1], isl[4] }; }
                }
            }
            return c;
        }

        static void MapPaths(MapDef map, WorldPlan plan)
        {
            foreach (SkybreakBasinMap.Bridge b in SkybreakBasinMap.Bridges)
            {
                for (int m = 0; m < (b.Mirror ? 2 : 1); m++)
                {
                    double x0 = m == 0 ? b.X0 : MirrorX - b.X0, x1 = m == 0 ? b.X1 : MirrorX - b.X1;
                    foreach (double[] pt in new[] { new[] { x0, b.Z0 }, new[] { x1, b.Z1 } })
                    {
                        double[] isl = NearestIsland(pt[0], pt[1], true);
                        double hx = isl[0], hz = isl[1];
                        if (isl[0] == 10 && isl[1] == 36) { hx = 8; hz = 36; }
                        else if (isl[0] == 102 && isl[1] == 36) { hx = 104; hz = 36; }
                        else if (isl[0] == 56 && isl[1] == 10) { hx = 56; hz = 13; }
                        plan.PathSegs.Add(new[] { pt[0], pt[1], hx, hz });
                    }
                }
            }
            plan.PathDiscs.Add(new[] { 56.0, 40.0, 10.0 });
            plan.PathDiscs.Add(new[] { 56.0, 8.0, 4.0 });
            plan.PathDiscs.Add(new[] { 56.0, 11.5, 2.0 });
            if (map.Pads != null) foreach (PadDef p in map.Pads) plan.PathDiscs.Add(new[] { p.X, p.Z, p.R + 2.5 });
            foreach (double[] isl in Islands)
            {
                if (isl[4] != 0.0) continue;
                plan.PathDiscs.Add(new[] { isl[0], isl[1], 3.0 });
                if (isl[5] > 0.5) plan.PathDiscs.Add(new[] { MirrorX - isl[0], isl[1], 3.0 });
            }
            if (map.BiomassNodes != null) foreach (PointXZ p in map.BiomassNodes) plan.Sites.Add(new[] { p.X, p.Z, 3.2, 0 });
            if (map.CorruptionNodes != null) foreach (PointXZ p in map.CorruptionNodes) plan.Sites.Add(new[] { p.X, p.Z, 3.6, 1 });
        }

        public static double SegDist(double px, double pz, double ax, double az, double bx, double bz)
        {
            double ex = bx - ax, ez = bz - az, ll = ex * ex + ez * ez;
            double t = ll > 0 ? Math.Max(0.0, Math.Min(1.0, ((px - ax) * ex + (pz - az) * ez) / ll)) : 0.0;
            double dx = ax + ex * t - px, dz = az + ez * t - pz;
            return Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Path distance (layout2.path_dist): roads, and discs paved over their whole radius.</summary>
        public static double PathDist(WorldPlan plan, double x, double z)
        {
            double d = 1e9;
            foreach (double[] s in plan.PathSegs) d = Math.Min(d, SegDist(x, z, s[0], s[1], s[2], s[3]));
            foreach (double[] c in plan.PathDiscs)
            {
                double dx = x - c[0], dz = z - c[1];
                d = Math.Min(d, Math.Max(0.0, Math.Sqrt(dx * dx + dz * dz) - (c[2] - PATH_W)));
            }
            return d;
        }

        static bool Keep(MapDef map, double xc, double zc)
        {
            double hx = map.Hill != null ? map.Hill.X : 56, hz = map.Hill != null ? map.Hill.Z : 40;
            double dh = Math.Sqrt((xc - hx) * (xc - hx) + (zc - hz) * (zc - hz));
            if (dh < 11.2 && !(dh > 6.6 && dh < 9.8)) return true;
            double sx = map.Shrine != null ? map.Shrine.X : 56, sz = map.Shrine != null ? map.Shrine.Z : 8;
            if (Math.Sqrt((xc - sx) * (xc - sx) + (zc - sz) * (zc - sz)) < 5.4) return true;
            if (map.Pads != null)
                foreach (PadDef p in map.Pads)
                    if (Math.Sqrt((xc - p.X) * (xc - p.X) + (zc - p.Z) * (zc - p.Z)) < p.R + 1.5) return true;
            return false;
        }

        static WorldTeam TeamOf(double x) => x < 36 ? WorldTeam.Azure : x > 76 ? WorldTeam.Crimson : WorldTeam.None;

        // ------------------------------------------------------------------------------------------- waterfalls
        static void Waterfalls(G g, List<WorldEdge> rim, List<WorldPlacement> o, HashSet<long> wfCells)
        {
            var perCell = new Dictionary<long, int>();
            foreach (WorldEdge e in rim) perCell[Key(e.Cx, e.Cz)] = perCell.TryGetValue(Key(e.Cx, e.Cz), out int n) ? n + 1 : 1;
            var cand = new List<WorldEdge>();
            foreach (WorldEdge e in rim)
            {
                if (e.Diag || e.Bridge) continue;
                bool camSide = (e.Nx == 0.0 && e.Nz == 1.0) || (e.Nx == 1.0 && e.Nz == 0.0);
                if (!camSide) continue;
                double mx = (e.Px + e.Qx) / 2, mz = (e.Pz + e.Qz) / 2;
                if (Keep(g.M, mx, mz) || perCell[Key(e.Cx, e.Cz)] != 1) continue;
                cand.Add(e);
            }
            var pick = new HashSet<WorldEdge>();
            foreach (double[] a in WaterfallAnchors)
            {
                WorldEdge best = null;
                double bd = double.PositiveInfinity;
                foreach (WorldEdge e in cand)
                {
                    double mx = (e.Px + e.Qx) / 2 - a[0], mz = (e.Pz + e.Qz) / 2 - a[1], d = Math.Sqrt(mx * mx + mz * mz);
                    if (d < bd) { bd = d; best = e; }
                }
                if (best != null && bd < 5) pick.Add(best);
            }
            foreach (WorldEdge e in cand) if (H32(e.Cx, e.Cz, 13) % 100 < 6) pick.Add(e);
            foreach (WorldEdge e in cand)
            {
                if (!pick.Contains(e)) continue;
                var d = Dir(e);
                o.Add(At("env_waterfall", (e.Px + e.Qx) / 2, e.H, (e.Pz + e.Qz) / 2, YawOf(d.Item1, d.Item2), "water"));
                wfCells.Add(Key(e.Cx, e.Cz));
            }
        }

        // ------------------------------------------------------------------------------------------- decor
        static void Decor(G g, MapDef map, WorldPlan plan, List<int[]> fl, Dictionary<long, double> flH, HashSet<long> wfOnly, HashSet<long> skip)
        {
            List<WorldPlacement> o = plan.Placements;
            var rimCells = new Dictionary<long, List<WorldEdge>>();
            foreach (WorldEdge e in plan.Rim)
            {
                if (e.Diag) continue;
                if (!rimCells.TryGetValue(Key(e.Cx, e.Cz), out List<WorldEdge> l)) rimCells[Key(e.Cx, e.Cz)] = l = new List<WorldEdge>();
                l.Add(e);
            }
            for (int cz = 0; cz < g.H; cz++)
            for (int cx = 0; cx < g.W; cx++)
            {
                if (!g.Land(cx, cz) || g.T(cx, cz) != Cell.Floor) continue;
                double xc = cx + 0.5, zc = cz + 0.5;
                if (Keep(map, xc, zc) || wfOnly.Contains(Key(cx, cz)) || skip.Contains(Key(cx, cz))) continue;
                double h = g.Hh(cx, cz);
                double jx = (H32(cx, cz, 71) % 100) / 100.0 - 0.5, jz = (H32(cx, cz, 73) % 100) / 100.0 - 0.5;
                double yaw = H32(cx, cz, 75) % 360;
                double pd = PathDist(plan, xc, zc);
                if (rimCells.TryGetValue(Key(cx, cz), out List<WorldEdge> es) && !es.Exists(e => e.Bridge))
                {
                    uint r = H32(cx, cz, 111) % 1000;
                    double nx = es[0].Nx, nz = es[0].Nz;
                    if (r < 110 && pd > PATH_W + 0.6)
                    {
                        // Edge tree. The kit sets it 0.28 u toward the lip, which leaves its trunk on the walkable rim cell;
                        // here it moves 0.58 u (the big-prop rule), so its centre sits over the rim band, not on a walkable cell.
                        o.Add(At(Trees[H32(cx, cz, 112) % 4], xc + nx * 0.58, h, zc + nz * 0.58, yaw, "tree"));
                    }
                    else if (r < 310 && pd < PATH_W + 4.5 && !NearWaterfall(wfOnly, cx, cz))
                    {
                        uint k = H32(cx, cz, 122) % 100;
                        double x = xc + nx * 0.58 - nz * jx * 0.6, z = zc + nz * 0.58 + nx * jx * 0.6;
                        double[] site = SiteNear(plan, x, z, 2.0);
                        if (site != null && k < 70) o.Add(At(site[3] < 0.5 ? "env_crystal_biomass" : "env_crystal_corrupt", x, h - 0.03, z, yaw, "crystal"));
                        else if (TeamOf(x) != WorldTeam.None && k < 72)
                            o.Add(At(k % 2 == 0 ? "env_crystal_cluster" : "env_crystal_cluster_small", x, h - 0.03, z, yaw, "crystal", TeamOf(x)));
                        else
                            o.Add(At(new[] { "env_boulder_l", "env_boulder_m", "env_rocks", "env_boulder_m" }[k % 4], x, h - 0.10, z, yaw, "rock_big"));
                    }
                    else if (r >= 310 && r < 410 && pd > PATH_W - 0.2)
                        o.Add(At(Small[H32(cx, cz, 114) % 3], xc + jx * 0.5, h, zc + jz * 0.5, yaw, "small"));
                    continue;
                }
                if (pd > PATH_W + 0.1 && pd < PATH_W + 1.5)
                {
                    if (H32(cx, cz, 117) % 100 < 18) o.Add(At(Small[H32(cx, cz, 118) % 5], xc + jx * 0.6, h, zc + jz * 0.6, yaw, "small"));
                }
                else if (pd >= PATH_W + 1.5 && H32(cx, cz, 119) % 100 < 3)
                    o.Add(At(Small[H32(cx, cz, 120) % 5], xc + jx * 0.6, h, zc + jz * 0.6, yaw, "small"));
            }
            foreach (int[] f in fl)
            {
                int cx = f[0], cz = f[1];
                double h = flH[Key(cx, cz)];
                FillTri(f, out double[] C, out double[] P, out double[] Q);
                double x = (C[0] + P[0] + Q[0]) / 3, z = (C[1] + P[1] + Q[1]) / 3;
                if (Keep(map, x, z)) continue;
                uint r = H32(cx, cz, 113) % 100;
                double pd = PathDist(plan, x, z);
                double yaw = H32(cx, cz, 115) % 360;
                double[] site = SiteNear(plan, x, z, 0.0);
                bool near = pd < 6.5;
                WorldTeam team = TeamOf(x);
                string siteCrystal = site == null ? null : site[3] < 0.5 ? "env_crystal_biomass" : "env_crystal_corrupt";
                string teamCrystal = r % 2 == 0 ? "env_crystal_cluster" : "env_crystal_cluster_small";
                if (r < (near ? 16u : 32u)) o.Add(At(Trees[H32(cx, cz, 116) % 4], x, h, z, yaw, "tree"));
                else if (near && r >= 36 && r < 80 && (site != null || team != WorldTeam.None))
                    o.Add(site != null ? At(siteCrystal, x, h, z, yaw, "crystal") : At(teamCrystal, x, h, z, yaw, "crystal", team));
                else if (r < 60 || (near && r < 72))
                    o.Add(At(new[] { "env_boulder_l", "env_boulder_m", "env_rocks" }[H32(cx, cz, 121) % 3], x, h, z, yaw, "rock_big"));
                else if (r < 80 && (site != null || (pd < 6.5 && team != WorldTeam.None)))
                    o.Add(site != null ? At(siteCrystal, x, h, z, yaw, "crystal") : At(teamCrystal, x, h, z, yaw, "crystal", team));
                else if (r < 90) o.Add(At("env_grass_tuft", x, h, z, yaw, "small"));
            }
        }

        static bool NearWaterfall(HashSet<long> wf, int cx, int cz)
        {
            for (int a = -2; a <= 2; a++)
            for (int b = -2; b <= 2; b++)
                if (wf.Contains(Key(cx + a, cz + b))) return true;
            return false;
        }

        static double[] SiteNear(WorldPlan plan, double x, double z, double extra)
        {
            foreach (double[] s in plan.Sites)
                if (Math.Sqrt((x - s[0]) * (x - s[0]) + (z - s[1]) * (z - s[1])) < s[2] + extra) return s;
            return null;
        }

        // ------------------------------------------------------------------------------------------- bridges
        /// <summary>Every bridge segment with its deck t-range (layout.all_spans): x0, z0, x1, z1, ha, hb, L, ta, tb, hw.</summary>
        static List<double[]> Spans(G g)
        {
            var o = new List<double[]>();
            foreach (SkybreakBasinMap.Bridge b in SkybreakBasinMap.Bridges)
            {
                double ha = NearestIsland(b.X0, b.Z0, false)[2], hb = NearestIsland(b.X1, b.Z1, false)[2];
                for (int m = 0; m < (b.Mirror ? 2 : 1); m++)
                {
                    double ax = m == 0 ? b.X0 : MirrorX - b.X0, bx = m == 0 ? b.X1 : MirrorX - b.X1;
                    double L = Math.Sqrt((bx - ax) * (bx - ax) + (b.Z1 - b.Z0) * (b.Z1 - b.Z0));
                    int steps = (int)(L * 20);
                    double tmin = double.PositiveInfinity, tmax = double.NegativeInfinity;
                    for (int k = 0; k <= steps; k++)
                    {
                        double t = (double)k / steps, x = ax + (bx - ax) * t, z = b.Z0 + (b.Z1 - b.Z0) * t;
                        int cx = (int)Math.Floor(x), cz = (int)Math.Floor(z);
                        if (g.T(cx, cz) == Cell.Bridge) { tmin = Math.Min(tmin, t); tmax = Math.Max(tmax, t); }
                    }
                    if (double.IsInfinity(tmin)) continue;
                    var sp = new[] { ax, b.Z0, bx, b.Z1, ha, hb, L, Math.Max(0.0, tmin - 0.6 / L), Math.Min(1.0, tmax + 0.6 / L), 1.5 };
                    sp[9] = SpanHalfWidth(sp, g);
                    o.Add(sp);
                }
            }
            return o;
        }

        static double SpanHalfWidth(double[] sp, G g)
        {
            double ex = sp[2] - sp[0], ez = sp[3] - sp[1];
            if (Math.Abs(ex) > 1e-6 && Math.Abs(ez) > 1e-6) return 1.5;
            double best = 1.0;
            for (int cz = 0; cz < g.H; cz++)
            for (int cx = 0; cx < g.W; cx++)
            {
                if (g.T(cx, cz) != Cell.Bridge) continue;
                double px = cx + 0.5, pz = cz + 0.5;
                double t = ((px - sp[0]) * ex + (pz - sp[1]) * ez) / (sp[6] * sp[6]);
                double perp = Math.Abs((px - sp[0]) * ez - (pz - sp[1]) * ex) / sp[6];
                if (sp[7] <= t && t <= sp[8] && perp <= 1.6) best = Math.Max(best, perp + 0.5);
            }
            return best;
        }

        static bool CellUnderSpan(int cx, int cz, List<double[]> spans)
        {
            foreach (double[] sp in spans)
            {
                double ex = sp[2] - sp[0], ez = sp[3] - sp[1];
                bool ok = true;
                for (int c = 0; c < 4 && ok; c++)
                {
                    double px = cx + (c & 1), pz = cz + (c >> 1);
                    double t = ((px - sp[0]) * ex + (pz - sp[1]) * ez) / (sp[6] * sp[6]);
                    double perp = Math.Abs((px - sp[0]) * ez - (pz - sp[1]) * ex) / sp[6];
                    if (!(sp[7] <= t && t <= sp[8] && perp <= sp[9] - (1.5 - DECK_HALF))) ok = false;
                }
                if (ok) return true;
            }
            return false;
        }

        static void BridgeTiles(G g, List<double[]> spans, List<WorldPlacement> o)
        {
            foreach (double[] sp in spans)
            {
                double w = Math.Round(sp[9] / 1.5, 4);
                double x0 = sp[0], z0 = sp[1], x1 = sp[2], z1 = sp[3], ha = sp[4], hb = sp[5], L = sp[6], ta = sp[7], tb = sp[8];
                int n = Math.Max(1, PyRound((tb - ta) * L / TILE));
                Func<double, double[]> pt = t => new[] { x0 + (x1 - x0) * t, ha + (hb - ha) * t, z0 + (z1 - z0) * t };
                for (int k = 0; k < n; k++)
                {
                    double[] a = pt(ta + (tb - ta) * k / n), b = pt(ta + (tb - ta) * (k + 1) / n);
                    // A deck tile over an in-map VOID axis cell is not drawn: the sim removed that deck (a collapse, a blast),
                    // so the gap shows instead of planks the body would drop through. On an intact span every axis cell is
                    // BRIDGE or land (the raster paints every cell within 1.5 of the axis), so the intact plan is unchanged.
                    double mx = (a[0] + b[0]) / 2, mz = (a[2] + b[2]) / 2;
                    if (g.T((int)Math.Floor(mx), (int)Math.Floor(mz)) == Cell.Void) continue;
                    WorldPlacement tile = SpanTile(a, b, w);
                    tile.SpanA = (float)k / n;
                    tile.SpanB = (float)(k + 1) / n;
                    tile.Span = spans.IndexOf(sp) + 1;
                    o.Add(tile);
                }
                double ang = Math.Atan2(z1 - z0, x1 - x0), ox = -Math.Sin(ang), oz = Math.Cos(ang);
                for (int side = -1; side <= 1; side += 2)
                {
                    double[] e = pt(tb);
                    double px = e[0] + ox * 1.58 * w * side, pz = e[2] + oz * 1.58 * w * side;
                    if (!MapGrid.IsWalkableType(g.T((int)Math.Floor(px), (int)Math.Floor(pz)))) o.Add(At("env_bridge_post", px, e[1], pz, 0, "bridge"));
                    foreach (var (t, sgn) in new[] { (ta, 1), (tb, -1) })
                    {
                        foreach (double dt in new[] { 0.6, 0.35, 0.85, 0.1 })
                        {
                            double[] p = pt(t + sgn * dt / L);
                            double x = p[0] + ox * (2.0 * w) * side, z = p[2] + oz * (2.0 * w) * side;
                            if (!MapGrid.IsWalkableType(g.T((int)Math.Floor(x), (int)Math.Floor(z))))
                            {
                                o.Add(At("env_bridge_pier", x, p[1], z, ang * 180.0 / Math.PI, "bridge"));
                                break;
                            }
                        }
                    }
                }
            }
        }

        /// <summary>A deck tile stretched from a to b (sim points x, h, z), scaled by w across (render_v3.pmat).</summary>
        static WorldPlacement SpanTile(double[] a, double[] b, double w)
        {
            var A = new Vector3((float)a[0], (float)a[1], (float)-a[2]);
            var B = new Vector3((float)b[0], (float)b[1], (float)-b[2]);
            Vector3 f = B - A;
            float ln = f.magnitude;
            Vector3 fz = f / ln;
            Vector3 X = Vector3.Cross(Vector3.up, fz).normalized * (float)w;
            Vector3 Y = Vector3.Cross(fz, X);
            float s = ln / (float)TILE;
            var m = new Matrix4x4();
            m.SetColumn(0, new Vector4(X.x, X.y, X.z, 0));
            m.SetColumn(1, new Vector4(Y.x, Y.y, Y.z, 0));
            m.SetColumn(2, new Vector4(fz.x * s, fz.y * s, fz.z * s, 0));
            m.SetColumn(3, new Vector4(A.x, A.y, A.z, 1));
            return new WorldPlacement { Piece = "env_bridge_span", Matrix = m, Cat = "bridge", SimX = a[0], SimZ = a[2], Y = a[1], Surface = true };
        }

        // ------------------------------------------------------------------------------------------- sky
        /// <summary>The kit piece of a knock-down decoration (MapDef.Decorations): a pillar is env_ruin_column_intact standing,
        /// env_ruin_column_fallen_ramp fallen along its Ramp (bridging the void), env_ruin_column_fallen_block fallen along
        /// its Block. The Sim keeps no topple state yet (CM-31 is the owner's item), so the view draws the standing column.</summary>
        public static string DecorationPiece(DecorationKind kind, bool fallen, bool alongRamp)
        {
            switch (kind)
            {
                case DecorationKind.Pillar:
                    return !fallen ? "env_ruin_column_intact" : alongRamp ? "env_ruin_column_fallen_ramp" : "env_ruin_column_fallen_block";
                default:
                    return null;
            }
        }

        static void Decorations(G g, MapDef map, List<WorldPlacement> o)
        {
            if (map.Decorations == null) return;
            foreach (DecorationDef d in map.Decorations)
            {
                string piece = DecorationPiece(d.Kind, false, false);
                if (piece == null) continue;
                // Yaw faces the ramp direction, so the fallen pieces (authored falling along +Z) line up when they land.
                double yaw = Math.Atan2(d.Ramp.Dx, -d.Ramp.Dz) * 180.0 / Math.PI;
                o.Add(At(piece, d.Cx + 0.5, g.Hh(d.Cx, d.Cz), d.Cz + 0.5, yaw, "decor"));
            }
        }

        /// <summary>
        /// b15 sky rocks (WORLD-AUDIT #20 / W10): 70 rocks of three sizes, all at yaw 0 and scale 1, read as a repeated
        /// "lollipop" pattern. Now SkyRocks rocks, stratified around the ring (one per angular slot, jittered inside it, so
        /// they never clump), pushed out to 1.08 to 1.45 of the old ring radius and deeper (fewer large ones near the camera),
        /// each with its own yaw, a 0.7 to 1.45 scale and a 0.75 to 1.35 vertical stretch, from five silhouettes (the three
        /// sky rocks and the two floating chunks).
        /// </summary>
        public const int SkyRocks = 46;
        static readonly string[] SkyRockPieces = { "env_sky_rock_s", "env_sky_rock_m", "env_sky_rock_l", "env_float_chunk_m", "env_float_chunk_s" };

        static void Sky(List<WorldPlacement> o)
        {
            for (int k = 0; k < SkyRocks; k++)
            {
                uint hx = H32(k, 1, 17), hy = H32(k, 3, 29);
                double a = (k + 0.15 + 0.7 * ((hx % 1000) / 1000.0)) / SkyRocks * 2 * Math.PI;
                double rr = 1.08 + ((hx >> 12) % 100) / 100.0 * 0.37;
                double x = 56 + Math.Cos(a) * 62 * rr, z = 36 + Math.Sin(a) * 44 * rr;
                string piece = SkyRockPieces[(int)((hx >> 20) % (uint)SkyRockPieces.Length)];
                double y = -3.0 - ((hx >> 8) % 8);
                float sc = 0.7f + (hy % 100) / 100f * 0.75f, sy = 0.75f + ((hy >> 8) % 100) / 100f * 0.6f;
                float yaw = (hy >> 16) % 360;
                o.Add(new WorldPlacement
                {
                    Piece = piece, Cat = "sky", SimX = x, SimZ = z, Y = y,
                    Matrix = Matrix4x4.TRS(new Vector3((float)x, (float)y, (float)-z), Quaternion.Euler(0f, yaw, 0f), new Vector3(sc, sc * sy, sc)),
                });
            }
            for (int k = 0; k < 130; k++)
            {
                uint hx = H32(k, 2, 19);
                double x = -20 + (hx % 1520) / 10.0, z = -20 + ((hx >> 11) % 1120) / 10.0;
                o.Add(At("env_cloud_puff", x, -9.0 - (hx >> 24) % 3, z, (hx >> 5) % 360, "sky"));
            }
            // Art refresh 2: the flat cloud floor reaches past the wide frame on every side (it ended inside it with 5 x 4
            // tiles); the tiles are 4-vertex quads, so 14 x 12 costs nothing.
            for (int gx = -6; gx < 8; gx++)
            for (int gz = -5; gz < 7; gz++)
                o.Add(At("env_cloud_floor", gx * 64 + 32 - 40, -11.0, gz * 64 + 32 - 28, 0, "sky"));
        }

        // ------------------------------------------------------------------------------------------- b15 routes, lip, decals
        /// <summary>How far out over the rim a lip-standing prop's pivot sits (fences): on the 0.1 u lip, never on the rim cell.</summary>
        public const double LipSeat = 0.08;
        /// <summary>The old hanging deck lanterns (off since b15: they floated over walkable deck cells).</summary>
        public static bool HangLanterns = false;

        /// <summary>
        /// b15 dead space (WORLD-AUDIT #9: 24% of the floor never visited, everyone runs B1): every bridge mouth except the
        /// direct B1 pair gets a signpost on the rim lip beside it (pointing to the hill, the shrine and the nearest base: the
        /// side routes read as routes; the deck's first end only), and a light hook (WorldPlan.RouteLights: sim x, z, ground y, facing x, z) on the other
        /// side for the lighting builder. The signpost stands LipSeat u out over the rim edge, so it is never on a walkable
        /// cell. View only: no sim change.
        /// </summary>
        static void RouteMarks(G g, WorldPlan plan, List<double[]> spans)
        {
            var pads = new List<double[]>();
            if (g.M.Pads != null) foreach (PadDef pd in g.M.Pads) pads.Add(new[] { pd.X, pd.Z });
            var used = new HashSet<WorldEdge>();
            foreach (double[] sp in spans)
            {
                double x0 = sp[0], z0 = sp[1], x1 = sp[2], z1 = sp[3];
                if (z0 == 37.0 && z1 == 40.0) continue;   // B1 and B1' (base to hill): the direct route needs no sign
                for (int end = 0; end < 2; end++)
                {
                    double t = end == 0 ? sp[7] : sp[8];   // the deck end (bridge cells plus 0.6 u), not the span's anchor point
                    double ex = x0 + (x1 - x0) * t, ez = z0 + (z1 - z0) * t, ox = end == 0 ? x1 : x0, oz = end == 0 ? z1 : z0;
                    double dx = ex - ox, dz = ez - oz, ln = Math.Sqrt(dx * dx + dz * dz);
                    if (ln < 1e-6) continue;
                    dx /= ln; dz /= ln;   // along the deck toward this end's island
                    WorldEdge left = null, right = null;
                    double bl = double.MaxValue, br = double.MaxValue;
                    foreach (WorldEdge e in plan.Rim)
                    {
                        if (e.Bridge || e.Diag || used.Contains(e)) continue;
                        double mx = (e.Px + e.Qx) * 0.5, mz = (e.Pz + e.Qz) * 0.5, rx = mx - ex, rz = mz - ez;
                        double d = Math.Sqrt(rx * rx + rz * rz);
                        if (d < 1.6 || d > 3.4) continue;
                        double side = rx * dz - rz * dx, score = Math.Abs(d - 2.2) + 0.001 * (e.Cx + e.Cz * 0.01);
                        if (side > 0 && score < bl) { bl = score; left = e; }
                        else if (side < 0 && score < br) { br = score; right = e; }
                    }
                    // The sign stands at the deck's first end (bridges are listed from the base or courtyard outward: where a
                    // player chooses the route), the light hook at both ends.
                    if (left != null && end == 0)
                    {
                        used.Add(left);
                        double x = (left.Px + left.Qx) * 0.5 + left.Nx * LipSeat, z = (left.Pz + left.Qz) * 0.5 + left.Nz * LipSeat, h = left.H;
                        double[] tb = new[] { 56.0, 40.0 };
                        double best = double.PositiveInfinity;
                        foreach (double[] a in pads)
                        {
                            double d = Math.Sqrt((a[0] - x) * (a[0] - x) + (a[1] - z) * (a[1] - z));
                            if (d < best) { best = d; tb = a; }
                        }
                        plan.Placements.Add(At("env_signpost", x, h - 0.01, z, 0.0, "dress_tall"));
                        plan.Placements.Add(At("env_sign_board_hill", x, h + 1.24, z, YawDir(56.0 - x, 40.0 - z), "dress_tall"));
                        plan.Placements.Add(At("env_sign_board_shrine", x, h + 1.01, z, YawDir(56.0 - x, 8.0 - z), "dress_tall"));
                        plan.Placements.Add(At("env_sign_board_base", x, h + 0.78, z, YawDir(tb[0] - x, tb[1] - z), "dress_tall"));
                        plan.RouteSigns++;
                    }
                    if (right != null)
                    {
                        used.Add(right);
                        plan.RouteLights.Add(new[] { (right.Px + right.Qx) * 0.5 + right.Nx * LipSeat, (right.Pz + right.Qz) * 0.5 + right.Nz * LipSeat, right.H, -dx, -dz });
                    }
                }
            }
        }

        /// <summary>b15 (WORLD-AUDIT #23: 42 coplanar decals): ground decals sit 1.2 to 2.1 cm over the ground, in four
        /// layers by cell hash, so a decal never shares a plane with the ground or with a neighbouring decal.</summary>
        static void LiftDecals(List<WorldPlacement> o)
        {
            for (int i = 0; i < o.Count; i++)
            {
                WorldPlacement p = o[i];
                if (p.Cat != "ground_decal") continue;
                float lift = DecalLift + DecalLayer * (H32((int)Math.Floor(p.SimX * 2), (int)Math.Floor(p.SimZ * 2), 233) % 4);
                p.Y += lift;
                Matrix4x4 m = p.Matrix;
                m.m13 += lift;
                p.Matrix = m;
                o[i] = p;
            }
        }

        public const float DecalLift = 0.012f, DecalLayer = 0.003f;

        // ------------------------------------------------------------------------------------------- bases
        public static readonly string[] BaseSites = { "district_azure", "district_crimson", "hill", "shrine" };

        static WorldTeam SiteTeam(string site) =>
            site == "district_azure" ? WorldTeam.Azure : site == "district_crimson" ? WorldTeam.Crimson : site == "hill" ? WorldTeam.Hill : WorldTeam.Neutral;

        static void Bases(G g, MapDef map, BasesFile bases, WorldPlan plan, Func<string, Vector3> centroidOf, Func<string, Vector3[]> bodyOf)
        {
            var centres = new List<(WorldBreakable b, double x, double z)>();
            foreach (string name in BaseSites)
            {
                BasesSite s = bases.Site(name);
                if (s == null || s.anchorWorld == null || s.anchorWorld.Length < 3) continue;
                var anchor = new Vector3(s.anchorWorld[0], s.anchorWorld[1], s.anchorWorld[2]);
                WorldTeam team = SiteTeam(name);
                // Site turn: the bases kit v1 shrine is authored north-south mirrored against the Sim (its breakables sit at
                // sim z 4.7, the Sim's yard breakables and gap are on the south side, z 11), so a site whose breakables
                // match the Sim's breakable cells better when turned 180 degrees about its anchor is turned.
                // Bases v2 (ead6b1e, checked 2026-11-12 in art refresh 2): still mirrored at source (the bake notes "shrine:
                // turned 180"), so the turn stays; it switches itself off once the art matches the Sim.
                float siteYaw = BreakableFit(g, s, anchor, 180f, centroidOf) > BreakableFit(g, s, anchor, 0f, centroidOf) ? 180f : 0f;
                if (siteYaw != 0f) plan.Notes.Add($"{name}: turned {siteYaw:0} degrees about its anchor to match the Sim breakable cells");
                Quaternion siteRot = Quaternion.Euler(0f, siteYaw, 0f);
                // The district layouts carry the wall runs and footings that are not in the placement list; the view
                // draws only those children of cm_layout_* ("cm_district_*"); every listed item is placed on its own.
                if (name.StartsWith("district_", StringComparison.Ordinal))
                    plan.Placements.Add(new WorldPlacement
                    {
                        Piece = "cm_layout_" + name, Cat = "base", Team = team, Matrix = Matrix4x4.Translate(anchor),
                        SimX = anchor.x, SimZ = -anchor.z, Y = anchor.y,
                    });
                bool district = name.StartsWith("district_", StringComparison.Ordinal);
                bool[] kept = district ? DistrictKept(s.items) : null;
                for (int idx = 0; idx < s.items.Length; idx++)
                {
                    BasesItem it = s.items[idx];
                    if (it.piece == null || it.pos == null || it.pos.Length < 3) continue;
                    if (district && !kept[idx]) continue;   // b15 W07: base density to the bible
                    if (it.piece == FloatingMarker) continue;
                    var p = anchor + siteRot * new Vector3(it.pos[0], it.pos[1], it.pos[2]);
                    Quaternion rot = Quaternion.Euler(0f, it.yaw + siteYaw, 0f);
                    Matrix4x4 m = Matrix4x4.TRS(p, rot, Vector3.one);
                    if (it.piece.Contains("_breakable_"))
                    {
                        var br = new WorldBreakable
                        {
                            Family = it.piece.Substring(0, it.piece.IndexOf("_breakable_", StringComparison.Ordinal) + "_breakable_".Length),
                            Team = team, Matrix = m,
                        };
                        Vector3 c = p + rot * (centroidOf != null ? centroidOf(it.piece) : Vector3.zero);
                        br.CentreX = c.x;
                        br.CentreZ = -c.z;
                        plan.Breakables.Add(br);
                        centres.Add((br, c.x, -c.z));
                        continue;
                    }
                    if (bodyOf != null)
                    {
                        Vector3 up = anchor + new Vector3(it.pos[0], it.pos[1], it.pos[2]);
                        string how = Settle(g, bodyOf(it.piece), ref p, ref rot, up, Quaternion.Euler(0f, it.yaw, 0f), siteYaw != 0f);
                        if (how == null)
                        {
                            plan.DroppedBases.Add($"{name}:{it.piece} at {p.x:0.0},{-p.z:0.0}");
                            continue;
                        }
                        if (how.Length == 0 && FacesLayout && it.piece == "cm_brazier" && name == "shrine")
                        {
                            // Two of the yard wall's braziers stand over a Sim floor cell beside their wall cell: on the ground, as they
                            // always stood in the game (the wall's thickness hides the foot).
                            int bx = (int)Math.Floor(p.x), bz = (int)Math.Floor(-p.z);
                            if (bx >= 0 && bz >= 0 && bx < g.W && bz < g.H && MapGrid.IsWalkableType(g.T(bx, bz))) p.y = (float)g.Hh(bx, bz);
                        }
                        if (how.Length > 0)
                        {
                            // A raised piece (a brazier on a yard wall) that had to move and now stands over open floor goes
                            // down onto the floor: it never hovers.
                            int pcx = (int)Math.Floor(p.x), pcz = (int)Math.Floor(-p.z);
                            if (pcx >= 0 && pcz >= 0 && pcx < g.W && pcz < g.H && MapGrid.IsWalkableType(g.T(pcx, pcz)) && p.y - g.Hh(pcx, pcz) > 0.1)
                            {
                                p.y = (float)g.Hh(pcx, pcz);
                                how += ", set down on the floor";
                            }
                            plan.Notes.Add($"{name}:{it.piece} placed at {p.x:0.0},{-p.z:0.0}: {how}");
                        }
                        m = Matrix4x4.TRS(p, rot, Vector3.one);
                    }
                    // b15 decal z-fight (WORLD-AUDIT #23): a ground light pool sits 1 cm over the ground, not in its plane.
                    if (it.piece == "cm_light_pool") { p.y += 0.01f; m = Matrix4x4.TRS(p, rot, Vector3.one); }
                    plan.Placements.Add(new WorldPlacement
                    {
                        Piece = it.piece, Cat = "base", Team = team, Matrix = m, SimX = p.x, SimZ = -p.z, Y = p.y,
                    });
                }
                // The Sim's static wall cells under the hill ring and the shrine yard are drawn by these layouts.
                if (name == "hill" || name == "shrine")
                {
                    double ax = s.anchorSim[0], az = s.anchorSim[1], rad = name == "hill" ? 12.0 : 6.0;
                    for (int cz = 0; cz < g.H; cz++)
                    for (int cx = 0; cx < g.W; cx++)
                    {
                        if (g.T(cx, cz) != Cell.Wall) continue;
                        double dx = cx + 0.5 - ax, dz = cz + 0.5 - az;
                        if (dx * dx + dz * dz <= rad * rad) plan.Dressed[cz * g.W + cx] = true;
                    }
                }
            }
            // Each Sim breakable cell belongs to the nearest breakable piece (mesh centroid) within 4 u.
            for (int i = 0; i < g.M.Cells.Length; i++)
            {
                byte t = g.M.Cells[i];
                if (t != Cell.BreakableIntact && t != Cell.BreakableCracked && t != Cell.BreakableDestroyed) continue;
                double x = i % g.W + 0.5, z = i / g.W + 0.5, bd = 16.0;
                WorldBreakable best = null;
                foreach (var (b, bx, bz) in centres)
                {
                    double d = (bx - x) * (bx - x) + (bz - z) * (bz - z);
                    if (d < bd) { bd = d; best = b; }
                }
                if (best == null) continue;
                best.Cells.Add(i);
                plan.Dressed[i] = true;
            }
        }

        /// <summary>How many Sim breakable cells lie within 2.5 u of a site's breakable pieces when it is turned by yaw.</summary>
        static int BreakableFit(G g, BasesSite s, Vector3 anchor, float yaw, Func<string, Vector3> centroidOf)
        {
            int n = 0;
            Quaternion r = Quaternion.Euler(0f, yaw, 0f);
            foreach (BasesItem it in s.items)
            {
                if (it.piece == null || !it.piece.Contains("_breakable_") || it.pos == null || it.pos.Length < 3) continue;
                Vector3 c = anchor + r * new Vector3(it.pos[0], it.pos[1], it.pos[2]) +
                            Quaternion.Euler(0f, it.yaw + yaw, 0f) * (centroidOf != null ? centroidOf(it.piece) : Vector3.zero);
                for (int i = 0; i < g.M.Cells.Length; i++)
                {
                    byte t = g.M.Cells[i];
                    if (t != Cell.BreakableIntact && t != Cell.BreakableCracked && t != Cell.BreakableDestroyed) continue;
                    double dx = i % g.W + 0.5 - c.x, dz = i / g.W + 0.5 + c.z;
                    if (dx * dx + dz * dz < 2.5 * 2.5) n++;
                }
            }
            return n;
        }

        /// <summary>
        /// True when a body vertex (0.3 to 2 u above the base) lies more than IntrudeMargin inside walkable space: no
        /// non-walkable cell (wall, breakable, void) within IntrudeMargin of it, and the vertex is lower than a character
        /// (HeadClear above the ground under it).
        /// <para>b15 island geometry (WORLD-AUDIT #5 / W03): this used to probe four points 0.4 u away along the axes. A
        /// corner vertex of a gate post standing on the hill ring's ONE-cell wall posts then read as "0.4 u inside walkable"
        /// although it was 0.17 u off the wall cell (the diagonal neighbours are floor), so all 8 hill gate posts were left out;
        /// the hill's marker diamond hovers 5.2 u up and was left out because the probe ignored height. The distance test
        /// drops a subset of what the probe dropped (a clear disc contains the five probe points), so no piece that was placed
        /// before is dropped now.</para>
        /// </summary>
        public static bool Intrudes(MapDef map, Matrix4x4 m, Vector3[] body) => Intrudes(new G { M = map, W = map.Width, H = map.Height }, m, body);

        /// <summary>Distance (u) a body vertex must keep from every non-walkable cell to count as standing in walkable space.</summary>
        public const double IntrudeMargin = 0.4;
        /// <summary>A body vertex this far above the ground under it is over every character's head (2.0 u).</summary>
        public const double HeadClear = 2.0;

        static bool Intrudes(G g, Matrix4x4 m, Vector3[] body)
        {
            if (body == null) return false;
            foreach (Vector3 v0 in body)
            {
                Vector3 v = m.MultiplyPoint3x4(v0);
                double x = v.x, z = -v.z;
                int cx = (int)Math.Floor(x), cz = (int)Math.Floor(z);
                if (cx >= 0 && cz >= 0 && cx < g.W && cz < g.H && v.y - g.Hh(cx, cz) > HeadClear) continue;
                if (ClearOfBlocked(g, x, z, IntrudeMargin)) return true;
            }
            return false;
        }

        /// <summary>True when no non-walkable cell (as a unit square) lies within r of sim point (x, z).</summary>
        static bool ClearOfBlocked(G g, double x, double z, double r)
        {
            int x0 = (int)Math.Floor(x - r), x1 = (int)Math.Floor(x + r), z0 = (int)Math.Floor(z - r), z1 = (int)Math.Floor(z + r);
            for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
            {
                if (MapGrid.IsWalkableType(g.T(cx, cz))) continue;
                double dx = Math.Max(0, Math.Max(cx - x, x - (cx + 1))), dz = Math.Max(0, Math.Max(cz - z, z - (cz + 1)));
                if (dx * dx + dz * dz < r * r) return false;
            }
            return true;
        }

        /// <summary>
        /// b15 (W03): where a bases piece goes when its authored pose would stand in walkable space. Tried in order: the
        /// authored pose turned with its site, the authored pose unturned (the shrine is turned 180 degrees for its breakables,
        /// which carries its gate posts and braziers onto the open north yard; unturned they stand on the Sim's yard wall
        /// cells by the hill bridge's gap), then the turned pose nudged up to 1 u in 8 directions. Null: nothing fits (the
        /// piece is left out and listed in WorldPlan.DroppedBases).
        /// </summary>
        static string Settle(G g, Vector3[] body, ref Vector3 p, ref Quaternion rot, Vector3 unturnedP, Quaternion unturnedRot, bool turned)
        {
            if (!Intrudes(g, Matrix4x4.TRS(p, rot, Vector3.one), body)) return "";
            if (turned && !Intrudes(g, Matrix4x4.TRS(unturnedP, unturnedRot, Vector3.one), body))
            {
                p = unturnedP;
                rot = unturnedRot;
                return "authored side (site turn undone for this piece)";
            }
            for (int ring = 1; ring <= 4; ring++)
            for (int k = 0; k < 8; k++)
            {
                double a = k * Math.PI / 4, d = ring * 0.25;
                var q = p + new Vector3((float)(Math.Cos(a) * d), 0f, (float)(Math.Sin(a) * d));
                if (Intrudes(g, Matrix4x4.TRS(q, rot, Vector3.one), body)) continue;
                p = q;
                return $"nudged {d:0.00} u";
            }
            return null;
        }

        // ------------------------------------------------------------------------------------------- b15 density
        /// <summary>
        /// b15 island geometry (WORLD-AUDIT #12 / W07, art direction 2.6 and 2.7): the base districts carried a median 94 small
        /// props and 18 to 28 lights per gameplay screen against 45 to 60 and 10 to 14. Deterministic thinning by the item's
        /// index in the district layout (both districts list the same items in the same order, so the two bases stay mirror
        /// images): dress clutter keeps a share per piece, the gate braziers go (the gate crystal lamps light the gates), one
        /// of each doubled gate lamp goes, and two of the seven wall braziers go with their ground light pools. Towers,
        /// gate posts, banners, the pad, the landmark and the weapon rack (the silhouette pieces) are never thinned.
        /// </summary>
        public static bool KeepDistrictItem(string piece, int index)
        {
            if (!ThinBases) return true;
            switch (piece)
            {
                case "cm_dress_barrel": return H32(index, piece.Length, 977) % 100 < 55;
                case "cm_dress_crate": return H32(index, piece.Length, 977) % 100 < 55;
                case "cm_dress_crate_small": return H32(index, piece.Length, 977) % 100 < 40;
                case "cm_dress_stakes": return H32(index, piece.Length, 977) % 100 < 67;
                case "cm_light_pool": return Array.IndexOf(DistrictPoolsKept, index) >= 0;
                default: return Array.IndexOf(DistrictItemsDropped, index) < 0;
            }
        }

        /// <summary>
        /// KeepDistrictItem for every item, then a dress piece stacked on another (authored 0.3 u or more up) is kept only
        /// while a kept piece under it (lower, within 0.6 u) still holds it up: thinning never leaves a crate in the air.
        /// </summary>
        public static bool[] DistrictKept(BasesItem[] items)
        {
            var kept = new bool[items.Length];
            for (int i = 0; i < items.Length; i++) kept[i] = items[i].piece != null && KeepDistrictItem(items[i].piece, i);
            for (int i = 0; i < items.Length; i++)
            {
                BasesItem a = items[i];
                if (!kept[i] || a.pos == null || a.pos.Length < 3 || a.pos[1] < 0.3f || !a.piece.StartsWith("cm_dress_", StringComparison.Ordinal)) continue;
                bool held = false;
                for (int j = 0; j < items.Length && !held; j++)
                {
                    BasesItem b = items[j];
                    if (j == i || !kept[j] || b.pos == null || b.pos.Length < 3 || b.pos[1] > a.pos[1] - 0.2f) continue;
                    float dx = a.pos[0] - b.pos[0], dz = a.pos[2] - b.pos[2];
                    held = dx * dx + dz * dz < 0.36f;
                }
                kept[i] = held;
            }
            return kept;
        }

        /// <summary>District layout indices left out: braziers 4 and 34 (wall), 63 to 103 (gates), gate lamps 70 and 102 (each
        /// 0.2 u from another lamp).</summary>
        static readonly int[] DistrictItemsDropped = { 4, 34, 63, 71, 79, 87, 95, 103, 70, 102 };
        /// <summary>The ground light pools of the five wall braziers kept (0, 2, 18, 46, 54; each pool is the item after it).</summary>
        static readonly int[] DistrictPoolsKept = { 1, 3, 19, 47, 55 };

        /// <summary>Small ground clutter thinned inside the base districts (and campfires dropped there).</summary>
        static readonly HashSet<string> CalmPieces = new HashSet<string>
        {
            "env_grass_clump", "env_flower_clump_a", "env_flower_clump_b", "env_mushrooms", "env_moss_rocks", "env_ruin_rubble",
            "env_edge_stones", "env_camp_sacks", "env_campfire", "env_pebbles", "env_grass_tuft", "env_flowers", "env_stump",
            "env_bush", "env_rocks", "env_fence",
        };
        /// <summary>The b15 base thinning on (off: the b14 density, for the before/after measurement in IslandGeometryTests).</summary>
        public static bool ThinBases = true;
        /// <summary>Radius around each pad treated as the base district, and the share of calm pieces kept there.</summary>
        public const double DistrictR = 15.0;
        public const int CalmKeepPct = 65;

        /// <summary>True when a placement made by the environment rules is left out of a base district (WORLD-AUDIT W07).</summary>
        static bool CalmDrop(MapDef map, WorldPlacement p)
        {
            if (!ThinBases || !CalmPieces.Contains(p.Piece) || map.Pads == null) return false;
            bool inBase = false;
            foreach (PadDef pd in map.Pads)
                if ((p.SimX - pd.X) * (p.SimX - pd.X) + (p.SimZ - pd.Z) * (p.SimZ - pd.Z) < DistrictR * DistrictR) { inBase = true; break; }
            if (!inBase) return false;
            if (p.Piece == "env_campfire") return true;
            return H32((int)Math.Floor(p.SimX), (int)Math.Floor(p.SimZ), 909) % 100 >= CalmKeepPct;
        }

        /// <summary>Removes the calm-dropped placements at index >= from (the order of the rest is kept).</summary>
        static void Calm(MapDef map, List<WorldPlacement> o, int from)
        {
            int w = from;
            for (int i = from; i < o.Count; i++)
            {
                if (CalmDrop(map, o[i])) continue;
                o[w++] = o[i];
            }
            o.RemoveRange(w, o.Count - w);
        }
    }
}
