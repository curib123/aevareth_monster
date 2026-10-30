using System.IO;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

[SetUpFixture]
public sealed class ValidationSession
{
    [OneTimeSetUp]
    public void Begin()
    {
        RequireSafeStorage();
        if (JourneySavePaths.IsTestSession) Directory.CreateDirectory(JourneySavePaths.DirectoryPath);
    }

    public static void RequireSafeStorage()
    {
        if (JourneySavePaths.IsTestSession) return;
        Assert.That(Application.companyName, Is.EqualTo("CodexValidation"), "Launch MAIN validation with AEVARETH_TEST_SESSION set to a fresh token.");
        Assert.That(Application.productName, Is.EqualTo("AevarethExplorationValidated"));
    }

    [OneTimeTearDown]
    public void End()
    {
        if (!JourneySavePaths.IsTestSession) return;
        foreach (string key in new[] { AevarethUiPreferences.MutedKey, AevarethUiPreferences.ReducedMotionKey,
            AevarethUiPreferences.ReducedFlashKey, AevarethUiPreferences.UiVolumeKey,
            AevarethUiPreferences.MusicVolumeKey, AevarethUiPreferences.WorldSfxVolumeKey })
            PlayerPrefs.DeleteKey(key);
        PlayerPrefs.Save();
    }
}
