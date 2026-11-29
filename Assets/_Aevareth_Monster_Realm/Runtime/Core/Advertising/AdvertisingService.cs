using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Core.Advertising
{
    /// <summary>Authored on AppRoot; ads never participate in the boot/navigation/save critical path.</summary>
    [DisallowMultipleComponent]
    public sealed class AdvertisingService : MonoBehaviour
    {
        [SerializeField] private AdsConfiguration _configuration;
        public static AdvertisingService Instance { get; private set; }
        public AdController Controller { get; private set; }
        public AdsConfiguration Configuration => _configuration;
        public bool PendingReward => _journal != null && _journal.HasPending;
        private AdRewardJournal _journal;
        private IAdProvider _provider;
        private float _nextConnectivity, _nextRecovery;
        private bool _paused;
        public string RewardStatus { get; private set; } = "No reward callback";
        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(this); return; }
            Instance = this;
            _provider = new DisabledAdProvider();
#if UNITY_EDITOR
            if (AdsSafety.DevelopmentEnvironment) _provider = new EditorMockAdProvider();
#elif UNITY_ANDROID && DEVELOPMENT_BUILD && AEVARETH_ADS_NETWORK_TESTS
            if (AdsSafety.DevelopmentEnvironment) _provider = new LevelPlayTestAdProvider();
#endif
            Controller = new AdController(_provider, _configuration, () => Time.realtimeSinceStartupAsDouble, AdsSafety.DevelopmentEnvironment);
            if (AdsSafety.DevelopmentEnvironment) _journal = new AdRewardJournal(JourneySavePaths.DirectoryPath);
            SceneManager.sceneLoaded += SceneLoaded;
            UpdateEnvironment();
        }
        private void SceneLoaded(Scene scene, LoadSceneMode mode) => UpdateEnvironment();
        private void UpdateEnvironment() => Controller?.SetEnvironment(Application.internetReachability != NetworkReachability.NotReachable, _paused);
        private void Update()
        {
            if (!AdsSafety.DevelopmentEnvironment) return;
            if (Time.unscaledTime >= _nextConnectivity) { _nextConnectivity = Time.unscaledTime + 2; UpdateEnvironment(); }
            Controller?.Tick();
            if (PendingReward && Time.unscaledTime >= _nextRecovery)
            { _nextRecovery = Time.unscaledTime + 5; RetryReward(); }
        }
        public void InitializeForTester(bool suiteOnly, AdsPrivacy privacy) => Controller?.Initialize(privacy, suiteOnly);
        public void SetMockOutcome(MockAdOutcome outcome)
        {
#if UNITY_EDITOR
            if (_provider is EditorMockAdProvider mock) { mock.Outcome = outcome; Controller.ResetMockAvailability(); }
#endif
        }
        public bool TryReward(AdOpportunity kind, string offerId, bool safeToPresent)
        {
            var world = AppRoot.Instance?.World;
            if (!AdsSafety.DevelopmentEnvironment || world == null || PendingReward || Controller == null || string.IsNullOrEmpty(offerId) ||
                world.DevelopmentAdOffer(kind) != offerId) return false;
            return Controller.ShowRewarded(impression =>
            {
                if (!_journal.Record(offerId, impression)) { RewardStatus = "Verified callback waiting for durable receipt"; return; }
                RetryReward();
            }, safeToPresent);
        }
        public void RetryReward()
        {
            if (_journal == null || !PendingReward || AppRoot.Instance == null) return;
            var world = AppRoot.Instance.World;
            RewardStatus = !world.CanReadPersistedProgress ? "Verified reward waiting for journey recovery" :
                _journal.Recover(world) ? "Verified test reward saved" : "Verified reward pending; retrying safely";
            if (_configuration != null && _configuration.DiagnosticLogging) Debug.Log("Development ads: " + RewardStatus, this);
        }
        private void OnApplicationPause(bool paused) { _paused = paused; UpdateEnvironment(); }
        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            Controller?.Dispose();
            if (Instance == this) Instance = null;
        }
    }
}
