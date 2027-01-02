using System;
using System.Collections.Generic;
using CriticalMass.Net;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The rule behind -fairClaw (DemoConfig.FairClaw): no second blow of the kaiju on somebody it has just stunned. Off until the owners say yes.</summary>
    public sealed class FairClawTests
    {
        static World Match(Action<FairClawDemoConfig> set, int seed = 77) => DemoKit.Sandbox(seed, ClassId.Warrior, c =>
        {
            c.Depth.Demo.Bots.Play(BotMix.Balanced);
            set(c.Depth.Demo.FairClaw);
        });

        /// <summary>A whole match, tick by tick, with the grown kaiju in it: with the switch off the rule's number changes nothing.</summary>
        [Test]
        public void OffIsTheOldMatchBitForBit()
        {
            Assert.IsFalse(new DemoConfig().FairClaw.On);
            Assert.IsFalse(DemoKit.Sandbox().Config.Depth.Demo.FairClaw.On);
            World a = Match(c => { }), b = Match(c => c.After = 5);
            Assert.AreEqual(ConfigHash.Of(a.Config), ConfigHash.Of(b.Config), "off: its number is in no fingerprint");
            Assert.IsNull(a.Demo.Fair);
            for (int t = 0; t < 400 * 30; t += 30)
            {
                DemoKit.Run(a, 30);
                DemoKit.Run(b, 30);
                Assert.AreEqual(StateHash.Of(a), StateHash.Of(b), "second " + t / 30);
            }
            Assert.IsTrue(a.Match.Hatched);
            Assert.AreNotEqual(ConfigHash.Of(a.Config), ConfigHash.Of(Match(c => c.On = true).Config));
        }

        /// <summary>A stomp lands on somebody who stays two steps from it, and for ten seconds he neither dies nor gets away. The ticks of its blows on him,
        /// each with how long his last stun had been over.</summary>
        static List<int> Blows(bool on, KaijuState whose, TeamId other)
        {
            World w = Match(c => c.On = on);
            DemoKit.Run(w, 241 * 30);
            Kaiju k = w.Kaiju;
            Assert.IsTrue(w.Match.Hatched);
            k.State = whose;
            int id = 0;
            while (w.Actors[id].Team != other || !w.Actors[id].Alive || DemoHooks.Benched(w, id)) id++;
            k.X = w.Map.Hill.X;
            k.Z = w.Map.Hill.Z;
            k.TelegraphX = k.X;
            k.TelegraphZ = k.Z;
            k.TelegraphIn = 0.01;
            w.Actors[id].HitStunTicks = 3;   // he cannot jump over the stomp
            k.MeleeCd = 0;
            int head = w.EventHead, over = -1;
            var free = new List<int>();
            void Stays()
            {
                w.X[id] = k.X + 2;
                w.Z[id] = k.Z;
                w.Actors[id].Hp = w.Actors[id].MaxHp;
                w.Actors[id].SpawnProtect = 0;
                k.Hp = k.MaxHp;
                k.TargetId = id;
                w.KaijuNav.RetargetIn = 9;
            }
            k.Facing = 0;   // it looks at him already
            Stays();
            DemoKit.Run(w, 300, null, x =>
            {
                for (; head < x.EventHead; head++)
                {
                    SimEvent e = x.Events[head % x.Events.Length];
                    if (e.Type != SimEventType.Hit || e.A != id || (e.Cause != DamageCause.KaijuMelee && e.Cause != DamageCause.KaijuSlam)) continue;
                    if (over >= 0) free.Add(over);
                    over = 0;
                }
                if (over >= 0 && x.Actors[id].HitStunTicks <= 0) over++;
                Stays();
            });
            return free;
        }

        /// <summary>For both sides the same: off, its claw lands on somebody who is still stunned by its stomp; on, he has 0.6 s, and then it strikes again.</summary>
        [TestCase(KaijuState.Azure, TeamId.Crimson)]
        [TestCase(KaijuState.Crimson, TeamId.Azure)]
        public void NobodyIsHitAgainWhileHeCannotDoAnything(KaijuState whose, TeamId other)
        {
            List<int> off = Blows(false, whose, other), on = Blows(true, whose, other);
            Assert.IsTrue(off.Exists(t => t < 18), "the old way does it: " + string.Join(" ", off));
            Assert.IsFalse(on.Exists(t => t < 18), "ticks since his stun was over: " + string.Join(" ", on));
            Assert.GreaterOrEqual(on.Count, 2, "and it still strikes");
        }
    }
}
