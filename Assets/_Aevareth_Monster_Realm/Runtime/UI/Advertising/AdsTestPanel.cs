using Aevareth.Core;
using Aevareth.Core.Advertising;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Binds the saved Home testing sheet. No UI hierarchy or styles are constructed here.</summary>
    public sealed class AdsTestPanel : MonoBehaviour, ICancelHandler
    {
        [SerializeField] private HomeScreen _home;
        [SerializeField] private RectTransform _overlay;
        [SerializeField] private Text _status;
        [SerializeField] private Toggle _adultTester, _deviceAccess;
        [SerializeField] private Button _launcher, _close, _initialize, _initializeSuite, _suite, _retry;
        [SerializeField] private Button _loadRewarded, _showRewarded, _loadInterstitial, _showInterstitial;
        [SerializeField] private Button _completed, _skipped, _failed, _unavailable;
        [SerializeField] private Button _battleBonus, _chestBonus, _recoveryBonus;
        private AdvertisingService _service;
        private float _nextRefresh;
        public bool IsOpen => _overlay != null && _overlay.gameObject.activeSelf;
        private bool SafeHome => AdsSafety.DevelopmentEnvironment && _home != null && !_home.IsNavigating &&
            !HomeTutorialController.IsRunning && !GildedLoadingScreen.IsVisible && AppRoot.Instance != null &&
            AppRoot.Instance.World.Encounter == null && !AppRoot.Instance.World.HasPendingBattle && !AppRoot.Instance.World.IsTravelling;
        private void OnEnable()
        {
            Bind(true);
            if (_overlay != null) _overlay.gameObject.SetActive(false);
            if (AdvertisingService.Instance != null) AttachService();
        }
        private void Start() => AttachService();
        private void AttachService()
        {
            _service = AdvertisingService.Instance;
            if (_service?.Controller != null) { _service.Controller.Changed -= Refresh; _service.Controller.Changed += Refresh; }
            Refresh();
        }
        private void Update()
        {
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 1;
            if (_service == null) AttachService();
            // Home offer/recovery state can change independently of ad lifecycle events.
            if (IsOpen) Refresh();
            if (_launcher != null) _launcher.interactable = SafeHome && _home.CanOpenPresentationSettings;
        }
        private void Bind(bool add)
        {
            Listen(_launcher, Open, add); Listen(_close, Close, add); Listen(_initialize, Initialize, add);
            Listen(_initializeSuite, InitializeSuite, add); Listen(_suite, Suite, add); Listen(_retry, Retry, add);
            Listen(_loadRewarded, LoadRewarded, add); Listen(_showRewarded, ShowRewardedDiagnostic, add);
            Listen(_loadInterstitial, LoadInterstitial, add); Listen(_showInterstitial, ShowInterstitial, add);
            Listen(_completed, Completed, add); Listen(_skipped, Skipped, add); Listen(_failed, Failed, add); Listen(_unavailable, Unavailable, add);
            Listen(_battleBonus, BattleBonus, add); Listen(_chestBonus, ChestBonus, add); Listen(_recoveryBonus, RecoveryBonus, add);
        }
        private static void Listen(Button button, UnityEngine.Events.UnityAction callback, bool add)
        { if (button == null) return; button.onClick.RemoveListener(callback); if (add) button.onClick.AddListener(callback); }
        public void Open()
        {
            if (!SafeHome || !_home.CanOpenPresentationSettings || _overlay == null) return;
            _overlay.gameObject.SetActive(true); _overlay.SetAsLastSibling(); Refresh(); _home.RefreshPresentationModalState(); CommerceUi.Focus(_close);
        }
        public void Close() { if (_overlay != null) _overlay.gameObject.SetActive(false); _home?.RefreshPresentationModalState(); CommerceUi.Focus(_launcher); }
        public void OnCancel(BaseEventData data) { Close(); data.Use(); }
        private AdsPrivacy Privacy => new AdsPrivacy(_adultTester != null && _adultTester.isOn && _deviceAccess != null && _deviceAccess.isOn,
            _deviceAccess != null && _deviceAccess.isOn, false, true, _adultTester == null || !_adultTester.isOn);
        private void Initialize() { if (SafeHome) _service?.InitializeForTester(false, Privacy); }
        private void InitializeSuite()
        {
            if (!SafeHome || _service == null || !_service.Controller.Initialized) return;
            Close(); _home.GetComponent<CommerceHost>()?.OpenShop();
        }
        private void Suite() { if (SafeHome) _service?.Banner?.Tick(false); Refresh(); }
        private void Retry() { _service?.RetryReward(); Refresh(); }
        private void LoadRewarded() { _service?.Controller.Load(AdFormat.Rewarded); }
        private void LoadInterstitial() { _service?.Controller.Load(AdFormat.Interstitial); }
        private void ShowRewardedDiagnostic()
        {
            if (_service != null && !_service.PendingReward) _service.Controller.ShowRewarded(_ => { /* diagnostic only; no economy reward */ }, SafeHome && IsOpen);
        }
        private void ShowInterstitial() { _service?.Controller.ShowManualInterstitial(SafeHome && IsOpen); }
        private void SetOutcome(MockAdOutcome outcome) { _service?.SetMockOutcome(outcome); Refresh(); }
        private void Completed() => SetOutcome(MockAdOutcome.Completed);
        private void Skipped() => SetOutcome(MockAdOutcome.Skipped);
        private void Failed() => SetOutcome(MockAdOutcome.Failed);
        private void Unavailable() => SetOutcome(MockAdOutcome.Unavailable);
        private void BattleBonus() => Reward(AdOpportunity.BattleVictory);
        private void ChestBonus() => Reward(AdOpportunity.ExplorationChest);
        private void Reward(AdOpportunity kind)
        {
            if (!SafeHome || !IsOpen || _service == null) return;
            _service.TryReward(kind, AppRoot.Instance.World.DevelopmentAdOffer(kind), true); Refresh();
        }
        private void RecoveryBonus()
        {
            if (!SafeHome || !IsOpen || _service == null || !_service.Controller.Available(AdFormat.Rewarded)) return;
            if (AppRoot.Instance.World.TryPrepareAdReward(AdOpportunity.Recovery, _service.Configuration, _home.ActiveMonster, out string id))
                _service.TryReward(AdOpportunity.Recovery, id, true);
            Refresh();
        }
        private void Refresh()
        {
            if (_service == null) return;
            var controller = _service.Controller;
            if (_adultTester != null) _adultTester.interactable = !controller.Initialized;
            if (_deviceAccess != null) _deviceAccess.interactable = !controller.Initialized;
            bool rewarded = controller.Available(AdFormat.Rewarded) && !_service.PendingReward && SafeHome;
            if (_loadRewarded != null) _loadRewarded.interactable = controller.Initialized && !controller.Busy;
            if (_loadInterstitial != null) _loadInterstitial.interactable = controller.Initialized && !controller.Busy;
            if (_showRewarded != null) _showRewarded.interactable = rewarded;
            if (_showInterstitial != null) _showInterstitial.interactable = SafeHome && controller.Available(AdFormat.Interstitial);
            if (_battleBonus != null) _battleBonus.interactable = rewarded && AppRoot.Instance.World.DevelopmentAdOffer(AdOpportunity.BattleVictory) != null;
            if (_chestBonus != null) _chestBonus.interactable = rewarded && AppRoot.Instance.World.DevelopmentAdOffer(AdOpportunity.ExplorationChest) != null;
            if (_recoveryBonus != null) _recoveryBonus.interactable = rewarded && _home.IsActiveMonsterSleeping;
            foreach (var button in new[] { _completed, _skipped, _failed, _unavailable }) if (button != null) button.interactable = controller.IsMock;
            if (_status != null) _status.text = "TEST ONLY · live OFF · " + (controller.IsMock ? "MOCK" : "Unity SDK") + "\n" + controller.Status +
                "\nR " + controller.Available(AdFormat.Rewarded) + " · I " + controller.Available(AdFormat.Interstitial) +
                " · Banner " + (_service.Banner != null && _service.Banner.Visible) + "\n" + _service.Eligibility +
                "\n" + _service.RewardStatus + "\n" + _service.Analytics?.Inspect();
        }
        private void OnDisable()
        {
            Bind(false);
            if (_service?.Controller != null) _service.Controller.Changed -= Refresh;
            if (_overlay != null) _overlay.gameObject.SetActive(false);
        }
    }
}
