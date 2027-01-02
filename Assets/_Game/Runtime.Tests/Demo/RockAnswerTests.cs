using System;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>Blows at dark stone: real swings at the ring wall by the hill, from as near and as far as the weapon touches it.</summary>
    public sealed class RockAnswerTests
    {
        World _w;
        InputFrame _still;

        void New(ClassId c)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            _w = World.CreateWorld(new WorldOptions { Seed = 7, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = c, Config = cfg });
            _still = SimInput.EmptyInput();
            Alone();
        }

        void Alone() { for (int i = 1; i < _w.ActorCount; i++) _w.Actors[i].Alive = false; }

        /// <summary>A dark stone of the ring by the hill with open ground outside and no light one within 4, and the way out from it.</summary>
        void DarkStone(out int cx, out int cz, out int ox, out int oz)
        {
            double r = _w.Config.Hill.Radius + DemoAsks.ByTheHill;
            for (int i = 0; i < _w.Map.Cells.Length; i++)
            {
                cx = i % _w.Map.Width; cz = i / _w.Map.Width;
                double dx = cx + 0.5 - _w.Map.Hill.X, dz = cz + 0.5 - _w.Map.Hill.Z;
                if (_w.Map.Cells[i] != Cell.Wall || dx * dx + dz * dz > r * r) continue;
                (ox, oz) = Math.Abs(dx) > Math.Abs(dz) ? (Math.Sign(dx), 0) : (0, Math.Sign(dz));
                if (!MapGrid.IsWalkable(_w.Map, cx + ox, cz + oz) || !MapGrid.IsWalkable(_w.Map, cx + 2 * ox, cz + 2 * oz)) continue;
                Stand(cx, cz, ox, oz, 0.1);
                if (!DemoAsks.HillWallNear(_w, 0, 4)) return;
            }
            throw new AssertionException("no dark stone by the hill");
        }

        void Stand(int cx, int cz, int ox, int oz, double gap)
        {
            double off = 0.5 + _w.Config.Class(_w.Actors[0].Cls).Radius + gap;
            _w.X[0] = _w.PrevX[0] = cx + 0.5 + ox * off;
            _w.Z[0] = _w.PrevZ[0] = cz + 0.5 + oz * off;
        }

        /// <summary>One real swing at the stone. True when the rules named it, touched when the view finds it.</summary>
        bool Swing(int cx, int cz, out bool touched)
        {
            double x = _w.X[0], z = _w.Z[0];
            int head = _w.EventHead;
            bool named = false;
            var f = SimInput.EmptyInput();
            f.AimX = JsMath.F32(cx + 0.5); f.AimZ = JsMath.F32(cz + 0.5); f.Attack = true;
            for (int t = 0; t < 120; t++)
            {
                Alone();
                _w.X[0] = _w.PrevX[0] = x; _w.Z[0] = _w.PrevZ[0] = z;
                MatchTick.Advance(_w, f, _still);
                for (; head < _w.EventHead; head++)
                {
                    SimEvent e = _w.Events[head % World.EventCapacity];
                    if (e.A != 0) continue;
                    if (e.Type == SimEventType.StructureHit && e.B == PlayerReasons.StructureSolid) named = true;
                    if (e.Type != SimEventType.AttackContact) continue;
                    touched = RockAnswer.Touched(_w, 0, e.DirX, e.DirZ, out _, out _);
                    return named;
                }
            }
            throw new AssertionException("no swing");
        }

        /// <summary>The Miner, a step from the wall: his pick reaches well into the stone, the rules name nothing, and nothing was said.</summary>
        [Test]
        public void AStoneTheWeaponTouchesIsFoundAlsoWhereTheRulesNameNone()
        {
            foreach (ClassId c in Enum.GetValues(typeof(ClassId)))
            {
                New(c);
                DarkStone(out int cx, out int cz, out int ox, out int oz);
                ClassConfig me = _w.Config.Class(c);
                foreach (double gap in new[] { 0.05, 0.35, me.AttackRange - me.Radius - 0.15 })
                {
                    Stand(cx, cz, ox, oz, gap);
                    Swing(cx, cz, out bool touched);
                    Assert.IsTrue(touched, c + " at " + gap);
                }
                Stand(cx, cz, ox, oz, me.AttackRange - me.Radius + 0.1);
                Swing(cx, cz, out bool tooFar);
                Assert.IsFalse(tooFar, c + " does not reach it");
            }
            New(ClassId.Miner);
            DarkStone(out int mx, out int mz, out int dx, out int dz);
            Stand(mx, mz, dx, dz, 0.7);
            Assert.IsFalse(Swing(mx, mz, out bool found), "the rules look at the middle of the stone");
            Assert.IsTrue(found);
        }

        [Test]
        public void TheSecondBlowIsAnsweredAndNotAgainForTwentySeconds()
        {
            New(ClassId.Warrior);
            DarkStone(out int cx, out int cz, out _, out _);
            var r = new RockAnswer();
            double x = cx + 0.5, z = cz + 0.5;
            string Blow(int later, double dx = 0) { _w.Tick += later; return r.Blow(_w, 0, x + dx, z, false); }
            Assert.IsNull(Blow(0), "one blow can go astray");
            Assert.AreEqual(ActionTags.GoAround, Blow(20, 1), "the next square of the same wall is the same wall");
            int twenty = (int)(RockAnswer.QuietSeconds * _w.Config.SimHz);
            for (int t = 20; t < twenty; t += 20) Assert.IsNull(Blow(20), "said already, " + t);
            Assert.AreEqual(ActionTags.GoAround, Blow(20));
            r.Clear();
            Assert.IsNull(Blow(20));
            Assert.IsNull(Blow(RockAnswer.AgainTicks), "long after: a first blow again");
            Assert.IsNull(Blow(20, 9), "another wall");
            r.Clear();
            Blow(20);
            Assert.AreEqual(ActionTags.JumpOver, r.Blow(AtOnce(), 0, x, z, true), "the low stones at the egg");
        }

        World AtOnce() { _w.Tick += 20; return _w; }

        [Test]
        public void WithAnEnemyBesideHimTheBlowWasMeantForSomebody()
        {
            New(ClassId.Warrior);
            DarkStone(out int cx, out int cz, out _, out _);
            int enemy = 0;
            while (_w.Actors[enemy].Team == _w.Actors[0].Team) enemy++;
            var r = new RockAnswer();
            _w.Actors[enemy].Alive = true;
            _w.X[enemy] = _w.X[0] + 1; _w.Z[enemy] = _w.Z[0];
            for (int i = 0; i < 5; i++) Assert.IsNull(r.Blow(AtOnce(), 0, cx + 0.5, cz + 0.5, false));
            _w.X[enemy] = _w.X[0] + RockAnswer.EnemyNear + 0.5;
            Assert.IsNull(r.Blow(AtOnce(), 0, cx + 0.5, cz + 0.5, false), "what he struck in the fight does not count");
            Assert.AreEqual(ActionTags.GoAround, r.Blow(AtOnce(), 0, cx + 0.5, cz + 0.5, false));
        }

        /// <summary>Only to the one who can break it, and only while it stands there.</summary>
        [Test]
        public void AMinerBesideACrackedWallIsToldWhichPieceBreaks()
        {
            foreach (ClassId c in new[] { ClassId.Miner, ClassId.Warrior })
            {
                New(c);
                int light = 0;
                while (!DemoAsks.HillWall(_w, light)) light++;
                _w.X[0] = light % _w.Map.Width + 0.5; _w.Z[0] = light / _w.Map.Width - 1;
                string Twice() { var r = new RockAnswer(); r.Blow(AtOnce(), 0, _w.X[0], _w.Z[0], false); return r.Blow(AtOnce(), 0, _w.X[0], _w.Z[0], false); }
                Assert.AreEqual(c == ClassId.Miner ? RockAnswer.LightStones : ActionTags.GoAround, Twice());
                for (int i = 0; i < _w.Map.Cells.Length; i++) if (DemoAsks.HillWall(_w, i)) _w.Map.Cells[i] = Cell.BreakableDestroyed;
                Assert.AreEqual(ActionTags.GoAround, Twice());
            }
            Assert.LessOrEqual(RockAnswer.LightStones.Split(' ').Length, 4);
        }

        /// <summary>An enemy Builder's ordinary wall on open ground, by the game's own rule. The middle square; he comes at it from larger z.</summary>
        int EnemyWall(out double x, out double face)
        {
            int b = 0;
            while (_w.Actors[b].Team == _w.Actors[0].Team) b++;
            Actor a = _w.Actors[b];
            a.Alive = true;
            a.Cls = ClassId.Builder;
            for (int cz = 8; cz < _w.Map.Height - 8; cz++)
                for (int cx = 8; cx < _w.Map.Width - 8; cx++)
                {
                    bool open = true;
                    for (int dz = -3; dz <= 4 && open; dz++)
                        for (int dx = -1; dx <= 1 && open; dx++)
                            open = MapGrid.IsWalkable(_w.Map, cx + dx, cz + dz) && TerrainHeight.LiftAt(_w.Map, cx + dx, cz + dz) == 0 && (dz != 0 || BuilderWalls.CellRefusal(_w, cx + dx, cz) == 0);
                    if (!open) continue;
                    _w.X[b] = cx + 0.5; _w.Z[b] = cz - 1.5;
                    _w.X[0] = cx + 0.5; _w.Z[0] = cz + 4;
                    if (BuilderWalls.Build(_w, b, cx + 0.5, cz + 0.5) != BuilderWalls.Built) continue;
                    a.Alive = false;
                    (x, face) = (cx + 0.5, cz + 1);
                    return b;
                }
            throw new AssertionException("no room for a wall");
        }

        [Test]
        public void ASwingThatFallsJustShortOfAWallSaysSoAndNotAgainForTwoSeconds()
        {
            New(ClassId.Warrior);
            int enemy = EnemyWall(out double x, out double face);
            double reach = _w.Config.Class(ClassId.Warrior).AttackRange;
            bool Short(RockAnswer r, double off, double fz = -1) { _w.X[0] = x; _w.Z[0] = face + off; return r.FellShort(_w, 0, 0, fz); }
            Assert.IsTrue(Short(new RockAnswer(), reach + 0.1));
            Assert.IsTrue(Short(new RockAnswer(), reach + RockAnswer.JustShort - 0.01));
            Assert.IsFalse(Short(new RockAnswer(), reach + RockAnswer.JustShort + 0.01), "too far off to be meant");
            Assert.IsFalse(Short(new RockAnswer(), reach - 0.1), "that one hits");
            Assert.IsFalse(Short(new RockAnswer(), reach + 0.1, 1), "he strikes the other way");

            var r = new RockAnswer();
            int wait = (int)(RockAnswer.ShortSeconds * _w.Config.SimHz);
            Assert.IsTrue(Short(r, reach + 0.1));
            _w.Tick += wait - 1;
            Assert.IsFalse(Short(r, reach + 0.1), "not twice in two seconds");
            _w.Tick++;
            Assert.IsTrue(Short(r, reach + 0.1));

            _w.Actors[enemy].Alive = true;
            _w.X[enemy] = x; _w.Z[enemy] = face + 0.6;
            Assert.IsFalse(Short(new RockAnswer(), reach + 0.1), "the blow was meant for somebody");
            _w.Z[enemy] = face - 3;
            Assert.IsTrue(Short(new RockAnswer(), reach + 0.1), "an enemy well behind the wall is not the nearer one");
        }
    }
}
