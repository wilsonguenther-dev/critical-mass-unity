using System;
using CriticalMass.Runtime.View.Effects;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;

namespace CriticalMass.Runtime.View.Reactions
{
    /// <summary>
    /// What a match leaves on the ground, as one small RGBA map over the whole island (GroundPaint owns the texture; CMBattleMarks.hlsl
    /// turns the numbers into torn grass, scuffed stone and scratched planks, so a mark fits whatever it lies on):
    /// <list type="bullet">
    /// <item>R wear: trodden ways, grass torn where people fight, the grooves of a heavy load. It adds up and grows back very slowly.</item>
    /// <item>G scorch, B cracks (how broken the ground is, along the lines a blow sends out; the shader draws the lines themselves, sharp at any size of map), A dents and rims (0.5 = flat).</item>
    /// </list>
    /// G, B and A belong to marks: two fixed lists, the big ones (slams, blasts) and the small ones (hard blows, falls). When a list is
    /// full its oldest mark fades. A blow on a mark that is already there makes that one deeper. Everything is made when the world is; a
    /// match allocates nothing. View only, and plain C#: nothing here needs a running engine, so the tests and the drawings use this very code.
    /// </summary>
    public sealed class BattleMarks
    {
        public enum Kind : byte { Slam, Blast, Crack, Dent }

        /// <summary>How worn each thing may make the ground, 0..1: a path never looks like a battlefield, a battlefield never like a groove.</summary>
        public const float PathCap = 0.52f, FightCap = 0.80f, GrooveCap = 0.97f;
        /// <summary>A load this big leaves grooves (units; where CarriedLoads ties more round his hips).</summary>
        public const int HeavyLoad = 36;
        /// <summary>Ground covered between two steps, u, and seconds for a full regrowth of one 255th.</summary>
        public const float Stride = 0.45f, RegrowSeconds = 5f, FadeSeconds = 4f;
        const int Spare = 6, BigSegs = 64, SmallSegs = 12, SegSize = 6;
        /// <summary>How far beside a crack's way the ground is broken, u.</summary>
        public const float Fall = 0.50f;
        /// <summary>Towards the day's light, on the map (sim x, z): which side of a dent is bright.</summary>
        public static readonly Vector2 Light = new Vector2(0f, 1f);

        struct Mark
        {
            public bool Used, Dying;
            public Kind Kind;
            public float X, Z, R, Power, Show, DirX, DirZ;
            public uint Seed;
            public int Born, Segs;
        }

        public readonly int Cols, Rows, PerUnit, BigMax, SmallMax;
        /// <summary>The map, rows from sim z 0.</summary>
        public readonly byte[] Pixels;
        /// <summary>Pixels changed since the flag was last taken down; Urgent: something big happened, show it now.</summary>
        public bool Changed, Urgent;

        readonly MapDef _map;
        readonly byte[] _cells;
        readonly Mark[] _marks;
        readonly float[] _segs;
        readonly float[] _px, _pz;
        readonly bool[] _has;
        int _regrowAt, _scanAt, _tick;
        float _regrow, _hz = 30f;

        public BattleMarks(MapDef map, int perUnit, int bigMax, int smallMax, int actors, double hz)
        {
            _map = map;
            PerUnit = perUnit;
            BigMax = bigMax;
            SmallMax = smallMax;
            _hz = hz > 0 ? (float)hz : 30f;
            Cols = map.Width * perUnit;
            Rows = map.Height * perUnit;
            Pixels = new byte[Cols * Rows * 4];
            for (int i = 3; i < Pixels.Length; i += 4) Pixels[i] = 128;
            _cells = (byte[])map.Cells.Clone();
            _marks = new Mark[bigMax + Spare + smallMax + Spare];
            _segs = new float[((bigMax + Spare) * BigSegs + (smallMax + Spare) * SmallSegs) * SegSize];
            _px = new float[actors];
            _pz = new float[actors];
            _has = new bool[actors];
            Changed = true;
        }

        /// <summary>Marks there now, without those that are fading.</summary>
        public int Count(bool big)
        {
            int n = 0;
            for (int i = big ? 0 : BigMax + Spare, e = big ? BigMax + Spare : _marks.Length; i < e; i++) if (_marks[i].Used && !_marks[i].Dying) n++;
            return n;
        }

        // ------------------------------------------------------------------ what happens

