using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Keeps the existing animated UI socket while drawing its canonical art with a SpriteRenderer.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(Image))]
    public sealed class BattleMonsterVisual : BaseMeshEffect
    {
        [SerializeField] private SpriteRenderer _renderer;
        [SerializeField] private bool _flipX;
        [SerializeField] private float _depthOffset = -.02f;
        private Image _image;
        private Color _arenaTint = Color.white;

        public SpriteRenderer Renderer => _renderer;
        public bool FlipX => _flipX;

        /// <summary>Used by explicit authoring; the visual child is never created at runtime.</summary>
        public void ConfigureRenderer(SpriteRenderer renderer)
        {
            _renderer = renderer;
            Synchronize();
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public void SetFacing(bool flipX)
        {
            _flipX = flipX;
            Synchronize();
        }

        public Vector2 FacingPoint(Vector2 canonicalPoint) =>
            _flipX ? new Vector2(1f - canonicalPoint.x, canonicalPoint.y) : canonicalPoint;

        internal void SetArenaTint(Color tint) => _arenaTint = tint;

        /// <summary>Copies presentation state only; gameplay and choreography continue owning the Image socket.</summary>
        public void Synchronize()
        {
            if (_renderer == null) return;
            if (_image == null) _image = GetComponent<Image>();
            Sprite sprite = _image != null ? _image.overrideSprite : null;
            _renderer.enabled = isActiveAndEnabled && _image != null && _image.isActiveAndEnabled && sprite != null;
            if (!_renderer.enabled) return;
            _renderer.sprite = sprite;
            _renderer.flipX = _flipX;
            _renderer.flipY = false;
            Color tint = _image.color;
            tint.r *= _arenaTint.r;
            tint.g *= _arenaTint.g;
            tint.b *= _arenaTint.b;
            tint.a *= _image.canvasRenderer.GetInheritedAlpha();
            _renderer.color = tint;

            RectTransform socket = _image.rectTransform;
            Vector2 pixels = sprite.rect.size;
            Vector2 nativePivot = new Vector2(sprite.pivot.x / pixels.x, sprite.pivot.y / pixels.y);
            Vector2 offset = Vector2.Scale(FacingPoint(nativePivot) - socket.pivot, socket.rect.size);
            Transform visual = _renderer.transform;
            visual.localPosition = new Vector3(offset.x, offset.y, _depthOffset);
            visual.localRotation = Quaternion.identity;
            visual.localScale = new Vector3(socket.rect.width * sprite.pixelsPerUnit / pixels.x,
                socket.rect.height * sprite.pixelsPerUnit / pixels.y, 1f);
        }

        public override void ModifyMesh(VertexHelper vertices)
        {
            // A missing authored renderer leaves the original Image usable. The Image stays
            // enabled for the existing animation, status, capture and skill owners.
            if (IsActive() && _renderer != null) vertices.Clear();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Canvas.willRenderCanvases += Synchronize;
            Synchronize();
        }

        protected override void OnDisable()
        {
            Canvas.willRenderCanvases -= Synchronize;
            if (_renderer != null) _renderer.enabled = false;
            base.OnDisable();
        }

        private void LateUpdate() => Synchronize();
    }
}
