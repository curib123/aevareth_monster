using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>
    /// Shared, serialized framing for dialogue portraits. Each entry records where a sprite's visible art
    /// sits inside its rectangle (measured once by the explicit Editor tool), so every character is scaled
    /// uniformly from what can actually be seen and kept inside the safe area with comfortable side margins.
    /// Artwork is never stretched, recolored or replaced.
    /// </summary>
    [CreateAssetMenu(menuName = "Aevareth/Dialogue Portrait Layout")]
    public sealed class DialoguePortraitLayout : ScriptableObject
    {
        public const string ResourcePath = "Aevareth/UI/DialoguePortraitLayout";

        [Serializable]
        public struct Entry
        {
            public Sprite Sprite;
            /// <summary>Visible art inside the sprite rectangle, normalized (0..1, origin bottom left).</summary>
            public Rect Visible;
            /// <summary>True when the art runs to the left and right edges (a framed card or a cropped bust).</summary>
            public bool Bleeds;
        }

        [SerializeField] private Entry[] _entries = Array.Empty<Entry>();
        [Header("Slot, in reference pixels at 1080 x 1920")]
        [SerializeField] private Vector2 _maxSize = new Vector2(520f, 700f);
        [SerializeField, Range(.3f, 1f)] private float _maxWidthFraction = .62f;
        [SerializeField, Min(0f)] private float _sideMargin = 36f;
        [SerializeField, Min(0f)] private float _topMargin = 80f;
        [SerializeField, Min(0f)] private float _overlap = 4f;
        [SerializeField, Range(.5f, 1f)] private float _cardScale = .94f;
        private System.Collections.Generic.Dictionary<Sprite, Entry> _lookup;

        public Entry[] Entries { get => _entries; set { _entries = value ?? Array.Empty<Entry>(); _lookup = null; } }
        public Vector2 MaxSize => _maxSize;
        public float SideMargin => _sideMargin;

        public static DialoguePortraitLayout Load() => Resources.Load<DialoguePortraitLayout>(ResourcePath);

        public bool TryGetEntry(Sprite sprite, out Entry entry)
        {
            entry = default;
            if (sprite == null) return false;
            if (_lookup == null)
            {
                _lookup = new System.Collections.Generic.Dictionary<Sprite, Entry>();
                foreach (var item in _entries) if (item.Sprite != null) _lookup[item.Sprite] = item;
            }
            return _lookup.TryGetValue(sprite, out entry);
        }

        /// <summary>
        /// Computes the portrait image rectangle for a bottom-center anchored, bottom-pivot Image.
        /// <paramref name="scale"/> converts reference pixels to canvas units; the available area is the safe
        /// width and the height between the dialogue panel and the top margin, in canvas units.
        /// </summary>
        public void Fit(Sprite sprite, float scale, float safeWidth, float availableHeight, float panelTop,
            out Vector2 size, out Vector2 anchoredPosition)
        {
            Vector2 pixels = sprite != null ? sprite.rect.size : new Vector2(3f, 4f);
            Rect visible = new Rect(0f, 0f, 1f, 1f);
            bool bleeds = false;
            if (TryGetEntry(sprite, out var entry) && entry.Visible.width > .05f && entry.Visible.height > .05f)
            { visible = entry.Visible; bleeds = entry.Bleeds; }

            float slotWidth = Mathf.Min(_maxSize.x * scale, safeWidth * _maxWidthFraction, safeWidth - 2f * _sideMargin * scale);
            float slotHeight = Mathf.Min(_maxSize.y * scale, availableHeight - _topMargin * scale);
            slotWidth = Mathf.Max(slotWidth, 40f * scale);
            slotHeight = Mathf.Max(slotHeight, 40f * scale);
            Vector2 visiblePixels = new Vector2(pixels.x * visible.width, pixels.y * visible.height);
            float factor = Mathf.Min(slotWidth / visiblePixels.x, slotHeight / visiblePixels.y);
            if (bleeds) factor *= _cardScale;
            size = pixels * factor;
            // Centre the visible art on the slot and rest its lower edge on the panel.
            float visibleCenterX = (visible.center.x - .5f) * size.x;
            anchoredPosition = new Vector2(-visibleCenterX, panelTop - _overlap * scale - visible.yMin * size.y);
        }
    }
}
