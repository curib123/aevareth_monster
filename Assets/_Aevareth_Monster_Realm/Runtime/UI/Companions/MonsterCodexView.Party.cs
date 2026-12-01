using System.Collections.Generic;
using System.Linq;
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
        [SerializeField] private Image _releaseArtwork;
        [SerializeField] private Text _releaseName;
        [SerializeField] private RectTransform _detailActions;
        [SerializeField] private Button _wakeDetail, _leadDetail;
        [SerializeField] private Text _recoverySkills, _recoveryTime;
        private MonsterArtworkSlot _releaseArtSlot;
        internal bool IsShowingWakeAction => IsDetailOpen && !PartyExchangeOpen && _wakeDetail != null && _wakeDetail.isActiveAndEnabled &&
            _wakeDetail.interactable && _entry != null && _monsterSession != null && _monsterSession.IsMonsterSleeping(_entry.Monster) &&
            _monsterSession.Progress.GetEquippedSkills(_entry.Monster).Any(skill => skill != null && _monsterSession.Progress.GetSkillUses(_entry.Id, skill) > 0) &&
            (_removeConfirmRoot == null || !_removeConfirmRoot.activeSelf);
        [SerializeField] private Text _libraryPartyNotice;
        [SerializeField, Min(0f)] private float _collectionActionsHeight=76f;
        private enum LibraryTab { Wild, Owned, Divine }
        private LibraryTab _libraryTab;
        private bool _ownedLibrary=>_libraryTab==LibraryTab.Owned;
        private int _recoveryRevision;

        private void RefreshPartyRecovery()
        {
            if(_monsterSession==null||_recoveryRevision==_monsterSession.RecoveryRevision)return;
            _recoveryRevision=_monsterSession.RecoveryRevision;
            if(IsDetailOpen)
            {
                RefreshPartyDetail();
                RefreshDetailRecovery();
                if (_monsterTab == 1) PopulateDetailSkills();
            }
            else if(_ownedLibrary)
            {
                RefreshPartyOverview();
                for(int i=0;i<_results.Count&&i<_cards.Length;i++)
                    RefreshLibraryPartyRecovery(_cards[i],_results[i]);
            }
            ConfigureNavigation();
        }

        private void RefreshLibraryPartyRecovery(MonsterCodexCard card, MonsterCodexEntry entry)
        {
            bool sleeping=_monsterSession!=null&&_monsterSession.IsMonsterSleeping(entry.Monster);
            bool recovering=sleeping&&_monsterSession.IsMonsterRecoveringFromFaint(entry.Monster);
            card.SetPartyRecovery(_ownedLibrary&&entry.Owned,sleeping,recovering,recovering?_recoveringIcon:_sleepIcon);
        }
        private MonsterCodexEntry _pendingRemoval;

        private HashSet<string> EquippedIds()
        {
            var result=new HashSet<string>(System.StringComparer.Ordinal);
            if(_monsterSession==null)return result;
            foreach(var monster in _monsterSession.GetEquippedMonsters(_monsterStarter,_catalog))
                if(monster!=null)result.Add(monster.Id);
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
            FadeResults();
            AevarethUiRuntime.PlayCue("sfx_ui_tab_switch");
            FocusFirst();
            PresentNewSighting();
        }

        private void UpdateLibraryTabs()
        {
            if (_libraryTabIndicators != null)
                for (int i = 0; i < _libraryTabIndicators.Length; i++)
                    if (_libraryTabIndicators[i] != null) _libraryTabIndicators[i].gameObject.SetActive(i == (int)_libraryTab);
            if (_libraryBackdrop != null) _libraryBackdrop.sprite = _libraryTab == LibraryTab.Divine ? _divineBackdrop : _wildBackdrop;
            if(_allMonstersTab!=null)_allMonstersTab.interactable=_libraryTab!=LibraryTab.Wild;
            if(_ownedMonstersTab!=null)_ownedMonstersTab.interactable=!_ownedLibrary;
            if(_divineMonstersTab!=null)_divineMonstersTab.interactable=_libraryTab!=LibraryTab.Divine;
        }

        private void RefreshPartyDetail()
        {
            if(_partyToggle==null)return;
            bool owned=_entry!=null&&_entry.Owned&&_monsterSession!=null;
            if (_detailActions != null) _detailActions.gameObject.SetActive(owned && _monsterTab == 0);
            _partyToggle.gameObject.SetActive(owned);
            if(!owned){if(_partyNotice!=null)_partyNotice.gameObject.SetActive(false);return;}
            var party = _monsterSession.GetEquippedMonsters(_monsterStarter, _catalog);
            bool equipped = _monsterSession.IsMonsterEquipped(_entry.Id, _monsterStarter, _catalog);
            bool sleeping=_monsterSession.IsMonsterSleeping(_entry.Monster);
            _partyToggle.interactable = !equipped || party.Count > 1;
            if(_partyToggleLabel!=null)_partyToggleLabel.text=equipped?"Unequip":party.Count>=WorldSession.PartyCapacity?"Replace":"Equip";
            if(_partyToggleIcon!=null)_partyToggleIcon.sprite=equipped?_partyUnequipIcon:_partyEquipIcon;
            if (_wakeDetail != null)
            {
                _wakeDetail.gameObject.SetActive(_monsterSession.Progress.NeedsRecovery(_entry.Monster));
                bool faintRecovery = _monsterSession.IsMonsterRecoveringFromFaint(_entry.Monster);
                _wakeDetail.interactable = !faintRecovery;
                _wakeDetail.GetComponentInChildren<Text>(true).text = faintRecovery ? "Recovering" : sleeping ? "Wake" : "Recover";
            }
            if (_leadDetail != null) _leadDetail.gameObject.SetActive(equipped && !sleeping && _monsterSession.GetActiveMonster(_monsterStarter, _catalog)?.Id != _entry.Id);
            if (_collectionRemoveButton != null) _collectionRemoveButton.gameObject.SetActive(_entry.Id != _monsterStarter && _entry.Monster.Kind != MonsterKind.Divine &&
                (!equipped || party.Count > 1) && !_monsterSession.HasPendingProgressionFor(_entry.Id));
            if(_partyNotice!=null)_partyNotice.gameObject.SetActive(!string.IsNullOrEmpty(_partyNotice.text));
        }

        private void RequestCollectionRemoval()
        {
            if (!IsDetailOpen || PartyExchangeOpen || _entry == null || !_entry.Owned || _monsterSession == null ||
                _removeConfirmRoot == null || _removeConfirmRoot.activeSelf || !_collectionRemoveButton.isActiveAndEnabled) return;
            _pendingRemoval = _entry;
            _removeConfirmRoot.SetActive(true);
            if (_releaseName != null) _releaseName.text = _entry.Monster.GetFormName(_entry.CompanionStage);
            if (_removeConfirmText != null) _removeConfirmText.text = _monsterSession.IsMonsterEquipped(_entry.Id, _monsterStarter, _catalog)
                ? "Leaves your collection and battle party." : "Leaves your collection.";
            FitReleaseArtwork();
            ConfigureNavigation();Select(_removeCancelButton);
        }

        private void FitReleaseArtwork()
        {
            if (_releaseArtwork == null || _pendingRemoval == null) return;
            var sprite = _pendingRemoval.Monster.GetFrontForStage(_pendingRemoval.CompanionStage);
            _releaseArtwork.sprite = sprite;
            _releaseArtwork.enabled = sprite != null;
            if (sprite != null) MonsterSilhouetteLayout.FitInRect(_releaseArtwork, sprite,
                _bounds.TryGetValue(sprite, out Rect bounds) ? bounds : new Rect(0, 0, 1, 1),
                _releaseArtSlot.Resolve(_releaseArtwork.rectTransform), MonsterSizeContext.Card, maximumStage: 1);
        }

        private void CancelCollectionRemoval()
        {
            if(_removeConfirmRoot==null||!_removeConfirmRoot.activeSelf)return;
            _removeConfirmRoot.SetActive(false);ConfigureNavigation();Select(_collectionRemoveButton);
            _pendingRemoval=null;
        }

        private void ConfirmCollectionRemoval()
        {
            if(_pendingRemoval==null||_monsterSession==null||_removeConfirmRoot==null||!_removeConfirmRoot.activeSelf)return;
            if(!_monsterSession.TryRemoveMonster(_pendingRemoval.Id,_monsterStarter,_catalog))
            {
                if (_removeConfirmText != null) _removeConfirmText.text = _monsterSession.LastError;
                Select(_removeCancelButton);return;
            }
            _removeConfirmRoot.SetActive(false);
            _pendingRemoval=null;
            _index=new MonsterCodexIndex(_catalog,_maps,_monsterSession.Progress,_monsterStarter);
            if (Application.isPlaying) GetComponentInParent<HomeScreen>()?.RefreshParty(false);
            BackToLibrary();
        }

        private void SetLibraryPartyNotice(string message)
        {
            if(_libraryPartyNotice==null)return;
            _libraryPartyNotice.text=message??string.Empty;
            _libraryPartyNotice.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }

        private void TogglePartyMember()
        {
            if(!CanEditDetailParty || !_partyToggle.IsInteractable())return;
            bool equipped=EquippedIds().Contains(_entry.Id);
            if (!equipped && _monsterSession.GetEquippedMonsters(_monsterStarter, _catalog).Count >= WorldSession.PartyCapacity)
            {
                BeginPartyReplacement(_entry, _partyToggle);
                return;
            }
            AfterDetailPartyAction(equipped
                ?_monsterSession.TryUnequipMonster(_entry.Id,_monsterStarter,_catalog)
                :_monsterSession.TryEquipMonster(_entry.Id,_monsterStarter,_catalog));
        }

        private void WakeDetailMonster()
        {
            if (CanEditDetailParty && _wakeDetail.isActiveAndEnabled && _wakeDetail.interactable)
            {
                bool sleeping = _monsterSession.IsMonsterSleeping(_entry.Monster);
                AfterDetailPartyAction(_monsterSession.TrySetMonsterSleeping(_entry.Monster, !sleeping), sleeping ? SleepPresentation.WakeCue : SleepPresentation.StartCue);
            }
        }

        private bool CanEditDetailParty => IsDetailOpen && _entry != null && _entry.Owned && _monsterSession != null &&
            (!Application.isPlaying || _partyActionFrame != Time.frameCount) && !PartyExchangeOpen &&
            (_removeConfirmRoot == null || !_removeConfirmRoot.activeSelf);

        private void MakeDetailLead()
        {
            if (CanEditDetailParty && _leadDetail.isActiveAndEnabled && !_monsterSession.IsMonsterSleeping(_entry.Monster) &&
                _monsterSession.IsMonsterEquipped(_entry.Id, _monsterStarter, _catalog))
                AfterDetailPartyAction(_monsterSession.TrySetActiveMonster(_entry.Id, _monsterStarter, _catalog));
        }

        private void AfterDetailPartyAction(bool changed, string cue = "ui_confirm")
        {
            _partyActionFrame = Time.frameCount;
            if(_partyNotice!=null)
            {
                _partyNotice.text=changed?string.Empty:_monsterSession.LastError;
                _partyNotice.gameObject.SetActive(!string.IsNullOrEmpty(_partyNotice.text));
            }
            if(changed)
            {
                if (Application.isPlaying) GetComponentInParent<HomeScreen>()?.RefreshParty(false);
                RefreshMonsterSnapshot();Select(_partyToggle);
            }
            AevarethUiRuntime.PlayCue(changed ? cue : "ui_error");
        }

        private void LayoutPartyLibraryTabs(float width,float y,float available,float height)
        {
            if(_partyLibraryTabs==null)return;
            PortraitResponsiveLayout.Place(_partyLibraryTabs,width*.5f,y,available,height);
        }

        private void LayoutPartyDetail(float x,float y,float width,float height)
        {
            if (_detailActions != null) return;
            float size=Mathf.Min(104f,Mathf.Min(height*1.25f,width*.45f));
            if(_collectionRemoveButton!=null)PortraitResponsiveLayout.Place((RectTransform)_collectionRemoveButton.transform,x-size*.58f,y,size,size);
            if(_partyToggle!=null)PortraitResponsiveLayout.Place((RectTransform)_partyToggle.transform,x+size*.58f,y,size,size);
            if(_partyNotice!=null&&_partyNotice.transform.parent is RectTransform parent)
                PortraitResponsiveLayout.Place(_partyNotice.rectTransform,parent.rect.width*.5f,y-height*.9f,parent.rect.width*.9f,height);
        }
    }
}
