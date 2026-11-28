using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed class MonsterCodexCard : MonoBehaviour
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _art;
        [SerializeField] private Text _number, _name, _state;
        [SerializeField] private Text _partyState;
        [SerializeField] private MonsterCardPanel _panel;
        [SerializeField] private RectTransform _actions;
        [SerializeField] private Button _removeButton, _partyButton;
        [SerializeField] private Text _partyButtonLabel;
        private UnityAction _clicked, _removeClicked, _partyClicked;
        private bool _owned, _offersWake;
        public Button Button=>_button;
        public Image Art=>_art;
        public Button RemoveButton=>_removeButton;
        public Button PartyButton=>_partyButton;
        internal bool OffersWake => _offersWake;
        public void Bind(MonsterCodexEntry entry,Action<MonsterCodexEntry> selected)
        {
            _owned=entry.Owned;
            if(_clicked!=null)_button.onClick.RemoveListener(_clicked);
            gameObject.name="CodexEntry_"+entry.Id;
            string state=entry.Owned?"BONDED · Lv. "+entry.CompanionLevel:
                entry.Monster.Kind==MonsterKind.Divine?"DIVINE":entry.Discovered?"DISCOVERED":"UNDISCOVERED";
            if(_panel!=null)
            {
                _panel.SetCodexLibraryCard(true);
                _panel.Show(entry.Monster,entry.Owned?entry.CompanionLevel:1,entry.CanInspect,false,"No. "+entry.Number.ToString("000")+" · "+state,
                    entry.CompanionStage);
                _panel.HideHealth();
            }
            else
            {
                if(_number!=null)_number.text=entry.Number.ToString("000")+"  /  "+Elements.DisplayName(entry.Monster.Element).ToUpperInvariant();
                if(_name!=null)_name.text=entry.DisplayName;
                if(_state!=null)_state.text=state;
                if(_art!=null)
                {
                    _art.sprite=entry.CanInspect?entry.Monster.GetFrontForStage(entry.CompanionStage):entry.Monster.Front;
                    _art.enabled=_art.sprite!=null;_art.color=entry.CanInspect?Color.white:Color.black;
                }
                AevarethUiSkin.ApplyCodexState(_button, Elements.AssetKey(entry.Monster.Element), entry.Owned, entry.CanInspect);
            }
            _clicked=()=>selected(entry);_button.onClick.AddListener(_clicked);
        }
        public void SetSelected(bool selected){if(_panel!=null)_panel.SetSelected(selected||(_panel.IsGilded&&_owned));}
        public void SetPartyState(bool visible, bool equipped, bool sleeping = false)
        {
            if(_partyState==null)return;
            _partyState.gameObject.SetActive(visible);
            if(visible)_partyState.text=(equipped?"EQUIPPED":"RESERVE")+(sleeping?" · SLEEPING":"");
        }
        public void SetPartyRecovery(bool equipped, bool sleeping, bool recoveringFromFaint)
        {
            _offersWake=sleeping;
            if(_partyButtonLabel!=null)_partyButtonLabel.text=recoveringFromFaint?"Recovering":sleeping?"Wake":equipped?"Unequip":"Equip";
            if(_partyButton!=null)_partyButton.interactable=!recoveringFromFaint;
        }
        public void SetPartyActions(MonsterCodexEntry entry, bool visible,
            Action<MonsterCodexEntry,Button> remove, Action<MonsterCodexEntry,Button,bool> toggle)
        {
            ClearPartyActions();
            if(_actions!=null)_actions.gameObject.SetActive(visible);
            if(!visible)return;
            if(_removeButton!=null&&remove!=null){_removeClicked=()=>remove(entry,_removeButton);_removeButton.onClick.AddListener(_removeClicked);}
            if(_partyButton!=null&&toggle!=null){_partyClicked=()=>toggle(entry,_partyButton,_offersWake);_partyButton.onClick.AddListener(_partyClicked);}
        }
        private void ClearPartyActions()
        {
            if(_removeClicked!=null&&_removeButton!=null)_removeButton.onClick.RemoveListener(_removeClicked);
            if(_partyClicked!=null&&_partyButton!=null)_partyButton.onClick.RemoveListener(_partyClicked);
            _removeClicked=null;_partyClicked=null;
        }
        public void FitPortrait(){if(_panel!=null)_panel.FitPortrait();}
        public void Unbind(int poolSlot)
        {
            ClearPartyActions();if(_actions!=null)_actions.gameObject.SetActive(false);
            if(_clicked!=null&&_button!=null)_button.onClick.RemoveListener(_clicked);
            _clicked=null;gameObject.name="CodexPoolSlot_"+poolSlot;
            if(_partyState!=null)_partyState.gameObject.SetActive(false);
            if(_panel!=null){_panel.SetCodexLibraryCard(false);_panel.Show(null,1,false,false);}
            else
            {
                if(_art!=null){_art.sprite=null;_art.enabled=false;}
                if(_number!=null)_number.text=string.Empty;
                if(_name!=null)_name.text=string.Empty;
                if(_state!=null)_state.text=string.Empty;
            }
        }
        private void OnDestroy(){ClearPartyActions();if(_clicked!=null&&_button!=null)_button.onClick.RemoveListener(_clicked);}
    }
}
