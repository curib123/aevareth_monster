using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class MonsterCardPanel
    {
        [SerializeField] private bool _gilded, _compactGilded;
        [SerializeField] private bool _authoredCompactIcons;
        [SerializeField, Range(0f, .9f)] private float _compactPortraitBottom = .35f;
        [SerializeField] private bool _commerceCodexGrid;
        [SerializeField] private bool _authoredGridIcons;
        [SerializeField, Range(0f, .9f)] private float _gridPortraitBottom = .24f;
        [SerializeField] private bool _starterCarouselCard;
        [SerializeField] private Text _gildedUnknownSigil;
        private bool _gildedDiscovered = true;
        public bool IsGilded => _gilded;
        private void FitGilded(Vector2 size)
        {
            if (size.x <= 0 || size.y <= 0) return;
            _shell.Gilded = _sigil.Gilded = true;
            _shell.Neutral=_sigil.Neutral=!_gildedDiscovered;
            _sigilGlyph.enabled=_gildedDiscovered&&_sigilGlyph.sprite!=null;
            if(_gildedUnknownSigil!=null)_gildedUnknownSigil.gameObject.SetActive(!_gildedDiscovered);
            Color ink = new Color(.063f, .173f, .188f);
            _name.color = _elementLabel.color = _healthLabel.color = ink;
            _sigilGlyph.color = Color.white;
            _elementGlyph.gameObject.SetActive(false);
            if(_starterCarouselCard)
            {
                Region(_sigil.rectTransform,.055f,.79f,.24f,.97f);Region(_sigilGlyph.rectTransform,.10f,.835f,.195f,.93f);
                _condition.gameObject.SetActive(false);_elementLabel.gameObject.SetActive(true);
                Region(_name.rectTransform,.06f,.12f,.94f,.25f);Region(_elementLabel.rectTransform,.06f,.035f,.94f,.12f);
                _name.alignment=_elementLabel.alignment=TextAnchor.MiddleCenter;_name.fontSize=_name.resizeTextMaxSize=44;_elementLabel.fontSize=_elementLabel.resizeTextMaxSize=30;
                if(_portrait!=null&&_portrait.sprite!=null)
                {
                    Rect visible=new Rect(0,0,1,1);for(int i=0;i<_sprites.Length&&i<_visibleRects.Length;i++)if(_sprites[i]==_portrait.sprite){visible=_visibleRects[i];break;}
                    MonsterSilhouetteLayout.FitTinted(_portrait,_portrait.sprite,visible,new Vector2(size.x*.5f,size.y*.27f),new Vector2(size.x*.85f,size.y*.57f),Color.white);
                }
                return;
            }
            if (_compactGilded)
            {
                _sigil.gameObject.SetActive(false);
                _sigilGlyph.gameObject.SetActive(false);
                _elementGlyph.gameObject.SetActive(_gildedDiscovered && _elementGlyph.sprite != null);
                _elementGlyph.color=Color.white;
                if (!_authoredCompactIcons) Region(_elementGlyph.rectTransform,.61f,.68f,.71f,.94f);
                Region(_name.rectTransform, .055f, .64f, .59f, .93f);
                Region(_elementLabel.rectTransform, .21f, .46f, .58f, .62f);
                Region(_condition.rectTransform, .055f, .40f, .59f, .63f);
                _name.fontSize = _name.resizeTextMaxSize = 42;
                _elementLabel.fontSize = _elementLabel.resizeTextMaxSize = 21;
                _condition.fontSize = _condition.resizeTextMaxSize = 36;
                _elementLabel.gameObject.SetActive(false);
                Region((RectTransform)_healthRoot.transform, .045f, .10f, .955f, .32f);
                _healthLabel.fontSize = _healthLabel.resizeTextMaxSize = 36;
                _healthLabel.resizeTextMinSize = 34;
                _condition.color = ink;
            }
            else
            {
                Region(_sigil.rectTransform, .02f, .10f, .28f, .90f);
                Region(_sigilGlyph.rectTransform, .095f, .32f, .205f, .68f);
                Region(_name.rectTransform, .28f, .48f, .64f, .72f);
                Region(_elementLabel.rectTransform, .28f, .28f, .61f, .46f);
                _name.fontSize = _name.resizeTextMaxSize = 37;
                _elementLabel.fontSize = _elementLabel.resizeTextMaxSize = 25;
                _elementLabel.gameObject.SetActive(true);
                _condition.gameObject.SetActive(false);
            }
            if (_commerceCodexGrid)
            {
                _sigil.gameObject.SetActive(false);_sigilGlyph.gameObject.SetActive(false);
                _elementGlyph.gameObject.SetActive(_gildedDiscovered && _elementGlyph.sprite != null);
                _elementGlyph.color=Color.white;
                if (!_authoredGridIcons) Region(_elementGlyph.rectTransform,.05f,.76f,.22f,.94f);
                if(_gildedUnknownSigil!=null)_gildedUnknownSigil.gameObject.SetActive(false);
                _elementLabel.gameObject.SetActive(false);_condition.gameObject.SetActive(false);
                _name.alignment=TextAnchor.MiddleCenter;Region(_name.rectTransform,.05f,.075f,.95f,.235f);
                _name.fontSize=_name.resizeTextMaxSize=32;_name.resizeTextMinSize=22;
                if(_portrait!=null&&_portrait.sprite!=null)
                {
                    Rect visible=new Rect(0,0,1,1);
                    for(int i=0;i<_sprites.Length&&i<_visibleRects.Length;i++)if(_sprites[i]==_portrait.sprite){visible=_visibleRects[i];break;}
                    MonsterSilhouetteLayout.FitTinted(_portrait,_portrait.sprite,visible,new Vector2(size.x*.5f,size.y*_gridPortraitBottom),new Vector2(size.x*.86f,size.y*(.94f-_gridPortraitBottom)),_gildedDiscovered?Color.white:Color.black);
                }
                return;
            }
            _name.resizeTextMinSize = _compactGilded ? 36 : 19; _elementLabel.resizeTextMinSize = 18;
            if (_compactGilded) _condition.resizeTextMinSize = 34;
            _name.alignment = _elementLabel.alignment = TextAnchor.MiddleLeft;
            if (_portrait == null || _portrait.sprite == null) return;
            Rect bounds = new Rect(0, 0, 1, 1);
            for (int i = 0; i < _sprites.Length && i < _visibleRects.Length; i++)
                if (_sprites[i] == _portrait.sprite) { bounds = _visibleRects[i]; break; }
            MonsterSilhouetteLayout.FitTinted(_portrait, _portrait.sprite, bounds,
                new Vector2(size.x * (_compactGilded ? .79f : .80f), size.y * (_compactGilded ? _compactPortraitBottom : .055f)),
                new Vector2(size.x * (_compactGilded ? .37f : .40f), size.y * (_compactGilded ? .94f - _compactPortraitBottom : .88f)), _gildedDiscovered ? Color.white : Color.black);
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
