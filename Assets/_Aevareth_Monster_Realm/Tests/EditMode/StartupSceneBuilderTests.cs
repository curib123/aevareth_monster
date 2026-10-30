using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Aevareth.Core;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Tests.EditMode
{
    public sealed class StartupSceneBuilderTests
    {
        private const string PreviewVariable = "AEVARETH_PREVIEW_DIR";
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private static readonly string[] AuthoredPaths =
        {
            Root + "/Prefabs/Core/AppRoot.prefab", Root + "/Prefabs/Core/AppRoot.prefab.meta",
            Root + "/Scenes/Bootstrap/Bootstrap.unity", Root + "/Scenes/Bootstrap/Bootstrap.unity.meta",
            Root + "/Scenes/Onboarding/Onboarding.unity", Root + "/Scenes/Onboarding/Onboarding.unity.meta",
            "ProjectSettings/EditorBuildSettings.asset"
        };

        [Test]
        public void DefaultPreviewOutputResolvesToTheProjectLogFolder()
        {
            string expected = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "StartupPreviews"));
            bool existed = Directory.Exists(expected);
            try { WithOutput(null, () => Assert.That(ResolveOutput(), Is.EqualTo(expected))); }
            finally { RemoveEmptyTestDirectory(expected, existed); }
        }

        [Test]
        public void AssetsPreviewOutputIsRejectedWithoutAuthoringStartupAssets()
        {
            string rejected = Path.Combine(Application.dataPath, "StartupPreviewCheck-" + Guid.NewGuid().ToString("N"));
            string[] before = Snapshot();
            WithOutput(rejected, () => Assert.Throws<InvalidOperationException>(() => ResolveOutput()));
            Assert.That(Directory.Exists(rejected), Is.False);
            CollectionAssert.AreEqual(before, Snapshot());
        }

        [Test]
        public void NativePreviewsExportNewPngsWithoutSavingStartupAssets()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Assert.That(SceneManager.GetSceneAt(i).isDirty, Is.False, "Preserve unsaved scenes before rendering previews.");
            string output = Path.Combine(JourneySavePaths.DirectoryPath, "startup-previews-" + Guid.NewGuid().ToString("N"));
            string[] names = { "onboarding-portrait.png", "onboarding-landscape.png" };
            string[] before = Snapshot();
            try
            {
                WithOutput(output, StartupSceneBuilder.RenderPreviews);
                foreach (string name in names)
                {
                    byte[] bytes = File.ReadAllBytes(Path.Combine(output, name));
                    Assert.That(bytes.Length, Is.GreaterThan(8));
                    CollectionAssert.AreEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, bytes.Take(8));
                }
                CollectionAssert.AreEqual(before, Snapshot());
            }
            finally
            {
                foreach (string name in names)
                    if (File.Exists(Path.Combine(output, name))) File.Delete(Path.Combine(output, name));
                RemoveEmptyTestDirectory(output, false);
            }
        }

        private static string ResolveOutput()
        {
            try
            {
                return (string)typeof(StartupSceneBuilder).GetMethod("GetPreviewOutputDirectory", BindingFlags.NonPublic | BindingFlags.Static)
                    .Invoke(null, null);
            }
            catch (TargetInvocationException error) { throw error.InnerException; }
        }

        private static void WithOutput(string output, Action assertion)
        {
            string previous = Environment.GetEnvironmentVariable(PreviewVariable);
            try { Environment.SetEnvironmentVariable(PreviewVariable, output); assertion(); }
            finally { Environment.SetEnvironmentVariable(PreviewVariable, previous); }
        }

        private static string[] Snapshot()
        {
            using var hash = SHA256.Create();
            return AuthoredPaths.Select(path => path + ":" + Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(path))) +
                ":" + File.GetLastWriteTimeUtc(path).Ticks).ToArray();
        }

        private static void RemoveEmptyTestDirectory(string path, bool existed)
        {
            if (!existed && Directory.Exists(path) && Directory.GetFileSystemEntries(path).Length == 0) Directory.Delete(path);
        }
    }
}
