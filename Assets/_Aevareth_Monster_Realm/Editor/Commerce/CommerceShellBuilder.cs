using System;
using System.IO;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>Explicit, additive authoring of one reusable commerce shell. Never runs on import or Play Mode entry.</summary>
    public static partial class CommerceShellBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        public const string PrefabPath = Root + "/Prefabs/UI/CommerceShell.prefab";

        [MenuItem("Tools/Aevareth/Project/Update Sleep Recovery Help")]
        public static void UpdateSleepRecoveryHelp()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            Guard(allowScopedSession: true);
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var help = root.GetComponentsInChildren<Text>(true).Single(text => text.name == "Actual Journey Help");
                const string previous = "Companions recover automatically.";
                const string updated = "Put a companion to Sleep at Home to recover HP over time. Wake it before battle.";
                if (!help.text.Contains(previous) && !help.text.Contains(updated))
                    throw new InvalidOperationException("The authored help text differs from the expected version.");
                help.text = help.text.Replace(previous, updated);
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null)
                    throw new InvalidOperationException("Could not save the shared commerce help.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [MenuItem("Tools/Aevareth/Project/Replace Commerce Screens and Header Actions")]
        public static void ReplaceCommerceScreensAndHeaders()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            Guard(allowScopedSession: true);
            var inventoryIcon = ImportHeaderIcon("header_inventory");
            var shopIcon = ImportHeaderIcon("header_shop");
            var theme = CommerceUiTheme.Load();
            if (theme == null || inventoryIcon == null || shopIcon == null)
                throw new InvalidOperationException("Commerce theme or header artwork is missing.");
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var view = root.GetComponentsInChildren<InventoryShopView>(true).Single();
                while (view.transform.childCount > 0) Object.DestroyImmediate(view.transform.GetChild(0).gameObject);
                view.Author(theme);
                var data = new SerializedObject(view);
                var title = (Text)data.FindProperty("_title").objectReferenceValue;
                var toggle = (Button)data.FindProperty("_switch").objectReferenceValue;
                var page = (RectTransform)data.FindProperty("_page").objectReferenceValue;
                var product = (Button)data.FindProperty("_productTemplate").objectReferenceValue;
                var detail = (RectTransform)data.FindProperty("_detailTemplate").objectReferenceValue;
                if (title == null || toggle == null || page == null || product == null || detail == null)
                    throw new InvalidOperationException("Could not author the replacement commerce controls.");
                title.alignment = TextAnchor.MiddleLeft;
                AddCommerceTitleBacking(page, title, theme);
                var toggleIcon = CommerceUi.Art("Commerce Switch Icon", toggle.transform, shopIcon, .04f, .13f, .32f, .87f);
                CommerceUi.Region(toggle.GetComponentInChildren<Text>(true).rectTransform, .35f, .08f, .98f, .92f);
                data.FindProperty("_switchIcon").objectReferenceValue = toggleIcon;
                data.FindProperty("_shopIcon").objectReferenceValue = shopIcon;
                data.FindProperty("_inventoryIcon").objectReferenceValue = inventoryIcon;
                data.ApplyModifiedPropertiesWithoutUndo();
                CommerceUi.Region((RectTransform)product.transform.Find("Product Artwork"), .16f, .42f, .84f, .96f);
                CommerceUi.Region((RectTransform)product.transform.Find("Product Name"), .06f, .24f, .94f, .42f);
                CommerceUi.Region((RectTransform)product.transform.Find("Product State"), .06f, .04f, .94f, .23f);
                AddClassificationIcon(product.transform, "Product Monster Element", .05f, .75f, .18f, .94f);
                AddClassificationIcon(product.transform, "Product Monster Type", .20f, .75f, .33f, .94f);
                AddClassificationIcon(detail, "Detail Monster Element", .29f, .79f, .35f, .94f);
                AddClassificationIcon(detail, "Detail Monster Type", .36f, .79f, .42f, .94f);
                var header = root.transform.Find("Commerce Portrait/Shared Commerce Header");
                if (header == null) throw new InvalidOperationException("The shared commerce header is missing.");
                var bag = header.Find("Commerce Bag")?.GetComponent<Button>();
                var gear = header.Find("Commerce Gear")?.GetComponent<Button>();
                var wallet = header.Find("Real Coin Wallet") as RectTransform;
                if (bag == null || gear == null || wallet == null || header.Find("Commerce Shop") != null)
                    throw new InvalidOperationException("The shared commerce header has unexpected controls.");
                CommerceUi.Region(wallet, .22f, .22f, .60f, .80f);
                CommerceUi.Region((RectTransform)bag.transform, .64f, .04f, .75f, .96f);
                var bagArt = bag.GetComponentsInChildren<Image>(true).Single(image => image.name == "Bag Icon");
                bagArt.sprite = inventoryIcon; bagArt.color = Color.white;
                var shop = Object.Instantiate(bag, header); shop.name = "Commerce Shop"; shop.onClick = new Button.ButtonClickedEvent();
                CommerceUi.Region((RectTransform)shop.transform, .76f, .04f, .87f, .96f);
                var shopArt = shop.GetComponentsInChildren<Image>(true).Single(image => image.name == "Bag Icon");
                shopArt.name = "Shop Icon"; shopArt.sprite = shopIcon;
                CommerceUi.Region((RectTransform)gear.transform, .88f, .04f, .99f, .96f);
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null) throw new InvalidOperationException("Could not save the commerce shell.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            foreach (string path in new[] { Root + "/Scenes/Home/Home.unity", Root + "/Scenes/World Map/World Map.unity" })
                ReplaceSceneHeaders(path, inventoryIcon, shopIcon);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Aevareth/Project/Author Wayfarer Shop")]
        public static void AuthorWayfarerShop()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            Guard(allowScopedSession: true);
            const string artPath = Root + "/Art/UI/Generated/Panels/wayfarer_shop_panel.png";
            AssetDatabase.ImportAsset(artPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(artPath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Wayfarer shop artwork is missing.");
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true; importer.maxTextureSize = 2048; importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(artPath);
            var theme = CommerceUiTheme.Load();
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var view = root.GetComponentsInChildren<InventoryShopView>(true).Single();
                var fields = new SerializedObject(view);
                var page = (RectTransform)fields.FindProperty("_page").objectReferenceValue;
                var template = (RectTransform)fields.FindProperty("_detailTemplate").objectReferenceValue;
                if (sprite == null || theme == null || page == null || template == null || fields.FindProperty("_shopModalRoot").objectReferenceValue != null)
                    throw new InvalidOperationException("Unexpected shop authoring state.");
                var backdrop = CommerceUi.Art("Wayfarer Shop Satchel", page, sprite, .015f, .12f, .985f, .91f);
                backdrop.raycastTarget = false; backdrop.preserveAspect = true; backdrop.transform.SetAsFirstSibling(); backdrop.gameObject.SetActive(false);
                var overlay = CommerceUi.Rect("Shop Purchase Overlay", view.transform.parent);
                var dim = overlay.gameObject.AddComponent<Image>(); dim.color = new Color(.025f, .035f, .03f, .74f); dim.raycastTarget = true;
                overlay.SetAsLastSibling();
                var sheet = Object.Instantiate(template, overlay, false); sheet.name = "Shop Purchase Card";
                CommerceUi.Region(sheet, .08f, .16f, .92f, .84f);
                foreach (string name in new[] { "Owned Count", "Choose Item Target", "Battle Item Guidance", "Owned Item Targets" })
                { var child = sheet.Find(name); if (child != null) Object.DestroyImmediate(child.gameObject); }
                void Place(string name, float l, float b, float r, float t) => CommerceUi.Region((RectTransform)sheet.Find(name), l, b, r, t);
                Place("Close Selection", .83f, .88f, .97f, .98f);
                Place("Detail Artwork", .25f, .64f, .75f, .91f);
                Place("Detail Name", .09f, .55f, .91f, .64f);
                Place("Detail Monster Element", .12f, .65f, .22f, .75f);
                Place("Detail Monster Type", .78f, .65f, .88f, .75f);
                Place("Item Effect Scroll", .09f, .43f, .91f, .54f);
                Place("Decrease Quantity", .16f, .31f, .31f, .40f);
                Place("Purchase Quantity", .34f, .31f, .66f, .40f);
                Place("Increase Quantity", .69f, .31f, .84f, .40f);
                Place("Purchase Total", .08f, .235f, .92f, .30f);
                Place("Confirm Purchase", .51f, .055f, .93f, .16f);
                var cancel = CommerceUi.Button("Cancel Purchase", sheet, "Cancel", theme, .07f, .055f, .49f, .16f, null, false, 32);
                var status = CommerceUi.Text("Shop Modal Status", sheet, "", theme, .08f, .17f, .92f, .23f, 25);
                status.color = new Color(.54f, .16f, .10f); status.raycastTarget = false;
                sheet.gameObject.SetActive(false); overlay.gameObject.SetActive(false);
                fields.FindProperty("_shopBackdrop").objectReferenceValue = backdrop.gameObject;
                fields.FindProperty("_shopModalRoot").objectReferenceValue = overlay.gameObject;
                fields.FindProperty("_shopModalSheet").objectReferenceValue = sheet;
                fields.FindProperty("_shopModalStatus").objectReferenceValue = status;
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null) throw new InvalidOperationException("Could not save the shop prefab.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Aevareth/Project/Author Separate Commerce Screens")]
        public static void AuthorSeparateCommerceScreens()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            Guard(allowScopedSession: true);
            Sprite ImportPanel(string name)
            {
                string path = Root + "/Art/UI/Generated/Panels/" + name + ".png";
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("Missing panel " + path);
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true; importer.maxTextureSize = 2048; importer.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            var inventoryArt = ImportPanel("traveler_inventory_panel");
            var shopArt = ImportPanel("merchant_stall_panel");
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var inventory = root.GetComponentsInChildren<InventoryShopView>(true).Single();
                var inv = new SerializedObject(inventory);
                if (inv.FindProperty("_dedicatedShop").objectReferenceValue != null) throw new InvalidOperationException("Separate pages already exist.");
                var frame = inventory.transform.parent;
                var shop = Object.Instantiate(inventory.gameObject, frame, false).GetComponent<InventoryShopView>();
                shop.name = "Shop Screen"; shop.gameObject.SetActive(false);
                var shopFields = new SerializedObject(shop);
                var oldBackdrop = (GameObject)inv.FindProperty("_shopBackdrop").objectReferenceValue;
                var shopBackdrop = (GameObject)shopFields.FindProperty("_shopBackdrop").objectReferenceValue;
                if (oldBackdrop == null || shopBackdrop == null) throw new InvalidOperationException("Existing commerce art socket is missing.");
                inventory.name = "Inventory Screen";
                oldBackdrop.name = "Traveler Inventory Panel"; oldBackdrop.GetComponent<Image>().sprite = inventoryArt;
                shopBackdrop.name = "Merchant Stall Panel"; shopBackdrop.GetComponent<Image>().sprite = shopArt;
                inv.FindProperty("_inventoryBackdrop").objectReferenceValue = oldBackdrop;
                inv.FindProperty("_shopBackdrop").objectReferenceValue = null;
                inv.FindProperty("_dedicatedShop").objectReferenceValue = shop;
                inv.FindProperty("_shopModalRoot").objectReferenceValue = null;
                inv.FindProperty("_shopModalSheet").objectReferenceValue = null;
                inv.FindProperty("_shopModalStatus").objectReferenceValue = null;
                shopFields.FindProperty("_dedicatedShop").objectReferenceValue = null;
                shopFields.FindProperty("_inventoryBackdrop").objectReferenceValue = null;
                shopFields.FindProperty("_inventoryModalRoot").objectReferenceValue = null;
                var overlay = CommerceUi.Rect("Inventory Item Overlay", frame);
                var dim = overlay.gameObject.AddComponent<Image>(); dim.color = new Color(.025f,.035f,.03f,.74f); dim.raycastTarget = true;
                var detail = (RectTransform)inv.FindProperty("_detail").objectReferenceValue;
                detail.SetParent(overlay, false); CommerceUi.Region(detail, .07f,.19f,.93f,.81f);
                overlay.gameObject.SetActive(false);
                inv.FindProperty("_inventoryModalRoot").objectReferenceValue = overlay.gameObject;
                foreach (var fields in new[] { inv, shopFields })
                {
                    var toggle = (Button)fields.FindProperty("_switch").objectReferenceValue;
                    toggle.gameObject.SetActive(false);
                    var title = (Text)fields.FindProperty("_title").objectReferenceValue;
                    CommerceUi.Region(title.rectTransform,.11f,.82f,.82f,.90f);
                    title.alignment = TextAnchor.MiddleCenter;
                    fields.FindProperty("_productHeight").floatValue = 240f;
                    fields.FindProperty("_productGap").floatValue = 14f;
                    fields.ApplyModifiedPropertiesWithoutUndo();
                }
                ((RectTransform)shopFields.FindProperty("_page").objectReferenceValue).name = "Shop Catalog";
                var originalTitleBacking = inventory.transform.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Commerce Title Backing");
                var shopTitleBacking = shop.transform.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Commerce Title Backing");
                if (originalTitleBacking != null) CommerceUi.Region((RectTransform)originalTitleBacking,.08f,.82f,.85f,.90f);
                if (shopTitleBacking != null) CommerceUi.Region((RectTransform)shopTitleBacking,.08f,.82f,.85f,.90f);
                overlay.SetAsLastSibling();
                var shopModal = (GameObject)shopFields.FindProperty("_shopModalRoot").objectReferenceValue;
                if (shopModal != null) shopModal.transform.SetAsLastSibling();
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null) throw new InvalidOperationException("Could not save commerce screens.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Aevareth/Project/Finish Separate Commerce Layout")]
        public static void FinishSeparateCommerceLayout()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes(); Guard(allowScopedSession: true);
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var inventory = root.GetComponentsInChildren<InventoryShopView>(true).Single(view => view.DedicatedShop != null);
                var shop = inventory.DedicatedShop;
                shop.transform.SetSiblingIndex(inventory.transform.GetSiblingIndex() + 1);
                var fields = new SerializedObject(inventory);
                var detail = (RectTransform)fields.FindProperty("_detail").objectReferenceValue;
                CommerceUi.Region(detail, .07f, .235f, .93f, .765f);
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null) throw new InvalidOperationException("Could not save commerce layout.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [MenuItem("Tools/Aevareth/Project/Unify Settings Control Artwork")]
        public static void UnifySettingsControlArtwork()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes(); Guard(allowScopedSession: true);
            var trackSprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/UI/Generated/Bars/progress_track.png");
            var knobSprite = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "/Art/UI/Generated/Buttons/wayfarer_medallion.png");
            if (trackSprite == null || knobSprite == null) throw new InvalidOperationException("The shared Wayfarer controls are missing.");
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var settings = root.GetComponentInChildren<SharedSettingsView>(true);
                if (settings == null) throw new InvalidOperationException("The shared settings view is missing.");
                var fields = new SerializedObject(settings);
                var volumes = fields.FindProperty("_volumes");
                var toggles = fields.FindProperty("_toggles");
                if (volumes.arraySize != 3 || toggles.arraySize != 3) throw new InvalidOperationException("Unexpected settings controls.");
                for (int i = 0; i < volumes.arraySize; i++)
                {
                    var slider = volumes.GetArrayElementAtIndex(i).objectReferenceValue as Slider;
                    var track = slider != null ? slider.transform.Find("Volume Track")?.GetComponent<Image>() : null;
                    var handle = slider != null && slider.handleRect != null ? slider.handleRect.GetComponent<Image>() : null;
                    if (track == null || handle == null || slider.fillRect == null) throw new InvalidOperationException("The saved volume controls are incomplete.");
                    track.sprite = trackSprite; track.type = Image.Type.Sliced; track.color = Color.white; track.preserveAspect = false;
                    track.raycastTarget = false;
                    var fill = slider.fillRect; fill.anchorMin = new Vector2(fill.anchorMin.x, .22f); fill.anchorMax = new Vector2(fill.anchorMax.x, .78f);
                    fill.offsetMin = new Vector2(8f, 0f); fill.offsetMax = new Vector2(-8f, 0f);
                    handle.sprite = knobSprite; handle.color = Color.white; handle.preserveAspect = true;
                }
                for (int i = 0; i < toggles.arraySize; i++)
                {
                    var toggle = toggles.GetArrayElementAtIndex(i).objectReferenceValue as Toggle;
                    var track = toggle != null ? toggle.transform.Find("Preference Track")?.GetComponent<Image>() : null;
                    var thumb = track != null ? track.transform.Find("Preference On")?.GetComponent<Image>() : null;
                    if (track == null || thumb == null) throw new InvalidOperationException("The saved toggle controls are incomplete.");
                    track.sprite = trackSprite; track.type = Image.Type.Sliced; track.preserveAspect = false; track.raycastTarget = false;
                    thumb.sprite = knobSprite; thumb.color = Color.white; thumb.preserveAspect = true; thumb.raycastTarget = false;
                }
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null) throw new InvalidOperationException("Could not save settings control art.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        internal static Sprite ImportHeaderIcon(string name)
        {
            string path = Root + "/Art/UI/Generated/Icons/Navigation/" + name + ".png";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing header icon: " + path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 512;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static void AddClassificationIcon(Transform parent, string name, float left, float bottom, float right, float top)
        {
            var icon = CommerceUi.Art(name, parent, null, left, bottom, right, top);
            icon.enabled = true;
            icon.gameObject.SetActive(false);
        }

        private static void AddCommerceTitleBacking(RectTransform page, Text title, CommerceUiTheme theme)
        {
            if (page.Find("Commerce Title Backing") != null) return;
            var backing = CommerceUi.Surface("Commerce Title Backing", page, theme, .045f, .82f, .55f, .90f);
            backing.raycastTarget = false;
            backing.transform.SetSiblingIndex(title.transform.GetSiblingIndex());
            CommerceUi.Region(title.rectTransform, .065f, .82f, .53f, .90f);
        }

        [MenuItem("Tools/Aevareth/Project/Finish Commerce Classification Sockets")]
        public static void FinishCommerceClassificationSockets()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            Guard(allowScopedSession: true);
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var view = root.GetComponentsInChildren<InventoryShopView>(true).Single();
                var fields = new SerializedObject(view);
                var product = (Button)fields.FindProperty("_productTemplate").objectReferenceValue;
                var detail = (RectTransform)fields.FindProperty("_detailTemplate").objectReferenceValue;
                var page = (RectTransform)fields.FindProperty("_page").objectReferenceValue;
                var title = (Text)fields.FindProperty("_title").objectReferenceValue;
                if (page == null || title == null) throw new InvalidOperationException("The replacement commerce title is missing.");
                AddCommerceTitleBacking(page, title, CommerceUiTheme.Load());
                foreach (var entry in new[] { (product.transform, "Product Monster Element"), (product.transform, "Product Monster Type"),
                    ((Transform)detail, "Detail Monster Element"), ((Transform)detail, "Detail Monster Type") })
                {
                    var image = entry.Item1.Find(entry.Item2)?.GetComponent<Image>();
                    if (image == null) throw new InvalidOperationException("Missing classification socket: " + entry.Item2);
                    image.enabled = true;
                }
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null) throw new InvalidOperationException("Could not save the commerce shell.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void ReplaceSceneHeaders(string path, Sprite inventoryIcon, Sprite shopIcon)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                var host = roots.SelectMany(item => item.GetComponentsInChildren<CommerceHost>(true)).Single();
                var hostFields = new SerializedObject(host);
                var sharedHeader = hostFields.FindProperty("_header").objectReferenceValue as GameObject;
                var sharedShop = sharedHeader != null ? sharedHeader.transform.Find("Commerce Shop")?.GetComponent<Button>() : null;
                if (sharedShop == null) throw new InvalidOperationException("The scene commerce shop binding is missing: " + path);
                Set(hostFields, "_shop", sharedShop); hostFields.ApplyModifiedPropertiesWithoutUndo();
                var journalButtons = new System.Collections.Generic.HashSet<Button>();
                foreach (var header in roots.SelectMany(item => item.GetComponentsInChildren<CelestialHeader>(true)))
                {
                    var fields = new SerializedObject(header);
                    var bag = fields.FindProperty("_bagButton").objectReferenceValue as Button;
                    var journal = fields.FindProperty("_journalButton").objectReferenceValue as Button;
                    if (bag == null || fields.FindProperty("_shopButton").objectReferenceValue != null)
                        throw new InvalidOperationException("The saved header has unexpected action bindings: " + header.name);
                    var inventoryArt = bag.GetComponentsInChildren<Image>(true).Single(image => image.name.Contains("Action Icon"));
                    inventoryArt.sprite = inventoryIcon; inventoryArt.color = Color.white;
                    var shop = journal != null ? journal : Object.Instantiate(bag, header.transform);
                    if (journal != null) journalButtons.Add(journal);
                    shop.name = "Celestial Shop Button"; shop.onClick = new Button.ButtonClickedEvent();
                    var art = shop.GetComponentsInChildren<Image>(true).Single(image => image.name.Contains("Action Icon"));
                    art.sprite = shopIcon; art.color = Color.white;
                    Set(fields, "_shopButton", shop); Set(fields, "_journalButton", null); fields.ApplyModifiedPropertiesWithoutUndo();
                    header.RefreshAvatar();
                }
                var realm = roots.SelectMany(item => item.GetComponentsInChildren<RealmAdventureHost>(true)).Single();
                var realmFields = new SerializedObject(realm);
                var journals = realmFields.FindProperty("_journalButtons");
                var remaining = Enumerable.Range(0, journals.arraySize).Select(i => journals.GetArrayElementAtIndex(i).objectReferenceValue as Button)
                    .Where(button => button != null && !journalButtons.Contains(button)).Cast<Object>().ToArray();
                SanctuaryUi.Array(realmFields, "_journalButtons", remaining); realmFields.ApplyModifiedPropertiesWithoutUndo();
                var atlas = roots.SelectMany(item => item.GetComponentsInChildren<WorldSelectionView>(true)).SingleOrDefault();
                if (atlas != null)
                {
                    var fields = new SerializedObject(atlas);
                    var oldJournal = fields.FindProperty("_realmJournalButton").objectReferenceValue as Button;
                    Set(fields, "_gildedShopButton", oldJournal); Set(fields, "_realmJournalButton", null); fields.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + path);
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        [MenuItem("Tools/Aevareth/Project/Polish Inventory and Shop Header")]
        public static void PolishInventoryShopHeader()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var theme=CommerceUiTheme.Load();
            var shopIcon=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/UI/Generated/Icons/Navigation/nav_shop.png");
            var inventoryIcon=AssetDatabase.LoadAssetAtPath<Sprite>(Root+"/Art/UI/Generated/Icons/Navigation/nav_bag.png");
            if(theme==null||theme.Paper==null||shopIcon==null||inventoryIcon==null||AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)==null)
                throw new InvalidOperationException("The shared commerce prefab, theme, or existing navigation icons are missing.");
            var root=PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var view=root.GetComponentsInChildren<InventoryShopView>(true).Single();
                var data=new SerializedObject(view);
                var page=data.FindProperty("_page")?.objectReferenceValue as RectTransform;
                var title=data.FindProperty("_title")?.objectReferenceValue as Text;
                var button=data.FindProperty("_switch")?.objectReferenceValue as Button;
                var iconField=data.FindProperty("_switchIcon");
                var shopField=data.FindProperty("_shopIcon");
                var inventoryField=data.FindProperty("_inventoryIcon");
                if(page==null||title==null||button==null||title.transform.parent!=page||button.transform.parent!=page||
                   iconField==null||shopField==null||inventoryField==null)
                    throw new InvalidOperationException("The commerce header or its serialized icon references are incomplete.");
                var label=button.GetComponentInChildren<Text>(true);
                if(label==null)throw new InvalidOperationException("The commerce switch label is missing.");
                var existing=page.Find("Commerce Title Backing");
                if(existing!=null||button.transform.Find("Commerce Switch Icon")!=null||iconField.objectReferenceValue!=null||
                   shopField.objectReferenceValue!=null||inventoryField.objectReferenceValue!=null)
                    throw new InvalidOperationException("The commerce header has already been authored; preserve its existing styling.");
                var backdrop=CommerceUi.Surface("Commerce Title Backing",page,theme,.045f,.82f,.52f,.90f);
                backdrop.raycastTarget=false;backdrop.transform.SetSiblingIndex(title.transform.GetSiblingIndex());
                var icon=CommerceUi.Art("Commerce Switch Icon",button.transform,shopIcon,.04f,.13f,.32f,.87f);
                FitInventoryShopHeader(title,button,backdrop.rectTransform,icon,label);
                iconField.objectReferenceValue=icon;shopField.objectReferenceValue=shopIcon;inventoryField.objectReferenceValue=inventoryIcon;
                data.ApplyModifiedPropertiesWithoutUndo();
                if(PrefabUtility.SaveAsPrefabAsset(root,PrefabPath)==null)throw new InvalidOperationException("The shared commerce prefab could not be saved.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }

        [MenuItem("Tools/Aevareth/Project/Fit Inventory and Shop Header")]
        public static void FitInventoryShopHeader()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)==null)
                throw new InvalidOperationException("The shared commerce prefab is missing.");
            var root=PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var view=root.GetComponentsInChildren<InventoryShopView>(true).Single();
                var data=new SerializedObject(view);
                var page=data.FindProperty("_page")?.objectReferenceValue as RectTransform;
                var title=data.FindProperty("_title")?.objectReferenceValue as Text;
                var button=data.FindProperty("_switch")?.objectReferenceValue as Button;
                var icon=data.FindProperty("_switchIcon")?.objectReferenceValue as Image;
                var backdrop=page!=null?page.Find("Commerce Title Backing") as RectTransform:null;
                var label=button!=null?button.GetComponentInChildren<Text>(true):null;
                if(page==null||title==null||button==null||icon==null||backdrop==null||label==null||
                   title.transform.parent!=page||button.transform.parent!=page||icon.transform.parent!=button.transform||
                   data.FindProperty("_shopIcon")?.objectReferenceValue==null||data.FindProperty("_inventoryIcon")?.objectReferenceValue==null)
                    throw new InvalidOperationException("Author the shared commerce header before fitting it.");
                if(HeaderRegionMatches(title.rectTransform,.055f,.82f,.52f,.90f)&&
                   HeaderRegionMatches((RectTransform)button.transform,.54f,.82f,.82f,.90f)&&
                   HeaderRegionMatches(backdrop,.045f,.82f,.52f,.90f)&&
                   HeaderRegionMatches(icon.rectTransform,.04f,.13f,.32f,.87f)&&
                   HeaderRegionMatches(label.rectTransform,.33f,.08f,.98f,.92f))return;
                FitInventoryShopHeader(title,button,backdrop,icon,label);
                if(PrefabUtility.SaveAsPrefabAsset(root,PrefabPath)==null)throw new InvalidOperationException("The shared commerce prefab could not be saved.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }

        private static bool HeaderRegionMatches(RectTransform rect,float left,float bottom,float right,float top) =>
            rect.anchorMin==new Vector2(left,bottom)&&rect.anchorMax==new Vector2(right,top)&&
            rect.offsetMin==Vector2.zero&&rect.offsetMax==Vector2.zero;

        private static void FitInventoryShopHeader(Text title,Button button,RectTransform backdrop,Image icon,Text label)
        {
            CommerceUi.Region(title.rectTransform,.055f,.82f,.52f,.90f);
            CommerceUi.Region((RectTransform)button.transform,.54f,.82f,.82f,.90f);
            CommerceUi.Region(backdrop,.045f,.82f,.52f,.90f);
            CommerceUi.Region(icon.rectTransform,.04f,.13f,.32f,.87f);
            CommerceUi.Region(label.rectTransform,.33f,.08f,.98f,.92f);
        }

        [MenuItem("Tools/Aevareth/Project/Fit Inventory and Shop Detail")]
        public static void FitInventoryShopDetail()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)==null)
                throw new InvalidOperationException("The shared commerce prefab is missing.");
            var root=PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var view=root.GetComponentsInChildren<InventoryShopView>(true).Single();
                var data=new SerializedObject(view);
                var page=data.FindProperty("_page")?.objectReferenceValue as RectTransform;
                var detail=data.FindProperty("_detail")?.objectReferenceValue as RectTransform;
                var template=data.FindProperty("_detailTemplate")?.objectReferenceValue as RectTransform;
                if(page==null||detail==null||template==null||detail.parent!=page||template.parent!=detail)
                    throw new InvalidOperationException("The shared commerce detail sheet bindings are incomplete.");
                if(Mathf.Approximately(detail.anchorMax.y,.45f))return;
                if(!Mathf.Approximately(detail.anchorMax.y,.50f))
                    throw new InvalidOperationException("The commerce detail has a custom height; preserve and inspect it before fitting.");
                var maximum=detail.anchorMax;maximum.y=.45f;detail.anchorMax=maximum;
                if(PrefabUtility.SaveAsPrefabAsset(root,PrefabPath)==null)throw new InvalidOperationException("The shared commerce prefab could not be saved.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }

        [MenuItem("Tools/Aevareth/Author Commerce Shells (Validation Only)")]
        public static void AuthorScenes()
        {
            Guard(allowScopedSession: true);
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                if(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)!=null)
                {
                    var contents=PrefabUtility.LoadPrefabContents(PrefabPath);
                    try { AuthorPages(contents,CommerceUiTheme.Load());PrefabUtility.SaveAsPrefabAsset(contents,PrefabPath); }
                    finally { PrefabUtility.UnloadPrefabContents(contents); }
                }
                foreach (string name in new[] { "Home/Home", "World Map/World Map" })
                {
                    var scene = EditorSceneManager.OpenScene(Root + "/Scenes/" + name + ".unity");
                    var host = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CommerceHost>(true)).Single();
                    Author(host);
                    EditorSceneManager.SaveScene(scene);
                }
                AssetDatabase.SaveAssets();
            }
            finally
            {
                if (setup.Any(item => item.isLoaded && item.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        /// <summary>Binds the already-authored Crystal Wallet (added to the shared Commerce shell prefab) to each
        /// scene's existing CommerceHost, without re-running the full Author() shell setup. Additive, idempotent.</summary>
        [MenuItem("Tools/Aevareth/Project/Wire Crystal Wallet Balance")]
        public static void WireCrystalWalletBalances()
        {
            Guard(allowScopedSession: true);
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string name in new[] { "Home/Home", "World Map/World Map" })
                {
                    var scene = EditorSceneManager.OpenScene(Root + "/Scenes/" + name + ".unity");
                    var host = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<CommerceHost>(true)).Single();
                    if (WireCrystalWalletBalance(host)) EditorSceneManager.SaveScene(scene);
                }
            }
            finally
            {
                if (setup.Any(item => item.isLoaded && item.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        /// <returns>True if a binding was applied (the scene needs saving).</returns>
        private static bool WireCrystalWalletBalance(CommerceHost host)
        {
            var data = new SerializedObject(host);
            if (data.FindProperty("_crystals").objectReferenceValue != null) return false;
            var header = data.FindProperty("_header").objectReferenceValue as GameObject;
            if (header == null) throw new InvalidOperationException("Author the Commerce shell before wiring the Crystal Wallet.");
            var balance = header.transform.Find("Crystal Wallet/Saved Crystal Balance");
            if (balance == null) throw new InvalidOperationException("The shared Commerce shell has no authored Crystal Wallet yet.");
            Set(data, "_crystals", balance.GetComponent<Text>());
            return true;
        }

        public static void Author(CommerceHost host)
        {
            Guard(requireCleanScenes: false, allowScopedSession: true);
            if (host == null) throw new ArgumentNullException(nameof(host));
            var data = new SerializedObject(host);
            var existing=data.FindProperty("_overlay").objectReferenceValue as RectTransform;
            if(existing!=null&&data.FindProperty("_inventory").objectReferenceValue!=null&&data.FindProperty("_settings").objectReferenceValue!=null&&data.FindProperty("_identityPanel").objectReferenceValue!=null)return;
            if (existing==null&&host.transform.Find("Commerce Overlay") != null)
                throw new InvalidOperationException("An unbound commerce shell already exists. Preserve and inspect it before authoring.");
            var theme = data.FindProperty("_theme").objectReferenceValue as CommerceUiTheme;
            if (theme == null) throw new InvalidOperationException("Assign the existing commerce theme before authoring.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) prefab = CreatePrefab(theme);
            var shell = existing!=null?existing.gameObject:(GameObject)PrefabUtility.InstantiatePrefab(prefab, host.transform);
            shell.name = "Commerce Overlay";
            var frame = shell.transform.Find("Commerce Portrait");
            var header = frame.Find("Shared Commerce Header");
            var dock = frame.Find("Shared Three Destination Dock");
            Set(data, "_overlay", shell.GetComponent<RectTransform>());
            Set(data, "_frame", frame.GetComponent<RectTransform>());
            Set(data, "_header", header.gameObject);
            Set(data, "_dock", dock.gameObject);
            Set(data, "_coins", header.Find("Real Coin Wallet/Saved Coin Balance").GetComponent<Text>());
            var crystalBalance = header.Find("Crystal Wallet/Saved Crystal Balance");
            if (crystalBalance != null) Set(data, "_crystals", crystalBalance.GetComponent<Text>());
            Set(data, "_close", frame.Find("Close Commerce").GetComponent<Button>());
            Set(data, "_avatar", header.Find("Commerce Avatar").GetComponent<Button>());
            Set(data, "_bag", header.Find("Commerce Bag").GetComponent<Button>());
            Set(data, "_gear", header.Find("Commerce Gear").GetComponent<Button>());
            Set(data, "_adventurerHead", header.Find("Commerce Avatar").GetComponentInChildren<RawImage>(true));
            Set(data,"_inventory",frame.GetComponentInChildren<InventoryShopView>(true));
            Set(data,"_settings",frame.GetComponentInChildren<SharedSettingsView>(true));
            var identity=frame.Find("Saved Identity");
            Set(data,"_identityPanel",identity);Set(data,"_identityHead",identity.GetComponentInChildren<RawImage>(true));
            Set(data,"_identityClose",identity.Find("Close Identity").GetComponent<Button>());
            Set(data,"_identityName",identity.Find("Saved Character/Saved Name").GetComponent<Text>());
            Set(data,"_identityDetails",identity.Find("Saved Character/Saved Identity Details").GetComponent<Text>());
            Set(data,"_firstBondArt",identity.Find("Permanent First Bond/Original First Bond Sprite").GetComponent<Image>());
            Set(data,"_firstBondName",identity.Find("Permanent First Bond/First Bond Name").GetComponent<Text>());
            var destinations = data.FindProperty("_destinations");
            destinations.arraySize = 3;
            string[] labels = { "Home", "Adventure", "Codex" };
            for (int i = 0; i < labels.Length; i++)
                destinations.GetArrayElementAtIndex(i).objectReferenceValue = dock.Find("Commerce Dock " + labels[i]).GetComponent<Button>();
            data.ApplyModifiedPropertiesWithoutUndo();
            shell.SetActive(false);
            EditorSceneManager.MarkSceneDirty(host.gameObject.scene);
        }

        private static GameObject CreatePrefab(CommerceUiTheme theme)
        {
            var overlay = CommerceUi.Rect("Commerce Overlay", null);
            try
            {
                var shade = overlay.gameObject.AddComponent<Image>();
                shade.sprite = theme.Terrace; shade.preserveAspect = false; shade.color = Color.white;
                var frame = CommerceUi.Rect("Commerce Portrait", overlay);
                frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.one * .5f;
                var header = CommerceUi.Surface("Shared Commerce Header", frame, theme, 0, .91f, 1, 1);
                var avatar = CommerceUi.Button("Commerce Avatar", header.transform, "", theme, .015f, .04f, .18f, .96f, null, false);
                CommerceHost.Avatar(avatar.transform, theme.Wanderer, .03f, .03f, .97f, .97f); Unframe(avatar);
                var wallet = CommerceUi.Surface("Real Coin Wallet", header.transform, theme, .23f, .22f, .62f, .80f);
                CommerceUi.Art("Coin", wallet.transform, theme.Coin, .025f, .13f, .22f, .87f);
                CommerceUi.Text("Saved Coin Balance", wallet.transform, "", theme, .22f, .1f, .95f, .9f, 38);
                var bag = CommerceUi.Button("Commerce Bag", header.transform, "", theme, .71f, .04f, .85f, .96f, null, false);
                CommerceUi.Art("Bag Icon", bag.transform, theme.Bag, .20f, .20f, .80f, .80f); Unframe(bag);
                var gear = CommerceUi.Button("Commerce Gear", header.transform, "", theme, .85f, .04f, .99f, .96f, null, false);
                CommerceUi.Art("Settings Icon", gear.transform, theme.Gear, .20f, .20f, .80f, .80f); Unframe(gear);
                var dock = CommerceUi.Surface("Shared Three Destination Dock", frame, theme, 0, 0, 1, .10f);
                string[] labels = { "Home", "Adventure", "Codex" };
                for (int i = 0; i < labels.Length; i++)
                {
                    var button = CommerceUi.Button("Commerce Dock " + labels[i], dock.transform, "", theme, i / 3f, .03f, (i + 1) / 3f, .97f, null, false);
                    Unframe(button);
                    CommerceUi.Art("Destination Medallion", button.transform, theme.Circle, .34f, .31f, .66f, .91f).color = CommerceUi.Ink;
                    CommerceUi.Art("Destination Icon", button.transform, theme.Dock[i], .39f, .42f, .61f, .80f).color = new Color(.96f, .89f, .68f);
                    CommerceUi.Text("Destination", button.transform, labels[i], theme, .02f, 0, .98f, .32f, 28, true);
                }
                var close = CommerceUi.CloseButton("Close Commerce", frame, theme, .90f, .915f, .985f, .99f, null);
                CommerceUi.PositionCloseButton(close, .83f, .82f, .97f, .90f);
                AuthorPages(overlay.gameObject,theme);
                overlay.gameObject.SetActive(false);
                var prefab = PrefabUtility.SaveAsPrefabAsset(overlay.gameObject, PrefabPath);
                if (prefab == null) throw new InvalidOperationException("Commerce shell could not be saved.");
                return prefab;
            }
            finally { Object.DestroyImmediate(overlay.gameObject); }
        }

        private static void Set(SerializedObject data, string name, Object value) => data.FindProperty(name).objectReferenceValue = value;

        private static void AuthorPages(GameObject shell,CommerceUiTheme theme)
        {
            var frame=shell.transform.Find("Commerce Portrait");
            var duplicate=frame.Find("Independent Commerce Terrace");
            if(duplicate!=null)Object.DestroyImmediate(duplicate.gameObject);
            if(frame.GetComponentInChildren<InventoryShopView>(true)==null)
            {
                var body=CommerceUi.Rect("Commerce Page Inventory",frame);body.SetSiblingIndex(1);
                body.gameObject.AddComponent<InventoryShopView>().Author(theme);body.gameObject.SetActive(false);
            }
            if(frame.GetComponentInChildren<SharedSettingsView>(true)==null)
            {
                var body=CommerceUi.Rect("Commerce Page Settings",frame);body.SetSiblingIndex(1);
                body.gameObject.AddComponent<SharedSettingsView>().Author(theme);body.gameObject.SetActive(false);
            }
            frame.GetComponentInChildren<SharedSettingsView>(true).Author(theme);
            if(frame.Find("Saved Identity")!=null)return;
            var face=CommerceUi.Surface("Saved Identity",frame,theme,.045f,.11f,.955f,.88f);face.transform.SetSiblingIndex(1);
            CommerceUi.Text("Profile Title",face.transform,"Player Profile",theme,.07f,.86f,.80f,.98f,46,true).alignment=TextAnchor.MiddleLeft;
            CommerceUi.CloseButton("Close Identity",face.transform,theme,.82f,.86f,.97f,.98f,null);
            var identity=CommerceUi.Rect("Saved Character",face.transform,.06f,.50f,.94f,.82f);
            CommerceHost.Avatar(identity,theme.Wanderer,.04f,.14f,.43f,.91f);
            CommerceUi.Text("Saved Name",identity,"Adventurer",theme,.49f,.50f,.96f,.88f,42,true).alignment=TextAnchor.MiddleLeft;
            CommerceUi.Text("Saved Identity Details",identity,"Wanderer",theme,.49f,.16f,.96f,.48f,40).alignment=TextAnchor.MiddleLeft;
            var card=CommerceUi.Surface("Permanent First Bond",face.transform,theme,.06f,.07f,.94f,.46f);
            CommerceUi.Art("Original First Bond Sprite",card.transform,theme.Wanderer,.035f,.12f,.46f,.90f);
            CommerceUi.Text("First Bond Label",card.transform,"First bond",theme,.51f,.65f,.95f,.83f,38).alignment=TextAnchor.MiddleLeft;
            CommerceUi.Text("First Bond Name",card.transform,"First bond",theme,.51f,.31f,.95f,.65f,42,true).alignment=TextAnchor.MiddleLeft;
            face.gameObject.SetActive(false);
        }

        private static void Unframe(Button button)
        {
            button.image.sprite = null; button.image.color = Color.clear;
            var border = button.transform.Find("Gilded Frame"); if (border != null) border.gameObject.SetActive(false);
            var colors = button.colors; colors.normalColor = Color.clear;
            colors.highlightedColor = colors.selectedColor = new Color(.12f, .35f, .36f, .13f); button.colors = colors;
        }

        internal static void Guard(bool requireCleanScenes = true, bool allowScopedSession = false)
        {
            bool legacyIdentity = PlayerSettings.companyName == "CodexValidation" && PlayerSettings.productName == "AevarethExplorationValidated";
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
                (!legacyIdentity && !(allowScopedSession && JourneySavePaths.IsTestSession)) ||
                (!allowScopedSession && string.Equals(Path.GetFullPath(Application.dataPath), "C:\\Users\\studi\\aevareth_monster\\Assets", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("Author commerce only with scoped test storage or the legacy validation identity.");
            if (!requireCleanScenes) return;
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scene changes before authoring commerce.");
        }
    }
}
