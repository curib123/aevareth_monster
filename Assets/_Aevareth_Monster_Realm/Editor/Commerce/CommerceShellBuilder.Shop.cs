using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Aevareth.Editor
{
    public static partial class CommerceShellBuilder
    {
        [MenuItem("Tools/Aevareth/Project/Author Simple Shop")]
        public static void AuthorSimpleShop()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            Guard(allowScopedSession:true);
            if(!Application.isBatchMode||!JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var root=PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var shop=root.GetComponentsInChildren<InventoryShopView>(true).Single(view=>view.DedicatedShop!=null).DedicatedShop;
                var fields=new SerializedObject(shop);
                // Repeating this explicit migration preserves subsequent Inspector styling.
                if(fields.FindProperty("_unifiedShop").boolValue)return;
                var theme=CommerceUiTheme.Load();
                var page=(RectTransform)fields.FindProperty("_page").objectReferenceValue;
                var title=(Text)fields.FindProperty("_title").objectReferenceValue;
                var template=(Button)fields.FindProperty("_productTemplate").objectReferenceValue;
                var sheet=(RectTransform)fields.FindProperty("_shopModalSheet").objectReferenceValue;
                var overlay=(GameObject)fields.FindProperty("_shopModalRoot").objectReferenceValue;
                var panel=(GameObject)fields.FindProperty("_shopBackdrop").objectReferenceValue;
                var scroll=(ScrollRect)fields.FindProperty("_scroll").objectReferenceValue;
                if(theme==null||page==null||title==null||template==null||sheet==null||overlay==null||panel==null||scroll==null)
                    throw new InvalidOperationException("The existing dedicated Shop bindings are incomplete.");

                fields.FindProperty("_unifiedShop").boolValue=true;
                fields.FindProperty("_shopTileAspect").floatValue=1.45f;
                fields.FindProperty("_shopModalSize").vector2Value=new Vector2(880,1000);
                fields.FindProperty("_productGap").floatValue=24f;
                fields.FindProperty("_listLeft").floatValue=.055f;
                fields.FindProperty("_listRight").floatValue=.935f;
                fields.FindProperty("_listBottom").floatValue=.14f;
                fields.FindProperty("_shopListTop").floatValue=.80f;
                fields.FindProperty("_inventoryListTop").floatValue=.80f;
                fields.ApplyModifiedPropertiesWithoutUndo();

                foreach(string field in new[]{"_switch","_itemsTab","_monstersTab"})
                    ((Component)fields.FindProperty(field).objectReferenceValue).gameObject.SetActive(false);
                page.Find("Commerce Title Backing")?.gameObject.SetActive(false);
                title.text="Shop";title.font=theme.Heading;title.fontStyle=FontStyle.Normal;title.fontSize=64;
                title.resizeTextForBestFit=false;title.alignment=TextAnchor.MiddleCenter;
                CommerceUi.Region(title.rectTransform,.10f,.842f,.90f,.902f);
                ShopTitleDivider(page,"Shop Title Divider",.834f,theme);
                var face=panel.GetComponent<Image>();face.sprite=theme.Paper;face.color=Color.white;face.type=Image.Type.Simple;face.preserveAspect=false;
                CommerceUi.Region((RectTransform)panel.transform,.02f,.124f,.98f,.817f);
                ShopOutline(panel.transform,CommerceUi.Gold,2f);
                var status=(Text)fields.FindProperty("_status").objectReferenceValue;
                CommerceUi.Region(status.rectTransform,.06f,.103f,.94f,.122f);status.fontSize=24;status.resizeTextMinSize=22;

                StyleShopTile(template,theme);
                var track=CommerceUi.Rect("Shop Scrollbar",page,.951f,.14f,.961f,.80f);
                var trackImage=track.gameObject.AddComponent<Image>();trackImage.color=new Color(.73f,.58f,.33f,.22f);trackImage.raycastTarget=true;
                var handle=CommerceUi.Rect("Handle",track).gameObject.AddComponent<Image>();handle.color=CommerceUi.Gold;
                var bar=track.gameObject.AddComponent<Scrollbar>();bar.direction=Scrollbar.Direction.BottomToTop;bar.handleRect=handle.rectTransform;bar.targetGraphic=handle;
                scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;

                overlay.transform.SetAsLastSibling();overlay.GetComponent<Image>().color=new Color(.025f,.025f,.02f,.62f);
                StyleShopDialog(sheet,theme);
                fields.Update();fields.FindProperty("_shopQuantityLabel").objectReferenceValue=sheet.Find("Quantity Label").GetComponent<Text>();
                fields.ApplyModifiedPropertiesWithoutUndo();
                FitSimpleShopCatalog(shop,theme);
                if(PrefabUtility.SaveAsPrefabAsset(root,PrefabPath)==null)throw new InvalidOperationException("Could not save the dedicated Shop.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Aevareth/Project/Fit Simple Shop Catalog")]
        public static void FitSimpleShopCatalog()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();Guard(allowScopedSession:true);
            if(!Application.isBatchMode||!JourneySavePaths.IsTestSession)throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var root=PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var shop=root.GetComponentsInChildren<InventoryShopView>(true).Single(view=>view.DedicatedShop!=null).DedicatedShop;
                if(!shop.UsesUnifiedShop)throw new InvalidOperationException("Author the dedicated Shop first.");
                FitSimpleShopCatalog(shop,CommerceUiTheme.Load());
                if(PrefabUtility.SaveAsPrefabAsset(root,PrefabPath)==null)throw new InvalidOperationException("Could not save the Shop fitting.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }

        private static void FitSimpleShopCatalog(InventoryShopView shop,CommerceUiTheme theme)
        {
            var fields=new SerializedObject(shop);var page=(RectTransform)fields.FindProperty("_page").objectReferenceValue;
            if(page.Find("Shop Paper Background")==null)
            {
                var paper=CommerceUi.Art("Shop Paper Background",page,theme.Paper,0,.10f,1,.91f);
                paper.preserveAspect=false;paper.transform.SetAsFirstSibling();
            }
            var tile=(Button)fields.FindProperty("_productTemplate").objectReferenceValue;
            if(tile.transform.Find("Product Artwork Bounds")==null)CommerceUi.Rect("Product Artwork Bounds",tile.transform,.18f,.45f,.82f,.96f);
            var sheet=(RectTransform)fields.FindProperty("_shopModalSheet").objectReferenceValue;
            if(sheet.Find("Detail Artwork Bounds")==null)CommerceUi.Rect("Detail Artwork Bounds",sheet,.25f,.56f,.75f,.83f);
            FitShopMonsterDialog(sheet);
            var name=tile.transform.Find("Product Name").GetComponent<Text>();name.fontStyle=FontStyle.Bold;name.fontSize=36;name.resizeTextMaxSize=36;
            var price=tile.transform.Find("Product Price").GetComponent<Text>();
            CommerceUi.Region(price.rectTransform,.43f,.095f,.77f,.26f);price.fontStyle=FontStyle.Bold;price.resizeTextForBestFit=true;price.resizeTextMinSize=28;price.resizeTextMaxSize=36;
            CommerceUi.Region((RectTransform)tile.transform.Find("Product Coin"),.29f,.115f,.41f,.245f);
            MaximizeShopPresentation(shop);
        }

        [MenuItem("Tools/Aevareth/Project/Maximize Shop Space and Text")]
        public static void MaximizeCleanShop()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();Guard(allowScopedSession:true);
            if(!Application.isBatchMode||!JourneySavePaths.IsTestSession)throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var root=PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var shop=root.GetComponentsInChildren<InventoryShopView>(true).Single(view=>view.DedicatedShop!=null).DedicatedShop;
                if(!shop.UsesUnifiedShop)throw new InvalidOperationException("Author the dedicated Shop first.");
                MaximizeShopPresentation(shop);
                if(PrefabUtility.SaveAsPrefabAsset(root,PrefabPath)==null)throw new InvalidOperationException("Could not save the Shop spacing and text.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }

        private static void MaximizeShopPresentation(InventoryShopView shop)
        {
            var fields=new SerializedObject(shop);
            fields.FindProperty("_shopTileAspect").floatValue=1.35f;
            fields.FindProperty("_shopModalSize").vector2Value=new Vector2(960,1120);
            fields.FindProperty("_productGap").floatValue=16f;
            fields.FindProperty("_listLeft").floatValue=.035f;fields.FindProperty("_listRight").floatValue=.94f;
            fields.FindProperty("_listBottom").floatValue=.136f;fields.FindProperty("_shopListTop").floatValue=.815f;
            fields.FindProperty("_inventoryListTop").floatValue=.815f;
            fields.ApplyModifiedPropertiesWithoutUndo();
            var page=(RectTransform)fields.FindProperty("_page").objectReferenceValue;
            var title=(Text)fields.FindProperty("_title").objectReferenceValue;
            CommerceUi.Region(title.rectTransform,.09f,.85f,.91f,.91f);BoldCommerceText(title,68,60);
            foreach(string suffix in new[]{" Left"," Right"," Diamond"})
            {
                var divider=(RectTransform)page.Find("Shop Title Divider"+suffix);
                divider.anchorMin=new Vector2(divider.anchorMin.x,.843f);divider.anchorMax=new Vector2(divider.anchorMax.x,.843f);
            }
            CommerceUi.Region((RectTransform)((GameObject)fields.FindProperty("_shopBackdrop").objectReferenceValue).transform,.015f,.124f,.985f,.826f);
            var scroll=(ScrollRect)fields.FindProperty("_scroll").objectReferenceValue;
            CommerceUi.Region((RectTransform)scroll.verticalScrollbar.transform,.957f,.136f,.969f,.815f);
            var tile=(Button)fields.FindProperty("_productTemplate").objectReferenceValue;
            foreach(string child in new[]{"Product Artwork","Product Artwork Bounds"})CommerceUi.Region((RectTransform)tile.transform.Find(child),.08f,.475f,.92f,.99f);
            var prism=tile.GetComponentInChildren<PrismIconGraphic>(true);if(prism!=null)CommerceUi.Region((RectTransform)prism.transform,.08f,.475f,.92f,.99f);
            var itemName=tile.transform.Find("Product Name").GetComponent<Text>();CommerceUi.Region(itemName.rectTransform,.02f,.27f,.98f,.46f);BoldCommerceText(itemName,42,34);
            var price=tile.transform.Find("Product Price").GetComponent<Text>();CommerceUi.Region(price.rectTransform,.44f,.12f,.79f,.27f);BoldCommerceText(price,36,30);
            CommerceUi.Region((RectTransform)tile.transform.Find("Product Coin"),.27f,.13f,.41f,.265f);
            var state=tile.transform.Find("Product State").GetComponent<Text>();CommerceUi.Region(state.rectTransform,.025f,.02f,.975f,.12f);BoldCommerceText(state,26,22);

            var sheet=(RectTransform)fields.FindProperty("_shopModalSheet").objectReferenceValue;
            void Place(string child,float l,float b,float r,float t)=>CommerceUi.Region((RectTransform)sheet.Find(child),l,b,r,t);
            Place("Detail Name",.06f,.89f,.94f,.975f);BoldCommerceText(sheet.Find("Detail Name").GetComponent<Text>(),56,48);
            foreach(string child in new[]{"Detail Artwork","Detail Artwork Bounds","Monster Artwork Bounds"})Place(child,.10f,.49f,.90f,.84f);
            var detailPrism=sheet.GetComponentInChildren<PrismIconGraphic>(true);if(detailPrism!=null)CommerceUi.Region((RectTransform)detailPrism.transform,.10f,.49f,.90f,.84f);
            foreach(string child in new[]{"Item Effect Scroll","Item Description Bounds","Monster Description Bounds"})Place(child,.075f,.365f,.925f,.475f);
            sheet.Find("Item Effect Scroll").GetComponentInChildren<Text>(true).fontSize=34;
            Place("Quantity Label",.075f,.27f,.50f,.35f);sheet.Find("Quantity Label").GetComponent<Text>().fontSize=36;
            Place("Decrease Quantity",.565f,.27f,.655f,.35f);Place("Purchase Quantity",.67f,.27f,.805f,.35f);Place("Increase Quantity",.82f,.27f,.91f,.35f);
            BoldCommerceText(sheet.Find("Purchase Quantity").GetComponent<Text>(),36,30);
            foreach(string child in new[]{"Decrease Quantity","Increase Quantity"})BoldCommerceText(sheet.Find(child).GetComponentInChildren<Text>(true),40,34);
            Place("Total Divider",.065f,.263f,.935f,.263f);((RectTransform)sheet.Find("Total Divider")).sizeDelta=new Vector2(0,1.5f);
            Place("Total Label",.075f,.195f,.50f,.255f);sheet.Find("Total Label").GetComponent<Text>().fontSize=36;
            Place("Purchase Coin",.70f,.208f,.765f,.255f);Place("Purchase Total",.78f,.195f,.925f,.255f);
            var total=sheet.Find("Purchase Total").GetComponent<Text>();total.alignment=TextAnchor.MiddleLeft;BoldCommerceText(total,36,20);
            Place("Shop Modal Status",.075f,.14f,.925f,.19f);BoldCommerceText(sheet.Find("Shop Modal Status").GetComponent<Text>(),24,20);
            Place("Cancel Purchase",.06f,.04f,.48f,.135f);Place("Confirm Purchase",.52f,.04f,.94f,.135f);
            foreach(string child in new[]{"Cancel Purchase","Confirm Purchase"})BoldCommerceText(sheet.Find(child).GetComponentInChildren<Text>(true),40,34);
            foreach(var text in shop.GetComponentsInChildren<Text>(true))text.fontStyle=FontStyle.Bold;
            foreach(var text in sheet.GetComponentsInChildren<Text>(true))text.fontStyle=FontStyle.Bold;
        }

        private static readonly string[] CategoryCaptions = { "All", "Recovery", "Battle", "Prisms", "Growth", "Monsters" };
        // Inside the catalog panel's top border (.826) and above the grid.
        private const float CategoryTop = .820f, CategoryBottom = .733f, CatalogListTop = .725f;

        /// <summary>
        /// Explicit, additive polish of the saved Shop and Inventory: icon category tabs (the Draw mode pattern), the grid
        /// below them, a purchase burst socket, card entrances, ink commit states and press feedback. Existing objects
        /// and bindings are kept; reruns keep Inspector tuning.
        /// Batch entry: -executeMethod Aevareth.Editor.CommerceShellBuilder.AuthorPremiumCatalogPresentation
        /// </summary>
        [MenuItem("Tools/Aevareth/Commerce/Author Premium Shop and Inventory Presentation")]
        public static void AuthorPremiumCatalogPresentation()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();Guard(allowScopedSession:true);
            if(!Application.isBatchMode||!JourneySavePaths.IsTestSession)throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var root=PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var inventory=root.GetComponentsInChildren<InventoryShopView>(true).Single(view=>view.DedicatedShop!=null);
                var theme=CommerceUiTheme.Load();
                bool changed=RestyleCatalog(inventory.DedicatedShop,theme,true);
                changed|=RestyleCatalog(inventory,theme,false);
                changed|=AuthorInventorySort(inventory,theme);
                changed|=FitCommerceHeaderWallets(root);
                if(!changed){Debug.Log("CATALOG_PRESENTATION is already authored; tune it in the Inspector.");return;}
                if(PrefabUtility.SaveAsPrefabAsset(root,PrefabPath)==null)throw new InvalidOperationException("Could not save the Shop and Inventory presentation.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
            Debug.Log("CATALOG_PRESENTATION authored the Shop and Inventory categories and feedback.");
        }

        private static bool FitCommerceHeaderWallets(GameObject root)
        {
            var header = root.transform.Find("Commerce Portrait/Shared Commerce Header");
            var coin = (RectTransform)header.Find("Real Coin Wallet");
            var crystal = (RectTransform)header.Find("Crystal Wallet");
            var bag = (RectTransform)header.Find("Commerce Bag");
            if (crystal.anchorMax.x <= bag.anchorMin.x) return false;
            var avatar = (RectTransform)header.Find("Commerce Avatar");
            const float gap = .01f;
            float left = avatar.anchorMax.x + gap, right = bag.anchorMin.x - gap;
            float middle = (left + right) * .5f;
            CommerceUi.Region(coin, left, coin.anchorMin.y, middle - gap * .5f, coin.anchorMax.y);
            CommerceUi.Region(crystal, middle + gap * .5f, crystal.anchorMin.y, right, crystal.anchorMax.y);
            coin.GetComponent<Image>().raycastTarget = false;
            crystal.GetComponent<Image>().raycastTarget = false;
            return true;
        }

        internal static bool RestyleCatalog(InventoryShopView view,CommerceUiTheme theme,bool shop)
        {
            var fields=new SerializedObject(view);
            if(fields.FindProperty("_categoryTabs").arraySize>0)return false;
            var page=(RectTransform)fields.FindProperty("_page").objectReferenceValue;
            var scroll=(ScrollRect)fields.FindProperty("_scroll").objectReferenceValue;
            var catalog=CommerceCatalog.Load();
            var leafkit=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root+"/Data/Adventure/Monsters/leafkit.asset");
            if(theme==null||theme.Bag==null||page==null||scroll==null||catalog==null||leafkit==null)
                throw new InvalidOperationException("The saved catalog page, theme or category artwork is missing.");
            Sprite Icon(string id)=>catalog.FindItem(id)?.Icon??throw new InvalidOperationException("Missing category icon "+id);
            Sprite[] icons={theme.Bag,Icon(ItemIds.VitalDraught),Icon(ItemIds.EmpowerTonic),Icon(ItemIds.Prism(MapElement.Grass)),Icon(ItemIds.GrowthBerry),leafkit.GetFrontForLevel(1)};

            // Icon tabs with short captions and the gold underline, as in the Draw modes; the Inventory has no companions.
            int count=shop?CategoryCaptions.Length:CategoryCaptions.Length-1;
            var strip=CommerceUi.Rect("Catalog Categories",page,.035f,CategoryBottom,.965f,CategoryTop);
            strip.SetSiblingIndex(scroll.transform.GetSiblingIndex());
            var tabs=fields.FindProperty("_categoryTabs");var indicators=fields.FindProperty("_categoryIndicators");
            tabs.arraySize=indicators.arraySize=count;
            for(int i=0;i<count;i++)
            {
                float left=i/(float)count,right=(i+1)/(float)count;
                var tab=DrawIconButton("Catalog Category "+CategoryCaptions[i],strip,icons[i],left+.004f,0f,right-.004f,1f);
                var icon=(Image)tab.targetGraphic;icon.name="Catalog Category Icon";
                CommerceUi.Region(icon.rectTransform,.20f,.30f,.80f,.98f);
                var caption=CommerceUi.Text("Catalog Category Caption",tab.transform,CategoryCaptions[i],theme,0f,.02f,1f,.30f,26);
                Body(caption,theme,26,Fade(CommerceUi.Ink,.8f));
                var line=BattleHudArtworkAuthoring.ResultRule("Selected Catalog Category",tab.transform,.14f,0f,.86f,CommerceUi.Gold,4f);
                line.gameObject.SetActive(i==0);
                tabs.GetArrayElementAtIndex(i).objectReferenceValue=tab;
                indicators.GetArrayElementAtIndex(i).objectReferenceValue=line.gameObject;
                Feedback(tab);
            }
            fields.FindProperty(shop?"_shopListTop":"_inventoryListTop").floatValue=CatalogListTop;
            if(scroll.verticalScrollbar!=null)
            {
                var bar=(RectTransform)scroll.verticalScrollbar.transform;
                bar.anchorMax=new Vector2(bar.anchorMax.x,CatalogListTop);
            }
            if(scroll.GetComponent<CanvasGroup>()==null)scroll.gameObject.AddComponent<CanvasGroup>();

            // Tiles: steady 2-unit hairlines at small scales and press feedback (the view plays the selection cue).
            var template=(Button)fields.FindProperty("_productTemplate").objectReferenceValue;
            foreach(string divider in new[]{"Product Divider","Inventory Row Divider"})
            {
                var rule=template.transform.Find(divider) as RectTransform;
                if(rule!=null)rule.sizeDelta=new Vector2(rule.sizeDelta.x,2f);
            }
            Feedback(template);
            var empty=(Text)fields.FindProperty("_empty").objectReferenceValue;
            if(empty!=null)Body(empty,theme,30,Fade(CommerceUi.Ink,.7f));

            if(shop)
            {
                var sheet=(RectTransform)fields.FindProperty("_shopModalSheet").objectReferenceValue;
                Entrance(sheet.gameObject);
                var confirm=sheet.Find("Confirm Purchase").GetComponent<Button>();
                confirm.image.color=Color.white;confirm.colors=CommerceUi.CommitColors();Feedback(confirm);
                Feedback(sheet.Find("Cancel Purchase").GetComponent<Button>(),"ui_cancel");
                Feedback(sheet.Find("Decrease Quantity").GetComponent<Button>(),"ui_click");
                Feedback(sheet.Find("Increase Quantity").GetComponent<Button>(),"ui_click");
                var effects=CommerceUi.Rect("Purchase Celebration",page);
                effects.anchorMin=effects.anchorMax=effects.pivot=Vector2.one*.5f;effects.sizeDelta=Vector2.one*300f;
                var burst=effects.gameObject.AddComponent<ProgressionCelebrationGraphic>();burst.raycastTarget=false;
                effects.SetAsLastSibling();effects.gameObject.SetActive(false);
                fields.FindProperty("_purchaseEffects").objectReferenceValue=burst;
            }
            else
            {
                var detail=(RectTransform)fields.FindProperty("_detailTemplate").objectReferenceValue;
                Entrance(detail.gameObject);
                var close=fields.FindProperty("_inventoryItemClose").objectReferenceValue as Button;
                if(close!=null)Feedback(close,"ui_cancel");
                foreach(string control in new[]{"_monsterItemOpen","_monsterItemConfirm"})
                    if(fields.FindProperty(control).objectReferenceValue is Button button)Feedback(button);
                if(fields.FindProperty("_monsterItemBack").objectReferenceValue is Button back)Feedback(back,"ui_cancel");
                if(fields.FindProperty("_targetTemplate").objectReferenceValue is Button target)Feedback(target,"ui_click");
            }
            fields.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        [MenuItem("Tools/Aevareth/Project/Fit Shop Monster Dialog")]
        public static void FitShopMonsterDialog()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();Guard(allowScopedSession:true);
            if(!Application.isBatchMode||!JourneySavePaths.IsTestSession)throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var root=PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var shop=root.GetComponentsInChildren<InventoryShopView>(true).Single(view=>view.DedicatedShop!=null).DedicatedShop;
                if(!shop.UsesUnifiedShop)throw new InvalidOperationException("Author the dedicated Shop first.");
                var fields=new SerializedObject(shop);var sheet=(RectTransform)fields.FindProperty("_shopModalSheet").objectReferenceValue;
                FitShopMonsterDialog(sheet);
                if(PrefabUtility.SaveAsPrefabAsset(root,PrefabPath)==null)throw new InvalidOperationException("Could not save the Shop monster dialog.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }

        private static void FitShopMonsterDialog(RectTransform sheet)
        {
            if(sheet.Find("Monster Artwork Bounds")==null)CommerceUi.Rect("Monster Artwork Bounds",sheet,.10f,.52f,.90f,.84f);
            if(sheet.Find("Monster Description Bounds")==null)CommerceUi.Rect("Monster Description Bounds",sheet,.075f,.40f,.925f,.50f);
            if(sheet.Find("Item Description Bounds")==null)
            {
                var current=(RectTransform)sheet.Find("Item Effect Scroll");var saved=CommerceUi.Rect("Item Description Bounds",sheet);
                saved.anchorMin=current.anchorMin;saved.anchorMax=current.anchorMax;saved.pivot=current.pivot;
                saved.offsetMin=current.offsetMin;saved.offsetMax=current.offsetMax;
            }
        }

        private static void StyleShopTile(Button tile,CommerceUiTheme theme)
        {
            tile.image.sprite=null;tile.image.color=Color.white;
            tile.transform.Find("Gilded Frame")?.gameObject.SetActive(false);
            var colors=tile.colors;colors.normalColor=Color.clear;colors.highlightedColor=colors.selectedColor=new Color(.73f,.58f,.33f,.10f);
            colors.pressedColor=new Color(.73f,.58f,.33f,.20f);tile.colors=colors;
            CommerceUi.Region((RectTransform)tile.transform.Find("Product Artwork"),.18f,.45f,.82f,.96f);
            var prism=tile.GetComponentInChildren<PrismIconGraphic>(true);
            if(prism!=null)CommerceUi.Region((RectTransform)prism.transform,.18f,.45f,.82f,.96f);
            var name=tile.transform.Find("Product Name").GetComponent<Text>();
            CommerceUi.Region(name.rectTransform,.025f,.245f,.975f,.445f);ShopText(name,theme.Heading,32,TextAnchor.MiddleCenter);name.resizeTextForBestFit=true;name.resizeTextMinSize=28;name.resizeTextMaxSize=32;
            var state=tile.transform.Find("Product State").GetComponent<Text>();
            CommerceUi.Region(state.rectTransform,.025f,.025f,.975f,.105f);ShopText(state,theme.Body,24,TextAnchor.MiddleCenter);state.color=new Color(.44f,.40f,.32f);
            CommerceUi.Art("Product Coin",tile.transform,theme.Coin,.31f,.12f,.40f,.23f);
            var price=CommerceUi.Text("Product Price",tile.transform,"0",theme,.43f,.105f,.75f,.245f,34,true);
            ShopText(price,theme.Heading,34,TextAnchor.MiddleLeft);
            ShopRule("Product Divider",tile.transform,.03f,0,.97f,new Color(.73f,.58f,.33f,.36f),1.5f);
        }

        private static void StyleShopDialog(RectTransform sheet,CommerceUiTheme theme)
        {
            sheet.GetComponent<Image>().sprite=theme.Paper;
            var edge=sheet.Find("Gilded Frame")?.GetComponent<Image>();if(edge!=null)edge.pixelsPerUnitMultiplier=6f;
            sheet.Find("Close Selection").gameObject.SetActive(false);
            void Place(string name,float l,float b,float r,float t)=>CommerceUi.Region((RectTransform)sheet.Find(name),l,b,r,t);
            Place("Detail Name",.07f,.89f,.93f,.97f);
            ShopText(sheet.Find("Detail Name").GetComponent<Text>(),theme.Heading,48,TextAnchor.MiddleCenter);
            ShopTitleDivider(sheet,"Purchase Title Divider",.866f,theme);
            Place("Detail Artwork",.25f,.56f,.75f,.83f);
            var prism=sheet.GetComponentInChildren<PrismIconGraphic>(true);if(prism!=null)CommerceUi.Region((RectTransform)prism.transform,.25f,.56f,.75f,.83f);
            Place("Detail Monster Element",.12f,.64f,.21f,.72f);
            Place("Item Effect Scroll",.075f,.40f,.925f,.54f);
            var effect=sheet.Find("Item Effect Scroll").GetComponentInChildren<Text>(true);ShopText(effect,theme.Body,32,TextAnchor.UpperLeft);
            var quantityLabel=CommerceUi.Text("Quantity Label",sheet,"Quantity",theme,.075f,.30f,.50f,.375f,32);
            ShopText(quantityLabel,theme.Body,32,TextAnchor.MiddleLeft);
            Place("Decrease Quantity",.58f,.303f,.665f,.373f);Place("Purchase Quantity",.68f,.303f,.79f,.373f);Place("Increase Quantity",.81f,.303f,.895f,.373f);
            foreach(string name in new[]{"Decrease Quantity","Increase Quantity"})StyleShopButton(sheet.Find(name).GetComponent<Button>(),theme,false,36);
            ShopText(sheet.Find("Purchase Quantity").GetComponent<Text>(),theme.Body,34,TextAnchor.MiddleCenter);
            ShopRule("Total Divider",sheet,.065f,.282f,.935f,new Color(.73f,.58f,.33f,.45f),1.5f);
            var totalLabel=CommerceUi.Text("Total Label",sheet,"Total",theme,.075f,.192f,.50f,.27f,34);
            ShopText(totalLabel,theme.Body,34,TextAnchor.MiddleLeft);
            CommerceUi.Art("Purchase Coin",sheet,theme.Coin,.70f,.211f,.765f,.26f);
            Place("Purchase Total",.78f,.192f,.925f,.27f);ShopText(sheet.Find("Purchase Total").GetComponent<Text>(),theme.Body,34,TextAnchor.MiddleRight);
            Place("Shop Modal Status",.075f,.143f,.925f,.193f);var status=sheet.Find("Shop Modal Status").GetComponent<Text>();ShopText(status,theme.Body,25,TextAnchor.MiddleCenter);status.color=new Color(.54f,.16f,.10f);
            Place("Cancel Purchase",.06f,.043f,.48f,.132f);Place("Confirm Purchase",.52f,.043f,.94f,.132f);
            StyleShopButton(sheet.Find("Cancel Purchase").GetComponent<Button>(),theme,false,36);
            StyleShopButton(sheet.Find("Confirm Purchase").GetComponent<Button>(),theme,true,36);
        }

        private static void ShopText(Text text,Font font,int size,TextAnchor alignment)
        {
            text.font=font;text.fontStyle=FontStyle.Normal;text.fontSize=size;text.color=CommerceUi.Ink;
            text.alignment=alignment;text.resizeTextForBestFit=false;text.raycastTarget=false;
        }

        private static void StyleShopButton(Button button,CommerceUiTheme theme,bool primary,int size)
        {
            button.transform.Find("Gilded Frame")?.gameObject.SetActive(false);
            button.image.sprite=primary?null:theme.Paper;button.image.type=Image.Type.Simple;
            button.image.color=primary?CommerceUi.Ink:Color.white;
            ShopOutline(button.transform,CommerceUi.Gold,2f);
            var label=button.GetComponentInChildren<Text>(true);ShopText(label,theme.Heading,size,TextAnchor.MiddleCenter);
            label.color=primary?CommerceUi.Paper:CommerceUi.Ink;
        }

        private static void ShopOutline(Transform parent,Color color,float thickness)
        {
            foreach(var spec in new[]{("Top Edge",new Vector2(0,1),Vector2.one),("Bottom Edge",Vector2.zero,new Vector2(1,0)),("Left Edge",Vector2.zero,new Vector2(0,1)),("Right Edge",new Vector2(1,0),Vector2.one)})
            {
                var rect=CommerceUi.Rect(spec.Item1,parent);rect.anchorMin=spec.Item2;rect.anchorMax=spec.Item3;
                rect.sizeDelta=spec.Item2.x==spec.Item3.x?new Vector2(thickness,0):new Vector2(0,thickness);
                var image=rect.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;
            }
        }

        private static void ShopRule(string name,Transform parent,float left,float y,float right,Color color,float thickness)
        {
            var rect=CommerceUi.Rect(name,parent,left,y,right,y);rect.sizeDelta=new Vector2(0,thickness);
            var image=rect.gameObject.AddComponent<Image>();image.color=color;image.raycastTarget=false;
        }

        private static void ShopTitleDivider(Transform parent,string name,float y,CommerceUiTheme theme)
        {
            ShopRule(name+" Left",parent,.32f,y,.478f,CommerceUi.Gold,2f);ShopRule(name+" Right",parent,.522f,y,.68f,CommerceUi.Gold,2f);
            var diamond=CommerceUi.Rect(name+" Diamond",parent,.5f,y,.5f,y);diamond.sizeDelta=new Vector2(15,15);diamond.localEulerAngles=new Vector3(0,0,45);
            var outer=diamond.gameObject.AddComponent<Image>();outer.color=CommerceUi.Gold;outer.raycastTarget=false;
            var inset=CommerceUi.Rect("Inset",diamond,.23f,.23f,.77f,.77f).gameObject.AddComponent<Image>();inset.sprite=theme.Paper;inset.raycastTarget=false;
        }
    }
}
