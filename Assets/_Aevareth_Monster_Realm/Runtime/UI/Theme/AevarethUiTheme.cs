using System;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Shared presentation assets and tokens; contains no gameplay state.</summary>
    [CreateAssetMenu(fileName = "AevarethUiTheme", menuName = "Aevareth/UI Theme")]
    public sealed class AevarethUiTheme : ScriptableObject
    {
        [Serializable]
        public struct NamedSprite
        {
            public string Id;
            public Sprite Sprite;
        }

        [Serializable]
        public struct NamedCue
        {
            public string Id;
            public AudioClip Clip;
        }

        [Serializable]
        public struct NamedColor
        {
            public string Id;
            public Color Color;
        }

        [SerializeField] private NamedSprite[] _sprites = Array.Empty<NamedSprite>();
        [SerializeField] private NamedCue[] _cues = Array.Empty<NamedCue>();
        [SerializeField] private Color _surface = new Color32(0x14, 0x24, 0x3A, 0xFF);
        [SerializeField] private Color _charcoal = new Color32(0x0C, 0x14, 0x22, 0xFF);
        [SerializeField] private Color _gold = new Color32(0xC9, 0xA7, 0x6A, 0xFF);
        [SerializeField] private Color _text = new Color32(0xF3, 0xEC, 0xDD, 0xFF);
        [SerializeField] private Color _muted = new Color32(0xA3, 0xB2, 0xC7, 0xFF);
        [SerializeField, Range(0.8f, 1f)] private float _pressScale = 0.97f;
        [SerializeField, Range(0f, 1f)] private float _motionDuration = 0.14f;
        [SerializeField, Min(1f)] private float _minTouchTarget = 88f;
        [SerializeField, Min(0f)] private float _spacingUnit = 8f;
        [SerializeField, Min(0f)] private float _contentPadding = 32f;
        [SerializeField, Min(1f)] private float _iconSize = 56f;
        [SerializeField, Min(1)] private int _fontBody = 28;
        [SerializeField, Min(1)] private int _fontHeading = 40;
        [SerializeField, Min(1)] private int _fontCaption = 22;
        [SerializeField, Range(0f, 1f)] private float _transitionDuration = 0.22f;
        [SerializeField] private NamedColor[] _elements =
        {
            new NamedColor { Id = "land", Color = new Color(0.61f, 0.94f, 0.23f) },
            new NamedColor { Id = "water", Color = new Color(0.24f, 0.78f, 1f) },
            new NamedColor { Id = "fire", Color = new Color(1f, 0.42f, 0.08f) },
            new NamedColor { Id = "air", Color = new Color(0.64f, 1f, 0.86f) },
            new NamedColor { Id = "electric", Color = new Color(1f, 0.87f, 0.18f) },
            new NamedColor { Id = "ice", Color = new Color(0.61f, 0.92f, 1f) },
            new NamedColor { Id = "light", Color = new Color(1f, 0.91f, 0.62f) },
            new NamedColor { Id = "dark", Color = new Color(0.64f, 0.43f, 0.95f) },
            new NamedColor { Id = "poison", Color = new Color(0.79f, 0.46f, 1f) },
            new NamedColor { Id = "psychic", Color = new Color(1f, 0.46f, 0.79f) },
            new NamedColor { Id = "terra", Color = new Color(.76f, .53f, .27f) },
            new NamedColor { Id = "dragonic", Color = new Color(.24f, .67f, .49f) },
            new NamedColor { Id = "mythic", Color = new Color(.92f, .69f, .78f) },
            new NamedColor { Id = "metal", Color = new Color(.66f, .71f, .78f) },
            new NamedColor { Id = "crystal", Color = new Color(.40f, .50f, .98f) },
            new NamedColor { Id = "wood", Color = new Color(.64f, .36f, .24f) },
            new NamedColor { Id = "glass", Color = new Color(.22f, .76f, .70f) },
            new NamedColor { Id = "hybrid", Color = new Color(.90f, .28f, .42f) },
            new NamedColor { Id = "tech", Color = new Color(.78f, .30f, 1f) }
        };

        public const float ReferenceWidth = 1080f;
        public Color Surface => _surface;
        public Color Charcoal => _charcoal;
        public Color Gold => _gold;
        public Color Text => _text;
        public Color Muted => _muted;
        public float PressScale => Finite(_pressScale) ? Mathf.Clamp(_pressScale, 0.8f, 1f) : 0.97f;
        public float MotionDuration => Finite(_motionDuration) ? Mathf.Clamp(_motionDuration, 0f, 1f) : 0.14f;
        public float MinTouchTarget => Finite(_minTouchTarget) ? Mathf.Max(1f, _minTouchTarget) : 88f;
        public float SpacingUnit => Finite(_spacingUnit) ? Mathf.Max(0f, _spacingUnit) : 8f;
        public float ContentPadding => Finite(_contentPadding) ? Mathf.Max(0f, _contentPadding) : 32f;
        public float IconSize => Finite(_iconSize) ? Mathf.Max(1f, _iconSize) : 56f;
        public int FontBody => Mathf.Clamp(_fontBody, 1, 256);
        public int FontHeading => Mathf.Clamp(_fontHeading, 1, 256);
        public int FontCaption => Mathf.Clamp(_fontCaption, 1, 256);
        public float TransitionDuration => Finite(_transitionDuration) ? Mathf.Clamp(_transitionDuration, 0f, 1f) : 0.22f;

        public Sprite FindSprite(string id)
        {
            if (string.IsNullOrEmpty(id) || _sprites == null) return null;
            for (int i = 0; i < _sprites.Length; i++)
                if (string.Equals(_sprites[i].Id, id, StringComparison.Ordinal)) return _sprites[i].Sprite;
            return null;
        }

        public AudioClip FindCue(string id)
        {
            if (string.IsNullOrEmpty(id) || _cues == null) return null;
            for (int i = 0; i < _cues.Length; i++)
                if (string.Equals(_cues[i].Id, id, StringComparison.Ordinal)) return _cues[i].Clip;
            return null;
        }

        public Color FindElementColor(MapElement element) => FindElementColor(Elements.AssetKey(element));

        public Color FindElementColor(string id)
        {
            if (string.Equals(id, "Grass", StringComparison.OrdinalIgnoreCase)) id = "land";
            if (!string.IsNullOrEmpty(id) && _elements != null)
                for (int i = 0; i < _elements.Length; i++)
                    if (string.Equals(_elements[i].Id, id, StringComparison.OrdinalIgnoreCase)) return _elements[i].Color;
            return Muted;
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
