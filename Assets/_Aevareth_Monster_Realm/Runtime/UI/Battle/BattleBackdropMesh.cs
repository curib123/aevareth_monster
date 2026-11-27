using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Projects one authored depth plane from the realm's shared arena texture.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public sealed class BattleBackdropMesh : BaseMeshEffect
    {
        public enum Plane { Battlefield, Midground, Background, Foreground }
        private const int Columns = 16;
        private const int Rows = 8;
        [SerializeField] private Plane _plane;
        [Tooltip("Maximum parallax travel as a fraction of the source painting.")]
        [SerializeField] private Vector2 _travel;
        private float _horizon = .73f;
        private float _zoom = 1f;
        private float _viewportHorizon = .66f;
        private Color _air = Color.white;

        private float _time;
        private float _motion;
        private Vector2 _displacement;

        public Plane Depth => _plane;
        public Sprite Painting => (graphic as Image)?.overrideSprite;

        public void Bind(Sprite painting, float horizon, Color air, float zoom, float viewportHorizon)
        {
            if (graphic is Image image && image.sprite != painting) image.sprite = painting;
            _horizon = Mathf.Clamp(horizon, .55f, .9f);
            _zoom = Mathf.Max(1f, zoom);
            _viewportHorizon = viewportHorizon;
            _air = air;
            SetVerticesDirty();
        }

        public void Sample(float time, float motion)
        {
            time = IsFinite(time) ? Mathf.Max(0f, time) : 0f;
            motion = IsFinite(motion) ? Mathf.Clamp01(motion) : 0f;
            if (_plane == Plane.Battlefield || (_time == time && _motion == motion)) return;
            _time = time;
            _motion = motion;
            _displacement = Vector2.Scale(_travel, new Vector2(Mathf.Sin(time * .24f), Mathf.Sin(time * .18f))) * motion;
            SetVerticesDirty();
        }

        public void ResetMotion() => Sample(0f, 0f);

        /// <summary>The unmoving, aspect-preserving texture point for a normalized arena position.</summary>
        public Vector2 GetBaseUv(Vector2 normalized)
        {
            GetUvMapping(out Vector2 span, out Vector2 center, out Vector4 atlas);
            return TextureUv(CoverPoint(normalized, span, center), atlas);
        }

        /// <summary>Used by render checks to verify texture coverage and independent plane motion.</summary>
        public Vector2 GetSampleUv(Vector2 normalized)
        {
            GetUvMapping(out Vector2 span, out Vector2 center, out Vector4 atlas);
            Vector2 point = CoverPoint(normalized, span, center);
            return TextureUv(point + MotionOffset(point, Opacity(point)), atlas);
        }

        public Vector2 ProjectPaintingPoint(Vector2 source)
        {
            GetUvMapping(out Vector2 span, out Vector2 center, out _);
            return new Vector2((source.x - center.x) / span.x + .5f, (source.y - center.y) / span.y + .5f);
        }

        public override void ModifyMesh(VertexHelper vertices)
        {
            if (!IsActive()) return;
            var image = graphic as Image;
            if (image == null || image.overrideSprite == null) return;

            Rect bounds = image.GetPixelAdjustedRect();
            Color tint = image.color;
            Color planeTint = _plane == Plane.Background ? Color.Lerp(tint, tint * _air, .13f) : tint;
            GetUvMapping(out Vector2 span, out Vector2 center, out Vector4 atlas);
            vertices.Clear();
            if (_plane == Plane.Battlefield)
            {
                AddStrip(0f, 0f, 1f, 1f, 1, 1);
                return;
            }
            if (_plane == Plane.Foreground)
            {
                Vector2 left = ProjectPaintingPoint(new Vector2(.20f, .31f));
                Vector2 right = ProjectPaintingPoint(new Vector2(.80f, .31f));
                if (left.y <= 0f) return;
                if (left.x > 0f) AddStrip(0f, 0f, Mathf.Clamp01(left.x), Mathf.Clamp01(left.y), 6, Rows);
                if (right.x < 1f) AddStrip(Mathf.Clamp01(right.x), 0f, 1f, Mathf.Clamp01(right.y), 6, Rows);
                return;
            }
            float bottom = ProjectPaintingPoint(new Vector2(0f, _horizon + (_plane == Plane.Background ? .048f : -.035f))).y;
            float top = _plane == Plane.Midground
                ? ProjectPaintingPoint(new Vector2(0f, _horizon + .18f)).y : 1f;
            if (bottom < 1f && top > 0f)
                AddStrip(0f, Mathf.Clamp01(bottom), 1f, Mathf.Clamp01(top), Columns, Rows);

            void AddStrip(float left, float low, float right, float high, int columns, int rows)
            {
                int first = vertices.currentVertCount;
                for (int row = 0; row <= rows; row++)
                {
                    float y = Mathf.Lerp(low, high, (float)row / rows);
                    for (int column = 0; column <= columns; column++)
                    {
                        var view = new Vector2(Mathf.Lerp(left, right, (float)column / columns), y);
                        Vector2 source = CoverPoint(view, span, center);
                        float opacity = Opacity(source);
                        planeTint.a = tint.a * opacity;
                        vertices.AddVert(bounds.min + Vector2.Scale(bounds.size, view), planeTint,
                            TextureUv(source + MotionOffset(source, opacity), atlas));
                        if (row == 0 || column == 0) continue;
                        int current = first + row * (columns + 1) + column;
                        vertices.AddTriangle(current - columns - 2, current - 1, current);
                        vertices.AddTriangle(current - columns - 2, current, current - columns - 1);
                    }
                }
            }
        }

        private void GetUvMapping(out Vector2 span, out Vector2 center, out Vector4 atlas)
        {
            var image = graphic as Image;
            Sprite sprite = image != null ? image.overrideSprite : null;
            Rect bounds = image != null ? image.GetPixelAdjustedRect() : new Rect(0f, 0f, 1080f, 1920f);
            float sourceAspect = sprite != null && sprite.rect.height > 0f
                ? sprite.rect.width / sprite.rect.height : 941f / 1672f;
            float targetAspect = bounds.width > 0f && bounds.height > 0f
                ? bounds.width / bounds.height : 1080f / 1920f;
            span = new Vector2(Mathf.Min(1f, targetAspect / sourceAspect),
                Mathf.Min(1f, sourceAspect / targetAspect)) / _zoom;
            float halfHeight = span.y * .5f;
            center = new Vector2(.5f, Mathf.Clamp(_horizon + span.y * (.5f - _viewportHorizon), halfHeight, 1f - halfHeight));
            atlas = sprite != null ? DataUtility.GetOuterUV(sprite) : new Vector4(0f, 0f, 1f, 1f);
        }

        private static Vector2 CoverPoint(Vector2 normalized, Vector2 span, Vector2 center) =>
            center + Vector2.Scale(normalized - Vector2.one * .5f, span);

        private static Vector2 TextureUv(Vector2 normalized, Vector4 atlas)
        {
            return new Vector2(Mathf.Lerp(atlas.x, atlas.z, normalized.x), Mathf.Lerp(atlas.y, atlas.w, normalized.y));
        }

        private float Opacity(Vector2 source)
        {
            float relativeHeight = source.y - _horizon;
            switch (_plane)
            {
                case Plane.Midground: return Fade((relativeHeight + .035f) / .055f) * Fade((.18f - relativeHeight) / .07f);
                case Plane.Background: return Fade((relativeHeight - .048f) / .075f);
                case Plane.Foreground:
                    float edge = Mathf.Min(source.x, 1f - source.x);
                    return Fade((.20f - edge) / .15f) * Fade((.31f - source.y) / .16f);
                default: return 1f;
            }
        }

        private Vector2 MotionOffset(Vector2 source, float opacity)
        {
            if (_plane == Plane.Battlefield || _motion <= 0f) return Vector2.zero;
            // Pin texture boundaries instead of extending an atlas neighbour into the visible frame.
            float edge = Fade(Mathf.Min(source.x, 1f - source.x) / .06f)
                * Fade(Mathf.Min(source.y, 1f - source.y) / .06f);
            return _displacement * (edge * opacity);
        }

        private static float Fade(float value) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(value));

        private void SetVerticesDirty()
        {
            if (graphic != null) graphic.SetVerticesDirty();
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
