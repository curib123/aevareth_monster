using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Applies the dedicated battle artwork to the existing saved controls.</summary>
    public static class BattleHudArtworkAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
        private const string ArtPath = "Assets/_Aevareth_Monster_Realm/Art/UI/Battle/";

        [MenuItem("Tools/Aevareth/Project/Author Battle Retreat Confirmation")]
        public static void AuthorRetreatConfirmation()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var canvas = screen.GetComponent<Canvas>();
                var content = canvas.transform.Find("Portrait Content");
                var theme = CommerceUiTheme.Load();
                if (canvas == null || content == null || theme == null || content.Find("Player Health Panel") == null)
                    throw new InvalidOperationException("Battle canvas, health panel, or theme is missing.");
                if (canvas.transform.Find("Battle Retreat Confirmation") != null)
                    throw new InvalidOperationException("Retreat confirmation already exists; edit the saved controls in the Inspector.");
                var overlay = CommerceUi.Rect("Battle Retreat Confirmation", canvas.transform).gameObject.AddComponent<Image>();
                overlay.color = new Color(.01f, .025f, .035f, .72f);
                overlay.raycastTarget = true;
                var card = CommerceUi.Surface("Retreat Confirmation Card", overlay.transform, theme, .08f, .5f, .92f, .5f);
                card.rectTransform.sizeDelta = new Vector2(0f, 340f);
                CommerceUi.Text("Retreat Question", card.transform, "Are you sure you want to retreat?", theme, .08f, .48f, .92f, .9f, 42, true);
                var yes = CommerceUi.Button("Battle Retreat Yes", card.transform, "Yes", theme, .08f, .10f, .47f, .40f, null);
                var no = CommerceUi.Button("Battle Retreat No", card.transform, "No", theme, .53f, .10f, .92f, .40f, null);
                overlay.transform.SetAsLastSibling();
                overlay.gameObject.SetActive(false);
                var data = new SerializedObject(screen);
                data.FindProperty("_retreatConfirmation").objectReferenceValue = overlay.gameObject;
                data.FindProperty("_retreatYes").objectReferenceValue = yes;
                data.FindProperty("_retreatNo").objectReferenceValue = no;
                data.ApplyModifiedPropertiesWithoutUndo();
                var layout = new SerializedObject(screen.GetComponent<BattleStageLayout>());
                layout.FindProperty("_playerHealthY").floatValue = 505f;
                layout.FindProperty("_playerHealthCenterOffset").floatValue = -80f;
                layout.FindProperty("_playerHealthWidth").floatValue = 560f;
                layout.FindProperty("_itemOffset").floatValue = -450f;
                layout.FindProperty("_retreatOffset").floatValue = 310f;
                layout.FindProperty("_switchOffset").floatValue = 450f;
                layout.ApplyModifiedPropertiesWithoutUndo();
                screen.GetComponent<BattleStageLayout>().RefreshItemDrawerLayout();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Project/Author Battle Result Modal")]
        public static void AuthorResultModal()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                ConfigureResultModal(screen);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        internal static void ConfigureResultModal(BattleScreen screen)
        {
            var data = new SerializedObject(screen);
            var root = data.FindProperty("_resultPanel").objectReferenceValue as GameObject;
            var back = data.FindProperty("_returnButton").objectReferenceValue as Button;
            var description = data.FindProperty("_resultDescription").objectReferenceValue as Text;
            var theme = CommerceUiTheme.Load();
            var victory = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath + "battle_result_victory.png");
            var defeat = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath + "battle_result_defeat.png");
            string iconRoot = "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Icons/";
            var plus = AssetDatabase.LoadAssetAtPath<Sprite>(iconRoot + "Stats/stat_plus.png");
            var icons = new[] { "Stats/stat_attack.png", "Stats/stat_defense.png", "Stats/stat_hp.png", "States/state_target.png" }
                .Select(path => AssetDatabase.LoadAssetAtPath<Sprite>(iconRoot + path)).ToArray();
            if (root == null || back == null || description == null || theme == null || theme.Paper == null ||
                theme.Border == null || theme.Primary == null || theme.Circle == null || victory == null || defeat == null ||
                plus == null || icons.Any(icon => icon == null))
                throw new InvalidOperationException("The result controls or existing artwork are incomplete.");
            if (root.transform.Find("Battle Result Card") != null)
                throw new InvalidOperationException("The battle result card already exists; edit the authored card in the Inspector.");
            var overlay = root.GetComponent<Image>();
            if (overlay == null) overlay = root.AddComponent<Image>();
            overlay.sprite = null; overlay.color = new Color(.01f, .025f, .035f, .62f); overlay.raycastTarget = true;
            var progressionBackdrop = CommerceUi.Surface("Battle Progression Backdrop", root.transform, theme);
            AdventureUiBuilder.Place(progressionBackdrop.rectTransform, 540f, 960f, 950f, 1650f);
            progressionBackdrop.rectTransform.localScale = Vector3.one * (1016f / 1080f);
            progressionBackdrop.transform.SetAsFirstSibling();
            progressionBackdrop.gameObject.SetActive(false);
            var card = CommerceUi.Surface("Battle Result Card", root.transform, theme);
            AdventureUiBuilder.Place(card.rectTransform, 540f, 960f, 950f, 1650f);
            card.rectTransform.localScale = Vector3.one * (1016f / 1080f);
            card.raycastTarget = true;
            var title = CommerceUi.Art("Result Title Artwork", card.transform, victory, .07f, .87f, .93f, .98f);
            var fallback = CommerceUi.Text("Result Fallback Title", card.transform, "A SAFE RETREAT", theme, .07f, .87f, .93f, .98f, 64, true);
            fallback.gameObject.SetActive(false);
            var viewport = CommerceUi.Rect("Result Portrait Viewport", card.transform, .07f, .60f, .93f, .86f);
            var sceneArt = CommerceUi.Art("Result Portrait Background", viewport, GildedArtBuilder.Sprite("TerraceCard"), 0f, 0f, 1f, 1f);
            sceneArt.preserveAspect = false; sceneArt.color = new Color(1f, 1f, 1f, .12f);
            var monster = CommerceUi.Art("Result Monster Art", viewport, null, 0f, 0f, 1f, 1f);
            monster.preserveAspect = true;
            var name = CommerceUi.Text("Result Monster Name", card.transform, string.Empty, theme, .07f, .55f, .93f, .61f, 48, true);
            var statPanel = CommerceUi.Surface("Result Stat Panel", card.transform, theme, .05f, .15f, .95f, .54f);
            statPanel.raycastTarget = false;
            var pointsHeading = CommerceUi.Text("Result Points Heading", statPanel.transform, "AVAILABLE POINTS", theme, .06f, .81f, .73f, .99f, 40, true);
            pointsHeading.alignment = TextAnchor.MiddleLeft;
            var points = CommerceUi.Text("Result Available Points", statPanel.transform, "0", theme, .75f, .81f, .94f, .99f, 42, true);
            string[] names = { "Offence", "Defence", "HP", "Critical" };
            var values = new Text[4]; var buttons = new Button[4];
            for (int i = 0; i < names.Length; i++)
            {
                float top = .81f - .20f * i, bottom = top - .20f;
                var row = CommerceUi.Rect("Result Stat " + names[i], statPanel.transform, .025f, bottom, .975f, top);
                var disc = CommerceUi.Art("Result Stat Disc", row, theme.Circle, .02f, .08f, .17f, .92f);
                disc.color = CommerceUi.Ink;
                CommerceUi.Art("Result Stat Icon", disc.transform, icons[i], .18f, .18f, .82f, .82f);
                var label = CommerceUi.Text("Result Stat Label", row, names[i].ToUpperInvariant(), theme, .19f, 0f, .59f, 1f, 40, true);
                label.alignment = TextAnchor.MiddleLeft;
                values[i] = CommerceUi.Text("Result Stat Value " + names[i], row, "0", theme, .61f, 0f, .76f, 1f, 42, true);
                var hit = CommerceUi.Rect("Result Add " + names[i], row, .80f, .03f, .98f, .97f).gameObject.AddComponent<Image>();
                hit.color = Color.clear; hit.raycastTarget = true;
                buttons[i] = hit.gameObject.AddComponent<Button>();
                var icon = CommerceUi.Art("Result Plus Icon", hit.transform, plus, .05f, .05f, .95f, .95f);
                buttons[i].targetGraphic = icon; buttons[i].transition = Selectable.Transition.ColorTint;
                var colors = buttons[i].colors; colors.disabledColor = new Color(.6f, .6f, .6f, .35f);
                colors.highlightedColor = colors.selectedColor = new Color(.85f, .76f, .5f); buttons[i].colors = colors;
            }
            description.transform.SetParent(card.transform, false);
            CommerceUi.Region(description.rectTransform, .07f, .525f, .93f, .555f);
            GildedArtBuilder.Format(description, 25, false); description.gameObject.SetActive(false);
            back.transform.SetParent(card.transform, false);
            CommerceUi.Region((RectTransform)back.transform, .05f, .025f, .95f, .135f);
            GildedArtBuilder.Primary(back, "CONTINUE");
            var backLabel = back.GetComponentInChildren<Text>(true);
            if (backLabel != null) GildedArtBuilder.Format(backLabel, 50, true, new Color(.96f, .89f, .68f));
            card.gameObject.SetActive(false);
            data.FindProperty("_resultCard").objectReferenceValue = card.gameObject;
            data.FindProperty("_resultProgressionBackdrop").objectReferenceValue = progressionBackdrop.gameObject;
            data.FindProperty("_resultTitleArtwork").objectReferenceValue = title;
            data.FindProperty("_victoryTitleSprite").objectReferenceValue = victory;
            data.FindProperty("_defeatTitleSprite").objectReferenceValue = defeat;
            data.FindProperty("_resultFallbackTitle").objectReferenceValue = fallback;
            data.FindProperty("_resultArtViewport").objectReferenceValue = viewport;
            data.FindProperty("_resultMonsterArt").objectReferenceValue = monster;
            data.FindProperty("_resultArtTheme").objectReferenceValue = theme;
            data.FindProperty("_resultMonsterName").objectReferenceValue = name;
            data.FindProperty("_resultPoints").objectReferenceValue = points;
            var valueData = data.FindProperty("_resultStatValues"); var buttonData = data.FindProperty("_resultStatButtons");
            valueData.arraySize = values.Length; buttonData.arraySize = buttons.Length;
            for (int i = 0; i < values.Length; i++)
            { valueData.GetArrayElementAtIndex(i).objectReferenceValue = values[i]; buttonData.GetArrayElementAtIndex(i).objectReferenceValue = buttons[i]; }
            data.ApplyModifiedPropertiesWithoutUndo();
            ConfigureResultExperience(screen);
            ConfigureCaptureResult(screen);
        }

        [MenuItem("Tools/Aevareth/Project/Author Wild Capture Result")]
        public static void AuthorCaptureResult()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                ConfigureCaptureResult(screen);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Project/Clear Wild Capture Heading")]
        public static void ClearCaptureHeading()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data = new SerializedObject(screen);
                var card = data.FindProperty("_captureResultCard").objectReferenceValue as GameObject;
                var title = card != null ? card.transform.Find("Capture Result Title")?.GetComponent<Text>() : null;
                var background = data.FindProperty("_captureResultBackground").objectReferenceValue as Image;
                if (title == null || background == null || background.transform.parent != card.transform)
                    throw new InvalidOperationException("The authored capture heading or background is missing.");
                title.text = string.Empty;
                var top = background.rectTransform.anchorMax;
                top.y = .955f;
                background.rectTransform.anchorMax = top;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void ConfigureCaptureResult(BattleScreen screen)
        {
            var data = new SerializedObject(screen);
            var root = data.FindProperty("_resultPanel").objectReferenceValue as GameObject;
            var theme = data.FindProperty("_resultArtTheme").objectReferenceValue as CommerceUiTheme;
            string bars = "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Bars/";
            var trackSprite = AssetDatabase.LoadAssetAtPath<Sprite>(bars + "progress_track.png");
            var fillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(bars + "progress_fill.png");
            if (root == null || theme == null || theme.Paper == null || theme.Border == null ||
                theme.Elements == null || theme.Elements.Length < 10 || theme.Elements.Take(10).Any(sprite => sprite == null) ||
                trackSprite == null || fillSprite == null)
                throw new InvalidOperationException("The result panel or existing capture artwork is incomplete.");
            if (root.transform.Find("Battle Capture Result Card") != null)
                throw new InvalidOperationException("The capture result card already exists; edit the authored card in the Inspector.");

            var card = CommerceUi.Surface("Battle Capture Result Card", root.transform, theme);
            AdventureUiBuilder.Place(card.rectTransform, 540f, 960f, 930f, 1450f);
            card.rectTransform.localScale = Vector3.one * (1016f / 1080f);
            card.raycastTarget = true;
            var title = CommerceUi.Text("Capture Result Title", card.transform, string.Empty, theme, .05f, .88f, .95f, .985f, 68, true);
            title.color = new Color(.56f, .36f, .12f);
            var background = CommerceUi.Art("Capture Result Background", card.transform, theme.Background(0), .035f, .46f, .965f, .955f);
            background.preserveAspect = false;
            var monster = CommerceUi.Art("Capture Result Monster Art", background.transform, null, 0f, 0f, 1f, 1f);
            var name = CommerceUi.Text("Capture Result Monster Name", card.transform, string.Empty, theme, .05f, .405f, .95f, .46f, 62, true);
            CommerceUi.Text("Capture Result Message", card.transform, "Joined your collection.", theme, .05f, .355f, .95f, .41f, 42);
            var prism = CommerceUi.Art("Capture Result Prism", card.transform, null, .20f, .195f, .36f, .345f);
            var prismName = CommerceUi.Text("Capture Result Prism Name", card.transform, string.Empty, theme, .37f, .205f, .88f, .34f, 40, true);
            prismName.alignment = TextAnchor.MiddleLeft;
            CommerceUi.Text("Capture Return Message", card.transform, "Returning to exploration...", theme, .06f, .10f, .94f, .16f, 37);
            var track = CommerceUi.Art("Capture Return Track", card.transform, trackSprite, .17f, .055f, .83f, .085f);
            track.preserveAspect = false;
            var fill = CommerceUi.Art("Capture Return Fill", track.transform, fillSprite, 0f, 0f, 1f, 1f);
            fill.preserveAspect = false; fill.color = new Color(.27f, .74f, .72f);
            card.gameObject.SetActive(false);
            data.FindProperty("_captureResultCard").objectReferenceValue = card.gameObject;
            data.FindProperty("_captureResultBackground").objectReferenceValue = background;
            data.FindProperty("_captureResultArtViewport").objectReferenceValue = background.rectTransform;
            data.FindProperty("_captureResultMonster").objectReferenceValue = monster;
            data.FindProperty("_captureResultPrism").objectReferenceValue = prism;
            data.FindProperty("_captureResultMonsterName").objectReferenceValue = name;
            data.FindProperty("_captureResultPrismName").objectReferenceValue = prismName;
            data.FindProperty("_captureReturnFill").objectReferenceValue = fill.rectTransform;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Aevareth/Project/Author Battle Result Experience")]
        public static void AuthorResultExperience()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                ConfigureResultExperience(screen);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void ConfigureResultExperience(BattleScreen screen)
        {
            var data = new SerializedObject(screen);
            var card = (data.FindProperty("_resultCard").objectReferenceValue as GameObject)?.transform;
            var viewport = data.FindProperty("_resultArtViewport").objectReferenceValue as RectTransform;
            var name = data.FindProperty("_resultMonsterName").objectReferenceValue as Text;
            var description = data.FindProperty("_resultDescription").objectReferenceValue as Text;
            var progression = data.FindProperty("_progressionController").objectReferenceValue as ProgressionSequenceController;
            var theme = CommerceUiTheme.Load();
            string bars = "Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Bars/";
            var trackSprite = AssetDatabase.LoadAssetAtPath<Sprite>(bars + "progress_track.png");
            var fillSprite = AssetDatabase.LoadAssetAtPath<Sprite>(bars + "progress_fill.png");
            var stats = card != null ? card.Find("Result Stat Panel") as RectTransform : null;
            if (card == null || viewport == null || name == null || description == null || progression == null ||
                theme == null || trackSprite == null || fillSprite == null || stats == null)
                throw new InvalidOperationException("The existing result card or experience artwork is incomplete.");
            if (card.Find("Result Experience") != null || viewport.Find("Result Evolution Art") != null)
                throw new InvalidOperationException("Result experience already exists; edit its authored controls in the Inspector.");

            CommerceUi.Region(viewport, .07f, .64f, .93f, .86f);
            CommerceUi.Region(name.rectTransform, .07f, .59f, .93f, .64f);
            CommerceUi.Region(stats, .05f, .15f, .95f, .52f);
            CommerceUi.Region(description.rectTransform, .07f, .515f, .93f, .54f);
            var evolutionArt = CommerceUi.Art("Result Evolution Art", viewport, null, 0f, 0f, 1f, 1f);
            evolutionArt.preserveAspect = true; evolutionArt.enabled = false; evolutionArt.raycastTarget = false;
            var cue = CommerceUi.Text("Result Progression Cue", viewport, string.Empty, theme, .02f, .78f, .98f, .98f, 42, true);
            cue.color = new Color(.97f, .83f, .43f); cue.raycastTarget = false;
            var experience = CommerceUi.Rect("Result Experience", card, .10f, .535f, .90f, .59f);
            var current = CommerceUi.Text("Result Current Level", experience, "1", theme, 0f, 0f, .14f, 1f, 38, true);
            var next = CommerceUi.Text("Result Next Level", experience, "2", theme, .86f, 0f, 1f, 1f, 38, true);
            var track = CommerceUi.Art("Result Experience Track", experience, trackSprite, .15f, .23f, .85f, .77f);
            track.preserveAspect = false; track.raycastTarget = false;
            var fill = CommerceUi.Art("Result Experience Fill", track.transform, fillSprite, .025f, .15f, .975f, .85f);
            fill.preserveAspect = false; fill.raycastTarget = false;
            fill.color = new Color(.27f, .74f, .72f);
            // The fill's normalized anchor is the progress value; its parent supplies the inset.
            CommerceUi.Region(fill.rectTransform, 0f, 0f, 1f, 1f);
            var group = progression.GetComponent<CanvasGroup>();
            if (group == null) group = progression.gameObject.AddComponent<CanvasGroup>();
            var progressionData = new SerializedObject(progression);
            progressionData.FindProperty("_evolutionTransitionSeconds").floatValue = 4f;
            progressionData.ApplyModifiedPropertiesWithoutUndo();
            data.FindProperty("_resultEvolutionArt").objectReferenceValue = evolutionArt;
            data.FindProperty("_resultProgressionCue").objectReferenceValue = cue;
            data.FindProperty("_resultCurrentLevel").objectReferenceValue = current;
            data.FindProperty("_resultNextLevel").objectReferenceValue = next;
            data.FindProperty("_resultExperienceFill").objectReferenceValue = fill.rectTransform;
            data.FindProperty("_resultProgressionGroup").objectReferenceValue = group;
            data.ApplyModifiedPropertiesWithoutUndo();
            ConfigureResultCelebration(screen);
            ConfigureResultElementalHeader(screen);
        }

        [MenuItem("Tools/Aevareth/Project/Author Battle Result Elemental Header")]
        public static void AuthorResultElementalHeader()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                ConfigureResultElementalHeader(screen);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void ConfigureResultElementalHeader(BattleScreen screen)
        {
            var data = new SerializedObject(screen);
            var card = (data.FindProperty("_resultCard").objectReferenceValue as GameObject)?.transform;
            var viewport = data.FindProperty("_resultArtViewport").objectReferenceValue as RectTransform;
            var title = data.FindProperty("_resultTitleArtwork").objectReferenceValue as Image;
            var fallback = data.FindProperty("_resultFallbackTitle").objectReferenceValue as Text;
            var theme = data.FindProperty("_resultArtTheme").objectReferenceValue as CommerceUiTheme;
            var shadeSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Aevareth_Monster_Realm/Art/UI/Generated/Backgrounds/readability_gradient.png");
            var oldBackground = viewport != null ? viewport.Find("Result Portrait Background") : null;
            if (card == null || viewport == null || title == null || fallback == null || theme == null ||
                theme.Elements == null || theme.Elements.Length < 10 || theme.Elements.Take(10).Any(sprite => sprite == null) ||
                shadeSprite == null || oldBackground == null)
                throw new InvalidOperationException("The authored result card, element backgrounds or readability artwork are incomplete.");
            if (card.Find("Result Element Background") != null)
                throw new InvalidOperationException("The result elemental header already exists; edit its authored controls in the Inspector.");
            var background = CommerceUi.Art("Result Element Background", card, theme.Background(0), .015f, .64f, .985f, .985f);
            background.preserveAspect = false;
            background.transform.SetSiblingIndex(title.transform.GetSiblingIndex());
            var shade = CommerceUi.Art("Result Header Readability", background.transform, shadeSprite, 0f, 0f, 1f, 1f);
            shade.preserveAspect = false; shade.color = new Color(1f, 1f, 1f, .7f);
            shade.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 180f);
            oldBackground.gameObject.SetActive(false);
            CommerceUi.Region(title.rectTransform, .18f, .895f, .82f, .97f);
            CommerceUi.Region(fallback.rectTransform, .18f, .895f, .82f, .97f);
            fallback.color = new Color(.96f, .89f, .68f);
            data.FindProperty("_resultElementBackground").objectReferenceValue = background;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Aevareth/Project/Tune Battle Result Header Text")]
        public static void TuneResultHeaderText()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data = new SerializedObject(screen);
                var fallback = data.FindProperty("_resultFallbackTitle").objectReferenceValue as Text;
                if (fallback == null || data.FindProperty("_resultElementBackground").objectReferenceValue == null)
                    throw new InvalidOperationException("The authored result header or fallback title is missing.");
                fallback.color = new Color(.96f, .89f, .68f);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Project/Tune Battle Result Experience Artwork")]
        public static void TuneResultExperienceArtwork()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data = new SerializedObject(screen);
                var rect = data.FindProperty("_resultExperienceFill").objectReferenceValue as RectTransform;
                var image = rect != null ? rect.GetComponent<Image>() : null;
                if (image == null) throw new InvalidOperationException("The authored result experience fill is missing.");
                image.color = new Color(.27f, .74f, .72f);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Project/Author Battle Result Celebration")]
        public static void AuthorResultCelebration()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                ConfigureResultCelebration(screen);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void ConfigureResultCelebration(BattleScreen screen)
        {
            var data = new SerializedObject(screen);
            var viewport = data.FindProperty("_resultArtViewport").objectReferenceValue as RectTransform;
            if (viewport == null || viewport.Find("Result Progression Effect") != null)
                throw new InvalidOperationException("The result portrait viewport is missing or already has its celebration.");
            var effect = CommerceUi.Rect("Result Progression Effect", viewport, 0f, 0f, 1f, 1f).gameObject.AddComponent<ProgressionCelebrationGraphic>();
            effect.raycastTarget = false;
            effect.gameObject.SetActive(false);
            var cue = viewport.Find("Result Progression Cue");
            if (cue != null) cue.SetAsLastSibling();
            data.FindProperty("_resultCelebration").objectReferenceValue = effect;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/Aevareth/Project/Author Battle Result Transition")]
        public static void AuthorResultTransition()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data = new SerializedObject(screen);
                var panel = data.FindProperty("_resultPanel").objectReferenceValue as GameObject;
                if (panel == null) throw new InvalidOperationException("The authored result panel is missing.");
                ConfigureResultTransition(panel, data);
                data.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        internal static void ConfigureResultTransition(GameObject panel, SerializedObject data)
        {
            var group = panel.GetComponent<CanvasGroup>();
            if (group == null) group = panel.AddComponent<CanvasGroup>();
            data.FindProperty("_resultCanvasGroup").objectReferenceValue = group;
            var canvas = panel.GetComponent<Canvas>();
            if (canvas == null) canvas = panel.AddComponent<Canvas>();
            if (panel.GetComponent<GraphicRaycaster>() == null) panel.AddComponent<GraphicRaycaster>();
            var sorting = new SerializedObject(canvas);
            sorting.FindProperty("m_OverrideSorting").boolValue = true;
            sorting.FindProperty("m_SortingOrder").intValue = 100;
            sorting.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(canvas);
        }

        [MenuItem("Tools/Aevareth/Project/Verify Shared Battle Health Panels")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var prefab = AssetDatabase.LoadAssetAtPath<MonsterHealthPanel>("Assets/_Aevareth_Monster_Realm/Prefabs/UI/Shared/MonsterHealthPanel.prefab");
            if (prefab == null) throw new InvalidOperationException("The shared monster health panel prefab is missing.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data = new SerializedObject(screen);
                var panels = new[] { "_enemyHealthPanel", "_playerHealthPanel" }
                    .Select(name => data.FindProperty(name).objectReferenceValue as MonsterHealthPanel).ToArray();
                if (panels.Any(panel => panel == null || PrefabUtility.GetCorrespondingObjectFromSource(panel) != prefab))
                    throw new InvalidOperationException("Both battle health panels must use the shared monster health prefab.");
                Debug.Log("Both battle health panels use the shared monster health prefab.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
