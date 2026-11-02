using System;
using System.Linq;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Explicit, additive authoring for the existing Home companion panel.</summary>
    public static class HomeHealthPanelAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";
        private const string ArtPath = "Assets/_Aevareth_Monster_Realm/Art/UI/Home/home-hp-plaque.png";
        private const string BattleScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
        private const string SharedFolder = "Assets/_Aevareth_Monster_Realm/Prefabs/UI/Shared";
        private const string SharedPrefab = SharedFolder + "/MonsterHealthPanel.prefab";

        /// <summary>Converts the saved Home plaque into one shared, authored health presentation.</summary>
        [MenuItem("Tools/Aevareth/Project/Share Monster Health Panel")]
        public static void ShareMonsterHealthPanel()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (AssetDatabase.LoadMainAssetAtPath(SharedPrefab) != null)
                throw new InvalidOperationException("The shared health panel already exists; edit the prefab directly.");
            string[] paths = { ScenePath, BattleScenePath };
            var scenes = new Scene[paths.Length]; var opened = new bool[paths.Length];
            GameObject temporary = null;
            try
            {
                for (int i = 0; i < paths.Length; i++)
                {
                    scenes[i] = SceneManager.GetSceneByPath(paths[i]);
                    opened[i] = !scenes[i].IsValid() || !scenes[i].isLoaded;
                    if (opened[i]) scenes[i] = EditorSceneManager.OpenScene(paths[i], OpenSceneMode.Additive);
                }
                var hub = scenes[0].GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
                var home = hub.GetComponent<HomeScreen>(); var homeLayout = hub.GetComponent<HomeLayout>();
                var hubData = new SerializedObject(hub); var homeData = new SerializedObject(home);
                var plate = hubData.FindProperty("_nameplate").objectReferenceValue as RectTransform;
                var oldName = homeData.FindProperty("_starterName").objectReferenceValue as Text;
                var oldLevel = hubData.FindProperty("_gildedLevel").objectReferenceValue as Text;
                var oldHealth = hubData.FindProperty("_gildedHealth").objectReferenceValue as Text;
                var oldElement = hubData.FindProperty("_gildedElement").objectReferenceValue as Image;
                var oldFill = hubData.FindProperty("_hpFill").objectReferenceValue as Image;
                var oldArt = plate != null ? plate.Find("Home HP Plaque")?.GetComponent<Image>() : null;
                var oldTrack = plate != null ? plate.Find("Home HP Track") as RectTransform : null;
                if (plate == null || plate.GetComponent<Button>() == null || homeLayout == null || oldName == null ||
                    oldLevel == null || oldHealth == null || oldElement == null || oldFill == null || oldArt == null || oldTrack == null ||
                    !oldName.transform.IsChildOf(plate) || !oldLevel.transform.IsChildOf(plate) ||
                    !oldHealth.transform.IsChildOf(plate) || !oldElement.transform.IsChildOf(plate) || !oldFill.transform.IsChildOf(oldTrack) ||
                    new SerializedObject(homeLayout).FindProperty("_starterName").objectReferenceValue != oldName.rectTransform ||
                    hubData.FindProperty("_monsterHealthPanel").objectReferenceValue != null)
                    throw new InvalidOperationException("Home's original health panel bindings are incomplete.");
                var elements = hubData.FindProperty("_gildedElements");
                if (elements == null || elements.arraySize != Elements.All.Count ||
                    Enumerable.Range(0, elements.arraySize).Any(index => elements.GetArrayElementAtIndex(index).objectReferenceValue == null))
                    throw new InvalidOperationException("Home's elemental icon bindings are incomplete.");

                var screen = scenes[1].GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var stage = screen.GetComponent<BattleStageLayout>(); var gilded = screen.GetComponent<GildedBattleView>();
                var content = screen.transform.Find("Portrait Content") as RectTransform;
                if (stage == null || gilded == null || content == null || content.Find("Enemy Health Panel") != null || content.Find("Player Health Panel") != null)
                    throw new InvalidOperationException("The existing Battle health presentation is incomplete or already migrated.");
                string[] oldNames = { "EnemyName", "PlayerName", "EnemyHp", "PlayerHp", "Enemy HP Track", "Player HP Track", "Gilded Enemy Readability", "Gilded Player Readability" };
                var oldBattle = oldNames.Select(name => content.Find(name)).ToArray();
                if (oldBattle.Any(item => item == null)) throw new InvalidOperationException("The original Battle health objects are incomplete.");
                var screenData = new SerializedObject(screen); var stageData = new SerializedObject(stage); var gildedData = new SerializedObject(gilded);
                string[] screenOldFields = { "_enemyName", "_playerName", "_enemyHp", "_playerHp", "_enemyHpFill", "_playerHpFill", "_enemyElementIcon", "_playerElementIcon" };
                foreach (string field in screenOldFields)
                    if (screenData.FindProperty(field) == null || screenData.FindProperty(field).objectReferenceValue == null)
                        throw new InvalidOperationException("The original Battle binding is missing: " + field);
                foreach (string field in new[] { "_enemyHealthPanel", "_playerHealthPanel" })
                    if (screenData.FindProperty(field) == null || stageData.FindProperty(field) == null ||
                        screenData.FindProperty(field).objectReferenceValue != null || stageData.FindProperty(field).objectReferenceValue != null)
                        throw new InvalidOperationException("The shared Battle bindings are incomplete or already set: " + field);
                foreach (string field in new[] { "_enemyPlate", "_playerPlate" })
                    if (gildedData.FindProperty(field) == null || gildedData.FindProperty(field).objectReferenceValue == null)
                        throw new InvalidOperationException("The original Battle plate binding is missing: " + field);
                VerifyBattleReferences(scenes[1], oldBattle, screen, gilded, screenOldFields);

                if (!AssetDatabase.IsValidFolder(SharedFolder))
                    AssetDatabase.CreateFolder("Assets/_Aevareth_Monster_Realm/Prefabs/UI", "Shared");
                temporary = new GameObject("Monster Health Panel", typeof(RectTransform), typeof(MonsterHealthPanel));
                SceneManager.MoveGameObjectToScene(temporary, scenes[0]); temporary.layer = plate.gameObject.layer;
                var tempRect = (RectTransform)temporary.transform; tempRect.sizeDelta = new Vector2(777f, 156f);
                var art = CloneVisual(oldArt.gameObject, tempRect).GetComponent<Image>();
                var name = CloneVisual(oldName.gameObject, tempRect).GetComponent<Text>();
                var level = CloneVisual(oldLevel.gameObject, tempRect).GetComponent<Text>();
                var health = CloneVisual(oldHealth.gameObject, tempRect).GetComponent<Text>();
                var element = CloneVisual(oldElement.gameObject, name.transform).GetComponent<Image>();
                var iconRect = element.rectTransform; iconRect.anchorMin = iconRect.anchorMax = iconRect.pivot = new Vector2(.5f, .5f);
                iconRect.anchoredPosition = new Vector2(-80f, 0f); iconRect.sizeDelta = new Vector2(40f, 40f);
                var track = CloneVisual(oldTrack.gameObject, tempRect).transform;
                var fill = track.Find("Home HP Fill")?.GetComponent<Image>();
                if (fill == null) throw new InvalidOperationException("The cloned Home HP fill is missing.");
                var prefabData = new SerializedObject(temporary.GetComponent<MonsterHealthPanel>());
                prefabData.FindProperty("_name").objectReferenceValue = name;
                prefabData.FindProperty("_level").objectReferenceValue = level;
                prefabData.FindProperty("_health").objectReferenceValue = health;
                prefabData.FindProperty("_fill").objectReferenceValue = fill;
                prefabData.FindProperty("_elementIcon").objectReferenceValue = element;
                var prefabElements = prefabData.FindProperty("_elements"); prefabElements.arraySize = elements.arraySize;
                for (int i = 0; i < elements.arraySize; i++) prefabElements.GetArrayElementAtIndex(i).objectReferenceValue = elements.GetArrayElementAtIndex(i).objectReferenceValue;
                prefabData.ApplyModifiedPropertiesWithoutUndo();
                var prefab = PrefabUtility.SaveAsPrefabAsset(temporary, SharedPrefab, out bool saved);
                if (!saved || prefab == null) throw new InvalidOperationException("Could not create the shared monster health prefab.");
                UnityEngine.Object.DestroyImmediate(temporary); temporary = null;

                var homePanel = InstantiateHealth(prefab, plate, "Monster Health Panel");
                var homePanelData = new SerializedObject(homePanel);
                var newName = (Text)homePanelData.FindProperty("_name").objectReferenceValue;
                homeData.FindProperty("_starterName").objectReferenceValue = newName;
                hubData.FindProperty("_monsterHealthPanel").objectReferenceValue = homePanel;
                hubData.FindProperty("_gildedLevel").objectReferenceValue = homePanelData.FindProperty("_level").objectReferenceValue;
                hubData.FindProperty("_gildedHealth").objectReferenceValue = homePanelData.FindProperty("_health").objectReferenceValue;
                hubData.FindProperty("_gildedElement").objectReferenceValue = homePanelData.FindProperty("_elementIcon").objectReferenceValue;
                hubData.FindProperty("_hpFill").objectReferenceValue = homePanelData.FindProperty("_fill").objectReferenceValue;
                var layoutData = new SerializedObject(homeLayout); layoutData.FindProperty("_starterName").objectReferenceValue = newName.rectTransform;
                homeData.ApplyModifiedPropertiesWithoutUndo(); hubData.ApplyModifiedPropertiesWithoutUndo(); layoutData.ApplyModifiedPropertiesWithoutUndo();
                plate.GetComponent<Button>().targetGraphic = homePanel.transform.Find("Home HP Plaque").GetComponent<Image>();
                foreach (var item in new UnityEngine.Object[] { oldName.gameObject, oldLevel.gameObject, oldHealth.gameObject, oldElement.gameObject, oldArt.gameObject, oldTrack.gameObject })
                    Undo.DestroyObjectImmediate(item);

                var enemy = InstantiateHealth(prefab, content, "Enemy Health Panel");
                var player = InstantiateHealth(prefab, content, "Player Health Panel");
                screenData.FindProperty("_enemyHealthPanel").objectReferenceValue = enemy;
                screenData.FindProperty("_playerHealthPanel").objectReferenceValue = player;
                stageData.FindProperty("_enemyHealthPanel").objectReferenceValue = enemy;
                stageData.FindProperty("_playerHealthPanel").objectReferenceValue = player;
                stageData.FindProperty("_healthPanelWidth").floatValue = 720f;
                stageData.FindProperty("_playerHealthY").floatValue = 650f;
                foreach (string field in screenOldFields) screenData.FindProperty(field).objectReferenceValue = null;
                gildedData.FindProperty("_enemyPlate").objectReferenceValue = null;
                gildedData.FindProperty("_playerPlate").objectReferenceValue = null;
                screenData.ApplyModifiedPropertiesWithoutUndo(); stageData.ApplyModifiedPropertiesWithoutUndo(); gildedData.ApplyModifiedPropertiesWithoutUndo();
                foreach (var item in oldBattle) Undo.DestroyObjectImmediate(item.gameObject);
                EditorSceneManager.MarkSceneDirty(scenes[0]); EditorSceneManager.MarkSceneDirty(scenes[1]);
                if (!EditorSceneManager.SaveScene(scenes[0]) || !EditorSceneManager.SaveScene(scenes[1]))
                    throw new InvalidOperationException("Could not save the shared health presentation scenes.");
                AssetDatabase.SaveAssets();
            }
            finally
            {
                if (temporary != null) UnityEngine.Object.DestroyImmediate(temporary);
                for (int i = scenes.Length - 1; i >= 0; i--)
                    if (opened[i] && scenes[i].IsValid() && scenes[i].isLoaded) EditorSceneManager.CloseScene(scenes[i], true);
            }
        }

        private static GameObject CloneVisual(GameObject source, Transform parent)
        {
            var clone = UnityEngine.Object.Instantiate(source, parent, false); clone.name = source.name; return clone;
        }

        [MenuItem("Tools/Aevareth/Project/Fit Shared Battle Health Panels")]
        public static void FitSharedBattleHealthPanels()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(BattleScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(BattleScenePath, OpenSceneMode.Additive);
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var data = new SerializedObject(stage);
                if (data.FindProperty("_enemyHealthPanel").objectReferenceValue == null ||
                    data.FindProperty("_playerHealthPanel").objectReferenceValue == null)
                    throw new InvalidOperationException("Both shared Battle health panels are required.");
                var width = data.FindProperty("_healthPanelWidth");
                var playerY = data.FindProperty("_playerHealthY");
                if (width == null || playerY == null) throw new InvalidOperationException("The shared Battle health layout settings are missing.");
                if (Mathf.Approximately(width.floatValue, 720f) && Mathf.Approximately(playerY.floatValue, 650f)) return;
                Undo.RecordObject(stage, "Fit Shared Battle Health Panels");
                width.floatValue = 720f; playerY.floatValue = 650f; data.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Battle health layout.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Project/Style Shared Monster Health Font")]
        public static void StyleSharedMonsterHealthFont()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            const string fontPath = "Assets/_Aevareth_Monster_Realm/Art/UI/Selection/Enhanced/Fonts/MedievalSharp.ttf";
            var font = AssetDatabase.LoadAssetAtPath<Font>(fontPath);
            if (font == null) throw new InvalidOperationException("The shared monster health font is missing: " + fontPath);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(SharedPrefab) == null)
                throw new InvalidOperationException("The shared monster health panel prefab is missing.");

            var root = PrefabUtility.LoadPrefabContents(SharedPrefab);
            try
            {
                var panel = root.GetComponent<MonsterHealthPanel>();
                if (panel == null) throw new InvalidOperationException("The shared monster health panel binding is missing.");
                var data = new SerializedObject(panel);
                var labels = new[] { "_name", "_level", "_health" }.Select(field =>
                {
                    var property = data.FindProperty(field);
                    var label = property != null ? property.objectReferenceValue as Text : null;
                    if (label == null || !label.transform.IsChildOf(root.transform))
                        throw new InvalidOperationException("The shared monster health label is missing: " + field);
                    return label;
                }).ToArray();
                if (labels.All(label => label.font == font)) return;
                foreach (var label in labels) label.font = font;
                if (PrefabUtility.SaveAsPrefabAsset(root, SharedPrefab) == null)
                    throw new InvalidOperationException("Could not save the shared monster health panel prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static MonsterHealthPanel InstantiateHealth(GameObject prefab, Transform parent, string name)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent); instance.name = name;
            var rect = (RectTransform)instance.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero; rect.localScale = Vector3.one;
            return instance.GetComponent<MonsterHealthPanel>();
        }

        private static void VerifyBattleReferences(Scene scene, Transform[] old, BattleScreen screen, GildedBattleView gilded, string[] screenFields)
        {
            foreach (var component in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)))
            {
                if (component == null || old.Any(item => component.transform.IsChildOf(item))) continue;
                var data = new SerializedObject(component); var property = data.GetIterator();
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var target = property.objectReferenceValue;
                    var transform = target is GameObject go ? go.transform : (target as Component)?.transform;
                    if (transform == null || !old.Any(item => transform.IsChildOf(item))) continue;
                    if (component == screen && screenFields.Contains(property.propertyPath)) continue;
                    if (component == gilded && (property.propertyPath == "_enemyPlate" || property.propertyPath == "_playerPlate")) continue;
                    throw new InvalidOperationException(component.name + " still references an old battle health object via " + property.propertyPath);
                }
            }
        }

        [MenuItem("Tools/Aevareth/Project/Author Home Sleeping Sprite Bounds")]
        public static void AuthorSleepBounds()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var hub = roots.SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
                var home = hub.GetComponent<HomeScreen>();
                var catalog = new SerializedObject(home).FindProperty("_monsterCatalog");
                if (catalog == null || !catalog.isArray || catalog.arraySize == 0)
                    throw new InvalidOperationException("The Home monster catalog is unavailable.");
                var sprites = new List<Sprite>();
                var unique = new HashSet<Sprite>();
                for (int i = 0; i < catalog.arraySize; i++)
                {
                    var monster = catalog.GetArrayElementAtIndex(i).objectReferenceValue as MonsterDefinition;
                    if (monster == null) throw new InvalidOperationException("The Home monster catalog contains a missing definition.");
                    if (monster.Back != null && unique.Add(monster.Back)) sprites.Add(monster.Back);
                    foreach (var back in monster.EvolutionBack ?? Array.Empty<Sprite>())
                        if (back != null && unique.Add(back)) sprites.Add(back);
                }
                var owners = new List<UnityEngine.Object> { hub };
                owners.AddRange(roots.SelectMany(root => root.GetComponentsInChildren<SanctuaryScreen>(true)));
                foreach (var rest in roots.SelectMany(root => root.GetComponentsInChildren<MonsterRestCard>(true)))
                {
                    var panel = new SerializedObject(rest).FindProperty("_panel").objectReferenceValue as MonsterCardPanel;
                    if (panel != null && !owners.Contains(panel)) owners.Add(panel);
                }
                var measured = new Dictionary<Sprite, Rect>();
                bool changed = false;
                foreach (var owner in owners)
                {
                    var fields = new SerializedObject(owner);
                    var authored = fields.FindProperty("_sprites");
                    var bounds = fields.FindProperty("_visibleRects");
                    if (authored == null || bounds == null || authored.arraySize != bounds.arraySize)
                        throw new InvalidOperationException("The existing sprite bounds are incomplete: " + owner.name);
                    var known = new HashSet<Sprite>();
                    for (int i = 0; i < authored.arraySize; i++) known.Add(authored.GetArrayElementAtIndex(i).objectReferenceValue as Sprite);
                    foreach (var sprite in sprites)
                    {
                        if (!known.Add(sprite)) continue;
                        if (!measured.TryGetValue(sprite, out var rect)) measured.Add(sprite, rect = FantasyUiStyle.VisibleRect(sprite));
                        int index = authored.arraySize;
                        authored.InsertArrayElementAtIndex(index); bounds.InsertArrayElementAtIndex(index);
                        authored.GetArrayElementAtIndex(index).objectReferenceValue = sprite;
                        bounds.GetArrayElementAtIndex(index).rectValue = rect;
                        changed = true;
                    }
                    fields.ApplyModifiedPropertiesWithoutUndo();
                }
                if (!changed) return;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Home sleeping sprite bounds.");
                Debug.Log("Authored Home sleeping bounds for " + sprites.Count + " back-facing sprites.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Project/Author Home Sleep Effect")]
        public static void AuthorSleepEffect()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var hub = roots.SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
                var fields = new SerializedObject(hub);
                var hero = fields.FindProperty("_hero").objectReferenceValue as Image;
                var binding = fields.FindProperty("_heroSleepZzz");
                var template = roots.SelectMany(root => root.GetComponentsInChildren<MonsterRestCard>(true)).FirstOrDefault();
                var source = template != null ? new SerializedObject(template).FindProperty("_zzz").objectReferenceValue as Text : null;
                if (hero == null || source == null) throw new InvalidOperationException("Home's existing monster portrait and sleep style are required.");
                var existing = hero.transform.Find("Home Sleep Zzz");
                if (existing != null)
                {
                    if (existing.GetComponent<Text>() != binding.objectReferenceValue)
                        throw new InvalidOperationException("The existing Home sleep effect has a different binding.");
                    return;
                }
                if (binding.objectReferenceValue != null) throw new InvalidOperationException("The Home sleep effect is already bound elsewhere.");
                var child = new GameObject("Home Sleep Zzz", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                Undo.RegisterCreatedObjectUndo(child, "Author Home sleep effect");
                child.layer = hero.gameObject.layer;
                child.transform.SetParent(hero.transform, false);
                var text = child.GetComponent<Text>();
                EditorUtility.CopySerialized(source, text);
                text.text = "Zzz"; text.raycastTarget = false; text.enabled = false;
                text.fontSize = text.resizeTextMaxSize = 65; text.resizeTextMinSize = 44;
                var rect = text.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(.78f, .88f);
                rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(150, 90);
                binding.objectReferenceValue = text;
                fields.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Home sleep effect.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Project/Author Home Health Panel")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (AssetDatabase.LoadMainAssetAtPath(SharedPrefab) != null)
                throw new InvalidOperationException("The Home health presentation is shared; edit the shared prefab instead.");
            var importer = AssetImporter.GetAtPath(ArtPath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("The dedicated Home health plaque is missing.");
            if (importer.textureType != TextureImporterType.Sprite || !importer.alphaIsTransparency || importer.mipmapEnabled)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            var plaque = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath);
            var trackSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Bars/progress_track.png");
            var fillSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Bars/progress_fill.png");
            if (plaque == null || trackSprite == null || fillSprite == null) throw new InvalidOperationException("Home panel artwork is unavailable.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var hub = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
                var home = hub.GetComponent<HomeScreen>();
                var hubData = new SerializedObject(hub);
                var homeData = new SerializedObject(home);
                var panel = hubData.FindProperty("_nameplate").objectReferenceValue as RectTransform;
                var name = homeData.FindProperty("_starterName").objectReferenceValue as Text;
                var level = hubData.FindProperty("_gildedLevel").objectReferenceValue as Text;
                var health = hubData.FindProperty("_gildedHealth").objectReferenceValue as Text;
                var element = hubData.FindProperty("_gildedElement").objectReferenceValue as Image;
                if (panel == null || panel.GetComponent<Button>() == null || name == null || level == null || health == null || element == null ||
                    !name.transform.IsChildOf(panel) || !level.transform.IsChildOf(panel) || !health.transform.IsChildOf(panel) || !element.transform.IsChildOf(panel))
                    throw new InvalidOperationException("The existing Home companion panel bindings are incomplete.");
                var background = panel.GetComponent<Image>();
                if (background == null) throw new InvalidOperationException("The Home panel surface is missing.");
                var old = panel.Find("Home HP Track");
                if (old != null && (old.GetComponent<Image>() == null || old.Find("Home HP Fill")?.GetComponent<Image>() == null))
                    throw new InvalidOperationException("The existing Home health bar is incomplete.");
                var art = panel.Find("Home HP Plaque")?.GetComponent<Image>() ?? CreateImage("Home HP Plaque", panel);
                art.sprite = plaque; art.type = Image.Type.Simple; art.color = Color.white;
                Region(art.rectTransform, 0f, -.18f, 1f, 1.18f); art.transform.SetAsFirstSibling();
                background.sprite = null; background.color = Color.clear;
                panel.GetComponent<Button>().targetGraphic = art;
                var ornament = panel.Find("Gilded Ornament"); if (ornament != null) ornament.gameObject.SetActive(false);
                var condition = hubData.FindProperty("_gildedCondition").objectReferenceValue as Text;
                var conditionBackground = hubData.FindProperty("_gildedConditionBackground").objectReferenceValue as Image;
                if (condition != null) condition.gameObject.SetActive(false);
                if (conditionBackground != null) conditionBackground.gameObject.SetActive(false);
                Region(name.rectTransform, .17f, .54f, .83f, .85f);
                Region(element.rectTransform, .08f, .19f, .15f, .49f);
                Region(level.rectTransform, .16f, .18f, .29f, .49f);
                Region(health.rectTransform, .75f, .18f, .93f, .49f);
                level.fontSize = level.resizeTextMaxSize = 34; level.resizeTextMinSize = 25;
                health.fontSize = health.resizeTextMaxSize = 30; health.resizeTextMinSize = 22;
                var track = old != null ? old.GetComponent<Image>() : CreateImage("Home HP Track", panel);
                track.sprite = trackSprite; track.type = Image.Type.Sliced; track.color = Color.white;
                Region(track.rectTransform, .30f, .21f, .74f, .46f);
                var fill = track.transform.Find("Home HP Fill")?.GetComponent<Image>() ?? CreateImage("Home HP Fill", track.transform);
                fill.sprite = fillSprite; fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = (int)Image.OriginHorizontal.Left; fill.color = new Color(.12f, .78f, .34f, 1f);
                Region(fill.rectTransform, .025f, .20f, .975f, .80f);
                hubData.FindProperty("_hpFill").objectReferenceValue = fill;
                hubData.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Home scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static Image CreateImage(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            child.layer = parent.gameObject.layer; child.transform.SetParent(parent, false);
            var image = child.GetComponent<Image>(); image.raycastTarget = false; return image;
        }

        private static void Region(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom); rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
