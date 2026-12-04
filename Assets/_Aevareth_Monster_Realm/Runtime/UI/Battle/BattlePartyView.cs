using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Displays the authored four-slot party sheet for switching or choosing an item target.</summary>
    public sealed class BattlePartyView : MonoBehaviour, ICancelHandler
    {
        [Serializable] private sealed class Slot
        {
            public Button Button;
            public CanvasGroup Availability;
            public Image Portrait, Element, HpFill;
            public Text Name, Health, Status;
            [NonSerialized] public MonsterArtworkSlot PortraitSlot;
        }
        [SerializeField] private GameObject _sheet;
        [SerializeField] private Button _close;
        [SerializeField] private Text _title;
        [SerializeField] private Slot[] _slots = Array.Empty<Slot>();
        [SerializeField] private Sprite[] _elementIcons = Array.Empty<Sprite>();
        private BattleState _battle;
        private Action<int> _selected;
        private Predicate<int> _eligible;
        private Action _cancelled;
        private bool _required;
        private int _openedFrame;
        private UnityAction[] _listeners;
        public bool IsOpen => _sheet != null && _sheet.activeSelf;

        private void OnEnable()
        {
            if (_close != null) _close.onClick.AddListener(Close);
            _listeners = new UnityAction[_slots.Length];
            for (int i = 0; i < _slots.Length; i++)
            {
                int index = i;
                _listeners[i] = () => Choose(index);
                if (_slots[i]?.Button != null) _slots[i].Button.onClick.AddListener(_listeners[i]);
            }
        }
        private void OnDisable()
        {
            if (_close != null) _close.onClick.RemoveListener(Close);
            if (_listeners != null) for (int i = 0; i < Math.Min(_slots.Length, _listeners.Length); i++)
                if (_slots[i]?.Button != null) _slots[i].Button.onClick.RemoveListener(_listeners[i]);
            _listeners = null;
            _selected = null; _eligible = null; _cancelled = null; _battle = null;
            if (_sheet != null) _sheet.SetActive(false);
        }
        public void Open(BattleState battle, string title, bool required, Predicate<int> eligible, Action<int> selected, Action cancelled = null)
        {
            if (battle == null || _sheet == null || selected == null) return;
            _battle = battle; _selected = selected; _eligible = eligible; _required = required; _cancelled = cancelled;
            _openedFrame = Time.frameCount;
            if (_title != null) _title.text = title ?? string.Empty;
            if (_close != null) _close.gameObject.SetActive(!required);
            _sheet.SetActive(true); _sheet.transform.SetAsLastSibling();
            Refresh();
        }
        public void Refresh()
        {
            if (_battle == null) return;
            Button first = null;
            for (int i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i]; if (slot?.Button == null) continue;
                bool visible = i < _battle.PlayerPartyCount;
                slot.Button.gameObject.SetActive(visible);
                if (!visible) continue;
                var member = _battle.GetPartyMember(i);
                bool available = _eligible == null || _eligible(i);
                slot.Button.interactable = available;
                if (slot.Availability != null) slot.Availability.alpha = available ? 1f : .62f;
                if (slot.Portrait != null)
                {
                    slot.Portrait.sprite = member.Definition != null ? member.Definition.GetFrontForStage(member.Stage) : null;
                    slot.Portrait.enabled = slot.Portrait.sprite != null;
                }
                int element = member.Definition != null ? (int)member.Definition.Element : -1;
                if (slot.Element != null)
                {
                    slot.Element.sprite = element >= 0 && element < _elementIcons.Length ? _elementIcons[element] : null;
                    // The older elemental PNG includes a circular badge. The authored
                    // MapElementGraphic draws only the inner elemental symbol, so no
                    // duplicate disc/ring is rendered behind the type icon.
                    var glyph = slot.Element.GetComponentInChildren<MapElementGraphic>(true);
                    if (glyph != null)
                    {
                        slot.Element.enabled = false;
                        glyph.Symbol = MapNodeSymbol.Element;
                        glyph.Element = member.Definition != null ? member.Definition.Element : MapElement.Grass;
                        glyph.color = MapElementGraphic.ElementColor(glyph.Element);
                        glyph.raycastTarget = false;
                        glyph.enabled = element >= 0;
                    }
                    else slot.Element.enabled = slot.Element.sprite != null;
                }
                if (slot.Name != null) slot.Name.text = (member.Definition?.GetFormName(member.Stage) ?? string.Empty) + "  Lv. " + member.Level;
                if (slot.Health != null) slot.Health.text = member.Hp + " / " + member.MaxHp;
                if (slot.HpFill != null) slot.HpFill.fillAmount = member.MaxHp > 0 ? Mathf.Clamp01((float)member.Hp / member.MaxHp) : 0f;
                if (slot.Status != null)
                    slot.Status.text = member.IsDefeated ? "Fainted" : member.IsActive
                        ? (string.IsNullOrEmpty(member.Status) ? "Active" : "Active · " + member.Status) : member.Status;
                if (first == null && available) first = slot.Button;
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)_sheet.transform);
            foreach (var slot in _slots)
                if (slot?.Button != null && slot.Button.gameObject.activeSelf) FitPortrait(slot);
            CommerceUi.Navigate(_sheet.transform);
            CommerceUi.Focus(first != null ? first : _close);
        }
        private void Choose(int index)
        {
            if (!IsOpen || _battle == null || (_eligible != null && !_eligible(index))) return;
            var callback = _selected;
            Hide();
            callback?.Invoke(index);
        }
        private static void FitPortrait(Slot slot)
        {
            if (slot?.Portrait == null || slot.Portrait.sprite == null) return;
            MonsterSilhouetteLayout.FitInRect(slot.Portrait, slot.Portrait.sprite, new Rect(0, 0, 1, 1),
                slot.PortraitSlot.Resolve(slot.Portrait.rectTransform), MonsterSizeContext.Card, maximumStage: 1);
        }
        private void OnRectTransformDimensionsChange()
        {
            if (!IsOpen) return;
            foreach (var slot in _slots) FitPortrait(slot);
        }
        public void Close()
        {
            if (_required) return;
            var callback = _cancelled;
            Hide();
            callback?.Invoke();
        }
        public void Hide()
        {
            if (_sheet != null) _sheet.SetActive(false);
            _selected = null; _eligible = null; _cancelled = null; _battle = null; _required = false;
        }
        private void LateUpdate()
        {
            if (!IsOpen || _openedFrame == Time.frameCount || EventSystem.current == null) return;
            var input = EventSystem.current.currentInputModule as InputSystemUIInputModule;
            if (input?.cancel?.action != null && input.cancel.action.WasPerformedThisFrame()) Close();
        }
        public void OnCancel(BaseEventData eventData) { if (_openedFrame != Time.frameCount) Close(); eventData.Use(); }
    }
}
