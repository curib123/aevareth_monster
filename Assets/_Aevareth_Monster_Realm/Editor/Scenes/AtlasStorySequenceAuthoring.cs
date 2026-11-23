using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>
    /// One story order for all Atlas worlds: a serpentine road of numbered chapters, saved map lists in that order, and each
    /// later world unlocking after its predecessor with passages that follow it. Edits saved owners in place; GUIDs survive.
    /// </summary>
    public static class AtlasStorySequenceAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string AtlasScene = Root + "Scenes/World Map/World Map.unity";
        private const string HomeScene = Root + "Scenes/Home/Home.unity";
        public const string BadgeName = "Chapter Badge";
        private const int Columns = 5;
        private static readonly Vector2 TrailOffset = new Vector2(96f, -88f);
        private static readonly Color TrailColor = new Color(1f, .82f, .43f);

        /// <summary>The ten Falling Star worlds, then every additive element batch in its authored order.</summary>
        public static string[] StoryOrder => PostgameRules.WorldIds.Concat(PlatformerWorldSceneAuthoring.AdditionalWorldIds).ToArray();

        /// <summary>Serpentine road: rows of five, alternating direction, so each chapter sits beside the next.</summary>
        public static Vector2 Position(int index)
        {
            int row = index / Columns, column = index % Columns;
            if (row % 2 == 1) column = Columns - 1 - column;
            return new Vector2(420f + column * 700f, 500f + row * 700f);
        }

        private static MapDefinition Map(string id) => AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");

        [MenuItem("Tools/Aevareth/Atlas/Apply Story Sequence")]
        public static void Apply()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with an explicit AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string[] order = StoryOrder;
            var maps = order.Select(Map).ToArray();
            for (int i = 0; i < maps.Length; i++)
                if (maps[i] == null || maps[i].Id != order[i]) throw new InvalidOperationException("Missing story map: " + order[i]);
            int changed = 0;
            for (int i = PostgameRules.WorldIds.Length; i < maps.Length; i++) changed += ChainMap(maps, i);
            changed += ChainMap(maps, PostgameRules.WorldIds.Length - 1);
            AssetDatabase.SaveAssets();
            for (int i = PostgameRules.WorldIds.Length; i < maps.Length; i++) changed += SyncPassageLabels(maps[i]);
            changed += OrderCatalog(order);
            changed += EditScene(AtlasScene, scene => OrderMapLists(scene, order) + SequenceAtlas(scene, order));
            changed += EditScene(HomeScene, scene => OrderMapLists(scene, order));
            AssetDatabase.SaveAssets();
            Validate();
            Debug.Log("ATLAS_STORY_SEQUENCE: " + order.Length + " chapters; " + (changed == 0 ? "no writes" : changed + " saved changes") + ".");
        }

        // Later chapters unlock after their predecessor; passages lead back to it and on to the next chapter.
        private static int ChainMap(MapDefinition[] maps, int index)
        {
            var map = maps[index];
            int changed = 0;
            if (index >= PostgameRules.WorldIds.Length)
            {
                string required = maps[index - 1].Id;
                if (map.RequiredWorldId != required || !string.IsNullOrEmpty(map.RequiredWorldNodeId))
                { map.RequiredWorldId = required; map.RequiredWorldNodeId = string.Empty; changed++; }
                var back = map.Nodes.Single(node => node.Id == "passage-back");
                changed += Link(back, maps[index - 1], index == PostgameRules.WorldIds.Length ? "world-passage" : "passage-next-landing");
            }
            var next = map.Nodes.Single(node => node.Id == "world-passage");
            bool last = index == maps.Length - 1;
            changed += Link(next, last ? maps[index - 1] : maps[index + 1], last ? "passage-next-landing" : "arrival");
            if (changed > 0) EditorUtility.SetDirty(map);
            return changed;
        }

        private static int Link(MapNodeDefinition node, MapDefinition target, string targetNode)
        {
            if (node.Trigger != NodeTrigger.Portal || !target.Nodes.Any(location => location.Id == targetNode))
                throw new InvalidOperationException("Expected a passage to an existing landing: " + node.Id + " -> " + target.Id + "/" + targetNode);
            if (node.TargetWorldId == target.Id && node.TargetNodeId == targetNode && node.Title == target.DisplayName) return 0;
            node.TargetWorldId = target.Id; node.TargetNodeId = targetNode; node.Title = target.DisplayName;
            return 1;
        }

        // Runtime refreshes passage labels from the map; keep the saved defaults truthful for the Inspector.
        private static int SyncPassageLabels(MapDefinition map)
        {
            string path = Root + "Prefabs/" + map.DisplayName.Replace(" ", "") + "Course.prefab";
            int changed = 0;
            using (var scope = new PrefabUtility.EditPrefabContentsScope(path))
            {
                foreach (var point in scope.prefabContentsRoot.GetComponentsInChildren<PlatformerStoryPoint>(true))
                {
                    var fields = new SerializedObject(point);
                    if (!fields.FindProperty("_passage").boolValue) continue;
                    var node = map.Nodes.Single(item => point.Matches(map.Id, item.Id));
                    foreach (string name in new[] { "_passageLabel", "_passageLabelShadow" })
                        if (fields.FindProperty(name).objectReferenceValue is TextMesh label && label.text != node.Title)
                        { label.text = node.Title; changed++; }
                }
            }
            return changed;
        }

        private static int OrderCatalog(string[] order)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<WorldSceneCatalog>(WorldSceneBackdropAuthoring.CatalogPath);
            // The campaign backdrops keep their authored rotation; the added chapters follow the story order after them.
            var added = PlatformerWorldSceneAuthoring.AdditionalWorldIds;
            var ordered = catalog.Entries.Where(entry => !added.Contains(entry.WorldId))
                .Concat(added.Select(id => catalog.Entries.Single(entry => entry.WorldId == id))).ToArray();
            if (ordered.SequenceEqual(catalog.Entries)) return 0;
            catalog.Entries = ordered;
            EditorUtility.SetDirty(catalog);
            return 1;
        }

        private static int EditScene(string path, Func<UnityEngine.SceneManagement.Scene, int> edit)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                int changed = edit(scene);
                if (changed > 0)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + path);
                }
                return changed;
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        private static IEnumerable<MonoBehaviour> Components(UnityEngine.SceneManagement.Scene scene) =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)).Where(component => component != null);

        // Every saved list of worlds follows the story order, so "next world" logic and the Atlas agree.
        private static int OrderMapLists(UnityEngine.SceneManagement.Scene scene, string[] order)
        {
            int changed = 0;
            foreach (var component in Components(scene))
            {
                var data = new SerializedObject(component);
                var maps = data.FindProperty("_maps");
                if (maps != null && maps.isArray && maps.arraySize > 0 && maps.GetArrayElementAtIndex(0).propertyType == SerializedPropertyType.ObjectReference)
                    changed += Reorder(maps, order, item => (item.objectReferenceValue as MapDefinition)?.Id);
                var courses = data.FindProperty("_courseScenes");
                if (courses != null && courses.isArray)
                    changed += Reorder(courses, order, item => (item.FindPropertyRelative("Map").objectReferenceValue as MapDefinition)?.Id);
                var nodes = component is WorldSelectionView ? data.FindProperty("_nodes") : null;
                if (nodes != null)
                    changed += Reorder(nodes, order, item => (item.objectReferenceValue as WorldSelectionNodeView)?.Map?.Id);
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            return changed;
        }

        private static int Reorder(SerializedProperty array, string[] order, Func<SerializedProperty, string> id)
        {
            var current = Enumerable.Range(0, array.arraySize).Select(i => id(array.GetArrayElementAtIndex(i))).ToList();
            if (!current.OrderBy(item => item, StringComparer.Ordinal).SequenceEqual(order.OrderBy(item => item, StringComparer.Ordinal)))
                throw new InvalidOperationException("Preserve an unexpected world list: " + array.serializedObject.targetObject.name + "/" + array.propertyPath);
            int moves = 0;
            for (int target = 0; target < order.Length; target++)
            {
                int from = current.IndexOf(order[target]);
                if (from == target) continue;
                array.MoveArrayElement(from, target);
                current.RemoveAt(from); current.Insert(target, order[target]);
                moves++;
            }
            return moves;
        }

        private static int SequenceAtlas(UnityEngine.SceneManagement.Scene scene, string[] order)
        {
            var view = Components(scene).OfType<WorldSelectionView>().Single();
            var content = view.Scroll.content;
            var nodes = order.Select(id => content.GetComponentsInChildren<WorldSelectionNodeView>(true).Single(node => node.Map.Id == id)).ToArray();
            var continents = content.GetComponentsInChildren<AtlasContinent>(true);
            int changed = 0;
            for (int i = 0; i < nodes.Length; i++)
            {
                var rect = (RectTransform)nodes[i].transform;
                Vector2 target = Position(i);
                if (rect.anchoredPosition != target)
                {
                    // Each continent keeps its authored offset from its marker.
                    var continent = (RectTransform)continents.Single(item => item.Map.Id == order[i]).transform;
                    continent.anchoredPosition += target - rect.anchoredPosition;
                    rect.anchoredPosition = target;
                    changed++;
                }
                changed += AuthorBadge(nodes[i], i + 1);
            }
            for (int k = 1; k < nodes.Length; k++)
            {
                var trail = content.GetComponentsInChildren<MapRouteGraphic>(true).Single(item => item.name == "Golden World Trail " + k);
                var data = new SerializedObject(trail);
                Vector2 from = nodes[k - 1].Position + TrailOffset, to = nodes[k].Position + TrailOffset;
                if (data.FindProperty("_from").vector2Value == from && data.FindProperty("_to").vector2Value == to) continue;
                trail.Configure(from, to, TrailColor);
                EditorUtility.SetDirty(trail);
                changed++;
            }
            return changed;
        }

        // A numbered plate cloned from the element plate, so it shares its art, font and colors.
        private static int AuthorBadge(WorldSelectionNodeView node, int chapter)
        {
            var plate = node.transform.Find("World Island Visual/World Element Plate") as RectTransform;
            var name = plate != null ? plate.Find("World Element Name")?.GetComponent<Text>() : null;
            if (plate == null || name == null) throw new InvalidOperationException("Preserve the authored element plate on " + node.name);
            var badge = plate.parent.Find(BadgeName) as RectTransform;
            int changed = 0;
            if (badge == null)
            {
                badge = (RectTransform)new GameObject(BadgeName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).transform;
                badge.SetParent(plate.parent, false);
                badge.SetSiblingIndex(plate.GetSiblingIndex() + 1);
                var source = plate.GetComponent<Image>();
                var image = badge.GetComponent<Image>();
                image.sprite = source.sprite; image.type = source.type; image.color = source.color; image.raycastTarget = false;
                badge.anchorMin = badge.anchorMax = plate.anchorMin; badge.pivot = new Vector2(.5f, .5f);
                badge.sizeDelta = new Vector2(plate.sizeDelta.y + 12f, plate.sizeDelta.y);
                badge.anchoredPosition = plate.anchoredPosition - new Vector2(plate.sizeDelta.x * .5f + badge.sizeDelta.x * .5f + 6f, 0f);
                var number = new GameObject("Chapter Number", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text)).GetComponent<Text>();
                number.transform.SetParent(badge, false);
                var numberRect = number.rectTransform;
                numberRect.anchorMin = Vector2.zero; numberRect.anchorMax = Vector2.one; numberRect.offsetMin = numberRect.offsetMax = Vector2.zero;
                number.font = name.font; number.fontStyle = FontStyle.Bold; number.color = name.color;
                number.alignment = TextAnchor.MiddleCenter; number.raycastTarget = false;
                changed++;
            }
            var text = badge.GetComponentInChildren<Text>(true);
            // Gilded markers hide the element plate, so the number sits on the medallion's upper-left rim at a readable size.
            Vector2 size = new Vector2(72f, 56f), position = new Vector2(-82f, 72f);
            if (badge.sizeDelta != size || badge.anchoredPosition != position || badge.anchorMin != new Vector2(.5f, .5f) || text.fontSize != 40)
            {
                badge.anchorMin = badge.anchorMax = new Vector2(.5f, .5f);
                badge.sizeDelta = size; badge.anchoredPosition = position; text.fontSize = 40;
                EditorUtility.SetDirty(badge); EditorUtility.SetDirty(text); changed++;
            }
            if (text.text != chapter.ToString()) { text.text = chapter.ToString(); EditorUtility.SetDirty(text); changed++; }
            return changed;
        }

        public static void Validate()
        {
            string[] order = StoryOrder;
            var maps = order.Select(Map).ToArray();
            for (int i = PostgameRules.WorldIds.Length; i < maps.Length; i++)
                if (maps[i].RequiredWorldId != order[i - 1]) throw new InvalidOperationException("Unchained story world: " + order[i]);
            var scene = EditorSceneManager.OpenPreviewScene(AtlasScene);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldSelectionView>(true)).Single();
                var nodes = new SerializedObject(view).FindProperty("_nodes");
                for (int i = 0; i < order.Length; i++)
                {
                    var node = (WorldSelectionNodeView)nodes.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (node.Map.Id != order[i] || node.Position != Position(i)) throw new InvalidOperationException("Atlas chapter out of order: " + (i + 1));
                    var badge = node.transform.Find("World Island Visual/" + BadgeName);
                    if (badge == null || badge.GetComponentInChildren<Text>(true).text != (i + 1).ToString())
                        throw new InvalidOperationException("Missing chapter badge: " + (i + 1));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
