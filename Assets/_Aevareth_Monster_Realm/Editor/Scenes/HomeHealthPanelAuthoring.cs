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
    /// <summary>Explicit, additive authoring for the existing Home companion panel.</summary>
    public static class HomeHealthPanelAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";
        private const string ArtPath = "Assets/_Aevareth_Monster_Realm/Art/UI/Home/home-hp-plaque.png";

        [MenuItem("Tools/Aevareth/Project/Author Home Health Panel")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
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
