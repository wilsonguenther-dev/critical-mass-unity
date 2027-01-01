using System;
using System.Collections;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using UnityEngine;

namespace CriticalMass.Runtime.Game
{
    /// <summary>
    /// -demoTour -tourPart kaiju-side: the hatched kaiju of each side on its feet, from above and in third person, then knocked out by a real
    /// blow with 65 seconds on the clock, lying there, and what the last minute has of it. Without and with -kaijuSide -lastAct the names are
    /// the same, so tools/look/compare-films.py lays the two side by side.
    /// </summary>
    public sealed partial class DemoTour
    {
        IEnumerator KaijuSideStops()
        {
            bool first = true;
            foreach (TeamId side in new[] { TeamId.Azure, TeamId.Crimson })
            {
                string name = side == TeamId.Azure ? "side-azure" : "side-crimson";
                if (!first) yield return FreshMatch();
                first = false;
                if (!InSandbox()) { Miss(name, "no match to film it in"); yield break; }
                yield return ReadyEgg(side);
                if (DemoHooks.CorruptionOpen(World)) yield return Press("kaiju.hatch", "HATCH NOW");
                yield return Until(() => World.Match.Hatched, 5);
                yield return Until(() => false, 9);   // he is out, and awake
                yield return OneSide(name, side);
            }
        }

        IEnumerator OneSide(string name, TeamId side)
        {
            Kaiju k = World.Kaiju;
            KaijuState want = side == TeamId.Azure ? KaijuState.Azure : KaijuState.Crimson;
            CameraView? was = GroundView.ViewOverride;
            try
            {
                StandAt(0, k.X + 4.5, k.Z + 4.5);
                yield return Until(() => false, 1);
                yield return Shoot(name + "-above", () => k.State == want && k.KoIn <= 0, "it is " + k.State);
                GroundView.ViewOverride = CameraView.ThirdPerson;
                yield return Until(() => GroundView.ActiveView == CameraView.ThirdPerson, 3);
                StandAt(0, k.X + 1, k.Z + 8);
                if (GroundView.Current != null) GroundView.Current.Aim(GroundCamera.YawToward(World.X[0], World.Z[0], k.X, k.Z, 0), 8);
                yield return Until(() => false, 0.3);
                yield return Shoot(name + "-third", () => k.State == want && k.KoIn <= 0, "it is " + k.State);

                if (side == TeamId.Azure)   // ReadyEgg sent everybody off, and the blow has to come from the other side
                {
                    yield return Press("roster.enemy1", "+ WARRIOR");
                    int foe = DemoHooks.EnemySlot(World, ClassId.Warrior);
                    yield return Until(() => foe >= 0 && World.Actors[foe].Alive, 15);
                }
                int by = -1;
                for (int i = 0; i < World.ActorCount; i++) if (World.Actors[i].Team != side && World.Actors[i].Alive && !DemoHooks.Benched(World, i)) by = i;
                if (by < 0) { Miss(name + "-down", "nobody of the other side is there"); yield break; }
                yield return BeginClip(name + "-down");
                World.Match.Time = World.Config.MatchSeconds - 65;
                Kaiju.DamageKaiju(World, by, k.MaxHp * 10);
                yield return Until(() => false, 6);
                yield return Shoot(name + "-down-third", () => k.KoIn > 0, "it is up");
                GroundView.ViewOverride = was;
                yield return Until(() => false, 2);
                yield return Shoot(name + "-down-above", () => k.KoIn > 0, "it is up");
                yield return Until(() => false, 11);   // with the last act he gets up in here and roars; without it he lies there
                yield return Shoot(name + "-last-minute", () => true, "");
                EndClip();
            }
            finally { GroundView.ViewOverride = was; }
        }
    }
}
