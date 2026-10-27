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
        private bool _readableFeedbackApplied;
        private string _lastFeedbackTitle,_lastFeedbackMessage;
        private void ApplyGildedOverlayLayout(Vector2 size)
        {
            if(size.x<=0||size.y<=0)return;
            string titleText=_locationTitle!=null?_locationTitle.text:string.Empty;
            string message=_status!=null?_status.text:string.Empty;
            if(_readableFeedbackApplied&&size==_lastViewport&&titleText==_lastFeedbackTitle&&message==_lastFeedbackMessage)return;
            // Existing saved scenes keep their original references. Update this owned placement
            // as well as its typography so later safe-area layout passes retain the readable footer.
            bool hasFeedback=!string.IsNullOrWhiteSpace(message);
            if(!_readableFeedbackApplied)
            {
                ConfigureFeedbackText(_locationTitle,44,40,new Vector2(.04f,.60f),new Vector2(.96f,.98f));
                ConfigureFeedbackText(_status,42,40,new Vector2(.04f,.04f),new Vector2(.96f,.60f));
                ConfigureFieldHeader(_mapTitle,30,28,.50f,.99f);
                ConfigureFieldHeader(_objectiveLabel,34,32,.01f,.52f);
                _readableFeedbackApplied=true;
            }
            if(_status!=null)_status.enabled=hasFeedback;
            float referenceScale=size.y/1672f;
            float titleHeight=_locationTitle!=null?_locationTitle.preferredHeight:60f;
            float messageHeight=hasFeedback&&_status!=null?_status.preferredHeight:0f;
            float height=hasFeedback?Mathf.Clamp((titleHeight+messageHeight+48f)/referenceScale,210f,430f)
                :Mathf.Clamp((titleHeight+24f)/(.8f*referenceScale),140f,430f);
            float divider=hasFeedback?Mathf.Clamp(.97f-(titleHeight+8f)/(height*referenceScale),.20f,.82f):.10f;
            ConfigureFeedbackText(_locationTitle,44,40,new Vector2(.04f,divider),new Vector2(.96f,hasFeedback ? .97f : .90f));
            ConfigureFeedbackText(_status,42,40,new Vector2(.04f,.03f),new Vector2(.96f,Mathf.Max(.04f,divider-.02f)));
            GetComponent<GildedLayout>()?.SetReferencePlacement(_feedbackRoot,new Rect(25,1390-height,891,height));
            _lastFeedbackTitle=titleText;_lastFeedbackMessage=message;
            _lastViewport=size;
            SetEnvironment();
            if(_camera!=null)
            {
                // Derive camera clearance from the actual owned overlays, including expanded
                // recovery errors. The idle location strip no longer reserves a large blank panel.
                var viewport=_scroll!=null?_scroll.viewport:null;
                if(viewport!=null&&_feedbackRoot!=null&&_guideButton!=null)
                {
                    var footer=RectTransformUtility.CalculateRelativeRectTransformBounds(viewport,_feedbackRoot);
                    var guide=RectTransformUtility.CalculateRelativeRectTransformBounds(viewport,_guideButton.transform);
                    float bottom=footer.max.y-viewport.rect.yMin+10f,top=guide.min.y-viewport.rect.yMin-10f;
                    _camera.SetSafeArea(new Rect(viewport.rect.width*.045f,bottom,viewport.rect.width*.91f,Mathf.Max(1f,top-bottom)));
                }
                if(_current!=null)FocusCurrentAndNext(!Application.isPlaying);
            }
        }
        private static void ConfigureFieldHeader(Text text,int size,int minimum,float lower,float upper)
        {
            if(text==null)return;text.fontSize=size;text.resizeTextForBestFit=true;
            text.resizeTextMinSize=minimum;text.resizeTextMaxSize=size;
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
            FieldLink(_gildedHomeButton,_codexButton,_worldButton,current,_gildedProfileButton);
            FieldLink(_worldButton,_gildedHomeButton,_codexButton,_exploreButton,_objectiveButton);
            FieldLink(_codexButton,_worldButton,_gildedHomeButton,current,_gildedSettingsButton);
            FieldLink(_exploreButton,_gildedHomeButton,_codexButton,current,_worldButton);
            FieldLink(_gildedProfileButton,_gildedHomeButton,_gildedBagButton!=null?_gildedBagButton:_gildedSettingsButton,_gildedHomeButton,_objectiveButton);
            FieldLink(_gildedBagButton,_gildedProfileButton,_gildedSettingsButton,_gildedHomeButton,_objectiveButton);
            FieldLink(_gildedSettingsButton,_gildedBagButton!=null?_gildedBagButton:_gildedProfileButton,_codexButton,_codexButton,_guideButton);
            FieldLink(_objectiveButton,_returnButton,_guideButton,_gildedProfileButton,current);
            FieldLink(_guideButton,_objectiveButton,_returnButton,_gildedSettingsButton,current);
        }
    }
}
