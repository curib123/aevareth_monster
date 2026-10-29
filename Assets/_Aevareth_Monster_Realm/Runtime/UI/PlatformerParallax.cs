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
            [Tooltip("Fraction of camera movement applied to this layer on each axis.")]
            public Vector2 Factor;
        }

        [SerializeField] private Transform _camera;
        [SerializeField] private Layer[] _layers = Array.Empty<Layer>();
        private Vector3 _previousCameraPosition;

        private void OnEnable()
        {
            if (_camera != null) _previousCameraPosition = _camera.position;
        }

        private void LateUpdate()
        {
            if (_camera == null) return;
            Vector3 current = _camera.position;
            Vector3 delta = current - _previousCameraPosition;
            _previousCameraPosition = current;
            if (_layers == null) return;
            foreach (var layer in _layers)
            {
                if (layer.Transform == null) continue;
                layer.Transform.position += new Vector3(delta.x * layer.Factor.x, delta.y * layer.Factor.y, 0f);
            }
        }
    }
}
