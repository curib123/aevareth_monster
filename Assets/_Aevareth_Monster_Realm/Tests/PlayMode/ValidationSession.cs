using System.IO;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.PlayMode
{
    [SetUpFixture]
    public sealed class ValidationSession
    {
        [OneTimeSetUp]
        public void Begin()
        {
            RequireSafeStorage();
#if UNITY_EDITOR
            if (JourneySavePaths.IsTestSession) Directory.CreateDirectory(JourneySavePaths.DirectoryPath);
#endif
        }

        public static void RequireSafeStorage()
        {
#if UNITY_EDITOR
            if (JourneySavePaths.IsTestSession) return;
#endif
            Assert.That(Application.companyName, Is.EqualTo("CodexValidation"), "Launch MAIN Editor validation with AEVARETH_TEST_SESSION set to a fresh token.");
            Assert.That(Application.productName, Is.EqualTo("AevarethExplorationValidated"));
        }

        [OneTimeTearDown]
        public void End()
        {
#if UNITY_EDITOR
            if (!JourneySavePaths.IsTestSession) return;
            foreach (string key in new[] { AevarethUiPreferences.MutedKey, AevarethUiPreferences.ReducedMotionKey,
                AevarethUiPreferences.ReducedFlashKey, AevarethUiPreferences.UiVolumeKey,
                AevarethUiPreferences.MusicVolumeKey, AevarethUiPreferences.WorldSfxVolumeKey })
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
#endif
        }
    }
}
