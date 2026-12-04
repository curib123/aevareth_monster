using System;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Shows the saved party at the end of setup and provides a way back.</summary>
    public sealed class HomeScreen : MonoBehaviour
    {
        [SerializeField] private Text _characterName;
        [SerializeField] private Text _starterName;
        [SerializeField] private Text _identityLabel;
        [SerializeField] private Image _characterPortrait;
        [SerializeField] private Image _starterPortrait;
        [SerializeField] private Sprite _wandererSprite;
        [SerializeField] private Sprite _wayfarerSprite;
        [SerializeField] private Sprite _leafkitSprite;
        [SerializeField] private Sprite _aquafinSprite;
        [SerializeField] private Sprite _flampioSprite;
        [SerializeField] private Button _editPartyButton;
        [SerializeField] private Button _companionsButton;
        [SerializeField] private Button _exploreButton;
        [SerializeField] private Button _returnToTitleButton;
        [SerializeField] private Text _errorLabel;
        [SerializeField] private CompanionCollectionView _collectionView;
        [SerializeField] private MonsterCodexView _codexView;
        [SerializeField] private Button _codexButton;
        [SerializeField] private MonsterDefinition[] _monsterCatalog = Array.Empty<MonsterDefinition>();
        [SerializeField] private string _characterScenePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Character Creation/Character Creation.unity";
        [SerializeField] private string _titleScenePath =
            "Assets/_Aevareth_Monster_Realm/Scenes/Onboarding/Onboarding.unity";

        private Button _listeningEditButton;
        private Button _listeningExploreButton;
        private Button _listeningTitleButton;
        private Button _listeningCompanionsButton;
        private Button _listeningCodexButton;
        private bool _isLoading;
        private GameObject _monsterDetailsFocus;
        [SerializeField] private CommerceHost _commerceHost;
        [SerializeField] private PeriodicRewardsView _rewards;
        internal bool IsRewardsOpen => _rewards != null && _rewards.IsOpen;
        [SerializeField] private ProgressionSequenceController _progression;
        private GameObject _progressionFocus;
        public bool CanOpenCommerce => !_isLoading && ((_commerceHost != null && _commerceHost.IsOpen) || !IsCollectionOpen || (_codexView != null && _codexView.IsOpen));

        /// <summary>Raised once a scene transition has actually begun (not when a request was refused).</summary>
        public event Action<string> NavigationStarted;
        private static bool _recoveryOnArrival;
        internal static void RequestRecoveryOnArrival() => _recoveryOnArrival = true;
        public bool IsNavigating => _isLoading;
        /// <summary>Read-only view of the companion shown on Home, for presenters that explain it.</summary>
        public MonsterDefinition ActiveMonster
        {
            get { var root = GetRoot(); return root.World.GetActiveMonster(root.Profile.StarterId, _monsterCatalog); }
        }
        public bool IsActiveMonsterSleeping
        {
            get { var monster = ActiveMonster; return monster != null && GetRoot().World.IsMonsterSleeping(monster); }
        }
        public CompanionCollectionView CollectionView => _collectionView;
        /// <summary>The authored catalog shared by Home party controls and contextual tutorials.</summary>
        public MonsterDefinition[] MonsterCatalog => _monsterCatalog;
        public Button CollectionLaunchButton => _companionsButton != null && _companionsButton.gameObject.activeInHierarchy ? _companionsButton : _codexButton;
        public Button CollectionUpperButton
        {
            get
            {
                if(_returnToTitleButton!=null&&_returnToTitleButton.isActiveAndEnabled&&_returnToTitleButton.IsInteractable())return _returnToTitleButton;
                if(_editPartyButton!=null&&_editPartyButton.isActiveAndEnabled&&_editPartyButton.IsInteractable())return _editPartyButton;
                return TryGetComponent<HomeHubScreen>(out var hub)?hub.HeaderNavigationButton:null;
            }
        }
        public Button CollectionLowerButton => _exploreButton;
        public void ReportRecoveryError(string message) => ShowError(message);
        public bool IsCollectionOpen => (_progression != null && _progression.IsPlaying) || (TryGetComponent<RealmAdventureHost>(out var realm)&&realm.CoversInput) || (_rewards != null && _rewards.IsOpen) || (_commerceHost != null && _commerceHost.IsOpen) || (_collectionView != null && _collectionView.IsOpen) || (_codexView != null && _codexView.IsOpen) ||
            (TryGetComponent<SanctuaryScreen>(out var farm) && farm.IsAssignmentOpen) ||
            (TryGetComponent<AevarethSettingsPanel>(out var settings) && settings.IsOpen);
        public bool CanOpenPresentationSettings => !_isLoading && !IsCollectionOpen;

        public void RefreshPresentationModalState()
        {
            SetControlsInteractable(!_isLoading && !IsCollectionOpen);
            if (TryGetComponent<SanctuaryScreen>(out var farm)) farm.RefreshInputState();
        }

        private void OnEnable()
        {
            BindButtons();
            RefreshParty();
        }

        private void Start()
        {
            var root = GetRoot();
            if (!root.World.TryClearRemovedRosterBattle(root.Profile.StarterId, _monsterCatalog) ||
                !root.World.InitializeCompanionSkills(root.Profile.StarterId, _monsterCatalog))
                ShowError(root.World.LastError);
            BindButtons();
            RefreshParty();
            if (TryGetComponent<HomeHubScreen>(out _)) return;
            if (!IsCollectionOpen && EventSystem.current != null && _editPartyButton != null)
                EventSystem.current.SetSelectedGameObject(_editPartyButton.gameObject);
        }

        private void OnDisable()
        {
            _progression?.Hide();
            _progressionFocus = null;
            CloseCompanions();
            if (_codexView != null) _codexView.Close();
            UnbindButtons();
        }

        private void LateUpdate()
        {
            if (_recoveryOnArrival && !_isLoading && !IsCollectionOpen && !GildedLoadingScreen.IsVisible && !HomeTutorialController.IsRunning &&
                !GetRoot().World.HasPendingProgression)
            {
                _recoveryOnArrival = false;
                OpenActiveMonsterDetails();
            }
            Aevareth.Core.Advertising.AdvertisingService.Instance?.HomeReady(this);
            if (_progression == null || _progression.IsPlaying) return;
            if (_progression.gameObject.activeSelf)
            {
                _progression.Hide();
                RefreshParty(false);
                RefreshPresentationModalState();
                if (_progressionFocus != null && _progressionFocus.activeInHierarchy && EventSystem.current != null)
                    EventSystem.current.SetSelectedGameObject(_progressionFocus);
                _progressionFocus = null;
                return;
            }
            var root = AppRoot.Instance;
            if (root == null || !root.World.HasPendingProgression || root.World.HasPendingBattle ||
                _isLoading || GildedLoadingScreen.IsVisible || IsCollectionOpen) return;
            _progressionFocus = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            _progression.transform.SetAsLastSibling();
            _progression.Present(root.World.GetPendingProgression(_monsterCatalog), true, root.World,
                root.Profile.StarterId, _monsterCatalog);
            if (_progression.IsPlaying) RefreshPresentationModalState();
        }

        public void OpenCompanions()
        {
            if (_isLoading || IsCollectionOpen) return;
            if (_collectionView == null)
            {
                ShowError("Your companions are unavailable. Please try again.");
                return;
            }
            AppRoot root = GetRoot();
            SetControlsInteractable(false);
            ShowError(string.Empty);
            _collectionView.Open(root.World, root.Profile.StarterId, _monsterCatalog,
                RefreshParty, OnCollectionClosed, OpenCollectionMonsterDetails);
            if (TryGetComponent<SanctuaryScreen>(out var farm)) farm.RefreshInputState();
        }

        public void CloseCompanions()
        {
            if (_collectionView != null) _collectionView.Close();
        }

        public void OpenCodex()
        {
            if (_isLoading || IsCollectionOpen || _codexView == null) return;
            _monsterDetailsFocus=_codexButton!=null?_codexButton.gameObject:null;
            AppRoot root=GetRoot();SetControlsInteractable(false);ShowError(string.Empty);
            if (TryGetComponent<SanctuaryScreen>(out var farm)) farm.Scroll.StopMovement();
            _codexView.Open(root.World,root.Profile.StarterId,()=>
            {
                if(isActiveAndEnabled)RefreshParty(false);
                SetControlsInteractable(!_isLoading);
                if (TryGetComponent<SanctuaryScreen>(out var currentFarm)) currentFarm.RefreshInputState();
                if(isActiveAndEnabled&&EventSystem.current!=null&&_codexButton!=null)
                    EventSystem.current.SetSelectedGameObject(_codexButton.gameObject);
            },OpenMonsterTraining);
            if (farm != null) farm.RefreshInputState();
        }

        public void OpenActiveMonsterDetails()
        {
            AppRoot root = GetRoot();
            var monster = root.World.GetActiveMonster(root.Profile.StarterId, _monsterCatalog);
            if (monster != null) OpenMonsterDetails(monster.Id);
        }
        public void OpenMonsterDetails(string monsterId)
        {
            OpenMonsterDetails(monsterId, null, false);
        }

        private bool OpenCollectionMonsterDetails(string monsterId, Action closed)
        {
            return OpenMonsterDetails(monsterId, closed, true);
        }

        private bool OpenMonsterDetails(string monsterId, Action closed, bool fromCollection)
        {
            if(_isLoading||_codexView==null||_codexView.IsOpen||
               (fromCollection ? _collectionView==null||!_collectionView.IsOpen : IsCollectionOpen))return false;
            var root=GetRoot();bool owned=false;
            foreach(var monster in root.World.GetOwnedMonsters(root.Profile.StarterId,_monsterCatalog))if(monster.Id==monsterId){owned=true;break;}
            if(!owned)return false;
            _monsterDetailsFocus=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
            SetControlsInteractable(false);
            return _codexView.OpenDetail(root.World,root.Profile.StarterId,monsterId,()=>
            {
                if(closed==null&&isActiveAndEnabled)RefreshParty(false);
                RefreshPresentationModalState();
                if(closed!=null)closed();
                else if(isActiveAndEnabled&&EventSystem.current!=null&&_monsterDetailsFocus!=null&&_monsterDetailsFocus.activeInHierarchy)EventSystem.current.SetSelectedGameObject(_monsterDetailsFocus);
            },OpenMonsterTraining);
        }
        public void OpenMonsterTraining(string monsterId)
        {
            if (_isLoading || IsCollectionOpen || _codexView == null) return;
            OpenMonsterDetails(monsterId);
            if (_codexView.IsDetailOpen) _codexView.SetTab(true);
        }

        private void OnCollectionClosed()
        {
            SetControlsInteractable(!_isLoading);
            if (TryGetComponent<SanctuaryScreen>(out var farm)) farm.RefreshInputState();
            if (isActiveAndEnabled && EventSystem.current != null && _companionsButton != null)
                EventSystem.current.SetSelectedGameObject(_companionsButton.gameObject);
        }

        public void EditParty()
        {
            if(GetRoot().SavedProfile.HasCharacter)
            {
                if (_commerceHost != null) { _commerceHost.OpenIdentity(); return; }
                if(TryGetComponent<AevarethSettingsPanel>(out var settings))settings.Open();
                else ShowError("Your adventurer and first bond are permanently saved for this journey.");
                return;
            }
            Navigate(_characterScenePath);
        }

        public void Explore() => Explore(true);
        public void OpenWorldAtlas() => Explore(false);

        private void Explore(bool resume)
        {
            if (_isLoading || IsCollectionOpen) return;
            var root=GetRoot();
            root.World.ConsumeExplorationReturnIntent();
            root.World.ConsumePlatformerReturnIntent();
            if(resume&&root.SavedProfile.OnboardingStage==JourneyOnboardingStage.Complete&&!string.IsNullOrEmpty(root.World.Progress.CurrentMapId))root.World.RequestExplorationReturn();
            Navigate("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
        }

        public void ReturnToTitle()
        {
            Navigate(_titleScenePath);
        }

        public void RefreshParty() => RefreshParty(true);

        internal void RefreshParty(bool settleRecovery)
        {
            AppRoot root = GetRoot();
            JourneyProfile profile = root.Profile;
            if (settleRecovery && (!root.World.TryRecordHomeRest(profile.StarterId, _monsterCatalog) ||
                !root.World.EnsureStarterLevel(profile.StarterId, _monsterCatalog))) ShowError(root.World.LastError);
            string character = "Choose your adventurer";
            Sprite characterSprite = null;
            switch (profile.CharacterId)
            {
                case "wanderer": character = "Wanderer"; characterSprite = _wandererSprite; break;
                case "wayfarer": character = "Wayfarer"; characterSprite = _wayfarerSprite; break;
            }
            string starter = Array.Find(_monsterCatalog, monster => monster != null && monster.Id == profile.StarterId)
                ?.GetFormName(1) ?? "Choose your companion";
            Sprite starterSprite = null;
            switch (profile.StarterId)
            {
                case "leafkit": starterSprite = _leafkitSprite; break;
                case "aquafin": starterSprite = _aquafinSprite; break;
                case "flampio": starterSprite = _flampioSprite; break;
            }
            MonsterDefinition active = root.World.GetActiveMonster(profile.StarterId, _monsterCatalog);
            if (active != null)
            {
                int stage = root.World.Progress.GetMonsterStage(active);
                starter = active.GetFormName(stage);
                if (TryGetComponent<HomeHubScreen>(out _))
                    starterSprite = active.GetFrontForStage(stage);
                // The original chosen companion retains its sanctuary portrait.
                else if (active.Id != profile.StarterId || starterSprite == null)
                    starterSprite = active.GetFrontForStage(stage);
            }
            if (_identityLabel != null) _identityLabel.text = profile.HasCharacterDetails
                ? $"{character} · Age {profile.CharacterAge}" : "Your next chapter starts here.";
            if (_characterName != null) _characterName.text = profile.HasCharacterDetails ? profile.CharacterName : character;
            if (_starterName != null) _starterName.text = starter;
            SetPortrait(_characterPortrait, characterSprite);
            SetPortrait(_starterPortrait, starterSprite);
            if (TryGetComponent<HomeLayout>(out var legacyLayout) && !TryGetComponent<HomeHubScreen>(out _) && !TryGetComponent<SanctuaryScreen>(out _))
                legacyLayout.ApplyLayout();
            if (TryGetComponent<SanctuaryScreen>(out var farm)) farm.RefreshFarm();
            if (TryGetComponent<HomeHubScreen>(out var hub)) hub.RefreshParty(root.World, active);
            foreach (var gallery in GetComponentsInChildren<MonsterRestCollection>(true))
                gallery.Bind(root.World, profile.StarterId, _monsterCatalog);
        }

        private static AppRoot GetRoot()
        {
            return AppRoot.Instance != null
                ? AppRoot.Instance : new GameObject("AppRoot").AddComponent<AppRoot>();
        }

        private static void SetPortrait(Image image, Sprite sprite)
        {
            if (image == null) return;
            image.sprite = sprite;
            image.enabled = sprite != null;
        }

        private void Navigate(string path)
        {
            if (_isLoading || IsCollectionOpen) return;
            if (string.IsNullOrWhiteSpace(path) || !Application.CanStreamedLevelBeLoaded(path))
            {
                ShowError("This screen is unavailable. Please try again.");
                Debug.LogError($"Journey scene is not enabled in Build Settings: {path}", this);
                return;
            }

            _isLoading = true;
            SetControlsInteractable(false);
            ShowError(string.Empty);
            try
            {
                if (GildedLoadingScreen.LoadSceneAsync(path, LoadSceneMode.Single) == null)
                    throw new InvalidOperationException("Unity did not start loading the journey scene.");
                NavigationStarted?.Invoke(path);
            }
            catch (Exception exception)
            {
                _isLoading = false;
                SetControlsInteractable(true);
                ShowError("This screen could not open. Please try again.");
                Debug.LogException(exception, this);
            }
        }

        private void SetControlsInteractable(bool interactable)
        {
            foreach (var gallery in GetComponentsInChildren<MonsterRestCollection>(true)) gallery.SetControlsInteractable(interactable);
            if (TryGetComponent<HomeHubScreen>(out var hub)) hub.SetControlsInteractable(interactable);
            if (_editPartyButton != null) _editPartyButton.interactable = interactable;
            if (_exploreButton != null) _exploreButton.interactable = interactable;
            if (_returnToTitleButton != null) _returnToTitleButton.interactable = interactable;
            if (_companionsButton != null) _companionsButton.interactable = interactable;
            if (_codexButton != null) _codexButton.interactable = interactable;
        }

        private void ShowError(string message)
        {
            if (_errorLabel != null) _errorLabel.text = message;
        }

        private void BindButtons()
        {
            UnbindButtons();
            _listeningEditButton = _editPartyButton;
            _listeningExploreButton = _exploreButton;
            _listeningCompanionsButton = _companionsButton;
            _listeningCodexButton = _codexButton;
            if (_listeningCodexButton != null) _listeningCodexButton.onClick.AddListener(OpenCodex);
            if (_listeningCompanionsButton != null) _listeningCompanionsButton.onClick.AddListener(OpenCompanions);
            if (_listeningExploreButton != null) _listeningExploreButton.onClick.AddListener(Explore);
            if (_listeningEditButton != null) _listeningEditButton.onClick.AddListener(EditParty);
            _listeningTitleButton = _returnToTitleButton;
            if (_listeningTitleButton != null) _listeningTitleButton.onClick.AddListener(ReturnToTitle);
        }

        private void UnbindButtons()
        {
            if (_listeningEditButton != null) _listeningEditButton.onClick.RemoveListener(EditParty);
            if (_listeningExploreButton != null) _listeningExploreButton.onClick.RemoveListener(Explore);
            if (_listeningTitleButton != null) _listeningTitleButton.onClick.RemoveListener(ReturnToTitle);
            if (_listeningCompanionsButton != null) _listeningCompanionsButton.onClick.RemoveListener(OpenCompanions);
            if (_listeningCodexButton != null) _listeningCodexButton.onClick.RemoveListener(OpenCodex);
            _listeningEditButton = _listeningTitleButton = null;
            _listeningExploreButton = null;
            _listeningCompanionsButton = null;
            _listeningCodexButton = null;
        }
    }
}
