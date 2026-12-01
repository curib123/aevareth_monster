using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Core.Advertising
{
    /// <summary>The existing AppRoot ads manager; normal navigation and rewards never depend on ads.</summary>
    [DisallowMultipleComponent]
    public sealed class AdvertisingService : MonoBehaviour
    {
        [SerializeField] private AdsConfiguration _configuration;
        public static AdvertisingService Instance { get; private set; }
        public AdController Controller { get; private set; }
        public AdsConfiguration Configuration => _configuration;
        public AdFrequencyController Frequency { get; private set; }
        public AdaptiveAdScheduler Scheduler { get; private set; }
        public AdAnalyticsService Analytics { get; private set; }
        public BannerController Banner { get; private set; }
        public bool PendingReward => _rewards != null && _rewards.Pending;
        public string RewardStatus => _rewards?.Status ?? "Ads disabled";
        public bool IsOnline => Application.internetReachability != NetworkReachability.NotReachable;
        public event Action RewardsChanged;
        private AdRewardService _rewards;
        private IAdProvider _provider;
        private WorldSession _world;
        private float _nextConnectivity, _nextRecovery, _nextSave;
        private bool _paused, _online, _frequencyReadHealthy = true, _sessionEnded, _homeTransition, _preload, _initializationRequested;
        private string _placement = "diagnostic", _frequencyPath, _analyticsPath;
        private Action _afterAd;
        private bool _rewardShowing, _rewardCompleted;
        private AdTransition _homeOpportunity;
        private AdBannerSlot _bannerOwner;
        private int _bannerFrame;
        private StoryDialogueView[] _dialogues = Array.Empty<StoryDialogueView>();
        private MonsterManagementTutorialController[] _managementLessons = Array.Empty<MonsterManagementTutorialController>();
        private BattleTutorialController[] _battleLessons = Array.Empty<BattleTutorialController>();
        private ProgressionSequenceController[] _progressions = Array.Empty<ProgressionSequenceController>();
        public double Now => Frequency == null || _world == null ? 0 :
            TrustedClock.Evaluate(Frequency.State.Clock, _world.RewardTimeSource, out _).Ticks / (double)TimeSpan.TicksPerSecond;
        public bool GameplayReady => AppRoot.Instance != null && AppRoot.Instance.SavedProfile.OnboardingStage == JourneyOnboardingStage.Complete &&
            !AppRoot.Instance.SavedProfile.ShouldOfferHomeTutorial && _world != null && _world.CanReadPersistedProgress &&
            !_world.HasPendingProgression && !_world.HasPendingBattle && _world.Encounter == null && !_world.IsTravelling &&
            !HomeTutorialController.IsRunning && !GildedLoadingScreen.IsVisible && !_paused && !CriticalPresentation();
        private bool CriticalPresentation()
        {
            foreach (var view in _dialogues) if (view != null && view.CoversInput) return true;
            foreach (var view in _managementLessons) if (view != null && view.isActiveAndEnabled && view.IsRunning) return true;
            foreach (var view in _battleLessons) if (view != null && view.isActiveAndEnabled && view.IsRunning) return true;
            foreach (var view in _progressions) if (view != null && view.isActiveAndEnabled && view.IsPlaying) return true;
            return false;
        }
        private void CachePresentation(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return;
            var roots = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                .Where(loaded => loaded.IsValid() && loaded.isLoaded)
                .SelectMany(loaded => loaded.GetRootGameObjects()).ToArray();
            _dialogues = roots.SelectMany(root => root.GetComponentsInChildren<StoryDialogueView>(true)).ToArray();
            _managementLessons = roots.SelectMany(root => root.GetComponentsInChildren<MonsterManagementTutorialController>(true)).ToArray();
            _battleLessons = roots.SelectMany(root => root.GetComponentsInChildren<BattleTutorialController>(true)).ToArray();
            _progressions = roots.SelectMany(root => root.GetComponentsInChildren<ProgressionSequenceController>(true)).ToArray();
        }
        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            if (_configuration == null) _configuration = Resources.Load<AdsConfiguration>(AdsConfiguration.ResourcePath);
            _provider = new DisabledAdProvider();
#if UNITY_EDITOR
            if (AdsSafety.Enabled(_configuration)) _provider = new EditorMockAdProvider();
#elif UNITY_ANDROID
            if (AdsSafety.Enabled(_configuration)) _provider = new UnityAdsProvider();
#endif
            Controller = new AdController(_provider, _configuration, () => Time.realtimeSinceStartupAsDouble, AdsSafety.Enabled(_configuration));
            if (AdsSafety.Enabled(_configuration))
            {
                _rewards = new AdRewardService(JourneySavePaths.DirectoryPath);
                _frequencyPath = Path.Combine(JourneySavePaths.DirectoryPath, "ads-frequency.json");
                _analyticsPath = Path.Combine(JourneySavePaths.DirectoryPath, "ads-analytics.json");
                var state = AdLocalStorage.Read<AdFrequencyState>(_frequencyPath, out _frequencyReadHealthy);
                _frequencyReadHealthy &= state.IsValid;
                Frequency = new AdFrequencyController(_configuration, _frequencyReadHealthy ? state : null) { PersistenceHealthy = _frequencyReadHealthy };
                Scheduler = new AdaptiveAdScheduler(Frequency);
                var analytics = AdLocalStorage.Read<AdAnalyticsSnapshot>(_analyticsPath, out bool healthy);
                if (!healthy || analytics.Metrics == null || analytics.Recent == null || analytics.ActiveDays == null ||
                    analytics.Metrics.Count > 256 || analytics.Recent.Count > 32 || analytics.ActiveDays.Count > 14 ||
                    analytics.Metrics.Any(metric => metric == null || metric.Event == null || metric.Placement == null)) analytics = new AdAnalyticsSnapshot();
                Analytics = new AdAnalyticsService(_configuration, analytics);
                Banner = new BannerController(_provider, _configuration, () => Time.realtimeSinceStartupAsDouble);
                Banner.AcceptedEvent += BannerEvent;
                Controller.AcceptedEvent += AcceptEvent;
                Controller.Changed += PresentationChanged;
            }
            SceneManager.sceneLoaded += SceneLoaded;
            CachePresentation(SceneManager.GetActiveScene());
            UpdateEnvironment();
        }
        private void Start() { BindWorld(); Analytics?.Begin((long)(Now / 86400)); }
        private void BindWorld()
        {
            var world = AppRoot.Instance?.World;
            if (world == _world) return;
            if (_world != null) { _world.AdBattleCompleted -= BattleCompleted; _world.AdRewardGranted -= RewardGranted; }
            _world = world;
            if (_world != null) { _world.AdBattleCompleted += BattleCompleted; _world.AdRewardGranted += RewardGranted; Frequency?.BindJourney(_world.Progress.SkillSeed); }
        }
        private void BattleCompleted() { Frequency?.BattleCompleted(); SaveLocal(); }
        private void RewardGranted(AdOpportunity kind, AdRewardOffer offer)
        {
            Analytics?.Record("reward_granted", kind.ToString(), Controller.IsMock);
            if (offer.coins > 0) Analytics?.Record("reward_coins", kind.ToString(), Controller.IsMock, offer.coins);
            if (offer.count > 0) Analytics?.Record("reward_items", kind.ToString(), Controller.IsMock, offer.count);
            if (offer.Experience > 0) Analytics?.Record("reward_exp", kind.ToString(), Controller.IsMock, offer.Experience);
            if (offer.hp > 0) Analytics?.Record("reward_hp_percent", kind.ToString(), Controller.IsMock, offer.hp);
            SaveLocal(); RewardsChanged?.Invoke();
        }
        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        { Banner?.Hide(); _bannerOwner = null; CachePresentation(scene); BindWorld(); UpdateEnvironment(); }
        private void UpdateEnvironment()
        {
            bool online = IsOnline;
            if (online && !_online) Banner?.ConnectivityReturned();
            _online = online; Controller?.SetEnvironment(online, _paused);
            if (!online || _paused) Banner?.Hide();
        }
        private void Update()
        {
            if (Frequency == null) return;
            BindWorld();
            if (Time.unscaledTime >= _nextConnectivity) { _nextConnectivity = Time.unscaledTime + 2; UpdateEnvironment(); }
            if (!_initializationRequested && GameplayReady)
            {
                _initializationRequested = true;
                Controller.Initialize(default);
            }
            Controller?.Tick();
            if (_preload && Controller.Initialized && !Controller.Busy && !_paused && (_online || Controller.IsMock) && Now >= Frequency.State.RetryAfter)
            { _preload = false; Controller.Load(AdFormat.Rewarded); Controller.Load(AdFormat.Interstitial); }
            if (Banner != null && Time.frameCount - _bannerFrame > 1) { Banner.Tick(false); _bannerOwner = null; }
            string scene = SceneManager.GetActiveScene().name;
            bool activeScene = scene == "Home" || scene == "World Map" || scene == "Battle";
            if (!_paused && activeScene && AppRoot.Instance?.SavedProfile.OnboardingStage == JourneyOnboardingStage.Complete && !Controller.Busy && !GildedLoadingScreen.IsVisible)
            { double delta = Math.Min(2, Time.unscaledDeltaTime); Frequency?.Active(delta); Analytics?.Active(delta); }
            if (PendingReward && Time.unscaledTime >= _nextRecovery) { _nextRecovery = Time.unscaledTime + 5; RetryReward(); }
            if (Time.unscaledTime >= _nextSave && GameplayReady && scene == "Home")
            { _nextSave = Time.unscaledTime + 60; SaveLocal(); }
        }
        public void InitializeForTester(bool suiteOnly, AdsPrivacy privacy) { if (!suiteOnly) Controller?.Initialize(privacy); }
        public void SetMockOutcome(MockAdOutcome outcome)
        {
#if UNITY_EDITOR
            if (_provider is EditorMockAdProvider mock) { Banner?.Hide(); mock.Outcome = outcome; Controller.ResetMockAvailability(); }
#endif
        }
        public bool CanOfferReward => Frequency != null && GameplayReady && !PendingReward && Controller != null &&
            (_online || Controller.IsMock) && Controller.Available(AdFormat.Rewarded) && Frequency.PromptsAllowed(Now);
        public void OfferShown(string placement) => Analytics?.Record("offer", placement, Controller.IsMock);
        public void OfferDeclined(string placement)
        { Frequency?.Declined(Now); Analytics?.Record("declined", placement, Controller.IsMock); SaveLocal(); }
        public bool TryReward(AdOpportunity kind, string offerId, bool safeToPresent)
        {
            BindWorld();
            if (Frequency == null || _world == null || PendingReward || Controller == null || !safeToPresent ||
                string.IsNullOrEmpty(offerId) || _world.DevelopmentAdOffer(kind) != offerId) return false;
            _placement = kind.ToString();
            _rewardShowing = true; _rewardCompleted = false;
            Analytics?.Record("opt_in", _placement, Controller.IsMock);
            Banner?.Hide();
            bool shown = Controller.ShowRewarded(impression =>
            {
                _rewardCompleted = true;
                Frequency?.CompletedReward(Now);
                Analytics?.Record("completed", kind.ToString(), Controller.IsMock);
                _rewards.Record(offerId, impression); RetryReward(); SaveLocal();
            }, safeToPresent);
            if (!shown) { _rewardShowing = false; _placement = "diagnostic"; }
            return shown;
        }
        public void RetryReward()
        { BindWorld(); if (_rewards != null && PendingReward && _world != null && _world.CanReadPersistedProgress) _rewards.Recover(_world); }
        private AdGameplayContext Context(bool safe) => new AdGameplayContext(safe, _online || Controller.IsMock,
            Controller.Available(AdFormat.Interstitial), Controller.Busy || PendingReward, GameplayReady);
        public string Eligibility => Scheduler == null ? "Disabled" : Scheduler.Inspect(Context(true), Now) +
            "\nPlay " + (int)Frequency.State.ActiveSeconds + "s · battles " + (Frequency.State.CompletedBattles - Frequency.State.BattlesAtInterstitial) +
            " · hour " + Frequency.State.Interstitials.Count + "/6" +
            "\nProtection " + (int)Math.Max(0, Frequency.State.SuppressUntil - Now) + "s · retry " +
            (int)Math.Max(0, Frequency.State.RetryAfter - Now) + "s · prompts " +
            (int)Math.Max(0, Math.Max(Frequency.State.PromptsAfter, Frequency.State.RewardOfferAfter) - Now) + "s";
        public bool TryTransition(AdTransition transition, bool safe, Action continued = null)
        {
            if (Scheduler == null || !Scheduler.Eligible(Context(safe), Now)) return false;
            Banner?.Hide(); _placement = transition.ToString(); _afterAd = continued;
            bool shown = Controller.ShowScheduledInterstitial(true);
            if (!shown) _afterAd = null;
            return shown;
        }
        public void QueueHomeTransition(AdTransition opportunity = AdTransition.ReturningHome)
        { _homeTransition = Frequency != null; _homeOpportunity = opportunity; Banner?.Hide(); }
        public void HomeReady(HomeScreen home)
        {
            if (!_homeTransition || home == null || GildedLoadingScreen.IsVisible) return;
            _homeTransition = false;
            TryTransition(_homeOpportunity, home.CanOpenPresentationSettings && !home.IsNavigating);
        }
        public bool PresentBanner(AdBannerSlot slot, bool eligible)
        {
            if (Banner == null || !Controller.Initialized) return false;
            _bannerOwner = slot; _bannerFrame = Time.frameCount;
            Banner.Tick(eligible && GameplayReady && !Controller.Busy && !PendingReward && (_online || Controller.IsMock) &&
                Now - Frequency.State.LastAd >= Math.Max(30, _configuration.MinimumAdGapSeconds));
            return Banner.Reserved;
        }
        public void HideBanner(AdBannerSlot slot) { if (_bannerOwner == slot) { Banner?.Tick(false); _bannerOwner = null; } }
        private void BannerEvent(AdEvent signal)
        {
            if (signal.Signal == AdSignal.Displayed) Analytics?.Record("impression", "Banner", Controller.IsMock);
            if (signal.Signal == AdSignal.LoadFailed || signal.Signal == AdSignal.DisplayFailed) Analytics?.Record("load_failure", "Banner", Controller.IsMock);
        }
        private void AcceptEvent(AdEvent signal)
        {
            if (signal.Signal == AdSignal.Initialized || signal.Signal == AdSignal.Closed || signal.Signal == AdSignal.DisplayFailed) _preload = true;
            if (signal.Signal == AdSignal.Displayed) { Frequency?.Displayed(signal.Format, Now); Analytics?.Record("impression", _placement, Controller.IsMock); }
            if (signal.Signal == AdSignal.Closed)
            {
                Frequency?.Closed(Now);
                if (signal.Format == AdFormat.Rewarded && _rewardShowing && !_rewardCompleted)
                { Frequency?.Declined(Now); Analytics?.Record("skipped", _placement, Controller.IsMock); }
                _rewardShowing = false;
            }
            if (signal.Signal == AdSignal.LoadFailed || signal.Signal == AdSignal.DisplayFailed || signal.Signal == AdSignal.InitFailed)
            {
                Frequency?.Failed(Now); Analytics?.Record("request_failure", signal.Format.ToString(), Controller.IsMock);
                if (!string.IsNullOrEmpty(signal.Detail)) Analytics?.Record("error:" + signal.Detail, signal.Format.ToString(), Controller.IsMock);
            }
            if (signal.Signal == AdSignal.Rewarded && _placement == "diagnostic") Frequency?.CompletedReward(Now);
            SaveLocal();
        }
        private void PresentationChanged()
        {
            if (Controller.Busy) return;
            _placement = "diagnostic"; _rewardShowing = false;
            var next = _afterAd; _afterAd = null;
            next?.Invoke();
        }
        private void SaveLocal()
        {
            if (Frequency == null) return;
            if (_frequencyReadHealthy) Frequency.PersistenceHealthy = AdLocalStorage.Write(_frequencyPath, Frequency.State);
            if (_configuration.LocalAnalytics && !AdLocalStorage.Write(_analyticsPath, Analytics.Snapshot) && _configuration.DiagnosticLogging)
                Debug.LogWarning("Ads local analytics could not be saved.", this);
        }
        private void OnApplicationPause(bool paused) { _paused = paused; UpdateEnvironment(); if (paused) SaveLocal(); }
        private void OnApplicationQuit() => EndSession();
        private void EndSession()
        {
            if (_sessionEnded || Frequency == null) return;
            _sessionEnded = true;
            Analytics?.Record("session_end", "session", Controller.IsMock, Frequency.SessionActiveSeconds);
            if (Now - Frequency.State.LastAd < 30) Analytics?.Record("exit_within_30s_of_ad", "session", Controller.IsMock);
            SaveLocal();
        }
        private void OnDestroy()
        {
            if (Instance != this) return;
            EndSession(); SceneManager.sceneLoaded -= SceneLoaded;
            if (_world != null) { _world.AdBattleCompleted -= BattleCompleted; _world.AdRewardGranted -= RewardGranted; }
            Banner?.Dispose(); Controller?.Dispose(); RewardsChanged = null; Instance = null;
        }
    }
}
