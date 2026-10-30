using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Focused, explicit Home/Starter authoring. Never runs on import or on player save data.</summary>
    public static class CelestialSceneBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string HomePath = Root + "/Scenes/Home/Home.unity";
        private const string StarterPath = Root + "/Scenes/Starter Selection/Starter Selection.unity";
        private static readonly (int width, int height, string name)[] Sizes = {
            (1080, 1920, "portrait"), (1080, 2400, "tall"), (1536, 2048, "tablet"), (1920, 1080, "wide") };

        public static void BuildAndRender()
        {
            if (PlayerSettings.companyName != "CodexValidation") throw new InvalidOperationException("Author Celestial UI only in the isolated CodexValidation project.");
            string output = Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_DIR");
            if (string.IsNullOrWhiteSpace(output)) throw new InvalidOperationException("Set AEVARETH_PREVIEW_DIR outside Assets.");
            output = Path.GetFullPath(output);
            string assets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if ((output.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar).StartsWith(assets, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Previews must be outside Assets.");
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var open = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (open.isLoaded && open.isDirty && open.rootCount > 0)
                    throw new InvalidOperationException("Save or close modified scenes in the isolated validation project before explicit UI authoring.");
            }
            Directory.CreateDirectory(output);
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene(HomePath, OpenSceneMode.Single);
                Canvas canvas = CanvasInScene(); var home = canvas.GetComponent<HomeScreen>(); var fields = new SerializedObject(home);
                var catalogProperty = fields.FindProperty("_monsterCatalog");
                var catalog = Enumerable.Range(0, catalogProperty.arraySize).Select(i => (MonsterDefinition)catalogProperty.GetArrayElementAtIndex(i).objectReferenceValue).Where(m => m != null).ToArray();
                CelestialPanelBuilder.BuildAssetsAndPrefabs(catalog);
                MonsterRestSceneBuilder.Upgrade(canvas);
                CelestialChromeBuilder.UpgradeHome(canvas);
                var priorCodex = (MonsterCodexView)fields.FindProperty("_codexView").objectReferenceValue;
                if (priorCodex != null) Object.DestroyImmediate(priorCodex.gameObject);
                var codex = MonsterCodexBuilder.Build((RectTransform)canvas.transform, catalog);
                fields.Update(); fields.FindProperty("_codexView").objectReferenceValue = codex; fields.ApplyModifiedPropertiesWithoutUndo();
                CelestialChromeBuilder.AddCodexChrome(canvas, codex);
                FantasyUiStyle.ApplyToScene(scene);
                EditorSceneManager.SaveScene(scene, HomePath); AssetDatabase.SaveAssets();
                RenderHomeAndCodex(canvas, home, codex, catalog, output);

                // OpenScene unloads native assets held only by the prior scene. Retain paths,
                // then reacquire definitions for the new scene's serialized references.
                string[] catalogPaths = catalog.Select(AssetDatabase.GetAssetPath).ToArray();
                scene = EditorSceneManager.OpenScene(StarterPath, OpenSceneMode.Single); canvas = CanvasInScene();
                catalog = catalogPaths.Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>).ToArray();
                UpgradeStarter(canvas, catalog); FantasyUiStyle.ApplyToScene(scene);
                EditorSceneManager.SaveScene(scene, StarterPath); AssetDatabase.SaveAssets();
                foreach (var size in Sizes) RenderPreview(canvas, canvas.worldCamera, size.width, size.height,
                    Path.Combine(output, "celestial-starter-" + size.name + ".png"), canvas.GetComponent<ChoiceSelectionLayout>().ApplyLayout);
                Debug.Log("Celestial Crest: existing Home/Starter upgraded, reusable prefabs authored, responsive Home/Starter/Codex/detail previews rendered.");
            }
            finally { RestoreScenes(previous); }
        }

        private static void UpgradeStarter(Canvas canvas, MonsterDefinition[] catalog)
        {
            var screen = new SerializedObject(canvas.GetComponent<ChoiceSelectionScreen>());
            var layout = new SerializedObject(canvas.GetComponent<ChoiceSelectionLayout>());
            var safe = (RectTransform)layout.FindProperty("_safeArea").objectReferenceValue;
            var ids = screen.FindProperty("_choiceIds"); var oldButtons = screen.FindProperty("_choiceButtons");
            var panels = new MonsterCardPanel[ids.arraySize]; var monsters = new MonsterDefinition[ids.arraySize];
            for (int i = 0; i < ids.arraySize; i++)
            {
                string id = ids.GetArrayElementAtIndex(i).stringValue;
                monsters[i] = catalog.Single(m => m.Id == id);
                var old = (Button)oldButtons.GetArrayElementAtIndex(i).objectReferenceValue;
                string name = old != null ? old.name : "StarterChoice_" + id;
                if (old != null) Object.DestroyImmediate(old.gameObject);
                panels[i] = CelestialPanelBuilder.CreateMonster(safe, name, catalog);
                panels[i].Show(monsters[i], 1, true, i == 0); panels[i].HideHealth();
            }
            var carousel = (RectTransform)layout.FindProperty("_carouselViewport").objectReferenceValue;
            if (carousel != null) Object.DestroyImmediate(carousel.gameObject);
            var hint = (RectTransform)layout.FindProperty("_swipeHint").objectReferenceValue;
            if (hint != null) Object.DestroyImmediate(hint.gameObject);
            foreach (string name in new[] { "_carouselViewport", "_carouselContent", "_swipeHint" }) layout.FindProperty(name).objectReferenceValue = null;
            screen.FindProperty("_companionCarousel").objectReferenceValue = null;
            SanctuaryUi.Array(screen, "_choiceCards", panels); SanctuaryUi.Array(screen, "_choiceMonsters", monsters);
            SanctuaryUi.Array(screen, "_choiceButtons", panels.Select(p => p.Button).ToArray());
            foreach (string name in new[] { "_choiceBorders", "_choiceStateLabels", "_choicePortraits", "_choicePanels", "_choiceOrnaments", "_choiceAccents" }) screen.FindProperty(name).arraySize = 0;
            SanctuaryUi.Array(layout, "_cards", panels.Select(p => p.transform as RectTransform).ToArray());
            foreach (string name in new[] { "_portraits", "_names", "_types", "_states", "_cardRules" }) layout.FindProperty(name).arraySize = 0;
            layout.FindProperty("_celestialCards").boolValue = true;
            screen.ApplyModifiedPropertiesWithoutUndo(); layout.ApplyModifiedPropertiesWithoutUndo();
            ((Text)screen.FindProperty("_detailTitle").objectReferenceValue).text = "Leafkit · Land";
            var backdrop = ((RectTransform)layout.FindProperty("_background").objectReferenceValue).GetComponent<Image>();
            backdrop.sprite = null; backdrop.color = CelestialChromeBuilder.Ink;
            foreach (string name in new[] { "Sanctuary Light and Runes", "Atmosphere", "Readability" })
            { var child = canvas.transform.Find(name); if (child != null) Object.DestroyImmediate(child.gameObject); }
            var detail = ((RectTransform)layout.FindProperty("_detailPanel").objectReferenceValue).GetComponent<Image>();
            detail.name = "Celestial Starter Detail Panel"; detail.sprite = null; detail.color = CelestialChromeBuilder.Face;
            foreach (Transform child in detail.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
            canvas.GetComponent<ChoiceSelectionLayout>().ApplyLayout();
            var confirm = (Button)screen.FindProperty("_confirmButton").objectReferenceValue;
            var back = (Button)screen.FindProperty("_backButton").objectReferenceValue;
            for (int i = 0; i < panels.Length; i++) panels[i].Button.navigation = new Navigation { mode = Navigation.Mode.Explicit,
                selectOnUp = i == 0 ? back : panels[i - 1].Button, selectOnDown = i == panels.Length - 1 ? confirm : panels[i + 1].Button };
            var confirmNav = confirm.navigation; confirmNav.mode = Navigation.Mode.Explicit; confirmNav.selectOnUp = panels.Last().Button; confirmNav.selectOnDown = back; confirm.navigation = confirmNav;
            var backNav = back.navigation; backNav.mode = Navigation.Mode.Explicit; backNav.selectOnDown = panels[0].Button; backNav.selectOnUp = confirm; back.navigation = backNav;
            if (UnityEngine.EventSystems.EventSystem.current != null) UnityEngine.EventSystems.EventSystem.current.firstSelectedGameObject = panels[0].gameObject;
        }

        private static void RenderHomeAndCodex(Canvas canvas, HomeScreen home, MonsterCodexView codex, MonsterDefinition[] catalog, string output)
        {
            // This profile is authored under the preview directory and never reads or overwrites a player's save.
            string profile = Path.Combine(output, "celestial-render-profile.json"); var chosen = catalog.Take(8).ToArray();
            File.WriteAllText(profile, "{\"version\":11,\"activeMonsterId\":\"leafkit\",\"capturedMonsterIds\":[" + string.Join(",", chosen.Select(m => "\"" + m.Id + "\"")) +
                "],\"monsterHealth\":[" + string.Join(",", chosen.Select((m, i) => "{\"monsterId\":\"" + m.Id + "\",\"hp\":" + (i == 0 ? 0 : i == 1 ? 12 : 999999) + "}")) + "]}");
            var session = new WorldSession(profile); session.TryUpdateRecovery("leafkit", catalog);
            var hs = new SerializedObject(home); var active = catalog.First(m => m.Id == "leafkit");
            ((Image)hs.FindProperty("_starterPortrait").objectReferenceValue).sprite = active.Front;
            ((Text)hs.FindProperty("_starterName").objectReferenceValue).text = active.DisplayName;
            var character = (Image)hs.FindProperty("_characterPortrait").objectReferenceValue;
            character.sprite = (Sprite)hs.FindProperty("_wandererSprite").objectReferenceValue;
            foreach (var header in canvas.GetComponentsInChildren<CelestialHeader>(true)) header.RefreshAvatar();
            var hub = canvas.GetComponent<HomeHubScreen>(); hub.RefreshParty(session, active);
            canvas.GetComponentInChildren<MonsterRestCollection>(true).Bind(session, "leafkit", catalog);
            foreach (var size in Sizes) RenderPreview(canvas, canvas.worldCamera, size.width, size.height, Path.Combine(output, "celestial-home-" + size.name + ".png"), hub.ApplyLayout);
            codex.Open(session, "leafkit", null);
            foreach (var size in Sizes) RenderPreview(canvas, canvas.worldCamera, size.width, size.height, Path.Combine(output, "celestial-codex-" + size.name + ".png"), codex.ApplyLayout);
            codex.SetFilter("leafkit", -1, CodexDiscovery.All);
            codex.GetComponentsInChildren<MonsterCodexCard>(true).First(c => c.gameObject.activeInHierarchy).Button.onClick.Invoke();
            foreach (var size in Sizes) RenderPreview(canvas, canvas.worldCamera, size.width, size.height, Path.Combine(output, "celestial-detail-" + size.name + ".png"), codex.ApplyLayout);
            codex.Close();
            RenderElementBoard(canvas, hub, catalog, output);
        }

        private static void RenderElementBoard(Canvas canvas, HomeHubScreen hub, MonsterDefinition[] catalog, string output)
        {
            var fields = new SerializedObject(hub); var safe = (RectTransform)fields.FindProperty("_safeRoot").objectReferenceValue;
            var board = CreateImage("Celestial Element Component Board", safe, null); Stretch(board.rectTransform); board.color = CelestialChromeBuilder.Ink;
            var title = CreateText("Board Heading", board.transform, "CELESTIAL CREST  /  TEN ELEMENTS", 35, FontStyle.Normal);
            title.font = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Art/UI/Selection/Enhanced/Fonts/Cinzel.ttf"); title.color = CelestialChromeBuilder.Gold;
            var panels = Elements.All.Select(element => catalog.First(m => m.Element == element)).Select((m, i) => {
                var panel = CelestialPanelBuilder.CreateMonster(board.transform, "Element " + m.Element, catalog); panel.Show(m, 1, true, false); panel.HideHealth(); return panel; }).ToArray();
            RenderPreview(canvas, canvas.worldCamera, 1080, 1920, Path.Combine(output, "celestial-element-components.png"), () => {
                hub.ApplyLayout(); float w = safe.rect.width, h = safe.rect.height;
                PortraitResponsiveLayout.Place(title.rectTransform, w * .5f, h - 85, w - 60, 80);
                float cardWidth = (w - 84) * .5f, cardHeight = Mathf.Min(300, (h - 180) / 5 - 20);
                for (int i = 0; i < panels.Length; i++)
                {
                    PortraitResponsiveLayout.Place((RectTransform)panels[i].transform,
                        28 + cardWidth * .5f + (i % 2) * (cardWidth + 28), h - 170 - cardHeight * .5f - (i / 2) * (cardHeight + 20), cardWidth, cardHeight);
                    panels[i].FitPortrait();
                }
            });
            Object.DestroyImmediate(board.gameObject);
        }
        private static Canvas CanvasInScene() => UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>()).Single();
    }
}
