using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>Adds editable contacts for newly authored continuous-ground battle paintings.</summary>
    public static partial class BattleGroundPerspectiveAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
        private const string SelectionVariable = "AEVARETH_BATTLE_GROUND_ELEMENTS";
        private static readonly Vector2 PlayerContact = new Vector2(315f, 835f);
        private static readonly Vector2 EnemyContact = new Vector2(805f, 1205f);

        [MenuItem("Tools/Aevareth/Project/Author Comfortable Battle Spacing")]
        public static void AuthorComfortableSpacing()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string original = File.ReadAllText(ScenePath);
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var serialized = new SerializedObject(stage);
                var anchors = serialized.FindProperty("_elementGroundAnchors");
                for (int i = 0; i < anchors.arraySize; i++)
                {
                    var item = anchors.GetArrayElementAtIndex(i);
                    var player = item.FindPropertyRelative("Player");
                    var enemy = item.FindPropertyRelative("Enemy");
                    // Only migrate the previous shared placement; keep subsequent Inspector edits.
                    if (player.vector2Value == PlayerContact && enemy.vector2Value == EnemyContact)
                    {
                        player.vector2Value = new Vector2(285f, 805f);
                        enemy.vector2Value = new Vector2(835f, 1265f);
                    }
                }
                AdjustSize("_nearCompanionSize", new Vector2(480f, 455f), new Vector2(455f, 430f));
                AdjustSize("_farCompanionSize", new Vector2(380f, 340f), new Vector2(365f, 325f));
                AdjustSize("_waterFarCompanionSize", new Vector2(365f, 335f), new Vector2(350f, 320f));
                if (!serialized.ApplyModifiedPropertiesWithoutUndo()) return;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save battle spacing.");
                // Keep Unity's unrelated object ordering and whitespace normalizations out of this narrow edit.
                string saved = File.ReadAllText(ScenePath);
                const string blockPattern = @"(?ms)^--- !u!114 &-?\d+\r?\n.*?(?=^--- !u!|\z)";
                string stageBlock = Regex.Matches(saved, blockPattern).Cast<Match>()
                    .Single(match => match.Value.Contains("  _elementGroundAnchors:")).Value;
                string retained = Regex.Replace(original, blockPattern, match =>
                    match.Value.Contains("  _elementGroundAnchors:") ? stageBlock : match.Value);
                File.WriteAllText(ScenePath, retained, new UTF8Encoding(false));
                AssetDatabase.ImportAsset(ScenePath);
                Debug.Log("Saved wider battle spacing with normalized near/far silhouette sizes.");

                void AdjustSize(string name, Vector2 previous, Vector2 next)
                {
                    var property = serialized.FindProperty(name);
                    if (property.vector2Value == previous) property.vector2Value = next;
                }
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Project/Author Battle Ground Perspective")]
        public static void AuthorSelected()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var selected = SelectedElements();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var serialized = new SerializedObject(stage);
                var anchors = serialized.FindProperty("_elementGroundAnchors");
                if (anchors == null) throw new InvalidOperationException("Battle ground anchor settings are missing.");
                var existing = new HashSet<int>();
                for (int i = 0; i < anchors.arraySize; i++)
                    if (!existing.Add(anchors.GetArrayElementAtIndex(i).FindPropertyRelative("Element").enumValueIndex))
                        throw new InvalidOperationException("Remove duplicate ground anchors before authoring additional elements.");
                int added = 0;
                foreach (MapElement element in selected)
                {
                    if (existing.Contains((int)element)) continue; // Preserve designer tuning on repeat runs.
                    int index = anchors.arraySize++;
                    var item = anchors.GetArrayElementAtIndex(index);
                    item.FindPropertyRelative("Element").enumValueIndex = (int)element;
                    item.FindPropertyRelative("Player").vector2Value = PlayerContact;
                    item.FindPropertyRelative("Enemy").vector2Value = EnemyContact;
                    existing.Add((int)element);
                    added++;
                }
                if (added == 0) { Debug.Log("Battle ground contacts already authored; existing settings retained."); return; }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save battle ground contacts.");
                Debug.Log("Authored " + added + " battle ground contact pairs. Adjust each element in the BattleStageLayout Inspector after reviewing its artwork.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Project/Author Natural Battle Ground")]
        public static void AuthorNaturalGround()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                int changed = DisableGroundHaloRings(stage);
                if (changed == 0) { Debug.Log("Battle ground rings are already disabled."); return; }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save natural battle ground settings.");
                Debug.Log("Disabled " + changed + " decorative ground rings; contact shadows and halo references are retained.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Disable only the authored decoration under the two ground halo sockets.</summary>
        public static int DisableGroundHaloRings(BattleStageLayout stage)
        {
            if (stage == null) throw new ArgumentNullException(nameof(stage));
            var serialized = new SerializedObject(stage);
            var roots = new[]
            {
                serialized.FindProperty("_enemyHalo")?.objectReferenceValue as RectTransform,
                serialized.FindProperty("_playerHalo")?.objectReferenceValue as RectTransform
            };
            string[] names = { "Enemy Ground Halo", "Player Ground Halo" };
            for (int i = 0; i < roots.Length; i++)
                if (roots[i] == null || roots[i].name != names[i])
                    throw new InvalidOperationException("The authored " + names[i] + " socket is missing or changed.");
            var groups = roots.Select(root => root.GetComponentsInChildren<BattleRingGraphic>(true)).ToArray();
            if (groups.Any(group => group.Length == 0))
                throw new InvalidOperationException("The expected ground ring graphics are missing from a halo socket.");
            int changed = 0;
            foreach (var ring in groups.SelectMany(group => group))
                if (ring.enabled) { ring.enabled = false; changed++; }
            return changed;
        }

        [MenuItem("Tools/Aevareth/Project/Author Default Battle Perspective Scale")]
        public static void AuthorPerspectiveScale()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                int changed = CalibrateDefaultFarSizes(stage);
                if (changed == 0) { Debug.Log("Battle perspective sizes already authored or customized; existing values retained."); return; }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save battle perspective sizes.");
                Debug.Log("Calibrated " + changed + " unchanged far-size defaults; near size and custom values retained.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Adjust only the original far-size defaults; preserve all designer overrides.</summary>
        public static int CalibrateDefaultFarSizes(BattleStageLayout stage)
        {
            if (stage == null) throw new ArgumentNullException(nameof(stage));
            var serialized = new SerializedObject(stage);
            var far = serialized.FindProperty("_farCompanionSize");
            var waterFar = serialized.FindProperty("_waterFarCompanionSize");
            if (far == null || waterFar == null)
                throw new InvalidOperationException("The authored battle size settings are missing.");
            int changed = 0;
            if (far.vector2Value.Equals(new Vector2(350f, 285f))) { far.vector2Value = new Vector2(380f, 340f); changed++; }
            if (waterFar.vector2Value.Equals(new Vector2(320f, 255f))) { waterFar.vector2Value = new Vector2(365f, 335f); changed++; }
            if (changed > 0) serialized.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }

        private static IReadOnlyList<MapElement> SelectedElements()
        {
            string raw = Environment.GetEnvironmentVariable(SelectionVariable);
            if (string.IsNullOrWhiteSpace(raw)) return Elements.All;
            var selected = new HashSet<MapElement>();
            foreach (string part in raw.Split(','))
            {
                string name = part.Trim();
                if (name.Equals("land", StringComparison.OrdinalIgnoreCase)) name = nameof(MapElement.Grass);
                else if (name.Equals("terra", StringComparison.OrdinalIgnoreCase)) name = nameof(MapElement.Land);
                if (!Enum.TryParse(name, true, out MapElement element) || !Elements.IsValid(element))
                    throw new InvalidOperationException("Unknown battle element in " + SelectionVariable + ": " + part);
                selected.Add(element);
            }
            if (selected.Count == 0) throw new InvalidOperationException("Select at least one battle element.");
            return Elements.All.Where(selected.Contains).ToArray();
        }
    }
}
