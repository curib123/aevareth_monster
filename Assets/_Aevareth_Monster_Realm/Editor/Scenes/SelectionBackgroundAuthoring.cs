using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>
    /// Gives Character Creation and Starter Selection one fullscreen background. The authored terrace painting sat inside the
    /// safe-area root and kept its 9:16 shape, so a taller phone showed it as a boxed panel between dark bars. The new image is a
    /// child of the canvas itself and covers the whole screen; the old image is hidden, not deleted. Re-running changes nothing.
    /// </summary>
    public static class SelectionBackgroundAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/Scenes/";
        public const string BackgroundName = "Fullscreen Realm";
        public const string OldBackgroundName = "Selection Realm";
        public const string HeaderRuleName = "Gilded Setup Header Rule";

        private static readonly string[][] Screens =
        {
            new[] { "Character Creation", "Character Selection Canvas" },
            new[] { "Starter Selection", "Starter Selection Canvas" },
        };

        [MenuItem("Tools/Aevareth/Project/Author Fullscreen Selection Backgrounds")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            foreach (var screen in Screens) Author(Root + screen[0] + "/" + screen[0] + ".unity", screen[1]);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.SelectionBackgroundAuthoring.ApplyBatch</summary>
        public static void ApplyBatch() => Apply();

        private static void Author(string scenePath, string canvasName)
        {
            var scene = SceneManager.GetSceneByPath(scenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                Transform canvas = null;
                foreach (var go in scene.GetRootGameObjects()) if (go.name == canvasName) canvas = go.transform;
                if (canvas == null) throw new InvalidOperationException(scenePath + " has no " + canvasName + ".");
                var safeArea = canvas.Find("Safe Area");
                var old = safeArea != null ? safeArea.Find(OldBackgroundName) : null;
                var oldImage = old != null ? old.GetComponent<Image>() : null;
                if (oldImage == null || oldImage.sprite == null) throw new InvalidOperationException(scenePath + " has no terrace image to keep.");

                var existing = canvas.Find(BackgroundName);
                if (existing == null)
                {
                    var go = new GameObject(BackgroundName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(AspectRatioFitter));
                    go.layer = canvas.gameObject.layer;
                    go.transform.SetParent(canvas, false);
                    // Behind every other child, including the hidden atmosphere layers and the safe-area content.
                    go.transform.SetAsFirstSibling();
                    var rect = (RectTransform)go.transform;
                    rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
                    var image = go.GetComponent<Image>();
                    image.sprite = oldImage.sprite; image.color = Color.white; image.raycastTarget = false; image.preserveAspect = false;
                    var fit = go.GetComponent<AspectRatioFitter>();
                    fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    fit.aspectRatio = oldImage.sprite.rect.width / oldImage.sprite.rect.height;
                }
                old.gameObject.SetActive(false);
                // The rule marked where the boxed painting began; across one fullscreen background it is a stray line.
                var rule = safeArea.Find(HeaderRuleName);
                if (rule != null) rule.gameObject.SetActive(false);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + scenePath + ".");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
