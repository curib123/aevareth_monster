using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    public static class ExplorationNodeBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string ScenePath = Root + "Scenes/World Map/World Map.unity";
        private const string PrefabPath = Root + "Prefabs/UI/Components/AevarethExplorationNode.prefab";
        private const string StylePath = Root + "Resources/Aevareth/UI/ExplorationNodeStyle.asset";
        private const string DialoguePath = Root + "Resources/Aevareth/UI/StoryDialogueCatalog.asset";

        [MenuItem("Tools/Aevareth/Author Node Exploration (Validation Only)")]
        public static void Author()
        {
            CommerceShellBuilder.Guard();
            string output = Environment.GetEnvironmentVariable("AEVARETH_EXPLORATION_OUTPUT");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Set external AEVARETH_EXPLORATION_OUTPUT for authoring receipts.");
            output = Path.GetFullPath(output);
            foreach (string assets in new[] { Application.dataPath, "C:/Users/studi/aevareth_monster/Assets" })
                if ((output + Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(assets) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Keep exploration receipts outside Assets.");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string path in new[] { ScenePath, PrefabPath, StylePath, DialoguePath })
                {
                    if (!File.Exists(path)) continue;
                    string backup = Path.Combine(output, "before", path);
                    if (File.Exists(backup)) throw new InvalidOperationException("Use fresh authoring evidence output.");
                    Directory.CreateDirectory(Path.GetDirectoryName(backup)); File.Copy(path, backup);
                }
                var scene = EditorSceneManager.OpenScene(ScenePath);
                var field = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<AdventureFieldView>(true)).Single();
                Configure(field);
                EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output, "authored.json"), JsonUtility.ToJson(new Receipt {
                    MarkerCapacity = new SerializedObject(field).FindProperty("_stopRoots").arraySize,
                    UpdatedFiles = new[] { ScenePath, PrefabPath, StylePath, DialoguePath }
                }, true));
            }
            finally { RestoreScenes(setup); }
        }

        [Serializable] private sealed class Receipt { public int MarkerCapacity; public string[] UpdatedFiles; }

        internal static void Configure(AdventureFieldView field)
        {
            CommerceShellBuilder.Guard(false);
            AuthorMarkers(field);
            var data = new SerializedObject(field);
            var style = AssetDatabase.LoadAssetAtPath<ExplorationNodeStyle>(StylePath);
            if (style == null) throw new InvalidOperationException("Preserve and assign the shared exploration node style.");
            var settings = new SerializedObject(style);
            foreach (var entry in new[] {
                ("_treasureArt", "Icons/Items/item_currency.png"), ("_campArt", "Icons/Navigation/nav_heal.png"),
                ("_questArt", "Icons/Navigation/nav_journal.png"), ("_supplyArt", "Icons/Navigation/nav_bag.png"),
                ("_puzzleArt", "Icons/States/state_focus.png"), ("_portalArt", "Icons/Items/item_prism_orb.png"),
                ("_challengeArt", "Icons/Stats/stat_attack.png"), ("_discoveryArt", "Icons/Navigation/nav_map.png") })
                if (settings.FindProperty(entry.Item1).objectReferenceValue == null)
                    settings.FindProperty(entry.Item1).objectReferenceValue = FantasyUiStyle.Sprite(entry.Item2);
            settings.ApplyModifiedPropertiesWithoutUndo();
            var catalog = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(DialoguePath);
            var oldInstructions = new[] {
                "Press Continue to walk to the next story stop. Talk opens a conversation and Open claims a hidden chest. Your progress saves after each completed interaction.",
                "Open the quest panel to read your Journal. Choose Side quests, then Visit for camps, habitats and optional discoveries. Continue walks the connected route to your chosen place." };
            for (int i = 0; i < oldInstructions.Length; i++)
                foreach (var conversation in catalog.Conversations.Where(c => c.Key == "tutorial/" + (i + 1)))
                    foreach (var line in conversation.Lines.Where(l => l.Text == oldInstructions[i]))
                    { line.Text = FirstWorldTutorialView.Pages[i + 1]; EditorUtility.SetDirty(catalog); }
            SanctuaryUi.Set(data, "_nodeStyle", style);
            SanctuaryUi.Set(data, "_layoutCanvas", field.GetComponentInParent<Canvas>());
            var header = data.FindProperty("_gildedHeader").objectReferenceValue as RectTransform;
            if (header != null)
            {
                var shared = new SerializedObject(header.GetComponent<CelestialHeader>());
                SanctuaryUi.Set(data, "_gildedProfileButton", shared.FindProperty("_avatarButton").objectReferenceValue);
                SanctuaryUi.Set(data, "_gildedSettingsButton", shared.FindProperty("_settingsButton").objectReferenceValue);
                SanctuaryUi.Set(data, "_gildedBagButton", shared.FindProperty("_bagButton").objectReferenceValue);
                foreach (var text in header.GetComponentsInChildren<Text>(true)) text.verticalOverflow = VerticalWrapMode.Overflow;
            }
            var navigation = data.FindProperty("_navigation").objectReferenceValue as RectTransform;
            if (navigation != null)
                foreach (var text in navigation.GetComponentsInChildren<Text>(true)) text.verticalOverflow = VerticalWrapMode.Overflow;
            var scroll = (ScrollRect)data.FindProperty("_scroll").objectReferenceValue;
            var coverage = field.transform.Find("Exploration Painted Coverage")?.GetComponent<Image>()
                ?? scroll.viewport.Find("Exploration Painted Coverage")?.GetComponent<Image>();
            if (coverage == null) coverage = CreateImage("Exploration Painted Coverage", field.transform, null);
            coverage.transform.SetParent(field.transform, false);
            coverage.raycastTarget = false; coverage.transform.SetAsFirstSibling();
            SanctuaryUi.Set(data, "_coverage", coverage);
            foreach (string key in new[] { "_gildedHeader", "_navigation", "_worldButton", "_codexButton", "_gildedHomeButton", "_gildedProfileButton", "_gildedBagButton", "_gildedSettingsButton" })
                if (data.FindProperty(key).objectReferenceValue is Component component) component.gameObject.SetActive(true);
            foreach (string key in new[] { "_returnButton", "_minimapFrame", "_companionsButton" })
                if (data.FindProperty(key).objectReferenceValue is Component component) component.gameObject.SetActive(false);
            // Direct node movement was verified before retiring these owned Continue controls.
            foreach (string key in new[] { "_guideButton", "_exploreButton" })
                if (data.FindProperty(key).objectReferenceValue is Component component)
                {
                    if (!component.transform.IsChildOf(field.transform)) throw new InvalidOperationException("Preserve controls outside the owned exploration field.");
                    Object.DestroyImmediate(component.gameObject); SanctuaryUi.Set(data, key, null);
                }
            SanctuaryUi.Set(data, "_guideLabel", null);
            data.ApplyModifiedPropertiesWithoutUndo();
            ConfigureRoadOnlyPresentation(field);
            var layout = field.GetComponent<GildedLayout>(); if (layout != null) Object.DestroyImmediate(layout);
            field.ApplyLayout();
        }

        internal static void AuthorMarkers(AdventureFieldView field)
        {
            CommerceShellBuilder.Guard(false);
            var data = new SerializedObject(field);
            var existing = data.FindProperty("_stopRoots");
            var source = existing.arraySize > 0 ? existing.GetArrayElementAtIndex(0).objectReferenceValue as RectTransform : null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                if (source == null) throw new InvalidOperationException("Retain an authored field marker as the migration source.");
                var temporary = Object.Instantiate(source.gameObject);
                try
                {
                    temporary.name = "Aevareth Exploration Node";
                    var root = (RectTransform)temporary.transform;
                    root.anchorMin = root.anchorMax = root.pivot = Vector2.zero;
                    root.anchoredPosition = Vector2.zero; root.localScale = Vector3.one; root.localRotation = Quaternion.identity;
                    var button = root.GetComponentInChildren<Button>(true);
                    if (button.GetComponent<FieldNodeView>() == null) button.gameObject.AddComponent<FieldNodeView>();
                    var ring = root.Find("Golden Field Landing").GetComponent<Image>();
                    var halo = root.Find("Current Location Halo")?.GetComponent<Image>();
                    if (halo == null) halo = CreateImage("Current Location Halo", root, ring.sprite);
                    AdventureUiBuilder.Place(halo.rectTransform, 0, 0, 113, 48); halo.transform.SetAsFirstSibling();
                    halo.color = new Color(.25f,.91f,1f,.48f);
                    if (root.Find("Field Location Type") == null)
                    {
                        var label = CreateText("Field Location Type", root, string.Empty, 24, FontStyle.Bold);
                        label.font = root.Find("Field Location Title").GetComponent<Text>().font;
                        label.alignment = TextAnchor.MiddleCenter;
                        AdventureUiBuilder.Place(label.rectTransform, 197, -68, 280, 28);
                    }
                    foreach (var graphic in root.GetComponentsInChildren<Graphic>(true))
                        graphic.raycastTarget = graphic == button.GetComponent<Graphic>();
                    prefab = PrefabUtility.SaveAsPrefabAsset(temporary, PrefabPath);
                }
                finally { Object.DestroyImmediate(temporary); }
            }
            var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var button = contents.GetComponentInChildren<Button>(true);
                bool changed = false;
                if (!(button is FieldNodeButton))
                {
                    var host = button.gameObject; var graphic = button.targetGraphic; var colors = button.colors;
                    var transition = button.transition; var sprites = button.spriteState; var triggers = button.animationTriggers;
                    var links = button.navigation; var click = button.onClick; bool available = button.interactable;
                    Object.DestroyImmediate(button);
                    button = host.AddComponent<FieldNodeButton>(); button.targetGraphic = graphic; button.colors = colors;
                    button.transition = transition; button.spriteState = sprites; button.animationTriggers = triggers;
                    button.navigation = links; button.onClick = click; button.interactable = available; changed = true;
                }
                if (button.transform.Find("Aevareth Marker Status") == null)
                {
                    AevarethUiSkin.ApplyMarkerStatus(button.transform, "Grass", false, false, false);
                    changed = true;
                }
                if (contents.transform.Find("Route Direction") == null)
                {
                    var arrow = CreateImage("Route Direction", contents.transform, FantasyUiStyle.Sprite("Icons/States/state_arrow.png"));
                    AdventureUiBuilder.Place(arrow.rectTransform,0,0,80,80); arrow.raycastTarget=false; arrow.gameObject.SetActive(false); changed=true;
                }
                foreach (string name in new[] { "Field Location Nameplate", "Field Location Title", "Field Location Type" })
                {
                    var guide = contents.transform.Find(name);
                    if (guide != null && guide.gameObject.activeSelf) { guide.gameObject.SetActive(false); changed = true; }
                }
                if(changed)PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            int capacity = AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "Data/Adventure/Maps" })
                .Select(g => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Max(m => m.Nodes.Max(n => n.NeighborNodeIds.Length) + 1);
            var buttons = data.FindProperty("_stopButtons");
            if (existing.arraySize == capacity && source != null && PrefabUtility.GetCorrespondingObjectFromSource(source.gameObject) == prefab &&
                Enumerable.Range(0,buttons.arraySize).All(i=>buttons.GetArrayElementAtIndex(i).objectReferenceValue is FieldNodeButton) && data.FindProperty("_stopDirections").arraySize==capacity) return;
            var old = Enumerable.Range(0, existing.arraySize).Select(i => existing.GetArrayElementAtIndex(i).objectReferenceValue as RectTransform).Where(t => t != null).ToArray();
            var content = (RectTransform)data.FindProperty("_content").objectReferenceValue;
            var roots = new RectTransform[capacity];
            for (int i = 0; i < capacity; i++)
            {
                roots[i] = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, content)).GetComponent<RectTransform>();
                roots[i].gameObject.SetActive(false);
            }
            SanctuaryUi.Array(data, "_stopRoots", roots);
            SanctuaryUi.Array(data, "_stopButtons", roots.Select(r => r.GetComponentInChildren<Button>(true)).ToArray());
            SanctuaryUi.Array(data, "_stopLabels", roots.Select(r => r.Find("Field Location Title").GetComponent<Text>()).ToArray());
            SanctuaryUi.Array(data, "_stopTypes", roots.Select(r => r.Find("Field Location Type").GetComponent<Text>()).ToArray());
            SanctuaryUi.Array(data, "_stopRings", roots.Select(r => r.Find("Golden Field Landing").GetComponent<Image>()).ToArray());
            SanctuaryUi.Array(data, "_stopHalos", roots.Select(r => r.Find("Current Location Halo").GetComponent<Image>()).ToArray());
            SanctuaryUi.Array(data, "_stopPortraits", roots.Select(r => r.Find("Field Location Character").GetComponent<Image>()).ToArray());
            SanctuaryUi.Array(data, "_stopSymbols", roots.Select(r => r.GetComponentInChildren<MapElementGraphic>(true)).ToArray());
            SanctuaryUi.Array(data, "_stopDirections", roots.Select(r => r.Find("Route Direction").GetComponent<Image>()).ToArray());
            data.ApplyModifiedPropertiesWithoutUndo();
            foreach (var root in old) Object.DestroyImmediate(root.gameObject);
        }

        [MenuItem("Tools/Aevareth/Remove Exploration Text Guides (Validation Only)")]
        public static void AuthorRoadOnlyPresentation()
        {
            CommerceShellBuilder.Guard();
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath);
                var field = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<AdventureFieldView>(true)).Single();
                AuthorMarkers(field);
                ConfigureRoadOnlyPresentation(field);
                field.ApplyLayout();
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
            }
            finally { RestoreScenes(setup); }
        }

        private static void ConfigureRoadOnlyPresentation(AdventureFieldView field)
        {
            var data = new SerializedObject(field);
            data.FindProperty("_allowLandscapeRotation").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
            foreach (string key in new[] { "_feedbackRoot", "_objectiveLabel", "_mapTitle", "_guideButton" })
                if (data.FindProperty(key).objectReferenceValue is Component guide) guide.gameObject.SetActive(false);
            // Keep Journal access without an objective strip or text guide over the terrain.
            if (data.FindProperty("_objectiveButton").objectReferenceValue is Button journal)
            {
                journal.image.sprite = FantasyUiStyle.Sprite("Icons/Navigation/nav_journal.png");
                journal.image.type = Image.Type.Simple; journal.image.color = Color.white; journal.image.preserveAspect = true;
                foreach (Transform child in journal.transform) child.gameObject.SetActive(false);
            }
            foreach (var root in field.GetComponentsInChildren<Transform>(true))
                if (root.name == "Field Location Nameplate" || root.name == "Field Location Title" || root.name == "Field Location Type")
                    root.gameObject.SetActive(false);
        }
    }
}
