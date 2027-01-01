using System;
using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>SwingsLand: off it is not there; on, an enemy cannot simply walk out of a swing, for both teams alike, and no blow gets stronger or longer.</summary>
    public sealed class SwingsLandTests
    {
        World _w;
        InputFrame[] _f;
        readonly InputFrame _scratch = SimInput.EmptyInput();
        double _x, _z;

        /// <summary>Two people alone on a level, open piece of ground: a (slot me) swings along +x at b (slot foe), gap apart.</summary>
        void Duel(ClassId cls, bool on, double gap, int me, int foe)
        {
            _w = DemoKit.Sandbox(63, cls, c => c.Depth.Demo.Swings.SwingsLand = on);
            for (int j = 0; j < _w.ActorCount; j++) { _w.Actors[j].Alive = false; _w.Actors[j].RespawnIn = 1e9; _w.MeatDropped[j] = 1; }
            _f = new InputFrame[_w.ActorCount];
            for (int j = 0; j < _f.Length; j++) _f[j] = DemoKit.Still();
            _w.Actors[me].Cls = cls;
            _w.Actors[foe].Cls = ClassId.Warrior;
            Open();
            Stand(me, _x, _z);
            Stand(foe, _x + gap, _z);
            _w.Tick = 1000;
            Step(1);
        }

        void Open()
        {
            for (int z = 8; z < _w.Map.Height - 8; z++)
                for (int x = 8; x < _w.Map.Width - 8; x++)
                {
                    bool open = true;
                    for (int a = -1; a <= 1 && open; a++) for (int b = -2; b <= 5 && open; b++) open = BuilderWalls.CellRefusal(_w, x + b, z + a) == 0;
                    if (!open) continue;
                    _x = x + 0.5; _z = z + 0.5;
                    return;
                }
            Assert.Fail("no open ground");
        }

        void Stand(int id, double x, double z)
        {
            Actor a = _w.Actors[id];
            a.MaxHp = _w.Config.Class(a.Cls).MaxHp;
            a.Alive = true; a.Hp = a.MaxHp; a.SpawnProtect = 0; a.StandUp = 0; a.AirLen = 0;
            _w.X[id] = _w.PrevX[id] = x; _w.Z[id] = _w.PrevZ[id] = z; _w.Vx[id] = _w.Vz[id] = 0;
        }

        void Step(int n) { for (int i = 0; i < n; i++) MatchTick.AdvanceHumans(_w, _f, _scratch); }

        /// <summary>One press while foe walks along (away, side); me stands. Hit = health he lost; walked = how far me came.</summary>
        void Swing(int me, int foe, double away, double side, out double hurt, out double came, out double dir)
        {
            double hp = _w.Actors[foe].Hp, x = _w.X[me], z = _w.Z[me];
            _f[foe].MoveX = away; _f[foe].MoveZ = side;
            Step(6);   // he is under way
            _f[me].AimX = _w.X[foe]; _f[me].AimZ = _w.Z[foe];
            _w.X[me] = _w.PrevX[me] = x = _w.X[foe] - _gap; _w.Z[me] = _w.PrevZ[me] = z = _w.Z[foe];
            _f[me].Attack = true;
            int head = _w.EventHead;
            bool done = false;
            dir = came = 0;
            for (int t = 0; t < 40 && !done; t++)
            {
                Step(1);
                _f[me].Attack = false;
                _f[me].AimX = _w.X[foe]; _f[me].AimZ = _w.Z[foe];
                for (; head < _w.EventHead; head++)
                {
                    SimEvent e = _w.Events[head % World.EventCapacity];
                    if (e.Type != SimEventType.AttackContact || e.A != me) continue;
                    done = true;
                    came = Math.Sqrt((_w.X[me] - x) * (_w.X[me] - x) + (_w.Z[me] - z) * (_w.Z[me] - z));
                    dir = _w.X[me] - x;
                }
            }
            Assert.IsTrue(done, "the swing landed or missed");
            hurt = hp - _w.Actors[foe].Hp;
        }

        double _gap;

        double Reach(ClassId c) => GameConfigReach(c);
        static double GameConfigReach(ClassId c)
        {
            World w = DemoKit.Sandbox(63, c);
            return w.Config.Class(c).AttackRange + w.Config.Class(ClassId.Warrior).Radius;
        }

        [Test]
        public void OffInEveryMatchAndNotInTheFingerprintUntilItIsOn()
        {
            GameConfig demo = GameConfig.CreateDefault(), normal = GameConfig.CreateDefault(), was = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(demo);
            DemoRules.ApplySandbox(was);
            Assert.IsFalse(demo.Depth.Demo.Swings.SwingsLand);
            Assert.IsFalse(normal.Depth.Demo.Swings.SwingsLand);
            demo.Depth.Demo.Swings.MaxStep = 3;
            Assert.AreEqual(ConfigHash.Of(was), ConfigHash.Of(demo), "off, its numbers are not part of the match");
            demo.Depth.Demo.Swings.SwingsLand = true;
            Assert.AreNotEqual(ConfigHash.Of(was), ConfigHash.Of(demo));
            normal.Depth.Demo.Swings.SwingsLand = true;
            Assert.AreEqual(ConfigHash.Of(GameConfig.CreateDefault()), ConfigHash.Of(normal), "a normal match never has it");
        }

        [Test]
        public void ANormalMatchPlaysTheSameWithItOn()
        {
            World a = DemoKit.Normal(77), b = DemoKit.Normal(77, c => c.Depth.Demo.Swings.SwingsLand = true);
            DemoKit.Run(a, 900);
            DemoKit.Run(b, 900);
            Assert.AreEqual(StateHash.Of(a), StateHash.Of(b));
        }

        [TestCase(ClassId.Warrior, true)]
        [TestCase(ClassId.Miner, true)]
        [TestCase(ClassId.Builder, true)]
        [TestCase(ClassId.Warrior, false)]
        [TestCase(ClassId.Miner, false)]
        [TestCase(ClassId.Builder, false)]
        public void WhoStrollsOutOfReachIsHitWithItAndNotWithout(ClassId cls, bool myTeam)
        {
            double[] hurt = new double[2];
            for (int on = 0; on < 2; on++)
            {
                _w = DemoKit.Sandbox(63, cls);
                int other = _w.ActorCount / 2, me = myTeam ? 0 : other, foe = myTeam ? other : 0;
                _gap = Reach(cls) - 0.15;
                Duel(cls, on == 1, _gap, me, foe);
                Swing(me, foe, 0.3, 0, out hurt[on], out double came, out double dir);
                if (on == 0) { Assert.AreEqual(0, came, 1e-6, "off, his feet stay"); continue; }
                Assert.Greater(dir, 0, "toward him");
                Assert.LessOrEqual(came, _w.Config.Depth.Demo.Swings.MaxStep + 1e-4);
            }
            Assert.AreEqual(0, hurt[0], "off, he walks out of it");
            Assert.Greater(hurt[1], 0, "on, the blow lands");
        }

        [TestCase(ClassId.Warrior)]
        [TestCase(ClassId.Farmer)]
        [TestCase(ClassId.Miner)]
        [TestCase(ClassId.Demolitions)]
        [TestCase(ClassId.Builder)]
        public void ABlowThatLandsEitherWayIsTheSameBlowAndNobodyMoves(ClassId cls)
        {
            double[] hurt = new double[2];
            for (int on = 0; on < 2; on++)
            {
                _w = DemoKit.Sandbox(63, cls);
                int foe = _w.ActorCount / 2;
                _gap = Reach(cls) - 0.5;
                Duel(cls, on == 1, _gap, 0, foe);
                Swing(0, foe, 0, 0, out hurt[on], out double came, out _);
                Assert.AreEqual(0, came, 1e-6, "he stands within reach: no step");
            }
            Assert.Greater(hurt[0], 0);
            Assert.AreEqual(hurt[0], hurt[1], 1e-9);
        }

        [Test]
        public void WhoIsOutOfReachAtThePressIsNotReached()
        {
            _w = DemoKit.Sandbox(63, ClassId.Warrior);
            int foe = _w.ActorCount / 2;
            _gap = Reach(ClassId.Warrior) + 0.3;
            Duel(ClassId.Warrior, true, _gap, 0, foe);
            Swing(0, foe, 0, 0, out double hurt, out double came, out _);
            Assert.AreEqual(0, hurt);
            Assert.AreEqual(0, came, 1e-6);
        }

        [Test]
        public void HisOwnFeetWinWhenHeWalksAway()
        {
            _w = DemoKit.Sandbox(63, ClassId.Warrior);
            int foe = _w.ActorCount / 2;
            _gap = Reach(ClassId.Warrior) - 0.1;
            Duel(ClassId.Warrior, true, _gap, 0, foe);
            _f[0].MoveX = -1;
            Swing(0, foe, 0.3, 0, out double hurt, out _, out double dir);
            Assert.Less(dir, 0, "he goes where he steers");
            Assert.AreEqual(0, hurt);
        }

        [Test]
        public void TheBoardTurnsItOnInTheMatch()
        {
            _w = DemoKit.Sandbox(63);
            DemoHooks.Queue(_w, new DemoCommand(DemoCommandKind.SetSwingsLand, 1));
            DemoKit.Run(_w, 1);
            Assert.IsTrue(DemoHooks.Cfg(_w).Swings.SwingsLand);
            DemoHooks.Queue(_w, new DemoCommand(DemoCommandKind.SetSwingsLand, 0));
            DemoKit.Run(_w, 1);
            Assert.IsFalse(DemoHooks.Cfg(_w).Swings.SwingsLand);
        }
    }
}
