using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart class-fun: each class's own moment (ClassFun), from the match camera, the same with and without -classFun:
    /// the Warrior who turns the hill alone and leaves it again; a bomb on two and on three; a friend healed when nearly gone; a small
    /// and a big load into the egg; a Builder's blows by his wall and away from it. The film sets the places; the keys and the mouse do
    /// the rest, and everybody else stands still.
    /// </summary>
    public sealed partial class DemoTour
    {
        IEnumerator ClassFunStops()
        {
            _lens = FindAnyObjectByType<CameraFollowTarget>();
            if (_lens == null) { Miss("class-fun", "no match camera"); yield break; }
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            var friends = new List<int>();
            var foes = new List<int>();
            for (int id = 1; id < World.ActorCount; id++)
            {
                if (!World.Actors[id].Alive || DemoHooks.Benched(World, id) || DemoHooks.IsSpare(World, id)) continue;
                (World.Actors[id].Team == Me.Team ? friends : foes).Add(id);
            }
            if (friends.Count < 1 || foes.Count < 3) { Miss("class-fun", $"{friends.Count} friends and {foes.Count} enemies are in this match"); yield break; }
            double rx = HumanInputState.ScreenRightX, rz = HumanInputState.ScreenRightZ;
            List<TourPlaces.Spot> rows = TourPlaces.Rows(World, 5, 2, rx, rz);
            if (rows.Count == 0) { Miss("class-fun", "no open floor for five"); yield break; }

            yield return ClassWarrior(foes[0], rx, rz);
            // a bomb leaves a hole: each has its own ground, and the last place is for those who need it whole
            foreach (int n in new[] { 3, 2 })
            {
                yield return LookClear(rows, 5, 2.5);
                TourPlaces.Spot here = _spot;
                _lens.CutHome();
                yield return ClassBlast(foes, n, here, rx, rz);
                rows.RemoveAll(s => (s.X - here.X) * (s.X - here.X) + (s.Z - here.Z) * (s.Z - here.Z) < 49);
                if (rows.Count == 0) { Miss("class-fun", "no more open floor for five"); yield break; }
            }
            yield return LookClear(rows, 5, 2.5);
            TourPlaces.Spot at = _spot;
            _lens.CutHome();
            yield return ClassHealer(friends[0], at, rx, rz);
            yield return ClassFarmer(3);
            yield return ClassFarmer(20);
            yield return ClassBuilder(foes[0], at, rx, rz);
            if (DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
        }

        static void Whole(int id)
        {
            World.Actors[id].Hp = World.Actors[id].MaxHp;
            World.Actors[id].SpawnProtect = 0;
        }

        IEnumerator ClassWarrior(int foe, double rx, double rz)
        {
            HillDef hill = World.Map.Hill;
            yield return Become(ClassId.Warrior);
            yield return Up();
            for (int id = 1; id < World.ActorCount; id++)
            {
                double dx = World.X[id] - hill.X, dz = World.Z[id] - hill.Z;
                if (id != foe && World.Actors[id].Alive && dx * dx + dz * dz < 100) StandAt(id, World.Map.Shrine.X + 3 * rx, World.Map.Shrine.Z + 3 * rz);
            }
            // the others stand still and the clock with them, so a hill that opens some seconds after the start would never open
            World.Config.Depth.Demo.HillOpensAfter = 0;
            HillState theirs = Me.Team == TeamId.Azure ? HillState.Crimson : HillState.Azure, ours = Me.Team == TeamId.Azure ? HillState.Azure : HillState.Crimson;
            StandAt(foe, hill.X + 2.5 * rx, hill.Z + 2.5 * rz);
            List<PointXZ> outside = TourRoute.Around(World, hill.X, hill.Z, hill.R + 0.8, hill.R + 2.2);
            if (outside.Count == 0) { Miss("class-warrior", "no ground beside the hill"); yield break; }
            StandAt(0, outside[0].X, outside[0].Z);
            yield return Until(() => World.Match.HillState == theirs, 6);
            yield return Until(() => false, 1);
            yield return BeginClip("class-warrior");
            yield return Until(() => false, 0.6);
            yield return Go(TourRoute.Around(World, hill.X, hill.Z, 0, hill.R * 0.55), 8);
            yield return Until(() => World.Match.HillState == ours, 2);
            yield return Shoot("class-warrior-two-bodies", () => World.Match.HillState == ours, "the hill is " + World.Match.HillState);
            yield return Until(() => false, 1.5);
            yield return Go(outside, 8);
            yield return Shoot("class-warrior-gone", () => World.Match.HillState == theirs, "the hill is " + World.Match.HillState);
            yield return Until(() => false, 1);
            EndClip();
        }

        IEnumerator ClassBlast(List<int> foes, int n, TourPlaces.Spot at, double rx, double rz)
        {
            string name = "class-blast-" + n;
            yield return Become(ClassId.Demolitions);
            yield return Up();
            Whole(0);
            StandAt(0, at.X - 2.5 * rx, at.Z - 2.5 * rz);
            double bx = at.X + 2 * rx, bz = at.Z + 2 * rz;
            for (int k = 0; k < 3; k++)
            {
                double along = k < n ? (k - (n - 1) * 0.5) * 1.1 : 30;
                if (k < n) { StandAt(foes[k], bx + along * rx, bz + along * rz); Whole(foes[k]); }
                else StandAt(foes[k], World.Map.Shrine.X + 3 * rx, World.Map.Shrine.Z + 3 * rz);
            }
            yield return Until(() => Demolitions.TntWaitTicks(World, 0) == 0, 20);
            yield return BeginClip(name);
            for (int i = 0; i < 6; i++) { MouseAt(bx, bz); yield return Frames(3); }
            int had = World.EventHead;
            yield return Tap(Key.F);
            int hurt = 0;
            yield return Until(() =>
            {
                for (; had < World.EventHead; had++)
                {
                    SimEvent e = World.Events[had % World.EventCapacity];
                    if (e.Type == SimEventType.Explosion && e.A == 0) hurt = (int)e.Value;
                }
                return hurt > 0;
            }, 6);
            yield return Until(() => false, 0.1);
            yield return Shoot(name + "-still", () => hurt == n, $"the blast hurt {hurt}");
            yield return Until(() => false, 2.5);
            EndClip();
        }

        IEnumerator ClassHealer(int friend, TourPlaces.Spot at, double rx, double rz)
        {
            yield return Become(ClassId.Healer);
            yield return Up();
            StandAt(0, at.X - 2 * rx, at.Z - 2 * rz);
            StandAt(friend, at.X + rx, at.Z + rz);
            Actor f = World.Actors[friend];
            f.Hp = f.MaxHp * 0.2;
            MouseAt(at.X + rx, at.Z + rz);
            yield return BeginClip("class-healer");
            // as after a blow: for two seconds he takes less healing
            World.Depth.Feel.WoundedUntil[friend] = World.Tick + CombatFeel.Ticks(World, CombatFeel.Cfg(World).WoundedSeconds);
            yield return Until(() => false, 0.8);
            yield return Shoot("class-healer-less-healing", () => CombatFeel.Wounded(World, friend), "the time of less healing was over");
            yield return Until(() => !CombatFeel.Wounded(World, friend), 3);
            yield return Until(() => false, 0.6);
            double was = f.Hp;
            MouseAt(at.X + rx, at.Z + rz);
            Mouse(true);
            yield return Until(() => f.Hp > was, 2);
            Mouse(false);
            yield return Until(() => false, 0.2);
            yield return Shoot("class-healer-saved", () => f.Hp > was, $"he has {F(f.Hp)} of {F(f.MaxHp)}");
            yield return Until(() => false, 1.5);
            EndClip();
            f.Hp = f.MaxHp;
        }

        IEnumerator ClassFarmer(int load)
        {
            string name = "class-farmer-" + load;
            yield return Become(ClassId.Farmer);
            yield return Up();
            if (World.Match.Hatched) { Miss(name, "the egg had hatched"); yield break; }
            List<PointXZ> near = NearShrine();
            if (near.Count == 0) { Miss(name, "no ground by the egg"); yield break; }
            StandAt(0, near[0].X, near[0].Z);
            DemoHooks.Queue(World, new DemoCommand(DemoCommandKind.SetBiomass, load, ClassId.Farmer, 0));
            yield return Until(() => DemoHooks.CarryLoad(World, 0) == load, 2);
            yield return BeginClip(name);
            MouseAt(World.Map.Shrine.X, World.Map.Shrine.Z);
            yield return Until(() => false, 0.5);
            int had = Mine(SimEventType.DeliverBiomass);
            Hold(Key.E, true);
            yield return Until(() => Mine(SimEventType.DeliverBiomass) > had, 8);
            Hold(Key.E, false);
            yield return Until(() => false, 0.45);
            yield return Shoot(name + "-stream", () => Mine(SimEventType.DeliverBiomass) > had, "holding E at the egg fed nothing");
            yield return Until(() => false, 0.45);
            yield return Shoot(name + "-pulse", () => Mine(SimEventType.DeliverBiomass) > had, "holding E at the egg fed nothing");
            yield return Until(() => false, 1.2);
            EndClip();
        }

        IEnumerator ClassBuilder(int foe, TourPlaces.Spot at, double rx, double rz)
        {
            yield return Become(ClassId.Builder);
            yield return Up();
            // his wall may be refused (too close to the egg, the hill, a pad): then the next place
            var places = new List<TourPlaces.Spot> { at };
            places.AddRange(TourPlaces.Rows(World, 5, 2, rx, rz));
            int code = BuilderWalls.RefusedGround;
            foreach (TourPlaces.Spot p in places)
            {
                at = p;
                StandAt(0, at.X - 2 * rx, at.Z - 2 * rz);
                yield return Until(() => false, 0.7);
                code = BuilderWalls.Build(World, 0, at.X - 4 * rx, at.Z - 4 * rz);
                if (code >= 0) break;
            }
            if (code < 0) { Miss("class-builder", "no place takes his wall: " + code); yield break; }
            _lens.CutHome();
            yield return Until(() => false, 1);
            yield return BeginClip("class-builder");
            foreach (bool home in new[] { true, false })
            {
                double by = home ? -2 : 3;
                StandAt(0, at.X + by * rx, at.Z + by * rz);
                StandAt(foe, at.X + (by + 1.3) * rx, at.Z + (by + 1.3) * rz);
                Whole(foe);
                MouseAt(World.X[foe], World.Z[foe]);
                yield return Until(() => false, 0.6);
                double hp = World.Actors[foe].Hp;
                MouseAt(World.X[foe], World.Z[foe]);
                Mouse(true);
                yield return Until(() => World.Actors[foe].Hp < hp, 2);
                Mouse(false);
                yield return Until(() => false, 0.15);
                yield return Shoot("class-builder-" + (home ? "home" : "away"), () => World.Actors[foe].Hp < hp && CombatFeel.NearHome(World, 0) == home,
                    $"wall {code}, by his wall {CombatFeel.NearHome(World, 0)}, he struck for {F(hp - World.Actors[foe].Hp)}");
                yield return Until(() => false, 0.8);
            }
            EndClip();
        }
    }
}
