using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class WorldSelectionView
    {
        private const float AtlasLabelZoom = .42f;
        [SerializeField] private Rect _atlasPreviewBounds = new Rect(23, 1158, 895, 337);
        [SerializeField] private Rect _atlasPrimaryBounds = new Rect(59, 1425, 502, 62);
        [SerializeField] private Rect _atlasSecondaryBounds = new Rect(574, 1425, 306, 62);
        [SerializeField] private Rect _atlasOriginBounds = new Rect(731, 171, 186, 65);
        private bool UsesPresentedAtlas => _atlasOriginButton != null;
        internal bool IsEndlessAtlas => _session?.IsPostgameAdventureActive == true;
        private bool? _atlasLabelsVisible;
        [SerializeField] private RectTransform[] _atlasRegionNames = System.Array.Empty<RectTransform>();

        public void RefreshPresentedAtlasLabels()
        {
            if (!UsesPresentedAtlas || _worldScroll == null || _worldScroll.content == null) return;
            float zoom = _worldScroll.content.localScale.x;
            bool visible = zoom >= AtlasLabelZoom;
            if (_atlasLabelsVisible != visible)
            {
                _atlasLabelsVisible = visible;
                foreach (var node in _nodes) node?.SetAtlasNameVisible(visible);
            }
            float terrainWidth = _worldScroll.content.rect.width;
            float gutter = (_worldScroll.viewport.rect.width - terrainWidth * zoom) * .5f;
            bool overviewLegend = gutter >= 250f && !visible;
            foreach (var label in _atlasRegionNames)
            {
                if (label == null || !(label.parent is RectTransform region)) continue;
                bool show = overviewLegend || visible;
                if (label.gameObject.activeSelf != show) label.gameObject.SetActive(show);
                Vector2 position = overviewLegend ? new Vector2(terrainWidth + gutter * .5f / zoom - region.anchoredPosition.x, 0f) : Vector2.zero;
                if (label.anchoredPosition != position) label.anchoredPosition = position;
                Vector3 scale = Vector3.one * (overviewLegend ? .51f / zoom : 1f);
                if (label.localScale != scale) label.localScale = scale;
            }
        }

        private void ApplyPresentedAtlasChrome(Vector2 size)
        {
            var guide = _chromeGuide.rectTransform;
            GildedLayout.Place(guide, _atlasPreviewBounds, size);
            float width = guide.rect.width, height = guide.rect.height;
            PortraitResponsiveLayout.Place(_title.rectTransform, width * .51f, height * .90f, width * .88f, height * .17f);
            PortraitResponsiveLayout.Place(_status.rectTransform, width * .5f, height * .75f, width * .93f, height * .11f);
            PortraitResponsiveLayout.Place(_description.rectTransform, width * .5f, height * .65f, width * .93f, height * .10f);
            PortraitResponsiveLayout.Place(_discovery.rectTransform, width * .5f, height * .55f, width * .93f, height * .10f);
            float diameter = Mathf.Min(width * .18f, height * .34f);
            for (int i = 0; i < _portraits.Length; i++)
            {
                float x = width * (.10f + i * .20f);
                if (_portraits[i] != null) PortraitResponsiveLayout.Place((RectTransform)_portraits[i].transform.parent,
                    x, height * .47f, diameter, diameter);
                if (i < _names.Length && _names[i] != null)
                    PortraitResponsiveLayout.Place(_names[i].rectTransform, x, height * .263f, width * .185f, height * .07f);
            }

            PlacePresentedAtlasActions(size);
            PlaceAtlasButton(_atlasOriginButton, _atlasOriginBounds, size);
            if (_feedback != null) GildedLayout.Place(_feedback.rectTransform, new Rect(70, _atlasPreviewBounds.y - 36f, 801, 34), size);
            RefreshPresentedAtlasLabels();
        }

        private void PlacePresentedAtlasActions(Vector2 size)
        {
            Rect primary = _atlasPrimaryBounds;
            if (_atlasActivityFilter == null || !_atlasActivityFilter.gameObject.activeSelf)
                primary.x = _atlasPreviewBounds.center.x - primary.width * .5f;
            PlaceAtlasButton(_enterButton, primary, size);
            PlaceAtlasButton(_atlasActivityFilter, _atlasSecondaryBounds, size);
        }

        private static void PlaceAtlasButton(Button button, Rect placement, Vector2 size)
        {
            if (button == null) return;
            GildedLayout.Place((RectTransform)button.transform, placement, size);
            var label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.resizeTextForBestFit = true;
                label.rectTransform.anchorMin = new Vector2(.04f, .05f);
                label.rectTransform.anchorMax = new Vector2(.96f, .95f);
                label.rectTransform.offsetMin = label.rectTransform.offsetMax = Vector2.zero;
            }
        }
    }
}
