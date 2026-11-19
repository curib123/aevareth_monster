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

        private readonly BattleSkill[] _visibleLoadout = new BattleSkill[4];
        private WorldSession _learningSession;
        private MonsterDefinition[] _learningCatalog;
        private string _learningStarter;
        private MonsterDefinition _unlockMonster;
        private BattleSkill _unlockSkill;
        private GameObject _previousFocus;
        private bool _loadoutBound, _choiceAccepted, _retryPending, _retryRequested, _fastForward;
        private int _destinationSlot;
        private float _modalOpenedAt;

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

        private IEnumerator PlaySkillUnlock(MonsterProgressionRecord record, BattleSkill skill)
        {
            int equippedSlot = _learningSession != null
                ? _learningSession.GetPendingSkillUnlockSlot(record.MonsterId, skill.Id) : -1;
            if (equippedSlot == WorldSession.NoPendingSkillUnlock) yield break;
            _unlockMonster = _learningSession == null || _learningCatalog == null ? null :
                Array.Find(_learningCatalog, candidate => candidate != null && candidate.Id == record.MonsterId);
            _unlockSkill = skill;
            bool choice = _learningSession != null && equippedSlot == WorldSession.PendingSkillChoice;
            bool revealed = choice && _learningSession.HasRevealedSkillUnlock(record.MonsterId, skill.Id);
            Set(_skills, skill.DisplayName);
            ShowUnlockedSkillDetail(skill);
            Set(_incomingSkillName, skill.DisplayName);
            if (!revealed)
            {
                SetPhase(ProgressionPhase.SkillUnlocked, "NEW SKILL UNLOCKED!");
                ShowSkillLoadout(false);
                if (equippedSlot >= 0) SetSlotLabel(equippedSlot, null);
                Set(_loadoutPrompt, equippedSlot >= 0 ? "Learning " + skill.DisplayName + "…" : "Unlocked");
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
                if (_destinationSlot < 0)
                {
                    Set(_loadoutPrompt, "Unlocked and unequipped. Learn it later with a Skill Memory Tome.");
                    yield return Wait(_slotSettleSeconds);
                }
                else
                {
                    bool landed = false;
                    yield return Wait(_slotSettleSeconds, t => SlotInsert(_destinationSlot, t, ref landed));
                }
            }
            else yield return Wait(.35f);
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
            }
            _skipSkill.gameObject.SetActive(choose);
            _skillLoadout.SetActive(true);
            if (choose) CommerceUi.Navigate(_skillLoadout.transform);
        }

        private void SetSlotLabel(int slot, BattleSkill skill)
        {
            if (slot < _loadoutSlotLabels.Length)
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
