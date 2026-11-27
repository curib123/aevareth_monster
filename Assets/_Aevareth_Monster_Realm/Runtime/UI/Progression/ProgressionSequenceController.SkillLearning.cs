using System;
using System.Collections;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class ProgressionSequenceController
    {
        [Header("Cinematic overlay")]
        [SerializeField] private bool _standalone;
        [SerializeField] private GameObject _modalRoot, _portraitViewport, _skillLoadout;
        [SerializeField] private CanvasGroup _modalGroup;
        [SerializeField] private ProgressionCelebrationGraphic _skillEffects;
        [SerializeField] private Text _incomingSkillName, _loadoutPrompt, _saveNotice;
        [SerializeField] private SkillArtworkView _travelingSkill;
        [SerializeField] private Button[] _loadoutSlots = Array.Empty<Button>();
        [SerializeField] private Text[] _loadoutSlotLabels = Array.Empty<Text>();
        [SerializeField] private Button _skipSkill;
        [SerializeField, Range(.45f, .85f)] private float _slotLandingMoment = .72f;
        [SerializeField, Min(.1f)] private float _slotSettleSeconds = .65f;
        [Header("Skill unlock card (shared Battle World elemental panels)")]
        [SerializeField, Tooltip("The unlocked skill: icon, name, element, type and effect.")] private SkillCardPanel _skillCard;
        [SerializeField, Tooltip("The four equipment slots, in slot order, shown as compact elemental panels.")]
        private SkillCardPanel[] _loadoutSlotCards = Array.Empty<SkillCardPanel>();
        [SerializeField, Tooltip("Fixed at the bottom of the unlock card. The card never closes without it.")]
        private Button _skillContinue;
        [SerializeField, Range(0f, .05f), Tooltip("Gentle breathing of the slots while the player chooses one.")]
        private float _choiceSlotPulse = .018f;

        private readonly BattleSkill[] _visibleLoadout = new BattleSkill[4];
        private WorldSession _learningSession;
        private MonsterDefinition[] _learningCatalog;
        private string _learningStarter;
        private MonsterDefinition _unlockMonster;
        private BattleSkill _unlockSkill;
        private GameObject _previousFocus;
        private bool _loadoutBound, _choiceAccepted, _retryPending, _retryRequested, _fastForward, _skillContinueRequested;
        private int _destinationSlot;
        private float _modalOpenedAt;

        /// <summary>The settled unlock card is waiting for the player's Continue.</summary>
        public bool IsAwaitingSkillContinue => Phase == ProgressionPhase.SkillLearned;
        /// <summary>Confirms the settled unlock card. Ignored while the card is still revealing or a slot is being chosen.</summary>
        public void ContinueSkill() { if (Phase == ProgressionPhase.SkillLearned) _skillContinueRequested = true; }

        private void RefreshModal()
        {
            if (_modalRoot == null) return;
            if (IsModalVisible && !_modalRoot.activeSelf) _modalOpenedAt = Time.unscaledTime;
            _modalRoot.SetActive(IsModalVisible);
            UpdateModalFade();
        }

        private void UpdateModalFade()
        {
            if (_modalGroup != null && IsModalVisible)
                _modalGroup.alpha = !Application.isPlaying || ReducedMotion ? 1f :
                    Mathf.Lerp(.3f, 1f, ProgressionCelebrationGraphic.Ease(Time.unscaledTime - _modalOpenedAt, 0f, .2f));
        }

        private void ConfigureSkillLearning(WorldSession session, string starter, MonsterDefinition[] catalog)
        {
            _learningSession = session;
            _learningStarter = starter;
            _learningCatalog = catalog;
        }

        private void BindSkillLoadout()
        {
            if (_loadoutBound || _skillLoadout == null) return;
            for (int i = 0; i < _loadoutSlots.Length; i++)
            {
                int slot = i;
                _loadoutSlots[i].onClick.AddListener(() => ResolveSkillChoice(slot));
            }
            _skipSkill.onClick.AddListener(() => ResolveSkillChoice(-1));
            _loadoutBound = true;
        }

        /// <summary>
        /// One unlocked skill, as its own modal: the card reveals, a free slot receives it (or a full loadout offers
        /// a free choice), and the settled card waits for Continue. Skip only removes the motion.
        /// </summary>
        private IEnumerator PlaySkillUnlock(MonsterProgressionRecord record, BattleSkill skill, int unlockLevel)
        {
            int equippedSlot = _learningSession != null
                ? _learningSession.GetPendingSkillUnlockSlot(record.MonsterId, skill.Id) : -1;
            if (equippedSlot == WorldSession.NoPendingSkillUnlock) yield break;
            _unlockMonster = _learningSession == null || _learningCatalog == null ? null :
                Array.Find(_learningCatalog, candidate => candidate != null && candidate.Id == record.MonsterId);
            _unlockSkill = skill;
            _destinationSlot = equippedSlot;
            bool choice = _learningSession != null && equippedSlot == WorldSession.PendingSkillChoice;
            bool revealed = choice && _learningSession.HasRevealedSkillUnlock(record.MonsterId, skill.Id);
            Set(_monsterName, record.GetFormName(DisplayedStage));
            Set(_skills, skill.DisplayName);
            ShowUnlockedSkillDetail(skill, unlockLevel);
            Set(_incomingSkillName, skill.DisplayName);
            if (!revealed)
            {
                SetPhase(ProgressionPhase.SkillUnlocked, "NEW SKILL UNLOCKED!");
                ShowSkillLoadout(false);
                if (equippedSlot >= 0) SetSlotLabel(equippedSlot, null);
                Set(_loadoutPrompt, equippedSlot >= 0 ? "Learning " + skill.DisplayName + "…" :
                    choice ? "All four skill slots are equipped." : "Unlocked");
                Play(_skillSound != null ? _skillSound : _levelSound, .26f);
                bool landed = false;
                yield return Wait(Mathf.Max(.1f, _skillUnlockSeconds), t =>
                {
                    SkillUnlockFrame(skill.Element, t);
                    if (_skillRevealRoot != null && !ReducedMotion)
                        _skillRevealRoot.transform.localScale = Vector3.one * Mathf.LerpUnclamped(.75f, 1f,
                            EaseOutBack(Mathf.Clamp01(t * 2.5f)));
                    if (equippedSlot >= 0) SlotInsert(equippedSlot, t, ref landed);
                });
                if (_learningSession != null)
                    yield return ConfirmPresentation(() => _learningSession.TryRevealSkillUnlock(record.MonsterId, skill.Id));
            }
            if (choice)
            {
                _choiceAccepted = false;
                SetPhase(ProgressionPhase.SkillChoice, "CHOOSE A SKILL SLOT");
                ShowSkillLoadout(true);
                Set(_loadoutPrompt, "Tap a skill to replace it for free, or Skip to keep this loadout.");
                yield return null;
                if (!_choiceAccepted) CommerceUi.Focus(_skipSkill);
                while (!_choiceAccepted) yield return null;
                SetPhase(ProgressionPhase.SkillUnlocked, "NEW SKILL UNLOCKED!");
                ShowSkillLoadout(false, refreshLabels: false);
                if (_destinationSlot >= 0)
                {
                    bool landed = false;
                    yield return Wait(_slotSettleSeconds, t => SlotInsert(_destinationSlot, t, ref landed));
                }
            }
            // Settled: the card stays open until the player confirms it.
            SetPhase(ProgressionPhase.SkillLearned, "NEW SKILL UNLOCKED!");
            ShowSkillLoadout(false, refreshLabels: false);
            if (_destinationSlot >= 0) SetSlotLabel(_destinationSlot, skill);
            Set(_loadoutPrompt, _destinationSlot >= 0 ? "Equipped in slot " + (_destinationSlot + 1) :
                choice ? "Kept your loadout. Learn it later with a Skill Memory Tome." : "Unlocked");
            _skillContinueRequested = false;
            CommerceUi.Focus(_skillContinue);
            while (!_skillContinueRequested) yield return null;
            ResetTransient();
        }

        private void ShowSkillLoadout(bool choose, bool refreshLabels = true)
        {
            if (_skillLoadout == null) return;
            var equipment = _unlockMonster == null ? null : _learningSession.Progress.GetEquippedSkills(_unlockMonster);
            for (int i = 0; i < _loadoutSlots.Length; i++)
            {
                if (refreshLabels)
                {
                    BattleSkill skill = equipment != null && i < equipment.Count ? equipment[i] : null;
                    if (skill != null && _learningSession.GetPendingSkillUnlockSlot(_unlockMonster.Id, skill.Id) >= 0)
                        skill = null;
                    _visibleLoadout[i] = skill;
                    SetSlotLabel(i, skill);
                }
                _loadoutSlots[i].interactable = choose;
                if (!choose) _loadoutSlots[i].transform.localScale = Vector3.one;
            }
            _skipSkill.gameObject.SetActive(choose);
            _skillLoadout.SetActive(true);
            if (choose) CommerceUi.Navigate(_skillLoadout.transform);
        }

        /// <summary>Shows one equipment slot: an elemental panel for its skill, or an open slot.</summary>
        private void SetSlotLabel(int slot, BattleSkill skill)
        {
            if (slot >= 0 && slot < _loadoutSlotCards.Length && _loadoutSlotCards[slot] != null)
            {
                int uses = skill == null ? 0 : _unlockMonster != null && _learningSession != null
                    ? _learningSession.Progress.GetSkillUses(_unlockMonster.Id, skill) : skill.MaxUses;
                _loadoutSlotCards[slot].Show(skill, SkillArtworkView.Resolve(skill), uses, "Slot " + (slot + 1), false,
                    compact: true, emptyState: "Slot " + (slot + 1) + " · Open");
                _loadoutSlotCards[slot].LayoutInset(true);
                return;
            }
            if (slot >= 0 && slot < _loadoutSlotLabels.Length)
                Set(_loadoutSlotLabels[slot], $"Slot {slot + 1} · {skill?.DisplayName ?? "Empty"}");
        }

        private void ResolveSkillChoice(int slot)
        {
            if (Phase != ProgressionPhase.SkillChoice || _choiceAccepted || _unlockMonster == null) return;
            string expected = slot >= 0 ? _visibleLoadout[slot]?.Id : null;
            if (!_learningSession.TryResolveSkillUnlock(_unlockMonster.Id, _unlockSkill.Id, slot, expected,
                _learningStarter, _learningCatalog))
            {
                Set(_loadoutPrompt, _learningSession.LastError);
                return;
            }
            _destinationSlot = slot;
            _choiceAccepted = true;
        }

        private IEnumerator ConfirmPresentation(Func<bool> save)
        {
            while (!save())
            {
                _retryPending = true; _retryRequested = false;
                Set(_saveNotice, _learningSession.LastError);
                if (_advance != null)
                {
                    _advance.gameObject.SetActive(true);
                    _advance.interactable = true;
                    Set(_advance.GetComponentInChildren<Text>(), "RETRY SAVE");
                    CommerceUi.Focus(_advance);
                }
                while (!_retryRequested) yield return null;
            }
            if (_retryPending && _advance != null) _advance.gameObject.SetActive(false);
            _retryPending = false;
            Set(_saveNotice, string.Empty);
        }

        /// <summary>The skill's rune travels from the card into its slot, which then pops as the skill is equipped.</summary>
        private void SlotInsert(int slot, float t, ref bool landed)
        {
            if (slot < 0 || slot >= _loadoutSlots.Length) return;
            float landing = ReducedMotion ? .32f : _slotLandingMoment;
            if (_travelingSkill != null && _skillArt != null && !ReducedMotion)
            {
                if (t >= .27f && t < landing)
                {
                    if (!_travelingSkill.gameObject.activeSelf)
                    {
                        _travelingSkill.Show(_unlockSkill);
                        _travelingSkill.gameObject.SetActive(true);
                    }
                    float travel = ProgressionCelebrationGraphic.Ease(t, .27f, landing);
                    Transform rune = _travelingSkill.transform;
                    Vector3 from = _skillArt.transform.position, to = _loadoutSlots[slot].transform.position;
                    rune.position = Vector3.Lerp(from, to, travel);
                    rune.localScale = Vector3.one * Mathf.Lerp(1.15f, .35f, travel);
                }
                else _travelingSkill.gameObject.SetActive(false);
            }
            if (t < landing) return;
            if (!landed)
            {
                landed = true;
                SetSlotLabel(slot, _unlockSkill);
                Set(_loadoutPrompt, $"Equipped in slot {slot + 1}");
                Play(_slotSound, .3f);
            }
            if (!ReducedMotion)
            {
                float pop = Mathf.Sin(Mathf.InverseLerp(landing, 1f, t) * Mathf.PI);
                _loadoutSlots[slot].transform.localScale = Vector3.one * (1f + .1f * pop);
            }
        }

        /// <summary>While a full loadout waits for a choice, every replaceable slot breathes slightly.</summary>
        private void AnimateChoiceSlots()
        {
            if (Phase != ProgressionPhase.SkillChoice || ReducedMotion || _choiceSlotPulse <= 0f) return;
            float pulse = 1f + _choiceSlotPulse * (.5f + .5f * Mathf.Sin(Time.unscaledTime * 3.4f));
            foreach (Button slot in _loadoutSlots)
                if (slot != null) slot.transform.localScale = new Vector3(pulse, pulse, 1f);
        }

        private void HideSkillLoadout()
        {
            _unlockMonster = null; _unlockSkill = null; _retryPending = false; _retryRequested = false;
            if (_skillRevealRoot != null) _skillRevealRoot.transform.localScale = Vector3.one;
            if (_travelingSkill != null) _travelingSkill.gameObject.SetActive(false);
            if (_skillEffects != null) _skillEffects.gameObject.SetActive(false);
            Set(_saveNotice, string.Empty);
            if (_skillLoadout == null) return;
            foreach (Button slot in _loadoutSlots) slot.transform.localScale = Vector3.one;
            _skillLoadout.SetActive(false);
        }
    }
}
