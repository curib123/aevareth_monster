using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>Authors the reusable Verdant platform without modifying open scenes.</summary>
    public static class PlatformerTerrainAuthoring
    {
        private const string ArtPath = "Assets/_Aevareth_Monster_Realm/Art/Worlds/Platformer/Verdant Reach/verdant-reach-platform.png";
        private const string PrefabPath = "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantPlatform.prefab";

        [MenuItem("Tools/Aevareth/Author Verdant Platform Prefab")]
        public static void Author()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before authoring terrain.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scene changes before authoring terrain.");
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null)
                throw new InvalidOperationException("The Verdant platform prefab already exists; edit it in the Inspector.");
            var sprite = PrepareSprite();

            var preview = EditorSceneManager.NewPreviewScene();
            GameObject platform = null;
            try
            {
                platform = new GameObject("Verdant Platform");
                SceneManager.MoveGameObjectToScene(platform, preview);
                platform.transform.localScale = Vector3.one * .4f;
                var renderer = platform.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite;
                renderer.sortingOrder = 1;
                var collider = platform.AddComponent<BoxCollider2D>();
                FitCollider(collider, sprite);
                if (PrefabUtility.SaveAsPrefabAsset(platform, PrefabPath) == null)
                    throw new InvalidOperationException("The Verdant platform prefab could not be saved.");
                Debug.Log("Authored " + PrefabPath);
            }
            finally
            {
                if (platform != null) UnityEngine.Object.DestroyImmediate(platform);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        [MenuItem("Tools/Aevareth/Project/Author Tideglass Terrain")]
        public static void AuthorTideglass()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            const string directory = "Assets/_Aevareth_Monster_Realm/Art/Worlds/Platformer/Tideglass Coast/";
            const string output = "Assets/_Aevareth_Monster_Realm/Prefabs/TideglassPlatform.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(output) != null)
                throw new InvalidOperationException("The Tideglass platform already exists; edit it in the Inspector.");
            foreach (string name in new[] { "tideglass-coast-platform.png", "tideglass-coast-distant.png" })
            {
                string path = directory + name;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("Missing Tideglass artwork: " + path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = name.Contains("platform");
                importer.maxTextureSize = 4096;
                importer.SaveAndReimport();
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(directory + "tideglass-coast-platform.png");
            if (sprite == null) throw new InvalidOperationException("The Tideglass terrain sprite is missing.");
            var preview = EditorSceneManager.NewPreviewScene();
            GameObject platform = null;
            try
            {
                platform = new GameObject("Tideglass Platform");
                SceneManager.MoveGameObjectToScene(platform, preview);
                platform.transform.localScale = Vector3.one * (9.5f / sprite.bounds.size.x);
                var renderer = platform.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite; renderer.sortingOrder = 1;
                var collider = platform.AddComponent<BoxCollider2D>();
                Vector2 size = sprite.bounds.size;
                collider.size = new Vector2(size.x, size.y * .36f);
                collider.offset = new Vector2(0f, size.y * .075f - collider.size.y * .5f);
                if (PrefabUtility.SaveAsPrefabAsset(platform, output) == null)
                    throw new InvalidOperationException("The Tideglass platform could not be saved.");
            }
            finally
            {
                if (platform != null) UnityEngine.Object.DestroyImmediate(platform);
                EditorSceneManager.ClosePreviewScene(preview);
            }
        }

        private static Sprite PrepareSprite()
        {
            var importer = AssetImporter.GetAtPath(ArtPath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The Verdant platform texture is missing.");
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.SaveAndReimport();
            }
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath);
            if (sprite == null) throw new InvalidOperationException("The Verdant platform sprite is missing.");
            return sprite;
        }

        private static void FitCollider(BoxCollider2D collider, Sprite sprite)
        {
            Vector2 size = sprite.bounds.size;
            collider.size = new Vector2(size.x * .94f, size.y * .36f);
            collider.offset = new Vector2(0f, sprite.bounds.min.y + size.y * .61f - collider.size.y * .5f);
        }
    }
}
