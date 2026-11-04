using UnityEngine;

namespace Aevareth.UI
{
    public sealed partial class InventoryShopView
    {
        private void LayoutInventoryProducts()
        {
            LayoutCatalogTiles(_inventoryTileAspect,false);
            if(_inventoryModalRoot==null)return;
            var overlay=(RectTransform)_inventoryModalRoot.transform;
            PortraitResponsiveLayout.FitPanel(_detail,new Rect(Vector2.zero,overlay.rect.size),1f,_inventoryModalSize,36f);
        }

    }
}
