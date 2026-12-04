using System;
using System.Collections;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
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
        [SerializeField] private Text _enemyCondition;
        [SerializeField] private Text _playerCondition;
        [SerializeField] private MonsterHealthPanel _enemyHealthPanel, _playerHealthPanel;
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
        [Tooltip("Elemental energy motes for the Prism capture: a thrown trail, the opening burst, absorption and the result glow.")]
        [SerializeField] private PrismMotes _captureMotes;
        [Header("Capture presentation")]
        [SerializeField, Min(32f)] private float _capturePrismSize = 230f;
        [SerializeField, Min(.1f)] private float _captureThrowSeconds = .55f;
        [SerializeField, Min(.1f)] private float _captureImpactSeconds = .28f;
        [SerializeField, Min(.1f)] private float _captureAbsorbSeconds = .70f;
        [SerializeField, Min(.1f)] private float _captureSettleSeconds = .25f;
        [SerializeField, Range(3f, 5f)] private float _captureSuspenseSeconds = 4f;
        [SerializeField, Min(.1f)] private float _captureRevealSeconds = .55f;
        [SerializeField] private Image _hitFlash;
        [SerializeField] private Button _fightButton;
        [SerializeField] private Button _skillButton;
        [SerializeField] private Button _captureButton;
        [SerializeField] private Button _retreatButton;
        [SerializeField] private GameObject _retreatConfirmation;
        [SerializeField] private Button _retreatYes, _retreatNo;
        [SerializeField] private GameObject _resultPanel;
        [SerializeField] private CanvasGroup _resultCanvasGroup;
        [SerializeField, Min(.05f)] private float _victoryRevealSeconds = .55f;
        [SerializeField, Min(.05f)] private float _defeatRevealSeconds = .42f;
        [SerializeField] private ProgressionSequenceController _progressionController;
        [SerializeField] private Text _resultDescription;
        [SerializeField] private Text _growthSummary;
        [SerializeField] private Text _growthProgress;
        [SerializeField] private RectTransform _growthFill;
        [SerializeField] private Button _returnButton;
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
        public bool MusicResultCommitted => _resolved && !_capturePresentationPending;
        public bool CapturePresentationPending => _capturePresentationPending;
        private bool _capturePresentationPending;
        private bool _resolutionAttempted;
        private bool _saveFailed;
        private bool _loading;
        private int _coinsBeforeBattle;
        private bool _growthPresented;
        private bool _resultRequiresProgression;
        private Coroutine _resultSequence;
        private bool _resultFeedbackPlayed, _captureSuccessCuePlayed;
        private bool _resultEntrancePlayed;
        private Vector2 _enemyOrigin;
        private Vector2 _playerOrigin;
        private Button[] _boundButtons;
        private Transform _captureRune;
        private bool _captureRuneWasActive;
        private BattleRingGraphic[] _captureRings;
        private Color[] _captureRingColors;

        public BattleState State => _battle;
        public bool CanOfferAdBonus => _resolved && !_saveFailed && !_loading && !_busy && !ProgressionPlaying &&
            !_resultRequiresProgression && _resultSequence == null && _battle != null && _battle.IsOver && _battle.Victory &&
            !_battle.Captured && _encounter != null && _encounter.Node.Trigger != NodeTrigger.Boss &&
            _encounter.Enemy.Kind != MonsterKind.Divine && _resultPanel != null && _resultPanel.activeInHierarchy &&
            !(GetComponent<BattleTutorialController>()?.IsRunning ?? false);
        private bool _adExitConsidered, _adExitPending;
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
                else if (_battle.NeedsPlayerReplacement) OpenPartySwitch();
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
            _world?.CompleteBattleHitPlayback(_battle);
            _playerDeployment?.Cancel();
            _enemyDeployment?.Cancel();
            if (_retreatConfirmation != null) _retreatConfirmation.SetActive(false);
            _partyView?.Hide();
            _partyMenuOpen = false;
            GetComponent<BattleItemView>()?.Close();
            _itemMenuOpen = false;
            if (_itemPulse != null) _itemPulse.gameObject.SetActive(false);
            if (_progressionController != null) _progressionController.Hide();
            UnbindButtons();
            if (_skillPanel != null) _skillPanel.Close(false);
            if (_skillEffect != null) _skillEffect.ResetEffect();
            if (_cinematicPlayer != null) _cinematicPlayer.ResetPresentation();
            if (_statusPresentation != null) _statusPresentation.Clear();
            _playerHealthPanel?.SetEffect(null); _enemyHealthPanel?.SetEffect(null);
            _playerItemEnergy?.Stop(); _enemyItemEnergy?.Stop();
            StopAllCoroutines();
            _resultSequence = null;
            _captureReturnSequence = null;
            if (_captureResultCard != null) _captureResultCard.SetActive(false);
            ResetResultMotion();
            if (_resultProgressionGroup != null) { _resultProgressionGroup.alpha = 1f; _resultProgressionGroup.interactable = true; _resultProgressionGroup.blocksRaycasts = true; }
            if (_resultProgressionBackdrop != null) _resultProgressionBackdrop.SetActive(false);
            ResetResultEntrance();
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
            float breath = MonsterIdleMotion.SampleScale(phase, 1f / (2f * Mathf.PI), .008f, 0f, false).y - 1f;
            return new Vector3(1f - breath * .35f, 1f + breath, 1f);
        }

        private void LateUpdate()
        {
            if (_retreatConfirmation != null && _retreatConfirmation.activeSelf && EventSystem.current != null &&
                EventSystem.current.currentInputModule is InputSystemUIInputModule input &&
                input.cancel != null && input.cancel.action != null && input.cancel.action.WasPerformedThisFrame())
                CancelRetreat();
            if (_statusPresentation != null)
                _statusPresentation.Sample(Time.unscaledTime, ReducedMotion, AevarethUiPreferences.ReducedFlash);
            RefreshHealthEffectIcons();
            if (_playerPassive != null) _playerPassive.Sample(Time.unscaledTime, ReducedMotion, AevarethUiPreferences.ReducedFlash);
            if (_enemyPassive != null) _enemyPassive.Sample(Time.unscaledTime, ReducedMotion, AevarethUiPreferences.ReducedFlash);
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
            MonsterDefinition player = null;
            if (_encounter != null && !string.IsNullOrEmpty(_encounter.CompanionId))
            {
                foreach (var monster in _world.GetOwnedMonsters(root.Profile.StarterId, _monsters))
                    if (monster.Id == _encounter.CompanionId) { player = monster; break; }
            }
            else
            {
                _world.TryUpdateRecovery(root.Profile.StarterId, _monsters);
                player = _world.GetBattleReadyMonster(root.Profile.StarterId, _monsters);
            }
            if (_encounter == null || _encounter.Enemy == null || player == null)
            {
                SetText(_resultDescription, "Choose a companion and an encounter on the world map to begin a battle.");
                SetText(_message, "No encounter is active.");
                ShowResult();
                return;
            }

            if (!_world.TryBindEncounterCompanion(player.Id, root.Profile.StarterId, _monsters))
            {
                SetText(_resultDescription, string.IsNullOrEmpty(_world.LastError) ?
                    "This companion could not join the encounter. Return to the map and choose your companion again." : _world.LastError);
                SetText(_message, "Your companion could not join this encounter.");
                ShowResult();
                return;
            }
            _playerMonster = player;

            try
            {
                _battle = _world.CreateBattle(root.Profile.StarterId, _monsters, Environment.TickCount);
            }
            catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException)
            {
                SetText(_resultDescription, "This encounter needs a healthy companion. Return to the map and choose another location.");
                ShowResult();
                return;
            }
            player = _battle.PlayerMonster ?? player;
            _playerMonster = player;
            var enemy = _battle.EnemyMonster ?? _encounter.Enemy;
            _presentedEnemy = enemy;
            // Discovery starts when the valid encounter is actually presented, not when
            // a map preview is opened. A failed write is retried with the battle result.
            _world.RecordEncounterSeen();
            PreparePresentation(_encounter.Map);
            SetArt(_enemyArt, enemy.GetFrontForStage(_battle.EnemyStage));
            SetArt(_playerArt, player.GetBackForStage(_battle.PlayerStage));
            SetFighterIdentity(_enemyHealthPanel, _enemyName, _enemyElementIcon, enemy, _battle.EnemyLevel, _battle.EnemyStage);
            SetFighterIdentity(_playerHealthPanel, _playerName, _playerElementIcon, player, _battle.PlayerLevel, _battle.PlayerStage);
            if (_stageLayout != null) _stageLayout.Configure(_encounter.Map, enemy, player, _battle.EnemyLevel, _battle.PlayerLevel,
                _battle.EnemyStage, _battle.PlayerStage);
            // Configure fits each visible silhouette and moves its pivot to the feet.
            if (_enemyArt != null) _enemyOrigin = _enemyArt.rectTransform.anchoredPosition;
            if (_playerArt != null) _playerOrigin = _playerArt.rectTransform.anchoredPosition;
            bool isBoss = _encounter.Node.Trigger == NodeTrigger.Boss;
            SetText(_encounterType, isBoss ? "GUARDIAN CHALLENGE" : _encounter.IsTrainer ? "TRAINER CHALLENGE" : "WILD ENCOUNTER");
            SetText(_locationLabel, _encounter.Map != null ? _encounter.Map.DisplayName : "AEVARETH");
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
            if (_battle.NeedsPlayerReplacement) OpenPartySwitch();
            else if (_battle.TurnNumber == 0 && _playerDeployment != null) StartCoroutine(PresentInitialDeployment());
            else FocusActions();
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
        public void Retreat()
        {
            if (!CanAct() || _retreatConfirmation == null || (_skillPanel != null && _skillPanel.IsOpen && !_skillPanel.Inline)) return;
            _retreatConfirmation.SetActive(true);
            SetControls(false);
            CommerceUi.Focus(_retreatNo);
        }

        private void ConfirmRetreat()
        {
            if (_retreatConfirmation == null || !_retreatConfirmation.activeSelf) return;
            _retreatConfirmation.SetActive(false);
            BeginAction(BattleAction.Retreat);
        }

        private void CancelRetreat()
        {
            if (_retreatConfirmation == null || !_retreatConfirmation.activeSelf) return;
            _retreatConfirmation.SetActive(false);
            SetControls(true);
            CommerceUi.Focus(_retreatButton);
        }

        private bool CanAct() => isActiveAndEnabled && _initialized && _battle != null &&
            !_battle.IsOver && !_battle.NeedsPlayerReplacement && !_busy && !_loading && !_itemMenuOpen && !_partyMenuOpen &&
            (_retreatConfirmation == null || !_retreatConfirmation.activeSelf);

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
            // The status icons and HP panels replace the old caption below the monster.
            if (action == BattleAction.Skill && HasAuthoredSequence(_battle.Skills[skillIndex]))
            {
                yield return PerformCinematicSkill(skillIndex);
                yield break;
            }
            bool accepted = _world != null;
            if (accepted)
            {
                switch (action)
                {
                    case BattleAction.Attack: accepted = _world.TryBattleAttack(_battle, true); break;
                    case BattleAction.Skill: accepted = _world.TryExecuteBattleCommand(_battle, BattleCommandKind.Skill,
                        skillIndex, Guid.NewGuid().ToString("N"), _battle.TurnNumber, true); break;
                    case BattleAction.Capture: accepted = _world.TryBattleCapture(_battle); break;
                    case BattleAction.Retreat: accepted = _world.TryBattleRetreat(_battle); break;
                }
            }
            if (!accepted) { RejectItemOrAction(); yield break; }
            yield return PresentResolvedAction(action, skillIndex);
        }

        private bool HasAuthoredSequence(BattleSkill skill) => _cinematicPlayer != null &&
            _cinematicPlayer.Catalog != null && _cinematicPlayer.Catalog.Find(skill.Id)?.AuthoredSequence != null;

        private IEnumerator PerformCinematicSkill(int skillIndex)
        {
            SetControls(false);
            var skill = _battle.Skills[skillIndex];
            SetText(_message, skill.DisplayName);
            int oldPlayerHp = _battle.PlayerHp, oldEnemyHp = _battle.EnemyHp;
            int expectedTurn = _battle.TurnNumber;
            string transaction = System.Guid.NewGuid().ToString("N");
            bool accepted = false;
            bool presentingHits = false;
            var cast = _cinematicPlayer.PlaySkill(skill, _playerArt, _enemyArt, _stageLayout, false, 0, false, () =>
            {
                accepted = _world != null && _world.TryExecuteBattleCommand(_battle, BattleCommandKind.Skill,
                    skillIndex, transaction, expectedTurn, true);
                if (accepted && _battle.HasPendingHitPlayback)
                {
                    presentingHits = true;
                    var hit = PublishCinematicHit(false, 0);
                    _skillPanel?.Refresh();
                    return hit;
                }
                if (accepted && _battle.IsOver) ResolveResult();
                if (accepted && _skillPanel != null) _skillPanel.Refresh();
                return new BattleCinematicPlayer.ImpactResult(accepted, _battle.LastPlayerDamage, _battle.LastPlayerCritical,
                    _battle.LastPlayerCombo, _battle.LastPlayerDebuffBlocked, _battle.LastPlayerDebuffApplied, _battle.LastPlayerHealing);
            }, resolveNextStrike: index => PublishCinematicHit(false, index));
            float feedbackStart = -1;
            try
            {
                while (cast.MoveNext())
                {
                    FadeReplacedSupport(skill, false);
                    if (_cinematicPlayer.HasImpacted && !presentingHits)
                    {
                        if (feedbackStart < 0)
                        {
                            feedbackStart = Time.unscaledTime;
                            ReactToHit(false, _battle.LastPlayerDamage, skill);
                            _statusPresentation?.PresentActivation(_battle,skill,false);
                            _statusPresentation?.PresentBuffHits(_battle, playerPhase: true);
                            RefreshStatusHud(playerPhase: true);
                        }
                        float blend = Mathf.SmoothStep(0, 1, (Time.unscaledTime - feedbackStart) / .4f);
                        SetInterpolatedHp(Mathf.Lerp(oldPlayerHp, _battle.PlayerHpAfterPlayerAction, blend),
                            Mathf.Lerp(oldEnemyHp, _battle.EnemyHpAfterPlayerAction, blend));
                    }
                    yield return cast.Current;
                }
            }
            finally { (cast as System.IDisposable)?.Dispose(); }
            if (!accepted) { _statusPresentation?.CancelReplacementFade(); RejectItemOrAction(); yield break; }
            yield return PresentResolvedAction(BattleAction.Skill, skillIndex, skipPlayerCinematic: true);
        }

        private const float SupportReplaceFadeSeconds = .15f;

        private BattleCinematicPlayer.ImpactResult PublishCinematicHit(bool enemy, int index)
        {
            bool accepted = _world != null && _world.TryPublishBattleHit(_battle, enemy, index);
            if (!accepted) return new BattleCinematicPlayer.ImpactResult(false, 0, false);
            var skill = enemy ? _battle.LastEnemySkill : _battle.LastPlayerSkill;
            ReactToHit(enemy, _battle.PublishedHitDamage, skill, _battle.PublishedHitAbsorbed, _battle.PublishedHitReflected);
            if (skill != null)
            {
                _statusPresentation?.PresentActivation(_battle, skill, enemy);
                _statusPresentation?.PresentBuffHits(_battle, playerPhase: false);
            }
            RefreshStatusHud();
            SetDisplayedHp(_battle.PlayerHp, _battle.EnemyHp);
            return new BattleCinematicPlayer.ImpactResult(true, _battle.PublishedHitDamage,
                _battle.PublishedHitCritical, _battle.PublishedHitCombo,
                enemy ? _battle.LastEnemyDebuffBlocked : _battle.LastPlayerDebuffBlocked,
                enemy ? _battle.LastEnemyDebuffApplied : _battle.LastPlayerDebuffApplied,
                enemy ? _battle.LastEnemyHealing : _battle.LastPlayerHealing);
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused || _battle == null || !_battle.HasPendingHitPlayback) return;
            _world?.CompleteBattleHitPlayback(_battle);
            _cinematicPlayer?.ResetPresentation();
        }

        /// <summary>
        /// A new buff, debuff or shield replaces the receiving monster's current effect (one effect per monster).
        /// Start that effect's quiet fade-out just before the impact marker so it has finished when the new
        /// effect is revealed.
        /// </summary>
        private void FadeReplacedSupport(BattleSkill skill, bool enemyCaster)
        {
            if (_statusPresentation == null || _cinematicPlayer == null || _cinematicPlayer.HasImpacted) return;
            if (!SkillStatusPresentation.Supports(skill)) return;
            // Begin slightly early so the fade completes ahead of the reveal on a normal frame.
            if (_cinematicPlayer.SecondsUntilImpact > SupportReplaceFadeSeconds + .03f) return;
            _statusPresentation.BeginReplacementFade(skill, enemyCaster, SupportReplaceFadeSeconds, ReducedMotion);
        }

        private IEnumerator PresentResolvedAction(BattleAction action, int skillIndex = -1, ItemDefinition item = null, bool skipPlayerCinematic = false)
        {
            if (_battle.HasPendingHitPlayback && !skipPlayerCinematic) PublishCinematicHit(false, 0);
            bool captureAttempt = action == BattleAction.Capture || (action == BattleAction.Item && item?.Effect == ItemEffect.Capture);
            if (captureAttempt)
            {
                if (_battle.Captured) _captureUsedPrism = item;
                _capturePresentationPending = true;
                if (_skillPanel != null) _skillPanel.SetCapturePending(true);
            }
            if (!_battle.IsOver) _world?.TryUpdateRecovery();
            // Resolve before yielding so disabling or unloading the view cannot skip saved battle results.
            if (_battle.IsOver) ResolveResult();
            Refresh(false);
            SetControls(false);
            SetText(_message, captureAttempt ? "The prism is seeking a bond..." : _battle.LastMessage);
            if (captureAttempt)
            {
                yield return AnimateCapture(item);
                _capturePresentationPending = false;
                if (_skillPanel != null) _skillPanel.SetCapturePending(false);
            }
            else if (action == BattleAction.Skill && !skipPlayerCinematic)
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
            else if (action != BattleAction.Retreat && action != BattleAction.Switch && !skipPlayerCinematic)
            {
                yield return AnimateStrike(_playerArt, _playerOrigin, new Vector2(65f, 65f),
                    _enemyArt, _battle.LastPlayerDamage, _battle.LastPlayerCritical, false);
            }
            SetDisplayedHp(_battle.PlayerHpAfterPlayerAction, _battle.EnemyHpAfterPlayerAction);
            if (_battle.LastEnemyActed && !_battle.Captured)
            {
                if (!_battle.HasPendingHitPlayback)
                {
                    RefreshConditionHud(playerPhase: true);
                    RefreshHealthEffectIcons();
                }
                if (_battle.LastEnemySkill != null)
                {
                    var outcome = _battle.PendingHitOutcome ?? _battle;
                    SetText(_message, _battle.LastEnemySkill.DisplayName);
                    yield return AnimateResolvedSkill(_battle.LastEnemySkill, _enemyArt, _playerArt,
                        true, outcome.LastEnemyDamage, outcome.LastEnemyCritical, outcome.PlayerHp, outcome.EnemyHp);
                }
                else
                {
                    if (_battle.HasPendingHitPlayback) PublishCinematicHit(true, 0);
                    yield return AnimateStrike(_enemyArt, _enemyOrigin, new Vector2(-45f, -45f),
                        _playerArt, _battle.LastEnemyDamage, _battle.LastEnemyCritical, true);
                }
            }
            _world?.CompleteBattleHitPlayback(_battle);
            bool enemyReplaced = !_battle.IsOver && _presentedEnemyIndex != _battle.ActiveEnemyIndex;
            ResetArt();
            Refresh();
            if (enemyReplaced && _encounter.IsTrainer && _enemyDeployment != null)
            {
                SetControls(false);
                yield return _enemyDeployment.Play(_battle.EnemyElement, ReducedMotion, AevarethUiPreferences.ReducedFlash);
            }
            _busy = false;
            Refresh();
            SetText(_message, _battle.LastMessage);
            if (_battle.IsOver) ShowResult();
            else if (_battle.NeedsPlayerReplacement) OpenPartySwitch();
            else FocusActions(action);
        }

        private IEnumerator AnimateResolvedSkill(BattleSkill skill, Image caster, Image target,
            bool enemyCaster, int damage, bool critical, int playerHp, int enemyHp)
        {
            if (HasAuthoredSequence(skill))
            {
                bool presentingHits = _battle.HasPendingHitPlayback;
                int oldPlayer = enemyCaster ? _battle.PlayerHpAfterPlayerAction : _battle.PlayerHp;
                int oldEnemy = enemyCaster ? _battle.EnemyHpAfterPlayerAction : _battle.EnemyHp;
                float feedbackStart = -1;
                var cast = _cinematicPlayer.PlaySkill(skill, caster, target, _stageLayout, enemyCaster, damage, critical,
                    resolveAtImpact: presentingHits ? () => PublishCinematicHit(enemyCaster, 0) : (Func<BattleCinematicPlayer.ImpactResult>)null,
                    combo: enemyCaster ? _battle.LastEnemyCombo : _battle.LastPlayerCombo,
                    resolveNextStrike: presentingHits ? index => PublishCinematicHit(enemyCaster, index) : (Func<int, BattleCinematicPlayer.ImpactResult>)null,
                    debuffBlocked: enemyCaster ? _battle.LastEnemyDebuffBlocked : _battle.LastPlayerDebuffBlocked,
                    debuffApplied: enemyCaster ? _battle.LastEnemyDebuffApplied : _battle.LastPlayerDebuffApplied,
                    healing: enemyCaster ? _battle.LastEnemyHealing : _battle.LastPlayerHealing);
                try
                {
                    while (cast.MoveNext())
                    {
                        FadeReplacedSupport(skill, enemyCaster);
                        if (_cinematicPlayer.HasImpacted && !presentingHits)
                        {
                            if (feedbackStart < 0)
                            {
                                feedbackStart = Time.unscaledTime;
                                ReactToHit(enemyCaster, damage, skill);
                                _statusPresentation?.PresentActivation(_battle,skill,enemyCaster);
                                _statusPresentation?.PresentBuffHits(_battle, playerPhase: !enemyCaster);
                                RefreshStatusHud(playerPhase: !enemyCaster);
                            }
                            float blend = Mathf.SmoothStep(0, 1, (Time.unscaledTime - feedbackStart) / .4f);
                            SetInterpolatedHp(Mathf.Lerp(oldPlayer, playerHp, blend), Mathf.Lerp(oldEnemy, enemyHp, blend));
                        }
                        yield return cast.Current;
                    }
                }
                finally { (cast as System.IDisposable)?.Dispose(); }
                SetDisplayedHp(presentingHits ? _battle.PlayerHp : playerHp, presentingHits ? _battle.EnemyHp : enemyHp);
                yield break;
            }
            // Preserve a readable turn cadence while combat resolves without cast effects.
            _cinematicPlayer?.PlaySkillCue(skill, 0);
            yield return new WaitForSecondsRealtime(.2f);
            _cinematicPlayer?.PlaySkillCue(skill, 1);
            yield return new WaitForSecondsRealtime(.35f);
            _cinematicPlayer?.PlaySkillCue(skill, damage <= 0 && skill.PowerPercent > 0 ? 3 : 2, critical);
            ReactToHit(enemyCaster, damage, skill);
            _statusPresentation?.PresentBuffHits(_battle, playerPhase: !enemyCaster);
            SetDisplayedHp(playerHp, enemyHp);
            RefreshStatusHud(playerPhase: !enemyCaster);
            yield return new WaitForSecondsRealtime(.3f);
            _cinematicPlayer?.PlaySkillCue(skill, 4);
            yield return new WaitForSecondsRealtime(.25f);
        }

        private void ReactToHit(bool enemyCaster, int damage, BattleSkill skill = null, int? hitAbsorbed = null, int? hitReflected = null)
        {
            if (_statusPresentation == null || _battle == null) return;
            int absorbed = hitAbsorbed ?? (enemyCaster ? _battle.LastEnemyShieldAbsorbed : _battle.LastPlayerShieldAbsorbed);
            int reflected = hitReflected ?? (enemyCaster ? _battle.LastEnemyReflected : _battle.LastPlayerReflected);
            bool shieldShattered = skill?.Effects?.BreakShield == true || skill?.Behavior == SkillBehavior.Shatter;
            // Atomic player turns have already resolved the ensuing enemy move. Use the earlier contact snapshot.
            int targetShield = enemyCaster ? _battle.PlayerShield : hitAbsorbed.HasValue
                ? _battle.EnemyShield : _battle.StatusAfterPlayerAction(true).Shield;
            _statusPresentation.ReactToHit(enemyCaster, damage, absorbed, shieldShattered, reflected,
                shieldDepleted: absorbed > 0 && targetShield == 0);
        }

        private Vector2 VisualCenter(Image art, Vector2 fallback) => _stageLayout != null
            ? _stageLayout.VisualCenter(art) : fallback;

        private IEnumerator AnimateStrike(Image attacker, Vector2 origin, Vector2 direction,
            Image target, int damage, bool special, bool enemyCaster)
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
            bool reacted = false;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                if (!reacted && t >= .5f)
                {
                    reacted = true;
                    ReactToHit(enemyCaster, damage);
                    _statusPresentation?.PresentBuffHits(_battle, playerPhase: !enemyCaster);
                    UpdateStatusLabel(_playerStatus, false);
                    UpdateStatusLabel(_enemyStatus, true);
                    RefreshHealthEffectIcons();
                }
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

        private IEnumerator AnimateCapture(ItemDefinition item)
        {
            // The model has already committed the attempt. This is presentation only: neither
            // the outcome nor item consumption may depend on an animation completing.
            var prism = item != null && item.IsPrism ? item :
                CommerceCatalog.Load()?.PrismFor(_encounter != null && _encounter.Enemy != null
                    ? _encounter.Enemy.Element : MapElement.Grass);
            Color element = MapElementGraphic.ElementColor(prism != null ? prism.PrismElement : MapElement.Grass);
            Vector2 from = VisualCenter(_playerArt, _playerOrigin);
            Vector2 target = VisualCenter(_enemyArt, _enemyOrigin);
            Vector2 rebound = target + Vector2.up * 95f;
            Vector2 resting = new Vector2(target.x, _enemyOrigin.y + 70f);
            RectTransform arena = _enemyArt != null ? _enemyArt.transform.parent as RectTransform : null;
            Vector3 initialScale = _enemyArt != null ? _enemyArt.rectTransform.localScale : Vector3.one;
            Color initialColor = _enemyArt != null ? _enemyArt.color : Color.white;
            bool still = ReducedMotion;
            bool softFlash = AevarethUiPreferences.ReducedFlash;
            float throwTime = Mathf.Max(.1f, _captureThrowSeconds);
            float impactTime = Mathf.Max(.1f, _captureImpactSeconds);
            float absorbTime = Mathf.Max(.1f, _captureAbsorbSeconds);
            float settleTime = Mathf.Max(.1f, _captureSettleSeconds);
            float suspenseTime = Mathf.Clamp(_captureSuspenseSeconds, 3f, 5f);
            float revealTime = Mathf.Max(.1f, _captureRevealSeconds);
            float absorbStart = throwTime + impactTime;
            float settleStart = absorbStart + absorbTime;
            float suspenseStart = settleStart + settleTime;
            float revealStart = suspenseStart + suspenseTime;
            float total = revealStart + revealTime;

            if (_itemPulse != null)
            {
                _itemPulse.sprite = prism?.Icon;
                _itemPulse.rectTransform.sizeDelta = Vector2.one * Mathf.Max(32f, _capturePrismSize);
                _itemPulse.color = Color.white;
                _itemPulse.gameObject.SetActive(_itemPulse.sprite != null);
            }
            PrepareCaptureRings(_itemPulse != null && _itemPulse.sprite != null);
            float elapsed = 0f;
            bool playedOpen = false, playedActivate = false, playedClose = false, playedLand = false, playedResult = false;
            int shakeBeat = -1;
            // The Prism lands and bounces for a moment before the tension shakes begin; the shakes share the remaining suspense time.
            float bounceTime = still ? 0f : Mathf.Min(.6f, suspenseTime * .2f), drop = Mathf.Max(20f, Mathf.Abs(rebound.y - resting.y));
            _captureSuccessCuePlayed = false;
            Vector3 World(Vector2 local) => arena != null ? arena.TransformPoint(arena.rect.min + local) : (Vector3)local;
            Vector2 previousPoint = from;
            float trailClock = 0f, moteCarry = 0f;
            bool openedBurst = false, resultBurst = false;
            AevarethUiRuntime.PlayCue(PrismCues.Throw);
            try
            {
                while (elapsed < total)
                {
                    Vector2 point;
                    float size = .9f, rotation = 0f, glow = 0f, enemyAmount = 0f, itemAlpha = 1f;
                    if (elapsed < throwTime)
                    {
                        float t = Mathf.Clamp01(elapsed / throwTime);
                        point = still ? target : Vector2.Lerp(from, target, t) + Vector2.up * (Mathf.Sin(t * Mathf.PI) * 125f);
                        rotation = still ? 0f : -240f * t;
                        size = Mathf.Lerp(.7f, 1f, t);
                    }
                    else if (elapsed < absorbStart)
                    {
                        float t = Mathf.Clamp01((elapsed - throwTime) / impactTime);
                        point = still ? target : Vector2.Lerp(target, rebound, Mathf.Sin(t * Mathf.PI * .5f));
                        rotation = still ? 0f : Mathf.Lerp(-240f, -360f, t);
                        glow = Mathf.Sin(t * Mathf.PI);
                        if (_enemyArt != null && !still)
                            _enemyArt.rectTransform.anchoredPosition = _enemyOrigin + Vector2.right * (Mathf.Sin(t * Mathf.PI) * 18f);
                        if (!playedOpen)
                        {
                            AevarethUiRuntime.PlayCue(PrismCues.Open);
                            AevarethUiRuntime.PlayCue(PrismCues.Element(prism != null ? prism.PrismElement : MapElement.Grass));
                            playedOpen = true;
                        }
                    }
                    else if (elapsed < settleStart)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (elapsed - absorbStart) / absorbTime);
                        point = still ? target : rebound;
                        enemyAmount = t;
                        size = 1f + .13f * Mathf.Sin(t * Mathf.PI);
                        glow = .55f + .45f * Mathf.Sin(t * Mathf.PI);
                        if (!playedActivate) { AevarethUiRuntime.PlayCue(PrismCues.Absorb); playedActivate = true; }
                    }
                    else if (elapsed < suspenseStart)
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (elapsed - settleStart) / settleTime);
                        // Gravity: the Prism accelerates into the ground instead of easing toward it.
                        point = still ? target : Vector2.Lerp(rebound, resting, t * t);
                        enemyAmount = 1f;
                        glow = .45f;
                        if (!playedClose) { AevarethUiRuntime.PlayCue(PrismCues.Close); playedClose = true; }
                    }
                    else if (elapsed < revealStart)
                    {
                        float since = elapsed - suspenseStart;
                        if (!playedLand) { AevarethUiRuntime.PlayCue(PrismCues.Land); playedLand = true; }
                        enemyAmount = 1f;
                        if (since < bounceTime)
                        {
                            // Two decaying bounces, timed to the three contacts of the landing cue (0, 0.23 and 0.41 s).
                            float lift = since < .23f ? drop * .14f * 4f * (since / .23f) * (1f - since / .23f) :
                                since < .41f ? drop * .055f * 4f * ((since - .23f) / .18f) * (1f - (since - .23f) / .18f) : 0f;
                            point = resting + Vector2.up * lift;
                            rotation = Mathf.Sin(since * 22f) * 4f * (1f - since / bounceTime);
                            glow = .45f;
                        }
                        else
                        {
                            float t = (since - bounceTime) / Mathf.Max(.1f, suspenseTime - bounceTime);
                            float beat = Mathf.Repeat(t * 3f, 1f);
                            float envelope = beat < .58f ? Mathf.Sin(beat / .58f * Mathf.PI) : 0f;
                            float shake = still ? 0f : Mathf.Sin(beat * Mathf.PI * 6f) * envelope;
                            point = (still ? target : resting) + Vector2.right * (shake * 14f);
                            rotation = shake * 17f;
                            glow = softFlash ? .32f : .3f + envelope * .3f;
                            int currentBeat = Mathf.Clamp(Mathf.FloorToInt(t * 3f), 0, 2);
                            if (currentBeat != shakeBeat) { AevarethUiRuntime.PlayCue(PrismCues.Shake(currentBeat)); shakeBeat = currentBeat; }
                        }
                    }
                    else
                    {
                        float t = Mathf.SmoothStep(0f, 1f, (elapsed - revealStart) / revealTime);
                        if (!playedResult)
                        {
                            // The outcome was committed before this presentation; announce it exactly as the reveal begins.
                            AevarethUiRuntime.PlayCue(_battle.Captured ? PrismCues.CaptureSuccess : PrismCues.CaptureFailure);
                            _captureSuccessCuePlayed = _battle.Captured;
                            playedResult = true;
                        }
                        point = still ? target : resting;
                        enemyAmount = _battle.Captured ? 1f : 1f - t;
                        size = _battle.Captured ? 1f + .25f * Mathf.Sin(t * Mathf.PI) : 1f + .18f * t;
                        itemAlpha = 1f - t;
                        glow = softFlash ? .25f * (1f - t) : Mathf.Sin(t * Mathf.PI) * .8f;
                    }
                    if (_enemyArt != null)
                    {
                        if (enemyAmount > 0f)
                        {
                            _enemyArt.rectTransform.localScale = still ? initialScale : initialScale * Mathf.Lerp(1f, .08f, enemyAmount);
                            _enemyArt.rectTransform.anchoredPosition = _enemyOrigin + (still ? Vector2.zero : (point - target) * enemyAmount);
                            var light = Color.Lerp(initialColor, element, enemyAmount * .65f);
                            light.a = initialColor.a * (1f - enemyAmount);
                            _enemyArt.color = light;
                        }
                        else if (elapsed >= revealStart) { _enemyArt.rectTransform.anchoredPosition = _enemyOrigin; _enemyArt.rectTransform.localScale = initialScale; _enemyArt.color = initialColor; }
                    }
                    if (_itemPulse != null && _itemPulse.sprite != null)
                    {
                        var rect = _itemPulse.rectTransform;
                        if (arena != null) rect.position = arena.TransformPoint(arena.rect.min + point);
                        else rect.anchoredPosition = point;
                        rect.localScale = Vector3.one * size;
                        rect.localRotation = Quaternion.Euler(0f, 0f, rotation);
                        _itemPulse.color = new Color(1f, 1f, 1f, itemAlpha);
                    }
                    if (_captureOrb != null)
                    {
                        _captureOrb.gameObject.SetActive(glow > .01f);
                        _captureOrb.anchoredPosition = _stageLayout != null
                            ? _stageLayout.ProjectToParent(point, _captureOrb.parent as RectTransform) : point;
                        _captureOrb.localScale = Vector3.one * (.72f + glow * .2f);
                        if (_captureRings != null)
                            for (int i = 0; i < _captureRings.Length; i++)
                            {
                                Color color = Color.Lerp(_captureRingColors[i], element, .65f);
                                color.a = _captureRingColors[i].a * glow;
                                _captureRings[i].color = color;
                            }
                    }
                    if (_captureMotes != null && !still)
                    {
                        float dt = Time.unscaledDeltaTime, density = softFlash ? .5f : 1f;
                        Vector3 prismWorld = World(point);
                        if (elapsed < throwTime)
                        {
                            trailClock -= dt;
                            if (trailClock <= 0f) { trailClock = .05f; _captureMotes.Trail(prismWorld, World(previousPoint), Mathf.CeilToInt(2 * density), .4f, element); }
                        }
                        else if (elapsed < absorbStart)
                        {
                            if (!openedBurst) { openedBurst = true; _captureMotes.Burst(prismWorld, Mathf.CeilToInt(14 * density), 95f, .55f, element); }
                        }
                        else if (elapsed < settleStart)
                        {
                            // The monster dissolves into energy that is drawn into the half-open Prism.
                            moteCarry += 60f * density * dt;
                            int count = Mathf.FloorToInt(moteCarry); moteCarry -= count;
                            if (count > 0) _captureMotes.Stream(World(target), prismWorld, count, Mathf.Lerp(70f, 20f, enemyAmount), .45f, element);
                        }
                        else if (elapsed >= revealStart)
                        {
                            if (_battle.Captured)
                            {
                                if (!resultBurst) { resultBurst = true; _captureMotes.Burst(prismWorld, Mathf.CeilToInt(16 * density), 115f, .7f, element); }
                            }
                            else if (elapsed - revealStart < .3f)
                            {
                                // A failed capture releases the monster back out of the Prism.
                                moteCarry += 70f * density * dt;
                                int count = Mathf.FloorToInt(moteCarry); moteCarry -= count;
                                if (count > 0) _captureMotes.Stream(prismWorld, World(target), count, 14f, .4f, element);
                            }
                        }
                        previousPoint = point;
                    }
                    elapsed += Time.unscaledDeltaTime;
                    yield return null;
                }
            }
            finally { ResetCapturePresentation(); }
        }

        private void PrepareCaptureRings(bool hasPrismSprite)
        {
            if (_captureOrb == null) return;
            _captureRings = _captureOrb.GetComponentsInChildren<BattleRingGraphic>(true);
            _captureRingColors = new Color[_captureRings.Length];
            for (int i = 0; i < _captureRings.Length; i++) _captureRingColors[i] = _captureRings[i].color;
            _captureRune = _captureOrb.Find("Capture Rune");
            if (_captureRune != null)
            {
                _captureRuneWasActive = _captureRune.gameObject.activeSelf;
                if (hasPrismSprite) _captureRune.gameObject.SetActive(false);
            }
        }

        private void ResetCapturePresentation()
        {
            _captureMotes?.Clear();
            if (_itemPulse != null)
            {
                _itemPulse.gameObject.SetActive(false);
                _itemPulse.rectTransform.localScale = Vector3.one;
                _itemPulse.rectTransform.localRotation = Quaternion.identity;
                _itemPulse.color = Color.white;
            }
            if (_captureRune != null) _captureRune.gameObject.SetActive(_captureRuneWasActive);
            _captureRune = null;
            if (_captureRings != null && _captureRingColors != null)
                for (int i = 0; i < _captureRings.Length; i++)
                    if (_captureRings[i] != null) _captureRings[i].color = _captureRingColors[i];
            _captureRings = null; _captureRingColors = null;
            if (_captureOrb != null)
            {
                _captureOrb.gameObject.SetActive(false);
                _captureOrb.localScale = Vector3.one;
                _captureOrb.localRotation = Quaternion.identity;
            }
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
            if (_resultSequence != null && _progressionController != null && _progressionController.IsPlaying) return;
            if (_skillPanel != null) _skillPanel.Close(false);
            if (_skillEffect != null) _skillEffect.ResetEffect();
            if (_cinematicPlayer != null) _cinematicPlayer.ResetPresentation();
            SetControls(false);
            SetGrowthVisible(false);
            if (_battle != null)
            {
                ResolveResult();
                string description = _battle.Captured
                    ? $"{_encounter.Enemy.GetFormName(_battle.EnemyStage)} joined your collection."
                    : _battle.Victory ? "The path ahead is now open." :
                    _battle.PlayerHp <= 0 ? "Your companion fainted and will sleep until it recovers to full HP." :
                    NeedsFarmRecovery() ? ExhaustedMovesNotice :
                    "Your companion is safe. The encounter is waiting on the map.";
                if (_saveFailed) description = "The battle result is ready, but progress could not be saved. Return to Map will try saving again.";
                else if (_resolved && _world.Progress.Coins > _coinsBeforeBattle)
                    description += "\n+" + (_world.Progress.Coins - _coinsBeforeBattle) + " coins earned.";
                SetText(_resultDescription, description);
                ApplyCommittedResultFeedback();
                if (_resolved && _battle.Victory && _playerMonster != null)
                {
                    var record = FindBattleProgression(_playerMonster.Id);
                    if (record != null)
                        ShowGrowth(_playerMonster, record.BeforeExperience, record.AfterExperience, record.EarnedExperience);
                }
            }
            ShowResultPanel();
            if (!_resultEntrancePlayed && _battle != null && !_battle.Captured &&
                (_battle.Victory || _battle.PlayerHp <= 0))
            {
                _resultEntrancePlayed = true;
                if (Application.isPlaying && isActiveAndEnabled && !AevarethUiPreferences.ReducedMotion && _resultCanvasGroup != null)
                    StartCoroutine(RevealResult(_battle.Victory));
                else ResetResultEntrance();
            }
            if (_returnButton != null)
            {
                bool automaticCapture = _battle != null && _battle.Captured && _resolved && !_saveFailed && _captureResultCard != null;
                _returnButton.gameObject.SetActive(!automaticCapture);
                _returnButton.interactable = !_loading;
                Text label = _returnButton.GetComponentInChildren<Text>(true);
                if (label != null) label.text = _battle != null && !_battle.Victory && NeedsFarmRecovery() ? "BACK TO HOME" : "CONTINUE";
            }
            if (_resultSequence != null) { StopCoroutine(_resultSequence); _resultSequence = null; }
            StopCaptureResult();
            ResetResultMotion();
            PresentResultModal();
            if (_progressionController != null && _resolved && _battle != null && _battle.Victory &&
                _world.LastBattleProgression.Count > 0)
            {
                foreach (var record in _world.LastBattleProgression)
                    if (_world.HasPendingProgressionFor(record.MonsterId))
                    {
                        _resultRequiresProgression = true;
                        break;
                    }
                _progressionController.CompletionFocus = _returnButton;
                if (_resultProgressionGroup != null)
                { _resultProgressionGroup.alpha = 0f; _resultProgressionGroup.interactable = false; _resultProgressionGroup.blocksRaycasts = false; }
                _progressionController.Present(_world.LastBattleProgression, !_growthPresented || _resultRequiresProgression,
                    _world, AppRoot.Instance?.Profile.StarterId, _monsters);
                _growthPresented = true;
                if (_progressionController.IsPlaying && Application.isPlaying && isActiveAndEnabled)
                {
                    // The Victory card stays open for the whole queue; Continue is offered only once every event finished.
                    if (_returnButton != null) _returnButton.interactable = false;
                    CaptureResultMotion();
                    UpdateResultProgression(0f);
                    _resultSequence = StartCoroutine(ShowResultProgression());
                    return;
                }
                _progressionController.gameObject.SetActive(false);
                _resultRequiresProgression = false;
            }
            else if (_progressionController != null) _progressionController.Hide();
            PresentCaptureResult();
        }

        private IEnumerator ShowResultProgression()
        {
            float levelElapsed = 0f;
            while (_progressionController != null && _progressionController.IsPlaying)
            {
                if (_progressionController.Phase == ProgressionPhase.LevelUp) levelElapsed += Time.unscaledDeltaTime;
                else levelElapsed = 0f;
                UpdateResultProgression(levelElapsed);
                yield return null;
            }
            _resultSequence = null;
            ResetResultMotion();
            if (_progressionController != null) _progressionController.gameObject.SetActive(false);
            PresentResultModal();
            PresentCaptureResult();
        }

        private void PresentResultModal()
        {
            _resultRequiresProgression = false;
            if (_returnButton != null) _returnButton.interactable = !_loading;
            if (_resultProgressionBackdrop != null) _resultProgressionBackdrop.SetActive(false);
            Canvas.ForceUpdateCanvases();
            RefreshResultModal();
            if (EventSystem.current != null && _returnButton != null && _returnButton.isActiveAndEnabled)
                EventSystem.current.SetSelectedGameObject(_returnButton.gameObject);
        }

        private void ApplyCommittedResultFeedback()
        {
            if (!_resolved || _battle == null || _resultFeedbackPlayed) return;
            // ResolveBattle is the commit boundary. A failed save, preview, repeated
            // refresh or reopened panel cannot announce an earned result twice.
            _resultFeedbackPlayed = true;
            if (_battle.Captured) { if (!_captureSuccessCuePlayed) AevarethUiRuntime.PlayCue(PrismCues.CaptureSuccess); }
            else if (_battle.Victory) AevarethUiRuntime.PlayCue("ui_victory");
            else if (_battle.PlayerHp <= 0) AevarethUiRuntime.PlayCue("ui_defeat");
        }

        private MonsterProgressionRecord FindBattleProgression(string monsterId)
        {
            if (_world != null)
                foreach (var record in _world.LastBattleProgression)
                    if (record.MonsterId == monsterId) return record;
            return null;
        }

        private IEnumerator RevealResult(bool victory)
        {
            float duration = Mathf.Max(.05f, victory ? _victoryRevealSeconds : _defeatRevealSeconds);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (AevarethUiPreferences.ReducedMotion) break;
                ApplyResultEntranceFrame(elapsed / duration, victory);
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            ResetResultEntrance();
        }

        private void ApplyResultEntranceFrame(float progress, bool victory)
        {
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress));
            if (_resultCanvasGroup != null) _resultCanvasGroup.alpha = eased;
        }

        private void ResetResultEntrance()
        {
            if (_resultCanvasGroup != null) _resultCanvasGroup.alpha = 1f;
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
            if (!isActiveAndEnabled || _loading || _busy || _adExitPending || _resultRequiresProgression || ProgressionPlaying ||
                (_battle != null && !_battle.IsOver)) return;
            if (_saveFailed)
            {
                _resolved = _world.ResolveBattle(_battle);
                _saveFailed = !_resolved;
                if (_saveFailed)
                {
                    SetResultNotice("The battle result could not be saved yet. Please try again.");
                    return;
                }
                ShowResult();
                if (_resultRequiresProgression || ProgressionPlaying) return;
            }
            if (!_adExitConsidered && CanOfferAdBonus)
            {
                _adExitConsidered = true; _adExitPending = true;
                var ads = Aevareth.Core.Advertising.AdvertisingService.Instance;
                if (ads != null && ads.TryTransition(Aevareth.Core.Advertising.AdTransition.VictoryExit, true,
                    () => { _adExitPending = false; ReturnToMap(); })) return;
                _adExitPending = false;
            }
            if (_battle == null && _encounter != null) _world.CancelEncounter();
            string destination = _battle != null && !_battle.Victory && NeedsFarmRecovery()
                ? "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity" : _mapScenePath;
            if (string.IsNullOrWhiteSpace(destination) || !Application.CanStreamedLevelBeLoaded(destination))
            {
                SetResultNotice("The world map is unavailable. Please try again.");
                Debug.LogError("Adventure world map scene is not enabled: " + _mapScenePath, this);
                return;
            }
            if (_progressionController != null) _progressionController.SkipAnimation();
            _loading = true;
            if (_returnButton != null) _returnButton.interactable = false;
            try
            {
                if (_battle != null && destination == _mapScenePath) _world.RequestExplorationReturn();
                bool wildBattle = destination == _mapScenePath && _battle != null && _encounter != null && !_encounter.IsTrainer &&
                    _encounter.Node != null && _encounter.Node.Trigger == NodeTrigger.Wild && _encounter.Enemy != null;
                var operation = wildBattle
                    ? GildedLoadingScreen.LoadBattleIrisAsync(destination, _encounter.Enemy.Element, LoadSceneMode.Single)
                    : GildedLoadingScreen.LoadSceneAsync(destination, LoadSceneMode.Single);
                if (operation == null) throw new InvalidOperationException("Unity did not start loading the world map.");
                if (_battle == null || destination != _mapScenePath)
                {
                    _world.ConsumePlatformerReturnIntent();
                    _world.ClearBattleReturnPosition();
                }
            }
            catch (Exception exception)
            {
                if (_battle != null) _world.ConsumeExplorationReturnIntent();
                _loading = false;
                if (_returnButton != null) _returnButton.interactable = true;
                SetResultNotice("The world map could not open. Please try again.");
                Debug.LogException(exception, this);
            }
        }

        private void Refresh() => Refresh(true);

        private void Refresh(bool updateHealth, MapDefinition previewMap = null)
        {
            if (_battle == null) return;
            if (updateHealth) RefreshFighterPresentation(previewMap);
            if (updateHealth) SetDisplayedHp(_battle.PlayerHp, _battle.EnemyHp);
            if (updateHealth)
            {
                SetText(_enemyIntent, "INTENT: " + _battle.EnemyIntent);
                if (_statusPresentation == null)
                    _statusPresentation = GetComponent<SkillStatusController>();
                if(_statusPresentation==null){Debug.LogError("Battle requires its authored skill status controller.",this);return;}
                _statusPresentation.Configure(_cinematicPlayer != null ? _cinematicPlayer.Catalog : null, _playerArt, _enemyArt, _stageLayout);
                // Reconcile the completed atomic turn with the final HUD. Authored activations
                // can already have revealed their own view at the confirmed activation marker.
                _statusPresentation.Synchronize(_battle);
                RefreshStatusHud();
                RefreshPassiveIndicators();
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

        private void RefreshStatusHud(bool playerPhase = false)
        {
            UpdateStatusLabel(_playerStatus, false);
            UpdateStatusLabel(_enemyStatus, true);
            RefreshConditionHud(playerPhase);
            RefreshHealthEffectIcons();
        }

        private void RefreshHealthEffectIcons()
        {
            UpdateEffectIcon(_playerHealthPanel, false, _playerCondition);
            UpdateEffectIcon(_enemyHealthPanel, true, _enemyCondition);
        }

        private void UpdateEffectIcon(MonsterHealthPanel panel, bool enemy, Text condition)
        {
            SkillRole? role = _statusPresentation?.HudRole(enemy);
            if (!role.HasValue && condition != null && condition.gameObject.activeSelf) role = SkillRole.Debuff;
            panel?.SetEffect(role);
        }

        private void UpdateStatusLabel(Text target, bool enemy)
        {
            if (target == null) return;
            string label = _statusPresentation != null
                ? _statusPresentation.HudSummary(enemy, target.supportRichText) : string.Empty;
            SetText(target, label);
            target.gameObject.SetActive(label.Length > 0 && !_battle.IsOver);
        }

        private void SetDisplayedHp(int playerHp, int enemyHp)
        {
            if (_battle == null) return;
            if (_enemyHealthPanel != null) _enemyHealthPanel.SetHealth(enemyHp, _battle.EnemyMaxHp);
            else { SetText(_enemyHp, $"{enemyHp} / {_battle.EnemyMaxHp}"); SetFill(_enemyHpFill, enemyHp, _battle.EnemyMaxHp); }
            if (_playerHealthPanel != null) _playerHealthPanel.SetHealth(playerHp, _battle.PlayerMaxHp);
            else { SetText(_playerHp, $"{playerHp} / {_battle.PlayerMaxHp}"); SetFill(_playerHpFill, playerHp, _battle.PlayerMaxHp); }
        }

        private void SetInterpolatedHp(float playerHp, float enemyHp)
        {
            SetDisplayedHp(Mathf.RoundToInt(playerHp), Mathf.RoundToInt(enemyHp));
            if (_playerHealthPanel != null && _playerHealthPanel.HealthFill != null)
                _playerHealthPanel.HealthFill.fillAmount = Mathf.Clamp01(playerHp / Mathf.Max(1, _battle.PlayerMaxHp));
            if (_enemyHealthPanel != null && _enemyHealthPanel.HealthFill != null)
                _enemyHealthPanel.HealthFill.fillAmount = Mathf.Clamp01(enemyHp / Mathf.Max(1, _battle.EnemyMaxHp));
        }

        private void SetControls(bool enabled)
        {
            enabled &= !_itemMenuOpen && !_partyMenuOpen && (_retreatConfirmation == null || !_retreatConfirmation.activeSelf) && (_battle == null || !_battle.NeedsPlayerReplacement);
            bool panelOpen = _skillPanel != null && _skillPanel.IsOpen && !_skillPanel.Inline;
            if (_switchButton != null)
            {
                bool available = false;
                if (_battle != null) for (int i = 0; i < _battle.PlayerPartyCount; i++)
                    if (_battle.CanSwitchPlayer(i)) { available = true; break; }
                _switchButton.interactable = enabled && available && !panelOpen;
            }
            if (_itemButton != null) _itemButton.interactable = enabled;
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
            _capturePresentationPending = false;
            ResetCapturePresentation();
            if (_skillPanel != null) _skillPanel.SetCapturePending(false);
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
            BindPartyControls(true);
            _boundButtons = new[] { _fightButton, _skillButton, _captureButton, _retreatButton, _returnButton };
            BindResultStats(true);
            if (_boundButtons[0] != null) _boundButtons[0].onClick.AddListener(Fight);
            if (_boundButtons[1] != null) _boundButtons[1].onClick.AddListener(Skill);
            if (_boundButtons[2] != null) _boundButtons[2].onClick.AddListener(Capture);
            if (_boundButtons[3] != null) _boundButtons[3].onClick.AddListener(Retreat);
            if (_retreatYes != null) _retreatYes.onClick.AddListener(ConfirmRetreat);
            if (_retreatNo != null) _retreatNo.onClick.AddListener(CancelRetreat);
            if (_boundButtons[4] != null) _boundButtons[4].onClick.AddListener(ReturnToMap);
        }

        private void UnbindButtons()
        {
            if (_retreatYes != null) _retreatYes.onClick.RemoveListener(ConfirmRetreat);
            if (_retreatNo != null) _retreatNo.onClick.RemoveListener(CancelRetreat);
            BindPartyControls(false);
            if (_boundButtons == null) return;
            BindResultStats(false);
            if (_boundButtons[0] != null) _boundButtons[0].onClick.RemoveListener(Fight);
            if (_boundButtons[1] != null) _boundButtons[1].onClick.RemoveListener(Skill);
            if (_boundButtons[2] != null) _boundButtons[2].onClick.RemoveListener(Capture);
            if (_boundButtons[3] != null) _boundButtons[3].onClick.RemoveListener(Retreat);
            if (_boundButtons[4] != null) _boundButtons[4].onClick.RemoveListener(ReturnToMap);
            _boundButtons = null;
        }

        /// <summary>Samples a real battle presentation for editor captures without sessions, saves, or turns.</summary>
        public void PreviewBattle(MapDefinition map, MonsterDefinition enemy, MonsterDefinition player, bool showSkills,
            int playerExperience = 0, int enemyLevel = 1, IReadOnlyList<BattleSkill> previewSkills = null)
        {
            if (Application.isPlaying || enemy == null || player == null) return;
            if (_skillPanel != null) _skillPanel.Close(false);
            _battle = new BattleState(player, enemy, false, 0,
                MonsterGrowth.LevelFromExperience(playerExperience), enemyLevel,
                equippedSkills: previewSkills);
            PreparePresentation(map);
            SetArt(_enemyArt, enemy.GetFrontForLevel(_battle.EnemyLevel));
            SetArt(_playerArt, player.GetBackForLevel(_battle.PlayerLevel));
            SetFighterIdentity(_enemyHealthPanel, _enemyName, _enemyElementIcon, enemy, _battle.EnemyLevel, _battle.EnemyStage);
            SetFighterIdentity(_playerHealthPanel, _playerName, _playerElementIcon, player, _battle.PlayerLevel, _battle.PlayerStage);
            if (_stageLayout != null) _stageLayout.Configure(map, enemy, player, _battle.EnemyLevel, _battle.PlayerLevel);
            if (_enemyArt != null) _enemyOrigin = _enemyArt.rectTransform.anchoredPosition;
            if (_playerArt != null) _playerOrigin = _playerArt.rectTransform.anchoredPosition;
            SetText(_encounterType, "WILD ENCOUNTER");
            SetText(_locationLabel, map != null ? map.DisplayName : "AEVARETH");
            SetText(_message, string.Empty);
            if (_resultPanel != null) _resultPanel.SetActive(false);
            SetGrowthVisible(false);
            ResetArt();
            if (_skillPanel != null)
            {
                _skillPanel.Configure(_battle, null, null);
                if (showSkills) _skillPanel.Open(null);
            }
            Refresh(true, map);
            // Editor previews have no session encounter; author the visible wild-battle controls enabled.
            if (_captureButton != null) _captureButton.interactable = !_battle.IsOver;
            if (_retreatButton != null) _retreatButton.interactable = !_battle.IsOver;
            if (_skillPanel != null) _skillPanel.SetInteraction(!_battle.IsOver);
        }

        /// <summary>Samples the saved-result presentation without creating a session or awarding experience.</summary>
        public void PreviewBattleGrowth(MonsterDefinition player, int previousExperience, int newExperience, int awarded)
        {
            if (Application.isPlaying || player == null) return;
            if (_resultCard != null) _resultCard.SetActive(false);
            if (_skillPanel != null) _skillPanel.Close(false);
            if (_skillEffect != null) _skillEffect.ResetEffect();
            SetControls(false);
            SetText(_resultDescription, "The path ahead is now open.\n+20 coins earned.");
            ShowGrowth(player, previousExperience, newExperience, awarded);
            ShowResultPanel();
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
            MonsterStats current = StatsForLevel(level);
            MonsterStats previous = StatsForLevel(previousLevel);
            MonsterStats StatsForLevel(int atLevel) =>
                MonsterStats.For(player, atLevel, allocation, _world?.Progress.GetMonsterStage(player, atLevel) ?? 0);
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
            int stage = _world != null ? _world.Progress.GetMonsterStage(player, level) : player.GetEvolutionStage(level);
            int previousStage = _world != null ? _world.Progress.GetMonsterStage(player, previousLevel) : player.GetEvolutionStage(previousLevel);
            if (stage > previousStage)
                stats = $"EVOLVED TO STAGE {stage}!  HP {hp}    OFF {attack}";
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

        private void SetGrowthVisible(bool visible)
        {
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
        {if(target==null)return;target.text=value;}
        private void SetFighterIdentity(MonsterHealthPanel panel, Text name, Image element, MonsterDefinition monster, int level, int stage)
        {
            if (panel != null) { panel.SetIdentity(monster, level, stage); return; }
            SetMonsterElementIcon(element, monster);
            SetText(name, monster.GetFormName(stage).ToUpperInvariant() + "  LV. " + level);
        }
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

        private enum BattleAction { Attack, Skill, Capture, Retreat, Item, Switch }
    }
}
