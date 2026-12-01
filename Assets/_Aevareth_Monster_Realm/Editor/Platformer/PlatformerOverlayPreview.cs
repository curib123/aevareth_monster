using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    public static class PlatformerOverlayPreview
    {
        [MenuItem("Tools/Aevareth/Project/Capture Course Navigation Artwork")]
        public static void CaptureNavigationArtwork()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string output = System.Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrWhiteSpace(System.Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION")) ||
                string.IsNullOrWhiteSpace(output) || Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath), System.StringComparison.OrdinalIgnoreCase))
                throw new System.InvalidOperationException("A scoped session and preview directory outside Assets are required.");
            Directory.CreateDirectory(output);
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity");
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                course.gameObject.SetActive(true);
                var modal = (GameObject)new SerializedObject(course).FindProperty("_pauseRoot").objectReferenceValue;
                modal.SetActive(true);
                var canvas = course.GetComponentsInChildren<Canvas>(true).Single(item => item.name == "Platformer HUD");
                var camera = course.CourseCamera; camera.scene = scene;
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1f;
                var player = course.GetComponentsInChildren<Rigidbody2D>(true).Single();
                camera.transform.position = new Vector3(player.position.x + 2f, player.position.y + 2f, -10f);
                foreach (int height in new[] { 960, 1200 })
                    StartupSceneBuilder.RenderPreview(canvas, camera, 540, height, Path.Combine(output, "course-pause-540x" + height + ".png"));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        /// <summary>
        /// Camera previews of the Verdant slide lesson on the saved course HUD: the swipe guide at moments of its loop, or the old
        /// tap arrow when the course has not been given the guide. Writes only to AEVARETH_PREVIEW_DIR.
        /// </summary>
        [MenuItem("Tools/Aevareth/Project/Capture Slide Gesture")]
        public static void CaptureSlideGesture()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string output = System.Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrWhiteSpace(System.Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION")) ||
                string.IsNullOrWhiteSpace(output) || Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath), System.StringComparison.OrdinalIgnoreCase))
                throw new System.InvalidOperationException("A scoped session and preview directory outside Assets are required.");
            Directory.CreateDirectory(output);
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity");
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                course.gameObject.SetActive(true);
                var canvas = course.GetComponentsInChildren<Canvas>(true).Single(item => item.name == "Platformer HUD");
                var camera = course.CourseCamera; camera.scene = scene;
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1f;
                camera.GetComponent<PlatformerCamera>().SnapToTarget();

                var tutorial = course.GetComponentInChildren<FirstWorldTutorialView>(true);
                var fields = new SerializedObject(tutorial);
                var lessons = fields.FindProperty("_movementLessons");
                var slide = Enumerable.Range(0, lessons.arraySize).Select(index => lessons.GetArrayElementAtIndex(index))
                    .Single(lesson => lesson.FindPropertyRelative("Id").stringValue == "verdant-slide");
                var start = (RectTransform)slide.FindPropertyRelative("Highlight").objectReferenceValue;
                var end = slide.FindPropertyRelative("SwipeTo").objectReferenceValue as RectTransform;
                var swipe = fields.FindProperty("_movementSwipe")?.objectReferenceValue as TutorialSwipePresenter;
                var arrow = (TutorialArrowPresenter)fields.FindProperty("_movementArrow").objectReferenceValue;
                ((GameObject)fields.FindProperty("_movementPanel").objectReferenceValue).SetActive(true);
                ((UnityEngine.UI.Text)fields.FindProperty("_movementLabel").objectReferenceValue).text = slide.FindPropertyRelative("Touch").stringValue;

                // Before the guide existed the lesson held the shared arrow at full strength; the edit-mode loop never fades it in.
                void HoldArrow()
                {
                    arrow.Hide(); arrow.Show(start);
                    typeof(TutorialArrowPresenter).GetField("_visibility", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(arrow, 1f);
                    typeof(TutorialArrowPresenter).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(arrow, null);
                }
                foreach (int height in new[] { 960, 1200 })
                {
                    if (swipe == null || end == null)
                    {
                        StartupSceneBuilder.RenderPreview(canvas, camera, 540, height, Path.Combine(output, "slide-arrow-540x" + height + ".png"), HoldArrow);
                        continue;
                    }
                    foreach (float seconds in new[] { .15f, .4f, .62f, .85f, 1.1f, 1.45f })
                        StartupSceneBuilder.RenderPreview(canvas, camera, 540, height,
                            Path.Combine(output, "slide-swipe-" + Mathf.RoundToInt(seconds * 100f).ToString("000") + "-540x" + height + ".png"),
                            () => swipe.Preview(start, end, seconds));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [MenuItem("Tools/Aevareth/Project/Capture Platformer Overlay")]
        public static void Capture()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            const string output = "Logs/PlatformerOverlay";
            Directory.CreateDirectory(output);
            string stage = File.Exists(output + "/before.png") ? "after" : "before";
            var scene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
            var courseScene = EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity");
            try
            {
                var owner = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var canvas = owner.GetComponent<Canvas>();
                var course = courseScene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                SceneManager.MoveGameObjectToScene(course.gameObject, scene);
                typeof(WorldMapScreen).GetField("_activeCourse", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(owner, course);
                var camera = course.CourseCamera;
                camera.scene = scene;
                var player = course.GetComponentsInChildren<Rigidbody2D>(true).Single();
                camera.transform.position = new Vector3(player.position.x + 2f, player.position.y + 2f, -10f);
                typeof(WorldMapScreen).GetMethod("ActivatePlatformerCourse", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(owner, new object[] { canvas, camera });
                var background = (RectTransform)new SerializedObject(owner.GetComponent<PortraitFrame>()).FindProperty("_background").objectReferenceValue;
                StartupSceneBuilder.RenderPreview(canvas, camera, 540, 960, output + "/" + stage + ".png");
                File.WriteAllText(output + "/" + stage + ".txt", "idle Editor preview; no Play Mode or saves; atlasBackdropActive=" + background.gameObject.activeSelf +
                    "; atlasBackdropAlpha=" + background.GetComponent<UnityEngine.UI.Image>().color.a);
                Debug.Log("PLATFORMER_OVERLAY_CAPTURED: " + stage + "; atlasBackdropActive=" + background.gameObject.activeSelf);
            }
            finally { EditorSceneManager.ClosePreviewScene(courseScene); EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
