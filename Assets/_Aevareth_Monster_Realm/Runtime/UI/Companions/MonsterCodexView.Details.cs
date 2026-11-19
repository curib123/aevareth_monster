using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class MonsterCodexView
    {
        [SerializeField] private Image _monsterTypeIcon;
        [SerializeField] private Sprite[] _monsterTypeIcons = System.Array.Empty<Sprite>();
        private SkillRuneLibrary _runeLibrary;
        private MonsterCodexEntry _populatedSkillsEntry;
        private void ShowMonsterTab(int tab)
        {
            if(_entry==null||tab<0||tab>2||tab>0&&!_entry.Discovered)return;
            _monsterTab=tab;_pendingMonsterSkill=null;
            if(_monsterSkillNotice!=null)_monsterSkillNotice.text=string.Empty;
            RefreshDetail();
            if(_detailScroll!=null){_detailScroll.StopMovement();_detailScroll.verticalNormalizedPosition=1;}
        }
        private void RefreshMonsterSnapshot()
        {
            if(_monsterSession==null||_entry==null)return;
            string id=_entry.Id;_index=new MonsterCodexIndex(_catalog,_maps,_monsterSession.Progress,_monsterStarter);
            foreach(var entry in _index.Entries)if(entry.Id==id){_entry=entry;break;}
            _populatedSkillsEntry=null;RefreshDetail();
        }
        private void AllocateMonsterStat(MonsterStat stat)
        {
            if(_monsterTab!=2||_entry==null||!_entry.Owned||_monsterSession==null)return;
            if(!_monsterSession.TryAllocateStat(_entry.Id,stat,_monsterStarter,_catalog))
            {if(_monsterGrowthPoints!=null)_monsterGrowthPoints.text=_monsterSession.LastError;return;}
            RefreshMonsterSnapshot();
        }
        private void ChooseMonsterSkill(int index)
        {
            if(_monsterTab!=1||_entry==null||!_entry.Discovered||index<0||index>=SkillLearning.Progression(_entry.Monster).Count)return;
            if(!string.IsNullOrEmpty(_pendingMonsterSkill)){_pendingMonsterSkill=null;RefreshDetail();}
            var skill=SkillLearning.Progression(_entry.Monster)[index];
            SetMonsterSkillNotice(skill.DisplayName+" · "+skill.Description+ElementMatchupText.ForSkill(skill));
            if(!_entry.Owned||_monsterSession==null)return;
            if(!SkillLearning.Eligible(skill,_entry.Monster,_entry.CompanionLevel,_entry.CompanionStats))
            {SetMonsterSkillNotice(skill.DisplayName+" · Unlocks at level "+SkillLearning.UnlockLevel(_entry.Monster,skill)+"\n"+skill.Description+ElementMatchupText.ForSkill(skill));return;}
            foreach(var equipped in _entry.EquippedSkills)if(equipped!=null&&equipped.Id==skill.Id)
                return;
            if(!_monsterSession.TryLearnSkill(_entry.Id,skill.Id,_monsterStarter,_catalog))
            {SetMonsterSkillNotice(_monsterSession.LastError);return;}
            _pendingMonsterSkill=skill.Id;RefreshMonsterSnapshot();
            SetMonsterSkillNotice(skill.DisplayName+" · Choose an equipped slot"+ElementMatchupText.ForSkill(skill));
        }
        private void EquipMonsterSkill(int slot)
        {
            if(_monsterTab!=1||_entry==null||!_entry.Owned||_monsterSession==null||string.IsNullOrEmpty(_pendingMonsterSkill))return;
            if(!_monsterSession.TryEquipSkill(_entry.Id,_pendingMonsterSkill,slot,_monsterStarter,_catalog))
            {SetMonsterSkillNotice(_monsterSession.LastError);return;}
            _pendingMonsterSkill=null;RefreshMonsterSnapshot();
            SetMonsterSkillNotice(string.Empty);
        }
        private void SetMonsterSkillNotice(string text)
        {
            if(_monsterSkillNotice==null)return;
            _monsterSkillNotice.text=text;_monsterSkillNotice.gameObject.SetActive(_monsterTab==1&&!string.IsNullOrEmpty(text));
            if(_frame!=null)LayoutDetails(_frame.rect.size);
        }
        private void RefreshDetail()
        {
            if(_entry==null)return;
            RefreshPartyDetail();
            bool overview=_monsterTab==0,skills=_monsterTab==1,growth=_monsterTab==2;
            if(_monsterPresentation!=null)_monsterPresentation.SetActive(true);
            if(_monsterHeroBackground!=null)
            {
                int element=(int)_entry.Monster.Element;
                _monsterHeroBackground.sprite=_entry.Discovered&&element>=0&&element<_monsterHeroBackgrounds.Length?_monsterHeroBackgrounds[element]:_unknownHeroBackground;
                _monsterHeroBackground.enabled=_monsterHeroBackground.sprite!=null;
            }
            if(_monsterElementIcon!=null)
            {
                Sprite icon=null;
                if(_entry.Discovered)
                    for(int i=0;i<Elements.All.Count&&i<_monsterElementIcons.Length;i++)
                        if(Elements.All[i]==_entry.Monster.Element){icon=_monsterElementIcons[i];break;}
                _monsterElementIcon.sprite=icon;
                _monsterElementIcon.gameObject.SetActive(icon!=null);
            }
            if(_monsterTypeIcon!=null)
            {
                int type=_entry.Discovered?(int)_entry.Monster.Type:-1;
                _monsterTypeIcon.sprite=type>=0&&type<_monsterTypeIcons.Length?_monsterTypeIcons[type]:null;
                _monsterTypeIcon.enabled=_monsterTypeIcon.sprite!=null;
            }
            if(_monsterHpBar!=null)_monsterHpBar.gameObject.SetActive(_entry.Owned);
            RefreshDetailRecovery();
            for(int i=0;i<_monsterTabButtons.Length;i++)if(_monsterTabButtons[i]!=null)
            {
                _monsterTabButtons[i].interactable=i==0||_entry.Discovered;
                if(i<_monsterTabIcons.Length&&_monsterTabIcons[i]!=null)_monsterTabIcons[i].color=i==_monsterTab?_monsterTabSelectedColor:_monsterTabUnselectedColor;
                if(i<_monsterTabLabels.Length&&_monsterTabLabels[i]!=null)_monsterTabLabels[i].color=i==_monsterTab?_monsterTabSelectedColor:_monsterTabUnselectedColor;
                if(i<_monsterTabIndicators.Length&&_monsterTabIndicators[i]!=null)_monsterTabIndicators[i].SetActive(i==_monsterTab);
            }
            _detailTitle.text=_entry.DisplayName;
            _detailElement.text=_monsterPresentation!=null
                ?(_entry.Owned?"Lv. "+_entry.CompanionLevel+" \u00b7 "+Elements.DisplayName(_entry.Monster.Element):_entry.Discovered?Elements.DisplayName(_entry.Monster.Element)+" \u00b7 Discovered":"Undiscovered")
                :"No. "+_entry.Number.ToString("000")+" \u00b7 "+Elements.DisplayName(_entry.Monster.Element)+" \u00b7 "+(_entry.Owned?"Bonded \u00b7 Lv. "+_entry.CompanionLevel:_entry.Discovered?"Discovered":"Undiscovered");
            if(_gilded&&!_entry.Discovered)_detailElement.text="No. "+_entry.Number.ToString("000")+" \u00b7 Undiscovered";
            for(int i=0;i<_forms.Length;i++)
            {
                bool available=overview&&i<_entry.Forms.Count&&(!_gilded||_entry.Discovered);_forms[i].gameObject.SetActive(available);
                if(!available)continue;
                var label=_forms[i].GetComponentInChildren<Text>();
                label.text=(_entry.Forms[i].Stage==5?"Essence":"Stage "+_entry.Forms[i].Stage)+"\nLv. "+_entry.Forms[i].Level;
                label.color=_gilded?(i==_form?new Color(.48f,.32f,.10f):new Color(.063f,.173f,.188f)):(i==_form?new Color(.98f,.81f,.4f):new Color(.94f,.9f,.79f));
                _forms[i].interactable=true;
                if(i<_monsterFormArt.Length&&_monsterFormArt[i]!=null)
                {_monsterFormArt[i].sprite=_entry.Forms[i].Front;_monsterFormArt[i].enabled=_monsterFormArt[i].sprite!=null;_monsterFormArt[i].color=_entry.Forms[i].Unlocked?Color.white:Color.black;}
            }
            _backArt.gameObject.SetActive(false);
            if(_overview!=null)_overview.gameObject.SetActive(false);
            if(_skillsTab!=null)_skillsTab.gameObject.SetActive(_monsterPresentation==null&&_entry.Owned);
            if(_readMore!=null)_readMore.gameObject.SetActive(false);
            if(_runes!=null)_runes.gameObject.SetActive(_monsterPresentation==null&&_entry.Discovered);
            if(_equippedRoot!=null)_equippedRoot.gameObject.SetActive(_entry.Owned&&(_monsterPresentation==null?!growth:skills));
            if(_equippedLabel!=null)_equippedLabel.gameObject.SetActive(_entry.Discovered&&(_monsterPresentation==null?!growth:skills));
            if(_formLabel!=null)_formLabel.gameObject.SetActive(_entry.Discovered&&overview);
            if(_stats!=null)_stats.gameObject.SetActive(_entry.Discovered&&overview&&_monsterPresentation==null);
            if(_detailBody!=null)_detailBody.gameObject.SetActive(overview);
            if(_monsterFieldNotesPanel!=null)_monsterFieldNotesPanel.gameObject.SetActive(overview);
            if(_familyStory!=null)_familyStory.text=_entry.Discovered?_entry.Monster.FamilyDescription:string.Empty;
            if(_familyStoryPanel!=null)_familyStoryPanel.gameObject.SetActive(overview&&_entry.Discovered&&_familyStory!=null&&!string.IsNullOrWhiteSpace(_familyStory.text));
            if(_familyStoryPanel!=null&&_entry.Discovered)
            {
                int element=(int)_entry.Monster.Element;var face=_familyStoryPanel.GetComponent<Image>();
                if(face!=null&&element>=0&&element<_familyStorySkins.Length&&_familyStorySkins[element]!=null)face.sprite=_familyStorySkins[element];
            }
            UpdateOverviewArt(_familyStoryArt,_entry.Discovered&&_monsterHeroBackground!=null?_monsterHeroBackground.sprite:null);
            if(_monsterHabitatPanel!=null)_monsterHabitatPanel.gameObject.SetActive(false);
            if(_monsterHabitat!=null)_monsterHabitat.text=string.Empty;
            UpdateOverviewArt(_monsterHabitatArt,_entry.Discovered&&_monsterHeroBackground!=null?_monsterHeroBackground.sprite:null);
            if(_detailScroll!=null)_detailScroll.gameObject.SetActive(!growth);
            if(_monsterGrowth!=null)_monsterGrowth.gameObject.SetActive(growth&&_entry.Discovered);
            if(_monsterElementMatchups!=null)
            {
                _monsterElementMatchups.gameObject.SetActive(growth&&_entry.Discovered);
                _monsterElementMatchups.text=_entry.Discovered?ElementMatchupText.ForElement(_entry.Monster.Element):string.Empty;
            }
            if(_skillLibraryLabel==null)_skillLibraryLabel=(_detail.transform.Find("CodexSkillLibraryLabel")??_detailScroll?.content.Find("CodexSkillLibraryLabel"))?.GetComponent<Text>();
            if(_skillLibraryLabel!=null){_skillLibraryLabel.gameObject.SetActive(_entry.Discovered);_skillLibraryLabel.text="Skill library \u00b7 "+SkillLearning.Progression(_entry.Monster).Count;}
            if(_skillLibraryLabel!=null)_skillLibraryLabel.gameObject.SetActive(_entry.Discovered&&skills);
            foreach(var panel in _skillPanels)if(panel!=null)panel.gameObject.SetActive(_entry.Discovered&&skills&&panel.Skill!=null);
            if(_skillFilterRoot!=null)_skillFilterRoot.gameObject.SetActive(false);
            if(_skillFilterEmpty!=null)_skillFilterEmpty.gameObject.SetActive(false);
            if(_monsterSkillNotice!=null)_monsterSkillNotice.gameObject.SetActive(_entry.Discovered&&skills&&!string.IsNullOrEmpty(_monsterSkillNotice.text));
            if(_statsGrid!=null)_statsGrid.gameObject.SetActive(_entry.Discovered&&overview);
            foreach(var panel in _equippedPanels)if(panel!=null){panel.gameObject.SetActive(_entry.Owned&&(_monsterPresentation==null?!growth:skills));var button=panel.GetComponent<Button>();if(button!=null)button.interactable=skills&&!string.IsNullOrEmpty(_pendingMonsterSkill);}
            if(!_entry.Discovered)
            {
                Art(_monsterArt,_entry.Monster.GetFrontForLevel(1),Vector2.zero,Vector2.one);_monsterArt.color=Color.black;
                _formLabel.text="An unwritten chapter";
                _detailBody.text="Encounter this creature during exploration to reveal its name, produced forms and field notes. Browsing never counts as a sighting.";
                if(_stats!=null)_stats.text="Stats and skills unknown";
                LayoutDetails(_frame.rect.size);ConfigureNavigation();return;
            }
            var form=_entry.Forms[Mathf.Clamp(_form,0,_entry.Forms.Count-1)];
            bool hasBack=form.Unlocked&&form.Back!=null&&form.Front!=null&&form.Back!=form.Front;
            if(!hasBack)_back=false;
            _backArt.gameObject.SetActive(hasBack);
            Art(_monsterArt,_back?form.Back:form.Front,Vector2.zero,Vector2.one);
            _monsterArt.color=form.Unlocked?Color.white:Color.black;
            if(_runes!=null)_runes.SetFrame(_entry.Monster.Element,0,true,true);
            if(_backArt!=null)
            {
                var backLabel=_backArt.GetComponentInChildren<Text>(true);
                if(backLabel!=null)backLabel.text=_back?"View front":"View back";
            }
            _formLabel.text=_monsterPresentation!=null?"Evolution Stage":(form.Stage==5?"Stage 5 \u00b7 Essence":"Stage "+form.Stage)+" \u00b7 Unlocks at Lv. "+form.Level;
            bool showHabitat=overview&&form.Unlocked&&_monsterHabitatPanel!=null&&_monsterHabitat!=null&&!string.IsNullOrEmpty(_entry.HabitatSummary);
            if(_monsterHabitat!=null)_monsterHabitat.text=showHabitat?_entry.HabitatSummary:string.Empty;
            if(_monsterHabitatPanel!=null)_monsterHabitatPanel.gameObject.SetActive(showHabitat);
            _detailBody.text=!form.Unlocked?"Reach Lv. "+form.Level+" with this companion to reveal this evolution.":"FIELD NOTES\n"+PassiveRules.Description(_entry.Monster.Passive)+
                (showHabitat||string.IsNullOrEmpty(_entry.HabitatSummary)?string.Empty:"\nHabitat: "+_entry.HabitatSummary+".");
            _detailBody.text+="\n\n"+ElementMatchupText.ForElement(_entry.Monster.Element);
            MonsterStats stats=_entry.Owned?_entry.CompanionStats:MonsterStats.For(_entry.Monster,form.Level);
            if(_stats!=null&&!_entry.Owned)_stats.text="REFERENCE \u00b7 Lv. "+form.Level+" \u00b7 Untrained";
            ShowStatGrid(stats);
            if(_statsGrid!=null)_statsGrid.gameObject.SetActive(overview);
            if(_monsterGrowthPoints!=null)_monsterGrowthPoints.text=_entry.Owned&&_monsterSession!=null?_monsterSession.Progress.GetFreeStatPoints(_entry.Monster)+(_monsterCompactGrowthPoints?string.Empty:" points available"):"Bond to train";
            string[] values={stats.Offence.ToString(),stats.Defence.ToString(),stats.MaxHp.ToString(),(stats.CriticalChance*100f).ToString("0.#")+"%"};
            int free=_entry.Owned&&_monsterSession!=null?_monsterSession.Progress.GetFreeStatPoints(_entry.Monster):0;
            for(int i=0;i<_monsterGrowthValues.Length&&i<values.Length;i++)if(_monsterGrowthValues[i]!=null)_monsterGrowthValues[i].text=values[i];
            for(int i=0;i<_monsterGrowthButtons.Length;i++)if(_monsterGrowthButtons[i]!=null)_monsterGrowthButtons[i].interactable=_entry.Owned&&free>0&&(i!=(int)MonsterStat.Critical||stats.CriticalChance<.5f);
            int equippedCount=0;foreach(var skill in _entry.EquippedSkills)if(skill!=null)equippedCount++;
            if(_equippedLabel!=null)_equippedLabel.text=_entry.Owned?"Equipped skills \u00b7 "+equippedCount+" / "+_equippedPanels.Length:"Not bonded \u00b7 No equipped skills";
            // Entries are immutable read-only snapshots, including learned skills,
            // equipped slots and finite uses. Form/back previews change none of them.
            if(!ReferenceEquals(_populatedSkillsEntry,_entry))PopulateDetailSkills();
            foreach(var panel in _skillPanels)if(panel!=null)panel.gameObject.SetActive(skills&&panel.Skill!=null);
            LayoutDetails(_frame.rect.size);ConfigureNavigation();
        }
        private static void UpdateOverviewArt(Image image,Sprite sprite)
        {
            if(image==null)return;
            image.sprite=sprite;
            var fitter=image.GetComponent<AspectRatioFitter>();
            if(fitter!=null&&sprite!=null&&sprite.rect.height>0f)fitter.aspectRatio=sprite.rect.width/sprite.rect.height;
        }
        private void RefreshDetailRecovery()
        {
            if (_entry == null) return;
            int hp = 0;
            int maximum = 1;
            if (_entry.Owned)
            {
                var progress = _monsterSession?.Progress;
                hp = progress?.GetMonsterHp(_entry.Monster) ?? _entry.CompanionHp;
                maximum = progress != null ? progress.GetMonsterStats(_entry.Monster).MaxHp : _entry.CompanionStats.MaxHp;
                if (_stats != null)
                {
                    bool sleeping = _monsterSession != null && _monsterSession.IsMonsterSleeping(_entry.Monster);
                    _stats.text = "CURRENT \u00b7 Lv. " + _entry.CompanionLevel + (sleeping ? " \u00b7 Sleeping / recovering" : string.Empty);
                }
            }
            if (_monsterHpValue != null) _monsterHpValue.text = _entry.Owned ? hp + " / " + maximum : string.Empty;
            if (_monsterHpFill != null) _monsterHpFill.anchorMax = new Vector2(Mathf.Clamp01((float)hp / maximum), 1f);
        }

        private void PopulateDetailSkills()
        {
            var known=new HashSet<string>();foreach(var skill in _entry.KnownSkills)known.Add(skill.Id);
            var equipped=new HashSet<string>();foreach(var skill in _entry.EquippedSkills)if(skill!=null)equipped.Add(skill.Id);
            if(_runeLibrary==null)_runeLibrary=Resources.Load<SkillRuneLibrary>("Aevareth/SkillRunes");
            for(int i=0;i<_equippedPanels.Length;i++)
            {
                if(!_entry.Owned)continue;
                BattleSkill skill=i<_entry.EquippedSkills.Count?_entry.EquippedSkills[i]:null;
                _equippedPanels[i].SetCornerRoleVisible(true);
                _equippedPanels[i].SetLibraryLockVisible(false);
                _equippedPanels[i].Show(skill,Rune(skill),_entry.GetSkillUses(skill),string.Empty,false,true);
            }
            var progression=SkillLearning.Progression(_entry.Monster);
            for(int i=0;i<_skillPanels.Length;i++)
            {
                if(_skillPanels[i]==null)continue;
                if(i>=progression.Count){_skillPanels[i].Show(null,null,0,string.Empty,false,true);_skillPanels[i].gameObject.SetActive(false);continue;}
                BattleSkill skill=progression[i];bool learned=known.Contains(skill.Id),isEquipped=equipped.Contains(skill.Id);
                bool eligible=_entry.Owned&&SkillLearning.Eligible(skill,_entry.Monster,_entry.CompanionLevel,_entry.CompanionStats);
                string state=isEquipped?"Equipped":learned?"Learned":
                    eligible?"Available to learn":"Unlocks at level "+SkillLearning.UnlockLevel(_entry.Monster,skill);
                _skillPanels[i].SetCornerRoleVisible(false);
                _skillPanels[i].SetLibraryLockVisible(true);
                _skillPanels[i].Show(skill,Rune(skill),learned?_entry.GetSkillUses(skill):-1,state,!learned&&!eligible,true);
            }
            _populatedSkillsEntry=_entry;
        }
        private void ShowStatGrid(MonsterStats stats)
        {
            if(_statsGrid==null&&!Application.isPlaying)AuthorStats();
            if(_statsGrid==null)return;
            _statsGrid.gameObject.SetActive(true);
            _statValues[0].text=(_entry.Owned?_entry.CompanionHp+" / ":string.Empty)+stats.MaxHp;
            _statValues[1].text=stats.Offence.ToString();_statValues[2].text=stats.Defence.ToString();
            _statValues[3].text=(stats.CriticalChance*100f).ToString("0.#")+"%";
        }
        public void AuthorStats()
        {
            if(Application.isPlaying)return;
#if UNITY_EDITOR
            if(_statsGrid==null)
            {
                var parent=_detailScroll!=null?_detailScroll.content:(RectTransform)_detail.transform;
                _statsGrid=CommerceUi.Rect("Codex Stats Grid",parent);var theme=CommerceUiTheme.Load();
                string[] names={"HP","Offence","Defence","Critical"};
                for(int i=0;i<4;i++)
                {
                    float left=(i%2)*.54f,bottom=i<2?.5f:0;
                    var label=CommerceUi.Text("Stat "+names[i],_statsGrid,names[i],theme,left,bottom,left+.20f,bottom+.5f,32);
                    label.alignment=TextAnchor.MiddleLeft;
                    _statValues[i]=CommerceUi.Text("Stat "+names[i]+" Value",_statsGrid,"",theme,left+.21f,bottom,left+.45f,bottom+.5f,34,true);
                    _statValues[i].alignment=TextAnchor.MiddleRight;
                }
            }
#endif
        }
        private Sprite Rune(BattleSkill skill)=>SkillArtworkView.Resolve(skill);
    }
}
