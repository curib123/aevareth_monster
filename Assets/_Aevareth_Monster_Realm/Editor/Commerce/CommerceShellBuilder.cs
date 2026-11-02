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
    public static class CommerceShellBuilder
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        public const string PrefabPath = Root + "/Prefabs/UI/CommerceShell.prefab";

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
                var icon=CommerceUi.Art("Commerce Switch Icon",button.transform,shopIcon,.045f,.20f,.31f,.80f);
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
                   HeaderRegionMatches(icon.rectTransform,.045f,.20f,.31f,.80f)&&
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
            CommerceUi.Region(icon.rectTransform,.045f,.20f,.31f,.80f);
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
