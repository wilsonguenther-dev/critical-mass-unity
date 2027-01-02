using System;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View.Affordance;
using CriticalMass.Runtime.View.B13;
using CriticalMass.Runtime.View.WallDamage;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.View.Effects
{
    /// <summary>
    /// What hitting things looks like: chips off the face that was struck, back towards the striker; grit that lies at its foot for a
    /// while; a chipped spot on a built wall or a block; a wall that comes down away from the blow; earth thrown ahead of the digger and
    /// an edge that goes on crumbling; a foot that goes into a hole. Everything lives in the pools the other effects use (the stones
    /// share the 144 pieces of debris); only the chipped spots have a pool of their own, in the ground layer. No extra draw call.
    /// </summary>
    public sealed partial class FxScene
    {
        public const int MaxScars = 24, CostScar = 22;
        public const double ScarSeconds = 14, GritSeconds = 4, RubbleSeconds = 7;

        struct Scar { public double Born; public Vector3 P, N; public float Size; public uint Seed; public int Cell; public bool Deep; }

        readonly Scar[] _scars = new Scar[MaxScars];
        int _nsc;
        double[] _lift;

        void InitSolid()
        {
            for (int i = 0; i < MaxScars; i++) _scars[i].Born = double.NegativeInfinity;
            _lift = new double[_cap];
            StepDip.Clear();   // the last match's clock
        }

        public int ScarCount(double now) { int n = 0; foreach (Scar s in _scars) if (now - s.Born >= 0 && now - s.Born < S(ScarSeconds)) n++; return n; }

        /// <summary>A piece of debris with a way to go and a time to lie (AddChunk scatters all round and is gone in 1.6 s).</summary>
        void AddPiece(double t, Vector3 p, float spread, uint seed, uint k, byte mat, float scale, float speed, Vector3 way, double life)
        {
            ref Chunk c = ref _chunks[_nc++ % MaxChunks];
            Throw(ref c, t, p, spread, seed, k, scale, speed, way);
            c.Mat = mat;
            c.Type = 0;
            c.Life = c.Land == 2 ? c.TLand : S(life);
        }

        /// <summary>The face of a cell a blow along (dx, dz) lands on: one of four, out of the wall, in sim directions.</summary>
        public static void FaceOf(double dx, double dz, out double nx, out double nz)
        {
            bool alongX = Math.Abs(dx) >= Math.Abs(dz);
            nx = alongX ? (dx > 0 ? -1 : 1) : 0;
            nz = alongX ? 0 : dz > 0 ? -1 : 1;
        }

        static bool IsWood(int kind, byte cell) =>
            kind == PlayerReasons.StructureBarricade || kind == PlayerReasons.StructurePiece || kind == SolidAhead.Tree || kind == SolidAhead.Wood ||
            kind == PlayerReasons.StructureSolid && cell == Cell.Barricade;

        void SpawnStructureHit(ref FxEvent e, World w, double t, uint seed)
        {
            byte cell = CellAt(e.X, e.Z);
            bool own = e.A == LocalSeat.Actor, calm = FeelGate.ReduceMotion, wood = IsWood(e.B, cell), crystal = e.B == SolidAhead.Crystal, block = e.B == SolidAhead.Block || e.B == PlayerReasons.StructureBlock;
            bool hurt = e.Value > 0 && e.B != PlayerReasons.StructureSolid;
            bool low = cell == Cell.LowWall, round = e.B == SolidAhead.Pillar || e.B == SolidAhead.Tree || crystal;
            double top = Ground(e.X, e.Z);   // of a raised block: its upper side already
            double y = block ? top - 0.22 : low ? top + 0.34 : SolidAhead.ViewOnly(e.B) && e.B != SolidAhead.Pillar ? top + 0.55 : top + 0.85;
            FaceOf(e.DirX, e.DirZ, out double nx, out double nz);
            double px = e.X + nx * 0.5, pz = e.Z + nz * 0.5;
            if (round) { px = e.X - e.DirX * 0.35; pz = e.Z - e.DirZ * 0.35; }
            else if (e.A >= 0 && e.A < w.ActorCount)
            {
                // where on that face: across from where he stands
                double off = nx != 0 ? w.Z[e.A] - e.Z : w.X[e.A] - e.X;
                off = Math.Max(-0.34, Math.Min(0.34, off));
                if (nx != 0) pz += off; else px += off;
            }
            Vector3 face = W(px, y, pz), back = W(-e.DirX, 0, -e.DirZ);
            byte mat = wood ? (byte)1 : low || block ? (byte)4 : cell == Cell.Wall ? (byte)0 : WallStone;   // the Builder's stones are pale; a wall that gives has the stone it is built of

            int n = (hurt ? own ? 6 : 4 : own ? 4 : 2) / (calm ? 2 : 1);
            bool rock = !hurt && cell == Cell.Wall;   // nothing ever breaks it: hard sparks, and no stones that say it gives
            if (crystal || rock) n = 0;
            if (block && hurt && e.Extra <= 0) { BlockDown(ref e, t, top, mat, seed); return; }
            for (int k = 0; k < n; k++) AddPiece(t, face, 0.12f, seed, (uint)k, mat, hurt ? 0.55f : 0.45f, hurt ? 0.4f : 0.3f, back * 1.6f, own ? GritSeconds : 1.6);
            int sparks = rock && own && !calm ? 9 : own ? 5 : 3;
            for (int k = 0; k < sparks; k++) AddSpark(t, face, -e.DirX, -e.DirZ, seed, (uint)(k + 10), wood ? (byte)7 : crystal || hurt ? (byte)1 : rock || (k & 1) == 0 ? (byte)2 : (byte)7);
            if (!rock) AddPuff(t, face, seed, 34, hurt ? 0.38f : 0.3f, wood ? DustWood : DustMid, 1);
            if (hurt && own) AddBurst(t, face, 0.6f, 0, seed, Vector3.down, S(0.16));
            if (e.B == SolidAhead.Tree) Rustle(CellIndex(e.X, e.Z), t, seed);

            // the steps: the second lets stones go from the top, the last one smokes along its foot
            int step = hurt ? WorldReactions.StageOf(e.Extra) : 0;
            if (step >= 2)
                for (int k = 0; k < (calm ? 1 : step); k++) AddPiece(t + S(0.05 * k), W(e.X, y + 0.25, e.Z), 0.4f, seed, (uint)(k + 20), mat, 0.7f, 0.16f, W(e.DirX, 0, e.DirZ) * 0.7f, GritSeconds);
            if (step == 3)
                for (int k = 0; k < 3; k++) AddPuff(t + S(0.04 * k), W(px + nz * (k - 1) * 0.35, top + 0.1, pz + nx * (k - 1) * 0.35), seed, (uint)(k + 50), 0.26f, DustMid, PuffFoot);

            bool ruin = low && hurt && e.Extra < BuilderBlocks.BrokenUnder;   // the broken stone carries its own cracks
            if (ruin) ForgetScars(CellIndex(e.X, e.Z));
            if (!ruin && (low && !wood || block))
            {
                // on the upper rim, where he struck it: the match camera sees that from every side, the face only from two
                Vector3 rim = W(px - nx * 0.17, block ? top + 0.02 : top + WallView.ShortTop + 0.035, pz - nz * 0.17);
                AddScar(t, rim, W(nx, 0, nz), (own ? 0.23f : 0.17f) + (block ? 0.03f * step : 0f), Hash(seed, (uint)_nsc, 5u), CellIndex(e.X, e.Z), hurt);
                if (block && step == 3)   // about to fall: a second crack, right through its middle
                    AddScar(t, W(e.X + nx * 0.08, top + 0.02, e.Z + nz * 0.08), W(nx, 0, nz), 0.34f, Hash(seed, (uint)_nsc, 6u), CellIndex(e.X, e.Z), true);
            }
        }

        /// <summary>A level of a raised block comes down (sandbox setting): its stones go over the far edge, away from the blow. The ground is
        /// already one level lower; the earth and the dust are SpawnDig's.</summary>
        void BlockDown(ref FxEvent e, double t, double top, byte mat, uint seed)
        {
            ForgetScars(CellIndex(e.X, e.Z));
            int n = FeelGate.ReduceMotion ? 3 : 7;
            for (int k = 0; k < n; k++)
                AddPiece(t, W(e.X, top + 0.15 + 0.3 * k / n, e.Z), 0.4f, seed, (uint)(k + 30), mat, k % 3 == 0 ? 1.05f : 0.7f, 0.3f, W(e.DirX, 0, e.DirZ) * (1.9f + 0.3f * k), RubbleSeconds);
        }

        void AddScar(double t, Vector3 p, Vector3 n, float size, uint seed, int cell, bool deep)
        {
            ref Scar s = ref _scars[_nsc++ % MaxScars];
            s.Born = t; s.P = p; s.N = n; s.Size = size; s.Seed = seed; s.Cell = cell; s.Deep = deep;
        }

        /// <summary>The wall with these spots on it is gone.</summary>
        void ForgetScars(int cell) { for (int i = 0; i < MaxScars; i++) if (_scars[i].Cell == cell) _scars[i].Born = double.NegativeInfinity; }

        /// <summary>A chipped spot: a dark bite, a paler one in it, two short cracks out of it. 22 vertices, 16 triangles.</summary>
        void BuildScars(double now, FxMeshBuilder ground)
        {
            double life = S(ScarSeconds);
            for (int i = 0; i < MaxScars; i++)
            {
                ref Scar s = ref _scars[i];
                double age = now - s.Born;
                if (age < 0 || age >= life || !ground.Room(CostScar, 48)) continue;
                float fade = Mathf.Clamp01((float)((life - age) / (life * 0.25)));
                Vector3 side = Vector3.Cross(Vector3.up, s.N), rise = Vector3.up * 0.004f;
                float turn = R01(s.Seed, 1) * 6f;
                ground.Blob(s.P, side, s.N * 0.68f, s.Size, null, 6, turn, A(SlabDark, fade * 0.95f));
                ground.Blob(s.P + rise + s.N * (s.Size * 0.12f), side, s.N * 0.68f, s.Size * 0.62f, null, 6, turn + 0.5f, A(s.Deep ? SlabLight : SlabMid, fade * 0.9f));
                for (int k = 0; k < 2; k++)
                {
                    // two cracks, inwards from the rim
                    float a = (k == 0 ? 3.5f : 5.0f) + R01(s.Seed, (uint)(3 + k)) * 0.8f;
                    Vector3 along = side * Mathf.Cos(a) + s.N * Mathf.Sin(a), across = Vector3.Cross(Vector3.up, along) * 0.018f;
                    Color32 ink = A(Navy, fade * 0.8f);
                    ground.Quad(s.P + rise * 2f + along * (s.Size * 0.95f), along * (s.Size * 0.42f), across, ink, ink);
                }
            }
        }

        /// <summary>A barricade or a built wall is gone. Struck down it falls the way it was hit and lies there; timed out it sinks where
        /// it stood. A built stone wall falls as stone (it fell as planks).</summary>
        void SpawnWallDown(ref FxEvent e, World w, double t, uint seed)
        {
            int cell = CellIndex(e.X, e.Z);
            ForgetScars(cell);
            seed = Hash(seed, (uint)cell, 3u);   // three cells of a wall may go in one tick
            bool stone = StoneSlot(w, e.B), struck = (int)e.Value == Barricades.BarricadeDestroyed, calm = FeelGate.ReduceMotion;
            byte mat = stone ? (byte)4 : (byte)1;
            double h = Ground(e.X, e.Z);
            Vector3 way = Vector3.zero;
            if (struck)
            {
                double now = Time.unscaledTimeAsDouble;
                if (StructureHits.Latest(ReactKind.Barricade, 1, e.X, e.Z, 0.6, now, 1.0, out ReactPulse p) || StructureHits.Latest(ReactKind.Barricade, 0, e.X, e.Z, 0.6, now, 1.0, out p))
                    way = W(p.DirX, 0, p.DirZ);
            }
            int n = (struck ? 11 : 6) / (calm ? 2 : 1);
            for (int k = 0; k < n; k++)
            {
                // the top stones go first and furthest
                float high = 0.12f + 0.5f * k / n;
                AddPiece(t, W(e.X, h + high, e.Z), 0.42f, seed, (uint)k, mat, (stone ? 0.8f : 0.75f) * (k % 3 == 0 ? 1.35f : 0.85f), struck ? 0.36f : 0.12f, way * (1.2f + 2.6f * high), struck ? RubbleSeconds : 3);
            }
            for (int k = 0; k < 6; k++) AddPuff(t, W(e.X, h + 0.25, e.Z), seed, (uint)k + 20, struck ? 0.48f : 0.32f, stone ? DustMid : DustWood, 1);
        }

        /// <summary>A slot of the Builder's stone walls. His tall wall is drawn as a palisade, so that one is wood.</summary>
        static bool StoneSlot(World w, int slot) => slot >= 0 && w.Walls != null && w.Walls.Kind != null && slot >= w.Walls.BaseSlots && !WallView.WasTall(slot);

        /// <summary>After a dig: the edge goes on crumbling. Small bits come loose one by one and roll in.</summary>
        void Crumble(double t, double x, double z, byte mat, uint seed, int n)
        {
            if (FeelGate.ReduceMotion) return;
            for (int k = 0; k < n; k++)
            {
                int side = (int)(R01(seed, (uint)(k + 80)) * 4f) & 3;
                double ax = side == 0 ? 1 : side == 1 ? -1 : 0, az = side == 2 ? 1 : side == 3 ? -1 : 0, along = (R01(seed, (uint)(k + 90)) - 0.5) * 0.8;
                double when = t + S(0.3 + 0.32 * k + 0.2 * R01(seed, (uint)(k + 95)));
                Vector3 p = W(x + ax * 0.52 + az * along, Ground(x + ax, z + az) + 0.06, z + az * 0.52 + ax * along);
                AddPiece(when, p, 0f, seed, (uint)(k + 70), mat, 0.42f, 0.03f, W(-ax, 0, -az) * 1.1f, 1.4);
                if ((k & 1) == 0) AddPuff(when, p, seed, (uint)(k + 60), 0.16f, DustMid, PuffFoot, -ax, -az);
            }
        }

        /// <summary>The way the earth flies: ahead of a digger who stands by, and all round for a blast.</summary>
        static Vector3 DigWay(ref FxEvent e, World w)
        {
            if (e.A < 0 || e.A >= w.ActorCount || w.Actors[e.A].Cls == ClassId.Demolitions) return Vector3.zero;
            double dx = e.X - w.X[e.A], dz = e.Z - w.Z[e.A], d = Math.Sqrt(dx * dx + dz * dz);
            return d > 0.2 && d < 3.5 ? W(dx / d, 0, dz / d) : Vector3.zero;
        }

        /// <summary>Once per tick and actor who moved (OnTickState): down a level means earth from the edge he left and a dip.</summary>
        void StepLevels(World w, int i, double x, double z, double dirX, double dirZ, double t)
        {
            double was = _lift[i], now = CriticalMass.Runtime.GroundHeight.LiftU(_map, x, z);
            _lift[i] = now;
            if (was - now < 0.2 || w.Actors[i].AirLen > 0) return;
            StepIn(i, x, z, dirX, dirZ, was - now, t, Hash((uint)w.Tick, (uint)i, 0x61u));
        }

        void StepIn(int id, double x, double z, double dirX, double dirZ, double drop, double t, uint seed)
        {
            double h = Ground(x, z);
            byte mat = ChunkOf(GroundKinds.At(_map, x, z));
            for (int k = 0; k < 3; k++) AddPuff(t, W(x, h + 0.08, z), seed, (uint)k, 0.3f, DustMid, PuffFoot, k == 0 ? dirX : 0, k == 0 ? dirZ : 0);
            int n = FeelGate.ReduceMotion ? 1 : 3;
            for (int k = 0; k < n; k++) AddPiece(t, W(x - dirX * 0.45, h + drop, z - dirZ * 0.45), 0.25f, seed, (uint)k, mat, 0.45f, 0.06f, W(dirX, 0, dirZ) * 0.9f, 1.6);
            StepDip.Start(id, t, drop, S(StepDip.Seconds));
        }

        /// <summary>The ground went from under him and he climbed out beside it (SimEventType.Fall: B = the cell, (X, Z) = where he stands now).</summary>
        void SpawnFall(ref FxEvent e, World w, double t, uint seed)
        {
            StepIn(e.A, e.X, e.Z, 0, 0, 0.9, t, seed);
            if (e.B < 0) return;
            double x = e.B % _map.Width + 0.5, z = e.B / _map.Width + 0.5, h = Ground(x, z);
            for (int k = 0; k < 4; k++) AddPuff(t, W(x, h + 0.1, z), seed, (uint)(k + 10), 0.42f, DustMid, 1);
            Crumble(t - S(0.25), x, z, ChunkOf(DigStuff(x, z)), seed, 4);
        }
    }
}
