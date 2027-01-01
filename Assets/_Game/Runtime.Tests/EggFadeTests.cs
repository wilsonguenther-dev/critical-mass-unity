using System.Collections.Generic;
using CriticalMass.Runtime.Camera;
using CriticalMass.Runtime.View.Art;
using CriticalMass.Runtime.View.Dressing;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>
    /// The egg that is really drawn. The painted one is a body with bones, so it was missing from a list of plain meshes: everybody who fed it and
    /// turned round to the hill stood behind it. Here the real egg is built and every one of its renderers is asked.
    /// </summary>
    public sealed class EggFadeTests
    {
        readonly List<GameObject> _made = new List<GameObject>();

        [TearDown]
        public void After()
        {
            StoneGhost.Off();
            foreach (GameObject go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        WorldView World(bool painted, out List<Renderer> drawn)
        {
            var root = new GameObject("Egg Fade Test");
            _made.Add(root);
            ArtEntry entry = painted ? ArtCatalog.Load()?.Find(ArtMapping.KaijuEggPainted) : null;
            if (painted && entry == null) Assert.Ignore("the painted egg is not in this project");
            WorldKitCatalog kit = WorldKitCatalog.Load();
            var toon = new Material(Shader.Find("CM/Toon"));
            ShrineEgg egg = ShrineEgg.Build(root.transform, kit.Find(ShrineEgg.Piece), Matrix4x4.Translate(new Vector3(56f, 2.95f, -8f)), src => toon, null, entry);
            Assert.AreEqual(painted, egg.Painted != null);
            var view = root.AddComponent<WorldView>();
            view.EggForTests(egg);
            drawn = new List<Renderer>();
            foreach (Renderer r in egg.GetComponentsInChildren<Renderer>(false)) if (r.enabled) drawn.Add(r);
            Assert.IsNotEmpty(drawn);
            return view;
        }

        /// <summary>Every kaiju that walks: all that draws it is see-through, whatever face it is given meanwhile, and is as it was afterwards.</summary>
        [Test]
        public void AKaijuGoesAsAWholeAndComesBack([Values(ArtMapping.YoungKaijuJuvenile, ArtMapping.KaijuHatchling, ArtMapping.KaijuAdult)] string key)
        {
            ArtEntry entry = ArtCatalog.Load()?.Find(key);
            if (entry == null) Assert.Ignore("no " + key + " in this project");
            var root = new GameObject("Kaiju Fade Test");
            _made.Add(root);
            var m = new ModelView(entry, root.transform, key);
            Material one = new Material(Shader.Find("CM/Toon")), two = new Material(one);
            m.SetMaterial(one);
            var own = new List<Material[]>();
            foreach (Renderer r in m.Renderers) own.Add(r.sharedMaterials);
            for (int mode = 5; mode <= 6; mode++)
            {
                m.SeeThrough = mode;
                m.SetMaterial(two);
                int worn = 0;
                for (int i = 0; i < m.Renderers.Length; i++)
                {
                    if (FighterLod.RoleOf(m.Renderers[i].name) == FighterLod.Role.Shadow) continue;
                    worn++;
                    foreach (Material s in m.Renderers[i].sharedMaterials)
                    {
                        Assert.AreEqual((float)mode, s.GetFloat("_Ghost"), m.Renderers[i].name);
                        Assert.Greater(s.renderQueue, 3000, m.Renderers[i].name);
                    }
                }
                Assert.Greater(worn, 0);
                m.SetMaterial(one);
            }
            m.SeeThrough = 0;
            for (int i = 0; i < own.Count; i++) CollectionAssert.AreEqual(own[i], m.Renderers[i].sharedMaterials, m.Renderers[i].name + ": as it was");
        }

        /// <summary>He stands at (56, 9.5), the lens beyond the egg: everything that draws the egg is see-through, keeps its line and its shadow, and is as it was afterwards.</summary>
        [Test]
        public void EverythingThatDrawsTheEggIsSeeThroughWhileItHidesHim([Values(true, false)] bool painted)
        {
            WorldView view = World(painted, out List<Renderer> drawn);
            var own = new List<Material[]>();
            foreach (Renderer r in drawn) own.Add(r.sharedMaterials);
            Vector3 lens = new Vector3(56f, 4f, -5f), feet = new Vector3(56f, 1.5f, -9.5f);
            void Frame(bool hidden, bool there = true)
            {
                StoneGhost.Ahead(lens, 1 / 60f);
                StoneGhost.Want(0, lens, feet, hidden, false, 1 / 60f);
                StoneGhost.Want(1, lens, lens, false, false, 1 / 60f);
                StoneGhost.Draw(view, there, 1 / 60f);
            }
            for (int i = 0; i < 60; i++) Frame(true);
            Assert.AreEqual(1f, StoneGhost.EggAmount, 1e-4f);
            foreach (Renderer r in drawn)
            {
                Assert.IsTrue(StoneGhost.Wears(r), r.name);
                Material[] now = r.sharedMaterials;
                Material last = now[now.Length - 1];
                Assert.AreEqual(4f, last.GetFloat("_Ghost"), r.name);
                Assert.Greater(last.renderQueue, 3000, r.name);
                Assert.IsTrue(last.GetShaderPassEnabled("SRPDefaultUnlit") && last.GetShaderPassEnabled("ShadowCaster"), r.name + ": its line and its shadow stay");
            }
            for (int i = 0; i < 90; i++) Frame(false);
            for (int i = 0; i < drawn.Count; i++) CollectionAssert.AreEqual(own[i], drawn[i].sharedMaterials, drawn[i].name + ": as it was");
        }
    }
}
