using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        /// <summary>
        /// The real Home Settings page: Auto is the default, each preset applies its tier and frame cap through the running app,
        /// the FPS limit cycles back to Auto, the choice is saved, and Auto can be restored at any time. With
        /// AEVARETH_SETTINGS_CAPTURE_DIR set (graphics batch Editor) the page is also rendered at three portrait sizes.
        /// </summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator SettingsGraphicsQualityAppliesSavesAndReturnsToAuto()
        {
            PlayerPrefs.DeleteKey(AevarethUiPreferences.GraphicsModeKey);
            PlayerPrefs.DeleteKey(AevarethUiPreferences.FpsLimitKey);
            try
            {
                yield return DestroyAppRoots();
                SeedHomeTutorial(HomeTutorialStatus.NotOffered);
                yield return LoadScene(HomePath);
                yield return Click(CurrentVisibleUi<Button>("PresentationSettingsButton"));
                var label = Resources.FindObjectsOfTypeAll<Text>().Single(t => t.gameObject.scene.IsValid() && t.name == "Graphics Quality Label");
                Assert.That(label.gameObject.activeInHierarchy, Is.True, "The Graphics block is on the open Settings page.");
                Assert.That(AevarethUiPreferences.GraphicsMode, Is.EqualTo(GraphicsQualityMode.Auto), "A new install starts on Auto.");
                StringAssert.StartsWith("Graphics - Auto (", label.text);

                yield return Click(FindButton("Graphics Smooth"));
                Assert.That(AevarethUiPreferences.GraphicsMode, Is.EqualTo(GraphicsQualityMode.Smooth));
                Assert.That(GraphicsQualityService.Tier, Is.EqualTo(GraphicsTier.Smooth));
                Assert.That(Application.targetFrameRate, Is.EqualTo(30));
                Assert.That(label.text, Is.EqualTo("Graphics - Smooth"));
                Assert.That(FindButton("Graphics Smooth").transform.Find("Selected Marker").gameObject.activeSelf, Is.True, "The chosen mode is marked.");
                Assert.That(FindButton("Graphics Auto").transform.Find("Selected Marker").gameObject.activeSelf, Is.False);

                yield return Click(FindButton("Graphics High"));
                Assert.That(GraphicsQualityService.Tier, Is.EqualTo(GraphicsTier.High));
                Assert.That(Application.targetFrameRate, Is.EqualTo(60));

                var fps = FindButton("Graphics FPS");
                var fpsLabel = fps.GetComponentInChildren<Text>(true);
                Assert.That(fpsLabel.text, Is.EqualTo("FPS\nAuto"));
                yield return Click(fps);
                Assert.That(AevarethUiPreferences.FpsLimit, Is.EqualTo(30)); Assert.That(fpsLabel.text, Is.EqualTo("FPS\n30"));
                Assert.That(Application.targetFrameRate, Is.EqualTo(30), "A manual FPS limit overrides the preset's cap.");
                for (int i = 0; i < 6 && AevarethUiPreferences.FpsLimit != 0; i++) yield return Click(fps);
                Assert.That(AevarethUiPreferences.FpsLimit, Is.Zero, "The limit cycles back to Auto.");
                Assert.That(Application.targetFrameRate, Is.EqualTo(60));

                string directory = System.Environment.GetEnvironmentVariable("AEVARETH_SETTINGS_CAPTURE_DIR");
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                    foreach (var size in new[] { new Vector2Int(1080, 1920), new Vector2Int(1080, 2400), new Vector2Int(720, 1280) })
                        yield return CaptureCamera(Camera.main, size, directory, "settings-graphics-high-" + size.x + "x" + size.y);
                }

                yield return Click(FindButton("Graphics Auto"));
                Assert.That(AevarethUiPreferences.GraphicsMode, Is.EqualTo(GraphicsQualityMode.Auto));
                StringAssert.StartsWith("Graphics - Auto (", label.text);

                // The choice survives a restart of the app.
                yield return Click(FindButton("Graphics Medium"));
                yield return DestroyAppRoots();
                yield return LoadScene(HomePath);
                yield return null; yield return null; // AppRoot applies the saved choice on its first frames.
                Assert.That(AevarethUiPreferences.GraphicsMode, Is.EqualTo(GraphicsQualityMode.Medium));
                Assert.That(GraphicsQualityService.Tier, Is.EqualTo(GraphicsTier.Medium), "The saved preset is applied on the next launch.");
            }
            finally
            {
                PlayerPrefs.DeleteKey(AevarethUiPreferences.GraphicsModeKey);
                PlayerPrefs.DeleteKey(AevarethUiPreferences.FpsLimitKey);
                GraphicsQualityService.Release();
            }
        }
    }
}
