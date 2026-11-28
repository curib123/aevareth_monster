using System.Collections;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class InventoryShopView
    {
        [Header("Purchase feedback")]
        [SerializeField, Tooltip("A short burst over the purchased tile after the purchase is saved.")]
        private ProgressionCelebrationGraphic _purchaseEffects;
        [SerializeField, Min(.1f)] private float _purchaseSeconds = .7f;
        [SerializeField, Range(1f, 3f)] private float _purchaseEffectsScale = 1.5f;
        private Coroutine _purchaseMotion;
        private Transform _purchasedTile;

        private void CelebratePurchase(Button tile)
        {
            SettlePurchase();
            if (!Application.isPlaying || tile == null || !tile.isActiveAndEnabled || !isActiveAndEnabled || AevarethUiPreferences.ReducedMotion) return;
            CommerceUi.Reveal(_scroll, tile.gameObject);
            _purchasedTile = tile.transform;
            _purchaseMotion = StartCoroutine(PurchaseMotion((RectTransform)tile.transform));
        }

        /// <summary>The purchased tile lifts once while a small gold burst plays over it; both end at rest.</summary>
        private IEnumerator PurchaseMotion(RectTransform tile)
        {
            if (_purchaseEffects != null)
            {
                var effects = _purchaseEffects.rectTransform;
                effects.gameObject.SetActive(true);
                effects.position = tile.TransformPoint(tile.rect.center);
                float size = Mathf.Max(tile.rect.width, tile.rect.height) * _purchaseEffectsScale;
                effects.sizeDelta = new Vector2(size, size);
            }
            for (float elapsed = 0f; elapsed < _purchaseSeconds; elapsed += Time.unscaledDeltaTime)
            {
                float t = elapsed / _purchaseSeconds;
                tile.localScale = Vector3.one * (1f + .07f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .45f)));
                if (_purchaseEffects != null) _purchaseEffects.SetFrame(MapElement.Light, t, false, false);
                yield return null;
            }
            _purchaseMotion = null;
            SettlePurchase();
        }

        private void SettlePurchase()
        {
            if (_purchaseMotion != null) StopCoroutine(_purchaseMotion);
            _purchaseMotion = null;
            if (_purchasedTile != null) _purchasedTile.localScale = Vector3.one;
            _purchasedTile = null;
            if (_purchaseEffects != null) _purchaseEffects.gameObject.SetActive(false);
        }

        private void BindShopTilePrice(Button button,int price,string status,bool crystals)
        {
            button.transform.Find("Product Price").GetComponent<Text>().text=price.ToString();
            button.transform.Find("Product State").GetComponent<Text>().text=status;
            BindCurrencyIcon(button.transform.Find("Product Coin"),crystals);
        }

        /// <summary>The price icon follows the configured currency; the authored coin socket keeps its styling.</summary>
        private void BindCurrencyIcon(Transform socket,bool crystals)
        {
            var icon=socket!=null?socket.GetComponent<Image>():null;
            Sprite sprite=crystals?_theme?.Crystal:_theme?.Coin;
            if(icon!=null&&sprite!=null)icon.sprite=sprite;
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
