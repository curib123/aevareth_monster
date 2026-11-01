using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class MonsterCodexView
    {
        [SerializeField] private RectTransform _partyLibraryTabs;
        [SerializeField] private Button _allMonstersTab, _ownedMonstersTab, _partyToggle;
        [SerializeField] private Text _partyToggleLabel, _partyNotice;
        private bool _ownedLibrary;

        private HashSet<string> EquippedIds()
        {
            var result=new HashSet<string>(System.StringComparer.Ordinal);
            if(_monsterSession==null)return result;
            foreach(var monster in _monsterSession.GetEquippedMonsters(_monsterStarter,_catalog))
                if(monster!=null)result.Add(monster.Id);
            return result;
        }

        private void SelectLibraryTab(bool owned)
        {
            if(_ownedLibrary==owned)return;
            _ownedLibrary=owned;
            _search.SetTextWithoutNotify(string.Empty);
            _element.SetValueWithoutNotify(0);
            _discovery.SetValueWithoutNotify(0);
            RefreshResults();
            FocusFirst();
        }

        private void UpdateLibraryTabs()
        {
            if(_allMonstersTab!=null)_allMonstersTab.interactable=_ownedLibrary;
            if(_ownedMonstersTab!=null)_ownedMonstersTab.interactable=!_ownedLibrary;
        }

        private void RefreshPartyDetail()
        {
            if(_partyToggle==null)return;
            bool owned=_entry!=null&&_entry.Owned&&_monsterSession!=null;
            _partyToggle.gameObject.SetActive(owned);
            if(!owned){if(_partyNotice!=null)_partyNotice.gameObject.SetActive(false);return;}
            bool equipped=EquippedIds().Contains(_entry.Id);
            if(_partyToggleLabel!=null)_partyToggleLabel.text=equipped?"Remove":"Equip";
            if(_partyNotice!=null)_partyNotice.gameObject.SetActive(!string.IsNullOrEmpty(_partyNotice.text));
        }

        private void TogglePartyMember()
        {
            if(_entry==null||!_entry.Owned||_monsterSession==null)return;
            bool equipped=EquippedIds().Contains(_entry.Id);
            bool changed=equipped
                ?_monsterSession.TryUnequipMonster(_entry.Id,_monsterStarter,_catalog)
                :_monsterSession.TryEquipMonster(_entry.Id,_monsterStarter,_catalog);
            if(_partyNotice!=null)
            {
                _partyNotice.text=changed?string.Empty:_monsterSession.LastError;
                _partyNotice.gameObject.SetActive(!string.IsNullOrEmpty(_partyNotice.text));
            }
            if(changed)RefreshMonsterSnapshot();
        }

        private void LayoutPartyLibraryTabs(float width,float y,float available,float height)
        {
            if(_partyLibraryTabs==null)return;
            PortraitResponsiveLayout.Place(_partyLibraryTabs,width*.5f,y,available,height);
        }

        private void LayoutPartyDetail(float x,float y,float width,float height)
        {
            if(_partyToggle!=null)PortraitResponsiveLayout.Place((RectTransform)_partyToggle.transform,x,y,width,height);
            if(_partyNotice!=null&&_partyNotice.transform.parent is RectTransform parent)
                PortraitResponsiveLayout.Place(_partyNotice.rectTransform,parent.rect.width*.5f,y-height*.9f,parent.rect.width*.9f,height);
        }
    }
}
