using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Moves existing story records into per-world assets without changing their content or catalog order.</summary>
    public static class RealmStoryModularization
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string Folder = Root + "/Data/Adventure/WorldStories";
        private const string CatalogPath = Root + "/Resources/Aevareth/Adventure/RealmAdventureCatalog.asset";

        [Serializable] private sealed class Snapshot
        {
            public RealmChapter[] Chapters;
            public AdventureActivity[] Activities;
            public RealmQuest[] Quests;
            public RealmChallenge[] Challenges;
        }

        [MenuItem("Tools/Aevareth/Project/Separate World Story Assets")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var catalog = AssetDatabase.LoadAssetAtPath<RealmAdventureCatalog>(CatalogPath);
            if (catalog == null || catalog.WorldStories.Count != 0)
                throw new InvalidOperationException("The source catalog is missing or already uses world stories.");
            var maps = RealmAdventureContent.WorldIds.Select(id => AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset")).ToArray();
            if (maps.Any(map => map == null) || maps.Select(map => map.Id).Distinct(StringComparer.Ordinal).Count() != maps.Length)
                throw new InvalidOperationException("All ten distinct existing world definitions are required.");
            var original = Read(catalog);
            ValidateKeys(original.Chapters.Select(item => item?.MapId), "chapters");
            ValidateKeys(original.Activities.Select(item => item?.Id), "activities");
            ValidateKeys(original.Quests.Select(item => item?.Id), "quests");
            ValidateKeys(original.Challenges.Select(item => item?.Id), "challenges");
            foreach (var map in maps)
                if (AssetDatabase.LoadMainAssetAtPath(Folder + "/" + map.Id + ".asset") != null)
                    throw new InvalidOperationException("A world story asset already exists: " + map.Id);
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder(Root + "/Data/Adventure", "WorldStories");
            Directory.CreateDirectory("Logs/WorldStoryMigration");
            string before = JsonUtility.ToJson(original);
            File.WriteAllText("Logs/WorldStoryMigration/before.json", before);
            var created = new System.Collections.Generic.List<string>();
            try
            {
                var stories = new RealmWorldStory[maps.Length];
                for (int i = 0; i < maps.Length; i++)
                {
                    var map = maps[i];
                    var story = ScriptableObject.CreateInstance<RealmWorldStory>();
                    story.WorldId = map.Id;
                    story.Chapters = original.Chapters.Where(item => item.MapId == map.Id).ToArray();
                    story.Activities = original.Activities.Where(item => item.MapId == map.Id).ToArray();
                    story.Quests = original.Quests.Where(item => item.MapId == map.Id).ToArray();
                    story.Challenges = original.Challenges.Where(item => item.MapId == map.Id).ToArray();
                    if (story.Chapters.Length != 1 || story.Activities.Length == 0)
                        throw new InvalidOperationException("The world has no complete authored chapter: " + map.Id);
                    string path = Folder + "/" + map.Id + ".asset";
                    AssetDatabase.CreateAsset(story, path);
                    created.Add(path);
                    stories[i] = story;
                }
                var ids = maps.Select(map => map.Id).ToHashSet(StringComparer.Ordinal);
                catalog.Chapters = original.Chapters.Where(item => !ids.Contains(item.MapId)).ToArray();
                catalog.Activities = original.Activities.Where(item => !ids.Contains(item.MapId)).ToArray();
                catalog.Quests = original.Quests.Where(item => !ids.Contains(item.MapId)).ToArray();
                catalog.Challenges = original.Challenges.Where(item => !ids.Contains(item.MapId)).ToArray();
                var fields = new SerializedObject(catalog);
                var worldEntries = fields.FindProperty("_worldStories");
                worldEntries.arraySize = stories.Length;
                for (int i = 0; i < stories.Length; i++) worldEntries.GetArrayElementAtIndex(i).objectReferenceValue = stories[i];
                SetOrder(fields.FindProperty("_chapterOrder"), original.Chapters.Select(item => item.MapId).ToArray());
                SetOrder(fields.FindProperty("_activityOrder"), original.Activities.Select(item => item.Id).ToArray());
                SetOrder(fields.FindProperty("_questOrder"), original.Quests.Select(item => item.Id).ToArray());
                SetOrder(fields.FindProperty("_challengeOrder"), original.Challenges.Select(item => item.Id).ToArray());
                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(catalog);
                string after = JsonUtility.ToJson(Read(catalog));
                if (after != before) throw new InvalidOperationException("The modular catalog differs from the original. No catalog changes were committed.");
                File.WriteAllText("Logs/WorldStoryMigration/after.json", after);
                AssetDatabase.SaveAssets();
            }
            catch
            {
                catalog.Chapters = original.Chapters; catalog.Activities = original.Activities;
                catalog.Quests = original.Quests; catalog.Challenges = original.Challenges;
                var fields = new SerializedObject(catalog);
                foreach (string name in new[] { "_worldStories", "_chapterOrder", "_activityOrder", "_questOrder", "_challengeOrder" })
                    fields.FindProperty(name).ClearArray();
                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(catalog);
                foreach (string path in created) AssetDatabase.DeleteAsset(path);
                AssetDatabase.SaveAssets();
                throw;
            }
        }

        private static Snapshot Read(RealmAdventureCatalog catalog) => new Snapshot
        { Chapters = catalog.Chapters, Activities = catalog.Activities, Quests = catalog.Quests, Challenges = catalog.Challenges };

        private static void ValidateKeys(System.Collections.Generic.IEnumerable<string> keys, string label)
        {
            var values = keys.ToArray();
            if (values.Any(string.IsNullOrWhiteSpace) || values.Distinct(StringComparer.Ordinal).Count() != values.Length)
                throw new InvalidOperationException("The " + label + " need unique, nonempty identifiers before modularization.");
        }

        private static void SetOrder(SerializedProperty property, string[] values)
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).stringValue = values[i];
        }
    }
}
