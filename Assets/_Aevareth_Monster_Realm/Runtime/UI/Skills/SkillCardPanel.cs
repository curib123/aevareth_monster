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
        [SerializeField] private SkillRoleIcon _roleIcon;
        [SerializeField] private SkillRoleIcon _cornerRoleIcon;
        [SerializeField] private Image _libraryLockIcon;
        [SerializeField] private Text _title,_role,_effect,_uses,_state;
        private SkillStatIcon _passiveEffect, _conditionEffect;
        private const float EffectLineHeight = 30f;
        [SerializeField] private CelestialPanelGraphic _shell,_socket;
        [SerializeField] private GameObject _focus;
        [SerializeField] private RectTransform _iconArea;
        [SerializeField] private SkillArtworkView _artwork;
        [SerializeField] private Image _referenceFace;
        [SerializeField] private Color _referenceFaceBaseColor=Color.white;
        [SerializeField] private Sprite _neutralFace;
        [SerializeField] private Sprite[] _elementFaces=System.Array.Empty<Sprite>();
        [SerializeField] private Color _availableStateColor=new Color(.10f,.36f,.24f);
        [SerializeField] private Color _lockedStateColor=new Color(.40f,.43f,.41f);
        [SerializeField] private Color _depletedStateColor=new Color(.54f,.19f,.12f);
        private BattleSkill _skill;
        private int _shownUses;
        private bool _showCornerRole,_showLibraryLock,_skillLocked;
        private static int _fontRevision;
        private bool _archiveValid,_archiveCompact,_archiveShowRole;
        private float _archiveWidth,_archiveHeight;
        private int _archiveFontRevision;
        private Text[] _archiveLabels;
        private readonly string[] _archiveTexts=new string[5];
        private readonly Font[] _archiveFonts=new Font[5];
        private readonly float[] _archivePixels=new float[5],_archiveSpacing=new float[5];
        private readonly int[] _archiveSizes=new int[5];
        private readonly FontStyle[] _archiveStyles=new FontStyle[5];
        static SkillCardPanel(){Font.textureRebuilt+=_=>_fontRevision++;}
        public Image Icon=>_artwork!=null?_artwork.Icon:_icon;
        public BattleSkill Skill=>_skill;
        private static string RoleLabel(BattleSkill skill) => skill.Category == SkillCategory.Recovery
            ? nameof(SkillCategory.Recovery) : skill.Type.ToString();
        public static SkillCardPanel Attach(Button button)
        {
            var panel=button.GetComponent<SkillCardPanel>();
            if(panel==null)
            {
                if(Application.isPlaying)return null;
#if UNITY_EDITOR
                foreach(Transform child in button.transform)child.gameObject.SetActive(false);
                panel=button.gameObject.AddComponent<SkillCardPanel>();
#else
                return null;
#endif
            }
            panel.EnsureVisuals();return panel;
        }
        public void EnsureVisuals()
        {
            if(Application.isPlaying)return;
#if UNITY_EDITOR
            AuthorRoleIcon();
            if(_artwork!=null)return;
            var theme=CommerceUiTheme.Load();
            if(_iconArea!=null)_iconArea.gameObject.SetActive(false);
            _artwork=SkillArtworkView.Create(transform);_icon=_artwork.Icon;
            if(_title==null)_title=CommerceUi.Text("Skill Title",transform,"",theme,0,0,1,1,32,true);
            if(_role==null)_role=CommerceUi.Text("Skill Role",transform,"",theme,0,0,1,1,23);
            if(_effect==null)_effect=CommerceUi.Text("Skill Effect",transform,"",theme,0,0,1,1,24);
            if(_uses==null)_uses=CommerceUi.Text("Skill Uses",transform,"",theme,0,0,1,1,26);
            if(_state==null)_state=CommerceUi.Text("Skill State",transform,"",theme,0,0,1,1,23);
            // The Battle World card is already one selectable elemental panel.
            // Do not author an additional translucent focus panel over that face;
            // Button ColorTint handles focus feedback without extra graphics.
            if(_focus==null && GetComponent<BattleSkillCardView>()==null)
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
#endif
        }
        /// <summary>Add the reusable role symbol while explicitly authoring a saved card.</summary>
        public void AuthorRoleIcon()
        {
#if UNITY_EDITOR
            if(Application.isPlaying||_roleIcon!=null)return;
            var existing=transform.Find("Skill Role Icon");
            if(existing!=null)_roleIcon=existing.GetComponent<SkillRoleIcon>();
            if(_roleIcon==null)
            {
                var child=new GameObject("Skill Role Icon",typeof(RectTransform),typeof(CanvasRenderer),typeof(SkillRoleIcon));
                child.layer=gameObject.layer;child.transform.SetParent(transform,false);_roleIcon=child.GetComponent<SkillRoleIcon>();
                _roleIcon.color=new Color(.10f,.23f,.24f);_roleIcon.raycastTarget=false;
                child.SetActive(false);
            }
#endif
        }
        public void SetCornerRoleVisible(bool visible)
        {
            _showCornerRole=visible;_archiveValid=false;
            if(_cornerRoleIcon!=null)_cornerRoleIcon.gameObject.SetActive(visible&&_skill!=null);
        }
        public void SetLibraryLockVisible(bool visible)
        {
            _showLibraryLock=visible;_archiveValid=false;
            if(_libraryLockIcon!=null)_libraryLockIcon.gameObject.SetActive(visible&&_skillLocked&&_skill!=null);
        }
        /// <param name="emptyState">Optional caption for an empty slot; other surfaces keep the default prompt.</param>
        public void Show(BattleSkill skill,Sprite icon,int uses,string state,bool locked,bool compact=false,bool authoredBattleLayout=false,
            bool preserveStateWhenDepleted=false,string emptyState=null)
        {
            EnsureVisuals();
            if(_archiveValid){_role.gameObject.SetActive(true);SetFont(_effect,24);}
            _archiveValid=false;_skill=skill;_shownUses=uses;_skillLocked=locked;bool depleted=skill!=null&&uses==0;
            if(_referenceFace!=null)
            {
                int element=skill!=null?(int)skill.Element:-1;
                _referenceFace.sprite=_elementFaces!=null&&element>=0&&element<_elementFaces.Length&&_elementFaces[element]!=null?_elementFaces[element]:_neutralFace;
                _referenceFace.color=_referenceFaceBaseColor;
            }
            _artwork.Show(skill,locked||depleted);
            _title.text=skill?.DisplayName??"Empty slot";
            _role.text=skill!=null?Elements.DisplayName(skill.Element)+" · "+RoleLabel(skill):string.Empty;
            _role.gameObject.SetActive(skill!=null);
            if(_roleIcon!=null){_roleIcon.gameObject.SetActive(skill!=null&&!authoredBattleLayout);if(skill!=null)_roleIcon.SetRole(skill.Role);}
            if(_cornerRoleIcon!=null){_cornerRoleIcon.gameObject.SetActive(_showCornerRole&&skill!=null);if(skill!=null)_cornerRoleIcon.SetRole(skill.Role);}
            if(_libraryLockIcon!=null)_libraryLockIcon.gameObject.SetActive(_showLibraryLock&&locked&&skill!=null);
            _effect.text=skill?.Description??string.Empty;
            _passiveEffect = SkillStatIcon.BindSkill(_passiveEffect, transform, compact && _showCornerRole ? null : skill);
            _conditionEffect = SkillStatIcon.BindSkill(_conditionEffect, transform, authoredBattleLayout || compact && _showCornerRole ? null : skill,
                conditionOnly: true);
            _uses.text=skill==null?"—":uses<0?skill.MaxUses+" uses · reference":Mathf.Clamp(uses,0,skill.MaxUses)+" / "+skill.MaxUses+" uses";
            _state.text=skill==null?(emptyState??"Choose a learned move"):
                (depleted&&!preserveStateWhenDepleted?"Depleted · Rest to refill":state??(locked?"Unlearned":"Learned"));
            _state.gameObject.SetActive(!string.IsNullOrEmpty(_state.text));
            if(locked&&!compact){int separator=_state.text.IndexOf(" · ",System.StringComparison.Ordinal);if(separator>=0)_state.text=_state.text.Substring(0,separator)+"\n"+_state.text.Substring(separator+3);}
            if(_shell!=null)_shell.Element=skill!=null?skill.Element:MapElement.Grass;
            _state.color=depleted?_depletedStateColor:locked?_lockedStateColor:_availableStateColor;
            _effect.gameObject.SetActive(!compact&&skill!=null);if(!compact&&TryGetComponent<LayoutElement>(out var row))row.minHeight=row.preferredHeight=220;if(!authoredBattleLayout)Layout(compact);
        }
        private void Layout(bool compact)
        {
            CommerceUi.Region((RectTransform)_artwork.transform,.025f,.12f,.245f,.88f);
            CommerceUi.Region(_title.rectTransform,compact?.275f:.26f,compact?.70f:.77f,.98f,compact?.96f:.98f);
            CommerceUi.Region(_role.rectTransform,compact?.34f:.315f,compact?.50f:.64f,.98f,compact?.70f:.77f);
            if(_roleIcon!=null)CommerceUi.Region(_roleIcon.rectTransform,compact?.275f:.26f,compact?.50f:.64f,compact?.33f:.305f,compact?.70f:.77f);
            bool showEffect = !compact && _passiveEffect != null && _passiveEffect.gameObject.activeSelf;
            bool showCondition = showEffect && _conditionEffect != null && _conditionEffect.gameObject.activeSelf;
            if (showEffect && _skillLocked && _state.text.IndexOf('\n') >= 0)
            {
                CommerceUi.Region(_effect.rectTransform, .26f, .47f, .98f, .64f);
                CommerceUi.Region(_state.rectTransform, .26f, .16f, .70f, .47f);
                CommerceUi.Region(_uses.rectTransform, .72f, .16f, .98f, .47f);
            }
            else
            {
                CommerceUi.Region(_effect.rectTransform, .26f, .43f, .98f, .64f);
                CommerceUi.Region(_uses.rectTransform, compact ? .275f : .26f, .30f, .98f, compact ? .50f : .43f);
                CommerceUi.Region(_state.rectTransform, compact ? .275f : .26f, compact ? .10f : showEffect ? .16f : 0, .98f, .30f);
            }
            if (showEffect) CommerceUi.Region((RectTransform)_passiveEffect.transform, .26f, .02f, showCondition ? .62f : .98f, .16f);
            else if (_passiveEffect != null) _passiveEffect.gameObject.SetActive(false);
            if (showCondition) CommerceUi.Region((RectTransform)_conditionEffect.transform, .62f, .02f, .98f, .16f);
            else if (_conditionEffect != null) _conditionEffect.gameObject.SetActive(false);
            foreach(var label in new[]{_title,_role,_effect,_uses,_state}){label.alignment=TextAnchor.MiddleLeft;label.raycastTarget=false;foreach(var shadow in label.GetComponents<Shadow>())shadow.enabled=false;}
            SetFont(_title,compact?31:34);SetFont(_role,compact?23:25);SetFont(_uses,compact?26:27);SetFont(_state,compact?22:23);
        }
        /// <summary>
        /// The progression unlock card and its four slots: the regular regions, kept inside the parchment frame.
        /// Other skill surfaces keep their existing layouts.
        /// </summary>
        public void LayoutInset(bool compact)
        {
            Layout(compact);
            float bottom=compact?.13f:.11f,top=compact?.87f:.89f;
            foreach(var label in new Graphic[]{_title,_role,_effect,_uses,_state,_roleIcon})
            {
                if(label==null)continue;var rect=label.rectTransform;
                rect.anchorMin=new Vector2(rect.anchorMin.x,bottom+rect.anchorMin.y*(top-bottom));
                rect.anchorMax=new Vector2(rect.anchorMax.x,bottom+rect.anchorMax.y*(top-bottom));
            }
        }
        /// <summary>
        /// Battle's authored four-skill layout shares Monster View's compact fields.
        /// Skill type and element appear in the subtitle, and uses appear at the right.
        /// </summary>
        public void LayoutBattle()
        {
            _role.text=_skill==null ? string.Empty :
                RoleLabel(_skill) + " · " + Elements.DisplayName(_skill.Element);
            _role.gameObject.SetActive(_skill!=null);
            _effect.gameObject.SetActive(false);
            if (_roleIcon != null) _roleIcon.gameObject.SetActive(false);
            if (_cornerRoleIcon != null) _cornerRoleIcon.gameObject.SetActive(false);
            _uses.text = _skill == null ? string.Empty :
                Mathf.Clamp(_shownUses, 0, _skill.MaxUses) + "/" + _skill.MaxUses;
            if (_passiveEffect != null && _passiveEffect.gameObject.activeSelf && _shownUses > 0 && _state.text == "Ready")
            {
                var rect = (RectTransform)_passiveEffect.transform;
                CommerceUi.Region(rect, .26f, .05f, .97f, .27f);
            }
            else if (_passiveEffect != null) _passiveEffect.gameObject.SetActive(false);
            if (_skill == null || _state.text == "Ready") _state.gameObject.SetActive(false);
        }
        /// <summary>Codex-only reading layout. Other skill surfaces keep their existing layout.</summary>
        public float LayoutArchive(float width,bool compact=false,bool showRole=false)
        {
            EnsureVisuals();bool libraryRow=compact&&showRole;
            _passiveEffect?.ShowSkill(!compact || libraryRow ? _skill : null);
            _conditionEffect?.ShowSkill(!compact || libraryRow ? _skill : null, conditionOnly: true);
            bool wideLibrary=libraryRow&&width>=800f;
            bool equipped=_showCornerRole&&compact&&!libraryRow;
            bool lockVisible=_libraryLockIcon!=null&&_libraryLockIcon.gameObject.activeSelf;
            float top=34,textLeft=width*(equipped?.33f:libraryRow?.20f:.27f),textWidth=width*(equipped?.64f:libraryRow?.77f:.70f);
            if(lockVisible)
            {
                var lockRect=_libraryLockIcon.rectTransform;
                float lockLeft=width*lockRect.anchorMin.x+lockRect.anchoredPosition.x-lockRect.pivot.x*lockRect.rect.width;
                textWidth=Mathf.Max(1f,Mathf.Min(textWidth,lockLeft-8f-textLeft));
            }
            _role.gameObject.SetActive(_skill!=null);_effect.gameObject.SetActive((!compact||libraryRow)&&_skill!=null);
            if(_skill!=null)
            {
                _role.text=Elements.DisplayName(_skill.Element)+" · "+RoleLabel(_skill);
                _uses.text=_shownUses<0?_skill.MaxUses+" uses":Mathf.Clamp(_shownUses,0,_skill.MaxUses)+" / "+_skill.MaxUses+" uses";
            }
            if(_archiveLabels==null)_archiveLabels=new[]{_title,_role,_effect,_uses,_state};
            bool unchanged=_archiveValid&&_archiveWidth==width&&_archiveCompact==compact&&_archiveShowRole==showRole&&_archiveFontRevision==_fontRevision;
            if(unchanged)for(int i=0;i<_archiveLabels.Length;i++)
            {
                var label=_archiveLabels[i];
                if(_archiveTexts[i]!=label.text||_archiveFonts[i]!=label.font||_archivePixels[i]!=label.pixelsPerUnit||
                    _archiveSizes[i]!=label.fontSize||_archiveSpacing[i]!=label.lineSpacing||_archiveStyles[i]!=label.fontStyle){unchanged=false;break;}
            }
            if(unchanged)return _archiveHeight;
            if(wideLibrary)textWidth=Mathf.Min(textWidth,width*.36f);
            bool roleLine=_skill!=null;
            float titleWidth=_showCornerRole&&_cornerRoleIcon!=null?Mathf.Max(1f,Mathf.Min(textWidth,width-60f-textLeft)):textWidth;
            ArchiveLine(_title,textLeft,titleWidth,ref top,libraryRow?32:compact?38:42);
            float roleTop=top;
            if(roleLine)ArchiveLine(_role,textLeft+36,textWidth-36,ref top,libraryRow?24:32);
            if(_roleIcon!=null&&_skill!=null)
            {
                var roleRect=_roleIcon.rectTransform;roleRect.anchorMin=roleRect.anchorMax=new Vector2(0,1);roleRect.pivot=new Vector2(0,1);
                roleRect.anchoredPosition=new Vector2(roleLine?textLeft:textLeft+textWidth-32,-(roleLine?roleTop:libraryRow?12:18));
                roleRect.sizeDelta=new Vector2(28,28);
            }
            if (!compact)
            {
                ArchiveLine(_effect,textLeft,textWidth,ref top,40);
                ArchiveEffects(textLeft, textWidth, ref top);
            }
            ArchiveLine(_uses,textLeft,textWidth,ref top,libraryRow?26:36);
            ArchiveLine(_state,textLeft,textWidth,ref top,libraryRow?24:compact?32:34);
            if(libraryRow)
            {
                float effectTop=wideLibrary?34f:top;
                float effectLeft=wideLibrary?width*.60f:textLeft;
                float effectRight=width*.97f;
                if(lockVisible)
                {
                    var lockRect=_libraryLockIcon.rectTransform;
                    float lockLeft=width*lockRect.anchorMin.x+lockRect.anchoredPosition.x-lockRect.pivot.x*lockRect.rect.width;
                    effectRight=Mathf.Min(effectRight,lockLeft-8f);
                }
                float effectWidth = Mathf.Max(1f, effectRight - effectLeft);
                ArchiveLine(_effect,effectLeft,effectWidth,ref effectTop,26);
                ArchiveEffects(effectLeft, effectWidth, ref effectTop);
                top=Mathf.Max(top,effectTop);
            }
            float iconSize=width*(equipped?.27f:libraryRow?.145f:.22f);
            var iconRect=(RectTransform)_artwork.transform;iconRect.anchorMin=iconRect.anchorMax=new Vector2(0,1);iconRect.pivot=new Vector2(0,1);
            float height=Mathf.Max(compact?168:240,Mathf.Max(top+30,iconSize+60));
            iconRect.anchoredPosition=new Vector2(width*.025f,equipped||libraryRow?-(height-iconSize)*.5f:-32);iconRect.sizeDelta=new Vector2(iconSize,iconSize);
            if(TryGetComponent<LayoutElement>(out var row))row.minHeight=row.preferredHeight=height;
            _archiveValid=true;_archiveWidth=width;_archiveHeight=height;_archiveCompact=compact;_archiveShowRole=showRole;_archiveFontRevision=_fontRevision;
            for(int i=0;i<_archiveLabels.Length;i++)
            {
                var label=_archiveLabels[i];_archiveTexts[i]=label.text;_archiveFonts[i]=label.font;_archivePixels[i]=label.pixelsPerUnit;
                _archiveSizes[i]=label.fontSize;_archiveSpacing[i]=label.lineSpacing;_archiveStyles[i]=label.fontStyle;
            }
            return height;
        }
        private void ArchiveEffects(float left, float width, ref float top)
        {
            ArchiveEffect(_passiveEffect, left, width, ref top);
            ArchiveEffect(_conditionEffect, left, width, ref top);
        }

        private static void ArchiveEffect(SkillStatIcon effect, float left, float width, ref float top)
        {
            if (effect == null || !effect.gameObject.activeSelf) return;
            var rect = (RectTransform)effect.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(left, -top);
            rect.sizeDelta = new Vector2(width, EffectLineHeight);
            top += EffectLineHeight + 4;
        }

        private static void ArchiveLine(Text text,float left,float width,ref float top,int size)
        {
            if(text==null||!text.gameObject.activeSelf)return;
            text.fontSize=size;text.resizeTextForBestFit=false;text.alignment=TextAnchor.UpperLeft;
            text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Truncate;
            var settings=text.GetGenerationSettings(new Vector2(width,0));
            float height=Mathf.Max(size*1.25f,text.cachedTextGeneratorForLayout.GetPreferredHeight(text.text,settings)/text.pixelsPerUnit+8);
            var rect=text.rectTransform;rect.anchorMin=rect.anchorMax=new Vector2(0,1);rect.pivot=new Vector2(0,1);
            rect.anchoredPosition=new Vector2(left,-top);rect.sizeDelta=new Vector2(width,height);top+=height+8;
        }
        private static void SetFont(Text text,int size){text.fontSize=text.resizeTextMaxSize=size;text.resizeTextMinSize=Mathf.Min(22,size);text.resizeTextForBestFit=true;}
        public void OnSelect(BaseEventData data){if(_focus!=null)_focus.SetActive(true);}
        public void OnDeselect(BaseEventData data){if(_focus!=null)_focus.SetActive(false);}
        private void OnDisable(){if(_focus!=null)_focus.SetActive(false);}
    }
}
