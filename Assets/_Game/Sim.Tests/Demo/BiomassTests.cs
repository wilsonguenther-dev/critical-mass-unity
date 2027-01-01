using System;
using System.Linq;
using CriticalMass.Net;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The demo's biomass: no limit for the player, every unit slows, a throw lands as a pile, and none of it is ever lost.</summary>
    public sealed class BiomassTests
    {
        const int Hz = 30;

        /// <summary>A sandbox match with only the player on the field: every bot is out of reach and stays down.</summary>
        static World Alone(ClassId cls = ClassId.Warrior)
        {
            World w = DemoKit.Sandbox(4242, cls);
            for (int i = 1; i < w.ActorCount; i++) Bench(w, i);
            DemoKit.Run(w, 5, DemoKit.Still());
            foreach (LooseOrb o in w.Orbs) { o.Active = false; o.Units = 0; }   // the meat the benched bots left
            SetHands(w, 0);
            return w;
        }

        static void SetHands(World w, int units)
        {
            w.Actors[0].Carry = units > 0 ? CarryKind.Biomass : CarryKind.None;
            w.Actors[0].CarryAmount = units;
            w.Actors[0].CarryMeat = 0;
        }

        static void Bench(World w, int i)
        {
            w.Actors[i].Alive = false;
            w.Actors[i].Hp = 0;
            w.Actors[i].RespawnIn = 1e9;
        }

        static void Stand(World w, int i, double x, double z)
        {
            w.X[i] = w.PrevX[i] = x;
            w.Z[i] = w.PrevZ[i] = z;
            w.Vx[i] = w.Vz[i] = 0;
            Actor a = w.Actors[i];
            a.Alive = true;
            a.Hp = a.MaxHp;
            a.RespawnIn = 0;
            a.StandUp = 0;
        }

        static void Send(World w, DemoCommandKind kind, int amount, double x = double.NaN, double z = double.NaN, int actor = 0) =>
            Assert.IsTrue(DemoHooks.Queue(w, new DemoCommand(kind, amount, ClassId.Warrior, actor, x, z)));

        static int Piled(World w)
        {
            int n = 0;
            foreach (int u in w.Demo.Biomass.PileUnits) n += u;
            return n;
        }

        static int PileCount(World w)
        {
            int n = 0;
            foreach (int u in w.Demo.Biomass.PileUnits) if (u > 0) n++;
            return n;
        }

        static int Carried(World w)
        {
            int n = 0;
            foreach (Actor a in w.Actors) n += (a.Carry == CarryKind.Biomass ? a.CarryAmount : 0) + a.CarryMeat;
            return n;
        }

        /// <summary>The start and direction of a straight run of open ground at least length long.</summary>
        static void OpenLane(World w, double length, out double x, out double z, out double dx)
        {
            for (int cz = 2; cz < w.Map.Height - 2; cz++)
                for (int cx = 2; cx + length + 2 < w.Map.Width; cx++)
                {
                    bool ok = true;
                    for (int i = -1; i <= length + 1 && ok; i++)
                        for (int j = -1; j <= 1 && ok; j++) ok = Terraform.WalkableAt(w.Map, cx + i + 0.5, cz + j + 0.5);
                    double sx = w.Map.Shrine.X - cx, sz = w.Map.Shrine.Z - cz;
                    if (!ok || sx * sx + sz * sz < 400) continue;
                    x = cx + 0.5;
                    z = cz + 0.5;
                    dx = 1;
                    return;
                }
            throw new InvalidOperationException("no open lane on this map");
        }

        // ------------------------------------------------------------------ the panel's buttons

        [Test]
        public void ThePanelSetsAnyAmountAndReadsItBack()
        {
            World w = Alone();
            foreach (int n in new[] { 0, 1, 50, 500, 0 })
            {
                Send(w, DemoCommandKind.SetBiomass, n);
                DemoKit.Run(w, 1, DemoKit.Still());
                Assert.AreEqual(n, DemoHooks.CarryLoad(w, 0));
                Assert.AreEqual(n > 0 ? CarryKind.Biomass : CarryKind.None, w.Actors[0].Carry);
            }
            Send(w, DemoCommandKind.AddBiomass, 10);
            Send(w, DemoCommandKind.AddBiomass, 1);
            Send(w, DemoCommandKind.AddBiomass, -4);
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(7, w.Actors[0].CarryAmount);
            Send(w, DemoCommandKind.AddBiomass, -100);
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(0, w.Actors[0].CarryAmount, "never under zero");
            Assert.AreEqual(CarryKind.None, w.Actors[0].Carry);
            Send(w, DemoCommandKind.SetBiomass, int.MaxValue);
            Send(w, DemoCommandKind.AddBiomass, int.MaxValue);
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(DemoHooks.PanelMaxLoad, w.Actors[0].CarryAmount, "a silly number stops at a big one");
        }

        [Test]
        public void SettingAnAmountMakesTheCargoBiomass()
        {
            World w = Alone();
            w.Actors[0].Carry = CarryKind.Corruption;
            w.Actors[0].CarryAmount = 1;
            Send(w, DemoCommandKind.AddBiomass, 10);
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(CarryKind.Biomass, w.Actors[0].Carry);
            Assert.AreEqual(10, w.Actors[0].CarryAmount);
        }

        // ------------------------------------------------------------------ the slowdown

        [Test]
        public void EveryUnitSlowsFurtherAndThereIsNoFloor()
        {
            World w = Alone();
            foreach (ClassId cls in ClassIds.All)
            {
                double last = DemoHooks.CarrySpeedAt(w, cls, 0);
                Assert.AreEqual(1.0, last);
                for (int n = 1; n <= 2000; n++)
                {
                    double s = DemoHooks.CarrySpeedAt(w, cls, n);
                    Assert.Less(s, last, $"{cls} with {n}");
                    Assert.Greater(s, 0);
                    last = s;
                }
                Assert.Less(last, 0.011, "2000 units is a crawl, not a floor");
            }
            Assert.Greater(DemoHooks.CarrySpeedAt(w, ClassId.Farmer, 10), DemoHooks.CarrySpeedAt(w, ClassId.Warrior, 10), "the Farmer carries best");
            Assert.AreEqual(1.0, DemoHooks.CarrySpeedAt(DemoKit.Normal(), ClassId.Warrior, 50), "a normal match has no carry weight");
        }

        [Test]
        public void TheNumberOnScreenChangesWithEveryUnit()
        {
            World w = Alone();
            foreach (ClassId cls in new[] { ClassId.Warrior, ClassId.Farmer })
            {
                string last = null;
                for (int n = 0; n <= 500; n++)
                {
                    string s = (100 * DemoHooks.CarrySpeedAt(w, cls, n)).ToString("F" + DemoHooks.CarrySpeedDecimals(w, cls, n), System.Globalization.CultureInfo.InvariantCulture);
                    Assert.AreNotEqual(last, s, $"{cls} with {n}");
                    last = s;
                }
            }
            Assert.AreEqual(0, DemoHooks.CarrySpeedDecimals(w, ClassId.Warrior, 6), "whole numbers while they are enough");
        }

        static double Walked(int load, ClassId cls, bool dodge)
        {
            World w = Alone(cls);
            OpenLane(w, 16, out double x, out double z, out double dx);
            Stand(w, 0, x, z);
            Send(w, DemoCommandKind.SetBiomass, load);
            InputFrame f = DemoKit.Still();
            f.MoveX = dx;
            for (int t = 0; t < 3 * Hz; t++)
            {
                f.Dodge = dodge && t == 10;
                DemoKit.Run(w, 1, f);
            }
            Assert.AreEqual(load, w.Actors[0].CarryAmount);
            return w.X[0] - x;
        }

        [Test]
        public void ThreeSecondsOfWalkingGetShorterWithEveryStep()
        {
            foreach (bool dodge in new[] { false, true })
            {
                double empty = Walked(0, ClassId.Warrior, dodge), last = double.PositiveInfinity;
                World w = Alone();
                foreach (int n in new[] { 0, 1, 2, 3, 5, 6, 10, 20, 21, 50, 100, 101, 500 })
                {
                    double d = Walked(n, ClassId.Warrior, dodge);
                    Console.WriteLine($"[demo carry] {n} units, dodge {dodge}: {d:F3} u in 3 s ({100 * d / empty:F1} %), shown {100 * DemoHooks.CarrySpeedAt(w, ClassId.Warrior, n):F1} %");
                    Assert.Less(d, last, $"{n} units");
                    Assert.Greater(d, 0, "slowed, never stopped");
                    if (!dodge) Assert.AreEqual(DemoHooks.CarrySpeedAt(w, ClassId.Warrior, n), d / empty, 0.04, "the number on screen is the speed on the ground");
                    last = d;
                }
            }
        }

        // ------------------------------------------------------------------ no limit

        [Test]
        public void ThePlayerGathersFortyFromOneBushWithoutARefusal()
        {
            World w = Alone(ClassId.Farmer);
            int node = Array.FindIndex(w.Nodes, n => n.Kind == NodeKind.Biomass);
            Stand(w, 0, w.Nodes[node].X, w.Nodes[node].Z);
            InputFrame f = DemoKit.Still();
            f.Interact = true;
            int refused = 0, head = w.EventHead;
            DemoKit.Run(w, 60 * Hz, f, x =>
            {
                for (; head < x.EventHead; head++) if (x.Events[head % x.Events.Length].Type == SimEventType.ActionRefused) refused++;
            });
            Assert.GreaterOrEqual(w.Actors[0].CarryAmount, 40);
            Assert.AreEqual(0, refused);
            Assert.AreEqual(w.Nodes[node].MaxCharges, w.Nodes[node].Charges, "the bush never runs out");
        }

        [Test]
        public void BotsKeepTheirClassLimit()
        {
            World w = DemoKit.Sandbox(9);
            DemoKit.Run(w, 180 * Hz, DemoKit.Still(), x =>
            {
                for (int i = 1; i < x.ActorCount; i++)
                    Assert.LessOrEqual(DemoHooks.CarryLoad(x, i), x.Config.Class(x.Actors[i].Cls).CarryCapacity, $"bot {i} at tick {x.Tick}");
            });
        }

        // ------------------------------------------------------------------ the throw

        [Test]
        public void ATapThrowsFiveAndTheSpeedComesBackAtOnce()
        {
            World w = Alone();
            OpenLane(w, 16, out double x, out double z, out _);
            Stand(w, 0, x, z);
            Send(w, DemoCommandKind.SetBiomass, 40);
            DemoKit.Run(w, 1, DemoKit.Still());
            DemoHooks.ThrowLanding(w, 0, 5, x + 20, z, out double lx, out double lz);
            Send(w, DemoCommandKind.ThrowBiomass, 5, x + 20, z);
            Assert.AreEqual(40, w.Actors[0].CarryAmount, "asked for, not done yet");
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(35, w.Actors[0].CarryAmount);
            Assert.AreEqual(DemoHooks.CarrySpeedAt(w, ClassId.Warrior, 35), DemoHooks.CarrySpeed(w, 0));
            Assert.AreEqual(5, Piled(w), "five in the air");
            DemoKit.Run(w, 2 * Hz, DemoKit.Still());
            Assert.AreEqual(5, Piled(w), "and on the ground");
            Assert.AreEqual(lx, w.Demo.Biomass.PileX[0], 1e-9, "where the arc said");
            Assert.AreEqual(lz, w.Demo.Biomass.PileZ[0], 1e-9);
            Assert.AreEqual(7.3, lx - x, 0.1, "about 8 u, a little less for five");

            // walk over it: back in the arms
            Stand(w, 0, lx, lz);
            DemoKit.Run(w, 2, DemoKit.Still());
            Assert.AreEqual(40, w.Actors[0].CarryAmount);
            Assert.AreEqual(0, Piled(w));
        }

        [Test]
        public void AHoldThrowsEverythingAndABiggerBundleFliesLessFar()
        {
            double last = double.PositiveInfinity;
            foreach (int n in new[] { 1, 5, 20, 60 })
            {
                World w = Alone();
                OpenLane(w, 16, out double x, out double z, out _);
                Stand(w, 0, x, z);
                Send(w, DemoCommandKind.SetBiomass, n);
                Send(w, DemoCommandKind.ThrowBiomass, 0, x + 20, z);
                DemoKit.Run(w, 2 * Hz, DemoKit.Still());
                Assert.AreEqual(0, w.Actors[0].CarryAmount);
                Assert.AreEqual(CarryKind.None, w.Actors[0].Carry);
                Assert.AreEqual(1.0, DemoHooks.CarrySpeed(w, 0), "light again");
                Assert.AreEqual(n, Piled(w));
                double d = w.Demo.Biomass.PileX[0] - x;
                Assert.Less(d, last);
                Assert.Greater(d, 2, "clear of the thrower");
                last = d;
            }
        }

        /// <summary>Beside a cliff or a wall a throw is pulled back to his feet, inside his own pick-up reach. The load then jumped back
        /// into his hands a second and a half later although he had not moved: a hold had "thrown nothing".</summary>
        [Test]
        public void AHoldEmptiesTheHandsForGoodAtAnyLoadForEveryClassAlsoAtACliff()
        {
            foreach (ClassId cls in ClassIds.All)
            {
                World w = Alone(cls);
                double reach = w.Demo != null ? DemoHooks.Cfg(w).Biomass.PickupRange + Collide.ActorRadius(w, 0) : 0;
                double cliffX = double.NaN, cliffZ = double.NaN, aimX = 0, aimZ = 0;
                for (int cz = 2; cz < w.Map.Height - 2 && double.IsNaN(cliffX); cz++)
                    for (int cx = 2; cx < w.Map.Width - 2 && double.IsNaN(cliffX); cx++)
                        for (int k = 0; k < 8; k++)
                        {
                            double x = cx + 0.5, z = cz + 0.5;
                            if (!Collide.FootprintClear(w, 0, x, z)) continue;
                            w.X[0] = x;
                            w.Z[0] = z;
                            double ax = x + 5 * Math.Cos(k * Math.PI / 4), az = z + 5 * Math.Sin(k * Math.PI / 4);
                            DemoHooks.ThrowLanding(w, 0, 200, ax, az, out double lx, out double lz);
                            if ((lx - x) * (lx - x) + (lz - z) * (lz - z) > reach * reach * 0.8) continue;
                            cliffX = x;
                            cliffZ = z;
                            aimX = ax;
                            aimZ = az;
                            break;
                        }
                Assert.IsFalse(double.IsNaN(cliffX), "a place where the throw falls short");
                foreach (int load in new[] { 1, 5, 10, 50, 200, 5000 })
                {
                    string at = $"{cls}, {load} units";
                    World v = Alone(cls);
                    Stand(v, 0, cliffX, cliffZ);
                    Send(v, DemoCommandKind.SetBiomass, load);
                    DemoKit.Run(v, 1, DemoKit.Still());
                    Send(v, DemoCommandKind.ThrowBiomass, 0, aimX, aimZ);
                    DemoKit.Run(v, 1, DemoKit.Still());
                    Assert.AreEqual(0, Carried(v), at);
                    DemoKit.Run(v, 5 * Hz, DemoKit.Still(), x => Assert.AreEqual(0, Carried(x), at + ": back in his hands though he stood still"));
                    Assert.AreEqual(load, Piled(v), at);
                    // A step away and back over it: that is picking it up.
                    double px = v.Demo.Biomass.PileX[0], pz = v.Demo.Biomass.PileZ[0];
                    v.X[0] = cliffX + 3;
                    DemoKit.Run(v, 1, DemoKit.Still());
                    v.X[0] = px;
                    v.Z[0] = pz;
                    DemoKit.Run(v, 1, DemoKit.Still());
                    Assert.AreEqual(load, Carried(v), at + ": walked over");
                }
            }
        }

        [Test]
        public void AThrowWithNothingToThrowDoesNothing()
        {
            World w = Alone();
            Send(w, DemoCommandKind.ThrowBiomass, 0, w.X[0] + 5, w.Z[0]);
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(0, w.Demo.Biomass.Throws);
            w.Actors[0].Carry = CarryKind.Corruption;
            w.Actors[0].CarryAmount = 1;
            Send(w, DemoCommandKind.ThrowBiomass, 5, w.X[0] + 5, w.Z[0]);
            Send(w, DemoCommandKind.ThrowBiomass, 5, 0, 0, 99);
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(1, w.Actors[0].CarryAmount, "corruption is not biomass");
        }

        [Test]
        public void NoThrowLandsOffTheIsland()
        {
            World w = Alone();
            int spots = 0, pulled = 0;
            for (int cz = 0; cz < w.Map.Height; cz += 3)
                for (int cx = 0; cx < w.Map.Width; cx += 3)
                {
                    if (!Terraform.WalkableAt(w.Map, cx + 0.5, cz + 0.5)) continue;
                    w.X[0] = cx + 0.5;
                    w.Z[0] = cz + 0.5;
                    for (int k = 0; k < 8; k++)
                    {
                        double ax = w.X[0] + 30 * Math.Cos(k * Math.PI / 4), az = w.Z[0] + 30 * Math.Sin(k * Math.PI / 4);
                        DemoHooks.ThrowLanding(w, 0, 1, ax, az, out double lx, out double lz);
                        bool egg = DemoHooks.ThrowFeeds(w, 0, 1, ax, az);   // into the egg, on purpose
                        if (egg) Assert.IsTrue(lx == w.Map.Shrine.X && lz == w.Map.Shrine.Z, $"from ({cx}, {cz}) direction {k}");
                        else Assert.IsTrue(Terraform.WalkableAt(w.Map, lx, lz), $"from ({cx}, {cz}) direction {k}");
                        spots++;
                        double dx = lx - w.X[0], dz = lz - w.Z[0];
                        if (dx * dx + dz * dz < 49) pulled++;
                    }
                }
            Assert.Greater(spots, 1000);
            Assert.Greater(pulled, 50, "the check can fail: many of these throws aim off the edge");
        }

        // ------------------------------------------------------------------ the egg

        /// <summary>A free place this far from the egg, in direction deg.</summary>
        static bool FromTheEgg(World w, double deg, double far, out double x, out double z)
        {
            x = w.Map.Shrine.X + far * Math.Cos(deg * Math.PI / 180);
            z = w.Map.Shrine.Z + far * Math.Sin(deg * Math.PI / 180);
            return Terraform.WalkableAt(w.Map, x, z);
        }

        [Test]
        public void AThrowAtTheEggFeedsItFromBesideItAndFromAfar([Values(2.4, 4.5, 7.5)] double far, [Values(0, 5)] int amount)
        {
            int tried = 0;
            for (int deg = 0; deg < 360; deg += 45)
                foreach (double past in new[] { 0.0, 1.2, 9.0 })   // on its middle, on its edge, far behind it
                    foreach (double off in new[] { 0.0, 3.0, -3.0 })
                    {
                        World w = Alone();
                        if (!FromTheEgg(w, deg, far, out double x, out double z)) continue;
                        Stand(w, 0, x, z);
                        SetHands(w, 8);
                        double a = (deg + 180 + off) * Math.PI / 180, tx = x + (far + past) * Math.Cos(a), tz = z + (far + past) * Math.Sin(a);
                        int head = w.EventHead, fed = 0, want = amount == 0 ? 8 : amount;
                        Send(w, DemoCommandKind.ThrowBiomass, amount, tx, tz);
                        DemoKit.Run(w, 2 * Hz, DemoKit.Still());
                        for (; head < w.EventHead; head++)
                        {
                            SimEvent e = w.Events[head % World.EventCapacity];
                            if (e.Type == SimEventType.DeliverBiomass && e.A == 0) fed += (int)e.Value;
                        }
                        Assert.AreEqual(want, fed, $"from {deg} degrees, {far} away, aimed {past} past its middle, {off} degrees beside it");
                        Assert.AreEqual(8 - want, w.Actors[0].CarryAmount);
                        Assert.AreEqual(0, Piled(w), "nothing lies about");
                        Assert.Greater(w.Match.Allegiance.Azure, 0);
                        Assert.AreEqual(DemoHooks.LooseLoad.None, DemoHooks.Loose(w, 0));
                        tried++;
                    }
            Assert.Greater(tried, 20);
        }

        /// <summary>The same throw without an egg there is the throw as it always was.</summary>
        [Test]
        public void EveryThrowThatIsNotAtTheEggStaysAsItWas()
        {
            World w = Alone(), none = Alone();
            none.Match.Hatched = true;
            int same = 0, egg = 0;
            for (int deg = 0; deg < 360; deg += 15)
                for (double far = 2.4; far < 14; far += 1.1)
                {
                    if (!FromTheEgg(w, deg, far, out double x, out double z)) continue;
                    w.X[0] = none.X[0] = x;
                    w.Z[0] = none.Z[0] = z;
                    for (int aim = 0; aim < 360; aim += 10)
                        foreach (double to in new[] { 1.0, 3.0, 20.0 })
                        {
                            double tx = x + to * Math.Cos(aim * Math.PI / 180), tz = z + to * Math.Sin(aim * Math.PI / 180);
                            DemoHooks.ThrowLanding(none, 0, 8, tx, tz, out double ox, out double oz);
                            DemoHooks.ThrowLanding(w, 0, 8, tx, tz, out double lx, out double lz);
                            bool standsAtIt = far <= w.Config.KaijuFeed.ShrineInteractRange;
                            if (standsAtIt) Assert.IsTrue(DemoHooks.ThrowFeeds(w, 0, 8, tx, tz), $"beside the egg it goes into it, wherever he points ({deg}, {aim}, {to})");
                            if (DemoHooks.ThrowFeeds(w, 0, 8, tx, tz))
                            {
                                egg++;
                                double beside = Math.Abs(((aim - deg - 180) % 360 + 540) % 360 - 180);
                                Assert.Less(far, 8 / 1.16 + w.Map.Shrine.SolidR + 1e-9, "out of reach");
                                if (!standsAtIt) Assert.Less(beside, 90, "he throws away from it");
                                if (far > 7) Assert.LessOrEqual(beside, 15, "a few degrees, or the point is on it");
                                continue;
                            }
                            same++;
                            Assert.AreEqual(ox, lx);
                            Assert.AreEqual(oz, lz);
                        }
                }
            Assert.Greater(same, 2000);
            Assert.Greater(egg, 50);
        }

        [Test]
        public void AMissSaysSoUntilItIsPickedUp()
        {
            World w = Alone();
            Assert.IsTrue(FromTheEgg(w, 90, 6, out double x, out double z));
            Stand(w, 0, x, z);
            SetHands(w, 8);
            double sx = w.Map.Shrine.X - x, sz = w.Map.Shrine.Z - z, c = Math.Cos(0.5), s = Math.Sin(0.5);
            Send(w, DemoCommandKind.ThrowBiomass, 0, x + sx * c - sz * s, z + sx * s + sz * c);   // 29 degrees beside it
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(DemoHooks.LooseLoad.MissedTheEgg, DemoHooks.Loose(w, 0));
            DemoKit.Run(w, 3 * Hz, DemoKit.Still());
            Assert.AreEqual(8, Piled(w));
            Assert.AreEqual(DemoHooks.LooseLoad.MissedTheEgg, DemoHooks.Loose(w, 0));
            DemoKit.Run(w, 10 * Hz, DemoKit.Still());
            Assert.AreEqual(DemoHooks.LooseLoad.None, DemoHooks.Loose(w, 0), "not for ever");

            SetHands(w, 3);
            Send(w, DemoCommandKind.ThrowBiomass, 0, x - sx, z - sz);
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(DemoHooks.LooseLoad.OnTheGround, DemoHooks.Loose(w, 0), "away from the egg is no miss");
        }

        [Test]
        public void WhatIsInTheAirWhenItHatchesFallsBesideIt()
        {
            World w = Alone();
            Assert.IsTrue(FromTheEgg(w, 90, 6, out double x, out double z));
            Stand(w, 0, x, z);
            SetHands(w, 8);
            Send(w, DemoCommandKind.ThrowBiomass, 0, w.Map.Shrine.X, w.Map.Shrine.Z);
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(8, Piled(w));
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.HatchNow));
            DemoKit.Run(w, 2 * Hz, DemoKit.Still());
            Assert.IsTrue(w.Match.Hatched);
            Assert.AreEqual(8, Piled(w) + w.Actors[0].CarryAmount, "nothing is lost");
        }

        /// <summary>A friend who feeds best stands beside him: the button still does what the prompt says.</summary>
        [Test]
        public void AtTheEggTheButtonFeedsItAlsoBesideAFarmer()
        {
            World w = Alone();
            int friend = Enumerable.Range(1, w.ActorCount - 1).First(j => w.Actors[j].Team == w.Actors[0].Team);
            Assert.IsTrue(FromTheEgg(w, 90, 2.6, out double x, out double z));
            Stand(w, 0, x, z);
            Stand(w, friend, x + 1.2, z);
            w.Actors[friend].Cls = ClassId.Farmer;
            SetHands(w, 5);
            Assert.AreEqual(HandJob.FeedBiomass, DemoAsks.AtHand(w, 0));
            int head = w.EventHead, fed = 0, given = 0;
            InputFrame keys = DemoKit.Still();
            keys.Interact = true;
            DemoKit.Run(w, Hz, keys);
            for (; head < w.EventHead; head++)
            {
                SimEvent e = w.Events[head % World.EventCapacity];
                if (e.Type == SimEventType.DeliverBiomass && e.A == 0) fed += (int)e.Value;
                if (e.Type == SimEventType.Handoff && e.A == 0) given++;
            }
            Assert.AreEqual(5, fed);
            Assert.AreEqual(0, given);
        }

        [Test]
        public void ATeammateCatchesItAndAnEnemyCanTakeItOffTheGround()
        {
            World w = Alone();
            OpenLane(w, 16, out double x, out double z, out _);
            int friend = Array.FindIndex(w.Actors, 1, a => a.Team == w.Actors[0].Team), enemy = Array.FindIndex(w.Actors, a => a.Team != w.Actors[0].Team);
            foreach (int who in new[] { friend, enemy })
            {
                World v = Alone();
                Stand(v, 0, x, z);
                v.Actors[who].IsHuman = true;   // no carry limit, so the whole bundle moves
                Stand(v, who, x + 4, z);
                Send(v, DemoCommandKind.SetBiomass, 5);
                Send(v, DemoCommandKind.ThrowBiomass, 5, x + 20, z);
                bool inAir = false;
                for (int t = 0; t < Hz; t++)
                {
                    v.X[who] = x + 4;
                    v.Z[who] = z;
                    DemoKit.Run(v, 1, DemoKit.Still());
                    if (v.Actors[who].CarryAmount > 0 && t < 15) inAir = true;
                }
                Assert.AreEqual(who == friend, inAir, who == friend ? "a friend under it catches it" : "it flies over an enemy");
                if (who != enemy) continue;
                Assert.AreEqual(5, Piled(v));
                Stand(v, who, v.Demo.Biomass.PileX[0], v.Demo.Biomass.PileZ[0]);
                DemoKit.Run(v, 1, DemoKit.Still());
                Assert.AreEqual(5, v.Actors[who].CarryAmount, "anyone can pick it up");
            }
        }

        [Test]
        public void AKnockedOutCarrierLeavesTheLoadWhereHeFell()
        {
            World w = Alone();
            OpenLane(w, 16, out double x, out double z, out _);
            Stand(w, 0, x, z);
            Send(w, DemoCommandKind.SetBiomass, 12);
            DemoKit.Run(w, 1, DemoKit.Still());
            w.Actors[0].SpawnProtect = 0;
            Damage.ApplyDamage(w, 0, 100000, -1, x, z, DamageCause.Fall);
            Assert.IsFalse(w.Actors[0].Alive);
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(12, Piled(w));
            Assert.AreEqual(1, PileCount(w));
            Assert.AreEqual(x, w.Demo.Biomass.PileX[0], 1.0);
            Assert.AreEqual(z, w.Demo.Biomass.PileZ[0], 1.0);
            DemoKit.Run(w, 5 * Hz, DemoKit.Still());
            Assert.AreEqual(12, Piled(w) + Carried(w), "once, not once a tick");
        }

        [Test]
        public void APileMovesWhenTheGroundUnderItGoes()
        {
            World w = Alone();
            OpenLane(w, 16, out double x, out double z, out _);
            Stand(w, 0, x, z);
            Send(w, DemoCommandKind.SetBiomass, 7);
            Send(w, DemoCommandKind.ThrowBiomass, 0, x + 6, z);
            DemoKit.Run(w, Hz, DemoKit.Still());
            double px = w.Demo.Biomass.PileX[0], pz = w.Demo.Biomass.PileZ[0];
            int cell = (int)pz * w.Map.Width + (int)px;
            int hole = Array.FindIndex(w.Map.Cells, c => !MapGrid.IsWalkableType(c));
            w.Map.Cells[cell] = w.Map.Cells[hole];
            Assert.IsFalse(Terraform.WalkableAt(w.Map, px, pz));
            DemoKit.Run(w, 1, DemoKit.Still());
            Assert.AreEqual(7, Piled(w));
            Assert.IsTrue(Terraform.WalkableAt(w.Map, w.Demo.Biomass.PileX[0], w.Demo.Biomass.PileZ[0]));
            Assert.Less(Math.Abs(w.Demo.Biomass.PileX[0] - px) + Math.Abs(w.Demo.Biomass.PileZ[0] - pz), 3, "to the ground beside it");
        }

        [Test]
        public void MorePilesThanSlotsMergeAndLoseNothing()
        {
            World w = Alone();
            BiomassDemoState s = w.Demo.Biomass;
            int walk = 0, thrown = 0, most = 0;
            for (int cz = 1; cz < w.Map.Height && walk < 90; cz += 5)
                for (int cx = 1; cx < w.Map.Width && walk < 90; cx += 5)
                {
                    if (!Terraform.WalkableAt(w.Map, cx + 0.5, cz + 0.5)) continue;
                    walk++;
                    Stand(w, 0, cx + 0.5, cz + 0.5);
                    Send(w, DemoCommandKind.SetBiomass, 3);
                    DemoKit.Run(w, 1, DemoKit.Still());
                    Send(w, DemoCommandKind.ThrowBiomass, 0, cx + 3.5, cz + 0.5);
                    int before = Piled(w), events = w.EventHead;
                    DemoKit.Run(w, 1, DemoKit.Still());
                    thrown = Piled(w) - before + Eaten(w, events);   // from beside the egg they go into it, the last one on this tick
                    Assert.AreEqual(3, thrown + w.Actors[0].CarryAmount, $"throw {walk}");
                    most = Math.Max(most, PileCount(w));
                }
            Assert.AreEqual(90, walk);
            Assert.AreEqual(BiomassDemoState.PileCapacity, most, "the pool really filled up");
        }

        // ------------------------------------------------------------------ nothing is ever lost

        /// <summary>What the egg has taken since that place in the match's event list.</summary>
        static int Eaten(World w, int since)
        {
            int n = 0;
            for (int k = since; k < w.EventHead; k++)
                if (w.Events[k % w.Events.Length].Type == SimEventType.DeliverBiomass) n += (int)w.Events[k % w.Events.Length].Value;
            return n;
        }

        /// <summary>
        /// A whole random match: bots fight, feed and are knocked out while random buttons are pressed for random fighters. Every
        /// tick the books must balance: what is carried plus what lies in piles changes only by a unit gathered, a unit handed
        /// in at the egg, meat taken from the ground, or a panel button that sets the load.
        /// </summary>
        static string Books(int seed, int seconds, out ulong hash, bool roster = false)
        {
            World w = DemoKit.Sandbox(seed, (ClassId)(seed % 6));
            var rng = new Random(seed * 7919);
            var orbUnits = new int[w.Orbs.Length];
            var orbTtl = new int[w.Orbs.Length];
            int throws = 0, falls = 0, gathered = 0, fed = 0, meat = 0, merges = 0, head = w.EventHead;
            var still = DemoKit.Still();
            int meatTtl = Durations.T30(w.Config, w.Config.Resources.MeatOrbLifetimeTicks);
            for (int t = 0; t < seconds * Hz; t++)
            {
                // Panel buttons go in on their own tick start, so read the load they change right before and after.
                if (rng.Next(8) == 0)
                {
                    int who = rng.Next(3) == 0 ? rng.Next(w.ActorCount) : 0;
                    bool hold = rng.Next(3) == 0;
                    DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.ThrowBiomass, hold ? 0 : 5, ClassId.Warrior, who, w.X[who] + rng.Next(-12, 13), w.Z[who] + rng.Next(-12, 13)));
                }
                if (rng.Next(50) == 0)
                {
                    int who = rng.Next(3) == 0 ? rng.Next(w.ActorCount) : 0;
                    DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.AddBiomass, rng.Next(1, 30), ClassId.Warrior, who));
                    DemoHooks.BeginTick(w);   // now, so the units the button makes are in the books before the tick is weighed
                }
                // Knock-outs of loaded fighters are rare in one minute, so help them along, at a random moment.
                if (rng.Next(120) == 0)
                {
                    int who = rng.Next(w.ActorCount);
                    if (w.Actors[who].Alive) Damage.ApplyDamage(w, who, 100000, -1, w.X[who], w.Z[who], DamageCause.Fall);
                    if (!w.Actors[who].Alive && w.Actors[who].LostCargo.Amount > 0) falls++;
                }
                // Lane 1's buttons: enemies come and go, everybody else leaves and comes back, the player changes class.
                if (roster && rng.Next(60) == 0)
                    for (int n = rng.Next(1, 4); n > 0; n--)   // several on one tick: out and in again, a pick just as he falls
                    {
                        DemoCommandKind[] k = { DemoCommandKind.SpawnEnemy, DemoCommandKind.RemoveEnemy, DemoCommandKind.SpawnAllEnemies, DemoCommandKind.RemoveAllEnemies, DemoCommandKind.ClearOtherBots, DemoCommandKind.SwitchClass };
                        // (The match's own bots are cleared seldom and come back soon: somebody has to feed the egg.)
                        DemoHooks.Queue(w, new DemoCommand(k[rng.Next(k.Length)], rng.Next(5) == 0 ? 0 : DemoHooks.BringBotsBack, (ClassId)rng.Next(6)));
                    }
                if (roster && rng.Next(40) == 0)   // a loaded enemy, else there is nothing to lose
                {
                    DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.AddBiomass, rng.Next(1, 30), ClassId.Warrior, DemoHooks.EnemySlot(w, (ClassId)rng.Next(6))));
                    DemoHooks.BeginTick(w);
                }
                int inHand = 0;   // killed above: the load waits in LostCargo until this tick ends
                for (int i = 0; i < w.ActorCount; i++)
                    if (!w.Actors[i].Alive && w.Demo.Biomass.WasAlive[i] != 0 && w.Actors[i].LostCargo.Kind == CarryKind.Biomass) inHand += w.Actors[i].LostCargo.Amount;
                int early = Eaten(w, head);   // a button that went in above may have thrown into the egg with no slot free: gone already, and its event is read below
                int before = Carried(w) + Piled(w) + inHand + early, throwsBefore = w.Demo.Biomass.Throws, pilesBefore = PileCount(w);
                for (int k = 0; k < orbUnits.Length; k++) { orbUnits[k] = w.Orbs[k].Active ? w.Orbs[k].Units : 0; orbTtl[k] = w.Orbs[k].Ttl; }

                if (rng.Next(4) == 0) DemoKit.Run(w, 1, still);
                else DemoKit.Run(w, 1);

                int expect = before;
                for (; head < w.EventHead; head++)
                {
                    SimEvent e = w.Events[head % w.Events.Length];
                    if (e.Type == SimEventType.Gather && w.Nodes[e.B].Kind == NodeKind.Biomass) { expect++; gathered++; }
                    if (e.Type == SimEventType.MeatPop) { orbUnits[e.B] = (int)w.Config.Resources.MeatUnitsPerKill; orbTtl[e.B] = meatTtl; }   // dropped, perhaps grabbed, this tick
                    if (e.Type == SimEventType.DeliverBiomass) { expect -= (int)e.Value; fed += (int)e.Value; }
                }
                for (int k = 0; k < orbUnits.Length; k++)
                {
                    if (orbUnits[k] <= 0 || orbTtl[k] <= 1) continue;   // empty, or gone by itself this tick
                    LooseOrb o = w.Orbs[k];
                    int left = o.Active && o.Ttl == orbTtl[k] - 1 ? o.Units : 0;
                    expect += orbUnits[k] - left;
                    meat += orbUnits[k] - left;
                }
                Assert.AreEqual(expect, Carried(w) + Piled(w), $"seed {seed} tick {w.Tick}: biomass appeared or vanished");
                throws += w.Demo.Biomass.Throws - throwsBefore;
                if (PileCount(w) < pilesBefore) merges++;
                for (int k = 0; k < BiomassDemoState.PileCapacity; k++)
                    if (w.Demo.Biomass.PileUnits[k] > 0 && w.Tick >= w.Demo.Biomass.PileLandTick[k])
                        Assert.IsTrue(Terraform.WalkableAt(w.Map, w.Demo.Biomass.PileX[k], w.Demo.Biomass.PileZ[k]), $"seed {seed} tick {w.Tick}: pile {k} lies where nobody can stand");
            }
            Assert.Greater(throws, 20, "throws happened");
            Assert.Greater(falls, 0, "loaded fighters were knocked out");
            Assert.Greater(gathered, 0, "bushes were gathered");
            Assert.Greater(fed, 0, "the egg was fed");
            Assert.Greater(merges, 0, "piles were taken or merged");
            hash = StateHash.Of(w);
            return $"[demo books] seed {seed}: throws {throws}, loaded knock-outs {falls}, gathered {gathered}, fed {fed}, meat {meat}, piles taken or merged {merges}, on the ground at the end {Piled(w)} in {PileCount(w)}";
        }

        [Test]
        public void BiomassIsNeverLostOverRandomPlay()
        {
            for (int seed = 1; seed <= 6; seed++) Console.WriteLine(Books(seed, 300, out _));   // past the hatch at 240 s
        }

        [Test]
        public void BiomassIsNeverLostWhileFightersComeAndGo()
        {
            for (int seed = 21; seed <= 26; seed++) Console.WriteLine(Books(seed, 300, out _, true));
        }

        [Test]
        public void TheSameThrowsGiveTheSameMatchTwice()
        {
            Books(11, 60, out ulong a);
            Books(11, 60, out ulong b);
            Assert.AreEqual(a, b);
        }

        [Test]
        public void ARestartClearsThePiles()
        {
            World w = DemoKit.Sandbox(), fresh = DemoKit.Sandbox();
            Send(w, DemoCommandKind.SetBiomass, 30);
            Send(w, DemoCommandKind.ThrowBiomass, 5, w.X[0] + 5, w.Z[0]);
            DemoKit.Run(w, 40, DemoKit.Still());
            Assert.Greater(Piled(w), 0);
            World.ResetWorld(w, w.Opts);
            Assert.AreEqual(0, Piled(w));
            Assert.AreEqual(0, Carried(w));
            foreach (System.Reflection.FieldInfo f in typeof(BiomassDemoState).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                Assert.AreEqual(f.GetValue(fresh.Demo.Biomass), f.GetValue(w.Demo.Biomass), f.Name);
        }
    }
}
