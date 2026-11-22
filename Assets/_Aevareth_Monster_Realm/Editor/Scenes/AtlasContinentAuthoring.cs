using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Explicitly installs the editable continent layer on the existing Atlas.</summary>
    public static partial class AtlasContinentAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string ScenePath = Root + "/Scenes/World Map/World Map.unity";
        private const string Art = Root + "/Art/Worlds/Atlas/Continents";
        private const string Prefabs = Root + "/Prefabs/UI/AtlasContinents";
        private const string LayerName = "Atlas Continent Artwork";
        private const string LegacyName = "Painted Medieval World Atlas";
        private const string LegacyArt = Root + "/Art/Worlds/Atlas/realm-atlas-v1.png";

        [MenuItem("Tools/Aevareth/Project/Author Modular Atlas Background")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldSelectionView>(true)).Single();
                if (view.Scroll == null || view.Scroll.content == null) throw new InvalidOperationException("The existing Atlas scroll content is required.");
                AuthorLayer(view.Scroll.content, view.GetComponentsInChildren<WorldSelectionNodeView>(true));
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Atlas continent layer.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Project/Remove Retired Atlas Painting")]
        public static void RemoveRetiredPainting()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldSelectionView>(true)).Single();
                if (view.Scroll == null || view.Scroll.content == null) throw new InvalidOperationException("The existing Atlas scroll content is required.");
                if (!RemoveLegacyPainting(view.Scroll.content, view.GetComponentsInChildren<WorldSelectionNodeView>(true))) return;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save removal of the retired Atlas painting.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        internal static bool RemoveLegacyPainting(RectTransform content, WorldSelectionNodeView[] nodes)
        {
            var candidates = content.Cast<Transform>().Where(child => child.name == LegacyName).ToArray();
            if (candidates.Length == 0) return false;
            if (candidates.Length != 1) throw new InvalidOperationException("The retired Atlas painting is ambiguous.");
            var old = candidates[0];
            var oldImage = old.GetComponent<Image>();
            if (old.gameObject.activeSelf || old.childCount != 0 || oldImage == null || oldImage.sprite == null ||
                AssetDatabase.GetAssetPath(oldImage.sprite) != LegacyArt ||
                old.GetComponents<Component>().Any(component => !(component is RectTransform) && !(component is CanvasRenderer) && !(component is Image)))
                throw new InvalidOperationException("The retired painting no longer matches the disabled legacy image.");
            var layer = content.Find(LayerName);
            if (layer == null || !layer.gameObject.activeSelf || nodes == null || nodes.Length == 0 || nodes.Any(node => node == null || node.Map == null))
                throw new InvalidOperationException("The complete authored continent layer and Atlas markers are required.");
            var ocean = layer.Find("Atlas Ocean")?.GetComponent<Image>();
            if (ocean == null || !ocean.gameObject.activeSelf || !ocean.enabled || ocean.sprite == null)
                throw new InvalidOperationException("The authored Atlas ocean is missing.");
            var continents = layer.GetComponentsInChildren<AtlasContinent>(true);
            foreach (var node in nodes)
            {
                var matches = continents.Where(continent => continent.Map == node.Map).ToArray();
                if (matches.Length != 1) throw new InvalidOperationException("The Atlas needs one authored continent for " + node.Map.Id + ".");
                var continent = matches[0];
                var image = new SerializedObject(continent).FindProperty("_artwork").objectReferenceValue as Image;
                if (!continent.gameObject.activeSelf || image == null || !image.enabled || !image.gameObject.activeSelf || image.sprite == null ||
                    !image.transform.IsChildOf(continent.transform))
                    throw new InvalidOperationException("The authored continent artwork is missing for " + node.Map.Id + ".");
            }
            Object.DestroyImmediate(old.gameObject);
            return true;
        }

        internal static void AuthorLayer(RectTransform content, WorldSelectionNodeView[] nodes)
        {
            if (content.Find(LayerName) != null) return; // Existing artist-configured placement and assets remain authoritative.
            if (nodes == null || nodes.Length == 0 || nodes.Any(node => node == null || node.Map == null))
                throw new InvalidOperationException("Each Atlas marker needs its existing map definition.");
            if (nodes.Select(node => node.Map.Id).Distinct().Count() != nodes.Length)
                throw new InvalidOperationException("Atlas marker map IDs must be unique.");

            Sprite ocean = SpriteAt(Art + "/ocean.png");
            var sprites = nodes.Select(node => SpriteAt(Art + "/" + node.Map.Id + ".png")).ToArray();
            EnsureFolder(Root + "/Prefabs/UI", "AtlasContinents");
            var prefabs = nodes.Select((node, i) => ContinentPrefab(node.Map, sprites[i])).ToArray();
            var layer = new GameObject(LayerName, typeof(RectTransform)).GetComponent<RectTransform>();
            layer.SetParent(content, false);
            layer.SetAsFirstSibling();
            layer.anchorMin = Vector2.zero; layer.anchorMax = Vector2.one;
            layer.offsetMin = layer.offsetMax = Vector2.zero;
            var sea = new GameObject("Atlas Ocean", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
            sea.transform.SetParent(layer, false);
            sea.rectTransform.anchorMin = Vector2.zero; sea.rectTransform.anchorMax = Vector2.one;
            sea.rectTransform.offsetMin = sea.rectTransform.offsetMax = Vector2.zero;
            sea.sprite = ocean; sea.raycastTarget = false;
            for (int i = 0; i < nodes.Length; i++)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[i], layer);
                var rect = (RectTransform)instance.transform;
                Vector2 size = nodes[i].Map.Id == "verdant-reach" ? new Vector2(850f, 650f) : new Vector2(670f, 510f);
                AdventureUiBuilder.Place(rect, nodes[i].Position.x, nodes[i].Position.y, size.x, size.y);
            }
            var oldPainting = content.Find(LegacyName);
            if (oldPainting != null) oldPainting.gameObject.SetActive(false);
        }

        private static GameObject ContinentPrefab(MapDefinition map, Sprite sprite)
        {
            string path = Prefabs + "/" + map.Id + ".prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            var root = new GameObject(map.DisplayName + " Continent", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(AtlasContinent));
            try
            {
                var image = root.GetComponent<Image>(); image.sprite = sprite; image.color = Color.black;
                image.preserveAspect = true; image.raycastTarget = false;
                var fields = new SerializedObject(root.GetComponent<AtlasContinent>());
                fields.FindProperty("_map").objectReferenceValue = map;
                fields.FindProperty("_artwork").objectReferenceValue = image;
                fields.ApplyModifiedPropertiesWithoutUndo();
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }

        private static Sprite SpriteAt(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing Atlas image: " + path);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path) ?? throw new InvalidOperationException("Could not load Atlas sprite: " + path);
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
