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

        [MenuItem("Tools/Aevareth/Project/Author Battle Result Titles")]
        public static void AuthorResultTitles()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var data = new SerializedObject(screen);
                var title = data.FindProperty("_resultTitle").objectReferenceValue as Text;
                if (title == null) throw new InvalidOperationException("The authored result title is missing.");
                ConfigureResultTitle(title, data);
                data.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the battle scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        internal static void ConfigureResultTitle(Text title, SerializedObject data)
        {
            var sprites = new[] { "battle_result_victory", "battle_result_defeat" }.Select(name =>
            {
                string path = ArtPath + name + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("Missing result title sprite: " + path);
                if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single ||
                    !importer.alphaIsTransparency || importer.mipmapEnabled)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.SaveAndReimport();
                }
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null) throw new InvalidOperationException("Could not import result title sprite: " + path);
                return sprite;
            }).ToArray();
            var existing = title.transform.Find("Result Title Artwork");
            if (existing != null && existing.GetComponent<Image>() == null)
                throw new InvalidOperationException("The existing result title artwork has no Image component.");
            var image = existing != null ? existing.GetComponent<Image>() :
                new GameObject("Result Title Artwork", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).GetComponent<Image>();
            if (existing == null) { image.gameObject.layer = title.gameObject.layer; image.transform.SetParent(title.transform, false); }
            image.rectTransform.anchorMin = Vector2.zero; image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.offsetMin = image.rectTransform.offsetMax = Vector2.zero;
            image.sprite = sprites[0]; image.preserveAspect = true; image.raycastTarget = false; image.enabled = false;
            data.FindProperty("_resultTitleArtwork").objectReferenceValue = image;
            data.FindProperty("_victoryTitleSprite").objectReferenceValue = sprites[0];
            data.FindProperty("_defeatTitleSprite").objectReferenceValue = sprites[1];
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
