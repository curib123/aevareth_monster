using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>Refreshes data bindings on the existing authored Atlas and platformer scene.</summary>
    public static class MapSceneBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string ScenePath = Root + "/Scenes/World Map/World Map.unity";

        public static void Build(MapDefinition[] maps)
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (maps == null || maps.Length == 0 || maps.Any(map => map == null))
                throw new ArgumentException("The World Map scene needs assigned region definitions.", nameof(maps));
            foreach (var map in maps)
            {
                if (string.IsNullOrWhiteSpace(AssetDatabase.GetAssetPath(map)))
                    throw new ArgumentException("Save every region definition before binding the scene.", nameof(maps));
                if (map.EncounterPool == null || map.EncounterPool.Length == 0 || map.EncounterPool.Any(monster => monster == null))
                    throw new InvalidOperationException("The region needs an assigned encounter pool: " + map.Id);
            }

            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            try
            {
                if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                var owner = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var fields = new SerializedObject(owner);
                SetArray(fields, "_maps", maps);
                SetArray(fields, "_monsterCatalog", AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "/Data/Adventure/Monsters" })
                    .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                    .Where(monster => monster != null).ToArray());
                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The World Map bindings could not be saved.");
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void SetArray<T>(SerializedObject target, string name, T[] values) where T : UnityEngine.Object
        {
            var property = target.FindProperty(name);
            if (property == null) throw new InvalidOperationException("World Map array missing: " + name);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
