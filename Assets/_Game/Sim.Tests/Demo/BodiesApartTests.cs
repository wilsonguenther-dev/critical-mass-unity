using System;
using CriticalMass.Sim.Bots;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>Full game, sixteen a side: how long two fighters stand in one another, over many matches instead of one.</summary>
    public sealed class BodiesApartTests
    {
        /// <summary>Before the push could take back a whole lunge, and the return spot looked for bodies: 23 ticks a match.</summary>
        const double TicksAMatch = 15;

        [Test]
        public void TwoFightersAreRarelyInOneAnotherAndNobodyComesBackInsideATeammate()
        {
            const int matches = 8;
            int deep = 0, back = 0;
            for (int m = 0; m < matches; m++)
            {
                GameConfig cfg = GameConfig.CreateDefault();
                cfg.HatchSeconds = 30;
                World w = World.CreateWorld(new WorldOptions { Seed = 100 + m, TeamSize = 16, HumanTeam = TeamId.Azure, HumanClass = ClassId.Warrior, Config = cfg });
                InputFrame f = SimInput.EmptyInput();
                for (int t = 0; t < 3600 && w.Match.Phase != MatchPhase.Ended; t++)
                {
                    MatchTick.Advance(w, null, f);
                    for (int i = 0; i < w.ActorCount; i++)
                    {
                        Actor a = w.Actors[i];
                        if (!a.Alive || a.AirLen > 0) continue;
                        for (int j = i + 1; j < w.ActorCount; j++)
                        {
                            Actor b = w.Actors[j];
                            if (!b.Alive || b.AirLen > 0 || (a.Team == b.Team && CombatFeel.AllyPasses(w, i, j))) continue;
                            double dx = w.X[i] - w.X[j], dz = w.Z[i] - w.Z[j];
                            if (Collide.ActorRadius(w, i) + Collide.ActorRadius(w, j) - Math.Sqrt(dx * dx + dz * dz) <= 0.25) continue;
                            deep++;
                            double first = cfg.Respawn.StandUpSeconds - 1e-9;
                            if (a.StandUp >= first || b.StandUp >= first) back++;
                        }
                    }
                }
            }
            Console.WriteLine($"[bodies apart] {matches} matches: {deep / (double)matches:0.0} ticks a match with two bodies over 0.25 u in one another, {back} ticks at a return");
            Assert.LessOrEqual(deep / (double)matches, TicksAMatch);
            Assert.AreEqual(0, back);
        }
    }
}
