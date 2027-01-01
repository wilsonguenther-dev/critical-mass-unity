using System;
using System.Collections.Generic;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>DemoHooks.Breaks.TouchFaces: a swing counts on a wall, a crate or a raised block where it touches it, and nowhere else does
    /// anything change.</summary>
    public sealed class WallTouchTests
    {
        const int Cx = 20, Cz = 20;
        World _w;
        double _range, _cosHalf, _half, _body;
        static readonly ClassId[] Classes = { ClassId.Warrior, ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer };

        /// <summary>The player alone on a bare, level map.</summary>
        void Bare(ClassId cls, bool touch = true)
        {
            _w = DemoKit.Sandbox(7, cls, c => c.Depth.Demo.Breaks.TouchFaces = touch);
            for (int j = 1; j < _w.ActorCount; j++) { _w.Actors[j].Alive = false; _w.Actors[j].RespawnIn = 1e9; _w.MeatDropped[j] = 1; _w.X[j] = _w.PrevX[j] = -50; }
            foreach (ResourceNode n in _w.Nodes) n.X = -50;
            for (int i = 0; i < _w.Map.Cells.Length; i++) { _w.Map.Cells[i] = Cell.Floor; _w.Map.Lift[i] = 0; _w.Map.WallHp[i] = 0; }
            _w.GridVersion++;
            _w.Tick = 1000;
            ClassConfig c0 = _w.Config.Class(cls);
            _range = c0.AttackRange; _half = c0.AttackArcDeg / 2 * Math.PI / 180; _cosHalf = Math.Cos(_half); _body = c0.Radius;
        }

        TeamId Theirs => _w.Actors[0].Team == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;

        void Put(double x, double z)
        {
            Actor a = _w.Actors[0];
            a.Alive = true; a.SpawnProtect = 0; a.StandUp = 0; a.AirLen = 0; a.AttackCd = 0; a.SwingPending = false; a.HitStunTicks = 0;
            _w.X[0] = _w.PrevX[0] = x; _w.Z[0] = _w.PrevZ[0] = z; _w.Vx[0] = _w.Vz[0] = 0;
        }

        Barricade Wall(int slot, int cx, int cz, TeamId team)
        {
            Barricade b = _w.Barricades[slot];
            b.Active = true; b.Owner = 1; b.Team = team; b.Cx = cx; b.Cz = cz; b.Hp = 1000; b.Ttl = 1000; b.PrevCell = Cell.Floor;
            MapGrid.SetCell(_w, cx, cz, Cell.Barricade);
            return b;
        }

        /// <summary>One press along a direction; what it hit that gave way a little.</summary>
        List<SimEvent> Swing(double dir)
        {
            int from = _w.EventHead;
            InputFrame f = DemoKit.Still();
            f.AimX = _w.X[0] + 9 * Math.Cos(dir); f.AimZ = _w.Z[0] + 9 * Math.Sin(dir);
            DemoKit.Run(_w, 12, f);   // he turns first
            f.Attack = true; DemoKit.Run(_w, 2, f);
            f.Attack = false; DemoKit.Run(_w, 40, f);
            var got = new List<SimEvent>();
            for (int e = from; e < _w.EventHead; e++)
            {
                SimEvent x = _w.Events[e % _w.Events.Length];
                if (x.Type == SimEventType.StructureHit && x.A == 0 && x.Value > 0) got.Add(x);
            }
            return got;
        }

        bool Touch(double ax, double az, double dir, int cx, int cz) =>
            DemoHooks.Touches(_w, ax, az, Math.Cos(dir), Math.Sin(dir), _range, _cosHalf, cx, cz, DemoHooks.GroundUnder(_w, ax, az), out _);

        // ---------------------------------------------------------------- the rule in the match

        [Test]
        public void EveryClassReachesTheFaceOfEveryKindAndNoFurther([Values(ClassId.Warrior, ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer)] ClassId cls)
        {
            foreach (bool touch in new[] { true, false })
                foreach (string what in new[] { "own wall", "their wall", "block" })
                    foreach (double gap in new[] { -0.06, 0.06 })
                    {
                        Bare(cls, touch);
                        if (what == "block") TerrainHeight.SetLift(_w, Cz * _w.Map.Width + Cx, 1); else Wall(0, Cx, Cz, what == "own wall" ? _w.Actors[0].Team : Theirs);
                        _w.Demolitions.TntReadyTick[0] = int.MaxValue;   // her own bar, not her throw
                        Put(Cx - _range - gap, Cz + 0.5);
                        Assert.AreEqual(touch && gap < 0 ? 1 : 0, Swing(0).Count, $"{cls}, {what}, {gap:+0.00;-0.00} from his reach, touch {touch}");
                    }
        }

        [Test]
        public void OnlyTheFirstOfTwoWallsIsStruckAndABlockShieldsToo([Values(ClassId.Warrior, ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer)] ClassId cls)
        {
            Bare(cls);
            Barricade front = Wall(0, Cx, Cz, Theirs), back = Wall(1, Cx + 1, Cz, Theirs);
            _w.Demolitions.TntReadyTick[0] = int.MaxValue;
            for (int d = -4; d <= 4; d++)
            {
                Put(Cx - 0.5, Cz + 0.5);
                Swing(d * Math.PI / 18);
            }
            Assert.Less(front.Hp, 1000);
            Assert.AreEqual(1000, back.Hp, "the one behind it");

            Bare(cls);
            _w.Config.Depth.Demo.Breaks.BlockHits = 200;
            TerrainHeight.SetLift(_w, Cz * _w.Map.Width + Cx, 1);
            back = Wall(1, Cx + 1, Cz, Theirs);
            _w.Demolitions.TntReadyTick[0] = int.MaxValue;
            Put(Cx - 0.46, Cz + 0.5);
            List<SimEvent> got = Swing(0);
            Assert.AreEqual(1, got.Count);
            Assert.AreEqual(PlayerReasons.StructureBlock, got[0].B);
            Assert.AreEqual(1000, back.Hp, "a raised block is as good as a wall");
        }

        /// <summary>From anywhere before a row of five: one square at most more than without the rule, never one fewer, and never none when
        /// the weapon touches stone.</summary>
        [Test]
        public void OnlyTheNearestSquareCountsByItsFace([Values(ClassId.Warrior, ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer)] ClassId cls)
        {
            var rng = new Random(9);
            int before = 0, now = 0, swings = 0, more = 0;
            for (int k = 0; k < 120; k++)
            {
                double ax = Cx - 0.46 - 1.9 * rng.NextDouble(), az = Cz + 0.5 + 4 * (rng.NextDouble() - 0.5), dir = (rng.NextDouble() - 0.5) * 2.4;
                var struck = new HashSet<double>[2];
                bool touches = false;
                for (int on = 0; on < 2; on++)
                {
                    Bare(cls, on == 1);
                    for (int s = 0; s < 5; s++) Wall(s, Cx, Cz - 2 + s, k % 2 == 0 ? Theirs : _w.Actors[0].Team);
                    _w.Demolitions.TntReadyTick[0] = int.MaxValue;
                    Put(ax, az);
                    _w.Actors[0].Facing = dir;
                    List<SimEvent> got = Swing(dir);
                    struck[on] = new HashSet<double>();
                    foreach (SimEvent e in got) Assert.IsTrue(struck[on].Add(e.Z), "no square twice");
                    double to = _w.Actors[0].SwingFacing;
                    for (int s = 0; s < 5; s++) touches |= on == 1 && Touch(ax, az, to, Cx, Cz - 2 + s);
                }
                Assert.IsTrue(struck[1].IsSupersetOf(struck[0]), "case " + k);
                Assert.LessOrEqual(struck[1].Count - struck[0].Count, 1, "case " + k);
                if (touches) Assert.Greater(struck[1].Count, 0, "a touch is never a miss, case " + k);
                if (struck[1].Count == 0) continue;
                swings++; before += struck[0].Count; now += struck[1].Count;
                if (struck[0].Count == 0) more++;
            }
            Console.WriteLine($"[wall touch] {cls}, row of five: {swings} swings that count now, {more} of them counted for nothing before; squares in all {before} before, {now} now");
            Assert.Greater(more, 0);
        }

        /// <summary>An enemy and the kaiju, before or behind a wall: hit, or not, exactly as without the setting.</summary>
        [Test]
        public void NobodyIsReachedFurtherThanBefore([Values(ClassId.Warrior, ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer)] ClassId cls)
        {
            int struck = 0, cases = 0;
            var rng = new Random(5);
            for (int k = 0; k < 150; k++)
            {
                double ax = Cx - 0.5 - rng.NextDouble(), az = Cz + 1.5 * rng.NextDouble(), a = rng.NextDouble() * 2 * Math.PI, far = 0.9 + 1.9 * rng.NextDouble(), dir = a + (rng.NextDouble() - 0.5) * 2;
                var hp = new double[2]; var kaiju = new double[2];
                for (int on = 0; on < 2; on++)
                {
                    Bare(cls, on == 1);
                    Wall(0, Cx, Cz, Theirs); Wall(1, Cx, Cz + 1, Theirs);
                    _w.Demolitions.TntReadyTick[0] = int.MaxValue;
                    int foe = -1;
                    for (int j = 1; j < _w.ActorCount && foe < 0; j++) if (_w.Actors[j].Team != _w.Actors[0].Team) foe = j;
                    Actor t = _w.Actors[foe];
                    t.Alive = true; t.Hp = t.MaxHp; t.SpawnProtect = 0; t.StandUp = 0;
                    Put(ax, az);
                    _w.X[foe] = _w.PrevX[foe] = ax + far * Math.Cos(a); _w.Z[foe] = _w.PrevZ[foe] = az + far * Math.Sin(a);
                    _w.Actors[0].Facing = dir;
                    InputFrame f = DemoKit.Still();
                    f.AimX = ax + 9 * Math.Cos(dir); f.AimZ = az + 9 * Math.Sin(dir); f.Attack = true;
                    _w.Kaiju.State = KaijuState.Neutral; _w.Kaiju.X = ax + 3.0 * Math.Cos(a + 1); _w.Kaiju.Z = az + 3.0 * Math.Sin(a + 1);
                    double k0 = _w.Kaiju.Hp;
                    DemoKit.Run(_w, 20, f);
                    hp[on] = t.Hp; kaiju[on] = k0 - _w.Kaiju.Hp;
                }
                cases++;
                if (hp[0] < _w.Config.Class(ClassId.Warrior).MaxHp && hp[0] > 0) struck++;
                Assert.AreEqual(hp[0], hp[1], "case " + k);
                Assert.AreEqual(kaiju[0], kaiju[1], "the kaiju, case " + k);
            }
            Assert.Greater(struck, 0);
        }

        // ---------------------------------------------------------------- the geometry

        /// <summary>Against a search over many points of the arc, in random little fields of walls and blocks: what is found there is touched,
        /// what is touched is found, and everything whose middle counts today goes on counting.</summary>
        [Test]
        public void TheShortSumAgreesWithALongSearchAndBothSidesOfTheMapAreAlike()
        {
            Bare(ClassId.Warrior);
            var rng = new Random(11);
            int touched = 0, wrong = 0, lost = 0, lop = 0, all = 0;
            int w = _w.Map.Width;
            for (int k = 0; k < 4000; k++)
            {
                for (int z = -4; z <= 4; z++) for (int x = -4; x <= 4; x++)
                {
                    int i = (Cz + z) * w + Cx + x;
                    int r = x == 0 && z == 0 ? 9 : rng.Next(10);
                    _w.Map.Cells[i] = r < 2 ? Cell.LowWall : Cell.Floor;
                    _w.Map.Lift[i] = (sbyte)(r == 2 ? 1 : 0);
                }
                _w.Actors[0].Cls = Classes[k % 6];
                ClassConfig c = _w.Config.Class(Classes[k % 6]);
                _range = c.AttackRange; _half = c.AttackArcDeg / 2 * Math.PI / 180; _cosHalf = Math.Cos(_half);
                double ax = Cx + rng.NextDouble(), az = Cz + rng.NextDouble(), dir = rng.NextDouble() * 2 * Math.PI;
                var found = new HashSet<int>();
                for (int s = 0; s <= 160; s++)
                {
                    double a = dir - _half + _half * s / 80;
                    for (double t = 0.01; t <= _range; t += 0.01)   // along each line, the first solid square
                    {
                        int cx = (int)Math.Floor(ax + t * Math.Cos(a)), cz = (int)Math.Floor(az + t * Math.Sin(a)), i = cz * w + cx;
                        if (_w.Map.Cells[i] != Cell.LowWall && _w.Map.Lift[i] <= 0) continue;
                        found.Add(i);
                        break;
                    }
                }
                for (int z = -3; z <= 3; z++) for (int x = -3; x <= 3; x++)
                {
                    int i = (Cz + z) * w + Cx + x;
                    if (_w.Map.Cells[i] != Cell.LowWall && _w.Map.Lift[i] <= 0) continue;
                    all++;
                    bool yes = Touch(ax, az, dir, Cx + x, Cz + z);
                    if (yes) touched++;
                    if (found.Contains(i) && !yes) lost++;
                    if (yes && !found.Contains(i)) wrong++;
                }
            }
            Console.WriteLine($"[wall touch] {all} solid squares, {touched} touched; the long search finds {lost} more and misses {wrong} (squares half hidden behind another, and grazes finer than its lines)");
            Assert.Less(lost, touched * 0.03);
            Assert.Less(wrong, touched * 0.02);
            for (int k = 0; k < 2000; k++)   // the mirror image
            {
                Bare2(rng, out double ax, out double az, out double dir);
                bool a = Touch(ax, az, dir, Cx + 2, Cz);
                Flip();
                bool b = Touch(2 * Cx + 1 - ax, az, Math.PI - dir, Cx - 2, Cz);
                if (a != b) lop++;
            }
            Assert.AreEqual(0, lop, "left and right alike");
        }

        void Bare2(Random rng, out double ax, out double az, out double dir)
        {
            for (int z = -4; z <= 4; z++) for (int x = -4; x <= 4; x++)
                _w.Map.Cells[(Cz + z) * _w.Map.Width + Cx + x] = x == 2 && z == 0 || (x != 0 || z != 0) && rng.Next(5) == 0 ? Cell.LowWall : Cell.Floor;
            for (int i = 0; i < _w.Map.Lift.Length; i++) _w.Map.Lift[i] = 0;
            ax = Cx + rng.NextDouble(); az = Cz + rng.NextDouble(); dir = (rng.NextDouble() - 0.5) * 2;
        }

        void Flip()
        {
            for (int z = -4; z <= 4; z++) for (int x = 1; x <= 4; x++)
            {
                int i = (Cz + z) * _w.Map.Width + Cx + x, j = (Cz + z) * _w.Map.Width + Cx - x;
                byte t = _w.Map.Cells[i]; _w.Map.Cells[i] = _w.Map.Cells[j]; _w.Map.Cells[j] = t;
            }
        }

        // ---------------------------------------------------------------- numbers

        /// <summary>From everywhere around a wall of three, in every direction: the swings whose weapon, drawn as far as the class reaches,
        /// comes within 0.2 u of stone he can see, and how many of them counted before and count now.</summary>
        [Test]
        public void TheSwingsThatLookLikeATouch([Values(ClassId.Warrior, ClassId.Farmer, ClassId.Miner, ClassId.Demolitions, ClassId.Builder, ClassId.Healer)] ClassId cls)
        {
            Bare(cls);
            for (int k = -1; k <= 1; k++) _w.Map.Cells[(Cz + k) * _w.Map.Width + Cx] = Cell.LowWall;
            int look = 0, before = 0, now = 0, lookFace = 0, beforeFace = 0, nowFace = 0;
            for (double ax = Cx - 3; ax <= Cx + 4; ax += 0.1)
                for (double az = Cz - 4; az <= Cz + 5; az += 0.1)
                {
                    double nx = Math.Max(Cx, Math.Min(Cx + 1, ax)) - ax, nz = Math.Max(Cz - 1, Math.Min(Cz + 2, az)) - az;
                    if (nx * nx + nz * nz < _body * _body) continue;   // he would stand in it
                    for (int d = 0; d < 36; d++)
                    {
                        double dir = d * Math.PI / 18;
                        if (!Looks(ax, az, dir)) continue;
                        bool was = false, isNow = false;
                        for (int k = -1; k <= 1; k++)
                        {
                            double ex = Cx + 0.5 - ax, ez = Cz + k + 0.5 - az, e = Math.Sqrt(ex * ex + ez * ez);
                            bool middle = e <= _range && (ex * Math.Cos(dir) + ez * Math.Sin(dir)) / e >= _cosHalf - 1e-9 && SegmentClear.Clear(_w.Map, ax, az, Cx + 0.5, Cz + k + 0.5, Cx, Cz + k);
                            was |= middle;
                            isNow |= middle || Touch(ax, az, dir, Cx, Cz + k);
                        }
                        // he means the wall: his middle line goes through it
                        bool means = false;
                        for (double t = 0; t <= _range + 0.2 && !means; t += 0.05) { double x = ax + t * Math.Cos(dir), z = az + t * Math.Sin(dir); means = x >= Cx && x <= Cx + 1 && z >= Cz - 1 && z <= Cz + 2; }
                        look++; if (was) before++; if (isNow) now++;
                        if (means) { lookFace++; if (was) beforeFace++; if (isNow) nowFace++; }
                    }
                }
            Console.WriteLine($"[wall touch] {cls}: any swing that looks like a touch {100.0 * before / look:F0} % counted, now {100.0 * now / look:F0} %; aimed at the wall {100.0 * beforeFace / lookFace:F0} %, now {100.0 * nowFace / lookFace:F0} %");
            Assert.Greater(nowFace, 0.85 * lookFace);
            Assert.Greater(now, before);
        }

        bool Looks(double ax, double az, double dir)
        {
            for (int side = 0; side < 4; side++)
                for (int k = 0; k <= 30; k++)
                {
                    double x = side == 0 ? Cx : side == 1 ? Cx + 1 : Cx + k / 30.0, z = side < 2 ? Cz - 1 + 3 * k / 30.0 : side == 2 ? Cz - 1 : Cz + 2;
                    if (side == 0 && ax >= Cx || side == 1 && ax <= Cx + 1 || side == 2 && az >= Cz - 1 || side == 3 && az <= Cz + 2) continue;   // a side he does not see
                    double dx = x - ax, dz = z - az, d = Math.Sqrt(dx * dx + dz * dz);
                    if (d > _range + 0.2) continue;
                    double off = Math.Abs(Math.IEEERemainder(Math.Atan2(dz, dx) - dir, 2 * Math.PI)), miss;
                    if (off <= _half) miss = Math.Max(0, d - _range);
                    else
                    {
                        double along = Math.Max(0, Math.Min(_range, d * Math.Cos(off - _half)));
                        miss = Math.Sqrt(Math.Max(0, d * d + along * along - 2 * d * along * Math.Cos(off - _half)));
                    }
                    if (miss <= 0.2) return true;
                }
            return false;
        }

        /// <summary>To read, not to pass (run it alone): what the search costs. It runs once when a swing lands, never for a fighter who does not
        /// swing. Here it is asked for every fighter in every tick of a whole sandbox match, to have enough of them to time.</summary>
        [Test, Category("Slow")]
        public void WhatTheSearchCosts()
        {
            World w = DemoKit.Sandbox(7, ClassId.Builder);
            InputFrame scratch = SimInput.EmptyInput();
            long tick = 0, asked = 0, bytes = 0; int calls = 0, lands = 0, ticks = 0, head = 0;
            for (; ticks < 14000 && w.Match.Phase != MatchPhase.Ended; ticks++)
            {
                long a = System.Diagnostics.Stopwatch.GetTimestamp();
                MatchTick.Advance(w, null, scratch);
                long b = System.Diagnostics.Stopwatch.GetTimestamp(), b0 = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < w.ActorCount; i++)
                {
                    ClassConfig c = w.Config.Class(w.Actors[i].Cls);
                    DemoHooks.NearestTouched(w, i, w.X[i], w.Z[i], Math.Cos(w.Actors[i].Facing), Math.Sin(w.Actors[i].Facing), c.AttackRange, 0.64, out _);
                    calls++;
                }
                bytes += GC.GetAllocatedBytesForCurrentThread() - b0;
                asked += System.Diagnostics.Stopwatch.GetTimestamp() - b;
                tick += b - a;
                for (; head < w.EventHead; head++) if (w.Events[head % w.Events.Length].Type == SimEventType.AttackContact) lands++;
            }
            double us = 1e6 / System.Diagnostics.Stopwatch.Frequency, one = asked * us / calls, whole = tick * us / ticks;
            Console.WriteLine($"[wall touch] a tick {whole:F1} us; the search {one:F3} us each, {(double)lands / ticks:F3} swings land a tick: {100 * one * lands / ticks / whole:F3} % of a tick; {bytes} bytes");
            Assert.AreEqual(0, bytes);
        }

        /// <summary>He walks at the wall with the button held until he stands three steps behind it. The base's own breakable wall is a Miner's;
        /// a Builder's wall anybody's. Seconds, before and now, over every place where one can walk at it and come out behind it.</summary>
        [Test]
        public void TheTimeThroughAWall()
        {
            var bases = new double[2]; int places = 0;
            World plain = DemoKit.Sandbox(7, ClassId.Miner);
            int w = plain.Map.Width;
            bool Floor(int x, int z) => plain.Map.Cells[z * w + x] == Cell.Floor && plain.Map.Lift[z * w + x] == 0;
            bool Break(int x, int z) => plain.Map.Cells[z * w + x] == Cell.BreakableIntact;
            for (int z = 5; z < plain.Map.Height - 5; z++)
                for (int x = 5; x < w - 5; x++)
                    for (int axis = 0; axis < 4; axis++)
                    {
                        int dx = axis == 0 ? 1 : axis == 1 ? -1 : 0, dz = axis == 2 ? 1 : axis == 3 ? -1 : 0;
                        if (!Break(x, z) || !Floor(x - dx, z - dz) || !Floor(x - 2 * dx, z - 2 * dz) || !Floor(x - 3 * dx, z - 3 * dz)) continue;
                        int thick = 1;
                        while (thick < 4 && Break(x + thick * dx, z + thick * dz)) thick++;
                        if (!Floor(x + thick * dx, z + thick * dz) || !Floor(x + (thick + 1) * dx, z + (thick + 1) * dz)) continue;
                        double off = Through(ClassId.Miner, false, x, z, dx, dz, thick, false), on = Through(ClassId.Miner, true, x, z, dx, dz, thick, false);
                        if (off <= 0 || on <= 0) continue;
                        places++; bases[0] += off; bases[1] += on;
                    }
            Console.WriteLine($"[wall touch] a Miner through a breakable wall of the map, {places} places: {bases[0] / places:F2} s before, {bases[1] / places:F2} s now");
            Assert.Greater(places, 5);
            string line = "";
            foreach (ClassId cls in Classes) line += $"  {cls} {Through(cls, false, Cx, Cz, 1, 0, 1, true):F2} -> {Through(cls, true, Cx, Cz, 1, 0, 1, true):F2};";
            Console.WriteLine($"[wall touch] through an enemy's short wall (three squares, 57 health), seconds:{line}");
        }

        /// <summary>Seconds from three steps before the wall to just behind it; 0 = never.</summary>
        double Through(ClassId cls, bool touch, int x, int z, int dx, int dz, int thick, bool built)
        {
            if (built)
            {
                Bare(cls, touch);
                _w.Actors[1].Cls = ClassId.Builder; _w.Actors[1].Alive = true; _w.X[1] = Cx - 1.5; _w.Z[1] = Cz + 0.5; _w.Walls.ReadyTick[1] = 0;
                Put(-50, -50);
                Assert.AreEqual(BuilderWalls.Built, BuilderWalls.Build(_w, 1, Cx + 0.5, Cz + 0.5));
                _w.Actors[1].Alive = false; _w.X[1] = -50;
                foreach (Barricade b in _w.Barricades) if (b.Active) b.Team = Theirs;
            }
            else
            {
                _w = DemoKit.Sandbox(7, cls, c => c.Depth.Demo.Breaks.TouchFaces = touch);
                for (int j = 1; j < _w.ActorCount; j++) { _w.Actors[j].Alive = false; _w.Actors[j].RespawnIn = 1e9; _w.MeatDropped[j] = 1; _w.X[j] = _w.PrevX[j] = -50; }
                _w.Tick = 1000;
            }
            _w.Demolitions.TntReadyTick[0] = int.MaxValue;
            Put(x + 0.5 - 2.9 * dx, z + 0.5 - 2.9 * dz);
            _w.Actors[0].Facing = Math.Atan2(dz, dx);
            InputFrame f = DemoKit.Still();
            f.MoveX = dx; f.MoveZ = dz; f.Attack = true;
            for (int t = 1; t <= 900; t++)
            {
                f.AimX = _w.X[0] + 9 * dx; f.AimZ = _w.Z[0] + 9 * dz;
                DemoKit.Run(_w, 1, f);
                if ((_w.X[0] - x - 0.5) * dx + (_w.Z[0] - z - 0.5) * dz > thick) return t / 30.0;
            }
            return 0;
        }
    }
}
