using System.Text;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class MonsterCodexView
    {
        private void RefreshDetail()
        {
            if(_entry==null)return;
            _detailTitle.text=_entry.DisplayName;
            _detailElement.text="No. "+_entry.Number.ToString("000")+"  /  "+Elements.DisplayName(_entry.Monster.Element)+"  /  "+(_entry.Owned?"Bonded · Lv. "+_entry.CompanionLevel:_entry.Discovered?"Discovered":"Undiscovered");
            for(int i=0;i<_forms.Length;i++)
            {
                bool available=i<_entry.Forms.Count;_forms[i].gameObject.SetActive(available);
                if(available){var label=_forms[i].GetComponentInChildren<Text>();label.text=(_entry.Forms[i].Stage==5?"ESSENCE":"STAGE "+(i+1))+"\nLv. "+_entry.Forms[i].Level;label.color=i==_form?new Color(.98f,.81f,.4f):new Color(.94f,.9f,.79f);_forms[i].interactable=true;}
            }
            _backArt.gameObject.SetActive(_entry.Discovered);_skillsTab.interactable=_entry.Discovered;_overview.interactable=true;
            _skillsTab.GetComponentInChildren<Text>().color=_skills?new Color(.98f,.81f,.4f):new Color(.94f,.9f,.79f);
            _overview.GetComponentInChildren<Text>().color=!_skills?new Color(.98f,.81f,.4f):new Color(.94f,.9f,.79f);
            _runes.gameObject.SetActive(_entry.Discovered);
            if(!_entry.Discovered)
            {
                Art(_monsterArt,_entry.Monster.GetFrontForLevel(1),new Vector2(540,1115),new Vector2(440,420));_monsterArt.color=Color.black;
                _formLabel.text="An unwritten chapter";
                _detailBody.text="UNDISCOVERED\n\nEncounter this creature during exploration to reveal its name, habitats, produced forms and field notes.\n\nYour starter and captured companions are already recorded. Browsing the journal never counts as a sighting.";
                _readMore.gameObject.SetActive(false);
            }
            else
            {
                var form=_entry.Forms[Mathf.Clamp(_form,0,_entry.Forms.Count-1)];
                Art(_monsterArt,_back?form.Back:form.Front,new Vector2(540,1115),new Vector2(440,420));
                _runes.SetFrame(_entry.Monster.Element,0,true,true);
                _backArt.GetComponentInChildren<Text>().text=_back?"VIEW FRONT":"VIEW BACK";
                _formLabel.text=(form.Stage==5?"Stage 5 · Essence":"Stage "+form.Stage)+"   /   Reference Lv. "+form.Level;
                _detailBody.text=_skills?SkillText():OverviewText(form);
                _readMore.gameObject.SetActive(true);
            }
            _detailScroll.StopMovement();Canvas.ForceUpdateCanvases();_detailScroll.verticalNormalizedPosition=1;
        }
        private string OverviewText(MonsterCodexForm form)
        {
            MonsterStats stats=MonsterStats.For(_entry.Monster,form.Level);
            var text=new StringBuilder("REFERENCE STATS · Lv. ").Append(form.Level).Append(" (untrained)\n");
            text.Append("HP ").Append(stats.MaxHp).Append("     OFF ").Append(stats.Offence).Append("     DEF ").Append(stats.Defence).Append("     CRIT ").Append((stats.CriticalChance*100).ToString("0.#")).Append("%\n\n");
            text.Append("PASSIVE · ").Append(_entry.Monster.Passive).Append('\n').Append(PassiveRules.Description(_entry.Monster.Passive)).Append("\n\nHABITATS\n");
            text.Append(string.IsNullOrEmpty(_entry.HabitatSummary)?"No wild habitat recorded in the current realm maps.":_entry.HabitatSummary).Append("\n\nELEMENTAL FIELD NOTES\n");
            var strong=new StringBuilder();var vulnerable=new StringBuilder();
            foreach(MapElement element in Elements.All)
            {
                if(Elements.EffectivenessPercent(_entry.Monster.Element,element)>100){if(strong.Length>0)strong.Append(", ");strong.Append(Elements.DisplayName(element));}
                if(Elements.EffectivenessPercent(element,_entry.Monster.Element)>100){if(vulnerable.Length>0)vulnerable.Append(", ");vulnerable.Append(Elements.DisplayName(element));}
            }
            text.Append("Native attacks are strong against: ").Append(strong.Length>0?strong.ToString():"none").Append(".\nVulnerable to: ").Append(vulnerable.Length>0?vulnerable.ToString():"none").Append(".\n\nSkill elements determine actual effectiveness.\n\nFORM ARCHIVE\n");
            text.Append(_entry.Forms.Count).Append(" produced forms. Select a stage above to inspect its front/back art and reference stats.\n\nCompanion training, HP and equipped skills remain unchanged.");
            return text.ToString();
        }
        private string SkillText()
        {
            var text=new StringBuilder("SKILL REFERENCE\nNative pool · information only\n\n");
            if(_entry.Owned)
            {
                text.Append("Your companion currently knows ").Append(_entry.KnownSkills.Count).Append(" skills:\n");
                for(int i=0;i<_entry.KnownSkills.Count;i++){if(i>0)text.Append(" · ");text.Append(_entry.KnownSkills[i].DisplayName);}
                text.Append("\n\n");
            }
            text.Append("Automatic assignments are seeded per companion. Learn and equip moves from Companions. This reference does not unlock them.\n\n");
            foreach(var skill in BattleSkills.NativeLearnset(_entry.Monster.Element))
                text.Append(skill.DisplayName).Append("  /  ").Append(skill.Role).Append("\n").Append(skill.MaxUses).Append(" uses · ").Append(skill.Requirements).Append("\n").Append(skill.Description).Append("\n\n");
            return text.ToString();
        }
    }
}
