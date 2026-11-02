using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Shared Gilded surfaces and responsive readability; owns no battle or save state.</summary>
    [DisallowMultipleComponent]
    public sealed class GildedBattleView : MonoBehaviour
    {
        [SerializeField] private RectTransform _content;
        [SerializeField] private Image _enemyPlate,_playerPlate,_feedbackPlate,_resultFace;
        [Header("Health plate spacing (1080 reference)")]
        [SerializeField, Min(1f)] private float _healthPlateWidth=720f;
        [SerializeField, Min(0f)] private float _healthPlateVerticalPadding=72f;
        [Tooltip("Match the player health center offset on BattleStageLayout.")]
        [SerializeField] private float _playerPlateCenterOffset=-95f;
        [SerializeField] private Sprite _paper,_button;
        [SerializeField] private Font _headingFont;
        [SerializeField] private Button _capture,_retreat,_return;
        [SerializeField] private Button[] _resultButtons=System.Array.Empty<Button>();
        [SerializeField] private Text[] _resultLabels=System.Array.Empty<Text>();
        [SerializeField] private Text _message;
        private void OnEnable()=>Apply();
        public void Apply()
        {
            if(_content==null||_content.rect.width<=0)return;
            ApplyHealthPlates();
            if(_feedbackPlate!=null)
            {
                _feedbackPlate.gameObject.SetActive(_message!=null&&!string.IsNullOrWhiteSpace(_message.text));
                float width=_content.rect.width,height=_content.rect.height;
                float scale=Mathf.Min(width,height*1080f/1760f)/1080f;
                PortraitResponsiveLayout.Place(_feedbackPlate.rectTransform,width*.5f,584f*scale,984f*scale,48f*scale);
            }
            if(_message!=null){_message.gameObject.SetActive(!string.IsNullOrWhiteSpace(_message.text));_message.enabled=true;}
        }
        public void ApplyHealthPlates()
        {
            if(_content==null||_content.rect.width<=0)return;
            FitPlate("Enemy",_enemyPlate);FitPlate("Player",_playerPlate);
        }
#if UNITY_EDITOR
        private static readonly Color Ink=new Color(.063f,.173f,.188f),Gold=new Color(.91f,.82f,.60f);
        public void AuthorStyle()
        {
            if(Application.isPlaying)throw new System.InvalidOperationException("Author battle styling outside Play Mode.");
            if(_content==null)return;
            foreach(string prefix in new[]{"Enemy","Player"})
            {
                Format(_content.Find(prefix+"Name")?.GetComponent<Text>(),34,true);
                AuthorHealthCount(_content.Find(prefix+"Hp")?.GetComponent<Text>(),_headingFont);
                var track=_content.Find(prefix+" HP Track");
                var fill=track!=null?track.Find("HP Interior/"+prefix+" HP Fill"):null;
                if(fill!=null&&fill.TryGetComponent(out Image image)){image.sprite=_paper;image.type=Image.Type.Simple;image.color=new Color(.15f,.59f,.50f);}
            }
            if(_resultFace!=null){_resultFace.sprite=_paper;_resultFace.type=Image.Type.Simple;_resultFace.color=Color.white;}
            foreach(var label in _resultLabels)if(label!=null)Format(label,label.fontSize,label.name=="ResultTitle"||label.name=="ProgressionMonsterName"||label.name=="ProgressionPhase");
            Action(_return);
            foreach(var button in _resultButtons)Action(button);
            Format(_message,24,false);
        }
#endif
        private void FitPlate(string prefix,Image plate)
        {
            if(plate==null)return;
            float min=float.PositiveInfinity,max=float.NegativeInfinity;
            foreach(string name in new[]{prefix+"Name",prefix+" HP Track",prefix+"Hp"})
            {
                var rect=_content.Find(name) as RectTransform;if(rect==null)continue;
                min=Mathf.Min(min,rect.anchoredPosition.y-rect.rect.height*.5f);max=Mathf.Max(max,rect.anchoredPosition.y+rect.rect.height*.5f);
            }
            if(float.IsInfinity(min))return;
            float scale=Mathf.Min(_content.rect.width,_content.rect.height*1080f/1760f)/1080f;
            float center = _content.rect.width*.5f + (prefix == "Player" ? _playerPlateCenterOffset*scale : 0f);
            PortraitResponsiveLayout.Place(plate.rectTransform,center,(min+max)*.5f,_healthPlateWidth*scale,max-min+_healthPlateVerticalPadding*scale);
        }
#if UNITY_EDITOR
        private void Action(Button button)
        {
            if(button==null)return;
            var face=button.GetComponent<Image>();face.sprite=_button;face.overrideSprite=null;face.type=Image.Type.Sliced;face.pixelsPerUnitMultiplier=5;face.color=Color.white;
            button.targetGraphic=face;
            var label=button.GetComponentInChildren<Text>(true);Format(label,34,true);if(label!=null)label.color=Gold;
            var icon=button.transform.Find("Reference Action Icon")?.GetComponent<Image>();if(icon!=null)icon.color=Gold;
        }
        public static void AuthorHealthCount(Text text,Font font)
        {
            if(text==null)return;
            if(font!=null)text.font=font;
            text.fontSize=text.resizeTextMaxSize=30;text.resizeTextMinSize=24;text.resizeTextForBestFit=true;
            text.fontStyle=FontStyle.Bold;text.color=Ink;text.raycastTarget=false;
            foreach(var shadow in text.GetComponents<Shadow>())shadow.enabled=false;
        }
        private void Format(Text text,int size,bool heading)
        {
            if(text==null)return;
            if(heading&&_headingFont!=null)text.font=_headingFont;
            text.fontSize=text.resizeTextMaxSize=size;text.resizeTextMinSize=Mathf.Min(20,size);text.resizeTextForBestFit=true;
            text.color=Ink;text.raycastTarget=false;
            foreach(var shadow in text.GetComponents<Shadow>())shadow.enabled=false;
        }
#endif
    }
}
