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
        [SerializeField] private CompanionTrainingView _trainingView;

        private sealed class Row
        {
            public MonsterDefinition Monster;
            public Button Button;
            public Image Border;
            public Text Indicator;
            public UnityAction Listener;
            public Button TrainingButton;
            public UnityAction TrainingListener;
            public MonsterArtworkSlot PortraitSlot;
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
        private Func<string, Action, bool> _openDetails;
        private GameObject _detailsFocus;
        private Vector2 _detailsOffset;
        private bool _detailsOpen, _scrollWasEnabled;
        private int _detailsClosedFrame = -1, _detailsGeneration;
        private float _nextRecoveryRefresh;

        public bool IsOpen { get; private set; }
        public CompanionTrainingView TrainingView => _trainingView;

        public void Open(WorldSession session, string starterId, MonsterDefinition[] catalog,
            Action selectionChanged, Action closed, Func<string, Action, bool> openDetails = null)
        {
            if (_detailsOpen)
            {
                if (_scroll != null) _scroll.enabled = _scrollWasEnabled;
                SetCollectionInteractable(true);
            }
            _detailsOpen = false;
            _detailsGeneration++;
            _detailsClosedFrame = -1;
            _session = session;
            _starterId = starterId;
            _catalog = catalog ?? Array.Empty<MonsterDefinition>();
            _selectionChanged = selectionChanged;
            _closed = closed;
            _openDetails = openDetails;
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
            if (!IsOpen || _session == null || _detailsOpen) return false;
            string previousId = _session.GetActiveMonster(_starterId, _catalog)?.Id;
            if (!_session.TrySetActiveMonster(monsterId, _starterId, _catalog))
            {
                SetStatus("Your companion could not be changed. " + _session.LastError, true);
                return false;
            }
            RefreshActive();
            _selectionChanged?.Invoke();
            MonsterDefinition active = _session.GetActiveMonster(_starterId, _catalog);
            if (active != null && active.Id != previousId)
                AevarethUiRuntime.PlayCue("sfx_monster_card_select");
            SetStatus(active == null ? string.Empty : DisplayName(active) + " is your active companion.", false);
            return true;
        }

        public bool TryOpenTraining(string monsterId)
            => TryOpenDetails(monsterId);

        public bool TryOpenDetails(string monsterId)
        {
            if (!IsOpen || _session == null || _openDetails == null || _detailsOpen) return false;
            foreach (Row row in _rows)
            {
                if (row.Monster.Id != monsterId) continue;
                var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                _detailsFocus = selected != null && selected.transform.IsChildOf(row.Button.transform)
                    ? selected : row.TrainingButton != null ? row.TrainingButton.gameObject : row.Button.gameObject;
                _detailsOffset = _content != null ? _content.anchoredPosition : Vector2.zero;
                _scrollWasEnabled = _scroll != null && _scroll.enabled;
                _detailsOpen = true;
                int generation = ++_detailsGeneration;
                if (_scroll != null) { _scroll.StopMovement(); _scroll.enabled = false; }
                SetCollectionInteractable(false);
                try
                {
                    if (_openDetails(monsterId, () => OnDetailsClosed(generation))) return true;
                }
                catch { OnDetailsClosed(generation); throw; }
                OnDetailsClosed(generation);
                return false;
            }
            return false;
        }

        private void SetCollectionInteractable(bool enabled)
        {
            if (_closeButton != null) _closeButton.interactable = enabled;
            foreach (var row in _rows)
            {
                if (row.Button != null) row.Button.interactable = enabled;
                if (row.TrainingButton != null) row.TrainingButton.interactable = enabled;
            }
        }

        private void OnDetailsClosed(int generation)
        {
            if (!_detailsOpen || generation != _detailsGeneration) return;
            _detailsOpen = false;
            _detailsGeneration++;
            _detailsClosedFrame = Time.frameCount;
            if (!IsOpen) return;
            foreach (var row in _rows) RefreshRow(row);
            RefreshActive();
            _selectionChanged?.Invoke();
            SetCollectionInteractable(true);
            if (_scroll != null) _scroll.enabled = _scrollWasEnabled;
            if (_content != null) _content.anchoredPosition = _detailsOffset;
            if (EventSystem.current != null && _detailsFocus != null && _detailsFocus.activeInHierarchy)
            {
                EventSystem.current.SetSelectedGameObject(_detailsFocus);
                _lastFocus = _detailsFocus;
            }
            else FocusActive();
            _detailsFocus = null;
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (_detailsOpen)
            {
                if (_scroll != null) _scroll.enabled = _scrollWasEnabled;
                SetCollectionInteractable(true);
            }
            _detailsOpen = false;
            _detailsGeneration++;
            Action closed = _closed;
            _closed = null;
            _selectionChanged = null;
            _openDetails = null;
            gameObject.SetActive(false);
            closed?.Invoke();
        }

        public void OnCancel(BaseEventData eventData)
        {
            if (_detailsOpen || _detailsClosedFrame == Time.frameCount) { eventData.Use(); return; }
            Close();
            eventData.Use();
        }

        private void OnDisable()
        {
            bool wasOpen = IsOpen;
            IsOpen = false;
            if (_detailsOpen)
            {
                if (_scroll != null) _scroll.enabled = _scrollWasEnabled;
                SetCollectionInteractable(true);
            }
            _detailsOpen = false;
            _detailsGeneration++;
            UnbindCloseButton();
            ClearRows();
            _lastFocus = null;
            // Also release Home if the overlay is disabled by its parent or another component.
            if (!wasOpen) return;
            Action closed = _closed;
            _closed = null;
            _selectionChanged = null;
            _openDetails = null;
            closed?.Invoke();
        }

        private void LateUpdate()
        {
            if (!IsOpen || EventSystem.current == null) return;
            if (Time.unscaledTime >= _nextRecoveryRefresh)
            { _nextRecoveryRefresh = Time.unscaledTime + .5f; foreach (var row in _rows) RefreshRow(row); RefreshActive(); }
            if (_detailsOpen || _detailsClosedFrame == Time.frameCount) return;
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
            if (CommerceUi.PointerIsPressed()) return;
            foreach (Row row in _rows)
                if (row.Button != null && (row.Button.gameObject == focused ||
                    (row.TrainingButton != null && row.TrainingButton.gameObject == focused)))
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
                    RefreshRow(row);
                    string id = monster.Id;
                    row.Listener = () => TrySelectCompanion(id);
                    button.onClick.AddListener(row.Listener);
                    Transform training = button.transform.Find("TrainButton");
                    if (training != null && _openDetails != null)
                    {
                        row.TrainingButton = training.GetComponent<Button>();
                        row.TrainingListener = () => TryOpenTraining(id);
                        row.TrainingButton.onClick.AddListener(row.TrainingListener);
                    }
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

        private void RefreshRow(Row row)
        {
            MonsterDefinition monster = row.Monster;
            int level = _session.Progress.GetMonsterLevel(monster.Id);
            int stage = _session.Progress.GetMonsterStage(monster);
            int experience = _session.Progress.GetMonsterExperience(monster.Id);
            MonsterStats stats = _session.Progress.GetMonsterStats(monster);
            Image portrait = row.Button.transform.Find("Portrait").GetComponent<Image>();
            portrait.sprite = _session.IsMonsterSleeping(monster) ? monster.GetBackForStage(stage) : monster.GetFrontForStage(stage);
            portrait.enabled = portrait.sprite != null;
            FitRowPortrait(row, portrait);
            row.Button.transform.Find("Name").GetComponent<Text>().text = DisplayName(monster) + "  Lv. " + level;
            Text element = row.Button.transform.Find("Element").GetComponent<Text>();
            element.text = Elements.DisplayName(monster.Element).ToUpperInvariant() + "  ·  STAGE " + stage;
            element.color = ElementColor(monster.Element);
            row.Button.transform.Find("Stats").GetComponent<Text>().text =
                "HP " + _session.Progress.GetMonsterHp(monster) + "/" + stats.MaxHp + "  OFF " + stats.Offence + "  DEF " + stats.Defence + "\n" +
                (level >= MonsterGrowth.MaxLevel ? "MAX LEVEL" :
                    $"XP {MonsterGrowth.ExperienceIntoLevel(experience)} / {MonsterGrowth.ExperienceToNextLevel(experience)}") +
                "  ·  " + _session.Progress.GetFreeStatPoints(monster) + " free points";
        }

        private static void FitRowPortrait(Row row, Image portrait)
        {
            MonsterSilhouetteLayout.FitInRect(portrait, portrait.sprite, new Rect(0, 0, 1, 1),
                row.PortraitSlot.Resolve(portrait.rectTransform), MonsterSizeContext.Card);
        }

        private void OnRectTransformDimensionsChange()
        {
            foreach (var row in _rows)
                if (row.Button != null) FitRowPortrait(row, row.Button.transform.Find("Portrait").GetComponent<Image>());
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
                    row.Indicator.text = _session.IsMonsterInBattle(row.Monster.Id) ? "In battle" :
                        _session.IsMonsterSleeping(row.Monster) ? "Sleeping · Recovering" :
                        _session.IsMonsterEquipped(row.Monster.Id, _starterId, _catalog) ? "Equipped" : "Reserve";
                    row.Indicator.color = selected ? Gold : Ivory;
                }
                AevarethUiSkin.ApplyCollectionState(row.Button, Elements.AssetKey(row.Monster.Element), selected,
                    false, _session.Progress.GetMonsterHp(row.Monster) <= 0);
            }
        }

        private void ConfigureNavigation()
        {
            Button first = _rows.Count > 0 ? _rows[0].Button : _closeButton;
            Button last = _rows.Count > 0 ? _rows[_rows.Count - 1].Button : _closeButton;
            if (_closeButton != null)
            {
                _closeButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = last,
                    selectOnDown = first,
                    selectOnLeft = _rows.Count > 0 ? _rows[_rows.Count - 1].TrainingButton ?? last : _closeButton,
                    selectOnRight = first
                };
            }
            for (int i = 0; i < _rows.Count; i++)
            {
                Row row = _rows[i];
                Button previous = i > 0 ? _rows[i - 1].Button : _closeButton ?? last;
                Button next = i + 1 < _rows.Count ? _rows[i + 1].Button : _closeButton ?? first;
                row.Button.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = previous,
                    selectOnDown = next,
                    selectOnRight = row.TrainingButton
                };
                if (row.TrainingButton == null) continue;
                row.TrainingButton.navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? _rows[i - 1].TrainingButton ?? previous : _closeButton ?? last,
                    selectOnDown = i + 1 < _rows.Count ? _rows[i + 1].TrainingButton ?? next : _closeButton ?? first,
                    selectOnLeft = row.Button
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
            AevarethUiSkin.ApplyStatusLabel(_status, error ? "state_alert" : "state_notification");
        }

        private void ClearRows()
        {
            foreach (Row row in _rows)
            {
                if (row.Button == null) continue;
                row.Button.onClick.RemoveListener(row.Listener);
                if (row.TrainingButton != null) row.TrainingButton.onClick.RemoveListener(row.TrainingListener);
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
                case MapElement.Air: return new Color(.73f, .90f, .95f);
                case MapElement.Electric: return new Color(1f, .87f, .36f);
                case MapElement.Ice: return new Color(.64f, .90f, 1f);
                case MapElement.Light: return new Color(1f, .94f, .68f);
                case MapElement.Dark: return new Color(.80f, .70f, .94f);
                case MapElement.Poison: return new Color(.80f, .66f, .91f);
                case MapElement.Psychic: return new Color(1f, .66f, .85f);
                case MapElement.Land: return new Color(.76f,.53f,.27f);
                case MapElement.Dragonic: return new Color(.24f,.67f,.49f);
                case MapElement.Mythic: return new Color(.92f,.69f,.78f);
                case MapElement.Metal: return new Color(.66f,.71f,.78f);
                case MapElement.Crystal: return new Color(.40f,.50f,.98f);
                case MapElement.Wood: return new Color(.64f,.36f,.24f);
                case MapElement.Glass: return new Color(.22f,.76f,.70f);
                case MapElement.Hybrid: return new Color(.90f,.28f,.42f);
                case MapElement.Tech: return new Color(.78f,.30f,1f);
                default: return new Color(0.64f, 0.86f, 0.57f);
            }
        }
    }
}
