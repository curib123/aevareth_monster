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
            LayoutCatalogTiles(_shopTileAspect,true);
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
                CopyLayoutSlot(artwork.rectTransform,slot);
                return;
            }
            if(artwork.sprite==null)return;
            var parent=(RectTransform)artwork.transform.parent;
            var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(parent,slot);
            var ground=new Vector2(bounds.center.x-parent.rect.xMin,bounds.min.y-parent.rect.yMin);
            MonsterSilhouetteLayout.FitTinted(artwork,artwork.sprite,_theme.VisibleBounds(artwork.sprite),ground,bounds.size,artwork.color,MonsterSizeContext.Shop);
        }

        private void LayoutShopDescription()
        {
            var slot=_shopModalSheet.Find(_monster!=null?"Monster Description Bounds":"Item Description Bounds") as RectTransform;
            if(slot!=null)CopyLayoutSlot((RectTransform)_shopModalSheet.Find("Item Effect Scroll"),slot);
        }
    }
}
