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
        private void ApplyGildedOverlayLayout(Vector2 size)
        {
            if(size.x<=0||size.y<=0||size==_lastViewport)return;
            _lastViewport=size;
            SetEnvironment();
            if(_camera!=null)
            {
                _camera.SetSafeArea(new Rect(size.x*.045f,size.y*(1-1280f/1672f),size.x*.91f,size.y*(1280f-370f)/1672f));
                if(_current!=null)FocusCurrentAndNext(!Application.isPlaying);
            }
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
