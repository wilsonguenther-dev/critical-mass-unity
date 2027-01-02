using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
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
    /// The new grown kaiju (Art/Kaiju/Grown): the switch, its bones and clips, how waking up and corruption are mixed, feet that hold
    /// their place, the hit moments, its colours, and what it costs. How it looks needs a person: NewModelsCapturePlayTests takes the pictures.
    /// </summary>
    public sealed class GrownKaijuTests
    {
        static readonly double[] Seconds = { 110 / 30.0, 100 / 30.0, 46 / 30.0, 138 / 30.0, 138 / 30.0 };

        readonly List<ModelView> _views = new List<ModelView>();

        [TearDown]
        public void TearDown()
        {
            foreach (ModelView m in _views) { GameObject root = m.Root; m.Dispose(); if (root != null) Object.DestroyImmediate(root); }
            _views.Clear();
            KaijuLook.SetLimeForTests(null);
            KaijuLook.SetFearForTests(null);
        }

        static KaijuGait Gait()
        {
            var g = new KaijuGait();
            for (int i = 0; i < Seconds.Length; i++) g.SetLength(i, Seconds[i]);
            return g;
        }

        // ------------------------------------------------------------------------------------------------ the switch

        [Test]
        public void OneWordBringsTheOldBodyBack()
        {
            ModelSpec now = ArtMapping.KaijuAdultSpec(true), was = ArtMapping.KaijuAdultSpec(false);
            Assert.AreEqual(ArtMapping.KaijuAdult, now.Key, "one key: nothing else in the game has to know");
            Assert.AreEqual(ArtMapping.KaijuAdult, was.Key);
            Assert.AreEqual("Assets/_Game/Art/Kaiju/Kaiju_Adult.fbx", was.AssetPath);
            Assert.AreEqual(ArtMapping.KaijuAdultBones, was.Bones);
            Assert.AreEqual(20, was.Meshes.Length);
            Assert.IsNull(was.BaseMap);
            Assert.IsNull(was.GlowMap);
            Assert.Less(was.SlamLandsAt, 0, "the old body's hit moments are measured, as before");
            Assert.AreEqual(1, ArtMapping.Models.Count(m => m.Key == ArtMapping.KaijuAdult), "only the chosen body goes into the game");
            Assert.AreEqual(ArtMapping.KaijuAdultSpec(ArtMapping.NewKaijuAdult).AssetPath, ArtMapping.Spec(ArtMapping.KaijuAdult).AssetPath);
        }

        // ----------------------------------------------------------------------------------------- waking and corruption

        [Test]
        public void ItStumblesForFourSecondsAndWakesUpOverTheNextFour()
        {
            Assert.AreEqual(0, KaijuGait.Awake(0));
            Assert.AreEqual(0, KaijuGait.Awake(4));
            Assert.AreEqual(0.5, KaijuGait.Awake(6), 1e-9);
            Assert.AreEqual(1, KaijuGait.Awake(8), 1e-9);
            Assert.AreEqual(1, KaijuGait.Awake(500));
        }

        static void Is(double[] weights, params double[] want)
        {
            for (int i = 0; i < want.Length; i++) Assert.AreEqual(want[i], weights[i], 1e-9, "weight " + i);
        }

        [Test]
        public void OnlyNeighboursAreMixedAndWakingComesFirst()
        {
            KaijuGait g = Gait();
            g.Choose(0, 1);
            Is(g.Walk, 1, 0, 0, 0, 0);
            Is(g.Idle, 1, 0, 0, 0);
            g.Choose(0.25, 1);
            Is(g.Walk, 0.5, 0.5, 0, 0, 0);
            Is(g.Idle, 0.75, 0.25, 0, 0);
            g.Choose(0.5, 1);
            Is(g.Walk, 0, 1, 0, 0, 0);
            g.Choose(0.75, 1);
            Is(g.Walk, 0, 0.5, 0.5, 0, 0);
            g.Choose(1, 0);
            Is(g.Walk, 0, 0, 1, 0, 0);
            Is(g.Idle, 0, 1, 0, 0);
            Assert.AreEqual(1, g.Strides);
            g.Choose(1, 0.25);
            Is(g.Walk, 0, 0, 0.5, 0.5, 0);
            Is(g.Idle, 0, 0.5, 0.5, 0);
            g.Choose(1, 0.5);
            Is(g.Walk, 0, 0, 0, 1, 0);
            Is(g.Idle, 0, 0, 1, 0);
            g.Choose(1, 1);
            Is(g.Walk, 0, 0, 0, 0, 1);
            Is(g.Idle, 0, 0, 0, 1);
            for (int a = 0; a <= 20; a++)
            for (int c = 0; c <= 20; c++)
            {
                g.Choose(a / 20.0, c / 20.0);
                Assert.AreEqual(1, g.Walk.Sum(), 1e-9);
                Assert.AreEqual(1, g.Idle.Sum(), 1e-9);
            }
        }

        [Test]
        public void TheOrdinaryWalkNeverJumpsWhenTheLoopGetsLongerOrShorter()
        {
            KaijuGait g = Gait();
            g.Choose(0.999999, 0);
            for (int k = 0; k < 137; k++) g.Step(1 / 60.0, 2.99, 0.25, 4);
            double before = g.Seconds(KaijuGait.Plain);
            g.Choose(1, 0);
            Assert.AreEqual(before, g.Seconds(KaijuGait.Plain), 1e-6, "from stumbling to its own walk");
            for (int k = 0; k < 40; k++) g.Step(1 / 60.0, 2.99, 0.25, 4);
            before = g.Seconds(KaijuGait.Plain);
            g.Choose(1, 0.000001);
            Assert.AreEqual(before, g.Seconds(KaijuGait.Plain), 1e-6, "and on into the corrupted one");
        }

        /// <summary>The ground covered in one loop is the ground the clips were made for, at every mix and at the kaiju's real speed.</summary>
        [Test]
        public void TheClipsKeepUpWithTheGround()
        {
            KaijuGait g = Gait();
            for (int a = 0; a <= 8; a++)
            for (int c = 0; c <= (a == 8 ? 8 : 0); c++)
            {
                g.Reset();
                g.Choose(a / 8.0, c / 8.0);
                double loop = g.LoopMetres, moved = 0, share = 0;
                while (share < 1)
                {
                    double from = g.Share;
                    g.Step(1 / 60.0, 2.99, KaijuAnimator.MinWalkRate, KaijuAnimator.MaxWalkRate);
                    moved += 2.99 / 60;
                    share += (g.Share - from + 1) % 1;
                }
                Assert.AreEqual(loop * share, moved, 1e-6, $"awake {a / 8.0}, corruption {c / 8.0}");
                Assert.AreEqual(2.99 / 3, g.Rate, 1e-9, "every walk is made for the speed the game moves it");
            }
        }

        /// <summary>Each type has its own speed and size: none of them hurries or drags its feet.</summary>
        [TestCase(KaijuType.Elder)]
        [TestCase(KaijuType.Grove)]
        [TestCase(KaijuType.Brute)]
        [TestCase(KaijuType.Timber)]
        [TestCase(KaijuType.Mire)]
        public void EveryTypeWalksCloseToTheClipsOwnPace(KaijuType type)
        {
            var c = new GameConfig();
            double ground = c.Kaiju.MoveSpeed * DemoRules.KaijuPace * KaijuTypes.SpeedFactor(type, c.Depth.KaijuTypes) / KaijuTypeLook.Scale(type);
            KaijuGait g = Gait();
            g.Choose(1, 0);
            g.Step(1 / 60.0, ground, KaijuAnimator.MinWalkRate, KaijuAnimator.MaxWalkRate);
            Assert.That(g.Rate, NUnit.Framework.Is.InRange(0.9, 1.15), type + " plays its walk at " + g.Rate);
        }

        [Test]
        public void MixingMakesNoGarbage()
        {
            KaijuGait g = Gait();
            void Run() { for (int k = 0; k < 2000; k++) { g.Choose(k / 1000.0, (k - 1000) / 1000.0); g.Step(1 / 60.0, 2.99, 0.25, 4); g.Seconds(g.Main); } }
            Run();
            long before = GC.GetAllocatedBytesForCurrentThread();
            Run();
            Assert.Less(GC.GetAllocatedBytesForCurrentThread() - before, 200);
        }

        // --------------------------------------------------------------------------------------------------- the file

        static ModelSpec Spec
        {
            get
            {
                if (!ArtMapping.NewKaijuAdult) Assert.Ignore("the old body is switched on");
                return ArtMapping.Spec(ArtMapping.KaijuAdult);
            }
        }

        ModelView Stand() => Stand(Spec);

        ModelView Stand(ModelSpec spec)
        {
            ArtCatalogBuilder.Build();
            var m = new ModelView(AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalog.AssetPath).Find(spec.Key), null, "grown kaiju");
            _views.Add(m);
            m.SetActive(true);
            return m;
        }

        [Test]
        public void ItHasItsBonesAndEveryClip()
        {
            ModelView m = Stand();
            foreach (string b in new[] { "Hips", "Spine2", "Chest", "Neck", "Head", "Jaw", "Tail1", "Tail2", "Tail3", "Tail6", "Arm_L", "Arm_R", "Forearm_L", "Forearm_R",
                         "Fist_L", "Fist_R", "Thigh_L", "Thigh_R", "Shin_L", "Shin_R", "Foot_L", "Foot_R", "Toes_L", "Toes_R" })
                Assert.IsNotNull(m.Bone(b), "no " + b);
            Assert.IsTrue(m.HasUpperLayer, "a claw or a roar plays over the walking legs");
            Assert.IsFalse(m.Bone("Thigh_L").IsChildOf(m.Bone(ModelView.KaijuGrownUpperBodyRootBone)), "the legs keep their stride");
            var frames = new Dictionary<string, int> { { "Idle", 150 }, { "Walk", 46 }, { "WalkSqueeze", 46 }, { "Roar", 84 }, { "SlamWindup", 32 }, { "Slam", 35 }, { "Swipe", 40 },
                { "Berserk", 90 }, { "Flinch", 24 }, { "KO", 60 }, { "WakeIdle", 198 }, { "WakeWalk", 110 }, { "WakeWalkHalf", 100 }, { "CorruptIdle", 210 },
                { "CorruptIdleHalf", 210 }, { "CorruptWalk", 138 }, { "CorruptWalkHalf", 138 } };
            CollectionAssert.AreEquivalent(frames.Keys, m.Entry.Clips.Select(c => c.name));
            CollectionAssert.AreEquivalent(frames.Keys, m.Spec.OwnClips);
            foreach (AnimationClip c in m.Entry.Clips) Assert.AreEqual(frames[c.name] / 30f, c.length, 0.02f, c.name + " length");
            foreach (string c in KaijuGait.StoryClips) Assert.IsTrue(m.Entry.Clip(c).isLooping, c + " loops");
            for (int i = 0; i < Seconds.Length; i++) Assert.AreEqual(Seconds[i], m.ClipLength(KaijuGait.Walks[i]), 0.02, KaijuGait.Walks[i]);
        }

        /// <summary>Walks every mix over the ground at its match speed: from one landing to the next lift a sole stays within 5 cm, and no
        /// step goes deeper than the others.</summary>
        [Test]
        public void PlantedFeetStayWhereTheyAre()
        {
            ModelView m = Stand();
            for (int mix = 0; mix <= 16; mix++)
            {
                Soles s = Walked(m, mix, null, out string name);
                Debug.Log($"[GrownKaiju] {name}: a planted foot moves {s.Moved * 100:0.0} cm at most, {s.Planted} pictures of {s.Steps} steps, the deepest step {s.Deeper * 100:0.0} cm under the highest");
                Assert.Greater(s.Planted, 10, name);
                Assert.Less(s.Moved, 0.05f, name);
                Assert.Less(s.Deeper, 0.03f, name + ": one step goes into the ground");
            }
        }

        /// <summary>The same count on the same walks with the older bodies' foot lock on them, which dragged these feet: it has to fail.</summary>
        [Test]
        public void TheOldFootLockFailsTheSameCount()
        {
            const BindingFlags own = BindingFlags.NonPublic | BindingFlags.Instance;
            MethodInfo hold = typeof(KaijuAnimator).GetMethod("LockFeet", own);
            FieldInfo walks = typeof(KaijuAnimator).GetField("_lockWalkW", own);
            Assert.IsNotNull(hold);
            Assert.IsNotNull(walks);
            ModelView m = Stand();
            foreach (int mix in new[] { 0, 8, 13, 16 })
            {
                var old = new KaijuAnimator();
                walks.SetValue(old, 1f);
                Soles s = Walked(m, mix, dt => hold.Invoke(old, new object[] { m, dt }), out string name);
                Debug.Log($"[GrownKaiju] {name}, the old foot lock: {s.Moved * 100:0.0} cm, {s.Planted} pictures of {s.Steps} steps");
                Assert.IsFalse(s.Planted > 10 && s.Moved < 0.05f, name);
            }
        }

        /// <summary>One loop of a mix (0 to 8 waking up, 8 to 16 corruption) over the ground; the art walks toward -Z.</summary>
        static Soles Walked(ModelView m, int mix, Action<double> after, out string name)
        {
            const double speed = 2.99, dt = 1 / 60.0;
            double awake = Math.Min(1, mix / 8.0), corruption = Math.Max(0, mix - 8) / 8.0;
            name = $"awake {awake:0.00} corruption {corruption:0.00}";
            var g = new KaijuGait();
            for (int i = 0; i < KaijuGait.Walks.Length; i++) g.SetLength(i, m.ClipLength(KaijuGait.Walks[i]));
            g.Choose(awake, corruption);
            int n = (int)(g.LoopMetres / speed / dt);
            Vector3[] left = new Vector3[n], right = new Vector3[n];
            for (int k = 0; k < n; k++)
            {
                m.Transform.localPosition = Vector3.back * (float)(k * speed * dt);
                m.BeginPose();
                for (int i = 0; i < KaijuGait.Walks.Length; i++) if (g.Walk[i] > 0) m.Pose(KaijuGait.Walks[i], g.Seconds(i), (float)g.Walk[i], true);
                Assert.IsTrue(m.Evaluate(true));
                after?.Invoke(dt);
                left[k] = m.Bone("Toes_L").position;
                right[k] = m.Bone("Toes_R").position;
                g.Step(dt, speed, 0.25, 4);
            }
            m.Transform.localPosition = Vector3.zero;
            var s = new Soles();
            s.Count(left);
            s.Count(right);
            return s;
        }

        /// <summary>
        /// What the soles do while they are down. A step is every picture within Near of the foot's lowest point; in it the sole is planted
        /// within Flat of the lowest point of THAT step, without its landing and its lift. Counted from the lowest point of the whole walk
        /// instead, one step a centimetre deeper hid all the others: the import leaves out keys within half a degree, so steps of one walk
        /// lie up to about a centimetre apart. How far apart they are is measured by itself (Deeper).
        /// </summary>
        sealed class Soles
        {
            const float Near = 0.04f, Flat = 0.01f;
            const int Shortest = 6;
            public int Planted, Steps;
            public float Moved, Deeper;

            public void Count(Vector3[] at)
            {
                float lowest = at.Min(p => p.y), highestStep = lowest;
                for (int k = 0; k < at.Length; k++)
                {
                    int from = k;
                    float low = float.PositiveInfinity;
                    for (; k < at.Length && at[k].y <= lowest + Near; k++) low = Mathf.Min(low, at[k].y);
                    if (k - from < Shortest) continue;
                    Steps++;
                    highestStep = Mathf.Max(highestStep, low);
                    for (int j = from, start = -1; j < k; j++)
                    {
                        if (at[j].y > low + Flat) { start = -1; continue; }
                        if (start < 0) { start = j; continue; }
                        if (j == start + 1 || j + 1 >= at.Length || at[j + 1].y > low + Flat) continue;   // the landing and the lift
                        Planted++;
                        Vector3 d = at[j] - at[start + 1];
                        Moved = Mathf.Max(Moved, new Vector2(d.x, d.z).magnitude);
                    }
                }
                Deeper = Mathf.Max(Deeper, highestStep - lowest);
            }
        }

        /// <summary>The count itself, on three made-up steps: a deeper one hides nothing, a foot that slides or never rests is found, and a
        /// step far into the ground is found.</summary>
        [Test]
        public void ADeeperStepHidesNoOther()
        {
            Vector3[] Three(float deeper, float slide)
            {
                var at = new Vector3[90];
                for (int k = 0; k < at.Length; k++)
                {
                    int step = k / 30, i = k % 30;
                    at[k] = new Vector3(0f, i < 20 ? (step == 1 ? 0f : deeper) : 0.3f, -step + (i < 20 ? i * slide : 0f));
                }
                return at;
            }
            Soles Of(float deeper, float slide) { var s = new Soles(); s.Count(Three(deeper, slide)); return s; }
            Soles good = Of(0.015f, 0f), slides = Of(0.015f, 0.01f), deep = Of(0.035f, 0f);
            Assert.AreEqual(3, good.Steps);
            Assert.Greater(good.Planted, 45, "all three steps count");
            Assert.AreEqual(0f, good.Moved, 1e-4f);
            Assert.AreEqual(0.015f, good.Deeper, 1e-4f);
            Assert.Greater(slides.Moved, 0.05f, "a sole that slides 1 cm a picture");
            Assert.Greater(deep.Deeper, 0.03f, "a step into the ground");
        }

        /// <summary>A tight curve, then a stop and a turn on the spot: something of every hand and foot that is on the ground stays where it is,
        /// and nothing goes under it. Read from the skin itself.</summary>
        [TestCase(ArtMapping.KaijuAdult, 3.0, 90)]
        [TestCase(ArtMapping.KaijuAdult, 3.0, 0)]
        [TestCase(ArtMapping.KaijuHatchling, 1.0, 60)]
        [TestCase(ArtMapping.KaijuHatchling, 1.0, -60)]
        [TestCase(ArtMapping.YoungKaijuJuvenile, 1.35, 60)]
        [TestCase(ArtMapping.YoungKaijuJuvenile, 1.35, -60)]
        public void HandsAndFeetHoldTheGround(string key, double clipSpeed, double turnDeg)
        {
            ModelSpec spec = ArtMapping.Spec(key);
            ModelView m = Stand(spec);
            LimbPlanter planter = LimbPlanter.For(m);
            Assert.IsNotNull(planter, key + ": its touch points fit the file");
            SkinnedMeshRenderer skin = m.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == spec.Meshes[0]);
            bool young = key != ArtMapping.KaijuAdult;
            Transform[] ends = (young ? new[] { "Foot_L", "Foot_R", "Hand_L", "Hand_R" } : new[] { "Foot_L", "Foot_R", "Fist_L", "Fist_R" }).Select(m.Bone).ToArray();
            const double dt = 1 / 30.0;
            var baked = new Mesh();
            Vector3[] was = null;
            Vector3 at = Vector3.zero;
            float yaw = 0, slid = 0, went = 0, low = 0, pulled = 0, turned = 0;
            double t = 0, walk = 1;
            for (int k = 0; k < 150; k++)
            {
                bool walks = k < 90;
                yaw += (float)(turnDeg * dt);
                float step = walks ? (float)(clipSpeed * 0.8 * dt) : 0f;
                at += Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * step;
                t += step / clipSpeed;
                walk = walks ? 1 : Math.Max(0, walk - dt / KaijuAnimator.WalkEaseSeconds);
                m.Transform.localPosition = at;
                m.SetFacing(Quaternion.Euler(0f, yaw, 0f));
                m.BeginPose();
                m.Pose(ArtMapping.Walk, t, (float)walk, true);
                m.Pose(ArtMapping.Idle, k * dt, (float)(1 - walk), true);
                Assert.IsTrue(m.Evaluate(true));
                planter.Apply(true, true, !walks && walk <= 0, dt);
                pulled = Mathf.Max(pulled, planter.Shift);
                turned = Mathf.Max(turned, planter.Turned);
                skin.BakeMesh(baked, true);
                Matrix4x4 place = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, skin.transform.lossyScale);
                Vector3[] now = baked.vertices.Select(v => place.MultiplyPoint3x4(v)).ToArray();
                low = Mathf.Min(low, now.Min(p => p.y));
                if (was != null)
                    foreach (Transform end in ends)
                    {
                        float least = float.PositiveInfinity;
                        for (int i = 0; i < now.Length; i++)
                            if (now[i].y < 0.015f && was[i].y < 0.015f && ends.All(e => e == end || Flat(now[i] - end.position) <= Flat(now[i] - e.position)))
                                least = Mathf.Min(least, Flat(now[i] - was[i]));
                        if (float.IsInfinity(least)) continue;
                        slid += least;
                        went += step;
                    }
                was = now;
            }
            Object.DestroyImmediate(baked);
            Debug.Log($"[LimbPlanter] {key} turning {turnDeg:0} deg/s: slid {slid:F2} u over {went:F1} u, lowest {low:F3} u, {planter.Steps} steps of its own, pulled {pulled:F2} u and turned {turned:F0} deg at most");
            Assert.Greater(went, 3f, "it stood on its hands and feet");
            Assert.Less(slid / went, 0.1f, "slides");
            Assert.Greater(low, -0.03f, "goes into the ground");
            Assert.Less(pulled, 0.4f * spec.Height, "every hand and foot has its turn to step: none is left behind while it turns on the spot");
            Assert.Less(turned, 75f, "nor twisted");
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        /// <summary>The game starts Slam two frames before it lands when the damage happens, for every kaiju body: the fist has to be down then.</summary>
        [Test]
        public void TheFistIsOnTheGroundAtTheSlamsMoment()
        {
            ModelView m = Stand();
            float Fist(double t)
            {
                m.BeginPose();
                m.Pose(ArtMapping.Slam, t, 1f, false);
                m.Evaluate(true);
                return m.Bone("Fist_R").position.y;
            }
            double lands = m.Spec.SlamLandsAt, lead = 2 / 30.0;
            float down = Enumerable.Range(0, 36).Min(k => Fist(k / 30.0));
            Assert.Less(Fist(lands) - down, 0.15f, "down");
            Assert.Greater(Fist(lands - lead) - down, 0.5f, "and just before it was still coming");
            Assert.AreEqual(lands - lead, KaijuAnimator.SlamTime(0, lands, lead), 1e-9);
            Assert.AreEqual(lands, KaijuAnimator.SlamTime(lead, lands, lead), 1e-9, "two frames after the damage, as with the old body");
            Assert.AreEqual(lands, KaijuAnimator.SlamTime(lead + 0.2, lands, lead), 1e-9, "and it stays there for a beat");
        }

        [Test]
        public void HalfCorruptedAlreadyLooksWorried()
        {
            Assert.AreEqual(0f, WorriedFace.Worry(0));
            Assert.AreEqual(0.75f, WorriedFace.Worry(0.5), 1e-6f);
            Assert.AreEqual(1f, WorriedFace.Worry(0.67), 1e-6f);
            Assert.AreEqual(1f, WorriedFace.Worry(1));
        }

        [TestCase(ArtMapping.YoungKaijuJuvenile)]
        [TestCase(ArtMapping.KaijuHatchling)]
        [TestCase(ArtMapping.KaijuAdult)]
        public void TheWorriedFaceIsThereAndFollowsTheCorruption(string key)
        {
            if (key == ArtMapping.KaijuAdult && !ArtMapping.NewKaijuAdult) Assert.Ignore("the old body is switched on");
            ModelView m = Stand(ArtMapping.Spec(key));
            SkinnedMeshRenderer near = m.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name == m.Spec.Meshes[0]);
            Assert.AreEqual(1, near.sharedMesh.blendShapeCount, "one shape on the near body");
            int shape = near.sharedMesh.GetBlendShapeIndex("Troubled");
            Assert.AreEqual(0, shape);
            var moved = new Vector3[near.sharedMesh.vertexCount];
            near.sharedMesh.GetBlendShapeFrameVertices(shape, 0, moved, null, null);
            Assert.Greater(moved.Count(v => v.sqrMagnitude > 1e-10f), 100, "the shape moves the face");
            foreach (AnimationClip c in m.Entry.Clips)
                Assert.IsFalse(AnimationUtility.GetCurveBindings(c).Any(b => b.propertyName.StartsWith("blendShape")), c.name + " would fight the corruption for the face");
            var face = new WorriedFace();
            face.Bind(m);
            Assert.IsTrue(face.Has);
            foreach ((double corruption, float weight) in new[] { (0.0, 0f), (0.5, 75f), (0.67, 100f), (1.0, 100f), (0.2, 30f), (0.0, 0f) })
            {
                face.Show(corruption);
                Assert.AreEqual(weight, near.GetBlendShapeWeight(shape), 0.51f, "corruption " + corruption);
            }
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) face.Show(i % 100 / 100.0);
            Assert.AreEqual(0, GC.GetAllocatedBytesForCurrentThread() - before, "no garbage");
        }

        /// <summary>The baby's own knock-out is the whole fall: tipping it as well would put it into the ground.</summary>
        [Test]
        public void OnlyTheBabyFallsByItself()
        {
            Assert.IsTrue(ArtMapping.KaijuHatchlingSpec(true).FallsByItself);
            CollectionAssert.Contains(ArtMapping.KaijuHatchlingSpec(true).OwnClips, ArtMapping.KO);
            Assert.IsFalse(ArtMapping.KaijuHatchlingSpec(false).FallsByItself);
            Assert.IsFalse(ArtMapping.KaijuAdultSpec(true).FallsByItself);
            Assert.IsFalse(ArtMapping.KaijuAdultSpec(false).FallsByItself);
        }

        [Test]
        public void TheGrownOneTakesOverFromABabyThatLiesOrStands()
        {
            const double ko = 60, clip = 1.5, never = double.PositiveInfinity;
            Assert.IsFalse(KaijuAnimator.BabyStays(0, ko, clip, never), "on its feet: at its time");
            Assert.IsTrue(KaijuAnimator.BabyStays(ko, ko, clip, never), "knocked out this moment: it falls first");
            Assert.IsTrue(KaijuAnimator.BabyStays(ko - 1.4, ko, clip, never));
            Assert.IsFalse(KaijuAnimator.BabyStays(ko - 1.5, ko, clip, never), "it lies flat");
            Assert.AreEqual(1f, KaijuDownPose.Weight(ko - clip, ko, double.NegativeInfinity, KaijuAnimator.GetUpSeconds), "and so does the grown one by then");
            Assert.IsTrue(KaijuAnimator.BabyStays(0, ko, clip, 0.5), "getting up");
            Assert.IsFalse(KaijuAnimator.BabyStays(0, ko, clip, KaijuAnimator.GetUpSeconds));
        }

        [Test]
        public void ABabyThatHatchesWildClimbsOutBeforeItHoldsItsHead()
        {
            Assert.Less(KaijuAnimator.BerserkFor(1, 1, true), 0, "still on its way");
            Assert.AreEqual(0, KaijuAnimator.BerserkFor(HatchWalk.ArrivesAt, HatchWalk.ArrivesAt, true), 1e-9);
            Assert.AreEqual(0.3, KaijuAnimator.BerserkFor(0.3, 5, true), 1e-9, "going wild later: at once");
            Assert.AreEqual(0.3, KaijuAnimator.BerserkFor(0.3, 0.3, false), 1e-9, "a body without a climb: as before");
        }

        [Test]
        public void TheBabysFistsLandWhereItsSlamDoes()
        {
            ArtEntry e = AssetDatabase.LoadAssetAtPath<ArtCatalog>(ArtCatalog.AssetPath).Find(ArtMapping.KaijuHatchling);
            Assert.AreEqual(0.583, e.Clip(ArtMapping.Slam).length, 0.02);
            Assert.AreEqual(1.5, e.Clip(ArtMapping.KO).length, 0.02);
            Assert.AreEqual(1.5, e.Clip(ArtMapping.Berserk).length, 0.02);
            Assert.Less(ArtMapping.KaijuHatchlingSpec(true).SlamLandsAt, e.Clip(ArtMapping.Slam).length);
        }

        /// <summary>Off, a wild hatch shows the baby and the pictures of before; on, only a wild one changes its picture.</summary>
        [Test]
        public void TheFrightenedBabyFollowsItsSwitch()
        {
            Assert.IsTrue(KaijuLook.Fear, "the owners said yes");
            KaijuLook.SetLimeForTests(false);   // the crystals have a switch of their own
            KaijuLook.SetFearForTests(false);
            foreach (KaijuState s in Enum.GetValues(typeof(KaijuState)))
            {
                Assert.AreEqual(UiIcons.Hatchling, UiIcons.HatchlingFor(s));
                Assert.AreEqual(BoldLook.Hatchling, BoldLook.HatchlingFor(s));
            }
            try
            {
                KaijuLook.SetFearForTests(true);
                foreach (KaijuState s in Enum.GetValues(typeof(KaijuState)))
                {
                    Assert.AreEqual(s == KaijuState.Berserk ? UiIcons.HatchlingWild : UiIcons.Hatchling, UiIcons.HatchlingFor(s));
                    Assert.AreEqual(s == KaijuState.Berserk ? BoldLook.HatchlingWild : BoldLook.Hatchling, BoldLook.HatchlingFor(s));
                }
            }
            finally { KaijuLook.SetFearForTests(null); }
            Assert.AreEqual(0f, KaijuLook.Purple(0));
            Assert.AreEqual(0f, KaijuLook.Purple(0.5), "no grey mix of lime and purple while the egg is only half corrupted");
            Assert.AreEqual(1f, KaijuLook.Purple(0.67), 1e-6f);
            Assert.AreEqual(1f, KaijuLook.Purple(1));
        }

        /// <summary>Blue is Azure's on every other part of the screen: nobody's kaiju has lime crystals, a wild one purple ones, for lime is food.</summary>
        [Test]
        public void OnlyAzuresCrystalsAreBlue()
        {
            Assert.IsTrue(KaijuLook.Lime, "the owners said yes");
            try
            {
                KaijuLook.SetLimeForTests(true);
                foreach (KaijuState s in Enum.GetValues(typeof(KaijuState)))
                {
                    KaijuLook k = KaijuLook.Of(s);
                    if (s == KaijuState.Azure) Assert.AreEqual(0f, k.Glow.w, "as painted: blue");
                    else
                    {
                        Assert.AreEqual(1f, k.Glow.w, s.ToString());
                        if (s == KaijuState.Berserk)
                        {
                            Assert.Greater(k.Glow.z, 2f * k.Glow.y, "purple: no lime");
                            Assert.Greater(k.Glow.x, 2f * k.Glow.y, "purple: no blue");
                            Assert.Greater(k.Light.x, k.Light.y, "and so is the light in it");
                        }
                        else
                        {
                            Assert.Greater(k.Glow.x, k.Glow.z, s + ": not blue");
                            Assert.Greater(k.Light.x, k.Light.z, s + ": nor the light in it");
                        }
                    }
                    Assert.AreEqual(k.Glow, KaijuLook.OfGlow(ArtMapping.KaijuGlow(s)).Glow, s + ": the same without a match");
                    Assert.AreEqual(Vector4.one, k.Tone, s + ": stone and hide as painted");
                }
                Assert.AreEqual(ArtMapping.GlowAzure, ArtMapping.HatchlingGlow(KaijuState.Azure), "Azure's baby has a material of its own, with blue crystals");
                Assert.AreEqual(KaijuLook.CrimsonGlow, "#F5341A");
            }
            finally { KaijuLook.SetLimeForTests(null); }
        }

        // ------------------------------------------------------------------------------------------- colours and cost

        [Test]
        public void WithoutLimeOnlyCrimsonsKaijuIsPaintedOver()
        {
            KaijuLook.SetLimeForTests(false);
            Assert.AreEqual("#F2563F", ArtMapping.GlowCrimson, "the shared crimson glow stays");
            KaijuLook red = KaijuLook.Of(KaijuState.Crimson);
            Assert.AreEqual(1f, red.Glow.w);
            Assert.AreEqual(1f, red.Light.w, "two colours");
            Assert.Greater(red.Glow.x, 3f * red.Glow.y);
            foreach (KaijuState s in Enum.GetValues(typeof(KaijuState)))
            {
                Assert.AreEqual(Vector4.one, KaijuLook.Of(s).Tone, s + ": stone and hide as painted");
                if (s != KaijuState.Crimson) Assert.AreEqual(0f, KaijuLook.Of(s).Glow.w, s + ": crystals as painted");
                Assert.AreEqual(KaijuLook.Of(s).Glow, KaijuLook.OfGlow(ArtMapping.KaijuGlow(s)).Glow, s + ": the same without a match");
                Assert.AreEqual(s == KaijuState.Crimson ? ArtMapping.GlowCrimson : ArtMapping.GlowNeutral, ArtMapping.HatchlingGlow(s), s + ": the hatchling");
            }
        }

        /// <summary>A light edge on flat plates is a wide band on each of them: the painted kaiju have none, and keep only the thin dark line.</summary>
        [Test]
        public void NoKaijuHasALightEdge()
        {
            foreach (string key in new[] { ArtMapping.KaijuAdult, ArtMapping.YoungKaijuJuvenile, ArtMapping.YoungKaijuHatchling, ArtMapping.KaijuHatchling })
                foreach (string glow in new[] { ArtMapping.GlowNeutral, ArtMapping.GlowAzure, ArtMapping.GlowCrimson, ArtMapping.GlowBerserk, JuvenileModel.Glow })
                {
                    if (key == ArtMapping.KaijuAdult && !ArtMapping.NewKaijuAdult) continue;
                    Material m = ArtMaterials.ForGlow(ArtMapping.Spec(key), glow);
                    Assert.AreEqual(0f, m.GetFloat("_RimWidth"), key + ": the hard edge light");
                    Assert.AreEqual(0f, m.GetColor("_KaijuGlow").a, key + ": the soft one");
                    Assert.AreEqual(Vector4.one, m.GetVector(KaijuTypeLook.ToneProperty), key + ": not the fighters' extra light");
                    Assert.Greater(m.GetFloat("_RimStrength"), 0f, key + ": still a character at night");
                    Assert.Greater(m.GetFloat("_OutlinePx"), 0f, key + ": the dark line");
                }
            Assert.IsFalse(ArtMaterials.AsPainted(ArtMapping.KaijuAdultSpec(false)), "the old body keeps its look");
            Assert.IsFalse(ArtMaterials.AsPainted(ArtMapping.Spec(ArtMapping.WarriorNew)), "and so do the fighters");
        }

        /// <summary>The soft edge of the moss rides in the corruption picture: a picture of one even number there has no edge.</summary>
        [Test]
        public void TheSkinIsFineAndTheMossHasItsEdge()
        {
            const string dir = "Assets/_Game/Art/Kaiju/Grown/Resources/KaijuGrown/Kaiju_Grown_";
            StringAssert.Contains("_BaseMap.GetDimensions(", System.IO.File.ReadAllText("Assets/_Game/Art/Shaders/CMToonCommon.hlsl"), "Low loads a smaller one: ask the picture");
            foreach ((string file, int side) in new[] { (dir + "Base", 2048), (dir + "Glow", 2048), (dir + "Corrupt", 1024),
                         ("Assets/_Game/Art/YoungKaiju/Resources/YoungKaiju/YoungKaijuHatchling_Base", 2048), ("Assets/_Game/Art/YoungKaiju/Resources/YoungKaiju/YoungKaijuJuvenile_Base", 2048),
                         ("Assets/_Game/Art/Kaiju/Egg/Resources/KaijuEgg/Kaiju_Egg_Painted_Base", 1024), ("Assets/_Game/Art/Kaiju/Egg/Resources/KaijuEgg/Kaiju_Egg_Painted_Glow", 1024) })
            {
                byte[] head = System.IO.File.ReadAllBytes(file + ".png");
                Assert.AreEqual(side, head[16] << 24 | head[17] << 16 | head[18] << 8 | head[19], file);
            }
            var skin = new Texture2D(2, 2);
            var map = new Texture2D(2, 2);
            try
            {
                skin.LoadImage(System.IO.File.ReadAllBytes(dir + "Base.png"));
                map.LoadImage(System.IO.File.ReadAllBytes(dir + "Corrupt.png"));
                int moss = 0, green = 0, soft = 0;
                for (int y = 4; y < 1024; y += 8)
                    for (int x = 4; x < 1024; x += 8)
                    {
                        float a = map.GetPixel(x, y).a;
                        if (a > 0.02f && a < 0.98f) soft++;
                        if (a < 0.6f) continue;
                        moss++;
                        Color c = skin.GetPixel(x * 2, y * 2);
                        if (c.g > c.r && c.g > 1.5f * c.b) green++;
                    }
                Assert.Greater(moss, 300);
                Assert.Greater(soft, 300, "a soft height, not a yes or no");
                Assert.Greater(green, moss * 0.7f, "over the moss of the skin");
            }
            finally { Object.DestroyImmediate(skin); Object.DestroyImmediate(map); }
        }

        /// <summary>Low is over its 95 MB of pictures as it is: the two lowest levels leave the finest step of these out and load them as large as they were.</summary>
        [Test]
        public void TheLowLevelsLoadTheKaijuAtTheOldSize()
        {
            string q = System.IO.File.ReadAllText("ProjectSettings/QualitySettings.asset");
            StringAssert.Contains("m_TextureMipmapLimitGroupNames:\n  - " + ArtImportPostprocessor.KaijuCloseGroup + "\n", q.Replace("\r", ""));
            var bias = System.Text.RegularExpressions.Regex.Matches(q, @"- limitBias: (\d)").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value).ToArray();
            CollectionAssert.AreEqual(new[] { "1", "1", "0", "0", "0", "0" }, bias, "Very Low, Low, Medium, High, Very High, Ultra");
            Assert.IsTrue(TextureMipmapLimitGroups.HasGroup(ArtImportPostprocessor.KaijuCloseGroup));
        }

        [Test]
        public void ThePicturesAreOnAndCorruptionIsPlainNumbers()
        {
            ModelSpec spec = Spec;
            Material m = ArtMaterials.ForGlow(spec, ArtMapping.GlowCrimson);
            Assert.IsTrue(m.IsKeywordEnabled(ArtMaterials.BaseMapKeyword));
            foreach (string p in new[] { "_BaseMap", "_KaijuGlowMap", "_KaijuCorruptMap" })
            {
                var t = (Texture2D)m.GetTexture(p);
                Assert.IsNotNull(t, p);
                Assert.AreEqual(p == "_KaijuCorruptMap" ? 1024 : ArtImportPostprocessor.KaijuSkinMax, t.width, p);
                Assert.Greater(t.mipmapCount, 1, p);
                Assert.IsFalse(t.isReadable, p);
                Assert.AreEqual(p != "_KaijuCorruptMap", ((TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t))).sRGBTexture, p);
            }
            Assert.AreEqual(1f, m.GetVector("_KaijuLook").x);
            Assert.AreEqual(0f, m.GetVector("_KaijuLook").y, "clean until a match says otherwise");
            Assert.AreEqual(0f, m.GetFloat("_Berserk"));
            Assert.AreEqual(0f, ArtMaterials.ForGlow(ArtMapping.Spec(ArtMapping.KaijuHatchling), ArtMapping.GlowCrimson).GetVector("_KaijuLook").x, "nobody else wears it");
        }

        [Test]
        public void ItFitsInTheBudget()
        {
            ModelView m = Stand();
            var limit = new Dictionary<string, int> { { "Kaiju_Grown_LOD0", FighterLod.KaijuLod0Triangles }, { "Kaiju_Grown_LOD1", FighterLod.Lod1Triangles }, { "Kaiju_Grown_Shadow", FighterLod.KaijuShadowTriangles } };
            foreach (SkinnedMeshRenderer r in m.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Assert.LessOrEqual(r.sharedMesh.GetIndexCount(0) / 3, limit[r.name], r.name);
                Assert.AreEqual(1, r.sharedMesh.subMeshCount, r.name + " is one draw");
            }
            long meshes = MeshBytes(m.Entry.Model), old = MeshBytes(AssetDatabase.LoadAssetAtPath<GameObject>(ArtMapping.KaijuAdultSpec(false).AssetPath));
            long clips = m.Entry.Clips.Sum(c => UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(c));
            long pictures = 3L * 1024 * 1024 * 4 / 3;   // 1 byte a texel and its small copies, in a player
            Debug.Log($"[GrownKaiju] meshes {meshes / 1e6:0.00} MB (the old body {old / 1e6:0.00}), clips {clips / 1e6:0.00} MB as the editor counts them, pictures {pictures / 1e6:0.00} MB");
            Assert.Less(meshes + pictures, old + 6_000_000, "the old body is not loaded any more; the new one may cost 6 MB more than it did");
        }

        static long MeshBytes(GameObject model)
        {
            long bytes = 0;
            foreach (SkinnedMeshRenderer r in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Mesh s = r.sharedMesh;
                for (int k = 0; k < s.vertexBufferCount; k++) bytes += (long)s.vertexCount * s.GetVertexBufferStride(k);
                bytes += s.GetIndexCount(0) * (s.indexFormat == UnityEngine.Rendering.IndexFormat.UInt16 ? 2 : 4);
            }
            return bytes;
        }
    }
}
