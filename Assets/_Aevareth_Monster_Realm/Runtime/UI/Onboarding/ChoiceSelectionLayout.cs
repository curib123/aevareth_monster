using UnityEngine;
using UnityEngine.InputSystem;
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
        [Tooltip("Starter card width as a fraction of the carousel viewport.")]
        [SerializeField, Range(.5f, 1f)] private float _starterCardWidthFraction = .68f;
        [SerializeField] private RectTransform _swipeHint;
        [SerializeField] private RectTransform[] _cards;
        [SerializeField] private RectTransform[] _portraits;
        [SerializeField] private RectTransform[] _names;
        [SerializeField] private RectTransform[] _types;
        [SerializeField] private RectTransform[] _states;
        [SerializeField] private RectTransform[] _cardRules;
        [Tooltip("Authored portrait/header decoration hidden only while editing above the software keyboard.")]
        [SerializeField] private GameObject[] _keyboardHidden = System.Array.Empty<GameObject>();

        [SerializeField] private GildedLayout _gildedLayout;
        private Canvas _canvas;
        private RectTransform _canvasRect;
        private Vector2 _lastSize,_lastCarouselSize;
        private Vector2 _lastDisplay;
        private Rect _lastSafeArea;
        private bool _hasApplied;
        private Image _coverImage;
        private Sprite _lastCoverSprite;
        private InputField _nameField,_ageField;
        private KeyboardPlacement[] _keyboardBaseline,_keyboardApplied;
        private KeyboardText[] _keyboardTextBaseline;
        private bool[] _keyboardVisibilityBaseline;
        private Vector2 _keyboardDisplay,_keyboardRootSize;
        private Rect _keyboardSafe,_keyboardArea;
        private bool _keyboardFallback;

        private struct KeyboardPlacement
        {
            public RectTransform Target;
            public Vector2 Min,Max,Pivot,Position,Size;
            public KeyboardPlacement(RectTransform target)
            {Target=target;Min=target.anchorMin;Max=target.anchorMax;Pivot=target.pivot;Position=target.anchoredPosition;Size=target.sizeDelta;}
            public bool Matches()=>Target!=null&&Target.anchorMin==Min&&Target.anchorMax==Max&&Target.pivot==Pivot&&Target.anchoredPosition==Position&&Target.sizeDelta==Size;
            public void Restore(){if(Target==null)return;Target.anchorMin=Min;Target.anchorMax=Max;Target.pivot=Pivot;Target.anchoredPosition=Position;Target.sizeDelta=Size;}
        }
        private struct KeyboardText
        {
            public Text Target;public int Size,Min,Max;public bool BestFit;
            public KeyboardText(Text target){Target=target;Size=target.fontSize;Min=target.resizeTextMinSize;Max=target.resizeTextMaxSize;BestFit=target.resizeTextForBestFit;}
            public void Restore(){if(Target==null)return;Target.fontSize=Size;Target.resizeTextMinSize=Min;Target.resizeTextMaxSize=Max;Target.resizeTextForBestFit=BestFit;}
        }

        private void OnEnable()
        {
            _hasApplied = false;
            Canvas.willRenderCanvases+=UpdateKeyboardLayout;
            ApplyLayout();
        }

        private void OnDisable()
        {Canvas.willRenderCanvases-=UpdateKeyboardLayout;RestoreKeyboardLayout();}

        private void LateUpdate()
        {
            CacheCanvas();
            GetDisplayBounds(out Vector2 display, out Rect safeArea);
            if(_gildedLayout!=null)
            {
                if(_canvasRect!=null&&(!_hasApplied||_lastSize!=_canvasRect.rect.size||display!=_lastDisplay||safeArea!=_lastSafeArea))ApplyLayout();
                if(!_isCharacterSelection&&_carouselViewport!=null&&_carouselViewport.rect.size!=_lastCarouselSize)ApplyHorizontalCards();
                UpdateKeyboardLayout();return;
            }
            if (_canvasRect != null && (!_hasApplied || _canvasRect.rect.size != _lastSize ||
                display != _lastDisplay || safeArea != _lastSafeArea ||
                (_coverImage != null && _coverImage.sprite != _lastCoverSprite)))
                ApplyLayout();
            UpdateKeyboardLayout();
        }

        public void ApplyLayout()
        {
            CacheCanvas();
            RestoreKeyboardLayout();
            if (_gildedLayout != null)
            {
                _gildedLayout.ApplyLayout();if(!_isCharacterSelection&&_carouselViewport!=null)ApplyHorizontalCards();
                GetDisplayBounds(out _lastDisplay,out _lastSafeArea);_lastSize=_canvasRect!=null?_canvasRect.rect.size:Vector2.zero;_hasApplied=true;
                UpdateKeyboardLayout();return;
            }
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
            UpdateKeyboardLayout();
        }

        private void UpdateKeyboardLayout()
        {
            if(!Application.isPlaying||!_isCharacterSelection)return;
            CacheCanvas();GetDisplayBounds(out var display,out var safe);
            if(_nameField==null&&_nameInput!=null)_nameField=_nameInput.GetComponent<InputField>();
            if(_ageField==null&&_ageInput!=null)_ageField=_ageInput.GetComponent<InputField>();
            bool focused=(_nameField!=null&&_nameField.isFocused)||(_ageField!=null&&_ageField.isFocused);
            bool pointerInteraction=false;
            if(_keyboardBaseline!=null)
                foreach(var device in InputSystem.devices)
                    if(device is Pointer pointer && (pointer.press.isPressed || pointer.press.wasReleasedThisFrame))
                    {pointerInteraction=true;break;}
            ApplyKeyboardLayout(display,safe,TouchScreenKeyboard.area,TouchScreenKeyboard.visible,focused,
                Application.platform==RuntimePlatform.Android,pointerInteraction);
        }

        /// <summary>Applies native keyboard geometry without changing focus, input state or authored placements.</summary>
        public void ApplyKeyboardLayout(Vector2 display,Rect safeArea,Rect keyboardArea,bool keyboardVisible,bool identityInputFocused,bool androidAreaFallback,bool pointerInteractionActive=false)
        {
            CacheCanvas();
            if(!_isCharacterSelection||_canvasRect==null||_safeArea==null||_identityPanel==null||_nameInput==null||_ageInput==null||_confirmButton==null)return;
            if(display.x<=0||display.y<=0){RestoreKeyboardLayout();return;}
            Rect screen=new Rect(Vector2.zero,display);
            if(safeArea.width<=0||safeArea.height<=0)safeArea=screen;
            safeArea=Intersection(screen,safeArea);
            // Selecting Continue blurs the field on pointer-down. Keep its target fixed through release,
            // including the frame in which the native keyboard closes, so the same tap can finish.
            if(_keyboardBaseline!=null&&pointerInteractionActive&&_keyboardDisplay==display&&
                _keyboardSafe==safeArea&&_keyboardRootSize==_safeArea.rect.size)return;
            // Focus can transfer between the fields or onto Continue before the IME finishes closing.
            // Only an identity field may open this mode; blur alone must not move an already-open form.
            if(!keyboardVisible||(!identityInputFocused&&_keyboardBaseline==null)){RestoreKeyboardLayout();return;}
            // Android can report a visible software keyboard with an empty area. Focus alone never implies one.
            if(keyboardArea.width<=0||keyboardArea.height<=0)
            {
                if(!androidAreaFallback){RestoreKeyboardLayout();return;}
                keyboardArea=new Rect(0,0,display.x,display.y*.42f);
            }
            else if(androidAreaFallback)
            {
                // GameActivity reports IME bounds from the top; the canvas uses a bottom origin.
                keyboardArea.y=display.y-keyboardArea.yMax;
            }
            keyboardArea=Intersection(screen,keyboardArea);
            if(Intersection(safeArea,keyboardArea).height<=0||Intersection(safeArea,keyboardArea).width<=0){RestoreKeyboardLayout();return;}
            bool unchanged=_keyboardApplied!=null&&_keyboardDisplay==display&&_keyboardSafe==safeArea&&_keyboardArea==keyboardArea&&_keyboardRootSize==_safeArea.rect.size&&_keyboardFallback==androidAreaFallback;
            if(unchanged){foreach(var placement in _keyboardApplied)if(!placement.Matches()){unchanged=false;break;}if(unchanged)return;}
            RestoreKeyboardLayout();
            // Another responsive pass may have run since the keyboard opened; reacquire its current baseline.
            if(_gildedLayout!=null)_gildedLayout.ApplyLayout();
            var targets=new[]{_identityPanel,_nameLabel,_ageLabel,_nameInput,_ageInput,_confirmButton,_errorLabel};
            _keyboardBaseline=Capture(targets);
            _keyboardVisibilityBaseline=new bool[_keyboardHidden.Length];
            for(int i=0;i<_keyboardHidden.Length;i++)
                if(_keyboardHidden[i]!=null)
                {_keyboardVisibilityBaseline[i]=_keyboardHidden[i].activeSelf;_keyboardHidden[i].SetActive(false);}
            var textStates=new System.Collections.Generic.List<KeyboardText>();
            foreach(var field in new[]{_nameInput,_ageInput})foreach(var text in field.GetComponentsInChildren<Text>(true)){textStates.Add(new KeyboardText(text));text.fontSize=Mathf.Max(40,text.fontSize);text.resizeTextForBestFit=false;}
            foreach(var field in new[]{_nameLabel,_ageLabel})if(field!=null&&field.TryGetComponent<Text>(out var text)){textStates.Add(new KeyboardText(text));text.fontSize=Mathf.Max(36,text.fontSize);text.resizeTextForBestFit=false;}
            _keyboardTextBaseline=textStates.ToArray();
            Bounds bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(_canvasRect,_safeArea);
            float sx=bounds.size.x/_safeArea.rect.width,sy=bounds.size.y/_safeArea.rect.height;
            if(sx<=0||sy<=0){RestoreKeyboardLayout();return;}
            float rootLeft=bounds.min.x-_canvasRect.rect.xMin,rootBottom=bounds.min.y-_canvasRect.rect.yMin;
            float left=Mathf.Max(0,(safeArea.xMin/display.x*_canvasRect.rect.width-rootLeft)/sx);
            float right=Mathf.Min(_safeArea.rect.width,(safeArea.xMax/display.x*_canvasRect.rect.width-rootLeft)/sx);
            float bottom=Mathf.Max(0,(Mathf.Max(safeArea.yMin,keyboardArea.yMax)/display.y*_canvasRect.rect.height-rootBottom)/sy);
            float top=Mathf.Min(_safeArea.rect.height,(safeArea.yMax/display.y*_canvasRect.rect.height-rootBottom)/sy);
            float margin=24,control=Mathf.Max(144,44/(sy*_canvasRect.rect.height/display.y));
            float label=48,error=60,gap=12,panelHeight=margin*2+label+gap+control+gap+error+gap+control;
            bool compact=top-bottom<panelHeight+margin;
            if(compact)panelHeight=margin*2+label+gap+control+gap+error;
            float panelBottom=bottom+margin;
            // The supported portrait keyboards leave room for this form. Never scale down native controls to fit.
            float width=Mathf.Max(1,right-left-margin*2),x=(left+right)*.5f;
            Place(_identityPanel,x,panelBottom+panelHeight*.5f,width,panelHeight);
            float fieldTop=panelBottom+panelHeight-margin-label-gap;
            float innerLeft=left+margin*2,innerWidth=right-left-margin*4,fieldGap=24;
            float ageWidth=compact?Mathf.Max(144,innerWidth*.19f):Mathf.Max(188,innerWidth*.24f);
            float confirmWidth=compact?Mathf.Max(264,innerWidth*.31f):innerWidth;
            float nameWidth=innerWidth-ageWidth-fieldGap-(compact?confirmWidth+fieldGap:0);
            float nameX=innerLeft+nameWidth*.5f,ageX=innerLeft+nameWidth+fieldGap+ageWidth*.5f;
            Place(_nameLabel,nameX,fieldTop+gap+label*.5f,nameWidth,label);
            Place(_ageLabel,ageX,fieldTop+gap+label*.5f,ageWidth,label);
            Place(_nameInput,nameX,fieldTop-control*.5f,nameWidth,control);
            Place(_ageInput,ageX,fieldTop-control*.5f,ageWidth,control);
            Place(_errorLabel,x,fieldTop-control-gap-error*.5f,innerWidth,error);
            Place(_confirmButton,compact?right-margin*2-confirmWidth*.5f:x,
                compact?fieldTop-control*.5f:panelBottom+margin+control*.5f,confirmWidth,control);
            _keyboardDisplay=display;_keyboardSafe=safeArea;_keyboardArea=keyboardArea;_keyboardRootSize=_safeArea.rect.size;_keyboardFallback=androidAreaFallback;
            _keyboardApplied=Capture(targets);
        }

        private static Rect Intersection(Rect a,Rect b)
        {float left=Mathf.Max(a.xMin,b.xMin),bottom=Mathf.Max(a.yMin,b.yMin);return new Rect(left,bottom,Mathf.Max(0,Mathf.Min(a.xMax,b.xMax)-left),Mathf.Max(0,Mathf.Min(a.yMax,b.yMax)-bottom));}
        private static KeyboardPlacement[] Capture(RectTransform[] targets)
        {
            int count=0;foreach(var target in targets)if(target!=null)count++;
            var placements=new KeyboardPlacement[count];int index=0;foreach(var target in targets)if(target!=null)placements[index++]=new KeyboardPlacement(target);return placements;
        }
        private void RestoreKeyboardLayout()
        {
            if(_keyboardBaseline!=null)foreach(var placement in _keyboardBaseline)placement.Restore();
            if(_keyboardTextBaseline!=null)foreach(var text in _keyboardTextBaseline)text.Restore();
            if(_keyboardVisibilityBaseline!=null)
                for(int i=0;i<_keyboardVisibilityBaseline.Length&&i<_keyboardHidden.Length;i++)
                    if(_keyboardHidden[i]!=null)_keyboardHidden[i].SetActive(_keyboardVisibilityBaseline[i]);
            _keyboardBaseline=null;_keyboardApplied=null;_keyboardTextBaseline=null;_keyboardVisibilityBaseline=null;
        }

        private void ApplyHorizontalCards()
        {
            if(_carouselContent==null||_cards==null||_cards.Length==0)return;
            float width=_carouselViewport.rect.width,height=_carouselViewport.rect.height;_lastCarouselSize=_carouselViewport.rect.size;
            float cardWidth=width*_starterCardWidthFraction,gap=width*.045f;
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
