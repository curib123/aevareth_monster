using System;
using System.Collections;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Presents one encounter; all battle rules and saved progression belong to the adventure model.</summary>
    public sealed partial class BattleScreen : MonoBehaviour
    {
        [SerializeField] private MonsterDefinition[] _monsters = Array.Empty<MonsterDefinition>();
        [SerializeField] private Image _background;
        [SerializeField] private Image _enemyArt;
        [SerializeField] private Image _playerArt;
        [SerializeField] private Image _enemyElementIcon;
        [SerializeField] private Image _playerElementIcon;
        [SerializeField] private Sprite[] _monsterElementIcons = Array.Empty<Sprite>();
        [SerializeField] private BattleStageLayout _stageLayout;
        [SerializeField] private Text _encounterType;
        [SerializeField] private Text _locationLabel;
        [SerializeField] private Text _enemyName;
        [SerializeField] private Text _playerName;
        [SerializeField] private Text _enemyHp;
        [SerializeField] private Text _playerHp;
        [SerializeField] private RectTransform _enemyHpFill;
        [SerializeField] private RectTransform _playerHpFill;
        [SerializeField] private Text _energyText;
        [SerializeField] private RectTransform _energyFill;
        [SerializeField] private BattleSkillPanel _skillPanel;
        [SerializeField] private BattleSkillGraphic _skillEffect;
        [SerializeField] private BattleCinematicPlayer _cinematicPlayer;
        [SerializeField] private SkillStatusController _statusPresentation;
        [SerializeField] private Text _enemyIntent;
        [SerializeField] private Text _enemyStatus;
        [SerializeField] private Text _playerStatus;
        [SerializeField] private Text _message;
        [SerializeField] private Text _feedback;
        [SerializeField] private RectTransform _captureOrb;
        [SerializeField] private Image _hitFlash;
        [SerializeField] private Button _fightButton;
        [SerializeField] private Button _skillButton;
        [SerializeField] private Button _captureButton;
        [SerializeField] private Button _retreatButton;
        [SerializeField] private GameObject _resultPanel;
        [SerializeField] private ProgressionSequenceController _progressionController;
        [SerializeField] private Text _resultTitle;
        [SerializeField] private Text _resultDescription;
        [SerializeField] private Text _growthSummary;
        [SerializeField] private Text _growthProgress;
        [SerializeField] private RectTransform _growthFill;
        [SerializeField] private Button _returnButton;
        [SerializeField] private GameObject _evolutionCelebration;
        [SerializeField] private Image _evolutionBeforeArt;
        [SerializeField] private Image _evolutionAfterArt;
        [SerializeField] private Text _evolutionCaption;
        [SerializeField] private string _mapScenePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity";

        private WorldSession _world;
        private EncounterContext _encounter;
        private MonsterDefinition _playerMonster;
        private BattleState _battle;
        private bool _initialized;
        private bool _busy;
        private bool _resolved;
        public EncounterContext MusicEncounter => _encounter;
        public bool MusicResultCommitted => _resolved;
        private bool _resolutionAttempted;
        private bool _saveFailed;
        private bool _loading;
        private int _coinsBeforeBattle;
        private int _experienceBeforeBattle;
        private bool _growthPresented;
        private bool _resultFeedbackPlayed;
        private Vector2 _enemyOrigin;
        private Vector2 _playerOrigin;
        private Button[] _boundButtons;

        public BattleState State => _battle;
        public bool ReducedMotion => _cinematicPlayer != null && _cinematicPlayer.ReducedMotion;

        /// <summary>Binds the selected world's art to the saved fullscreen painting.</summary>
        public void PreparePresentation(MapDefinition map)
        {
            if (_background == null)
            {
                Debug.LogError("Bind the authored Battle Environment before presenting battle.",this);
                return;
            }
            _background.transform.SetAsFirstSibling();
            _background.color = Color.white;
            _background.raycastTarget = false;
            if (map != null && map.BattleArt != null) _background.sprite = map.BattleArt;
            _background.enabled = _background.sprite != null;
            if (TryGetComponent<PortraitFrame>(out var frame)) frame.UseBackground(_background.rectTransform);
        }

        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            BindButtons();
            if (_initialized)
            {
                Refresh();
                if (_battle == null || _battle.IsOver) ShowResult();
                else FocusActions();
            }
        }

        private void Start()
        {
            BindButtons();
            Initialize();
        }

        private void OnDisable()
        {
            GetComponent<BattleItemView>()?.Close();
            _itemMenuOpen = false;
            if (_itemPulse != null) _itemPulse.gameObject.SetActive(false);
            if (_progressionController != null) _progressionController.Hide();
            UnbindButtons();
            if (_skillPanel != null) _skillPanel.Close(false);
            if (_skillEffect != null) _skillEffect.ResetEffect();
            if (_cinematicPlayer != null) _cinematicPlayer.ResetPresentation();
            if (_statusPresentation != null) _statusPresentation.Clear();
            if (_evolutionCelebration != null) _evolutionCelebration.SetActive(false);
            if (_evolutionAfterArt != null)
            {
                _evolutionAfterArt.rectTransform.localScale = Vector3.one;
                _evolutionAfterArt.color = Color.white;
            }
            StopAllCoroutines();
            if (!_initialized) return;
            _busy = false;
            SetControls(false);
            ResetArt();
        }

        private void Update()
        {
            if (_stageLayout != null && !_busy)
            {
                _stageLayout.ApplyResponsiveLayout();
                _enemyOrigin = _stageLayout.EnemyGround;
                _playerOrigin = _stageLayout.PlayerGround;
            }
            if (!_initialized || _busy || _battle == null || _battle.IsOver) return;
            if (ReducedMotion)
            {
                if (_enemyArt != null) _enemyArt.rectTransform.localScale = Vector3.one;
                if (_playerArt != null) _playerArt.rectTransform.localScale = Vector3.one;
                if (_stageLayout != null) _stageLayout.SyncGrounding();
                return;
            }
            float time = Time.unscaledTime;
            if (_enemyArt != null)
                _enemyArt.rectTransform.localScale = BreathScale(time * 1.7f);
            if (_playerArt != null)
                _playerArt.rectTransform.localScale = BreathScale(time * 1.55f + 1.4f);
            if (_stageLayout != null) _stageLayout.SyncGrounding();
        }

        private static Vector3 BreathScale(float phase)
        {
            float breath = Mathf.Sin(phase) * 0.008f;
            return new Vector3(1f - breath * 0.35f, 1f + breath, 1f);
        }

        private void LateUpdate()
        {
            if (_statusPresentation != null)
                _statusPresentation.Sample(Time.unscaledTime, ReducedMotion, AevarethUiPreferences.ReducedFlash);
        }

        private void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            SetGrowthVisible(false);
            if (_enemyArt != null) _enemyOrigin = _enemyArt.rectTransform.anchoredPosition;
            if (_playerArt != null) _playerOrigin = _playerArt.rectTransform.anchoredPosition;
            AppRoot root = AppRoot.Instance != null ? AppRoot.Instance : new GameObject("AppRoot").AddComponent<AppRoot>();
            _world = root.World;
            _coinsBeforeBattle = _world.Progress.Coins;
            _encounter = _world.Encounter;
            MonsterDefinition player = _world.GetActiveMonster(root.Profile.StarterId, _monsters);
            if (_encounter == null || _encounter.Enemy == null || player == null)
            {
                SetText(_resultTitle, "The road awaits");
                SetText(_resultDescription, "Choose a companion and an encounter on the world map to begin a battle.");
                SetText(_message, "No encounter is active.");
                ShowResult();
                return;
            }

            if (!_world.TryBindEncounterCompanion(player.Id, root.Profile.StarterId, _monsters))
            {
                SetText(_resultTitle, "Companion unavailable");
                SetText(_resultDescription, "This companion could not join the encounter. Return to the map and choose your companion again.");
                SetText(_message, "Your companion could not join this encounter.");
                ShowResult();
                return;
            }
            _playerMonster = player;
            _experienceBeforeBattle = _world.Progress.GetMonsterExperience(player.Id);

            try
            {
                _battle = _world.CreateBattle(root.Profile.StarterId, _monsters, Environment.TickCount);
            }
            catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
            {
                SetText(_resultTitle, "Encounter unavailable");
                SetText(_resultDescription, "This encounter needs a healthy companion. Return to the map and choose another location.");
                ShowResult();
                return;
            }
            // Discovery starts when the valid encounter is actually presented, not when
            // a map preview is opened. A failed write is retried with the battle result.
            _world.RecordEncounterSeen();
            PreparePresentation(_encounter.Map);
            SetArt(_enemyArt, _encounter.Enemy.GetFrontForLevel(_battle.EnemyLevel));
            SetArt(_playerArt, player.GetBackForLevel(_battle.PlayerLevel));
            SetMonsterElementIcon(_enemyElementIcon, _encounter.Enemy);
            SetMonsterElementIcon(_playerElementIcon, player);
            if (_stageLayout != null) _stageLayout.Configure(_encounter.Map, _encounter.Enemy, player, _battle.EnemyLevel, _battle.PlayerLevel);
            // Configure fits each visible silhouette and moves its pivot to the feet.
            if (_enemyArt != null) _enemyOrigin = _enemyArt.rectTransform.anchoredPosition;
            if (_playerArt != null) _playerOrigin = _playerArt.rectTransform.anchoredPosition;
            bool isBoss = _encounter.Node.Trigger == NodeTrigger.Boss;
            SetText(_encounterType, isBoss ? "GUARDIAN CHALLENGE" : _encounter.IsTrainer ? "TRAINER CHALLENGE" : "WILD ENCOUNTER");
            SetText(_locationLabel, _encounter.Map != null ? _encounter.Map.DisplayName : "AEVARETH");
            SetText(_enemyName, $"{_encounter.Enemy.DisplayName.ToUpperInvariant()}  LV. {_battle.EnemyLevel}");
            SetText(_playerName, $"{player.DisplayName.ToUpperInvariant()}  LV. {_battle.PlayerLevel}");
            SetText(_message, string.Empty);
            if (_resultPanel != null) _resultPanel.SetActive(false);
            if (_captureOrb != null) _captureOrb.gameObject.SetActive(false);
            if (_feedback != null) _feedback.gameObject.SetActive(false);
            if (_skillPanel != null)
            {
                _skillPanel.Close(false);
                _skillPanel.Configure(_battle, ChooseSkill, Refresh);
            }
            if (_skillEffect != null) _skillEffect.ResetEffect();
            Refresh();
            FocusActions();
        }

        public void Fight() => BeginAction(BattleAction.Attack);
        public void Skill()
        {
            if (!CanAct() || _skillPanel == null) return;
            if(_skillPanel.Inline) { _skillPanel.FocusMoves(); return; }
            if (_skillPanel.IsOpen)
            {
                _skillPanel.Close();
                return;
            }
            _skillPanel.Configure(_battle, ChooseSkill, Refresh);
            _skillPanel.Open(_skillButton != null ? _skillButton.gameObject : null);
            Refresh();
        }
        public void Capture() { if(CanOpenItems&&_encounter!=null&&!_encounter.IsTrainer)GetComponent<BattleItemView>()?.OpenPrisms(); }
        public void Retreat() => BeginAction(BattleAction.Retreat);

        private bool CanAct() => isActiveAndEnabled && _initialized && _battle != null &&
            !_battle.IsOver && !_busy && !_loading && !_itemMenuOpen;

        public void ChooseSkill(int index)
        {
            if (!CanAct() || _skillPanel == null || !_skillPanel.IsOpen || !_battle.CanUseSkill(index)) return;
            // Lock before closing: closing restores controls and may invoke other UI callbacks.
            _busy = true;
            _skillPanel.Close(false);
            StartCoroutine(PerformAction(BattleAction.Skill, index));
        }

        private void BeginAction(BattleAction action)
        {
            if (!CanAct() || (_skillPanel != null && _skillPanel.IsOpen && !_skillPanel.Inline)) return;
            if (action == BattleAction.Capture && _encounter.IsTrainer) return;
            _busy = true;
            StartCoroutine(PerformAction(action));
        }

        private IEnumerator PerformAction(BattleAction action, int skillIndex = -1)
        {
            _busy = true;
            if (_message != null) _message.gameObject.SetActive(GetComponent<GildedBattleView>() != null);
            bool accepted = _world != null;
            if (accepted)
            {
                switch (action)
                {
                    case BattleAction.Attack: accepted = _world.TryBattleAttack(_battle); break;
                    case BattleAction.Skill: accepted = _world.TryUseBattleSkill(_battle, skillIndex); break;
                    case BattleAction.Capture: accepted = _world.TryBattleCapture(_battle); break;
                    case BattleAction.Retreat: accepted = _world.TryBattleRetreat(_battle); break;
                }
            }
            if (!accepted) { RejectItemOrAction(); yield break; }
            yield return PresentResolvedAction(action, skillIndex);
        }

        private IEnumerator PresentResolvedAction(BattleAction action, int skillIndex = -1, ItemDefinition item = null)
        {
            if (!_battle.IsOver) _world?.TryUpdateRecovery();
            // Resolve before yielding so disabling or unloading the view cannot skip saved battle results.
            if (_battle.IsOver) ResolveResult();
            Refresh(false);
            SetControls(false);
            SetText(_message, _battle.LastMessage);
            if (action == BattleAction.Capture || (action == BattleAction.Item && item?.Effect == ItemEffect.Capture))
            {
                yield return AnimateCapture();
            }
            else if (action == BattleAction.Skill)
            {
                SetText(_message, _battle.Skills[skillIndex].DisplayName);
                yield return AnimateResolvedSkill(_battle.Skills[skillIndex], _playerArt, _enemyArt,
                    false, _battle.LastPlayerDamage, _battle.LastPlayerCritical,
                    _battle.PlayerHpAfterPlayerAction, _battle.EnemyHpAfterPlayerAction);
            }
            else if (action == BattleAction.Item)
            {
                yield return AnimateItem(item);
            }
            else if (action != BattleAction.Retreat)
            {
                yield return AnimateStrike(_playerArt, _playerOrigin, new Vector2(65f, 65f),
                    _enemyArt, _battle.LastPlayerDamage, _battle.LastPlayerCritical);
            }
            SetDisplayedHp(_battle.PlayerHpAfterPlayerAction, _battle.EnemyHpAfterPlayerAction);
            if (_battle.LastEnemyActed && !_battle.Captured)
            {
                if (_battle.LastEnemySkill != null)
                {
                    SetText(_message, _battle.LastEnemySkill.DisplayName);
                    yield return AnimateResolvedSkill(_battle.LastEnemySkill, _enemyArt, _playerArt,
                        true, _battle.LastEnemyDamage, _battle.LastEnemyCritical, _battle.PlayerHp, _battle.EnemyHp);
                }
                else
                    yield return AnimateStrike(_enemyArt, _enemyOrigin, new Vector2(-45f, -45f),
                        _playerArt, _battle.LastEnemyDamage, _battle.LastEnemyCritical);
            }
            _busy = false;
            ResetArt();
            Refresh();
            SetText(_message, _battle.LastMessage);
            if (_battle.IsOver) ShowResult();
            else FocusActions(action);
        }

        private IEnumerator AnimateResolvedSkill(BattleSkill skill, Image caster, Image target,
            bool enemyCaster, int damage, bool critical, int playerHp, int enemyHp)
        {
            bool updated = false;
            if (_cinematicPlayer != null)
            {
                IEnumerator cast = _cinematicPlayer.PlaySkill(skill, caster, target, _stageLayout,
                    enemyCaster, damage, critical);
                try
                {
                    while (cast.MoveNext())
                    {
                        if (!updated && _cinematicPlayer.HasImpacted)
                        {
                            updated = true;
                            SetDisplayedHp(playerHp, enemyHp);
                        }
                        yield return cast.Current;
                    }
                }
                finally { (cast as IDisposable)?.Dispose(); }
            }
            else
            {
                // Legacy scenes retain a complete presentation until explicitly rebuilt.
                float elapsed = 0f;
                const float duration = 1.1f;
                bool self = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
                Vector2 from = VisualCenter(caster, enemyCaster ? _enemyOrigin : _playerOrigin);
                Vector2 to = self ? from : VisualCenter(target, enemyCaster ? _playerOrigin : _enemyOrigin);
                while (elapsed < duration)
                {
                    float time = Mathf.Clamp01(elapsed / duration);
                    if (_skillEffect != null) _skillEffect.Present(skill.Element, skill.Kind, from, to, time,
                        skill.PowerPercent, ReducedMotion, damage == 0 && !self);
                    if (!updated && time >= BattleCinematicPlayer.ContactTime)
                    {
                        updated = true;
                        SetDisplayedHp(playerHp, enemyHp);
                    }
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
                if (_skillEffect != null) _skillEffect.ResetEffect();
            }
            if (!updated) SetDisplayedHp(playerHp, enemyHp);
        }

        private Vector2 VisualCenter(Image art, Vector2 fallback) => _stageLayout != null
            ? _stageLayout.VisualCenter(art) : fallback;

        private IEnumerator AnimateStrike(Image attacker, Vector2 origin, Vector2 direction,
            Image target, int damage, bool special)
        {
            float duration = special ? 0.42f : 0.30f;
            if (_feedback != null)
            {
                _feedback.gameObject.SetActive(true);
                _feedback.text = damage > 0 ? (special ? "CRITICAL\n" : string.Empty) + "-" + damage : "BLOCK";
                _feedback.color = special ? new Color(1f, 0.84f, 0.35f) : Color.white;
                Vector2 targetTop = _stageLayout != null ? _stageLayout.VisualTop(target)
                    : target == _enemyArt ? _enemyOrigin + Vector2.up * 190f : _playerOrigin + Vector2.up * 150f;
                RectTransform feedbackParent = _feedback.rectTransform.parent as RectTransform;
                if (_stageLayout != null) targetTop = _stageLayout.ProjectToParent(targetTop, feedbackParent);
                float feedbackCeiling = feedbackParent != null
                    ? Mathf.Max(0f, feedbackParent.rect.height - 355f - _feedback.rectTransform.rect.height * .5f)
                    : targetTop.y + 30f;
                _feedback.rectTransform.anchoredPosition = new Vector2(targetTop.x, Mathf.Min(feedbackCeiling, targetTop.y + 30f));
            }
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float pulse = ReducedMotion ? 0f : Mathf.Sin(t * Mathf.PI);
                if (attacker != null)
                {
                    attacker.rectTransform.anchoredPosition = origin + direction * pulse;
                    attacker.rectTransform.localScale = Vector3.one * (1f + pulse * (special ? 0.09f : 0.035f));
                }
                if (target != null) target.color = Color.Lerp(Color.white, new Color(1f, 0.4f, 0.35f), pulse * 0.4f);
                if (_hitFlash != null) _hitFlash.color = Color.clear;
                if (_stageLayout != null) _stageLayout.SyncGrounding();
                yield return null;
            }
            if (_feedback != null) _feedback.gameObject.SetActive(false);
            ResetArt();
        }

        private IEnumerator AnimateCapture()
        {
            if (_captureOrb != null) _captureOrb.gameObject.SetActive(true);
            Vector2 from = _stageLayout != null ? _stageLayout.VisualCenter(_playerArt) : _playerOrigin;
            if (_stageLayout != null && _captureOrb != null)
                from = _stageLayout.ProjectToParent(from, _captureOrb.parent as RectTransform);
            float elapsed = 0f;
            const float duration = 0.8f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                if (_enemyArt != null)
                {
                    _enemyArt.color = Color.Lerp(Color.white, new Color(0.3f, 0.9f, 1f, _battle.Captured ? 0.2f : 1f), t);
                    if (_battle.Captured && !ReducedMotion) _enemyArt.rectTransform.localScale = Vector3.one * (1f - t * 0.8f);
                }
                if (_captureOrb != null)
                {
                    Vector2 to = _stageLayout != null ? _stageLayout.VisualCenter(_enemyArt) : _enemyOrigin;
                    if (_stageLayout != null) to = _stageLayout.ProjectToParent(to, _captureOrb.parent as RectTransform);
                    _captureOrb.anchoredPosition = ReducedMotion ? to : Vector2.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                    _captureOrb.localScale = ReducedMotion ? Vector3.one : Vector3.one * (0.35f + Mathf.Sin(t * Mathf.PI) * 0.9f);
                    _captureOrb.localRotation = ReducedMotion ? Quaternion.identity : Quaternion.Euler(0f, 0f, t * 240f);
                }
                if (_stageLayout != null) _stageLayout.SyncGrounding();
                yield return null;
            }
            if (_captureOrb != null) _captureOrb.gameObject.SetActive(false);
        }

        private void ResolveResult()
        {
            if (_resolutionAttempted || _battle == null || !_battle.IsOver || _world == null) return;
            _resolutionAttempted = true;
            _resolved = _world.ResolveBattle(_battle);
            _saveFailed = !_resolved;
        }

        private void ShowResult()
        {
            if (_skillPanel != null) _skillPanel.Close(false);
            if (_skillEffect != null) _skillEffect.ResetEffect();
            if (_cinematicPlayer != null) _cinematicPlayer.ResetPresentation();
            SetControls(false);
            SetGrowthVisible(false);
            if (_battle != null)
            {
                ResolveResult();
                string title = _battle.Captured ? "A new bond" : _battle.Victory ? "Victory" :
                    _battle.PlayerHp <= 0 ? "Rest and return" : "A safe retreat";
                string description = _battle.Captured
                    ? $"{_encounter.Enemy.DisplayName} joined your collection."
                    : _battle.Victory ? "The path ahead is now open." :
                    _battle.PlayerHp <= 0 ? "Your companion is fainted. Use Rest at Home to restore HP and move uses for free." :
                    NeedsFarmRecovery() ? "Your moves are exhausted. Rest at Home for free, or equip learned moves in Skills." :
                    "Your companion is safe. The encounter is waiting on the map.";
                if (_saveFailed) description = "The battle result is ready, but progress could not be saved. Return to Map will try saving again.";
                else if (_resolved && _world.Progress.Coins > _coinsBeforeBattle)
                    description += "\n+" + (_world.Progress.Coins - _coinsBeforeBattle) + " coins earned.";
                SetText(_resultTitle, title);
                SetText(_resultDescription, description);
                ApplyCommittedResultFeedback();
                if (_resolved && _battle.Victory && _playerMonster != null && _encounter != null &&
                    _encounter.CompanionId == _playerMonster.Id)
                {
                    int experience = _world.Progress.GetMonsterExperience(_playerMonster.Id);
                    ShowGrowth(_playerMonster, _experienceBeforeBattle, experience,
                        Math.Max(0, experience - _experienceBeforeBattle));

                }
            }
            if (_resultPanel != null) _resultPanel.SetActive(true);
            if (_battle == null && _resultPanel != null)
                AevarethUiSkin.SetOutcomeOrnament(_resultPanel.transform, null);
            if (_progressionController != null)
            {
                _progressionController.CompletionFocus = _returnButton;
                if (_resolved && _battle != null && _battle.Victory && _world.LastBattleProgression.Count > 0)
                {
                    _progressionController.Present(_world.LastBattleProgression, !_growthPresented && Application.isPlaying);
                    _growthPresented = true;
                }
                else _progressionController.Hide();
            }
            if (_returnButton != null) _returnButton.interactable = !_loading;
            if (_returnButton != null)
            {
                Text label = _returnButton.GetComponentInChildren<Text>();
                if (label != null) label.text = NeedsFarmRecovery() ? "RETURN HOME" : "RETURN TO MAP";
            }
            if (EventSystem.current != null && _returnButton != null)
                EventSystem.current.SetSelectedGameObject(_returnButton.gameObject);
        }

        private void ApplyCommittedResultFeedback()
        {
            string ornament = !_resolved || _battle == null ? null : _battle.Captured ? "ornament_reward" :
                _battle.Victory ? "ornament_victory" : _battle.PlayerHp <= 0 ? "ornament_defeat" : null;
            if (_resultPanel != null) AevarethUiSkin.SetOutcomeOrnament(_resultPanel.transform, ornament);
            if (!_resolved || _battle == null || _resultFeedbackPlayed) return;
            // ResolveBattle is the commit boundary. A failed save, preview, repeated
            // refresh or reopened panel cannot announce an earned result twice.
            _resultFeedbackPlayed = true;
            if (_battle.Captured) AevarethUiRuntime.PlayCue("ui_capture_success");
            else if (_battle.Victory) AevarethUiRuntime.PlayCue("ui_victory");
            else if (_battle.PlayerHp <= 0) AevarethUiRuntime.PlayCue("ui_defeat");
        }

        private bool NeedsFarmRecovery()
        {
            if (_battle == null) return false;
            if (_battle.PlayerHp <= 0) return true;
            for (int i = 0; i < _battle.Skills.Count; i++)
                if (_battle.GetSkillUses(i) > 0) return false;
            return true;
        }

        public void ReturnToMap()
        {
            if (!isActiveAndEnabled || _loading || _busy || (_battle != null && !_battle.IsOver)) return;
            if (_saveFailed)
            {
                _resolved = _world.ResolveBattle(_battle);
                _saveFailed = !_resolved;
                if (_saveFailed)
                {
                    SetText(_resultDescription, "The battle result could not be saved yet. Please try Return to Map again.");
                    return;
                }
                ShowResult();
            }
            if (_battle == null && _encounter != null) _world.CancelEncounter();
            string destination = NeedsFarmRecovery()
                ? "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity" : _mapScenePath;
            if (string.IsNullOrWhiteSpace(destination) || !Application.CanStreamedLevelBeLoaded(destination))
            {
                SetText(_resultDescription, "The world map is unavailable. Please try again.");
                Debug.LogError("Adventure world map scene is not enabled: " + _mapScenePath, this);
                return;
            }
            if (_progressionController != null) _progressionController.SkipAnimation();
            _loading = true;
            if (_returnButton != null) _returnButton.interactable = false;
            try
            {
                if (_battle != null && destination == _mapScenePath) _world.RequestExplorationReturn();
                if (GildedLoadingScreen.LoadSceneAsync(destination, LoadSceneMode.Single) == null)
                    throw new InvalidOperationException("Unity did not start loading the world map.");
                if (_battle == null || destination != _mapScenePath) _world.ConsumePlatformerReturnIntent();
            }
            catch (Exception exception)
            {
                if (_battle != null) _world.ConsumeExplorationReturnIntent();
                _loading = false;
                if (_returnButton != null) _returnButton.interactable = true;
                SetText(_resultDescription, "The world map could not open. Please try again.");
                Debug.LogException(exception, this);
            }
        }

        private void Refresh() => Refresh(true);

        private void Refresh(bool updateHealth)
        {
            if (_battle == null) return;
            if (updateHealth) SetDisplayedHp(_battle.PlayerHp, _battle.EnemyHp);
            if (updateHealth)
            {
                SetText(_enemyIntent, "INTENT: " + _battle.EnemyIntent);
                SetText(_enemyStatus,_battle.EnemyStatusSummary);
                SetText(_playerStatus, _battle.PlayerStatusSummary);
                if (_statusPresentation == null)
                    _statusPresentation = GetComponent<SkillStatusController>();
                if(_statusPresentation==null){Debug.LogError("Battle requires its authored skill status controller.",this);return;}
                _statusPresentation.Configure(_cinematicPlayer != null ? _cinematicPlayer.Catalog : null, _playerArt, _enemyArt);
                // Atomic combat has already resolved both moves. Admit persistent effects only
                // at the completed action boundary, together with the final health/status HUD.
                _statusPresentation.Synchronize(_battle);
            }
            SetText(_energyText, $"{_battle.PlayerEnergy} / {_battle.PlayerMaxEnergy}");
            SetFill(_energyFill, _battle.PlayerEnergy, _battle.PlayerMaxEnergy);
            if (_skillPanel != null && _skillPanel.IsOpen) _skillPanel.Refresh();
            if (_captureButton != null)
            {
                Text label = _captureButton.GetComponentInChildren<Text>();
                if (label != null) label.text = _encounter != null && _encounter.IsTrainer ? "BONDED COMPANION" :
                    "PRISMS";
            }
            SetControls(isActiveAndEnabled && !_busy && !_loading && !_battle.IsOver);
        }

        private void SetDisplayedHp(int playerHp, int enemyHp)
        {
            if (_battle == null) return;
            SetText(_enemyHp, $"{enemyHp} / {_battle.EnemyMaxHp}");
            SetText(_playerHp, $"{playerHp} / {_battle.PlayerMaxHp}");
            SetFill(_enemyHpFill, enemyHp, _battle.EnemyMaxHp);
            SetFill(_playerHpFill, playerHp, _battle.PlayerMaxHp);
        }

        private void SetControls(bool enabled)
        {
            enabled &= !_itemMenuOpen;
            if (_itemButton != null) _itemButton.interactable = enabled;
            bool panelOpen = _skillPanel != null && _skillPanel.IsOpen && !_skillPanel.Inline;
            if (_fightButton != null) _fightButton.interactable = enabled && !panelOpen;
            if (_skillButton != null) _skillButton.interactable = enabled;
            if (_captureButton != null) _captureButton.interactable = enabled && !panelOpen && _encounter != null && !_encounter.IsTrainer;
            if (_retreatButton != null) _retreatButton.interactable = enabled && !panelOpen;
            // The panel rebuilds navigation from the actions' current availability.
            if (_skillPanel != null) _skillPanel.SetInteraction(enabled);
        }

        private void FocusActions(BattleAction? previousAction = null)
        {
            if (EventSystem.current == null) return;
            if (previousAction == BattleAction.Item && _itemButton != null && _itemButton.IsActive() && _itemButton.IsInteractable())
            { EventSystem.current.SetSelectedGameObject(_itemButton.gameObject); return; }
            // A failed capture must return controller focus to Capture, not the first
            // skill card. The player can try another orb without traversing the HUD.
            if (previousAction == BattleAction.Capture && _captureButton != null &&
                _captureButton.IsActive() && _captureButton.IsInteractable())
            {
                EventSystem.current.SetSelectedGameObject(_captureButton.gameObject);
                return;
            }
            if (_skillPanel != null && _skillPanel.Inline) _skillPanel.FocusMoves();
            else if (_fightButton != null && _fightButton.IsActive() && _fightButton.IsInteractable())
                EventSystem.current.SetSelectedGameObject(_fightButton.gameObject);
        }

        private void ResetArt()
        {
            if (_enemyArt != null)
            {
                _enemyArt.rectTransform.anchoredPosition = _enemyOrigin;
                _enemyArt.rectTransform.localScale = Vector3.one;
                _enemyArt.color = Color.white;
            }
            if (_playerArt != null)
            {
                _playerArt.rectTransform.anchoredPosition = _playerOrigin;
                _playerArt.rectTransform.localScale = Vector3.one;
                _playerArt.color = Color.white;
            }
            if (_hitFlash != null) _hitFlash.color = Color.clear;
            if (_skillEffect != null) _skillEffect.ResetEffect();
            if (_cinematicPlayer != null) _cinematicPlayer.ResetPresentation();
            if (_captureOrb != null)
            {
                _captureOrb.gameObject.SetActive(false);
                _captureOrb.localScale = Vector3.one;
                _captureOrb.localRotation = Quaternion.identity;
            }
            if (_feedback != null) _feedback.gameObject.SetActive(false);
            if (_stageLayout != null) _stageLayout.SyncGrounding();
        }

        private void BindButtons()
        {
            UnbindButtons();
            _boundButtons = new[] { _fightButton, _skillButton, _captureButton, _retreatButton, _returnButton };
            if (_boundButtons[0] != null) _boundButtons[0].onClick.AddListener(Fight);
            if (_boundButtons[1] != null) _boundButtons[1].onClick.AddListener(Skill);
            if (_boundButtons[2] != null) _boundButtons[2].onClick.AddListener(Capture);
            if (_boundButtons[3] != null) _boundButtons[3].onClick.AddListener(Retreat);
            if (_boundButtons[4] != null) _boundButtons[4].onClick.AddListener(ReturnToMap);
        }

        private void UnbindButtons()
        {
            if (_boundButtons == null) return;
            if (_boundButtons[0] != null) _boundButtons[0].onClick.RemoveListener(Fight);
            if (_boundButtons[1] != null) _boundButtons[1].onClick.RemoveListener(Skill);
            if (_boundButtons[2] != null) _boundButtons[2].onClick.RemoveListener(Capture);
            if (_boundButtons[3] != null) _boundButtons[3].onClick.RemoveListener(Retreat);
            if (_boundButtons[4] != null) _boundButtons[4].onClick.RemoveListener(ReturnToMap);
            _boundButtons = null;
        }

        /// <summary>Samples a real battle presentation for editor captures without sessions, saves, or turns.</summary>
        public void PreviewBattle(MapDefinition map, MonsterDefinition enemy, MonsterDefinition player, bool showSkills,
            int playerExperience = 0, int enemyLevel = 1)
        {
            if (Application.isPlaying || enemy == null || player == null) return;
            if (_skillPanel != null) _skillPanel.Close(false);
            _battle = new BattleState(player, enemy, false, 0,
                MonsterGrowth.LevelFromExperience(playerExperience), enemyLevel);
            PreparePresentation(map);
            SetArt(_enemyArt, enemy.GetFrontForLevel(_battle.EnemyLevel));
            SetArt(_playerArt, player.GetBackForLevel(_battle.PlayerLevel));
            SetMonsterElementIcon(_enemyElementIcon, enemy);
            SetMonsterElementIcon(_playerElementIcon, player);
            if (_stageLayout != null) _stageLayout.Configure(map, enemy, player, _battle.EnemyLevel, _battle.PlayerLevel);
            if (_enemyArt != null) _enemyOrigin = _enemyArt.rectTransform.anchoredPosition;
            if (_playerArt != null) _playerOrigin = _playerArt.rectTransform.anchoredPosition;
            SetText(_encounterType, "WILD ENCOUNTER");
            SetText(_locationLabel, map != null ? map.DisplayName : "AEVARETH");
            SetText(_enemyName, enemy.DisplayName.ToUpperInvariant() + "  LV. " + _battle.EnemyLevel);
            SetText(_playerName, player.DisplayName.ToUpperInvariant() + "  LV. " + _battle.PlayerLevel);
            SetText(_message, string.Empty);
            if (_resultPanel != null) _resultPanel.SetActive(false);
            SetGrowthVisible(false);
            ResetArt();
            if (_skillPanel != null)
            {
                _skillPanel.Configure(_battle, null, null);
                if (showSkills) _skillPanel.Open(null);
            }
            Refresh();
            // Editor previews have no session encounter; author the visible wild-battle controls enabled.
            if (_captureButton != null) _captureButton.interactable = !_battle.IsOver;
            if (_retreatButton != null) _retreatButton.interactable = !_battle.IsOver;
            if (_skillPanel != null) _skillPanel.SetInteraction(!_battle.IsOver);
        }

        /// <summary>Samples the saved-result presentation without creating a session or awarding experience.</summary>
        public void PreviewBattleGrowth(MonsterDefinition player, int previousExperience, int newExperience, int awarded)
        {
            if (Application.isPlaying || player == null) return;
            if (_skillPanel != null) _skillPanel.Close(false);
            if (_skillEffect != null) _skillEffect.ResetEffect();
            SetControls(false);
            SetText(_resultTitle, "Victory");
            SetText(_resultDescription, "The path ahead is now open.\n+20 coins earned.");
            ShowGrowth(player, previousExperience, newExperience, awarded);
            ShowEvolution(player, previousExperience, newExperience);
            if (_resultPanel != null) _resultPanel.SetActive(true);
            if (_progressionController != null)
            {
                var record = MonsterProgressionRecord.Preview(player, previousExperience, newExperience);
                _progressionController.Preview(record, record.Evolutions.Count > 0 ? ProgressionPhase.EvolutionComplete : ProgressionPhase.Summary, 1f);
            }
            if (_returnButton != null) _returnButton.interactable = true;
        }

        private void ShowGrowth(MonsterDefinition player, int previousExperience, int newExperience, int awarded)
        {
            int previousLevel = MonsterGrowth.LevelFromExperience(previousExperience);
            int level = MonsterGrowth.LevelFromExperience(newExperience);
            StatAllocation allocation = _world != null ? _world.Progress.GetAllocation(player.Id) : default;
            MonsterStats current = MonsterStats.For(player, level, allocation);
            MonsterStats previous = MonsterStats.For(player, previousLevel, allocation);
            int hp = current.MaxHp;
            int attack = current.Offence;
            string name = string.IsNullOrWhiteSpace(player.DisplayName) ? player.Id : player.DisplayName;
            string levelChange = level > previousLevel ? $"Lv. {previousLevel} → {level}" : "Lv. " + level;
            string stats = $"HP {hp}    OFF {attack}    DEF {current.Defence}";
            if (level > previousLevel)
            {
                int hpGain = hp - previous.MaxHp;
                int attackGain = attack - previous.Offence;
                stats = $"LEVEL UP!  HP {hp} (+{hpGain})    OFF {attack} (+{attackGain})";
            }
            if (player.GetEvolutionStage(level) > player.GetEvolutionStage(previousLevel))
                stats = $"EVOLVED TO STAGE {player.GetEvolutionStage(level)}!  HP {hp}    OFF {attack}";
            int stageCount = Math.Max(1, player.EvolutionFront?.Length ?? 0);
            int points = Math.Max(0, MonsterGrowth.PointBudget(level, stageCount) - MonsterGrowth.PointBudget(previousLevel, stageCount));
            string pointsText = points == 1 ? "stat point earned" : "stat points earned";
            SetText(_growthSummary, $"{name} +{Math.Max(0, awarded)} XP  ·  {levelChange}\n{stats}\n+{points} {pointsText} · Train from Growth / Skills on Home");
            bool atCap = level >= MonsterGrowth.MaxLevel;
            int progress = MonsterGrowth.ExperienceIntoLevel(newExperience);
            int span = MonsterGrowth.ExperienceToNextLevel(newExperience);
            SetText(_growthProgress, atCap ? "MAX LEVEL" : $"XP {progress} / {span}");
            SetFill(_growthFill, atCap ? 1 : progress, atCap ? 1 : span);
            SetGrowthVisible(true);
        }

        private bool ShowEvolution(MonsterDefinition player, int previousExperience, int newExperience)
        {
            int oldLevel = MonsterGrowth.LevelFromExperience(previousExperience);
            int newLevel = MonsterGrowth.LevelFromExperience(newExperience);
            bool evolved = player.GetEvolutionStage(newLevel) > player.GetEvolutionStage(oldLevel);
            if (_evolutionCelebration != null) _evolutionCelebration.SetActive(evolved);
            if (!evolved) return false;
            SetArt(_evolutionBeforeArt, player.GetFrontForLevel(oldLevel));
            SetArt(_evolutionAfterArt, player.GetFrontForLevel(newLevel));
            if (_evolutionAfterArt != null)
            {
                _evolutionAfterArt.color = Color.white;
                _evolutionAfterArt.rectTransform.localScale = Vector3.one;
            }
            SetText(_evolutionCaption, $"Stage {player.GetEvolutionStage(oldLevel)} → {player.GetEvolutionStage(newLevel)}\n" +
                player.DisplayName + " has evolved! +5 points for each new form.");
            return true;
        }

        private void SetGrowthVisible(bool visible)
        {
            if (!visible && _evolutionCelebration != null) _evolutionCelebration.SetActive(false);
            if (_growthSummary != null) _growthSummary.gameObject.SetActive(visible);
            if (_growthProgress != null) _growthProgress.gameObject.SetActive(visible);
            if (_growthFill != null)
            {
                // The authored parent contains only the progress track and its fill.
                Transform track = _growthFill.parent;
                if (track != null) track.gameObject.SetActive(visible);
                else _growthFill.gameObject.SetActive(visible);
            }
        }

        /// <summary>Deterministic projectile/impact sample; intentionally leaves combat state untouched.</summary>
        public void PreviewSkillEffect(int skillIndex, float progress)
        {
            if (Application.isPlaying || _battle == null || _skillEffect == null || skillIndex < 0 ||
                skillIndex >= _battle.Skills.Count) return;
            ResetArt();
            BattleSkill skill = _battle.Skills[skillIndex];
            _skillEffect.Preview(skill.Element, VisualCenter(_playerArt, _playerOrigin),
                VisualCenter(_enemyArt, _enemyOrigin), progress, skill.PowerPercent);
        }

        private void SetText(Text target, string value)
        {if(target==null)return;target.text=value;if(target==_message)GetComponent<GildedBattleView>()?.Apply();}
        private void SetMonsterElementIcon(Image target, MonsterDefinition monster)
        {
            if (target == null) return;
            int index = monster != null ? (int)monster.Element : -1;
            Sprite icon = index >= 0 && _monsterElementIcons != null && index < _monsterElementIcons.Length ? _monsterElementIcons[index] : null;
            target.sprite = icon;
            target.enabled = icon != null;
        }
        private static void SetArt(Image target, Sprite value) { if (target != null) { target.sprite = value; target.enabled = value != null; } }
        private static void SetFill(RectTransform target, int hp, int max)
        {
            if (target != null) target.anchorMax = new Vector2(max > 0 ? Mathf.Clamp01((float)hp / max) : 0f, 1f);
        }

        private enum BattleAction { Attack, Skill, Capture, Retreat, Item }
    }
}
