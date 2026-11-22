using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>Binds the element terrace sprites to the saved Home hub (additive, idempotent; nothing else in the scene changes).</summary>
    public static class HomeElementTerraceAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";
        private const string Folder = "Assets/_Aevareth_Monster_Realm/Art/UI/Home/ElementTerraces/";
        /// <summary>MapElement order, so the runtime indexes the array by (int)monster.Element.</summary>
        internal static readonly string[] Elements = { "land", "water", "fire", "air", "electric", "ice", "light", "dark", "poison", "psychic", "terra", "dragonic", "mythic" };

        [MenuItem("Tools/Aevareth/Project/Wire Home Element Terraces")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (Elements.Length != Enum.GetValues(typeof(MapElement)).Length)
                throw new InvalidOperationException("The terrace list no longer matches MapElement.");
            var sprites = Elements.Select(name => AssetDatabase.LoadAssetAtPath<Sprite>(Folder + "terrace-" + name + ".png")).ToArray();
            if (sprites.Any(sprite => sprite == null)) throw new InvalidOperationException("An element terrace sprite is missing or not imported as a Sprite.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var hub = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
                var fields = new SerializedObject(hub);
                var terraces = fields.FindProperty("_elementTerraces");
                if (terraces == null) throw new InvalidOperationException("HomeHubScreen has no element terrace slot.");
                bool applied = terraces.arraySize == sprites.Length;
                for (int i = 0; applied && i < sprites.Length; i++) applied = terraces.GetArrayElementAtIndex(i).objectReferenceValue == sprites[i];
                if (applied) return;
                terraces.arraySize = sprites.Length;
                for (int i = 0; i < sprites.Length; i++) terraces.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save Home.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.HomeElementTerraceAuthoring.ApplyBatch</summary>
        public static void ApplyBatch() => Apply();
    }
}
