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
    /// Narrow, idempotent authoring for the two saved elemental-condition labels. Runtime code only binds the live
    /// BattleState values; this tool owns the fixed scene hierarchy, styling and serialized references.
    /// </summary>
    public static class BattleConditionHudAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
        private static readonly Color Gold = new Color(1f, .83f, .49f);
        private static readonly Color OutlineColor = new Color(0f, 0f, 0f, .88f);

        [MenuItem("Tools/Aevareth/Project/Author Battle Condition Indicators")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                Transform content = screen.transform.Find("Portrait Content") ?? screen.transform;
                Text enemy = FindOrCreate(content, "EnemyConditionIndicator", 540f, 1740f, 900f, 28f, TextAnchor.MiddleCenter);
                Text player = FindOrCreate(content, "PlayerConditionIndicator", 388f, 660f, 590f, 28f, TextAnchor.MiddleLeft);
                Configure(enemy);
                Configure(player);

                var fields = new SerializedObject(screen);
                fields.FindProperty("_enemyCondition").objectReferenceValue = enemy;
                fields.FindProperty("_playerCondition").objectReferenceValue = player;
                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(screen);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Battle.");
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>Read-only readiness check used by the explicit skill-production gate.</summary>
        public static bool HasSavedBindings()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var screen = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).SingleOrDefault();
                if (screen == null) return false;
                var fields = new SerializedObject(screen);
                var enemy = fields.FindProperty("_enemyCondition")?.objectReferenceValue as Text;
                var player = fields.FindProperty("_playerCondition")?.objectReferenceValue as Text;
                return enemy != null && player != null && enemy != player &&
                    enemy.name == "EnemyConditionIndicator" && player.name == "PlayerConditionIndicator";
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.BattleConditionHudAuthoring.ApplyBatch</summary>
        public static void ApplyBatch() => Apply();

        private static Text FindOrCreate(Transform parent, string name, float x, float y, float width, float height,
            TextAnchor alignment)
        {
            Text label = parent.Find(name)?.GetComponent<Text>();
            if (label == null) label = AdventureUiBuilder.Label(name, parent, string.Empty, x, y, width, height, 20);
            else AdventureUiBuilder.Place(label.rectTransform, x, y, width, height);
            label.alignment = alignment;
            return label;
        }

        private static void Configure(Text label)
        {
            label.fontSize = 20;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 16;
            label.resizeTextMaxSize = 20;
            label.fontStyle = FontStyle.Bold;
            label.color = Gold;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.gameObject.SetActive(false);
            var outline = label.GetComponent<Outline>() ?? label.gameObject.AddComponent<Outline>();
            outline.effectColor = OutlineColor;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            outline.useGraphicAlpha = true;
            EditorUtility.SetDirty(label);
            EditorUtility.SetDirty(outline);
        }
    }
}
