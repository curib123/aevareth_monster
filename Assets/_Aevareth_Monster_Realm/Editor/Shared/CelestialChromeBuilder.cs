using System.Linq;
using Aevareth.UI;
using Aevareth.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Explicit presentation-only chrome authoring, shared by Home and the Codex library.</summary>
    public static class CelestialChromeBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        internal static readonly Color Ink = new Color(.018f, .039f, .085f);
        internal static readonly Color Face = new Color(.035f, .073f, .13f);
        internal static readonly Color Gold = new Color(.94f, .79f, .49f);
        internal static readonly Color Paper = new Color(.88f, .93f, 1f);
        private static AevarethUiTheme Theme => AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(Root + "/Resources/Aevareth/UI/AevarethUiTheme.asset");

        [MenuItem("Tools/Aevareth/Project/Match Codex and Atlas Headers to Home")]
        public static void AuthorHomeStyleHeaders()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new System.InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(System.Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            foreach (string path in new[] { Root + "/Scenes/Home/Home.unity", Root + "/Scenes/World Map/World Map.unity" })
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var roots = scene.GetRootGameObjects();
                    var headers = roots.SelectMany(root => root.GetComponentsInChildren<CelestialHeader>(true)).ToArray();
                    var codex = roots.SelectMany(root => root.GetComponentsInChildren<MonsterCodexView>(true)).Single();
                    var close = new SerializedObject(codex).FindProperty("_close").objectReferenceValue as Button;
                    if (headers.Length != 2 || close == null)
                        throw new System.InvalidOperationException("The saved screen and Codex headers are required: " + path);
                    foreach (var header in headers)
                    {
                        var fields = new SerializedObject(header);
                        var bag = fields.FindProperty("_bagButton").objectReferenceValue as Button;
                        if (bag == null || fields.FindProperty("_shopButton").objectReferenceValue == null ||
                            fields.FindProperty("_settingsButton").objectReferenceValue == null)
                            throw new System.InvalidOperationException("The saved header actions are incomplete: " + header.name);
                        if (bag.transform.parent == header.transform) bag.gameObject.SetActive(false);
                        header.RefreshAvatar();
                    }
                    close.gameObject.SetActive(false);
                    var atlas = roots.SelectMany(root => root.GetComponentsInChildren<WorldSelectionView>(true)).SingleOrDefault();
                    if (atlas != null) atlas.ApplyLayout();
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new System.InvalidOperationException("Could not save " + path);
                }
                finally { EditorSceneManager.CloseScene(scene, true); }
            }
        }

        [MenuItem("Tools/Aevareth/Project/Author Fantasy Navigation Artwork")]
        public static void AuthorFantasyNavigationArtwork()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new System.InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(System.Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            var icons = new[] { "nav_art_home", "nav_art_adventure", "nav_art_codex", "nav_art_settings", "nav_art_sleep" }
                .Select(CommerceShellBuilder.ImportHeaderIcon).ToArray();
            if (icons.Any(icon => icon == null)) throw new System.InvalidOperationException("The fantasy navigation artwork is incomplete.");
            AuthorCommerceNavigation(icons);
            AuthorCourseNavigation(icons);
            foreach (string path in new[] { Root + "/Scenes/Home/Home.unity", Root + "/Scenes/World Map/World Map.unity" })
                AuthorSceneNavigation(path, icons);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Aevareth/Project/Enlarge Navigation Icons")]
        public static void EnlargeNavigationIcons()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new System.InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(System.Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            EnlargeCommerceIcons();
            foreach (string path in new[] { Root + "/Scenes/Home/Home.unity", Root + "/Scenes/World Map/World Map.unity" })
                EnlargeSceneIcons(path);
            AssetDatabase.SaveAssets();
        }

        private static void EnlargeCommerceIcons()
        {
            var root = PrefabUtility.LoadPrefabContents(CommerceShellBuilder.PrefabPath);
            try
            {
                var frame = root.transform.Find("Commerce Portrait");
                var dock = frame?.Find("Shared Three Destination Dock");
                var header = frame?.Find("Shared Commerce Header");
                if (dock == null || header == null) throw new System.InvalidOperationException("The shared commerce chrome is missing.");
                foreach (string name in new[] { "Home", "Adventure", "Codex" })
                {
                    var button = dock.Find("Commerce Dock " + name);
                    var icon = button?.Find("Destination Icon")?.GetComponent<Image>();
                    var caption = button?.Find("Destination")?.GetComponent<Text>();
                    if (icon == null || caption == null || icon.sprite == null || !icon.preserveAspect)
                        throw new System.InvalidOperationException("The commerce destination is incomplete: " + name);
                    CommerceUi.Region(icon.rectTransform, .22f, .26f, .78f, .96f);
                    CommerceUi.Region(caption.rectTransform, .02f, .01f, .98f, .25f);
                }
                foreach (string path in new[] { "Commerce Bag/Bag Icon", "Commerce Shop/Shop Icon", "Commerce Gear/Settings Icon" })
                {
                    var icon = header.Find(path)?.GetComponent<Image>();
                    if (icon == null || icon.sprite == null || !icon.preserveAspect)
                        throw new System.InvalidOperationException("The commerce header icon is missing: " + path);
                    CommerceUi.Region(icon.rectTransform, .15f, .15f, .85f, .85f);
                }
                var switches = root.GetComponentsInChildren<Image>(true).Where(image => image.name == "Commerce Switch Icon").ToArray();
                if (switches.Length != 2 || switches.Any(image => image.sprite == null || !image.preserveAspect))
                    throw new System.InvalidOperationException("The Inventory and Shop switch icons are incomplete.");
                foreach (var icon in switches) CommerceUi.Region(icon.rectTransform, .04f, .13f, .32f, .87f);
                if (PrefabUtility.SaveAsPrefabAsset(root, CommerceShellBuilder.PrefabPath) == null)
                    throw new System.InvalidOperationException("Could not save the commerce icon sizing.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void EnlargeSceneIcons(string path)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var docks = roots.SelectMany(root => root.GetComponentsInChildren<CelestialNavigation>(true)).ToArray();
                if (docks.Length == 0) throw new System.InvalidOperationException("The saved navigation is missing: " + path);
                foreach (var dock in docks)
                {
                    var fields = new SerializedObject(dock);
                    var icons = fields.FindProperty("_icons");
                    var labels = fields.FindProperty("_labels");
                    if (icons.arraySize != 3 || labels.arraySize != 3)
                        throw new System.InvalidOperationException("Unexpected destination count: " + dock.name);
                    for (int i = 0; i < 3; i++)
                    {
                        var icon = icons.GetArrayElementAtIndex(i).objectReferenceValue as Image;
                        var label = labels.GetArrayElementAtIndex(i).objectReferenceValue as Graphic;
                        if (icon == null || icon.sprite == null || !icon.preserveAspect ||
                            !(icon.transform.parent is RectTransform medallion) || label == null || label.enabled)
                            throw new System.InvalidOperationException("The icon-only destination is incomplete: " + dock.name);
                        CommerceUi.Region(medallion, .14f, .10f, .86f, .90f);
                    }
                }
                foreach (var header in roots.SelectMany(root => root.GetComponentsInChildren<CelestialHeader>(true)))
                {
                    var fields = new SerializedObject(header);
                    foreach (string name in new[] { "_bagButton", "_shopButton", "_journalButton", "_settingsButton" })
                    {
                        var button = fields.FindProperty(name).objectReferenceValue as Button;
                        if (button == null) continue;
                        var icon = button.GetComponentsInChildren<Image>(true).SingleOrDefault(image => image.name.Contains("Action Icon"));
                        if (icon == null || icon.sprite == null || !icon.preserveAspect)
                            throw new System.InvalidOperationException("The header icon is missing: " + name + " in " + path);
                        CommerceUi.Region(icon.rectTransform, .10f, .10f, .90f, .90f);
                    }
                }
                var hub = roots.SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).SingleOrDefault();
                if (hub != null)
                {
                    var fields = new SerializedObject(hub);
                    var button = fields.FindProperty("_sleepButton").objectReferenceValue as Button;
                    var label = fields.FindProperty("_sleepAction").objectReferenceValue as Text;
                    var icon = button?.transform.Find("Sleep Icon")?.GetComponent<Image>();
                    if (button == null || label == null || icon == null || icon.sprite == null || !icon.preserveAspect)
                        throw new System.InvalidOperationException("The Home sleep icon is incomplete.");
                    var rect = (RectTransform)button.transform;
                    HomeSleepControlAuthoring.ApplyControlGeometry(button, label, icon);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new System.InvalidOperationException("Could not save " + path);
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void AuthorCommerceNavigation(Sprite[] icons)
        {
            var root = PrefabUtility.LoadPrefabContents(CommerceShellBuilder.PrefabPath);
            try
            {
                var frame = root.transform.Find("Commerce Portrait");
                var dock = frame?.Find("Shared Three Destination Dock");
                var header = frame?.Find("Shared Commerce Header");
                if (dock == null || header == null) throw new System.InvalidOperationException("The shared commerce chrome is missing.");
                string[] names = { "Home", "Adventure", "Codex" };
                for (int i = 0; i < names.Length; i++)
                {
                    var button = dock.Find("Commerce Dock " + names[i]);
                    var circle = button?.Find("Destination Medallion");
                    var image = button?.Find("Destination Icon")?.GetComponent<Image>();
                    if (circle == null || image == null) throw new System.InvalidOperationException("Missing commerce navigation: " + names[i]);
                    HideCircle(circle);
                    image.sprite = icons[i]; image.color = Color.white; image.preserveAspect = true; image.raycastTarget = false;
                    CommerceUi.Region(image.rectTransform, .22f, .26f, .78f, .96f);
                    var caption = button.Find("Destination")?.GetComponent<Text>();
                    if (caption == null) throw new System.InvalidOperationException("The destination label is missing: " + names[i]);
                    CommerceUi.Region(caption.rectTransform, .02f, .01f, .98f, .25f);
                }
                var settings = header.Find("Commerce Gear/Settings Icon")?.GetComponent<Image>();
                if (settings == null) throw new System.InvalidOperationException("Commerce settings artwork is missing.");
                settings.sprite = icons[3]; settings.color = Color.white; settings.preserveAspect = true;
                if (PrefabUtility.SaveAsPrefabAsset(root, CommerceShellBuilder.PrefabPath) == null)
                    throw new System.InvalidOperationException("Could not save the commerce navigation.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void AuthorCourseNavigation(Sprite[] icons)
        {
            const string path = Root + "/Prefabs/VerdantCourse.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var view = root.GetComponent<PlatformerAdventureView>();
                if (view == null) throw new System.InvalidOperationException("The authored course presentation is missing.");
                var fields = new SerializedObject(view);
                string[] names = { "_homeButton", "_worldsButton", "_codexButton" };
                for (int i = 0; i < names.Length; i++)
                {
                    var button = fields.FindProperty(names[i]).objectReferenceValue as Button;
                    var image = button != null ? button.transform.Find("Icon")?.GetComponent<Image>() : null;
                    var hit = button != null ? button.GetComponent<Image>() : null;
                    if (button == null || hit == null || image == null)
                        throw new System.InvalidOperationException("The course navigation binding is missing: " + names[i]);
                    hit.sprite = null; hit.color = Color.clear;
                    SetFantasyIcon(image, icons[i]);
                    SetIconFeedback(button, image);
                }
                if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new System.InvalidOperationException("Could not save the course navigation.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void AuthorSceneNavigation(string path, Sprite[] icons)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                foreach (var dock in roots.SelectMany(root => root.GetComponentsInChildren<CelestialNavigation>(true)))
                {
                    var fields = new SerializedObject(dock);
                    var images = fields.FindProperty("_icons");
                    if (images.arraySize != 3) throw new System.InvalidOperationException("Unexpected navigation bindings: " + dock.name);
                    for (int i = 0; i < images.arraySize; i++)
                    {
                        var image = images.GetArrayElementAtIndex(i).objectReferenceValue as Image;
                        if (image == null || image.transform.parent == null) throw new System.InvalidOperationException("A navigation icon is unbound.");
                        HideCircle(image.transform.parent); SetFantasyIcon(image, icons[i]);
                    }
                }
                foreach (var header in roots.SelectMany(root => root.GetComponentsInChildren<CelestialHeader>(true)))
                {
                    var button = new SerializedObject(header).FindProperty("_settingsButton").objectReferenceValue as Button;
                    var image = button != null ? button.GetComponentsInChildren<Image>(true).SingleOrDefault(item => item.name.Contains("Action Icon")) : null;
                    if (image == null) throw new System.InvalidOperationException("A settings icon is missing: " + header.name);
                    image.sprite = icons[3]; image.color = Color.white; image.preserveAspect = true;
                }
                var hub = roots.SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).SingleOrDefault();
                if (hub != null) AuthorSleepIcon(hub, icons[4]);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new System.InvalidOperationException("Could not save " + path);
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void HideCircle(Transform circle)
        {
            var background = circle.GetComponent<Image>();
            if (background == null) throw new System.InvalidOperationException("The navigation artwork socket is missing its background.");
            background.enabled = false;
            foreach (var outline in circle.GetComponents<Outline>()) outline.enabled = false;
        }

        private static void SetFantasyIcon(Image image, Sprite sprite)
        {
            image.sprite = sprite; image.color = Color.white; image.preserveAspect = true; image.raycastTarget = false;
            CommerceUi.Region(image.rectTransform, .03f, .03f, .97f, .97f);
        }

        private static void SetIconFeedback(Button button, Image icon)
        {
            button.targetGraphic = icon;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = new Color(1f, .88f, .64f);
            colors.pressedColor = new Color(.78f, .70f, .57f);
            colors.disabledColor = new Color(.55f, .55f, .55f, .65f);
            button.colors = colors;
        }

        private static void AuthorSleepIcon(HomeHubScreen hub, Sprite sprite)
        {
            var fields = new SerializedObject(hub);
            var button = fields.FindProperty("_sleepButton").objectReferenceValue as Button;
            var label = fields.FindProperty("_sleepAction").objectReferenceValue as Text;
            var oldGlyph = button != null ? button.transform.Find("Sleep Glyph")?.GetComponent<Text>() : null;
            var hit = button != null ? button.GetComponent<Image>() : null;
            if (button == null || label == null || oldGlyph == null || hit == null)
                throw new System.InvalidOperationException("The Home sleep control is incomplete.");
            var icon = button.transform.Find("Sleep Icon")?.GetComponent<Image>();
            if (icon == null) icon = CommerceUi.Art("Sleep Icon", button.transform, sprite, .08f, .25f, .92f, .98f);
            icon.sprite = sprite; icon.enabled = true; icon.preserveAspect = true; icon.raycastTarget = true;
            oldGlyph.enabled = false;
            HomeSleepControlAuthoring.ApplyControlGeometry(button, label, icon);
            label.color = CommerceUi.Ink;
            SetIconFeedback(button, icon);
        }

        [MenuItem("Tools/Aevareth/Project/Author Journal Header Buttons")]
        public static void AuthorJournalHeaders()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            foreach (string path in new[] { Root + "/Scenes/Home/Home.unity", Root + "/Scenes/World Map/World Map.unity" })
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    var canvas = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Canvas>(true))
                        .Single(item => item.GetComponent<RealmAdventureHost>() != null);
                    AuthorSceneJournal(canvas);
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new System.InvalidOperationException("Could not save " + path);
                }
                finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
            }
        }

        internal static void AuthorSceneJournal(Canvas canvas)
        {
            var host = canvas.GetComponent<RealmAdventureHost>();
            if (host == null) return;
            var home = canvas.GetComponent<HomeHubScreen>();
            Component owner = home != null ? (Component)home : canvas.GetComponentInChildren<WorldSelectionView>(true);
            if (owner == null) throw new System.InvalidOperationException("The Home or Atlas owner is missing.");
            var ownerFields = new SerializedObject(owner);
            var headerRef = ownerFields.FindProperty(home != null ? "_header" : "_gildedHeader").objectReferenceValue as Transform;
            var header = headerRef != null ? headerRef.GetComponent<CelestialHeader>() : null;
            if (header == null) throw new System.InvalidOperationException("The active scene header is missing.");
            var journal = AuthorJournalHeader(header, host);
            if (home == null) Set(ownerFields, "_realmJournalButton", journal);
            else
            {
                var controls = ownerFields.FindProperty("_chrome");
                var retained = Enumerable.Range(0, controls.arraySize).Select(i => controls.GetArrayElementAtIndex(i).objectReferenceValue)
                    .Where(button => button != null).Concat(new Object[] { journal }).Distinct().ToArray();
                SanctuaryUi.Array(ownerFields, "_chrome", retained);
            }
            ownerFields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Button AuthorJournalHeader(CelestialHeader header, RealmAdventureHost host)
        {
            var fields = new SerializedObject(header);
            var bag = fields.FindProperty("_bagButton").objectReferenceValue as Button ??
                header.GetComponentsInChildren<Button>(true).SingleOrDefault(button => button.name.EndsWith("Celestial Inventory Bag"));
            if (bag == null || Theme == null || Theme.FindSprite("nav_journal") == null)
                throw new System.InvalidOperationException("The header bag or journal artwork is missing.");
            var journal = fields.FindProperty("_journalButton").objectReferenceValue as Button;
            if (journal == null)
            {
                journal = Object.Instantiate(bag, header.transform);
                journal.name = "Celestial Journal Button";
                journal.onClick = new Button.ButtonClickedEvent();
            }
            var icon = journal.GetComponentsInChildren<Image>(true).Single(image => image.name.Contains("Action Icon"));
            icon.sprite = Theme.FindSprite("nav_journal");
            icon.color = GildedArtBuilder.Ink;
            Set(fields, "_journalButton", journal);
            fields.ApplyModifiedPropertiesWithoutUndo();
            var hostFields = new SerializedObject(host);
            var buttons = hostFields.FindProperty("_journalButtons");
            var retained = Enumerable.Range(0, buttons.arraySize).Select(i => buttons.GetArrayElementAtIndex(i).objectReferenceValue)
                .Where(button => button != null).Concat(new Object[] { journal }).Distinct().ToArray();
            SanctuaryUi.Array(hostFields, "_journalButtons", retained);
            hostFields.ApplyModifiedPropertiesWithoutUndo();
            header.RefreshAvatar();
            return journal;
        }

        internal static void UpgradeHome(Canvas canvas)
        {
            var home = canvas.GetComponent<HomeScreen>(); var hub = canvas.GetComponent<HomeHubScreen>();
            var hs = new SerializedObject(home); var fields = new SerializedObject(hub);
            var safe = (RectTransform)fields.FindProperty("_safeRoot").objectReferenceValue;
            var oldHeader = (RectTransform)fields.FindProperty("_header").objectReferenceValue;
            var edit = (Button)hs.FindProperty("_editPartyButton").objectReferenceValue;
            var source = (Image)hs.FindProperty("_characterPortrait").objectReferenceValue;
            var oldSettingsSlot = (RectTransform)fields.FindProperty("_settingsSlot").objectReferenceValue;
            Button settings = oldSettingsSlot.GetComponentInChildren<Button>(true);
            var header = BuildHeader(safe, home, null, source, edit, settings, false, out var settingsSlot, out var bag);
            header.name = "Hub Header";
            if (oldHeader != null) Object.DestroyImmediate(oldHeader.gameObject);
            Set(fields, "_header", header.transform); Set(fields, "_settingsSlot", settingsSlot); Set(fields, "_coins", null);
            var dock = (RectTransform)fields.FindProperty("_dock").objectReferenceValue;
            Button[] destinations = {
                (Button)fields.FindProperty("_homeButton").objectReferenceValue,
                (Button)fields.FindProperty("_adventureButton").objectReferenceValue,
                (Button)hs.FindProperty("_companionsButton").objectReferenceValue,
                (Button)hs.FindProperty("_codexButton").objectReferenceValue };
            BuildNavigation(dock, home, null, destinations, false, 0);
            var controls = fields.FindProperty("_chrome");
            var retained = Enumerable.Range(0, controls.arraySize).Select(i => controls.GetArrayElementAtIndex(i).objectReferenceValue)
                .Where(c => c != null).Concat(new Object[] { bag }).Distinct().ToArray();
            SanctuaryUi.Array(fields, "_chrome", retained);
            fields.ApplyModifiedPropertiesWithoutUndo();
            // Use flat native surfaces in the same indigo palette as the shared panels.
            foreach (string name in new[] { "Companion Nameplate", "Hub Journal" })
            {
                var surface = canvas.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == name);
                if (surface == null) continue;
                surface.sprite = null; surface.type = Image.Type.Simple; surface.color = Face;
                foreach (Transform child in surface.transform)
                    if (child.name == "Surface") Object.DestroyImmediate(child.gameObject);
                var border = surface.GetComponent<Outline>() ?? surface.gameObject.AddComponent<Outline>();
                border.effectColor = new Color(.38f, .48f, .63f, .60f); border.effectDistance = Vector2.one * 1.5f;
            }
            var background = ((RectTransform)fields.FindProperty("_background").objectReferenceValue).GetComponent<Image>();
            background.color = new Color(.30f, .36f, .53f);
            var shade = canvas.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "Hub Lower Shade");
            if (shade != null) { shade.sprite = null; shade.color = new Color(.012f, .03f, .075f, .48f); }
            hub.ApplyLayout();
        }

        internal static void AddCodexChrome(Canvas canvas, MonsterCodexView view)
        {
            var home = canvas.GetComponent<HomeScreen>(); var hs = new SerializedObject(home);
            var source = (Image)hs.FindProperty("_characterPortrait").objectReferenceValue;
            BuildHeader(view.LibraryRoot, home, view, source, null, null, true, out _, out _);
            var dock = CreateRect("Celestial Codex Navigation", view.LibraryRoot);
            AnchorBottom(dock, 180);
            BuildNavigation(dock, home, view, null, true, 3);
        }

        internal static CelestialHeader BuildHeader(Transform parent, HomeScreen home, MonsterCodexView codex, Image source,
            Button avatarButton, Button settingsButton, bool ownActions, out RectTransform settingsSlot, out Button bag)
        {
            var root = CreateRect("Celestial Header", parent); AnchorTop(root, 160);
            var header = root.gameObject.AddComponent<CelestialHeader>();
            Image tone = CreateImage("Celestial Header Surface", root, null); Stretch(tone.rectTransform); tone.color = Ink; tone.raycastTarget = false;
            Image line = CreateImage("Celestial Header Rule", root, null); Region(line.rectTransform, 0, 0, 1, .008f); line.color = new Color(.42f, .52f, .67f, .55f); line.raycastTarget = false;
            if (avatarButton == null) avatarButton = CreateImage("Celestial Adventurer", root, AdventureUiBuilder.Circle).gameObject.AddComponent<Button>();
            else
            {
                avatarButton.transform.SetParent(root, false);
                // Preserve the original serialized identity bindings while displaying a head crop.
                var legacy = CreateRect("Retained Identity Bindings", avatarButton.transform);
                if (source != null) source.transform.SetParent(legacy, false);
                var homeFields = new SerializedObject(home);
                var playerName = homeFields.FindProperty("_characterName").objectReferenceValue as Text;
                if (playerName != null) playerName.transform.SetParent(legacy, false);
                foreach (Transform child in avatarButton.transform.Cast<Transform>().Where(t => t != legacy).ToArray()) Object.DestroyImmediate(child.gameObject);
                legacy.gameObject.SetActive(false);
            }
            Region((RectTransform)avatarButton.transform, .025f, .15f, .145f, .90f);
            var avatarFace = avatarButton.GetComponent<Image>(); avatarFace.sprite = AdventureUiBuilder.Circle; avatarFace.color = Gold; avatarFace.preserveAspect = true; avatarFace.raycastTarget = true;
            avatarButton.targetGraphic = avatarFace; avatarButton.transition = Selectable.Transition.ColorTint;
            var mask = CreateImage("Celestial Avatar Mask", avatarButton.transform, AdventureUiBuilder.Circle);
            Region(mask.rectTransform, .045f, .045f, .955f, .955f); mask.color = Color.white; mask.preserveAspect = true; mask.raycastTarget = false;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var portraitRoot = CreateRect("Celestial Avatar Head", mask.transform); Stretch(portraitRoot);
            var portrait = portraitRoot.gameObject.AddComponent<RawImage>(); portrait.raycastTarget = false;
            Text coin = Resource(root, "Coin", "item_currency", .18f, .44f);
            Text crystal = Resource(root, "Crystal", null, .47f, .73f);
            bag = IconButton("Celestial Inventory Bag", root, "nav_bag"); Region((RectTransform)bag.transform, .755f, .22f, .855f, .83f);
            settingsSlot = CreateRect("Settings Launch Slot", root); Region(settingsSlot, .875f, .22f, .975f, .83f);
            if (settingsButton == null) settingsButton = IconButton("PresentationSettingsButton", settingsSlot, "nav_settings");
            else { settingsButton.transform.SetParent(settingsSlot, false); StyleIconButton(settingsButton, "nav_settings"); }
            Stretch((RectTransform)settingsButton.transform);
            var fields = new SerializedObject(header);
            Set(fields, "_avatarSource", source); Set(fields, "_avatar", portrait); Set(fields, "_avatarButton", avatarButton);
            Set(fields, "_fallbackAvatar", AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/UI/Selection/Enhanced/wanderer.png"));
            Set(fields, "_coinBalance", coin); Set(fields, "_crystalBalance", crystal); Set(fields, "_settingsButton", settingsButton);
            Set(fields, "_home", home); Set(fields, "_codex", codex); fields.FindProperty("_ownsSettingsAction").boolValue = ownActions;
            fields.ApplyModifiedPropertiesWithoutUndo(); header.RefreshAvatar(); header.RefreshBalances();
            if (codex != null)
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true)) child.name = "Codex " + child.name;
            return header;
        }

        private static Text Resource(Transform parent, string name, string icon, float left, float right)
        {
            var panel = CreateImage("Celestial " + name + " Component", parent, null); panel.color = Face; panel.raycastTarget = false;
            Region(panel.rectTransform, left, .25f, right, .81f);
            var outline = panel.gameObject.AddComponent<Outline>(); outline.effectColor = new Color(.35f, .46f, .62f, .75f); outline.effectDistance = Vector2.one;
            Graphic glyph;
            if (name == "Crystal")
            {
                var crystal = CreateRect("Celestial Crystal Icon", panel.transform).gameObject.AddComponent<CelestialPanelGraphic>();
                crystal.Shape = CelestialPanelShape.Crystal; glyph = crystal;
            }
            else
            {
                var image = CreateImage("Celestial " + name + " Icon", panel.transform, Theme.FindSprite(icon)); image.preserveAspect = true; glyph = image;
            }
            Region(glyph.rectTransform, .05f, .12f, .37f, .88f); glyph.raycastTarget = false;
            var label = Label("Celestial " + name + " Balance", panel.transform, "0", 36);
            Region(label.rectTransform, .42f, .05f, .94f, .95f); label.alignment = TextAnchor.MiddleLeft; return label;
        }

        private static CelestialNavigation BuildNavigation(RectTransform dock, HomeScreen home, MonsterCodexView codex, Button[] buttons, bool ownActions, int active)
        {
            Image face = dock.GetComponent<Image>() ?? dock.gameObject.AddComponent<Image>(); face.sprite = null; face.color = Ink; face.raycastTarget = true;
            var navigation = dock.GetComponent<CelestialNavigation>() ?? dock.gameObject.AddComponent<CelestialNavigation>();
            string[] names = { "HomeButton", "AdventureDockButton", "CompanionsButton", "MonsterCodexButton" };
            string[] captions = { "Home", "Adventure", "Companions", "Codex" }, icons = { "nav_home", "nav_map", "nav_team", "nav_codex" };
            if (buttons == null) buttons = names.Select(n => CreateImage(codex != null ? "Codex " + n : n, dock, null).gameObject.AddComponent<Button>()).ToArray();
            var markers = new Image[4]; var labels = new Graphic[4]; var glyphs = new Graphic[4];
            for (int i = 0; i < 4; i++)
            {
                Button button = buttons[i]; button.transform.SetParent(dock, false);
                foreach (Transform child in button.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
                Region((RectTransform)button.transform, i / 4f, .03f, (i + 1f) / 4f, .97f);
                var background = button.GetComponent<Image>(); background.sprite = null; background.color = Color.clear; background.raycastTarget = true;
                markers[i] = CreateImage("Active Destination", button.transform, null); Region(markers[i].rectTransform, .06f, .02f, .94f, .98f);
                markers[i].color = Gold; markers[i].raycastTarget = false;
                glyphs[i] = CreateImage("Celestial Destination Icon", button.transform, Theme.FindSprite(icons[i]));
                var image = (Image)glyphs[i]; image.preserveAspect = true; image.raycastTarget = false; Region(image.rectTransform, .34f, .43f, .66f, .86f);
                labels[i] = Label("Celestial Destination Label", button.transform, captions[i], 27); Region(labels[i].rectTransform, .01f, .07f, .99f, .39f);
                Image focus = CreateImage("Celestial Destination Focus", button.transform, null); Stretch(focus.rectTransform); focus.color = Color.white; focus.raycastTarget = true;
                button.targetGraphic = focus; button.transition = Selectable.Transition.ColorTint;
                var colors = ColorBlock.defaultColorBlock; colors.normalColor = Color.clear; colors.highlightedColor = new Color(.8f, .9f, 1f, .12f);
                colors.selectedColor = new Color(.8f, .9f, 1f, .23f); colors.pressedColor = new Color(1f, 1f, 1f, .33f); colors.disabledColor = Color.clear; button.colors = colors;
                button.spriteState = default;
            }
            var fields = new SerializedObject(navigation); SanctuaryUi.Array(fields, "_buttons", buttons); SanctuaryUi.Array(fields, "_markers", markers);
            SanctuaryUi.Array(fields, "_labels", labels); SanctuaryUi.Array(fields, "_icons", glyphs); Set(fields, "_home", home); Set(fields, "_codex", codex);
            Set(fields, "_collection", home.CollectionView); fields.FindProperty("_ownsActions").boolValue = ownActions;
            fields.FindProperty("_activeDestination").intValue = active; fields.ApplyModifiedPropertiesWithoutUndo(); navigation.SetActiveDestination(active); return navigation;
        }

        private static Button IconButton(string name, Transform parent, string icon)
        { Button button = CreateImage(name, parent, null).gameObject.AddComponent<Button>(); StyleIconButton(button, icon); return button; }
        private static void StyleIconButton(Button button, string icon)
        {
            foreach (Transform child in button.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
            var face = button.GetComponent<Image>(); face.sprite = null; face.color = Face; face.raycastTarget = true; button.targetGraphic = face;
            button.transition = Selectable.Transition.ColorTint; button.spriteState = default;
            Image glyph = CreateImage("Celestial Action Icon", button.transform, Theme.FindSprite(icon)); Region(glyph.rectTransform, .15f, .15f, .85f, .85f);
            glyph.color = Gold; glyph.preserveAspect = true; glyph.raycastTarget = false;
        }
        private static Text Label(string name, Transform parent, string text, int size)
        {
            var label = CreateText(name, parent, text, size, FontStyle.Normal); label.color = Paper; label.raycastTarget = false;
            label.resizeTextForBestFit = true; label.resizeTextMinSize = Mathf.Max(17, size - 5); label.resizeTextMaxSize = size; label.alignment = TextAnchor.MiddleCenter; return label;
        }
        private static void AnchorTop(RectTransform rect, float height)
        { rect.anchorMin = new Vector2(0, 1); rect.anchorMax = Vector2.one; rect.pivot = new Vector2(.5f, 1); rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(0, height); }
        private static void AnchorBottom(RectTransform rect, float height)
        { rect.anchorMin = Vector2.zero; rect.anchorMax = new Vector2(1, 0); rect.pivot = new Vector2(.5f, 0); rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(0, height); }
        private static void Region(RectTransform rect, float l, float b, float r, float t) => SanctuaryUi.Region(rect, l, b, r, t);
        private static void Set(SerializedObject fields, string name, Object value) => fields.FindProperty(name).objectReferenceValue = value;
    }
}
