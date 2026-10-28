using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>Authors an edge-to-edge terrain viewport with a small safe-area navigation overlay.</summary>
    internal static class AdventureFieldBuilder
    {
        private const string Root = AdventureUiBuilder.Root;

        [MenuItem("Tools/Aevareth/Author Linear Exploration (Validation Only)")]
        public static void AuthorLinearExploration()
        {
            CommerceShellBuilder.Guard();
            var setup=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene=EditorSceneManager.OpenScene(Root+"/Scenes/World Map/World Map.unity");
                var field=scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<AdventureFieldView>(true)).Single();
                ConfigureLinearField(field);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
            }
            finally {EditorSceneManager.RestoreSceneManagerSetup(setup);}
        }

        internal static void ConfigureLinearField(AdventureFieldView field)
        {
            CommerceShellBuilder.Guard(false);var data=new SerializedObject(field);
            foreach(string key in new[]{"_returnButton","_minimapFrame","_gildedHeader","_navigation","_worldButton","_exploreButton","_companionsButton","_codexButton","_gildedHomeButton","_gildedProfileButton","_gildedBagButton","_gildedSettingsButton"})
                if(data.FindProperty(key).objectReferenceValue is Component component)component.gameObject.SetActive(false);
            var journal=(Button)data.FindProperty("_objectiveButton").objectReferenceValue;var guide=(Button)data.FindProperty("_guideButton").objectReferenceValue;
            var layout=field.GetComponent<GildedLayout>();
            layout.SetReferencePlacement((RectTransform)journal.transform,new Rect(25,25,891,170));
            layout.SetReferencePlacement((RectTransform)guide.transform,new Rect(160,1500,621,132));
            guide.GetComponentInChildren<Text>(true).text="Continue";field.ApplyLayout();
        }

        internal static AdventureFieldView Build(RectTransform parent, WorldMapScreen owner)
        {
            RectTransform root = CreateRect("Adventure Exploration Field", parent);
            Stretch(root);
            var view = root.gameObject.AddComponent<AdventureFieldView>();
            Image viewport = CreateImage("Exploration Field Viewport", root, null);
            Stretch(viewport.rectTransform);
            viewport.color = Color.clear;
            viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            RectTransform content = CreateRect("Exploration Terrain and Locations", viewport.transform);
            content.anchorMin = content.anchorMax = Vector2.zero;
            content.pivot = Vector2.zero;
            content.anchoredPosition = Vector2.zero;
            Sprite[] fields = ElementalWorldContent.WorldIds.Select(FieldArt).ToArray();
            float fieldHeight = 3200f * fields[0].rect.height / fields[0].rect.width;
            content.sizeDelta = new Vector2(3200f, fieldHeight);
            Image environment = CreateImage("Exploration Field Environment", content, fields[0]);
            AdventureUiBuilder.Place(environment.rectTransform, 1600f, fieldHeight * 0.5f, 3200f, fieldHeight);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport.rectTransform;
            scroll.content = content;
            scroll.horizontal = scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            scroll.decelerationRate = 0.12f;
            scroll.scrollSensitivity = 0f;
            var camera = viewport.gameObject.AddComponent<AdventureFieldCamera>();
            camera.Configure(scroll);

            // A single authored template grows to the selected world's complete, permanent node set.
            RectTransform stop = CreateRect("Field Location Template", content);
            AdventureUiBuilder.Place(stop, 900f, 320f, 0f, 0f);
            Image hit = CreateImage("FieldStop_Template", stop, null);
            AdventureUiBuilder.Place(hit.rectTransform, 0f, 0f, 140f, 110f);
            hit.color = Color.clear;
            hit.raycastTarget = true;
            Button stopButton = hit.gameObject.AddComponent<Button>();
            Image shadow = CreateImage("Landing Edge", stop, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(shadow.rectTransform, 0f, -3f, 133f, 54f);
            shadow.color = new Color(0.12f, 0.19f, 0.13f, 0.72f);
            Image ring = CreateImage("Golden Field Landing", stop, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(ring.rectTransform, 0f, 0f, 128f, 50f);
            ring.color = AdventureUiBuilder.Gold;
            Image ivory = CreateImage("Ivory Landing Rim", ring.transform, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(ivory.rectTransform, 64f, 25f, 115f, 42f);
            ivory.color = new Color(1f, 0.98f, 0.87f);
            Image fill = CreateImage("Amber Landing", ring.transform, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(fill.rectTransform, 64f, 25f, 99f, 31f);
            fill.color = new Color(0.92f, 0.65f, 0.25f);
            stopButton.targetGraphic = ring;
            Image plate = Panel("Field Location Nameplate", stop, 0f, -49f, 270f, 56f);
            plate.color = Color.white;
            Text label = AdventureUiBuilder.Label("Field Location Title", stop, string.Empty, 0f, -37f, 250f, 31f, 22);
            Image portrait = CreateImage("Field Location Character", stop, null);
            portrait.preserveAspect = true;
            portrait.enabled = false;
            Image badge = CreateImage("Field Stop Symbol Plate", stop, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(badge.rectTransform, -49f, 17f, 37f, 37f);
            badge.color = new Color(0.015f, 0.07f, 0.13f, 0.9f);
            RectTransform symbolRect = CreateRect("Field Stop Symbol", badge.transform);
            AdventureUiBuilder.Place(symbolRect, 18.5f, 18.5f, 23f, 23f);
            var symbol = symbolRect.gameObject.AddComponent<MapElementGraphic>();
            symbol.color = AdventureUiBuilder.Gold;
            symbol.raycastTarget = false;

            ExplorationAvatarView avatar = ExplorationAvatarBuilder.Build(content, "Field Player", new Vector2(1600f, 320f), 128f);
            RectTransform heroRoot = avatar.GetComponent<RectTransform>();
            Sprite backArt = FantasyUiStyle.Sprite("Icons/Navigation/nav_back.png");
            Image backFace = CreateImage("FieldReturnToMapButton", root, backArt);
            AdventureUiBuilder.Place(backFace.rectTransform, 80f, 1840f, 112f, 112f);
            backFace.preserveAspect = true;
            backFace.raycastTarget = true;
            Button back = backFace.gameObject.AddComponent<Button>();
            back.targetGraphic = backFace;
            if (backArt == AdventureUiBuilder.Circle)
                AdventureUiBuilder.Label("Return Arrow", backFace.transform, "<", 56f, 56f, 80f, 80f, 50);

            Image objectiveFrame = CreateImage("FieldJournalButton", root, null);
            AdventureUiBuilder.Place(objectiveFrame.rectTransform, 512f, 1840f, 650f, 104f);
            FantasyUiStyle.Panel(objectiveFrame,9f);
            objectiveFrame.raycastTarget = true;
            Button journal = objectiveFrame.gameObject.AddComponent<Button>();
            journal.targetGraphic = objectiveFrame;
            Image objectiveGlass = CreateImage("Journal Glass", objectiveFrame.transform, null);
            Stretch(objectiveGlass.rectTransform);
            objectiveGlass.rectTransform.offsetMin = new Vector2(2f, 2f);
            objectiveGlass.rectTransform.offsetMax = new Vector2(-2f, -2f);
            objectiveGlass.enabled = false;
            Text questCaption = AdventureUiBuilder.Label("Field Objective Caption", objectiveFrame.transform,
                "CURRENT OBJECTIVE  /  JOURNAL", 325f, 79f, 610f, 26f, 21);
            questCaption.color = AdventureUiBuilder.Gold;
            Text objective = AdventureUiBuilder.Label("Field Objective", objectiveFrame.transform,
                "A fading light", 325f, 38f, 610f, 48f, 30, true);
            Button guide = NavButton(root, "FieldGuideButton", "NEXT STOP", 512f);
            AdventureUiBuilder.Place(guide.transform as RectTransform, 512f, 1742f, 256f, 62f);
            guide.image.color = Color.white;
            Text guideLabel = guide.GetComponentInChildren<Text>();
            AdventureUiBuilder.Place(guideLabel.rectTransform, 128f, 31f, 236f, 52f);
            guideLabel.fontSize = guideLabel.resizeTextMaxSize = 25;
            guideLabel.resizeTextMinSize = 25;
            guideLabel.color = AdventureUiBuilder.Gold;

            Image compass = CreateImage("Field Compass Rim", root, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(compass.rectTransform, 974f, 1815f, 154f, 154f);
            compass.color = new Color(0.88f, 0.86f, 0.66f, 0.92f);
            Image glass = CreateImage("Field Compass Glass", compass.transform, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(glass.rectTransform, 77f, 77f, 142f, 142f);
            Mask terrainMask = glass.gameObject.AddComponent<Mask>();
            terrainMask.showMaskGraphic = false;
            Image minimap = CreateImage("Field Minimap Terrain", glass.transform, fields[0]);
            minimap.rectTransform.anchorMin = minimap.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            minimap.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            minimap.rectTransform.sizeDelta = new Vector2(142f, 252f);
            RectTransform heading = CreateRect("Field Minimap Player Heading", glass.transform);
            heading.anchorMin = heading.anchorMax = new Vector2(0.5f, 0.5f);
            heading.pivot = new Vector2(0.5f, 0.5f);
            Image dot = CreateImage("Player Heading", heading, AdventureUiBuilder.Circle);
            AdventureUiBuilder.Place(dot.rectTransform, 0f, 0f, 18f, 24f);
            dot.color = new Color(1f, 0.83f, 0.31f);

            RectTransform navigation = CreateRect("Field Bottom Navigation", root);
            AdventureUiBuilder.Place(navigation, 540f, 68f, 936f, 100f);
            Button worlds = NavButton(navigation, "FieldWorldsButton", "WORLD", 156f);
            Button exploration = NavButton(navigation, "FieldExplorationButton", "EXPLORE", 468f);
            Button companions = NavButton(navigation, "FieldCompanionsButton", "COMPANIONS", 780f);
            exploration.image.color = Color.white;
            RectTransform feedback = CreateRect("Field Feedback", root);
            AdventureUiBuilder.Place(feedback, 540f, 175f, 940f, 100f);
            Image feedbackPlate = CreateImage("Field Feedback Backplate", feedback, null);
            Stretch(feedbackPlate.rectTransform);
            FantasyUiStyle.Panel(feedbackPlate,10f);
            Text location = AdventureUiBuilder.Label("Field Location Subtitle", feedback, string.Empty, 470f, 70f, 900f, 35f, 25);
            Text status = AdventureUiBuilder.Label("Field Status", feedback, string.Empty, 470f, 29f, 900f, 50f, 21);

            var serialized = new SerializedObject(view);
            Set(serialized, "_owner", owner); Set(serialized, "_scroll", scroll); Set(serialized, "_camera", camera);
            Set(serialized, "_avatar", avatar); Set(serialized, "_content", content); Set(serialized, "_environment", environment);
            Set(serialized, "_locationTitle", location); Set(serialized, "_status", status); Set(serialized, "_returnButton", back);
            Set(serialized, "_worldButton", worlds); Set(serialized, "_exploreButton", exploration); Set(serialized, "_companionsButton", companions);
            Set(serialized, "_objectiveButton", journal); Set(serialized, "_objectiveLabel", objective);
            Set(serialized, "_guideButton", guide); Set(serialized, "_guideLabel", guideLabel);
            Set(serialized, "_minimapTerrain", minimap); Set(serialized, "_minimapHeading", heading); Set(serialized, "_heroRoot", heroRoot);
            Set(serialized, "_minimapFrame", compass.rectTransform); Set(serialized, "_navigation", navigation); Set(serialized, "_feedbackRoot", feedback);
            SetArray(serialized, "_fieldSprites", fields); SetArray(serialized, "_stopRoots", new[] { stop });
            SetArray(serialized, "_stopButtons", new[] { stopButton }); SetArray(serialized, "_stopLabels", new[] { label });
            SetArray(serialized, "_stopRings", new[] { ring }); SetArray(serialized, "_stopPortraits", new[] { portrait });
            SetArray(serialized, "_stopSymbols", new[] { symbol });
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Sprite[] sprites = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "/Data/Adventure/Monsters" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(monster => monster != null).SelectMany(monster => new[] { monster.Front }.Concat(monster.EvolutionFront))
                .Concat(new[]
                {
                    ImportSprite(Root + "/Art/UI/Adventure/Reference/guide-lira.png"),
                    ImportSprite(Root + "/Art/UI/Selection/Enhanced/wanderer.png"),
                    ImportSprite(Root + "/Art/UI/Selection/Enhanced/wayfarer.png")
                }).Where(sprite => sprite != null).Distinct().ToArray();
            view.ConfigureSpriteBounds(sprites, sprites.Select(VisibleRect).ToArray());
            back.gameObject.SetActive(false);
            compass.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
            return view;
        }

        private static Sprite FieldArt(string id)
        {
            string path = ElementalWorldContent.ExplorationArtPath(id);
            if (!File.Exists(path)) throw new FileNotFoundException("The world needs its own exploration terrain.", path);
            return ImportSprite(path);
        }

        private static Button NavButton(RectTransform parent, string name, string label, float x)
        {
            Image face = Panel(name, parent, x, 50f, 292f, 90f);
            face.color = Color.white;
            face.raycastTarget = true;
            Button button = face.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            AdventureUiBuilder.Label("Label", face.transform, label, 146f, 45f, 280f, 70f, 24);
            return button;
        }

        private static Rect VisibleRect(Sprite sprite)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                string path = AssetDatabase.GetAssetPath(sprite);
                if (!texture.LoadImage(File.ReadAllBytes(path), false)) throw new System.InvalidOperationException("Cannot decode field sprite: " + path);
                Color32[] pixels = texture.GetPixels32();
                Vector2 scale = new Vector2(texture.width / (float)sprite.texture.width, texture.height / (float)sprite.texture.height);
                Rect source = new Rect(Vector2.Scale(sprite.rect.position, scale), Vector2.Scale(sprite.rect.size, scale));
                int left = Mathf.Clamp(Mathf.FloorToInt(source.xMin), 0, texture.width), right = Mathf.Clamp(Mathf.CeilToInt(source.xMax), 0, texture.width);
                int bottom = Mathf.Clamp(Mathf.FloorToInt(source.yMin), 0, texture.height), top = Mathf.Clamp(Mathf.CeilToInt(source.yMax), 0, texture.height);
                int minX = right, minY = top, maxX = -1, maxY = -1;
                for (int y = bottom; y < top; y++) for (int x = left; x < right; x++)
                {
                    if (pixels[y * texture.width + x].a < 32) continue;
                    minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y); maxX = Mathf.Max(maxX, x); maxY = Mathf.Max(maxY, y);
                }
                return maxX < minX || maxY < minY ? new Rect(0f, 0f, 1f, 1f) : Rect.MinMaxRect(
                    Mathf.Clamp01((minX - source.xMin) / source.width), Mathf.Clamp01((minY - source.yMin) / source.height),
                    Mathf.Clamp01((maxX + 1 - source.xMin) / source.width), Mathf.Clamp01((maxY + 1 - source.yMin) / source.height));
            }
            finally { Object.DestroyImmediate(texture); }
        }

        private static Image Panel(string name, Transform parent, float x, float y, float width, float height)
        {
            Image image = CreateImage(name, parent, AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"));
            FantasyUiStyle.Panel(image,12f);
            AdventureUiBuilder.Place(image.rectTransform, x, y, width, height);
            return image;
        }

        private static void Set(SerializedObject owner, string name, Object value) => owner.FindProperty(name).objectReferenceValue = value;
        private static void SetArray<T>(SerializedObject owner, string name, T[] values) where T : Object
        {
            SerializedProperty property = owner.FindProperty(name);
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
