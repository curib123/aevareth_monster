using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Tests.EditMode
{
    public sealed class ProjectFolderOrganizerTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        [Serializable] private sealed class Register { public Retirement[] obsolete = Array.Empty<Retirement>(); }
        [Serializable] private sealed class Retirement { public string asset = "", guid = "", replacement = "", reason = "", retainedFor = ""; }

        [Test]
        public void CanonicalSourceFoldersRemainApplied()
        {
            foreach (string folder in new[] { "/Runtime/UI", "/Runtime/Adventure", "/Editor" })
                Assert.That(Directory.GetFiles(Root + folder, "*.cs"), Is.Empty);
            foreach (string folder in new[] { "/Runtime/UI/Skills", "/Runtime/Adventure/Monsters", "/Editor/Skills" })
                Assert.That(Directory.GetDirectories(Root + Path.GetDirectoryName(folder)).Select(Path.GetFileName), Does.Contain(Path.GetFileName(folder)));
        }

        [Test]
        public void RetainedAssetsMatchTheirRecordedGuidsReplacementsAndLabels()
        {
            var register = JsonUtility.FromJson<Register>(File.ReadAllText(Root + "/Editor/Organization/folder-organization.json"));
            Assert.That(register.obsolete, Is.Not.Null);
            foreach (var entry in register.obsolete)
            {
                Assert.That(AssetDatabase.GUIDToAssetPath(entry.guid), Is.EqualTo(Root + "/" + entry.asset));
                Assert.That(AssetDatabase.LoadMainAssetAtPath(Root + "/" + entry.replacement), Is.Not.Null);
                Assert.That(entry.reason, Is.Not.Null.And.Not.Empty);
                Assert.That(entry.retainedFor, Is.Not.Null.And.Not.Empty);
                Assert.That(AssetDatabase.GetLabels(AssetDatabase.LoadMainAssetAtPath(Root + "/" + entry.asset)), Does.Contain("aevareth-obsolete"));
            }
        }

        [Test]
        public void ActiveSharedAuthorsRemainAvailableForNewWork()
        {
            foreach (string path in new[] { "/Editor/Shared/CelestialChromeBuilder.cs", "/Editor/Shared/CelestialPanelBuilder.cs", "/Editor/Scenes/GildedSceneBuilder.cs" })
                Assert.That(AssetDatabase.GetLabels(AssetDatabase.LoadMainAssetAtPath(Root + path)), Does.Not.Contain("aevareth-obsolete"));
        }

        [TestCase("Assets/../ProjectSettings/moved.txt")]
        [TestCase(Root + "/../moved.txt")]
        [TestCase(Root + "/asset.prefab.meta")]
        public void RetirementPathsCannotEscapeTheGameRootOrAddressMetadata(string path)
        {
            var validate = typeof(ProjectFolderOrganizer).GetMethod("RequireGamePath", BindingFlags.NonPublic | BindingFlags.Static);
            var error = Assert.Throws<TargetInvocationException>(() => validate.Invoke(null, new object[] { path }));
            Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void UnsavedScenesPreventExplicitLabelChanges()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                Assert.That(SceneManager.GetSceneAt(i).isDirty, Is.False, "Preserve existing unsaved scenes before this fixture.");
            var previous = EditorSceneManager.GetSceneManagerSetup().Where(item => !string.IsNullOrEmpty(item.path)).ToArray();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var unsaved = new GameObject("Unsaved designer work");
            SceneManager.MoveGameObjectToScene(unsaved, scene);
            EditorSceneManager.MarkSceneDirty(scene);
            try
            {
                Assert.Throws<InvalidOperationException>(ProjectFolderOrganizer.Organize);
                Assert.That(scene.isDirty && unsaved != null, Is.True);
            }
            finally
            {
                if (previous.Any(item => item.isLoaded))
                {
                    if (!previous.Any(item => item.isActive)) previous[Array.FindIndex(previous, item => item.isLoaded)].isActive = true;
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                }
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
