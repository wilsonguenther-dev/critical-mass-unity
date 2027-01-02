using System;
using System.Collections;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart his-hill-rule: what the screen says while a side's own kaiju stands on the hill that side holds (KaijuHillRule). First the player's own: the line at
    /// the hatch, then he stands on the hill beside it and gets nothing, then it walks off and the points come. Then Crimson's, looked at from outside its reach. Each from
    /// above and in third person. Everybody is frozen and the film holds the kaiju where it is; the score, the words and the colours are the match's own.
    /// With -kaijuHillScores the names are the same.
    /// </summary>
    public sealed partial class DemoTour
    {
        IEnumerator HisHillRuleStops()
        {
            bool first = true;
            foreach (TeamId side in new[] { TeamId.Azure, TeamId.Crimson })
            {
                string name = side == TeamId.Azure ? "his-hill-own" : "his-hill-enemy";
                if (!first) yield return FreshMatch();
                first = false;
                if (!InSandbox()) { Miss(name, "no match to film it in"); yield break; }
                CameraView? was = GroundView.ViewOverride;
                try
                {
                    GroundView.ViewOverride = CameraView.TopDown;
                    yield return HisHill(name, side);
                }
                finally { LetLookGo(was); }
                if (InSandbox() && DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            }
        }

        IEnumerator HisHill(string name, TeamId side)
        {
            HillDef hill = World.Map.Hill;
            bool own = side == Me.Team;
            yield return ReadyEgg(side);
            int foe = -1;
            if (!own)
            {
                yield return Press("roster.enemy1", "+ WARRIOR");
                foe = DemoHooks.EnemySlot(World, ClassId.Warrior);
                yield return Until(() => foe >= 0 && World.Actors[foe].Alive, 15);
                if (foe < 0 || !World.Actors[foe].Alive) { Miss(name, "nobody of the other side is there"); yield break; }
            }
            if (!DemoHooks.BotsFrozen(World)) yield return Tap(Key.F2);
            double px = hill.X + 3.4, pz = hill.Z + 2.4;
            if (!own && !Lookout(hill, out px, out pz)) { Miss(name, "no open floor to look from"); yield break; }
            if (DemoHooks.CorruptionOpen(World)) yield return Press("kaiju.hatch", "HATCH NOW");
            yield return Until(() => World.Match.Hatched, 5);
            Kaiju k = World.Kaiju;
            KaijuState want = side == TeamId.Azure ? KaijuState.Azure : KaijuState.Crimson;
            bool on = true;
            bool Held()
            {
                StandAt(0, px, pz);
                Whole(0);
                if (foe >= 0) { StandAt(foe, hill.X + 3.4, hill.Z + 2.4); Whole(foe); }
                k.X = k.PrevX = hill.X - (on ? 1 : 13);
                k.Z = k.PrevZ = hill.Z - (on ? 1 : 0);
                return false;
            }
            IEnumerator Hold(double seconds) => Until(Held, seconds);
            bool Blocks() { Held(); return k.State == want && k.KoIn <= 0 && (!KaijuHillRule.On || Comeback.KaijuBlocking(World) == (int)side); }
            string Why() => "it is " + k.State + ", the line says: " + GoalNow;

            yield return BeginClip(name);
            if (own)
            {
                yield return Hold(1.5);
                yield return Shoot(name + "-hatch-line", () => DemoGuide.Step != GuideStep.Hatch || GoalNow == DemoGuide.Chose(k.State, Me.Team), Why());
            }
            yield return Until(() => Held() || DemoGuide.Step != GuideStep.Hatch, 12);
            yield return Hold(4);
            int had = Score(side);
            yield return Hold(3);
            bool rule = KaijuHillRule.On, blocks = Blocks(), holds = World.Match.HillState == (side == TeamId.Azure ? HillState.Azure : HillState.Crimson);
            int came = Score(side) - had;
            HillSays.Read(World, out HillState _, out int says);
            Scene(blocks && holds && (!rule || came == 0) && (!rule || says == (int)side),
                $"{name}: {Why()}, the hill is {World.Match.HillState}, {came} points came, the screen says {says} stops it, rule {(rule ? "on" : "off")}");
            yield return Shoot(name + "-above", Blocks, Why());
            yield return Shoot(name + "-no-points", () => !KaijuHillRule.On || Score(side) == had, $"{Score(side) - had} points came");
            GroundView.ViewOverride = CameraView.ThirdPerson;
            GroundView.AimAt = new Vector2((float)k.X, (float)k.Z);
            yield return Hold(3);
            yield return Shoot(name + "-third", Blocks, Why());
            on = false;
            had = Score(side);
            yield return Hold(3);
            yield return Shoot(name + "-left-third", () => Score(side) > had, "no point came after it left");
            LetLookGo(CameraView.TopDown);
            yield return Hold(3);
            yield return Shoot(name + "-left-above", () => Score(side) > had, "no point came after it left");
            EndClip();
        }

        static int Score(TeamId t) => (int)Math.Floor(World.Match.HillSeconds[t]);

        /// <summary>Open floor just outside the reach of the kaiju's own goal line (HudState.NearLetsGo), with the hill in view.</summary>
        static bool Lookout(HillDef hill, out double x, out double z)
        {
            for (double r = HudState.NearLetsGo + 2; r < HudState.NearLetsGo + 9; r += 1)
                for (int a = 0; a < 24; a++)
                {
                    x = hill.X + r * Math.Cos(a * Math.PI / 12);
                    z = hill.Z + r * Math.Sin(a * Math.PI / 12);
                    if (TourPlaces.All(World, x, z, 1.5, c => c == Cell.Floor) && SegmentClear.Clear(World.Map, x, z, hill.X, hill.Z)) return true;
                }
            x = z = 0;
            return false;
        }
    }
}
