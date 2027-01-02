using System;
using System.Linq;
using CriticalMass.Net;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The rule behind -fairClasses (DemoConfig.FairClasses): a side keeps its two Warriors whatever its player picks.</summary>
    public sealed class FairClassesTests
    {
        static World Match(ClassId cls, TeamId side, Action<GameConfig> more)
        {
            GameConfig c = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(c);
            more?.Invoke(c);
            return World.CreateWorld(new WorldOptions { Seed = 1077, TeamSize = DemoRules.TeamSize(c), HumanTeam = side, HumanClass = cls, Config = c });
        }

        static string Side(World w, TeamId t) =>
            string.Join(" ", Enumerable.Range(0, w.ActorCount).Where(i => w.Actors[i].Team == t && !DemoHooks.Benched(w, i)).Select(i => w.Actors[i].Cls.ToString()).OrderBy(x => x, StringComparer.Ordinal));

        [Test]
        public void OffTheSidesAndTheFingerprintAreAsBefore()
        {
            Assert.IsFalse(new DemoConfig().FairClasses.On);
            GameConfig plain = GameConfig.CreateDefault(), other = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(plain);
            DemoRules.ApplySandbox(other);
            other.Depth.Demo.FairClasses.MakesRoom = ClassId.Healer;
            Assert.AreEqual(ConfigHash.Of(plain), ConfigHash.Of(other), "its number counts only while it is on");
            other.Depth.Demo.FairClasses.On = true;
            Assert.AreNotEqual(ConfigHash.Of(plain), ConfigHash.Of(other));
            Assert.AreEqual("Builder Farmer Healer Miner Warrior", Side(Match(ClassId.Builder, TeamId.Azure, null), TeamId.Azure));
        }

        [Test]
        public void OnBothWarriorsStayOnEitherSide([Values] ClassId cls, [Values(TeamId.Azure, TeamId.Crimson)] TeamId side)
        {
            World off = Match(cls, side, null), on = Match(cls, side, c => c.Depth.Demo.FairClasses.On = true);
            TeamId foe = side == TeamId.Azure ? TeamId.Crimson : TeamId.Azure;
            Assert.AreEqual(cls, on.Actors[0].Cls);
            Assert.AreEqual(2, Side(on, side).Split(' ').Count(x => x == "Warrior"), Side(on, side));
            Assert.AreEqual(5, Side(on, side).Split(' ').Length);
            Assert.AreEqual(Side(off, foe), Side(on, foe), "the other side is as ever");
            if (cls != ClassId.Builder && cls != ClassId.Demolitions) Assert.AreEqual(Side(off, side), Side(on, side), "only these two take somebody's place");
        }
    }
}
