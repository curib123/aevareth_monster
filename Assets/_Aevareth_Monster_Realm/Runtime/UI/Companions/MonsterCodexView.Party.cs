using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class MonsterCodexView
    {
        [SerializeField] private RectTransform _partyLibraryTabs;
        [SerializeField] private Button _allMonstersTab, _ownedMonstersTab, _divineMonstersTab, _partyToggle;
        [SerializeField] private Text _partyToggleLabel, _partyNotice;
        [SerializeField] private Button _collectionRemoveButton, _removeConfirmButton, _removeCancelButton;
        [SerializeField] private Image _partyToggleIcon;
        [SerializeField] private Sprite _partyEquipIcon, _partyUnequipIcon;
        [SerializeField] private GameObject _removeConfirmRoot;
        [SerializeField] private Text _removeConfirmText;
        [SerializeField] private Text _libraryPartyNotice;
        [SerializeField, Min(0f)] private float _collectionActionsHeight=76f;
        private enum LibraryTab { Wild, Owned, Divine }
        private LibraryTab _libraryTab;
        private bool _ownedLibrary=>_libraryTab==LibraryTab.Owned;
        private bool _detailOffersWake;
        private int _recoveryRevision;

        private void RefreshPartyRecovery()
        {
            if(_monsterSession==null||_recoveryRevision==_monsterSession.RecoveryRevision)return;
            _recoveryRevision=_monsterSession.RecoveryRevision;
            if(IsDetailOpen)
            {
                RefreshPartyDetail();
                RefreshDetailRecovery();
            }
            else if(_ownedLibrary)
            {
                var equipped=EquippedIds();
                for(int i=0;i<_results.Count&&i<_cards.Length;i++)
                    RefreshLibraryPartyRecovery(_cards[i],_results[i],equipped.Contains(_results[i].Id));
            }
            ConfigureNavigation();
        }

        private void RefreshLibraryPartyRecovery(MonsterCodexCard card, MonsterCodexEntry entry, bool equipped)
        {
            bool sleeping=_monsterSession!=null&&_monsterSession.IsMonsterSleeping(entry.Monster);
            card.SetPartyState(_ownedLibrary&&entry.Owned,equipped,sleeping);
            card.SetPartyRecovery(equipped,sleeping,_monsterSession!=null&&_monsterSession.IsMonsterRecoveringFromFaint(entry.Monster));
        }
        private MonsterCodexEntry _pendingRemoval;
        private Button _removalOrigin;
        private bool _removalFromLibrary;

        private HashSet<string> EquippedIds()
        {
            var result=new HashSet<string>(System.StringComparer.Ordinal);
            if(_monsterSession==null)return result;
            foreach(var monster in _monsterSession.GetEquippedMonsters(_monsterStarter,_catalog))
                if(monster!=null)result.Add(monster.Id);
            return result;
        }

        /// <summary>The saved party's ids in slot order, straight from the session, so the list always matches the saved party.</summary>
        private List<string> EquippedIdsInSlotOrder()
        {
            var result=new List<string>(WorldSession.PartyCapacity);
            if(_monsterSession==null)return result;
            foreach(var monster in _monsterSession.GetEquippedMonsters(_monsterStarter,_catalog))
                if(monster!=null&&!result.Contains(monster.Id))result.Add(monster.Id);
            return result;
        }

        private void ShowOwnedLibrary()=>SelectLibraryTab(LibraryTab.Owned);
        private void ShowDivineLibrary()=>SelectLibraryTab(LibraryTab.Divine);

        private void SelectLibraryTab(LibraryTab tab)
        {
            if(_libraryTab==tab)return;
            _libraryTab=tab;
            SetLibraryPartyNotice(string.Empty);
            _search.SetTextWithoutNotify(string.Empty);
            _element.SetValueWithoutNotify(0);
            _discovery.SetValueWithoutNotify(0);
            RefreshResults();
            FocusFirst();
        }

        private void UpdateLibraryTabs()
        {
            if(_allMonstersTab!=null)_allMonstersTab.interactable=_libraryTab!=LibraryTab.Wild;
            if(_ownedMonstersTab!=null)_ownedMonstersTab.interactable=!_ownedLibrary;
            if(_divineMonstersTab!=null)_divineMonstersTab.interactable=_libraryTab!=LibraryTab.Divine;
        }

        private void RefreshPartyDetail()
        {
            if(_partyToggle==null)return;
            bool owned=_entry!=null&&_entry.Owned&&_monsterSession!=null;
            _partyToggle.gameObject.SetActive(owned);
            if(_collectionRemoveButton!=null)_collectionRemoveButton.gameObject.SetActive(owned);
            if(!owned){if(_partyNotice!=null)_partyNotice.gameObject.SetActive(false);return;}
            bool equipped=EquippedIds().Contains(_entry.Id);
            bool sleeping=_monsterSession.IsMonsterSleeping(_entry.Monster);
            _detailOffersWake=sleeping;
            bool recoveringFromFaint=_monsterSession.IsMonsterRecoveringFromFaint(_entry.Monster);
            _partyToggle.interactable=!recoveringFromFaint;
            if(_partyToggleLabel!=null)_partyToggleLabel.text=recoveringFromFaint?"Recovering":sleeping?"Wake":equipped?"Remove":"Equip";
            if(_partyToggleIcon!=null)_partyToggleIcon.sprite=equipped&&!sleeping?_partyUnequipIcon:_partyEquipIcon;
            if(_partyNotice!=null)_partyNotice.gameObject.SetActive(!string.IsNullOrEmpty(_partyNotice.text));
        }

        private void RequestCollectionRemoval()
        {
            ShowRemovalConfirmation(_entry,_collectionRemoveButton,false);
        }

        private void RequestLibraryRemoval(MonsterCodexEntry entry,Button origin)
        {
            if(!IsOpen||IsDetailOpen||!_ownedLibrary)return;
            SetLibraryPartyNotice(string.Empty);
            ShowRemovalConfirmation(entry,origin,true);
        }

        private void ShowRemovalConfirmation(MonsterCodexEntry entry,Button origin,bool fromLibrary)
        {
            if(entry==null||!entry.Owned||_monsterSession==null||_removeConfirmRoot==null)return;
            _pendingRemoval=entry;_removalOrigin=origin;_removalFromLibrary=fromLibrary;
            if(_removeConfirmText!=null)_removeConfirmText.text="Remove "+entry.DisplayName+" from your collection?"+
                (EquippedIds().Contains(entry.Id)?"\nIt will also leave your battle party.":string.Empty);
            _removeConfirmRoot.SetActive(true);ConfigureNavigation();Select(_removeCancelButton);
        }

        private void CancelCollectionRemoval()
        {
            if(_removeConfirmRoot==null||!_removeConfirmRoot.activeSelf)return;
            _removeConfirmRoot.SetActive(false);ConfigureNavigation();SelectRemovalOrigin();
            _pendingRemoval=null;_removalOrigin=null;_removalFromLibrary=false;
        }

        private void ConfirmCollectionRemoval()
        {
            if(_pendingRemoval==null||_monsterSession==null||_removeConfirmRoot==null||!_removeConfirmRoot.activeSelf)return;
            var removed=_pendingRemoval;var origin=_removalOrigin;bool fromLibrary=_removalFromLibrary;
            if(!_monsterSession.TryRemoveMonster(removed.Id,_monsterStarter,_catalog))
            {
                _removeConfirmRoot.SetActive(false);
                if(fromLibrary)SetLibraryPartyNotice(_monsterSession.LastError);
                else if(_partyNotice!=null){_partyNotice.text=_monsterSession.LastError;_partyNotice.gameObject.SetActive(true);}
                ConfigureNavigation();SelectRemovalOrigin();
                _pendingRemoval=null;_removalOrigin=null;_removalFromLibrary=false;return;
            }
            _removeConfirmRoot.SetActive(false);
            _pendingRemoval=null;_removalOrigin=null;_removalFromLibrary=false;
            if(fromLibrary)
            {
                if(_entry!=null&&_entry.Id==removed.Id)_entry=null;
                RefreshLibraryAfterPartyChange(origin);
            }
            else {RefreshMonsterSnapshot();BackToLibrary();}
        }

        private void SelectRemovalOrigin()
        {
            if(_removalOrigin!=null&&_removalOrigin.isActiveAndEnabled)Select(_removalOrigin);
            else if(_removalFromLibrary)FocusFirst();
            else Select(_collectionRemoveButton);
        }

        private void ToggleLibraryPartyMember(MonsterCodexEntry entry,Button origin,bool offersWake)
        {
            if(!IsOpen||IsDetailOpen||!_ownedLibrary||entry==null||!entry.Owned||_monsterSession==null)return;
            bool sleeping=_monsterSession.IsMonsterSleeping(entry.Monster);
            if(sleeping!=offersWake){RefreshPartyRecovery();return;}
            bool equipped=EquippedIds().Contains(entry.Id);
            bool changed=sleeping?_monsterSession.TrySetMonsterSleeping(entry.Monster,false):equipped
                ?_monsterSession.TryUnequipMonster(entry.Id,_monsterStarter,_catalog)
                :_monsterSession.TryEquipMonster(entry.Id,_monsterStarter,_catalog);
            SetLibraryPartyNotice(changed?string.Empty:_monsterSession.LastError);
            if(changed)RefreshLibraryAfterPartyChange(origin,entry.Id);
            else Select(origin);
        }

        private void SetLibraryPartyNotice(string message)
        {
            if(_libraryPartyNotice==null)return;
            _libraryPartyNotice.text=message??string.Empty;
            _libraryPartyNotice.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }

        /// <summary>Rebuilds the list from the saved party, so an equipped, unequipped or removed monster is re-ordered at once.</summary>
        private void RefreshLibraryAfterPartyChange(Button origin,string movedId=null)
        {
            Vector2 offset=_monsterScroll!=null&&_monsterScroll.content!=null?_monsterScroll.content.anchoredPosition:Vector2.zero;
            _index=new MonsterCodexIndex(_catalog,_maps,_monsterSession.Progress,_monsterStarter);
            RefreshResults();
            Button moved=null;
            for(int i=0;!string.IsNullOrEmpty(movedId)&&i<_results.Count&&i<_cards.Length;i++)
                if(_results[i].Id==movedId&&_cards[i].PartyButton!=null&&_cards[i].PartyButton.isActiveAndEnabled)
                {moved=_cards[i].PartyButton;break;}
            if(_monsterScroll!=null&&_monsterScroll.content!=null&&_monsterScroll.viewport!=null)
            {
                Canvas.ForceUpdateCanvases();_monsterScroll.StopMovement();
                float maximum=Mathf.Max(0,_monsterScroll.content.rect.height-_monsterScroll.viewport.rect.height);
                float y=Mathf.Clamp(offset.y,0,maximum);
                if(moved!=null)y=KeepCardInView(moved.GetComponentInParent<MonsterCodexCard>().transform as RectTransform,y,maximum);
                _monsterScroll.content.anchoredPosition=new Vector2(offset.x,y);
            }
            if(moved!=null)Select(moved);
            else if(origin!=null&&origin.isActiveAndEnabled)Select(origin);else FocusFirst();
        }

        // The card moves when the party changes; scroll just enough that it stays on screen.
        private float KeepCardInView(RectTransform card,float offset,float maximum)
        {
            if(card==null)return offset;
            var content=_monsterScroll.content;
            Bounds bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(content,card);
            float top=content.rect.yMax-bounds.max.y,height=bounds.size.y,view=_monsterScroll.viewport.rect.height;
            if(top<offset)offset=top;
            else if(top+height>offset+view)offset=top+height-view;
            return Mathf.Clamp(offset,0,maximum);
        }

        private void TogglePartyMember()
        {
            if(_entry==null||!_entry.Owned||_monsterSession==null)return;
            bool sleeping=_monsterSession.IsMonsterSleeping(_entry.Monster);
            if(sleeping!=_detailOffersWake){RefreshPartyRecovery();return;}
            bool equipped=EquippedIds().Contains(_entry.Id);
            bool changed=sleeping?_monsterSession.TrySetMonsterSleeping(_entry.Monster,false):equipped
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
            float size=Mathf.Min(104f,Mathf.Min(height*1.25f,width*.45f));
            if(_collectionRemoveButton!=null)PortraitResponsiveLayout.Place((RectTransform)_collectionRemoveButton.transform,x-size*.58f,y,size,size);
            if(_partyToggle!=null)PortraitResponsiveLayout.Place((RectTransform)_partyToggle.transform,x+size*.58f,y,size,size);
            if(_partyNotice!=null&&_partyNotice.transform.parent is RectTransform parent)
                PortraitResponsiveLayout.Place(_partyNotice.rectTransform,parent.rect.width*.5f,y-height*.9f,parent.rect.width*.9f,height);
        }
    }
}
