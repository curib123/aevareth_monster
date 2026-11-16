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
    public enum ProgressionPhase { Hidden, Experience, LevelUp, SkillUnlocked, Evolution, EvolutionComplete, Summary }

    /// <summary>Plays committed receipts only. No reward, allocation, learning or save operations live here.</summary>
    public sealed class ProgressionSequenceController : MonoBehaviour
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
        [SerializeField, Min(.1f), Tooltip("Seconds each newly unlocked skill is revealed.")] private float _skillUnlockSeconds = .85f;
        [SerializeField, Min(.05f), Tooltip("Seconds the phase banner takes to pop in when the phase changes.")] private float _phasePopSeconds = .45f;
        private readonly List<MonsterProgressionRecord> _records = new List<MonsterProgressionRecord>();
        private bool _advanceRequested;
        private Vector2 _floatOrigin;
        private bool _floatOriginReady;
        private float _phaseStart = float.NegativeInfinity;
        private Vector3 _phaseScale = Vector3.one, _skillsScale = Vector3.one, _stageScale = Vector3.one;
        private bool _scalesReady;
        private MonsterArtworkSlot _portraitSlot, _afterPortraitSlot;
        public ProgressionPhase Phase { get; private set; }
        public int DisplayedExperience { get; private set; }
        public int DisplayedLevel { get; private set; }
        public int DisplayedStage { get; private set; }
        public int CurrentIndex { get; private set; }
        public int ParticipantCount => _records.Count;
        public float CelebrationProgress { get; private set; }
        /// <summary>Banner scale factor for the current phase: eases in with a small overshoot, then rests at 1.</summary>
        public float CuePop => ReducedMotion || !IsPlaying ? 1f :
            Mathf.LerpUnclamped(.55f, 1f, EaseOutBack(Mathf.Clamp01((Time.unscaledTime - _phaseStart) / Mathf.Max(.05f, _phasePopSeconds))));
        public MapElement DisplayedElement => Current != null ? Current.Element : default;
        public string DisplayedSkills => _skills != null ? _skills.text : string.Empty;
        // Other authored views can mirror the existing transition without running a second sequence.
        public Sprite DisplayedPortrait => _portrait != null ? _portrait.sprite : null;
        public Sprite TransitionPortrait => _afterPortrait != null && _afterPortrait.gameObject.activeSelf ? _afterPortrait.sprite : null;
        public float PortraitOpacity => _portrait != null ? _portrait.color.a : 1f;
        public float TransitionOpacity => TransitionPortrait != null ? _afterPortrait.color.a : 0f;
        public float PortraitScale => _portrait != null ? _portrait.rectTransform.localScale.x : 1f;
        public float TransitionScale => TransitionPortrait != null ? _afterPortrait.rectTransform.localScale.x : 1f;
        public Selectable CompletionFocus { private get; set; }
        public bool IsPlaying => Phase != ProgressionPhase.Hidden && Phase != ProgressionPhase.Summary;
        public bool ReducedMotion => AevarethUiPreferences.ReducedMotion;
        private MonsterProgressionRecord Current => _records.Count > 0 ? _records[Mathf.Clamp(CurrentIndex, 0, _records.Count - 1)] : null;

        private void OnEnable()
        {
            if (_advance != null) _advance.onClick.AddListener(Advance);
            RememberFloatOrigin();
        }
        private void OnDisable()
        {
            if (_advance != null) _advance.onClick.RemoveListener(Advance);
            StopAllCoroutines();
            ResetTransient();
            if (_records.Count > 0) ShowSummary();
            else Phase = ProgressionPhase.Hidden;
        }
        private void Update()
        {
            if (_phaseLabel != null && _scalesReady)
                _phaseLabel.rectTransform.localScale = _phaseScale * (Phase == ProgressionPhase.Hidden || Phase == ProgressionPhase.Experience || Phase == ProgressionPhase.Summary ? 1f : CuePop);
            if (_portrait != null && Phase != ProgressionPhase.Hidden && Phase != ProgressionPhase.LevelUp &&
                Phase != ProgressionPhase.SkillUnlocked && Phase != ProgressionPhase.Evolution)
                _portrait.rectTransform.localScale = Vector3.one * MonsterIdleMotion.SampleScale(Time.unscaledTime, 1.6f / (2f * Mathf.PI), .008f, 0f, ReducedMotion).y;
            if (!IsPlaying || Phase == ProgressionPhase.SkillUnlocked || EventSystem.current == null) return;
            var input = EventSystem.current.currentInputModule as InputSystemUIInputModule;
            if (input != null && input.cancel?.action != null && input.cancel.action.WasPerformedThisFrame()) SkipAnimation();
        }

        public void Present(IReadOnlyList<MonsterProgressionRecord> records, bool animate = true)
        {
            StopAllCoroutines(); ResetTransient(); _records.Clear();
            var included = new HashSet<string>(StringComparer.Ordinal);
            if (records != null)
                foreach (MonsterProgressionRecord record in records)
                    if (record != null && included.Add(record.MonsterId)) _records.Add(record);
            if (_records.Count == 0) { Hide(); return; }
            gameObject.SetActive(true);
            EnableCharts();
            if (!animate || !Application.isPlaying || !isActiveAndEnabled) { ShowSummary(); return; }
            StartCoroutine(PlayQueue());
        }
        public void Hide()
        {
            StopAllCoroutines(); _records.Clear(); ResetTransient(); Phase = ProgressionPhase.Hidden;
            if (_phaseLabel != null) AevarethUiSkin.SetOutcomeOrnament(_phaseLabel.transform, null);
            gameObject.SetActive(false);
        }
        public void SkipAnimation()
        {
            StopAllCoroutines(); ResetTransient();
            if (_records.Count > 0) ShowSummary();
        }
        public void Continue() { if (Phase == ProgressionPhase.EvolutionComplete) _advanceRequested = true; }
        private void Advance() { if (Phase == ProgressionPhase.EvolutionComplete) Continue(); else SkipAnimation(); }

        private IEnumerator PlayQueue()
        {
            for (CurrentIndex = 0; CurrentIndex < _records.Count; CurrentIndex++)
            {
                MonsterProgressionRecord record = Current;
                ResetTransient();
                Set(_participantRibbon, Ribbon(false)); Set(_monsterName, record.DisplayName);
                DisplayedStage = record.InitialStage; StageLabel();
                Art(_portrait, record.BeforePortrait);
                Set(_growthSummary, SummaryText(record)); Set(_skills, string.Empty);
                SetExp(record.BeforeExperience, record.BeforeLevel, false);
                SetPhase(ProgressionPhase.Experience, "+" + record.EarnedExperience + " EXP");
                Set(_floatingExp, "+" + record.EarnedExperience + " EXP");
                yield return Wait(.4f, t =>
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
                    yield return Wait(Mathf.Clamp(1.3f / (record.Levels.Count + 1), .06f, .65f), t =>
                        SetExp(Mathf.RoundToInt(Mathf.Lerp(start, end, Mathf.SmoothStep(0, 1, t))), level, false));
                    SetExp(end, level, false);
                    cursor = end;
                    if (end != boundary || stepIndex >= record.Levels.Count) continue;
                    yield return null; // The completed bar is visible before the next level resets it.
                    ProgressionLevelStep step = record.Levels[stepIndex++];
                    DisplayedLevel = step.Level;
                    StageLabel();
                    Set(_growthSummary, LevelText(record, step));
                    SetPhase(ProgressionPhase.LevelUp, "LEVEL UP!  Lv. " + step.BeforeLevel + " → " + step.Level);
                    Set(_skills, "+" + step.PointsEarned + " manual stat point" + (step.PointsEarned == 1 ? "" : "s"));
                    Play(_levelSound, .22f);
                    float levelDuration = Mathf.Max(.1f, _levelCelebrationSeconds);
                    yield return Wait(Mathf.Clamp(levelDuration / Math.Max(1, record.Levels.Count), .1f, levelDuration),
                        t => Celebrate(record.Element, t, false));
                    ResetTransient();
                    if (step.NewSkills.Count > 0)
                    {
                        SetPhase(ProgressionPhase.SkillUnlocked, step.NewSkills.Count == 1 ? "NEW SKILL UNLOCKED!" : "NEW SKILLS UNLOCKED!");
                        Play(_skillSound != null ? _skillSound : _levelSound, .26f);
                        float each = Mathf.Max(.1f, _skillUnlockSeconds);
                        foreach (BattleSkill unlocked in step.NewSkills)
                        {
                            Set(_skills, unlocked.DisplayName);
                            ShowUnlockedSkillDetail(unlocked);
                            yield return Wait(each, t => SkillUnlockFrame(record.Element, t));
                        }
                        Set(_skills, SkillNames(step.NewSkills));
                        yield return Wait(.35f);
                        ResetTransient();
                    }
                }
                SetExp(record.AfterExperience, record.FinalLevel, true);
                Set(_growthSummary, SummaryText(record));
                foreach (ProgressionEvolutionStep evolution in record.Evolutions)
                {
                    DisplayedStage = evolution.BeforeStage; StageLabel();
                    Art(_portrait, evolution.BeforePortrait);
                    Art(_afterPortrait, evolution.AfterPortrait);
                    if (_afterPortrait != null) _afterPortrait.gameObject.SetActive(true);
                    SetPhase(ProgressionPhase.Evolution, "Your monster is evolving!");
                    Set(_skills, Elements.DisplayName(record.Element) + " essence awakens · Stage " + evolution.BeforeStage + " → " + evolution.Stage);
                    int element = (int)record.Element;
                    Play(element >= 0 && element < _evolutionSounds.Length ? _evolutionSounds[element] : _levelSound, .32f);
                    yield return Wait(ReducedMotion ? .6f : Mathf.Max(.1f, _evolutionTransitionSeconds), t => EvolutionFrame(record.Element, t));
                    ResetTransient();
                    DisplayedStage = evolution.Stage; StageLabel();
                    Art(_portrait, evolution.AfterPortrait);
                    SetPhase(ProgressionPhase.EvolutionComplete, "Evolution Complete!");
                    Set(_skills, record.DisplayName + " · " + StageName(evolution.Stage) + "\nForm bonus: 5 points · " + record.FreeStatPoints + " total available");
                    _advanceRequested = false;
                    if (_advance != null && _advance.IsInteractable() && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(_advance.gameObject);
                    while (!_advanceRequested) yield return null;
                }
                Set(_skills, record.NewSkills.Count > 0 ? "Learned: " + SkillNames(record.NewSkills) : "Your learned skills and equipment are preserved.");
                if (CurrentIndex + 1 < _records.Count) yield return Wait(.45f);
            }
            ShowSummary();
        }

        private IEnumerator Wait(float duration, Action<float> frame = null)
        {
            float elapsed = 0;
            while (elapsed < duration)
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
            // Receipts drive these phases. The existing level/evolution audio and
            // animation remain their single owner; no duplicate cue is added here.
            if (_phaseLabel != null) AevarethUiSkin.SetOutcomeOrnament(_phaseLabel.transform,
                phase == ProgressionPhase.LevelUp ? "ornament_levelup" :
                phase == ProgressionPhase.Evolution || phase == ProgressionPhase.EvolutionComplete ? "ornament_evolution" :
                phase == ProgressionPhase.SkillUnlocked ? "ornament_reward" : null);
            if (_advance == null) return;
            // The skill reveal is non-skippable: no skip button, and Update() also ignores the cancel action for it.
            bool skippable = IsPlaying && phase != ProgressionPhase.SkillUnlocked;
            _advance.gameObject.SetActive(skippable);
            _advance.interactable = skippable;
            Set(_advance.GetComponentInChildren<Text>(), phase == ProgressionPhase.EvolutionComplete ? "CONTINUE" : "SKIP ANIMATION");
        }
        private void EnableCharts()
        {
            if (_growthSummary != null) _growthSummary.gameObject.SetActive(true);
            if (_growthProgress != null) _growthProgress.gameObject.SetActive(true);
            if (_growthFill != null && _growthFill.parent != null) _growthFill.parent.gameObject.SetActive(true);
        }
        private void ShowSummary()
        {
            CurrentIndex = _records.Count - 1;
            MonsterProgressionRecord record = Current;
            if (record == null) return;
            EnableCharts(); ResetTransient();
            DisplayedStage = record.FinalStage; StageLabel();
            Art(_portrait, record.AfterPortrait); Set(_monsterName, record.DisplayName);
            SetExp(record.AfterExperience, record.FinalLevel, true);
            Set(_growthSummary, SummaryText(record)); Set(_participantRibbon, Ribbon(true));
            Set(_skills, record.NewSkills.Count > 0 ? "Learned: " + SkillNames(record.NewSkills) : "Allocate available points from Companions.");
            SetPhase(ProgressionPhase.Summary, "PROGRESSION COMPLETE");
            if (CompletionFocus != null && CompletionFocus.isActiveAndEnabled && CompletionFocus.IsInteractable() && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(CompletionFocus.gameObject);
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
        private void StageLabel() => Set(_stageLabel, StageName(DisplayedStage) + "  ·  Lv. " + DisplayedLevel);
        private static string StageName(int stage) => stage == 5 ? "Stage 5 · Essence" : "Stage " + stage;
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
                : record.Levels.Count > 0 ? "LEVEL UP!" : "JOURNEY GROWTH";
            // The old XP summary remains a useful accessible text equivalent to the animated panel.
            return record.DisplayName + " +" + record.EarnedExperience + " XP · Lv. " + record.BeforeLevel + " → " + record.FinalLevel +
                "\n" + growth + " · HP " + b.MaxHp + " (+" + (b.MaxHp-a.MaxHp) + ") · OFF " + b.Offence + " (+" + (b.Offence-a.Offence) + ")" +
                "\nDEF " + b.Defence + " (+" + (b.Defence-a.Defence) + ") · CRIT " + (b.CriticalChance*100).ToString("0.#") + "%" +
                "\n+" + record.PointsEarned + " stat point" + (record.PointsEarned==1?"":"s") + " earned · " + record.FreeStatPoints + " available";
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

        /// <summary>Icon, element and type for the skill currently revealing, mirroring SkillCardPanel's own composition.</summary>
        private void ShowUnlockedSkillDetail(BattleSkill skill)
        {
            if (_skillRevealRoot != null) _skillRevealRoot.SetActive(skill != null);
            if (_skillArt != null) _skillArt.Show(skill);
            if (_skillElementType != null) _skillElementType.text = skill != null ? Elements.DisplayName(skill.Element) + " · " + skill.Type : string.Empty;
            if (_skillRoleIcon != null) { _skillRoleIcon.gameObject.SetActive(skill != null); if (skill != null) _skillRoleIcon.SetRole(skill.Role); }
        }

        /// <summary>One unlocked skill: elemental sparkle ring, a gold glow and the skill name popping in.</summary>
        private void SkillUnlockFrame(MapElement element, float t)
        {
            CelebrationProgress = t;
            if (_effects != null) { _effects.gameObject.SetActive(true); _effects.SetFrame(element, t, false, ReducedMotion); }
            float wave = ReducedMotion ? 0f : Mathf.Sin(Mathf.SmoothStep(0f, 1f, t) * Mathf.PI);
            float pop = ReducedMotion ? 1f : Mathf.LerpUnclamped(.6f, 1f, EaseOutBack(Mathf.Clamp01(t / .4f)));
            if (_skills != null) _skills.rectTransform.localScale = _skillsScale * pop;
            if (_portrait != null) _portrait.rectTransform.localScale = Vector3.one * (1f + wave * .035f);
            if (_flash != null) _flash.color = new Color(1f, .9f, .6f,
                ReducedMotion || AevarethUiPreferences.ReducedFlash ? 0f : wave * .07f);
        }

        private void Celebrate(MapElement element, float t, bool evolution)
        {
            CelebrationProgress = t;
            if (!evolution && _stageLabel != null && !ReducedMotion)
                _stageLabel.rectTransform.localScale = _stageScale * (1f + Mathf.Sin(Mathf.Clamp01(t / .5f) * Mathf.PI) * .22f);
            if (_effects != null) { _effects.gameObject.SetActive(true); _effects.SetFrame(element, t, evolution, ReducedMotion); }
            float wave = ReducedMotion ? 0 : Mathf.Sin(Mathf.SmoothStep(0f, 1f, t) * Mathf.PI);
            if (_portrait != null) _portrait.rectTransform.localScale = Vector3.one * (1f + wave * (evolution ? .045f : .075f));
            if (_flash != null) _flash.color = new Color(1f, .94f, .74f,
                ReducedMotion || AevarethUiPreferences.ReducedFlash ? 0 : wave * (evolution ? .045f : .09f));
        }
        private void EvolutionFrame(MapElement element, float t)
        {
            Celebrate(element, t, true);
            float blend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, .76f, t));
            if (_portrait != null) _portrait.color = Color.Lerp(Color.white, new Color(1,1,1,0), blend);
            if (_afterPortrait != null)
            {
                _afterPortrait.color = new Color(1,1,1,blend);
                float reveal = ReducedMotion ? 1f : Mathf.Lerp(.92f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, .95f, t)));
                _afterPortrait.rectTransform.localScale = Vector3.one * reveal;
            }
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
        { if (_audio != null && clip != null && !AevarethUiPreferences.Muted) _audio.PlayOneShot(clip, volume); }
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

        public void Preview(MonsterProgressionRecord record, ProgressionPhase phase, float progress)
        {
            Present(new[] {record}, false);
            if (phase == ProgressionPhase.Summary) return;
            CurrentIndex=0; DisplayedStage=record.InitialStage;
            Set(_participantRibbon,Ribbon(false));
            int experience=Mathf.RoundToInt(Mathf.Lerp(record.BeforeExperience, record.AfterExperience, progress));
            SetExp(experience,MonsterGrowth.LevelFromExperience(experience),false);
            Art(_portrait, record.BeforePortrait);
            SetPhase(phase, phase == ProgressionPhase.EvolutionComplete ? "Evolution Complete!" : phase == ProgressionPhase.Evolution ? "Your monster is evolving!" : phase == ProgressionPhase.LevelUp ? "LEVEL UP!" : phase == ProgressionPhase.SkillUnlocked ? "NEW SKILL UNLOCKED!" : "EXPERIENCE GAINED");
            if (phase == ProgressionPhase.EvolutionComplete) { DisplayedStage=record.FinalStage; SetExp(record.AfterExperience,record.FinalLevel,true); Art(_portrait,record.AfterPortrait); StageLabel(); Set(_skills,record.DisplayName+" · "+StageName(record.FinalStage)+"\nForm bonus included in "+record.FreeStatPoints+" available points"); }
            else if (phase == ProgressionPhase.Evolution) { Art(_afterPortrait,record.AfterPortrait); if(_afterPortrait!=null)_afterPortrait.gameObject.SetActive(true); EvolutionFrame(record.Element,progress); }
            else if (phase == ProgressionPhase.LevelUp) Celebrate(record.Element,progress,false);
            else if (phase == ProgressionPhase.SkillUnlocked)
            {
                if (record.NewSkills.Count > 0) { Set(_skills, record.NewSkills[0].DisplayName); ShowUnlockedSkillDetail(record.NewSkills[0]); }
                SkillUnlockFrame(record.Element,progress);
            }
        }
    }
}