        /// <summary>A blow, a blast, a landing. hard = stone or planks under it (they crack; earth is dented).</summary>
        public void Force(in WorldForce f, bool hard)
        {
            _tick = Math.Max(_tick, f.Tick);
            switch (f.Source)
            {
                case ForceSource.HitLight: Rub(f.X, f.Z, 0.60f, 13f, 0.62f); return;
                case ForceSource.Block: Rub(f.X, f.Z, 0.50f, 8f, 0.55f); return;
                case ForceSource.HitHeavy:
                    Rub(f.X, f.Z, 0.80f, 24f, 0.70f);
                    if ((f.Seed & 1) == 0) Add(hard ? Kind.Crack : Kind.Dent, f.X, f.Z, 0.62f, 0.7f, f.DirX, f.DirZ, f.Seed);
                    return;
                case ForceSource.HitCritical:
                    Rub(f.X, f.Z, 0.95f, 34f, 0.76f);
                    Add(hard ? Kind.Crack : Kind.Dent, f.X, f.Z, 0.85f, 0.9f, f.DirX, f.DirZ, f.Seed);
                    return;
                case ForceSource.Death:
                {
                    // He slides a little way, and lies there.
                    float far = Mathf.Min(1.1f, 0.45f * ForceTable.LaunchDistance(f.Tier, f.Other)), x = f.X + f.DirX * far, z = f.Z + f.DirZ * far;
                    if (!Ground(x, z)) { x = f.X; z = f.Z; }
                    Groove(f.X, f.Z, x, z, 0.16f, 0.74f);
                    Rub(x, z, 0.95f, 38f, FightCap);
                    Add(Kind.Dent, x, z, 0.78f, 1f, f.DirX, f.DirZ, f.Seed);
                    return;
                }
                case ForceSource.KaijuMelee:
                    Rub(f.X, f.Z, 1.45f, 48f, FightCap);
                    Add(hard ? Kind.Crack : Kind.Dent, f.X, f.Z, 1.25f, 1f, f.DirX, f.DirZ, f.Seed);
                    return;
                case ForceSource.KaijuStep: Rub(f.X, f.Z, 0.45f + 0.15f * f.Radius, 20f, 0.66f); return;
                case ForceSource.Land:
                    Rub(f.X, f.Z, 0.55f, 14f, 0.60f);
                    if (f.Strength > 0.5f) Add(Kind.Dent, f.X, f.Z, 0.5f, 0.55f, 0f, 0f, f.Seed);
                    return;
                case ForceSource.WallBreak:
                case ForceSource.BarricadeBreak: Rub(f.X, f.Z, 1.3f, 80f, 0.72f); return;
                case ForceSource.Hatch: Add(Kind.Slam, f.X, f.Z, 2.6f, 0.9f, 0f, 0f, f.Seed); return;
                case ForceSource.KaijuSlam: Slam(f.X, f.Z, f.Radius / 1.15f, f.Seed); return;
                case ForceSource.Explosion:
                {
                    float r = f.Radius / 1.7f;
                    if (f.Shock >= FxScene.TraumaPeak(ExplosionKind.KaijuSlam)) { Slam(f.X, f.Z, r, f.Seed); return; }
                    Rub(f.X, f.Z, Mathf.Clamp(0.75f * r, 1f, 2.2f), 110f, 0.74f);
                    if (f.Shock <= FxScene.TraumaPeak(ExplosionKind.WallBreak)) return;   // a wall coming down burns nothing
                    Add(Kind.Blast, f.X, f.Z, Mathf.Clamp(0.5f * r, 0.85f, 1.35f), 1f, 0f, 0f, f.Seed);
                    return;
                }
            }
        }

        void Slam(float x, float z, float r, uint seed)
        {
            r = Mathf.Clamp(0.82f * r, 1.2f, 4.6f);
            Rub(x, z, 0.42f * r, 60f, 0.72f);
            Add(Kind.Slam, x, z, r, 1f, 0f, 0f, seed);
        }

        /// <summary>Once a tick: who walks where, what was dug or built, what grows back, what fades.</summary>
        public void Tick(World w)
        {
            _tick = w.Tick;
            int n = Math.Min(w.ActorCount, _px.Length);
            for (int i = 0; i < n; i++)
            {
                Actor a = w.Actors[i];
                Step(i, (float)w.X[i], (float)w.Z[i], a.Alive && a.AirLen <= 0, a.CarryAmount);
            }
            Dug();
            Regrow();
            Fade();
        }

