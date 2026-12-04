using System;
using System.Collections.Generic;
using System.Text;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Companion growth and move preparation. Only WorldSession changes saved training.</summary>
    public sealed partial class CompanionTrainingView : MonoBehaviour, ICancelHandler
    {
        [SerializeField] private RectTransform _panel, _header, _tabs, _equipment, _filters, _footer;
        [SerializeField] private ScrollRect _scroll;
        [SerializeField] private RectTransform _content;
        [SerializeField] private GameObject _growthGroup, _skillGroup;
        [SerializeField] private Text _title, _identity, _points, _evolution, _passive, _status, _elementMatchups;
        [SerializeField] private Image _portrait;
        private MonsterArtworkSlot _portraitSlot;
        [SerializeField] private Button _close, _growthTab, _skillsTab, _elementFilter, _knownFilter;
        [SerializeField] private Text _elementFilterLabel, _knownFilterLabel, _equipmentHint;
        [SerializeField] private Text[] _statValues = Array.Empty<Text>();
        [SerializeField] private Button[] _statButtons = Array.Empty<Button>();
        [SerializeField] private Button[] _growthInfo = Array.Empty<Button>();
        [SerializeField] private Button[] _slotButtons = Array.Empty<Button>();
        [SerializeField] private Text[] _slotLabels = Array.Empty<Text>();
        [SerializeField] private Button _skillTemplate;
        [SerializeField] private InputField _searchInput;
        [SerializeField] private Button _clearSearch, _resetFilters;
        [SerializeField] private Text _resultCount, _emptyLabel;
        [SerializeField] private GameObject _emptyState;
        [SerializeField] private Image _equipmentBanner;
        [SerializeField] private Sprite[] _skillArtwork = Array.Empty<Sprite>();
        [SerializeField] private SkillLearningConfirmation _skillLearningConfirmation;

        private sealed class Binding
        {
            public Button Button;
            public UnityAction Listener;
        }
        private sealed class SkillRow
        {
            public BattleSkill Skill;
            public Button Button;
            public Text Name, Meta, Details, State, Action;
            public Image Border, Rune;
        }

        private static readonly Color Gold = new Color(.91f, .79f, .53f);
        private static readonly Color Ivory = new Color(.97f, .95f, .89f);
        private static readonly Color Muted = new Color(.67f, .72f, .76f);
        private readonly List<Binding> _bindings = new List<Binding>();
        private readonly List<SkillRow> _rows = new List<SkillRow>();
        private SkillRuneLibrary _runeLibrary;
        private WorldSession _session;
        private MonsterDefinition _monster;
        private MonsterDefinition[] _catalog;
        private string _starterId, _pendingSkillId;
        private Action _changed, _closed;
        private bool _showSkills, _knownOnly;
        private int _elementIndex = -1;
        private int _cancelFrame = -1;
        private Vector2 _lastSize;
        private Vector2 _lastDisplay;
        private Rect _lastSafe;
        private GameObject _lastFocus;
        private InputField _listeningSearch;

        public bool IsOpen { get; private set; }
        private bool SkillLearningOpen => _skillLearningConfirmation != null && _skillLearningConfirmation.IsOpen;
        private int LearnSkillItemCount => _session?.Progress.GetItemCount(ItemIds.LearnSkillItem) ?? 0;

        public void Open(WorldSession session, string starterId, MonsterDefinition[] catalog, string monsterId,
            Action changed, Action closed)
        {
            Unbind(); ClearRows();
            if (_skillLearningConfirmation != null) _skillLearningConfirmation.Dismiss();
            _session = session; _starterId = starterId;
            _catalog = catalog ?? Array.Empty<MonsterDefinition>();
            _monster = null;
            if (_session != null)
                foreach (MonsterDefinition owned in _session.GetOwnedMonsters(_starterId, _catalog))
                    if (owned.Id == monsterId) { _monster = owned; break; }
            _changed = changed; _closed = closed;
            _showSkills = false; _knownOnly = false; _elementIndex = -1; _cancelFrame = -1; _pendingSkillId = null;
            IsOpen = true;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            Bind(_close, Close);
            Bind(_growthTab, () => ShowTab(false)); Bind(_skillsTab, () => ShowTab(true));
            Bind(_elementFilter, CycleElement); Bind(_knownFilter, ToggleKnown);
            Bind(_clearSearch, ClearSearch); Bind(_resetFilters, ResetFilters);
            if (_searchInput != null)
            {
                _searchInput.SetTextWithoutNotify(string.Empty);
                _listeningSearch = _searchInput;
                _listeningSearch.onValueChanged.AddListener(OnSearchChanged);
            }
            for (int i = 0; i < _statButtons.Length; i++)
            {
                MonsterStat stat = (MonsterStat)i;
                Bind(_statButtons[i], () => Allocate(stat));
            }
            for (int i = 0; i < _slotButtons.Length; i++)
            {
                int slot = i;
                Bind(_slotButtons[i], () => Equip(slot));
            }
            BuildRows(); Refresh(); ShowTab(false);
            SetStatus(_monster != null ? (_commercePresentation ? "" : "Each level earns a point. Growth milestones earn five more.") :
                "This companion is unavailable. Return to your collection.", _monster == null);
            ApplyCommerceTraining(); ApplyLayout(); Focus(_close);
        }

        public void Close()
        {
            if (!IsOpen) return;
            if (_skillLearningConfirmation != null) _skillLearningConfirmation.Dismiss();
            IsOpen = false;
            Action closed = _closed; _closed = null; _changed = null;
            gameObject.SetActive(false);
            closed?.Invoke();
        }

        public void OnCancel(BaseEventData eventData) { Cancel(); eventData.Use(); }

        private void Cancel()
        {
            if (_cancelFrame == Time.frameCount) return;
            _cancelFrame = Time.frameCount;
            if (SkillLearningOpen) _skillLearningConfirmation.Cancel();
            else Close();
        }

        private void OnDisable()
        {
            Unbind(); ClearRows(); _lastFocus = null; _pendingSkillId = null;
            if (_skillLearningConfirmation != null) _skillLearningConfirmation.Dismiss();
            if (!IsOpen) return;
            IsOpen = false;
            Action closed = _closed; _closed = null; _changed = null;
            closed?.Invoke();
        }

        private void LateUpdate()
        {
            if (!IsOpen) return;
            if (CommerceCovered) return;
            PortraitResponsiveLayout.GetDisplayBounds(GetComponentInParent<Canvas>(), out Vector2 display, out Rect safe);
            if (((RectTransform)transform).rect.size != _lastSize || safe != _lastSafe || display != _lastDisplay) ApplyLayout();
            if (EventSystem.current == null) return;
            var input = EventSystem.current.currentInputModule as InputSystemUIInputModule;
            if (input != null && input.cancel?.action != null && input.cancel.action.WasPerformedThisFrame())
            { Cancel(); return; }
            GameObject focused = EventSystem.current.currentSelectedGameObject;
            if (SkillLearningOpen) { _skillLearningConfirmation.KeepFocus(focused); return; }
            if (focused == null || !focused.transform.IsChildOf(transform) || !focused.activeInHierarchy ||
                (focused.TryGetComponent<Selectable>(out var control) && !control.IsInteractable()))
            { Focus(_close); return; }
            if (_lastFocus == focused) return;
            _lastFocus = focused;
            if (!CommerceUi.PointerIsPressed()) Reveal(focused.transform as RectTransform);
        }

        public void ApplyLayout()
        {
            if (_panel == null) return;
            Vector2 size = ((RectTransform)transform).rect.size;
            Canvas canvas = GetComponentInParent<Canvas>();
            PortraitResponsiveLayout.GetDisplayBounds(canvas, out Vector2 display, out Rect safe);
            PortraitFrame frame = canvas != null ? canvas.GetComponent<PortraitFrame>() : null;
            bool insidePortrait = frame != null && frame.Content != null && transform.IsChildOf(frame.Content);
            // World Map already supplies a safe logical portrait parent; Home supplies
            // the root canvas. Applying the device inset twice would shrink the map modal.
            PortraitResponsiveMetrics metrics = insidePortrait
                ? PortraitResponsiveLayout.Calculate(size, size, new Rect(Vector2.zero, size))
                : PortraitResponsiveLayout.Calculate(size, display, safe);
            if (metrics.LogicalSize.x <= 0f || metrics.LogicalSize.y <= 0f) return;
            PortraitResponsiveLayout.ApplyRoot(_panel, metrics);
            if (_commercePresentation) { LayoutCommerceTraining(metrics); _lastSize=size; _lastSafe=safe; _lastDisplay=display; return; }
            _panel.sizeDelta = Vector2.Max(Vector2.one, metrics.LogicalSize - Vector2.one * 48f);
            Top(_header, 18f, 116f); Top(_tabs, 144f, 88f);
            Top(_equipment, 244f, 260f); Top(_filters, 516f, 260f);
            _footer.anchorMin = Vector2.zero; _footer.anchorMax = new Vector2(1f, 0f);
            _footer.pivot = new Vector2(.5f, 0f); _footer.sizeDelta = new Vector2(-48f, 216f);
            _footer.anchoredPosition = new Vector2(0f, 18f);
            RectTransform scrollRect = (RectTransform)_scroll.transform;
            scrollRect.anchorMin = Vector2.zero; scrollRect.anchorMax = Vector2.one;
            scrollRect.offsetMin = new Vector2(24f, 252f);
            scrollRect.offsetMax = new Vector2(-24f, _showSkills ? -800f : -248f);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            Canvas.ForceUpdateCanvases();
            FitLegacyPortrait();
            _lastSize = size; _lastSafe = safe; _lastDisplay = display;
        }

        private static void Top(RectTransform rect, float top, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f); rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, 1f); rect.anchoredPosition = new Vector2(0f, -top);
            rect.sizeDelta = new Vector2(-48f, height);
        }

        private void ShowTab(bool skills)
        {
            if (SkillLearningOpen) return;
            _showSkills = skills;
            _growthGroup.SetActive(!skills); _skillGroup.SetActive(skills);
            _equipment.gameObject.SetActive(skills); _filters.gameObject.SetActive(skills);
            if (_commercePresentation) ApplyCommerceTraining();
            else
            {
                _growthTab.GetComponent<Image>().color = skills ? Muted : Gold;
                _skillsTab.GetComponent<Image>().color = skills ? Gold : Muted;
                AevarethUiSkin.ApplyTab(_growthTab, !skills);
                AevarethUiSkin.ApplyTab(_skillsTab, skills);
            }
            ApplyLayout(); _scroll.StopMovement(); _scroll.verticalNormalizedPosition = 1f;
            ConfigureNavigation();
            if (skills) SetStatus(_commercePresentation ? "" : "Choose an unlocked skill to learn with a " + SkillLearningConfirmation.ItemName + ".", false);
        }

        private void Allocate(MonsterStat stat)
        {
            if (!IsOpen || _monster == null || _session == null) return;
            if (!_session.TryAllocateStat(_monster.Id, stat, _starterId, _catalog))
            { SetStatus(_session.LastError, true); return; }
            Refresh(); _changed?.Invoke();
            SetStatus("Training saved. " + _session.Progress.GetFreeStatPoints(_monster) + " points available.", false);
            AevarethUiSkin.ApplyStatusLabel(_status, "state_save");
            AevarethUiRuntime.PlayCue("ui_confirm");
        }

        private void ChooseSkill(string id)
        {
            if (!IsOpen || !_showSkills || _monster == null || _session == null || SkillLearningOpen) return;
            BattleSkill skill = BattleSkills.Find(id);
            if (skill == null) return;
            _pendingSkillId = null;
            var known = new HashSet<string>(_session.Progress.GetKnownSkillIds(_monster), StringComparer.Ordinal);
            if (!known.Contains(id))
            {
                Refresh(); SetStatus(skill.DisplayName + " unlocks at " + SkillLearningConfirmation.UnlockRequirement(_monster, skill) + ". " + skill.Description, false);
                AevarethUiSkin.ApplyStatusLabel(_status, "state_lock"); AevarethUiRuntime.PlayCue("ui_locked"); return;
            }
            var equipped = _session.Progress.GetEquippedSkills(_monster);
            for (int i = 0; i < equipped.Count; i++)
                if (equipped[i] != null && equipped[i].Id == id)
                { Refresh(); SetStatus(skill.DisplayName + " is already equipped in slot " + (i + 1) + ".", false); return; }
            if (_session.HasPendingProgressionFor(_monster.Id) || LearnSkillItemCount == 0)
            {
                Refresh();
                SetStatus(_session.HasPendingProgressionFor(_monster.Id) ? "Finish this companion's progression first." :
                    "Learning " + skill.DisplayName + " requires 1 " + SkillLearningConfirmation.ItemName + ".", false);
                return;
            }
            _pendingSkillId = id;
            Refresh();
            SetStatus("Choose a slot for " + skill.DisplayName + ".", false);
            if (_slotButtons.Length > 0) Focus(_slotButtons[0]);
        }

        private void Equip(int slot)
        {
            if (!IsOpen || !_showSkills || _monster == null || _session == null || _skillLearningConfirmation == null ||
                SkillLearningOpen || slot < 0 || slot >= _slotButtons.Length) return;
            BattleSkill skill = BattleSkills.Find(_pendingSkillId);
            if (skill == null) return;
            Button origin = _slotButtons[slot];
            BattleSkill previous = origin.GetComponent<SkillCardPanel>()?.Skill;
            _skillLearningConfirmation.Show(skill, previous, slot, LearnSkillItemCount,
                () => ConfirmSkill(skill, previous?.Id, slot), () => Focus(origin));
        }

        private void ConfirmSkill(BattleSkill skill, string previousId, int slot)
        {
            if (!_session.TryLearnSkill(_monster.Id, skill.Id, slot, previousId, _starterId, _catalog, Guid.NewGuid().ToString("N")))
            {
                if (LearnSkillItemCount == 0) _pendingSkillId = null;
                Refresh();
                SetStatus(_session.LastError, true);
                Focus(_pendingSkillId == null ? _skillsTab : _slotButtons[slot]);
                return;
            }
            _pendingSkillId = null;
            Refresh(); _changed?.Invoke();
            SetStatus(skill.DisplayName + " equipped in slot " + (slot + 1) + ". Training saved.", false);
            AevarethUiSkin.ApplyStatusLabel(_status, "state_save");
            AevarethUiRuntime.PlayCue("ui_confirm");
            Focus(_skillsTab);
        }

        private void Refresh()
        {
            if (_monster == null || _session == null)
            {
                _title.text = "Companion training"; _identity.text = string.Empty;
                _points.text = "Choose a companion from your collection.";
                _evolution.text = _passive.text = string.Empty;
                if(_elementMatchups!=null)_elementMatchups.text=string.Empty;
                _portrait.sprite = null; _portrait.enabled = false;
                foreach (Text value in _statValues) value.text = string.Empty;
                foreach (Button button in _statButtons) button.interactable = false;
                foreach (Button button in _slotButtons) button.interactable = false;
                foreach (SkillRow row in _rows) row.Button.interactable = false;
                return;
            }
            WorldProgress progress = _session.Progress;
            MonsterStats stats = progress.GetMonsterStats(_monster);
            StatAllocation allocation = progress.GetAllocation(_monster.Id);
            int level = progress.GetMonsterLevel(_monster.Id);
            int stage = progress.GetMonsterStage(_monster);
            int free = progress.GetFreeStatPoints(_monster);
            _title.text = _monster.GetFormName(stage);
            _identity.text = Elements.DisplayName(_monster.Element).ToUpperInvariant() + "  ·  LEVEL " + level +
                "  ·  FORM " + stage;
            AevarethUiSkin.ApplyElementLabel(_identity, Elements.AssetKey(_monster.Element));
            _portrait.sprite = _monster.GetFrontForStage(stage); _portrait.enabled = _portrait.sprite != null;
            FitLegacyPortrait();
            RefreshCommerceTraining();
            _points.text = free + (free == 1 ? " POINT AVAILABLE" : " POINTS AVAILABLE");
            string[] values = {
                stats.Offence + "  ·  " + allocation.Offence + " invested",
                stats.Defence + "  ·  " + allocation.Defence + " invested",
                progress.GetMonsterHp(_monster) + " / " + stats.MaxHp + "  ·  " + allocation.Hp + " invested",
                (stats.CriticalChance * 100f).ToString("0.#") + "%  ·  " + allocation.Critical + " invested"
            };
            for (int i = 0; i < _statValues.Length && i < values.Length; i++) _statValues[i].text = values[i];
            for(int i=0;i<_statButtons.Length;i++)
            {
                _statButtons[i].interactable=free>0&&(i!=(int)MonsterStat.Critical||stats.CriticalChance<.5f);
                var row=_growthGroup.transform.Find("TrainingStat"+i);
                var hint=row!=null?row.Find("TrainingStatHint"+i)?.GetComponent<Text>():null;
                if(hint!=null)hint.text=NextStatPointHint((MonsterStat)i);
            }
            _evolution.text = GrowthMilestoneSummary(_monster, level);
            _passive.text = "COMPANION PASSIVE\n" + PassiveRules.Description(_monster.Passive);
            if(_elementMatchups!=null)_elementMatchups.text=ElementMatchupText.ForElement(_monster.Element);

            var known = new HashSet<string>(progress.GetKnownSkillIds(_monster), StringComparer.Ordinal);
            var equipped = progress.GetEquippedSkills(_monster);
            BattleSkill pending = string.IsNullOrEmpty(_pendingSkillId) ? null : BattleSkills.Find(_pendingSkillId);
            _equipmentHint.text = pending != null ? pending.DisplayName + " \u00b7 choose a slot \u00b7 1 " + SkillLearningConfirmation.ItemName :
                SkillLearningConfirmation.ItemName + " \u00d7 " + LearnSkillItemCount + " \u00b7 1 per skill change";
            if (_equipmentBanner != null && !_commercePresentation) _equipmentBanner.color = pending != null ? new Color(.18f, .16f, .10f) : new Color(.055f, .085f, .12f);
            for (int i = 0; i < _slotButtons.Length; i++)
            {
                BattleSkill move = i < equipped.Count ? equipped[i] : null;
                _slotLabels[i].text = "SLOT " + (i + 1) + "  ·  " + (move?.DisplayName ?? "Empty");
                var card=SkillCardPanel.Attach(_slotButtons[i]);
                card.Show(move,SkillArtworkView.Resolve(move),move!=null?progress.GetSkillUses(_monster.Id,move):0,"Equipped · Slot "+(i+1),false,true);
                _slotButtons[i].interactable = pending != null && (move == null || move.Id != pending.Id);
                _slotButtons[i].GetComponent<Image>().color = _slotButtons[i].interactable ? Gold : new Color(.30f, .35f, .41f);
                _slotLabels[i].color = _slotButtons[i].interactable ? Ivory : Muted;
                ColorBlock colors = _slotButtons[i].colors;
                colors.disabledColor = new Color(.30f, .36f, .43f, .9f);
                _slotButtons[i].colors = colors;
            }
            foreach (SkillRow row in _rows)
            {
                BattleSkill skill = row.Skill;
                bool unlocked = known.Contains(skill.Id);
                int equippedSlot = -1;
                for (int i = 0; i < equipped.Count; i++)
                    if (equipped[i] != null && equipped[i].Id == skill.Id) { equippedSlot = i; break; }
                bool selected = pending != null && pending.Id == skill.Id;
                row.Name.text = skill.DisplayName;
                row.Name.color = _commercePresentation ? CommerceUi.Ink : selected ? Gold : Ivory;
                row.Meta.text = Elements.DisplayName(skill.Element) + " · " + skill.Type + " · " + skill.Tier + " · " + _session.Progress.GetSkillUses(_monster.Id,skill) + "/" + skill.MaxUses + " uses";
                row.Details.text = skill.Description;
                row.Border.color = selected ? Gold : new Color(.27f, .36f, .44f);
                row.State.text = equippedSlot >= 0 ? "EQUIPPED IN SLOT " + (equippedSlot + 1) :
                    selected ? "SELECTED · CHOOSE A SLOT ABOVE" : unlocked ? "UNLOCKED · UNEQUIPPED" :
                    "LOCKED · " + SkillLearningConfirmation.UnlockRequirement(_monster, skill).ToUpperInvariant();
                row.State.color = _commercePresentation ? CommerceUi.Ink : unlocked ? Gold : Muted;
                row.Action.text = equippedSlot >= 0 ? "EQUIPPED" : selected ? "SELECTED" : unlocked ? "LEARN MOVE" : "LV. " + SkillLearning.UnlockLevel(_monster, skill);
                SkillCardPanel.Attach(row.Button).Show(skill,SkillArtworkView.Resolve(skill),unlocked?progress.GetSkillUses(_monster.Id,skill):-1,row.State.text,!unlocked,
                    preserveStateWhenDepleted:true);
                // Locked and equipped cards stay focusable so controller users can read every move.
                row.Button.interactable = true;
                if(row.Button.GetComponent<SkillCardPanel>()==null)AevarethUiSkin.ApplyTrainingState(row.Button, Elements.AssetKey(skill.Element), selected, equippedSlot >= 0, unlocked, unlocked);
            }
            ApplyFilters();
            if (_commercePresentation) ApplyCommerceTraining();
        }

        // Preview the next saved allocation through the authoritative stat calculation.
        private string NextStatPointHint(MonsterStat stat)
        {
            if(_monster==null||_session==null)return string.Empty;
            var progress=_session.Progress;int level=progress.GetMonsterLevel(_monster.Id);
            var allocation=progress.GetAllocation(_monster.Id);var next=allocation;
            switch(stat)
            {
                case MonsterStat.Offence:next.Offence=(int)Math.Min(int.MaxValue,(long)next.Offence+1);break;
                case MonsterStat.Defence:next.Defence=(int)Math.Min(int.MaxValue,(long)next.Defence+1);break;
                case MonsterStat.Hp:next.Hp=(int)Math.Min(int.MaxValue,(long)next.Hp+1);break;
                case MonsterStat.Critical:next.Critical=(int)Math.Min(int.MaxValue,(long)next.Critical+1);break;
            }
            var before=progress.GetMonsterStats(_monster);var after=MonsterStats.For(_monster,level,next,progress.GetMonsterStage(_monster));
            if(stat==MonsterStat.Critical)
            {
                float points=(after.CriticalChance-before.CriticalChance)*100f;
                if(points==0)return "+0% now";
                if(points>0&&points<.001f)return "<0.001%";
                return (points>0?"+":string.Empty)+points.ToString("0.###")+"%";
            }
            int delta=stat==MonsterStat.Offence?after.Offence-before.Offence:stat==MonsterStat.Defence?after.Defence-before.Defence:after.MaxHp-before.MaxHp;
            return delta==0?"+0 now":(delta>0?"+":string.Empty)+delta;
        }

        private static string GrowthMilestoneSummary(MonsterDefinition monster, int level)
        {
            var balance = GameBalance.Current;
            int[] levels = { MonsterGrowth.LegacyEvolutionTwo, MonsterGrowth.LegacyEvolutionThree,
                balance.TrainingBonusLevelOne, balance.TrainingBonusLevelTwo };
            int count = Mathf.Clamp((monster.EvolutionFront?.Length ?? 1) - 1, 0, levels.Length);
            var text = new StringBuilder("TRAINING POINTS\n");
            for (int i = 0; i < count; i++)
            {
                int milestone = levels[i];
                text.Append("Lv. ").Append(milestone).Append(" · +5 points")
                    .Append(level >= milestone ? " · Reached" : " · Ahead").Append('\n');
            }
            text.Append("Each new level also grants one point.");
            return text.ToString();
        }

        private void CycleElement() { _elementIndex++; if (_elementIndex >= Elements.All.Count) _elementIndex = -1; ApplyFilters(); ResetScroll(); }
        private void ToggleKnown() { _knownOnly = !_knownOnly; ApplyFilters(); ResetScroll(); }
        private void OnSearchChanged(string value) { ApplyFilters(); ResetScroll(); }
        private void ClearSearch()
        {
            if (_searchInput != null) _searchInput.SetTextWithoutNotify(string.Empty);
            ApplyFilters(); ResetScroll(); FocusSearch();
        }
        private void ResetFilters() { _elementIndex = -1; _knownOnly = false; ClearSearch(); }
        private void ResetScroll() { if (_scroll != null) { _scroll.StopMovement(); _scroll.verticalNormalizedPosition = 1f; } }
        private void FocusSearch()
        {
            if (_searchInput == null || !IsOpen || EventSystem.current == null) return;
            Focus(_searchInput); _searchInput.ActivateInputField();
        }

        private void ApplyFilters()
        {
            _elementFilterLabel.text = _elementIndex < 0 ? "ELEMENT: ALL  ›" :
                "ELEMENT: " + Elements.DisplayName(Elements.All[_elementIndex]).ToUpperInvariant() + "  ›";
            _knownFilterLabel.text = _knownOnly ? "SHOW: UNLOCKED  ›" : "SHOW: ALL MOVES  ›";
            var known = _monster != null && _session != null ? new HashSet<string>(
                _session.Progress.GetKnownSkillIds(_monster), StringComparer.Ordinal) : new HashSet<string>();
            string query = _searchInput != null ? _searchInput.text.Trim() : string.Empty;
            int visible = 0;
            foreach (SkillRow row in _rows)
            {
                bool match = (_elementIndex < 0 || row.Skill.Element == Elements.All[_elementIndex]) &&
                    (!_knownOnly || known.Contains(row.Skill.Id)) &&
                    (query.Length == 0 || row.Skill.DisplayName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
                row.Button.gameObject.SetActive(match); if (match) visible++;
            }
            if (_clearSearch != null) _clearSearch.interactable = _searchInput != null && _searchInput.text.Length > 0;
            if (_resultCount != null) _resultCount.text = visible + " OF " + _rows.Count + " MOVES";
            if (_emptyState != null) _emptyState.SetActive(visible == 0);
            if (_emptyLabel != null) _emptyLabel.text = "No skills match" + (query.Length == 0 ? " these filters." : " “" + query + "”.") +
                "\nTry another name, change the filters, or reset the library.";
            LayoutRebuilder.ForceRebuildLayoutImmediate(_content);
            ConfigureNavigation();
            GameObject focused = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (focused != null && focused.transform.IsChildOf(_skillGroup.transform) && !focused.activeInHierarchy) FocusSearch();
        }

        private void BuildRows()
        {
            if (_skillTemplate == null || _monster == null) return;
            if (_runeLibrary == null) _runeLibrary = Resources.Load<SkillRuneLibrary>("Aevareth/SkillRunes");
            var progression = SkillLearning.Progression(_monster);
            for (int skillIndex = 0; skillIndex < progression.Count; skillIndex++)
            {
                BattleSkill skill = progression[skillIndex];
                if (skill == null) continue;
                Button button = Instantiate(_skillTemplate, _skillTemplate.transform.parent, false);
                button.name = "TrainSkill_" + skill.Id;
                var row = new SkillRow { Skill = skill, Button = button,
                    Name = button.transform.Find("Name").GetComponent<Text>(),
                    Meta = button.transform.Find("Meta").GetComponent<Text>(),
                    Details = button.transform.Find("Details").GetComponent<Text>(),
                    State = button.transform.Find("State").GetComponent<Text>(),
                    Action = button.transform.Find("Action").GetComponentInChildren<Text>(true),
                    Border = button.GetComponent<Image>(), Rune = button.transform.Find("Rune").GetComponent<Image>() };
                // Both sources are generated assets; do not revive serialized legacy GUI art.
                row.Rune.sprite = SkillArtworkView.Resolve(skill);
                if (row.Rune.sprite == null && _runeLibrary != null) row.Rune.sprite = _runeLibrary.Find(skill.Id);
                row.Rune.enabled = row.Rune.sprite != null;
                row.Rune.color = Color.white;
                Color elementAccent = MapElementGraphic.ElementColor(skill.Element);
                elementAccent.a = .58f;
                button.transform.Find("Rune Accent").GetComponent<Image>().color = elementAccent;
                string id = skill.Id;
                Bind(button, () => ChooseSkill(id));
                _rows.Add(row); button.gameObject.SetActive(true);
            }
        }

        private void ConfigureNavigation()
        {
            if (SkillLearningOpen) return;
            var controls = new List<Selectable>();
            AddControl(controls, _close);
            if(_commercePresentation)foreach(var chrome in new[]{_commerceHeader,_commerceDock})if(chrome!=null)foreach(var control in chrome.GetComponentsInChildren<Selectable>())AddControl(controls,control);
            AddControl(controls, _growthTab); AddControl(controls, _skillsTab);
            if (_showSkills)
            {
                foreach (Button button in _slotButtons) AddControl(controls, button);
                AddControl(controls, _searchInput); AddControl(controls, _clearSearch);
                AddControl(controls, _elementFilter); AddControl(controls, _knownFilter);
                foreach (SkillRow row in _rows) AddControl(controls, row.Button);
                AddControl(controls, _resetFilters);
            }
            else
            {
                for (int i = 0; i < _growthInfo.Length; i++)
                {
                    AddControl(controls, _growthInfo[i]);
                    if (i < _statButtons.Length) AddControl(controls, _statButtons[i]);
                }
            }
            for (int i = 0; i < controls.Count; i++)
            {
                Selectable previous = controls[(i + controls.Count - 1) % controls.Count], next = controls[(i + 1) % controls.Count];
                controls[i].navigation = new Navigation { mode = Navigation.Mode.Explicit,
                    selectOnUp = previous, selectOnDown = next, selectOnLeft = previous, selectOnRight = next };
            }
        }

        private void FitLegacyPortrait()
        {
            if (_commercePresentation || _portrait == null || _portrait.sprite == null) return;
            MonsterSilhouetteLayout.FitInRect(_portrait, _portrait.sprite, new Rect(0, 0, 1, 1),
                _portraitSlot.Resolve(_portrait.rectTransform), MonsterSizeContext.Detail);
        }

        private static void AddControl(List<Selectable> controls, Selectable button)
        { if (button != null && button.gameObject.activeInHierarchy && button.IsInteractable()) controls.Add(button); }

        private void Reveal(RectTransform rect)
        {
            if (rect == null || _scroll == null || _content == null || !rect.IsChildOf(_content) || _scroll.viewport == null) return;
            Canvas.ForceUpdateCanvases();
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(_scroll.viewport, rect);
            Rect viewport = _scroll.viewport.rect;
            float offset = _content.anchoredPosition.y;
            if (bounds.max.y > viewport.yMax) offset -= bounds.max.y - viewport.yMax;
            else if (bounds.min.y < viewport.yMin) offset += viewport.yMin - bounds.min.y;
            _scroll.StopMovement();
            _content.anchoredPosition = new Vector2(_content.anchoredPosition.x,
                Mathf.Clamp(offset, 0f, Mathf.Max(0f, _content.rect.height - viewport.height)));
        }

        private void Focus(Selectable button)
        {
            if (button == null || EventSystem.current == null) return;
            EventSystem.current.SetSelectedGameObject(button.gameObject); _lastFocus = button.gameObject;
            Reveal((RectTransform)button.transform);
        }
        private void SetStatus(string value, bool error)
        {
            _status.text = value; _status.color = _commercePresentation ? (error ? new Color(.55f,.16f,.10f) : CommerceUi.Ink) : error ? new Color(1f, .73f, .63f) : Ivory;
            AevarethUiSkin.ApplyStatusLabel(_status, error ? "state_alert" : "state_notification");
            if (error) AevarethUiRuntime.PlayCue("ui_error");
        }
        private void Bind(Button button, UnityAction listener)
        {
            if (button == null) return;
            button.onClick.AddListener(listener); _bindings.Add(new Binding { Button = button, Listener = listener });
        }
        private void Unbind()
        {
            if (_listeningSearch != null) _listeningSearch.onValueChanged.RemoveListener(OnSearchChanged);
            _listeningSearch = null;
            foreach (Binding binding in _bindings)
                if (binding.Button != null) binding.Button.onClick.RemoveListener(binding.Listener);
            _bindings.Clear();
        }
        private void ClearRows()
        {
            foreach (SkillRow row in _rows)
                if (row.Button != null)
                {
                    row.Button.gameObject.SetActive(false);
                    if (Application.isPlaying) Destroy(row.Button.gameObject); else DestroyImmediate(row.Button.gameObject);
                }
            _rows.Clear();
        }
    }
}
