using System;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Flies a bounded set of authored sprite strips across the visible course.</summary>
    public sealed class PlatformerAmbientFlights : MonoBehaviour
    {
        public enum Path { Crossing, Orbit, Land }

        [Serializable]
        public sealed class Flight
        {
            public SpriteRenderer Body;
            public Sprite[] Frames;
            public float Height = .65f, Depth = .55f, Seconds = 6f, Interval = 12f, WingBeat = 7f;
            public string BeginsAfterStep;
            public Path Motion;
            public Transform Anchor;
            public Vector2 Radius = new Vector2(1.1f, .45f);
            [NonSerialized] internal float Time, OriginX, OriginY, Duration, Phase;
            [NonSerialized] internal bool Available, Left;
        }

        [SerializeField] private Camera _camera;
        [SerializeField] private PlatformerAdventureView _course;
        [SerializeField] private Flight[] _flights = Array.Empty<Flight>();
        private WorldMapScreen _owner;
        private WorldProgress _progress;
        private System.Random _random;

        public void Bind(WorldMapScreen owner) { _owner = owner; _progress = null; }

        private void OnEnable()
        {
            _random = new System.Random(Guid.NewGuid().GetHashCode());
            for (int i = 0; i < _flights.Length; i++)
            {
                var flight = _flights[i];
                Schedule(flight, (.35f + .7f * i) * Range(.7f, 1.4f));
                if (flight.Body != null) flight.Body.enabled = false;
            }
        }

        private float Range(float min, float max) => Mathf.Lerp(min, max, (float)_random.NextDouble());

        private void Schedule(Flight flight, float delay)
        {
            flight.Time = -delay;
            flight.Duration = Mathf.Max(.2f, flight.Seconds * Range(.85f, 1.15f));
            flight.Phase = Range(0f, 2f * Mathf.PI);
            flight.Left = _random.Next(2) == 0;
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
                // A retained flock can outlive its restoration scenery; missing anchors fall back to flybys.
                bool anchored = f.Motion != Path.Crossing && f.Anchor != null;
                if (quiet || !f.Available || anchored && (
                    Mathf.Abs(f.Anchor.position.x - cameraPosition.x) > halfWidth + f.Radius.x ||
                    Mathf.Abs(f.Anchor.position.y - cameraPosition.y) > halfHeight + f.Radius.y + 2f))
                {
                    f.Body.enabled = false;
                    continue;
                }
                float previous = f.Time;
                f.Time += Time.deltaTime;
                if (f.Time < 0f) continue;
                if (previous < 0f) { f.OriginX = cameraPosition.x; f.OriginY = cameraPosition.y; }
                float t = f.Time / f.Duration;
                if (t >= 1f)
                {
                    f.Body.enabled = false;
                    Schedule(f, Mathf.Max(.3f, f.Interval * Range(.7f, 1.3f)));
                    continue;
                }
                float x, y;
                bool resting = false;
                if (anchored && f.Motion == Path.Orbit)
                {
                    float angle = f.Phase + (f.Left ? -1f : 1f) * t * Mathf.PI * 2f;
                    x = f.Anchor.position.x + f.Radius.x * Mathf.Cos(angle);
                    y = f.Anchor.position.y + f.Radius.y * Mathf.Sin(angle);
                }
                else if (anchored && f.Motion == Path.Land)
                {
                    // Approach, rest on the intake, then leave in the direction of flight.
                    float approach = 1f - Mathf.SmoothStep(0f, 1f, t / .36f);
                    float departure = Mathf.SmoothStep(0f, 1f, (t - .65f) / .35f);
                    x = f.Anchor.position.x + (departure - approach) * (f.Left ? -1f : 1f) * f.Radius.x;
                    y = f.Anchor.position.y + (approach + departure) * f.Radius.y;
                    resting = t >= .36f && t <= .65f;
                }
                else
                {
                    float travel = Mathf.Lerp(-halfWidth, halfWidth, f.Left ? 1f - t : t);
                    // Bound parallax drift during travel, and return to the offscreen endpoints before hiding.
                    Vector2 drift = Vector2.ClampMagnitude(new Vector2(f.OriginX - cameraPosition.x,
                        f.OriginY - cameraPosition.y) * (1f - Mathf.Clamp01(f.Depth)), .6f) * Mathf.Sin(t * Mathf.PI);
                    x = cameraPosition.x + drift.x + travel;
                    y = cameraPosition.y + drift.y + halfHeight * f.Height
                        + .18f * Mathf.Sin(t * 9f + f.Phase) + .09f * Mathf.Sin(t * 17f);
                }
                f.Body.transform.position = new Vector3(x, y, f.Body.transform.position.z);
                f.Body.flipX = f.Left;
                f.Body.sprite = f.Frames[resting ? 0 : (int)(f.Time * Mathf.Max(1f, f.WingBeat)) % f.Frames.Length];
                f.Body.enabled = true;
            }
        }
    }
}
