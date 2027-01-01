using System.Collections;
using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Demo.Rows;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.Input;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Affordance;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart clear-screen: one picture for each thing that was in a player's way on the match screen. In order: the bots
    /// stand still with the demo controls closed and then open; the young kaiju, unmarked for a player and with its name for
    /// a presenter; a small and a big load; the last hit on a
    /// pillar; an enemy in reach and then gone, with no frame left behind; both teams on the hill (with -contestedHill the ring says so);
    /// the kaiju's box after the hatch; and the player inside his own kaiju.
    /// </summary>
    public sealed partial class DemoTour
    {
        IEnumerator ClearScreenStops()
        {
            _lens = FindAnyObjectByType<CameraFollowTarget>();
            if (_lens == null) { Miss("clear-screen", "no match camera"); yield break; }
            double rx = HumanInputState.ScreenRightX, rz = HumanInputState.ScreenRightZ;
            yield return Up();

            var keys = FindAnyObjectByType<RosterKeys>();
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            yield return Seconds(0.5f);
            yield return Shoot("clear-frozen-player", () => DemoHooks.BotsFrozen(World) && !DemoPanel.IsOpen && keys != null && !keys.BadgeVisible, "a player reads of frozen bots");
            yield return Tap(Key.F1);
            yield return Seconds(0.5f);
            yield return Shoot("clear-frozen-presenter", () => DemoPanel.IsOpen && keys != null && keys.BadgeVisible, "the presenter does not read of frozen bots");
            yield return Tap(Key.F1);
            yield return Tap(Key.F2);

            if (JuvenileView.Shown)
            {
                List<PointXZ> beside = TourRoute.Around(World, JuvenileView.DrawnX, JuvenileView.DrawnZ, 2, 4);
                if (beside.Count > 0) StandAt(0, beside[0].X, beside[0].Z);
                _lens.CutHome();
                yield return Until(() => false, 0.6);
                var young = FindAnyObjectByType<JuvenileHud>();
                yield return Shoot("clear-young-player", () => JuvenileView.Shown && young != null && !young.Marked, "the young kaiju is marked like a goal");
                yield return Tap(Key.F1);
                yield return Seconds(0.5f);
                yield return Shoot("clear-young-presenter", () => young != null && young.Marked, "the presenter does not see where it is");
                yield return Tap(Key.F1);
            }
            else Miss("clear-young-player", "there is no young kaiju in this match");

            foreach (int load in new[] { 4, 40 })
            {
                yield return Become(ClassId.Farmer);
                DemoHooks.Queue(World, new DemoCommand(DemoCommandKind.SetBiomass, load, ClassId.Farmer, 0));
                yield return Until(() => DemoHooks.CarryLoad(World, 0) == load, 2);
                yield return Until(() => false, 0.3);
                yield return Shoot("clear-load-" + load, () => DemoHooks.CarryLoad(World, 0) == load, "he carries " + DemoHooks.CarryLoad(World, 0));
            }
            DemoHooks.Queue(World, new DemoCommand(DemoCommandKind.SetBiomass, 0, ClassId.Farmer, 0));
            yield return ClearPillar();
            yield return ClearFrame(rx, rz);
            yield return ClearHill(rx, rz);
            yield return ClearKaiju();
        }

        /// <summary>A pillar hit until one hit is left.</summary>
        IEnumerator ClearPillar()
        {
            int k = TourRoute.Pillar(World, 0);
            List<PointXZ> by = k < 0 ? null : TourRoute.PillarStand(World, k, Topple.Block);
            var marks = FindAnyObjectByType<TerrainAffordanceView>();
            if (by == null || by.Count == 0 || marks == null) { Miss("clear-one-more-hit", "no pillar to hit"); yield break; }
            yield return Become(ClassId.Warrior);
            StandAt(0, by[0].X, by[0].Z);
            _lens.CutHome();
            DecorationDef d = World.Map.Decorations[k];
            string last = TerrainAffordanceView.BarWords(1, -1, true);
            for (int i = 0; i < 12 && marks.BarLabel != last && World.Topple.Fallen[k] == Topple.Standing; i++)
            {
                MouseAt(d.Cx + 0.5, d.Cz + 0.5);
                yield return Frames(2);
                Mouse(true);
                yield return Frames(3);
                Mouse(false);
                yield return Until(() => marks.BarLabel == last, 1.0);
            }
            yield return Shoot("clear-one-more-hit", () => marks.BarLabel == last, "the words by the bar are: " + marks.BarLabel);
        }

        /// <summary>An enemy in reach has his frame; gone, nobody has it.</summary>
        IEnumerator ClearFrame(double rx, double rz)
        {
            List<TourPlaces.Spot> rows = TourPlaces.Rows(World, 3, 2, rx, rz);
            if (rows.Count == 0) { Miss("clear-no-frame", "no open floor"); yield break; }
            yield return LookClear(rows, 3, 2.5);
            TourPlaces.Spot at = _spot;
            _lens.CutHome();
            yield return Press("roster.others", "CLEAR");
            yield return Press("roster.enemy1", "+ WARRIOR");
            int foe = DemoHooks.EnemySlot(World, ClassId.Warrior);
            yield return Until(() => foe >= 0 && World.Actors[foe].Alive, 15);
            GameHud hud = FindAnyObjectByType<GameHud>();
            if (foe < 0 || hud == null || hud.PlayerHud == null) { Miss("clear-no-frame", "no enemy came in"); yield break; }
            bool Framed() => hud.PlayerHud.Marker.LockBracket.gameObject.activeSelf || hud.PlayerHud.Marker.HittableBracket.gameObject.activeSelf;
            StandAt(0, at.X - rx, at.Z - rz);
            StandAt(foe, at.X + rx, at.Z + rz);
            for (int i = 0; i < 10 && !Framed(); i++) { MouseAt(at.X + rx, at.Z + rz); yield return Frames(3); }
            yield return Shoot("clear-frame", Framed, "the enemy in reach has no frame");
            StandAt(foe, World.Map.Shrine.X + 3 * rx, World.Map.Shrine.Z + 3 * rz);
            for (int i = 0; i < 6; i++) { MouseAt(at.X - 3 * rx, at.Z - 3 * rz); yield return Frames(3); }
            yield return Shoot("clear-no-frame", () => !Framed(), "a frame stands round nobody");
        }

        IEnumerator ClearHill(double rx, double rz)
        {
            HillDef hill = World.Map.Hill;
            int foe = DemoHooks.EnemySlot(World, ClassId.Warrior);
            if (foe < 0 || !World.Actors[foe].Alive) { Miss("clear-contested", "no enemy to stand on the hill"); yield break; }
            _lens.SetOverride(hill.X, hill.Z);
            yield return Until(() =>
            {
                StandAt(0, hill.X - 2.6 * rx, hill.Z - 2.6 * rz);
                StandAt(foe, hill.X + 2.6 * rx, hill.Z + 2.6 * rz);
                return World.Match.HillState == HillState.Contested;
            }, 6);
            yield return Until(() => false, 0.2);
            yield return Shoot("clear-contested", () => World.Match.HillState == HillState.Contested, "the hill is " + World.Match.HillState);
            yield return Press("roster.enemies", "REMOVE ALL");
            _lens.CutHome();
        }

        IEnumerator ClearKaiju()
        {
            yield return ReadyEgg(Me.Team);
            yield return Press("kaiju.hatch", "HATCH NOW");
            yield return Until(() => World.Match.Hatched, 5);
            var actors = FindAnyObjectByType<ActorViews>();
            if (actors == null || !World.Match.Hatched) { Miss("clear-own-kaiju", "the egg did not hatch"); yield break; }
            yield return Until(() => false, 2);
            yield return Until(() => actors.KaijuAnimator.Awake >= 1, 30);
            HatchShot.End();
            yield return Up();
            yield return Until(() => false, 1);
            yield return Shoot("clear-kaiju-box", () => World.Match.Hatched && World.Kaiju.KoIn <= 0, "no kaiju stands");

            var through = FindAnyObjectByType<SeeThrough>();
            if (through == null) { Miss("clear-own-kaiju", "the camera has no see-through"); yield break; }
            yield return BeginClip("clear-own-kaiju-clip");
            bool seen = false;
            for (int i = 0; i < 16 && !seen; i++)   // round him, until he stands between the camera and the player
            {
                double a = i * System.Math.PI / 4, reach = 1.9 + 0.3 * (i / 8);
                StandAt(0, World.Kaiju.X + reach * System.Math.Cos(a), World.Kaiju.Z + reach * System.Math.Sin(a));
                yield return Until(() => through.InOwnKaiju >= 1 && through.Fade >= 1, 0.5);
                seen = through.Covered && through.InOwnKaiju >= 1;
            }
            yield return Shoot("clear-own-kaiju", () => through.Covered && through.InOwnKaiju >= 0.99f, "his own kaiju did not cover him");
            EndClip();
        }
    }
}
