using System;
using System.Collections.Generic;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Presents owned species while WorldSession owns selection and persistence.</summary>
    public sealed class CompanionCollectionView : MonoBehaviour, ICancelHandler
    {
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _rowTemplate;
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RectTransform _content;
        [SerializeField] private Text _summary;
        [SerializeField] private Text _status;
        [SerializeField] private Text _emptyLabel;

        private sealed class Row
        {
            public MonsterDefinition Monster;
            public Button Button;
            public Image Border;
            public Text Indicator;
            public UnityAction Listener;
        }

        private static readonly Color Gold = new Color(0.91f, 0.79f, 0.53f);
        private static readonly Color MutedGold = new Color(0.53f, 0.52f, 0.43f);
        private static readonly Color Ivory = new Color(0.97f, 0.95f, 0.89f);
        private readonly List<Row> _rows = new List<Row>();
        private WorldSession _session;
        private string _starterId;
        private MonsterDefinition[] _catalog;
        private Action _selectionChanged;
        private Action _closed;
        private Button _listeningCloseButton;
        private GameObject _lastFocus;

        public bool IsOpen { get; private set; }

        public void Open(WorldSession session, string starterId, MonsterDefinition[] catalog,
            Action selectionChanged, Action closed)
        {
            _session = session;
            _starterId = starterId;
            _catalog = catalog ?? Array.Empty<MonsterDefinition>();
            _selectionChanged = selectionChanged;
            _closed = closed;
            IsOpen = true;
            gameObject.SetActive(true);
            BindCloseButton();
            BuildRows();
            RefreshActive();
            SetStatus(_rows.Count > 0 ? "Choose who travels at your side." : string.Empty, false);
            Canvas.ForceUpdateCanvases();
            FocusActive();
        }

        public bool TrySelectCompanion(string monsterId)
        {
            if (!IsOpen || _session == null) return false;
            if (!_session.TrySetActiveMonster(monsterId, _starterId, _catalog))
            {
                SetStatus("Your companion could not be changed. " + _session.LastError, true);
                return false;
            }
            RefreshActive();
            _selectionChanged?.Invoke();
            MonsterDefinition active = _session.GetActiveMonster(_starterId, _catalog);
            SetStatus(active != null ? DisplayName(active) + " is ready to travel with you." : string.Empty, false);
            return true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            Action closed = _closed;
            _closed = null;
            _selectionChanged = null;
            gameObject.SetActive(false);
            closed?.Invoke();
        }

        public void OnCancel(BaseEventData eventData)
        {
            Close();
            eventData.Use();
        }

        private void OnDisable()
        {
            UnbindCloseButton();
            ClearRows();
            _lastFocus = null;
            // Also release Home if the overlay is disabled by its parent or another component.
            if (!IsOpen) return;
            IsOpen = false;
            Action closed = _closed;
            _closed = null;
            _selectionChanged = null;
            closed?.Invoke();
        }

        private void LateUpdate()
        {
            if (!IsOpen || EventSystem.current == null) return;
            // The UI module sends Cancel to the focused Button rather than bubbling it to this view.
            var input = EventSystem.current.currentInputModule as InputSystemUIInputModule;
            if (input != null && input.cancel != null && input.cancel.action != null &&
                input.cancel.action.WasPerformedThisFrame())
            {
                Close();
                return;
            }
            GameObject focused = EventSystem.current.currentSelectedGameObject;
            if (focused == null || !focused.transform.IsChildOf(transform))
            {
                FocusActive();
                return;
            }
            if (_lastFocus == focused) return;
            _lastFocus = focused;
            foreach (Row row in _rows)
                if (row.Button != null && row.Button.gameObject == focused)
                {
                    RevealRow((RectTransform)row.Button.transform);
                    break;
                }
        }

        private void BuildRows()
        {
            ClearRows();
            IReadOnlyList<MonsterDefinition> owned = _session != null
                ? _session.GetOwnedMonsters(_starterId, _catalog) : Array.Empty<MonsterDefinition>();
            if (_content != null && _rowTemplate != null)
            {
                foreach (MonsterDefinition monster in owned)
                {
                    if (monster == null) continue;
                    Button button = Instantiate(_rowTemplate, _content, false);
                    button.name = "Companion_" + monster.Id;
                    var row = new Row
                    {
                        Monster = monster,
                        Button = button,
                        Border = button.GetComponent<Image>(),
                        Indicator = button.transform.Find("ActiveIndicator").GetComponent<Text>()
                    };
                    Image portrait = button.transform.Find("Portrait").GetComponent<Image>();
                    portrait.sprite = monster.Front;
                    portrait.enabled = monster.Front != null;
                    int experience = _session.Progress.GetMonsterExperience(monster.Id);
                    int level = _session.Progress.GetMonsterLevel(monster.Id);
                    button.transform.Find("Name").GetComponent<Text>().text = DisplayName(monster) + "  Lv. " + level;
                    Text element = button.transform.Find("Element").GetComponent<Text>();
                    element.text = monster.Element.ToString().ToUpperInvariant();
                    element.color = ElementColor(monster.Element);
                    button.transform.Find("Stats").GetComponent<Text>().text =
                        "HP " + MonsterGrowth.ScaleMaxHp(monster.MaxHp, level) + "    ATK " +
                        MonsterGrowth.ScaleAttack(monster.Attack, level) + "\n" +
                        (level >= MonsterGrowth.MaxLevel ? "MAX LEVEL" :
                            $"XP {MonsterGrowth.ExperienceIntoLevel(experience)} / {MonsterGrowth.ExperienceToNextLevel(experience)}");
                    string id = monster.Id;
                    row.Listener = () => TrySelectCompanion(id);
                    button.onClick.AddListener(row.Listener);
                    _rows.Add(row);
                    button.gameObject.SetActive(true);
                }
                LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            }
            if (_summary != null)
                _summary.text = _rows.Count + (_rows.Count == 1 ? " COMPANION" : " COMPANIONS") + "  /  YOUR COLLECTION";
            if (_emptyLabel != null)
            {
                _emptyLabel.text = "No companions are available yet.\nChoose your first companion to begin your journey.";
                _emptyLabel.gameObject.SetActive(_rows.Count == 0);
            }
            if (_scroll != null) _scroll.verticalNormalizedPosition = 1f;
            ConfigureNavigation();
        }

        private void RefreshActive()
        {
            MonsterDefinition active = _session?.GetActiveMonster(_starterId, _catalog);
            foreach (Row row in _rows)
            {
                bool selected = active != null && active.Id == row.Monster.Id;
                if (row.Border != null) row.Border.color = selected ? Gold : MutedGold;
                if (row.Indicator != null)
                {
                    row.Indicator.text = selected ? "ACTIVE COMPANION" : "SELECT COMPANION";
                    row.Indicator.color = selected ? Gold : Ivory;
                }
            }
        }

        private void ConfigureNavigation()
        {
            var buttons = new List<Button>();
            if (_closeButton != null) buttons.Add(_closeButton);
            foreach (Row row in _rows) buttons.Add(row.Button);
            for (int i = 0; i < buttons.Count; i++)
            {
                Button previous = buttons[(i + buttons.Count - 1) % buttons.Count];
                Button next = buttons[(i + 1) % buttons.Count];
                buttons[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = previous,
                    selectOnDown = next,
                    selectOnLeft = previous,
                    selectOnRight = next
                };
            }
        }

        private void FocusActive()
        {
            if (EventSystem.current == null) return;
            Button focus = _closeButton;
            MonsterDefinition active = _session?.GetActiveMonster(_starterId, _catalog);
            foreach (Row row in _rows)
                if (active != null && active.Id == row.Monster.Id) focus = row.Button;
            if (focus == null && _rows.Count > 0) focus = _rows[0].Button;
            if (focus != null)
            {
                EventSystem.current.SetSelectedGameObject(focus.gameObject);
                _lastFocus = focus.gameObject;
                if (focus != _closeButton) RevealRow((RectTransform)focus.transform);
            }
        }

        private void RevealRow(RectTransform row)
        {
            if (_scroll == null || _content == null || _scroll.viewport == null) return;
            Canvas.ForceUpdateCanvases();
            float viewportHeight = _scroll.viewport.rect.height;
            float contentHeight = _content.rect.height;
            if (contentHeight <= viewportHeight) return;
            float top = -row.anchoredPosition.y - row.rect.height * (1f - row.pivot.y);
            float bottom = top + row.rect.height;
            float offset = _content.anchoredPosition.y;
            if (top < offset) offset = top;
            else if (bottom > offset + viewportHeight) offset = bottom - viewportHeight;
            _scroll.StopMovement();
            _content.anchoredPosition = new Vector2(_content.anchoredPosition.x,
                Mathf.Clamp(offset, 0f, contentHeight - viewportHeight));
        }

        private void SetStatus(string message, bool error)
        {
            if (_status == null) return;
            _status.text = message;
            _status.color = error ? new Color(1f, 0.73f, 0.63f) : Ivory;
        }

        private void ClearRows()
        {
            foreach (Row row in _rows)
            {
                if (row.Button == null) continue;
                row.Button.onClick.RemoveListener(row.Listener);
                row.Button.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(row.Button.gameObject);
                else DestroyImmediate(row.Button.gameObject);
            }
            _rows.Clear();
        }

        private void BindCloseButton()
        {
            UnbindCloseButton();
            _listeningCloseButton = _closeButton;
            if (_listeningCloseButton != null) _listeningCloseButton.onClick.AddListener(Close);
        }

        private void UnbindCloseButton()
        {
            if (_listeningCloseButton != null) _listeningCloseButton.onClick.RemoveListener(Close);
            _listeningCloseButton = null;
        }

        private static string DisplayName(MonsterDefinition monster) =>
            string.IsNullOrWhiteSpace(monster.DisplayName) ? monster.Id : monster.DisplayName;

        private static Color ElementColor(MapElement element)
        {
            switch (element)
            {
                case MapElement.Water: return new Color(0.50f, 0.83f, 0.98f);
                case MapElement.Fire: return new Color(1f, 0.64f, 0.43f);
                default: return new Color(0.64f, 0.86f, 0.57f);
            }
        }
    }
}
