using System;
using System.Collections.Generic;
using System.Linq;
using CriticalMass.Editor.Art;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Demo;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>
    /// The new Miner and the two young kaiju models (Art/_source~/new_models): the switches, the clips the game asks for, feet on
    /// the ground, height, facing, the hit moment, the mask that keeps swinging arms off running legs, materials and budgets.
    /// EditMode. How they look needs a person: NewModelsCapturePlayTests takes the pictures.
    /// </summary>
    public sealed class NewModelsTests
    {
        static readonly string[] Keys = { ArtMapping.MinerNew, ArtMapping.YoungKaijuHatchling, ArtMapping.YoungKaijuJuvenile };

        /// <summary>The model of every class, and the new Miner.</summary>
        static IEnumerable<string> Fighters() =>
            ((ClassId[])Enum.GetValues(typeof(ClassId))).Select(c => ArtMapping.ClassModel(c)).Append(ArtMapping.MinerNew).Distinct();

        readonly List<Object> _made = new List<Object>();

        [OneTimeSetUp]
        public void Catalog() => ArtCatalogBuilder.Build();

        [TearDown]
        public void TearDown()
        {
            ArtMapping.SetNewMinerForTests(null);
            ArtMapping.SetSandboxOnScreen(false);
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
            Assert.AreEqual(ArtMapping.Farmer, ArtMapping.ClassModel(ClassId.Farmer), "nobody else changes");
            ArtMapping.SetNewMinerForTests(false);
            Assert.AreEqual(ArtMapping.Miner, ArtMapping.ClassModel(ClassId.Miner));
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

        // --------------------------------------------------------------------------------------------------- the files

        [TestCase(ArtMapping.MinerNew, ArtMapping.Idle, ArtMapping.IdleLook, ArtMapping.Run, ArtMapping.Walk, ArtMapping.WalkBack, ArtMapping.StrafeL,
            ArtMapping.StrafeR, ArtMapping.Attack2HChop, ArtMapping.UseItem, ArtMapping.Gather, ArtMapping.Hit, ArtMapping.HitHeavy, ArtMapping.Carry,
            ArtMapping.KnockDown, ArtMapping.GetUp, ArtMapping.JumpStart, ArtMapping.JumpAir, ArtMapping.JumpLand, ArtMapping.Death, ArtMapping.DeathB,
            ArtMapping.Cheer, ArtMapping.Throw, ArtMapping.PickUp, ArtMapping.Cast, ArtMapping.SitDown, ArtMapping.SitIdle)]
        [TestCase(ArtMapping.YoungKaijuHatchling, JuvenileModel.Idle, JuvenileModel.Walk, JuvenileModel.TurnLeft, JuvenileModel.TurnRight, JuvenileModel.LookAround, JuvenileModel.Roar)]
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

        [TestCaseSource(nameof(Keys))]
        public void TheFaceLeads(string key)
        {
            ModelSpec spec = ArtMapping.Spec(key);
            GameObject go = Stand(key);
            Entry(key).Clip(ArtMapping.Idle).SampleAnimation(go, 0f);
            bool miner = key == ArtMapping.MinerNew;
            Transform foot = Find(go, miner ? "foot.l" : "Foot_L"), toe = Find(go, miner ? "toes.l" : "Toe_L"), left = Find(go, miner ? "upperarm.l" : "UArm_L"), right = Find(go, miner ? "upperarm.r" : "UArm_R");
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

        [Test]
        public void ThePickIsFurthestForwardAtTheHit()
        {
            FeelClip hit = FeelLook.ClipOf(ArtMapping.Spec(ArtMapping.MinerNew).ClipSource, ArtMapping.Attack2HChop);
            Assert.IsNotNull(hit);
            GameObject go = Stand(ArtMapping.MinerNew);
            AnimationClip c = Entry(ArtMapping.MinerNew).Clip(ArtMapping.Attack2HChop);
            Assert.AreEqual(hit.DoneAt, c.length, 1.0 / 60, "clip length");
            float Reach(float t)
            {
                c.SampleAnimation(go, t);
                return Skin(go, "MinerNew_LOD0").Max(p => -p.z);   // the art faces -Z before ArtYawDeg
            }
            float best = 0f, at = 0f;
            for (float t = 0f; t <= c.length; t += 1f / 60f)
            {
                float r = Reach(t);
                if (r > best) { best = r; at = t; }
            }
            float now = Reach((float)hit.HitAt), held = Reach((float)hit.HoldAt);
            Debug.Log($"[NewModels] chop: reach {held:F2} held, {now:F2} at the hit, best {best:F2} at {at:F3} s");
            Assert.Greater(now, best * 0.95f, "at the hit the pick is out");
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

        [Test]
        public void ThePickHeadTravelsIntoTheHitAndOutOfIt()
        {
            FeelClip hit = FeelLook.ClipOf(ArtMapping.Spec(ArtMapping.MinerNew).ClipSource, ArtMapping.Attack2HChop);
            GameObject go = Stand(ArtMapping.MinerNew);
            WeaponTip tip = go.GetComponentInChildren<WeaponTip>(true);
            Transform hand = Find(go, tip.Bone);
            AnimationClip c = Entry(ArtMapping.MinerNew).Clip(ArtMapping.Attack2HChop);
            Vector3 At(double t)
            {
                c.SampleAnimation(go, (float)t);
                return hand.TransformPoint(tip.Local);
            }
            Vector3 struck = At(hit.HitAt);
            float into = Vector3.Distance(At(hit.HoldAt), struck), after = 0f;
            for (double t = hit.HitAt; t <= hit.DoneAt; t += 1.0 / 60) after = Mathf.Max(after, Vector3.Distance(At(t), struck));
            Debug.Log($"[NewModels] pick head travels {into:F2} u into the hit, {after:F2} u after it");
            Assert.Greater(into, 1.8f, "a big overhead swing");
            Assert.Greater(after, 1f, "and he pulls it back");
        }

        [Test]
        public void SwingingArmsTakeBeardStrapsHelmetAndPackAndLeaveTheLegs()
        {
            GameObject go = Stand(ArtMapping.MinerNew);
            Transform spine = Find(go, "spine");
            foreach (string up in new[] { "chest", "neck", "head", "BeardTip", "Helmet", "Pack", "ShoulderPad.L", "ArmHalf.L", "ArmHalf.R", "hand.r", "handslot.r", "handslot.l" })
                Assert.IsTrue(Find(go, up).IsChildOf(spine), up + " moves with the upper body");
            foreach (string down in new[] { "hips", "upperleg.l", "foot.r", "toes.l", "Pouch.L", "Pouch.R", "LegHalf.L" })
                Assert.IsFalse(Find(go, down).IsChildOf(spine), down + " stays with the legs");
        }

        [Test]
        public void TheAnimatorFindsEveryBoneItUses()
        {
            GameObject go = Stand(ArtMapping.MinerNew);
            foreach (string b in new[] { "hips", "spine", "chest", "head", "upperarm.l", "upperarm.r", "lowerarm.l", "lowerarm.r", "hand.l", "hand.r",
                         "handslot.l", "handslot.r", "toes.l", "toes.r" }) Find(go, b);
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

        [Test]
        public void TheTeamShirtIsMarkedInThePicture()
        {
            var t = new Texture2D(2, 2);
            _made.Add(t);
            Assert.IsTrue(t.LoadImage(System.IO.File.ReadAllBytes("Assets/_Game/Art/MinerNew/Resources/MinerNew/MinerNew_Base.png")));
            int team = 0, other = 0;
            foreach (Color32 p in t.GetPixels32()) { if (p.a == 128) team++; else if (p.a != 0) other++; }
            Debug.Log($"[NewModels] team cloth {team} of {t.width * t.height} pixels");
            Assert.Greater(team, 30000);
            Assert.AreEqual(0, other, "only 0 (fixed) and 128 (team cloth)");
        }

        [TestCaseSource(nameof(Keys))]
        public void TrianglesAndPictureAreWithinTheLimits(string key)
        {
            ModelSpec spec = ArtMapping.Spec(key);
            bool kaiju = spec.Kind == ArtKind.Kaiju;
            var limit = new[] { kaiju ? FighterLod.KaijuLod0Triangles : FighterLod.Lod0Triangles, FighterLod.Lod1Triangles, kaiju ? FighterLod.KaijuShadowTriangles : FighterLod.ShadowTriangles };
            foreach (SkinnedMeshRenderer r in Entry(key).Model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int i = Array.IndexOf(spec.Meshes, r.name), tris = (int)(r.sharedMesh.GetIndexCount(0) / 3);
                Assert.LessOrEqual(tris, limit[i], r.name);
                Assert.AreEqual(1, r.sharedMesh.subMeshCount, r.name + " is one draw");
                Assert.LessOrEqual(r.sharedMesh.GetBonesPerVertex().ToArray().Max(b => (int)b), 4, r.name + " bones a point");
            }
            Texture2D t = ArtMaterials.BaseMapOf(spec);
            Assert.IsNotNull(t);
            Assert.LessOrEqual(Mathf.Max(t.width, t.height), ArtImportPostprocessor.BaseMapMax);
            Assert.Greater(t.mipmapCount, 1);
            Assert.IsFalse(t.isReadable);
            var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t));
            Assert.AreEqual(TextureImporterFormat.DXT5, ti.GetPlatformTextureSettings("Standalone").format, "1 byte a pixel on desktop");
        }

        [Test]
        public void TheWalkAndRunSpeedsAreHisOwn()
        {
            string file = ClassStrides.SourceOf(ArtMapping.Spec(ArtMapping.MinerNew).ClipSource);
            Assert.IsTrue(ClassStrides.Covers(file));
            foreach (string c in new[] { ArtMapping.Run, ArtMapping.Walk, ArtMapping.WalkBack, ArtMapping.StrafeL, ArtMapping.StrafeR })
            {
                Assert.IsTrue(ClassStrides.TryGet(file, c, out ClassStrides.Row row), c);
                Assert.AreEqual(Entry(ArtMapping.MinerNew).Clip(c).length, row.Length, 1f / 60f, c + " length");
            }
        }
    }
}
