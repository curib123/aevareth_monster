using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class WorldSelectionView
    {
        [SerializeField] private UnityEngine.UI.Image _gildedGuideGlyph;
        [SerializeField] private Sprite[] _gildedElements;
        [SerializeField] private Sprite[] _gildedGuideSprites;
        [SerializeField] private Rect[] _gildedGuideRects;
        [SerializeField] private Button[] _gildedDestinations=System.Array.Empty<Button>();
        [SerializeField] private Button _gildedProfileButton,_gildedSettingsButton;
        [SerializeField] private Button _gildedBagButton;
        [SerializeField] private Button _gildedShopButton;
        [SerializeField] private Button _realmJournalButton;
        [SerializeField] private RectTransform _gildedHeader;
        [SerializeField] private float _atlasMapTop = 152f;
        private static void GildedLink(Button button,Selectable left,Selectable right,Selectable up,Selectable down)
        {if(button!=null)button.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnLeft=left,selectOnRight=right,selectOnUp=up,selectOnDown=down};}
        private void ConfigureGildedNavigation()
        {
            if(!_gilded||_gildedDestinations.Length!=3)return;
            Button first=GetNode(_inspected!=null?_inspected:_current)?.Button;
            if(first==null&&_nodes.Length>0)first=_nodes[0].Button;
            Button action = _enterButton != null && _enterButton.isActiveAndEnabled && _enterButton.interactable ? _enterButton : null;
            Button secondary = _atlasActivityFilter != null && _atlasActivityFilter.isActiveAndEnabled && _atlasActivityFilter.interactable
                ? _atlasActivityFilter : null;
            foreach(var node in _nodes)
            {
                if(node==null||node.Button==null)continue;var nav=node.Button.navigation;nav.mode=Navigation.Mode.Explicit;
                if(nav.selectOnLeft==null)nav.selectOnLeft=_gildedDestinations[0];
                if(nav.selectOnRight==null)nav.selectOnRight=_gildedDestinations[2];
                if (nav.selectOnDown == _enterButton || nav.selectOnDown == null || !UsesPresentedAtlas && action != null && node.Map == _inspected)
                    nav.selectOnDown = action != null && node.Map == _inspected ? action : _gildedDestinations[1];
                if(nav.selectOnUp==null)nav.selectOnUp=_recenterButton!=null?_recenterButton:_gildedSettingsButton;node.Button.navigation=nav;
            }
            Selectable upper=action != null ? action : first;
            for(int i=0;i<3;i++)GildedLink(_gildedDestinations[i],_gildedDestinations[(i+2)%3],_gildedDestinations[(i+1)%3],upper,first);
            GildedLink(action, _gildedDestinations[0], secondary ?? _gildedDestinations[2], first, _gildedDestinations[1]);
            GildedLink(secondary, action ?? _gildedDestinations[0], _gildedDestinations[2], first, _gildedDestinations[1]);
            GildedLink(_recenterButton,_gildedProfileButton,_gildedSettingsButton,_gildedSettingsButton,first);
            GildedLink(_gildedProfileButton,_gildedDestinations[0],_gildedBagButton!=null?_gildedBagButton:_gildedSettingsButton,_gildedDestinations[0],first);
            GildedLink(_gildedBagButton,_gildedProfileButton,_gildedShopButton!=null?_gildedShopButton:_gildedSettingsButton,_gildedDestinations[0],first);
            GildedLink(_gildedShopButton,_gildedBagButton!=null?_gildedBagButton:_gildedProfileButton,_gildedSettingsButton,_gildedDestinations[1],first);
            Button hub = _atlasOriginButton != null && _atlasOriginButton.gameObject.activeSelf ? _atlasOriginButton : null;
            GildedLink(_gildedSettingsButton,_gildedShopButton!=null?_gildedShopButton:(_gildedBagButton!=null?_gildedBagButton:_gildedProfileButton),hub??_recenterButton??first,_gildedDestinations[2],first);
            GildedLink(hub, first, _gildedSettingsButton, _gildedSettingsButton, first);
        }
        private void FitGildedGuidePortraits()
        {
            // World Selection has five small discovery wells. Use their full
            // portrait area instead of the generic small-card / legacy art slot,
            // which reduced the stage-one silhouettes to only a few pixels.
            for (int index = 0; index < _portraits.Length; index++)
            {
                var image = _portraits[index];
                if (image == null || image.sprite == null) continue;
                Rect bounds = new Rect(0f, 0f, 1f, 1f);
                if (_gildedGuideSprites != null && _gildedGuideRects != null)
                    for (int i = 0; i < Mathf.Min(_gildedGuideSprites.Length, _gildedGuideRects.Length); i++)
                        if (_gildedGuideSprites[i] == image.sprite) { bounds = _gildedGuideRects[i]; break; }
                if (!(image.transform.parent is RectTransform well)) continue;
                Vector2 size = well.rect.size;
                if (size.x <= 0f || size.y <= 0f) continue;
                MonsterSilhouetteLayout.FitTinted(
                    image, image.sprite, bounds, new Vector2(size.x * .5f, size.y * .075f),
                    new Vector2(size.x * .94f, size.y * .88f),
                    image.color, MonsterSizeContext.Card);
            }
        }
        private void ApplyGildedAtlasLayout(Vector2 size, bool preserveCenter, Vector2 inspectedPoint)
        {
            _gildedLayout?.ApplyLayout();
            if (_chromeHeader != null)
            {
                PlaceNamed(_chromeHeader, "World Selection Heading", size.x * .5f, size.y * (1 - 228f / 1672f), size.x * .57f, 74);
            }
            float bottom = size.y * (1 - (UsesPresentedAtlas ? _atlasPreviewBounds.y : 1200f) / 1672f);
            float mapTop = UsesPresentedAtlas && IsEndlessAtlas ? Mathf.Max(_atlasMapTop, _atlasOriginBounds.yMax + 12f) : _atlasMapTop;
            float top = size.y * (1 - mapTop / 1672f);
            if (_worldScroll != null)
            {
                PortraitResponsiveLayout.Place((RectTransform)_worldScroll.transform, size.x * .5f, (bottom + top) * .5f, size.x, top - bottom);
                var terrain = _worldScroll.content.rect.size;
                ApplyAtlasLayoutZoom(Mathf.Max(.75f, Mathf.Max(size.x / terrain.x, (top - bottom) / terrain.y)), preserveCenter);
            }
            if (UsesPresentedAtlas) ApplyPresentedAtlasChrome(size);
            else if (_chromeGuide != null)
            {
                var guide = _chromeGuide.rectTransform;
                GildedLayout.Place(guide, new Rect(25, 1200, 891, 268), size);
                float w = guide.rect.width, h = guide.rect.height;
                PortraitResponsiveLayout.Place(_title.rectTransform, w * .5f, h * .89f, w * .9f, h * .18f);
                if (_status != null)
                {
                    _status.gameObject.SetActive(true);
                    _status.color = CommerceUi.Ink;
                    _status.fontSize = _status.resizeTextMaxSize = 26;
                    _status.resizeTextMinSize = 24;
                    PortraitResponsiveLayout.Place(_status.rectTransform, w * .5f, h * .75f, w * .9f, h * .12f);
                }
                if (_gildedGuideGlyph != null)
                    CommerceUi.Region(_gildedGuideGlyph.rectTransform, .035f, .70f, .15f, .97f);
                float diameter = Mathf.Min(w * .18f, h * .60f);
                for (int i = 0; i < _portraits.Length; i++)
                    if (_portraits[i] != null) PortraitResponsiveLayout.Place((RectTransform)_portraits[i].transform.parent,
                        w * (.10f + i * .20f), h * .34f, diameter, diameter);
            }
            if (!UsesPresentedAtlas)
            {
                GildedLayout.Place(_enterButton != null ? (RectTransform)_enterButton.transform : null, new Rect(62, 1366, 817, 94), size);
                GildedLayout.Place(_recenterButton != null ? (RectTransform)_recenterButton.transform : null, new Rect(795, 174, 126, 126), size);
                if (_feedback != null) GildedLayout.Place(_feedback.rectTransform, new Rect(65, 1470, 810, 30), size);
            }
            if (_gildedDock != null) GildedLayout.Place(_gildedDock, new Rect(0, 1504, 941, 168), size);
            _lastLayoutSize = size;
            FitGildedGuidePortraits();
            if (_worldScroll != null && _worldScroll.content != null && _worldScroll.viewport != null)
            {
                _worldScroll.viewport.ForceUpdateRectTransforms();
                SetCameraOffset(preserveCenter ? _worldScroll.viewport.rect.size * .5f - inspectedPoint * _worldScroll.content.localScale.x : _worldScroll.content.anchoredPosition);
            }
        }
    }
}
