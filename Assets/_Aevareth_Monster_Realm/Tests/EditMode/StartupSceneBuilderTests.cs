using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class StartupSceneBuilderTests
    {
        private const string PreviewVariable = "AEVARETH_PREVIEW_DIR";
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private static readonly string[] AuthoredPaths =
        {
            Root + "/Prefabs/Core/AppRoot.prefab",
            Root + "/Scenes/Bootstrap/Bootstrap.unity",
            Root + "/Scenes/Onboarding/Onboarding.unity",
            "ProjectSettings/EditorBuildSettings.asset"
        };

        private sealed class FileBackup
        {
            public string Path;
            public bool Existed;
            public string CopyPath;
            public string Hash;
            public DateTime LastWriteTime;
            public DateTime CreationTime;
            public FileAttributes Attributes;
        }

        private readonly List<FileBackup> _backups = new List<FileBackup>();
        private SceneSetup[] _previousScenes;
        private EditorBuildSettingsScene[] _previousBuildScenes;
        private string _previousPreviewDirectory;
        private string _projectDirectory;
        private string _defaultPreviewDirectory;
        private string _backupDirectory;
        private bool _defaultPreviewDirectoryExisted;
        private bool _logsDirectoryExisted;

        [SetUp]
        public void SetUp()
        {
            if (!Application.isBatchMode)
                Assert.Ignore("Run scene-authoring tests in isolated batch project");

            _previousScenes = EditorSceneManager.GetSceneManagerSetup();
            _previousBuildScenes = EditorBuildSettings.scenes;
            _previousPreviewDirectory = Environment.GetEnvironmentVariable(PreviewVariable);
            _projectDirectory = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."));
            _defaultPreviewDirectory = System.IO.Path.Combine(_projectDirectory, "Logs", "StartupPreviews");
            _defaultPreviewDirectoryExisted = Directory.Exists(_defaultPreviewDirectory);
            _logsDirectoryExisted = Directory.Exists(System.IO.Path.Combine(_projectDirectory, "Logs"));
            _backupDirectory = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "aevareth-startup-builder-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_backupDirectory);
            _backups.Clear();

            string[] importedPaths =
            {
                Root + "/Art/UI/Onboarding/onboarding-cover.png",
                "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Branding/brand_emblem.png",
                "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Backgrounds/readability_gradient.png",
                Root + "/Art/UI/Selection/Enhanced/Fonts/Cinzel.ttf",
                "Assets/Settings/InputSystem_Actions.inputactions"
            };
            foreach (string relativePath in AuthoredPaths.Concat(importedPaths))
            {
                BackUp(System.IO.Path.Combine(_projectDirectory, relativePath));
                if (relativePath.StartsWith("Assets/", StringComparison.Ordinal))
                    BackUp(System.IO.Path.Combine(_projectDirectory, relativePath + ".meta"));
            }
            BackUp(System.IO.Path.Combine(_defaultPreviewDirectory, "onboarding-portrait.png"));
            BackUp(System.IO.Path.Combine(_defaultPreviewDirectory, "onboarding-landscape.png"));
        }

        [TearDown]
        public void TearDown()
        {
            if (_backupDirectory == null) return;
            Environment.SetEnvironmentVariable(PreviewVariable, _previousPreviewDirectory);
            EditorBuildSettings.scenes = _previousBuildScenes;
            foreach (FileBackup backup in _backups)
            {
                if (File.Exists(backup.Path)) File.SetAttributes(backup.Path, FileAttributes.Normal);
                if (backup.Existed)
                {
                    Directory.CreateDirectory(System.IO.Path.GetDirectoryName(backup.Path));
                    File.Copy(backup.CopyPath, backup.Path, true);
                    File.SetCreationTimeUtc(backup.Path, backup.CreationTime);
                    File.SetLastWriteTimeUtc(backup.Path, backup.LastWriteTime);
                    File.SetAttributes(backup.Path, backup.Attributes);
                }
                else if (File.Exists(backup.Path))
                {
                    File.Delete(backup.Path);
                }
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            if (_previousScenes.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(_previousScenes);
            else
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RemoveNewEmptyDirectory(_defaultPreviewDirectory, _defaultPreviewDirectoryExisted);
            RemoveNewEmptyDirectory(System.IO.Path.Combine(_projectDirectory, "Logs"), _logsDirectoryExisted);
            foreach (string file in Directory.GetFiles(_backupDirectory))
            {
                File.SetAttributes(file, FileAttributes.Normal);
                File.Delete(file);
            }
            Directory.Delete(_backupDirectory);
            _backupDirectory = null;
        }

        [Test]
        public void RenderPreviewsWithoutEnvironmentExportsToDefaultLogFolder()
        {
            Environment.SetEnvironmentVariable(PreviewVariable, null);
            // Remove the protected outputs so a stale preview cannot make this test pass.
            foreach (string name in new[] { "onboarding-portrait.png", "onboarding-landscape.png" })
            {
                string path = System.IO.Path.Combine(_defaultPreviewDirectory, name);
                if (File.Exists(path))
                {
                    File.SetAttributes(path, FileAttributes.Normal);
                    File.Delete(path);
                }
            }

            StartupSceneBuilder.RenderPreviews();

            byte[] pngHeader = { 137, 80, 78, 71, 13, 10, 26, 10 };
            foreach (string name in new[] { "onboarding-portrait.png", "onboarding-landscape.png" })
            {
                string path = System.IO.Path.Combine(_defaultPreviewDirectory, name);
                Assert.That(File.Exists(path), Is.True, $"The default preview output should contain {name}.");
                byte[] bytes = File.ReadAllBytes(path);
                Assert.That(bytes.Length, Is.GreaterThan(pngHeader.Length));
                Assert.That(bytes.Take(pngHeader.Length), Is.EqualTo(pngHeader));
            }
        }

        [Test]
        public void BuildAndRenderRejectsAssetsOutputBeforeWritingStartupAssets()
        {
            string invalidOutput = System.IO.Path.Combine(Application.dataPath,
                "StartupBuilderPreviewTest-" + Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable(PreviewVariable, invalidOutput);

            Assert.Throws<InvalidOperationException>(() => StartupSceneBuilder.BuildAndRender());

            foreach (string relativePath in AuthoredPaths)
            {
                string path = System.IO.Path.Combine(_projectDirectory, relativePath);
                FileBackup backup = _backups.Single(item => item.Path == path);
                Assert.That(backup.Existed, Is.True, $"The test requires the existing startup asset {relativePath}.");
                Assert.That(File.Exists(path), Is.True, $"Output validation must preserve {relativePath}.");
                if (!File.Exists(path)) continue;
                Assert.That(HashFile(path), Is.EqualTo(backup.Hash),
                    $"Invalid preview output must be rejected before changing {relativePath}.");
                Assert.That(File.GetLastWriteTimeUtc(path), Is.EqualTo(backup.LastWriteTime),
                    $"Invalid preview output must be rejected before writing {relativePath}.");
            }
        }

        private void BackUp(string path)
        {
            var backup = new FileBackup { Path = path, Existed = File.Exists(path) };
            if (backup.Existed)
            {
                backup.CopyPath = System.IO.Path.Combine(_backupDirectory, _backups.Count + ".backup");
                backup.Hash = HashFile(path);
                backup.LastWriteTime = File.GetLastWriteTimeUtc(path);
                backup.CreationTime = File.GetCreationTimeUtc(path);
                backup.Attributes = File.GetAttributes(path);
                File.Copy(path, backup.CopyPath);
            }
            _backups.Add(backup);
        }

        private static string HashFile(string path)
        {
            using var algorithm = SHA256.Create();
            using var stream = File.OpenRead(path);
            return Convert.ToBase64String(algorithm.ComputeHash(stream));
        }

        private static void RemoveNewEmptyDirectory(string path, bool existed)
        {
            if (!existed && Directory.Exists(path) && Directory.GetFileSystemEntries(path).Length == 0)
                Directory.Delete(path);
        }
    }
}