        /// <summary>One fighter's place this tick.</summary>
        public void Step(int i, float x, float z, bool onFoot, int load)
        {
            if (!onFoot) { _has[i] = false; return; }
            if (!_has[i]) { _px[i] = x; _pz[i] = z; _has[i] = true; return; }
            float dx = x - _px[i], dz = z - _pz[i], d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d < Stride) return;
            if (d < 3f)
            {
                Rub(x, z, 0.62f, 5f, PathCap);
                if (load >= HeavyLoad)
                {
                    // Two grooves behind him, as wide apart as the load.
                    float sx = -dz / d * 0.27f, sz = dx / d * 0.27f, cap = Mathf.Min(GrooveCap, 0.80f + 0.002f * load);
                    Groove(_px[i] + sx, _pz[i] + sz, x + sx, z + sz, 0.05f, cap);
                    Groove(_px[i] - sx, _pz[i] - sz, x - sx, z - sz, 0.05f, cap);
                }
            }
            _px[i] = x;
            _pz[i] = z;
        }

        /// <summary>A few cells a tick, all of them about every second: loose earth round a new hole, a bare patch where one was filled.</summary>
        void Dug()
        {
            byte[] now = _map.Cells;
            for (int k = 0; k < 270; k++)
            {
                int c = _scanAt++;
                if (_scanAt >= _cells.Length) _scanAt = 0;
                byte was = _cells[c], is1 = now[c];
                if (was == is1) continue;
                _cells[c] = is1;
                float x = c % _map.Width + 0.5f, z = c / _map.Width + 0.5f;
                bool crack = was == Cell.BreakableIntact && is1 == Cell.BreakableCracked;
                if (crack) continue;
                if (was == Cell.Void && is1 == Cell.Floor) Rub(x, z, 0.85f, 400f, 0.72f);
                Rub(x, z, 1.15f, 90f, 0.66f);
            }
        }

        void Regrow()
        {
            _regrow += Cols * Rows / (RegrowSeconds * _hz);
            int n = (int)_regrow;
            _regrow -= n;
            for (int k = 0; k < n; k++)
            {
                if (Pixels[_regrowAt * 4] > 0) Pixels[_regrowAt * 4]--;
                if (++_regrowAt >= Cols * Rows) _regrowAt = 0;
            }
            Changed = true;
        }

        void Fade()
        {
            if (_tick % 12 != 0) return;
            for (int i = 0, left = 2; i < _marks.Length && left > 0; i++)   // two at a time: drawing a place anew is the dearest thing here
            {
                int k = (i + _tick / 12) % _marks.Length;
                if (!_marks[k].Used || !_marks[k].Dying) continue;
                _marks[k].Show -= 12f / (FadeSeconds * _hz);
                if (_marks[k].Show <= 0f) _marks[k].Used = false;
                Redraw(_marks[k]);
                left--;
            }
        }

        // ------------------------------------------------------------------ wear

        static float Rough(int i, int j) => ((uint)(i * 73856093 ^ j * 19349663) * 2654435761u >> 24) / 255f;

        bool Ground(float x, float z)
        {
            int cx = (int)Mathf.Floor(x), cz = (int)Mathf.Floor(z);
            if (cx < 0 || cz < 0 || cx >= _map.Width || cz >= _map.Height) return false;
            byte c = _map.Cells[cz * _map.Width + cx];
            return c == Cell.Floor || c == Cell.Bridge || c == Cell.BreakableDestroyed;
        }

