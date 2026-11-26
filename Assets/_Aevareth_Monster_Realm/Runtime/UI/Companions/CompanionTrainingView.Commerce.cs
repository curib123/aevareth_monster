using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;
namespace Aevareth.UI
{
    public sealed partial class CompanionTrainingView
    {
        [SerializeField] private bool _commercePresentation;
        [SerializeField] private RectTransform _commerceHeader,_commerceDock;
        private CommerceHost _commerceOwner;
        private CommerceUiTheme _commerceTheme;
        [SerializeField] private Image _commerceBackground,_commerceHpFill;
        [SerializeField] private Text _commerceHealth;
        [SerializeField] private Image[] _milestones;
        [SerializeField] private Text[] _milestoneLabels;
        [SerializeField] private Sprite _commerceSelectedTab,_commerceIdleTab;
        [SerializeField] private float _commerceSelectedTabPixelsPerUnit=5f;
        [SerializeField] private bool _commerceStyleAuthored;
        [SerializeField] private Color _commerceSelectedTabInk=new Color(.96f,.89f,.68f),_commerceIdleTabInk=new Color(.17f,.15f,.12f);
        private bool CommerceCovered
        {get{if(_commerceOwner==null)_commerceOwner=GetComponentInParent<CommerceHost>();return _commerceOwner!=null&&_commerceOwner.CoversInput;}}
        private void ApplyCommerceTraining()
        {
            if(!_commercePresentation)return;if(_commerceTheme==null)_commerceTheme=CommerceUiTheme.Load();if(_commerceTheme==null)return;
            UpdateCommerceTab(_growthTab,!_showSkills);UpdateCommerceTab(_skillsTab,_showSkills);
            RefreshCommerceTraining();
        }
        private void UpdateCommerceTab(Button button,bool selected)
        {
            button.image.sprite=selected?_commerceSelectedTab:_commerceIdleTab;
            if(selected)button.image.pixelsPerUnitMultiplier=_commerceSelectedTabPixelsPerUnit;
            button.GetComponentInChildren<Text>().color=selected?_commerceSelectedTabInk:_commerceIdleTabInk;
        }
#if UNITY_EDITOR
        public void AuthorTrainingStyle()
        {
            if(!_commercePresentation||_commerceStyleAuthored)return;if(_commerceTheme==null)_commerceTheme=CommerceUiTheme.Load();if(_commerceTheme==null)return;
            _commerceSelectedTab=_commerceTheme.Primary;_commerceIdleTab=_commerceTheme.Paper;
            _commerceSelectedTabPixelsPerUnit=5f;
            _commerceSelectedTabInk=new Color(.96f,.89f,.68f);_commerceIdleTabInk=CommerceUi.Ink;
            if(TryGetComponent<Image>(out var blocker))blocker.color=new Color(0,0,0,.4f);
            if(_panel.TryGetComponent<Image>(out var panelFace)){panelFace.sprite=_commerceTheme.Paper;panelFace.color=Color.white;}
            foreach(var name in new[]{"Interior","Panel Interior","Engraved Training Frame","Training Eyebrow","Training Point Rules"})
            {var child=name.StartsWith("Training")?_header.Find(name):_panel.Find(name);if(child==null)child=_growthGroup.transform.Find(name);if(child!=null)child.gameObject.SetActive(false);}
            foreach(var text in _panel.GetComponentsInChildren<Text>(true))
            {
                if(text.transform.IsChildOf(_commerceHeader)||text.transform.IsChildOf(_commerceDock))continue;
                text.color=CommerceUi.Ink;if(_commerceTheme.Body!=null)text.font=_commerceTheme.Body;
                foreach(var shadow in text.GetComponents<Shadow>())shadow.enabled=false;
            }
            _title.alignment=TextAnchor.MiddleCenter;_title.font=_commerceTheme.Heading;_title.fontStyle=FontStyle.Bold;_title.fontSize=_title.resizeTextMaxSize=44;
            _identity.fontSize=_identity.resizeTextMaxSize=26;_identity.alignment=TextAnchor.MiddleCenter;
            var growthLayout=_growthGroup.GetComponent<VerticalLayoutGroup>();if(growthLayout!=null)growthLayout.spacing=10;
            _points.fontSize=_points.resizeTextMaxSize=27;_points.alignment=TextAnchor.MiddleRight;_points.fontStyle=FontStyle.Bold;
            var pointsLayout=_points.GetComponent<LayoutElement>();if(pointsLayout!=null)pointsLayout.minHeight=pointsLayout.preferredHeight=38;
            for(int i=0;i<4;i++)
            {
                var row=_growthGroup.transform.Find("TrainingStat"+i);if(row==null)continue;StylePaper(row.GetComponent<Image>());
                var layout=row.GetComponent<LayoutElement>();if(layout!=null)layout.minHeight=layout.preferredHeight=68;
                var label=row.Find("TrainingStatName"+i)?.GetComponent<Text>();if(label!=null){CommerceUi.Region(label.rectTransform,.035f,.12f,.43f,.88f);label.fontStyle=FontStyle.Bold;label.fontSize=label.resizeTextMaxSize=24;}
                CommerceUi.Region(_statValues[i].rectTransform,.45f,.12f,.65f,.88f);_statValues[i].alignment=TextAnchor.MiddleCenter;_statValues[i].fontSize=_statValues[i].resizeTextMaxSize=28;
                var hint=row.Find("TrainingStatHint"+i)?.GetComponent<Text>();if(hint!=null){CommerceUi.Region(hint.rectTransform,.66f,.12f,.83f,.88f);hint.alignment=TextAnchor.MiddleCenter;}
                StylePrimary(_statButtons[i],"+");CommerceUi.Region((RectTransform)_statButtons[i].transform,.865f,.15f,.96f,.85f);
            }
            _evolution.gameObject.SetActive(false);var evolution=_evolution.transform.parent.GetComponent<LayoutElement>();if(evolution!=null)evolution.minHeight=evolution.preferredHeight=108;
            var passive=_passive.transform.parent.GetComponent<LayoutElement>();if(passive!=null)passive.minHeight=passive.preferredHeight=98;
            StylePaper(_passive.transform.parent.GetComponent<Image>());_passive.fontSize=_passive.resizeTextMaxSize=24;_passive.alignment=TextAnchor.MiddleLeft;
            StylePaper(_scroll.GetComponent<Image>());StylePaper(_equipmentBanner);StylePaper(_searchInput.image);
            foreach(var control in _panel.GetComponentsInChildren<Button>(true))
            {
                if(control.transform.IsChildOf(_commerceHeader)||control.transform.IsChildOf(_commerceDock)||control==_growthTab||control==_skillsTab||System.Array.IndexOf(_statButtons,control)>=0)continue;
                if(control.GetComponent<SkillCardPanel>()==null)StylePaper(control.image);
            }
            foreach(var scrollbar in _panel.GetComponentsInChildren<Scrollbar>(true))
            {if(scrollbar.TryGetComponent<Image>(out var track))track.color=new Color(.80f,.75f,.62f);if(scrollbar.targetGraphic!=null)scrollbar.targetGraphic.color=CommerceUi.Gold;}
            foreach(var text in _panel.GetComponentsInChildren<Text>(true))
            {var icon=text.transform.Find("Aevareth Label Icon");if(icon!=null&&!text.transform.IsChildOf(_commerceHeader)&&!text.transform.IsChildOf(_commerceDock))icon.gameObject.SetActive(false);}
            foreach(var row in _rows)
            {
                if(row.Button.GetComponent<SkillCardPanel>()==null)StylePaper(row.Border);row.Name.color=row.Meta.color=row.Details.color=row.State.color=CommerceUi.Ink;
                row.Name.font=_commerceTheme.Heading;row.Name.fontStyle=FontStyle.Bold;row.Action.color=new Color(.96f,.89f,.68f);
                var action=row.Action.transform.parent.GetComponent<Image>();if(action!=null){action.sprite=_commerceTheme.Primary;action.type=Image.Type.Sliced;action.pixelsPerUnitMultiplier=5;action.color=Color.white;}
            }
            if(_skillTemplate!=null)
            {
                if(_skillTemplate.GetComponent<SkillCardPanel>()==null)StylePaper(_skillTemplate.image);
                foreach(var name in new[]{"Name","Meta","Details","State"})_skillTemplate.transform.Find(name).GetComponent<Text>().color=CommerceUi.Ink;
                var nameText=_skillTemplate.transform.Find("Name").GetComponent<Text>();nameText.font=_commerceTheme.Heading;nameText.fontStyle=FontStyle.Bold;
                var action=_skillTemplate.transform.Find("Action").GetComponent<Image>();action.sprite=_commerceTheme.Primary;action.type=Image.Type.Sliced;action.pixelsPerUnitMultiplier=5;action.color=Color.white;
                action.GetComponentInChildren<Text>(true).color=new Color(.96f,.89f,.68f);
            }
            StyleTab(_growthTab,true);StyleTab(_skillsTab,false);
            _commerceStyleAuthored=true;
        }
        private void StylePaper(Image image)
        {if(image==null||_commerceTheme==null)return;image.sprite=_commerceTheme.Paper;image.overrideSprite=null;image.type=Image.Type.Sliced;image.color=Color.white;var interior=image.transform.Find("Interior");if(interior!=null)interior.gameObject.SetActive(false);var state=image.transform.Find("Aevareth State Frame");if(state!=null)state.gameObject.SetActive(false);var button=image.GetComponent<Button>();if(button!=null)button.targetGraphic=image;}
        private void StylePrimary(Button button,string label)
        {
            if(button==null)return;button.targetGraphic=button.image;var interior=button.transform.Find("Interior");if(interior!=null)interior.gameObject.SetActive(false);button.image.overrideSprite=null;button.image.sprite=_commerceTheme.Primary;button.image.type=Image.Type.Sliced;button.image.pixelsPerUnitMultiplier=5;button.image.color=Color.white;
            var text=button.GetComponentInChildren<Text>();if(text!=null){text.text=label;text.color=new Color(.96f,.89f,.68f);text.font=_commerceTheme.Heading;text.fontStyle=FontStyle.Bold;}
        }
        private void StyleTab(Button button,bool selected)
        {if(selected)StylePrimary(button,button.GetComponentInChildren<Text>().text);else{StylePaper(button.image);var text=button.GetComponentInChildren<Text>();text.color=CommerceUi.Ink;text.font=_commerceTheme.Heading;text.fontStyle=FontStyle.Bold;}}
        public void AuthorCommercePresentation()
        {
            if(!_commercePresentation)return;
            _commerceTheme=CommerceUiTheme.Load();
            if(_commerceBackground==null)
            {
            _commerceBackground=CommerceUi.Art("Independent Elemental Training Background",_panel,_commerceTheme.Terrace,0,.53f,1,.91f);_commerceBackground.preserveAspect=false;_commerceBackground.transform.SetAsFirstSibling();
            var plate=CommerceUi.Surface("Monster Name Readability",_header,_commerceTheme,.25f,.84f,.82f,1);plate.transform.SetAsFirstSibling();
            var identityPlate=CommerceUi.Surface("Monster Identity Readability",_header,_commerceTheme,.01f,.62f,.22f,.83f);identityPlate.transform.SetAsFirstSibling();
            var track=CommerceUi.Surface("Trained HP",_header,_commerceTheme,.14f,.005f,.86f,.12f);
            var empty=CommerceUi.Rect("HP Track",track.transform,.05f,.13f,.95f,.31f).gameObject.AddComponent<Image>();empty.color=new Color(.72f,.76f,.68f);
            _commerceHpFill=CommerceUi.Rect("Current HP",track.transform,.05f,.13f,.95f,.31f).gameObject.AddComponent<Image>();_commerceHpFill.color=new Color(.1f,.62f,.30f);
            _commerceHealth=CommerceUi.Text("Canonical HP",track.transform,"",_commerceTheme,.03f,.33f,.97f,.95f,27);
            BuildMilestones();
            }
            AuthorTrainingStyle();
        }
        private void BuildMilestones()
        {
            var parent=_evolution.transform.parent;StylePaper(parent.GetComponent<Image>());
            CommerceUi.Text("Evolution Track Title",parent,"Evolution",_commerceTheme,.25f,.74f,.75f,.98f,24,true);
            _milestones=new Image[MonsterGrowth.MaxEvolutionStage];_milestoneLabels=new Text[_milestones.Length];
            for(int i=0;i<_milestones.Length;i++)
            {
                _milestones[i]=CommerceUi.Art("Produced Form Milestone "+i,parent,_commerceTheme.Circle,0,0,1,1);
                _milestoneLabels[i]=CommerceUi.Text("Produced Form Level "+i,parent,"",_commerceTheme,0,0,1,1,23);
            }
        }
#endif
        private void RefreshCommerceTraining()
        {
            if(!_commercePresentation||_monster==null||_session==null||_commerceBackground==null)return;
            if(_commerceTheme==null)_commerceTheme=CommerceUiTheme.Load();if(_commerceTheme==null)return;
            _commerceBackground.sprite=_commerceTheme.Background((int)_monster.Element);
            var progress=_session.Progress;var stats=progress.GetMonsterStats(_monster);int current=progress.GetMonsterHp(_monster),level=progress.GetMonsterLevel(_monster.Id);
            _commerceHealth.text=current+" / "+stats.MaxHp+" HP";float ratio=stats.MaxHp>0?(float)current/stats.MaxHp:0;
            CommerceUi.Region(_commerceHpFill.rectTransform,.05f,.13f,.05f+.90f*ratio,.31f);
            _identity.text=Elements.DisplayName(_monster.Element)+"\nLv. "+level;_points.text=progress.GetFreeStatPoints(_monster)+" points";
            string[] values={stats.Offence.ToString(),stats.Defence.ToString(),stats.MaxHp.ToString(),(stats.CriticalChance*100f).ToString("0.#")+"%"};
            for(int i=0;i<4;i++)
            {
                _statValues[i].text=values[i];
                var hint=_growthGroup.transform.Find("TrainingStat"+i+"/TrainingStatHint"+i)?.GetComponent<Text>();
                if(hint!=null)hint.text=NextStatPointHint((MonsterStat)i);
            }
            _passive.text=PassiveRules.Description(_monster.Passive);
            var balance=GameBalance.Current;
            int count=Mathf.Clamp(_monster.EvolutionFront?.Length??1,1,MonsterGrowth.MaxEvolutionStage);
            int[] thresholds={1,balance.EvolutionTwo,balance.EvolutionThree};
            for(int i=0;_milestones!=null&&i<_milestones.Length;i++)
            {
                _milestones[i].gameObject.SetActive(i<count);_milestoneLabels[i].gameObject.SetActive(i<count);if(i>=count)continue;
                float center=(i+.5f)/count;CommerceUi.Region(_milestones[i].rectTransform,center-.03f,.35f,center+.03f,.72f);
                _milestones[i].color=level>=thresholds[i]?new Color(.14f,.5f,.26f):new Color(.68f,.64f,.53f);
                CommerceUi.Region(_milestoneLabels[i].rectTransform,center-.09f,.02f,center+.09f,.34f);_milestoneLabels[i].text="Lv. "+thresholds[i];
            }
        }
        private void LayoutCommerceTraining(PortraitResponsiveMetrics metrics)
        {
            _panel.sizeDelta=metrics.LogicalSize;CommerceUi.Region(_commerceHeader,0,.91f,1,1);CommerceUi.Region(_commerceDock,0,0,1,.10f);
            CommerceUi.Region(_commerceBackground.rectTransform,0,_showSkills?.61f:.53f,1,.91f);
            CommerceUi.Region(_header,.025f,_showSkills?.61f:.53f,.975f,.90f);
            CommerceUi.Region(_title.rectTransform,.23f,.84f,.82f,1);CommerceUi.Region(_identity.rectTransform,.01f,.63f,.22f,.83f);
            CommerceUi.Region(_tabs,.10f,_showSkills?.565f:.485f,.90f,_showSkills?.61f:.53f);
            CommerceUi.Region(_equipment,.035f,.40f,.965f,.565f);
            if(_equipmentBanner!=null)CommerceUi.Region(_equipmentBanner.rectTransform,0,.88f,1,1);
            for(int i=0;i<_slotButtons.Length;i++)CommerceUi.Region((RectTransform)_slotButtons[i].transform,i%2==0?0:.51f,i<2?.455f:.015f,i%2==0?.49f:1,i<2?.865f:.425f);CommerceUi.Region(_filters,.035f,.30f,.965f,.395f);
            CommerceUi.Region((RectTransform)_scroll.transform,.025f,.13f,.975f,_showSkills?.30f:.48f);
            CommerceUi.Region(_footer,.035f,.102f,.965f,.13f);CommerceUi.Region(_status.rectTransform,0,0,.90f,1);
            var close=(RectTransform)_close.transform;close.SetParent(_panel,false);CommerceUi.PositionCloseButton(_close,.85f,.845f,.975f,.89f);GameCloseButtonGraphic.Apply(_close);_close.transform.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);Canvas.ForceUpdateCanvases();
            if(_portrait.sprite!=null&&_header.rect.height>0)
                MonsterSilhouetteLayout.Fit(_portrait,_portrait.sprite,_commerceTheme.VisibleBounds(_portrait.sprite),new Vector2(_header.rect.width*.52f,_header.rect.height*.16f),new Vector2(_header.rect.width*.68f,_header.rect.height*.66f),MonsterSizeContext.Detail);
        }
    }
}
