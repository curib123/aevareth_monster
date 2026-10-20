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
    public sealed class BattleScreen : MonoBehaviour
    {
        [SerializeField] private MonsterDefinition[] _monsters = Array.Empty<MonsterDefinition>();
        [SerializeField] private Image _background;
        [SerializeField] private Image _enemyArt;
        [SerializeField] private Image _playerArt;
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
        [SerializeField] private Text _message;
        [SerializeField] private Text _feedback;
        [SerializeField] private RectTransform _captureOrb;
        [SerializeField] private Image _hitFlash;
        [SerializeField] private Button _fightButton;
        [SerializeField] private Button _skillButton;
        [SerializeField] private Button _captureButton;
        [SerializeField] private Button _retreatButton;
        [SerializeField] private GameObject _resultPanel;
        [SerializeField] private Text _resultTitle;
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
        private bool _resolutionAttempted;
        private bool _saveFailed;
        private bool _loading;
        private int _coinsBeforeBattle;
        private int _experienceBeforeBattle;
        private Vector2 _enemyOrigin;
        private Vector2 _playerOrigin;
        private Button[] _boundButtons;

        public BattleState State => _battle;

        private void OnEnable()
        {
            if (!Application.isPlaying) return;
            BindButtons();
            if (_initialized)
            {
                Refresh();
                if (_battle == null || _battle.IsOver) ShowResult();
                else if (EventSystem.current != null && _fightButton != null)
                    EventSystem.current.SetSelectedGameObject(_fightButton.gameObject);
            }
        }

        private void Start()
        {
            BindButtons();
            Initialize();
        }

        private void OnDisable()
        {
            UnbindButtons();
            if (_skillPanel != null) _skillPanel.Close(false);
            if (_skillEffect != null) _skillEffect.ResetEffect();
            if (!_initialized) return;
            StopAllCoroutines();
            _busy = false;
            ResetArt();
        }

        private void Update()
        {
            if (!_initialized || _busy || _battle == null || _battle.IsOver) return;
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
                _battle = new BattleState(player, _encounter.Enemy, _encounter.IsTrainer, Environment.TickCount,
                    _world.Progress.GetMonsterLevel(player.Id), _encounter.Level);
            }
            catch (ArgumentException)
            {
                SetText(_resultTitle, "Encounter unavailable");
                SetText(_resultDescription, "This encounter needs a healthy companion. Return to the map and choose another location.");
                ShowResult();
                return;
            }
            // Discovery starts when the valid encounter is actually presented, not when
            // a map preview is opened. A failed write is retried with the battle result.
            _world.RecordEncounterSeen();
            if (_background != null && _encounter.Map != null && _encounter.Map.BattleArt != null)
                _background.sprite = _encounter.Map.BattleArt;
            if (TryGetComponent<PortraitFrame>(out var frame)) frame.ApplyLayout();
            SetArt(_enemyArt, _encounter.Enemy.Front);
            SetArt(_playerArt, player.Back != null ? player.Back : player.Front);
            if (_stageLayout != null) _stageLayout.Configure(_encounter.Map, _encounter.Enemy, player);
            // Configure fits each visible silhouette and moves its pivot to the feet.
            if (_enemyArt != null) _enemyOrigin = _enemyArt.rectTransform.anchoredPosition;
            if (_playerArt != null) _playerOrigin = _playerArt.rectTransform.anchoredPosition;
            bool isBoss = _encounter.Node.Trigger == NodeTrigger.Boss;
            SetText(_encounterType, isBoss ? "GUARDIAN CHALLENGE" : _encounter.IsTrainer ? "TRAINER CHALLENGE" : "WILD ENCOUNTER");
            SetText(_locationLabel, _encounter.Map != null ? _encounter.Map.DisplayName : "AEVARETH");
            SetText(_enemyName, $"{_encounter.Enemy.DisplayName}  Lv. {_battle.EnemyLevel}");
            SetText(_playerName, $"{player.DisplayName}  Lv. {_battle.PlayerLevel}");
            SetText(_message, isBoss ? "The Crown Guardian awaits. Show the strength of your bond."
                : _encounter.IsTrainer
                ? "A trainer challenges your companion. Choose your move."
                : $"A wild {_encounter.Enemy.DisplayName} appeared! Weaken it to improve your capture chance.");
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
            if (EventSystem.current != null && _fightButton != null)
                EventSystem.current.SetSelectedGameObject(_fightButton.gameObject);
        }

        public void Fight() => BeginAction(BattleAction.Attack);
        public void Skill()
        {
            if (!CanAct() || _skillPanel == null) return;
            if (_skillPanel.IsOpen)
            {
                _skillPanel.Close();
                return;
            }
            _skillPanel.Configure(_battle, ChooseSkill, Refresh);
            _skillPanel.Open(_skillButton != null ? _skillButton.gameObject : null);
            Refresh();
        }
        public void Capture() => BeginAction(BattleAction.Capture);
        public void Retreat() => BeginAction(BattleAction.Retreat);

        private bool CanAct() => isActiveAndEnabled && _initialized && _battle != null &&
            !_battle.IsOver && !_busy && !_loading;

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
            if (!CanAct() || (_skillPanel != null && _skillPanel.IsOpen)) return;
            if (action == BattleAction.Capture && _encounter.IsTrainer) return;
            _busy = true;
            StartCoroutine(PerformAction(action));
        }

        private IEnumerator PerformAction(BattleAction action, int skillIndex = -1)
        {
            _busy = true;
            int previousEnemyHp = _battle.EnemyHp;
            int previousPlayerHp = _battle.PlayerHp;
            switch (action)
            {
                case BattleAction.Attack: _battle.Attack(false); break;
                case BattleAction.Skill:
                    if (!_battle.TryUseSkill(skillIndex))
                    {
                        _busy = false;
                        Refresh();
                        yield break;
                    }
                    break;
                case BattleAction.Capture: _battle.TryCapture(); break;
                case BattleAction.Retreat: _battle.Retreat(); break;
            }
            // Resolve before yielding so disabling or unloading the view cannot skip saved battle results.
            if (_battle.IsOver) ResolveResult();
            Refresh();
            SetControls(false);
            SetText(_message, _battle.LastMessage);
            if (action == BattleAction.Capture)
            {
                yield return AnimateCapture();
            }
            else if (action == BattleAction.Skill)
            {
                yield return AnimateSkill(skillIndex, previousEnemyHp - _battle.EnemyHp);
            }
            else if (action != BattleAction.Retreat)
            {
                yield return AnimateStrike(_playerArt, _playerOrigin, new Vector2(65f, 65f),
                    _enemyArt, previousEnemyHp - _battle.EnemyHp, action == BattleAction.Skill);
            }
            if (previousPlayerHp > _battle.PlayerHp && !_battle.Captured)
                yield return AnimateStrike(_enemyArt, _enemyOrigin, new Vector2(-45f, -45f),
                    _playerArt, previousPlayerHp - _battle.PlayerHp, false);
            _busy = false;
            ResetArt();
            Refresh();
            if (_battle.IsOver) ShowResult();
            else if (EventSystem.current != null && _fightButton != null)
                EventSystem.current.SetSelectedGameObject(_fightButton.gameObject);
        }

        private IEnumerator AnimateSkill(int index, int damage)
        {
            const float duration = 0.8f;
            BattleSkill skill = _battle.Skills[index];
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                float cast = Mathf.Sin(Mathf.Clamp01(progress / 0.62f) * Mathf.PI);
                float impact = progress < 0.62f ? 0f : Mathf.Sin((progress - 0.62f) / 0.38f * Mathf.PI);
                if (_playerArt != null)
                {
                    _playerArt.rectTransform.anchoredPosition = _playerOrigin + new Vector2(18f, 12f) * cast;
                    _playerArt.rectTransform.localScale = Vector3.one * (1f + cast * 0.055f);
                }
                if (_enemyArt != null)
                    _enemyArt.color = Color.Lerp(Color.white, BattleSkillGraphic.ElementColor(skill.Element), impact * 0.7f);
                if (_skillEffect != null)
                    _skillEffect.Preview(skill.Element, VisualCenter(_playerArt, _playerOrigin),
                        VisualCenter(_enemyArt, _enemyOrigin), progress, skill.PowerPercent);
                if (_hitFlash != null)
                {
                    Color tint = BattleSkillGraphic.ElementColor(skill.Element);
                    tint.a = impact * 0.1f;
                    _hitFlash.color = tint;
                }
                if (_feedback != null)
                {
                    _feedback.gameObject.SetActive(progress >= 0.62f);
                    _feedback.text = damage > 0 ? "-" + damage : string.Empty;
                    _feedback.color = BattleSkillGraphic.ElementColor(skill.Element);
                    Vector2 top = _stageLayout != null ? _stageLayout.VisualTop(_enemyArt) : _enemyOrigin + Vector2.up * 190f;
                    _feedback.rectTransform.anchoredPosition = new Vector2(top.x,
                        Mathf.Min(1595f, top.y + 30f + impact * 20f));
                }
                if (_stageLayout != null) _stageLayout.SyncGrounding();
                yield return null;
            }
            ResetArt();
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
                _feedback.text = damage > 0 ? "-" + damage : "";
                _feedback.color = special ? new Color(1f, 0.84f, 0.35f) : Color.white;
                Vector2 targetTop = _stageLayout != null ? _stageLayout.VisualTop(target)
                    : target == _enemyArt ? _enemyOrigin + Vector2.up * 190f : _playerOrigin + Vector2.up * 150f;
                _feedback.rectTransform.anchoredPosition = new Vector2(targetTop.x, Mathf.Min(1595f, targetTop.y + 30f));
            }
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float pulse = Mathf.Sin(t * Mathf.PI);
                if (attacker != null)
                {
                    attacker.rectTransform.anchoredPosition = origin + direction * pulse;
                    attacker.rectTransform.localScale = Vector3.one * (1f + pulse * (special ? 0.09f : 0.035f));
                }
                if (target != null) target.color = Color.Lerp(Color.white, new Color(1f, 0.4f, 0.35f), pulse * 0.75f);
                if (_hitFlash != null) _hitFlash.color = new Color(0.2f, 0.85f, 1f, special ? pulse * 0.15f : 0f);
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
            float elapsed = 0f;
            const float duration = 0.8f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                if (_enemyArt != null)
                {
                    _enemyArt.color = Color.Lerp(Color.white, new Color(0.3f, 0.9f, 1f, _battle.Captured ? 0.2f : 1f), t);
                    if (_battle.Captured) _enemyArt.rectTransform.localScale = Vector3.one * (1f - t * 0.8f);
                }
                if (_captureOrb != null)
                {
                    Vector2 to = _stageLayout != null ? _stageLayout.VisualCenter(_enemyArt) : _enemyOrigin;
                    _captureOrb.anchoredPosition = Vector2.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                    _captureOrb.localScale = Vector3.one * (0.35f + Mathf.Sin(t * Mathf.PI) * 0.9f);
                    _captureOrb.localRotation = Quaternion.Euler(0f, 0f, t * 240f);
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
            _resolved = _world.ResolveEncounter(_battle.Victory, _battle.Captured);
            _saveFailed = !_resolved;
        }

        private void ShowResult()
        {
            if (_skillPanel != null) _skillPanel.Close(false);
            if (_skillEffect != null) _skillEffect.ResetEffect();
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
                    _battle.PlayerHp <= 0 ? "Your companion needs a rest. You can challenge this node again." :
                    "Your companion is safe. The encounter is waiting on the map.";
                if (_saveFailed) description = "The battle result is ready, but progress could not be saved. Return to Map will try saving again.";
                else if (_resolved && _world.Progress.Coins > _coinsBeforeBattle)
                    description += "\n+" + (_world.Progress.Coins - _coinsBeforeBattle) + " coins earned.";
                SetText(_resultTitle, title);
                SetText(_resultDescription, description);
                if (_resolved && _battle.Victory && _playerMonster != null && _encounter != null &&
                    _encounter.CompanionId == _playerMonster.Id)
                {
                    int experience = _world.Progress.GetMonsterExperience(_playerMonster.Id);
                    ShowGrowth(_playerMonster, _experienceBeforeBattle, experience,
                        Math.Max(0, experience - _experienceBeforeBattle));
                }
            }
            if (_resultPanel != null) _resultPanel.SetActive(true);
            if (_returnButton != null) _returnButton.interactable = !_loading;
            if (EventSystem.current != null && _returnButton != null)
                EventSystem.current.SetSelectedGameObject(_returnButton.gameObject);
        }

        public void ReturnToMap()
        {
            if (!isActiveAndEnabled || _loading || _busy || (_battle != null && !_battle.IsOver)) return;
            if (_saveFailed)
            {
                _resolved = _world.ResolveEncounter(_battle.Victory, _battle.Captured);
                _saveFailed = !_resolved;
                if (_saveFailed)
                {
                    SetText(_resultDescription, "The battle result could not be saved yet. Please try Return to Map again.");
                    return;
                }
                ShowResult();
            }
            if (_battle == null && _encounter != null) _world.CancelEncounter();
            if (string.IsNullOrWhiteSpace(_mapScenePath) || !Application.CanStreamedLevelBeLoaded(_mapScenePath))
            {
                SetText(_resultDescription, "The world map is unavailable. Please try again.");
                Debug.LogError("Adventure world map scene is not enabled: " + _mapScenePath, this);
                return;
            }
            _loading = true;
            if (_returnButton != null) _returnButton.interactable = false;
            try
            {
                if (_battle != null) _world.RequestExplorationReturn();
                if (SceneManager.LoadSceneAsync(_mapScenePath, LoadSceneMode.Single) == null)
                    throw new InvalidOperationException("Unity did not start loading the world map.");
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

        private void Refresh()
        {
            if (_battle == null) return;
            SetText(_enemyHp, $"{_battle.EnemyHp} / {_battle.EnemyMaxHp}");
            SetText(_playerHp, $"{_battle.PlayerHp} / {_battle.PlayerMaxHp}");
            SetFill(_enemyHpFill, _battle.EnemyHp, _battle.EnemyMaxHp);
            SetFill(_playerHpFill, _battle.PlayerHp, _battle.PlayerMaxHp);
            SetText(_energyText, $"{_battle.PlayerEnergy} / {_battle.PlayerMaxEnergy}");
            SetFill(_energyFill, _battle.PlayerEnergy, _battle.PlayerMaxEnergy);
            if (_skillPanel != null && _skillPanel.IsOpen) _skillPanel.Refresh();
            SetControls(isActiveAndEnabled && !_busy && !_loading && !_battle.IsOver);
        }

        private void SetControls(bool enabled)
        {
            bool panelOpen = _skillPanel != null && _skillPanel.IsOpen;
            if (_fightButton != null) _fightButton.interactable = enabled && !panelOpen;
            if (_skillButton != null) _skillButton.interactable = enabled;
            if (_captureButton != null) _captureButton.interactable = enabled && !panelOpen && _encounter != null && !_encounter.IsTrainer;
            if (_retreatButton != null) _retreatButton.interactable = enabled && !panelOpen;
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
            if (_captureOrb != null) _captureOrb.gameObject.SetActive(false);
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
            if (TryGetComponent<PortraitFrame>(out var frame)) frame.ApplyLayout();
            if (_background != null && map != null) _background.sprite = map.BattleArt;
            SetArt(_enemyArt, enemy.Front);
            SetArt(_playerArt, player.Back != null ? player.Back : player.Front);
            if (_stageLayout != null) _stageLayout.Configure(map, enemy, player);
            if (_enemyArt != null) _enemyOrigin = _enemyArt.rectTransform.anchoredPosition;
            if (_playerArt != null) _playerOrigin = _playerArt.rectTransform.anchoredPosition;
            SetText(_encounterType, "WILD ENCOUNTER");
            SetText(_locationLabel, map != null ? map.DisplayName : "AEVARETH");
            SetText(_enemyName, enemy.DisplayName + "  Lv. " + _battle.EnemyLevel);
            SetText(_playerName, player.DisplayName + "  Lv. " + _battle.PlayerLevel);
            SetText(_message, "Choose a skill or Fight to restore 15 EP.");
            if (_resultPanel != null) _resultPanel.SetActive(false);
            SetGrowthVisible(false);
            ResetArt();
            if (_skillPanel != null)
            {
                _skillPanel.Configure(_battle, null, null);
                if (showSkills) _skillPanel.Open(null);
            }
            Refresh();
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
            if (_resultPanel != null) _resultPanel.SetActive(true);
            if (_returnButton != null) _returnButton.interactable = true;
        }

        private void ShowGrowth(MonsterDefinition player, int previousExperience, int newExperience, int awarded)
        {
            int previousLevel = MonsterGrowth.LevelFromExperience(previousExperience);
            int level = MonsterGrowth.LevelFromExperience(newExperience);
            int hp = MonsterGrowth.ScaleMaxHp(player.MaxHp, level);
            int attack = MonsterGrowth.ScaleAttack(player.Attack, level);
            string name = string.IsNullOrWhiteSpace(player.DisplayName) ? player.Id : player.DisplayName;
            string levelChange = level > previousLevel ? $"Lv. {previousLevel} → {level}" : "Lv. " + level;
            string stats = $"HP {hp}    ATK {attack}";
            if (level > previousLevel)
            {
                int hpGain = hp - MonsterGrowth.ScaleMaxHp(player.MaxHp, previousLevel);
                int attackGain = attack - MonsterGrowth.ScaleAttack(player.Attack, previousLevel);
                stats = $"LEVEL UP!  HP {hp} (+{hpGain})    ATK {attack} (+{attackGain})";
            }
            SetText(_growthSummary, $"{name} +{Math.Max(0, awarded)} XP  ·  {levelChange}\n{stats}");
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

        private static void SetText(Text target, string value) { if (target != null) target.text = value; }
        private static void SetArt(Image target, Sprite value) { if (target != null) { target.sprite = value; target.enabled = value != null; } }
        private static void SetFill(RectTransform target, int hp, int max)
        {
            if (target != null) target.anchorMax = new Vector2(max > 0 ? Mathf.Clamp01((float)hp / max) : 0f, 1f);
        }

        private enum BattleAction { Attack, Skill, Capture, Retreat }
    }
}
