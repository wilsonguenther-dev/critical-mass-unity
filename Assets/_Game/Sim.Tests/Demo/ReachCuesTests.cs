using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>When the screen says "In reach: hit now", a press then lands: on one who stands, comes, passes and runs away alike.</summary>
    [TestFixture]
    public class ReachCuesTests
    {
        World _w;
        InputFrame[] _f;
        readonly InputFrame _scratch = SimInput.EmptyInput();
        int _foe;

        /// <summary>Me and one enemy alone on open ground, he `gap` along +x and under way, I too when I walk; aim on him.</summary>
        void Meet(ClassId me, ClassId foe, double gap, double walk, double goX, double goZ)
        {
            _w = DemoKit.Sandbox(63, me);
            for (int j = 0; j < _w.ActorCount; j++) { _w.Actors[j].Alive = false; _w.Actors[j].RespawnIn = 1e9; _w.MeatDropped[j] = 1; }
            _f = new InputFrame[_w.ActorCount];
            for (int j = 0; j < _f.Length; j++) _f[j] = DemoKit.Still();
            _foe = _w.ActorCount - 1;
            _w.Actors[0].Cls = me;
            _w.Actors[_foe].Cls = foe;
            _w.Tick = 1000;
            _w.Demolitions.TntReadyTick[0] = 1 << 28;   // the pry bar, not the throw
            Open(out double x, out double z);
            Stand(0, x, z);
            Stand(_foe, x + 1, z);
            Aim();
            _f[0].MoveX = walk;
            _f[_foe].MoveX = goX;
            _f[_foe].MoveZ = goZ;
            Step(8);
            _w.X[0] = _w.PrevX[0] = _w.X[_foe] - gap;
            _w.Z[0] = _w.PrevZ[0] = _w.Z[_foe];
            _w.Actors[0].Facing = 0;
            Aim();
        }

        /// <summary>Nobody asked for a second (the HUD was away): the one he had then is not marked from memory.</summary>
        [Test]
        public void AfterAPauseNobodyIsMarkedFromMemory()
        {
            Meet(ClassId.Warrior, ClassId.Warrior, 1.2, 0, 0, 0);
            var sign = new ReachSign();
            for (int t = 0; t < 10; t++) { _w.Tick++; sign.Step(_w, 0, 0); }
            Assert.AreEqual(_foe, sign.Foe);
            _w.Actors[0].SwingPending = true;
            _w.Tick++;
            Assert.AreEqual(_foe, sign.Step(_w, 0, 0), "through his own swing it stays");
            _w.X[_foe] += 30;
            _w.Tick += (int)_w.Config.SimHz;
            Assert.AreEqual(-1, sign.Step(_w, 0, 0));
        }

        void Open(out double ox, out double oz)
        {
            for (int z = 8; z < _w.Map.Height - 8; z++)
                for (int x = 8; x < _w.Map.Width - 8; x++)
                {
                    bool open = true;
                    for (int a = -2; a <= 2 && open; a++) for (int b = -3; b <= 6 && open; b++) open = BuilderWalls.CellRefusal(_w, x + b, z + a) == 0;
                    if (!open) continue;
                    ox = x + 0.5; oz = z + 0.5;
                    return;
                }
            throw new InvalidOperationException("no open ground");
        }

        void Stand(int id, double x, double z)
        {
            Actor a = _w.Actors[id];
            a.MaxHp = _w.Config.Class(a.Cls).MaxHp;
            a.Alive = true; a.Hp = a.MaxHp; a.SpawnProtect = 0; a.StandUp = 0; a.AirLen = 0;
            _w.X[id] = _w.PrevX[id] = x; _w.Z[id] = _w.PrevZ[id] = z; _w.Vx[id] = _w.Vz[id] = 0;
        }

        void Aim() { _f[0].AimX = _w.X[_foe]; _f[0].AimZ = _w.Z[_foe]; }
        void Step(int n) { for (int i = 0; i < n; i++) MatchTick.AdvanceHumans(_w, _f, _scratch); }
        double Facing => JsMath.Atan2(_w.Z[_foe] - _w.Z[0], _w.X[_foe] - _w.X[0]);
        bool Says => ReachCues.Ready(_w, 0) && ReachCues.Lands(_w, 0, _foe, 0, true);

        /// <summary>One press, the aim kept on him: did it cost him health?</summary>
        bool Press()
        {
            double hp = _w.Actors[_foe].Hp;
            _f[0].Attack = true;
            for (int t = 0; t < 50; t++)
            {
                Step(1);
                _f[0].Attack = false;
                Aim();
                if (_w.Actors[_foe].Hp < hp) return true;
            }
            return false;
        }

        [Test]
        public void APressLandsWhenItSaysSo([Values] ClassId me)
        {
            int said = 0, landed = 0, away = 0, awayLanded = 0, plain = 0, plainLanded = 0;
            foreach (ClassId foe in new[] { ClassId.Warrior, ClassId.Healer })
                foreach ((double x, double z) go in new[] { (1.0, 0.0), (0.0, 1.0), (-1.0, 0.0), (0.0, 0.0) })
                    foreach (double walk in new[] { 0.0, 1.0 })
                        for (double gap = 0.9; gap < 4; gap += 0.3)
                        {
                            Meet(me, foe, gap, walk, go.x, go.z);
                            bool says = Says, runs = go.x > 0, within = ReachCues.Within(_w, 0, _foe, 0), hit = Press();
                            if (says) { said++; if (hit) landed++; }
                            if (says && runs) { away++; if (hit) awayLanded++; }
                            if (within && runs) { plain++; if (hit) plainLanded++; }
                        }
            TestContext.WriteLine($"{me}: says so {said} times, lands {landed}; from one who runs away {away}, lands {awayLanded}; merely within reach of him {plain}, lands {plainLanded}");
            Assert.Greater(said, 20, "it does say so");
            Assert.GreaterOrEqual(landed, 0.95 * said);
            Assert.AreEqual(away, awayLanded, "never about one who is gone by then");
            Assert.Less(plainLanded, plain, "being within reach at the press is not enough: that is why it looks ahead");
        }

        [Test]
        public void ItSaysNothingWhenThePressIsNoBlow()
        {
            Meet(ClassId.Warrior, ClassId.Warrior, 1.2, 0, 0, 0);
            Assert.IsTrue(Says, "an enemy stands before me");
            _w.Actors[0].HitStunTicks = 10;
            Assert.IsFalse(Says, "I stagger");
            _w.Actors[0].HitStunTicks = 0;
            _w.Actors[_foe].SpawnProtect = 1;
            Assert.IsFalse(Says, "he has just come back: nothing hurts him");
            _w.Actors[_foe].SpawnProtect = 0;
            _w.Actors[_foe].Team = _w.Actors[0].Team;
            Assert.IsFalse(Says, "a friend");
            Meet(ClassId.Warrior, ClassId.Warrior, 1.2, 0, 0, 0);
            Assert.IsFalse(ReachCues.Lands(_w, 0, _foe, Math.PI, true), "behind me");
        }

        /// <summary>It does not blink: it stays through my own swing, and goes when he goes.</summary>
        [Test]
        public void TheSignIsCalm()
        {
            Meet(ClassId.Warrior, ClassId.Warrior, 1.4, 0, 0, 0);
            var sign = new ReachSign();
            int came = 0, was = -1;
            for (int t = 0; t < 240; t++)
            {
                _f[0].Attack = t > 30 && t % 2 == 0;
                _w.Actors[_foe].Hp = _w.Actors[_foe].MaxHp;
                _w.X[_foe] = _w.PrevX[_foe] = _w.X[0] + 1.4; _w.Z[_foe] = _w.PrevZ[_foe] = _w.Z[0];   // he takes the blows and stands
                _w.Vx[_foe] = _w.Vz[_foe] = 0;
                Aim();
                Step(1);
                int now = sign.Step(_w, 0, Facing, true);
                if (now >= 0 && was < 0) came++;
                was = now;
            }
            Assert.AreEqual(1, came, "four seconds of blows, one sign");
            _w.X[_foe] = _w.PrevX[_foe] = _w.X[0] + 6;
            _f[0].Attack = false;
            for (int t = 0; t < 60; t++) { Step(1); sign.Step(_w, 0, Facing, true); }
            Assert.AreEqual(-1, sign.Foe);
        }

        [Test]
        public void ItOnlyReads()
        {
            Meet(ClassId.Warrior, ClassId.Warrior, 1.2, 1, 1, 0);
            ulong before = Convert.ToUInt64(CriticalMass.Net.StateHash.Of(_w));
            var sign = new ReachSign();
            for (int i = 0; i < 20; i++) sign.Step(_w, 0, 0, true);
            Assert.AreEqual(before, Convert.ToUInt64(CriticalMass.Net.StateHash.Of(_w)));
        }
    }
}
