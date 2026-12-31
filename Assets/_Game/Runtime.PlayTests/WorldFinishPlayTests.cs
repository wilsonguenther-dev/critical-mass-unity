using System.Collections;
using CriticalMass.Runtime.View.Dressing;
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
            }
        }
    }
}
