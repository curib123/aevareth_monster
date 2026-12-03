using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;

namespace Aevareth.Editor
{
    /// <summary>Binds the element terrace sprites to the saved Home hub (additive, idempotent; nothing else in the scene changes).</summary>
    public static class HomeElementTerraceAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";
        private const string Folder = "Assets/_Aevareth_Monster_Realm/Art/UI/Home/ElementTerraces/";
        /// <summary>MapElement order, so the runtime indexes the array by (int)monster.Element.</summary>
        internal static readonly string[] Elements = { "land", "water", "fire", "air", "electric", "ice", "light", "dark", "poison", "psychic", "terra", "dragonic", "mythic" };

        [MenuItem("Tools/Aevareth/Project/Pack Home Element Terraces")]
        public static void AuthorAtlas()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed, clean batch Editor with AEVARETH_TEST_SESSION.");
            const string path = Folder + "HomeElementTerraces.spriteatlas";
            var sources = Aevareth.Adventure.Elements.All
                .Select(element => AssetDatabase.LoadAssetAtPath<Sprite>(Folder + "terrace-" + Aevareth.Adventure.Elements.AssetKey(element) + ".png"))
                .Cast<UnityEngine.Object>().ToArray();
            if (sources.Any(source => source == null))
                throw new InvalidOperationException("An existing Home terrace sprite is missing.");
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path);
            if (atlas == null)
            {
                if (File.Exists(path)) throw new InvalidOperationException("Preserve the existing asset at " + path);
                atlas = new SpriteAtlas();
                atlas.Add(sources);
                AssetDatabase.CreateAsset(atlas, path);
            }
            else if (!atlas.GetPackables().SequenceEqual(sources))
                throw new InvalidOperationException("Preserve existing packables in " + path);

            var packing = atlas.GetPackingSettings();
            packing.padding = 8;
            packing.enableRotation = false;
            packing.enableTightPacking = false;
            atlas.SetPackingSettings(packing);
            var texture = atlas.GetTextureSettings();
            texture.readable = false;
            texture.generateMipMaps = false;
            texture.filterMode = FilterMode.Bilinear;
            atlas.SetTextureSettings(texture);
            var android = atlas.GetPlatformSettings("Android");
            android.name = "Android";
            android.overridden = true;
            android.maxTextureSize = 4096;
            android.format = TextureImporterFormat.ASTC_4x4;
            android.compressionQuality = 100;
            atlas.SetPlatformSettings(android);
            atlas.SetIncludeInBuild(true);
            EditorUtility.SetDirty(atlas);
            AssetDatabase.SaveAssetIfDirty(atlas);
            SpriteAtlasUtility.PackAtlases(new[] { atlas }, EditorUserBuildSettings.activeBuildTarget);
            Debug.Log($"HOME_TERRACE_ATLAS: Bound {sources.Length} original Home backgrounds.");
        }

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
