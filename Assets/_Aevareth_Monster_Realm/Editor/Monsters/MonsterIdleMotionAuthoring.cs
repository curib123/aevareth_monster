using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicitly attaches idle presentation to the existing authored monster sockets.</summary>
    public static class MonsterIdleMotionAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] Scenes =
        {
            Root + "Scenes/Home/Home.unity",
            Root + "Scenes/World Map/World Map.unity",
            Root + "Scenes/Starter Selection/Starter Selection.unity"
        };
        private static readonly string[] Prefabs =
        {
            Root + "Prefabs/UI/Components/AevarethCelestialMonsterCard.prefab",
            Root + "Prefabs/UI/Components/AevarethGildedMonsterCard.prefab",
            Root + "Prefabs/UI/CommerceShell.prefab"
        };

        [MenuItem("Tools/Aevareth/Project/Author Monster Idle Motion")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            foreach (string path in Prefabs) AuthorPrefab(path);
            foreach (string path in Scenes) AuthorScene(path);
        }

        private static void AuthorPrefab(string path)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (AuthorRoots(new[] { root }))
                {
                    PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                    if (!success) throw new InvalidOperationException("Could not save monster idle prefab: " + path);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void AuthorScene(string path)
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                if (AuthorRoots(scene.GetRootGameObjects()))
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene))
                        throw new InvalidOperationException("Could not save monster idle scene: " + path);
                }
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static bool AuthorRoots(GameObject[] roots)
        {
            bool changed = false;
            var homeHeroes = new HashSet<Image>(Components<HomeHubScreen>(roots)
                .Select(home => Reference<Image>(home, "_hero")).Where(image => image != null));
            foreach (var card in Components<MonsterCardPanel>(roots))
            {
                Image portrait = card.Portrait;
                // Rest cards own a distinct sleeping pose and already animate this same image.
                if (portrait != null && card.GetComponentInParent<MonsterRestCard>(true) == null &&
                    portrait.GetComponentInParent<MonsterRestCard>(true) == null)
                    changed |= Attach(portrait);
            }
            foreach (var selection in Components<WorldSelectionView>(roots))
                changed |= AttachArray(selection, "_portraits");
            foreach (var map in Components<WorldMapScreen>(roots))
                changed |= Attach(Reference<Image>(map, "_modalPortrait"));
            foreach (var codex in Components<MonsterCodexView>(roots))
                changed |= AttachArray(codex, "_monsterFormArt");
            foreach (var collection in Components<CompanionCollectionView>(roots))
            {
                var template = Reference<Button>(collection, "_rowTemplate");
                if (template != null) changed |= Attach(ChildImage(template.transform, "Portrait"));
            }
            foreach (var host in Components<CommerceHost>(roots))
                changed |= Attach(Reference<Image>(host, "_firstBondArt"));
            foreach (var home in Components<HomeScreen>(roots))
            {
                Image starter = Reference<Image>(home, "_starterPortrait");
                if (starter != null && !homeHeroes.Contains(starter)) changed |= Attach(starter);
            }
            foreach (var sanctuary in Components<SanctuaryScreen>(roots))
                changed |= Attach(Reference<Image>(sanctuary, "_residentPreview"));
            foreach (var training in Components<CompanionTrainingView>(roots))
                changed |= Attach(Reference<Image>(training, "_portrait"));
            foreach (var shop in Components<InventoryShopView>(roots))
            {
                var product = Reference<Button>(shop, "_productTemplate");
                var detail = Reference<RectTransform>(shop, "_detailTemplate");
                if (product != null) changed |= Attach(ChildImage(product.transform, "Product Artwork"));
                if (detail != null) changed |= Attach(ChildImage(detail, "Detail Artwork"));
            }
            return changed;
        }

        private static T[] Components<T>(GameObject[] roots) where T : Component =>
            roots.SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        private static bool AttachArray(Component owner, string field)
        {
            SerializedProperty array = Property(owner, field);
            if (!array.isArray) throw new InvalidOperationException(owner.name + "." + field + " must be an array.");
            bool changed = false;
            for (int i = 0; i < array.arraySize; i++)
                changed |= Attach(array.GetArrayElementAtIndex(i).objectReferenceValue as Image);
            return changed;
        }

        private static T Reference<T>(Component owner, string field) where T : UnityEngine.Object =>
            Property(owner, field).objectReferenceValue as T;

        private static SerializedProperty Property(Component owner, string field)
        {
            var property = new SerializedObject(owner).FindProperty(field);
            if (property == null) throw new InvalidOperationException(owner.name + " is missing its " + field + " reference.");
            return property;
        }

        private static Image ChildImage(Transform owner, string path)
        {
            var child = owner.Find(path);
            var image = child != null ? child.GetComponent<Image>() : null;
            if (image == null) throw new InvalidOperationException(owner.name + " is missing its authored " + path + " image.");
            return image;
        }

        private static bool Attach(Image image)
        {
            if (image == null || image.GetComponent<MonsterIdleMotion>() != null) return false;
            var motion = image.gameObject.AddComponent<MonsterIdleMotion>();
            string path = image.name;
            for (Transform parent = image.transform.parent; parent != null; parent = parent.parent)
                path = parent.name + "/" + path;
            uint hash = 2166136261;
            foreach (char ch in path) hash = unchecked((hash ^ ch) * 16777619);
            var data = new SerializedObject(motion);
            var phase = data.FindProperty("_phase");
            if (phase == null) throw new InvalidOperationException("Monster idle phase is missing on " + path);
            phase.floatValue = (hash % 360) * Mathf.Deg2Rad;
            data.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }
    }
}
