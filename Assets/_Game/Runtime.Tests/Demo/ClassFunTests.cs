using System.Collections.Generic;
using System.Linq;
using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.View;
using CriticalMass.Sim;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>The class signs say what the rules did, once, and nothing else.</summary>
    public sealed class ClassFunTests
    {
        [TearDown]
        public void Off() => ClassFun.Set(ClassFun.Default);

        static World Sandbox()
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            World w = World.CreateWorld(new WorldOptions { Config = cfg, Seed = 7, TeamSize = 3 });
            for (int i = 0; i < w.ActorCount; i++) Put(w, i, w.Map.Hill.X + 20, w.Map.Hill.Z);
            return w;
        }

        static void Put(World w, int i, double x, double z) { w.X[i] = x; w.Z[i] = z; }

        static int Of(World w, TeamId team, int nth = 0) =>
            Enumerable.Range(0, w.ActorCount).Where(i => w.Actors[i].Team == team).ElementAt(nth);

        /// <summary>One tick of the hill's rule alone, then the signs.</summary>
        static List<ClassSignal> Tick(World w, ClassFunCore c, int ticks = 1)
        {
            var all = new List<ClassSignal>();
            for (int k = 0; k < ticks; k++)
            {
                w.Tick++;
                Hill.HillSystem(w, 1.0 / w.Config.SimHz);
                c.OnTick(w);
                all.AddRange(c.Now);
            }
            return all;
        }

        [Test]
        public void ItWaitsForAYes()
        {
            Assert.IsFalse(ClassFun.Default);
            Assert.IsTrue(ClassFun.Parse(new[] { "x", "-classFun" }));
            Assert.IsFalse(ClassFun.Parse(new[] { "-classfun2" }));
            Assert.IsFalse(ClassFun.Parse(null));
        }

        [Test]
        public void ALoadTakesAtMostASecondAndClimbsOneOctave()
        {
            Assert.AreEqual(0f, ClassFun.PieceGap(1));
            Assert.AreEqual(ClassFun.PieceEvery, ClassFun.PieceGap(5), 1e-5f);
            for (int n = 1; n <= ClassFun.FullLoad; n++) Assert.LessOrEqual((n - 1) * ClassFun.PieceGap(n) + ClassFun.FlySeconds, ClassFun.StreamSeconds + 1e-4f, n + " pieces");
            Assert.AreEqual(2f, ClassFun.PieceNote(19, 20) / ClassFun.PieceNote(0, 20), 1e-4f);
            for (int k = 1; k < 20; k++) Assert.Greater(ClassFun.PieceNote(k, 20), ClassFun.PieceNote(k - 1, 20));
            Assert.AreEqual(1.02f, ClassFun.PulseSize(1), 1e-5f);
            Assert.AreEqual(1.4f, ClassFun.PulseSize(200), 1e-5f);
            Assert.AreEqual(1f, ClassFun.FedSize(1), 1e-5f);
            Assert.AreEqual(1.8f, ClassFun.FedSize(20), 1e-5f);
            Assert.AreEqual(1.8f, ClassFun.FedSize(200), 1e-5f);
        }

        [Test]
        public void AWarriorWhoTurnsTheHillIsShownOnceInTenSeconds()
        {
            World w = Sandbox();
            var core = new ClassFunCore();
            int me = Of(w, TeamId.Azure), foe = Of(w, TeamId.Crimson);
            w.Actors[me].Cls = ClassId.Warrior;
            w.Actors[foe].Cls = ClassId.Farmer;
            Put(w, foe, w.Map.Hill.X, w.Map.Hill.Z);
            Assert.IsEmpty(Tick(w, core, 5));
            Assert.AreEqual(HillState.Crimson, w.Match.HillState);

            Put(w, me, w.Map.Hill.X + 1, w.Map.Hill.Z);
            ClassSignal s = Tick(w, core, 3).Single();
            Assert.AreEqual(HillState.Azure, w.Match.HillState, "he counts for two");
            Assert.AreEqual(ClassSign.TwoBodies, s.Sign);
            Assert.AreEqual(me, s.Actor);
            Assert.AreEqual(2, s.Count, "the chip says x2 because the rules do");

            Tick(w, core, 60);
            Put(w, me, w.Map.Hill.X + 20, w.Map.Hill.Z);
            Assert.AreEqual(ClassSign.TwoBodiesGone, Tick(w, core, 3).Single().Sign, "he left and it was theirs again");

            Put(w, me, w.Map.Hill.X + 1, w.Map.Hill.Z);
            Assert.IsEmpty(Tick(w, core, 3), "not again so soon");
            Put(w, me, w.Map.Hill.X + 20, w.Map.Hill.Z);
            Assert.IsEmpty(Tick(w, core, 300));
            Put(w, me, w.Map.Hill.X + 1, w.Map.Hill.Z);
            Assert.AreEqual(1, Tick(w, core, 3).Count);
        }

        [Test]
        public void NobodyElseAndNoEmptyHillGivesThatSign()
        {
            World w = Sandbox();
            var core = new ClassFunCore();
            int me = Of(w, TeamId.Azure), friend = Of(w, TeamId.Azure, 1), foe = Of(w, TeamId.Crimson);
            w.Actors[me].Cls = w.Actors[friend].Cls = ClassId.Farmer;
            Tick(w, core);
            Put(w, me, w.Map.Hill.X, w.Map.Hill.Z);
            Assert.IsEmpty(Tick(w, core, 3), "an empty hill");
            Put(w, foe, w.Map.Hill.X, w.Map.Hill.Z);
            Put(w, friend, w.Map.Hill.X, w.Map.Hill.Z);
            w.Actors[foe].Cls = ClassId.Healer;
            Assert.IsEmpty(Tick(w, core, 3), "no Warrior");
        }

        [Test]
        public void ASaveCountsWhenTheFriendStillStandsFiveSecondsLater()
        {
            World w = Sandbox();
            var core = new ClassFunCore();
            int healer = Of(w, TeamId.Azure), friend = Of(w, TeamId.Azure, 1), other = Of(w, TeamId.Azure, 2);
            w.Actors[healer].Cls = ClassId.Healer;
            Tick(w, core);
            void Heal(int who, double share)
            {
                w.Actors[who].Hp = w.Actors[who].MaxHp * share + 10;
                World.PushEvent(w, SimEventType.HealLanded, who, healer, w.X[who], w.Z[who], 10);
            }
            Heal(friend, 0.5);
            Assert.IsEmpty(Tick(w, core), "he was not in danger");
            Heal(friend, 0.1);
            Assert.AreEqual(ClassSign.Saved, Tick(w, core).Single().Sign);
            Heal(friend, 0.1);
            Assert.IsEmpty(Tick(w, core), "one save, however many heals it took");
            Heal(other, 0.1);
            Assert.AreEqual(1, Tick(w, core).Count);
            w.Actors[other].Alive = false;
            Assert.AreEqual(0, ClassFun.SavedBy(healer));
            Tick(w, core, 160);
            Assert.AreEqual(1, ClassFun.SavedBy(healer), "the one who fell was not saved");
        }

        [Test]
        public void TheHealersLineOnTheResultsPage()
        {
            World w = Sandbox();
            var core = new ClassFunCore();
            int healer = Of(w, TeamId.Azure), friend = Of(w, TeamId.Azure, 1);
            w.Actors[healer].Cls = ClassId.Healer;
            Tick(w, core);
            var me = new ActorStats { Id = healer, Cls = ClassId.Healer, HealingDone = 40, HillSeconds = 3 };
            ClassFun.Set(true);
            Assert.AreEqual("You healed 40 health.", ResultsWords.YouLine(me), "nobody was saved");
            w.Actors[friend].Hp = 12;
            World.PushEvent(w, SimEventType.HealLanded, friend, healer, 0, 0, 10);
            Tick(w, core, 160);
            Assert.AreEqual("You saved 1 friend.", ResultsWords.YouLine(me));
            ClassFun.Set(false);
            Assert.AreEqual("You healed 40 health.", ResultsWords.YouLine(me));
            Assert.AreEqual("You saved 4 friends.", ClassFun.SavedLine(4));
            Assert.IsNull(ClassFun.SavedLine(0));
        }

        [Test]
        public void ABlastSaysHowManyAndEachOfThemPops()
        {
            World w = Sandbox();
            var core = new ClassFunCore();
            Tick(w, core);
            int me = Of(w, TeamId.Azure);
            for (int k = 0; k < 3; k++) World.PushEvent(w, SimEventType.Hit, Of(w, TeamId.Crimson, k), me, 0, 0, 20, null, DamageCause.Explosion);
            World.PushEvent(w, SimEventType.Hit, me, me, 0, 0, 8, null, DamageCause.Explosion);
            World.PushEvent(w, SimEventType.Explosion, me, 1, 0, 0, 3, null, DamageCause.Explosion, 3);
            List<ClassSignal> now = Tick(w, core);
            Assert.AreEqual(3, now.Count(s => s.Sign == ClassSign.BlastBody), "his own scratch is not a hit");
            Assert.AreEqual(3, now.Single(s => s.Sign == ClassSign.Blast).Count);
            Assert.AreEqual("Blast! 3 hit", ClassFun.Blast(3));
            Assert.AreEqual(new[] { 0, 0, 1, 2, 2 }, new[] { 0, 1, 2, 3, 9 }.Select(ClassFun.BlastLayer).ToArray());
        }

        [Test]
        public void AMixedLoadIsOneStream()
        {
            World w = Sandbox();
            var core = new ClassFunCore();
            Tick(w, core);
            int me = Of(w, TeamId.Azure), other = Of(w, TeamId.Crimson);
            World.PushEvent(w, SimEventType.DeliverBiomass, me, 0, 0, 0, 5, BiomassType.Plant, DamageCause.None);
            World.PushEvent(w, SimEventType.DeliverBiomass, me, 0, 0, 0, 2, BiomassType.Meat, DamageCause.None);
            World.PushEvent(w, SimEventType.DeliverBiomass, other, 1, 0, 0, 4, BiomassType.Plant, DamageCause.None);
            List<ClassSignal> now = Tick(w, core);
            CollectionAssert.AreEqual(new[] { 7, 4 }, now.Select(s => s.Count));
            Assert.IsEmpty(Tick(w, core), "told once");
        }

        [Test]
        public void TheGreyLineRunsOutWithTheTimeOfLessHealing()
        {
            World w = Sandbox();
            int healer = Of(w, TeamId.Azure), friend = Of(w, TeamId.Azure, 1), foe = Of(w, TeamId.Crimson);
            w.Actors[healer].Cls = ClassId.Healer;
            Assert.AreEqual(0f, ClassFun.WoundLeft(w, healer, friend));
            int whole = CombatFeel.Ticks(w, CombatFeel.Cfg(w).WoundedSeconds);
            w.Depth.Feel.WoundedUntil[friend] = w.Depth.Feel.WoundedUntil[foe] = w.Tick + whole;
            Assert.AreEqual(1f, ClassFun.WoundLeft(w, healer, friend), 0.02f);
            Assert.AreEqual(0f, ClassFun.WoundLeft(w, healer, foe), "enemies are not hers to heal");
            w.Tick += whole / 2;
            Assert.AreEqual(0.5f, ClassFun.WoundLeft(w, healer, friend), 0.04f);
            Put(w, friend, w.X[healer] + CombatFeel.MendRange(w.Config) + 0.1, w.Z[healer]);
            Assert.AreEqual(0f, ClassFun.WoundLeft(w, healer, friend), "too far to heal");
            Put(w, friend, w.X[healer], w.Z[healer]);
            w.Tick += whole;
            Assert.AreEqual(0f, ClassFun.WoundLeft(w, healer, friend));
        }

        // ---- the Builder's ground

        static float Area(List<HomeGround.Strip> strips)
        {
            float a = 0f;
            foreach (HomeGround.Strip s in strips) a += (s.Z1 - s.Z0) * 0.5f * (s.X1 - s.X0 + s.X3 - s.X2);
            return a;
        }

        [Test]
        public void HisGroundIsTheCirclesRoundHisWallsAndNothingTwice()
        {
            const float r = 3.5f, one = Mathf.PI * r * r;
            var strips = new List<HomeGround.Strip>();
            HomeGround.Shape(new List<Vector2> { new Vector2(5, 5) }, r, strips);
            Assert.AreEqual(one, Area(strips), one * 0.02f);
            HomeGround.Shape(new List<Vector2> { new Vector2(5, 5), new Vector2(5, 5) }, r, strips);
            Assert.AreEqual(one, Area(strips), one * 0.02f, "two walls in one place");
            HomeGround.Shape(new List<Vector2> { new Vector2(5, 5), new Vector2(25, 5) }, r, strips);
            Assert.AreEqual(2 * one, Area(strips), one * 0.04f, "two walls apart");
            HomeGround.Shape(new List<Vector2> { new Vector2(5, 5), new Vector2(6, 5), new Vector2(7, 5) }, r, strips);
            Assert.Greater(Area(strips), one * 1.3f);
            Assert.Less(Area(strips), one + 2 * 2 * r, "a row: at most the long round shape about it");
            HomeGround.Shape(new List<Vector2>(), r, strips);
            Assert.IsEmpty(strips);
        }

        [Test]
        public void OnlyABuilderByHisOwnWallsIsAtHome()
        {
            World w = Sandbox();
            int me = Of(w, TeamId.Azure);
            w.Actors[me].Cls = ClassId.Builder;
            Barricade b = w.Barricades[0];
            b.Active = true;
            b.Team = TeamId.Azure;
            b.Cx = (int)w.X[me] + 2;
            b.Cz = (int)w.Z[me];
            Barricade next = w.Barricades[1];
            next.Active = true;
            next.Team = TeamId.Azure;
            next.Cx = b.Cx + 1;
            next.Cz = b.Cz;
            Barricade far = w.Barricades[2];
            far.Active = true;
            far.Team = TeamId.Azure;
            far.Cx = b.Cx + 12;
            far.Cz = b.Cz;
            Assert.IsTrue(ClassFun.AtHome(w, me));
            var walls = new List<Vector2>();
            HomeGround.Walls(w, me, CombatFeel.Cfg(w).BuilderHomeRadius, walls);
            Assert.AreEqual(2, walls.Count, "the wall he stands by, all of it, and not the one far away");
            w.Actors[me].Cls = ClassId.Miner;
            Assert.IsFalse(ClassFun.AtHome(w, me));
            w.Actors[me].Cls = ClassId.Builder;
            b.Team = next.Team = TeamId.Crimson;
            Assert.IsFalse(ClassFun.AtHome(w, me), "theirs");
        }
    }
}