        /// <summary>A round touch of wear: most in the middle, a little uneven, never over cap.</summary>
        void Rub(float x, float z, float r, float add, float cap)
        {
            float top = cap * 255f;
            int i0 = Math.Max(0, (int)((x - r) * PerUnit)), i1 = Math.Min(Cols - 1, (int)((x + r) * PerUnit));
            int j0 = Math.Max(0, (int)((z - r) * PerUnit)), j1 = Math.Min(Rows - 1, (int)((z + r) * PerUnit));
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                float dx = (i + 0.5f) / PerUnit - x, dz = (j + 0.5f) / PerUnit - z, k = 1f - (dx * dx + dz * dz) / (r * r);
                if (k <= 0f) continue;
                int at = (j * Cols + i) * 4;
                float v = Pixels[at];
                if (v >= top) continue;
                float rough = Rough(i, j);
                Pixels[at] = (byte)Math.Min(top, v + add * k * (0.8f + 0.4f * rough) + Rough(i + _tick, j));
            }
            Changed = true;
        }

        /// <summary>A line pressed into the ground at once, half u wide at most.</summary>
        void Groove(float ax, float az, float bx, float bz, float half, float cap)
        {
            float soft = 1.25f / PerUnit, r = half + soft;
            int i0 = Math.Max(0, (int)((Math.Min(ax, bx) - r) * PerUnit)), i1 = Math.Min(Cols - 1, (int)((Math.Max(ax, bx) + r) * PerUnit));
            int j0 = Math.Max(0, (int)((Math.Min(az, bz) - r) * PerUnit)), j1 = Math.Min(Rows - 1, (int)((Math.Max(az, bz) + r) * PerUnit));
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                float k = Mathf.Clamp01(1f - (Off((i + 0.5f) / PerUnit, (j + 0.5f) / PerUnit, ax, az, bx, bz, out _) - half) / soft);
                int at = (j * Cols + i) * 4, v = (int)(k * cap * 255f);
                if (v > Pixels[at]) Pixels[at] = (byte)v;
            }
            Changed = true;
        }

        static float Off(float x, float z, float ax, float az, float bx, float bz, out float t)
        {
            float dx = bx - ax, dz = bz - az, l = dx * dx + dz * dz;
            t = l < 1e-8f ? 0f : Mathf.Clamp01(((x - ax) * dx + (z - az) * dz) / l);
            float ex = x - ax - dx * t, ez = z - az - dz * t;
            return Mathf.Sqrt(ex * ex + ez * ez);
        }

        // ------------------------------------------------------------------ marks

        void Add(Kind kind, float x, float z, float r, float power, float dirX, float dirZ, uint seed)
        {
            bool big = kind <= Kind.Blast;
            int from = big ? 0 : BigMax + Spare, to = big ? BigMax + Spare : _marks.Length, free = -1, oldest = -1, live = 0;
            for (int i = from; i < to; i++)
            {
                ref Mark m = ref _marks[i];
                if (!m.Used) { if (free < 0) free = i; continue; }
                if (m.Dying) continue;
                float dx = m.X - x, dz = m.Z - z, near = 0.75f * Mathf.Max(r, m.R);
                if (m.Kind == kind && dx * dx + dz * dz < near * near)
                {
                    m.Power = Mathf.Min(1f, Mathf.Max(m.Power, power) + 0.15f);
                    m.Born = _tick;
                    Redraw(m);
                    Urgent |= big;
                    return;
                }
                live++;
                if (oldest < 0 || m.Born < _marks[oldest].Born) oldest = i;
            }
            if (live >= (big ? BigMax : SmallMax)) _marks[oldest].Dying = true;
            if (free < 0)
            {
                // Everything is taken and fading: the one that is nearly gone goes at once.
                for (int i = from; i < to; i++) if (_marks[i].Dying && (free < 0 || _marks[i].Show < _marks[free].Show)) free = i;
                Mark gone = _marks[free];
                _marks[free].Used = false;
                Redraw(gone);
            }
            ref Mark n = ref _marks[free];
            n = new Mark { Used = true, Kind = kind, X = x, Z = z, R = r, Power = power, Show = 1f, DirX = dirX, DirZ = dirZ, Seed = seed, Born = _tick };
            if (kind == Kind.Slam || kind == Kind.Crack) n.Segs = Split(free, n);
            Draw(free, 0, 0, Cols - 1, Rows - 1);
            Changed = true;
            Urgent |= big;
        }

        int SegBase(int i) => (i < BigMax + Spare ? i * BigSegs : (BigMax + Spare) * BigSegs + (i - BigMax - Spare) * SmallSegs) * SegSize;
        static float R01(uint seed, int k) => (WorldForceBus.Hash(seed, (uint)k, 77u) >> 8) / 16777216f;

        /// <summary>The lines of a crack: main ones that run out, bend and thin, a fork on each of a slam's, and pieces of a ring between them.</summary>
        int Split(int slot, in Mark m)
        {
            bool big = m.Kind == Kind.Slam;
            int rays = big ? 9 : 4, steps = big ? 4 : 2, n = 0, at = SegBase(slot);
            float turn = R01(m.Seed, 1) * 6.2832f, wide = big ? 1f : 0.85f;
            for (int k = 0; k < rays; k++)
            {
                float a = turn + (k + 0.55f * (R01(m.Seed, 10 + k) - 0.5f)) * 6.2832f / rays, len = m.R * (0.62f + 0.38f * R01(m.Seed, 30 + k));
                float x = m.X + Mathf.Cos(a) * 0.10f * m.R, z = m.Z + Mathf.Sin(a) * 0.10f * m.R;
                for (int s = 0; s < steps; s++)
                {
                    float b = a + (R01(m.Seed, 50 + k * 8 + s) - 0.5f) * 1.1f, d = len / steps;
                    float nx = x + Mathf.Cos(b) * d, nz = z + Mathf.Sin(b) * d;
                    if (!Ground(nx, nz)) break;   // never over the edge and on again on the other side
                    Seg(at, ref n, x, z, nx, nz, wide * (1f - (float)s / steps), wide * (1f - (s + 1f) / steps));
                    if (big && s == 1)
                    {
                        float c = b + (R01(m.Seed, 90 + k) < 0.5f ? -0.8f : 0.8f), fx = nx + Mathf.Cos(c) * d * 0.8f, fz = nz + Mathf.Sin(c) * d * 0.8f;
                        if (Ground(fx, fz)) Seg(at, ref n, nx, nz, fx, fz, wide * 0.5f, 0f);
                    }
                    x = nx;
                    z = nz;
                }
            }
            if (!big) return n;
            for (int k = 0; k < rays; k++)
            {
                if (R01(m.Seed, 120 + k) < 0.25f) continue;
                float a = turn + k * 6.2832f / rays, b = a + 4.4f / rays, r0 = m.R * (0.40f + 0.10f * R01(m.Seed, 130 + k)), r1 = m.R * (0.40f + 0.10f * R01(m.Seed, 140 + k));
                float x0 = m.X + Mathf.Cos(a) * r0, z0 = m.Z + Mathf.Sin(a) * r0, x1 = m.X + Mathf.Cos(b) * r1, z1 = m.Z + Mathf.Sin(b) * r1;
                if (Ground(x0, z0) && Ground(x1, z1)) Seg(at, ref n, x0, z0, x1, z1, wide * 0.55f, wide * 0.35f);
            }
            return n;
        }

        void Seg(int at, ref int n, float ax, float az, float bx, float bz, float wa, float wb)
        {
            int k = at + n++ * SegSize;
            _segs[k] = ax; _segs[k + 1] = az; _segs[k + 2] = bx; _segs[k + 3] = bz; _segs[k + 4] = wa; _segs[k + 5] = wb;
        }

        float Reach(in Mark m) => (m.Kind == Kind.Slam ? 1.15f : m.Kind == Kind.Crack ? 1.25f : 1.55f) * m.R + Fall;

        void Redraw(Mark m)
        {
            float r = Reach(m);
            int i0 = Math.Max(0, (int)((m.X - r) * PerUnit)), i1 = Math.Min(Cols - 1, (int)((m.X + r) * PerUnit));
            int j0 = Math.Max(0, (int)((m.Z - r) * PerUnit)), j1 = Math.Min(Rows - 1, (int)((m.Z + r) * PerUnit));
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                int at = (j * Cols + i) * 4;
                Pixels[at + 1] = 0;
                Pixels[at + 2] = 0;
                Pixels[at + 3] = 128;
            }
            for (int k = 0; k < _marks.Length; k++) if (_marks[k].Used) Draw(k, i0, j0, i1, j1);
            Changed = true;
        }

        void Draw(int slot, int ci0, int cj0, int ci1, int cj1)
        {
            Mark m = _marks[slot];
            float r = Reach(m), p = m.Power * m.Show;
            int i0 = Math.Max(ci0, (int)((m.X - r) * PerUnit)), i1 = Math.Min(ci1, (int)((m.X + r) * PerUnit));
            int j0 = Math.Max(cj0, (int)((m.Z - r) * PerUnit)), j1 = Math.Min(cj1, (int)((m.Z + r) * PerUnit));
            if (i0 > i1 || j0 > j1) return;
            if (m.Kind == Kind.Slam || m.Kind == Kind.Crack) Lines(slot, m, p, i0, j0, i1, j1);
            // The hollow in its middle is much smaller than what it cracked.
            r = m.Kind == Kind.Slam || m.Kind == Kind.Crack ? 0.72f * m.R : r;
            i0 = Math.Max(i0, (int)((m.X - r) * PerUnit)); i1 = Math.Min(i1, (int)((m.X + r) * PerUnit));
            j0 = Math.Max(j0, (int)((m.Z - r) * PerUnit)); j1 = Math.Min(j1, (int)((m.Z + r) * PerUnit));
            float s1 = R01(m.Seed, 3) * 6.28f, s2 = R01(m.Seed, 4) * 6.28f;
            // A body's dent is long the way it fell; the others are round.
            bool body = m.Kind == Kind.Dent && m.DirX * m.DirX + m.DirZ * m.DirZ > 0.25f;
            float bowl = m.Kind == Kind.Slam ? 0.34f * m.R : m.Kind == Kind.Blast ? 1.12f * m.R : m.Kind == Kind.Crack ? 0.40f * m.R : 0.85f * m.R;
            float deep = m.Kind == Kind.Blast ? 0.60f : m.Kind == Kind.Dent ? 0.55f : 0.40f;
            for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                float dx = (i + 0.5f) / PerUnit - m.X, dz = (j + 0.5f) / PerUnit - m.Z, ex = dx, ez = dz;
                if (body)
                {
                    float along = dx * m.DirX + dz * m.DirZ, side = -dx * m.DirZ + dz * m.DirX;
                    ex = along * 0.85f;
                    ez = side * 1.55f;
                }
                float d = Mathf.Sqrt(ex * ex + ez * ez);
                if (d > bowl * 1.6f && m.Kind != Kind.Blast) continue;
                float a = Mathf.Atan2(ez, ex), lumps = 1f + 0.10f * Mathf.Sin(3f * a + s1) + 0.07f * Mathf.Sin(5f * a + s2) + 0.05f * Mathf.Sin(9f * a + s1 * 2f);
                int at = (j * Cols + i) * 4;
                if (m.Kind == Kind.Blast)
                {
                    float burnt = Mathf.Clamp01(1.35f * (1f - d / (m.R * 1.25f * lumps))) * p;
                    Pixels[at + 1] = (byte)Math.Max(Pixels[at + 1], (int)(burnt * 255f));
                }
                float t = d / (bowl * lumps);
                if (t >= 1.45f || d < 1e-4f) continue;
                // Inside, the wall towards the light is in shade; the rim beyond it is the other way round.
                float lean = (dx * Light.x + dz * Light.y) / Mathf.Max(1e-4f, Mathf.Sqrt(dx * dx + dz * dz));
                float shade = t < 1f ? -lean * Mathf.Sin(Mathf.PI * t * t) : 0.45f * lean * Mathf.Sin(Mathf.PI * (t - 1f) / 0.45f);
                Pixels[at + 3] = (byte)Mathf.Clamp(Pixels[at + 3] + shade * deep * p * 127f, 1f, 255f);
            }
        }

        void Lines(int slot, in Mark m, float p, int ci0, int cj0, int ci1, int cj1)
        {
            int at = SegBase(slot);
            for (int k = 0; k < m.Segs; k++)
            {
                int q = at + k * SegSize;
                float ax = _segs[q], az = _segs[q + 1], bx = _segs[q + 2], bz = _segs[q + 3], wa = _segs[q + 4], wb = _segs[q + 5], r = Fall;
                int i0 = Math.Max(ci0, (int)((Math.Min(ax, bx) - r) * PerUnit)), i1 = Math.Min(ci1, (int)((Math.Max(ax, bx) + r) * PerUnit));
                int j0 = Math.Max(cj0, (int)((Math.Min(az, bz) - r) * PerUnit)), j1 = Math.Min(cj1, (int)((Math.Max(az, bz) + r) * PerUnit));
                for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    float d = Off((i + 0.5f) / PerUnit, (j + 0.5f) / PerUnit, ax, az, bx, bz, out float t);
                    int v = (int)(255f * p * Mathf.Lerp(wa, wb, t) * Mathf.Clamp01(1.25f * (1f - d / Fall))), o = (j * Cols + i) * 4 + 2;
                    if (v > Pixels[o]) Pixels[o] = (byte)v;
                }
            }
        }
    }
}
