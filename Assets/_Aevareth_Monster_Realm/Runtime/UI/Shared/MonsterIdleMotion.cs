using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Gently breathes an authored monster Image without changing its layout transform.</summary>
    [RequireComponent(typeof(Image))]
    [DisallowMultipleComponent]
    public sealed class MonsterIdleMotion : BaseMeshEffect
    {
        [SerializeField, Range(0f, .06f)] private float _amplitude = .012f;
        [SerializeField, Min(0f)] private float _cyclesPerSecond = .25f;
        [SerializeField, Range(10f, 60f)] private float _samplesPerSecond = 30f;
        [SerializeField] private float _phase;

        private bool _motionEnabled = true;
        private bool _reducedMotion;
        private bool _wasAnimating;
        private float _nextSample;
        private Image _image;
        private MonsterStageSizing _sizing;

        /// <summary>Pauses the idle for pooled content or another presentation without changing the Image.</summary>
        public void SetMotionEnabled(bool enabled)
        {
            if (_motionEnabled == enabled) return;
            _motionEnabled = enabled;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        /// <summary>Returns a subtle breathing scale that other animation owners can sample.</summary>
        public static Vector3 SampleScale(float time, float cyclesPerSecond, float amplitude, float phase, bool reducedMotion)
        {
            if (reducedMotion) return Vector3.one;
            float breath = Mathf.Sin(time * Mathf.Max(0f, cyclesPerSecond) * Mathf.PI * 2f + phase) * Mathf.Clamp(amplitude, 0f, .06f);
            return new Vector3(1f - breath * .22f, 1f + breath, 1f);
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            _image = GetComponent<Image>();
            _sizing = MonsterStageSizing.Load();
            if (!Application.isPlaying) return;
            _reducedMotion = AevarethUiPreferences.ReducedMotion;
            AevarethUiPreferences.Changed += PreferencesChanged;
        }

        protected override void OnDisable()
        {
            AevarethUiPreferences.Changed -= PreferencesChanged;
            _wasAnimating = false;
            base.OnDisable();
        }

        private void PreferencesChanged()
        {
            _reducedMotion = AevarethUiPreferences.ReducedMotion;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        private bool CanAnimate() => Application.isPlaying && isActiveAndEnabled && _motionEnabled && !_reducedMotion &&
            _image != null && _image.isActiveAndEnabled && (_image.sprite != null || _image.overrideSprite != null) && _image.color.a > 0f &&
            !_image.canvasRenderer.cull && _image.canvasRenderer.GetInheritedAlpha() > 0f;

        private void LateUpdate()
        {
            bool animating = CanAnimate();
            float now = Time.unscaledTime;
            if (graphic != null && ((!animating && _wasAnimating) || (animating && (!_wasAnimating || now >= _nextSample))))
            {
                graphic.SetVerticesDirty();
                _nextSample = now + 1f / Mathf.Clamp(_samplesPerSecond, 10f, 60f);
            }
            _wasAnimating = animating;
        }

        public override void ModifyMesh(VertexHelper vertices)
        {
            if (!CanAnimate() || vertices.currentVertCount == 0) return;
            float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            UIVertex vertex = default;
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                vertices.PopulateUIVertex(ref vertex, i);
                minX = Mathf.Min(minX, vertex.position.x);
                maxX = Mathf.Max(maxX, vertex.position.x);
                minY = Mathf.Min(minY, vertex.position.y);
                maxY = Mathf.Max(maxY, vertex.position.y);
            }
            var sprite = _image.overrideSprite != null ? _image.overrideSprite : _image.sprite;
            Vector2 contact = new Vector2(.5f, 0f);
            if (_sizing != null)
            {
                Rect visible = _sizing.VisibleBounds(sprite, new Rect(0, 0, 1, 1));
                contact = _sizing.GroundContact(sprite, visible);
            }
            // The mesh spans the drawn sprite, including transparent padding. Animate
            // around its authored contact rather than the texture's bottom edge.
            float groundX = Mathf.Lerp(minX, maxX, contact.x);
            float groundY = Mathf.Lerp(minY, maxY, contact.y);
            Vector3 scale = SampleScale(Time.unscaledTime, _cyclesPerSecond, _amplitude, _phase, false);
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                vertices.PopulateUIVertex(ref vertex, i);
                Vector3 point = vertex.position;
                point.x = groundX + (point.x - groundX) * scale.x;
                point.y = groundY + (point.y - groundY) * scale.y;
                vertex.position = point;
                vertices.SetUIVertex(vertex, i);
            }
        }
    }
}
