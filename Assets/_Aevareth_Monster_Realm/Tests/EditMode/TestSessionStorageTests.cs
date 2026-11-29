using System;
using System.IO;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class TestSessionStorageTests
    {
        private static Type Paths
        {
            get
            {
                var type = typeof(AppRoot).Assembly.GetType("Aevareth.Core.JourneySavePaths");
                Assert.That(type, Is.Not.Null, "A canonical safe-storage owner must isolate explicit Editor test sessions.");
                return type;
            }
        }

        private static string ResolveDirectory(string session) =>
            (string)Paths.GetMethod("ResolveDirectory", BindingFlags.Public | BindingFlags.Static)
                .Invoke(null, new object[] { session });

        private static string PathProperty(string name) =>
            (string)Paths.GetProperty(name, BindingFlags.Public | BindingFlags.Static).GetValue(null);

        [Test]
        public void UnsetSessionPreservesThePlayersExistingSaveDirectory()
        {
            Assert.That(ResolveDirectory(null), Is.EqualTo(Application.persistentDataPath));
            Assert.That(ResolveDirectory(string.Empty), Is.EqualTo(Application.persistentDataPath));
        }

        [Test]
        public void ExplicitHostedBatchArgumentUsesTheSameStorageValidation()
        {
            var read = Paths.GetMethod("ReadBatchSessionArgument", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(read, Is.Not.Null);
            Assert.That(read.Invoke(null, new object[] { new[] { "Unity", "-batchmode" } }), Is.Null);
            string token = (string)read.Invoke(null, new object[] { new[] { "Unity", "-aevarethTestSession", "ci-123" } });
            Assert.That(token, Is.EqualTo("ci-123"));
            Assert.That(ResolveDirectory(token), Does.EndWith(Path.Combine("AevarethTests", token)));
            foreach (var args in new[] {
                new[] { "-aevarethTestSession" },
                new[] { "-aevarethTestSession", "-batchmode" },
                new[] { "-aevarethTestSession", "first", "-aevarethTestSession", "second" } })
            {
                var error = Assert.Throws<TargetInvocationException>(() => read.Invoke(null, new object[] { args }));
                Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
            }
        }

        [Test]
        public void ExplicitSessionStaysUnderThisProjectsTempDirectory()
        {
            string expected = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "AevarethTests", "safe_session-123"));
            Assert.That(ResolveDirectory("safe_session-123"), Is.EqualTo(expected));
        }

        [TestCase("../player")]
        [TestCase("..")]
        [TestCase("C:/outside")]
        [TestCase("C:\\outside")]
        [TestCase("nested/session")]
        [TestCase("nested\\session")]
        [TestCase(" ")]
        public void UnsafeSessionNamesAreRejectedBeforeStorageAccess(string session)
        {
            Type paths = Paths;
            var error = Assert.Throws<TargetInvocationException>(() => ResolveDirectory(session));
            Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
        }

        [Test]
        public void AppRootWorldWritesOnlyTheExplicitTestDocument()
        {
            string session = Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION");
            Assert.That(session, Is.Not.Null.And.Not.Empty, "Launch this fixture with an explicit test-session token.");
            string directory = ResolveDirectory(session);
            string world = PathProperty("WorldPath");
            Assert.That(world, Is.EqualTo(Path.Combine(directory, "world-progress.json")));
            Assert.That(PathProperty("ProfilePath"), Is.EqualTo(Path.Combine(directory, "journey-profile.json")));
            Assert.That(File.Exists(world), Is.False, "Use a fresh test-session token for this storage fixture.");
            Directory.CreateDirectory(directory);
            var owner = new GameObject("Scoped default storage");
            owner.SetActive(false);
            try
            {
                Assert.That(owner.AddComponent<AppRoot>().World.Save(), Is.True);
                Assert.That(File.Exists(world), Is.True);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
                if (File.Exists(world)) File.Delete(world);
            }
        }

        [Test]
        public void AnInMemoryWorldSessionStillCreatesNoDefaultSave()
        {
            string path = PathProperty("WorldPath");
            bool existed = File.Exists(path);
            var session = new WorldSession();
            Assert.That(session.Save(), Is.True);
            Assert.That(File.Exists(path), Is.EqualTo(existed));
        }

        [Test]
        public void PresentationPreferenceWritesLeaveThePlayersKeyUntouched()
        {
            string session = Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION");
            Assert.That(session, Is.Not.Null.And.Not.Empty, "Launch this fixture with an explicit test-session token.");
            ResolveDirectory(session);
            const string original = "Aevareth.Presentation.Muted";
            string expected = "Aevareth.Tests." + session + "." + original;
            Assert.That(AevarethUiPreferences.MutedKey, Is.EqualTo(expected));
            bool existed = PlayerPrefs.HasKey(original);
            int value = PlayerPrefs.GetInt(original);
            try
            {
                AevarethUiPreferences.Muted = true;
                Assert.That(PlayerPrefs.GetInt(expected), Is.EqualTo(1));
                Assert.That(PlayerPrefs.HasKey(original), Is.EqualTo(existed));
                Assert.That(PlayerPrefs.GetInt(original), Is.EqualTo(value));
            }
            finally
            {
                PlayerPrefs.DeleteKey(expected);
                PlayerPrefs.Save();
            }
        }
    }
}
