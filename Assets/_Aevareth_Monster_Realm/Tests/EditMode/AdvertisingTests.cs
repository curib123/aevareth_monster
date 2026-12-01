using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.Core.Advertising;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class AdvertisingTests
    {
        private sealed class Provider : IAdProvider
        {
            public event Action<AdEvent> Event;
            public bool IsMock { get; set; } = true;
            public int InitCalls, LoadCalls, Shows;
            public string LastRequest;
            public bool FailInit, FailLoad, Silent;
            public bool[] Ready = new bool[2];
            public readonly HashSet<string> Forgotten = new HashSet<string>();
            public void Initialize(AdsConfiguration config, AdsPrivacy privacy, bool suiteOnly)
            { InitCalls++; if (!Silent) Emit(FailInit ? AdSignal.InitFailed : AdSignal.Initialized); }
            public void Load(AdFormat format)
            { LoadCalls++; if (!Silent) { Ready[(int)format] = !FailLoad; Emit(FailLoad ? AdSignal.LoadFailed : AdSignal.Loaded, format); } }
            public bool IsReady(AdFormat format) => Ready[(int)format];
            public void Show(AdFormat format, string requestId) { Shows++; LastRequest = requestId; Ready[(int)format] = false; }
            public void Emit(AdSignal signal, AdFormat format = AdFormat.Rewarded, string id = "") => Event?.Invoke(new AdEvent(signal, format, id));
            public void LaunchTestSuite() { }
            public void ForgetRequest(string requestId) => Forgotten.Add(requestId);
            public void Dispose() { Event = null; }
        }
        private AdsConfiguration _config;
        private Provider _provider;
        private AdController _controller;
        private double _now;
        private string _directory, _worldPath;
        [SetUp] public void Setup()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True, "Run native tests with AEVARETH_TEST_SESSION.");
            _now = 0;
            _config = ScriptableObject.CreateInstance<AdsConfiguration>(); _provider = new Provider();
            _controller = new AdController(_provider, _config, () => _now, true);
            _directory = Path.Combine(JourneySavePaths.DirectoryPath, "ads-unit-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _worldPath = Path.Combine(_directory, "world.json");
        }
        [TearDown] public void Teardown()
        {
            _controller.Dispose(); Object.DestroyImmediate(_config);
            Assert.That(Path.GetFullPath(_directory).StartsWith(Path.GetFullPath(JourneySavePaths.DirectoryPath) + Path.DirectorySeparatorChar), Is.True);
            Directory.Delete(_directory, true);
        }
        private void Ready(AdFormat format = AdFormat.Rewarded)
        { _controller.SetEnvironment(true, false); _controller.Initialize(default); _controller.Load(format); }
        [Test] public void MissingCredentialsAndUnresolvedPrivacyNeverCallNetworkProvider()
        {
            _provider.IsMock = false; _controller.SetEnvironment(true, false); _controller.Initialize(default);
            _controller.Load(AdFormat.Rewarded);
            Assert.That(_provider.InitCalls + _provider.LoadCalls, Is.Zero);
            Assert.That(_controller.Available(AdFormat.Rewarded), Is.False);
            Assert.That(AdsSafety.ValidateNetworkConfiguration(_config), Is.False);
        }
        [Test] public void DeviceAccessAndAgeMustBeExplicitlyResolved()
        {
            Assert.That(default(AdsPrivacy).AllowsInitialization, Is.False);
            Assert.That(new AdsPrivacy(true, false, false, true, false).AllowsInitialization, Is.False);
            Assert.That(new AdsPrivacy(true, true, false, true, true).AllowsInitialization, Is.False);
            Assert.That(new AdsPrivacy(true, true, false, true, false).AllowsInitialization, Is.True);
            Assert.That(AdsSafety.NetworkAllowed(_config, new AdsPrivacy(true, true, false, true, false), true), Is.False, "Editors never use the device provider.");
        }
        [Test] public void OfflineStartupLeavesGameplayFreeAndMockWorksWithoutCredentials()
        {
            _controller.SetEnvironment(false, false); _controller.Initialize(default); _controller.Load(AdFormat.Rewarded);
            Assert.That(_controller.Available(AdFormat.Rewarded), Is.True);
            Assert.That(_config.HasCredentials, Is.False);
        }
        [Test] public void InitializationFailureUsesBoundedBackoff()
        {
            _provider.FailInit = true; _controller.SetEnvironment(true, false); _controller.Initialize(default);
            _controller.Tick(); Assert.That(_provider.InitCalls, Is.EqualTo(1));
            foreach (double time in new[] { 2d, 6d, 14d, 100d }) { _now = time; _controller.Tick(); }
            Assert.That(_provider.InitCalls, Is.EqualTo(4)); Assert.That(_controller.Initialized, Is.False);
        }
        [Test] public void UnavailableLoadsStopAfterBoundedRetriesAndCanBeManuallyRetried()
        {
            _provider.FailLoad = true; Ready();
            foreach (double time in new[] { 2d, 6d, 14d, 100d }) { _now = time; _controller.Tick(); }
            Assert.That(_provider.LoadCalls, Is.EqualTo(4));
            _provider.FailLoad = false; _controller.Load(AdFormat.Rewarded);
            Assert.That(_controller.Available(AdFormat.Rewarded), Is.True);
        }
        [Test] public void DuplicateInitializationAndLoadRequestsAreCoalesced()
        {
            Ready(); _controller.Initialize(default); _controller.Load(AdFormat.Rewarded);
            Assert.That(_provider.InitCalls, Is.EqualTo(1)); Assert.That(_provider.LoadCalls, Is.EqualTo(1));
        }
        [Test] public void SilentLoadTimesOutAndRecovers()
        {
            _controller.SetEnvironment(true, false); _controller.Initialize(default); _provider.Silent = true;
            _controller.Load(AdFormat.Rewarded); _now = 31; _controller.Tick();
            Assert.That(_controller.Status, Does.Contain("timed out"));
            _provider.Silent = false; _now = 34; _controller.Tick();
            Assert.That(_controller.Available(AdFormat.Rewarded), Is.True);
        }
        [TestCase(AdFormat.Rewarded)] [TestCase(AdFormat.Interstitial)]
        public void ExpiredSdkReadinessDoesNotBlockReload(AdFormat format)
        {
            Ready(format); _provider.Ready[(int)format] = false;
            Assert.That(_controller.Available(format), Is.False);
            int calls = _provider.LoadCalls;
            _controller.Load(format);
            Assert.That(_provider.LoadCalls, Is.EqualTo(calls + 1));
            Assert.That(_controller.Available(format), Is.True);
        }
        [Test] public void SilentInitializationRetriesRemainBoundedAndLateFailureCannotUndoSuccess()
        {
            _provider.Silent = true; _controller.SetEnvironment(true, false); _controller.Initialize(default);
            foreach (double time in new[] { 31d, 34d, 65d, 70d, 101d, 110d, 141d, 1000d })
            { _now = time; _controller.Tick(); }
            Assert.That(_provider.InitCalls, Is.EqualTo(4));
            _provider.Emit(AdSignal.Initialized); _provider.Emit(AdSignal.InitFailed);
            Assert.That(_controller.Initialized, Is.True);
        }
        [TestCase(AdSignal.Closed)] [TestCase(AdSignal.DisplayFailed)]
        public void IncompleteViewsNeverGrantRewards(AdSignal signal)
        {
            Ready(); int rewards = 0;
            Assert.That(_controller.ShowRewarded(_ => rewards++, true), Is.True);
            _provider.Emit(signal, id: _provider.LastRequest);
            Assert.That(rewards, Is.Zero); Assert.That(_controller.Busy, Is.False);
        }
        [Test] public void VerifiedCallbackGrantsExactlyOnceAndRejectsUnknownImpressions()
        {
            Ready(); int rewards = 0; _controller.ShowRewarded(_ => rewards++, true);
            _provider.Emit(AdSignal.Rewarded, id: "unknown"); Assert.That(rewards, Is.Zero);
            _provider.Emit(AdSignal.Rewarded, id: _provider.LastRequest); _provider.Emit(AdSignal.Rewarded, id: _provider.LastRequest);
            Assert.That(rewards, Is.EqualTo(1));
        }
        [Test] public void RewardAfterCloseRemainsBoundToItsOriginalOfferWhenAnotherAdStarts()
        {
            Ready(); int first = 0, second = 0; _controller.ShowRewarded(_ => first++, true); string previous = _provider.LastRequest;
            _provider.Emit(AdSignal.Closed, id: previous); _controller.Load(AdFormat.Rewarded); _controller.ShowRewarded(_ => second++, true);
            _provider.Emit(AdSignal.Rewarded, id: previous);
            Assert.That(first, Is.EqualTo(1)); Assert.That(second, Is.Zero); Assert.That(_controller.Busy, Is.True);
        }
        [Test] public void FailedDisplayCannotLaterGrantAReward()
        {
            Ready(); int rewards = 0; _controller.ShowRewarded(_ => rewards++, true); string id = _provider.LastRequest;
            _provider.Emit(AdSignal.DisplayFailed, id: id); _provider.Emit(AdSignal.Rewarded, id: id);
            Assert.That(rewards, Is.Zero);
        }
        [Test] public void OldDisplayFailureDiscardsOnlyItsOriginalCompletion()
        {
            Ready(); int first = 0, second = 0;
            _controller.ShowRewarded(_ => first++, true); string old = _provider.LastRequest;
            _provider.Emit(AdSignal.Closed, id: old);
            _controller.Load(AdFormat.Rewarded); _controller.ShowRewarded(_ => second++, true); string current = _provider.LastRequest;
            _provider.Emit(AdSignal.DisplayFailed, id: old); _provider.Emit(AdSignal.Rewarded, id: old);
            Assert.That(first, Is.Zero); Assert.That(_controller.Busy, Is.True);
            Assert.That(_provider.Forgotten, Does.Contain(old));
            _provider.Emit(AdSignal.Rewarded, id: current); _provider.Emit(AdSignal.Closed, id: current);
            _provider.Emit(AdSignal.Rewarded, id: current);
            Assert.That(second, Is.EqualTo(1)); Assert.That(_controller.Busy, Is.False);
            Assert.That(_provider.Forgotten, Does.Contain(current));
        }
        [Test] public void WrongAdFormatCannotCloseTheActivePresentation()
        {
            Ready(); _controller.ShowRewarded(_ => { }, true); string id = _provider.LastRequest;
            _provider.Emit(AdSignal.Closed, AdFormat.Interstitial, id);
            Assert.That(_controller.Busy, Is.True);
            _provider.Emit(AdSignal.Closed, AdFormat.Rewarded, id);
            Assert.That(_controller.Busy, Is.False);
        }
        [Test] public void PendingLateRewardsAreBoundedAndExpiryReleasesProviderState()
        {
            Ready(); int rewards = 0; string first = null;
            for (int i = 0; i < 32; i++)
            {
                _controller.Load(AdFormat.Rewarded);
                Assert.That(_controller.ShowRewarded(_ => rewards++, true), Is.True);
                if (first == null) first = _provider.LastRequest;
                _provider.Emit(AdSignal.Closed, id: _provider.LastRequest);
            }
            _controller.Load(AdFormat.Rewarded);
            Assert.That(_controller.ShowRewarded(_ => rewards++, true), Is.False);
            _now = 301; _controller.Tick();
            Assert.That(_provider.Forgotten.Count, Is.EqualTo(32));
            _provider.Emit(AdSignal.Rewarded, id: first); Assert.That(rewards, Is.Zero);
            Assert.That(_controller.ShowRewarded(_ => rewards++, true), Is.True);
            _provider.Emit(AdSignal.Rewarded, id: _provider.LastRequest);
            Assert.That(rewards, Is.EqualTo(1));
        }
        [Test] public void DuplicateRequestsUnsafePresentationAndPauseAreRejected()
        {
            Ready(); Assert.That(_controller.ShowRewarded(_ => { }, false), Is.False);
            _controller.SetEnvironment(true, true); Assert.That(_controller.ShowRewarded(_ => { }, true), Is.False);
            _controller.SetEnvironment(true, false); Assert.That(_controller.ShowRewarded(_ => { }, true), Is.True);
            Assert.That(_controller.ShowRewarded(_ => { }, true), Is.False); Assert.That(_provider.Shows, Is.EqualTo(1));
        }
        [Test] public void InterstitialManualOnlyCooldownAndSessionCapSurviveSceneIndependentController()
        {
            Ready(AdFormat.Interstitial); Assert.That(_provider.Shows, Is.Zero);
            Assert.That(_controller.ShowManualInterstitial(false), Is.False);
            Assert.That(_controller.ShowManualInterstitial(true), Is.True);
            _provider.Emit(AdSignal.Displayed, AdFormat.Interstitial, _provider.LastRequest);
            _provider.Emit(AdSignal.Displayed, AdFormat.Interstitial, _provider.LastRequest);
            _provider.Emit(AdSignal.Closed, AdFormat.Interstitial, _provider.LastRequest);
            _controller.Load(AdFormat.Interstitial); Assert.That(_controller.ShowManualInterstitial(true), Is.False);
            _now = 181; Assert.That(_controller.ShowManualInterstitial(true), Is.True);
            _provider.Emit(AdSignal.Displayed, AdFormat.Interstitial, _provider.LastRequest);
            _provider.Emit(AdSignal.Closed, AdFormat.Interstitial, _provider.LastRequest);
            _now = 500; _controller.Load(AdFormat.Interstitial); Assert.That(_controller.ShowManualInterstitial(true), Is.False);
        }
        [Test] public void DisabledControllerNeverInitializesLoadsShowsOrRewards()
        {
            _controller.Dispose(); _controller = new AdController(_provider, _config, () => _now, false);
            _controller.Initialize(default); _controller.Load(AdFormat.Rewarded); _controller.Tick();
            Assert.That(_controller.ShowRewarded(_ => Assert.Fail("Production reward"), true), Is.False);
            Assert.That(_provider.InitCalls + _provider.LoadCalls + _provider.Shows, Is.Zero);
        }
        [TestCase(false, true, "com.aevareth.adstest")]
        [TestCase(true, true, "com.aevareth.production")]
        public void BuildValidationRejectsUnsafeNetworkTestDeployments(bool development, bool symbol, string id) =>
            Assert.Throws<BuildFailedException>(() => AdsBuildSafety.Validate(development, symbol, id));
        [Test] public void ProductionBuildWithoutNetworkSymbolIsAllowed() => Assert.DoesNotThrow(() => AdsBuildSafety.Validate(false, false, "com.aevareth.production"));
        [Test] public void DurableRewardRecoversAfterRestartExactlyOnceWithoutChangingSaveVersion()
        {
            var world = OfferWorld(); var journal = new AdRewardJournal(_directory);
            Assert.That(journal.Record("ads-offer:unit", "impression-a"), Is.True);
            var restartedJournal = new AdRewardJournal(_directory); world = new WorldSession(_worldPath);
            Assert.That(restartedJournal.Recover(world), Is.True); Assert.That(world.Progress.Coins, Is.EqualTo(25));
            Assert.That(Commit(world, "ads-offer:unit", "impression-a"), Is.True); Assert.That(world.Progress.Coins, Is.EqualTo(25));
            Assert.That(new WorldSession(_worldPath).LoadedSaveVersion, Is.EqualTo(WorldSession.CurrentSaveVersion));
        }
        [Test] public void RecoveryBlockedWorldPreservesVerifiedRewardUntilItsJourneyLoads()
        {
            OfferWorld(); var journal = new AdRewardJournal(_directory);
            Assert.That(journal.Record("ads-offer:unit", "recovery-proof"), Is.True);
            var blocked = (WorldSession)Activator.CreateInstance(typeof(WorldSession), BindingFlags.Instance | BindingFlags.NonPublic,
                null, new object[] { _worldPath, new Func<DateTime>(() => DateTime.UtcNow), "Recovery pending", null }, null);
            Assert.That(blocked.CanReadPersistedProgress, Is.False);
            Assert.That(journal.Recover(blocked), Is.False);
            Assert.That(journal.HasPending, Is.True);
            Assert.That(Directory.GetFiles(_directory, "*.stale-*"), Is.Empty);
            var recovered = new WorldSession(_worldPath);
            Assert.That(journal.Recover(recovered), Is.True);
            Assert.That(recovered.Progress.Coins, Is.EqualTo(25));
            Assert.That(journal.HasPending, Is.False);
        }
        [TestCase("{\"receipts\":null}")]
        [TestCase("{\"receipts\":[null]}")]
        [TestCase("{\"receipts\":[{\"offerId\":\"\",\"impressionId\":\"proof\"}]}")]
        public void MalformedReceiptQueueCannotPoisonPendingStateAndCanBeRetriedAfterRepair(string malformed)
        {
            var world = OfferWorld(); string path = Path.Combine(_directory, "development-ad-reward.json");
            File.WriteAllText(path, malformed); var journal = new AdRewardJournal(_directory);
            Assert.That(journal.Record("ads-offer:unit", "new-proof"), Is.False);
            Assert.That(journal.HasPending, Is.True);
            Assert.That(journal.Recover(world), Is.False);
            Assert.That(File.ReadAllText(path), Is.EqualTo(malformed));
            File.WriteAllText(path, "{\"receipts\":[{\"offerId\":\"ads-offer:unit\",\"impressionId\":\"repaired-proof\"}]}");
            Assert.That(journal.Recover(world), Is.True);
            Assert.That(world.Progress.Coins, Is.EqualTo(25));
            Assert.That(journal.HasPending, Is.False);
        }
        [Test] public void OrdinaryChestCreatesOneOptionalOfferAfterItsNormalRewardIsSaved()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                map.Id = "ads-chest-map"; map.DisplayName = "Ads test map";
                map.Nodes = new[] { new MapNodeDefinition { Id = "chest", Trigger = NodeTrigger.Treasure, RewardCoins = 20 } };
                File.WriteAllText(_worldPath, "{\"version\":15,\"coins\":0}");
                var world = new WorldSession(_worldPath);
                Assert.That(world.DevelopmentAdOffer(AdOpportunity.ExplorationChest), Is.Null);
                Assert.That(world.CompleteNode(map, map.Nodes[0]), Is.True, world.LastError);
                Assert.That(world.Progress.Coins, Is.EqualTo(20));
                string offer = world.DevelopmentAdOffer(AdOpportunity.ExplorationChest); Assert.That(offer, Is.Not.Null);
                world = new WorldSession(_worldPath); Assert.That(world.CompleteNode(map, map.Nodes[0]), Is.True);
                Assert.That(world.DevelopmentAdOffer(AdOpportunity.ExplorationChest), Is.EqualTo(offer));
                Assert.That(Commit(world, offer, "chest-impression"), Is.True);
                Assert.That(world.Progress.Coins, Is.EqualTo(25)); Assert.That(world.DevelopmentAdOffer(AdOpportunity.ExplorationChest), Is.Null);
            }
            finally { Object.DestroyImmediate(map); }
        }
        [Test] public void RecoveryAssistanceUsesOwnedSleepingMonsterAndIsLimitedToOneDailyClaim()
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                monster.Id = monster.DisplayName = "leafkit"; monster.MaxHp = 1000; monster.Attack = 10;
                File.WriteAllText(_worldPath, "{\"version\":15,\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":100}]}");
                DateTime now = new DateTime(2026, 11, 16, 0, 0, 0, DateTimeKind.Utc);
                var world = new WorldSession(_worldPath, () => now);
                Assert.That(world.TryUpdateRecovery("leafkit", new[] { monster }), Is.True);
                Assert.That(world.TryPrepareDevelopmentRecovery(monster, _config, out _), Is.False, "Awake companions cannot claim sleep assistance.");
                Assert.That(world.TrySetMonsterSleeping(monster, true), Is.True);
                Assert.That(world.TryPrepareDevelopmentRecovery(monster, _config, out string offer), Is.True);
                int hp = world.Progress.GetMonsterHp(monster);
                Assert.That(Commit(world, offer, "recovery-impression"), Is.True);
                Assert.That(world.Progress.GetMonsterHp(monster), Is.GreaterThan(hp));
                Assert.That(Commit(world, offer, "recovery-impression"), Is.True);
                Assert.That(world.TryPrepareDevelopmentRecovery(monster, _config, out _), Is.False);
                now = now.AddDays(1);
                Assert.That(world.TryPrepareDevelopmentRecovery(monster, _config, out _), Is.False, "Elapsed ordinary recovery already restored full HP.");
            }
            finally { Object.DestroyImmediate(monster); }
        }
        [Test] public void IncompleteOrFailedOffersCannotBeInventedByTheUi()
        {
            var world = OfferWorld();
            Assert.That(Commit(world, "ads-offer:missing", "made-up"), Is.False);
            Assert.That(Commit(world, "ads-offer:unit", ""), Is.False);
            Assert.That(world.Progress.Coins, Is.EqualTo(10));
        }
        [Test] public void SameDayRecoveryReceiptCannotBeAppliedToAReplacementJourney()
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                monster.Id = monster.DisplayName = "leafkit"; monster.MaxHp = 1000; monster.Attack = 10;
                const string save = "{\"version\":15,\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":100}]}";
                DateTime now = new DateTime(2026, 11, 16, 0, 0, 0, DateTimeKind.Utc);
                File.WriteAllText(_worldPath, save);
                var world = new WorldSession(_worldPath, () => now);
                Assert.That(world.TryUpdateRecovery("leafkit", new[] { monster }), Is.True);
                Assert.That(world.TrySetMonsterSleeping(monster, true), Is.True);
                Assert.That(world.TryPrepareDevelopmentRecovery(monster, _config, out string oldOffer), Is.True);
                var journal = new AdRewardJournal(_directory);
                Assert.That(journal.Record(oldOffer, "old-journey-recovery"), Is.True);

                File.WriteAllText(_worldPath, save);
                world = new WorldSession(_worldPath, () => now);
                Assert.That(world.TryUpdateRecovery("leafkit", new[] { monster }), Is.True);
                Assert.That(world.TrySetMonsterSleeping(monster, true), Is.True);
                Assert.That(world.TryPrepareDevelopmentRecovery(monster, _config, out string newOffer), Is.True);
                Assert.That(newOffer, Is.Not.EqualTo(oldOffer));
                int hp = world.Progress.GetMonsterHp(monster);
                Assert.That(new AdRewardJournal(_directory).Recover(world), Is.True);
                Assert.That(world.Progress.GetMonsterHp(monster), Is.EqualTo(hp));
                Assert.That(Commit(world, newOffer, "new-journey-recovery"), Is.True);
                Assert.That(world.TryPrepareDevelopmentRecovery(monster, _config, out _), Is.False);
            }
            finally { Object.DestroyImmediate(monster); }
        }
        [Test] public void OneImpressionCannotRedeemTwoDifferentOffers()
        {
            var world = OfferWorld(); Assert.That(Commit(world, "ads-offer:unit", "same-impression"), Is.True);
            Assert.That(Commit(world, "ads-offer:second", "same-impression"), Is.False); Assert.That(world.Progress.Coins, Is.EqualTo(25));
        }
        [Test] public void MultipleLateVerifiedCallbacksAreDurablyQueuedWithoutOverwritingEachOther()
        {
            var world = OfferWorld(); var journal = new AdRewardJournal(_directory);
            Assert.That(journal.Record("ads-offer:unit", "impression-a"), Is.True);
            Assert.That(journal.Record("ads-offer:second", "impression-b"), Is.True);
            Assert.That(new AdRewardJournal(_directory).Recover(world), Is.True);
            Assert.That(world.Progress.Coins, Is.EqualTo(30));
            Assert.That(Commit(world, "ads-offer:second", "impression-b"), Is.True);
            Assert.That(world.Progress.Coins, Is.EqualTo(30));
        }
        [Test] public void PresentationTimeoutReleasesTheControllerWithoutGrantingAReward()
        {
            Ready(); int grants = 0; _controller.ShowRewarded(_ => grants++, true);
            _now = 301; _controller.Tick();
            Assert.That(_controller.Busy, Is.False); Assert.That(grants, Is.Zero);
            _provider.Emit(AdSignal.Rewarded, id: _provider.LastRequest); Assert.That(grants, Is.Zero);
        }
        [Test] public void FailedAtomicWorldSaveKeepsVerifiedRewardPendingAndRetriesAfterRestart()
        {
            var world = OfferWorld(); var journal = new AdRewardJournal(_directory);
            Assert.That(journal.Record("ads-offer:unit", "recover-impression"), Is.True);
            using (var locked = new FileStream(_worldPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                Assert.That(journal.Recover(world), Is.False); Assert.That(world.Progress.Coins, Is.EqualTo(10));
                Assert.That(journal.HasPending, Is.True);
            }
            world = new WorldSession(_worldPath); Assert.That(new AdRewardJournal(_directory).Recover(world), Is.True);
            Assert.That(world.Progress.Coins, Is.EqualTo(25));
        }
        [Test] public void InterruptedReceiptRenameIsRecoveredAndOldJourneyCannotReceiveReward()
        {
            var world = OfferWorld(); var journal = new AdRewardJournal(_directory); journal.Record("ads-offer:unit", "impression-a");
            string file = Path.Combine(_directory, "development-ad-reward.json"); File.Move(file, file + ".tmp");
            Assert.That(new AdRewardJournal(_directory).Recover(world), Is.True); Assert.That(world.Progress.Coins, Is.EqualTo(25));
            journal = new AdRewardJournal(_directory); journal.Record("ads-offer:other-journey", "impression-b");
            Assert.That(journal.Recover(world), Is.True); Assert.That(world.Progress.Coins, Is.EqualTo(25)); Assert.That(journal.HasPending, Is.False);
        }
        [Test] public void SavedHomeHasNoDiagnosticControlsAndTheSingleAppRootServiceIsConfigured()
        {
            var config = AssetDatabase.LoadAssetAtPath<AdsConfiguration>(AdsDevelopmentAuthoring.ConfigurationPath);
            Assert.That(config, Is.Not.Null); Assert.That(config.EnableNetworkTests, Is.True); Assert.That(config.HasUnityCredentials, Is.True);
            Assert.That(config.TestMode, Is.False); Assert.That(config.LiveAdsEnabled, Is.True);
            Assert.That(AdsSafety.UseTestAds(config, true), Is.True, "Release credentials cannot enable live ads in development.");
            Assert.That(AdsSafety.ValidateNetworkConfiguration(config, false), Is.True);
            Assert.That(config.AndroidGameId, Is.EqualTo("800460123"));
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(AdsDevelopmentAuthoring.AppRootPath);
            Assert.That(root.GetComponents<AdvertisingService>().Length, Is.EqualTo(1));
            var scene = EditorSceneManager.OpenScene(AdsDevelopmentAuthoring.HomePath, OpenSceneMode.Additive);
            try
            {
                Assert.That(scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<AdsTestPanel>(true)), Is.Empty);
                Assert.That(scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<DevelopmentAdsOnly>(true)), Is.Empty);
                Assert.That(scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<UnityEngine.UI.Button>(true))
                    .Any(button => button.name.Contains("Ads Test")), Is.False);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
        private WorldSession OfferWorld()
        {
            File.WriteAllText(_worldPath, "{\"version\":15,\"coins\":10,\"commerceTransactions\":[{\"id\":\"ads-offer:unit\",\"operation\":\"0:15:\"},{\"id\":\"ads-offer:second\",\"operation\":\"1:5:\"}]}");
            return new WorldSession(_worldPath);
        }
        [Test] public void ReleaseSceneProcessingRemovesTheWholeTestingTreeAndPreservesHome()
        {
            var scene = EditorSceneManager.OpenPreviewScene(AdsDevelopmentAuthoring.HomePath);
            try
            {
                var home = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeScreen>(true)).Single();
                var diagnostic = new GameObject("Diagnostic build guard fixture", typeof(DevelopmentAdsOnly), typeof(AdsTestPanel));
                diagnostic.transform.SetParent(home.transform, false);
                AdsBuildSafety.StripDevelopmentUi(scene);
                Assert.That(home, Is.Not.Null);
                Assert.That(home.GetComponentInChildren<AdsTestPanel>(true), Is.Null);
                Assert.That(home.GetComponentInChildren<DevelopmentAdsOnly>(true), Is.Null);
                Assert.That(new SerializedObject(home).FindProperty("_adsTestPanel"), Is.Null);
                Assert.That(home.CanOpenPresentationSettings, Is.True);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
        private static bool Commit(WorldSession world, string offer, string impression) => (bool)typeof(WorldSession)
            .GetMethod("TryCommitVerifiedDevelopmentAd", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(world, new object[] { offer, impression });
    }
}
