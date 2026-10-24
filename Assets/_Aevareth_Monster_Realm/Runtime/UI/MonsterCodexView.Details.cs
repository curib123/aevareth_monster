using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class MonsterCodexView
    {
        private SkillRuneLibrary _runeLibrary;
        private void RefreshDetail()
        {
            if(_entry==null)return;
            _detailTitle.text=_entry.DisplayName;
            _detailElement.text="No. "+_entry.Number.ToString("000")+" \u00b7 "+Elements.DisplayName(_entry.Monster.Element)+" \u00b7 "+(_entry.Owned?"Bonded \u00b7 Lv. "+_entry.CompanionLevel:_entry.Discovered?"Discovered":"Undiscovered");
            if(_gilded&&!_entry.Discovered)_detailElement.text="No. "+_entry.Number.ToString("000")+" · Undiscovered";
            for(int i=0;i<_forms.Length;i++)
            {
                bool available=i<_entry.Forms.Count&&(!_gilded||_entry.Discovered);_forms[i].gameObject.SetActive(available);
                if(!available)continue;
                var label=_forms[i].GetComponentInChildren<Text>();
                label.text=(_entry.Forms[i].Stage==5?"ESSENCE":"STAGE "+_entry.Forms[i].Stage)+"\nLv. "+_entry.Forms[i].Level;
                label.color=_gilded?(i==_form?new Color(.48f,.32f,.10f):new Color(.063f,.173f,.188f)):(i==_form?new Color(.98f,.81f,.4f):new Color(.94f,.9f,.79f));
                _forms[i].interactable=true;
            }
            _backArt.gameObject.SetActive(_entry.Discovered);
            if(_overview!=null)_overview.gameObject.SetActive(false);
            if(_skillsTab!=null)_skillsTab.gameObject.SetActive(false);
            if(_readMore!=null)_readMore.gameObject.SetActive(false);
            if(_runes!=null)_runes.gameObject.SetActive(_entry.Discovered);
            if(_equippedRoot!=null)_equippedRoot.gameObject.SetActive(_entry.Discovered);
            if(_equippedLabel!=null)_equippedLabel.gameObject.SetActive(_entry.Discovered);
            if(_detailScroll!=null)_detailScroll.gameObject.SetActive(_entry.Discovered);
            Transform skillLabel=_detail.transform.Find("CodexSkillLibraryLabel");if(skillLabel!=null)skillLabel.gameObject.SetActive(_entry.Discovered);
            foreach(var panel in _equippedPanels)if(panel!=null)panel.gameObject.SetActive(_entry.Owned);
            if(!_entry.Discovered)
            {
                Art(_monsterArt,_entry.Monster.GetFrontForLevel(1),Vector2.zero,Vector2.one);_monsterArt.color=Color.black;
                _formLabel.text="An unwritten chapter";
                _detailBody.text="Encounter this creature during exploration to reveal its name, produced forms and field notes. Browsing never counts as a sighting.";
                if(_stats!=null)_stats.text="UNDISCOVERED \u00b7 STATS AND SKILLS UNKNOWN";
                LayoutDetails(_frame.rect.size);ConfigureNavigation();return;
            }
            var form=_entry.Forms[Mathf.Clamp(_form,0,_entry.Forms.Count-1)];
            Art(_monsterArt,_back?form.Back:form.Front,Vector2.zero,Vector2.one);
            if(_runes!=null)_runes.SetFrame(_entry.Monster.Element,0,true,true);
            _backArt.GetComponentInChildren<Text>().text=_back?"VIEW FRONT":"VIEW BACK";
            _formLabel.text=(form.Stage==5?"Stage 5 \u00b7 Essence":"Stage "+form.Stage)+" \u00b7 Form archive Lv. "+form.Level;
            _detailBody.text=PassiveRules.Description(_entry.Monster.Passive)+
                (string.IsNullOrEmpty(_entry.HabitatSummary)?string.Empty:"\nHabitat: "+_entry.HabitatSummary+".");
            MonsterStats stats=_entry.Owned?_entry.CompanionStats:MonsterStats.For(_entry.Monster,form.Level);
            if(_stats!=null)_stats.text=(_entry.Owned?"CURRENT \u00b7 Lv. "+_entry.CompanionLevel:"REFERENCE \u00b7 Lv. "+form.Level+" \u00b7 untrained")+
                "\nHP  "+(_entry.Owned?_entry.CompanionHp+" / ":string.Empty)+stats.MaxHp+"     OFFENCE  "+stats.Offence+"     DEFENCE  "+stats.Defence+"     CRIT  "+(stats.CriticalChance*100f).ToString("0.#")+"%";
            if(_equippedLabel!=null)_equippedLabel.text=_entry.Owned?"EQUIPPED \u00b7 4 SAVED SLOTS":"EQUIPPED \u00b7 NO OWNED COMPANION";
            var known=new HashSet<string>();foreach(var skill in _entry.KnownSkills)known.Add(skill.Id);
            var equipped=new HashSet<string>();foreach(var skill in _entry.EquippedSkills)if(skill!=null)equipped.Add(skill.Id);
            if(_runeLibrary==null)_runeLibrary=Resources.Load<SkillRuneLibrary>("Aevareth/SkillRunes");
            for(int i=0;i<_equippedPanels.Length;i++)
            {
                if(!_entry.Owned)continue;
                BattleSkill skill=i<_entry.EquippedSkills.Count?_entry.EquippedSkills[i]:null;
                _equippedPanels[i].Show(skill,Rune(skill),_entry.GetSkillUses(skill),"EQUIPPED \u00b7 SLOT "+(i+1),false,true);
            }
            for(int i=0;i<_skillPanels.Length;i++)
            {
                BattleSkill skill=BattleSkills.All[i];bool learned=known.Contains(skill.Id),isEquipped=equipped.Contains(skill.Id);
                bool eligible=_entry.Owned&&SkillLearning.Eligible(skill,_entry.Monster,_entry.CompanionLevel,_entry.CompanionStats);
                string state=isEquipped?"LEARNED \u00b7 EQUIPPED":learned?"LEARNED":
                    eligible?"UNLEARNED \u00b7 AVAILABLE TO LEARN":"UNLEARNED \u00b7 "+skill.Requirements;
                _skillPanels[i].Show(skill,Rune(skill),learned?_entry.GetSkillUses(skill):-1,state,!learned&&!eligible);
            }
            LayoutDetails(_frame.rect.size);ConfigureNavigation();
        }
        private Sprite Rune(BattleSkill skill)
        {
            if(skill==null)return null;
            Sprite sprite=AevarethUiRuntime.ResolveTheme()?.FindSprite("rune_"+skill.Id);
            return sprite!=null?sprite:_runeLibrary!=null?_runeLibrary.Find(skill.Id):null;
        }
    }
}
