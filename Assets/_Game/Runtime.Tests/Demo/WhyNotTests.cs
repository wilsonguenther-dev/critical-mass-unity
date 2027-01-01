using System;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Hud.Player;
using CriticalMass.Runtime.View.Affordance;
using CriticalMass.Runtime.View.B13;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>Every reason for a refusal is a true one in a few plain words. Which place it is, is held by Sim.Tests/Demo/RefusalTests.</summary>
    public sealed class WhyNotTests
    {
        [SetUp] public void SetUp() => DemoHud.Override = true;
        [TearDown] public void TearDown() => DemoHud.Override = null;

        static World Demo(ClassId cls)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = 2 });
            w.Actors[0].Cls = cls;
            return w;
        }

        static void At(World w, ResourceNode n) { w.X[0] = n.X; w.Z[0] = n.Z + 0.5; }

        /// <summary>At a bulb or a crystal that gives him nothing "nothing to use here" was no reason.</summary>
        [Test]
        public void APickUpThatDoesNotHappenSaysWhy()
        {
            World w = Demo(ClassId.Warrior);
            ResourceNode bulb = Array.Find(w.Nodes, n => n.Kind == NodeKind.Biomass), crystal = Array.Find(w.Nodes, n => n.Kind == NodeKind.Corruption);
            Actor a = w.Actors[0];
            string Says() => WhyNot.Press(w, 0, PlayerReasons.ButtonInteract, PlayerReasons.RefusedNoTarget);
            At(w, crystal);
            a.Carry = CarryKind.Biomass; a.CarryAmount = 2;
            Assert.AreEqual(WhyNot.HoldsBiomass, Says());
            At(w, bulb);
            a.Carry = CarryKind.Corruption;
            Assert.AreEqual(WhyNot.HoldsCrystals, Says());
            a.Carry = CarryKind.None; a.CarryAmount = 0;
            bulb.Charges = 0;
            Assert.AreEqual(WhyNot.NothingLeft, Says());
            At(w, crystal);
            a.Cls = ClassId.Healer;
            Assert.AreEqual(WhyNot.NotForHim, Says());
            w.X[0] = w.Map.Hill.X; w.Z[0] = w.Map.Hill.Z;
            Assert.IsNull(Says(), "nothing there: the plain word is the true one");
        }

        /// <summary>"Staggered", and nobody near: "by what?" A dash that does not come says whose blow it was, or that he is still swinging.</summary>
        [Test]
        public void ADashThatDoesNotHappenSaysWhoseFaultItIs()
        {
            World w = Demo(ClassId.Warrior);
            Actor a = w.Actors[0];
            string Says() => WhyNot.Press(w, 0, PlayerReasons.ButtonDodge, PlayerReasons.RefusedStaggered);
            a.SwingPending = true;
            Assert.AreEqual(WhyNot.SwingFirst, Says());
            a.SwingPending = false;
            Assert.AreEqual(WhyNot.Wait, Says());
            int enemy = Array.FindIndex(w.Actors, x => x != null && x.Team != a.Team);
            w.Actors[enemy].Cls = ClassId.Farmer;
            a.HitStunTicks = 5;
            a.LastAttacker = enemy; a.LastCause = DamageCause.Melee;
            Assert.AreEqual("THE ENEMY FARMER JUST HIT YOU", Says());
            a.HitStunTicks = 0; a.KVx = 2;
            Assert.AreEqual("THE ENEMY FARMER JUST HIT YOU", Says(), "he still slides from it");
            a.LastCause = DamageCause.KaijuSlam;
            Assert.AreEqual(WhyNot.KaijuHit, Says());
            a.LastAttacker = 0; a.LastCause = DamageCause.Melee;
            Assert.AreEqual(WhyNot.JustHit, Says(), "nobody is accused who did not do it");
            a.StandUp = 1;
            Assert.AreEqual(WhyNot.GettingUp, Says());
        }

        /// <summary>The Miner's press that dug nothing had no words at all.</summary>
        [Test]
        public void ADigThatDoesNotHappenSaysWhy()
        {
            World w = Demo(ClassId.Miner);
            int At(double x, double z) => (int)z * w.Map.Width + (int)x;
            string Says(int code, int cell) => WhyNot.Dig(w, 0, code, cell, out _);
            Assert.AreEqual("NOT ON THE HILL", Says(Terraform.RefusedOccupied, At(w.Map.Hill.X, w.Map.Hill.Z)));
            Assert.AreEqual("TOO CLOSE TO A BASE", Says(Terraform.RefusedOccupied, At(w.Map.Pads[0].X, w.Map.Pads[0].Z)));
            foreach (int code in new[] { Terraform.RefusedOutside, Terraform.RefusedTarget, Terraform.RefusedRoute, Terraform.RefusedRate, TerrainHeight.RefusedTooDeep, TerrainHeight.RefusedTooHigh, TerrainHeight.RefusedSomeone, -99 })
                foreach (int cell in new[] { -1, At(w.Map.Hill.X, w.Map.Hill.Z) })
                    Assert.That(Says(code, cell).Length, Is.InRange(5, 40), code + " " + cell);
        }

        [Test]
        public void EveryPlaceHasItsOwnFewWords()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (KeepOut k in Enum.GetValues(typeof(KeepOut)))
            {
                Assert.IsTrue(seen.Add(WhyNot.Place(k)), k.ToString());
                Assert.LessOrEqual(WhyNot.Place(k).Length, 30);
                Assert.AreEqual(WhyNot.Place(k).ToLowerInvariant(), WhyNot.PlaceSmall(k));
            }
            Assert.AreEqual("NOT ON THE HILL", WhyNot.Place(KeepOut.Hill));
            StringAssert.DoesNotContain("BASE", ActionTags.WallRefusal(BuilderWalls.RefusedKeepOut, out _), "the code alone does not know that it is a base");
        }

        [Test]
        public void TheWordsOnTheGhostAreTheSame()
        {
            Assert.AreEqual("Not on the hill", GhostBlock.Reason(BuilderWalls.RefusedKeepOut, AffordanceScan.HillKeepoutWord));
            Assert.AreEqual("Too close to the egg", GhostBlock.Reason(BuilderWalls.RefusedKeepOut, WhyNot.PlaceSmall(KeepOut.Egg)));
            Assert.AreEqual("Too close to a bulb", GhostBlock.Reason(BuilderWalls.RefusedKeepOut, WhyNot.PlaceSmall(KeepOut.Bulb)));
        }
    }
}
