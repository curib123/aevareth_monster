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
        [SerializeField] private BattleSkillCardView[] _moveCards = new BattleSkillCardView[4];
        [SerializeField] private BattleSkillPresentationCatalog _catalog;
        [SerializeField] private Text _title;
        [SerializeField] private Text _energy;
        [SerializeField] private Text _hint;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _captureButton;
        [SerializeField] private Button _itemButton;
        [SerializeField] private Button _switchButton;
        [SerializeField] private Button _soundButton;
        [SerializeField] private Button _motionButton;
        [SerializeField] private bool _inline;
        private bool _interaction=true;
        private bool _capturePending;
        public bool Inline => _inline;
        /// <summary>The authored card button for an equipped slot (read-only access for lessons).</summary>
        public Button MoveButton(int index) => _moveButtons != null && index >= 0 && index < _moveButtons.Length ? _moveButtons[index] : null;
        public void SetCapturePending(bool pending) { if (_capturePending == pending) return; _capturePending = pending; if (!pending) Refresh(); }
        public void SetInteraction(bool available) { _interaction=available; Refresh(); }
        public void FocusMoves() => FocusFirst();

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
            if(_inline) { IsOpen=true; gameObject.SetActive(true); }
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
            if(_inline) { _selecting=false; return; }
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
            if (!Application.isPlaying || !IsOpen || !isActiveAndEnabled || !_interaction || _selecting || _battle == null ||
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
            if (_capturePending)
            {
                // Preserve the pre-attempt cards until the capture result is revealed.
                if (_moveButtons != null) foreach (var button in _moveButtons)
                    if (button != null) button.interactable = false;
                return;
            }
            SetText(_title, "EQUIPPED SKILLS");
            SetText(_energy, "MOVE USES / FREE REST REFILL");
            bool affordable = false;
            for (int i = 0; i < 4; i++)
            {
                bool exists = i < _battle.Skills.Count;
                bool available = exists && _battle.CanUseSkill(i);
                affordable |= available;
                if (_moveButtons != null && i < _moveButtons.Length && _moveButtons[i] != null)
                    _moveButtons[i].interactable = available && _interaction && !_selecting;
                if (_moveCards != null && i < _moveCards.Length && _moveCards[i] != null)
                {
                    _moveCards[i].Refresh(_battle, i, _catalog, _selecting || !_interaction);
                    continue;
                }
                if (_moveLabels == null || i >= _moveLabels.Length || _moveLabels[i] == null) continue;
                if (!exists)
                {
                    _moveLabels[i].text = "Unavailable";
                    continue;
                }
                BattleSkill skill = _battle.Skills[i];
                _moveLabels[i].text = skill.DisplayName + "\n" + Elements.DisplayName(skill.Element) + " · " +
                    _battle.GetSkillUses(i) + "/" + skill.MaxUses + " uses · " + skill.Kind + "\n" +
                    BattleSkillCardView.EffectHint(skill, _battle.PreviewSkillDamage(i), _battle.PlayerMaxHp) + "\n" +
                    BattleSkillCardView.AvailabilityHint(_battle, i, _selecting);
            }
            SetText(_hint, affordable ? "Uses carry between battles. Rest at Home or camp to refill."
                : "No ready moves. Choose a Prism, another item, or retreat to Rest.");
            ConfigureNavigation();
        }

        public void OnCancel(BaseEventData eventData)
        {
            if(_inline && _closeButton!=null && EventSystem.current!=null) EventSystem.current.SetSelectedGameObject(_closeButton.gameObject);
            else Close();
            eventData.Use();
        }

        private void OnEnable()
        {
            if(_inline) IsOpen=true;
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
            if (!_inline && gameObject.activeSelf) gameObject.SetActive(false);
            _closed?.Invoke();
        }

        private void LateUpdate()
        {
            if (!IsOpen || !_interaction || _battle==null || _battle.IsOver || EventSystem.current == null) return;
            // uGUI sends Cancel to the selected Button, so also observe the active module's action.
            var input = EventSystem.current.currentInputModule as InputSystemUIInputModule;
            if (input != null && input.cancel != null && input.cancel.action != null &&
                input.cancel.action.WasPerformedThisFrame())
            {
                if(_inline && _closeButton!=null) EventSystem.current.SetSelectedGameObject(_closeButton.gameObject);
                else Close();
                return;
            }
            GameObject selected = EventSystem.current.currentSelectedGameObject;
            bool belongs = selected != null && (selected.transform.IsChildOf(transform) ||
                _inline && (selected == ButtonObject(_captureButton) || selected == ButtonObject(_closeButton) ||
                    selected == ButtonObject(_itemButton) || selected == ButtonObject(_switchButton) || selected == ButtonObject(_soundButton) || selected == ButtonObject(_motionButton)));
            if (!belongs || selected.TryGetComponent<Selectable>(out var selectable) && !selectable.IsInteractable()) FocusFirst();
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

        private Button NextAvailable(int slot, int direction)
        {
            for (int step = 1; step <= 4; step++)
            {
                Button candidate = NavigationButton((slot + direction * step + 8) % 4);
                if (candidate != null && candidate.IsActive() && candidate.IsInteractable()) return candidate;
            }
            return Usable(_itemButton, Usable(_closeButton, _captureButton));
        }

        private void ConfigureNavigation()
        {
            if (_inline)
            {
                Button items = Usable(_itemButton, null), swap = Usable(_switchButton, null), retreat = Usable(_closeButton, null);
                Button topLeft = Usable(NavigationButton(0), null), topRight = Usable(NavigationButton(1), null);
                Button bottomLeft = Usable(NavigationButton(2), null), bottomRight = Usable(NavigationButton(3), null);
                for (int i = 0; i < 4; i++)
                {
                    Button current = NavigationButton(i);
                    if (current == null) continue;
                    bool left = i % 2 == 0, top = i < 2;
                    Button horizontal = Usable(NavigationButton(i ^ 1), current);
                    Button lower = left ? bottomLeft : bottomRight;
                    Button utility = left ? items ?? swap ?? retreat : retreat ?? swap ?? items;
                    current.navigation = new Navigation
                    {
                        mode = Navigation.Mode.Explicit,
                        selectOnLeft = horizontal,
                        selectOnRight = horizontal,
                        selectOnUp = top ? null : left ? topLeft ?? topRight : topRight ?? topLeft,
                        selectOnDown = top ? lower ?? utility : utility
                    };
                }
                var actions = new System.Collections.Generic.List<Button>();
                foreach (var action in new[] { items, swap, retreat })
                    if (action != null) actions.Add(action);
                for (int i = 0; i < actions.Count; i++)
                {
                    actions[i].navigation = new Navigation
                    {
                        mode = Navigation.Mode.Explicit,
                        selectOnLeft = actions[(i + actions.Count - 1) % actions.Count],
                        selectOnRight = actions[(i + 1) % actions.Count],
                        selectOnUp = actions[i] == retreat ? bottomRight ?? bottomLeft ?? topRight ?? topLeft
                            : bottomLeft ?? bottomRight ?? topLeft ?? topRight
                    };
                }
                return;
            }
            for (int i = 0; i < 5; i++)
            {
                Button current = NavigationButton(i);
                if (current == null) continue;
                Button horizontal = i < 4 ? AvailableButton(i ^ 1, current) : current;
                Button up = i == 4 ? FirstAvailable(2, 3, 0, 1) : i < 2 ? _closeButton : AvailableButton(i - 2, _closeButton);
                Button down = i == 4 ? FirstAvailable(0, 1, 2, 3) : i < 2 ? AvailableButton(i + 2, _closeButton) : _closeButton;
                current.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = up != null ? up : current,
                    selectOnDown = down != null ? down : current,
                    selectOnLeft = horizontal,
                    selectOnRight = horizontal
                };
            }
        }

        private static GameObject ButtonObject(Button button) => button != null ? button.gameObject : null;
        private static Button Usable(Button button, Button fallback) =>
            button != null && button.IsActive() && button.IsInteractable() ? button : fallback;

        private Button AvailableButton(int index, Button fallback)
        {
            Button candidate = NavigationButton(index);
            return candidate != null && candidate.interactable ? candidate : fallback;
        }

        private Button FirstAvailable(int first, int second, int third, int fourth) =>
            AvailableButton(first, AvailableButton(second, AvailableButton(third, AvailableButton(fourth, _closeButton))));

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
            if (!_inline && _boundClose != null) _boundClose.onClick.AddListener(Cancel);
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
