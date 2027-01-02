using System;
using System.Collections.Generic;
using CriticalMass.Runtime.Game;
using CriticalMass.Sim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>-tourPart: the demo's map has a place for every camera stop, and the rules do there what the film waits for.</summary>
    public sealed class TourPlacesTests
    {
        const double Up = 0.70710678118654757;   // the match camera's way up the screen: (-Up, +Up); to the right: (-Up, -Up)

        static World Sandbox(ClassId cls, bool alone = true)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Seed = 5, TeamSize = DemoRules.TeamSize(cfg), HumanTeam = TeamId.Azure, HumanClass = cls, Config = cfg });
            Run(w, 1);
            if (alone) DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.ClearOtherBots));
            Run(w, 0.5);
            return w;
        }

        static void Run(World w, double seconds) { for (int i = 0; i < seconds * w.Config.SimHz; i++) SimStep.Step(w); }

        static void Put(World w, int id, double x, double z)
        {
            w.X[id] = w.PrevX[id] = x;
            w.Z[id] = w.PrevZ[id] = z;
            w.Vx[id] = w.Vz[id] = 0;
        }

        /// <summary>How far toward the camera he stands from what is filmed: above half a unit he would cover it.</summary>
        static double Before(in TourPlaces.Spot s) => (s.StandX - s.X) * Up - (s.StandZ - s.Z) * Up;

        /// <summary>-tourPart cracked-stone: one wall for each view, and two blows from where he is put break it.</summary>
        [Test]
        public void TheWallsOfTheHillAndTheShrineBreakInTwoBlowsFromWhereHeStands([Values(false, true)] bool shrine)
        {
            World w = Sandbox(ClassId.Miner);
            List<TourPlaces.Spot> walls = TourPlaces.MapWalls(w, shrine, -Up, Up);
            Assert.GreaterOrEqual(walls.Count, 2, "one from above, one in third person");
            for (int k = 0; k < 2; k++)
            {
                TourPlaces.Spot s = TourPlaces.MapWalls(w, shrine, -Up, Up)[0];
                Put(w, 0, s.StandX, s.StandZ);
                foreach (byte then in new[] { Cell.BreakableCracked, Cell.BreakableDestroyed })
                {
                    Abilities.MinerWallBreak(w, 0, s.StandX, s.StandZ, (s.X - s.StandX) / 1.15, (s.Z - s.StandZ) / 1.15);
                    Assert.AreEqual(then, MapGrid.CellAt(w.Map, s.Cx, s.Cz), $"({s.X}, {s.Z})");
                }
            }
        }

        [Test]
        public void ABridgeAndTheGroundAreDugAndPutBackAtEveryPlace([Values(Cell.Bridge, Cell.Floor)] byte type)
        {
            World w = Sandbox(ClassId.Miner);
            List<TourPlaces.Spot> places = TourPlaces.Digs(w, 0, type, -Up, Up);
            Assert.GreaterOrEqual(places.Count, 4);
            foreach (TourPlaces.Spot s in places)
            {
                string at = $"({s.X}, {s.Z})";
                Assert.LessOrEqual(Before(s), 0.5, at);
                Put(w, 0, s.StandX, s.StandZ);
                Run(w, 1);
                Assert.AreEqual(s.StandX, w.X[0], 0.3, at + ": he stays where he is put");
                var dug = new List<(int X, int Z)>();
                int cx = s.Cx, cz = s.Cz, most = Math.Min(3, Terraform.CarryMax(w.Config));
                for (bool more = true; more && dug.Count < most;)
                {
                    int i = cz * w.Map.Width + cx;
                    (byte, sbyte) was = (w.Map.Cells[i], w.Map.Lift[i]);
                    Assert.AreEqual(Terraform.Dug, Terraform.Dig(w, 0, cx + 0.5, cz + 0.5), $"{at}, square {dug.Count + 1}");
                    Assert.AreNotEqual(was, (w.Map.Cells[i], w.Map.Lift[i]), at + ": the film sees that it changed");
                    dug.Add((cx, cz));
                    Run(w, 3);
                    more = TourRoute.NextSquare(w, 0, dug, out cx, out cz, type);
                }
                for (int k = dug.Count - 1; k >= 0; k--)
                {
                    Assert.AreEqual(Terraform.Placed, Terraform.Place(w, 0, dug[k].X + 0.5, dug[k].Z + 0.5), $"{at}, square {k + 1} back");
                    Assert.IsTrue(MapGrid.IsWalkable(w.Map, dug[k].X, dug[k].Z), at);
                    Run(w, 3);
                }
            }
        }

        [Test]
        public void TheChargeLeavesACraterWhereTheFilmLooks()
        {
            World w = Sandbox(ClassId.Demolitions);
            List<TourPlaces.Spot> places = TourPlaces.Craters(w, -Up, Up);
            Assert.GreaterOrEqual(places.Count, 3);
            foreach (TourPlaces.Spot s in places.GetRange(0, 3))
            {
                Assert.LessOrEqual(Before(s), 0.5);
                Put(w, 0, s.StandX, s.StandZ);
                Run(w, 10);
                int had = w.Demolitions.Stats.CellsCarved;
                Demolitions.ThrowTnt(w, 0, s.X, s.Z);
                Run(w, 4);
                Assert.GreaterOrEqual(w.Demolitions.Stats.CellsCarved - had, 4, $"({s.X}, {s.Z})");
                Assert.AreEqual(Cell.Void, w.Map.Cells[s.Cz * w.Map.Width + s.Cx]);
            }
        }

        [Test]
        public void SixFightersStandInARowFromLeftToRight()
        {
            World w = Sandbox(ClassId.Miner);
            List<TourPlaces.Spot> rows = TourPlaces.Rows(w, 6, 2, -Up, -Up);
            Assert.GreaterOrEqual(rows.Count, 3);
            foreach (TourPlaces.Spot s in rows)
                for (int k = 0; k < 6; k++)
                {
                    PointXZ p = TourPlaces.InRow(s.X, s.Z, k, 6, 2, -Up, -Up);
                    Assert.IsTrue(MapGrid.IsWalkable(w.Map, (int)Math.Floor(p.X), (int)Math.Floor(p.Z)));
                }
            PointXZ first = TourPlaces.InRow(0, 0, 0, 6, 2, 1, 0), last = TourPlaces.InRow(0, 0, 5, 6, 2, 1, 0);
            Assert.AreEqual(-5, first.X, 1e-9);
            Assert.AreEqual(5, last.X, 1e-9);
        }

        /// <summary>Set down among three of the other side, he winds up and strikes at each of the first places on ground, bridge and edge.</summary>
        [Test]
        public void TheKaijuSlamsWhereTheFilmPutsHim([Values] TourPlaces.SlamGround where)
        {
            World w = Sandbox(ClassId.Warrior);
            DemoTour.Feed(w, TeamId.Azure);
            Run(w, 0.2);
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.HatchNow));
            Run(w, 17);
            Assert.AreEqual(KaijuState.Azure, w.Kaiju.State);
            DemoHooks.Queue(w, new DemoCommand(DemoCommandKind.SpawnAllEnemies));
            Run(w, 3);
            List<TourPlaces.Spot> places = TourPlaces.Slams(w, where);
            Assert.GreaterOrEqual(places.Count, 3);
            foreach (TourPlaces.Spot s in places.GetRange(0, 3))
            {
                List<PointXZ> round = TourPlaces.Round(w, s.X, s.Z, 3);
                Assert.AreEqual(3, round.Count);
                int put = 0;
                for (int wait = 0; wait < 30 && put < 3; wait++)
                {
                    put = 0;
                    for (int id = 1; id < w.ActorCount && put < 3; id++)
                    {
                        if (!w.Actors[id].Alive || w.Actors[id].Team == TeamId.Azure || DemoHooks.Benched(w, id)) continue;
                        Put(w, id, round[put].X, round[put].Z);
                        w.Actors[id].Hp = w.Actors[id].MaxHp;
                        w.Actors[id].SpawnProtect = 0;
                        put++;
                    }
                    if (put < 3) Run(w, 1);
                }
                Assert.AreEqual(3, put, "three enemies stand");
                DemoTour.SetBack(w, s.X, s.Z);
                w.Kaiju.KoIn = w.Kaiju.TelegraphIn = w.Kaiju.SlamCd = 0;
                w.Kaiju.MeleeWindupIn = 0;
                Run(w, 0.2);
                Assert.Greater(w.Kaiju.TelegraphIn, 0, $"no wind-up at ({s.X}, {s.Z})");
                Assert.AreEqual(s.X, w.Kaiju.TelegraphX, 1.0);
                Run(w, 2);
                Assert.Greater(w.Kaiju.SlamCd, 0, $"no strike at ({s.X}, {s.Z})");
            }
        }

        [Test]
        public void ThereIsRoomForSixteenASideOnTheHill()
        {
            World w = Sandbox(ClassId.Warrior);
            foreach (int side in new[] { -1, 1 })
            {
                List<PointXZ> places = TourPlaces.Crowd(w, side, 16);
                Assert.AreEqual(16, places.Count);
                CollectionAssert.AllItemsAreUnique(places);
            }
        }

        [Test]
        public void WhatStandsBeforeTheLensIsNeverChosen()
        {
            var both = new List<PointXZ> { new PointXZ(Up, -Up), new PointXZ(-Up, -Up), new PointXZ(-Up, Up) };   // before it, to its right, behind it
            Assert.IsTrue(TourPlaces.Aside(both, 0, 0, -Up, Up, out PointXZ best));
            Assert.AreEqual(-Up, best.Z, 1e-9);
            Assert.AreEqual(-Up, best.X, 1e-9);
            Assert.IsFalse(TourPlaces.Aside(both.GetRange(0, 1), 0, 0, -Up, Up, out _));
        }
    }
}
