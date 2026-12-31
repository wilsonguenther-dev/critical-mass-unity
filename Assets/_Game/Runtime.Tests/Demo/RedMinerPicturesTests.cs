using System.IO;
using System.Linq;
using CriticalMass.Runtime.Hud.Ui;
using CriticalMass.Runtime.Menu;
using CriticalMass.Runtime.Menus;
using CriticalMass.Sim.Config;
using CriticalMass.Sim.Core;
using NUnit.Framework;
using UnityEngine;

namespace CriticalMass.Runtime.Tests
{
    /// <summary>
    /// The Crimson Miner's crystals are red in the match, so they are red on every picture of him too: the two sides never
    /// share one, today's set or the new one.
    /// </summary>
    public sealed class RedMinerPicturesTests
    {
        static readonly string[] Parts = { "card-miner", "head-miner", "face-miner", "figure-miner" };

        [TearDown]
        public void Back() => NewMenuPictures.On = NewMenuPictures.Default;

        /// <summary>Strong blue of the paint, by the game's own rule (CMToonCrystalRed), as a share of what is there.</summary>
        static float Blue(string file)
        {
            var t = new Texture2D(2, 2);
            Assert.IsTrue(t.LoadImage(File.ReadAllBytes("Assets/_Game/Resources/" + file + ".png")), file);
            Color[] all = t.GetPixels().Where(c => c.a > 0.5f).ToArray();
            Object.DestroyImmediate(t);
            return all.Count(c => c.b >= c.r + 0.18f && c.b >= c.g * 0.98f && c.b >= 0.5f) / (float)all.Length;
        }

        [Test]
        public void EveryPictureOfTheCrimsonMinerIsHisOwnAndNotBlue([Values] bool newSet)
        {
            NewMenuPictures.On = newSet;
            string[] shared = Parts.Append(BoldLook.Figure(ClassId.Miner)).ToArray();
            string[] red = Parts.Select(p => WoodSprites.For(p, TeamId.Crimson)).Append(BoldLook.Figure(ClassId.Miner, TeamId.Crimson)).ToArray();
            for (int i = 0; i < red.Length; i++)
            {
                Assert.AreNotEqual(shared[i], red[i]);
                Texture2D a = BoldLook.Load(shared[i]), b = BoldLook.Load(red[i]);
                Assert.IsNotNull(b, red[i]);
                Assert.AreEqual(new Vector2(a.width, a.height), new Vector2(b.width, b.height), red[i] + " fits where the other one was");
                float was = Blue(NewMenuPictures.Path(WoodSprites.Folder, shared[i])), now = Blue(NewMenuPictures.Path(WoodSprites.Folder, red[i]));
                Assert.Less(now, was * 0.35f, red[i] + ": what blue is left is light on steel and the navy scarf");
            }
            Assert.IsNotNull(BoldLook.Load(PictureSlot.ForClass(ClassId.Miner, TeamId.Crimson)[0]), "the knocked-out card has the red one");
        }

        [Test]
        public void ThePickOnHisIconsIsRed()
        {
            foreach (string name in new[] { UiIcons.Attack[(int)ClassId.Miner, 1], UiIcons.ClassBadge[(int)ClassId.Miner, 1] })
                foreach (int t in UiIcons.Tiers) Assert.Less(Blue(UiIcons.Folder + name + "@" + t + "x"), 0.002f, name + " " + t);
        }

        [Test]
        public void NobodyElseAndNoAzurePictureChanges()
        {
            foreach (ClassId c in ClassIds.All)
                foreach (string part in new[] { "card-" + UiIcons.Classes[(int)c], ClassRack.Head(c), ClassRack.Face(c), ClassRack.Figure(c) })
                {
                    Assert.AreEqual(part, WoodSprites.For(part, TeamId.Azure));
                    Assert.AreEqual(c == ClassId.Miner ? part + "-crimson" : part, WoodSprites.For(part, TeamId.Crimson));
                }
        }
    }
}
