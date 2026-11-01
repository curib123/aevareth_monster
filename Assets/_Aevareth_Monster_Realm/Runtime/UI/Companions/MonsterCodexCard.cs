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
        private UnityAction _clicked;
        private bool _owned;
        public Button Button=>_button;
        public Image Art=>_art;
        public void Bind(MonsterCodexEntry entry,Action<MonsterCodexEntry> selected)
        {
            _owned=entry.Owned;
            if(_clicked!=null)_button.onClick.RemoveListener(_clicked);
            gameObject.name="CodexEntry_"+entry.Id;
            string state=entry.Owned?"BONDED · Lv. "+entry.CompanionLevel:entry.Discovered?"DISCOVERED":"UNDISCOVERED";
            if(_panel!=null)
            {
                _panel.Show(entry.Monster,entry.Owned?entry.CompanionLevel:1,entry.Discovered,false,"No. "+entry.Number.ToString("000")+" · "+state);
                _panel.HideHealth();
            }
            else
            {
                if(_number!=null)_number.text=entry.Number.ToString("000")+"  /  "+Elements.DisplayName(entry.Monster.Element).ToUpperInvariant();
                if(_name!=null)_name.text=entry.DisplayName;
                if(_state!=null)_state.text=state;
                AevarethUiSkin.ApplyCodexState(_button, entry.Monster.Element.ToString(), entry.Owned, entry.Discovered);
            }
            _clicked=()=>selected(entry);_button.onClick.AddListener(_clicked);
        }
        public void SetSelected(bool selected){if(_panel!=null)_panel.SetSelected(selected||(_panel.IsGilded&&_owned));}
        public void SetPartyState(bool visible, bool equipped)
        {
            if(_partyState==null)return;
            _partyState.gameObject.SetActive(visible);
            if(visible)_partyState.text=equipped?"EQUIPPED":"RESERVE";
        }
        public void FitPortrait(){if(_panel!=null)_panel.FitPortrait();}
        public void Unbind(int poolSlot)
        {
            if(_clicked!=null&&_button!=null)_button.onClick.RemoveListener(_clicked);
            _clicked=null;gameObject.name="CodexPoolSlot_"+poolSlot;
            if(_partyState!=null)_partyState.gameObject.SetActive(false);
            if(_panel!=null)_panel.Show(null,1,false,false);
            else
            {
                if(_art!=null){_art.sprite=null;_art.enabled=false;}
                if(_number!=null)_number.text=string.Empty;
                if(_name!=null)_name.text=string.Empty;
                if(_state!=null)_state.text=string.Empty;
            }
        }
        private void OnDestroy(){if(_clicked!=null&&_button!=null)_button.onClick.RemoveListener(_clicked);}
    }
}
