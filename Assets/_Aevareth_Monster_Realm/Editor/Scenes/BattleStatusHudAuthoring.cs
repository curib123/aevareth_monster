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
    /// <summary>
    /// Makes the Battle status label above Retreat and Switch large enough to read: bigger bold text with an outline,
    /// rich text for the helpful/harmful colours, and room for four lines. The label keeps its anchors, its right edge
    /// and its bottom edge, so it still sits directly above the two buttons. The enlarged buff, debuff and shield sprites
    /// are told which HUD panels to stay clear of, so they never cover a health number. The overlay keeps its deliberate
    /// override-sorting canvas above both fighters, as the canonical Battle authoring requires (additive, idempotent,
    /// bindings untouched).
    /// </summary>
    public static class BattleStatusHudAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
        private const int FontSize = 32, MinimumFontSize = 22;
        private static readonly Vector2 Size = new Vector2(640f, 150f);
        private static readonly Color OutlineColor = new Color(0f, 0f, 0f, .85f);
        private static readonly Vector2 OutlineDistance = new Vector2(2.5f, -2.5f);

        [MenuItem("Tools/Aevareth/Project/Make Battle Status Text Readable")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var label = new SerializedObject(screen).FindProperty("_playerStatus").objectReferenceValue as Text;
                if (label == null) throw new InvalidOperationException("Battle has no authored status label.");
                var statuses = screen.GetComponent<SkillStatusController>();
                if (statuses == null) throw new InvalidOperationException("Battle has no authored status controller.");
                var statusFields = new SerializedObject(statuses);
                var overlay = statusFields.FindProperty("_statusRoot").objectReferenceValue as RectTransform;
                // Effect overlays keep an override-sorting canvas above both fighters; restore it if an earlier edit dropped it.
                var overlayCanvas = overlay != null ? overlay.GetComponent<Canvas>() : null;
                bool sortingRetained = overlayCanvas == null || overlayCanvas.overrideSorting;
                var keepClear = new[] { "_enemyHealthPanel", "_playerHealthPanel" }
                    .Select(field => (new SerializedObject(screen).FindProperty(field).objectReferenceValue as Component)?.transform as RectTransform)
                    .Where(panel => panel != null).ToArray();
                var keepProperty = statusFields.FindProperty("_keepClear");
                bool wired = keepProperty.arraySize == keepClear.Length;
                for (int i = 0; wired && i < keepClear.Length; i++) wired = keepProperty.GetArrayElementAtIndex(i).objectReferenceValue == keepClear[i];
                var rect = label.rectTransform;
                // Keep the label's current right and bottom edges so it stays directly above Retreat and Switch.
                float right = rect.anchoredPosition.x + rect.rect.width * (1f - rect.pivot.x);
                float bottom = rect.anchoredPosition.y - rect.rect.height * rect.pivot.y;
                var outline = label.GetComponent<Outline>();
                bool applied = sortingRetained && wired && label.fontSize == FontSize && label.resizeTextForBestFit && label.resizeTextMinSize == MinimumFontSize &&
                    label.resizeTextMaxSize == FontSize && label.supportRichText && label.fontStyle == FontStyle.Bold &&
                    label.alignment == TextAnchor.LowerRight && rect.pivot == new Vector2(.5f, 0f) && rect.sizeDelta == Size &&
                    outline != null && outline.effectColor == OutlineColor && outline.effectDistance == OutlineDistance;
                if (applied) return;

                label.fontSize = FontSize; label.resizeTextForBestFit = true;
                label.resizeTextMinSize = MinimumFontSize; label.resizeTextMaxSize = FontSize;
                label.supportRichText = true; label.fontStyle = FontStyle.Bold;
                label.alignment = TextAnchor.LowerRight; label.raycastTarget = false;
                rect.pivot = new Vector2(.5f, 0f); rect.sizeDelta = Size;
                rect.anchoredPosition = new Vector2(right - Size.x * .5f, bottom);
                if (outline == null) outline = label.gameObject.AddComponent<Outline>();
                outline.effectColor = OutlineColor; outline.effectDistance = OutlineDistance; outline.useGraphicAlpha = true;
                if (!sortingRetained) { overlayCanvas.overrideSorting = true; EditorUtility.SetDirty(overlayCanvas); }
                if (!wired)
                {
                    keepProperty.arraySize = keepClear.Length;
                    for (int i = 0; i < keepClear.Length; i++) keepProperty.GetArrayElementAtIndex(i).objectReferenceValue = keepClear[i];
                    statusFields.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorUtility.SetDirty(label); EditorUtility.SetDirty(outline);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Battle.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.BattleStatusHudAuthoring.ApplyBatch</summary>
        public static void ApplyBatch() => Apply();
    }
}
