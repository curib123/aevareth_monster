using System;
using System.Collections;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Presents editable regions and dispatches their saved location and encounter actions.</summary>
    public sealed partial class WorldMapScreen : MonoBehaviour
    {
        [SerializeField] private MapDefinition[] _maps = Array.Empty<MapDefinition>();
        [SerializeField] private Image _background;
        [SerializeField] private MapAdventureHud _hud;
        [SerializeField] private AdventureFieldView _fieldView;
        [SerializeField] private WorldSelectionView _worldSelection;
        [SerializeField] private GameObject[] _legacyMapObjects = Array.Empty<GameObject>();
        [SerializeField] private CompanionCollectionView _collectionView;
        [SerializeField] private MonsterDefinition[] _monsterCatalog = Array.Empty<MonsterDefinition>();
        [SerializeField] private Image _modalBackdrop;
        [SerializeField] private Text _eyebrow;
        [SerializeField] private Text _regionTitle;
        [SerializeField] private Text _regionSubtitle;
        [SerializeField] private Text _regionProgress;
        [SerializeField] private Text _poolTitle;
        [SerializeField] private Text _feedbackLabel;
        [SerializeField] private Button _previousRegionButton;
        [SerializeField] private Button _nextRegionButton;
        [SerializeField] private Button _homeButton;
        [SerializeField] private ScrollRect _routeScroll;
        [SerializeField] private RectTransform _routeContent;
        [SerializeField] private RectTransform _routeLayer;
        [SerializeField] private RectTransform _playerAvatar;
        [SerializeField] private Image _playerPortrait;
        [SerializeField] private Sprite _wandererSprite;
        [SerializeField] private Sprite _wayfarerSprite;
        [SerializeField, Min(100f)] private float _travelSpeed = 400f;
        [SerializeField] private MapNodeView _nodeTemplate;
        [SerializeField] private Image _dotTemplate;
        [SerializeField] private Image[] _poolPortraits = Array.Empty<Image>();
        [SerializeField] private Text[] _poolNames = Array.Empty<Text>();
        [SerializeField] private GameObject _modalRoot;
        [SerializeField] private StoryDialogueView _storyDialogue;
        [SerializeField] private Text _modalTitle;
        [SerializeField] private Text _modalBody;
        [SerializeField] private Image _modalPortrait;
        [SerializeField] private Button _modalContinueButton;
        [SerializeField] private Button _modalBattleButton;
        [SerializeField] private Button _modalLaterButton;
        [SerializeField] private string _battleScenePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
        [SerializeField] private string _homeScenePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";

        private WorldSession _session;
        private RealmAdventureCatalog _realmCatalog;
        private MapDefinition _currentMap;
        private MapNodeDefinition _pendingNode;
        private int _mapIndex;
        private bool _isLoading;
        private GameObject _returnFocus;
        private readonly List<Button> _nodeButtons = new List<Button>();
        private readonly Dictionary<string, int> _encounterSeeds = new Dictionary<string, int>();
        private CanvasGroup _fieldFade;
        private Coroutine _travelRoutine;
        private Coroutine _worldTravelRoutine;
        private Vector2 _worldTravelOrigin;
        private Coroutine _focusRoutine;
        private Coroutine _encounterRoutine;
        private string _guidedDestinationId;
        private MapDefinition _guidedMap;
        private bool _battleRecoveryRequired;
        private float _routeHeight = 2900f;
        private float _avatarTime;
        private int _lastNodeCommandFrame = -1;
        private Button _listeningPrevious, _listeningNext, _listeningHome;
        private Button _listeningContinue, _listeningBattle, _listeningLater;

        public MapDefinition CurrentMap => _currentMap;
        public MapNodeDefinition PendingNode => _pendingNode;
        public bool IsModalOpen => (_platformerView != null && _platformerView.IsRewardOpen) || (_storyDialogue != null && _storyDialogue.CoversInput) || (TryGetComponent<RealmAdventureHost>(out var realm)&&realm.CoversInput) || IsFirstJourneyBlocking || IsGildedModalOpen || IsWorldUnlockOpen || Time.frameCount==_unlockReturnFrame || (_modalRoot != null && _modalRoot.activeSelf) ||
            (_collectionView != null && _collectionView.IsOpen);
        public bool IsFieldOpen => _fieldView != null && _fieldView.IsOpen;
        public bool IsWorldSelectionOpen => _worldSelection != null && _worldSelection.IsOpen;
        public bool IsSelectingWorld => _worldTravelRoutine != null;
        public bool IsLoading => _isLoading;
        public bool IsTravelling => IsSelectingWorld || _travelRoutine != null || (_session != null && _session.IsTravelling);
        public Vector2 PlayerMapPosition => IsWorldSelectionOpen ? _worldSelection.AvatarPosition : _playerAvatar != null ? _playerAvatar.anchoredPosition : Vector2.zero;
        public RectTransform PlayerAvatar => IsWorldSelectionOpen ? _worldSelection.Avatar : _playerAvatar;

        private void OnEnable()
        {
            _isLoading = false;
            SetTravelControls(true);
            BindButtons();
            TryPresentPendingWorldUnlock();
            if (_session != null && IsWorldSelectionOpen) _worldSelection.RestoreFocus();
        }

        private void Start()
        {
            BindButtons();
            AppRoot root = AppRoot.Instance != null ? AppRoot.Instance : new GameObject("AppRoot").AddComponent<AppRoot>();
            if(!string.IsNullOrEmpty(root.ProfileLoadError)){ShowFeedback(root.ProfileLoadError);return;}
            if(root.SavedProfile.OnboardingStage<JourneyOnboardingStage.Introduction)
            {GildedLoadingScreen.LoadSceneAsync(JourneyStartup.SceneFor(root.SavedProfile));return;}
            _session = root.World;
            if (root.SavedProfile.OnboardingStage >= JourneyOnboardingStage.Complete && _session.HasPendingBattle)
            {
                SetTravelControls(false);
                if (!_session.TryResumeItemBattle(_maps, _monsterCatalog, root.Profile.StarterId))
                { ShowFeedback(_session.LastError); return; }
                try
                {
                    _isLoading = true;
                    if (GildedLoadingScreen.LoadSceneAsync(_battleScenePath, LoadSceneMode.Single) == null)
                        throw new InvalidOperationException("The pending battle could not reopen.");
                }
                catch (Exception exception)
                { _isLoading = false; ShowFeedback("Your battle remains saved. Restart to retry. " + exception.Message); }
                return;
            }
            var adventureCatalog=RealmAdventureCatalog.Load();_realmCatalog=adventureCatalog;var commerceCatalog=CommerceCatalog.Load();
            if (_maps == null || _maps.Length == 0)
            {
                ShowFeedback("No regions are configured. Return Home to continue.");
                return;
            }
            HideLegacyMap();
            // Establish the existing recovery owner before first-world writes can fail.
            // It retries initialization before playing any unfinished onboarding stage.
            if(root.SavedProfile.OnboardingStage<JourneyOnboardingStage.Complete)
            {
                _mapIndex=0;
                for(int i=0;i<_maps.Length;i++)if(_maps[i]!=null&&_maps[i].Id==_session.Progress.CurrentMapId)_mapIndex=i;
                _currentMap=_maps[_mapIndex];_firstJourney=FirstJourneyFlow.Create(this,root);
                if(_firstJourney==null)ShowFeedback("The introduction is unavailable. Restart after restoring its presentation resource; your choices remain saved.");
                return;
            }
            if(adventureCatalog==null||commerceCatalog==null||!_session.TryInitializeAdventure(adventureCatalog,commerceCatalog,root.Profile.StarterId,_monsterCatalog))
            {
                SetTravelControls(false);
                ShowFeedback(!string.IsNullOrEmpty(_session.LastError)?_session.LastError:"The adventure catalog is unavailable. Your save is preserved.");
                _firstJourney=FirstJourneyFlow.CreateWorldRecovery(this,root,Start);
                return;
            }
            _session.TryUpdateRecovery(root.Profile.StarterId, _monsterCatalog);
            if (!_session.InitializeCompanionSkills(root.Profile.StarterId, _monsterCatalog))
            {
                ShowFeedback(_session.LastError);
                return;
            }
            _session.EnsurePlayableWorld(_maps);
            if (_fieldView != null) _fieldView.ConfigureSession(_session);
            _mapIndex = 0;
            for (int i = 0; i < _maps.Length; i++)
                if (_maps[i] != null && _maps[i].Id == _session.Progress.CurrentMapId) _mapIndex = i;
            if (_session.Encounter != null && _session.Encounter.Map != null)
            {
                _currentMap = _session.Encounter.Map;
                RefreshPresentation();
                OpenExploration();
                if (_session.ConsumePlatformerReturnIntent()) OpenPlatformerCourse(true);
                _pendingNode = _session.Encounter.Node;
                ShowEncounter();
            }
            else
            {
                _currentMap = _maps[_mapIndex];
                RefreshPresentation();
                bool returnToPlatformer = _session.ConsumePlatformerReturnIntent();
                if (_session.ConsumeExplorationReturnIntent())
                {
                    bool entered = PrepareExplorationEntry(returnToPlatformer);
                    OpenExploration();
                    if (returnToPlatformer) OpenPlatformerCourse(true);
                    if (!entered) ShowFeedback(!string.IsNullOrEmpty(_session.LastError) ? _session.LastError : "This world is unavailable.");
                }
                else if (_worldSelection != null) OpenWorldSelection();
                else ChangeRegion(_mapIndex);
            }
            TryPresentPendingWorldUnlock();
        }

        private void OnDisable()
        {
            ClosePlatformerCourse();
            _storyDialogue?.Close();
            if(_encounterRoutine!=null)StopCoroutine(_encounterRoutine);
            _encounterRoutine=null;
            if(_worldUnlock!=null) _worldUnlock.Interrupt();
            CancelFocus();
            bool selectingWorld = _worldTravelRoutine != null;
            if (selectingWorld) StopCoroutine(_worldTravelRoutine);
            _worldTravelRoutine = null;
            if (_fieldFade != null) _fieldFade.alpha = 1f;
            if (_worldSelection != null)
            {
                if (selectingWorld) _worldSelection.SetAvatarPosition(_worldTravelOrigin);
                _worldSelection.SetWalking(false);
                _worldSelection.SetFade(0f);
                _worldSelection.SetInteraction(true);
            }
            if (_travelRoutine != null) StopCoroutine(_travelRoutine);
            _travelRoutine = null;
            if (_fieldView != null) _fieldView.EndTravel();
            if (_collectionView != null) _collectionView.Close();
            if (_session != null && _session.IsTravelling) _session.CancelTravel();
            PositionAvatarAtCurrent();
            Bind(ref _listeningPrevious, null, PreviousRegion);
            Bind(ref _listeningNext, null, NextRegion);
            Bind(ref _listeningHome, null, GoHome);
            Bind(ref _listeningContinue, null, ContinueDialogue);
            Bind(ref _listeningBattle, null, BeginBattle);
            Bind(ref _listeningLater, null, MaybeLater);
        }

        /// <summary>Authors an edit-mode preview without creating an AppRoot or touching world saves.</summary>
        public void PreviewMap(MapDefinition map)
        {
            if (Application.isPlaying || IsTravelling) return;
            _storyDialogue?.Close();
            HideLegacyMap();
            if (_worldSelection != null) _worldSelection.Close();
            CancelFocus();
            _currentMap = map;
            _mapIndex = _maps != null ? Mathf.Max(0, Array.IndexOf(_maps, map)) : 0;
            _pendingNode = null;
            if (_modalRoot != null) _modalRoot.SetActive(false);
            RefreshPresentation();
            // The inset map is retained only as serialized compatibility scaffolding. An editor
            // preview must activate the same terrain view the player enters after world selection.
            if (_fieldView != null) OpenExploration();
            MapNodeDefinition current = FindCurrentNode();
            if (current != null) FocusNode(current.Id, true);
        }

        public void PreviousRegion() => ChangeRegion(_mapIndex - 1);
        public void NextRegion() => ChangeRegion(_mapIndex + 1);

        public bool IsNodeUnlocked(MapNodeDefinition node) => node != null && IsUnlocked(node);

        public void OpenField()
        {
            if (_isLoading || IsTravelling || IsModalOpen || _fieldView == null || _currentMap == null) return;
            if (Application.isPlaying && IsWorldSelectionOpen)
            {
                SelectWorld(_currentMap.Id);
                return;
            }
            OpenExploration();
        }

        private void OpenExploration()
        {
            if (_fieldView == null || _currentMap == null) return;
            ClosePlatformerCourse();
            CancelFocus();
            HideLegacyMap();
            if (_worldSelection != null) _worldSelection.Close();
            _fieldView.ConfigureSession(_session);
            _fieldView.Open(_currentMap, FindCurrentNode(), CharacterSprite(), ActiveCompanion());
            if (_hud != null) _hud.SetExplorationActive(true);
        }

        public void ShowWorldMap()
        {
            OpenWorldSelection();
        }

        /// <summary>The navigation destination is the saved location, independent of world inspection.</summary>
        public void ResumeExploration()
        {
            if (_isLoading || IsTravelling || IsModalOpen || _session == null || _maps.Length == 0) return;
            MapDefinition destination = _maps[0];
            foreach (MapDefinition map in _maps)
                if (map != null && map.Id == _session.Progress.CurrentMapId) { destination = map; break; }
            if (IsWorldSelectionOpen) { SelectWorld(destination.Id); return; }
            _currentMap = destination;
            _mapIndex = Array.IndexOf(_maps, destination);
            RefreshPresentation();
            OpenExploration();
        }

        public int GetEncounterSeed(string nodeId)
        {
            string key = (_currentMap != null ? _currentMap.Id : string.Empty) + "/" + nodeId;
            if (!_encounterSeeds.TryGetValue(key, out int seed))
            {
                seed = UnityEngine.Random.Range(0, int.MaxValue);
                _encounterSeeds.Add(key, seed);
            }
            return seed;
        }

        public void RecordVisibleWildMonster(MapNodeDefinition node)
        {
            if (_session == null || _currentMap == null || node == null || !IsFieldOpen ||
                IsTravelling || IsModalOpen || !_session.HasNodeEvent(_currentMap, node)) return;
            MonsterDefinition monster = _session.GetWildPreview(_currentMap, node, GetEncounterSeed(node.Id));
            if (monster != null && !_session.Progress.HasSeenMonster(monster.Id))
                _session.RecordVisibleMonsters(_currentMap, new[] { monster.Id });
        }

        public void OnFieldClosed()
        {
            if (_worldSelection != null) { OpenWorldSelection(); return; }
            if (_hud != null) _hud.SetExplorationActive(false);
            RestoreMapFocus();
        }

        public void RestoreMapFocus()
        {
            if (!Application.isPlaying || EventSystem.current == null || IsModalOpen) return;
            if (IsWorldSelectionOpen) { _worldSelection.RestoreFocus(); return; }
            MapNodeDefinition current = FindCurrentNode();
            foreach (Button button in _nodeButtons)
            {
                if (button == null || current == null || button.name != "MapNode_" + current.Id) continue;
                EventSystem.current.SetSelectedGameObject(button.gameObject);
                return;
            }
            if (_homeButton != null) EventSystem.current.SetSelectedGameObject(_homeButton.gameObject);
        }

        public void OpenCompanions()
        {
            if (_isLoading || IsTravelling || IsModalOpen || _collectionView == null || _session == null) return;
            bool returnAtlas=IsWorldSelectionOpen;
            MapDefinition inspected=returnAtlas ? _worldSelection.InspectedMap : null;
            Vector2 atlasCamera=returnAtlas ? _worldSelection.Scroll.content.anchoredPosition : Vector2.zero;
            SetTravelControls(false);
            string starter = AppRoot.Instance != null ? AppRoot.Instance.Profile.StarterId : string.Empty;
            _collectionView.Open(_session, starter, _monsterCatalog, RefreshPresentation, () =>
            {
                SetTravelControls(true);
                if(returnAtlas && _worldSelection!=null)
                {
                    _worldSelection.Inspect(inspected);
                    _worldSelection.RestoreFocus(inspected);
                    _worldSelection.RestoreCamera(atlasCamera);
                }
                else if (_fieldView != null && _fieldView.IsOpen) _fieldView.RestoreFocus();
                else RestoreMapFocus();
            });
        }

        public void ShowMapDetails()
        {
            if(_isLoading||IsTravelling||IsModalOpen)return;
            GetComponent<RealmAdventureHost>()?.OpenJournal();
        }
        public void RealmModalChanged(bool open)
        {
            if(open){CaptureRealmAtlasModalState();CancelFocus();SetTravelControls(false);}
            else{_gildedReturnFrame=Time.frameCount;SetTravelControls(true);if(IsFieldOpen)_fieldView?.RestoreFocus();else if(!RestoreRealmAtlasModalState())_worldSelection?.RestoreFocus();}
        }
        public void RefreshAdventurePresentation()=>RefreshPresentation();
        public void BeginAdventureBattle()
        {
            _gildedReturnFrame=-1;
            if(_session?.Encounter!=null)Navigate(_battleScenePath);
        }

        private Sprite CharacterSprite()
        {
            bool wayfarer = Application.isPlaying && AppRoot.Instance != null &&
                AppRoot.Instance.Profile.CharacterId == "wayfarer";
            return wayfarer ? _wayfarerSprite : _wandererSprite;
        }

        private MonsterDefinition ActiveCompanion()
        {
            if (_session != null && AppRoot.Instance != null)
                return _session.GetActiveMonster(AppRoot.Instance.Profile.StarterId, _monsterCatalog);
            return _monsterCatalog.Length > 0 ? _monsterCatalog[0] : null;
        }

        public void OpenWorldSelection()
        {
            if (_isLoading || IsTravelling || IsModalOpen || _worldSelection == null) return;
            ClosePlatformerCourse();
            _guidedDestinationId=null;_guidedMap=null;
            CancelFocus();
            if (_fieldView != null && _fieldView.IsOpen) _fieldView.gameObject.SetActive(false);
            HideLegacyMap();
            if (_hud != null) _hud.SetExplorationActive(false);
            MapDefinition inspected = _mapIndex >= 0 && _mapIndex < _maps.Length ? _maps[_mapIndex] : _currentMap;
            _worldSelection.Open(this, _session, _currentMap, inspected, CharacterSprite());
            _worldSelection.RestoreFocus();
        }

        /// <summary>Hover and keyboard inspection never select a saved region.</summary>
        public void PreviewWorldSelection(MapDefinition inspected, bool revealMonsters = false)
        {
            if (Application.isPlaying || _worldSelection == null || IsTravelling) return;
            _storyDialogue?.Close();
            CancelFocus();
            HideLegacyMap();
            if (_fieldView != null) _fieldView.gameObject.SetActive(false);
            if (_modalRoot != null) _modalRoot.SetActive(false);
            _pendingNode = null;
            _session = null;
            _currentMap = _maps != null && _maps.Length > 0 ? _maps[0] : inspected;
            _mapIndex = _maps != null ? Mathf.Max(0, Array.IndexOf(_maps, inspected)) : 0;
            _worldSelection.Open(this, null, _currentMap, inspected, CharacterSprite(), revealMonsters);
        }

        public bool SelectWorld(string id)
        {
            if (!Application.isPlaying || !isActiveAndEnabled || _isLoading || IsTravelling || IsModalOpen ||
                _session == null || _worldSelection == null || !IsWorldSelectionOpen || _fieldView == null) return false;
            MapDefinition destination = null;
            foreach (MapDefinition map in _maps)
                if (map != null && map.Id == id) { destination = map; break; }
            if (destination == null) { ShowFeedback("This world is unavailable."); return false; }
            _worldSelection.Inspect(destination);
            if (!_session.IsWorldUnlocked(destination))
            {
                ShowFeedback(_session.GetWorldLockedReason(destination));
                return false;
            }
            _mapIndex = Array.IndexOf(_maps, destination);
            _worldTravelOrigin = _worldSelection.AvatarPosition;
            _worldTravelRoutine = StartCoroutine(TravelToWorld(destination));
            return true;
        }

        internal void CancelWorldSelectionTravel()
        {
            if (_worldTravelRoutine == null) return;
            StopCoroutine(_worldTravelRoutine);
            _worldTravelRoutine = null;
            if (_fieldFade != null) _fieldFade.alpha = 1f;
            if (_worldSelection != null)
            {
                _worldSelection.SetAvatarPosition(_worldTravelOrigin);
                _worldSelection.SetWalking(false);
                _worldSelection.SetFade(0f);
                _worldSelection.SetInteraction(true);
            }
            SetTravelControls(true);
        }

        private IEnumerator TravelToWorld(MapDefinition destination)
        {
            SetTravelControls(false);
            _worldSelection.SetWalking(true);
            ShowFeedback("Travelling to " + destination.DisplayName + "...");
            Vector2[] path = _worldSelection.TravelPath(destination);
            float duration = Mathf.Clamp(MapRoutePath.EstimateLength(path) / 390f, 0.7f, 2.3f);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                _worldSelection.SetAvatarPosition(MapRoutePath.Evaluate(path,
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration))));
                yield return null;
            }
            _worldSelection.SetWalking(false);
            // Commit only after every interruptible part of the arrival animation has finished.
            elapsed = 0f;
            while (elapsed < 0.35f)
            {
                elapsed += Time.unscaledDeltaTime;
                _worldSelection.SetFade(elapsed / 0.35f);
                yield return null;
            }
            bool committed = false;
            string error = string.Empty;
            try
            {
                committed = _session.TryEnterWorld(destination);
                error = _session.LastError;
            }
            catch (Exception exception) { error = "This world could not open: " + exception.Message; }
            _worldTravelRoutine = null;
            _worldSelection.SetFade(0f);
            SetTravelControls(true);
            if (!committed)
            {
                _worldSelection.SetAvatarPosition(_worldTravelOrigin);
                ShowFeedback(string.IsNullOrWhiteSpace(error) ? "Your journey could not be saved. Please try again." : error);
                _worldSelection.RestoreFocus(destination);
                yield break;
            }
            _currentMap = destination;
            RefreshPresentation();
            OpenExploration();
        }

        private void HideLegacyMap()
        {
            if (_worldSelection == null) return;
            foreach (GameObject item in _legacyMapObjects) if (item != null) item.SetActive(false);
        }

        private void ChangeRegion(int index)
        {
            if (_isLoading || IsTravelling || (_collectionView != null && _collectionView.IsOpen) || _maps == null || _maps.Length == 0) return;
            if (_worldSelection != null)
            {
                if (IsModalOpen) return;
                _mapIndex = (index % _maps.Length + _maps.Length) % _maps.Length;
                if (!IsWorldSelectionOpen) OpenWorldSelection();
                _worldSelection.Inspect(_maps[_mapIndex]);
                _worldSelection.RestoreFocus(_maps[_mapIndex]);
                return;
            }
            CancelFocus();
            MaybeLater();
            _mapIndex = (index % _maps.Length + _maps.Length) % _maps.Length;
            _currentMap = _maps[_mapIndex];
            if (_currentMap == null)
            {
                ShowFeedback("This region is unavailable.");
                return;
            }
            try
            {
                if (_session != null) _session.SelectMap(_currentMap);
                RefreshPresentation();
                MapNodeDefinition current = FindCurrentNode();
                if (current != null)
                {
                    if (IsCompleted(current))
                    {
                        FocusNode(current.Id, true);
                        FocusNextUnlocked();
                    }
                    else FocusNode(current.Id);
                }
                ShowFeedback(_session != null && !string.IsNullOrEmpty(_session.LastError)
                    ? _session.LastError : "Choose a location. Scroll the trail to explore.");
            }
            catch (Exception exception)
            {
                ShowFeedback("This region could not open: " + exception.Message);
            }
        }

        public void VisitNode(string nodeId)
        {
            if (_isLoading || IsTravelling || _session == null || _currentMap == null || IsModalOpen ||
                (Application.isPlaying && _lastNodeCommandFrame == Time.frameCount) ||
                (_worldSelection != null && !IsFieldOpen)) return;
            MapNodeDefinition node = FindNode(nodeId);
            if (node == null) { ShowFeedback("This location is unavailable."); return; }
            try
            {
                if (!_session.CanTravelTo(_currentMap, node, out string reason))
                {
                    ShowFeedback(reason);
                    return;
                }
                MapNodeDefinition current = _session.GetCurrentNode(_currentMap);
                if (current == null) { ShowFeedback("This region needs an arrival location."); return; }
                if (Application.isPlaying) _lastNodeCommandFrame = Time.frameCount;
                if (current.Id != node.Id)
                {
                    if (!_session.TryBeginTravel(_currentMap, node.Id))
                    {
                        ShowFeedback(_session.LastError);
                        return;
                    }
                    CancelFocus();
                    _travelRoutine = StartCoroutine(TravelTo(current, node));
                    return;
                }
                DispatchNode(node);
            }
            catch (Exception exception)
            {
                ShowFeedback("This location could not open: " + exception.Message);
            }
        }

        public bool HasGuidedVisit => _guidedMap==_currentMap&&_guidedDestinationId!=null;
        public bool IsGuidedVisitAtCurrent => HasGuidedVisit&&_session!=null&&_currentMap!=null&&_guidedDestinationId==_session.GetCurrentNode(_currentMap)?.Id;
        public MapNodeDefinition GuidedNextStep()
        {
            var destination=HasGuidedVisit?FindNode(_guidedDestinationId):null;
            if(destination==null)return ExplorationGuidance.NextStep(_session,_currentMap);
            if(IsGuidedVisitAtCurrent&&destination.Trigger==NodeTrigger.Wild&&_session.Progress.IsWildDepleted(_currentMap.Id,destination.Id))
                foreach(var id in destination.NeighborNodeIds??Array.Empty<string>())
                {var neighbor=FindNode(id);if(neighbor!=null&&_session.CanTravelTo(_currentMap,neighbor,out _))return neighbor;}
            return ExplorationGuidance.StepTo(_session,_currentMap,destination);
        }
        public void GuideTo(string nodeId)
        {
            var destination=FindNode(nodeId);
            if(_isLoading||IsTravelling||_session==null||destination==null||!_session.IsNodeVisible(_currentMap,destination)||!_session.IsUnlocked(_currentMap,destination))return;
            if (_platformerView != null) OpenExploration();
            _guidedMap=_currentMap;_guidedDestinationId=nodeId;RefreshPresentation();
            ShowFeedback("Tap the highlighted route to "+destination.Title+". Your story progress is preserved.");
        }

        private void DispatchNode(MapNodeDefinition node,bool arrived=false)
        {
            try
            {
                bool selected=HasGuidedVisit&&_guidedDestinationId==node.Id;
                var activity=_session.GetAdventureActivity(_currentMap,node);
                if(arrived&&!selected&&activity?.Kind!=AdventureKind.Camp&&!ExplorationGuidance.HasUnfinishedInteraction(_session,_currentMap,node))
                {RefreshPresentation();return;}
                if(selected)_guidedDestinationId=null;
                if(activity!=null)
                {
                    var host=GetComponent<RealmAdventureHost>();
                    if(host!=null&&host.OpenActivity(activity)){if(_fieldView!=null)_fieldView.PlayInteraction();return;}
                    const string error = "This activity could not open. Please try again.";
                    ShowFeedback(error); ShowFieldError(error); return;
                }
                NodeVisitResult result = _session.VisitNode(_currentMap, node.Id, GetEncounterSeed(node.Id));
                switch (result)
                {
                    case NodeVisitResult.Locked:
                        AevarethUiRuntime.PlayCue("sfx_world_blocked_path");
                        ShowFeedback(_session.LastError);
                        break;
                    case NodeVisitResult.Empty:
                        RefreshPresentation();
                        FocusNextUnlocked();
                        ShowFeedback(!string.IsNullOrEmpty(_session.LastError)
                            ? _session.LastError : node.Title + " explored. Your progress is saved.");
                        break;
                    case NodeVisitResult.Dialogue:
                        AevarethUiRuntime.PlayCue("sfx_world_npc_dialogue_open");
                        _pendingNode = node;
                        if (_fieldView != null) _fieldView.PlayInteraction();
                        ShowDialogue();
                        break;
                    case NodeVisitResult.Battle:
                        _pendingNode = node;
                        ShowEncounter();
                        break;
                    case NodeVisitResult.Portal:
                        var portalDestination = Array.Find(_maps, map => map != null && map.Id == node.TargetWorldId);
                        if (!HasPlatformerCheckpointCoverage(portalDestination))
                        {
                            ShowFeedback("This world's exploration is not ready yet.");
                            break;
                        }
                        _worldTravelRoutine = StartCoroutine(TravelThroughPortal(node));
                        break;
                }
            }
            catch (Exception exception)
            {
                ShowFeedback("This location could not open: " + exception.Message);
            }
        }

        private IEnumerator TravelTo(MapNodeDefinition fromNode, MapNodeDefinition destination)
        {
            SetTravelControls(false);
            AevarethUiRuntime.PlayCue("sfx_world_route_confirm");
            ShowFeedback("Travelling to " + destination.Title + "...");
            Vector2[] path = IsFieldOpen
                ? MapRoutePath.BuildField(_currentMap, fromNode, destination, _fieldView.Scroll.content.sizeDelta)
                : MapRoutePath.Resolve(_currentMap, fromNode, destination, new Vector2(1080f, _routeHeight));
            if (_fieldView != null && _fieldView.IsOpen) _fieldView.BeginTravel(destination.Id);
            float duration = Mathf.Clamp(MapRoutePath.EstimateLength(path) / _travelSpeed, 0.55f, 6f);
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
                Vector2 position = MapRoutePath.Evaluate(path, t);
                if (_playerAvatar != null) _playerAvatar.anchoredPosition = position;
                if (_fieldView != null && _fieldView.IsOpen) _fieldView.SetTravelProgress(t);
                SetFocusPosition(position);
                yield return null;
            }
            bool arrived = _session.ArriveAtNode();
            _lastNodeCommandFrame = Time.frameCount;
            _travelRoutine = null;
            if (_fieldView != null) _fieldView.EndTravel();
            SetTravelControls(true);
            PositionAvatarAtCurrent();
            if (!arrived)
            {
                MapNodeDefinition current = FindCurrentNode();
                if (current != null) FocusNode(current.Id);
                ShowFeedback(_session.LastError);
                yield break;
            }
            _encounterSeeds.Remove(_currentMap.Id + "/" + fromNode.Id);
            RefreshPresentation();
            DispatchNode(destination,true);
        }

        private IEnumerator TravelThroughPortal(MapNodeDefinition portal)
        {
            MapDefinition destination = Array.Find(_maps, map => map != null && map.Id == portal.TargetWorldId);
            if (destination == null) { ShowFeedback("This passage is not open yet."); _worldTravelRoutine = null; yield break; }
            if (!HasPlatformerCheckpointCoverage(destination))
            {
                ShowFeedback("This world's exploration is not ready yet.");
                _worldTravelRoutine = null;
                yield break;
            }
            SetTravelControls(false);
            if (_fieldFade == null) _fieldFade = _fieldView.GetComponent<CanvasGroup>();
            if (_fieldFade == null) throw new System.InvalidOperationException("World field requires its authored fade CanvasGroup.");
            float elapsed = 0f;
            while (elapsed < 0.3f) { elapsed += Time.unscaledDeltaTime; _fieldFade.alpha = 1f - Mathf.Clamp01(elapsed / 0.3f); yield return null; }
            if (_session.TryUsePortal(_currentMap, portal, destination))
            {
                AevarethUiRuntime.PlayCue("sfx_world_portal");
                _currentMap = destination;
                _mapIndex = Array.IndexOf(_maps, destination);
                _encounterSeeds.Clear();
                RefreshPresentation();
                OpenExploration();
            }
            else ShowFeedback(_session.LastError);
            elapsed = 0f;
            while (elapsed < 0.3f) { elapsed += Time.unscaledDeltaTime; _fieldFade.alpha = Mathf.Clamp01(elapsed / 0.3f); yield return null; }
            _fieldFade.alpha = 1f;
            _worldTravelRoutine = null;
            SetTravelControls(true);
            _fieldView.RestoreFocus();
        }

        private void Update()
        {
            if (_playerPortrait == null || !_playerPortrait.enabled) return;
            _avatarTime += Time.unscaledDeltaTime;
            bool walking = IsTravelling;
            float wave = Mathf.Sin(_avatarTime * (walking ? 10f : 2.2f));
            _playerPortrait.rectTransform.anchoredPosition = new Vector2(0f, 90f + wave * (walking ? 4f : 1f));
            _playerPortrait.rectTransform.localRotation = Quaternion.Euler(0f, 0f, wave * (walking ? 3f : 0.4f));
        }

        public void ContinueDialogue()
        {
            if(_battleRecoveryRequired){GoHome();return;}
            if (_storyDialogue != null && _storyDialogue.IsOpen) _storyDialogue.Advance();
        }

        private bool CompleteStoryDialogue()
        {
            if (_isLoading || IsTravelling || _session == null || _pendingNode == null || _pendingNode.Trigger != NodeTrigger.Npc) return false;
            if (!_session.CompleteNode(_currentMap, _pendingNode))
            {
                _storyDialogue.ShowError(_session.LastError);
                return false;
            }
            string title = _pendingNode.Title;
            AevarethUiRuntime.PlayCue("sfx_world_dialogue_advance");
            CloseModal();
            RefreshPresentation();
            FocusNextUnlocked();
            ShowFeedback(title + " completed. Your progress is saved.");
            return true;
        }

        public void BeginBattle()
        {
            if (_isLoading || IsTravelling || _session == null || _session.Encounter == null) return;
            var root = AppRoot.Instance;
            var active = ActiveCompanion();
            if (root == null || active == null || !_session.CanBattleWith(active.Id, root.Profile.StarterId, _monsterCatalog))
            {
                _battleRecoveryRequired=true;
                if(_modalBattleButton!=null)_modalBattleButton.gameObject.SetActive(false);
                if(_modalContinueButton!=null)
                {
                    _modalContinueButton.gameObject.SetActive(true);_modalContinueButton.interactable=true;
                    _modalContinueButton.GetComponentInChildren<Text>().text="Return Home";CommerceUi.Focus(_modalContinueButton);
                }
                ShowModalError(_session.LastError + " Choose another companion, or return home to recover for free.");
                return;
            }
            Navigate(_battleScenePath);
        }

        public void MaybeLater()
        {
            if (_storyDialogue != null && _storyDialogue.CoversInput) return;
            if (_isLoading || IsTravelling || IsFirstJourneyBlocking&&!_battleRecoveryRequired || _encounterRoutine!=null) return;
            if (_session != null && _session.Encounter != null) _session.CancelEncounter();
            CloseModal();
        }

        public void GoHome()
        {
            if (_storyDialogue != null && _storyDialogue.CoversInput) return;
            if (_isLoading || IsTravelling || IsFirstJourneyBlocking&&!_battleRecoveryRequired || _encounterRoutine!=null || (TryGetComponent<RealmAdventureHost>(out var realm)&&realm.CoversInput)) return;
            MaybeLater();
            Navigate(_homeScenePath);
        }

        private void Navigate(string path)
        {
            if(IsFirstJourneyBlocking)return;
            if (string.IsNullOrWhiteSpace(path) || !Application.CanStreamedLevelBeLoaded(path))
            {
                ShowModalError("This screen is unavailable. Please try again.");
                return;
            }
            bool returnToPlatformer = path == _battleScenePath && _platformerView != null;
            _isLoading = true;
            SetTravelControls(false);
            try
            {
                if (GildedLoadingScreen.LoadSceneAsync(path, LoadSceneMode.Single) == null)
                    throw new InvalidOperationException("Unity did not start loading the scene.");
                if (returnToPlatformer) _session.RequestPlatformerReturn();
            }
            catch (Exception exception)
            {
                _isLoading = false;
                SetTravelControls(true);
                ShowModalError("The journey could not continue: " + exception.Message);
            }
        }

        private void RefreshPresentation()
        {
            if (_currentMap == null) return;
            if (_background != null) _background.sprite = _currentMap.MapArt;
            if (_eyebrow != null) _eyebrow.text = "World " + new[] { "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" }[(int)_currentMap.Element];
            if (_regionTitle != null) _regionTitle.text = _currentMap.DisplayName;
            if (_regionSubtitle != null) _regionSubtitle.text = _currentMap.Subtitle;
            if (_poolTitle != null) _poolTitle.text = "WILD COMPANIONS  /  " + Elements.DisplayName(_currentMap.Element).ToUpperInvariant();
            int completed = 0;
            if (_currentMap.Nodes != null)
                foreach (MapNodeDefinition node in _currentMap.Nodes)
                    if (node != null && IsCompleted(node)) completed++;
            if (_regionProgress != null) _regionProgress.text = completed + " / " +
                (_currentMap.Nodes != null ? _currentMap.Nodes.Length : 0) + " LOCATIONS  /  " +
                (_session != null ? _session.Progress.Coins : 0) + " COINS";
            if (_hud != null)
                _hud.Refresh(_currentMap, Application.isPlaying && AppRoot.Instance != null
                    ? AppRoot.Instance.Profile.CharacterName : "Wanderer", _session != null ? _session.Progress.Coins : 0,
                    completed, _currentMap.Nodes != null ? _currentMap.Nodes.Length : 0, CharacterSprite());
            for (int i = 0; i < _poolPortraits.Length; i++)
            {
                MonsterDefinition monster = _currentMap.EncounterPool != null && i < _currentMap.EncounterPool.Length
                    ? _currentMap.EncounterPool[i] : null;
                if (_poolPortraits[i] != null)
                {
                    _poolPortraits[i].sprite = monster != null ? monster.Front : null;
                    _poolPortraits[i].enabled = monster != null && monster.Front != null;
                }
                if (i < _poolNames.Length && _poolNames[i] != null)
                    _poolNames[i].text = monster != null ? monster.DisplayName : string.Empty;
            }
            if (_worldSelection == null) BuildRoute();
            if (_fieldView != null && _fieldView.IsOpen)
                _fieldView.Refresh(_currentMap, FindCurrentNode(), CharacterSprite(), ActiveCompanion());
            PortraitFrame frame = GetComponent<PortraitFrame>();
            if (frame != null) frame.ApplyLayout();
        }

        private void BuildRoute()
        {
            if (_routeContent == null || _routeLayer == null || _nodeTemplate == null || _currentMap.Nodes == null) return;
            _nodeButtons.Clear();
            for (int i = _routeLayer.childCount - 1; i >= 0; i--)
            {
                GameObject child = _routeLayer.GetChild(i).gameObject;
                child.SetActive(false);
                if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }
            float height = _currentMap.MapSize.x > 0f && _currentMap.MapSize.y > 0f
                ? _currentMap.MapSize.y : Mathf.Max(2900f, _currentMap.Nodes.Length * 320f);
            _routeHeight = height;
            _routeContent.sizeDelta = new Vector2(1080f, height);
            _routeLayer.sizeDelta = new Vector2(1080f, height);
            if (_background != null)
            {
                _background.rectTransform.anchorMin = _background.rectTransform.anchorMax = Vector2.zero;
                _background.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                _background.rectTransform.anchoredPosition = new Vector2(540f, height * 0.5f);
                _background.rectTransform.sizeDelta = new Vector2(1080f, height);
                _background.preserveAspect = false;
            }
            MapNodeDefinition current = FindCurrentNode();
            MapNodeView focused = null;
            foreach (MapNodeDefinition node in _currentMap.Nodes)
            {
                if (node == null) continue;
                MapNodeView view = Instantiate(_nodeTemplate, _routeLayer, false);
                view.name = "Location_" + node.Id;
                RectTransform rect = (RectTransform)view.transform;
                rect.anchorMin = rect.anchorMax = Vector2.zero;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = NodePosition(node, height);
                view.Configure(this, _currentMap, node, IsUnlocked(node), IsCompleted(node), node == current);
                view.gameObject.SetActive(true);
                Button nodeButton = view.GetComponentInChildren<Button>();
                if (nodeButton != null) _nodeButtons.Add(nodeButton);
                if (node == current) focused = view;
            }
            _routeContent.ForceUpdateRectTransforms();
            PositionAvatarAtCurrent();
            if (_playerAvatar != null) _playerAvatar.SetAsLastSibling();
            if (Application.isPlaying && EventSystem.current != null && !IsModalOpen && !IsFieldOpen && !IsWorldSelectionOpen && focused != null)
            {
                Button button = focused.GetComponentInChildren<Button>();
                if (button != null) EventSystem.current.SetSelectedGameObject(button.gameObject);
            }
        }

        private Vector2 NodePosition(MapNodeDefinition node, float height)
        {
            return MapRoutePath.NodePosition(_currentMap, node, new Vector2(1080f, height));
        }

        private MapNodeDefinition FindCurrentNode()
        {
            if (_currentMap == null) return null;
            if (_session != null) return _session.GetCurrentNode(_currentMap);
            if (_currentMap.Nodes != null)
                foreach (MapNodeDefinition node in _currentMap.Nodes)
                    if (node != null) return node;
            return null;
        }

        private static bool HasNeighbor(MapNodeDefinition node, string id)
        {
            if (node.NeighborNodeIds != null)
                foreach (string neighbor in node.NeighborNodeIds)
                    if (neighbor == id) return true;
            return false;
        }

        private void PositionAvatarAtCurrent()
        {
            MapNodeDefinition current = FindCurrentNode();
            if (_playerAvatar != null && current != null)
                _playerAvatar.anchoredPosition = NodePosition(current, _routeHeight);
            if (_playerPortrait == null) return;
            _playerPortrait.sprite = CharacterSprite();
            _playerPortrait.enabled = _playerPortrait.sprite != null;
        }

        public void FocusNode(string nodeId, bool immediate = false)
        {
            if (_currentMap == null || IsTravelling) return;
            MapNodeDefinition node = FindNode(nodeId);
            if (node == null) return;
            if (_fieldView != null && _fieldView.IsOpen)
            {
                _fieldView.FocusNode(nodeId, immediate);
                return;
            }
            if (_routeScroll == null) return;
            CancelFocus();
            Vector2 position = NodePosition(node, _routeHeight);
            if (immediate || !Application.isPlaying || !isActiveAndEnabled)
                SetFocusPosition(position);
            else
                _focusRoutine = StartCoroutine(EaseFocus(FocusNormalized(position)));
        }

        public void CancelFocus()
        {
            if (_focusRoutine != null) StopCoroutine(_focusRoutine);
            _focusRoutine = null;
        }

        private IEnumerator EaseFocus(float target)
        {
            float start = _routeScroll.verticalNormalizedPosition;
            float elapsed = 0f;
            while (elapsed < 0.45f)
            {
                elapsed += Time.unscaledDeltaTime;
                _routeScroll.StopMovement();
                _routeScroll.verticalNormalizedPosition = Mathf.Lerp(start, target,
                    Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 0.45f)));
                yield return null;
            }
            _focusRoutine = null;
        }

        private float FocusNormalized(Vector2 position)
        {
            float viewportHeight = _routeScroll.viewport != null ? _routeScroll.viewport.rect.height : 1190f;
            // Keep the current landing low in the frame so the trail ahead stays visible.
            return Mathf.Clamp01((position.y - viewportHeight * 0.28f) / Mathf.Max(1f, _routeHeight - viewportHeight));
        }

        private void SetFocusPosition(Vector2 position)
        {
            if (_routeScroll == null) return;
            _routeScroll.StopMovement();
            _routeScroll.verticalNormalizedPosition = FocusNormalized(position);
        }

        private void FocusNextUnlocked()
        {
            MapNodeDefinition current = FindCurrentNode();
            if (current == null || _currentMap.Nodes == null) return;
            MapNodeDefinition next = null;
            foreach (MapNodeDefinition node in _currentMap.Nodes)
            {
                if (node == null || node == current || IsCompleted(node) || !IsUnlocked(node) ||
                    !HasNeighbor(current, node.Id) || !HasNeighbor(node, current.Id)) continue;
                if (next == null || node.IsStory) next = node;
                if (node.IsStory) break;
            }
            FocusNode(next != null ? next.Id : current.Id);
        }

        private void SetTravelControls(bool enabled)
        {
            if (_worldSelection != null) _worldSelection.SetInteraction(enabled);
            if (_previousRegionButton != null) _previousRegionButton.interactable = enabled;
            if (_nextRegionButton != null) _nextRegionButton.interactable = enabled;
            if (_homeButton != null) _homeButton.interactable = enabled;
            foreach (Button button in _nodeButtons)
                if (button != null) button.interactable = enabled;
            if (_routeScroll != null)
            {
                if (!enabled) _routeScroll.StopMovement();
                _routeScroll.enabled = enabled;
            }
        }

        private bool IsUnlocked(MapNodeDefinition node)
        {
            if (_session != null) return _session.IsUnlocked(_currentMap, node);
            return (node.PrerequisiteNodeIds == null || node.PrerequisiteNodeIds.Length == 0) &&
                string.IsNullOrWhiteSpace(node.RequiredStoryFlag);
        }

        private bool IsCompleted(MapNodeDefinition node)
        {
            if(_session==null||_currentMap==null||node==null)return false;
            if(_session.Progress.HasCompleted(_currentMap.Id,node.Id))return true;
            if(_realmCatalog==null)_realmCatalog=RealmAdventureCatalog.Load();
            var activity=_realmCatalog!=null?_realmCatalog.FindAt(_currentMap.Id,node.Id):null;
            return activity!=null&&_session.IsAdventureComplete(activity.Id);
        }

        private MapNodeDefinition FindNode(string id)
        {
            if (_currentMap.Nodes != null)
                foreach (MapNodeDefinition node in _currentMap.Nodes)
                    if (node != null && node.Id == id) return node;
            return null;
        }

        private void ShowDialogue()
        {
            string dialogue = _session.GetNodeDialogue(_currentMap, _pendingNode);
            string player = AppRoot.Instance != null ? AppRoot.Instance.Profile.CharacterName : "Traveler";
            if (string.IsNullOrWhiteSpace(player)) player = "Traveler";
            if (_storyDialogue == null) { ShowFeedback("The dialogue presentation is unavailable. Your progress is preserved."); return; }
            string phase = _session.GetActiveStoryPhase(_currentMap, _pendingNode)?.Id ?? "base";
            _storyDialogue.Open(_storyDialogue.Resolve("node/" + _currentMap.Id + "/" + _pendingNode.Id + "/" + phase,
                _pendingNode.Speaker, _pendingNode.Portrait, string.IsNullOrWhiteSpace(dialogue)
                    ? "{player}, a fellow traveler shares a moment with you." : dialogue), CompleteStoryDialogue, player, cancelled: CancelStoryDialogue);
        }

        private void CancelStoryDialogue() { CloseModal(); RefreshPresentation(); }

        private void ShowEncounter()
        {
            EncounterContext encounter = _session != null ? _session.Encounter : null;
            if (encounter == null) return;
            bool boss = encounter.Node.Trigger == NodeTrigger.Boss;
            SetModal(boss ? "The " + encounter.Node.Title + " awaits"
                    : encounter.IsTrainer ? "A trainer awaits" : "A wild companion appears",
                encounter.Enemy.DisplayName + "  /  LEVEL " + encounter.Level + "\n" +
                (boss ? "Defeat the guardian to complete this region." : encounter.IsTrainer
                    ? "Win this challenge to explore further." : "Battle or try to capture this companion.") + FirstBattleGuidance(),
                encounter.Enemy.Front, true);
            // The illustrated map encounter has now shown this species, even if the player leaves.
            _session.RecordEncounterSeen();
            if(encounter.Node.Trigger==NodeTrigger.Wild&&!encounter.IsTrainer&&Application.isPlaying)
            {
                if(_modalBattleButton!=null)_modalBattleButton.gameObject.SetActive(false);
                if(_encounterRoutine==null)_encounterRoutine=StartCoroutine(EnterWildBattle(encounter));
            }
        }

        private IEnumerator EnterWildBattle(EncounterContext encounter)
        {
            yield return new WaitForSecondsRealtime(2.5f);
            _encounterRoutine=null;
            if(isActiveAndEnabled&&_session?.Encounter==encounter&&!_isLoading)BeginBattle();
        }

        private string FirstBattleGuidance()
        {
            foreach(var map in _maps)
                if(map?.Nodes!=null)foreach(var node in map.Nodes)
                    if(node!=null&&(node.Trigger==NodeTrigger.Wild||node.Trigger==NodeTrigger.Trainer||node.Trigger==NodeTrigger.Boss)&&
                        _session.Progress.HasCompleted(map.Id,node.Id))return string.Empty;
            return "\nChoose one of four skills in battle. For wild companions, Prisms use one item and your turn.";
        }

        private void SetModal(string title, string body, Sprite portrait, bool battle)
        {
            if (!IsModalOpen && EventSystem.current != null)
                _returnFocus = EventSystem.current.currentSelectedGameObject;
            if (_modalBackdrop != null && _fieldView != null && _currentMap != null)
                _modalBackdrop.sprite = _fieldView.GetEnvironmentSprite(_currentMap.Element);
            if (_modalTitle != null) _modalTitle.text = string.IsNullOrWhiteSpace(title) ? _pendingNode?.Title ?? "Your adventure" : title;
            if (_modalBody != null)
            {
                _modalBody.text = body;
                RectTransform rect = _modalBody.rectTransform;
                rect.anchoredPosition = new Vector2(490f, 410f);
                rect.sizeDelta = new Vector2(860f, 230f);
                _modalBody.alignment = TextAnchor.UpperLeft;
            }
            if (_modalPortrait != null)
            {
                _modalPortrait.sprite = portrait;
                _modalPortrait.gameObject.SetActive(portrait != null);
                _modalPortrait.rectTransform.anchoredPosition = battle
                    ? new Vector2(640f, 1090f) : new Vector2(540f, 1120f);
                _modalPortrait.rectTransform.sizeDelta = battle
                    ? new Vector2(640f, 690f) : new Vector2(1080f, 1320f);
            }
            _battleRecoveryRequired=false;
            if (_modalContinueButton != null){_modalContinueButton.gameObject.SetActive(!battle);_modalContinueButton.GetComponentInChildren<Text>().text="Continue";}
            if (_modalBattleButton != null) _modalBattleButton.gameObject.SetActive(battle);
            if(_modalBattleButton!=null)_modalBattleButton.GetComponentInChildren<Text>().text="Continue";
            if(_modalLaterButton!=null)_modalLaterButton.gameObject.SetActive(false);
            if (_modalRoot != null) _modalRoot.SetActive(true);
            Button focus = battle ? _modalBattleButton : _modalContinueButton;
            if (EventSystem.current != null && focus != null) EventSystem.current.SetSelectedGameObject(focus.gameObject);
        }

        private void CloseModal()
        {
            bool wasOpen = IsModalOpen;
            _battleRecoveryRequired=false;
            _pendingNode = null;
            if (_modalRoot != null) _modalRoot.SetActive(false);
            if (wasOpen && Application.isPlaying && EventSystem.current != null)
            {
                GameObject target = _returnFocus != null && _returnFocus.activeInHierarchy
                    ? _returnFocus : _homeButton != null ? _homeButton.gameObject : null;
                EventSystem.current.SetSelectedGameObject(target);
            }
            _returnFocus = null;
        }

        private void ShowFeedback(string text)
        {
            if (_platformerView != null) _platformerView.ShowFeedback(text);
            if (IsWorldSelectionOpen) _worldSelection.ShowFeedback(text);
            if (_feedbackLabel != null) _feedbackLabel.text = text;
            if (_fieldView != null && _fieldView.IsOpen) _fieldView.ShowFeedback(text);
            if (_fieldView != null && _fieldView.IsOpen && _storyDialogue != null && _session != null &&
                !string.IsNullOrWhiteSpace(_session.LastError) && text == _session.LastError)
                ShowFieldError(text);
        }

        private void ShowFieldError(string text)
        {
            if (_fieldView == null || !_fieldView.IsOpen || _storyDialogue == null) return;
            if (_storyDialogue.IsOpen) _storyDialogue.ShowError(text);
            else _storyDialogue.Open(new[] { new DialogueLine { Speaker = "Journey paused", Text = text } }, null);
        }

        /// <summary>Renders the same authored field and dialogue UI without touching saves.</summary>
        public void PreviewField() => OpenField();

        public void PreviewDialogue(MapNodeDefinition node)
        {
            if (Application.isPlaying || node == null) return;
            _pendingNode = node;
            if (_storyDialogue != null)
                _storyDialogue.Open(_storyDialogue.Resolve("node/" + _currentMap.Id + "/" + node.Id + "/base", node.Speaker, node.Portrait, node.Dialogue), null);
        }

        private void ShowModalError(string text)
        {
            ShowFeedback(text);
            if (IsModalOpen && _modalBody != null) _modalBody.text += "\n\n" + text;
        }

        private void BindButtons()
        {
            Bind(ref _listeningPrevious, _previousRegionButton, PreviousRegion);
            Bind(ref _listeningNext, _nextRegionButton, NextRegion);
            Bind(ref _listeningHome, _homeButton, GoHome);
            Bind(ref _listeningContinue, _modalContinueButton, ContinueDialogue);
            Bind(ref _listeningBattle, _modalBattleButton, BeginBattle);
            Bind(ref _listeningLater, _modalLaterButton, MaybeLater);
        }

        private static void Bind(ref Button listening, Button target, UnityAction action)
        {
            if (listening == target) return;
            if (listening != null) listening.onClick.RemoveListener(action);
            listening = target;
            if (listening != null) listening.onClick.AddListener(action);
        }
    }
}
