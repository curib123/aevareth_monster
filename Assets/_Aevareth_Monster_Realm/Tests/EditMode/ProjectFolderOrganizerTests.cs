using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class ProjectFolderOrganizerTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/Tests/Fixtures/FolderOrganizationCheck";
        private Type _organizer;
        private bool _ownsFixture;

        [SetUp]
        public void SetUp()
        {
            _ownsFixture = false;
            Assert.That(PlayerSettings.companyName, Is.EqualTo("CodexValidation"));
            Assert.That(PlayerSettings.productName, Is.EqualTo("AevarethExplorationValidated"));
            _organizer = typeof(StartupSceneBuilder).Assembly.GetType("Aevareth.Editor.ProjectFolderOrganizer");
            Assert.That(_organizer, Is.Not.Null, "An explicit Editor tool must own folder changes.");
            Assert.That(Directory.Exists(Root), Is.False, "Do not overwrite an existing fixture.");
            AssetDatabase.CreateFolder("Assets/_Aevareth_Monster_Realm/Tests/Fixtures", "FolderOrganizationCheck");
            _ownsFixture = true;
        }

        [TearDown]
        public void TearDown()
        {
            if (_ownsFixture && AssetDatabase.IsValidFolder(Root)) AssetDatabase.DeleteAsset(Root);
        }

        [Test]
        public void MovingAnAssetPreservesContentGuidAndLabels()
        {
            string source = Create("source.txt", "authored content\n");
            string destination = Root + "/Nested/destination.txt";
            string guid = AssetDatabase.AssetPathToGUID(source);
            AssetDatabase.SetLabels(AssetDatabase.LoadMainAssetAtPath(source), new[] { "keep-artist-label" });
            Move(new[] { source }, new[] { destination });
            Assert.That(File.Exists(source), Is.False);
            Assert.That(File.ReadAllText(destination), Is.EqualTo("authored content\n"));
            Assert.That(AssetDatabase.AssetPathToGUID(destination), Is.EqualTo(guid));
            Assert.That(AssetDatabase.GetLabels(AssetDatabase.LoadMainAssetAtPath(destination)), Does.Contain("keep-artist-label"));
        }

        [Test]
        public void AMissingSourceCannotBeConfusedWithAnUnrelatedExistingDestination()
        {
            string destination = Create("designer.txt", "existing designer content");
            Assert.Throws<InvalidOperationException>(() => Move(new[] { Root + "/missing.txt" }, new[] { destination }));
            Assert.That(File.ReadAllText(destination), Is.EqualTo("existing designer content"));
        }

        [Test]
        public void FolderNamesKeepRequestedCaseWhenASiblingAssetSharesTheirPrefix()
        {
            string source = Create("SkillStatus.txt", "keep");
            Move(new[] { source }, new[] { Root + "/Skills/SkillStatus.txt" });
            Assert.That(Directory.GetDirectories(Root).Select(Path.GetFileName), Does.Contain("Skills"));
        }

        [Test]
        public void AnExistingDestinationRejectsTheWholePlanBeforeAnyMove()
        {
            string first = Create("first.txt", "first");
            string second = Create("second.txt", "second");
            string occupied = Create("occupied.txt", "designer content");
            Assert.Throws<InvalidOperationException>(() => Move(new[] { first, second }, new[] { Root + "/Moved/first.txt", occupied }));
            Assert.That(File.ReadAllText(first), Is.EqualTo("first"));
            Assert.That(File.ReadAllText(second), Is.EqualTo("second"));
            Assert.That(File.ReadAllText(occupied), Is.EqualTo("designer content"));
            Assert.That(Directory.Exists(Root + "/Moved"), Is.False);
        }

        [Test]
        public void DuplicateDestinationsRejectTheWholePlan()
        {
            string first = Create("first.txt", "first");
            string second = Create("second.txt", "second");
            Assert.Throws<InvalidOperationException>(() => Move(new[] { first, second }, new[] { Root + "/same.txt", Root + "/same.txt" }));
            Assert.That(File.Exists(first) && File.Exists(second), Is.True);
        }

        [TestCase("Assets/../ProjectSettings/moved.txt")]
        [TestCase("Assets/_Aevareth_Monster_Realm/../moved.txt")]
        [TestCase("Assets/OtherGame/moved.txt")]
        public void DestinationsOutsideTheGameRootAreRejected(string destination)
        {
            string source = Create("source.txt", "keep");
            Assert.Throws<InvalidOperationException>(() => Move(new[] { source }, new[] { destination }));
            Assert.That(File.ReadAllText(source), Is.EqualTo("keep"));
        }

        [Test]
        public void DirtyLoadedScenesPreventFolderChanges()
        {
            string source = Create("source.txt", "keep");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var unsaved = new GameObject("Unsaved designer work");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(unsaved, scene);
            EditorSceneManager.MarkSceneDirty(scene);
            try
            {
                Assert.Throws<InvalidOperationException>(() => Move(new[] { source }, new[] { Root + "/moved.txt" }));
                Assert.That(scene.isDirty && unsaved != null && File.Exists(source), Is.True);
            }
            finally
            {
                if (setup.Any(item => item.isLoaded && item.isActive && !string.IsNullOrEmpty(item.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        private static string Create(string name, string content)
        {
            string path = Root + "/" + name;
            File.WriteAllText(path, content);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return path;
        }

        private void Move(string[] sources, string[] destinations)
        {
            try { _organizer.GetMethod("MoveAssets").Invoke(null, new object[] { sources, destinations }); }
            catch (TargetInvocationException exception) { throw exception.InnerException; }
        }
    }

    public sealed class ProjectFolderOrganizationAppliedTests
    {
        [Test]
        public void RepeatingOrganizationPreservesCanonicalAssetsAndRetirementLabels()
        {
            const string root = "Assets/_Aevareth_Monster_Realm";
            Assert.That(PlayerSettings.companyName, Is.EqualTo("CodexValidation"));
            Assert.That(PlayerSettings.productName, Is.EqualTo("AevarethExplorationValidated"));
            foreach (string folder in new[] { "/Runtime/UI", "/Runtime/Adventure", "/Editor" })
                Assert.That(Directory.GetFiles(root + folder, "*.cs"), Is.Empty, "Apply the explicit migration before this integration check.");
            foreach (string folder in new[] { "/Runtime/UI/Skills", "/Runtime/Adventure/Monsters", "/Editor/Skills" })
                Assert.That(Directory.GetDirectories(root + Path.GetDirectoryName(folder)).Select(Path.GetFileName), Does.Contain(Path.GetFileName(folder)));

            string[] before = Snapshot(root);
            ProjectFolderOrganizer.Organize();
            CollectionAssert.AreEqual(before, Snapshot(root));
            foreach (string path in new[] { "/Editor/Legacy/CelestialSceneBuilder.cs", "/Tests/Fixtures/LegacySettingsHost.prefab" })
                Assert.That(AssetDatabase.GetLabels(AssetDatabase.LoadMainAssetAtPath(root + path)), Does.Contain("aevareth-obsolete"));
            foreach (string path in new[] { "/Editor/Shared/CelestialChromeBuilder.cs", "/Editor/Shared/CelestialPanelBuilder.cs", "/Editor/Scenes/GildedSceneBuilder.cs" })
                Assert.That(AssetDatabase.GetLabels(AssetDatabase.LoadMainAssetAtPath(root + path)), Does.Not.Contain("aevareth-obsolete"));
        }

        private static string[] Snapshot(string root)
        {
            using (var hash = SHA256.Create())
                return Directory.GetFiles(root, "*", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal)
                    .Select(path => path + ":" + (path.EndsWith(".cs") || path.EndsWith(".meta")
                        ? Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(path))) : "")).ToArray();
        }
    }
}
