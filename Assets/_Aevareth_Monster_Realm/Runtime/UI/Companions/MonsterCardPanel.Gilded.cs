using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class MonsterCardPanel
    {
        [SerializeField] private bool _authoredRecoveryLayout;
        [SerializeField] private bool _gilded, _compactGilded;
        [SerializeField] private bool _authoredCompactIcons;
        [SerializeField, Range(0f, .9f)] private float _compactPortraitBottom = .35f;
        [SerializeField] private bool _commerceCodexGrid;
        [SerializeField] private bool _authoredGridIcons;
        [SerializeField, Range(0f, .9f)] private float _gridPortraitBottom = .24f;
        [SerializeField] private bool _starterCarouselCard;
        [Tooltip("Uniform starter-selection artwork scale about the visible feet.")]
        [SerializeField, Min(.1f)] private float _starterPortraitMagnification = 1.5f;
        [SerializeField] private Text _gildedUnknownSigil;
        private bool _gildedDiscovered = true;
        public bool IsGilded => _gilded;
        private void RefreshGildedVisibility()
        {
            // Binding owns visibility. Responsive layout must not disable graphics during a canvas rebuild.
            bool showBadge = _starterCarouselCard || (!_compactGilded && !_commerceCodexGrid);
            // The starter's elemental sprite already contains a circle. Do not
            // draw the separate ornamental sigil panel behind that same circle.
            GildedActive(_sigil != null ? _sigil.gameObject : null, showBadge && !_starterCarouselCard);
            GildedActive(_sigilGlyph != null ? _sigilGlyph.gameObject : null, showBadge);
            if (_sigilGlyph != null) _sigilGlyph.enabled = _gildedDiscovered && _sigilGlyph.sprite != null;
            GildedActive(_elementGlyph != null ? _elementGlyph.gameObject : null,
                !_starterCarouselCard && (_compactGilded || _commerceCodexGrid) && _gildedDiscovered && _elementGlyph != null && _elementGlyph.sprite != null);
            GildedActive(_gildedUnknownSigil != null ? _gildedUnknownSigil.gameObject : null, !_gildedDiscovered && !_commerceCodexGrid);
            GildedActive(_elementLabel != null ? _elementLabel.gameObject : null, _starterCarouselCard || (!_compactGilded && !_commerceCodexGrid));
            GildedActive(_condition != null ? _condition.gameObject : null,
                (_commerceCodexGrid && _gildedDiscovered || _compactGilded && !_starterCarouselCard) && _condition != null && !string.IsNullOrEmpty(_condition.text));
        }
        private static void GildedActive(GameObject target, bool active)
        { if (target != null && target.activeSelf != active) target.SetActive(active); }
        private void FitGilded(Vector2 size)
        {
            if (size.x <= 0 || size.y <= 0) return;
            _shell.Gilded = _sigil.Gilded = true;
            _shell.Neutral=_sigil.Neutral=!_gildedDiscovered;
            if (_commerceCodexGrid)
            {
                _elementGlyph.color=Color.white;
                if (!_authoredGridIcons) Region(_elementGlyph.rectTransform,.05f,.76f,.22f,.94f);
                if(_portrait!=null&&_portrait.sprite!=null)
                {
                    Rect visible=new Rect(0,0,1,1);
                    for(int i=0;i<_sprites.Length&&i<_visibleRects.Length;i++)if(_sprites[i]==_portrait.sprite){visible=_visibleRects[i];break;}
                    // Use the full width of the Codex art well, leaving the
                    // authored name bar clear below the silhouette's feet.
                    // Readability boosts are capped by the remaining slot size.
                    MonsterSilhouetteLayout.FitTinted(_portrait,_portrait.sprite,visible,
                        new Vector2(size.x*.5f,size.y*_gridPortraitBottom),
                        new Vector2(size.x*.94f,size.y*(.98f-_gridPortraitBottom)),
                        _gildedDiscovered?Color.white:Color.black,MonsterSizeContext.Card, maximumStage: 1);
                }
                return;
            }
            Color ink = new Color(.063f, .173f, .188f);
            _name.color = _elementLabel.color = _healthLabel.color = ink;
            _sigilGlyph.color = Color.white;
            if(_starterCarouselCard)
            {
                Region(_sigilGlyph.rectTransform,.055f,.79f,.24f,.97f);
                Region(_name.rectTransform,.06f,.12f,.94f,.25f);Region(_elementLabel.rectTransform,.06f,.035f,.94f,.12f);
                _name.alignment=_elementLabel.alignment=TextAnchor.MiddleCenter;_name.fontSize=_name.resizeTextMaxSize=44;_elementLabel.fontSize=_elementLabel.resizeTextMaxSize=30;
                if(_portrait!=null&&_portrait.sprite!=null)
                {
                    Rect visible=new Rect(0,0,1,1);for(int i=0;i<_sprites.Length&&i<_visibleRects.Length;i++)if(_sprites[i]==_portrait.sprite){visible=_visibleRects[i];break;}
                    MonsterSilhouetteLayout.FitTinted(_portrait,_portrait.sprite,visible,
                        new Vector2(size.x*.5f,size.y*.26f),
                        new Vector2(size.x*.90f,size.y*.62f)*_starterPortraitMagnification,Color.white,MonsterSizeContext.Card);
                }
                return;
            }
            if (_compactGilded)
            {
                _elementGlyph.color=Color.white;
                if (!_authoredCompactIcons) Region(_elementGlyph.rectTransform,.61f,.68f,.71f,.94f);
                if (!_authoredRecoveryLayout)
                {
                    Region(_name.rectTransform, .055f, .64f, .59f, .93f);
                    Region(_elementLabel.rectTransform, .21f, .46f, .58f, .62f);
                    Region(_condition.rectTransform, .055f, .40f, .59f, .63f);
                    _name.fontSize = _name.resizeTextMaxSize = 42;
                    _name.resizeTextMinSize = 36;
                    _elementLabel.fontSize = _elementLabel.resizeTextMaxSize = 21;
                    _condition.fontSize = _condition.resizeTextMaxSize = 36;
                    _condition.resizeTextMinSize = 34;
                    Region((RectTransform)_healthRoot.transform, .045f, .10f, .955f, .32f);
                    _healthLabel.fontSize = _healthLabel.resizeTextMaxSize = 36;
                    _healthLabel.resizeTextMinSize = 34;
                }
                _condition.color = ink;
            }
            else
            {
                Region(_sigil.rectTransform, .02f, .10f, .28f, .90f);
                Region(_sigilGlyph.rectTransform, .095f, .32f, .205f, .68f);
                Region(_name.rectTransform, .28f, .48f, .64f, .72f);
                Region(_elementLabel.rectTransform, .28f, .28f, .61f, .46f);
                _name.fontSize = _name.resizeTextMaxSize = 37;
                _name.resizeTextMinSize = 19;
                _elementLabel.fontSize = _elementLabel.resizeTextMaxSize = 25;
            }
            _elementLabel.resizeTextMinSize = 18;
            _name.alignment = _elementLabel.alignment = TextAnchor.MiddleLeft;
            if (_portrait == null || _portrait.sprite == null) return;
            Rect bounds = new Rect(0, 0, 1, 1);
            for (int i = 0; i < _sprites.Length && i < _visibleRects.Length; i++)
                if (_sprites[i] == _portrait.sprite) { bounds = _visibleRects[i]; break; }
            if (_compactGilded && _authoredRecoveryLayout)
            {
                Rect card = _rect.rect;
                var well = Rect.MinMaxRect(card.xMin + size.x * .59f, card.yMin + size.y * _compactPortraitBottom,
                    card.xMax - size.x * .025f, card.yMax - size.y * .05f);
                if (MonsterSilhouetteLayout.FitInRect(_portrait, _portrait.sprite, bounds, well, MonsterSizeContext.Card, maximumStage: 1))
                    return;
            }
            MonsterSilhouetteLayout.FitTinted(_portrait, _portrait.sprite, bounds,
                new Vector2(size.x * (_compactGilded ? .79f : .80f), size.y * (_compactGilded ? _compactPortraitBottom : .055f)),
                new Vector2(size.x * (_compactGilded ? .37f : .40f), size.y * (_compactGilded ? .94f - _compactPortraitBottom : .88f)), _gildedDiscovered ? Color.white : Color.black, MonsterSizeContext.Card);
            // The Home art button deliberately shares this image with the portrait fitter.
            if(_portrait.GetComponent<Button>()!=null)_portrait.raycastTarget=true;
        }
        private static void Region(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = new Vector2(left, bottom); rect.anchorMax = new Vector2(right, top);
            rect.offsetMin = rect.offsetMax = Vector2.zero; rect.localScale = Vector3.one;
        }
    }
}
