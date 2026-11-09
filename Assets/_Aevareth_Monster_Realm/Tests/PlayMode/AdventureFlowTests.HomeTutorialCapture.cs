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
    /// <summary>Opt-in camera previews of the tutorial (set AEVARETH_TUTORIAL_CAPTURE_DIR). Camera evidence, not device evidence.</summary>
    public sealed partial class AdventureFlowTests
    {
        private static IEnumerator CaptureCamera(RenderTexture target, string directory, string name)
        {
            yield return null; yield return null;
            yield return new WaitForEndOfFrame();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), texture.EncodeToPNG());
            Object.Destroy(texture);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator HomeTutorialCameraPreviewsAreRecordedWhenRequested()
        {
            string directory = System.Environment.GetEnvironmentVariable("AEVARETH_TUTORIAL_CAPTURE_DIR");
            if (string.IsNullOrEmpty(directory)) Assert.Ignore("Set AEVARETH_TUTORIAL_CAPTURE_DIR to record the tutorial camera previews.");
            Directory.CreateDirectory(directory);
            var size = new Vector2Int(1080, 1920);
            var shots = new[]
            {
                new { step = 0, dialogue = "Welcome home", arrow = (string)null, file = "01-welcome-dialogue" },
                new { step = 1, dialogue = "After a tough battle", arrow = "Home Sleep Toggle", file = "02-arrow-sleep" },
                new { step = 3, dialogue = "Every monster has a story", arrow = "MonsterCodexButton", file = "03-arrow-codex" },
                new { step = 4, dialogue = "Your Inventory holds", arrow = "Celestial Inventory Bag", file = "04-arrow-inventory-top-edge" },
                new { step = 6, dialogue = "You're ready, Wayfarer", arrow = "ExploreButton", file = "05-arrow-continue" }
            };
            foreach (var shot in shots)
            {
                SeedHomeTutorial(HomeTutorialStatus.Pending, shot.step);
                yield return LoadScene(HomePath);
                var camera = Camera.main;
                var target = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = target;
                var dialogue = TutorialDialogue();
                yield return WaitForDialogue(dialogue, shot.dialogue);
                yield return new WaitForSecondsRealtime(.5f);
                dialogue.Advance(); yield return new WaitForSecondsRealtime(.3f);
                if (shot.arrow == null)
                {
                    yield return CaptureCamera(target, directory, shot.file);
                }
                else
                {
                    yield return TapThroughDialogue(dialogue);
                    yield return WaitForArrowOn(SceneComponent<HomeTutorialController>().Arrow, shot.arrow);
                    yield return new WaitForSecondsRealtime(.45f);
                    yield return CaptureCamera(target, directory, shot.file);
                }
                camera.targetTexture = null;
                target.Release(); Object.Destroy(target);
            }

            // Settings > Help with the Replay action, and the skip confirmation.
            SeedHomeTutorial(HomeTutorialStatus.NotOffered);
            yield return LoadScene(HomePath);
            var helpCamera = Camera.main;
            // Pointer input uses window coordinates, so clicks happen before and after (never during) a preview render.
            yield return Click(CurrentVisibleUi<Button>("PresentationSettingsButton"));
            yield return Click(FindButton("How to Play"));
            var helpTarget = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
            helpCamera.targetTexture = helpTarget;
            yield return CaptureCamera(helpTarget, directory, "06-settings-help-replay");
            helpCamera.targetTexture = null;
            yield return Click(FindButton("Replay Home Tutorial"));
            var replayDialogue = TutorialDialogue();
            yield return WaitForDialogue(replayDialogue, "Welcome home");
            yield return new WaitForSecondsRealtime(.4f);
            yield return Click(replayDialogue.GetComponentsInChildren<Button>(true).Single(button => button.name == "Tutorial Skip"));
            var confirm = SceneComponent<SaveDialog>("Tutorial Skip Dialog");
            yield return WaitFor(() => confirm.IsOpen, "The skip confirmation opens.");
            helpCamera.targetTexture = helpTarget;
            yield return CaptureCamera(helpTarget, directory, "07-skip-confirmation");
            helpCamera.targetTexture = null;
            helpTarget.Release(); Object.Destroy(helpTarget);
        }
    }
}
