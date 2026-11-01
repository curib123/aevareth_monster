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
        }

        [MenuItem("Tools/Aevareth/Project/Author Battle HUD Artwork")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string[] names = { "battle_action_prism", "battle_action_items", "battle_action_retreat", "battle_monster_hp_panel" };
            var sprites = names.Select(name => AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath + name + ".png")).ToArray();
            if (sprites.Any(sprite => sprite == null)) throw new InvalidOperationException("The dedicated battle HUD sprites are missing.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data = new SerializedObject(screen);
                var buttons = new[] { "_captureButton", "_itemButton", "_retreatButton" }
                    .Select(name => data.FindProperty(name).objectReferenceValue as Button).ToArray();
                var view = screen.GetComponent<GildedBattleView>();
                if (view == null || buttons.Any(button => button == null || button.GetComponent<Image>() == null))
                    throw new InvalidOperationException("The authored battle controls are incomplete.");
                var style = new SerializedObject(view);
                var plates = new[] { "_enemyPlate", "_playerPlate" }
                    .Select(name => style.FindProperty(name).objectReferenceValue as Image).ToArray();
                if (plates.Any(plate => plate == null)) throw new InvalidOperationException("The authored monster plates are missing.");

                for (int i = 0; i < buttons.Length; i++)
                {
                    var face = buttons[i].GetComponent<Image>();
                    face.sprite = sprites[i]; face.overrideSprite = null; face.type = Image.Type.Simple;
                    face.color = Color.white; face.enabled = true; face.raycastTarget = true;
                    buttons[i].targetGraphic = face; buttons[i].transition = Selectable.Transition.ColorTint;
                    buttons[i].spriteState = default;
                    foreach (var image in buttons[i].GetComponentsInChildren<Image>(true))
                        if (image != face) image.enabled = false;
                    foreach (var text in buttons[i].GetComponentsInChildren<Text>(true)) text.enabled = false;
                }
                foreach (var plate in plates)
                {
                    plate.sprite = sprites[3]; plate.type = Image.Type.Sliced; plate.color = Color.white;
                    plate.enabled = true; plate.raycastTarget = false;
                    foreach (var image in plate.GetComponentsInChildren<Image>(true))
                        if (image != plate) image.enabled = false;
                }
                var content = screen.transform.Find("Portrait Content");
                var countFont = style.FindProperty("_headingFont").objectReferenceValue as Font;
                foreach (string prefix in new[] { "Enemy", "Player" })
                    GildedBattleView.AuthorHealthCount(content.Find(prefix + "Hp")?.GetComponent<Text>(), countFont);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
