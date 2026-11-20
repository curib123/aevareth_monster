using System;
using System.Collections;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Aevareth.UI
{
    public sealed partial class BattleScreen
    {
        [Header("Battle result modal")]
        [SerializeField] private GameObject _resultCard, _resultProgressionBackdrop;
        [SerializeField] private Image _resultTitleArtwork, _resultElementBackground;
        [SerializeField] private Color _resultVictoryColor = new Color(.55f, .36f, .07f), _resultDefeatColor = new Color(.65f, .27f, .17f);
        [SerializeField] private Text _resultFallbackTitle;
        [SerializeField] private RectTransform _resultArtViewport;
        [SerializeField] private Image _resultMonsterArt, _resultEvolutionArt;
        [SerializeField] private Text _resultCurrentLevel, _resultNextLevel, _resultProgressionCue;
        [SerializeField] private RectTransform _resultExperienceFill;
        [SerializeField] private CanvasGroup _resultProgressionGroup;
        [SerializeField] private ProgressionCelebrationGraphic _resultCelebration;
        [SerializeField, Min(.1f)] private float _resultLevelPulseSeconds = .8f;
        private Color _resultPortraitColor, _resultEvolutionColor;
        private Vector3 _resultPortraitScale, _resultEvolutionScale, _resultLevelScale, _resultCueScale = Vector3.one;
        private bool _resultMotionCaptured;
        [SerializeField] private CommerceUiTheme _resultArtTheme;
        [SerializeField, Range(.1f, 1f)] private float _resultMonsterFit = .9f;
        [SerializeField] private Text _resultMonsterName, _resultPoints;
        [SerializeField] private Text[] _resultStatValues = Array.Empty<Text>();
        [SerializeField] private Button[] _resultStatButtons = Array.Empty<Button>();
        [Header("Victory progression")]
        [SerializeField, Tooltip("Row of fighter chips showing each participant's own EXP share.")] private GameObject _resultFighterStrip;
        [SerializeField, Tooltip("Authored chips in party order; one per possible participant.")]
        private ProgressionFighterChip[] _resultFighterChips = Array.Empty<ProgressionFighterChip>();
        [SerializeField, Range(.5f, 1f), Tooltip("Scale the switching fighter's artwork grows from.")] private float _resultSwitchScale = .9f;
        private MonsterDefinition _resultDisplayedMonster;
        private int _resultAnimatedStatsLevel;
        private Color _resultNameColor = Color.white;

        private void ShowResultPanel()
        {
            if (_resultPanel == null) return;
            _resultPanel.SetActive(true);
            _resultPanel.transform.SetAsLastSibling();
        }

        [Header("Wild capture result")]
        [SerializeField] private GameObject _captureResultCard;
        [SerializeField] private Image _captureResultBackground, _captureResultMonster, _captureResultPrism;
        [SerializeField] private RectTransform _captureResultArtViewport, _captureReturnFill;
        [SerializeField] private Text _captureResultMonsterName, _captureResultPrismName;
        [SerializeField, Min(1f)] private float _captureAutoReturnSeconds = 4f;
        [SerializeField, Range(.1f, 1f)] private float _captureMonsterFit = .72f;
        private ItemDefinition _captureUsedPrism;
        private Coroutine _captureReturnSequence;

        private void BindResultStats(bool bind)
        {
            UnityAction[] actions = { AllocateOffence, AllocateDefence, AllocateHp, AllocateCritical };
            for (int i = 0; i < actions.Length && i < _resultStatButtons.Length; i++)
            {
                var button = _resultStatButtons[i];
                if (button == null) continue;
                button.onClick.RemoveListener(actions[i]);
                if (bind) button.onClick.AddListener(actions[i]);
            }
        }

        private void AllocateOffence() => AllocateResultStat(MonsterStat.Offence);
        private void AllocateDefence() => AllocateResultStat(MonsterStat.Defence);
        private void AllocateHp() => AllocateResultStat(MonsterStat.Hp);
        private void AllocateCritical() => AllocateResultStat(MonsterStat.Critical);

        private void AllocateResultStat(MonsterStat stat)
        {
            var monster = _resultDisplayedMonster != null ? _resultDisplayedMonster : _playerMonster;
            if (!_resolved || _saveFailed || _loading || _resultRequiresProgression || _world == null || monster == null ||
                _battle == null || !_battle.IsOver || AppRoot.Instance == null) return;
            if (!_world.TryAllocateStat(monster.Id, stat, AppRoot.Instance.Profile.StarterId, _monsters))
            {
                SetResultNotice(_world.LastError);
                return;
            }
            SetResultNotice(LegendaryRetryNotice);
            RefreshResultStats(_progressionController != null && _progressionController.IsPlaying
                ? _progressionController.DisplayedLevel : (int?)null);
        }

        private void RefreshResultModal()
        {
            if (_resultCard == null) return;
            _resultCard.SetActive(true);
            bool victory = _battle != null && _battle.Victory;
            bool defeat = _battle != null && !_battle.Victory && _battle.PlayerHp <= 0;
            if (!victory || _resultDisplayedMonster == null) _resultDisplayedMonster = _playerMonster;
            var resultMonster = _resultDisplayedMonster;
            BindResultOutcome(victory, defeat);
            if (resultMonster != null && _world != null)
            {
                int level = _world.Progress.GetMonsterLevel(resultMonster.Id);
                SetText(_resultMonsterName, resultMonster.DisplayName);
                SetResultExperience(_world.Progress.GetMonsterExperience(resultMonster.Id), level);
                if (_resultMonsterArt != null)
                {
                    _resultMonsterArt.sprite = defeat ? resultMonster.GetBackForLevel(level) : resultMonster.GetFrontForLevel(level);
                    _resultMonsterArt.enabled = _resultMonsterArt.sprite != null;
                    FitResultMonsterArt();
                }
                RefreshResultStats();
            }
            RefreshResultFighters(victory);
            if (resultMonster == null || _world == null)
            {
                SetText(_resultMonsterName, string.Empty);
                SetText(_resultCurrentLevel, string.Empty);
                SetText(_resultNextLevel, string.Empty);
                SetText(_resultPoints, "0");
                if (_resultMonsterArt != null) _resultMonsterArt.enabled = false;
                foreach (var button in _resultStatButtons) if (button != null) button.interactable = false;
            }
            SetResultNotice(_saveFailed ? "Progress could not be saved. Use the button below to retry." :
                _battle != null && _battle.Captured ? _encounter.Enemy.DisplayName + " joined your collection." :
                defeat ? "Return Home to recover." :
                _battle == null ? _resultDescription?.text ?? string.Empty : LegendaryRetryNotice);
        }

        private string LegendaryRetryNotice => _battle?.Victory == true && _encounter != null &&
            _world.Progress.IsLegendaryDepleted(_encounter.Map.Id, _encounter.Node.Id)
                ? "Leave this world and return to its refuge for another chance to capture it."
                : string.Empty;

        private void StopCaptureResult()
        {
            if (_captureReturnSequence != null) StopCoroutine(_captureReturnSequence);
            _captureReturnSequence = null;
            if (_captureResultCard != null) _captureResultCard.SetActive(false);
        }

        private void PresentCaptureResult()
        {
            if (!Application.isPlaying || !isActiveAndEnabled || _loading || _saveFailed || !_resolved ||
                _battle == null || !_battle.Captured || _encounter == null || _encounter.Enemy == null || _captureResultCard == null) return;
            StopCaptureResult();
            if (_resultCard != null) _resultCard.SetActive(false);
            _captureResultCard.SetActive(true);
            BindCaptureResult(_encounter.Enemy, _battle.EnemyLevel, _captureUsedPrism);
            Canvas.ForceUpdateCanvases();
            FitMonsterArt(_captureResultMonster, _captureResultArtViewport, _captureMonsterFit);
            _captureReturnSequence = StartCoroutine(ReturnAfterCapture());
        }

        private void BindCaptureResult(MonsterDefinition monster, int level, ItemDefinition prism)
        {
            Sprite background = _resultArtTheme != null ? _resultArtTheme.Background((int)monster.Element) : null;
            if (background == null && _resultArtTheme != null) background = _resultArtTheme.Terrace;
            if (_captureResultBackground != null)
            { _captureResultBackground.sprite = background; _captureResultBackground.enabled = background != null; }
            if (_captureResultMonster != null)
            { _captureResultMonster.sprite = monster.GetFrontForLevel(level); _captureResultMonster.enabled = _captureResultMonster.sprite != null; }
            if (_captureResultPrism != null)
            { _captureResultPrism.sprite = prism?.Icon; _captureResultPrism.enabled = _captureResultPrism.sprite != null; }
            SetText(_captureResultMonsterName, monster.DisplayName.ToUpperInvariant());
            SetText(_captureResultPrismName, prism != null ? prism.DisplayName.ToUpperInvariant() + " USED" : "PRISM USED");
            SetCaptureReturnProgress(0f);
        }

        private void SetCaptureReturnProgress(float value)
        {
            if (_captureReturnFill != null) _captureReturnFill.anchorMax = new Vector2(Mathf.Clamp01(value), 1f);
        }

        private IEnumerator ReturnAfterCapture()
        {
            float elapsed = 0f, duration = Mathf.Max(1f, _captureAutoReturnSeconds);
            while (elapsed < duration)
            {
                SetCaptureReturnProgress(elapsed / duration);
                // A lesson explaining the new companion pauses the countdown rather than leaving mid-sentence.
                if (!TutorialHoldsResult) elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            SetCaptureReturnProgress(1f);
            _captureReturnSequence = null;
            if (!_resolved || _saveFailed || _loading) yield break;
            ReturnToMap();
            if (!_loading && isActiveAndEnabled)
            {
                // Keep the existing retry action visible if navigation cannot start.
                if (_captureResultCard != null) _captureResultCard.SetActive(false);
                if (_resultCard != null) _resultCard.SetActive(true);
                if (_returnButton != null) { _returnButton.gameObject.SetActive(true); _returnButton.interactable = true; }
            }
        }

        private void BindResultOutcome(bool victory, bool defeat)
        {
            if (_resultFallbackTitle == null) return;
            _resultFallbackTitle.gameObject.SetActive(true);
            _resultFallbackTitle.text = victory ? "VICTORY" : defeat ? "DEFEAT" :
                _battle == null ? "THE ROAD AWAITS" : "A SAFE RETREAT";
            _resultFallbackTitle.color = victory ? _resultVictoryColor : defeat ? _resultDefeatColor : CommerceUi.Ink;
        }

        private void SetResultNotice(string message)
        {
            if (_resultDescription == null) return;
            _resultDescription.text = message;
            _resultDescription.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }

        private void RefreshResultStats(int? animatedLevel = null)
        {
            var monster = _resultDisplayedMonster != null ? _resultDisplayedMonster : _playerMonster;
            if (_world == null || monster == null) return;
            var progress = _world.Progress;
            int level = animatedLevel ?? progress.GetMonsterLevel(monster.Id);
            MonsterStats stats = MonsterStats.For(monster, level, progress.GetAllocation(monster.Id));
            int points = progress.GetFreeStatPoints(monster, level);
            string[] values = { stats.Offence.ToString(), stats.Defence.ToString(), stats.MaxHp.ToString(),
                (stats.CriticalChance * 100f).ToString("0.#") + "%" };
            SetText(_resultPoints, points.ToString());
            for (int i = 0; i < values.Length; i++)
            {
                if (i < _resultStatValues.Length) SetText(_resultStatValues[i], values[i]);
                if (i < _resultStatButtons.Length && _resultStatButtons[i] != null)
                    _resultStatButtons[i].interactable = _resolved && !_saveFailed && !_loading && !_resultRequiresProgression && points > 0 &&
                        (i != (int)MonsterStat.Critical || stats.CriticalChance < .5f);
            }
        }

        private void SetResultExperience(int experience, int level)
        {
            bool cap = level >= MonsterGrowth.MaxLevel;
            int start = MonsterGrowth.ExperienceForLevel(level);
            int span = cap ? 0 : MonsterGrowth.ExperienceForLevel(level + 1) - start;
            SetText(_resultCurrentLevel, "Lv. " + level);
            SetText(_resultNextLevel, cap ? "MAX" : "Lv. " + (level + 1));
            if (_resultExperienceFill != null)
                _resultExperienceFill.anchorMax = new Vector2(cap ? 1f : Mathf.Clamp01((float)(experience - start) / Math.Max(1, span)), 1f);
        }

        private void CaptureResultMotion()
        {
            _resultAnimatedStatsLevel = 0;
            if (_resultMonsterArt != null) { _resultPortraitColor = _resultMonsterArt.color; _resultPortraitScale = _resultMonsterArt.rectTransform.localScale; }
            if (_resultEvolutionArt != null) { _resultEvolutionColor = _resultEvolutionArt.color; _resultEvolutionScale = _resultEvolutionArt.rectTransform.localScale; }
            if (_resultCurrentLevel != null) _resultLevelScale = _resultCurrentLevel.rectTransform.localScale;
            if (_resultProgressionCue != null) _resultCueScale = _resultProgressionCue.rectTransform.localScale;
            if (_resultMonsterName != null) _resultNameColor = _resultMonsterName.color;
            _resultMotionCaptured = true;
        }

        private void ResetResultMotion()
        {
            if (!_resultMotionCaptured) return;
            if (_resultMonsterArt != null) { _resultMonsterArt.color = _resultPortraitColor; _resultMonsterArt.rectTransform.localScale = _resultPortraitScale; }
            if (_resultEvolutionArt != null) { _resultEvolutionArt.color = _resultEvolutionColor; _resultEvolutionArt.rectTransform.localScale = _resultEvolutionScale; _resultEvolutionArt.enabled = false; }
            if (_resultCurrentLevel != null) _resultCurrentLevel.rectTransform.localScale = _resultLevelScale;
            SetText(_resultProgressionCue, string.Empty);
            if (_resultProgressionCue != null) _resultProgressionCue.rectTransform.localScale = _resultCueScale;
            if (_resultMonsterName != null) _resultMonsterName.color = _resultNameColor;
            if (_resultCelebration != null) _resultCelebration.gameObject.SetActive(false);
            _resultMotionCaptured = false;
        }

        private void UpdateResultProgression(float levelElapsed)
        {
            if (_progressionController == null) return;
            if (_resultProgressionGroup != null)
            {
                bool visible = _progressionController.IsModalVisible;
                _resultProgressionGroup.alpha = visible ? 1f : 0f;
                _resultProgressionGroup.interactable = visible;
                _resultProgressionGroup.blocksRaycasts = visible;
            }
            int index = _progressionController.CurrentIndex;
            int level = _progressionController.DisplayedLevel;
            if (_world != null && index >= 0 && index < _world.LastBattleProgression.Count)
            {
                string id = _world.LastBattleProgression[index].MonsterId;
                bool changed = false;
                if (_resultDisplayedMonster == null || _resultDisplayedMonster.Id != id)
                    foreach (var monster in _monsters)
                        if (monster != null && monster.Id == id)
                        {
                            _resultDisplayedMonster = monster;
                            SetText(_resultMonsterName, monster.DisplayName);
                            changed = true;
                            break;
                        }
                if (_resultDisplayedMonster != null && _resultDisplayedMonster.Id == id && (changed || _resultAnimatedStatsLevel != level))
                {
                    RefreshResultStats(level);
                    _resultAnimatedStatsLevel = level;
                }
            }
            SetResultExperience(_progressionController.DisplayedExperience, level);
            var phase = _progressionController.Phase;
            MonsterProgressionRecord current = _world != null && index >= 0 && index < _world.LastBattleProgression.Count
                ? _world.LastBattleProgression[index] : null;
            SetText(_resultProgressionCue, phase == ProgressionPhase.LevelUp ? "LEVEL UP!  Lv. " + level :
                phase == ProgressionPhase.Evolution ? "EVOLVING…" :
                phase == ProgressionPhase.EvolutionComplete ? "EVOLVED!  " + StageCaption(_progressionController.DisplayedStage) :
                ProgressionSequenceController.IsSkillPhase(phase) ? "NEW SKILL: " + _progressionController.DisplayedSkills :
                phase == ProgressionPhase.Experience && current != null ? "+" + current.EarnedExperience + " EXP" : string.Empty);
            if (_resultProgressionCue != null)
                _resultProgressionCue.rectTransform.localScale = _resultCueScale *
                    (string.IsNullOrEmpty(_resultProgressionCue.text) ? 1f : _progressionController.CuePop);
            if (_resultCelebration != null)
            {
                bool celebrating = phase == ProgressionPhase.LevelUp || phase == ProgressionPhase.SkillUnlocked || phase == ProgressionPhase.Evolution;
                _resultCelebration.gameObject.SetActive(celebrating);
                if (celebrating) _resultCelebration.SetFrame(_progressionController.DisplayedElement,
                    _progressionController.CelebrationProgress, phase == ProgressionPhase.Evolution,
                    _progressionController.ReducedMotion, _progressionController.EvolutionRevealMoment);
            }
            if (_resultCurrentLevel != null)
            {
                float pulse = phase == ProgressionPhase.LevelUp && !AevarethUiPreferences.ReducedMotion
                    ? Mathf.Sin(Mathf.Clamp01(levelElapsed / Mathf.Max(.1f, _resultLevelPulseSeconds)) * Mathf.PI) : 0f;
                _resultCurrentLevel.rectTransform.localScale = _resultLevelScale * (1f + pulse * .22f);
            }
            if (_resultMonsterArt != null && _progressionController.DisplayedPortrait != null)
            {
                if (_resultMonsterArt.sprite != _progressionController.DisplayedPortrait)
                { _resultMonsterArt.sprite = _progressionController.DisplayedPortrait; FitResultMonsterArt(_resultMonsterArt); }
                _resultMonsterArt.enabled = true;
                _resultMonsterArt.color = _resultPortraitColor * _progressionController.PortraitTint;
                _resultMonsterArt.rectTransform.localScale = _resultPortraitScale * _progressionController.PortraitScale;
            }
            if (_resultEvolutionArt != null)
            {
                Sprite next = _progressionController.TransitionPortrait;
                if (next != null && _resultEvolutionArt.sprite != next)
                { _resultEvolutionArt.sprite = next; FitResultMonsterArt(_resultEvolutionArt); }
                _resultEvolutionArt.enabled = next != null;
                _resultEvolutionArt.color = _resultEvolutionColor * _progressionController.TransitionTint;
                _resultEvolutionArt.rectTransform.localScale = _resultEvolutionScale * _progressionController.TransitionScale;
            }
            ApplyFighterSwitch(_progressionController.FighterSwitchProgress);
            RefreshResultFighters(true);
        }

        private static string StageCaption(int stage) => stage == 5 ? "Stage 5 · Essence" : "Stage " + stage;

        /// <summary>The next fighter's share eases in: its artwork grows into place and its name fades up.</summary>
        private void ApplyFighterSwitch(float progress)
        {
            if (AevarethUiPreferences.ReducedMotion) progress = 1f;
            float ease = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress));
            if (ease >= 1f) return;
            float scale = Mathf.Lerp(_resultSwitchScale, 1f, ease);
            if (_resultMonsterArt != null)
            {
                Color color = _resultMonsterArt.color; color.a *= ease; _resultMonsterArt.color = color;
                _resultMonsterArt.rectTransform.localScale *= scale;
            }
            if (_resultMonsterName != null)
            { Color color = _resultNameColor; color.a *= ease; _resultMonsterName.color = color; }
        }

        /// <summary>
        /// One chip per participant with its own EXP share. While the queue plays, finished fighters show their final
        /// level, the current one follows the animated bar and later ones wait at their starting level.
        /// </summary>
        private void RefreshResultFighters(bool victory)
        {
            var records = _world != null && _resolved && victory && _battle != null && _battle.Victory
                ? _world.LastBattleProgression : null;
#if UNITY_EDITOR
            if (_world == null && !Application.isPlaying) records = _previewResultRecords;
#endif
            int count = records?.Count ?? 0;
            if (_resultFighterStrip != null && _resultFighterStrip.activeSelf != count > 0) _resultFighterStrip.SetActive(count > 0);
            if (count > 0 && _resultMonsterName != null && _resultMotionCaptured && _progressionController != null &&
                _progressionController.FighterSwitchProgress >= 1f)
                _resultMonsterName.color = _resultNameColor;
            bool playing = _progressionController != null && _progressionController.IsPlaying;
            int index = playing ? _progressionController.CurrentIndex : -1;
#if UNITY_EDITOR
            if (_world == null && !Application.isPlaying && _previewResultRecords != null) index = _previewResultIndex;
#endif
            for (int i = 0; i < _resultFighterChips.Length; i++)
            {
                var chip = _resultFighterChips[i];
                if (chip == null) continue;
                bool used = i < count;
                if (chip.gameObject.activeSelf != used) chip.gameObject.SetActive(used);
                if (!used) { chip.Clear(); continue; }
                var record = records[i];
                ProgressionFighterState state; Sprite portrait; int experience; float emphasis = 1f;
                if (i == index)
                {
                    state = ProgressionFighterState.Active;
                    portrait = _progressionController.TransitionPortrait != null && _progressionController.TransitionTint.a > .5f
                        ? _progressionController.TransitionPortrait : _progressionController.DisplayedPortrait;
                    experience = _progressionController.DisplayedExperience;
                    emphasis = _progressionController.FighterSwitchProgress;
                }
                else if (playing && i > index)
                { state = ProgressionFighterState.Waiting; portrait = record.BeforePortrait; experience = record.BeforeExperience; }
                else
                {
                    bool shown = !playing && _resultDisplayedMonster != null && _resultDisplayedMonster.Id == record.MonsterId;
                    state = shown ? ProgressionFighterState.Active : ProgressionFighterState.Done;
                    portrait = record.AfterPortrait; experience = record.AfterExperience;
                }
                int level = MonsterGrowth.LevelFromExperience(experience);
                bool cap = level >= MonsterGrowth.MaxLevel;
                int start = MonsterGrowth.ExperienceForLevel(level);
                int span = cap ? 1 : Math.Max(1, MonsterGrowth.ExperienceForLevel(level + 1) - start);
                chip.Present(portrait != null ? portrait : record.AfterPortrait, record.EarnedExperience, level,
                    cap ? 1f : (experience - start) / (float)span, state, emphasis);
            }
        }

        private void FitResultMonsterArt() { FitResultMonsterArt(_resultMonsterArt); FitResultMonsterArt(_resultEvolutionArt); }

        private void FitResultMonsterArt(Image art) => FitMonsterArt(art, _resultArtViewport, _resultMonsterFit);

        private void FitMonsterArt(Image art, RectTransform viewport, float fit)
        {
            if (art == null || art.sprite == null || viewport == null) return;
            Sprite sprite = art.sprite;
            Rect visible = _resultArtTheme != null ? _resultArtTheme.VisibleBounds(sprite) : new Rect(0, 0, 1, 1);
            var sizing = MonsterStageSizing.Load();
            if (sizing != null) visible = sizing.VisibleBounds(sprite, visible);
            if (visible.width <= 0f || visible.height <= 0f) visible = new Rect(0, 0, 1, 1);
            Vector2 area = viewport.rect.size;
            if (area.x <= 0f || area.y <= 0f) return;
            Vector2 pixels = sprite.rect.size;
            float scale = Mathf.Min(area.x * fit / (pixels.x * visible.width),
                area.y * fit / (pixels.y * visible.height));
            RectTransform rect = art.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = sizing != null ? sizing.GroundContact(sprite, visible) : new Vector2(visible.center.x, visible.yMin);
            rect.anchoredPosition = new Vector2(area.x * .5f, area.y * .04f);
            // Victory, defeat, safe retreat and capture share this artwork fitter.
            // Use the Battle World family's visible bounds and readable early-form
            // boost instead of reducing stage-one monsters to tiny result thumbnails.
            rect.sizeDelta = sizing != null ?
                sizing.FitHeroSpriteSize(sprite, visible, area * fit, MonsterSizeContext.Result) :
                pixels * scale;
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_resultPanel != null && _resultPanel.activeInHierarchy)
            { FitResultMonsterArt(); FitMonsterArt(_captureResultMonster, _captureResultArtViewport, _captureMonsterFit); }
        }

