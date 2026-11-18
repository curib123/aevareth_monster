using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>Explicit dialogue authoring and narrow catalog updates; never runs during import.</summary>
    public static partial class StoryDialogueBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Ui = Root + "Resources/Aevareth/UI/";
        private const string PrefabPath = Ui + "StoryDialogue.prefab";

        [MenuItem("Tools/Aevareth/Story/Author Regional Investigation Actions")]
        public static void AuthorRegionalInvestigations()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with an isolated test session.");
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var view = root.GetComponent<StoryDialogueView>();
                var fields = new SerializedObject(view);
                if (fields.FindProperty("_investigationActions").arraySize == 0)
                {
                    var panel = (RectTransform)fields.FindProperty("_panel").objectReferenceValue;
                    AuthorInvestigationButtons(view, panel);
                    if (!PrefabUtility.SaveAsPrefabAsset(root, PrefabPath))
                        throw new InvalidOperationException("Unable to save investigation actions.");
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            var dialogue = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(Ui + "StoryDialogueCatalog.asset");
            foreach (var world in FallingStarStory.Worlds)
            {
                var story = AssetDatabase.LoadAssetAtPath<RealmWorldStory>(Root + "Data/Adventure/WorldStories/" + world.Id + ".asset");
                foreach (var task in LocalAdventure.Investigations(world.Index))
                {
                    string id = task.Id(world.Id);
                    var activity = story.Activities.Single(a => a.Id == id);
                    activity.Kind = AdventureKind.Puzzle;
                    activity.Prompt = task.Request;
                    activity.Choices = task.Actions();
                    story.Quests.Single(q => q.Id == id).Summary = task.Request;
                    var turn = dialogue.Conversations.Single(c => c.Key == "activity/" + id + "/prompt").Lines.Single();
                    turn.Text = task.Request;
                    EditorUtility.SetDirty(story);
                    EditorUtility.SetDirty(dialogue);
                }
            }
            AssetDatabase.SaveAssets();
        }

        private static void AuthorInvestigationButtons(StoryDialogueView view, RectTransform panel)
        {
            var fields = new SerializedObject(view);
            var buttons = fields.FindProperty("_investigationActions");
            var labels = fields.FindProperty("_investigationLabels");
            buttons.arraySize = labels.arraySize = 2;
            var actions = new Button[2];
            for (int i = 0; i < 2; i++)
            {
                var face = GildedArtBuilder.Surface("Investigation Action " + (i + 1), panel, primary: true);
                Region(face.rectTransform, i == 0 ? .01f : .51f, 1.02f, i == 0 ? .49f : .99f, 1.28f);
                face.raycastTarget = true;
                actions[i] = face.gameObject.AddComponent<Button>();
                actions[i].targetGraphic = face;
                var label = Text("Action", face.transform, "", 30, true);
                Region(label.rectTransform, .05f, .10f, .95f, .90f);
                label.color = Color.white;
                label.alignment = TextAnchor.MiddleCenter;
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = 30;
                label.raycastTarget = false;
                buttons.GetArrayElementAtIndex(i).objectReferenceValue = actions[i];
                labels.GetArrayElementAtIndex(i).objectReferenceValue = label;
                face.gameObject.SetActive(false);
            }
            actions[0].navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = actions[1] };
            actions[1].navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = actions[0] };
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Aevareth/Story/Author Tap Dialogue (Validation Only)")]
        public static void Build()
        {
            Guard();
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var catalog = AuthorCatalog(); AuthorPrefab(catalog);
                UpgradeTutorial();
                foreach (string scene in new[] { "World Map/World Map", "Home/Home" })
                {
                    var opened = EditorSceneManager.OpenScene(Root + "Scenes/" + scene + ".unity");
                    foreach (var root in opened.GetRootGameObjects())
                    {
                        if (root == null) continue;
                        var host = root.GetComponentInChildren<RealmAdventureHost>(true);
                        if (host == null) continue;
                        var view = AuthorScene(host);
                        var world = host.GetComponent<WorldMapScreen>();
                        if (world != null)
                        {
                            Set(world, "_storyDialogue", view);
                        }
                    }
                    EditorSceneManager.SaveScene(opened);
                }
                AssetDatabase.SaveAssets();
                Debug.Log("STORY_DIALOGUE_AUTHORED conversations=" + catalog.Conversations.Length + " characters=" + catalog.Characters.Length);
            }
            finally { RestoreScenes(setup); }
        }

        public static void BuildAndRender() { Build(); RenderPreviews(); }

        [MenuItem("Tools/Aevareth/Story/Author Platformer Tutorial Instructions")]
        public static void AuthorPlatformerTutorialInstructions()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var catalog = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(Ui + "StoryDialogueCatalog.asset");
            if (catalog == null || catalog.Conversations == null || FirstWorldTutorialView.Pages.Length < 3)
                throw new InvalidOperationException("The existing dialogue catalog and platformer tutorial pages are required.");
            var lines = new DialogueLine[2];
            for (int index = 1; index <= 2; index++)
            {
                string key = "tutorial/" + index;
                var matches = catalog.Conversations.Where(conversation => conversation != null && conversation.Key == key).ToArray();
                if (matches.Length != 1 || matches[0].Lines == null || matches[0].Lines.Length != 1 || matches[0].Lines[0] == null)
                    throw new InvalidOperationException("The existing " + key + " conversation must contain exactly one line.");
                lines[index - 1] = matches[0].Lines[0];
            }
            for (int index = 1; index <= 2; index++)
            {
                if (lines[index - 1].Text == FirstWorldTutorialView.Pages[index]) continue;
                lines[index - 1].Text = FirstWorldTutorialView.Pages[index];
                EditorUtility.SetDirty(catalog);
            }
            AssetDatabase.SaveAssetIfDirty(catalog);
        }

        public static void RenderPreviews()
        {
            Guard();
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrEmpty(output) || Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Set dialogue preview output outside Assets.");
            Directory.CreateDirectory(output); var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(Root + "Scenes/World Map/World Map.unity");
                var world = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                world.PreviewMap(map);
                var canvas = world.GetComponent<Canvas>(); var camera = canvas.worldCamera;
                var dialogue = (StoryDialogueView)new SerializedObject(world).FindProperty("_storyDialogue").objectReferenceValue;
                foreach (string id in new[] { "keeper", "traveler" })
                {
                    var node = map.Nodes.FirstOrDefault(n => n.Id == id) ?? map.Nodes.First(n => n.Trigger == NodeTrigger.Npc);
                    world.PreviewDialogue(node);
                    foreach (var size in new[] { new Vector2Int(1080, 1920), new Vector2Int(1920, 1080), new Vector2Int(2340, 1080), new Vector2Int(1536, 2048) })
                    {
                        RenderPreview(canvas, camera, size.x, size.y, Path.Combine(output, id + "-" + size.x + "x" + size.y + ".png"), () =>
                        {
                            Canvas.ForceUpdateCanvases();
                            canvas.GetComponent<PortraitFrame>()?.ApplyLayout();
                            dialogue.ApplyLayout();
                        });
                    }
                }
            }
            finally { RestoreScenes(setup); }
        }

        private static void Guard()
        {
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).TrimEnd(Path.DirectorySeparatorChar);
            if (project.Equals(Path.GetFullPath("C:/Users/studi/aevareth_monster"), StringComparison.OrdinalIgnoreCase) ||
                PlayerSettings.companyName != "CodexValidation" || PlayerSettings.productName != "AevarethExplorationValidated")
                throw new InvalidOperationException("Author dialogue only in a disposable filesystem copy with the validation save identity.");
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
                if (EditorSceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Do not replace a modified loaded scene.");
        }

        private static StoryDialogueCatalog AuthorCatalog()
        {
            string path = Ui + "StoryDialogueCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(path);
            if (catalog == null) { catalog = ScriptableObject.CreateInstance<StoryDialogueCatalog>(); AssetDatabase.CreateAsset(catalog, path); }
            var conversations = new List<StoryConversation>(catalog.Conversations);
            var keys = new HashSet<string>(conversations.Select(c => c.Key));
            var characters = new Dictionary<string, DialogueCharacter>(StringComparer.Ordinal);
            foreach (var character in catalog.Characters) characters[character.Name] = character;
            void Add(string key, string speaker, Sprite portrait, string text)
            {
                if (!string.IsNullOrWhiteSpace(speaker))
                {
                    if (!characters.TryGetValue(speaker, out var character)) characters.Add(speaker, new DialogueCharacter { Name = speaker, Portrait = portrait });
                    else if (character.Portrait == null && portrait != null) character.Portrait = portrait;
                }
                if (!keys.Add(key)) return;
                conversations.Add(new StoryConversation { Key = key, Lines = new[] { new DialogueLine { Speaker = speaker, Portrait = portrait, Text = text ?? string.Empty } } });
            }
            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "Data/Adventure/Maps" })
                .Select(g => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(g))).Where(m => m != null).OrderBy(m => m.Id).ToArray();
            foreach (var map in maps)
                foreach (var node in map.Nodes.Where(n => n != null))
                {
                    if (!string.IsNullOrWhiteSpace(node.Dialogue)) Add("node/" + map.Id + "/" + node.Id + "/base", node.Speaker, node.Portrait, node.Dialogue);
                    foreach (var phase in node.StoryPhases ?? Array.Empty<NodeStoryPhase>())
                        if (phase != null) Add("node/" + map.Id + "/" + node.Id + "/" + phase.Id, node.Speaker, node.Portrait, phase.Dialogue);
                }
            var realm = RealmAdventureCatalog.Load();
            foreach (var activity in realm.Activities.Where(a => a != null))
            {
                var map = maps.FirstOrDefault(m => m.Id == activity.MapId);
                var node = map?.Nodes.FirstOrDefault(n => n.Id == activity.NodeId);
                Add("activity/" + activity.Id + "/prompt", activity.Speaker, node?.Portrait, activity.Prompt);
                foreach (var choice in activity.Choices ?? Array.Empty<AdventureChoice>())
                    if (choice != null) Add("activity/" + activity.Id + "/response/" + choice.Id, activity.Speaker, node?.Portrait, choice.Response);
            }
            var guide = maps.First(m => m.Id == "verdant-reach").Nodes.First(n => n.Id == "keeper").Portrait;
            for (int i = 0; i < FirstWorldTutorialView.Pages.Length; i++) Add("tutorial/" + i, "Lira", guide, FirstWorldTutorialView.Pages[i]);
            catalog.Conversations = conversations.OrderBy(c => c.Key, StringComparer.Ordinal).ToArray();
            catalog.Characters = characters.Values.OrderBy(c => c.Name, StringComparer.Ordinal).ToArray();
            EditorUtility.SetDirty(catalog);
            AuthorPlatformerTutorialInstructions();
            return catalog;
        }

        private static TMP_FontAsset AuthorFont(StoryDialogueCatalog catalog)
        {
            string path = Ui + "StoryDialogueFont.asset";
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (font == null)
            {
                var source = AssetDatabase.LoadAssetAtPath<Font>(Root + "Resources/Aevareth/BattleHud/BattleSerif.ttf");
                font = TMP_FontAsset.CreateFontAsset(source, 48, 5, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic);
                font.name = "Story Dialogue Serif"; font.isMultiAtlasTexturesEnabled = true;
                AssetDatabase.CreateAsset(font, path); AssetDatabase.AddObjectToAsset(font.material, font);
            }
            var fontFields = new SerializedObject(font); fontFields.FindProperty("m_ClearDynamicDataOnBuild").boolValue = false; fontFields.ApplyModifiedPropertiesWithoutUndo();
            string characters = string.Concat(Enumerable.Range(32, 224).Select(c => (char)c)) +
                string.Concat(catalog.Conversations.SelectMany(c => c.Lines).Select(l => l.Text));
            font.TryAddCharacters(new string(characters.Distinct().ToArray()), out string missing);
            foreach (var texture in font.atlasTextures)
            {
                texture.name = "Story Dialogue Atlas";
                if (!AssetDatabase.Contains(texture)) AssetDatabase.AddObjectToAsset(texture, font);
                EditorUtility.SetDirty(texture);
            }
            EditorUtility.SetDirty(font.material); EditorUtility.SetDirty(font);
            if (!font.HasCharacter('W') || font.atlasTexture.width < 2) throw new InvalidOperationException("The dialogue font atlas could not be authored.");
            return font;
        }

        private static void AuthorPrefab(StoryDialogueCatalog catalog)
        {
            var settings = Resources.Load<TMP_Settings>("TMP Settings");
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<TMP_Settings>();
                var fields = new SerializedObject(settings); fields.FindProperty("assetVersion").stringValue = "2"; fields.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.CreateAsset(settings, Root + "Resources/TMP Settings.asset");
            }
            var font = AuthorFont(catalog);
            var defaults = new SerializedObject(settings);
            if (defaults.FindProperty("m_defaultFontAsset").objectReferenceValue == null)
            { defaults.FindProperty("m_defaultFontAsset").objectReferenceValue = font; defaults.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(settings); }
            var root = new GameObject("Story Dialogue", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(Image));
            // Author under a Canvas so Unity cannot serialize a zero standalone Canvas scale into the inactive prefab.
            var authoringCanvas = new GameObject("Dialogue Authoring Canvas", typeof(RectTransform), typeof(Canvas));
            authoringCanvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            root.transform.SetParent(authoringCanvas.transform, false); Stretch((RectTransform)root.transform);
            root.layer = 5;
            var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.overrideSorting = true; canvas.sortingOrder = 31500;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920); scaler.matchWidthOrHeight = .5f;
            var veil = root.GetComponent<Image>(); veil.color = new Color(.02f, .06f, .06f, .10f); veil.raycastTarget = true;
            var view = root.AddComponent<StoryDialogueView>(); view.transition = Selectable.Transition.None; view.targetGraphic = veil;
            view.navigation = new Navigation { mode = Navigation.Mode.None };
            StoryDialogueBackdropAuthoring.AuthorInto(root, view);
            var safe = CreateRect("Dialogue Safe Area", root.transform); Stretch(safe);
            var fade = safe.gameObject.AddComponent<CanvasGroup>();
            var portrait = CreateImage("Character Expression", safe, null); portrait.preserveAspect = true; portrait.raycastTarget = false;
            portrait.rectTransform.anchorMin = portrait.rectTransform.anchorMax = new Vector2(.5f, .33f);
            portrait.rectTransform.pivot = new Vector2(.5f, 0); portrait.rectTransform.anchoredPosition = Vector2.zero; portrait.rectTransform.sizeDelta = new Vector2(500, 650);
            var panel = GildedArtBuilder.Surface("Dialogue Box", safe); panel.raycastTarget = false;
            foreach (var image in panel.GetComponentsInChildren<Image>()) image.raycastTarget = false;
            var speaker = Text("Speaker Name", panel.transform, "", 34, true); Region(speaker.rectTransform, .05f, .79f, .95f, .95f); speaker.alignment = TextAnchor.MiddleLeft;
            var bodyRect = CreateRect("Dialogue Text", panel.transform); Region(bodyRect, .05f, .24f, .95f, .76f);
            var body = bodyRect.gameObject.AddComponent<TextMeshProUGUI>(); body.font = font; body.fontSize = 32;
            body.color = GildedArtBuilder.Ink; body.alignment = TextAlignmentOptions.TopLeft; body.textWrappingMode = TextWrappingModes.Normal;
            body.overflowMode = TextOverflowModes.Page; body.raycastTarget = false; body.richText = true;
            var error = Text("Dialogue Save Error", panel.transform, "", 22, false); error.color = new Color(.60f, .17f, .10f); Region(error.rectTransform, .05f, .13f, .95f, .24f);
            var indicator = Text("Tap To Continue", panel.transform, "Tap to continue", 22, false); Region(indicator.rectTransform, .05f, .025f, .95f, .13f); indicator.alignment = TextAnchor.MiddleRight;
            foreach (var label in new[] { speaker, error, indicator }) label.raycastTarget = false;
            Set(view, "_catalog", catalog); Set(view, "_canvas", canvas); Set(view, "_safeArea", safe); Set(view, "_panel", panel.rectTransform);
            Set(view, "_fade", fade); Set(view, "_portrait", portrait); Set(view, "_speaker", speaker); Set(view, "_body", body); Set(view, "_indicator", indicator); Set(view, "_error", error);
            AuthorInvestigationButtons(view, panel.rectTransform);
            view.ApplyLayout(); root.SetActive(false); root.transform.localScale = Vector3.one;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath); Object.DestroyImmediate(authoringCanvas);
        }

        public static StoryDialogueView AuthorScene(RealmAdventureHost host)
        {
            var previous = new SerializedObject(host).FindProperty("_activity").objectReferenceValue as AdventureActivityView;
            var world = host.GetComponent<WorldMapScreen>();
            var old = previous != null ? new SerializedObject(previous).FindProperty("_dialogue").objectReferenceValue as StoryDialogueView :
                world != null ? new SerializedObject(world).FindProperty("_storyDialogue").objectReferenceValue as StoryDialogueView : null;
            if (previous != null) Object.DestroyImmediate(previous.gameObject);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), host.transform);
            var parentCanvas = host.GetComponent<Canvas>(); var dialogueCanvas = instance.GetComponent<Canvas>();
            dialogueCanvas.renderMode = parentCanvas.renderMode; dialogueCanvas.worldCamera = parentCanvas.worldCamera;
            dialogueCanvas.planeDistance = parentCanvas.planeDistance;
            Stretch((RectTransform)instance.transform);
            instance.transform.localScale = Vector3.one;
            var dialogue = instance.GetComponent<StoryDialogueView>();
            var container = CreateRect("Story Activity", host.transform); var activity = container.gameObject.AddComponent<AdventureActivityView>();
            Set(activity, "_dialogue", dialogue); Set(host, "_activity", activity);
            if (world != null) Set(world, "_storyDialogue", dialogue);
            return dialogue;
        }

        public static void AuthorTutorial(FirstWorldTutorialView tutorial)
        {
            foreach (Transform child in tutorial.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
            var layout = tutorial.GetComponent<GildedLayout>(); if (layout != null) Object.DestroyImmediate(layout);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), tutorial.transform);
            Stretch((RectTransform)instance.transform);
            instance.transform.localScale = Vector3.one;
            Set(tutorial, "_dialogue", instance.GetComponent<StoryDialogueView>());
        }

        private static void UpgradeTutorial()
        {
            string path = Ui + "FirstJourneyExperience.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try { AuthorTutorial(root.GetComponentInChildren<FirstWorldTutorialView>(true)); PrefabUtility.SaveAsPrefabAsset(root, path); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static Text Text(string name, Transform parent, string value, int size, bool heading)
        {
            var rect = CreateRect(name, parent); var text = rect.gameObject.AddComponent<Text>();
            text.font = heading ? GildedArtBuilder.Heading : CommerceUiTheme.Load().Body;
            text.fontSize = size; text.text = value; text.color = GildedArtBuilder.Ink; text.supportRichText = false;
            return text;
        }
        private static void Region(RectTransform rect, float x0, float y0, float x1, float y1)
        { rect.anchorMin = new Vector2(x0, y0); rect.anchorMax = new Vector2(x1, y1); rect.offsetMin = rect.offsetMax = Vector2.zero; }
        private static void Set(Object owner, string name, Object value)
        { var serialized = new SerializedObject(owner); serialized.FindProperty(name).objectReferenceValue = value; serialized.ApplyModifiedPropertiesWithoutUndo(); }
    }
}
