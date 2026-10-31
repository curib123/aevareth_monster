using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Connects the existing Verdant characters to their distinct dialogue portraits.</summary>
    public static class VerdantNpcPortraitAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string CoursePath = Root + "Prefabs/VerdantCourse.prefab";
        private const string ScenePath = Root + "Scenes/Platformer/Verdant Reach.unity";
        private const string MapPath = Root + "Data/Adventure/Maps/verdant-reach.asset";
        private const string DialoguePath = Root + "Resources/Aevareth/UI/StoryDialogueCatalog.asset";
        private const string Portraits = Root + "Art/UI/Adventure/Reference/";

        private sealed class Placement
        {
            public string Identity, Location, Alternative, Point, Visual;
        }

        [MenuItem("Tools/Aevareth/Story/Bind Verdant NPC Portraits")]
        public static void Bind()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var keeper = ImportPortrait("verdant-practical-keeper.png");
            var witness = ImportPortrait("verdant-neighbor-witness.png");
            var sentinel = ImportPortrait("verdant-shrine-sentinel.png");
            var tender = ImportPortrait("verdant-lantern-tender.png");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(MapPath);
            var conversations = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(DialoguePath);
            var adventure = RealmAdventureCatalog.Load();
            if (map == null || conversations == null || adventure == null)
                throw new InvalidOperationException("The existing Verdant map and dialogue catalogs are required.");

            var knownActors = new HashSet<string>(StringComparer.Ordinal);
            var preview = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var presentation = preview.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerStoryPresentation>(true)).Single();
                var array = new SerializedObject(presentation).FindProperty("_actors");
                for (int i = 0; i < array.arraySize; i++)
                {
                    var actor = array.GetArrayElementAtIndex(i);
                    string identity = actor.FindPropertyRelative("Identity").stringValue;
                    knownActors.Add(identity + "|" + actor.FindPropertyRelative("LocationId").stringValue);
                    string alternative = actor.FindPropertyRelative("AlternativeLocationId").stringValue;
                    if (!string.IsNullOrEmpty(alternative)) knownActors.Add(identity + "|" + alternative);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }

            var placements = new List<Placement>();
            var course = PrefabUtility.LoadPrefabContents(CoursePath);
            try
            {
                var lira = course.transform.Find("Lira");
                var shelter = course.transform.Find("Ranger Shelter Tender A");
                if (lira == null || shelter == null || lira.GetComponent<SpriteRenderer>() == null || shelter.GetComponent<SpriteRenderer>() == null)
                    throw new InvalidOperationException("The existing Lira and shelter tender avatars are required.");
                foreach (var point in course.GetComponentsInChildren<PlatformerStoryPoint>(true))
                {
                    var pointFields = new SerializedObject(point);
                    if (pointFields.FindProperty("_worldId").stringValue != map.Id) continue;
                    string location = pointFields.FindProperty("_locationId").stringValue;
                    string alternative = pointFields.FindProperty("_alternativeLocationId").stringValue;
                    var node = map.Nodes.Single(n => n.Id == location);
                    var activity = !string.IsNullOrEmpty(node.AdventureId) ? adventure.FindActivity(node.AdventureId) : adventure.FindAt(map.Id, node.Id);
                    string identity = activity?.Speaker == "Lira" ? "lira" : activity?.Speaker == "A Lantern Road Tender" ? "shelter-tender" : null;
                    if (identity == null || knownActors.Contains(identity + "|" + location)) continue;
                    string name = (identity == "lira" ? "Lira - " : "Shelter Tender - ") + location;
                    var existing = course.transform.Find(name);
                    var source = identity == "lira" ? lira : shelter;
                    if (existing == null)
                    {
                        var clone = Object.Instantiate(source.gameObject, course.transform);
                        clone.name = name;
                        clone.transform.localPosition = new Vector3(point.transform.localPosition.x + .4f,
                            identity == "lira" ? source.localPosition.y : point.transform.localPosition.y - 1f, 0f);
                    }
                    else if (existing.GetComponent<SpriteRenderer>() == null || existing.GetComponent<SpriteRenderer>().sprite != source.GetComponent<SpriteRenderer>().sprite)
                        throw new InvalidOperationException("An existing character socket does not match " + name + ".");
                    placements.Add(new Placement { Identity = identity, Location = location, Alternative = alternative, Point = point.name, Visual = name });
                    knownActors.Add(identity + "|" + location);
                    if (!string.IsNullOrEmpty(alternative)) knownActors.Add(identity + "|" + alternative);
                }
                if (placements.Count > 0 && PrefabUtility.SaveAsPrefabAsset(course, CoursePath) == null)
                    throw new InvalidOperationException("Could not save the existing Verdant course prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }

            var activities = adventure.Activities.Where(a => a != null && a.MapId == map.Id).ToDictionary(a => a.Id);
            foreach (var node in map.Nodes)
            {
                if (node == null) continue;
                Sprite portrait = node.Speaker == "The Practical Keeper" ? keeper : node.Speaker == "The Neighbor's Witness" ? witness :
                    node.Speaker == "The Shrine Sentinel" ? sentinel : null;
                var activity = !string.IsNullOrEmpty(node.AdventureId) ? adventure.FindActivity(node.AdventureId) : adventure.FindAt(map.Id, node.Id);
                if (activity?.Speaker == "A Lantern Road Tender") portrait = tender;
                if (portrait == null) continue;
                if (node.Portrait != null && node.Portrait != portrait)
                    throw new InvalidOperationException("Preserve the existing portrait on " + node.Id + "; review it before rebinding.");
                node.Portrait = portrait;
            }
            foreach (var conversation in conversations.Conversations)
            {
                if (conversation == null || conversation.Lines == null || string.IsNullOrEmpty(conversation.Key)) continue;
                bool verdantNode = conversation.Key.StartsWith("node/" + map.Id + "/", StringComparison.Ordinal);
                bool verdantActivity = conversation.Key.StartsWith("activity/", StringComparison.Ordinal) &&
                    activities.ContainsKey(conversation.Key.Substring(9).Split('/')[0]);
                if (!verdantNode && !verdantActivity) continue;
                foreach (var line in conversation.Lines)
                {
                    if (line == null) continue;
                    Sprite portrait = line.Speaker == "The Practical Keeper" ? keeper : line.Speaker == "The Neighbor's Witness" ? witness :
                        line.Speaker == "The Shrine Sentinel" ? sentinel : line.Speaker == "A Lantern Road Tender" ? tender : null;
                    if (portrait == null) continue;
                    if (line.Portrait != null && line.Portrait != portrait)
                        throw new InvalidOperationException("Preserve the existing portrait in " + conversation.Key + "; review it before rebinding.");
                    line.Portrait = portrait;
                }
            }
            EditorUtility.SetDirty(map);
            EditorUtility.SetDirty(conversations);
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var fields = new SerializedObject(view.GetComponent<PlatformerStoryPresentation>());
                var actors = fields.FindProperty("_actors");
                foreach (var placement in placements)
                {
                    var visual = view.transform.Find(placement.Visual);
                    var point = view.transform.Find(placement.Point);
                    if (visual == null || point == null || point.GetComponent<Collider2D>() == null)
                        throw new InvalidOperationException("The saved course is missing " + placement.Visual + " or " + placement.Point + ".");
                    int index = actors.arraySize;
                    actors.InsertArrayElementAtIndex(index);
                    var actor = actors.GetArrayElementAtIndex(index);
                    actor.FindPropertyRelative("Visual").objectReferenceValue = visual.gameObject;
                    actor.FindPropertyRelative("Trigger").objectReferenceValue = point.GetComponent<Collider2D>();
                    actor.FindPropertyRelative("WorldId").stringValue = map.Id;
                    actor.FindPropertyRelative("LocationId").stringValue = placement.Location;
                    actor.FindPropertyRelative("AlternativeLocationId").stringValue = placement.Alternative;
                    actor.FindPropertyRelative("Identity").stringValue = placement.Identity;
                }
                if (placements.Count > 0)
                {
                    fields.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Verdant character bindings.");
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
            Debug.Log("VERDANT_NPC_PORTRAITS_BOUND additional avatars=" + placements.Count);
        }

        private static Sprite ImportPortrait(string filename)
        {
            string path = Portraits + filename;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing portrait " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path) ?? throw new InvalidOperationException("Could not import " + path);
        }
    }
}
