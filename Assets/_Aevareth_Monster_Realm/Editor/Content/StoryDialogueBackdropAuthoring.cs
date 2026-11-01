using System;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Adds the fixed, one-shot soft-focus backdrop beneath the existing dialogue presentation.</summary>
    public static class StoryDialogueBackdropAuthoring
    {
        private const string PrefabPath = "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/StoryDialogue.prefab";
        private const string BackdropName = "Dialogue Backdrop Blur";
        private const string ShadeName = "Dialogue Backdrop Shade";

        [MenuItem("Tools/Aevareth/Story/Author Dialogue Backdrop Blur")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string guid = AssetDatabase.AssetPathToGUID(PrefabPath);
            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("The existing dialogue prefab is missing.");
            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null) throw new InvalidOperationException("The existing dialogue prefab could not be opened.");
            try
            {
                AuthorInto(root, root.GetComponent<StoryDialogueView>());
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out bool saved);
                if (!saved || AssetDatabase.AssetPathToGUID(PrefabPath) != guid)
                    throw new InvalidOperationException("The dialogue prefab could not be saved with its original GUID.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        internal static void AuthorInto(GameObject root, StoryDialogueView view)
        {
            if (root == null || view == null || view.gameObject != root)
                throw new InvalidOperationException("The existing dialogue owner is missing.");
            var captureFade = root.GetComponent<CanvasGroup>();
            if (captureFade == null) captureFade = root.AddComponent<CanvasGroup>();
            captureFade.alpha = 1;
            captureFade.interactable = true;
            captureFade.blocksRaycasts = true;
            Transform existing = root.transform.Find(BackdropName);
            CanvasGroup fade;
            RawImage capture;
            if (existing == null)
            {
                var backdrop = new GameObject(BackdropName, typeof(RectTransform), typeof(CanvasGroup), typeof(RawImage));
                backdrop.layer = root.layer;
                backdrop.transform.SetParent(root.transform, false);
                var rect = (RectTransform)backdrop.transform;
                rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
                fade = backdrop.GetComponent<CanvasGroup>();
                fade.interactable = false; fade.blocksRaycasts = false;
                capture = backdrop.GetComponent<RawImage>();
                capture.color = Color.white; capture.raycastTarget = false;
                var shade = new GameObject(ShadeName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                shade.layer = root.layer;
                shade.transform.SetParent(backdrop.transform, false);
                var shadeRect = (RectTransform)shade.transform;
                shadeRect.anchorMin = Vector2.zero; shadeRect.anchorMax = Vector2.one;
                shadeRect.offsetMin = Vector2.zero; shadeRect.offsetMax = Vector2.zero;
                var image = shade.GetComponent<Image>();
                image.color = new Color(.02f, .06f, .06f, .20f); image.raycastTarget = false;
                existing = backdrop.transform;
            }
            else
            {
                fade = existing.GetComponent<CanvasGroup>();
                capture = existing.GetComponent<RawImage>();
                var shade = existing.Find(ShadeName);
                if (existing.parent != root.transform || fade == null || capture == null || shade == null || shade.GetComponent<Image>() == null)
                    throw new InvalidOperationException("The existing dialogue backdrop hierarchy has changed.");
            }

            existing.SetAsFirstSibling();
            existing.gameObject.SetActive(false);
            var fields = new SerializedObject(view);
            var fadeField = fields.FindProperty("_backdropFade");
            var captureField = fields.FindProperty("_backdrop");
            var captureFadeField = fields.FindProperty("_captureFade");
            if (fadeField == null || captureField == null || captureFadeField == null)
                throw new InvalidOperationException("The dialogue presenter is missing its backdrop bindings.");
            fadeField.objectReferenceValue = fade;
            captureField.objectReferenceValue = capture;
            captureFadeField.objectReferenceValue = captureFade;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
