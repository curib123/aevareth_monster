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
        private Button _previousArrow, _nextArrow;
        public Button PreviousArrow => _previousArrow;
        public Button NextArrow => _nextArrow;

        private void OnEnable()
        {
            CacheReferences();
            CacheTransforms();
            _dragging = _snapping = _wheelPending = _pendingFocus = false;
            _motionTime = 0f;
            _lastFocusedObject = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            CacheGeometry();
            ApplyNavigationHints();
        }

        private void Start()
        {
            // Supports references assigned immediately after AddComponent as well as authored scenes.
            CacheReferences();
            if (_cachedCards != _cards || _cachedPortraits != _portraits) CacheTransforms();
            ApplyNavigationHints();
        }

        private void OnDisable()
        {
            _dragging = _snapping = _wheelPending = _pendingFocus = false;
            if (_scrollRect != null) _scrollRect.StopMovement();
            RestoreTransforms();
            if (_previousArrow != null) _previousArrow.gameObject.SetActive(false);
            if (_nextArrow != null) _nextArrow.gameObject.SetActive(false);
        }

        /// <summary>Small visual chevrons retain generous touch targets outside the scroll content.</summary>
        public void ApplyNavigationHints()
        {
            if (!isActiveAndEnabled) return;
            CacheReferences();
            if (_selectionScreen == null || _viewport == null || _cards == null || _cards.Length < 2) return;
            if (_previousArrow == null) _previousArrow = CreateArrow(_viewport, "Starter Previous Arrow", "<", -1);
            if (_nextArrow == null) _nextArrow = CreateArrow(_viewport, "Starter Next Arrow", ">", 1);
            _previousArrow.gameObject.SetActive(true); _nextArrow.gameObject.SetActive(true);
            AnchorArrow(_previousArrow, false); AnchorArrow(_nextArrow, true);
            int index = _selectionScreen.SelectedIndex;
            Button current = index >= 0 && index < _cards.Length ? _cards[index].GetComponent<Button>() : null;
            bool available = isActiveAndEnabled && !IsLoading() && current != null && current.IsInteractable();
            _previousArrow.interactable = available && index > 0;
            _nextArrow.interactable = available && index + 1 < _cards.Length;
            _previousArrow.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = current, selectOnUp = current, selectOnDown = current };
            _nextArrow.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = current, selectOnUp = current, selectOnDown = current };
        }
        private void AnchorArrow(Button arrow, bool right)
        {
            var rect = (RectTransform)arrow.transform;
            if (rect.parent != _viewport) rect.SetParent(_viewport, false);
            rect.anchorMin = rect.anchorMax = new Vector2(right ? 1 : 0, .5f);
            rect.pivot = Vector2.one * .5f; rect.sizeDelta = new Vector2(144f, 144f);
            rect.anchoredPosition = new Vector2(right ? -72f : 72f, 0);
            rect.SetAsLastSibling();
        }
        private Button CreateArrow(RectTransform parent, string name, string glyph, int direction)
        {
            var rect = CommerceUi.Rect(name, parent);
            var hit = rect.gameObject.AddComponent<Image>(); hit.color = Color.clear; hit.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            var mark = CommerceUi.Rect("Minimal Chevron", rect).gameObject.AddComponent<StarterChevronGraphic>();
            mark.PointsRight = direction > 0; mark.color = CommerceUi.Ink; mark.raycastTarget = false;
            button.targetGraphic = mark;
            var colors = button.colors; colors.normalColor = Color.white;
            colors.highlightedColor = colors.selectedColor = new Color(1f, .88f, .56f);
            colors.pressedColor = new Color(.70f, .50f, .20f); colors.disabledColor = new Color(1f, 1f, 1f, .22f);
            button.colors = colors;
            button.onClick.AddListener(() => StepChoice(direction));
            return button;
        }
        private void StepChoice(int direction)
        {
            if (!isActiveAndEnabled || IsLoading() || _selectionScreen == null) return;
            int current = _selectionScreen.SelectedIndex;
            if (current < 0 || current >= _cards.Length || _cards[current] == null) return;
            var choice = _cards[current].GetComponent<Button>();
            if (choice == null || !choice.IsInteractable()) return;
            int index = _selectionScreen.SelectedIndex + direction;
            if (index < 0 || index >= _cards.Length) return;
            if (Application.isPlaying) _selectionScreen.SelectChoice(index); else _selectionScreen.PreviewChoice(index);
            if (EventSystem.current != null && _cards[index] != null)
                EventSystem.current.SetSelectedGameObject(_cards[index].gameObject);
            ApplyNavigationHints();
        }
        private void OnDestroy()
        {
            foreach (var arrow in new[] { _previousArrow, _nextArrow })
                if (arrow != null)
                {
                    if (Application.isPlaying) Destroy(arrow.gameObject); else DestroyImmediate(arrow.gameObject);
                }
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
                if (_previousArrow != null) _previousArrow.interactable = false;
                if (_nextArrow != null) _nextArrow.interactable = false;
                return;
            }

            Vector2 viewportSize = _viewport != null ? _viewport.rect.size : Vector2.zero;
            Vector2 contentSize = _scrollRect.content.rect.size;
            bool resized = viewportSize != _lastViewportSize || contentSize != _lastContentSize;
            _lastViewportSize = viewportSize;
            _lastContentSize = contentSize;
            if (resized || _previousArrow == null || _nextArrow == null) ApplyNavigationHints();
            int selected = _selectionScreen != null ? _selectionScreen.SelectedIndex : -1;
            Button selectedButton = selected >= 0 && selected < _cards.Length && _cards[selected] != null ? _cards[selected].GetComponent<Button>() : null;
            bool available = selectedButton != null && selectedButton.IsInteractable();
            if (_previousArrow != null) _previousArrow.interactable = available && selected > 0;
            if (_nextArrow != null) _nextArrow.interactable = available && selected + 1 < _cards.Length;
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

    /// <summary>Native geometry keeps navigation hints independent of the decorative font's glyph coverage.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class StarterChevronGraphic : MaskableGraphic
    {
        public bool PointsRight { get; set; }
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            float direction = PointsRight ? 1f : -1f;
            var center = rectTransform.rect.center;
            Vector2 top = center + new Vector2(-18f * direction, 30f);
            Vector2 tip = center + new Vector2(18f * direction, 0);
            Vector2 bottom = center + new Vector2(-18f * direction, -30f);
            Arm(mesh, top, tip); Arm(mesh, tip, bottom);
        }
        private void Arm(VertexHelper mesh, Vector2 start, Vector2 end)
        {
            Vector2 delta = (end - start).normalized;
            Vector2 side = new Vector2(-delta.y, delta.x) * 4.5f;
            int index = mesh.currentVertCount;
            mesh.AddVert(start - side, color, Vector2.zero); mesh.AddVert(start + side, color, Vector2.zero);
            mesh.AddVert(end + side, color, Vector2.zero); mesh.AddVert(end - side, color, Vector2.zero);
            mesh.AddTriangle(index, index + 1, index + 2); mesh.AddTriangle(index, index + 2, index + 3);
        }
    }
}
