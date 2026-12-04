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
        [SerializeField] private Image _recovery;
        [SerializeField] private MonsterCardPanel _panel;
        [SerializeField] private RectTransform _actions;
        [UnityEngine.Serialization.FormerlySerializedAs("_removeButton"), SerializeField] private Button _wakeButton;
        [SerializeField] private Button _partyButton;
        [SerializeField] private Text _partyButtonLabel;
        private UnityAction _clicked, _wakeClicked, _partyClicked;
        private bool _owned, _offersWake;
        public Button Button=>_button;
        public Image Art=>_panel!=null?_panel.Portrait:_art;
        public Button WakeButton=>_wakeButton;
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
                string sighting = entry.Monster.Kind == MonsterKind.Divine && !entry.Owned
                    ? (entry.Discovered ? "Seen" : "Unseen") : null;
                _panel.Show(entry.Monster,entry.Owned?entry.CompanionLevel:1,entry.CanInspect,false,sighting,entry.CompanionStage,
                    silhouette: !entry.Discovered);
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
                    _art.enabled=_art.sprite!=null;_art.color=entry.Discovered?Color.white:Color.black;
                }
                AevarethUiSkin.ApplyCodexState(_button, Elements.AssetKey(entry.Monster.Element), entry.Owned, entry.CanInspect);
            }
            MonsterSilhouetteLayout.SetDivineSilhouette(Art, entry.Monster.Kind == MonsterKind.Divine && !entry.Discovered);
            _clicked=()=>selected(entry);_button.onClick.AddListener(_clicked);
        }
        /// <summary>Gilded cards mark owned monsters; the owned library shows only ownership-neutral cards, so it passes false.</summary>
        public void SetSelected(bool selected,bool markOwned=true){if(_panel!=null)_panel.SetSelected(_panel.IsGilded ? _owned&&markOwned : selected);}
        /// <summary>Recovery is its own state, separate from party membership: a Wake action plus a sleep or heal badge.</summary>
        public void SetPartyRecovery(bool visible, bool sleeping, bool recoveringFromFaint, Sprite badge)
        {
            _offersWake=visible&&sleeping&&!recoveringFromFaint;
            if(_wakeButton!=null)_wakeButton.gameObject.SetActive(_offersWake);
            if(_recovery!=null)
            {
                _recovery.sprite=badge;
                _recovery.gameObject.SetActive(visible&&sleeping&&badge!=null);
            }
        }
        public void SetPartyActions(MonsterCodexEntry entry, bool visible,
            Action<MonsterCodexEntry,Button> wake, Action<MonsterCodexEntry,Button> equip)
        {
            ClearPartyActions();
            if(_actions!=null)_actions.gameObject.SetActive(visible);
            if(!visible)return;
            if(_wakeButton!=null&&wake!=null){_wakeClicked=()=>wake(entry,_wakeButton);_wakeButton.onClick.AddListener(_wakeClicked);}
            if(_partyButton!=null&&equip!=null){_partyClicked=()=>equip(entry,_partyButton);_partyButton.onClick.AddListener(_partyClicked);}
        }
        private void ClearPartyActions()
        {
            if(_wakeClicked!=null&&_wakeButton!=null)_wakeButton.onClick.RemoveListener(_wakeClicked);
            if(_partyClicked!=null&&_partyButton!=null)_partyButton.onClick.RemoveListener(_partyClicked);
            _wakeClicked=null;_partyClicked=null;
        }
        public void FitPortrait(){if(_panel!=null)_panel.FitPortrait();}
        public void Unbind(int poolSlot)
        {
            ClearPartyActions();if(_actions!=null)_actions.gameObject.SetActive(false);
            if(_clicked!=null&&_button!=null)_button.onClick.RemoveListener(_clicked);
            _clicked=null;gameObject.name="CodexPoolSlot_"+poolSlot;
            MonsterSilhouetteLayout.SetDivineSilhouette(Art, false);
            if(_recovery!=null)_recovery.gameObject.SetActive(false);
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
