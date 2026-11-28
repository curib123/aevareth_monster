using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class WorldSelectionView
    {
        [SerializeField] private Button _atlasOriginButton;
        [SerializeField, Min(.01f)] private float _atlasMinimumZoom = .16f;
        [SerializeField, Min(.01f)] private float _atlasDefaultZoom = .9f;
        [SerializeField, Min(.01f)] private float _atlasMaximumZoom = 1.5f;
        [SerializeField, Min(1f)] private float _atlasWheelZoomStep = 1.18f;
        [SerializeField, Min(0f)] private float _atlasFocusDuration = .22f;

        private Canvas _atlasCanvas;
        private bool _atlasOverview, _atlasCinematic, _atlasPinching, _atlasFocusing;
        private int _atlasBlockedPointerFrame = -1, _atlasFirstTouch, _atlasSecondTouch;
        private float _atlasPinchDistance, _atlasFocusTime, _atlasFocusStartZoom, _atlasFocusEndZoom;
        private Vector2 _atlasPinchCenter, _atlasFocusStartOffset, _atlasFocusEndOffset;

        private bool HasAtlasViewport => _worldScroll != null && _worldScroll.viewport != null && _worldScroll.content != null;
        public float AtlasZoom => HasAtlasViewport ? _worldScroll.content.localScale.x : 1f;
        public float AtlasOverviewZoom
        {
            get
            {
                if (!HasAtlasViewport) return 1f;
                Vector2 viewport = _worldScroll.viewport.rect.size, terrain = _worldScroll.content.rect.size;
                return Mathf.Clamp(Mathf.Min(viewport.x / Mathf.Max(1f, terrain.x), viewport.y / Mathf.Max(1f, terrain.y)),
                    .01f, Mathf.Max(.01f, _atlasMaximumZoom));
            }
        }
        public float AtlasMinimumZoom => Mathf.Min(AtlasOverviewZoom, Mathf.Max(.01f, _atlasMinimumZoom));
        public float AtlasMaximumZoom => Mathf.Max(AtlasMinimumZoom, _atlasMaximumZoom);
        public float AtlasDefaultZoom => ClampAtlasZoom(_atlasDefaultZoom);

        internal bool CanUseAtlasPointer => !UsesPresentedAtlas ||
            !_atlasPinching && Time.frameCount > _atlasBlockedPointerFrame &&
            (!ReadAtlasTouches(out var first, out var second) ||
                !AtlasLocalPoint(first.position.ReadValue(), out _) || !AtlasLocalPoint(second.position.ReadValue(), out _));

        internal bool CanHoverAtlas(PointerEventData pointer) => !pointer.dragging &&
            !(pointer is ExtendedPointerEventData extended && extended.device is Touchscreen) &&
            (Mouse.current == null || !Mouse.current.leftButton.isPressed) && CanUseAtlasPointer;

        private void BindAtlasNavigation()
        {
            _atlasCanvas = GetComponentInParent<Canvas>();
            if (_atlasOriginButton != null) _atlasOriginButton.onClick.AddListener(FocusAtlasOrigin);
            RefreshAtlasNavigationControls();
        }

        private void UnbindAtlasNavigation()
        {
            if (_atlasOriginButton != null) _atlasOriginButton.onClick.RemoveListener(FocusAtlasOrigin);
            ClearAtlasNavigationInput();
        }

        private void RefreshAtlasNavigationControls()
        {
            bool interactive = _available && !_atlasCinematic && !_walking;
            if (_atlasOriginButton != null)
            {
                _atlasOriginButton.gameObject.SetActive(!_atlasCinematic && _session?.IsPostgameAdventureActive == true);
                _atlasOriginButton.interactable = interactive;
            }
            if (_worldScroll != null) _worldScroll.enabled = interactive && !_atlasPinching;
        }

        private void ClearAtlasNavigationInput()
        {
            _atlasFocusing = false;
            if (_atlasPinching) _atlasBlockedPointerFrame = Time.frameCount;
            _atlasPinching = false;
            _atlasPinchDistance = 0f;
        }

        private void ApplyAtlasLayoutZoom(float priorDefault, bool preserveZoom)
        {
            if (!HasAtlasViewport) return;
            _atlasFocusing = false;
            float zoom = _atlasOverview ? AtlasOverviewZoom : preserveZoom ? ClampAtlasZoom(AtlasZoom) : AtlasDefaultZoom;
            SetAtlasScale(UsesPresentedAtlas ? zoom : priorDefault);
        }

        public void SetAtlasZoom(float zoom)
        {
            if (!HasAtlasViewport) return;
            _atlasFocusing = false;
            Vector2 center = _worldScroll.viewport.rect.size * .5f;
            ZoomAboutAtlasPoint(ClampAtlasZoom(zoom), center, center);
        }

        private float ClampAtlasZoom(float zoom) => Mathf.Clamp(zoom, AtlasMinimumZoom, AtlasMaximumZoom);

        private void SetAtlasScale(float zoom)
        {
            _worldScroll.content.localScale = Vector3.one * zoom;
            if (!UsesPresentedAtlas) return;
            Vector2 terrain = _worldScroll.content.rect.size * zoom, viewport = _worldScroll.viewport.rect.size;
            _worldScroll.horizontal = terrain.x > viewport.x + .01f;
            _worldScroll.vertical = terrain.y > viewport.y + .01f;
            RefreshPresentedAtlasLabels();
        }

        private Vector2 ClampAtlasOffset(Vector2 offset, float zoom)
        {
            Vector2 space = _worldScroll.viewport.rect.size - _worldScroll.content.rect.size * zoom;
            return new Vector2(ClampAxis(offset.x, space.x), ClampAxis(offset.y, space.y));

            float ClampAxis(float value, float free) => free >= 0f ? (UsesPresentedAtlas ? free * .5f : 0f) : Mathf.Clamp(value, free, 0f);
        }

        private void ZoomAboutAtlasPoint(float zoom, Vector2 oldCenter, Vector2 newCenter)
        {
            Vector2 point = (oldCenter - _worldScroll.content.anchoredPosition) / Mathf.Max(.01f, AtlasZoom);
            SetAtlasScale(zoom);
            _atlasOverview = UsesPresentedAtlas && zoom <= AtlasOverviewZoom + .001f;
            SetCameraOffset(newCenter - point * zoom);
        }

        internal bool TryFocusAtlasCurrent()
        {
            if (!UsesPresentedAtlas) return false;
            if (_available && CanUseAtlasPointer) FocusAtlasMap(_current);
            return true;
        }

        private void FocusAtlasOrigin()
        {
            if (!CanUseAtlasPointer || _session?.IsPostgameAdventureActive != true) return;
            var hub = Array.Find(_nodes, node => node != null && node.Map?.IsEndless == true);
            FocusAtlasMap(hub?.Map);
        }

        private void FocusAtlasMap(MapDefinition map)
        {
            if (!HasAtlasViewport || map == null) return;
            var node = GetNode(map);
            if (node == null) return;
            _atlasOverview = false;
            Inspect(map);
            StartAtlasFocus(AtlasDefaultZoom, node.Position);
        }

        private void StartAtlasFocus(float zoom, Vector2 point) =>
            MoveAtlasCamera(zoom, _worldScroll.viewport.rect.size * .5f - point * zoom);

        private void MoveAtlasCamera(float zoom, Vector2 offset)
        {
            _atlasFocusEndZoom = zoom;
            _atlasFocusEndOffset = ClampAtlasOffset(offset, zoom);
            if (!Application.isPlaying || AevarethUiPreferences.ReducedMotion || _atlasFocusDuration <= 0f)
            {
                _atlasFocusing = false;
                SetAtlasScale(zoom);
                SetCameraOffset(_atlasFocusEndOffset);
                return;
            }
            _worldScroll.StopMovement();
            _atlasFocusStartZoom = AtlasZoom;
            _atlasFocusStartOffset = _worldScroll.content.anchoredPosition;
            _atlasFocusTime = 0f;
            _atlasFocusing = true;
        }

        private void UpdateAtlasNavigation()
        {
            if (!UsesPresentedAtlas || !HasAtlasViewport || !_available || _walking || _atlasCinematic ||
                _owner != null && (_owner.IsModalOpen || _owner.IsSelectingWorld)) return;
            if (UpdateAtlasPinch()) return;
            var mouse = Mouse.current;
            if (mouse != null && AtlasLocalPoint(mouse.position.ReadValue(), out Vector2 cursor))
            {
                if (mouse.leftButton.isPressed) _atlasFocusing = false;
                float wheel = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > .01f)
                {
                    _atlasFocusing = false;
                    // Native wheel dents are 120 units. Some backends report normalized scroll instead.
                    float steps = Mathf.Clamp(Mathf.Abs(wheel) > 8f ? wheel / 120f : wheel, -4f, 4f);
                    ZoomAboutAtlasPoint(ClampAtlasZoom(AtlasZoom * Mathf.Pow(_atlasWheelZoomStep, steps)), cursor, cursor);
                    return;
                }
            }
            if (!_atlasFocusing) return;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed)
            {
                _atlasFocusing = false;
                return;
            }
            _atlasFocusTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_atlasFocusTime / Mathf.Max(.01f, _atlasFocusDuration));
            float eased = Mathf.SmoothStep(0f, 1f, t);
            SetAtlasScale(Mathf.Lerp(_atlasFocusStartZoom, _atlasFocusEndZoom, eased));
            SetCameraOffset(Vector2.Lerp(_atlasFocusStartOffset, _atlasFocusEndOffset, eased));
            _atlasFocusing = t < 1f;
        }

        private bool UpdateAtlasPinch()
        {
            bool twoTouches = ReadAtlasTouches(out var first, out var second);
            if (!twoTouches)
            {
                if (!_atlasPinching) return false;
                if (first != null) return true;
                ClearAtlasNavigationInput();
                RefreshAtlasNavigationControls();
                return true;
            }
            Vector2 firstPosition = first.position.ReadValue(), secondPosition = second.position.ReadValue();
            bool firstWithin = AtlasLocalPoint(firstPosition, out Vector2 a), secondWithin = AtlasLocalPoint(secondPosition, out Vector2 b);
            if (!_atlasPinching && (!firstWithin || !secondWithin)) return false;
            _atlasFocusing = false;
            if (!_atlasPinching)
            {
                _atlasPinching = true;
                _worldScroll.StopMovement();
                RefreshAtlasNavigationControls();
            }
            int firstId = first.touchId.ReadValue(), secondId = second.touchId.ReadValue();
            float distance = Vector2.Distance(a, b);
            Vector2 center = (a + b) * .5f;
            if (_atlasPinchDistance > 1f && distance > 1f && _atlasFirstTouch == firstId && _atlasSecondTouch == secondId)
                ZoomAboutAtlasPoint(ClampAtlasZoom(AtlasZoom * distance / _atlasPinchDistance), _atlasPinchCenter, center);
            _atlasFirstTouch = firstId;
            _atlasSecondTouch = secondId;
            _atlasPinchDistance = distance;
            _atlasPinchCenter = center;
            return true;
        }

        private bool AtlasLocalPoint(Vector2 screenPoint, out Vector2 viewportPoint)
        {
            viewportPoint = Vector2.zero;
            if (!HasAtlasViewport) return false;
            var camera = _atlasCanvas != null && _atlasCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? _atlasCanvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_worldScroll.viewport, screenPoint, camera, out Vector2 local)) return false;
            var bounds = _worldScroll.viewport.rect;
            viewportPoint = local - bounds.min;
            return bounds.Contains(local);
        }

        private static bool ReadAtlasTouches(out TouchControl first, out TouchControl second)
        {
            first = second = null;
            var screen = Touchscreen.current;
            if (screen == null) return false;
            foreach (var touch in screen.touches)
            {
                if (!touch.press.isPressed) continue;
                if (first == null) first = touch;
                else { second = touch; return true; }
            }
            return false;
        }
    }
}
