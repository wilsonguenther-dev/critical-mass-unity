using System;
using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart hits: what HitLooks2 changes, from cameras that do not move between a run without and a run with -hitLooks2. The
    /// names are the same, so tools/look/compare-films.py lays the two side by side.
    /// </summary>
    public sealed partial class DemoTour
    {
        /// <summary>How far the enemy stands from the player in the hit stops (share of the class's reach, and at least this, u).</summary>
        const double HitReach = 0.8, HitLeast = 1.1;

        IEnumerator HitStops()
        {
            yield return Press("roster.others", "CLEAR");
            yield return HitsOfEveryClass();
            if (DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            yield return Press("roster.enemies", "REMOVE ALL");
            yield return Up();
            yield return DigStop("dig-wooden-bridge", Cell.Bridge, (cx, cz) => !StoneBridge(cx, cz), null);
            yield return HillStop();
            yield return SlamFor(TeamId.Azure, "slam-ours");
            yield return FreshMatch();
            if (!InSandbox()) { Miss("slam-theirs", "no match to film it in"); yield break; }
            yield return SlamFor(TeamId.Crimson, "slam-theirs");
            if (_lens != null) _lens.CutHome();
        }

        IEnumerator HitsOfEveryClass()
        {
            double rx = HumanInputState.ScreenRightX, rz = HumanInputState.ScreenRightZ;
            List<TourPlaces.Spot> rows = TourPlaces.Rows(World, 2, 2, rx, rz);
            if (rows.Count == 0) { Miss("attack", "no open floor for two"); yield break; }
            yield return LookClear(rows, 2, 2.5);
            TourPlaces.Spot at = _spot;
            foreach (ClassId cls in ClassIds.All)
            {
                double far = Math.Max(HitLeast, World.Config.Class(cls).AttackRange * HitReach);
                yield return Attack(cls, foe =>
                {
                    StandAt(0, at.X - rx * far * 0.5, at.Z - rz * far * 0.5);
                    StandAt(foe, at.X + rx * far * 0.5, at.Z + rz * far * 0.5);
                });
            }
            _lens.CutHome();
        }

        /// <summary>The hill held by the player, then with one enemy on it.</summary>
        IEnumerator HillStop()
        {
            HillDef hill = World.Map.Hill;
            _lens = FindAnyObjectByType<CameraFollowTarget>();
            if (_lens == null) { Miss("hill-contested", "no match camera"); yield break; }
            double x = HumanInputState.ScreenRightX * 2.6, z = HumanInputState.ScreenRightZ * 2.6;
            _lens.SetOverride(hill.X, hill.Z);
            yield return Until(() => { StandAt(0, hill.X - x, hill.Z - z); return World.Match.HillState == HillState.Azure; }, 12);
            yield return Until(() => false, 0.5);
            yield return Shoot("hill-held", () => World.Match.HillState == HillState.Azure, "the hill is " + World.Match.HillState);
            yield return Press("roster.enemy1", "+ WARRIOR");
            int foe = DemoHooks.EnemySlot(World, ClassId.Warrior);
            yield return Until(() => foe >= 0 && World.Actors[foe].Alive, 15);
            if (foe < 0) { Miss("hill-contested", "no enemy came in"); yield break; }
            yield return BeginClip("hill-contested");
            yield return Until(() => { StandAt(0, hill.X - x, hill.Z - z); StandAt(foe, hill.X + x, hill.Z + z); return World.Match.HillState == HillState.Contested; }, 6);
            yield return Shoot("hill-contested-still", () => World.Match.HillState == HillState.Contested, "the hill is " + World.Match.HillState);
            yield return Until(() => false, 1.5);
            EndClip();
            yield return Press("roster.enemies", "REMOVE ALL");
            _lens.CutHome();
        }

        /// <summary>His slam on ground and on a bridge, the player standing outside it. For the other side it is the player's team he hits.</summary>
        IEnumerator SlamFor(TeamId side, string name)
        {
            yield return ReadyEgg(side);
            if (DemoHooks.CorruptionOpen(World)) yield return Press("kaiju.hatch", "HATCH NOW");
            yield return Until(() => World.Match.Hatched, 5);
            var actors = FindAnyObjectByType<ActorViews>();
            KaijuState want = side == TeamId.Azure ? KaijuState.Azure : KaijuState.Crimson;
            if (actors == null || World.Kaiju.State != want) { Miss(name, $"he did not hatch for {side}: {World.Kaiju.State}"); yield break; }
            yield return Until(() => false, 2);
            yield return Until(() => actors.KaijuAnimator.Awake >= 1, 30);
            HatchShot.End();
            bool mine = side == Me.Team;
            if (mine) yield return Press("roster.enemies", "ADD ALL"); else yield return Press("roster.others", "BRING BACK");
            foreach (TourPlaces.SlamGround where in new[] { TourPlaces.SlamGround.Ground, TourPlaces.SlamGround.Bridge })
            {
                string stop = name + "-" + where.ToString().ToLowerInvariant();
                List<TourPlaces.Spot> places = TourPlaces.Slams(World, where);
                if (places.Count == 0) { Miss(stop, "no such place on the map"); continue; }
                yield return LookClear(places, World.Config.Kaiju.Radius, World.Config.Render.KaijuHeight);
                yield return Slam(stop, 1, side, true);
            }
            if (mine) yield return Press("roster.enemies", "REMOVE ALL");
        }
    }
}
