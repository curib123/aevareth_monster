using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class AdventureFieldView
    {
        [SerializeField] private bool _gilded;
        [SerializeField] private RectTransform _gildedHeader;
        [SerializeField] private Button _gildedHomeButton,_gildedProfileButton,_gildedSettingsButton;
        [SerializeField] private Button _gildedBagButton;
        [SerializeField] private Canvas _layoutCanvas;
        [SerializeField, Min(48f)] private float _headerHeight = 152f, _navigationHeight = 168f, _objectiveHeight = 112f;
        [SerializeField] private bool _allowLandscapeRotation = true;
        private bool _ownsRotation, _portraitRotation, _upsideDownRotation, _leftRotation, _rightRotation;
        private ScreenOrientation _previousOrientation;
        private bool _readableFeedbackApplied;
        private string _lastFeedbackTitle,_lastFeedbackMessage;
        private void ApplyGildedOverlayLayout(Vector2 size)
        {
            size = FitExplorationRoot();
            if(size.x<=0||size.y<=0)return;
            string titleText=_locationTitle!=null?_locationTitle.text:string.Empty;
            string message=_status!=null?_status.text:string.Empty;
            if(_readableFeedbackApplied&&size==_lastViewport&&titleText==_lastFeedbackTitle&&message==_lastFeedbackMessage)return;
            bool hasFeedback=!string.IsNullOrWhiteSpace(message);
            if(_feedbackRoot!=null)_feedbackRoot.gameObject.SetActive(hasFeedback);
            if(!_readableFeedbackApplied)
            {
                ConfigureFeedbackText(_locationTitle,44,40,new Vector2(.04f,.60f),new Vector2(.96f,.98f));
                ConfigureFeedbackText(_status,42,40,new Vector2(.04f,.04f),new Vector2(.96f,.60f));
                ConfigureFieldHeader(_mapTitle,30,24,.60f,.99f);
                ConfigureFieldHeader(_objectiveLabel,38,30,.01f,.62f);
                _readableFeedbackApplied=true;
            }
            if(_status!=null)_status.enabled=hasFeedback;
            float compact = size.x > size.y ? .72f : 1f;
            float header = _headerHeight * compact, navigation = _navigationHeight * compact, objective = _objectiveHeight * compact;
            PortraitResponsiveLayout.Place(_gildedHeader, size.x * .5f, size.y - header * .5f, size.x, header);
            PortraitResponsiveLayout.Place(_navigation, size.x * .5f, navigation * .5f, size.x, navigation);
            PortraitResponsiveLayout.Place(_objectiveButton != null ? (RectTransform)_objectiveButton.transform : null,
                size.x * .5f, size.y - header - objective * .5f, size.x - 36f, objective);
            float viewportHeight = Mathf.Max(1f, size.y - header - objective - navigation - 12f);
            if (_scroll != null && _scroll.viewport != null)
            {
                PortraitResponsiveLayout.Place(_scroll.viewport, size.x * .5f, navigation + viewportHeight * .5f, size.x, viewportHeight);
                _scroll.viewport.ForceUpdateRectTransforms();
            }
            PortraitResponsiveLayout.Place(_feedbackRoot, size.x * .5f, navigation + 82f, size.x - 36f, 140f);
            _feedbackRoot?.ForceUpdateRectTransforms();
            float titleHeight=_locationTitle!=null?_locationTitle.preferredHeight:60f;
            float messageHeight=hasFeedback&&_status!=null?_status.preferredHeight:0f;
            float height = hasFeedback ? Mathf.Max(100f, (titleHeight + messageHeight + 8f) / .92f) : 0f;
            float divider=hasFeedback?Mathf.Clamp(.97f-(titleHeight+8f)/Mathf.Max(1f,height),.20f,.82f):.10f;
            ConfigureFeedbackText(_locationTitle,44,40,new Vector2(.04f,divider),new Vector2(.96f,hasFeedback ? .97f : .90f));
            ConfigureFeedbackText(_status,42,40,new Vector2(.04f,.03f),new Vector2(.96f,Mathf.Max(.04f,divider-.02f)));
            if (hasFeedback) PortraitResponsiveLayout.Place(_feedbackRoot, size.x * .5f, navigation + height * .5f + 12f, size.x - 36f, height);
            _lastFeedbackTitle=titleText;_lastFeedbackMessage=message;
            _lastViewport=size;
            SetEnvironment();
            if(_camera!=null)
            {
                var viewport=_scroll!=null?_scroll.viewport:null;
                if(viewport!=null)
                    _camera.SetSafeArea(new Rect(24f,height+24f,Mathf.Max(1f,viewport.rect.width-48f),Mathf.Max(1f,viewport.rect.height-height-48f)));
                if(_current!=null)FocusCurrentAndNext(!Application.isPlaying);
            }
        }

        private Vector2 FitExplorationRoot()
        {
            var root = (RectTransform)transform;
            if (_layoutCanvas == null) _layoutCanvas = GetComponentInParent<Canvas>();
            if (_layoutCanvas == null || root.parent == null) return root.rect.size;
            var layout = GetComponent<GildedLayout>();
            if (layout != null && layout.enabled) layout.enabled = false;
            var canvas = (RectTransform)_layoutCanvas.transform;
            PortraitResponsiveLayout.GetDisplayBounds(_layoutCanvas, out var display, out var safe);
            Rect bounds = PortraitResponsiveLayout.Calculate(canvas.rect.size, display, safe).SafeRect;
            if (bounds.width <= 0f || bounds.height <= 0f) return root.rect.size;
            float scale = Mathf.Min(bounds.width / 1080f, bounds.height / 960f);
            root.anchorMin = root.anchorMax = root.pivot = Vector2.one * .5f;
            root.sizeDelta = bounds.size / scale;
            root.localScale = Vector3.one * (scale * _layoutCanvas.transform.lossyScale.x / root.parent.lossyScale.x);
            root.localPosition = root.parent.InverseTransformPoint(canvas.TransformPoint(canvas.rect.min + bounds.center));
            return root.rect.size;
        }

        private void BeginFieldRotation()
        {
            if (!Application.isPlaying || Application.platform != RuntimePlatform.Android || !_allowLandscapeRotation || _ownsRotation) return;
            _previousOrientation = Screen.orientation;
            _portraitRotation = Screen.autorotateToPortrait; _upsideDownRotation = Screen.autorotateToPortraitUpsideDown;
            _leftRotation = Screen.autorotateToLandscapeLeft; _rightRotation = Screen.autorotateToLandscapeRight;
            _ownsRotation = true;
            Screen.autorotateToPortrait = Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
            Screen.autorotateToPortraitUpsideDown = false; Screen.orientation = ScreenOrientation.AutoRotation;
        }

        private void EndFieldRotation()
        {
            if (!_ownsRotation) return;
            _ownsRotation = false;
            Screen.autorotateToPortrait = _portraitRotation; Screen.autorotateToPortraitUpsideDown = _upsideDownRotation;
            Screen.autorotateToLandscapeLeft = _leftRotation; Screen.autorotateToLandscapeRight = _rightRotation;
            Screen.orientation = _previousOrientation;
        }
        private static void ConfigureFieldHeader(Text text,int size,int minimum,float lower,float upper)
        {
            if(text==null)return;text.fontSize=size;text.resizeTextForBestFit=true;
            text.resizeTextMinSize=minimum;text.resizeTextMaxSize=size;
            text.verticalOverflow=VerticalWrapMode.Overflow;
            text.rectTransform.anchorMin=new Vector2(.05f,lower);text.rectTransform.anchorMax=new Vector2(.95f,upper);
            text.rectTransform.offsetMin=text.rectTransform.offsetMax=Vector2.zero;
        }
        private static void ConfigureFeedbackText(Text text,int fontSize,int minimum,Vector2 min,Vector2 max)
        {
            if(text==null)return;
            text.fontSize=fontSize;text.resizeTextForBestFit=true;
            text.resizeTextMinSize=minimum;text.resizeTextMaxSize=fontSize;
            text.color=new Color(.063f,.173f,.188f,1f);
            text.rectTransform.anchorMin=min;text.rectTransform.anchorMax=max;
            text.rectTransform.offsetMin=text.rectTransform.offsetMax=Vector2.zero;
        }
        private void SetGildedInteraction(bool available)
        {
            if(_gildedHomeButton!=null)_gildedHomeButton.interactable=available;
            if(_gildedBagButton!=null)_gildedBagButton.interactable=available;
            if(_gildedProfileButton!=null)_gildedProfileButton.interactable=available;
            if(_gildedSettingsButton!=null)_gildedSettingsButton.interactable=available;
        }
        private static void FieldLink(Button button,Selectable left,Selectable right,Selectable up,Selectable down)
        {
            if(button!=null)button.navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnLeft=left,selectOnRight=right,selectOnUp=up,selectOnDown=down};
        }
        private void ConfigureGildedFieldNavigation(Button current)
        {
            if(!_gilded)return;
            FieldLink(_objectiveButton,_worldButton,_codexButton,_gildedBagButton,current);
            FieldLink(_gildedProfileButton,_gildedSettingsButton,_gildedBagButton,_navigation != null ? _worldButton : current,_objectiveButton);
            FieldLink(_gildedBagButton,_gildedProfileButton,_gildedSettingsButton,_worldButton,_objectiveButton);
            FieldLink(_gildedSettingsButton,_gildedBagButton,_gildedProfileButton,_worldButton,_objectiveButton);
            var dock = new[] { _gildedHomeButton, _worldButton, _codexButton };
            for (int i = 0; i < dock.Length; i++)
                FieldLink(dock[i],dock[(i+2)%3],dock[(i+1)%3],current,_objectiveButton);
        }
    }
}
