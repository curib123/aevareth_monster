using UnityEngine;

namespace Aevareth.UI
{
    public sealed partial class MonsterCodexView
    {
        private void LayoutGildedLibrary(Vector2 size)
        {
            var root = (RectTransform)_library.transform;
            root.GetComponent<GildedLayout>()?.ApplyLayout();
            float width = size.x, height = size.y;
            if (_progressFill != null) _progressFill.parent.gameObject.SetActive(false);
            if (_resultLabel != null) _resultLabel.gameObject.SetActive(false);
            float bottom = height * (1 - 1498f / 1672f);
            float top = height * (1 - (_filtersOpen ? 600f : 488f) / 1672f);
            PortraitResponsiveLayout.Place((RectTransform)_monsterScroll.transform, width * .5f, (top + bottom) * .5f, width * .91f, top - bottom);
            PortraitResponsiveLayout.Place(_empty.rectTransform, width * .5f, (top + bottom) * .5f, width * .82f, 220f);
            float cardWidth = width * .895f, cardHeight = cardWidth * .302f, gap = 24f;
            SetContentSize(_monsterScroll.content, Mathf.Max(0, _results.Count * (cardHeight + gap) - gap));
            for (int i = 0; i < _cards.Length; i++)
                if (_cards[i] != null && _cards[i].gameObject.activeSelf)
                { PlaceTop((RectTransform)_cards[i].transform, cardWidth * .5f, i * (cardHeight + gap), cardWidth, cardHeight); _cards[i].FitPortrait(); }
            if (_filterPanel != null)
            {
                float inner = width * .88f, half = (inner - 18) * .5f;
                GildedLayout.Place((RectTransform)_filterPanel.transform, new Rect(52, 485, 837, 90), size);
                CodexPlace((RectTransform)_filterPanel.transform, "CodexElementFilter", half * .5f, 45, half, 90);
                CodexPlace((RectTransform)_filterPanel.transform, "CodexDiscoveryFilter", inner - half * .5f, 45, half, 90);
            }
        }
    }
}
