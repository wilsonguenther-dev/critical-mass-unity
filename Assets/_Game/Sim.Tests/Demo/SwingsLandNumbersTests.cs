using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>What SwingsLand does to whole sandbox matches. To read: --all SwingsLand.</summary>
    public sealed class SwingsLandNumbersTests
    {
        struct Sum { public int Swings, Missed, Landed, Kills; public double Damage, Minutes; }

        /// <summary>The player walks like a computer player and presses only when an enemy he can see is within reach, aimed at perfectly.</summary>
        static void Play(int seed, ClassId cls, bool on, ref Sum sum)
        {
            World w = DemoKit.Sandbox(seed, cls, c => c.Depth.Demo.Swings.SwingsLand = on);
            InputFrame f = SimInput.EmptyInput();
            int head = w.EventHead;
            while (w.Match.Phase != MatchPhase.Ended && w.Tick < 20000)
            {
                BotReflex.BeginFills(w);
                BotBrain.FillBotInput(w, 0, f);
                f.Attack = f.Ability = f.Terraform = f.Dodge = f.Guard = f.Cancel = f.Jump = f.JumpHeld = false;
                int near = -1;
                double d2 = 36;
                for (int j = 0; j < w.ActorCount; j++)
                {
                    if (!w.Actors[j].Alive || w.Actors[j].Team == w.Actors[0].Team) continue;
                    double dx = w.X[j] - w.X[0], dz = w.Z[j] - w.Z[0], d = dx * dx + dz * dz;
                    if (d < d2 && SegmentClear.Clear(w.Map, w.X[0], w.Z[0], w.X[j], w.Z[j])) { d2 = d; near = j; }
                }
                if (w.Actors[0].Alive && near >= 0)
                {
                    f.AimX = w.X[near]; f.AimZ = w.Z[near];
                    f.Attack = Math.Sqrt(d2) <= w.Config.Class(cls).AttackRange + w.Config.Class(w.Actors[near].Cls).Radius && Combat.AttackReady(w, 0);
                }
                SimInput.ApplyInput(w, 0, f);
                BotBrain.BotsThink(w, SimStep.Dt(w.Config));
                for (int j = 1; j < w.ActorCount; j++) { BotBrain.FillBotInput(w, j, f); SimInput.ApplyInput(w, j, f); }
                f = SimInput.EmptyInput();
                BotReflex.EndFills(w);
                SimStep.Step(w);
                for (; head < w.EventHead; head++)
                {
                    SimEvent e = w.Events[head % World.EventCapacity];
                    if (e.Type == SimEventType.Death && e.B == 0) sum.Kills++;
                    if (e.Type == SimEventType.Hit && e.B == 0 && e.A > 0 && e.Cause == DamageCause.Melee) sum.Damage += e.Value;
                    if (e.Type != SimEventType.AttackContact || e.A != 0) continue;
                    sum.Swings++;
                    if (e.Value > 0) sum.Landed++; else sum.Missed++;
                }
            }
            sum.Minutes += w.Match.Time / 60;
        }

        [Test, Category("Slow")]
        public void FewerSwingsMissAndABlowIsWorthTheSame()
        {
            var sum = new Sum[2];
            for (int on = 0; on < 2; on++)
            {
                for (int k = 0; k < 24; k++) Play(8000 + k, (ClassId)(k % 6), on == 1, ref sum[on]);
                TestContext.WriteLine((on == 1 ? "on:  " : "off: ") + sum[on].Swings + " swings, missed " + (100.0 * sum[on].Missed / sum[on].Swings).ToString("0.0") + " %, "
                    + (sum[on].Kills / sum[on].Minutes).ToString("0.00") + " knock-outs a minute, " + (sum[on].Damage / sum[on].Landed).ToString("0.0") + " damage a landed swing");
            }
            double off = (double)sum[0].Missed / sum[0].Swings, land = (double)sum[1].Missed / sum[1].Swings;
            Assert.Less(land, 0.85 * off, "clearly fewer swings miss");
            Assert.AreEqual(sum[0].Damage / sum[0].Landed, sum[1].Damage / sum[1].Landed, 2.5, "a landed swing is worth the same");
        }
    }
}
