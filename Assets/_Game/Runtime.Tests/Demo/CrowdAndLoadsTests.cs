using System.Collections.Generic;
using System.Linq;
using CriticalMass.Editor.Art;
using CriticalMass.Runtime.Game;
using CriticalMass.Runtime.Hud;
using CriticalMass.Runtime.View;
using CriticalMass.Runtime.View.Anim;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>A crowd that reads on Low: the far body made of what is seen, the line on every level, no blue on the red team.</summary>
    public class CrowdAndLoadsTests
    {
        static readonly string[] Fighters = { ArtMapping.MinerNew, ArtMapping.WarriorNew, ArtMapping.FarmerNew, ArtMapping.DemolitionsNew, ArtMapping.BuilderNew, ArtMapping.HealerNew };

        /// <summary>A box of half a metre round this point, faces outwards (clockwise from outside).</summary>
        static void Box(List<Vector3> v, List<int> t, Vector3 at, float half)
        {
            foreach (Vector3 n in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                Vector3 a = Mathf.Abs(n.y) > 0.5f ? Vector3.right : Vector3.up, b = Vector3.Cross(n, a);
                int o = v.Count;
                v.Add(at + (n - a - b) * half); v.Add(at + (n + a - b) * half); v.Add(at + (n + a + b) * half); v.Add(at + (n - a + b) * half);
                bool outward = Vector3.Dot(Vector3.Cross(v[o + 1] - v[o], v[o + 2] - v[o]), n) > 0f;
                t.AddRange(outward ? new[] { o, o + 1, o + 2, o, o + 2, o + 3 } : new[] { o, o + 2, o + 1, o, o + 3, o + 2 });
            }
        }

        [Test]
        public void WhatIsInsideAnotherPieceIsNeverSeenAndGoesFirst()
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            Box(v, t, Vector3.up, 0.2f);   // hidden
            Box(v, t, Vector3.up, 0.5f);
            int[] tris = t.ToArray();
            long[] seen = FarBodyPostprocessor.Seen(v.ToArray(), tris, FarBodyPostprocessor.Pitches);
            Assert.AreEqual(0, seen.Take(12).Sum(), "the inner box");
            Assert.AreEqual(0, seen[14] + seen[15], "the outer box's underside, from above");
            Assert.Greater(seen[12], 0, "its top");
            Assert.Greater(FarBodyPostprocessor.Seen(v.ToArray(), tris, FarBodyPostprocessor.Below)[14], 0, "its underside, from below");
            int[] kept = FarBodyPostprocessor.Best(tris, seen, 10);
            Assert.AreEqual(30, kept.Length);
            Assert.IsTrue(kept.All(i => i >= 24), "only corners of the outer box");
            Assert.AreEqual(1.0, FarBodyPostprocessor.Share(tris, seen, kept), 1e-9);
        }

        [TestCaseSource(nameof(Fighters))]
        public void TheFarBodyIsPartOfTheMatchBody(string key)
        {
            ArtCatalog catalog = ArtCatalogBuilder.Build();
            SkinnedMeshRenderer[] all = catalog.Find(key).Model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            SkinnedMeshRenderer near = all.First(r => r.name == key + "_LOD0"), far = all.First(r => r.name == key + "_LOD1");
            Assert.IsTrue(FarBodyPostprocessor.Covers(ArtMapping.Spec(key)));
            CollectionAssert.AreEqual(near.bones, far.bones);
            Assert.AreSame(near.rootBone, far.rootBone);
            Assert.Greater(far.sharedMesh.vertexCount, 1000, "an empty far body is nobody at all from afar and on Low");
            Assert.AreEqual(key == ArtMapping.HealerNew ? 1580 : 1480, far.sharedMesh.GetIndexCount(0) / 3, "triangles: as many as the file's own far body has");
            Assert.AreEqual(far.sharedMesh.vertexCount, far.sharedMesh.GetBonesPerVertex().Length, "every point hangs on bones, or it stays behind when he moves");
            Assert.AreEqual(near.sharedMesh.bindposeCount, far.sharedMesh.bindposeCount);
            Assert.Less(far.sharedMesh.vertexCount, 3000, "corners to move for each far fighter");
            Assert.Less(far.sharedMesh.vertexCount, near.sharedMesh.vertexCount);
            using Mesh.MeshDataArray a = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(near.sharedMesh), b = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(far.sharedMesh);
            var nv = new Unity.Collections.NativeArray<Vector3>(a[0].vertexCount, Unity.Collections.Allocator.Temp);
            var fv = new Unity.Collections.NativeArray<Vector3>(b[0].vertexCount, Unity.Collections.Allocator.Temp);
            a[0].GetVertices(nv);
            b[0].GetVertices(fv);
            var have = new HashSet<Vector3>(nv.ToArray());
            Assert.IsTrue(fv.ToArray().All(have.Contains), "every corner is one of the match body's");
        }

        [Test]
        public void APartOfABodyKeepsItsPointsAndTheirBones()
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            Box(v, t, Vector3.up, 0.5f);
            var body = new Mesh { vertices = v.ToArray(), triangles = t.ToArray(), bindposes = new[] { Matrix4x4.identity, Matrix4x4.identity } };
            body.normals = v.Select(p => (p - Vector3.up).normalized).ToArray();
            body.boneWeights = v.Select((_, i) => new BoneWeight { boneIndex0 = i < 4 ? 0 : 1, weight0 = 1f }).ToArray();
            Mesh part = FarBodyPostprocessor.Part(body, t.Skip(3).Take(6).ToArray());
            try
            {
                int[] used = t.Skip(3).Take(6).Distinct().OrderBy(i => i).ToArray();
                CollectionAssert.AreEqual(used.Select(i => v[i]).ToArray(), part.vertices);
                CollectionAssert.AreEqual(t.Skip(3).Take(6).Select(i => v[i]).ToArray(), part.triangles.Select(i => part.vertices[i]).ToArray());
                CollectionAssert.AreEqual(used.Select(i => i < 4 ? 0 : 1).ToArray(), part.boneWeights.Select(w => w.boneIndex0).ToArray());
                Assert.AreEqual(used.Length, part.normals.Length);
                Assert.AreEqual(2, part.bindposes.Length);
            }
            finally
            {
                Object.DestroyImmediate(body);
                Object.DestroyImmediate(part);
            }
        }

        [Test]
        public void OnlyTheHealersWingsAreKeptWhole()
        {
            ArtCatalog catalog = ArtCatalogBuilder.Build();
            foreach (string key in Fighters)
            {
                SkinnedMeshRenderer near = catalog.Find(key).Model.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => FighterLod.RoleOf(r.name) == FighterLod.Role.Lod0);
                Assert.AreEqual(key == ArtMapping.HealerNew ? 6 : 0, near.bones.Count(b => FarBodyPostprocessor.Whole(b.name)), key);
            }
        }

        [Test]
        public void OnlyTheRedMinersCrystalsTurnRed()
        {
            foreach (string key in Fighters)
                foreach (TeamId team in new[] { TeamId.Azure, TeamId.Crimson })
                    Assert.AreEqual(key == ArtMapping.MinerNew && team == TeamId.Crimson ? 1f : 0f,
                        ArtMaterials.ForTeam(ArtMapping.Spec(key), team).GetFloat(ArtMaterials.CrystalRed), key + " " + team);
        }

        [Test]
        public void EveryFighterHasHisLineAtEveryLevel()
        {
            for (int level = 0; level <= 5; level++)
            {
                Assert.IsTrue(QualityTable.For(level).Lod1Outline, "level " + level);
                Assert.IsTrue(QualityTable.ForTitle(level).Lod1Outline, "title, level " + level);
            }
        }

        // ---------------------------------------------------------------- what a carrier carries

        static readonly CarryKind[] Kinds = { CarryKind.Biomass, CarryKind.Corruption, CarryKind.Wood, CarryKind.Water };

        [Test]
        public void SixLoadsAreSixSizes()
        {
            Assert.IsFalse(CarriedLoads.Draws(CarryKind.Biomass, 1), "a plant or two stay the bundles they were");
            Assert.IsFalse(CarriedLoads.Draws(CarryKind.Biomass, CarryProp.PlainStack));
            Assert.IsFalse(CarriedLoads.Draws(CarryKind.Ore, 200), "ore keeps its lumps");
            Assert.IsFalse(CarriedLoads.Draws(CarryKind.None, 200));
            foreach (CarryKind kind in Kinds) Assert.IsTrue(CarriedLoads.Draws(kind, CarryProp.PlainStack + 1), kind.ToString());
            Assert.AreEqual(-1, CarriedLoads.StepOf(1));
            for (int k = 0; k < CarriedLoads.Sizes.Length; k++) Assert.AreEqual(k, CarriedLoads.StepOf(CarriedLoads.Sizes[k]), "a load of " + CarriedLoads.Sizes[k]);
            for (int n = 1; n < 400; n++)
            {
                int a = CarriedLoads.StepOf(n), b = CarriedLoads.StepOf(n + 1);
                Assert.That(b - a, Is.InRange(0, 1), "no step back and none left out at " + n);
                if (a == b) Assert.LessOrEqual(CarriedLoads.GrowthOf(n), CarriedLoads.GrowthOf(n + 1), "it grows inside a step too, at " + n);
                Assert.That(CarriedLoads.GrowthOf(n), Is.InRange(0.6f, 1.0601f));
            }
        }

        [Test]
        public void TheBarFillsWithTheLoad()
        {
            Assert.AreEqual(0f, CarryWeightHud.LoadShare(0));
            Assert.AreEqual(1f, CarryWeightHud.LoadShare(CarryWeightHud.LoadFull), 1e-4f);
            Assert.AreEqual(1f, CarryWeightHud.LoadShare(5000), 1e-4f, "never past its end");
            for (int n = 0; n < CarryWeightHud.LoadFull; n++) Assert.Less(CarryWeightHud.LoadShare(n), CarryWeightHud.LoadShare(n + 1), "at " + n);
            // 326 px of bar: every size is far from the next
            foreach (var (a, b) in new[] { (1, 10), (10, 25), (25, 50), (50, 100), (100, 200) })
                Assert.Greater(CarryWeightHud.LoadShare(b) - CarryWeightHud.LoadShare(a), 0.15f, a + " to " + b);
        }

        [Test]
        public void AHeavierLoadBendsAndSwaysHimMoreButOnlyALittle()
        {
            Assert.AreEqual(0.0, ActorAnimator.LoadLean(1, 5), 1e-9, "nothing carried");
            double Pace(int n) => 1 / (1 + 0.08 * n);
            int[] loads = { 1, 10, 25, 50, 100, 200 };
            for (int k = 0; k < loads.Length; k++)
            {
                double p = Pace(loads[k]), walk = ActorAnimator.LoadLean(p, 4 * p), stand = ActorAnimator.LoadLean(p, 0);
                Assert.Less(stand, walk);
                Assert.LessOrEqual(walk, CarriedLoads.On ? ActorAnimator.LoadLeanDeg : ActorAnimator.PlainLeanDeg);
                if (k > 0) Assert.Greater(walk, ActorAnimator.LoadLean(Pace(loads[k - 1]), 4 * Pace(loads[k - 1])), "a load of " + loads[k]);
            }
            for (int s = 0; s < CarriedLoads.Sizes.Length; s++)
            {
                Assert.AreEqual(0f, CarriedLoads.Rig.SwayDegrees(s, 0f, 1f), "standing still");
                Assert.That(CarriedLoads.Rig.SwayDegrees(s, 1f, 1f), Is.InRange(2f, 5f));
            }
        }

        /// <summary>The corners of every triangle of a piece and points between them, as the fighter's own model space has them (he faces -Z).</summary>
        static List<Vector3> Points(MeshFilter f, out int triangles)
        {
            using Mesh.MeshDataArray a = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(f.sharedMesh);
            var v = new Unity.Collections.NativeArray<Vector3>(a[0].vertexCount, Unity.Collections.Allocator.Temp);
            var t = new Unity.Collections.NativeArray<int>((int)f.sharedMesh.GetIndexCount(0), Unity.Collections.Allocator.Temp);
            a[0].GetVertices(v);
            a[0].GetIndices(t, 0);
            Matrix4x4 at = f.transform.localToWorldMatrix;
            var o = new List<Vector3>();
            for (int i = 0; i < t.Length; i += 3)
                for (int p = 0; p <= 3; p++)
                    for (int q = 0; p + q <= 3; q++)
                        o.Add(at.MultiplyPoint3x4((v[t[i]] * p + v[t[i + 1]] * q + v[t[i + 2]] * (3 - p - q)) / 3f));
            triangles = t.Length / 3;
            return o;
        }

        /// <summary>From the match camera, whichever way he faces, nothing of the load is between it and a circle round his head.</summary>
        static void ClearOfHisHead(List<Vector3> load, Vector3 at, float radius, string what)
        {
            var head = new Vector3(0f, 1.62f, -0.05f);
            for (int turn = 0; turn < 24; turn++)
            {
                Vector3 eye = Quaternion.Euler(0f, turn * 15f, 0f) * new Vector3(0f, Mathf.Sin(55f * Mathf.Deg2Rad), Mathf.Cos(55f * Mathf.Deg2Rad));
                foreach (Vector3 p in load)
                {
                    Vector3 d = at + p - head;   // full size is the most it is drawn at
                    float near = Vector3.Dot(d, eye);
                    if (near > 0f && (d - eye * near).sqrMagnitude < radius * radius) Assert.Fail(what + " covers his head, turned " + turn * 15);
                }
            }
        }

        [TearDown]
        public void PutTheSwitchBack() => CarriedLoads.On = CarriedLoads.Default;

        [Test]
        public void EveryStepKeepsTheOneBeforeAndNoneIsWideOrHidesTheHead()
        {
            ArtCatalog catalog = ArtCatalogBuilder.Build();
            CarriedLoads.On = false;
            Assert.IsFalse(CarriedLoads.Load(catalog), "switched off, the old bundles are drawn");
            CarriedLoads.On = true;
            Assert.IsTrue(CarriedLoads.Load(catalog), "every piece is in the file");
            Dictionary<string, MeshFilter> piece = catalog.Find(ArtMapping.CarriedLoads).Model.GetComponentsInChildren<MeshFilter>(true).ToDictionary(f => f.name);
            CollectionAssert.AreEquivalent(CarriedLoads.Names, piece.Keys);
            foreach (CarryKind kind in Kinds)
            {
                Assert.AreNotEqual(CarriedLoads.ArmsName(kind, 0), CarriedLoads.ArmsName(kind, 1));
                for (int step = CarriedLoads.LastArms; step < CarriedLoads.Sizes.Length; step++)
                    Assert.AreEqual(CarriedLoads.ArmsName(kind, CarriedLoads.LastArms), CarriedLoads.ArmsName(kind, step), "his arms stay full, " + kind + " " + CarriedLoads.Sizes[step]);

                int[] tris = new int[CarriedLoads.Sizes.Length];
                var size = new Bounds[CarriedLoads.Sizes.Length];
                for (int step = 0; step < CarriedLoads.Sizes.Length; step++)
                {
                    string what = kind + " " + CarriedLoads.Sizes[step];
                    bool inArms = step <= CarriedLoads.LastArms, back = step >= CarriedLoads.BackFrom;
                    List<Vector3> p = Points(piece[inArms ? CarriedLoads.ArmsName(kind, step) : back ? CarriedLoads.BackName(kind, step) : CarriedLoads.HipsName(kind)], out tris[step]);
                    // His hands in the carrying pose: between 0.30 and 0.39 before him and 1.08 to 1.27 up, over the six classes.
                    ClearOfHisHead(p, inArms ? new Vector3(0f, 1.15f, -0.36f) : Vector3.zero, inArms ? 0.29f : 0.35f, what);
                    size[step] = new Bounds(p[0], Vector3.zero);
                    foreach (Vector3 v in p) size[step].Encapsulate(v);
                    // As far over as it ever swings, it stays over the ring he stands on.
                    float over = inArms ? 0.4f * CarriedLoads.Rig.SwayDegrees(step, 1f, 1f) : back ? CarriedLoads.Rig.SwayDegrees(step, 1f, 1f) : 0f, foot = back ? 0.5f : 0f;
                    float wide = p.Max(v => Mathf.Abs(v.x) * Mathf.Cos(over * Mathf.Deg2Rad) + Mathf.Abs(v.y - foot) * Mathf.Sin(over * Mathf.Deg2Rad));
                    Assert.LessOrEqual(wide, UnitRings.Radius + 0.01f, what + " is no wider than his ring");
                    if (!inArms) Assert.Greater(size[step].min.y, 0.2f, what + " clears the ground");
                }
                Assert.Greater(tris[1], tris[0], kind + ": more in his arms at 25");
                Assert.Greater(size[3].center.z, 0.3f, kind + ": the pack is on his back (he faces -Z)");
                Assert.Greater(size[4].max.y, 2.3f, kind + ": the tower stands over his head");
                Assert.Greater(size[4].max.y, size[3].max.y + 0.8f, kind + ": it grows up");
                Assert.LessOrEqual(size[4].size.x, size[3].size.x + 0.01f, kind + ": and not out");
                Assert.LessOrEqual(tris[1] + tris[2] + tris[4], 4800, kind + ": triangles of the heaviest load");
            }
        }

        [Test]
        public void NoWindowIsCutIntoWhatHeCarries()
        {
            foreach (string key in new[] { ArtMapping.CarriedLoads, ArtMapping.CarriedBundle, ArtMapping.BlacksmithOreLump })
                foreach (TeamId team in new[] { TeamId.Azure, TeamId.Crimson })
                    Assert.AreEqual(1f, ArtMaterials.ForTeam(ArtMapping.Spec(key), team).GetFloat(ArtMaterials.CarriedGear), key + " " + team);
            Assert.AreEqual(0f, ArtMaterials.ForTeam(ArtMapping.Spec(ArtMapping.MinerNew), TeamId.Azure).GetFloat(ArtMaterials.CarriedGear), "a fighter is a body already");
        }

        [Test]
        public void TheLoadStaysOnHisFeetUntilHeFalls()
        {
            Assert.AreEqual(0f, CarriedLoads.Rig.DownShare(0f));
            Assert.AreEqual(0f, CarriedLoads.Rig.DownShare(30f), "bent over his strike");
            Assert.AreEqual(1f, CarriedLoads.Rig.DownShare(90f), "flat on his back");
        }

        [Test]
        public void TheCarriedNumberIsSmallAndReadable()
        {
            Assert.GreaterOrEqual(CarryWeightHud.CarriedPx, 12, "never under the smallest text");
            Assert.Less(CarryWeightHud.CarriedPx, CarryWeightHud.NumberPx, "smaller than a pile's on the ground");
            Assert.IsFalse(CriticalMass.Runtime.Hud.Player.HealthBars.DemoEnd(-1, out _), "no bar, no number");
        }

        [Test]
        public void TheHillsMarkStandsOnNobody()
        {
            Assert.IsTrue(DemoHillMark.Over(40, false), "far away it shows the way");
            Assert.IsFalse(DemoHillMark.Over(40, true), "never on a fighter or a kaiju");
            Assert.IsFalse(DemoHillMark.Over(5, false), "he stands before the hill");
            var mark = new Rect(900f, 600f, 120f, 88f);
            Assert.IsTrue(DemoHillMark.Covers(mark, new Vector2(960f, 400f), new Vector2(960f, 640f), 60f), "his head is behind it");
            Assert.IsTrue(DemoHillMark.Covers(mark, new Vector2(960f, 300f), new Vector2(960f, 900f), 200f), "a grown kaiju stands through it");
            Assert.IsFalse(DemoHillMark.Covers(mark, new Vector2(960f, 300f), new Vector2(960f, 560f), 60f), "he stands below it");
            Assert.IsFalse(DemoHillMark.Covers(mark, new Vector2(700f, 500f), new Vector2(700f, 700f), 60f), "he stands beside it");
        }
    }
}
