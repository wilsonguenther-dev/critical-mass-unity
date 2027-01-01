using System;
using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>What the computer fighters do about the other side's kaiju (DemoConfig.KaijuSense, on in every sandbox match).</summary>
    public sealed class KaijuSenseTests
    {
        static World Match(bool on, int seed = 4242, ClassId cls = ClassId.Warrior, KaijuState whose = KaijuState.Crimson)
        {
            World w = DemoKit.Sandbox(seed, cls, c => { c.Depth.Demo.Bots.Play(BotMix.Balanced); c.Depth.Demo.KaijuSense.On = on; });
            DemoKit.Run(w, 241 * 30);
            Assert.IsTrue(w.Match.Hatched);
            w.Kaiju.State = whose;
            return w;
        }

        static double Away(World w, int i) => Math.Sqrt((w.X[i] - w.Kaiju.X) * (w.X[i] - w.Kaiju.X) + (w.Z[i] - w.Kaiju.Z) * (w.Z[i] - w.Kaiju.Z));
        static bool Goes(World w, int i) => w.Actors[i].AiState == AiState.Fight && BotBrain.GetBotsState(w).Target[i] == BotsState.TargetKaiju;
        static bool Plays(World w, int i, TeamId team) => w.Actors[i].Team == team && w.Actors[i].Alive && !DemoHooks.Benched(w, i) && !w.Actors[i].IsHuman;

        [Test]
        public void EverySandboxMatchHasItAndWithoutItTheFingerprintIsTheOldOne()
        {
            Assert.IsFalse(new DemoConfig().KaijuSense.On);
            Assert.IsTrue(DemoKit.Sandbox().Config.Depth.Demo.KaijuSense.On);
            GameConfig a = GameConfig.CreateDefault(), b = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(a);
            DemoRules.ApplySandbox(b);
            a.Depth.Demo.KaijuSense.On = b.Depth.Demo.KaijuSense.On = false;
            b.Depth.Demo.KaijuSense.Hitters = 1;
            Assert.AreEqual(ConfigHash.Of(a), ConfigHash.Of(b), "off: its numbers are in no fingerprint");
            b.Depth.Demo.KaijuSense.On = true;
            Assert.AreNotEqual(ConfigHash.Of(a), ConfigHash.Of(b), "on: they are");
        }

        /// <summary>Four matches, each side's kaiju twice: the other side's fighters spend far less of their time on it, and more of it on the hill.</summary>
        [Test]
        public void TheSideWithoutItKeepsTheHill()
        {
            var hunt = new double[2];
            var hill = new double[2];
            for (int seed = 1; seed <= 4; seed++)
                for (int on = 0; on < 2; on++)
                {
                    TeamId them = seed % 2 == 0 ? TeamId.Azure : TeamId.Crimson;
                    World w = Match(on == 1, seed, (ClassId)seed, them == TeamId.Azure ? KaijuState.Crimson : KaijuState.Azure);
                    DemoKit.Run(w, 200 * 30, null, x =>
                    {
                        for (int i = 0; i < x.ActorCount; i++)
                        {
                            if (!Plays(x, i, them)) continue;
                            double dx = x.X[i] - x.Map.Hill.X, dz = x.Z[i] - x.Map.Hill.Z;
                            if (dx * dx + dz * dz < x.Config.Hill.Radius * x.Config.Hill.Radius) hill[on] += 1 / 30.0;
                            else if (Goes(x, i)) hunt[on] += 1 / 30.0;
                        }
                    });
                }
            Console.WriteLine($"[kaiju sense] off the hill after it {hunt[0]:F0} -> {hunt[1]:F0} s, on the hill {hill[0]:F0} -> {hill[1]:F0} s");
            Assert.Less(hunt[1], hunt[0] * 0.5);
            Assert.Greater(hill[1], hill[0] * 1.1);
        }

        /// <summary>The line on the screen says "Hit it together": when the player hits it, those near him come and hit it too, whatever goes on
        /// on the hill. Nobody crosses the map for it.</summary>
        [Test]
        public void WhenThePlayerHitsItHisFriendsNearHimJoin([Values(1, 2, 3)] int seed)
        {
            World w = Match(true, seed);
            KaijuSenseDemoConfig c = w.Config.Depth.Demo.KaijuSense;
            bool came = false, hit = false;
            int head = w.EventHead;
            double farthest = 0;
            var before = new bool[w.ActorCount];
            DemoKit.Run(w, 40 * 30, DemoKit.Still(), x =>
            {
                x.Kaiju.KoIn = 0;
                x.Kaiju.Hp = x.Kaiju.MaxHp;
                x.Actors[0].Hp = x.Actors[0].MaxHp;
                x.KaijuNav.HitBy[0] = x.Config.Physics.KaijuHitMemorySeconds;   // as his blow does (Kaiju.DamageKaiju)
                for (int i = 1; i < x.ActorCount; i++)
                {
                    bool goes = Plays(x, i, TeamId.Azure) && Goes(x, i);
                    if (goes && !before[i]) { came = true; farthest = Math.Max(farthest, Away(x, i)); }
                    before[i] = goes;
                }
                for (; head < x.EventHead; head++)
                {
                    SimEvent e = x.Events[head % World.EventCapacity];
                    if (e.Type == SimEventType.KaijuDamaged && e.A > 0 && x.Actors[e.A].Team == TeamId.Azure && before[e.A]) hit = true;
                }
            });
            Assert.IsTrue(came, "nobody came");
            Assert.IsTrue(hit, "they came and did not hit it");
            Assert.LessOrEqual(farthest, c.Join + 1, "somebody crossed the map for it");
        }

        [Test]
        public void OneThatIsNearlyDownIsFinished()
        {
            World w = Match(true);
            int count = 0;
            DemoKit.Run(w, 30 * 30, null, x =>
            {
                x.Kaiju.KoIn = 0;
                x.Kaiju.Hp = x.Kaiju.MaxHp * x.Config.Depth.Demo.KaijuSense.NearlyDown;
                int now = 0;
                for (int i = 0; i < x.ActorCount; i++) if (Plays(x, i, TeamId.Azure) && Goes(x, i)) now++;
                count = Math.Max(count, now);
            });
            Assert.Greater(count, 0);
            Assert.LessOrEqual(count, w.Config.Depth.Demo.KaijuSense.Hitters + 1, "the others keep the hill");   // + 1: a role is kept for six seconds
        }

        /// <summary>Hit from the hill's side, and from inside the circle when the blow reaches it from there.</summary>
        [TestCase(8.64, 3.4, 5.5)]    // it waits at the edge: he stands in the circle
        [TestCase(12.0, 3.4, 9.45)]   // it is farther out: between it and the hill
        [TestCase(2.0, 3.4, 0)]       // it stands on the hill: he is there anyway
        public void HeStandsBetweenItAndTheHill(double kaiju, double reach, double at)
        {
            World w = DemoKit.Sandbox();
            double px = 1, pz = 1;
            Assert.IsTrue(DemoHooks.HitsFromTheHill(w, 0, kaiju, kaiju, reach, ref px, ref pz));
            Assert.AreEqual(w.Map.Hill.X, px, 1e-9);
            Assert.AreEqual(at, pz - w.Map.Hill.Z, 1e-9);
            w.Config.Depth.Demo.KaijuSense.On = false;
            px = 1;
            Assert.IsFalse(DemoHooks.HitsFromTheHill(w, 0, kaiju, kaiju, reach, ref px, ref pz));
            Assert.AreEqual(1, px);
        }
    }
}
