using System;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Offers the current companion's moves without owning or advancing a battle turn.</summary>
    public sealed class BattleSkillPanel : MonoBehaviour, ICancelHandler
    {
        [SerializeField] private Button[] _moveButtons = new Button[4];
        [SerializeField] private Text[] _moveLabels = new Text[4];
        [SerializeField] private Text _title;
        [SerializeField] private Text _energy;
        [SerializeField] private Text _hint;
        [SerializeField] private Button _closeButton;

        private readonly Button[] _boundButtons = new Button[4];
        private readonly UnityAction[] _moveListeners = new UnityAction[4];
        private Button _boundClose;
        private BattleState _battle;
        private Action<int> _chosen;
        private Action _closed;
        private GameObject _opener;
        private bool _selecting;

        public bool IsOpen { get; private set; }

        public void Configure(BattleState battle, Action<int> chosen, Action closed)
        {
            _battle = battle;
            _chosen = chosen;
            _closed = closed;
            if (isActiveAndEnabled) BindButtons();
            Refresh();
        }

        public void Open(GameObject opener)
        {
            if (IsOpen || !enabled || _battle == null || _battle.IsOver) return;
            _opener = opener;
            _selecting = false;
            IsOpen = true;
            gameObject.SetActive(true);
            if (!isActiveAndEnabled)
            {
                IsOpen = false;
                return;
            }
            BindButtons();
            Refresh();
            if (Application.isPlaying) FocusFirst();
        }

        public void Close(bool restoreFocus = true)
        {
            if (!IsOpen) return;
            IsOpen = false;
            _selecting = false;
            GameObject opener = _opener;
            _opener = null;
            gameObject.SetActive(false);
            _closed?.Invoke();
            if (!restoreFocus || EventSystem.current == null || opener == null || !opener.activeInHierarchy) return;
            Selectable selectable = opener.GetComponent<Selectable>();
            if (selectable == null || selectable.IsInteractable())
                EventSystem.current.SetSelectedGameObject(opener);
        }

        public bool TryChoose(int index)
        {
            if (!Application.isPlaying || !IsOpen || !isActiveAndEnabled || _selecting || _battle == null ||
                !_battle.CanUseSkill(index) || _chosen == null) return false;
            _selecting = true;
            _chosen(index);
            // A rejected request may leave the panel open; it must remain usable.
            if (IsOpen)
            {
                _selecting = false;
                Refresh();
            }
            return true;
        }

        public void Refresh()
        {
            if (_battle == null) return;
            SetText(_title, _battle.PlayerElement.ToString().ToUpperInvariant() + " SKILLS");
            SetText(_energy, "ENERGY  " + _battle.PlayerEnergy + " / " + _battle.PlayerMaxEnergy + " EP");
            bool affordable = false;
            for (int i = 0; i < 4; i++)
            {
                bool exists = i < _battle.Skills.Count;
                bool available = exists && _battle.CanUseSkill(i);
                affordable |= available;
                if (_moveButtons != null && i < _moveButtons.Length && _moveButtons[i] != null)
                    _moveButtons[i].interactable = available && !_selecting;
                if (_moveLabels == null || i >= _moveLabels.Length || _moveLabels[i] == null) continue;
                if (!exists)
                {
                    _moveLabels[i].text = "Unavailable";
                    continue;
                }
                BattleSkill skill = _battle.Skills[i];
                _moveLabels[i].text = skill.DisplayName + "\n" + skill.EnergyCost + " EP  |  " +
                    skill.PowerPercent + "% power\n" + _battle.PreviewSkillDamage(i) + " damage" +
                    (!available ? "  |  Low energy" : "");
            }
            string matchup = _battle.SkillEffectiveness > 1f ? "Element advantage: +25% damage."
                : _battle.SkillEffectiveness < 1f ? "Element resistance: -25% damage." : "Neutral element matchup.";
            SetText(_hint, affordable ? matchup + " Choose one move. Cancel returns without using a turn."
                : "Not enough energy. Cancel and Fight to restore 15 EP. " + matchup);
            ConfigureNavigation();
        }

        public void OnCancel(BaseEventData eventData)
        {
            Close();
            eventData.Use();
        }

        private void OnEnable()
        {
            BindButtons();
            Refresh();
        }

        private void OnDisable()
        {
            UnbindButtons();
            _selecting = false;
            _opener = null;
            if (!IsOpen) return;
            IsOpen = false;
            if (gameObject.activeSelf) gameObject.SetActive(false);
            _closed?.Invoke();
        }

        private void LateUpdate()
        {
            if (!IsOpen || EventSystem.current == null) return;
            // uGUI sends Cancel to the selected Button, so also observe the active module's action.
            var input = EventSystem.current.currentInputModule as InputSystemUIInputModule;
            if (input != null && input.cancel != null && input.cancel.action != null &&
                input.cancel.action.WasPerformedThisFrame())
            {
                Close();
                return;
            }
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            if (selected == null || !selected.transform.IsChildOf(transform)) FocusFirst();
        }

        private void FocusFirst()
        {
            if (EventSystem.current == null) return;
            if (_moveButtons != null)
                for (int i = 0; i < Mathf.Min(4, _moveButtons.Length); i++)
                    if (_moveButtons[i] != null && _moveButtons[i].IsActive() && _moveButtons[i].IsInteractable())
                    {
                        EventSystem.current.SetSelectedGameObject(_moveButtons[i].gameObject);
                        return;
                    }
            if (_closeButton != null) EventSystem.current.SetSelectedGameObject(_closeButton.gameObject);
        }

        private void ConfigureNavigation()
        {
            // Find neighbors without allocating a list each time the state is refreshed.
            for (int i = 0; i < 5; i++)
            {
                Button current = NavigationButton(i);
                if (current == null) continue;
                Button previous = current;
                Button next = current;
                for (int step = 1; step < 5; step++)
                {
                    Button candidate = NavigationButton((i + step) % 5);
                    if (candidate != null && candidate.interactable) { next = candidate; break; }
                }
                for (int step = 1; step < 5; step++)
                {
                    Button candidate = NavigationButton((i + 5 - step) % 5);
                    if (candidate != null && candidate.interactable) { previous = candidate; break; }
                }
                current.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = previous, selectOnLeft = previous,
                    selectOnDown = next, selectOnRight = next
                };
            }
        }

        private Button NavigationButton(int index) => index == 4 ? _closeButton
            : _moveButtons != null && index < _moveButtons.Length ? _moveButtons[index] : null;

        private void BindButtons()
        {
            UnbindButtons();
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                if (_moveListeners[i] == null) _moveListeners[i] = () => TryChoose(index);
                _boundButtons[i] = NavigationButton(i);
                if (_boundButtons[i] != null) _boundButtons[i].onClick.AddListener(_moveListeners[i]);
            }
            _boundClose = _closeButton;
            if (_boundClose != null) _boundClose.onClick.AddListener(Cancel);
        }

        private void UnbindButtons()
        {
            for (int i = 0; i < 4; i++)
            {
                if (_boundButtons[i] != null) _boundButtons[i].onClick.RemoveListener(_moveListeners[i]);
                _boundButtons[i] = null;
            }
            if (_boundClose != null) _boundClose.onClick.RemoveListener(Cancel);
            _boundClose = null;
        }

        private void Cancel() => Close();
        private static void SetText(Text text, string value) { if (text != null) text.text = value; }
    }
}
