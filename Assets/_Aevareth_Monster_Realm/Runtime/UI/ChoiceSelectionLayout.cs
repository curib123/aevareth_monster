using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Fits the portrait selection composition inside the current display's safe area.</summary>
    [ExecuteAlways, RequireComponent(typeof(Canvas))]
    public sealed class ChoiceSelectionLayout : MonoBehaviour
    {
        [SerializeField] private bool _isCharacterSelection;
        [SerializeField] private bool _celestialCards;
        [SerializeField] private RectTransform _background;
        [SerializeField] private RectTransform _safeArea;
        [SerializeField] private RectTransform _eyebrow;
        [SerializeField] private RectTransform _title;
        [SerializeField] private RectTransform _subtitle;
        [SerializeField] private RectTransform _backButton;
        [SerializeField] private RectTransform _detailTitle;
        [SerializeField] private RectTransform _detailDescription;
        [SerializeField] private RectTransform _confirmButton;
        [SerializeField] private RectTransform _errorLabel;
        [SerializeField] private RectTransform _detailPanel;
        [SerializeField] private RectTransform _headerRule;
        [SerializeField] private RectTransform _stepOrnament;
        [SerializeField] private RectTransform _identityPanel;
        [SerializeField] private RectTransform _nameLabel;
        [SerializeField] private RectTransform _ageLabel;
        [SerializeField] private RectTransform _nameInput;
        [SerializeField] private RectTransform _ageInput;
        [SerializeField] private RectTransform _carouselViewport;
        [SerializeField] private RectTransform _carouselContent;
        [SerializeField] private RectTransform _swipeHint;
        [SerializeField] private RectTransform[] _cards;
        [SerializeField] private RectTransform[] _portraits;
        [SerializeField] private RectTransform[] _names;
        [SerializeField] private RectTransform[] _types;
        [SerializeField] private RectTransform[] _states;
        [SerializeField] private RectTransform[] _cardRules;

        [SerializeField] private GildedLayout _gildedLayout;
        private Canvas _canvas;
        private RectTransform _canvasRect;
        private Vector2 _lastSize,_lastCarouselSize;
        private Vector2 _lastDisplay;
        private Rect _lastSafeArea;
        private bool _hasApplied;
        private Image _coverImage;
        private Sprite _lastCoverSprite;

        private void OnEnable()
        {
            _hasApplied = false;
            ApplyLayout();
        }

        private void LateUpdate()
        {
            if(_gildedLayout!=null){if(_carouselViewport!=null&&_carouselViewport.rect.size!=_lastCarouselSize)ApplyHorizontalCards();return;}
            CacheCanvas();
            GetDisplayBounds(out Vector2 display, out Rect safeArea);
            if (_canvasRect != null && (!_hasApplied || _canvasRect.rect.size != _lastSize ||
                display != _lastDisplay || safeArea != _lastSafeArea ||
                (_coverImage != null && _coverImage.sprite != _lastCoverSprite)))
                ApplyLayout();
        }

        public void ApplyLayout()
        {
            if (_gildedLayout != null) { _gildedLayout.ApplyLayout(); if(!_isCharacterSelection&&_carouselViewport!=null)ApplyHorizontalCards(); return; }
            CacheCanvas();
            if (_canvasRect == null || _background == null || _safeArea == null || _cards == null)
                return;
            Vector2 canvasSize = _canvasRect.rect.size;
            GetDisplayBounds(out Vector2 display, out Rect safeArea);
            if (canvasSize.x <= 0 || canvasSize.y <= 0 || display.x <= 0 || display.y <= 0)
                return;

            PortraitResponsiveMetrics metrics = PortraitResponsiveLayout.Calculate(canvasSize, display, safeArea);
            PortraitResponsiveLayout.ApplyRoot(_safeArea, metrics);
            Image cover = _background.GetComponent<Image>();
            float aspect = cover != null && cover.sprite != null
                ? cover.sprite.rect.width / cover.sprite.rect.height : 941f / 1672f;
            float coverWidth = Mathf.Max(canvasSize.x, canvasSize.y * aspect);
            _background.anchorMin = _background.anchorMax = new Vector2(0.5f, 0.5f);
            _background.pivot = new Vector2(0.5f, 0.5f);
            _background.anchoredPosition = Vector2.zero;
            _background.sizeDelta = new Vector2(coverWidth, coverWidth / aspect);

            // Header/footer retain their touch sizes; the card area receives all extra height.
            float width = metrics.LogicalSize.x;
            float height = metrics.LogicalSize.y;
            const float originX = 0f, originY = 0f, unit = 1f;
            float inset = 64f * unit;
            float contentWidth = width - inset * 2f;
            if (!_isCharacterSelection && _celestialCards)
            {
                ApplyCelestialLayout(width, height, contentWidth);
                _lastSize = canvasSize; _lastDisplay = display; _lastSafeArea = safeArea;
                _lastCoverSprite = cover != null ? cover.sprite : null; _hasApplied = true;
                return;
            }

            PlaceInSafeArea(_backButton, originX, originY, inset + 92f * unit,
                height - 82f * unit, 200f * unit, 132f * unit);
            PlaceInSafeArea(_eyebrow, originX, originY, width * 0.58f,
                height - 72f * unit, width * 0.54f, 42f * unit);
            PlaceInSafeArea(_stepOrnament, originX, originY, width - inset - 16f * unit,
                height - 72f * unit, 32f * unit, 32f * unit);
            PlaceInSafeArea(_title, originX, originY, width * 0.5f,
                height - 202f * unit, contentWidth, 94f * unit);
            PlaceInSafeArea(_subtitle, originX, originY, width * 0.5f,
                height - 290f * unit, contentWidth, 54f * unit);
            PlaceInSafeArea(_headerRule, originX, originY, width * 0.5f,
                height - 342f * unit, contentWidth * 0.84f, 2f * unit);

            float cardTop = height - 390f * unit;
            float cardBottom = (_isCharacterSelection ? 990f : 560f) * unit;
            float cardAreaHeight = cardTop - cardBottom;
            float gap = (_isCharacterSelection ? 28f : 24f) * unit;

            ScrollRect carousel = _carouselViewport != null ? _carouselViewport.GetComponent<ScrollRect>() : null;
            float scrollPosition = carousel != null && carousel.content != null
                ? Mathf.Clamp01(carousel.horizontalNormalizedPosition) : 0f;
            float companionCardWidth = contentWidth * 0.76f;
            float viewportWidth = width;
            float contentPadding = (viewportWidth - companionCardWidth) * 0.5f;
            if (!_isCharacterSelection)
            {
                PlaceInSafeArea(_carouselViewport, originX, originY, width * 0.5f,
                    cardBottom + cardAreaHeight * 0.5f, viewportWidth, cardAreaHeight);
                if (_carouselContent != null)
                {
                    _carouselContent.anchorMin = _carouselContent.anchorMax = new Vector2(0f, 0.5f);
                    _carouselContent.pivot = new Vector2(0f, 0.5f);
                    _carouselContent.anchoredPosition = Vector2.zero;
                    _carouselContent.sizeDelta = new Vector2(viewportWidth + Mathf.Max(0, _cards.Length - 1)
                        * (companionCardWidth + gap), cardAreaHeight);
                }
                PlaceInSafeArea(_swipeHint, originX, originY, width * 0.5f,
                    518f * unit, contentWidth, 34f * unit);
            }

            for (int i = 0; i < _cards.Length; i++)
            {
                float cardWidth;
                float cardHeight;
                if (_isCharacterSelection)
                {
                    cardWidth = (contentWidth - (_cards.Length - 1) * gap) / _cards.Length;
                    cardHeight = cardAreaHeight;
                    float centerX = inset + cardWidth * 0.5f + i * (cardWidth + gap);
                    PlaceInSafeArea(_cards[i], originX, originY, centerX,
                        cardBottom + cardHeight * 0.5f, cardWidth, cardHeight);

                    float portraitHeight = Mathf.Max(1f, cardHeight - 222f);
                    PlaceAt(_portraits, i, cardWidth * 0.5f, 204f + portraitHeight * .5f,
                        cardWidth * 0.98f, portraitHeight);
                    PlaceAt(_cardRules, i, cardWidth * 0.5f, 182f,
                        cardWidth * 0.78f, 2f * unit);
                    PlaceAt(_names, i, cardWidth * 0.5f, 131f,
                        cardWidth * 0.86f, 56f * unit);
                    PlaceAt(_types, i, cardWidth * 0.5f, 76f,
                        cardWidth * 0.86f, 32f * unit);
                    PlaceAt(_states, i, cardWidth * 0.5f, 32f,
                        cardWidth * 0.86f, 32f * unit);
                }
                else
                {
                    cardWidth = companionCardWidth;
                    cardHeight = cardAreaHeight * 0.94f;
                    Place(_cards[i], contentPadding + cardWidth * 0.5f + i * (cardWidth + gap),
                        cardAreaHeight * 0.5f, cardWidth, cardHeight);

                    float portraitHeight = Mathf.Max(1f, cardHeight - 260f);
                    PlaceAt(_portraits, i, cardWidth * 0.5f, 240f + portraitHeight * .5f,
                        cardWidth * 0.96f, portraitHeight);
                    PlaceAt(_cardRules, i, cardWidth * 0.5f, 215f,
                        cardWidth * 0.78f, 2f * unit);
                    PlaceAt(_names, i, cardWidth * 0.5f, 155f,
                        cardWidth * 0.86f, 70f * unit);
                    PlaceAt(_types, i, cardWidth * 0.5f, 80f,
                        cardWidth * 0.86f, 42f * unit);
                    PlaceAt(_states, i, cardWidth * 0.5f, 32f,
                        cardWidth * 0.86f, 32f * unit);
                }
            }

            if (_isCharacterSelection)
            {
                PlaceInSafeArea(_identityPanel, originX, originY, width * 0.5f,
                    790f * unit, contentWidth, 280f * unit);
                float fieldLeft = inset + 56f * unit;
                float fieldGap = 30f * unit;
                float fieldWidth = contentWidth - 112f * unit;
                float ageWidth = 188f * unit;
                float nameWidth = fieldWidth - fieldGap - ageWidth;
                float nameX = fieldLeft + nameWidth * 0.5f;
                float ageX = fieldLeft + nameWidth + fieldGap + ageWidth * 0.5f;
                PlaceInSafeArea(_nameLabel, originX, originY, nameX, 865f * unit,
                    nameWidth, 40f * unit);
                PlaceInSafeArea(_ageLabel, originX, originY, ageX, 865f * unit,
                    ageWidth, 40f * unit);
                PlaceInSafeArea(_nameInput, originX, originY, nameX, 770f * unit,
                    nameWidth, 104f * unit);
                PlaceInSafeArea(_ageInput, originX, originY, ageX, 770f * unit,
                    ageWidth, 104f * unit);
            }

            if (carousel != null && carousel.content != null && _carouselContent != null)
            {
                _carouselViewport.ForceUpdateRectTransforms();
                _carouselContent.ForceUpdateRectTransforms();
                carousel.StopMovement();
                carousel.horizontalNormalizedPosition = scrollPosition;
            }

            PlaceInSafeArea(_detailPanel, originX, originY, width * 0.5f,
                358f * unit, contentWidth, 190f * unit);
            PlaceInSafeArea(_detailTitle, originX, originY, width * 0.5f,
                397f * unit, contentWidth - 72f * unit, 54f * unit);
            PlaceInSafeArea(_detailDescription, originX, originY, width * 0.5f,
                327f * unit, contentWidth - 88f * unit, 80f * unit);
            PlaceInSafeArea(_confirmButton, originX, originY, width * 0.5f,
                168f * unit, contentWidth, 132f * unit);
            PlaceInSafeArea(_errorLabel, originX, originY, width * 0.5f,
                (_isCharacterSelection ? 950f : 60f) * unit, contentWidth,
                (_isCharacterSelection ? 32f : 44f) * unit);
            _lastSize = canvasSize;
            _lastDisplay = display;
            _lastSafeArea = safeArea;
            _lastCoverSprite = cover != null ? cover.sprite : null;
            _hasApplied = true;
        }

        private void ApplyHorizontalCards()
        {
            if(_carouselContent==null||_cards==null||_cards.Length==0)return;
            float width=_carouselViewport.rect.width,height=_carouselViewport.rect.height;_lastCarouselSize=_carouselViewport.rect.size;
            float cardWidth=width*.80f,gap=width*.045f;
            var scroll=_carouselViewport.GetComponent<ScrollRect>();float position=scroll!=null?Mathf.Clamp01(scroll.horizontalNormalizedPosition):0;
            _carouselContent.anchorMin=_carouselContent.anchorMax=new Vector2(0,.5f);_carouselContent.pivot=new Vector2(0,.5f);
            _carouselContent.sizeDelta=new Vector2(width+(_cards.Length-1)*(cardWidth+gap),height);
            for(int i=0;i<_cards.Length;i++)
            {
                Place(_cards[i],width*.5f+i*(cardWidth+gap),height*.5f,cardWidth,height*.94f);
                _cards[i].GetComponent<MonsterCardPanel>()?.FitPortrait();
            }
            if(scroll!=null){scroll.horizontal=true;scroll.vertical=false;scroll.StopMovement();scroll.horizontalNormalizedPosition=position;}
        }

        private void CacheCanvas()
        {
            if (_canvas == null) _canvas = GetComponent<Canvas>();
            if (_canvasRect == null) _canvasRect = transform as RectTransform;
            if (_coverImage == null && _background != null) _coverImage = _background.GetComponent<Image>();
        }

        private void ApplyCelestialLayout(float width, float height, float contentWidth)
        {
            Place(_backButton, 120, height - 74, 150, 100);
            Place(_eyebrow, width * .60f, height - 68, width * .64f, 42);
            Place(_title, width * .5f, height - 188, contentWidth, 96);
            Place(_subtitle, width * .5f, height - 268, contentWidth, 54);
            Place(_headerRule, width * .5f, height - 318, contentWidth, 2);
            if (_stepOrnament != null) _stepOrnament.gameObject.SetActive(false);
            float bottom = 510, top = height - 356, gap = 24;
            float cardHeight = Mathf.Min(500, (top - bottom - gap * 2) / 3);
            for (int i = 0; i < _cards.Length; i++)
            {
                Place(_cards[i], width * .5f, top - cardHeight * .5f - i * (cardHeight + gap), contentWidth, cardHeight);
                _cards[i].GetComponent<MonsterCardPanel>()?.FitPortrait();
            }
            Place(_detailPanel, width * .5f, 364, contentWidth, 154);
            Place(_detailTitle, width * .5f, 404, contentWidth - 64, 48);
            Place(_detailDescription, width * .5f, 339, contentWidth - 64, 70);
            Place(_confirmButton, width * .5f, 181, contentWidth, 128);
            Place(_errorLabel, width * .5f, 70, contentWidth, 52);
        }

        private void GetDisplayBounds(out Vector2 display, out Rect safeArea)
        {
            Camera camera = _canvas != null ? _canvas.worldCamera : null;
            if (camera != null && camera.targetTexture != null)
            {
                display = new Vector2(camera.targetTexture.width, camera.targetTexture.height);
                safeArea = new Rect(Vector2.zero, display);
                return;
            }
            display = new Vector2(Screen.width, Screen.height);
            safeArea = Screen.safeArea;
            if (safeArea.width <= 0 || safeArea.height <= 0) safeArea = new Rect(Vector2.zero, display);
        }

        private static void PlaceAt(RectTransform[] rects, int index, float x, float y, float width, float height)
        {
            if (rects != null && index < rects.Length) Place(rects[index], x, y, width, height);
        }

        private static void PlaceInSafeArea(RectTransform rect, float originX, float originY,
            float x, float y, float width, float height)
        {
            Place(rect, originX + x, originY + y, width, height);
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            if (rect == null) return;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
