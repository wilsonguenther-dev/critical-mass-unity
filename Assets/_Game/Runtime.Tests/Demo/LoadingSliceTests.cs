using CriticalMass.Runtime.Menus;
using CriticalMass.Runtime.View.Dressing;
using NUnit.Framework;

namespace CriticalMass.Runtime.Tests.Demo
{
    /// <summary>a1-faster-start S3: the world build takes a bigger slice only while the loading screen is fully opaque, the small
    /// one everywhere else, and the loading steps keep their order.</summary>
    public sealed class LoadingSliceTests
    {
        [Test]
        public void TheSliceIsBigOnlyBehindTheOpaqueScreen()
        {
            Assert.AreEqual(WorldView.OpaqueBuildBudgetMs, WorldView.BuildSliceMs(true), 1e-9);
            Assert.AreEqual(WorldView.BuildBudgetMs, WorldView.BuildSliceMs(false), 1e-9, "fading, closed, or the menu: the small slice");
            Assert.Greater(WorldView.OpaqueBuildBudgetMs, WorldView.BuildBudgetMs);
            Assert.LessOrEqual(WorldView.OpaqueBuildBudgetMs, 25.0, "the bar and its dots still move every frame");
            Assert.IsFalse(LoadingScreen.Opaque, "EditMode: no screen is open");
        }

        [Test]
        public void TheLoadingStepsKeepTheirOrder()
        {
            Assert.AreEqual(0, (int)LoadStep.World);
            Assert.AreEqual(1, (int)LoadStep.Dressing);
            Assert.AreEqual(2, (int)LoadStep.Views);
            Assert.AreEqual(3, (int)LoadStep.WarmUp);
            Assert.AreEqual(4, LoadingScreen.StepLabels.Length);
        }
    }
}
