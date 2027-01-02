using System;
using System.Collections.Generic;
using System.Linq;
using CriticalMass.Editor.Art;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>
    /// The new Miner, Warrior, Farmer, Demolitions Expert, Builder and Healer and the two young kaiju models (Art/_source~/new_models): the switches, the clips the game asks for, feet on
    /// the ground, height, facing, the hit moment, the mask that keeps swinging arms off running legs, materials and budgets.
    /// EditMode. How they look needs a person: NewModelsCapturePlayTests takes the pictures.
    /// </summary>
    public sealed class NewModelsTests
    {
        static readonly string[] NewFighters = { ArtMapping.MinerNew, ArtMapping.WarriorNew, ArtMapping.FarmerNew, ArtMapping.DemolitionsNew, ArtMapping.BuilderNew, ArtMapping.HealerNew };
        static readonly string[] Keys = { ArtMapping.MinerNew, ArtMapping.WarriorNew, ArtMapping.FarmerNew, ArtMapping.DemolitionsNew, ArtMapping.BuilderNew, ArtMapping.HealerNew, ArtMapping.YoungKaijuHatchling, ArtMapping.YoungKaijuJuvenile };

        /// <summary>The model of every class, and the new ones.</summary>
        static IEnumerable<string> Fighters() =>
            ((ClassId[])Enum.GetValues(typeof(ClassId))).Select(c => ArtMapping.ClassModel(c)).Concat(NewFighters).Distinct();

        static ClassId ClassOf(string key) => key == ArtMapping.MinerNew ? ClassId.Miner : key == ArtMapping.FarmerNew ? ClassId.Farmer : key == ArtMapping.DemolitionsNew ? ClassId.Demolitions
            : key == ArtMapping.BuilderNew ? ClassId.Builder : key == ArtMapping.HealerNew ? ClassId.Healer : ClassId.Warrior;
        // the class table's attack of the Healer is her cast; her lantern swing is the plain Attack (ActorAnimator.BeginAction)
        static string SwingOf(string key) => key == ArtMapping.HealerNew ? ArtMapping.Attack : ArtMapping.ClassClips(ClassOf(key)).Attack;
        static FeelClip HitOf(string key) => FeelLook.ClipOf(ArtMapping.Spec(key).ClipSource, SwingOf(key));

        readonly List<Object> _made = new List<Object>();
        readonly List<ModelView> _views = new List<ModelView>();

        [OneTimeSetUp]
        public void Catalog() => ArtCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            ArtMapping.SetNewMinerForTests(null);
            ArtMapping.SetNewWarriorForTests(null);
            ArtMapping.SetNewFarmerForTests(null);
            ArtMapping.SetNewDemolitionsForTests(null);
            ArtMapping.SetNewBuilderForTests(null);
            ArtMapping.SetNewHealerForTests(null);
            ArtMapping.SetSandboxOnScreen(false);
            foreach (ModelView m in _views) m.Dispose();
            _views.Clear();
            JuvenileModel.SetForTests(null);
            foreach (Object o in _made) if (o != null) Object.DestroyImmediate(o);
            _made.Clear();
        }

        // ------------------------------------------------------------------------------------------------ the switches

        [Test]
        public void TheNewMinerIsForSandboxMatchesAndTheSwitchBringsTheOldOneBack()
        {
            Assert.AreEqual(ArtMapping.Miner, ArtMapping.MinerModel(true, false), "a normal match");
            Assert.AreEqual(ArtMapping.MinerNew, ArtMapping.MinerModel(true, true), "a sandbox match");
            Assert.AreEqual(ArtMapping.Miner, ArtMapping.MinerModel(false, true), "switched off");
            Assert.AreEqual(ArtMapping.Miner, ArtMapping.ClassModel(ClassId.Miner), "menus and normal matches");
            ArtMapping.SetSandboxOnScreen(true);
            Assert.AreEqual(ArtMapping.NewMinerInSandbox ? ArtMapping.MinerNew : ArtMapping.Miner, ArtMapping.ClassModel(ClassId.Miner));
            Assert.AreEqual(ArtMapping.HealerModel(ArtMapping.NewHealerInSandbox, true), ArtMapping.ClassModel(ClassId.Healer), "nobody else changes with his switch");
            ArtMapping.SetNewMinerForTests(false);
            Assert.AreEqual(ArtMapping.Miner, ArtMapping.ClassModel(ClassId.Miner));
        }

        [Test]
        public void TheNewWarriorIsForSandboxMatchesAndTheSwitchBringsTheOldOneBack()
        {
            Assert.AreEqual(ArtMapping.Warrior, ArtMapping.WarriorModel(true, false), "a normal match");
            Assert.AreEqual(ArtMapping.WarriorNew, ArtMapping.WarriorModel(true, true), "a sandbox match");
            Assert.AreEqual(ArtMapping.Warrior, ArtMapping.WarriorModel(false, true), "switched off");
            Assert.AreEqual(ArtMapping.Warrior, ArtMapping.ClassModel(ClassId.Warrior), "menus and normal matches");
            ArtMapping.SetSandboxOnScreen(true);
            Assert.AreEqual(ArtMapping.NewWarriorInSandbox ? ArtMapping.WarriorNew : ArtMapping.Warrior, ArtMapping.ClassModel(ClassId.Warrior));
            ArtMapping.SetNewWarriorForTests(false);
            Assert.AreEqual(ArtMapping.Warrior, ArtMapping.ClassModel(ClassId.Warrior));
            Assert.AreEqual(ArtMapping.NewMinerInSandbox ? ArtMapping.MinerNew : ArtMapping.Miner, ArtMapping.ClassModel(ClassId.Miner), "one switch each");
        }

        [Test]
        public void TheNewFarmerAndDemolitionsExpertAreForSandboxMatchesAndTheirSwitchesBringTheOldOnesBack()
        {
            Assert.AreEqual(ArtMapping.Farmer, ArtMapping.FarmerModel(true, false), "a normal match");
            Assert.AreEqual(ArtMapping.FarmerNew, ArtMapping.FarmerModel(true, true), "a sandbox match");
            Assert.AreEqual(ArtMapping.Farmer, ArtMapping.FarmerModel(false, true), "switched off");
            Assert.AreEqual(ArtMapping.Demolitions, ArtMapping.DemolitionsModel(true, false), "a normal match");
            Assert.AreEqual(ArtMapping.DemolitionsNew, ArtMapping.DemolitionsModel(true, true), "a sandbox match");
            Assert.AreEqual(ArtMapping.Demolitions, ArtMapping.DemolitionsModel(false, true), "switched off");
            Assert.AreEqual(ArtMapping.Farmer, ArtMapping.ClassModel(ClassId.Farmer), "menus and normal matches");
            Assert.AreEqual(ArtMapping.Demolitions, ArtMapping.ClassModel(ClassId.Demolitions), "menus and normal matches");
            ArtMapping.SetSandboxOnScreen(true);
            Assert.AreEqual(ArtMapping.FarmerModel(ArtMapping.NewFarmerInSandbox, true), ArtMapping.ClassModel(ClassId.Farmer));
            Assert.AreEqual(ArtMapping.DemolitionsModel(ArtMapping.NewDemolitionsInSandbox, true), ArtMapping.ClassModel(ClassId.Demolitions));
            ArtMapping.SetNewFarmerForTests(false);
            Assert.AreEqual(ArtMapping.Farmer, ArtMapping.ClassModel(ClassId.Farmer));
            Assert.AreEqual(ArtMapping.DemolitionsModel(ArtMapping.NewDemolitionsInSandbox, true), ArtMapping.ClassModel(ClassId.Demolitions), "one switch each");
            ArtMapping.SetNewDemolitionsForTests(false);
            Assert.AreEqual(ArtMapping.Demolitions, ArtMapping.ClassModel(ClassId.Demolitions));
        }

        [Test]
        public void TheNewBuilderIsForSandboxMatchesAndTheSwitchBringsTheOldOneBack()
        {
            Assert.AreEqual(ArtMapping.Builder, ArtMapping.BuilderModel(true, false), "a normal match");
            Assert.AreEqual(ArtMapping.BuilderNew, ArtMapping.BuilderModel(true, true), "a sandbox match");
            Assert.AreEqual(ArtMapping.Builder, ArtMapping.BuilderModel(false, true), "switched off");
            Assert.AreEqual(ArtMapping.Builder, ArtMapping.ClassModel(ClassId.Builder), "menus and normal matches");
            ArtMapping.SetSandboxOnScreen(true);
            Assert.AreEqual(ArtMapping.BuilderModel(ArtMapping.NewBuilderInSandbox, true), ArtMapping.ClassModel(ClassId.Builder));
            ArtMapping.SetNewBuilderForTests(false);
            Assert.AreEqual(ArtMapping.Builder, ArtMapping.ClassModel(ClassId.Builder));
            Assert.AreEqual(ArtMapping.FarmerModel(ArtMapping.NewFarmerInSandbox, true), ArtMapping.ClassModel(ClassId.Farmer), "one switch each");
        }

        [Test]
        public void TheNewHealerIsForSandboxMatchesAndTheSwitchBringsTheOldOneBack()
        {
            Assert.AreEqual(ArtMapping.Healer, ArtMapping.HealerModel(true, false), "a normal match");
            Assert.AreEqual(ArtMapping.HealerNew, ArtMapping.HealerModel(true, true), "a sandbox match");
            Assert.AreEqual(ArtMapping.Healer, ArtMapping.HealerModel(false, true), "switched off");
            Assert.AreEqual(ArtMapping.Healer, ArtMapping.ClassModel(ClassId.Healer), "menus and normal matches");
            ArtMapping.SetSandboxOnScreen(true);
            Assert.AreEqual(ArtMapping.HealerModel(ArtMapping.NewHealerInSandbox, true), ArtMapping.ClassModel(ClassId.Healer));
            ArtMapping.SetNewHealerForTests(false);
            Assert.AreEqual(ArtMapping.Healer, ArtMapping.ClassModel(ClassId.Healer));
            Assert.AreEqual(ArtMapping.FarmerModel(ArtMapping.NewFarmerInSandbox, true), ArtMapping.ClassModel(ClassId.Farmer), "one switch each");
        }

        [TestCase(ArtMapping.Farmer, 0.731f)]
        [TestCase(ArtMapping.Builder, 1.31f)]
        [TestCase(ArtMapping.Demolitions, 1.271f)]
        [TestCase(ArtMapping.Healer, 1.194f)]
        public void TheOldFightersAreExactlyAsTheyWere(string key, float stride)
        {
            ModelSpec s = ArtMapping.Spec(key);
            Assert.AreEqual("Assets/_Game/Art/" + key + "/" + key + ".fbx", s.AssetPath);
            Assert.AreEqual("Assets/_Game/Art/" + key + "/" + key + "_Clips.fbx", s.ClipSource);
            Assert.AreEqual(stride, s.StrideScale);
            Assert.AreEqual(1f, s.TeamTopShare);
            Assert.IsFalse(s.MeasuredStride);
            Assert.IsNull(s.LiveFace);
            Assert.IsNull(ArtMaterials.BaseMapPathOf(s));
        }

        /// <summary>Her pry bar is in the model: the game must not hang a second one in her hand.</summary>
        [Test]
        public void TheNewDemolitionsExpertBringsHerOwnPryBar() =>
            Assert.AreEqual(HeldWeapon.None, WeaponProps.Plan(ClassId.Demolitions, ArtMapping.Spec(ArtMapping.DemolitionsNew)));

        /// <summary>The same for the Builder's mallet; and in a sandbox match the game asks for the shared two-hand chop first and takes the
        /// Builder's own swing only when he has no such clip, so the new one must not have it.</summary>
        [Test]
        public void TheNewBuilderBringsHisOwnMalletAndHisOwnSwing()
        {
            Assert.AreEqual(HeldWeapon.None, WeaponProps.Plan(ClassId.Builder, ArtMapping.Spec(ArtMapping.BuilderNew)));
            Assert.IsNull(Entry(ArtMapping.BuilderNew).Clip(FeelLook.Swings[(int)ClassId.Builder].Clip), "the shared chop would be played in place of his own");
            Assert.AreEqual(ArtMapping.Attack, SwingOf(ArtMapping.BuilderNew));
        }

        /// <summary>Her lantern is in the model, in the LEFT hand: no second one, and what follows the weapon follows that one.</summary>
        [Test]
        public void TheNewHealerBringsHerOwnLanternInHerLeftHand()
        {
            Assert.AreEqual(HeldWeapon.None, WeaponProps.Plan(ClassId.Healer, ArtMapping.Spec(ArtMapping.HealerNew)));
            string shared = FeelLook.Swings[(int)ClassId.Healer].Clip;
            Assert.IsTrue(string.IsNullOrEmpty(shared) || shared == ArtMapping.Attack || Entry(ArtMapping.HealerNew).Clip(shared) == null, "a shared swing would be played in place of her own");
            GameObject go = Stand(ArtMapping.HealerNew);
            WeaponTip tip = go.GetComponentInChildren<WeaponTip>(true);
            Assert.AreEqual("ToolLantern", tip.Bone);
            Assert.AreEqual(ArtMapping.Spec(ArtMapping.HealerNew).WeaponBone, tip.Bone);
            Assert.IsTrue(Find(go, tip.Bone).IsChildOf(Find(go, "hand.l")), "it hangs from her left hand");
            ModelView m = View(ArtMapping.HealerNew);
            Assert.AreEqual("ToolLantern", WeaponProps.Hand(m).name);
            Vector3 end = HitPose.TipLocal(m, out Transform hand, out _);
            Assert.AreEqual("ToolLantern", hand.name, "reach, trail and wind-up sign start at the lantern");
            Assert.Greater(end.magnitude, 0.2f);
            Assert.AreEqual(WeaponProps.HandBone, WeaponProps.Hand(View(ArtMapping.WarriorNew)).name, "everybody else: the right hand, as before");
        }

        /// <summary>Whatever she does to heal plays her own healing move; the old Healer, who has none, keeps the clips she had.</summary>
        [Test]
        public void MendAndWingsPlayHerOwnHealingMove()
        {
            ModelView now = View(ArtMapping.HealerNew), was = View(ArtMapping.Healer);
            Assert.AreEqual(ArtMapping.Mend, HitFeelDemo.CastClip(now, FeelCast.Mend));
            Assert.AreEqual(ArtMapping.Mend, AttackTiming.AbilityClip(now, ClassId.Healer));
            Assert.AreEqual(ArtMapping.Cast, HitFeelDemo.CastClip(was, FeelCast.Mend));
            Assert.AreEqual(ArtMapping.ClassClips(ClassId.Healer).Ability, AttackTiming.AbilityClip(was, ClassId.Healer));
            Assert.AreEqual(ArtMapping.Throw, HitFeelDemo.CastClip(now, FeelCast.Throw), "only healing");
            GameObject go = Stand(ArtMapping.HealerNew);
            AnimationClip c = Entry(ArtMapping.HealerNew).Clip(ArtMapping.Mend);
            FeelClip at = FeelLook.ClipOf(ArtMapping.Spec(ArtMapping.HealerNew).ClipSource, ArtMapping.Mend);
            float Height(double t) { c.SampleAnimation(go, (float)t); return Find(go, "ToolLantern").position.y; }
            Assert.Greater(Height(at.HitAt), Height(at.HoldAt) + 0.4f, "the lantern goes from her chest to over her head");
        }

        [Test]
        public void TheOldWarriorIsExactlyAsHeWas()
        {
            ModelSpec s = ArtMapping.Spec(ArtMapping.Warrior);
            Assert.AreEqual("Assets/_Game/Art/Characters/Warrior.fbx", s.AssetPath);
            Assert.AreEqual("Assets/_Game/Art/Characters/Warrior_Clips.fbx", s.ClipSource);
            Assert.AreEqual(1.118f, s.StrideScale);
            Assert.AreEqual(1f, s.TeamTopShare);
            Assert.IsFalse(s.MeasuredStride);
            Assert.IsNull(s.LiveFace);
            Assert.IsNull(ArtMaterials.BaseMapPathOf(s));
        }

        [Test]
        public void TheOldMinerIsExactlyAsHeWas()
        {
            ModelSpec s = ArtMapping.Spec(ArtMapping.Miner);
            Assert.AreEqual("Assets/_Game/Art/Miner/Miner.fbx", s.AssetPath);
            Assert.AreEqual("Assets/_Game/Art/Miner/Miner_Clips.fbx", s.ClipSource);
            Assert.AreEqual(0.796f, s.StrideScale);
            Assert.AreEqual(1f, s.TeamTopShare);
            Assert.IsFalse(s.MeasuredStride);
            Assert.IsNull(ArtMaterials.BaseMapPathOf(s));
        }

        [Test]
        public void OneWordChoosesTheYoungKaiju()
        {
            Assert.AreEqual(YoungKaijuBody.Juvenile, JuvenileModel.Setting, "the older young kaiju walks in the demo");
            JuvenileModel.SetForTests(YoungKaijuBody.Current);
            Assert.AreEqual(ArtMapping.KaijuHatchling, JuvenileModel.Key);
            Assert.AreEqual(0, JuvenileModel.WalkClipSpeed, "measured from the feet, as before");
            Assert.AreEqual(35, JuvenileModel.TurnClipDegPerSec);
            JuvenileModel.SetForTests(YoungKaijuBody.Hatchling);
            Assert.AreEqual(ArtMapping.YoungKaijuHatchling, JuvenileModel.Key);
            JuvenileModel.SetForTests(YoungKaijuBody.Juvenile);
            Assert.AreEqual(ArtMapping.YoungKaijuJuvenile, JuvenileModel.Key);
            Assert.AreEqual(1.35, JuvenileModel.WalkClipSpeed);
        }

        [Test]
        public void TheBabyOfTheHatchIsTheNewOneAndTheOldFileStaysOut()
        {
            Assert.IsTrue(ArtMapping.NewKaijuHatchling);
            ModelSpec s = ArtMapping.Spec(ArtMapping.KaijuHatchling), old = ArtMapping.KaijuHatchlingSpec(false);
            Assert.AreEqual(ArtMapping.Spec(ArtMapping.YoungKaijuHatchling).AssetPath, s.AssetPath);
            Assert.AreEqual(ArtMapping.KaijuHatchling, old.Key, "one key, so everything that shows a hatchling follows the switch");
            Assert.AreEqual(ArtMapping.HatchlingHeight, old.Height, "as tall in the world as before");
            foreach (ArtEntry e in AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalog.AssetPath).Entries)
                Assert.AreNotEqual(old.AssetPath, AssetDatabase.GetAssetPath(e.Model), e.Key + " still brings the old hatchling into the game");
        }

        // --------------------------------------------------------------------------------------------------- the files

        [TestCase(ArtMapping.MinerNew, ArtMapping.Idle, ArtMapping.IdleLook, ArtMapping.Run, ArtMapping.RunBack, ArtMapping.Walk, ArtMapping.WalkBack, ArtMapping.StrafeL,
            ArtMapping.StrafeR, ArtMapping.Attack2HChop, ArtMapping.UseItem, ArtMapping.Gather, ArtMapping.Hit, ArtMapping.HitHeavy, ArtMapping.Carry,
            ArtMapping.KnockDown, ArtMapping.GetUp, ArtMapping.JumpStart, ArtMapping.JumpAir, ArtMapping.JumpLand, ArtMapping.Death, ArtMapping.DeathB,
            ArtMapping.Cheer, ArtMapping.Throw, ArtMapping.PickUp, ArtMapping.Cast, ArtMapping.SitDown, ArtMapping.SitIdle)]
        [TestCase(ArtMapping.WarriorNew, ArtMapping.Idle, ArtMapping.IdleLook, ArtMapping.Run, ArtMapping.RunBack, ArtMapping.Walk, ArtMapping.WalkBack, ArtMapping.StrafeL,
            ArtMapping.StrafeR, ArtMapping.AttackSlice, ArtMapping.Block, ArtMapping.Blocking, ArtMapping.BlockHit, ArtMapping.UseItem, ArtMapping.Gather,
            ArtMapping.Hit, ArtMapping.HitHeavy, ArtMapping.Carry, ArtMapping.KnockDown, ArtMapping.GetUp, ArtMapping.JumpStart, ArtMapping.JumpAir,
            ArtMapping.JumpLand, ArtMapping.Death, ArtMapping.DeathB, ArtMapping.Cheer, ArtMapping.Throw, ArtMapping.PickUp, ArtMapping.Cast,
            ArtMapping.SitDown, ArtMapping.SitIdle)]
        [TestCase(ArtMapping.FarmerNew, ArtMapping.Idle, ArtMapping.IdleLook, ArtMapping.Run, ArtMapping.RunBack, ArtMapping.Walk, ArtMapping.WalkBack, ArtMapping.StrafeL,
            ArtMapping.StrafeR, ArtMapping.Attack2HSlice, ArtMapping.UseItem, ArtMapping.Gather, ArtMapping.Hit, ArtMapping.HitHeavy, ArtMapping.Carry,
            ArtMapping.KnockDown, ArtMapping.GetUp, ArtMapping.JumpStart, ArtMapping.JumpAir, ArtMapping.JumpLand, ArtMapping.Death, ArtMapping.DeathB,
            ArtMapping.Cheer, ArtMapping.Throw, ArtMapping.PickUp, ArtMapping.Cast, ArtMapping.SitDown, ArtMapping.SitIdle)]
        [TestCase(ArtMapping.DemolitionsNew, ArtMapping.Idle, ArtMapping.IdleLook, ArtMapping.Run, ArtMapping.RunBack, ArtMapping.Walk, ArtMapping.WalkBack, ArtMapping.StrafeL,
            ArtMapping.StrafeR, ArtMapping.Attack, ArtMapping.UseItem, ArtMapping.Gather, ArtMapping.Hit, ArtMapping.HitHeavy, ArtMapping.Carry,
            ArtMapping.KnockDown, ArtMapping.GetUp, ArtMapping.JumpStart, ArtMapping.JumpAir, ArtMapping.JumpLand, ArtMapping.Death, ArtMapping.DeathB,
            ArtMapping.Cheer, ArtMapping.Throw, ArtMapping.PickUp, ArtMapping.Cast, ArtMapping.SitDown, ArtMapping.SitIdle)]
        [TestCase(ArtMapping.BuilderNew, ArtMapping.Idle, ArtMapping.IdleLook, ArtMapping.Run, ArtMapping.RunBack, ArtMapping.Walk, ArtMapping.WalkBack, ArtMapping.StrafeL,
            ArtMapping.StrafeR, ArtMapping.Attack, ArtMapping.UseItem, ArtMapping.Gather, ArtMapping.Hit, ArtMapping.HitHeavy, ArtMapping.Carry,
            ArtMapping.KnockDown, ArtMapping.GetUp, ArtMapping.JumpStart, ArtMapping.JumpAir, ArtMapping.JumpLand, ArtMapping.Death, ArtMapping.DeathB,
            ArtMapping.Cheer, ArtMapping.Throw, ArtMapping.PickUp, ArtMapping.Cast, ArtMapping.SitDown, ArtMapping.SitIdle)]
        [TestCase(ArtMapping.HealerNew, ArtMapping.Idle, ArtMapping.IdleLook, ArtMapping.Run, ArtMapping.RunBack, ArtMapping.Walk, ArtMapping.WalkBack, ArtMapping.StrafeL,
            ArtMapping.StrafeR, ArtMapping.Attack, ArtMapping.Mend, ArtMapping.UseItem, ArtMapping.Gather, ArtMapping.Hit, ArtMapping.HitHeavy, ArtMapping.Carry,
            ArtMapping.KnockDown, ArtMapping.GetUp, ArtMapping.JumpStart, ArtMapping.JumpAir, ArtMapping.JumpLand, ArtMapping.Death, ArtMapping.DeathB,
            ArtMapping.Cheer, ArtMapping.Throw, ArtMapping.PickUp, ArtMapping.Cast, ArtMapping.SitDown, ArtMapping.SitIdle)]
        [TestCase(ArtMapping.YoungKaijuHatchling, JuvenileModel.Idle, JuvenileModel.Walk, JuvenileModel.TurnLeft, JuvenileModel.TurnRight, JuvenileModel.LookAround, JuvenileModel.Roar)]
        [TestCase(ArtMapping.KaijuEggPainted, ArtMapping.Idle, ArtMapping.Shake, EggStory.Crack1, EggStory.Crack2, EggStory.Crack3, EggStory.Burst)]
        [TestCase(ArtMapping.KaijuHatchling, ArtMapping.Idle, ArtMapping.Walk, ArtMapping.Run, ArtMapping.LookAround, ArtMapping.Roar, ArtMapping.Hatch, ArtMapping.Swipe, ArtMapping.Flinch,
            ArtMapping.SlamWindup, ArtMapping.Slam, ArtMapping.Berserk, ArtMapping.KO)]
        [TestCase(ArtMapping.YoungKaijuJuvenile, JuvenileModel.Idle, JuvenileModel.Walk, JuvenileModel.TurnLeft, JuvenileModel.TurnRight, JuvenileModel.LookAround, JuvenileModel.Roar)]
        public void EveryClipTheGameAsksForIsThereAndBinds(string key, params string[] clips)
        {
            ArtEntry e = Entry(key);
            foreach (string name in clips)
            {
                AnimationClip c = e.Clip(name);
                Assert.IsNotNull(c, key + " has no " + name);
                string[] lost = AnimationUtility.GetCurveBindings(c).Select(b => b.path).Distinct().Where(p => p.Length > 0 && e.Model.transform.Find(p) == null).ToArray();
                CollectionAssert.IsEmpty(lost, name + " moves bones the model does not have");
            }
        }

        static ArtEntry Entry(string key)
        {
            ArtEntry e = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalog.AssetPath).Find(key);
            Assert.IsNotNull(e, key + " is not in the art catalog");
            return e;
        }

        GameObject Stand(string key)
        {
            GameObject go = Object.Instantiate(Entry(key).Model);
            _made.Add(go);
            return go;
        }

        /// <summary>The body's points as posed now, world space.</summary>
        Vector3[] Skin(GameObject go, string mesh)
        {
            SkinnedMeshRenderer r = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(x => x.name == mesh);
            var baked = new Mesh();
            _made.Add(baked);
            r.BakeMesh(baked, true);
            Matrix4x4 m = Matrix4x4.TRS(r.transform.position, r.transform.rotation, r.transform.lossyScale);
            return baked.vertices.Select(v => m.MultiplyPoint3x4(v)).ToArray();
        }

        [TestCaseSource(nameof(Keys))]
        public void FeetAreOnTheGroundInEveryClipAndTheHeightIsRight(string key)
        {
            ModelSpec spec = ArtMapping.Spec(key);
            GameObject go = Stand(key);
            // the mesh as built (its rest pose), not the pose the file opens in
            SkinnedMeshRenderer body = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(x => x.name == spec.Meshes[0]);
            Vector3[] rest = body.sharedMesh.vertices.Select(v => body.transform.localToWorldMatrix.MultiplyPoint3x4(v)).ToArray();
            Assert.AreEqual(0f, rest.Min(p => p.y), 0.02f, key + " rest pose feet");
            Assert.AreEqual(spec.Height, rest.Max(p => p.y), 0.05f, key + " height");
            foreach (AnimationClip c in Entry(key).Clips)
            {
                if (c.name == ArtMapping.JumpAir) continue;   // in the air
                float low = float.PositiveInfinity, high = float.NegativeInfinity;
                for (int k = 0; k <= 12; k++)
                {
                    c.SampleAnimation(go, c.length * k / 12f);
                    float y = Skin(go, spec.Meshes[0]).Min(p => p.y);
                    low = Mathf.Min(low, y);
                    high = Mathf.Max(high, y);
                }
                Debug.Log($"[NewModels] {key} {c.name}: lowest point {low:F3} to {high:F3} u");
                Assert.That(low, Is.InRange(-0.05f, 0.05f), key + " " + c.name + ": the lowest point of the clip");
            }
        }

        /// <summary>The engine draws a curve through the frames of a clip: a fist that stops dead on the ground can be right on every frame and
        /// still go through the ground between two of them. So: every quarter of a frame, at the size the game draws.</summary>
        [TestCase(ArtMapping.KaijuHatchling)]
        [TestCase(ArtMapping.YoungKaijuJuvenile)]
        [TestCase(ArtMapping.KaijuAdult)]
        public void NoKaijuGoesIntoTheGroundBetweenTwoFrames(string key)
        {
            ModelSpec spec = ArtMapping.Spec(key);
            float size = key == ArtMapping.KaijuHatchling ? ArtMapping.HatchlingHeight / spec.Height : 1f;
            GameObject go = Stand(key);
            SkinnedMeshRenderer r = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(x => x.name == spec.Meshes[0]);
            var baked = new Mesh();
            _made.Add(baked);
            var points = new List<Vector3>();
            var under = new List<string>();
            foreach (AnimationClip c in Entry(key).Clips)
            {
                float low = float.PositiveInfinity, when = 0f;
                int steps = Mathf.CeilToInt(c.length * 120f);
                for (int k = 0; k <= steps; k++)
                {
                    float t = Mathf.Min(k / 120f, c.length);
                    c.SampleAnimation(go, t);
                    r.BakeMesh(baked, true);
                    baked.GetVertices(points);
                    Matrix4x4 m = Matrix4x4.TRS(r.transform.position, r.transform.rotation, r.transform.lossyScale);
                    for (int i = 0; i < points.Count; i++)
                    {
                        float y = (m.m10 * points[i].x + m.m11 * points[i].y + m.m12 * points[i].z + m.m13) * size;
                        if (y < low) { low = y; when = t; }
                    }
                }
                Debug.Log($"[NewModels] {key} {c.name}, every quarter frame: lowest point {low:F3} u at {when:F3} s");
                if (low < -0.05f) under.Add($"{c.name} {low:F3} u at {when:F3} s");
            }
            Assert.IsEmpty(under, key + " goes into the ground");
        }

        [TestCaseSource(nameof(Keys))]
        public void TheFaceLeads(string key)
        {
            ModelSpec spec = ArtMapping.Spec(key);
            GameObject go = Stand(key);
            Entry(key).Clip(ArtMapping.Idle).SampleAnimation(go, 0f);
            bool fighter = spec.Kind == ArtKind.Character;
            Transform foot = Find(go, fighter ? "foot.l" : "Foot_L"), toe = Find(go, fighter ? "toes.l" : "Toe_L"), left = Find(go, fighter ? "upperarm.l" : "UArm_L"), right = Find(go, fighter ? "upperarm.r" : "UArm_R");
            Vector3 ahead = toe.position - foot.position;
            ahead.y = 0f;
            // the game adds ArtYawDeg, then turns model +Z to the facing
            Vector3 drawn = Quaternion.Euler(0f, spec.ArtYawDeg, 0f) * ahead.normalized;
            Assert.Greater(drawn.z, 0.7f, key + " toes point " + drawn);
            Vector3 side = Quaternion.Euler(0f, spec.ArtYawDeg, 0f) * (right.position - left.position);
            Assert.Greater(side.x, 0f, key + ": the right arm is on the right (not mirrored)");
        }

        static Transform Find(GameObject go, string name)
        {
            Transform t = go.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
            Assert.IsNotNull(t, go.name + " has no " + name);
            return t;
        }

        [TestCaseSource(nameof(NewFighters))]
        public void TheWeaponIsFurthestForwardAtTheHit(string key)
        {
            FeelClip hit = HitOf(key);
            Assert.IsNotNull(hit);
            GameObject go = Stand(key);
            AnimationClip c = Entry(key).Clip(SwingOf(key));
            Assert.That(c.length - hit.DoneAt, Is.GreaterThan(-1.0 / 60), "inside the clip");
            if (c.length - hit.DoneAt > 0.07)
            {
                // Her clip is as long as the pause between two swings, and the follow-through is over sooner: by then the weapon has to be
                // most of the way back to guard, and the ease into the stance does the rest.
                WeaponTip tip = go.GetComponentInChildren<WeaponTip>(true);
                Vector3 Tip(float t) { c.SampleAnimation(go, t); return Find(go, tip.Bone).TransformPoint(tip.Local); }
                Vector3 guard = Tip(c.length);
                float away = Vector3.Distance(Tip((float)hit.HitAt), guard), left = Vector3.Distance(Tip((float)hit.DoneAt), guard);
                Debug.Log($"[NewModels] {key}: at the end of the follow-through the weapon is {left:F2} of {away:F2} u from guard");
                Assert.Less(left, away * 0.4f, "nearly back on guard");
            }
            float Reach(float t)
            {
                c.SampleAnimation(go, t);
                return Skin(go, key + "_LOD0").Max(p => -p.z);   // the art faces -Z before ArtYawDeg
            }
            float best = 0f, at = 0f;
            for (float t = 0f; t <= c.length; t += 1f / 60f)
            {
                float r = Reach(t);
                if (r > best) { best = r; at = t; }
            }
            float now = Reach((float)hit.HitAt), held = Reach((float)hit.HoldAt);
            Debug.Log($"[NewModels] {key} swing: reach {held:F2} held, {now:F2} at the hit, best {best:F2} at {at:F3} s");
            Assert.Greater(now, best * 0.95f, "at the hit the weapon is out");
            Assert.Greater(now, held + 0.4f, "and it came a long way");
        }

        /// <summary>The game follows one point of the weapon (reach, swing trail, travel). It has to be on the weapon.</summary>
        [TestCaseSource(nameof(Fighters))]
        public void TheWeaponPointIsOnTheWeapon(string key)
        {
            GameObject go = Stand(key);
            WeaponTip tip = go.GetComponentInChildren<WeaponTip>(true);
            Assert.IsNotNull(tip, key);
            Assert.Greater(tip.Distance, 0.2f, key + " holds a weapon");
            AnimationClip idle = Entry(key).Clip(ArtMapping.Idle);
            Assert.IsNotNull(idle, key + " idle");
            idle.SampleAnimation(go, 0f);
            Vector3 at = Find(go, tip.Bone).TransformPoint(tip.Local);
            float near = float.MaxValue;
            foreach (SkinnedMeshRenderer r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (Vector3 v in Skin(go, r.name)) near = Mathf.Min(near, Vector3.Distance(v, at));
            Debug.Log($"[NewModels] {key}: weapon point {tip.Local.ToString("F2")} from {tip.Bone}, {near:F3} u from the drawn model");
            Assert.Less(near, 0.05f, key + ": the weapon point floats beside the weapon");
        }

        [TestCaseSource(nameof(NewFighters))]
        public void TheWeaponTravelsIntoTheHitAndOutOfIt(string key)
        {
            FeelClip hit = HitOf(key);
            GameObject go = Stand(key);
            WeaponTip tip = go.GetComponentInChildren<WeaponTip>(true);
            Transform hand = Find(go, tip.Bone);
            AnimationClip c = Entry(key).Clip(SwingOf(key));
            Vector3 At(double t)
            {
                c.SampleAnimation(go, (float)t);
                return hand.TransformPoint(tip.Local);
            }
            Vector3 struck = At(hit.HitAt);
            float into = Vector3.Distance(At(hit.HoldAt), struck), after = 0f;
            for (double t = hit.HitAt; t <= hit.DoneAt; t += 1.0 / 60) after = Mathf.Max(after, Vector3.Distance(At(t), struck));
            Debug.Log($"[NewModels] {key} weapon travels {into:F2} u into the hit, {after:F2} u after it");
            // the Farmer's is a poke: her staff goes straight out, 1.4 u, where the others come round in an arc
            Assert.Greater(into, key == ArtMapping.FarmerNew ? 1.2f : 1.8f, "a big swing");
            Assert.Greater(after, 1f, "and he pulls it back");
        }

        [Test]
        public void SwingingArmsTakeTheScarfAndTopknotAndLeaveTheBeltClothToTheLegs()
        {
            GameObject go = Stand(ArtMapping.WarriorNew);
            Transform spine = Find(go, "spine");
            foreach (string up in new[] { "chest", "neck", "head", "Knot1", "Knot2", "Scarf1", "Scarf2", "Scarf3", "ShoulderPad.L", "ShoulderPad.R", "ArmHalf.L", "ArmHalf.R", "hand.r", "handslot.r", "handslot.l", "Eye.L", "LidUp.R", "LidLow.L" })
                Assert.IsTrue(Find(go, up).IsChildOf(spine), up + " moves with the upper body");
            foreach (string down in new[] { "hips", "upperleg.l", "foot.r", "toes.l", "TabF1", "TabF2", "TabB1", "TabB2", "Pouch.L", "Pouch.R" })
                Assert.IsFalse(Find(go, down).IsChildOf(spine), down + " stays with the legs");
        }

        /// <summary>Hair, scarf, beard and belt cloth were given their swing when the clips were made. If the import dropped those
        /// curves they would hang stiff.</summary>
        [TestCase(ArtMapping.WarriorNew, ArtMapping.Run, "Knot1", "Knot2", "Scarf1", "Scarf2", "Scarf3", "TabF1", "TabF2", "TabB1", "TabB2")]
        [TestCase(ArtMapping.WarriorNew, ArtMapping.AttackSlice, "Knot1", "Knot2", "Scarf1", "Scarf2", "Scarf3", "TabF1", "TabB1")]
        [TestCase(ArtMapping.WarriorNew, ArtMapping.StrafeL, "Knot1", "Scarf2", "TabF1", "TabB1")]
        [TestCase(ArtMapping.FarmerNew, ArtMapping.Run, "Knot1", "Knot2", "Curl.L", "Curl.R", "Pack", "Sprout")]
        [TestCase(ArtMapping.FarmerNew, ArtMapping.Attack2HSlice, "Knot1", "Knot2", "Curl.L", "Curl.R", "Pack", "Sprout")]
        [TestCase(ArtMapping.FarmerNew, ArtMapping.StrafeL, "Knot2", "Curl.L", "Sprout")]
        [TestCase(ArtMapping.DemolitionsNew, ArtMapping.Run, "Tail1.L", "Tail1.R", "Tail2.L", "Tail2.R", "Pack", "Fuse", "Flap.L")]
        [TestCase(ArtMapping.DemolitionsNew, ArtMapping.Attack, "Tail1.L", "Tail1.R", "Tail2.L", "Tail2.R", "Pack", "Fuse", "Flap.L")]
        [TestCase(ArtMapping.DemolitionsNew, ArtMapping.StrafeL, "Tail1.L", "Tail2.R", "Fuse")]
        [TestCase(ArtMapping.BuilderNew, ArtMapping.Run, "Stache.L", "Stache.R", "Pack", "Ladder", "ApronF1.L", "ApronF1.R", "ApronF2.L", "ApronF2.R", "ApronB1", "ApronB2")]
        [TestCase(ArtMapping.BuilderNew, ArtMapping.Attack, "Stache.L", "Stache.R", "Pack", "Ladder", "ApronF1.L", "ApronF2.R", "ApronB1", "ApronB2")]
        [TestCase(ArtMapping.BuilderNew, ArtMapping.StrafeL, "Ladder", "ApronF1.L", "ApronF1.R", "ApronB1")]
        [TestCase(ArtMapping.HealerNew, ArtMapping.Run, "ToolRing", "ToolLantern", "Braid1", "Braid2", "Ribbon.L", "Ribbon.R", "TabF1", "TabF2", "SkB1", "SkB2", "SkF1.L", "SkF1.R", "SkF2.L", "SkF2.R", "Pouch.L", "Pouch.R")]
        [TestCase(ArtMapping.HealerNew, ArtMapping.Attack, "ToolRing", "ToolLantern", "Braid1", "Braid2", "Ribbon.L", "Ribbon.R", "TabF1", "SkB1", "SkF1.L", "SkF1.R")]
        [TestCase(ArtMapping.HealerNew, ArtMapping.Mend, "ToolRing", "ToolLantern", "Braid1", "Braid2", "Ribbon.L", "Ribbon.R")]
        [TestCase(ArtMapping.HealerNew, ArtMapping.StrafeL, "ToolRing", "Braid1", "Ribbon.L", "TabF1", "SkF1.R")]
        [TestCase(ArtMapping.MinerNew, ArtMapping.Run, "BeardTip", "BeardEnd")]
        [TestCase(ArtMapping.MinerNew, ArtMapping.Attack2HChop, "BeardTip", "BeardEnd", "BeardSide.L", "BeardSide.R")]
        public void LoosePartsMoveInTheClips(string key, string clip, params string[] bones)
        {
            GameObject go = Stand(key);
            AnimationClip c = Entry(key).Clip(clip);
            foreach (string b in bones)
            {
                Transform t = Find(go, b);
                c.SampleAnimation(go, 0f);
                Quaternion first = t.localRotation;
                float most = 0f;
                for (int k = 1; k <= 24; k++)
                {
                    c.SampleAnimation(go, c.length * k / 24f);
                    most = Mathf.Max(most, Quaternion.Angle(first, t.localRotation));
                }
                Debug.Log($"[NewModels] {key} {clip}: {b} swings {most:F1} degrees");
                Assert.Greater(most, 0.5f, key + " " + clip + ": " + b + " hangs stiff");
            }
        }

        [Test]
        public void SwingingArmsTakeBeardStrapsHelmetAndPackAndLeaveTheLegs()
        {
            GameObject go = Stand(ArtMapping.MinerNew);
            Transform spine = Find(go, "spine");
            foreach (string up in new[] { "chest", "neck", "head", "BeardTip", "BeardEnd", "BeardSide.L", "BeardSide.R", "Helmet", "Pack", "ShoulderPad.L", "ArmHalf.L", "ArmHalf.R", "hand.r", "handslot.r", "handslot.l" })
                Assert.IsTrue(Find(go, up).IsChildOf(spine), up + " moves with the upper body");
            foreach (string down in new[] { "hips", "upperleg.l", "foot.r", "toes.l", "Pouch.L", "Pouch.R", "LegHalf.L" })
                Assert.IsFalse(Find(go, down).IsChildOf(spine), down + " stays with the legs");
        }

        [TestCase(ArtMapping.FarmerNew, "Knot1", "Knot2", "Curl.L", "Curl.R", "Pack", "Sprout")]
        [TestCase(ArtMapping.DemolitionsNew, "Tail1.L", "Tail1.R", "Tail2.L", "Tail2.R", "Flap.L", "Flap.R", "Pack", "Fuse")]
        [TestCase(ArtMapping.BuilderNew, "Stache.L", "Stache.R", "Pack", "Ladder")]
        [TestCase(ArtMapping.HealerNew, "Braid1", "Braid2", "Ribbon.L", "Ribbon.R", "ToolRing", "ToolLantern", "ShoulderPad.L", "ShoulderPad.R", "Wing.L", "Wing.R", "WingTop.L", "WingTop.R", "WingLow.L", "WingLow.R")]
        public void SwingingArmsTakeHairAndPackAndLeaveBagsAndLegs(string key, params string[] loose)
        {
            GameObject go = Stand(key);
            Transform spine = Find(go, "spine");
            foreach (string up in loose.Concat(new[] { "chest", "neck", "head", "ArmHalf.L", "ArmHalf.R", "hand.r", "handslot.r", "handslot.l", "Eye.L", "LidUp.R", "LidLow.L" }))
                Assert.IsTrue(Find(go, up).IsChildOf(spine), up + " moves with the upper body");
            foreach (string down in new[] { "hips", "upperleg.l", "foot.r", "toes.l", "Pouch.L", "Pouch.R", "LegHalf.L" })
                Assert.IsFalse(Find(go, down).IsChildOf(spine), down + " stays with the legs");
        }

        [Test]
        public void TheBuildersApronHangsFromHisHipsNotFromHisSwingingArms()
        {
            GameObject go = Stand(ArtMapping.BuilderNew);
            Transform spine = Find(go, "spine"), hips = Find(go, "hips");
            foreach (string flap in new[] { "ApronF1.L", "ApronF1.R", "ApronF2.L", "ApronF2.R", "ApronB1", "ApronB2" })
                Assert.IsTrue(Find(go, flap).IsChildOf(hips) && !Find(go, flap).IsChildOf(spine), flap);
        }

        [Test]
        public void TheHealersTabardAndSkirtHangFromHerHips()
        {
            GameObject go = Stand(ArtMapping.HealerNew);
            Transform spine = Find(go, "spine"), hips = Find(go, "hips");
            foreach (string flap in new[] { "TabF1", "TabF2", "SkB1", "SkB2", "SkF1.L", "SkF1.R", "SkF2.L", "SkF2.R" })
                Assert.IsTrue(Find(go, flap).IsChildOf(hips) && !Find(go, flap).IsChildOf(spine), flap);
        }

        /// <summary>A lantern on a chain, in every clip, falls and all: it never goes through the ground.</summary>
        [Test]
        public void TheLanternNeverGoesThroughTheGround()
        {
            GameObject go = Stand(ArtMapping.HealerNew);
            Transform lantern = Find(go, "ToolLantern");
            SkinnedMeshRenderer body = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(x => x.name == "HealerNew_LOD0");
            int bone = Array.IndexOf(body.bones, lantern);
            BoneWeight[] w = body.sharedMesh.boneWeights;
            int[] on = Enumerable.Range(0, w.Length).Where(i => w[i].boneIndex0 == bone && w[i].weight0 > 0.5f).ToArray();
            Assert.Greater(on.Length, 50, "its points");
            foreach (AnimationClip c in Entry(ArtMapping.HealerNew).Clips)
                for (int k = 0; k <= 24; k++)
                {
                    c.SampleAnimation(go, c.length * k / 24f);
                    Vector3[] v = Skin(go, body.name);
                    Assert.Greater(on.Min(i => v[i].y), -0.02f, c.name + " at " + (c.length * k / 24f).ToString("F2") + " s");
                }
        }

        static readonly string[] Wings = { "Wing.L", "WingTop.L", "WingLow.L", "Wing.R", "WingTop.R", "WingLow.R" };

        /// <summary>Which points of a mesh ride on these bones alone.</summary>
        static bool[] Riding(SkinnedMeshRenderer r, params string[] bones)
        {
            var mine = new HashSet<int>(Enumerable.Range(0, r.bones.Length).Where(i => bones.Contains(r.bones[i].name)));
            return r.sharedMesh.boneWeights.Select(w => mine.Contains(w.boneIndex0) && w.weight0 > 0.5f).ToArray();
        }

        /// <summary>From above she is read by her wings: all six leaves are on her full body, her far body, her shadow and the body with the
        /// moving face, as wide and as high, with nearly all of their surface. They are inside those meshes (one draw, one material), so the
        /// outline, the see-through picture, the white of a hit and the shrinking of the knocked out take them along; none is marked "no ink".</summary>
        [Test]
        public void HerWingsAreOnEveryDistanceModel()
        {
            GameObject go = Stand(ArtMapping.HealerNew);
            var full = new Dictionary<string, float>();
            foreach (string part in new[] { "_LOD0", "_LOD1", "_Shadow", "_Near" })
            {
                SkinnedMeshRenderer r = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(x => x.name == ArtMapping.HealerNew + part);
                Matrix4x4 m = r.transform.localToWorldMatrix;
                Vector3[] v = r.sharedMesh.vertices.Select(p => m.MultiplyPoint3x4(p)).ToArray();
                Color32[] code = r.sharedMesh.colors32;
                int[] tri = r.sharedMesh.triangles;
                foreach (string leaf in Wings)
                {
                    bool[] on = Riding(r, leaf);
                    float area = 0f;
                    for (int i = 0; i < tri.Length; i += 3)
                        if (on[tri[i]] && on[tri[i + 1]] && on[tri[i + 2]])
                            area += Vector3.Cross(v[tri[i + 1]] - v[tri[i]], v[tri[i + 2]] - v[tri[i]]).magnitude / 2f;
                    if (part == "_LOD0") full[leaf] = area;
                    Assert.Greater(area, 0.05f, r.name + ": " + leaf);
                    Assert.Greater(area, 0.8f * full[leaf], r.name + ": " + leaf + " has lost its shape");
                }
                bool[] wing = Riding(r, Wings);
                Vector3[] w = v.Where((_, i) => wing[i]).ToArray();
                Assert.Greater(w.Max(p => p.x) - w.Min(p => p.x), 1.75f, r.name + ": from tip to tip");
                Assert.Greater(w.Max(p => p.y), 1.9f, r.name + ": the top leaves stand as high as her hair");
                Assert.IsTrue(Enumerable.Range(0, v.Length).Where(i => wing[i]).All(i => Mathf.RoundToInt(code[i].a / 255f * 8f) == 0), r.name + ": every leaf has its outline");
            }
        }

        /// <summary>Standing, running, falling, lying: no leaf goes into the ground.</summary>
        [Test]
        public void NoWingTipGoesUnderTheGround()
        {
            GameObject go = Stand(ArtMapping.HealerNew);
            SkinnedMeshRenderer body = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(x => x.name == "HealerNew_LOD0");
            bool[] wing = Riding(body, Wings);
            Assert.Greater(wing.Count(x => x), 100, "their points");
            foreach (AnimationClip c in Entry(ArtMapping.HealerNew).Clips)
                for (int k = 0; k <= 30; k++)
                {
                    c.SampleAnimation(go, c.length * k / 30f);
                    Assert.Greater(Skin(go, body.name).Where((_, i) => wing[i]).Min(p => p.y), -0.01f, c.name + " at " + (c.length * k / 30f).ToString("F2") + " s");
                }
        }

        /// <summary>Every clip has keys for both wings, the ones taken from the older fighter and the five falls and heavy hits too.</summary>
        [Test]
        public void HerWingsAreStiffInNoClip()
        {
            GameObject go = Stand(ArtMapping.HealerNew);
            foreach (AnimationClip c in Entry(ArtMapping.HealerNew).Clips)
                foreach (string b in new[] { "Wing.L", "Wing.R" })
                {
                    Transform t = Find(go, b);
                    c.SampleAnimation(go, 0f);
                    Quaternion first = t.localRotation;
                    float most = 0f;
                    for (int k = 1; k <= 24; k++)
                    {
                        c.SampleAnimation(go, c.length * k / 24f);
                        most = Mathf.Max(most, Quaternion.Angle(first, t.localRotation));
                    }
                    Assert.Greater(most, 1f, c.name + ": " + b);
                }
        }

        /// <summary>The wings came inside the files she already had: the same five meshes and the same two pictures at the same sizes are all
        /// that is loaded for her, so a match starts no later. The third one, Back, is the small mask of -clearKnot (every fighter has one).</summary>
        [Test]
        public void TheWingsBringNothingNewToLoad()
        {
            CollectionAssert.AreEquivalent(new[] { "HealerNew_Back.png", "HealerNew_Base.png", "HealerNew_FaceBase.png" },
                System.IO.Directory.GetFiles("Assets/_Game/Art/HealerNew/Resources", "*", System.IO.SearchOption.AllDirectories).Where(f => !f.EndsWith(".meta", StringComparison.Ordinal)).Select(System.IO.Path.GetFileName));
            Assert.AreEqual(5, Entry(ArtMapping.HealerNew).Model.GetComponentsInChildren<Renderer>(true).Length);
            foreach (string p in new[] { "Base", "FaceBase" })
            {
                var hers = new Texture2D(2, 2);
                var his = new Texture2D(2, 2);
                _made.Add(hers);
                _made.Add(his);
                Assert.IsTrue(hers.LoadImage(System.IO.File.ReadAllBytes($"Assets/_Game/Art/HealerNew/Resources/HealerNew/HealerNew_{p}.png")));
                Assert.IsTrue(his.LoadImage(System.IO.File.ReadAllBytes($"Assets/_Game/Art/BuilderNew/Resources/BuilderNew/BuilderNew_{p}.png")));
                Assert.AreEqual((his.width, his.height), (hers.width, hers.height), p);
            }
        }

        /// <summary>What stays the same in both teams: the lime of the Farmer's tank and seeds and of the Builder's mallet stone, the green of the keg, the Healer's lime gems and green wings, her brown skin and
        /// her cream lantern. No pixel of those
        /// colours may carry the team mark.</summary>
        [TestCase(ArtMapping.FarmerNew, 60f, 110f, 20000)]
        [TestCase(ArtMapping.DemolitionsNew, 140f, 166f, 20000)]
        [TestCase(ArtMapping.BuilderNew, 60f, 110f, 2000)]
        [TestCase(ArtMapping.HealerNew, 60f, 110f, 20000)]
        [TestCase(ArtMapping.HealerNew, 110f, 166f, 4000)]
        [TestCase(ArtMapping.HealerNew, 12f, 58f, 100000)]
        public void LimeAndKegGreenBelongToNoTeam(string key, float hueFrom, float hueTo, int atLeast)
        {
            var t = new Texture2D(2, 2);
            _made.Add(t);
            Assert.IsTrue(t.LoadImage(System.IO.File.ReadAllBytes($"Assets/_Game/Art/{key}/Resources/{key}/{key}_Base.png")));
            int kept = 0, marked = 0;
            foreach (Color32 p in t.GetPixels32())
            {
                Color.RGBToHSV(p, out float h, out float sat, out float v);
                if (h * 360f < hueFrom || h * 360f > hueTo || sat < 0.35f || v < 0.15f) continue;
                if (p.a == 0) kept++; else marked++;
            }
            Debug.Log($"[NewModels] {key}: {kept} pixels of its own green, {marked} of them marked as the team's");
            Assert.Greater(kept, atLeast);
            Assert.AreEqual(0, marked);
        }

        [Test]
        public void TheAnimatorFindsEveryBoneItUses()
        {
            foreach (string key in NewFighters)
            {
                GameObject go = Stand(key);
                foreach (string b in new[] { "hips", "spine", "chest", "head", "upperarm.l", "upperarm.r", "lowerarm.l", "lowerarm.r", "hand.l", "hand.r",
                             "handslot.l", "handslot.r", "toes.l", "toes.r" }) Find(go, b);
            }
            foreach (YoungKaijuBody body in Enum.GetValues(typeof(YoungKaijuBody)))
            {
                GameObject k = Stand(JuvenileModel.KeyOf(body));
                foreach (string b in new[] { JuvenileModel.Head, JuvenileModel.Neck, JuvenileModel.FootLeft, JuvenileModel.FootRight }) Find(k, b);
            }
        }

        // --------------------------------------------------------------------------------------- materials and budgets

        [TestCaseSource(nameof(Keys))]
        public void ThePictureTheOutlineAndTheTeamColoursAreOn(string key)
        {
            ModelSpec spec = ArtMapping.Spec(key);
            Material a = spec.Kind == ArtKind.Kaiju ? ArtMaterials.ForGlow(spec, JuvenileModel.Glow) : ArtMaterials.ForTeam(spec, TeamId.Azure);
            Assert.IsTrue(a.IsKeywordEnabled(ArtMaterials.BaseMapKeyword));
            Assert.IsNotNull(a.GetTexture("_BaseMap"), key + " picture");
            Assert.IsTrue(a.GetShaderPassEnabled("SRPDefaultUnlit"), "outline pass");
            Assert.Greater(a.GetFloat("_OutlinePx"), 0f);
            foreach (Renderer r in Stand(key).GetComponentsInChildren<Renderer>(true))
                foreach (Material m in r.sharedMaterials) Assert.IsNotNull(m, r.name + " has a missing material");
            if (spec.Kind == ArtKind.Kaiju) return;
            Material c = ArtMaterials.ForTeam(spec, TeamId.Crimson);
            Assert.AreNotEqual(a.GetColor("_TeamCloth"), c.GetColor("_TeamCloth"), "the shirt shows the team");
            Assert.AreNotEqual(a.GetColor("_OutlineColor"), c.GetColor("_OutlineColor"), "so does the outline");
        }

        [TestCaseSource(nameof(NewFighters))]
        public void TheTeamClothIsMarkedInThePicture(string key)
        {
            var t = new Texture2D(2, 2);
            _made.Add(t);
            Assert.IsTrue(t.LoadImage(System.IO.File.ReadAllBytes($"Assets/_Game/Art/{key}/Resources/{key}/{key}_Base.png")));
            int team = 0, glow = 0, other = 0;
            foreach (Color32 p in t.GetPixels32()) { if (p.a == 128) team++; else if (p.a == 255) glow++; else if (p.a != 0) other++; }
            Debug.Log($"[NewModels] {key}: team cloth {team}, team glow {glow} of {t.width * t.height} pixels");
            Assert.Greater(team, 30000);
            Assert.AreEqual(0, other, "only 0 (fixed), 128 (team cloth) and 255 (team glow)");
            if (key == ArtMapping.WarriorNew) Assert.Greater(glow, 10000, "his blade, gems and shield stone glow in the team's colour");
            else Assert.AreEqual(0, glow, "the shader turns the red Miner's crystals red (ArtMaterials.RedCrystals), the lime of the Farmer and the Builder is the same in both teams, and nothing on the Demolitions Expert glows");
        }

        /// <summary>What the two removed test models were checked for, now on the fighters that are in the game.</summary>
        [TestCaseSource(nameof(NewFighters))]
        public void EveryBodyHasAPictureLayoutAndEveryPointHangsOnABone(string key)
        {
            ModelSpec spec = ArtMapping.Spec(key);
            SkinnedMeshRenderer[] bodies = Entry(key).Model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (string name in spec.Meshes)
            {
                SkinnedMeshRenderer r = bodies.FirstOrDefault(b => b.name == name);
                Assert.IsNotNull(r, name);
                Assert.IsTrue(r.sharedMesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0), name + " has no picture layout");
                Assert.AreEqual(0, r.sharedMesh.GetBonesPerVertex().ToArray().Count(b => b == 0), name + ": points on no bone");
            }
            var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(ArtMaterials.BaseMapOf(spec)));
            Assert.IsTrue(ti.DoesSourceTextureHaveAlpha(), "the team cloth is marked in the picture's alpha");
        }

        /// <summary>Two test models came from a model maker the owner does not want in this game. They and their pictures stay out.</summary>
        [Test]
        public void TheTwoGeneratedTestModelsAreGone()
        {
            foreach (string key in new[] { "WarriorTex", "BuilderTex" })
            {
                Assert.IsNull(ArtMapping.Spec(key), key);
                Assert.IsNull(Resources.Load<Texture2D>(key + "/" + key + "_Base"), key + "'s picture");
                Assert.IsFalse(System.IO.Directory.Exists("Assets/_Game/Art/Characters/" + key), key + "'s folder");
            }
        }

        [TestCaseSource(nameof(Keys))]
        public void TrianglesAndPictureAreWithinTheLimits(string key)
        {
            ModelSpec spec = ArtMapping.Spec(key);
            bool kaiju = spec.Kind == ArtKind.Kaiju, wings = key == ArtMapping.HealerNew;
            var limit = new[] { kaiju ? FighterLod.KaijuLod0Triangles : FighterLod.Lod0Triangles, wings ? FighterLod.WingedLod1Triangles : FighterLod.Lod1Triangles,
                kaiju ? FighterLod.KaijuShadowTriangles : wings ? FighterLod.WingedShadowTriangles : FighterLod.ShadowTriangles,
                FighterLod.NearTriangles, FighterLod.FaceTriangles };
            foreach (SkinnedMeshRenderer r in Entry(key).Model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int i = Array.IndexOf(spec.Meshes, r.name), tris = (int)(r.sharedMesh.GetIndexCount(0) / 3);
                Assert.LessOrEqual(tris, limit[i], r.name);
                Assert.Greater(tris, 0, r.name + " is empty: nobody is drawn with it");
                Assert.AreEqual(r.sharedMesh.vertexCount, r.sharedMesh.GetBonesPerVertex().Length, r.name + ": every point hangs on bones");
                Assert.AreEqual(1, r.sharedMesh.subMeshCount, r.name + " is one draw");
                Assert.LessOrEqual(r.sharedMesh.GetBonesPerVertex().ToArray().Max(b => (int)b), 4, r.name + " bones a point");
            }
            Texture2D t = ArtMaterials.BaseMapOf(spec);
            Assert.IsNotNull(t);
            Assert.LessOrEqual(Mathf.Max(t.width, t.height), kaiju ? ArtImportPostprocessor.KaijuSkinMax : ArtImportPostprocessor.BaseMapMax);
            Assert.Greater(t.mipmapCount, 1);
            Assert.IsFalse(t.isReadable);
            var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t));
            Assert.AreEqual(!kaiju ? TextureImporterFormat.DXT5 : spec.GlowMap != null ? TextureImporterFormat.BC7 : TextureImporterFormat.DXT1, ti.GetPlatformTextureSettings("Standalone").format, "at most 1 byte a pixel on desktop");
            Assert.AreEqual(kaiju ? ArtImportPostprocessor.KaijuCloseGroup : "", ti.mipmapLimitGroupName ?? "");
        }

        [TestCaseSource(nameof(NewFighters))]
        public void TheWalkAndRunSpeedsAreHisOwn(string key)
        {
            string file = ClassStrides.SourceOf(ArtMapping.Spec(key).ClipSource);
            Assert.IsTrue(ClassStrides.Covers(file));
            foreach (string c in new[] { ArtMapping.Run, ArtMapping.RunBack, ArtMapping.Walk, ArtMapping.WalkBack, ArtMapping.StrafeL, ArtMapping.StrafeR })
            {
                Assert.IsTrue(ClassStrides.TryGet(file, c, out ClassStrides.Row row), c);
                Assert.AreEqual(Entry(key).Clip(c).length, row.Length, 1f / 60f, c + " length");
            }
        }

        /// <summary>The game moves the body at the row's speed while the clip plays, so a planted sole has to run backward at that same speed.
        /// Measured the way the row was: the left toe box, over the frames its lowest point is within 2 cm of the ground.
        /// A side step goes 60 degrees to his side; the game turns the legs on from there.</summary>
        [Test]
        public void AFootOnTheGroundDoesNotSlide([ValueSource(nameof(NewFighters))] string key, [Values(ArtMapping.Run, ArtMapping.RunBack, ArtMapping.Walk, ArtMapping.WalkBack, ArtMapping.StrafeL, ArtMapping.StrafeR)] string clip)
        {
            Assert.IsTrue(ClassStrides.TryGet(ClassStrides.SourceOf(ArtMapping.Spec(key).ClipSource), clip, out ClassStrides.Row row));
            GameObject go = Stand(key);
            AnimationClip c = Entry(key).Clip(clip);
            SkinnedMeshRenderer body = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(x => x.name == key + "_LOD0");
            int toes = Array.FindIndex(body.bones, b => b.name == "toes.l");
            BoneWeight[] w = body.sharedMesh.boneWeights;
            int[] sole = Enumerable.Range(0, w.Length).Where(i => w[i].boneIndex0 == toes && w[i].weight0 > 0.5f).ToArray();
            // Enough of the boot to find its lowest point and follow it. The floor was 50, a round number for the first models; the
            // present files have 50 (Miner) and 48 (Warrior) toe box points, 10 and 11 of them on the sole, counted in both files.
            Assert.Greater(sole.Length, 40, "the left toe box");
            int n = Mathf.RoundToInt(c.length * 60f);
            float[] low = new float[n], ahead = new float[n];
            float side = (clip == ArtMapping.StrafeL ? 60f : clip == ArtMapping.StrafeR ? -60f : 0f) * Mathf.Deg2Rad;
            for (int k = 0; k < n; k++)
            {
                c.SampleAnimation(go, k / 60f);
                Vector3[] v = Skin(go, body.name);
                low[k] = sole.Min(i => v[i].y);
                ahead[k] = sole.Average(i => v[i].z * Mathf.Cos(side) - v[i].x * Mathf.Sin(side));   // the art faces -Z, his left is +X: a planted foot drifts toward +Z as he runs ahead
            }
            float ground = low.Min() + 0.02f, moved = 0f;
            int frames = 0;
            for (int k = 0; k < n; k++)
            {
                int next = (k + 1) % n;
                if (low[k] >= ground || low[next] >= ground) continue;
                moved += ahead[next] - ahead[k];
                frames++;
            }
            Assert.Greater(frames, 2, "the foot is planted for a while");
            float speed = (clip == ArtMapping.WalkBack || clip == ArtMapping.RunBack ? -1f : 1f) * moved / frames * 60f;
            Debug.Log($"[NewModels] {key} {clip}: the planted sole runs back at {speed:F2} u/s, the row says {row.GroundSpeed:F2}");
            Assert.AreEqual(row.GroundSpeed, speed, row.GroundSpeed * 0.1f, "the foot slides");
        }

        /// <summary>The same foot in the world: the body moves at the class's speed in a sandbox match, the clip is turned by the ground covered
        /// (Locomotion.Advance, the game's own step), and a foot that is down has to stay where it is. At today's speed and 1.15 times it.</summary>
        [Test]
        public void AStandingFootStaysPutAtTodaysSpeedAndFifteenPercentFaster([ValueSource(nameof(NewFighters))] string key, [Values(1.0, 1.15)] double pace)
        {
            GameConfig cfg = GameConfig.CreateDefault();
            DemoRules.ApplySandbox(cfg);
            double speed = cfg.Class(ClassOf(key)).MoveSpeed * pace;
            Assert.Less(speed, FootPlant.MaxSpeed, "past this the feet are let go as in a dodge");
            Assert.IsTrue(ClassStrides.TryGet(ClassStrides.SourceOf(ArtMapping.Spec(key).ClipSource), ArtMapping.Run, out ClassStrides.Row row));
            Assert.Less(speed / row.GroundSpeed, Locomotion.MaxRate, "the legs can turn this fast");
            GameObject go = Stand(key);
            AnimationClip c = Entry(key).Clip(ArtMapping.Run);
            SkinnedMeshRenderer body = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(x => x.name == key + "_LOD0");
            int toes = Array.FindIndex(body.bones, b => b.name == "toes.l");
            BoneWeight[] w = body.sharedMesh.boneWeights;
            int[] sole = Enumerable.Range(0, w.Length).Where(i => w[i].boneIndex0 == toes && w[i].weight0 > 0.5f).ToArray();
            const double dt = 1.0 / 120;
            double phase = 0, walked = 0;
            var low = new List<float>();
            var ahead = new List<float>();
            for (int k = 0; k < 120; k++)
            {
                c.SampleAnimation(go, (float)(phase * c.length));
                Vector3[] v = Skin(go, body.name);
                low.Add(sole.Min(i => v[i].y));
                ahead.Add(sole.Average(i => v[i].z) - (float)walked);   // the art faces -Z, so that is the way he runs
                walked += speed * dt;
                phase = Locomotion.Advance(phase, speed * dt, row.GroundSpeed * row.Length, row.Length, dt);
            }
            float ground = low.Min() + 0.02f, most = 0f, start = 0f;
            int steps = 0;
            for (int k = 1; k < low.Count; k++)
            {
                if (low[k] >= ground) continue;
                if (low[k - 1] >= ground) { start = ahead[k]; steps++; }
                if (steps > 0) most = Mathf.Max(most, Mathf.Abs(ahead[k] - start));
            }
            Debug.Log($"[NewModels] {key} at {speed:F2} u/s: {steps} steps in a second, a standing foot moves {most * 100f:F1} cm at most");
            Assert.Greater(steps, 1, "it ran");
            Assert.Less(most, key == ArtMapping.BuilderNew || key == ArtMapping.HealerNew ? 0.015f : 0.04f, "the foot slides");   // the new Farmer and Demolitions Expert: 1.1 to 1.3 cm at both speeds
        }

        // --------------------------------------------------------------------------------------------- the moving face

        ModelView View(string key)
        {
            var m = new ModelView(Entry(key), null, "face test " + key);
            _views.Add(m);
            m.SetMaterial(ArtMaterials.ForTeam(m.Spec, TeamId.Azure));
            m.BeginPose();
            m.Pose(ArtMapping.Idle, 0f, 1f, true);
            m.Evaluate(true);
            return m;
        }

        static string Drawn(ModelView m) => string.Join(" ", m.Renderers.Where(r => r.enabled && FighterLod.RoleOf(r.name) != FighterLod.Role.Shadow).Select(r => FighterLod.RoleOf(r.name).ToString()).OrderBy(x => x));

        [TestCaseSource(nameof(NewFighters))]
        public void TheMovingFaceTakesThePlaceOfThePaintedOneCloseBy(string key)
        {
            ModelView m = View(key);
            Assert.IsTrue(m.HasLiveFace, key);
            Assert.AreEqual("Lod0", Drawn(m), "off: the plain body");
            m.SetLiveFace(true);
            Assert.AreEqual("Face Near", Drawn(m));
            m.SetLod(1);
            Assert.AreEqual("Lod1", Drawn(m), "far off there is no moving face");
            m.SetLod(0);
            Assert.AreEqual("Face Near", Drawn(m));
            m.SetLiveFace(false);
            Assert.AreEqual("Lod0", Drawn(m));
        }

        [Test]
        public void ModelsWithoutAMovingFaceAreDrawnAsBefore()
        {
            ModelView m = View(ArtMapping.Farmer);
            Assert.IsFalse(m.HasLiveFace);
            string before = Drawn(m);
            m.SetLiveFace(true);
            m.PoseFace(new FacePose { Upper = 1f });
            Assert.IsFalse(m.LiveFaceOn);
            Assert.AreEqual(before, Drawn(m));
        }

        [TestCaseSource(nameof(NewFighters))]
        public void TheFaceHasItsOwnPictureAndTheTeamsColours(string key)
        {
            ModelView m = View(key);
            Renderer face = m.Renderers.First(r => FighterLod.RoleOf(r.name) == FighterLod.Role.Face), near = m.Renderers.First(r => FighterLod.RoleOf(r.name) == FighterLod.Role.Near);
            Material own = face.sharedMaterial, body = near.sharedMaterial;
            Assert.AreEqual(key + "_FaceBase", own.GetTexture("_BaseMap").name);
            Assert.AreEqual(key + "_Base", body.GetTexture("_BaseMap").name);
            Assert.AreEqual(body.GetColor("_OutlineColor"), own.GetColor("_OutlineColor"));
            Assert.IsTrue(own.IsKeywordEnabled(ArtMaterials.BaseMapKeyword));
            var t = (Texture2D)own.GetTexture("_BaseMap");
            Assert.LessOrEqual(Mathf.Max(t.width, t.height), LiveFaceSpec.PictureMax);
            Assert.AreEqual(TextureImporterFormat.DXT5, ((TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t))).GetPlatformTextureSettings("Standalone").format);
        }

        [TestCaseSource(nameof(NewFighters))]
        public void EyesAndLidsAreInTheFaceAndCarryNoInk(string key)
        {
            SkinnedMeshRenderer face = Entry(key).Model.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == key + "_Face");
            BoneWeight[] w = face.sharedMesh.boneWeights;
            Color[] colours = face.sharedMesh.colors;
            var points = new int[FaceRig.Names.Length];
            for (int i = 0; i < w.Length; i++)
            {
                int part = Array.IndexOf(FaceRig.Names, face.bones[w[i].boneIndex0].name);
                if (part < 0) continue;
                points[part]++;
                Assert.AreEqual(3, Mathf.RoundToInt(colours[i].a * 8f), face.bones[w[i].boneIndex0].name + " would draw an outline");
            }
            for (int k = 0; k < points.Length; k++) Assert.Greater(points[k], 10, FaceRig.Names[k] + " moves part of the face");
            foreach (string shape in new[] { LiveFaceSpec.EffortShape, LiveFaceSpec.HurtShape, LiveFaceSpec.CheerShape })
                Assert.IsTrue(Enumerable.Range(0, face.sharedMesh.blendShapeCount).Any(i => face.sharedMesh.GetBlendShapeName(i).EndsWith(shape)), key + " has the expression " + shape);
        }

        [TestCaseSource(nameof(NewFighters))]
        public void LidsCloseEyesTurnAndExpressionsMoveTheFace(string key)
        {
            ModelView m = View(key);
            m.SetLiveFace(true);
            GameObject go = m.Root;
            SkinnedMeshRenderer face = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == key + "_Face");
            BoneWeight[] w = face.sharedMesh.boneWeights;
            Vector3 Middle(string bone, in FacePose p)
            {
                m.PoseFace(in p);
                Vector3[] v = Skin(go, face.name);
                Vector3 sum = Vector3.zero;
                int n = 0;
                for (int i = 0; i < v.Length; i++) if (face.bones[w[i].boneIndex0].name == bone) { sum += v[i]; n++; }
                return sum / n;
            }
            // The edge of a lid that people see: its points furthest ahead with the eye open (the art faces -Z). The middle of the
            // whole shell says little for a lower lid: it is a bowl round the eye, and its back sinks as its front comes up
            // (Miner: front edge 24 mm up, middle 1 to 3 mm; Warrior: 19 mm up, middle 1 to 3 mm; measured in the model files).
            float Edge(string bone, in FacePose p)
            {
                m.PoseFace(default);
                Vector3[] rest = Skin(go, face.name);
                int[] lid = Enumerable.Range(0, rest.Length).Where(i => face.bones[w[i].boneIndex0].name == bone).ToArray();
                float front = lid.Min(i => rest[i].z) + 0.012f;
                int[] edge = lid.Where(i => rest[i].z <= front).ToArray();
                m.PoseFace(in p);
                Vector3[] v = Skin(go, face.name);
                return edge.Average(i => v[i].y);
            }
            FacePose open = default, shut = new FacePose { Upper = 1f, Lower = 1f };
            Assert.Less(Middle("LidUp.L", shut).y, Middle("LidUp.L", open).y - 0.005f, "the upper lid comes down");
            Assert.Greater(Edge("LidLow.R", shut), Edge("LidLow.R", open) + 0.01f, "the lower lid comes up");
            Assert.Less(Edge("LidUp.L", shut), Edge("LidUp.L", open) - 0.03f, "the upper lid's edge comes down over the eye");
            // the art faces -Z before the game turns it round, so his right is -X here
            foreach (string eye in new[] { "Eye.L", "Eye.R" })
            {
                Transform bone = Find(go, eye);
                FaceRig rig = go.GetComponent<FaceRig>();
                int k = Array.IndexOf(FaceRig.Names, eye);
                Vector3 Ahead(in FacePose p) { m.PoseFace(in p); return bone.TransformDirection(Vector3.Cross(rig.Right[k], rig.Up[k])); }
                Vector3 straight = Ahead(default), right = Ahead(new FacePose { LookRight = 15f }), down = Ahead(new FacePose { LookDown = 15f });
                Assert.Less(straight.z, -0.8f, eye + " looks ahead: " + straight);
                Assert.Less(right.x, straight.x - 0.2f, eye + " looks to his right");
                Assert.Less(down.y, straight.y - 0.2f, eye + " looks down");
            }
            m.PoseFace(default);
            Vector3[] still = Skin(go, face.name);
            foreach (FacePose p in new[] { new FacePose { Effort = 1f }, new FacePose { Hurt = 1f }, new FacePose { Cheer = 1f } })
            {
                m.PoseFace(in p);
                Vector3[] now = Skin(go, face.name);
                float most = 0f, height = 0f;
                for (int i = 0; i < now.Length; i++)
                    if (Vector3.Distance(now[i], still[i]) > most) { most = Vector3.Distance(now[i], still[i]); height = still[i].y; }
                Debug.Log($"[NewModels] {key}: an expression moves the face by {most * 1000f:F0} mm at height {height:F2}");
                Assert.That(most, Is.InRange(0.01f, 0.08f), "an expression shows, and nothing flies off");
            }
        }

        [TestCaseSource(nameof(NewFighters))]
        public void NoClipFightsTheGameForTheFace(string key)
        {
            foreach (AnimationClip c in Entry(key).Clips)
            {
                foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(c)) Assert.IsFalse(b.propertyName.StartsWith("blendShape"), c.name + " sets " + b.propertyName);
                GameObject go = Stand(key);
                foreach (string bone in FaceRig.Names)
                {
                    Transform t = Find(go, bone);
                    c.SampleAnimation(go, 0f);
                    Quaternion rest = t.localRotation;
                    c.SampleAnimation(go, c.length * 0.4f);
                    Assert.Less(Quaternion.Angle(rest, t.localRotation), 0.5f, c.name + " moves " + bone);
                }
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void BlinksAreShortUnevenAndNotTogether()
        {
            for (int actor = 0; actor < 6; actor++)
            {
                var starts = new List<double>();
                double shut = 0;
                float last = 0f;
                for (double t = 0; t < 120; t += 1.0 / 120)
                {
                    float b = LiveFaces.Blink(actor, t);
                    Assert.That(b, Is.InRange(0f, 1f));
                    if (b > 0f && last <= 0f) starts.Add(t);
                    if (b > 0f) shut += 1.0 / 120;
                    last = b;
                }
                Assert.That(starts.Count, Is.InRange(24, 36), "about every four seconds");
                for (int i = 1; i < starts.Count; i++) Assert.That(starts[i] - starts[i - 1], Is.InRange(1.95, 6.05), "fighter " + actor);
                Assert.Greater(starts.Zip(starts.Skip(1), (a, b) => b - a).Max() - starts.Zip(starts.Skip(1), (a, b) => b - a).Min(), 1.0, "uneven");
                Assert.Less(shut / starts.Count, 0.25, "a blink is over in a quarter of a second");
            }
            int both = 0;
            for (double t = 0; t < 120; t += 1.0 / 60) if (LiveFaces.Blink(1, t) > 0f && LiveFaces.Blink(2, t) > 0f) both++;
            Assert.Less(both, 60, "two fighters do not blink together");
        }

        [Test]
        public void TheFaceFollowsWhatHappensInTheMatch()
        {
            LiveFaceSpec f = ArtMapping.Spec(ArtMapping.WarriorNew).LiveFace;
            ActorPoseState calm = new ActorPoseState { HitAge = 1e9, ActionAge = 1e9 };
            LiveFaces.Mood After(ActorPoseState s, bool won)
            {
                var m = new LiveFaces.Mood();
                for (int i = 0; i < 30; i++) m.Step(in s, won, 1f / 60f);
                return m;
            }
            FacePose At(LiveFaces.Mood m) => LiveFaces.Pose(f, 3, 1.0, in m);

            Assert.AreEqual(default(LiveFaces.Mood), After(calm, false));
            ActorPoseState swing = calm; swing.ActionKind = 1; swing.ActionAge = 0.2;
            Assert.AreEqual(1f, After(swing, false).Effort);
            Assert.AreEqual(f.Effort.z, At(After(swing, false)).Tilt, 1e-4f);
            Assert.AreEqual(0f, At(After(swing, false)).LookRight, 1e-4f, "eyes on the target");
            swing.ActionAge = 2;
            Assert.AreEqual(0f, After(swing, false).Effort, "over");
            ActorPoseState skill = calm; skill.ActionKind = 2; skill.ActionAge = 0.2;
            Assert.AreEqual(0f, After(skill, false).Effort, "only a swing");
            ActorPoseState hit = calm; hit.HitAge = 0.1; hit.ActionKind = 1; hit.ActionAge = 0.2;
            Assert.AreEqual(1f, After(hit, false).Hurt);
            Assert.AreEqual(0f, After(hit, false).Effort, "a hit wins over a swing");
            Assert.AreEqual(1f, After(calm, true).Cheer);
            ActorPoseState dead = calm; dead.Corpse = true; dead.HitAge = 0.1;
            Assert.AreEqual(1f, At(After(dead, false)).Upper, "eyes shut");
            Assert.AreEqual(0f, After(dead, false).Hurt);
            ActorPoseState turning = calm; turning.YawRate = 400f;
            Assert.AreEqual(LiveFaces.TurnMaxDeg, After(turning, false).Turn, 1e-3f, "looks into the turn");
        }

        [Test]
        public void OnlyTheNearestFewGetAMovingFace()
        {
            float none = float.PositiveInfinity;
            var away = new[] { none, 5f, 11f, 3f, 30f, 7f, 6f };
            var had = new bool[7];
            var next = new bool[7];
            LiveFaces.Choose(away, had, next, LiveFaces.Others);
            CollectionAssert.AreEqual(new[] { false, true, false, true, false, false, true }, next);
            // one who has it keeps it against someone a little closer
            had[5] = true;
            LiveFaces.Choose(away, had, next, LiveFaces.Others);
            CollectionAssert.AreEqual(new[] { false, true, false, true, false, true, false }, next);
            LiveFaces.Choose(away, had, next, 0);
            CollectionAssert.DoesNotContain(next, true, "Low quality: the player alone");
            LiveFaces.Choose(new[] { none, 13f, none, none, none, none, none }, new bool[7], next, LiveFaces.Others);
            CollectionAssert.DoesNotContain(next, true, "too far");
        }
    }
}
