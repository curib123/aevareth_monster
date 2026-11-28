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
    /// Styles the two saved status labels beside their health plates and keeps the
    /// fighter effects above the arena artwork and clear of the health plates.
    /// </summary>
    public static class BattleStatusHudAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
        private const int FontSize = 32, MinimumFontSize = 22;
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
                var screenFields = new SerializedObject(screen);
                var playerLabel = screenFields.FindProperty("_playerStatus").objectReferenceValue as Text;
                var enemyLabel = screenFields.FindProperty("_enemyStatus").objectReferenceValue as Text;
                if (playerLabel == null || enemyLabel == null)
                    throw new InvalidOperationException("Battle requires both authored status labels.");
                var statuses = screen.GetComponent<SkillStatusController>();
                if (statuses == null) throw new InvalidOperationException("Battle has no authored status controller.");
                var statusFields = new SerializedObject(statuses);
                var overlay = statusFields.FindProperty("_statusRoot").objectReferenceValue as RectTransform;
                // Effect overlays keep an override-sorting canvas above both fighters; restore it if an earlier edit dropped it.
                var overlayCanvas = overlay != null ? overlay.GetComponent<Canvas>() : null;
                bool sortingRetained = overlayCanvas == null || overlayCanvas.overrideSorting;
                var keepClear = new[] { "_enemyHealthPanel", "_playerHealthPanel" }
                    .Select(field => (screenFields.FindProperty(field).objectReferenceValue as Component)?.transform as RectTransform)
                    .Where(panel => panel != null).ToArray();
                var keepProperty = statusFields.FindProperty("_keepClear");
                bool wired = keepProperty.arraySize == keepClear.Length;
                for (int i = 0; wired && i < keepClear.Length; i++) wired = keepProperty.GetArrayElementAtIndex(i).objectReferenceValue == keepClear[i];
                bool playerStyled = StyleLabel(playerLabel, TextAnchor.LowerRight);
                bool enemyStyled = StyleLabel(enemyLabel, TextAnchor.MiddleLeft);
                var enemyRect = enemyLabel.rectTransform;
                Vector2 previousPosition = enemyRect.anchoredPosition, previousSize = enemyRect.sizeDelta;
                screen.GetComponent<BattleStageLayout>().AuthorEnemyStatusPosition();
                bool enemyMoved = previousPosition != enemyRect.anchoredPosition || previousSize != enemyRect.sizeDelta;
                if (sortingRetained && wired && !playerStyled && !enemyStyled && !enemyMoved) return;
                if (!sortingRetained) { overlayCanvas.overrideSorting = true; EditorUtility.SetDirty(overlayCanvas); }
                if (!wired)
                {
                    keepProperty.arraySize = keepClear.Length;
                    for (int i = 0; i < keepClear.Length; i++) keepProperty.GetArrayElementAtIndex(i).objectReferenceValue = keepClear[i];
                    statusFields.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Battle.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static bool StyleLabel(Text label, TextAnchor alignment)
        {
            var outline = label.GetComponent<Outline>();
            bool styled = label.fontSize == FontSize && label.resizeTextForBestFit &&
                label.resizeTextMinSize == MinimumFontSize && label.resizeTextMaxSize == FontSize &&
                label.supportRichText && label.fontStyle == FontStyle.Bold && label.alignment == alignment &&
                !label.raycastTarget && outline != null && outline.effectColor == OutlineColor &&
                outline.effectDistance == OutlineDistance && outline.useGraphicAlpha;
            if (styled) return false;
            label.fontSize = FontSize;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = MinimumFontSize;
            label.resizeTextMaxSize = FontSize;
            label.supportRichText = true;
            label.fontStyle = FontStyle.Bold;
            label.alignment = alignment;
            label.raycastTarget = false;
            if (outline == null) outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = OutlineColor;
            outline.effectDistance = OutlineDistance;
            outline.useGraphicAlpha = true;
            return true;
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.BattleStatusHudAuthoring.ApplyBatch</summary>
        public static void ApplyBatch() => Apply();
    }
}
