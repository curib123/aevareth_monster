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

        public MapDefinition Map => _map;
        public Sprite Artwork => _artwork != null ? _artwork.sprite : null;

        public void SetUnlocked(bool unlocked) => SetUnlockProgress(unlocked ? 1f : 0f);

        public void SetUnlockProgress(float progress)
        {
            if (_artwork != null)
                _artwork.color = Color.Lerp(Color.black, _revealedColor, Mathf.Clamp01(progress));
        }
    }
}
