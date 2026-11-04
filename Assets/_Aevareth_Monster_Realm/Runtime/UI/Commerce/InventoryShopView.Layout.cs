using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class InventoryShopView
    {
        private void LayoutCatalogTiles(float aspect,bool fitMonsters)
        {
            var products=_list.GetComponentsInChildren<Button>();
            float width=Mathf.Max(1f,(_scroll.viewport.rect.width-_productGap)*.5f);
            float height=width/Mathf.Max(.5f,aspect);
            for(int i=0;i<products.Length;i++)
            {
                CommerceUi.GridCell((RectTransform)products[i].transform,i,2,width,height,_productGap);
                if(fitMonsters&&products[i].name.StartsWith("ShopMonster_",System.StringComparison.Ordinal))
                    FitShopArtwork(products[i].transform.Find("Product Artwork").GetComponent<Image>(),"Product Artwork Bounds",true);
            }
            _list.sizeDelta=new Vector2(0,Mathf.Max(1,Mathf.CeilToInt(products.Length/2f)*(height+_productGap)-_productGap));
            _scroll.Rebuild(CanvasUpdate.PostLayout);
        }

        private static void CopyLayoutSlot(RectTransform rect,RectTransform slot)
        {
            rect.anchorMin=slot.anchorMin;rect.anchorMax=slot.anchorMax;rect.pivot=slot.pivot;
            rect.offsetMin=slot.offsetMin;rect.offsetMax=slot.offsetMax;rect.localScale=Vector3.one;
        }
    }
}
