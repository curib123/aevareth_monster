using System;
using System.Linq;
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
        private static bool AuthorInventorySort(InventoryShopView inventory, CommerceUiTheme theme)
        {
            var fields = new SerializedObject(inventory);
            if (fields.FindProperty("_inventorySort").objectReferenceValue != null) return false;
            var title = ((Text)fields.FindProperty("_title").objectReferenceValue).rectTransform;
            CommerceUi.Region(title, .25f, title.anchorMin.y, .75f, title.anchorMax.y);
            var button = DrawAction("Inventory Sort", title.parent, "By name", theme, .76f, .852f, .97f, .903f, 30);
            button.transform.SetSiblingIndex(title.GetSiblingIndex() + 1);
            Feedback(button, "ui_click");
            fields.FindProperty("_inventorySort").objectReferenceValue = button;
            fields.FindProperty("_inventorySortLabel").objectReferenceValue = button.GetComponentInChildren<Text>(true);
            fields.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        [MenuItem("Tools/Aevareth/Project/Author Clean Inventory")]
        public static void AuthorCleanInventory()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();Guard(allowScopedSession:true);
            if(!Application.isBatchMode||!JourneySavePaths.IsTestSession)throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var root=PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var inventory=root.GetComponentsInChildren<InventoryShopView>(true).Single(view=>view.DedicatedShop!=null);
                var fields=new SerializedObject(inventory);
                if(fields.FindProperty("_cleanInventory").boolValue)return;
                var theme=CommerceUiTheme.Load();var page=(RectTransform)fields.FindProperty("_page").objectReferenceValue;
                var sheet=(RectTransform)fields.FindProperty("_detailTemplate").objectReferenceValue;
                var detail=(RectTransform)fields.FindProperty("_detail").objectReferenceValue;
                var overlay=(GameObject)fields.FindProperty("_inventoryModalRoot").objectReferenceValue;
                if(theme==null||page==null||sheet==null||detail==null||overlay==null||sheet.parent!=detail||detail.parent!=overlay.transform)
                    throw new InvalidOperationException("The saved Inventory dialog bindings are incomplete.");
                fields.FindProperty("_cleanInventory").boolValue=true;
                fields.FindProperty("_inventoryTileAspect").floatValue=1.45f;
                fields.FindProperty("_inventoryModalSize").vector2Value=new Vector2(880,1000);
                fields.FindProperty("_productGap").floatValue=24f;
                fields.FindProperty("_listLeft").floatValue=.055f;fields.FindProperty("_listRight").floatValue=.935f;
                fields.FindProperty("_listBottom").floatValue=.14f;fields.FindProperty("_inventoryListTop").floatValue=.80f;
                fields.ApplyModifiedPropertiesWithoutUndo();

                page.Find("Commerce Title Backing")?.gameObject.SetActive(false);
                var title=(Text)fields.FindProperty("_title").objectReferenceValue;
                ShopText(title,theme.Heading,64,TextAnchor.MiddleCenter);title.text="Inventory";
                CommerceUi.Region(title.rectTransform,.10f,.842f,.90f,.902f);ShopTitleDivider(page,"Inventory Title Divider",.834f,theme);
                var background=CommerceUi.Art("Inventory Paper Background",page,theme.Paper,0,.10f,1,.91f);
                background.preserveAspect=false;background.transform.SetAsFirstSibling();
                var panel=((GameObject)fields.FindProperty("_inventoryBackdrop").objectReferenceValue).GetComponent<Image>();
                panel.sprite=theme.Paper;panel.type=Image.Type.Simple;panel.preserveAspect=false;
                CommerceUi.Region(panel.rectTransform,.02f,.124f,.98f,.817f);ShopOutline(panel.transform,CommerceUi.Gold,2f);
                var status=(Text)fields.FindProperty("_status").objectReferenceValue;
                CommerceUi.Region(status.rectTransform,.06f,.103f,.94f,.122f);status.fontSize=24;status.resizeTextMinSize=22;
                var empty=(Text)fields.FindProperty("_empty").objectReferenceValue;
                CommerceUi.Region(empty.rectTransform,.12f,.35f,.88f,.65f);ShopText(empty,theme.Body,32,TextAnchor.MiddleCenter);

                StyleInventoryTile((Button)fields.FindProperty("_productTemplate").objectReferenceValue,theme);
                var scroll=(ScrollRect)fields.FindProperty("_scroll").objectReferenceValue;
                var bar=Object.Instantiate(inventory.DedicatedShop.ListScroll.verticalScrollbar,page,false);bar.name="Inventory Scrollbar";
                scroll.verticalScrollbar=bar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;

                overlay.transform.SetAsLastSibling();overlay.GetComponent<Image>().color=new Color(.025f,.025f,.02f,.62f);
                StyleInventoryDialog(sheet,theme);
                fields.Update();fields.FindProperty("_inventoryModalStatus").objectReferenceValue=sheet.Find("Inventory Modal Status").GetComponent<Text>();
                fields.ApplyModifiedPropertiesWithoutUndo();
                StyleInventoryTarget((Button)fields.FindProperty("_targetTemplate").objectReferenceValue,theme);
                var targetScroll=sheet.Find("Owned Item Targets").GetComponent<ScrollRect>();
                var targetBar=Object.Instantiate(bar,targetScroll.transform,false);targetBar.name="Inventory Target Scrollbar";
                CommerceUi.Region((RectTransform)targetBar.transform,.987f,0,1,1);
                targetScroll.verticalScrollbar=targetBar;targetScroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
                MaximizeInventoryPresentation(inventory);
                if(PrefabUtility.SaveAsPrefabAsset(root,PrefabPath)==null)throw new InvalidOperationException("Could not save the clean Inventory.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
            AssetDatabase.SaveAssets();
        }

        private static void StyleInventoryTile(Button tile,CommerceUiTheme theme)
        {
            StyleInventoryTarget(tile,theme);
            CommerceUi.Region((RectTransform)tile.transform.Find("Product Artwork"),.18f,.45f,.82f,.96f);
            var prism=tile.GetComponentInChildren<PrismIconGraphic>(true);if(prism!=null)CommerceUi.Region((RectTransform)prism.transform,.18f,.45f,.82f,.96f);
            var name=tile.transform.Find("Product Name").GetComponent<Text>();
            CommerceUi.Region(name.rectTransform,.025f,.245f,.975f,.445f);ShopText(name,theme.Heading,36,TextAnchor.MiddleCenter);
            name.fontStyle=FontStyle.Bold;name.resizeTextForBestFit=true;name.resizeTextMinSize=28;name.resizeTextMaxSize=36;
            var count=tile.transform.Find("Product State").GetComponent<Text>();
            CommerceUi.Region(count.rectTransform,.04f,.10f,.96f,.245f);ShopText(count,theme.Body,34,TextAnchor.MiddleCenter);
            count.resizeTextForBestFit=true;count.resizeTextMinSize=28;count.resizeTextMaxSize=34;
        }

        private static void StyleInventoryTarget(Button row,CommerceUiTheme theme)
        {
            row.image.sprite=null;row.image.color=Color.white;row.transform.Find("Gilded Frame")?.gameObject.SetActive(false);
            var colors=row.colors;colors.normalColor=Color.clear;colors.highlightedColor=colors.selectedColor=new Color(.73f,.58f,.33f,.10f);
            colors.pressedColor=new Color(.73f,.58f,.33f,.20f);colors.disabledColor=new Color(.73f,.58f,.33f,.04f);row.colors=colors;
            var label=row.GetComponentsInChildren<Text>(true).FirstOrDefault(text=>text.name=="Label");
            if(label!=null)ShopText(label,theme.Body,32,TextAnchor.MiddleLeft);
            ShopRule("Inventory Row Divider",row.transform,.03f,0,.97f,new Color(.73f,.58f,.33f,.36f),1.5f);
        }

        private static void StyleInventoryDialog(RectTransform sheet,CommerceUiTheme theme)
        {
            sheet.GetComponent<Image>().sprite=theme.Paper;
            var edge=sheet.Find("Gilded Frame")?.GetComponent<Image>();if(edge!=null)edge.pixelsPerUnitMultiplier=6f;
            sheet.Find("Close Selection").gameObject.SetActive(false);
            void Place(string name,float l,float b,float r,float t)=>CommerceUi.Region((RectTransform)sheet.Find(name),l,b,r,t);
            Place("Detail Name",.07f,.89f,.93f,.97f);ShopText(sheet.Find("Detail Name").GetComponent<Text>(),theme.Heading,48,TextAnchor.MiddleCenter);
            ShopTitleDivider(sheet,"Inventory Item Title Divider",.866f,theme);
            Place("Detail Artwork",.25f,.56f,.75f,.83f);
            var prism=sheet.GetComponentInChildren<PrismIconGraphic>(true);if(prism!=null)CommerceUi.Region((RectTransform)prism.transform,.25f,.56f,.75f,.83f);
            Place("Item Effect Scroll",.075f,.40f,.925f,.54f);
            ShopText(sheet.Find("Item Effect Scroll").GetComponentInChildren<Text>(true),theme.Body,32,TextAnchor.UpperLeft);
            var ownedLabel=CommerceUi.Text("Inventory Owned Label",sheet,"Owned",theme,.075f,.30f,.50f,.375f,32);
            ShopText(ownedLabel,theme.Body,32,TextAnchor.MiddleLeft);
            FitInventoryOwnedCount(sheet,theme);
            Place("Battle Item Guidance",.075f,.21f,.925f,.27f);ShopText(sheet.Find("Battle Item Guidance").GetComponent<Text>(),theme.Body,27,TextAnchor.MiddleCenter);
            Place("Choose Item Target",.52f,.043f,.94f,.132f);StyleShopButton(sheet.Find("Choose Item Target").GetComponent<Button>(),theme,true,36);
            var close=CommerceUi.Button("Close Inventory Item",sheet,"Close",theme,.06f,.043f,.48f,.132f,null,false,36);
            StyleShopButton(close,theme,false,36);
            CommerceUi.Rect("Inventory Close Bounds",sheet,.06f,.043f,.48f,.132f);
            CommerceUi.Rect("Inventory Target Back Bounds",sheet,.06f,.043f,.94f,.132f);
            Place("Owned Item Targets",.075f,.205f,.925f,.84f);
            var status=CommerceUi.Text("Inventory Modal Status",sheet,"",theme,.075f,.143f,.925f,.193f,25);
            ShopText(status,theme.Body,25,TextAnchor.MiddleCenter);status.color=new Color(.54f,.16f,.10f);
        }

        [MenuItem("Tools/Aevareth/Project/Fit Clean Inventory Details")]
        public static void FitCleanInventoryDetails()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();Guard(allowScopedSession:true);
            if(!Application.isBatchMode||!JourneySavePaths.IsTestSession)throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var root=PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var inventory=root.GetComponentsInChildren<InventoryShopView>(true).Single(view=>view.DedicatedShop!=null);
                if(!inventory.UsesCleanInventory)throw new InvalidOperationException("Author the clean Inventory first.");
                var fields=new SerializedObject(inventory);FitInventoryOwnedCount((RectTransform)fields.FindProperty("_detailTemplate").objectReferenceValue,CommerceUiTheme.Load());
                if(PrefabUtility.SaveAsPrefabAsset(root,PrefabPath)==null)throw new InvalidOperationException("Could not save the Inventory detail fitting.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }

        private static void FitInventoryOwnedCount(RectTransform sheet,CommerceUiTheme theme)
        {
            var count=sheet.Find("Owned Count").GetComponent<Text>();
            CommerceUi.Region(count.rectTransform,.53f,.275f,.925f,.345f);ShopText(count,theme.Body,36,TextAnchor.MiddleRight);count.fontStyle=FontStyle.Bold;
            var label=sheet.Find("Inventory Owned Label").GetComponent<Text>();
            CommerceUi.Region(label.rectTransform,.075f,.275f,.50f,.345f);label.fontSize=36;label.fontStyle=FontStyle.Bold;
        }

        [MenuItem("Tools/Aevareth/Project/Make Inventory Read Only")]
        public static void MakeInventoryReadOnly()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();Guard(allowScopedSession:true);
            if(!Application.isBatchMode||!JourneySavePaths.IsTestSession)throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var root=PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var inventory=root.GetComponentsInChildren<InventoryShopView>(true).Single(view=>view.DedicatedShop!=null);
                if(!inventory.UsesCleanInventory)throw new InvalidOperationException("Author the clean Inventory first.");
                var fields=new SerializedObject(inventory);
                AuthorReadOnlyInventory((RectTransform)fields.FindProperty("_detailTemplate").objectReferenceValue);
                if(PrefabUtility.SaveAsPrefabAsset(root,PrefabPath)==null)throw new InvalidOperationException("Could not save the read-only Inventory.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }

        private static void AuthorReadOnlyInventory(RectTransform sheet)
        {
            // Retain serialized controls for compatibility, without an Inventory action or target flow.
            foreach(string name in new[]{"Choose Item Target","Battle Item Guidance","Owned Item Targets"})sheet.Find(name).gameObject.SetActive(false);
            CommerceUi.Region((RectTransform)sheet.Find("Inventory Close Bounds"),.06f,.04f,.94f,.135f);
            var close=sheet.Find("Close Inventory Item").GetComponent<Button>();
            CommerceUi.Region((RectTransform)close.transform,.06f,.04f,.94f,.135f);
            close.GetComponentInChildren<Text>(true).text="Close";
        }

        [MenuItem("Tools/Aevareth/Project/Maximize Inventory Space and Text")]
        public static void MaximizeCleanInventory()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();Guard(allowScopedSession:true);
            if(!Application.isBatchMode||!JourneySavePaths.IsTestSession)throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var root=PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var inventory=root.GetComponentsInChildren<InventoryShopView>(true).Single(view=>view.DedicatedShop!=null);
                if(!inventory.UsesCleanInventory)throw new InvalidOperationException("Author the clean Inventory first.");
                MaximizeInventoryPresentation(inventory);
                if(PrefabUtility.SaveAsPrefabAsset(root,PrefabPath)==null)throw new InvalidOperationException("Could not save the Inventory spacing and text.");
            }
            finally{PrefabUtility.UnloadPrefabContents(root);}
        }

        private static void MaximizeInventoryPresentation(InventoryShopView inventory)
        {
            var fields=new SerializedObject(inventory);
            fields.FindProperty("_inventoryTileAspect").floatValue=1.40f;
            fields.FindProperty("_inventoryModalSize").vector2Value=new Vector2(960,1120);
            fields.FindProperty("_productGap").floatValue=16f;
            fields.FindProperty("_listLeft").floatValue=.035f;fields.FindProperty("_listRight").floatValue=.94f;
            fields.FindProperty("_listBottom").floatValue=.136f;fields.FindProperty("_inventoryListTop").floatValue=.815f;
            fields.ApplyModifiedPropertiesWithoutUndo();
            var page=(RectTransform)fields.FindProperty("_page").objectReferenceValue;
            var title=(Text)fields.FindProperty("_title").objectReferenceValue;
            CommerceUi.Region(title.rectTransform,.09f,.85f,.91f,.91f);BoldCommerceText(title,68,60);
            foreach(string suffix in new[]{" Left"," Right"," Diamond"})
            {
                var divider=(RectTransform)page.Find("Inventory Title Divider"+suffix);
                divider.anchorMin=new Vector2(divider.anchorMin.x,.843f);divider.anchorMax=new Vector2(divider.anchorMax.x,.843f);
            }
            CommerceUi.Region((RectTransform)((GameObject)fields.FindProperty("_inventoryBackdrop").objectReferenceValue).transform,.015f,.124f,.985f,.826f);
            var scroll=(ScrollRect)fields.FindProperty("_scroll").objectReferenceValue;
            CommerceUi.Region((RectTransform)scroll.verticalScrollbar.transform,.957f,.136f,.969f,.815f);
            var tile=(Button)fields.FindProperty("_productTemplate").objectReferenceValue;
            CommerceUi.Region((RectTransform)tile.transform.Find("Product Artwork"),.08f,.41f,.92f,.99f);
            var prism=tile.GetComponentInChildren<PrismIconGraphic>(true);if(prism!=null)CommerceUi.Region((RectTransform)prism.transform,.08f,.41f,.92f,.99f);
            var name=tile.transform.Find("Product Name").GetComponent<Text>();CommerceUi.Region(name.rectTransform,.02f,.18f,.98f,.395f);BoldCommerceText(name,42,34);
            var count=tile.transform.Find("Product State").GetComponent<Text>();CommerceUi.Region(count.rectTransform,.04f,.045f,.96f,.18f);BoldCommerceText(count,36,30);

            var sheet=(RectTransform)fields.FindProperty("_detailTemplate").objectReferenceValue;
            void Place(string name,float l,float b,float r,float t)=>CommerceUi.Region((RectTransform)sheet.Find(name),l,b,r,t);
            Place("Detail Name",.06f,.89f,.94f,.975f);BoldCommerceText(sheet.Find("Detail Name").GetComponent<Text>(),56,48);
            Place("Detail Artwork",.10f,.49f,.90f,.84f);
            var detailPrism=sheet.GetComponentInChildren<PrismIconGraphic>(true);if(detailPrism!=null)CommerceUi.Region((RectTransform)detailPrism.transform,.10f,.49f,.90f,.84f);
            Place("Item Effect Scroll",.075f,.365f,.925f,.475f);
            var description=sheet.Find("Item Effect Scroll").GetComponentInChildren<Text>(true);description.fontSize=34;
            FitInventoryOwnedCount(sheet,CommerceUiTheme.Load());
            Place("Battle Item Guidance",.075f,.205f,.925f,.255f);sheet.Find("Battle Item Guidance").GetComponent<Text>().fontSize=30;
            Place("Inventory Modal Status",.075f,.14f,.925f,.195f);BoldCommerceText(sheet.Find("Inventory Modal Status").GetComponent<Text>(),24,20);
            Place("Inventory Close Bounds",.06f,.04f,.48f,.135f);Place("Inventory Target Back Bounds",.06f,.04f,.94f,.135f);
            Place("Close Inventory Item",.06f,.04f,.48f,.135f);Place("Choose Item Target",.52f,.04f,.94f,.135f);
            foreach(string button in new[]{"Close Inventory Item","Choose Item Target"})BoldCommerceText(sheet.Find(button).GetComponentInChildren<Text>(true),40,34);
            Place("Owned Item Targets",.06f,.205f,.94f,.84f);
            var target=(Button)fields.FindProperty("_targetTemplate").objectReferenceValue;
            target.GetComponentInChildren<Text>(true).fontSize=34;
            foreach(var text in inventory.GetComponentsInChildren<Text>(true))text.fontStyle=FontStyle.Bold;
            foreach(var text in sheet.GetComponentsInChildren<Text>(true))text.fontStyle=FontStyle.Bold;
            AuthorReadOnlyInventory(sheet);
        }

        private static void BoldCommerceText(Text text,int maximum,int minimum)
        {
            text.fontSize=maximum;text.fontStyle=FontStyle.Bold;text.resizeTextForBestFit=true;
            text.resizeTextMinSize=minimum;text.resizeTextMaxSize=maximum;
        }
    }
}
