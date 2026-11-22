using System;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicitly adds classification artwork sockets to the existing authored monster views.</summary>
    public static class MonsterTypeIconAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] TypeNames = { "common", "rare", "legendary", "guardian" };
        private static readonly string[] ElementNames = { "land", "water", "fire", "air", "electric", "ice", "light", "dark", "poison", "psychic", "terra", "dragonic", "mythic" };
        private static readonly string[] CardPrefabs = { "Prefabs/UI/Components/AevarethGildedMonsterCard.prefab", "Prefabs/UI/Components/AevarethCelestialMonsterCard.prefab" };
        private static readonly string[] Scenes = { "Scenes/Home/Home.unity", "Scenes/World Map/World Map.unity" };

        [MenuItem("Tools/Aevareth/Project/Place Inline Home Collection Icons Below Portrait")]
        public static void AuthorInlineHomeCollectionIconLayout()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            string path = Root + "Scenes/Home/Home.unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var collection = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterRestCollection>(true)).Single();
                var card = new SerializedObject(collection).FindProperty("_template").objectReferenceValue as MonsterRestCard;
                var panel = card != null ? card.GetComponent<MonsterCardPanel>() : null;
                if (panel == null) throw new InvalidOperationException("The inline collection template is missing.");
                var data = new SerializedObject(panel);
                var element = data.FindProperty("_elementGlyph").objectReferenceValue as Image;
                var type = data.FindProperty("_typeGlyph").objectReferenceValue as Image;
                if (!data.FindProperty("_compactGilded").boolValue || element == null || type == null || type.transform.parent != element.transform)
                    throw new InvalidOperationException("The inline collection icon bindings are unexpected.");
                data.FindProperty("_authoredCompactIcons").boolValue = true;
                data.FindProperty("_compactPortraitBottom").floatValue = .50f;
                data.ApplyModifiedPropertiesWithoutUndo();
                CommerceUi.Region(element.rectTransform, .69f, .34f, .79f, .47f);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Home scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Project/Place Home Collection Icons Below Portraits")]
        public static void AuthorHomeCollectionIconLayout()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            string path = Root + "Scenes/Home/Home.unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                var cards = view.GetComponentsInChildren<MonsterCodexCard>(true);
                if (cards.Length == 0) throw new InvalidOperationException("The Home collection cards are missing.");
                foreach (var card in cards)
                {
                    var panel = card.GetComponent<MonsterCardPanel>();
                    if (panel == null) throw new InvalidOperationException("A Home collection card has no presentation panel.");
                    var data = new SerializedObject(panel);
                    var element = data.FindProperty("_elementGlyph").objectReferenceValue as Image;
                    var type = data.FindProperty("_typeGlyph").objectReferenceValue as Image;
                    if (!data.FindProperty("_commerceCodexGrid").boolValue || element == null || type == null || type.transform.parent != element.transform)
                        throw new InvalidOperationException("A Home collection card has unexpected icon bindings: " + card.name);
                    data.FindProperty("_authoredGridIcons").boolValue = true;
                    data.FindProperty("_gridPortraitBottom").floatValue = .37f;
                    data.ApplyModifiedPropertiesWithoutUndo();
                    CommerceUi.Region(element.rectTransform, .39f, .25f, .49f, .35f);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Home scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Project/Author Monster Type Icons")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            var types = TypeNames.Select(name => ImportSprite(Root + "Art/UI/Generated/Icons/MonsterTypes/" + name + ".png")).ToArray();
            var elements = ElementNames.Select(name => AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/UI/Generated/Elements/element_" + name + ".png")).ToArray();
            if (types.Any(sprite => sprite == null) || elements.Any(sprite => sprite == null))
                throw new InvalidOperationException("The type and elemental icon artwork must all be imported first.");
            EditPrefab("Prefabs/UI/Shared/MonsterHealthPanel.prefab", root => AuthorHealth(root.GetComponent<MonsterHealthPanel>(), types));
            foreach (var path in CardPrefabs)
                EditPrefab(path, root => { foreach (var card in root.GetComponentsInChildren<MonsterCardPanel>(true)) AuthorCard(card, types); });
            EditPrefab("Prefabs/UI/CommerceShell.prefab", root => AuthorShop(root.GetComponentsInChildren<InventoryShopView>(true).Single(), types, elements));
            foreach (var path in Scenes) AuthorScene(Root + path, types);
        }

        [MenuItem("Tools/Aevareth/Project/Author Party and Starter Type Icons")]
        public static void AuthorPartyAndStarter()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            var types = TypeNames.Select(name => AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/UI/Generated/Icons/MonsterTypes/" + name + ".png")).ToArray();
            if (types.Any(sprite => sprite == null)) throw new InvalidOperationException("Import all four type icons first.");
            string[] paths = { Root + "Scenes/Battle/Battle.unity", Root + "Scenes/Starter Selection/Starter Selection.unity" };
            var scenes = new Scene[paths.Length]; var opened = new bool[paths.Length];
            try
            {
                for (int i = 0; i < paths.Length; i++)
                {
                    scenes[i] = SceneManager.GetSceneByPath(paths[i]); opened[i] = !scenes[i].IsValid() || !scenes[i].isLoaded;
                    if (opened[i]) scenes[i] = EditorSceneManager.OpenScene(paths[i], OpenSceneMode.Additive);
                }
                var party = scenes[0].GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattlePartyView>(true)).Single();
                var partyData = new SerializedObject(party); var slots = partyData.FindProperty("_slots");
                var starters = scenes[1].GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonsterCardPanel>(true)).ToArray();
                if (slots == null || slots.arraySize != 4 || partyData.FindProperty("_typeIcons") == null || starters.Length != 3)
                    throw new InvalidOperationException("The authored party sheet or starter cards are incomplete.");
                for (int i = 0; i < slots.arraySize; i++)
                {
                    var slot = slots.GetArrayElementAtIndex(i);
                    var element = slot.FindPropertyRelative("Element")?.objectReferenceValue as Image;
                    var label = slot.FindPropertyRelative("Name")?.objectReferenceValue as Text;
                    var type = slot.FindPropertyRelative("Type");
                    if (element == null || label == null || type == null ||
                        (type.objectReferenceValue == null && element.transform.Find("Monster Type Icon") != null))
                        throw new InvalidOperationException("The authored party slot is incomplete or has an unbound icon.");
                    if (type.objectReferenceValue is Image existing && existing.transform.parent != element.transform)
                        throw new InvalidOperationException("The party type icon has an unexpected parent.");
                    if (type.objectReferenceValue == null &&
                        (!SameRegion(element.rectTransform, .04f, .85f, .16f, .98f) || !SameRegion(label.rectTransform, .17f, .84f, .97f, .99f)))
                        throw new InvalidOperationException("The party slot has custom geometry; preserve it for manual review.");
                }
                foreach (var card in starters)
                {
                    var data = new SerializedObject(card);
                    if (data.FindProperty("_elementGlyph")?.objectReferenceValue == null || data.FindProperty("_sigilGlyph")?.objectReferenceValue == null)
                        throw new InvalidOperationException("A starter card is missing its authored element icons.");
                }
                for (int i = 0; i < slots.arraySize; i++)
                {
                    var slot = slots.GetArrayElementAtIndex(i);
                    var element = (Image)slot.FindPropertyRelative("Element").objectReferenceValue;
                    var label = (Text)slot.FindPropertyRelative("Name").objectReferenceValue;
                    var type = slot.FindPropertyRelative("Type");
                    if (type.objectReferenceValue == null)
                    {
                        var icon = CreateImage(element.transform, "Monster Type Icon");
                        icon.rectTransform.anchorMin = new Vector2(1, 0); icon.rectTransform.anchorMax = new Vector2(2, 1);
                        icon.rectTransform.offsetMin = icon.rectTransform.offsetMax = new Vector2(4, 0);
                        type.objectReferenceValue = icon;
                        CommerceUi.Region(element.rectTransform, .04f, .85f, .13f, .98f);
                        CommerceUi.Region(label.rectTransform, .25f, .84f, .97f, .99f);
                    }
                }
                SetSprites(partyData, "_typeIcons", types); partyData.ApplyModifiedPropertiesWithoutUndo();
                foreach (var card in starters) AuthorCard(card, types);
                foreach (var scene in scenes)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + scene.path);
                }
            }
            finally { for (int i = scenes.Length - 1; i >= 0; i--) if (opened[i] && scenes[i].IsValid() && scenes[i].isLoaded) EditorSceneManager.CloseScene(scenes[i], true); }
        }

        private static bool SameRegion(RectTransform rect, float left, float bottom, float right, float top) =>
            Mathf.Approximately(rect.anchorMin.x, left) && Mathf.Approximately(rect.anchorMin.y, bottom) &&
            Mathf.Approximately(rect.anchorMax.x, right) && Mathf.Approximately(rect.anchorMax.y, top) &&
            rect.offsetMin == Vector2.zero && rect.offsetMax == Vector2.zero;

        private static Sprite ImportSprite(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing type icon: " + path);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single || !importer.alphaIsTransparency)
            {
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true; importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void EditPrefab(string path, Action<GameObject> author)
        {
            path = Root + path;
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) throw new InvalidOperationException("Missing authored prefab: " + path);
            var root = PrefabUtility.LoadPrefabContents(path);
            try { author(root); if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new InvalidOperationException("Could not save " + path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void AuthorScene(string path, Sprite[] types)
        {
            var scene = SceneManager.GetSceneByPath(path); bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                foreach (var card in roots.SelectMany(root => root.GetComponentsInChildren<MonsterCardPanel>(true))) AuthorCard(card, types);
                foreach (var view in roots.SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)))
                {
                    var data = new SerializedObject(view);
                    var element = data.FindProperty("_monsterElementIcon").objectReferenceValue as Image;
                    if (element == null) throw new InvalidOperationException("The existing monster detail element icon is missing in " + path);
                    SetIcon(data, "_monsterTypeIcon", element.transform, "Monster Type Icon");
                    SetSprites(data, "_monsterTypeIcons", types); data.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + path);
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void AuthorHealth(MonsterHealthPanel panel, Sprite[] types)
        {
            if (panel == null) throw new InvalidOperationException("The shared monster health panel is missing.");
            var data = new SerializedObject(panel);
            var name = data.FindProperty("_name").objectReferenceValue as Text;
            if (name == null) throw new InvalidOperationException("The health panel name is missing.");
            var property = data.FindProperty("_typeIcon");
            var icon = property.objectReferenceValue as Image;
            if (icon == null) { icon = CreateImage(name.transform, "Monster Type Icon"); property.objectReferenceValue = icon; }
            else if (icon.transform.parent != name.transform) throw new InvalidOperationException("The health panel type icon has an unexpected parent.");
            SetSprites(data, "_typeIcons", types);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AuthorCard(MonsterCardPanel card, Sprite[] types)
        {
            var data = new SerializedObject(card);
            var element = data.FindProperty("_elementGlyph").objectReferenceValue as Image;
            var sigil = data.FindProperty("_sigilGlyph").objectReferenceValue as Image;
            if (element == null || sigil == null) throw new InvalidOperationException("Monster card element artwork is missing: " + card.name);
            SetIcon(data, "_typeGlyph", element.transform, "Monster Type Icon");
            SetIcon(data, "_typeSigilGlyph", sigil.transform, "Monster Type Icon");
            SetSprites(data, "_typeIcons", types); data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AuthorShop(InventoryShopView view, Sprite[] types, Sprite[] elements)
        {
            var data = new SerializedObject(view);
            var product = data.FindProperty("_productTemplate").objectReferenceValue as Button;
            var detail = data.FindProperty("_detailTemplate").objectReferenceValue as RectTransform;
            if (product == null || detail == null) throw new InvalidOperationException("The existing commerce templates are missing.");
            AddShopIcon(product.transform, "Product Monster Element", .05f, .75f, .18f, .94f);
            AddShopIcon(product.transform, "Product Monster Type", .20f, .75f, .33f, .94f);
            AddShopIcon(detail, "Detail Monster Element", .29f, .79f, .35f, .94f);
            AddShopIcon(detail, "Detail Monster Type", .36f, .79f, .42f, .94f);
            SetSprites(data, "_monsterTypeIcons", types); SetSprites(data, "_monsterElementIcons", elements);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddShopIcon(Transform parent, string name, float l, float b, float r, float t)
        {
            var existing = parent.Find(name);
            if (existing != null && existing.GetComponent<Image>() == null) throw new InvalidOperationException("Unexpected icon object: " + name);
            var icon = existing != null ? existing.GetComponent<Image>() : CommerceUi.Art(name, parent, null, l, b, r, t);
            icon.preserveAspect = true; icon.raycastTarget = false; icon.gameObject.SetActive(false);
        }

        private static void SetIcon(SerializedObject data, string field, Transform parent, string name)
        {
            var property = data.FindProperty(field);
            if (property == null) throw new InvalidOperationException("Missing icon binding: " + field);
            var existing = property.objectReferenceValue as Image;
            if (existing != null) { if (existing.transform.parent != parent) throw new InvalidOperationException("Unexpected icon parent: " + field); return; }
            var duplicate = parent.Find(name);
            if (duplicate != null) throw new InvalidOperationException("Unbound icon exists: " + name);
            var icon = CreateImage(parent, name);
            icon.rectTransform.anchorMin = new Vector2(1, 0); icon.rectTransform.anchorMax = new Vector2(2, 1);
            icon.rectTransform.offsetMin = icon.rectTransform.offsetMax = new Vector2(4, 0);
            property.objectReferenceValue = icon;
        }

        private static Image CreateImage(Transform parent, string name)
        {
            if (parent.Find(name) != null) throw new InvalidOperationException("The type icon is already authored: " + name);
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = parent.gameObject.layer; go.transform.SetParent(parent, false);
            var icon = go.GetComponent<Image>(); icon.raycastTarget = false; icon.preserveAspect = true; icon.enabled = false;
            return icon;
        }

        private static void SetSprites(SerializedObject data, string field, Sprite[] sprites)
        {
            var property = data.FindProperty(field);
            if (property == null) throw new InvalidOperationException("Missing sprite binding: " + field);
            property.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        }
    }
}
