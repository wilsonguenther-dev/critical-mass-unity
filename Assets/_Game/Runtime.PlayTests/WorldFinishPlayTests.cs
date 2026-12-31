using System.Collections;
using CriticalMass.Runtime.View.Dressing;
using CriticalMass.Sim.Core;
using CriticalMass.Sim.Grid;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace CriticalMass.Runtime.PlayTests
{
    /// <summary>World finish (demo/world-look): what only a built world can show.</summary>
    public sealed class WorldFinishPlayTests
    {
        const string BootScene = "Assets/_Game/Scenes/Boot.unity";

        [TearDown]
        public void TearDown() => WorldView.SliceInEditor = false;

        /// <summary>Step 1. Fails before the fix, in the one-frame build and in a player's sliced one: the corner triangles ask for
        /// the ground material while the groups build, before the path map exists, and it stayed without one all match.</summary>
        [UnityTest]
        public IEnumerator TheGroundReadsThePathMapThatWasMadeForIt()
        {
            foreach (bool sliced in new[] { false, true })
            {
                WorldView.SliceInEditor = sliced;
                SceneManager.LoadScene(BootScene);
                yield return null;
                yield return null;
                for (int f = 0; f < 3000 && (WorldView.Building || Object.FindAnyObjectByType<WorldView>() == null); f++) yield return null;
                yield return null;
                WorldView view = Object.FindAnyObjectByType<WorldView>();
                if (view == null || view.Plan == null) Assert.Ignore("no dressed world (kit not imported)");
                Assert.IsNotNull(view.GroundShown, "ground material");
                Assert.IsNotNull(view.FieldShown, "path map");
                Assert.AreSame(view.FieldShown, view.GroundShown.GetTexture("_FieldTex"), "the ground reads its path map (sliced build: " + sliced + ")");
                Assert.AreSame(view.ShadeShown, view.GroundShown.GetTexture("_ContactTex"), "and its contact shade (sliced build: " + sliced + ")");
                Assert.AreEqual(1f, view.GroundShown.GetFloat("_ContactAmount"), "switched on");
            }
        }

        /// <summary>Step 4: the seam follows the grid: a barricade put up in the match gets one.</summary>
        [UnityTest]
        public IEnumerator TheContactShadeFollowsABlockPutUp()
        {
            SceneManager.LoadScene(BootScene);
            yield return null;
            yield return null;
            for (int f = 0; f < 3000 && (WorldView.Building || Object.FindAnyObjectByType<WorldView>() == null); f++) yield return null;
            yield return null;
            WorldView view = Object.FindAnyObjectByType<WorldView>();
            if (view == null || view.Plan == null) Assert.Ignore("no dressed world (kit not imported)");
            for (int f = 0; f < 600 && view.ShadeUpdates == 0; f++) yield return null;
            int had = view.ShadeUpdates;
            Assert.Greater(had, 0, "made with the world");
            World w = Object.FindAnyObjectByType<CriticalMass.Runtime.Game.SimDriverBehaviour>().World;
            int cx = (int)w.Map.Hill.X + 6, cz = (int)w.Map.Hill.Z;
            MapGrid.SetCell(w, cx, cz, Cell.Barricade);
            for (int f = 0; f < 600 && view.ShadeUpdates == had; f++) yield return null;
            Assert.Greater(view.ShadeUpdates, had, "worked out again after a cell changed");
        }
    }
}
