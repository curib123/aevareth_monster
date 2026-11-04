using UnityEngine;
using UnityEngine.UI;
using Aevareth.Adventure;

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
            if(_item!=null)LayoutInventoryDetails();
        }

        private void LayoutInventoryDetails()
        {
            if(_item==null)return;
            var sheet=_detailTemplate;
            sheet.Find("Detail Artwork").gameObject.SetActive(!_targets&&_item.Icon!=null);
            var prism=sheet.GetComponentInChildren<PrismIconGraphic>(true);
            if(prism!=null)prism.gameObject.SetActive(!_targets&&_item.IsPrism&&_item.Icon==null);
            sheet.Find("Detail Name").GetComponent<Text>().text=_targets?"Choose monster":_item.DisplayName;
            sheet.Find("Inventory Owned Label").gameObject.SetActive(!_targets);
            var guidance=sheet.Find("Battle Item Guidance").GetComponent<Text>();guidance.gameObject.SetActive(!_targets);
            guidance.text=_item.Effect==ItemEffect.Heal?"Choose a monster to restore HP.":"Use during your turn in battle.";
            var close=sheet.Find("Close Inventory Item").GetComponent<Button>();
            close.GetComponentInChildren<Text>().text=_targets?"Back":"Close";
            var slot=(RectTransform)sheet.Find(_targets?"Inventory Target Back Bounds":"Inventory Close Bounds");
            CopyLayoutSlot((RectTransform)close.transform,slot);
            var targets=sheet.Find("Owned Item Targets").GetComponent<ScrollRect>();
            if(_targets)targets.Rebuild(CanvasUpdate.PostLayout);
            if(targets.verticalScrollbar!=null)
                targets.verticalScrollbar.gameObject.SetActive(_targets&&targets.content.rect.height>targets.viewport.rect.height+1f);
        }
    }
}
