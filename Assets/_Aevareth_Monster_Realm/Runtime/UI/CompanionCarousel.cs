using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Settles the companion gallery onto a choice after dragging, scrolling, or focus changes.</summary>
    [RequireComponent(typeof(ScrollRect))]
    public sealed class CompanionCarousel : MonoBehaviour, IBeginDragHandler, IEndDragHandler, IScrollHandler
    {
        [SerializeField] private ScrollRect _scrollRect;
        [SerializeField] private ChoiceSelectionScreen _selectionScreen;
        [SerializeField] private RectTransform[] _cards = Array.Empty<RectTransform>();
        [SerializeField] private RectTransform[] _portraits = Array.Empty<RectTransform>();

        private const float SnapDuration = 0.22f;
        private const float WheelSettleDelay = 0.15f;
        private RectTransform _viewport;
        private RectTransform[] _cachedCards;
        private RectTransform[] _cachedPortraits;
        private Vector3[] _cardScales = Array.Empty<Vector3>();
        private Vector2[] _portraitPositions = Array.Empty<Vector2>();
        private float[] _portraitOffsets = Array.Empty<float>();
        private Vector2 _lastViewportSize;
        private Vector2 _lastContentSize;
        private GameObject _lastFocusedObject;
        private int _focusedIndex;
        private float _snapStart;
        private float _snapTarget;
        private float _snapElapsed;
        private float _settleAt;
        private float _motionTime;
        private bool _dragging;
        private bool _snapping;
        private bool _wheelPending;
        private bool _pendingFocus;
        private bool _pendingImmediate;

        private void OnEnable()
        {
            CacheReferences();
            CacheTransforms();
            _dragging = _snapping = _wheelPending = _pendingFocus = false;
            _motionTime = 0f;
            _lastFocusedObject = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            CacheGeometry();
        }

        private void Start()
        {
            // Supports references assigned immediately after AddComponent as well as authored scenes.
            CacheReferences();
            if (_cachedCards != _cards || _cachedPortraits != _portraits) CacheTransforms();
        }

        private void OnDisable()
        {
            _dragging = _snapping = _wheelPending = _pendingFocus = false;
            if (_scrollRect != null) _scrollRect.StopMovement();
            RestoreTransforms();
        }

        public void FocusChoice(int index, bool immediate = false)
        {
            if (_cards == null || index < 0 || index >= _cards.Length) return;
            CacheReferences();
            if (_scrollRect == null || _scrollRect.content == null) return;
            if (_cachedCards != _cards || _cachedPortraits != _portraits) CacheTransforms();

            _focusedIndex = index;
            _wheelPending = false;
            _scrollRect.StopMovement();
            if (!HasScrollableBounds())
            {
                _pendingFocus = true;
                _pendingImmediate = immediate;
                return;
            }

            _pendingFocus = false;
            float target = _cards.Length > 1 ? (float)index / (_cards.Length - 1) : 0f;
            if (immediate || AevarethUiPreferences.ReducedMotion)
            {
                _scrollRect.horizontalNormalizedPosition = target;
                _snapping = false;
                return;
            }
            if (_snapping && Mathf.Approximately(_snapTarget, target)) return;
            _snapStart = _scrollRect.horizontalNormalizedPosition;
            _snapTarget = target;
            _snapElapsed = 0f;
            _snapping = true;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || IsLoading()) return;
            _dragging = true;
            _snapping = _wheelPending = _pendingFocus = false;
            if (_scrollRect != null) _scrollRect.StopMovement();
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left || !_dragging) return;
            _dragging = false;
            SelectNearest();
        }

        public void OnScroll(PointerEventData eventData)
        {
            if (IsLoading() || eventData.scrollDelta.sqrMagnitude <= 0f) return;
            // ScrollRect performs the wheel movement; settle later so handler order does not matter.
            _snapping = _pendingFocus = false;
            _wheelPending = true;
            _settleAt = Time.unscaledTime + WheelSettleDelay;
        }

        private void LateUpdate()
        {
            if (_scrollRect == null || _scrollRect.content == null || _cards == null || _cards.Length == 0) return;
            if (_cachedCards != _cards || _cachedPortraits != _portraits) CacheTransforms();
            if (IsLoading())
            {
                _dragging = _snapping = _wheelPending = false;
                _scrollRect.StopMovement();
                return;
            }

            Vector2 viewportSize = _viewport != null ? _viewport.rect.size : Vector2.zero;
            Vector2 contentSize = _scrollRect.content.rect.size;
            bool resized = viewportSize != _lastViewportSize || contentSize != _lastContentSize;
            _lastViewportSize = viewportSize;
            _lastContentSize = contentSize;
            if (resized && !_dragging && !_wheelPending) FocusChoice(_focusedIndex, true);
            if (_pendingFocus && HasScrollableBounds()) FocusChoice(_focusedIndex, _pendingImmediate);

            FollowKeyboardFocus();
            if (_wheelPending && !_dragging && Time.unscaledTime >= _settleAt)
            {
                _wheelPending = false;
                SelectNearest();
            }
            if (_snapping && !_dragging)
            {
                _scrollRect.StopMovement();
                _snapElapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(_snapElapsed / SnapDuration);
                float eased = 1f - Mathf.Pow(1f - progress, 3f);
                _scrollRect.horizontalNormalizedPosition = Mathf.LerpUnclamped(_snapStart, _snapTarget, eased);
                if (progress >= 1f) _snapping = false;
            }

            _motionTime += Time.unscaledDeltaTime;
            AnimateChoices();
        }

        private void SelectNearest()
        {
            if (IsLoading() || _scrollRect == null || _cards == null || _cards.Length == 0) return;
            float position = Mathf.Clamp01(_scrollRect.horizontalNormalizedPosition);
            int index = Mathf.RoundToInt(position * (_cards.Length - 1));
            if (_selectionScreen != null) _selectionScreen.SelectChoice(index);
            FocusChoice(index);
        }

        private void FollowKeyboardFocus()
        {
            GameObject focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (focused == _lastFocusedObject) return;
            _lastFocusedObject = focused;
            if (_dragging || _wheelPending || focused == null) return;
            for (int i = 0; i < _cards.Length; i++)
            {
                if (_cards[i] == null || _cards[i].gameObject != focused) continue;
                if(_selectionScreen!=null)_selectionScreen.SelectChoice(i);
                FocusChoice(i);
                break;
            }
        }

        private void AnimateChoices()
        {
            float center = Mathf.Clamp01(_scrollRect.horizontalNormalizedPosition) * (_cards.Length - 1);
            float blend = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 12f);
            for (int i = 0; i < _cards.Length; i++)
            {
                float emphasis = Mathf.Clamp01(1f - Mathf.Abs(i - center));
                float scale = 0.91f + emphasis * (0.09f + (AevarethUiPreferences.ReducedMotion?0:Mathf.Sin(_motionTime * 1.4f) * 0.003f));
                if (_cards[i] != null)
                    _cards[i].localScale = AevarethUiPreferences.ReducedMotion?_cardScales[i]*scale:Vector3.LerpUnclamped(_cards[i].localScale, _cardScales[i] * scale, blend);

                if (i >= _portraitPositions.Length || _portraits[i] == null) continue;
                RectTransform portrait = _portraits[i];
                Vector2 expected = _portraitPositions[i] + Vector2.up * _portraitOffsets[i];
                // Layout owns the base position and may replace it after a display resize.
                if ((portrait.anchoredPosition - expected).sqrMagnitude > 0.0001f)
                    _portraitPositions[i] = portrait.anchoredPosition;
                _portraitOffsets[i] = AevarethUiPreferences.ReducedMotion?0:Mathf.Sin(_motionTime * 1.35f + i * 0.87f) * (2f + emphasis * 1.5f);
                portrait.anchoredPosition = _portraitPositions[i] + Vector2.up * _portraitOffsets[i];
            }
        }

        private void CacheReferences()
        {
            if (_scrollRect == null) _scrollRect = GetComponent<ScrollRect>();
            if (_scrollRect != null)
                _viewport = _scrollRect.viewport != null ? _scrollRect.viewport : (RectTransform)_scrollRect.transform;
        }

        private bool HasScrollableBounds()
        {
            return _cards.Length <= 1 || (_viewport != null && _viewport.rect.width > 0f &&
                _scrollRect.content.rect.width > _viewport.rect.width + 0.01f);
        }

        private bool IsLoading() => _selectionScreen != null && _selectionScreen.IsLoading;

        private void CacheGeometry()
        {
            _lastViewportSize = _viewport != null ? _viewport.rect.size : Vector2.zero;
            _lastContentSize = _scrollRect != null && _scrollRect.content != null
                ? _scrollRect.content.rect.size : Vector2.zero;
        }

        private void CacheTransforms()
        {
            RestoreTransforms();
            _cachedCards = _cards;
            _cachedPortraits = _portraits;
            int count = _cards != null ? _cards.Length : 0;
            _cardScales = new Vector3[count];
            for (int i = 0; i < count; i++)
                _cardScales[i] = _cards[i] != null ? _cards[i].localScale : Vector3.one;
            int portraits = _portraits != null ? Mathf.Min(count, _portraits.Length) : 0;
            _portraitPositions = new Vector2[portraits];
            _portraitOffsets = new float[portraits];
            for (int i = 0; i < portraits; i++)
                if (_portraits[i] != null) _portraitPositions[i] = _portraits[i].anchoredPosition;
        }

        private void RestoreTransforms()
        {
            for (int i = 0; i < _cardScales.Length; i++)
                if (_cachedCards[i] != null) _cachedCards[i].localScale = _cardScales[i];
            for (int i = 0; i < _portraitPositions.Length; i++)
            {
                RectTransform portrait = _cachedPortraits[i];
                if (portrait == null) continue;
                Vector2 expected = _portraitPositions[i] + Vector2.up * _portraitOffsets[i];
                if ((portrait.anchoredPosition - expected).sqrMagnitude <= 0.0001f)
                    portrait.anchoredPosition = _portraitPositions[i];
            }
        }
    }
}
