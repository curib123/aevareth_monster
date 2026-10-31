using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
namespace Aevareth.Tests.EditMode
{
    public sealed class EditorFirstCommerceTests
    {
        [Test]
        public void AuthoredChevronDirectionSurvivesSerialization()
        {
            var root=new GameObject("Chevron serialization test",typeof(RectTransform));
            try
            {
                var glyph=root.AddComponent<StarterChevronGraphic>();glyph.PointsRight=true;
                string serialized=JsonUtility.ToJson(glyph);glyph.PointsRight=false;JsonUtility.FromJsonOverwrite(serialized,glyph);
                Assert.IsTrue(glyph.PointsRight);
                Assert.AreEqual("StarterChevronGraphic",UnityEditor.MonoScript.FromMonoBehaviour(glyph).name);
            }
            finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void RepeatedTrainingAuthoringPreservesDesignerTypographyAndSurface()
        {
            var root=new GameObject("Training author preservation test",typeof(RectTransform));
            try
            {
                var view=CompanionTrainingBuilder.Build((RectTransform)root.transform);
                typeof(CompanionTrainingView).GetField("_commercePresentation",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,true);
                foreach(string field in new[]{"_commerceHeader","_commerceDock"})
                {
                    var chrome=new GameObject(field,typeof(RectTransform));chrome.transform.SetParent(root.transform,false);
                    typeof(CompanionTrainingView).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,(RectTransform)chrome.transform);
                }
                view.AuthorCommercePresentation();
                var title=(Text)Field(view,"_title");var panel=(RectTransform)Field(view,"_panel");
                title.fontSize=31;title.color=Color.magenta;panel.GetComponent<Image>().color=Color.cyan;
                int count=root.GetComponentsInChildren<Transform>(true).Length;
                view.AuthorCommercePresentation();view.AuthorTrainingStyle();
                Assert.AreEqual(31,title.fontSize);Assert.AreEqual(Color.magenta,title.color);Assert.AreEqual(Color.cyan,panel.GetComponent<Image>().color);
                Assert.AreEqual(count,root.GetComponentsInChildren<Transform>(true).Length);
            }
            finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void RuntimeTrainingRefreshPreservesAuthoredTypographyAndSurface()
        {
            var root=new GameObject("Training style preservation test",typeof(RectTransform));
            try
            {
                var view=CompanionTrainingBuilder.Build((RectTransform)root.transform);
                typeof(CompanionTrainingView).GetField("_commercePresentation",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(view,true);
                var title=(Text)Field(view,"_title");var panel=(RectTransform)Field(view,"_panel");
                title.fontSize=31;title.alignment=TextAnchor.LowerLeft;title.color=Color.magenta;
                panel.GetComponent<Image>().color=Color.cyan;
                typeof(CompanionTrainingView).GetMethod("ApplyCommerceTraining",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,null);
                Assert.AreEqual(31,title.fontSize);Assert.AreEqual(TextAnchor.LowerLeft,title.alignment);Assert.AreEqual(Color.magenta,title.color);
                Assert.AreEqual(Color.cyan,panel.GetComponent<Image>().color);
            }
            finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void SwitchingCommerceTrainingTabsPreservesAuthoredImageTints()
        {
            var root=new GameObject("Training tab preservation test",typeof(RectTransform));
            try
            {
                var view=CompanionTrainingBuilder.Build((RectTransform)root.transform);
                var type=typeof(CompanionTrainingView);var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                type.GetField("_commercePresentation",flags).SetValue(view,true);
                // Layout is tested elsewhere; isolate the tab-state refresh here.
                type.GetField("_panel",flags).SetValue(view,null);
                var theme=CommerceUiTheme.Load();Assert.NotNull(theme);
                type.GetField("_commerceSelectedTab",flags).SetValue(view,theme.Primary);
                type.GetField("_commerceIdleTab",flags).SetValue(view,theme.Paper);
                var growth=(Button)Field(view,"_growthTab");var skills=(Button)Field(view,"_skillsTab");
                growth.image.color=Color.magenta;skills.image.color=Color.cyan;
                var show=type.GetMethod("ShowTab",flags);show.Invoke(view,new object[]{true});
                Assert.AreSame(theme.Paper,growth.image.sprite);Assert.AreSame(theme.Primary,skills.image.sprite);
                Assert.AreEqual(Color.magenta,growth.image.color);Assert.AreEqual(Color.cyan,skills.image.color);
                show.Invoke(view,new object[]{false});
                Assert.AreSame(theme.Primary,growth.image.sprite);Assert.AreSame(theme.Paper,skills.image.sprite);
                Assert.AreEqual(Color.magenta,growth.image.color);Assert.AreEqual(Color.cyan,skills.image.color);
            }
            finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void AuthoredInventoryTemplatesAreBoundAndAuthoringIsIdempotent()
        {
            var root=new GameObject("Commerce authoring test",typeof(RectTransform));
            try
            {
                var view=root.AddComponent<InventoryShopView>();view.Author(CommerceUiTheme.Load());
                int count=root.GetComponentsInChildren<Transform>(true).Length;
                view.Author(CommerceUiTheme.Load());Assert.AreEqual(count,root.GetComponentsInChildren<Transform>(true).Length);
                var product=(Button)Field(view,"_productTemplate");var detail=(RectTransform)Field(view,"_detailTemplate");
                Assert.NotNull(product.GetComponentInChildren<PrismIconGraphic>(true));
                Assert.NotNull(detail.Find("Confirm Purchase"));Assert.NotNull(detail.Find("Choose Item Target"));
                Assert.NotNull(detail.Find("Owned Item Targets").GetComponent<ScrollRect>().content);
                Assert.IsFalse(product.gameObject.activeInHierarchy);
                var clone=Object.Instantiate(product,root.transform);clone.gameObject.SetActive(true);
                Assert.AreNotSame(product.GetComponentInChildren<PrismIconGraphic>(true),clone.GetComponentInChildren<PrismIconGraphic>(true));
            }
            finally{Object.DestroyImmediate(root);}
        }
        [Test]
        public void ItemArtworkBindsAndEnablesTheAuthoredEmptyImageWithoutSaving()
        {
            var root=new GameObject("Commerce artwork test",typeof(RectTransform));
            var catalog=CommerceCatalog.CreateDefaults();var texture=new Texture2D(2,2);var sprite=Sprite.Create(texture,new Rect(0,0,2,2),Vector2.one*.5f);
            string path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"commerce-bind-"+System.Guid.NewGuid().ToString("N")+".json");
            try
            {
                var item=catalog.Items[0];item.Icon=sprite;
                var view=root.AddComponent<InventoryShopView>();view.Author(CommerceUiTheme.Load());
                view.Open(new WorldSession(path),"leafkit",System.Array.Empty<MonsterDefinition>(),System.Array.Empty<MapDefinition>(),catalog,CommerceUiTheme.Load(),null);
                view.ShowShop(true);view.SelectItem(item);
                var list=view.ListScroll.content.Find("CommerceItem_"+item.Id);
                var product=list.Find("Product Artwork").GetComponent<Image>();Assert.IsTrue(product.enabled);Assert.AreSame(sprite,product.sprite);
                var detail=(RectTransform)Field(view,"_detail");var image=detail.Find("Commerce Detail/Detail Artwork").GetComponent<Image>();
                Assert.IsTrue(image.enabled);Assert.AreSame(sprite,image.sprite);Assert.IsFalse(System.IO.File.Exists(path));
            }
            finally{Object.DestroyImmediate(root);Object.DestroyImmediate(catalog);Object.DestroyImmediate(sprite);Object.DestroyImmediate(texture);if(System.IO.File.Exists(path))System.IO.File.Delete(path);}
        }
        [Test]
        public void ChangingAuthoredPrismElementOnlyBindsExistingGlyph()
        {
            var root=new GameObject("Prism binding test",typeof(RectTransform));
            try
            {
                var prism=PrismIconGraphic.Author(root.transform,0,0,1,1);
                int count=prism.GetComponentsInChildren<Transform>(true).Length;
                foreach(MapElement element in System.Enum.GetValues(typeof(MapElement)))prism.Element=element;
                prism.gameObject.SetActive(false);prism.gameObject.SetActive(true);
                Assert.AreEqual(count,prism.GetComponentsInChildren<Transform>(true).Length);
                Assert.AreEqual(prism.Element,prism.GetComponentInChildren<MapElementGraphic>(true).Element);
            }
            finally{Object.DestroyImmediate(root);}
        }
        private static object Field(object target,string name)=>target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);
    }
}
