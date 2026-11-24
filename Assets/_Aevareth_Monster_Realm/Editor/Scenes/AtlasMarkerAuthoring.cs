using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Authors the Atlas marker presentation without rebuilding the surrounding scene.</summary>
    public static partial class AtlasMarkerAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity";

        [MenuItem("Tools/Aevareth/Project/Author Atlas Marker Guidance")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldSelectionView>(true)).Single();
                var fields = new SerializedObject(view);
                var enter = fields.FindProperty("_enterButton").objectReferenceValue as Button;
                if (enter == null) throw new InvalidOperationException("The authored Atlas Explore control is missing.");
                enter.gameObject.SetActive(false);
                var nodes = view.GetComponentsInChildren<WorldSelectionNodeView>(true);
                if (nodes.Length != 10 && nodes.Length != 13) throw new InvalidOperationException("The Atlas requires ten original or thirteen expanded world markers.");
                foreach (var node in nodes) StyleMarker(node);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Atlas markers.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        internal static void StyleMarker(WorldSelectionNodeView node)
        {
            var fields = new SerializedObject(node);
            var visual = fields.FindProperty("_visual").objectReferenceValue as RectTransform;
            if (visual == null) throw new InvalidOperationException("A world marker is missing its visual.");
            var nameplate = visual.Find("World Island Nameplate");
            var glow = visual.Find("World Island Glow")?.GetComponent<Image>();
            if (nameplate == null || glow == null) throw new InvalidOperationException("A world marker is missing its authored nameplate or glow.");
            nameplate.gameObject.SetActive(false);
            ((RectTransform)node.transform).sizeDelta = new Vector2(190, 190);
            visual.anchorMin = visual.anchorMax = new Vector2(.5f, .5f);
            visual.anchoredPosition = Vector2.zero;
            glow.gameObject.SetActive(true);
            glow.enabled = false;
            glow.raycastTarget = false;
            AdventureUiBuilder.Place(glow.rectTransform, 0, 0, 180, 180);
            fields.FindProperty("_guidanceGlow").objectReferenceValue = glow;
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static int StyleFoundationGuide(WorldSelectionView view)
        {
            var fields = new SerializedObject(view);
            if (!(fields.FindProperty("_description").objectReferenceValue is Text description))
                throw new InvalidOperationException("Preserve the authored Atlas guide description.");
            var rect = description.rectTransform;
            Vector2 min = new Vector2(.07f, .20f), max = new Vector2(.93f, .62f);
            if (rect.anchorMin == min && rect.anchorMax == max && rect.offsetMin == Vector2.zero && rect.offsetMax == Vector2.zero &&
                description.alignment == TextAnchor.MiddleCenter && description.fontSize == 30 && description.color == GildedArtBuilder.Ink)
                return 0;

            SanctuaryUi.Region(rect, min.x, min.y, max.x, max.y);
            GildedArtBuilder.Format(description, 30);
            description.alignment = TextAnchor.MiddleCenter;
            EditorUtility.SetDirty(rect);
            EditorUtility.SetDirty(description);
            return 1;
        }
    }
}
