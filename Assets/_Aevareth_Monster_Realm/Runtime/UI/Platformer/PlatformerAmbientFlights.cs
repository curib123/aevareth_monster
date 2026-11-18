using System;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Flies a bounded set of authored sprite strips across the visible course.</summary>
    public sealed class PlatformerAmbientFlights : MonoBehaviour
    {
        [Serializable]
        public sealed class Flight
        {
            public SpriteRenderer Body;
            public Sprite[] Frames;
            public float Height = .65f, Depth = .55f, Seconds = 6f, Interval = 12f, WingBeat = 7f;
            public string BeginsAfterStep;
            [NonSerialized] internal float Time, OriginX, OriginY;
            [NonSerialized] internal int Pass;
            [NonSerialized] internal bool Available;
        }

        [SerializeField] private Camera _camera;
        [SerializeField] private PlatformerAdventureView _course;
        [SerializeField] private Flight[] _flights = Array.Empty<Flight>();
        private WorldMapScreen _owner;
        private WorldProgress _progress;

        public void Bind(WorldMapScreen owner) { _owner = owner; _progress = null; }

        private void OnEnable()
        {
            for (int i = 0; i < _flights.Length; i++)
            {
                var flight = _flights[i];
                flight.Time = -1f - i * 2.1f;
                flight.Pass = i;
                if (flight.Body != null) flight.Body.enabled = false;
            }
        }

        private void LateUpdate()
        {
            if (_owner == null || _camera == null || _course == null || _course.IsPauseOpen || _owner.IsModalOpen) return;
            var progress = _owner.PlatformerProgress;
            if (progress == null) return;
            if (!ReferenceEquals(progress, _progress))
            {
                _progress = progress;
                foreach (var f in _flights)
                    f.Available = string.IsNullOrEmpty(f.BeginsAfterStep) || _owner.IsStoryStepComplete(f.BeginsAfterStep);
            }
            bool quiet = AevarethUiPreferences.ReducedMotion;
            Vector3 cameraPosition = _camera.transform.position;
            float halfHeight = _camera.orthographicSize;
            float halfWidth = halfHeight * _camera.aspect + 1.2f;
            foreach (var f in _flights)
            {
                if (f.Body == null || f.Frames == null || f.Frames.Length == 0) continue;
                if (quiet || !f.Available)
                {
                    f.Body.enabled = false;
                    continue;
                }
                float previous = f.Time;
                f.Time += Time.deltaTime;
                if (f.Time < 0f) continue;
                if (previous < 0f) { f.OriginX = cameraPosition.x; f.OriginY = cameraPosition.y; }
                float t = f.Time / Mathf.Max(.2f, f.Seconds);
                if (t >= 1f)
                {
                    f.Body.enabled = false;
                    f.Pass++;
                    f.Time = -f.Interval * (1f + .23f * Mathf.Sin(f.Pass * 2.4f));
                    continue;
                }
                bool left = (f.Pass & 1) == 1;
                float travel = Mathf.Lerp(-halfWidth, halfWidth, left ? 1f - t : t);
                float x = Mathf.LerpUnclamped(f.OriginX, cameraPosition.x, f.Depth) + travel;
                float y = Mathf.LerpUnclamped(f.OriginY, cameraPosition.y, f.Depth) + halfHeight * f.Height
                    + .18f * Mathf.Sin(t * 9f + f.Pass) + .09f * Mathf.Sin(t * 17f);
                f.Body.transform.position = new Vector3(x, y, f.Body.transform.position.z);
                f.Body.flipX = left;
                f.Body.sprite = f.Frames[(int)(f.Time * Mathf.Max(1f, f.WingBeat)) % f.Frames.Length];
                f.Body.enabled = true;
            }
        }
    }
}
