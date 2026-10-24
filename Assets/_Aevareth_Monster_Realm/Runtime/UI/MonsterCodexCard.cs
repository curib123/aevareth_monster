using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed class MonsterCodexCard : MonoBehaviour
    {
        [SerializeField] private MonsterCardPanel _panel;
        public MonsterCardPanel Panel => _panel;
        [SerializeField] private Button _button;
        [SerializeField] private Image _art;
        [SerializeField] private Text _number, _name, _state;
        private UnityAction _clicked;
        public Button Button=>_button;
        public Image Art=>_art;
        public void Bind(MonsterCodexEntry entry,Action<MonsterCodexEntry> selected)
        {
            if(_clicked!=null)_button.onClick.RemoveListener(_clicked);
            gameObject.name="CodexEntry_"+entry.Id;
            if (_panel != null)
            {
                _panel.ShowCodex(entry);
                _clicked=()=>selected(entry);_button.onClick.AddListener(_clicked);
                return;
            }
            _number.text=entry.Number.ToString("000")+"  /  "+Elements.DisplayName(entry.Monster.Element).ToUpperInvariant();
            _name.text=entry.DisplayName;
            _state.text=entry.Owned?"BONDED COMPANION":entry.Discovered?"DISCOVERED":"UNDISCOVERED";
            AevarethUiSkin.ApplyCodexState(_button, entry.Monster.Element.ToString(), entry.Owned, entry.Discovered);
            _clicked=()=>selected(entry);_button.onClick.AddListener(_clicked);
        }
        private void OnDestroy(){if(_clicked!=null&&_button!=null)_button.onClick.RemoveListener(_clicked);}
    }
}
