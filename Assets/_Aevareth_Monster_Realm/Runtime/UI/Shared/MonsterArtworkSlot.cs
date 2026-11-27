using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Remembers an authored art socket independently of the sprite fitted inside it.</summary>
    internal struct MonsterArtworkSlot
    {
        private bool _captured;
        private Vector2 _anchorMin, _anchorMax, _offsetMin, _offsetMax, _pivot;

        public Rect Resolve(RectTransform artwork)
        {
            if (!_captured)
            {
                _anchorMin = artwork.anchorMin; _anchorMax = artwork.anchorMax;
                _offsetMin = artwork.offsetMin; _offsetMax = artwork.offsetMax;
                _pivot = artwork.pivot;
                _captured = true;
            }
            var parent = artwork.parent as RectTransform;
            if (parent == null) return new Rect((Vector2)artwork.localPosition + artwork.rect.min, artwork.rect.size);
            Vector2 min = parent.rect.min + Vector2.Scale(parent.rect.size, _anchorMin) + _offsetMin;
            Vector2 max = parent.rect.min + Vector2.Scale(parent.rect.size, _anchorMax) + _offsetMax;
            return new Rect(min, max - min);
        }

        public void Restore(RectTransform artwork)
        {
            if (!_captured) return;
            artwork.anchorMin = _anchorMin; artwork.anchorMax = _anchorMax;
            artwork.pivot = _pivot;
            artwork.offsetMin = _offsetMin; artwork.offsetMax = _offsetMax;
        }
    }
}
