using System;
using Aevareth.Adventure;
using UnityEngine;

namespace Aevareth.UI
{
    /// <summary>Owns the battle-only ambient clock; combat state remains owned by BattleScreen.</summary>
    [DisallowMultipleComponent]
    public sealed class BattleEnvironmentMotion : MonoBehaviour
    {
        private const float SampleInterval = 1f / 24f;
        private static readonly Vector2 PaintingSize = new Vector2(1080f, 1920f);
        [Serializable]
        private struct WorldLook
        {
            public string MapId;
            [Range(.56f, .88f)] public float Horizon;
            public Color Air;
        }

        [SerializeField] private BattleScreen _owner;
        [SerializeField] private BattleBackdropMesh _backdrop;
        [SerializeField] private BattleBackdropMesh _midground;
        [SerializeField] private BattleBackdropMesh _background;
        [SerializeField] private BattleBackdropMesh _foreground;
        [SerializeField] private BattleAtmosphereGraphic _distantEffects;
        [SerializeField] private BattleAtmosphereGraphic _foregroundEffects;
        [SerializeField] private MapElement _element;
        [SerializeField] private WorldLook[] _worldLooks = Array.Empty<WorldLook>();
        [Tooltip("Uniform cover crop magnification shared by all four arena painting planes.")]
        [SerializeField, Range(1f, 1.5f)] private float _paintingZoom = 1f;
        [Tooltip("Horizon position measured from the bottom of the visible battle world.")]
        [SerializeField, Range(.55f, .8f)] private float _viewportHorizon = .66f;
        [Tooltip("Maximum realm color influence on a combatant's existing sprite tint.")]
        [SerializeField, Range(0f, .25f)] private float _fighterTintStrength = .18f;

        private float _phase;
        private float _sampleClock;
        private bool _animating;
        private bool _previewing;
        private MapDefinition _map;
        private Sprite _painting;
        private bool _bound;

        public float Phase => _phase;
        public MapElement Element => _element;
        public bool IsAnimating => _animating;
        internal RectTransform PaintingTransform => _backdrop != null ? _backdrop.transform as RectTransform : null;
        public Color FighterTint { get; private set; } = Color.white;

        public void BindWorld(MapDefinition map)
        {
            Sprite painting = map != null && map.BattleArt != null ? map.BattleArt : _backdrop?.Painting;
            if (_bound && _map == map && _painting == painting) return;
            _bound = true;
            _map = map;
            _painting = painting;
            _element = map != null ? map.Element : MapElement.Grass;
            float horizon = .73f;
            Color air = Color.Lerp(Color.white, MapElementGraphic.ElementColor(_element), .25f);
            if (map != null)
            {
                foreach (var look in _worldLooks)
                    if (look.MapId == map.Id)
                    {
                        horizon = look.Horizon;
                        air = look.Air;
                        break;
                    }
            }
            FighterTint = Color.Lerp(Color.white, air, _fighterTintStrength);
            FighterTint = new Color(FighterTint.r, FighterTint.g, FighterTint.b, 1f);
            _backdrop?.Bind(painting, horizon, air, _paintingZoom, _viewportHorizon);
            _midground?.Bind(painting, horizon, air, _paintingZoom, _viewportHorizon);
            _background?.Bind(painting, horizon, air, _paintingZoom, _viewportHorizon);
            _foreground?.Bind(painting, horizon, air, _paintingZoom, _viewportHorizon);
            ResetMotion();
        }

        internal void FitViewport(RectTransform content, float deckHeight)
        {
            if (!(PaintingTransform?.parent is RectTransform canvas)) return;
            Vector3 deckEdge = content.TransformPoint(content.rect.min + Vector2.up * deckHeight);
            Vector3 farEdge = content.TransformPoint(new Vector2(content.rect.xMax, content.rect.yMax));
            Vector3 lower = canvas.InverseTransformPoint(deckEdge), upper = canvas.InverseTransformPoint(farEdge);
            float bottom = Mathf.InverseLerp(canvas.rect.yMin, canvas.rect.yMax, lower.y);
            float left = Mathf.InverseLerp(canvas.rect.xMin, canvas.rect.xMax, lower.x);
            float right = Mathf.InverseLerp(canvas.rect.xMin, canvas.rect.xMax, upper.x);
            FitPlane(_backdrop);
            FitPlane(_midground);
            FitPlane(_background);
            FitPlane(_foreground);

            void FitPlane(BattleBackdropMesh plane)
            {
                if (plane == null) return;
                var rect = (RectTransform)plane.transform;
                // Keep the painted landing surfaces inside the portrait battlefield on wide displays.
                rect.anchorMin = new Vector2(left, bottom);
                rect.anchorMax = new Vector2(right, 1f);
                rect.offsetMin = rect.offsetMax = Vector2.zero;
            }
        }

        internal Vector2 ProjectPaintingContact(Vector2 contact, RectTransform arena)
        {
            RectTransform painting = PaintingTransform;
            if (painting == null) return contact;
            var source = new Vector2(contact.x / PaintingSize.x, contact.y / PaintingSize.y);
            Vector2 viewport = _backdrop.ProjectPaintingPoint(source);
            Vector2 paintingPoint = painting.rect.min + Vector2.Scale(viewport, painting.rect.size);
            return (Vector2)arena.InverseTransformPoint(painting.TransformPoint(paintingPoint)) - arena.rect.min;
        }

        public void Configure(MapDefinition map, Vector2 enemyGround, Vector2 playerGround)
        {
            BindWorld(map);
            ConfigureLayer(_distantEffects, false, enemyGround, playerGround);
            ConfigureLayer(_foregroundEffects, true, enemyGround, playerGround);
        }

        /// <summary>Deterministic authoring sample, independent of editor time or an encounter.</summary>
        public void PreviewAt(float time)
        {
            _phase = !float.IsNaN(time) && !float.IsInfinity(time) ? Mathf.Max(0f, time) : 0f;
            _sampleClock = 0f;
            _animating = false;
            _previewing = true;
            ApplySample(_phase, 1f);
        }

        private void OnEnable() => ResetMotion();
        private void OnDisable() => ResetMotion();

        private void Update()
        {
            bool active = _owner != null && _owner.isActiveAndEnabled && _owner.State != null
                && (!_owner.State.IsOver || _owner.CapturePresentationPending) && !_owner.ReducedMotion;
            if (!active)
            {
                if (_animating || _previewing) ResetMotion();
                return;
            }

            if (!_animating)
            {
                _phase = 0f;
                _sampleClock = SampleInterval;
                _previewing = false;
                _animating = true;
            }
            _phase += Time.unscaledDeltaTime;
            _sampleClock += Time.unscaledDeltaTime;
            if (_sampleClock < SampleInterval) return;
            _sampleClock %= SampleInterval;
            ApplySample(_phase, 1f);
        }

        private void ConfigureLayer(BattleAtmosphereGraphic layer, bool foreground,
            Vector2 enemyGround, Vector2 playerGround)
        {
            if (layer == null) return;
            layer.Configure(_element, foreground);
            layer.SetGroundContacts(enemyGround, playerGround);
        }

        private void ResetMotion()
        {
            _phase = 0f;
            _sampleClock = 0f;
            _animating = false;
            _previewing = false;
            ApplySample(0f, 0f);
        }

        private void ApplySample(float time, float motion)
        {
            _background?.Sample(time, motion);
            _midground?.Sample(time, motion);
            _foreground?.Sample(time, motion);
            if (_distantEffects != null) _distantEffects.Sample(time, motion);
            if (_foregroundEffects != null) _foregroundEffects.Sample(time, motion);
        }
    }
}