#if UNITY_EDITOR
        private System.Collections.Generic.IReadOnlyList<MonsterProgressionRecord> _previewResultRecords;
        private int _previewResultIndex;

        /// <summary>
        /// Editor sample of the Victory card while the receipt controller shows one phase of fighter
        /// <paramref name="index"/>. Call after <see cref="PreviewResultModal"/> and the controller's Preview.
        /// </summary>
        public void PreviewResultProgression(System.Collections.Generic.IReadOnlyList<MonsterProgressionRecord> records, int index,
            float levelElapsed = 0f)
        {
            if (Application.isPlaying || _progressionController == null) return;
            _previewResultRecords = records; _previewResultIndex = index;
            var group = _resultProgressionGroup;
            if (group != null) { bool modal = _progressionController.IsModalVisible; group.alpha = modal ? 1f : 0f; group.blocksRaycasts = modal; }
            if (!_resultMotionCaptured) CaptureResultMotion();
            UpdateResultProgression(levelElapsed);
            if (records != null && index >= 0 && index < records.Count)
                SetText(_resultProgressionCue, _progressionController.Phase == ProgressionPhase.Experience
                    ? "+" + records[index].EarnedExperience + " EXP" : _resultProgressionCue != null ? _resultProgressionCue.text : string.Empty);
            if (_returnButton != null) _returnButton.interactable = !_progressionController.IsPlaying;
        }

        public void PreviewCaptureResult(MonsterDefinition monster, int level, ItemDefinition prism)
        {
            if (Application.isPlaying || monster == null || _resultPanel == null || _captureResultCard == null) return;
            ShowResultPanel();
            if (_resultCard != null) _resultCard.SetActive(false);
            if (_resultProgressionBackdrop != null) _resultProgressionBackdrop.SetActive(false);
            if (_progressionController != null) _progressionController.Hide();
            _captureResultCard.SetActive(true);
            BindCaptureResult(monster, level, prism);
            SetCaptureReturnProgress(.7f);
            Canvas.ForceUpdateCanvases();
            FitMonsterArt(_captureResultMonster, _captureResultArtViewport, _captureMonsterFit);
        }

        public void PreviewResultModal(MonsterDefinition monster, int level, bool victory)
        {
            if (Application.isPlaying || monster == null || _resultPanel == null) return;
            ShowResultPanel();
            if (_resultCard != null) _resultCard.SetActive(true);
            if (_captureResultCard != null) _captureResultCard.SetActive(false);
            if (_resultProgressionBackdrop != null) _resultProgressionBackdrop.SetActive(false);
            if (_progressionController != null) _progressionController.Hide();
            BindResultOutcome(victory, !victory);
            SetText(_resultMonsterName, monster.DisplayName);
            SetResultExperience(MonsterGrowth.ExperienceForLevel(level), level);
            if (_resultMonsterArt != null) { _resultMonsterArt.sprite = victory ? monster.GetFrontForLevel(level) : monster.GetBackForLevel(level); _resultMonsterArt.enabled = true; }
            var stats = MonsterStats.For(monster, level);
            string[] values = { stats.Offence.ToString(), stats.Defence.ToString(), stats.MaxHp.ToString(), (stats.CriticalChance * 100f).ToString("0.#") + "%" };
            for (int i = 0; i < values.Length && i < _resultStatValues.Length; i++) SetText(_resultStatValues[i], values[i]);
            int points = MonsterGrowth.PointBudget(level, Math.Max(1, monster.EvolutionFront?.Length ?? 0));
            SetText(_resultPoints, points.ToString());
            for (int i = 0; i < _resultStatButtons.Length; i++) if (_resultStatButtons[i] != null) _resultStatButtons[i].interactable = points > 0;
            if (_returnButton != null) { _returnButton.interactable = true; SetText(_returnButton.GetComponentInChildren<Text>(true), victory ? "CONTINUE" : "BACK TO HOME"); }
            SetResultNotice(victory ? string.Empty : "Return Home to recover.");
            Canvas.ForceUpdateCanvases();
            FitResultMonsterArt();
        }
#endif
    }
}
