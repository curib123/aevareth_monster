using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>An authored continent image whose transparent outline is retained when it is sealed.</summary>
    [DisallowMultipleComponent]
    public sealed class AtlasContinent : MonoBehaviour
    {
        [SerializeField] private MapDefinition _map;
        [SerializeField] private Image _artwork;
        [SerializeField] private Color _revealedColor = Color.white;
        [SerializeField] private Color _sealedColor = Color.black;
        private float _floatOffset;

        public MapDefinition Map => _map;
        public Sprite Artwork => _artwork != null ? _artwork.sprite : null;

        public void SetUnlocked(bool unlocked) => SetUnlockProgress(unlocked ? 1f : 0f);

        public void SetUnlockProgress(float progress)
        {
            if (_artwork != null)
                _artwork.color = Color.Lerp(_sealedColor, _revealedColor, Mathf.Clamp01(progress));
        }

        public void SetAtlasFloat(float height)
        {
            if (_artwork == null || Mathf.Approximately(height, _floatOffset)) return;
            _artwork.rectTransform.anchoredPosition += Vector2.up * (height - _floatOffset);
            _floatOffset = height;
        }
    }
}
