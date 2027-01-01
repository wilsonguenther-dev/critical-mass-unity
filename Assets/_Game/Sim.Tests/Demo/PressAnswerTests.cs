using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The button to pick up and to feed answers wherever he stands: something begins, or the match says that it was refused. On the pad of his own base, where
    /// every match begins, and with empty hands at the egg it said nothing.</summary>
    [TestFixture]
    public class PressAnswerTests
    {
        [Test]
        public void APressAnywhereOnTheMapGetsAnAnswer([Values(ClassId.Warrior, ClassId.Farmer, ClassId.Healer)] ClassId cls, [Values] bool loaded)
        {
            World w = DemoKit.Sandbox(5, cls);
            for (int i = 1; i < w.ActorCount; i++) { w.Actors[i].Alive = false; w.Actors[i].RespawnIn = 1e9; }
            var inputs = new InputFrame[w.ActorCount];
            for (int i = 0; i < inputs.Length; i++) inputs[i] = DemoKit.Still();
            InputFrame scratch = SimInput.EmptyInput();
            Actor a = w.Actors[0];
            int presses = 0;
            for (int z = 2; z < w.Map.Height - 2; z += 3)
                for (int x = 2; x < w.Map.Width - 2; x += 3)
                {
                    if (!MapGrid.IsWalkable(w.Map, x, z) || w.Map.Cells[z * w.Map.Width + x] == Cell.Void) continue;
                    w.X[0] = w.PrevX[0] = x + 0.5;
                    w.Z[0] = w.PrevZ[0] = z + 0.5;
                    a.Carry = loaded ? CarryKind.Biomass : CarryKind.None;
                    a.CarryAmount = loaded ? 5 : 0;
                    inputs[0].Interact = false;
                    for (int t = 0; t < 40; t++) MatchTick.AdvanceHumans(w, inputs, scratch);   // longer than one answer keeps the next away
                    w.Match.Time = 5;
                    if (!a.Alive) { a.Alive = true; a.Hp = a.MaxHp; continue; }
                    int from = w.EventHead;
                    bool answer = false;
                    inputs[0].Interact = true;
                    for (int t = 0; t < 6; t++)
                    {
                        MatchTick.AdvanceHumans(w, inputs, scratch);
                        answer |= a.DeliverTicks > 0;
                    }
                    for (int e = from; e < w.EventHead; e++) answer |= w.Events[e % World.EventCapacity].A == 0;
                    Assert.IsTrue(answer, "no answer at " + x + ", " + z);
                    presses++;
                }
            Assert.Greater(presses, 200);
        }
    }
}
