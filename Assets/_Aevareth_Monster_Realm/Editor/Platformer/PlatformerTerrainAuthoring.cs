using System;
using System.Linq;
using Aevareth.Core;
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

        [MenuItem("Tools/Aevareth/Platformer/Align Painted Treads")]
        public static void AlignPaintedTreads()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");

            // Measure the walkable plank and stone bands below the painted coral and rails.
            AlignPaintedTreads("TideglassPlaceholder", 116f / 169f);
            AlignPaintedTreads("StormforgeReachCourse", 120f / 201f);
        }

        private static void AlignPaintedTreads(string prefab, float treadHeight)
        {
            string path = "Assets/_Aevareth_Monster_Realm/Prefabs/" + prefab + ".prefab";
            var course = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var treads = course.GetComponentsInChildren<SpriteRenderer>(true).Where(art => art.enabled &&
                    art.sprite != null && art.sprite.name == "Platform" &&
                    (art.name == "Elemental Surface Artwork" || art.name == "Elemental Terrain Artwork" || art.name == "Platform Artwork")).ToArray();
                if (treads.Length == 0) throw new InvalidOperationException("The saved treads are missing from " + prefab);
                int adjusted = 0;
                foreach (var art in treads)
                {
                    var support = art.transform.parent.GetComponent<BoxCollider2D>();
                    if (support == null || support.isTrigger || art.GetComponent<Collider2D>() != null)
                        throw new InvalidOperationException("Preserve the " + prefab + " support for " + art.transform.parent.name);
                    float top = support.transform.TransformPoint(support.offset + Vector2.up * (support.size.y * .5f)).y;
                    var bounds = art.sprite.bounds;
                    float deck = art.transform.TransformPoint(0f, bounds.min.y + bounds.size.y * treadHeight, 0f).y;
                    if (Mathf.Abs(top - deck) < .001f) continue;
                    var position = art.transform.localPosition;
                    position.y += art.transform.parent.InverseTransformVector(Vector3.up * (top - deck)).y;
                    art.transform.localPosition = position;
                    adjusted++;
                }
                if (adjusted > 0 && PrefabUtility.SaveAsPrefabAsset(course, path) == null)
                    throw new InvalidOperationException("Could not save the painted treads in " + prefab);
                Debug.Log("PAINTED_TREADS " + prefab + " inspected=" + treads.Length + " adjusted=" + adjusted);
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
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
