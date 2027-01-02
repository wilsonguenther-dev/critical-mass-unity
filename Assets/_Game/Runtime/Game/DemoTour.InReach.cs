using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Input;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart in-reach: how a player sees that a blow would land, from above and then in third person: an enemy a step too far away, the prompt the
    /// first time he is within reach, how he comes within reach again, three of them at once, and eight seconds of a real fight. Without and with -inReach the names are the same.
    /// </summary>
    public sealed partial class DemoTour
    {
        static readonly (string Row, string Label, ClassId Cls)[] ReachFoes =
        {
            ("roster.enemy1", "+ WARRIOR", ClassId.Warrior), ("roster.enemy2", "+ MINER", ClassId.Miner), ("roster.enemy3", "+ HEALER", ClassId.Healer),
        };

        IEnumerator InReachStops()
        {
            foreach (bool third in new[] { false, true })
            {
                string name = third ? "in-reach-third" : "in-reach-above";
                yield return FreshMatch();
                if (!InSandbox()) { Miss(name, "no match to film it in"); yield break; }
                CameraView? was = GroundView.ViewOverride;
                try
                {
                    GroundView.ViewOverride = third ? CameraView.ThirdPerson : CameraView.TopDown;
                    yield return Until(() => GroundView.ActiveView == GroundView.ViewOverride, 3);
                    yield return ReachStop(name, third);
                }
                finally
                {
                    Mouse(false);
                    GroundView.ViewOverride = was;
                }
                if (DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            }
        }

        IEnumerator ReachStop(string name, bool third)
        {
            _lens = FindAnyObjectByType<CameraFollowTarget>();
            List<TourPlaces.Spot> rows = TourPlaces.Rows(World, 3, 2, HumanInputState.ScreenRightX, HumanInputState.ScreenRightZ);
            if (_lens == null || rows.Count == 0) { Miss(name, "no camera or no open floor"); yield break; }
            yield return LookClear(rows, 3, 2.5);
            TourPlaces.Spot at = _spot;
            _lens.CutHome();
            yield return Press("roster.others", "CLEAR");
            yield return Become(ClassId.Warrior);
            var foes = new int[ReachFoes.Length];
            for (int i = 0; i < foes.Length; i++)
            {
                yield return Press(ReachFoes[i].Row, ReachFoes[i].Label);
                int slot = foes[i] = DemoHooks.EnemySlot(World, ReachFoes[i].Cls);
                yield return Until(() => slot >= 0 && World.Actors[slot].Alive, 15);
                if (slot < 0 || !World.Actors[slot].Alive) { Miss(name, "no enemy came in"); yield break; }
            }
            yield return Up();
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            MoveHints.Forget();   // somebody who has not hit anybody yet
            StandAt(0, at.X, at.Z);
            double ux = HumanInputState.ScreenUpX, uz = HumanInputState.ScreenUpZ, rx = HumanInputState.ScreenRightX, rz = HumanInputState.ScreenRightZ;
            double reach = World.Config.Class(ClassId.Warrior).AttackRange + World.Config.Class(ClassId.Warrior).Radius;

            IEnumerator Place(double ahead, bool crowd, System.Func<bool> until, double seconds)
            {
                float end = Time.realtimeSinceStartup + (float)seconds;
                while (Time.realtimeSinceStartup < end && !until())
                {
                    StandAt(0, at.X, at.Z);
                    StandAt(foes[0], at.X + ux * ahead, at.Z + uz * ahead);
                    double near = crowd ? 1.5 : 30;   // the others wait at their own base
                    for (int i = 1; i < foes.Length; i++)
                    {
                        double side = i == 1 ? -1 : 1;
                        if (crowd) StandAt(foes[i], at.X + ux * 0.9 + rx * near * side, at.Z + uz * 0.9 + rz * near * side);
                        else StandAt(foes[i], World.Map.Shrine.X + 3 * side, World.Map.Shrine.Z + 3);
                    }
                    if (!third) MouseAt(at.X + ux * ahead, at.Z + uz * ahead);
                    yield return Frames(2);
                }
            }

            yield return Place(reach + 0.8, false, () => false, 1.0);
            yield return Shoot(name + "-too-far", () => InReach.Foe(World, 0) < 0, "a blow would land on him");
            yield return Place(reach * 0.75, false, () => MoveHints.Now == MoveHint.Hit, 25);   // the key for the view has its turn from second 12 to 18
            yield return Shoot(name + "-prompt", () => MoveHints.Now == MoveHint.Hit, "the prompt does not say that he is within reach");
            yield return Place(reach + 0.8, false, () => false, 0.5);
            yield return BeginClip(name + "-comes");
            yield return Place(reach * 0.75, false, () => InReach.Foe(World, 0) == foes[0], 4);
            yield return Place(reach * 0.75, false, () => false, 0.6);
            bool one = InReach.Foe(World, 0) >= 0;
            yield return Shoot(name + "-one", () => InReach.Foe(World, 0) == foes[0], "no blow would land on him");
            Scene(one, name + "-one: no enemy inside his reach");
            EndClip();
            yield return Place(reach * 0.75, true, () => false, 1.0);
            bool three = InReach.Foe(World, 0) >= 0;
            yield return Shoot(name + "-three", () => InReach.Foe(World, 0) >= 0, "no blow would land on any of the three");
            Scene(three, name + "-three: no enemy inside his reach");

            if (DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            yield return BeginClip(name + "-fight");
            float stop = Time.realtimeSinceStartup + 8f;
            bool down = false;
            while (Time.realtimeSinceStartup < stop && Me.Alive)
            {
                int foe = InReach.Foe(World, 0), near = -1;
                double best = double.PositiveInfinity;
                foreach (int f in foes)
                {
                    double dx = World.X[f] - World.X[0], dz = World.Z[f] - World.Z[0], d = dx * dx + dz * dz;
                    if (World.Actors[f].Alive && d < best) { best = d; near = f; }
                }
                if (!third && near >= 0) MouseAt(World.X[near], World.Z[near]);
                down = foe >= 0 && !down;
                Mouse(down);
                yield return Frames(3);
            }
            Mouse(false);
            EndClip();
        }
    }
}
