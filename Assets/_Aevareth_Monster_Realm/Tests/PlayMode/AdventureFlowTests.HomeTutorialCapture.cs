using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>Opt-in camera previews of the tutorial (set AEVARETH_TUTORIAL_CAPTURE_DIR). Camera evidence, not device evidence.</summary>
    public sealed partial class AdventureFlowTests
    {
        // Pointer input uses window coordinates, so the preview target is attached only while rendering.
        internal static IEnumerator CaptureCamera(Camera camera, Vector2Int size, string directory, string name)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            var target = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Texture2D image = null;
            var previousActive = RenderTexture.active;
            try
            {
                Assert.That(target.Create(), Is.True);
                camera.targetTexture = target;
                yield return null; yield return null; yield return null;
                Canvas.ForceUpdateCanvases();
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                if (GraphicsSettings.currentRenderPipeline == null) camera.Render();
                else RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                image = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false);
                image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previousActive;
                camera.targetTexture = null;
                if (image != null) Object.Destroy(image);
                target.Release(); Object.Destroy(target);
            }
            // Let every presenter re-fit to the window before the next pointer interaction.
            yield return null; yield return null; yield return null;
            Canvas.ForceUpdateCanvases();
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
                yield return DestroyAppRoots();   // the persistent AppRoot would otherwise keep the previous in-memory profile
                SeedHomeTutorial(HomeTutorialStatus.Pending, shot.step);
                File.WriteAllText(WorldPath, "{\"version\":14,\"monsterHealth\":[{\"monsterId\":\"flampio\",\"hp\":4}]}");
                yield return LoadScene(HomePath);
                var dialogue = TutorialDialogue();
                yield return WaitForDialogue(dialogue, shot.dialogue);
                yield return new WaitForSecondsRealtime(.5f);
                dialogue.Advance(); yield return new WaitForSecondsRealtime(.3f);
                if (shot.arrow != null)
                {
                    yield return TapThroughDialogue(dialogue);
                    yield return WaitForArrowOn(SceneComponent<HomeTutorialController>().Arrow, shot.arrow);
                    yield return new WaitForSecondsRealtime(.45f);
                }
                yield return CaptureCamera(Camera.main, size, directory, shot.file);
            }

            // Settings > Help with the Replay action, and the skip confirmation.
            yield return DestroyAppRoots();
            SeedHomeTutorial(HomeTutorialStatus.NotOffered);
            yield return LoadScene(HomePath);
            yield return Click(CurrentVisibleUi<Button>("PresentationSettingsButton"));
            yield return Click(FindButton("How to Play"));
            yield return CaptureCamera(Camera.main, size, directory, "06-settings-help-replay");
            yield return Click(FindButton("Replay Home Tutorial"));
            var replayDialogue = TutorialDialogue();
            yield return WaitForDialogue(replayDialogue, "Welcome home");
            yield return new WaitForSecondsRealtime(.4f);
            yield return Click(replayDialogue.GetComponentsInChildren<Button>(true).Single(button => button.name == "Tutorial Skip"));
            var confirm = SceneComponent<SaveDialog>("Tutorial Skip Dialog");
            yield return WaitFor(() => confirm.IsOpen, "The skip confirmation opens.");
            yield return CaptureCamera(Camera.main, size, directory, "07-skip-confirmation");
        }
    }
}
