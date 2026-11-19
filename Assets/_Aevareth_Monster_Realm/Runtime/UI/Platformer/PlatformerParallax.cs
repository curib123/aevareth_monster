using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Offsets authored scenery layers as the camera travels.</summary>
    [DefaultExecutionOrder(100)]
    public sealed class PlatformerParallax : MonoBehaviour
    {
        [Serializable]
        public struct Layer
        {
            public Transform Transform;
            [Tooltip("Fraction of camera movement applied on each axis. Higher values appear farther away; matching tiles must share a factor.")]
            public Vector2 Factor;
        }

        [SerializeField] private Transform _camera;
        [SerializeField] private Layer[] _layers = Array.Empty<Layer>();
        private Vector3 _previousCameraPosition;
        /// <summary>Name of the optional child of a tile that finishes its bottom edge (see tools/artwork/build_parallax_bottom_blends.py).</summary>
        public const string BottomBlendName = "Bottom Blend";
        private SpriteRenderer[] _renderers;
        private SpriteRenderer[] _bottomBlends;
        private float[] _repeatSpans;
        private bool[] _flipOnWrap;

        private void OnEnable()
        {
            RebaseCamera();
            CacheRepeatedLayers();
        }

        public void RebaseCamera()
        {
            if (_camera != null) _previousCameraPosition = _camera.position;
        }

        private void CacheRepeatedLayers()
        {
            int count = _layers?.Length ?? 0;
            _renderers = new SpriteRenderer[count];
            _bottomBlends = new SpriteRenderer[count];
            _repeatSpans = new float[count];
            _flipOnWrap = new bool[count];
            for (int i = 0; i < count; i++)
            {
                if (_layers[i].Transform == null) continue;
                _renderers[i] = _layers[i].Transform.GetComponent<SpriteRenderer>();
                var blend = _layers[i].Transform.Find(BottomBlendName);
                if (blend != null) _bottomBlends[i] = blend.GetComponent<SpriteRenderer>();
                MirrorBottomBlend(i);
            }

            for (int i = 0; i < count; i++)
            {
                var renderer = _renderers[i];
                if (renderer == null || renderer.sprite == null) continue;
                Bounds bounds = renderer.bounds;
                float width = bounds.size.x;
                if (width <= .001f) continue;
                int tiles = 0;
                float left = bounds.center.x, right = left;
                bool mirrored = true;
                for (int j = 0; j < count; j++)
                {
                    var other = _renderers[j];
                    if (other == null || other.sprite != renderer.sprite ||
                        other.sortingLayerID != renderer.sortingLayerID || other.sortingOrder != renderer.sortingOrder ||
                        other.transform.parent != renderer.transform.parent || _layers[j].Factor != _layers[i].Factor) continue;
                    Bounds otherBounds = other.bounds;
                    if (Mathf.Abs(otherBounds.center.y - bounds.center.y) > .001f ||
                        Mathf.Abs(otherBounds.size.x - width) > .001f) continue;
                    int offset = Mathf.RoundToInt((otherBounds.center.x - bounds.center.x) / width);
                    if (Mathf.Abs(otherBounds.center.x - bounds.center.x - offset * width) > .001f) continue;
                    mirrored &= other.flipX == (renderer.flipX ^ ((Mathf.Abs(offset) & 1) != 0));
                    left = Mathf.Min(left, otherBounds.center.x);
                    right = Mathf.Max(right, otherBounds.center.x);
                    tiles++;
                }
                if (tiles < 2 || Mathf.Abs(right - left - (tiles - 1) * width) > .001f) continue;
                _repeatSpans[i] = tiles * width;
                _flipOnWrap[i] = mirrored && (tiles & 1) != 0;
            }
        }

        private void LateUpdate() => ApplyCameraMotion();

        // Battle returns snap to a real new position. Keep the same tile phase and vertical response as walking there.
        internal void ApplyCameraMotion()
        {
            if (_camera == null) return;
            Vector3 current = _camera.position;
            Vector3 delta = current - _previousCameraPosition;
            _previousCameraPosition = current;
            if (_layers == null) return;
            for (int i = 0; i < _layers.Length; i++)
            {
                var layer = _layers[i];
                if (layer.Transform == null) continue;
                layer.Transform.position += new Vector3(delta.x * layer.Factor.x, delta.y * layer.Factor.y, 0f);
                float span = _repeatSpans != null && i < _repeatSpans.Length ? _repeatSpans[i] : 0f;
                if (span <= 0f) continue;
                var renderer = _renderers[i];
                int repeats = Mathf.FloorToInt((renderer.bounds.center.x - current.x + span * .5f) / span);
                if (repeats == 0) continue;
                layer.Transform.position -= Vector3.right * (repeats * span);
                if (_flipOnWrap[i] && (Mathf.Abs(repeats) & 1) != 0)
                {
                    renderer.flipX = !renderer.flipX;
                    MirrorBottomBlend(i);
                }
            }
        }

        // The blend continues its tile's own bottom rows, so it must face the same way the tile does.
        private void MirrorBottomBlend(int index)
        {
            var blend = _bottomBlends != null && index < _bottomBlends.Length ? _bottomBlends[index] : null;
            if (blend != null && _renderers[index] != null) blend.flipX = _renderers[index].flipX;
        }
    }
}
