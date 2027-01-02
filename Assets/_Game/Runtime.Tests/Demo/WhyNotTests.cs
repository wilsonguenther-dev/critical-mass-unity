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
            w.Match.Hatched = true;
            Assert.AreEqual(WhyNot.NothingEats, Says(), "nobody is sent to an egg that is gone");
            w.Match.Hatched = false;
            w.X[0] = w.Map.Hill.X; w.Z[0] = w.Map.Hill.Z;
            Assert.IsNull(Says(), "nothing there: the plain word is the true one");
        }

        /// <summary>One step from the bulb, and with a load one step from the egg, he was told that there is nothing here.</summary>
        [Test]
        public void WhoPressesTooEarlyIsToldToGoCloserAndToWhat()
        {
            World w = Demo(ClassId.Farmer);
            ResourceNode bulb = Array.Find(w.Nodes, n => n.Kind == NodeKind.Biomass);
            Actor a = w.Actors[0];
            string Says() => WhyNot.Press(w, 0, PlayerReasons.ButtonInteract, PlayerReasons.RefusedNoTarget);
            double reach = w.Config.Resources.NodeInteractRange + Collide.ActorRadius(w, 0), egg = w.Config.KaijuFeed.ShrineInteractRange;
            void From(double x, double z, double d) { w.X[0] = x + d; w.Z[0] = z; }
            From(bulb.X, bulb.Z, reach + 0.3);
            Assert.AreEqual("One step closer to the biomass", Says());
            From(bulb.X, bulb.Z, reach + 3);
            Assert.AreEqual("Closer to the biomass", Says());
            From(w.Map.Shrine.X, w.Map.Shrine.Z, egg + 0.3);
            Assert.IsNull(Says(), "with empty hands there is nothing for him at the egg");
            a.Carry = CarryKind.Biomass; a.CarryAmount = 4;
            Assert.AreEqual("One step closer to the egg", Says());
            From(w.Map.Shrine.X, w.Map.Shrine.Z, egg + 2);
            Assert.AreEqual("Closer to the egg", Says());
            From(w.Map.Shrine.X, w.Map.Shrine.Z, egg + WhyNot.InSight + 1);
            Assert.IsNull(Says());
            From(w.Map.Shrine.X, w.Map.Shrine.Z, egg + 0.3);
            w.Match.Hatched = true;
            Assert.IsNull(Says(), "no egg to go closer to");
        }

        /// <summary>"Too close" and "Can't break" read like notes for somebody else: now a tag says what to do in four words, or is not there.</summary>
        [Test]
        public void ASmallTagSaysWhatToDoOrIsNotThere()
        {
            Assert.AreEqual(ActionTags.StepBack, ActionTags.GlanceWords(true, true));
            Assert.IsNull(ActionTags.GlanceWords(true, false), "he was hit: it is not he who stands too close");
            Assert.AreEqual(ActionTags.GoAround, ActionTags.SolidAnswer(ActionTags.CantBreak, false, true, false));
            Assert.AreEqual(ActionTags.JumpOver, ActionTags.SolidAnswer(ActionTags.CantBreak, true, true, false));
            Assert.IsNull(ActionTags.SolidAnswer(ActionTags.CantBreak, false, true, true), "the blow was meant for an enemy");
            Assert.AreEqual(ActionTags.MinerBreaks, ActionTags.SolidAnswer(ActionTags.MinerBreaks, false, true, true), "that one is news");
            foreach (string s in new[] { ActionTags.StepBack, ActionTags.GoAround, ActionTags.JumpOver }) Assert.LessOrEqual(s.Split(' ').Length, 4, s);
            foreach (bool mine in new[] { false, true }) Assert.AreEqual(ActionTags.TooClose, ActionTags.GlanceWords(false, mine), "a normal match is as it was");
            Assert.AreEqual(ActionTags.CantBreak, ActionTags.SolidAnswer(ActionTags.CantBreak, true, false, true));
        }

        /// <summary>The move has one name wherever a player reads it. "Dodged" may stay: it is what happened to a blow, not a button.</summary>
        [Test]
        public void TheDashHasOneNameEverywhere()
        {
            var read = new System.Collections.Generic.List<string>();
            for (int b = 0; b < 12; b++)
            {
                read.Add(ActionTags.ButtonWords(b));
                for (int why = 0; why < 20; why++) foreach (ClassId c in ClassIds.All) read.Add(ActionTags.RefusalWords(b, why, c, 3));
            }
            foreach (Runtime.Input.ControlRow r in Runtime.Input.ControlBindings.Rows) read.Add(r.Label);
            read.Add(Runtime.Menus.B13ClassWords.Dodge);
            foreach (string s in Runtime.Onboarding.B13Hints.Lines) read.Add(s.Replace("{Dodge}", "SHIFT"));
            foreach (ClassId c in ClassIds.All) foreach (Runtime.Menus.Characters.ShowcaseControl k in Runtime.Menus.Characters.CharacterShowcaseData.ControlsFor(c)) { read.Add(k.Label); read.Add(k.What); }
            read.AddRange(Runtime.View.B17.MovesHelp.CardLines);
            CollectionAssert.Contains(read, "Dash");
            CollectionAssert.Contains(read, "DASH");
            foreach (string s in read) if (s != null) Assert.IsFalse(s.IndexOf("dodge", StringComparison.OrdinalIgnoreCase) >= 0, s);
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
            Assert.AreEqual("The enemy Farmer just hit you", Says());
            a.HitStunTicks = 0; a.KVx = 2;
            Assert.AreEqual("The enemy Farmer just hit you", Says(), "he still slides from it");
            a.LastCause = DamageCause.KaijuSlam;
            Assert.AreEqual(WhyNot.KaijuHit, Says());
            a.LastAttacker = 0; a.LastCause = DamageCause.Melee;
            Assert.AreEqual(WhyNot.JustHit, Says(), "nobody is accused who did not do it");
            a.StandUp = 1;
            Assert.AreEqual(WhyNot.GettingUp, Says());
        }

        /// <summary>His tool stood on "place", his hands were empty, and he read that he could not carry more.</summary>
        [Test]
        public void PlacingWithoutABlockSaysThatThereIsNone()
        {
            World w = Demo(ClassId.Miner);
            string Pressed(TerraformMode mode, int blocks)
            {
                w.Terraform.Mode[0] = (byte)mode;
                w.Terraform.Carried[0] = (byte)blocks;
                int code = mode == TerraformMode.Place ? Terraform.Place(w, 0, double.NaN, double.NaN) : Terraform.Dig(w, 0, double.NaN, double.NaN);
                return WhyNot.Dig(w, 0, code, (int)w.Events[(w.EventHead - 1) % World.EventCapacity].B, out _);
            }
            Assert.AreEqual(WhyNot.NoBlock, Pressed(TerraformMode.Place, 0));
            Assert.AreEqual(WhyNot.LoadFull, Pressed(TerraformMode.Dig, (int)w.Config.Abilities.MinerTerraform.CarryMax), "his arms are full");
            Assert.AreNotEqual(WhyNot.NoBlock, Pressed(TerraformMode.Place, 1), "he has one");
        }

        /// <summary>The Miner's press that dug nothing had no words at all.</summary>
        [Test]
        public void ADigThatDoesNotHappenSaysWhy()
        {
            World w = Demo(ClassId.Miner);
            int At(double x, double z) => (int)z * w.Map.Width + (int)x;
            string Says(int code, int cell) => WhyNot.Dig(w, 0, code, cell, out _);
            Assert.AreEqual("Not on the hill", Says(Terraform.RefusedOccupied, At(w.Map.Hill.X, w.Map.Hill.Z)));
            Assert.AreEqual("Too close to a base", Says(Terraform.RefusedOccupied, At(w.Map.Pads[0].X, w.Map.Pads[0].Z)));
            foreach (int code in new[] { Terraform.RefusedOutside, Terraform.RefusedTarget, Terraform.RefusedRoute, Terraform.RefusedRate, TerrainHeight.RefusedTooDeep, TerrainHeight.RefusedTooHigh, TerrainHeight.RefusedSomeone, -99 })
                foreach (int cell in new[] { -1, At(w.Map.Hill.X, w.Map.Hill.Z) })
                    Assert.That(Says(code, cell).Length, Is.InRange(5, 40), code + " " + cell);
        }

        /// <summary>He pressed on the hole he had just dug in a bridge and read that only ground can be dug.</summary>
        [TestCase(Cell.Bridge)]
        [TestCase(Cell.Floor)]
        public void ASquareThatIsOpenAlreadyIsAHole(byte was)
        {
            World w = Demo(ClassId.Miner);
            CriticalMass.Runtime.View.TerrainEdits.Sync(w);
            string Says(int cell) => WhyNot.Dig(w, 0, Terraform.RefusedTarget, cell, out _);
            int dug = Array.IndexOf(w.Map.Cells, was), sky = Array.IndexOf(w.Map.Cells, Cell.Void), wall = Array.IndexOf(w.Map.Cells, Cell.Wall);
            CriticalMass.Sim.Grid.MapGrid.SetCell(w, dug % w.Map.Width, dug / w.Map.Width, Cell.Void);
            Assert.AreEqual("Already a hole", Says(dug));
            Assert.AreEqual("Only ground can be dug", Says(sky), "nobody dug the sky");
            Assert.AreEqual("Only ground can be dug", Says(wall));
            w.Terraform.Mode[0] = (byte)TerraformMode.Place;
            Assert.AreEqual(WhyNot.NoHole, Says(dug), "with a block in his hands the old words");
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
            Assert.AreEqual("Not on the hill", WhyNot.Place(KeepOut.Hill));
            StringAssert.DoesNotContain("BASE", ActionTags.WallRefusal(BuilderWalls.RefusedKeepOut, out _), "the code alone does not know that it is a base");
        }

        [Test]
        public void TheWordsOnTheGhostAreTheSame()
        {
            Assert.AreEqual("Not on the hill", GhostBlock.Reason(BuilderWalls.RefusedKeepOut, AffordanceScan.HillKeepoutWord));
            Assert.AreEqual("Too close to the egg", GhostBlock.Reason(BuilderWalls.RefusedKeepOut, WhyNot.PlaceSmall(KeepOut.Egg)));
            Assert.AreEqual("Too close to biomass", GhostBlock.Reason(BuilderWalls.RefusedKeepOut, WhyNot.PlaceSmall(KeepOut.Bulb)));
        }
    }
}
