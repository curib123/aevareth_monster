using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>
    /// Presentation only: draws a sleeping monster as a dark silhouette whose original colours rise from the bottom of its
    /// visible body to its top as its real HP recovers. It writes per-vertex recovery data for the shared
    /// "Aevareth/UI/Monster Recovery Reveal" material, so every portrait shares one material, keeps batching, follows the
    /// portrait's rotation and needs no extra textures. With no sleep amount it restores the Image's default material.
    /// The owning view supplies the values; HP, sleep and recovery stay with WorldSession.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Image))]
    public sealed class MonsterRecoveryReveal : BaseMeshEffect
    {
        [Tooltip("The shared recovery material (Aevareth/UI/Monster Recovery Reveal). Never instanced per portrait.")]
        [SerializeField] private Material _material;
        private Rect _visible = new Rect(0f, 0f, 1f, 1f);
        private float _amount, _reveal = 1f, _pulse;
        private bool _warned;

        public Material SharedMaterial => _material;
        public float Amount => _amount;
        public float Reveal => _reveal;
        public float Pulse => _pulse;
        public Rect VisibleBounds => _visible;
        /// <summary>True while the recovery material is drawing this portrait.</summary>
        public bool IsRevealing => graphic != null && _material != null && graphic.material == _material;

        public void Configure(Material material) { _material = material; ApplyMaterial(); }

        /// <param name="amount">0 shows the original artwork; 1 the full sleeping silhouette.</param>
        /// <param name="reveal">Recovered share of HP (current / maximum), already smoothed by the owner.</param>
        /// <param name="pulse">Brief boundary brightening for a recovery event.</param>
        /// <param name="visible">The sprite's visible body in normalized sprite coordinates (not its transparent padding).</param>
        public void Present(float amount, float reveal, float pulse, Rect visible)
        {
            amount = Mathf.Clamp01(amount); reveal = Mathf.Clamp01(reveal); pulse = Mathf.Clamp01(pulse);
            if (!(visible.width > 0f && visible.height > 0f)) visible = new Rect(0f, 0f, 1f, 1f);
            bool changed = Mathf.Abs(amount - _amount) > .0005f || Mathf.Abs(reveal - _reveal) > .0005f ||
                Mathf.Abs(pulse - _pulse) > .002f || visible != _visible;
            _amount = amount; _reveal = reveal; _pulse = pulse; _visible = visible;
            ApplyMaterial();
            if (changed && graphic != null) graphic.SetVerticesDirty();
        }

        /// <summary>Back to the original artwork immediately (disable, pooling and cancelled transitions).</summary>
        public void Clear() => Present(0f, 1f, 0f, _visible);

        protected override void OnEnable() { base.OnEnable(); ApplyMaterial(); }

        protected override void OnDisable()
        {
            if (graphic != null && _material != null && graphic.material == _material) graphic.material = null;
            base.OnDisable();
        }

        private void ApplyMaterial()
        {
            if (graphic == null) return;
            bool wanted = _amount > .0005f && _material != null && isActiveAndEnabled && CanvasCarriesRecoveryData();
            if (wanted && graphic.material != _material) graphic.material = _material;
            else if (!wanted && _material != null && graphic.material == _material) graphic.material = null;
        }

        private bool CanvasCarriesRecoveryData()
        {
            var canvas = graphic.canvas;
            if (canvas == null || (canvas.additionalShaderChannels & AdditionalCanvasShaderChannels.TexCoord1) != 0) return true;
            if (!_warned) { _warned = true; Debug.LogWarning("Enable TexCoord1 on this canvas's additional shader channels to show the recovery reveal.", this); }
            return false;
        }

        public override void ModifyMesh(VertexHelper vertices)
        {
            if (!IsActive() || vertices.currentVertCount == 0) return;
            var image = graphic as Image;
            Sprite sprite = image != null ? image.overrideSprite : null;
            Vector4 outer = sprite != null ? DataUtility.GetOuterUV(sprite) : new Vector4(0f, 0f, 1f, 1f);
            float spriteBottom = outer.y, spriteHeight = Mathf.Max(1e-5f, outer.w - outer.y);
            // A packed atlas may trim transparent borders: map the packed texture rect back into the full sprite rect,
            // the space the visible bounds are measured in.
            float innerBottom = 0f, innerHeight = 1f;
            if (sprite != null && sprite.rect.height > 0f)
            {
                Vector4 padding = DataUtility.GetPadding(sprite);
                innerBottom = padding.y / sprite.rect.height;
                innerHeight = Mathf.Max(1e-5f, (sprite.rect.height - padding.y - padding.w) / sprite.rect.height);
            }
            float visibleHeight = Mathf.Max(1e-4f, _visible.height);
            var vertex = new UIVertex();
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                vertices.PopulateUIVertex(ref vertex, i);
                float spriteY = innerBottom + (vertex.uv0.y - spriteBottom) / spriteHeight * innerHeight;
                float height = (spriteY - _visible.yMin) / visibleHeight;
                vertex.uv1 = new Vector4(height, _reveal, _pulse, _amount);
                vertices.SetUIVertex(vertex, i);
            }
        }
    }
}
