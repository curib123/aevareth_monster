using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit authoring and preview of the starter selection's stats, opening skills and recommended companion.
    /// </summary>
    public static class StarterInsightAuthoring
    {
        public const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Starter Selection/Starter Selection.unity";
        public const string FirstWorldPath = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset";
        public const string RecommendedStarter = "leafkit";
        public const string PanelName = "Starter Insight Panel", RibbonName = "Recommended Ribbon";
        private static readonly string[] StatLabels = { "HP", "OFFENCE", "DEFENCE", "CRITICAL" };
        // Darker than CommerceUi.Gold so small captions stay readable on the parchment panel.
        private static readonly Color Muted = new Color(.43f, .31f, .12f);
        // GildedLayout reference placements (941 x 1672 units, top-left origin): a shorter carousel makes room for the panel.
        private static readonly Rect CarouselPlacement = new Rect(0, 410, 941, 600);
        private static readonly Rect PanelPlacement = new Rect(45, 1018, 851, 298);
        private static readonly Rect HintPlacement = new Rect(45, 1320, 851, 70);

        /// <summary>
        /// Adds the level-1 stats, the four opening moves and the recommended companion to the saved Starter Selection scene.
        /// Additive and idempotent: an existing panel or ribbon is re-wired, never rebuilt, so Inspector tuning is kept.
        /// Leafkit is recommended: the three starters share level-1 stats, and Verdant Reach's Grass creatures deal extra
        /// damage to Water and Fire but normal damage to Grass.
        /// </summary>
        [MenuItem("Tools/Aevareth/Onboarding/Author Starter Stats, Skills and Recommendation")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                // Load assets after opening the scene: opening unloads unreferenced assets loaded earlier.
                var theme = CommerceUiTheme.Load();
                var world = AssetDatabase.LoadAssetAtPath<MapDefinition>(FirstWorldPath);
                if (theme == null || world == null) throw new InvalidOperationException("The commerce theme or first world is missing.");
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ChoiceSelectionScreen>(true)).Single();
                var layout = screen.GetComponent<ChoiceSelectionLayout>();
                var safe = Read<RectTransform>(layout, "_safeArea");
                var gilded = Read<GildedLayout>(layout, "_gildedLayout");
                var ids = ReadStrings(screen, "_choiceIds");
                var cards = ReadArray<MonsterCardPanel>(screen, "_choiceCards");
                if (safe == null || gilded == null || cards.Length != ids.Length || Array.IndexOf(ids, RecommendedStarter) < 0)
                    throw new InvalidOperationException("The saved starter scene references are incomplete.");

                var existing = safe.Find(PanelName) as RectTransform;
                var panel = existing != null ? existing : BuildPanel(safe, theme);
                var stats = Enumerable.Range(0, 4).Select(i => Child<Text>(panel, "Stat " + i + "/Value")).ToArray();
                var icons = Enumerable.Range(0, 4).Select(i => Child<Image>(panel, "Opening Move " + i + "/Rune")).ToArray();
                var names = Enumerable.Range(0, 4).Select(i => Child<Text>(panel, "Opening Move " + i + "/Name")).ToArray();
                var levels = Enumerable.Range(0, 4).Select(i => Child<Text>(panel, "Opening Move " + i + "/Level")).ToArray();
                var badges = cards.Select(card => (card.transform.Find(RibbonName) ?? BuildRibbon(card.transform, theme)).gameObject).ToArray();

                var owner = new SerializedObject(screen);
                owner.FindProperty("_recommendedId").stringValue = RecommendedStarter;
                owner.FindProperty("_firstWorld").objectReferenceValue = world;
                owner.FindProperty("_insightAdvice").objectReferenceValue = Child<Text>(panel, "Advice");
                owner.FindProperty("_elementSkill").objectReferenceValue = Child<Text>(panel, "Element Skill");
                SetArray(owner, "_statValues", stats);
                SetArray(owner, "_skillIcons", icons);
                SetArray(owner, "_skillNames", names);
                SetArray(owner, "_skillLevels", levels);
                SetArray(owner, "_recommendedBadges", badges);
                owner.ApplyModifiedPropertiesWithoutUndo();
                if (new SerializedObject(screen).FindProperty("_firstWorld").objectReferenceValue != world)
                    throw new InvalidOperationException("The first world reference did not bind.");

                Place(gilded, Read<RectTransform>(layout, "_carouselViewport"), CarouselPlacement);
                Place(gilded, panel, PanelPlacement);
                Place(gilded, Read<RectTransform>(layout, "_swipeHint"), HintPlacement);
                screen.PreviewChoice(Array.IndexOf(ids, RecommendedStarter));
                layout.ApplyLayout();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Could not save the starter scene.");
                Debug.Log("AEVARETH_STARTER_INSIGHT: stats, opening moves and " + RecommendedStarter + " recommendation authored.");
            }
            finally
            {
                if (previous != null && previous.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(previous);
            }
        }

        private static RectTransform BuildPanel(RectTransform safe, CommerceUiTheme theme)
        {
            var panel = CommerceUi.Surface(PanelName, safe, theme).rectTransform;
            // Body font: the matchup sentence must fit on up to two lines at phone width.
            var advice = CommerceUi.Text("Advice", panel, "Recommended", theme, .04f, .78f, .96f, .98f, 22);
            advice.color = CommerceUi.Ink; advice.fontStyle = FontStyle.Bold; advice.resizeTextMinSize = 14;
            for (int i = 0; i < 4; i++)
            {
                var stat = CommerceUi.Rect("Stat " + i, panel, .04f + i * .23f, .54f, .04f + (i + 1) * .23f, .79f);
                var label = CommerceUi.Text("Label", stat, StatLabels[i], theme, 0, .58f, 1, 1, 18, true);
                label.color = Muted;
                CommerceUi.Text("Value", stat, "-", theme, 0, 0, 1, .60f, 32, true);
            }
            var heading = CommerceUi.Text("Opening Moves Heading", panel, "OPENING MOVES", theme, .04f, .44f, .96f, .54f, 18, true);
            heading.color = Muted;
            for (int i = 0; i < 4; i++)
            {
                var move = CommerceUi.Rect("Opening Move " + i, panel, .03f + i * .235f, .13f, .03f + (i + 1) * .235f, .44f);
                CommerceUi.Art("Rune", move, null, 0, .05f, .34f, .95f);
                var name = CommerceUi.Text("Name", move, "-", theme, .36f, .42f, 1, .98f, 20, true);
                name.alignment = TextAnchor.LowerLeft;
                var level = CommerceUi.Text("Level", move, "-", theme, .36f, .02f, 1, .42f, 18, true);
                level.alignment = TextAnchor.UpperLeft;
                level.color = Muted;
            }
            CommerceUi.Text("Element Skill", panel, "-", theme, .04f, .02f, .96f, .13f, 20);
            return panel;
        }

        private static Transform BuildRibbon(Transform card, CommerceUiTheme theme)
        {
            // A tab on the card's top border, above the element and type icons, inside the carousel viewport.
            var ribbon = CommerceUi.Surface(RibbonName, card, theme, .30f, .975f, .70f, 1.035f, true);
            var caption = CommerceUi.Text("Caption", ribbon.transform, "RECOMMENDED", theme, .04f, .06f, .96f, .94f, 20, true);
            caption.color = new Color(.96f, .89f, .68f);
            ribbon.raycastTarget = false;
            return ribbon.transform;
        }

        private static T Child<T>(Transform root, string path) where T : Component
        {
            var found = root.Find(path);
            var component = found != null ? found.GetComponent<T>() : null;
            if (component == null) throw new InvalidOperationException("Missing " + path + " under " + root.name + ".");
            return component;
        }

        private static T Read<T>(UnityEngine.Object target, string name) where T : UnityEngine.Object =>
            (T)new SerializedObject(target).FindProperty(name).objectReferenceValue;

        private static T[] ReadArray<T>(UnityEngine.Object target, string name) where T : UnityEngine.Object
        {
            var property = new SerializedObject(target).FindProperty(name);
            return Enumerable.Range(0, property.arraySize).Select(i => (T)property.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
        }

        private static string[] ReadStrings(UnityEngine.Object target, string name)
        {
            var property = new SerializedObject(target).FindProperty(name);
            return Enumerable.Range(0, property.arraySize).Select(i => property.GetArrayElementAtIndex(i).stringValue).ToArray();
        }

        private static void SetArray(SerializedObject owner, string name, UnityEngine.Object[] values)
        {
            var property = owner.FindProperty(name);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static void Place(GildedLayout layout, RectTransform target, Rect placement)
        {
            if (target == null) throw new InvalidOperationException("A starter layout target is missing.");
            var so = new SerializedObject(layout);
            var targets = so.FindProperty("_targets");
            var placements = so.FindProperty("_placements");
            int index = -1;
            for (int i = 0; i < targets.arraySize; i++)
                if (targets.GetArrayElementAtIndex(i).objectReferenceValue == target) { index = i; break; }
            if (index < 0) { index = targets.arraySize; targets.arraySize++; placements.arraySize = targets.arraySize; }
            targets.GetArrayElementAtIndex(index).objectReferenceValue = target;
            placements.GetArrayElementAtIndex(index).rectValue = placement;
            so.ApplyModifiedPropertiesWithoutUndo();
        }


        [MenuItem("Tools/Aevareth/Onboarding/Render Starter Selection Previews")]
        public static void RenderPreviews()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string session = Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION");
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrEmpty(session) || string.IsNullOrEmpty(output) ||
                Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("A scoped test session and preview output outside Assets are required.");
            Directory.CreateDirectory(output);
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<ChoiceSelectionScreen>(true)).Single();
                var canvas = screen.GetComponent<Canvas>();
                var layout = screen.GetComponent<ChoiceSelectionLayout>();
                for (int choice = 0; choice < 3; choice++)
                {
                    screen.PreviewChoice(choice);
                    foreach (var size in new[] { new Vector2Int(540, 960), new Vector2Int(540, 1200), new Vector2Int(660, 880) })
                        StartupSceneBuilder.RenderPreview(canvas, canvas.worldCamera, size.x, size.y,
                            Path.Combine(output, "starter-" + choice + "-" + size.x + "x" + size.y + ".png"),
                            layout != null ? new Action(layout.ApplyLayout) : null);
                }
                Debug.Log("AEVARETH_STARTER_PREVIEWS: " + output);
            }
            finally
            {
                if (previous != null && previous.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(previous);
            }
        }
    }
}
