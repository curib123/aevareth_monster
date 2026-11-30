using System.IO;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The first scene already carries the loading cover, so launch never shows a blank screen before it.</summary>
    public sealed class BootstrapCoverTests
    {
        [Test]
        public void BootstrapSceneAuthorsTheLoadingCoverAndBindsItToTheController()
        {
            Assert.That(AssetDatabase.GetDependencies(BootstrapCoverAuthoring.ScenePath, false), Does.Contain(BootstrapCoverAuthoring.CoverPath),
                "Bootstrap places the shared loading cover prefab.");
            Assert.That(File.ReadAllText(BootstrapCoverAuthoring.ScenePath), Does.Match(@"_cover: \{fileID: [1-9]\d*\}"),
                "BootstrapController points at the authored cover.");
        }
    }
}
