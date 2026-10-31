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
