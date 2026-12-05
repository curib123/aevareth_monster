using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using Aevareth.Adventure;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>SkillLearned is the settled unlock card waiting for the player's Continue.</summary>
    public enum ProgressionPhase { Hidden, Experience, LevelUp, SkillUnlocked, Evolution, EvolutionComplete, Summary, SkillChoice, SkillLearned }

    /// <summary>
    /// Plays committed progression receipts and passes loadout choices to WorldSession. Each participant plays in a
    /// strict order: its EXP share and level-ups, then every earned evolution, then each unlocked skill. In Battle the
    /// growth and evolution play inside the Victory card; only skill unlocks open this controller's modal, which
    /// always waits for Continue.
    /// </summary>
    public sealed partial class ProgressionSequenceController : MonoBehaviour
    {
        [SerializeField] private Text _participantRibbon, _monsterName, _stageLabel, _phaseLabel, _floatingExp;
        [SerializeField] private Text _growthSummary, _growthProgress, _skills;
        [SerializeField] private Image _portrait, _afterPortrait, _flash;
        [Header("Skill unlock reveal (optional: stays safely unset until authored)")]
        [SerializeField] private SkillArtworkView _skillArt;
        [SerializeField] private Text _skillElementType;
        [SerializeField] private SkillRoleIcon _skillRoleIcon;
        [SerializeField] private GameObject _skillRevealRoot;
        [SerializeField] private RectTransform _growthFill;
        [SerializeField] private ProgressionCelebrationGraphic _effects;
        [SerializeField] private Button _advance;
        [SerializeField] private AudioSource _audio;
        [SerializeField] private AudioClip _levelSound, _skillSound;
        [SerializeField] private AudioClip[] _evolutionSounds = Array.Empty<AudioClip>();
        [Header("Progression motion")]
        [SerializeField, Min(.1f)] private float _levelCelebrationSeconds = 1f;
        [SerializeField, Min(.1f)] private float _evolutionTransitionSeconds = 2.4f;
        [SerializeField, Min(.1f)] private float _evolutionHoldSeconds = 1f;
        [SerializeField] private AudioClip _evolutionChargeSound, _slotSound;
        [SerializeField, Range(.4f, .6f), Tooltip("Share of the transition at which the new form, elemental burst and sound meet.")]
        private float _evolutionRevealMoment = ProgressionCelebrationGraphic.DefaultEvolutionRevealMoment;
        [SerializeField, Min(.1f), Tooltip("Seconds each newly unlocked skill is revealed.")] private float _skillUnlockSeconds = .85f;
        [SerializeField, Min(.05f), Tooltip("Seconds the phase banner takes to pop in when the phase changes.")] private float _phasePopSeconds = .45f;
        [SerializeField, Min(.1f), Tooltip("Seconds the Victory card takes to switch to the next fighter's EXP share.")]
        private float _fighterSwitchSeconds = .45f;
        private readonly List<MonsterProgressionRecord> _records = new List<MonsterProgressionRecord>();
        private bool _advanceRequested;
        private Vector2 _floatOrigin;
        private bool _floatOriginReady;
        private float _phaseStart = float.NegativeInfinity;
        private Vector3 _phaseScale = Vector3.one, _skillsScale = Vector3.one, _stageScale = Vector3.one;
        private bool _scalesReady;
        private MonsterArtworkSlot _portraitSlot, _afterPortraitSlot;
        private Vector2 _portraitViewportSize;
        public ProgressionPhase Phase { get; private set; }
        public int DisplayedExperience { get; private set; }
        public int DisplayedLevel { get; private set; }
        public int DisplayedStage { get; private set; }
        public string DisplayedFormName => Current?.GetFormName(DisplayedStage) ?? string.Empty;
        public int CurrentIndex { get; private set; }
        public int ParticipantCount => _records.Count;
        public float CelebrationProgress { get; private set; }
        /// <summary>0 when the current fighter's share starts to switch in; 1 once it is settled.</summary>
        public float FighterSwitchProgress { get; private set; } = 1f;
        /// <summary>Battle plays growth and evolution inside the Victory card instead of this controller's overlay.</summary>
        public bool PresentsInline => !_standalone;
        /// <summary>Banner scale factor for the current phase: eases in with a small overshoot, then rests at 1.</summary>
        public float CuePop => ReducedMotion || !IsPlaying || !Application.isPlaying ? 1f :
            Mathf.LerpUnclamped(.55f, 1f, EaseOutBack(Mathf.Clamp01((Time.unscaledTime - _phaseStart) / Mathf.Max(.05f, _phasePopSeconds))));
        public MapElement DisplayedElement => Current != null ? Current.Element : default;
        public string DisplayedSkills => _skills != null ? _skills.text : string.Empty;
        // Other authored views can mirror the existing transition without running a second sequence.
        public Sprite DisplayedPortrait => _portrait != null ? _portrait.sprite : null;
        public Sprite TransitionPortrait => _afterPortrait != null && _afterPortrait.gameObject.activeSelf ? _afterPortrait.sprite : null;
        public Color PortraitTint => _portrait != null ? _portrait.color : Color.white;
        public Color TransitionTint => TransitionPortrait != null ? _afterPortrait.color : Color.clear;
        public float PortraitScale => _portrait != null ? _portrait.rectTransform.localScale.x : 1f;
        public float TransitionScale => TransitionPortrait != null ? _afterPortrait.rectTransform.localScale.x : 1f;
        public float EvolutionRevealMoment => Mathf.Clamp(_evolutionRevealMoment, .4f, .6f);
        public Selectable CompletionFocus { private get; set; }
        public bool IsPlaying => Phase != ProgressionPhase.Hidden && Phase != ProgressionPhase.Summary;
        public bool IsModalVisible => IsPlaying && (_standalone || IsSkillPhase(Phase));
        public static bool IsSkillPhase(ProgressionPhase phase) => phase == ProgressionPhase.SkillUnlocked ||
            phase == ProgressionPhase.SkillChoice || phase == ProgressionPhase.SkillLearned;
        public bool ReducedMotion => AevarethUiPreferences.ReducedMotion;
        private MonsterProgressionRecord Current => _records.Count > 0 ? _records[Mathf.Clamp(CurrentIndex, 0, _records.Count - 1)] : null;

        private void OnEnable()
        {
            if (_advance != null) _advance.onClick.AddListener(Advance);
            if (_skillContinue != null) _skillContinue.onClick.AddListener(ContinueSkill);
            BindSkillLoadout();
            RememberFloatOrigin();
        }
        private void OnDisable()
        {
            if (_advance != null) _advance.onClick.RemoveListener(Advance);
            if (_skillContinue != null) _skillContinue.onClick.RemoveListener(ContinueSkill);
            StopAllCoroutines();
            ResetTransient();
            if (_records.Count > 0) ShowSummary();
            else Phase = ProgressionPhase.Hidden;
        }
        private void Update()
        {
            if (_portraitViewport != null && _portraitViewport.activeInHierarchy)
            {
                Vector2 size = ((RectTransform)_portraitViewport.transform).rect.size;
                if (_portraitViewportSize != size)
                {
                    _portraitViewportSize = size;
                    FitPortrait(_portrait);
                    FitPortrait(_afterPortrait);
                }
            }
            UpdateModalFade();
            if (_phaseLabel != null && _scalesReady)
                _phaseLabel.rectTransform.localScale = _phaseScale * (Phase == ProgressionPhase.Hidden || Phase == ProgressionPhase.Experience || Phase == ProgressionPhase.Summary ? 1f : CuePop);
            if (_portrait != null && Phase != ProgressionPhase.Hidden && Phase != ProgressionPhase.LevelUp &&
                Phase != ProgressionPhase.SkillUnlocked && Phase != ProgressionPhase.Evolution)
                _portrait.rectTransform.localScale = Vector3.one * MonsterIdleMotion.SampleScale(Time.unscaledTime, 1.6f / (2f * Mathf.PI), .008f, 0f, ReducedMotion).y;
            AnimateChoiceSlots();
            if (!IsPlaying || Phase == ProgressionPhase.SkillUnlocked || EventSystem.current == null) return;
            var input = EventSystem.current.currentInputModule as InputSystemUIInputModule;
            if (input != null && input.cancel?.action != null && input.cancel.action.WasPerformedThisFrame())
            {
                // Back is a manual confirmation of a settled unlock card; it never dismisses an open slot choice.
                if (Phase == ProgressionPhase.SkillLearned) ContinueSkill();
                else if (Phase != ProgressionPhase.SkillChoice) SkipAnimation();
            }
        }

        public void Present(IReadOnlyList<MonsterProgressionRecord> records, bool animate = true,
            WorldSession session = null, string starterId = null, MonsterDefinition[] catalog = null)
        {
            StopAllCoroutines(); ResetTransient(); _records.Clear(); _fastForward = false; FighterSwitchProgress = 1f;
            ConfigureSkillLearning(session, starterId, catalog);
            var included = new HashSet<string>(StringComparer.Ordinal);
            if (records != null)
                foreach (MonsterProgressionRecord record in records)
                    if (record != null && included.Add(record.MonsterId)) _records.Add(record);
            if (_records.Count == 0) { Hide(); return; }
            _previousFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            gameObject.SetActive(true);
            EnableCharts();
            if (!animate || !Application.isPlaying || !isActiveAndEnabled) { ShowSummary(); return; }
            StartCoroutine(PlayQueue());
        }
        public void Hide()
        {
            StopAllCoroutines(); _records.Clear(); ResetTransient(); Phase = ProgressionPhase.Hidden; _fastForward = false;
            FighterSwitchProgress = 1f;
            ConfigureSkillLearning(null, null, null);
            if (_modalRoot != null) _modalRoot.SetActive(false);
            // Battle authors the Skip control on the Victory card, outside this object.
            if (_advance != null) _advance.gameObject.SetActive(false);
            if (_skillContinue != null) _skillContinue.gameObject.SetActive(false);
            gameObject.SetActive(false);
        }
        /// <summary>True after Skip while saved evolutions or unlocks are still being acknowledged at full speed.</summary>
        public bool IsFastForwarding => _fastForward && IsPlaying;
        public void SkipAnimation()
        {
            // An open choice and a settled unlock card both wait for the player's own decision.
            if (Phase == ProgressionPhase.SkillChoice || Phase == ProgressionPhase.SkillLearned) return;
            if (_learningSession != null && IsPlaying &&
                _records.Exists(record => record.Evolutions.Count > 0 || record.NewSkills.Count > 0))
            {
                // Saved receipts must still record each evolution and unlock, so Skip finishes the same
                // acknowledgements instantly instead of abandoning them. Full-loadout choices still wait.
                if (_fastForward) return;
                _fastForward = true;
                _advanceRequested = true;
                if (_audio != null) _audio.Stop();
                if (_advance != null && !_retryPending) { _advance.interactable = false; _advance.gameObject.SetActive(false); }
                return;
            }
            StopAllCoroutines(); ResetTransient();
            if (_records.Count > 0) ShowSummary();
        }
        public void Continue() { if (Phase == ProgressionPhase.EvolutionComplete) _advanceRequested = true; }
        private void Advance()
        {
            if (_retryPending) _retryRequested = true;
            else if (Phase == ProgressionPhase.EvolutionComplete) Continue();
            else SkipAnimation();
        }

        private IEnumerator PlayQueue()
        {
            for (CurrentIndex = 0; CurrentIndex < _records.Count; CurrentIndex++)
            {
                MonsterProgressionRecord record = Current;
                ResetTransient();
                // A resumed receipt already showed its EXP and level growth; go straight to what is still unacknowledged.
                bool fanfare = !_standalone && !record.GrowthPresented;
                Set(_participantRibbon, Ribbon(false));
                DisplayedStage = record.InitialStage; StageLabel();
                Art(_portrait, record.BeforePortrait);
                Set(_growthSummary, SummaryText(record)); Set(_skills, string.Empty);
                SetExp(record.BeforeExperience, record.BeforeLevel, false);
                SetPhase(ProgressionPhase.Experience, "+" + record.EarnedExperience + " EXP");
                Set(_floatingExp, "+" + record.EarnedExperience + " EXP");
                // Each fighter's own EXP share switches in before its bar moves.
                FighterSwitchProgress = 0f;
                if (fanfare) yield return Wait(Mathf.Max(.1f, _fighterSwitchSeconds), t => FighterSwitchProgress = t);
                FighterSwitchProgress = 1f;
                if (fanfare) yield return Wait(.4f, t =>
                {
                    if (_floatingExp == null) return;
                    _floatingExp.rectTransform.anchoredPosition = _floatOrigin + Vector2.up * (ReducedMotion ? 0 : t * 65f);
                    _floatingExp.color = new Color(1f, .84f, .4f, 1f - t * .25f);
                });
                int cursor = record.BeforeExperience, stepIndex = 0;
                while (cursor < record.AfterExperience)
                {
                    int level = MonsterGrowth.LevelFromExperience(cursor);
                    int boundary = MonsterGrowth.ExperienceForLevel(level + 1);
                    int end = Math.Min(record.AfterExperience, boundary);
                    int start = cursor;
                    SetPhase(ProgressionPhase.Experience, "EXPERIENCE GAINED");
                    if (fanfare) yield return Wait(Mathf.Clamp(1.3f / (record.Levels.Count + 1), .06f, .65f), t =>
                        SetExp(Mathf.RoundToInt(Mathf.Lerp(start, end, Mathf.SmoothStep(0, 1, t))), level, false));
                    SetExp(end, level, false);
                    cursor = end;
                    if (end != boundary || stepIndex >= record.Levels.Count) continue;
                    if (fanfare) yield return null; // The completed bar is visible before the next level resets it.
                    ProgressionLevelStep step = record.Levels[stepIndex++];
                    SetExp(cursor, step.Level, false);
                    Set(_growthSummary, LevelText(record, step));
                    SetPhase(ProgressionPhase.LevelUp, "LEVEL UP!  Lv. " + step.BeforeLevel + " → " + step.Level);
                    Set(_skills, AutomaticGains(step.BeforeStats, step.AfterStats));
                    if (fanfare)
                    {
                        Play(_levelSound, .22f);
                        float levelDuration = Mathf.Max(.1f, _levelCelebrationSeconds);
                        yield return Wait(Mathf.Clamp(levelDuration / Math.Max(1, record.Levels.Count), .1f, levelDuration),
                            t => CelebrateLevel(record.Element, t));
                    }
                    ResetTransient();
                }
                SetExp(record.AfterExperience, record.FinalLevel, true);
                Set(_growthSummary, SummaryText(record));
                // Every earned form evolves in order, and finishes before any skill unlock opens.
                foreach (ProgressionEvolutionStep evolution in record.Evolutions)
                    yield return PresentEvolution(record, evolution);
                // A restored receipt may start before a form that was already presented.
                if (record.FinalStage > DisplayedStage)
                {
                    DisplayedStage = record.FinalStage; StageLabel();
                    Art(_portrait, record.AfterPortrait);
                }
                foreach (ProgressionLevelStep step in record.Levels)
                    foreach (BattleSkill unlocked in step.NewSkills) yield return PlaySkillUnlock(record, unlocked, step.Level);
                SetExp(record.AfterExperience, record.FinalLevel, true);
                Set(_skills, record.NewSkills.Count > 0 ? "Unlocked: " + SkillNames(record.NewSkills) : string.Empty);
                if (CurrentIndex + 1 < _records.Count) yield return Wait(.45f);
            }
            ShowSummary();
        }

        private IEnumerator PresentEvolution(MonsterProgressionRecord record, ProgressionEvolutionStep evolution)
        {
            if (_learningSession != null && !_learningSession.HasPendingEvolution(record.MonsterId, evolution.Stage))
            {
                DisplayedStage = evolution.Stage; StageLabel();
                Art(_portrait, evolution.AfterPortrait);
                yield break;
            }
            DisplayedStage = evolution.BeforeStage; StageLabel();
            Art(_portrait, evolution.BeforePortrait);
            Art(_afterPortrait, evolution.AfterPortrait);
            if (_afterPortrait != null) _afterPortrait.gameObject.SetActive(true);
            EvolutionFrame(record.Element, 0f);
            SetPhase(ProgressionPhase.Evolution, record.GetFormName(evolution.BeforeStage) + " is evolving!");
            Set(_skills, record.GetFormName(evolution.BeforeStage) + " → " + record.GetFormName(evolution.Stage));
            yield return PlayEvolution(record.Element);
            if (_learningSession != null)
                yield return ConfirmPresentation(() => _learningSession.TryCompleteEvolution(record.MonsterId, evolution.Stage));
            ResetTransient();
            DisplayedStage = evolution.Stage; StageLabel();
            Art(_portrait, evolution.AfterPortrait);
            SetPhase(ProgressionPhase.EvolutionComplete, "Evolution Complete!");
            Set(_skills, AutomaticGains(evolution.BeforeStats, evolution.AfterStats));
            _advanceRequested = false;
            if (_advance != null && !_fastForward) CommerceUi.Focus(_advance);
            float elapsed = 0f;
            while (!_advanceRequested && !_fastForward && elapsed < _evolutionHoldSeconds)
            { elapsed += Time.unscaledDeltaTime; yield return null; }
        }

        /// <summary>Animates a timed beat; after Skip it lands on the beat's final frame at once.</summary>
        private IEnumerator Wait(float duration, Action<float> frame = null)
        {
            float elapsed = 0;
            while (elapsed < duration && !_fastForward)
            {
                frame?.Invoke(Mathf.Clamp01(elapsed / duration));
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            frame?.Invoke(1f);
        }
        private void SetPhase(ProgressionPhase phase, string text)
        {
            CaptureScales();
            _phaseStart = Time.unscaledTime;
            Phase = phase; Set(_phaseLabel, text);
            RefreshModal();
            bool skill = IsSkillPhase(phase);
            if (_portraitViewport != null) _portraitViewport.SetActive(!skill);
            if (IsModalVisible && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            if (_skillContinue != null)
            {
                // Always visible on the unlock card, but only a settled card can be confirmed.
                _skillContinue.gameObject.SetActive(skill && IsModalVisible);
                _skillContinue.interactable = phase == ProgressionPhase.SkillLearned;
            }
            if (_advance == null) return;
            // Skip is offered once the sequence begins (including the evolution itself); unlock reveals and slot
            // choices stay explicit, and a skipped sequence finishes its saved acknowledgements without a button.
            bool skippable = !_fastForward && (phase == ProgressionPhase.EvolutionComplete || (IsPlaying && !skill));
            _advance.gameObject.SetActive(skippable);
            _advance.interactable = skippable;
            Set(_advance.GetComponentInChildren<Text>(), phase == ProgressionPhase.EvolutionComplete
                ? (_standalone ? "CONTINUE" : "NEXT") : (_standalone ? "SKIP ANIMATION" : "SKIP"));
        }
        private void EnableCharts()
        {
            if (_growthSummary != null) _growthSummary.gameObject.SetActive(true);
            if (_growthProgress != null) _growthProgress.gameObject.SetActive(true);
            if (_growthFill != null && _growthFill.parent != null) _growthFill.parent.gameObject.SetActive(true);
        }
        private void ShowSummary()
        {
            _fastForward = false;
            CurrentIndex = _records.Count - 1;
            MonsterProgressionRecord record = Current;
            if (record == null) return;
            EnableCharts(); ResetTransient();
            DisplayedStage = record.FinalStage; StageLabel();
            Art(_portrait, record.AfterPortrait);
            SetExp(record.AfterExperience, record.FinalLevel, true);
            Set(_growthSummary, SummaryText(record)); Set(_participantRibbon, Ribbon(true));
            Set(_skills, record.NewSkills.Count > 0 ? "Unlocked: " + SkillNames(record.NewSkills) : "Allocate available points from Companions.");
            SetPhase(ProgressionPhase.Summary, "PROGRESSION COMPLETE");
            if (CompletionFocus != null && CompletionFocus.isActiveAndEnabled && CompletionFocus.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(CompletionFocus.gameObject);
            else if (_standalone && _previousFocus != null && _previousFocus.activeInHierarchy && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(_previousFocus);
        }
        private void SetExp(int experience, int level, bool settled)
        {
            DisplayedExperience = experience; DisplayedLevel = level;
            bool cap = level >= MonsterGrowth.MaxLevel;
            int into = Math.Max(0, experience - MonsterGrowth.ExperienceForLevel(level));
            int span = cap ? 0 : MonsterGrowth.ExperienceForLevel(level + 1) - MonsterGrowth.ExperienceForLevel(level);
            Set(_growthProgress, cap ? "MAX LEVEL" : (settled ? "XP " : "Lv. " + level + "   XP ") + into + " / " + span);
            if (_growthFill != null) _growthFill.anchorMax = new Vector2(cap ? 1 : Mathf.Clamp01((float)into / Math.Max(1, span)), 1);
            StageLabel();
        }
        private void StageLabel()
        {
            Set(_stageLabel, StageName(DisplayedStage) + "  ·  Lv. " + DisplayedLevel);
            Set(_monsterName, DisplayedFormName);
        }
        private static string StageName(int stage) => "Stage " + stage;
        private string Ribbon(bool complete)
        {
            var text = new StringBuilder(complete ? "COMPLETE · " : (CurrentIndex + 1) + " / " + _records.Count + " · ");
            for (int i = 0; i < _records.Count && i < 6; i++)
            { if (i > 0) text.Append("  /  "); text.Append(_records[i].DisplayName).Append(" +").Append(_records[i].EarnedExperience).Append(" XP"); }
            if (_records.Count > 6) text.Append("  +").Append(_records.Count - 6).Append(" more");
            return text.ToString();
        }
        private static string SkillNames(IReadOnlyList<BattleSkill> skills)
        {
            var names = new StringBuilder();
            foreach (BattleSkill skill in skills) { if (names.Length > 0) names.Append(" · "); names.Append(skill.DisplayName); }
            return names.ToString();
        }
        private static string SummaryText(MonsterProgressionRecord record)
        {
            MonsterStats a = record.BeforeStats, b = record.AfterStats;
            string growth = record.FinalStage > record.InitialStage ? "EVOLVED TO STAGE " + record.FinalStage
                : record.Levels.Count > 0 ? "LEVEL UP!" : "EXPERIENCE GAINED";
            // The old XP summary remains a useful accessible text equivalent to the animated panel.
            return record.DisplayName + " +" + record.EarnedExperience + " XP · Lv. " + record.BeforeLevel + " → " + record.FinalLevel +
                "\n" + growth + " · HP " + b.MaxHp + " (+" + (b.MaxHp-a.MaxHp) + ") · OFF " + b.Offence + " (+" + (b.Offence-a.Offence) + ")" +
                "\nDEF " + b.Defence + " (+" + (b.Defence-a.Defence) + ") · CRIT " + (b.CriticalChance*100).ToString("0.#") + "%" +
                "\n+" + record.PointsEarned + " stat point" + (record.PointsEarned==1?"":"s") + " earned · " + record.FreeStatPoints + " available";
        }

        private static string AutomaticGains(MonsterStats before, MonsterStats after)
        {
            var text = new StringBuilder();
            Add("HP", after.MaxHp - before.MaxHp);
            Add("OFF", after.Offence - before.Offence);
            Add("DEF", after.Defence - before.Defence);
            float critical = (after.CriticalChance - before.CriticalChance) * 100f;
            if (critical >= .05f)
            {
                if (text.Length > 0) text.Append(" · ");
                text.Append("CRIT +").Append(critical.ToString("0.#")).Append('%');
            }
            return text.ToString();

            void Add(string label, int delta)
            {
                if (delta <= 0) return;
                if (text.Length > 0) text.Append(" · ");
                text.Append(label).Append(" +").Append(delta);
            }
        }
        private static string LevelText(MonsterProgressionRecord record, ProgressionLevelStep step)
        {
            int remaining=0;
            foreach (ProgressionLevelStep later in record.Levels) if(later.Level>step.Level) remaining+=later.PointsEarned;
            MonsterStats a=step.BeforeStats,b=step.AfterStats;
            return record.DisplayName+" +"+record.EarnedExperience+" XP\nLEVEL UP! · Lv. "+step.BeforeLevel+" → "+step.Level+
                "\nHP "+b.MaxHp+" (+"+(b.MaxHp-a.MaxHp)+") · OFF "+b.Offence+" (+"+(b.Offence-a.Offence)+")"+
                "\nDEF "+b.Defence+" (+"+(b.Defence-a.Defence)+") · CRIT "+(b.CriticalChance*100).ToString("0.#")+"%"+
                "\n+"+step.PointsEarned+" stat point"+(step.PointsEarned==1?"":"s")+" earned · "+Math.Max(0,record.FreeStatPoints-remaining)+" available";
        }
        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float k = x - 1f;
            return 1f + c3 * k * k * k + c1 * k * k;
        }

        private void CaptureScales()
        {
            if (_scalesReady) return;
            if (_phaseLabel != null) _phaseScale = _phaseLabel.rectTransform.localScale;
            if (_skills != null) _skillsScale = _skills.rectTransform.localScale;
            if (_stageLabel != null) _stageScale = _stageLabel.rectTransform.localScale;
            _scalesReady = true;
        }

        /// <summary>
        /// Icon, name, element, type and effect of the skill currently revealing. The authored card is the shared Battle
        /// World elemental panel; the separate element/role fields remain supported for older saved layouts.
        /// </summary>
        private void ShowUnlockedSkillDetail(BattleSkill skill, int unlockLevel = 0)
        {
            if (_skillRevealRoot != null) _skillRevealRoot.SetActive(skill != null);
            if (_skillCard != null && skill != null)
                _skillCard.Show(skill, SkillArtworkView.Resolve(skill), skill.MaxUses,
                    unlockLevel > 0 ? "Unlocked at Lv. " + unlockLevel : "Unlocked", false);
            if (_skillCard != null && skill != null) _skillCard.LayoutInset(false);
            if (_skillArt != null) _skillArt.Show(skill);
            if (_skillElementType != null) _skillElementType.text = skill != null ? Elements.DisplayName(skill.Element) + " · " + skill.Type : string.Empty;
            if (_skillRoleIcon != null) { _skillRoleIcon.gameObject.SetActive(skill != null); if (skill != null) _skillRoleIcon.SetRole(skill.Role); }
        }

        /// <summary>One unlocked skill: elemental sparkle ring, a gold glow and the skill name popping in.</summary>
        private void SkillUnlockFrame(MapElement element, float t)
        {
            CelebrationProgress = t;
            if (_effects != null) { _effects.gameObject.SetActive(true); _effects.SetFrame(element, t, false, ReducedMotion); }
            if (_skillEffects != null)
            {
                _skillEffects.gameObject.SetActive(true);
                _skillEffects.SetFrame(element, t, false, ReducedMotion);
            }
            float wave = ReducedMotion ? 0f : Mathf.Sin(Mathf.SmoothStep(0f, 1f, t) * Mathf.PI);
            float pop = ReducedMotion ? 1f : Mathf.LerpUnclamped(.6f, 1f, EaseOutBack(Mathf.Clamp01(t / .4f)));
            if (_skills != null) _skills.rectTransform.localScale = _skillsScale * pop;
            if (_portrait != null) _portrait.rectTransform.localScale = Vector3.one * (1f + wave * .035f);
            if (_flash != null) _flash.color = new Color(1f, .9f, .6f,
                ReducedMotion || AevarethUiPreferences.ReducedFlash ? 0f : wave * .07f);
        }

        private void CelebrateLevel(MapElement element, float t)
        {
            CelebrationProgress = t;
            if (_stageLabel != null && !ReducedMotion)
                _stageLabel.rectTransform.localScale = _stageScale * (1f + Mathf.Sin(Mathf.Clamp01(t / .5f) * Mathf.PI) * .22f);
            if (_effects != null) { _effects.gameObject.SetActive(true); _effects.SetFrame(element, t, false, ReducedMotion); }
            float wave = ReducedMotion ? 0 : Mathf.Sin(Mathf.SmoothStep(0f, 1f, t) * Mathf.PI);
            if (_portrait != null) _portrait.rectTransform.localScale = Vector3.one * (1f + wave * .075f);
            if (_flash != null) _flash.color = new Color(1f, .94f, .74f,
                ReducedMotion || AevarethUiPreferences.ReducedFlash ? 0 : wave * .09f);
        }
        private IEnumerator PlayEvolution(MapElement element)
        {
            int index = (int)element;
            var cue = index >= 0 && index < _evolutionSounds.Length ? _evolutionSounds[index] : null;
            float duration = ReducedMotion ? .6f : Mathf.Max(.1f, _evolutionTransitionSeconds);
            float reveal = EvolutionRevealMoment;
            float chargeAt = !ReducedMotion && _evolutionChargeSound != null && _evolutionChargeSound.length <= duration * reveal
                ? reveal - _evolutionChargeSound.length / duration : 1f;
            bool released = false;
            yield return Wait(duration, t =>
            {
                EvolutionFrame(element, t);
                if (t >= chargeAt && t < reveal)
                {
                    Play(_evolutionChargeSound, .23f);
                    chargeAt = 1f;
                }
                if (released || t < reveal || t >= 1f) return;
                released = true;
                Play(cue != null ? cue : _levelSound, .32f);
            });
        }

        private void EvolutionFrame(MapElement element, float t)
        {
            CelebrationProgress = t;
            float reveal = EvolutionRevealMoment;
            bool still = ReducedMotion;
            if (_effects != null)
            {
                _effects.gameObject.SetActive(true);
                _effects.SetFrame(element, t, true, still, reveal);
            }

            float blend = ProgressionCelebrationGraphic.Ease(t, reveal - .18f, reveal + .18f);
            float charge = ProgressionCelebrationGraphic.Ease(t, .04f, reveal) * (1f - blend);
            float release = ProgressionCelebrationGraphic.Ease(t, reveal - .08f, reveal + .11f) *
                (1f - ProgressionCelebrationGraphic.Ease(t, reveal + .17f, 1f));
            bool calmFlash = still || AevarethUiPreferences.ReducedFlash;
            Color elemental = MapElementGraphic.ElementColor(element);
            if (_portrait != null)
            {
                Color tint = Color.Lerp(Color.white, elemental, calmFlash ? 0f : charge * .3f);
                tint.a = 1f - blend;
                _portrait.color = tint;
                _portrait.rectTransform.localScale = Vector3.one * (still ? 1f : 1f + charge * .09f);
            }
            if (_afterPortrait != null)
            {
                Color tint = Color.Lerp(Color.white, elemental, calmFlash ? 0f : release * .2f);
                tint.a = blend;
                _afterPortrait.color = tint;
                _afterPortrait.rectTransform.localScale = Vector3.one *
                    (still ? 1f : Mathf.Lerp(.94f, 1f, blend) + release * .035f);
            }
            if (_flash != null) _flash.color = new Color(1f, .94f, .74f, calmFlash ? 0f : release * .065f);
        }
        private void ResetTransient()
        {
            RememberFloatOrigin();
            if (_scalesReady)
            {
                if (_skills != null) _skills.rectTransform.localScale = _skillsScale;
                if (_stageLabel != null) _stageLabel.rectTransform.localScale = _stageScale;
            }
            if (_portrait != null) { _portrait.color = Color.white; _portrait.rectTransform.localScale = Vector3.one; }
            if (_afterPortrait != null) { _afterPortrait.color = Color.white; _afterPortrait.rectTransform.localScale = Vector3.one; _afterPortrait.gameObject.SetActive(false); }
            if (_effects != null) _effects.gameObject.SetActive(false);
            HideSkillLoadout();
            if (_skillRevealRoot != null) _skillRevealRoot.SetActive(false);
            if (_skillElementType != null) _skillElementType.text = string.Empty;
            if (_skillRoleIcon != null) _skillRoleIcon.gameObject.SetActive(false);
            if (_flash != null) _flash.color = Color.clear;
            if (_floatingExp != null) { _floatingExp.text = string.Empty; _floatingExp.rectTransform.anchoredPosition = _floatOrigin; }
            if (_audio != null) _audio.Stop();
        }
        private void RememberFloatOrigin()
        {
            // Builders wire serialized references after AddComponent has already enabled us.
            // Capture the authored placement before any cleanup, never an animated offset.
            if (_floatOriginReady || _floatingExp == null) return;
            _floatOrigin = _floatingExp.rectTransform.anchoredPosition;
            _floatOriginReady = true;
        }
        private void Play(AudioClip clip, float volume)
        {
            float gain = AevarethUiPreferences.UiVolume;
            // A skipped sequence stays silent instead of firing every remaining cue in one frame.
            if (_audio != null && clip != null && gain > 0f && !AevarethUiPreferences.Muted && !_fastForward)
                _audio.PlayOneShot(clip, volume * gain);
        }
        private static void Set(Text text, string value) { if (text != null) text.text = value; }
        private void Art(Image image, Sprite sprite)
        {
            if (image == null) return;
            image.sprite = sprite; image.enabled = sprite != null; image.preserveAspect = true; image.color = Color.white;
            FitPortrait(image);
        }

        private void FitPortrait(Image image)
        {
            if (image == null || image.sprite == null) return;
            Rect slot = image == _afterPortrait ? _afterPortraitSlot.Resolve(image.rectTransform) : _portraitSlot.Resolve(image.rectTransform);
            MonsterSilhouetteLayout.FitInRect(image, image.sprite, new Rect(0, 0, 1, 1), slot, MonsterSizeContext.Progression);
        }

        private void OnRectTransformDimensionsChange()
        {
            FitPortrait(_portrait);
            FitPortrait(_afterPortrait);
        }

        /// <summary>Editor/test sample of one phase. It never touches a session, so it cannot award or acknowledge anything.</summary>
        /// <param name="loadout">Optional equipped skills shown in the four slots of an unlock card.</param>
        public void Preview(MonsterProgressionRecord record, ProgressionPhase phase, float progress,
            IReadOnlyList<BattleSkill> loadout = null)
        {
            Present(new[] {record}, false);
            if (phase == ProgressionPhase.Summary) return;
            CurrentIndex=0; DisplayedStage=record.InitialStage;
            Set(_participantRibbon,Ribbon(false));
            int experience=Mathf.RoundToInt(Mathf.Lerp(record.BeforeExperience, record.AfterExperience, progress));
            SetExp(experience,MonsterGrowth.LevelFromExperience(experience),false);
            Art(_portrait, record.BeforePortrait);
            SetPhase(phase, phase == ProgressionPhase.EvolutionComplete ? "Evolution Complete!" : phase == ProgressionPhase.Evolution ? "Your monster is evolving!" :
                phase == ProgressionPhase.LevelUp ? "LEVEL UP!" : phase == ProgressionPhase.SkillChoice ? "CHOOSE A SKILL SLOT" :
                IsSkillPhase(phase) ? "NEW SKILL UNLOCKED!" : "EXPERIENCE GAINED");
            if (phase == ProgressionPhase.EvolutionComplete)
            {
                DisplayedStage = record.FinalStage;
                SetExp(record.AfterExperience, record.FinalLevel, true);
                Art(_portrait, record.AfterPortrait);
                StageLabel();
                if (record.Evolutions.Count > 0)
                {
                    var evolution = record.Evolutions[record.Evolutions.Count - 1];
                    Set(_skills, AutomaticGains(evolution.BeforeStats, evolution.AfterStats));
                }
            }
            else if (phase == ProgressionPhase.Evolution) { Art(_afterPortrait,record.AfterPortrait); if(_afterPortrait!=null)_afterPortrait.gameObject.SetActive(true); EvolutionFrame(record.Element,progress); }
            else if (phase == ProgressionPhase.LevelUp)
            {
                if (record.Levels.Count > 0)
                {
                    var level = record.Levels[0];
                    Set(_skills, AutomaticGains(level.BeforeStats, level.AfterStats));
                }
                CelebrateLevel(record.Element, progress);
            }
            else if (IsSkillPhase(phase))
            {
                if (record.NewSkills.Count > 0)
                {
                    _unlockSkill = record.NewSkills[0];
                    Set(_skills, _unlockSkill.DisplayName);
                    Set(_incomingSkillName, _unlockSkill.DisplayName);
                    ShowUnlockedSkillDetail(_unlockSkill, record.FinalLevel);
                    ShowSkillLoadout(phase == ProgressionPhase.SkillChoice);
                    for (int i = 0; loadout != null && i < loadout.Count && i < _visibleLoadout.Length; i++)
                    { _visibleLoadout[i] = loadout[i]; SetSlotLabel(i, loadout[i]); }
                    bool full = loadout != null && loadout.Count >= 4 && loadout[3] != null;
                    int free = full ? -1 : loadout == null ? 0 : Math.Max(0, Math.Min(3, loadout.Count));
                    Set(_loadoutPrompt, phase == ProgressionPhase.SkillChoice ? "Tap a skill to replace it for free, or Skip to keep this loadout." :
                        full ? (phase == ProgressionPhase.SkillLearned ? "Kept your loadout. Learn it later with a Skill Memory Tome." : "All four skill slots are equipped.") :
                        progress < _slotLandingMoment && phase == ProgressionPhase.SkillUnlocked ? "Learning " + _unlockSkill.DisplayName + "…" : "Equipped in slot " + (free + 1));
                    if (!full && (phase == ProgressionPhase.SkillLearned || progress >= _slotLandingMoment)) SetSlotLabel(free, _unlockSkill);
                }
                if (phase == ProgressionPhase.SkillUnlocked) SkillUnlockFrame(_unlockSkill?.Element ?? record.Element,progress);
            }
        }
    }
}
