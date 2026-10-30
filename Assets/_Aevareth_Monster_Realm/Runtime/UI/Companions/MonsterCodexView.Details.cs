using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class MonsterCodexView
    {
        private SkillRuneLibrary _runeLibrary;
        private MonsterCodexEntry _populatedSkillsEntry;
        private void RefreshDetail()
        {
            if(_entry==null)return;
            _detailTitle.text=_entry.DisplayName;_detailTitle.fontSize=60;_detailTitle.resizeTextForBestFit=true;_detailTitle.resizeTextMinSize=40;_detailTitle.resizeTextMaxSize=60;
            _detailElement.text="No. "+_entry.Number.ToString("000")+" \u00b7 "+Elements.DisplayName(_entry.Monster.Element)+" \u00b7 "+(_entry.Owned?"Bonded \u00b7 Lv. "+_entry.CompanionLevel:_entry.Discovered?"Discovered":"Undiscovered");
            if(_gilded&&!_entry.Discovered)_detailElement.text="No. "+_entry.Number.ToString("000")+" \u00b7 Undiscovered";
            for(int i=0;i<_forms.Length;i++)
            {
                bool available=i<_entry.Forms.Count&&(!_gilded||_entry.Discovered);_forms[i].gameObject.SetActive(available);
                if(!available)continue;
                var label=_forms[i].GetComponentInChildren<Text>();label.fontSize=32;label.resizeTextForBestFit=false;
                label.text=(_entry.Forms[i].Stage==5?"Essence":"Stage "+_entry.Forms[i].Stage)+"\nLv. "+_entry.Forms[i].Level;
                label.color=_gilded?(i==_form?new Color(.48f,.32f,.10f):new Color(.063f,.173f,.188f)):(i==_form?new Color(.98f,.81f,.4f):new Color(.94f,.9f,.79f));
                _forms[i].interactable=true;
            }
            _backArt.gameObject.SetActive(false);
            if(_overview!=null)_overview.gameObject.SetActive(false);
            if(_skillsTab!=null){_skillsTab.gameObject.SetActive(_entry.Owned&&_train!=null);_skillsTab.GetComponentInChildren<Text>().text="Train & skills";}
            if(_readMore!=null)_readMore.gameObject.SetActive(false);
            if(_runes!=null)_runes.gameObject.SetActive(_entry.Discovered);
            if(_equippedRoot!=null)_equippedRoot.gameObject.SetActive(_entry.Owned);
            if(_equippedLabel!=null)_equippedLabel.gameObject.SetActive(_entry.Discovered);
            if(_formLabel!=null)_formLabel.gameObject.SetActive(_entry.Discovered);
            if(_stats!=null)_stats.gameObject.SetActive(_entry.Discovered);
            if(_detailScroll!=null)_detailScroll.gameObject.SetActive(true);
            if(_skillLibraryLabel==null)_skillLibraryLabel=(_detail.transform.Find("CodexSkillLibraryLabel")??_detailScroll?.content.Find("CodexSkillLibraryLabel"))?.GetComponent<Text>();
            if(_skillLibraryLabel!=null){_skillLibraryLabel.gameObject.SetActive(_entry.Discovered);_skillLibraryLabel.text="Skill library \u00b7 "+BattleSkills.All.Count;}
            foreach(var panel in _skillPanels)if(panel!=null)panel.gameObject.SetActive(_entry.Discovered);
            if(_statsGrid!=null)_statsGrid.gameObject.SetActive(_entry.Discovered);
            foreach(var panel in _equippedPanels)if(panel!=null)panel.gameObject.SetActive(_entry.Owned);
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
            _backArt.GetComponentInChildren<Text>().text=_back?"View front":"View back";
            _formLabel.text=(form.Stage==5?"Stage 5 \u00b7 Essence":"Stage "+form.Stage)+" \u00b7 Unlocks at Lv. "+form.Level;
            _detailBody.text=!form.Unlocked?"Reach Lv. "+form.Level+" with this companion to reveal this evolution.":"FIELD NOTES\n"+PassiveRules.Description(_entry.Monster.Passive)+
                (string.IsNullOrEmpty(_entry.HabitatSummary)?string.Empty:"\nHabitat: "+_entry.HabitatSummary+".");
            MonsterStats stats=_entry.Owned?_entry.CompanionStats:MonsterStats.For(_entry.Monster,form.Level);
            if(_stats!=null)_stats.text=(_entry.Owned?"CURRENT \u00b7 Lv. "+_entry.CompanionLevel:"REFERENCE \u00b7 Lv. "+form.Level+" \u00b7 Untrained");
            ShowStatGrid(stats);
            if(_equippedLabel!=null)_equippedLabel.text=_entry.Owned?"Equipped skills \u00b7 "+_entry.EquippedSkills.Count+" / "+_equippedPanels.Length:"Not bonded \u00b7 No equipped skills";
            // Entries are immutable read-only snapshots, including learned skills,
            // equipped slots and finite uses. Form/back previews change none of them.
            if(!ReferenceEquals(_populatedSkillsEntry,_entry))PopulateDetailSkills();
            LayoutDetails(_frame.rect.size);ConfigureNavigation();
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
                _equippedPanels[i].Show(skill,Rune(skill),_entry.GetSkillUses(skill),"Slot "+(i+1),false,true);
            }
            for(int i=0;i<_skillPanels.Length;i++)
            {
                if(_skillPanels[i]==null)continue;
                if(i>=BattleSkills.All.Count){_skillPanels[i].gameObject.SetActive(false);continue;}
                BattleSkill skill=BattleSkills.All[i];bool learned=known.Contains(skill.Id),isEquipped=equipped.Contains(skill.Id);
                bool eligible=_entry.Owned&&SkillLearning.Eligible(skill,_entry.Monster,_entry.CompanionLevel,_entry.CompanionStats);
                string state=isEquipped?"Equipped":learned?"Learned":
                    eligible?"Available to learn":"Locked \u00b7 "+skill.Requirements;
                _skillPanels[i].Show(skill,Rune(skill),learned?_entry.GetSkillUses(skill):-1,state,!learned&&!eligible);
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
