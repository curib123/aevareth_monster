using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Gives the painted arena a shallow moving depth plane while keeping its footing still.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public sealed class BattleBackdropMesh : BaseMeshEffect
    {
        private const int Columns = 24;
        private const int Rows = 42;
        private static readonly Vector2 StageSize = new Vector2(1080f, 1920f);

        [SerializeField] private Vector2 _enemyGround = new Vector2(805f, 1205f);
        [SerializeField] private Vector2 _playerGround = new Vector2(315f, 835f);

        private float _time;
        private float _motion;

        public void Configure(Vector2 enemyGround, Vector2 playerGround)
        {
            _enemyGround = enemyGround;
            _playerGround = playerGround;
            SetVerticesDirty();
        }

        public void Sample(float time, float motion)
        {
            time = IsFinite(time) ? Mathf.Max(0f, time) : 0f;
            motion = IsFinite(motion) ? Mathf.Clamp01(motion) : 0f;
            if (_time == time && _motion == motion) return;
            _time = time;
            _motion = motion;
            SetVerticesDirty();
        }

        public void ResetMotion() => Sample(0f, 0f);

        /// <summary>The unmoving, aspect-preserving texture point for a normalized arena position.</summary>
        public Vector2 GetBaseUv(Vector2 normalized)
        {
            GetUvMapping(out Vector2 span, out Vector4 atlas);
            return TextureUv(CoverPoint(normalized, span), atlas);
        }

        /// <summary>Also used by authoring checks to verify boundaries and ground contacts stay fixed.</summary>
        public Vector2 GetSampleUv(Vector2 normalized)
        {
            GetUvMapping(out Vector2 span, out Vector4 atlas);
            Vector2 point = CoverPoint(normalized, span);
            Vector2 offset = MotionOffset(normalized);
            return TextureUv(point + offset, atlas);
        }

        public override void ModifyMesh(VertexHelper vertices)
        {
            if (!IsActive()) return;
            var image = graphic as Image;
            if (image == null || image.overrideSprite == null) return;

            Rect bounds = image.GetPixelAdjustedRect();
            Color tint = image.color;
            GetUvMapping(out Vector2 span, out Vector4 atlas);
            vertices.Clear();
            for (int row = 0; row <= Rows; row++)
            {
                float y = (float)row / Rows;
                for (int column = 0; column <= Columns; column++)
                {
                    float x = (float)column / Columns;
                    Vector2 normalized = new Vector2(x, y);
                    Vector2 position = bounds.min + Vector2.Scale(bounds.size, normalized);
                    Vector2 uv = TextureUv(CoverPoint(normalized, span) + MotionOffset(normalized), atlas);
                    vertices.AddVert(position, tint, uv);
                    if (row == 0 || column == 0) continue;
                    int current = row * (Columns + 1) + column;
                    vertices.AddTriangle(current - Columns - 2, current - 1, current);
                    vertices.AddTriangle(current - Columns - 2, current, current - Columns - 1);
                }
            }
        }

        private void GetUvMapping(out Vector2 span, out Vector4 atlas)
        {
            var image = graphic as Image;
            Sprite sprite = image != null ? image.overrideSprite : null;
            Rect bounds = image != null ? image.GetPixelAdjustedRect() : new Rect(0f, 0f, 1080f, 1920f);
            float sourceAspect = sprite != null && sprite.rect.height > 0f
                ? sprite.rect.width / sprite.rect.height : 941f / 1672f;
            float targetAspect = bounds.height > 0f ? bounds.width / bounds.height : 1080f / 1920f;
            span = Vector2.one;
            if (targetAspect < sourceAspect) span.x = targetAspect / sourceAspect;
            else span.y = sourceAspect / targetAspect;
            atlas = sprite != null ? DataUtility.GetOuterUV(sprite) : new Vector4(0f, 0f, 1f, 1f);
        }

        private static Vector2 CoverPoint(Vector2 normalized, Vector2 span)
        {
            return new Vector2(0.5f + (normalized.x - 0.5f) * span.x,
                0.5f + (normalized.y - 0.5f) * span.y);
        }

        private static Vector2 TextureUv(Vector2 normalized, Vector4 atlas)
        {
            return new Vector2(Mathf.Lerp(atlas.x, atlas.z, normalized.x), Mathf.Lerp(atlas.y, atlas.w, normalized.y));
        }

        private Vector2 MotionOffset(Vector2 normalized)
        {
            if (_motion <= 0f) return Vector2.zero;
            // Each edge goes completely still before reaching the crop boundary. This keeps
            // the source image covered without stretching strips or revealing empty pixels.
            float edgeDistance = Mathf.Min(Mathf.Min(normalized.x, 1f - normalized.x),
                Mathf.Min(normalized.y, 1f - normalized.y));
            float edge = Mathf.SmoothStep(0f, 1f, edgeDistance / 0.09f);
            float ground = Mathf.Min(GroundFreedom(normalized, _enemyGround, new Vector2(0.18f, 0.065f)),
                GroundFreedom(normalized, _playerGround, new Vector2(0.235f, 0.075f)));
            float distant = Mathf.SmoothStep(0f, 1f, (normalized.y - 0.52f) / 0.38f);
            float near = 1f - Mathf.SmoothStep(0f, 1f, (normalized.y - 0.32f) / 0.4f);
            float horizontal = Mathf.Sin(_time * 0.24f) * (0.0017f + distant * 0.0048f - near * 0.0024f)
                + (Mathf.Sin(_time * 0.41f + normalized.y * 5.2f) - Mathf.Sin(normalized.y * 5.2f)) * 0.0013f;
            float vertical = (Mathf.Sin(_time * 0.19f + normalized.x * 2.1f) - Mathf.Sin(normalized.x * 2.1f))
                * (0.00045f + distant * 0.0008f);
            return new Vector2(horizontal, vertical) * (_motion * edge * ground);
        }

        private static float GroundFreedom(Vector2 point, Vector2 ground, Vector2 radius)
        {
            Vector2 normalizedGround = new Vector2(ground.x / StageSize.x, ground.y / StageSize.y);
            Vector2 delta = point - normalizedGround;
            delta = new Vector2(delta.x / radius.x, delta.y / radius.y);
            // A flat inner ellipse pins several complete grid cells, rather than just one
            // sample, so mesh interpolation cannot slide the terrain under a fighter's feet.
            return Mathf.SmoothStep(0f, 1f, (delta.magnitude - 0.48f) / 0.52f);
        }

        private void SetVerticesDirty()
        {
            if (graphic != null) graphic.SetVerticesDirty();
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
