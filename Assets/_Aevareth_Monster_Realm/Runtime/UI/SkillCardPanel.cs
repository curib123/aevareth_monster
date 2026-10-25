using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace Aevareth.UI
{
    /// <summary>Shared native skill card; state and finite uses are always supplied by the caller.</summary>
    public sealed class SkillCardPanel : MonoBehaviour,ISelectHandler,IDeselectHandler
    {
        [SerializeField] private Image _icon;
        [SerializeField] private Text _title,_role,_effect,_uses,_state;
        [SerializeField] private CelestialPanelGraphic _shell,_socket;
        [SerializeField] private GameObject _focus;
        [SerializeField] private RectTransform _iconArea;
        [SerializeField] private SkillArtworkView _artwork;
        private BattleSkill _skill;
        public Image Icon=>_artwork!=null?_artwork.Icon:_icon;
        public BattleSkill Skill=>_skill;
        public static SkillCardPanel Attach(Button button)
        {
            var panel=button.GetComponent<SkillCardPanel>();
            if(panel==null)
            {
                foreach(Transform child in button.transform)child.gameObject.SetActive(false);
                panel=button.gameObject.AddComponent<SkillCardPanel>();
            }
            panel.EnsureVisuals();return panel;
        }
        public void EnsureVisuals()
        {
            if(_artwork!=null)return;
            var theme=CommerceUiTheme.Load();
            if(_iconArea!=null)_iconArea.gameObject.SetActive(false);
            _artwork=SkillArtworkView.Create(transform);_icon=_artwork.Icon;
            if(_title==null)_title=CommerceUi.Text("Skill Title",transform,"",theme,0,0,1,1,32,true);
            if(_role==null)_role=CommerceUi.Text("Skill Role",transform,"",theme,0,0,1,1,23);
            if(_effect==null)_effect=CommerceUi.Text("Skill Effect",transform,"",theme,0,0,1,1,24);
            if(_uses==null)_uses=CommerceUi.Text("Skill Uses",transform,"",theme,0,0,1,1,26);
            if(_state==null)_state=CommerceUi.Text("Skill State",transform,"",theme,0,0,1,1,23);
            if(_focus==null)
            {
                var focus=CommerceUi.Surface("Skill Focus",transform,theme);focus.color=new Color(.64f,.51f,.25f,.18f);focus.raycastTarget=false;_focus=focus.gameObject;_focus.SetActive(false);
            }
            if(_shell!=null)_shell.Gilded=true;
            var face=GetComponent<Image>();if(face!=null&&theme!=null){face.sprite=theme.Paper;face.type=Image.Type.Sliced;face.color=Color.white;face.pixelsPerUnitMultiplier=3;}
            var button=GetComponent<Button>();if(button!=null)
            {
                if(face!=null)button.targetGraphic=face;
                var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=colors.selectedColor=new Color(.88f,.94f,.88f);colors.disabledColor=new Color(.80f,.80f,.76f);button.colors=colors;
            }
        }
        public void Show(BattleSkill skill,Sprite icon,int uses,string state,bool locked,bool compact=false)
        {
            EnsureVisuals();_skill=skill;bool depleted=skill!=null&&uses==0;
            _artwork.Show(skill,locked||depleted);
            _title.text=skill?.DisplayName??"Empty slot";
            _role.text=skill!=null?Elements.DisplayName(skill.Element)+" · "+skill.Role+(!compact?" · "+(skill.CooldownTurns==0?"No cooldown":"Cooldown "+skill.CooldownTurns+" turns"):string.Empty):string.Empty;
            _effect.text=skill?.Description??string.Empty;
            _uses.text=skill==null?"—":uses<0?skill.MaxUses+" uses · reference":Mathf.Clamp(uses,0,skill.MaxUses)+" / "+skill.MaxUses+" uses";
            _state.text=skill==null?"Choose a learned move":(depleted?"Depleted · Rest to refill":state??(locked?"Unlearned":"Learned"));
            if(locked&&!compact){int separator=_state.text.IndexOf(" · ",System.StringComparison.Ordinal);if(separator>=0)_state.text=_state.text.Substring(0,separator)+"\n"+_state.text.Substring(separator+3);}
            if(_shell!=null)_shell.Element=skill!=null?skill.Element:MapElement.Grass;
            _title.color=_role.color=_effect.color=_uses.color=CommerceUi.Ink;
            _state.color=depleted?new Color(.54f,.19f,.12f):locked?new Color(.40f,.43f,.41f):new Color(.10f,.36f,.24f);
            _effect.gameObject.SetActive(!compact&&skill!=null);if(!compact&&TryGetComponent<LayoutElement>(out var row))row.minHeight=row.preferredHeight=220;Layout(compact);
        }
        private void Layout(bool compact)
        {
            CommerceUi.Region((RectTransform)_artwork.transform,.025f,.12f,.245f,.88f);
            CommerceUi.Region(_title.rectTransform,compact?.275f:.26f,compact?.62f:.77f,.98f,.98f);
            CommerceUi.Region(_role.rectTransform,compact?.275f:.26f,compact?.42f:.64f,.98f,compact?.63f:.77f);
            CommerceUi.Region(_effect.rectTransform,.26f,.43f,.98f,.64f);
            CommerceUi.Region(_uses.rectTransform,compact?.275f:.26f,compact?.20f:.30f,.98f,.43f);
            CommerceUi.Region(_state.rectTransform,compact?.275f:.26f,0,.98f,compact?.22f:.30f);
            foreach(var label in new[]{_title,_role,_effect,_uses,_state}){label.alignment=TextAnchor.MiddleLeft;label.color=label==_state?_state.color:CommerceUi.Ink;label.raycastTarget=false;foreach(var shadow in label.GetComponents<Shadow>())shadow.enabled=false;}
            SetFont(_title,compact?31:34);SetFont(_role,compact?23:25);SetFont(_uses,compact?26:27);SetFont(_state,compact?22:23);
        }
        private static void SetFont(Text text,int size){text.fontSize=text.resizeTextMaxSize=size;text.resizeTextMinSize=Mathf.Min(22,size);text.resizeTextForBestFit=true;}
        public void OnSelect(BaseEventData data){if(_focus!=null)_focus.SetActive(true);}
        public void OnDeselect(BaseEventData data){if(_focus!=null)_focus.SetActive(false);}
        private void OnDisable(){if(_focus!=null)_focus.SetActive(false);}
    }
}
