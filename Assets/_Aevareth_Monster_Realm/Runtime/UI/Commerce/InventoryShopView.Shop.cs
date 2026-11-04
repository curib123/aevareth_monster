using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class InventoryShopView
    {
        private static void BindShopTilePrice(Button button,int price,string status)
        {
            button.transform.Find("Product Price").GetComponent<Text>().text=price.ToString();
            button.transform.Find("Product State").GetComponent<Text>().text=status;
        }

        private void LayoutShopProducts()
        {
            var products=_list.GetComponentsInChildren<Button>();
            float width=Mathf.Max(1f,(_scroll.viewport.rect.width-_productGap)*.5f);
            float height=width/Mathf.Max(.5f,_shopTileAspect);
            for(int i=0;i<products.Length;i++)
            {
                CommerceUi.GridCell((RectTransform)products[i].transform,i,2,width,height,_productGap);
                if(products[i].name.StartsWith("ShopMonster_",System.StringComparison.Ordinal))
                    FitShopArtwork(products[i].transform.Find("Product Artwork").GetComponent<Image>(),"Product Artwork Bounds",true);
            }
            _list.sizeDelta=new Vector2(0,Mathf.Max(1,Mathf.CeilToInt(products.Length/2f)*(height+_productGap)-_productGap));
            _scroll.Rebuild(CanvasUpdate.PostLayout);
            if(_shopModalSheet!=null&&_shopModalRoot!=null)
            {
                var overlay=(RectTransform)_shopModalRoot.transform;
                PortraitResponsiveLayout.FitPanel(_shopModalSheet,new Rect(Vector2.zero,overlay.rect.size),1f,_shopModalSize,36f);
                if(_monster!=null||_item!=null)FitShopArtwork(_shopModalSheet.Find("Detail Artwork").GetComponent<Image>(),"Detail Artwork Bounds",_monster!=null);
                LayoutShopDescription();
            }
        }

        private void FitShopArtwork(Image artwork,string slotName,bool monster)
        {
            var slot=(monster&&slotName=="Detail Artwork Bounds"?artwork.transform.parent.Find("Monster Artwork Bounds"):null) as RectTransform;
            if(slot==null)slot=artwork.transform.parent.Find(slotName) as RectTransform;
            if(slot==null)return;
            if(!monster)
            {
                CopyShopSlot(artwork.rectTransform,slot);
                return;
            }
            if(artwork.sprite==null)return;
            var parent=(RectTransform)artwork.transform.parent;
            var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(parent,slot);
            var ground=new Vector2(bounds.center.x-parent.rect.xMin,bounds.min.y-parent.rect.yMin);
            MonsterSilhouetteLayout.FitTinted(artwork,artwork.sprite,_theme.VisibleBounds(artwork.sprite),ground,bounds.size,artwork.color);
        }

        private void LayoutShopDescription()
        {
            var slot=_shopModalSheet.Find(_monster!=null?"Monster Description Bounds":"Item Description Bounds") as RectTransform;
            if(slot!=null)CopyShopSlot((RectTransform)_shopModalSheet.Find("Item Effect Scroll"),slot);
        }

        private static void CopyShopSlot(RectTransform rect,RectTransform slot)
        {
            rect.anchorMin=slot.anchorMin;rect.anchorMax=slot.anchorMax;rect.pivot=slot.pivot;
            rect.offsetMin=slot.offsetMin;rect.offsetMax=slot.offsetMax;rect.localScale=Vector3.one;
        }
    }
}
