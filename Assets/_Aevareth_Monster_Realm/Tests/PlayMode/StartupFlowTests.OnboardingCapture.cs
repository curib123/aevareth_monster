using System.Collections;
using System.IO;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>Opt-in camera previews of Title and Character Creation (set AEVARETH_ONBOARDING_CAPTURE_DIR). Camera evidence, not device evidence.</summary>
    public sealed partial class StartupFlowTests
    {
        private static readonly Vector2Int[] OnboardingCaptureSizes = { new Vector2Int(720, 1280), new Vector2Int(1080, 1920), new Vector2Int(1080, 2400) };

        [UnityTest, Timeout(600000)]
        public IEnumerator OnboardingCameraPreviewsAreRecordedWhenRequested()
        {
            string directory = System.Environment.GetEnvironmentVariable("AEVARETH_ONBOARDING_CAPTURE_DIR");
            if (string.IsNullOrEmpty(directory)) Assert.Ignore("Set AEVARETH_ONBOARDING_CAPTURE_DIR to record the onboarding camera previews.");
            Directory.CreateDirectory(directory);
            yield return LaunchRaw();
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(JourneyStartup.TitleScene));
            foreach (var size in OnboardingCaptureSizes)
                yield return AdventureFlowTests.CaptureCamera(CaptureCameraFor(Title), size, directory, $"01-title-{size.x}x{size.y}");
            yield return Click(Title.NewGameButton);
            yield return WaitScene(JourneyStartup.CharacterScene);
            var screen = Object.FindAnyObjectByType<ChoiceSelectionScreen>();
            foreach (var size in OnboardingCaptureSizes)
                yield return AdventureFlowTests.CaptureCamera(CaptureCameraFor(screen), size, directory, $"02-character-{size.x}x{size.y}");
            SetDetails();
            yield return AdventureFlowTests.CaptureCamera(CaptureCameraFor(screen), new Vector2Int(1080, 2400), directory, "03-character-filled-1080x2400");
            Assert.That(File.Exists(ProfilePath), Is.False, "Capturing must not save a journey.");
        }

        private static Camera CaptureCameraFor(Component screen)
        {
            var canvas = screen.GetComponentInParent<Canvas>();
            return canvas != null && canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
        }
    }
}
