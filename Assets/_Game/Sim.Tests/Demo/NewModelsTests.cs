using System;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;

namespace CriticalMass.Sim.Tests.Demo
{
    /// <summary>The new fighters' swings against the sim's attack times: the clip's own hit moment is on screen when the damage lands.</summary>
    public sealed class NewModelsTests
    {
        const string MinerFile = "Assets/_Game/Art/MinerNew/MinerNew.fbx", OldMinerFile = "Assets/_Game/Art/Miner/Miner_Clips.fbx", Chop = "Attack2HChop";
        const double Frame = 1.0 / 60;

        const string WarriorFile = "Assets/_Game/Art/WarriorNew/WarriorNew.fbx", OldWarriorFile = "Assets/_Game/Art/Characters/Warrior_Clips.fbx", Sweep = "AttackSlice";

        const string FarmerFile = "Assets/_Game/Art/FarmerNew/FarmerNew.fbx", Poke = "Attack2HSlice", DemolitionsFile = "Assets/_Game/Art/DemolitionsNew/DemolitionsNew.fbx", Jab = "Attack";

        const string BuilderFile = "Assets/_Game/Art/BuilderNew/BuilderNew.fbx", Thump = "Attack";

        const string HealerFile = "Assets/_Game/Art/HealerNew/HealerNew.fbx", OldHealerFile = "Assets/_Game/Art/Healer/Healer_Clips.fbx", Flick = "Attack", Mend = "Mend";

        static FeelClip Named(string file, string clip = Chop) => FeelLook.ClipOf(file, clip);

        [TestCase(ClassId.Miner, MinerFile, Chop)]
        [TestCase(ClassId.Warrior, WarriorFile, Sweep)]
        [TestCase(ClassId.Farmer, FarmerFile, Poke)]
        [TestCase(ClassId.Demolitions, DemolitionsFile, Jab)]
        [TestCase(ClassId.Builder, BuilderFile, Thump)]
        [TestCase(ClassId.Healer, HealerFile, Flick)]
        public void TheSwingHitsWhenTheSimHits(ClassId cls, string file, string clip)
        {
            FeelClip c = Named(file, clip);
            Assert.IsNotNull(c, "the new fighter's swing names its own hit moment");
            World w = DemoKit.Sandbox(77, cls);
            FeelSwing s = w.Config.Depth.Demo.Feel.Swings[(int)cls];
            Assert.AreEqual(c.HitAt, s.WindupSeconds, 1e-9, "the clip was made for this wind-up");
            Assert.AreEqual(c.DoneAt - c.HitAt, s.RecoverySeconds, 0.05 + 1e-9, "and for this follow-through");

            // the real swing of the match: whole ticks, turned back into seconds on the clock
            double hz = w.Config.SimHz, wind = Math.Round(s.WindupSeconds * w.Dur.Pace * hz) / hz / w.Dur.Pace;
            Assert.AreEqual(s.WindupSeconds, wind, Frame, "the sim's hit is within a frame of the wind-up");
            Assert.AreEqual(c.HitAt, FeelBeat.ClipTime(wind, wind, s.RecoverySeconds, c.HoldAt, c.HitAt, c.DoneAt), 1e-9, "on the damage tick the clip shows its hit");
            Assert.Less(FeelBeat.ClipTime(wind - Frame, wind, s.RecoverySeconds, c.HoldAt, c.HitAt, c.DoneAt), c.HitAt - Frame, "one frame earlier the weapon is still coming");
        }

        [TestCase(ClassId.Miner, MinerFile, Chop, 0.35, 0.25)]
        [TestCase(ClassId.Warrior, WarriorFile, Sweep, 0.40, 0.40)]
        [TestCase(ClassId.Farmer, FarmerFile, Poke, 0.29, 0.20)]
        [TestCase(ClassId.Demolitions, DemolitionsFile, Jab, 0.24, 0.20)]
        [TestCase(ClassId.Builder, BuilderFile, Thump, 0.46, 0.36)]
        [TestCase(ClassId.Healer, HealerFile, Flick, 0.19, 0.20)]
        public void TheWeaponIsHeldBeforeItFallsAndSettlesAfter(ClassId cls, string file, string clip, double wind, double after)
        {
            FeelClip c = Named(file, clip);
            double before = -1;
            for (double t = 0; t <= wind + after + 0.15; t += Frame)
            {
                double at = FeelBeat.ClipTime(t, wind, after, c.HoldAt, c.HitAt, c.DoneAt);
                Assert.GreaterOrEqual(at, before, "never runs backwards, " + cls + " at " + t);
                Assert.LessOrEqual(at, c.DoneAt + 1e-9);
                before = at;
            }
            // the Healer's wind-up is the shortest: her lantern gets back just before the strike starts
            double strike = cls == ClassId.Healer ? FeelBeat.StrikeOf(wind) : 0.10;
            Assert.AreEqual(c.HoldAt, FeelBeat.ClipTime(wind - strike, wind, after, c.HoldAt, c.HitAt, c.DoneAt), 1e-9, "held back");
            Assert.AreEqual(0, c.PoseShare, "the clip alone: no other wind-up on top of its own");
        }

        [Test]
        public void TheOldFightersAreTimedAsBefore()
        {
            Assert.IsNull(Named(OldMinerFile), "no named row: measured on the model, as it was");
            Assert.IsNull(Named(OldWarriorFile, Sweep), "nor for the old Warrior");
            Assert.IsNull(Named("Assets/_Game/Art/Farmer/Farmer_Clips.fbx", Poke), "nor for the old Farmer");
            Assert.IsNull(Named("Assets/_Game/Art/Demolitions/Demolitions_Clips.fbx", Jab), "nor for the old Demolitions Expert");
            Assert.IsNull(Named("Assets/_Game/Art/Builder/Builder_Clips.fbx", Thump), "nor for the old Builder");
            Assert.IsNull(Named("Assets/_Game/Art/Builder/Builder_Clips.fbx"), "nor for the chop he borrows");
            Assert.IsNull(Named(OldHealerFile, Flick), "nor for the old Healer");
            Assert.IsNull(Named(OldHealerFile, Mend), "who has no healing move of her own");
        }

        /// <summary>The lantern is up on the tick the friend is healed, and the wind-up is the one the mend already had.</summary>
        [Test]
        public void TheLanternIsLiftedWhenTheFriendIsHealed()
        {
            FeelClip c = Named(HealerFile, Mend);
            Assert.IsNotNull(c);
            double wind = DemoKit.Sandbox(77, ClassId.Healer).Config.Depth.Demo.Feel.MendWindupSeconds, after = FeelLook.MendFollowSeconds;
            Assert.AreEqual(0.18, wind, 1e-9, "the mend takes as long as before");
            Assert.AreEqual(0.28, after, 1e-9);
            Assert.AreEqual(c.HitAt, FeelBeat.ClipTime(wind, wind, after, c.HoldAt, c.HitAt, c.DoneAt), 1e-9, "lifted on the heal");
            Assert.AreEqual(c.HoldAt, FeelBeat.ClipTime(wind - FeelBeat.StrikeOf(wind), wind, after, c.HoldAt, c.HitAt, c.DoneAt), 1e-9, "hugged before it");
            Assert.AreEqual(c.DoneAt, FeelBeat.ClipTime(wind + after + FeelLook.SettleSeconds, wind, after, c.HoldAt, c.HitAt, c.DoneAt), 1e-9, "and down again");
            Assert.AreEqual(0, c.PoseShare, "her own move alone");
        }
    }
}
