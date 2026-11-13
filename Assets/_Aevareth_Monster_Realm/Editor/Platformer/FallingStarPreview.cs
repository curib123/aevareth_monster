using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>
    /// Renders the Falling Star's visible events from the saved course scenes in disposable Editor preview scenes. Each frame shows the
    /// world as it looks while one story step is the active one: the props at the stage that step implies, the character the step needs,
    /// and the question mark over them. Camera evidence only: no gameplay runs, no save is read or written.
    /// Select worlds with AEVARETH_AUTHOR_WORLD, steps with AEVARETH_PREVIEW_STEPS (1 to 7 = that step active, 8 = everything done),
    /// the size with AEVARETH_PREVIEW_SIZE and the folder (outside Assets) with AEVARETH_PREVIEW_OUTPUT.
    /// </summary>
    public static class FallingStarPreview
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        /// <summary>Re-authors the courses, then renders them: one Editor session for an author-and-look loop.</summary>
        public static void AuthorAndCapture()
        {
            FallingStarCourseAuthoring.Author();
            Capture();
        }

        [MenuItem("Tools/Aevareth/Story/Capture Falling Star Previews")]
        public static void Capture()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run in a closed batch Unity Editor with an isolated AEVARETH_TEST_SESSION.");
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_OUTPUT");
            if (string.IsNullOrEmpty(output) || Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Set AEVARETH_PREVIEW_OUTPUT to a folder outside Assets.");
            Directory.CreateDirectory(output);
            string only = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            var steps = (Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_STEPS") ?? "2,5,8").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
            var size = (Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_SIZE") ?? "540x960").Split('x').Select(int.Parse).ToArray();
            bool warm = false;
            foreach (var world in FallingStarStory.Worlds)
            {
                if (!string.IsNullOrEmpty(only) && world.Id != only) continue;
                // The first render of an Editor session draws before its textures have streamed in. Draw it once and discard it.
                if (!warm)
                {
                    warm = true;
                    Shot(world, steps[0], output, size[0], size[1]);
                }
                foreach (int step in steps) Shot(world, step, output, size[0], size[1]);
            }
        }

        private static int BeatNumber(string stepId) => int.Parse(stepId.Substring(stepId.LastIndexOf('-') + 1));

        private static void Shot(StoryWorld world, int step, string output, int width, int height)
        {
            var beat = world.Beats[Math.Min(step, FallingStarStory.BeatsPerWorld) - 1];
            string scenePath = Root + "Scenes/Platformer/" + world.Name + ".unity";
            var scene = EditorSceneManager.OpenPreviewScene(scenePath);
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var fields = new SerializedObject(course);
                var authoredText = course.GetComponentsInChildren<Text>(true).ToDictionary(t => t, t => t.text);
                course.gameObject.SetActive(true);
                foreach (var text in authoredText) text.Key.text = text.Value;
                var pause = fields.FindProperty("_pauseRoot").objectReferenceValue as GameObject;
                if (pause != null) pause.SetActive(false);
                var camera = course.CourseCamera;
                var follow = camera.GetComponent<PlatformerCamera>();
                var canvas = course.GetComponentsInChildren<Canvas>(true).Single(c => c.name == "Platformer HUD");
                camera.scene = scene;
                typeof(PlatformerCamera).GetField("_camera", PrivateInstance).SetValue(follow, camera);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                var parallax = course.GetComponentsInChildren<PlatformerParallax>(true);
                foreach (var layer in parallax) typeof(PlatformerParallax).GetMethod("OnEnable", PrivateInstance).Invoke(layer, null);
                var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(p => p.Matches(world.Id, beat.NodeId));
                if (!point.RestoreCheckpoint()) throw new InvalidOperationException("Checkpoint could not restore: " + world.Id + "/" + beat.NodeId);

                // The world as it looks while this step is active.
                int done = step - 1;
                foreach (var prop in course.GetComponentsInChildren<PlatformerStoryProp>(true))
                {
                    int stage = 0;
                    for (int i = 0; i < prop.Steps.Length; i++)
                    {
                        if (BeatNumber(prop.Steps[i]) > done) break;
                        stage = i + 1;
                    }
                    prop.PreviewStage(stage);
                }
                var presentation = course.GetComponent<PlatformerStoryPresentation>();
                Bounds target = default;
                bool haveTarget = false;
                var actors = new SerializedObject(presentation).FindProperty("_actors");
                // At runtime only the characters the story needs are shown. The saved scene has them all authored on.
                for (int i = 0; i < actors.arraySize; i++)
                    (actors.GetArrayElementAtIndex(i).FindPropertyRelative("Visual").objectReferenceValue as GameObject)?.SetActive(false);
                for (int i = 0; i < actors.arraySize; i++)
                {
                    var actor = actors.GetArrayElementAtIndex(i);
                    if (actor.FindPropertyRelative("LocationId").stringValue != beat.NodeId) continue;
                    var visual = actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject;
                    if (visual == null) continue;
                    visual.SetActive(true);
                    foreach (var sprite in visual.GetComponentsInChildren<SpriteRenderer>())
                    {
                        if (sprite.sprite == null) continue;
                        if (!haveTarget) { target = sprite.bounds; haveTarget = true; } else target.Encapsulate(sprite.bounds);
                    }
                }
                var marker = course.GetComponentInChildren<PlatformerQuestMarker>(true);
                // The same bounds the live game uses, so the question mark clears the character's title label.
                if (marker != null && step <= FallingStarStory.BeatsPerWorld && presentation.TryGetVisibleBounds(world.Id, beat.NodeId, out var liveBounds))
                    marker.PreviewAt(liveBounds);
                else if (marker != null && haveTarget && step <= FallingStarStory.BeatsPerWorld) marker.PreviewAt(target);

                string imagePath = Path.Combine(output, world.Id + "-step" + step + ".png");
                StartupSceneBuilder.RenderPreview(canvas, camera, width, height, imagePath, () =>
                {
                    follow.SnapToTarget();
                    foreach (var layer in parallax) typeof(PlatformerParallax).GetMethod("LateUpdate", PrivateInstance).Invoke(layer, null);
                    foreach (var safeArea in canvas.GetComponentsInChildren<AevarethSafeArea>(true))
                        typeof(AevarethSafeArea).GetMethod("Apply", PrivateInstance).Invoke(safeArea, null);
                });
                Debug.Log("FALLING_STAR_PREVIEW " + imagePath);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
