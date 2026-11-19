using System;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Animates the pieces of an authored landmark while its own story stage is visible.</summary>
    [DefaultExecutionOrder(50)]
    public sealed class PlatformerRestorationMotion : MonoBehaviour
    {
        public enum Action { Sway, Walk, Rotate, Arrive, Kindle, Alight }

        [Serializable]
        public sealed class Track
        {
            public Transform Part;
            public SpriteRenderer Artwork;
            [Tooltip("The resident this artwork belongs to, so the course can show one copy of that resident.")] public string Resident;
            public Action Movement;
            public Vector2 Distance;
            public float Degrees;
            [Min(.1f)] public float Period = 3f;
            [Range(0f, 1f)] public float Phase;
            [NonSerialized] internal Vector3 Origin;
            [NonSerialized] internal Quaternion Rotation;
            [NonSerialized] internal bool FacesLeft;
        }

        [SerializeField] private PlatformerStoryProp _stage;
        [SerializeField] private PlatformerAdventureView _course;
        [SerializeField] private Track[] _tracks = Array.Empty<Track>();
        [SerializeField] private Sprite[] _wingFrames = Array.Empty<Sprite>();
        private Camera _camera;
        private float _elapsed;

        private void Awake()
        {
            var presentation = GetComponentInParent<PlatformerStoryPresentation>();
            _camera = _course != null ? _course.CourseCamera : null;
            foreach (var track in _tracks)
            {
                if (track.Part == null) continue;
                track.Origin = track.Part.localPosition;
                track.Rotation = track.Part.localRotation;
                track.FacesLeft = track.Artwork != null && track.Artwork.flipX;

                if (presentation == null || track.Artwork == null || string.IsNullOrWhiteSpace(track.Resident)) continue;
                string resident = PlatformerStoryPresentation.CanonicalResidentIdentity(track.Resident);
                Track body = track;
                // A resident can carry animated artwork. It follows the visibility of its parent body.
                foreach (var parent in _tracks)
                    if (parent.Part != null && body.Part.IsChildOf(parent.Part) &&
                        string.Equals(resident, PlatformerStoryPresentation.CanonicalResidentIdentity(parent.Resident), StringComparison.OrdinalIgnoreCase))
                        body = parent;
                presentation.RegisterResidentVisual(resident, body.Part, body.Artwork);
                if (body != track) presentation.RegisterResidentVisual(resident, body.Part, track.Artwork);
            }
        }

        private void LateUpdate()
        {
            if (_camera == null || _stage == null || _course.IsPauseOpen || _stage.IsPresentationPaused) return;
            var bounds = _camera.transform.position;
            float halfView = _camera.orthographicSize * _camera.aspect + 4f;
            bool still = AevarethUiPreferences.ReducedMotion;
            _elapsed += Time.deltaTime;
            foreach (var track in _tracks)
            {
                if (track.Part == null || !track.Part.gameObject.activeInHierarchy ||
                    Mathf.Abs(track.Part.position.x - bounds.x) > halfView + Mathf.Abs(track.Distance.x)) continue;
                float progress = _stage.RestorationProgress;
                if (track.Movement == Action.Kindle)
                {
                    if (track.Artwork != null) track.Artwork.enabled = still || progress >= track.Phase;
                    continue;
                }
                if (track.Movement == Action.Arrive)
                {
                    float travel = still ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(track.Phase, 1f, progress));
                    track.Part.localPosition = track.Origin - (Vector3)track.Distance * (1f - travel);
                    continue;
                }
                float cycle = still ? 0f : Mathf.Repeat(_elapsed / Mathf.Max(.1f, track.Period) + track.Phase, 1f);
                if (track.Movement == Action.Alight)
                {
                    float away = still ? 0f : cycle < .35f ? 1f - cycle / .35f : Mathf.Clamp01((cycle - .78f) / .22f);
                    away = Mathf.SmoothStep(0f, 1f, away);
                    track.Part.localPosition = track.Origin + (Vector3)track.Distance * away +
                        Vector3.up * (.22f * Mathf.Sin(Mathf.PI * away));
                    if (track.Artwork != null && _wingFrames.Length > 0)
                        track.Artwork.sprite = _wingFrames[away > .015f ? (int)(_elapsed * 11f) % _wingFrames.Length : 0];
                    continue;
                }
                float wave = Mathf.Sin(cycle * Mathf.PI * 2f);
                if (track.Movement == Action.Walk)
                {
                    float walk = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Mathf.PingPong(cycle * 2f, 1f) - .1f) / .8f));
                    track.Part.localPosition = track.Origin + (Vector3)track.Distance * walk;
                    if (track.Artwork != null) track.Artwork.flipX = track.FacesLeft ^ (cycle > .5f);
                }
                else
                {
                    track.Part.localPosition = track.Origin + (Vector3)track.Distance * wave;
                    float angle = track.Movement == Action.Rotate ? cycle * 360f : wave * track.Degrees;
                    track.Part.localRotation = track.Rotation * Quaternion.Euler(0f, 0f, angle);
                }
            }
        }
    }
}
