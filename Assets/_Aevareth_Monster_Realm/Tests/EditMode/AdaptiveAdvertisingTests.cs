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
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class AdaptiveAdvertisingTests
    {
        private AdsConfiguration _config;
        private MonsterDefinition _monster;
        private string _directory, _path;
        private Clock _clock;
        private sealed class Clock : IRewardTimeSource
        {
            public DateTime UtcNow { get; private set; } = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
            public long MonotonicMilliseconds { get; private set; } = 1000;
            public string BootId => "ads-qa";
            public void Advance(int seconds) { UtcNow = UtcNow.AddSeconds(seconds); MonotonicMilliseconds += seconds * 1000L; }
        }
        [SetUp] public void Setup()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True);
            _config = ScriptableObject.CreateInstance<AdsConfiguration>();
            _config.AutomaticInterstitials = true;
            _monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _monster.Id = _monster.DisplayName = "leafkit"; _monster.MaxHp = 1000; _monster.Attack = 10;
            _directory = Path.Combine(JourneySavePaths.DirectoryPath, "adaptive-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _path = Path.Combine(_directory, "world.json"); _clock = new Clock();
        }
        [TearDown] public void Cleanup()
        {
            Object.DestroyImmediate(_config); Object.DestroyImmediate(_monster);
            Assert.That(Path.GetFullPath(_directory).StartsWith(Path.GetFullPath(JourneySavePaths.DirectoryPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase), Is.True);
            Directory.Delete(_directory, true);
        }
        private WorldSession World()
        {
            File.WriteAllText(_path, "{\"version\":15,\"coins\":100,\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":100}]}");
            var world = new WorldSession(_path, () => _clock.UtcNow) { RewardTimeSource = _clock };
            Assert.That(world.TryUpdateRecovery("leafkit", new[] { _monster }), Is.True);
            return world;
        }
        private static void Earn(WorldSession world, AdOpportunity kind, int coins = 12) => typeof(WorldSession)
            .GetMethod("AddEarnedAdOffer", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(world, new object[] { world.Progress, kind, coins, null });
        private static bool Commit(WorldSession world, string id, string proof) => (bool)typeof(WorldSession)
            .GetMethod("TryCommitVerifiedDevelopmentAd", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(world, new object[] { id, proof });
        private static AdGameplayContext Ready(bool safe = true, bool online = true, bool ready = true, bool busy = false, bool progressed = true) =>
            new AdGameplayContext(safe, online, ready, busy, progressed);
        [TestCase(true, true, false, true, true)] [TestCase(true, false, true, true, true)]
        [TestCase(true, false, false, true, true)] [TestCase(true, true, true, true, true)]
        [TestCase(false, true, false, true, true)] [TestCase(false, true, true, true, true)]
        [TestCase(false, false, false, false, false)] [TestCase(false, false, true, false, true)]
        public void BuildModeForcesDevelopmentTestsAndAllowsConfiguredReleaseAds(bool development, bool testMode, bool live, bool testAds, bool allowed)
        {
            _config.EnableNetworkTests = true; _config.AndroidGameId = "800460123";
            _config.RewardedAdUnit = "BP_Rewarded_Android"; _config.InterstitialAdUnit = "BP_Interstitial_Android"; _config.BannerAdUnit = "BP_Banner_Android";
            _config.TestMode = testMode; _config.LiveAdsEnabled = live;
            Assert.That(AdsSafety.UseTestAds(_config, development), Is.EqualTo(testAds));
            Assert.That(AdsSafety.Enabled(_config, development), Is.EqualTo(allowed));
            Assert.That(AdsSafety.ValidateNetworkConfiguration(_config, development), Is.EqualTo(allowed));
        }

        [Test]
        public void DisabledTestDeliveryCannotFallBackToLiveAdsInDevelopment()
        {
            _config.TestMode = false; _config.LiveAdsEnabled = true; _config.EnableNetworkTests = false;
            Assert.That(AdsSafety.UseTestAds(_config, true), Is.True);
            Assert.That(AdsSafety.Enabled(_config, true), Is.False);
            Assert.That(AdsSafety.ValidateNetworkConfiguration(_config, true), Is.False);
            Assert.That(AdsSafety.Enabled(_config, false), Is.True);
            var saved = Resources.Load<AdsConfiguration>(AdsConfiguration.ResourcePath);
            bool testsEnabled = saved.EnableNetworkTests;
            try
            {
                saved.EnableNetworkTests = false;
                Assert.DoesNotThrow(() => AdsBuildSafety.Validate(true, false, "com.aevareth.production"));
            }
            finally { saved.EnableNetworkTests = testsEnabled; }
        }

        [TestCase("com.aevareth.monster.adventure.test", true)]
        [TestCase("com.aevareth.monster.skilltest", true)]
        [TestCase("com.aevareth.monster.fullcheat.test", true)]
        [TestCase("com.DefaultCompany.aevareth_monster.adstest", true)]
        [TestCase("com.DefaultCompany.aevareth_monster", false)]
        public void IsolatedAndroidPackagesCannotFallBackToLiveAds(string applicationId, bool expectedTest)
        {
            _config.TestMode = false;
            _config.LiveAdsEnabled = true;
            _config.EnableNetworkTests = false;
            _config.AndroidGameId = "fixture-game";
            _config.RewardedAdUnit = "rewarded";
            _config.InterstitialAdUnit = "interstitial";
            _config.BannerAdUnit = "banner";

            bool testPackage = AdsSafety.IsTestApplicationId(applicationId);
            Assert.That(AdsSafety.UseTestAds(_config, testPackage), Is.EqualTo(expectedTest));
            Assert.That(AdsSafety.ValidateNetworkConfiguration(_config, testPackage), Is.EqualTo(!expectedTest));
        }

        [Test]
        public void SdkConsentIsUsedUntilAnExplicitPrivacyChoiceIsProvided()
        {
            _config.EnableNetworkTests = true; _config.LiveAdsEnabled = true; _config.TestMode = false;
            _config.AndroidGameId = "production-game"; _config.RewardedAdUnit = "rewarded";
            _config.InterstitialAdUnit = "interstitial"; _config.BannerAdUnit = "banner";
            Assert.That(AdsSafety.NetworkAllowed(_config, default, true, false), Is.True);
            Assert.That(AdsSafety.NetworkAllowed(_config, new AdsPrivacy(true, false, false, true, false), true, false), Is.False);
            Assert.That(AdsSafety.NetworkAllowed(_config, new AdsPrivacy(true, true, false, true, true), true, false), Is.False);
            Assert.That(AdsSafety.NetworkAllowed(_config, default, false, false), Is.False);
            Assert.That(AdsSafety.NetworkAllowed(_config, default, true), Is.False, "Editor validation never initializes a real network SDK.");
        }

        [Test]
        public void DifferentAdFormatsRequireDifferentConfiguredUnits()
        {
            _config.AndroidGameId = "configured-game"; _config.RewardedAdUnit = "rewarded";
            _config.InterstitialAdUnit = "rewarded"; _config.BannerAdUnit = "banner";
            Assert.That(_config.HasUnityCredentials, Is.False);
            _config.InterstitialAdUnit = "interstitial";
            Assert.That(_config.HasUnityCredentials, Is.True);
        }

        [Test]
        public void InitializedSdkIdentityCannotAdoptMutatedCredentials()
        {
            _config.EnableNetworkTests = true; _config.AndroidGameId = "original-game";
            _config.RewardedAdUnit = "rewarded"; _config.InterstitialAdUnit = "interstitial"; _config.BannerAdUnit = "banner";
            var provider = new UnityAdsProvider(); var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(UnityAdsProvider).GetField("_config", flags).SetValue(provider, _config);
            typeof(UnityAdsProvider).GetField("_gameId", flags).SetValue(provider, _config.AndroidGameId);
            typeof(UnityAdsProvider).GetField("_testMode", flags).SetValue(provider, true);
            var units = (string[])typeof(UnityAdsProvider).GetField("_units", flags).GetValue(provider);
            units[0] = _config.RewardedAdUnit; units[1] = _config.InterstitialAdUnit; units[2] = _config.BannerAdUnit;
            var matches = typeof(UnityAdsProvider).GetProperty("ConfigurationUnchanged", flags);
            Assert.That(matches.GetValue(provider), Is.True);
            _config.AndroidGameId = "different-game";
            Assert.That(matches.GetValue(provider), Is.False);
            _config.AndroidGameId = "original-game"; _config.RewardedAdUnit = "different-unit";
            Assert.That(matches.GetValue(provider), Is.False);
            provider.Dispose();
        }
        private AdFrequencyController Mature(AdsConfiguration config = null)
        {
            var frequency = new AdFrequencyController(config ?? _config);
            for (int i = 0; i < 600; i++) frequency.Active(1);
            for (int i = 0; i < 5; i++) frequency.BattleCompleted();
            return frequency;
        }

        [Test]
        public void ShippedRootKeepsGameplayTransitionsFreeOfAutomaticInterstitials()
        {
            var config = Resources.Load<AdsConfiguration>(AdsConfiguration.ResourcePath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/Core/AppRoot.prefab");
            Assert.That(prefab.GetComponentInChildren<AdvertisingService>(true).Configuration, Is.SameAs(config));
            Assert.That(config.AutomaticInterstitials, Is.False);
            var scheduler = new AdaptiveAdScheduler(Mature(config));
            Assert.That(scheduler.Inspect(Ready(), 1000), Is.EqualTo("Automatic ads off"));
            Assert.That(new AdaptiveAdScheduler(Mature()).Eligible(Ready(), 1000), Is.True,
                "The same elapsed gameplay and battle count are otherwise eligible.");
        }

        [TestCase(300)] [TestCase(1800)] [TestCase(10800)]
        public void ShortMediumAndLongSessionsRespectEveryInterstitialGate(int seconds)
        {
            var frequency = new AdFrequencyController(_config); var scheduler = new AdaptiveAdScheduler(frequency);
            var shown = new List<(int time, int battles)>();
            for (int time = 1; time <= seconds; time++)
            {
                frequency.Active(1);
                if (time % 60 == 0) frequency.BattleCompleted();
                if (time % 90 != 0 || !scheduler.Eligible(Ready(), time)) continue;
                Assert.That(time, Is.GreaterThanOrEqualTo(600));
                if (shown.Count > 0)
                {
                    Assert.That(time - shown.Last().time, Is.GreaterThanOrEqualTo(240));
                    Assert.That(frequency.State.CompletedBattles - shown.Last().battles, Is.GreaterThanOrEqualTo(5));
                }
                Assert.That(shown.Count(ad => time - ad.time < 3600), Is.LessThan(6));
                shown.Add((time, frequency.State.CompletedBattles)); frequency.Displayed(AdFormat.Interstitial, time); frequency.Closed(time + 20);
            }
            if (seconds < 600) Assert.That(shown, Is.Empty); else Assert.That(shown.Count, Is.GreaterThan(0));
        }
        [TestCase(false, true, true, false, true)] [TestCase(true, false, true, false, true)]
        [TestCase(true, true, false, false, true)] [TestCase(true, true, true, true, true)] [TestCase(true, true, true, false, false)]
        public void EveryUnsafeContextSkipsImmediately(bool safe, bool online, bool ready, bool busy, bool progressed) =>
            Assert.That(new AdaptiveAdScheduler(Mature()).Eligible(Ready(safe, online, ready, busy, progressed), 1000), Is.False);
        [Test] public void FrequencyPersistsAcrossRestartsAndUsesARollingHour()
        {
            var frequency = Mature();
            for (int i = 0; i < 6; i++)
            {
                for (int j = 0; j < 5; j++) frequency.BattleCompleted();
                frequency.Displayed(AdFormat.Interstitial, 1000 + i * 300);
            }
            var restored = new AdFrequencyController(_config, JsonUtility.FromJson<AdFrequencyState>(JsonUtility.ToJson(frequency.State)));
            Assert.That(restored.InterstitialReason(3000), Is.EqualTo("Session warm-up"));
            for (int i = 0; i < 180; i++) restored.Active(1);
            for (int i = 0; i < 5; i++) restored.BattleCompleted();
            Assert.That(restored.InterstitialReason(3000), Is.EqualTo("Rolling-hour cap"));
            Assert.That(restored.InterstitialReason(4600), Is.Empty);
        }
        [Test] public void RewardedCompletionAndTwoDeclinesReduceFrequency()
        {
            var frequency = Mature(); frequency.CompletedReward(1000);
            Assert.That(frequency.InterstitialReason(1299), Is.EqualTo("Rewarded engagement protection"));
            Assert.That(frequency.InterstitialReason(1300), Is.Empty);
            Assert.That(frequency.PromptsAllowed(1059), Is.False);
            frequency.Declined(1300); frequency.Declined(1301);
            Assert.That(frequency.PromptsAllowed(1800), Is.False); Assert.That(frequency.AdaptiveInterval, Is.EqualTo(480));
            frequency.CompletedReward(1900); Assert.That(frequency.AdaptiveInterval, Is.EqualTo(240));
        }
        [Test] public void GapsStartAtCloseAndFailedRequestsBackOff()
        {
            var frequency = Mature(); frequency.Displayed(AdFormat.Rewarded, 1000); frequency.Closed(1150);
            Assert.That(frequency.InterstitialReason(1200), Is.EqualTo("Another ad just closed"));
            frequency.Failed(1210); Assert.That(frequency.InterstitialReason(1269), Is.EqualTo("Failed-request cooldown"));
            Assert.That(frequency.InterstitialReason(1270), Is.Empty);
            frequency.PersistenceHealthy = false; Assert.That(frequency.InterstitialReason(2000), Is.EqualTo("Frequency storage unavailable"));
        }
        [TestCase(AdOpportunity.BattleVictory)] [TestCase(AdOpportunity.ExplorationChest)] [TestCase(AdOpportunity.Recovery)]
        [TestCase(AdOpportunity.DrawTicket)] [TestCase(AdOpportunity.DailyReward)] [TestCase(AdOpportunity.WeeklyReward)]
        [TestCase(AdOpportunity.ShopBonus)] [TestCase(AdOpportunity.CaptureBonus)] [TestCase(AdOpportunity.WorldCompletion)]
        [TestCase(AdOpportunity.QuestCompletion)] [TestCase(AdOpportunity.EndlessReward)] [TestCase(AdOpportunity.OriginReward)]
        public void EveryPlacementPaysItsPreviewExactlyOnceAndSurvivesRestart(AdOpportunity kind)
        {
            var world = World();
            if (kind == AdOpportunity.Recovery) Assert.That(world.TrySetMonsterSleeping(_monster, true), Is.True);
            if (kind != AdOpportunity.ShopBonus && kind != AdOpportunity.DrawTicket && kind != AdOpportunity.CaptureBonus && kind != AdOpportunity.Recovery) Earn(world, kind);
            Assert.That(world.TryPrepareAdReward(kind, _config, _monster, out string id), Is.True, kind.ToString());
            var preview = world.GetAdRewardOffer(id); Assert.That(preview, Is.Not.Null);
            int coins = world.Progress.Coins, items = world.Progress.GetItemCount(preview.item), hp = world.Progress.GetMonsterHp(_monster);
            var journal = new AdRewardJournal(_directory); Assert.That(journal.Record(id, "completed-" + kind), Is.True);
            Assert.That(journal.Recover(world), Is.True); Assert.That(journal.HasPending, Is.False);
            Assert.That(world.Progress.Coins, Is.EqualTo(coins + preview.coins));
            if (preview.count > 0) Assert.That(world.Progress.GetItemCount(preview.item), Is.EqualTo(items + preview.count));
            if (preview.hp > 0) Assert.That(world.Progress.GetMonsterHp(_monster), Is.GreaterThan(hp));
            Assert.That(Commit(world, id, "duplicate-completion"), Is.True);
            var restored = new WorldSession(_path); Assert.That(Commit(restored, id, "after-restart"), Is.True);
            Assert.That(restored.Progress.Coins, Is.EqualTo(coins + preview.coins));
            Assert.That(restored.Progress.CapturedMonsterIds, Is.Empty, "Ads must never grant a Guardian, Legendary or other companion directly.");
        }
        [Test] public void UncompletedAdsAndUnearnedMilestonesCannotInventBonuses()
        {
            var world = World(); int before = world.Progress.Coins;
            Assert.That(world.TryPrepareAdReward(AdOpportunity.WorldCompletion, _config, _monster, out _), Is.False);
            Assert.That(world.TryPrepareAdReward(AdOpportunity.ShopBonus, _config, _monster, out string id), Is.True);
            Assert.That(world.Progress.Coins, Is.EqualTo(before)); Assert.That(Commit(world, id, ""), Is.False);
            Assert.That(Commit(world, "ads-offer:invented", "callback"), Is.False);
        }
        [Test] public void CachedRecoveryOfferWaitsForItsQuotedSleepingCompanion()
        {
            var world = World(); Assert.That(world.TrySetMonsterSleeping(_monster, true), Is.True);
            Assert.That(world.TryPrepareAdReward(AdOpportunity.Recovery, _config, _monster, out string quoted), Is.True);
            Assert.That(world.TrySetMonsterSleeping(_monster, false), Is.True);
            Assert.That(world.CanPrepareAdReward(AdOpportunity.Recovery, _config, _monster), Is.False);
            Assert.That(world.TryPrepareAdReward(AdOpportunity.Recovery, _config, _monster, out string unavailable), Is.False);
            Assert.That(unavailable, Is.Null);
            Assert.That(world.TrySetMonsterSleeping(_monster, true), Is.True);
            Assert.That(world.TryPrepareAdReward(AdOpportunity.Recovery, _config, _monster, out string restored), Is.True);
            Assert.That(restored, Is.EqualTo(quoted));
        }
        [Test] public void SharedDrawTicketIsLimitedToOneProtectedWeek()
        {
            var world = World(); Assert.That(world.TryPrepareAdReward(AdOpportunity.DrawTicket, _config, _monster, out string id), Is.True);
            Assert.That(Commit(world, id, "ticket"), Is.True);
            _clock.Advance(86400);
            Assert.That(world.TryPrepareAdReward(AdOpportunity.DrawTicket, _config, _monster, out _), Is.False);
            Assert.That(world.Progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId), Is.EqualTo(1));
        }
        [Test] public void DailyLimitsAndCachedOfferIndexRefreshAfterEverySavedGrant()
        {
            var world = World();
            for (int i = 0; i < 3; i++)
            {
                Earn(world, AdOpportunity.BattleVictory);
                string id = world.AdRewardOfferId(AdOpportunity.BattleVictory, _config);
                Assert.That(id, Is.Not.Null); Assert.That(Commit(world, id, "battle-" + i), Is.True);
                Assert.That(world.AdRewardOfferId(AdOpportunity.BattleVictory, _config), Is.Null);
                _clock.Advance(121);
            }
            Earn(world, AdOpportunity.BattleVictory);
            Assert.That(world.AdRewardOfferId(AdOpportunity.BattleVictory, _config), Is.Null);
            _clock.Advance(86400); Earn(world, AdOpportunity.BattleVictory);
            Assert.That(world.AdRewardOfferId(AdOpportunity.BattleVictory, _config), Is.Not.Null);
        }
        [Test] public void BattleBonusPreservesNormalExperienceAndAddsOnlyItsConfirmedCappedShare()
        {
            Object.DestroyImmediate(_monster);
            _monster = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AdaptiveAdsAuthoring.Root + "/Data/Adventure/Monsters/leafkit.asset"));
            _monster.MaxHp = 1000;
            var world = World(); var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var updated = (WorldProgress)typeof(WorldProgress).GetMethod("Copy", flags).Invoke(world.Progress, null);
            typeof(WorldProgress).GetMethod("AddMonsterExperience", flags).Invoke(updated, new object[] { _monster, 20, true });
            var battle = new BattleState(_monster, _monster, false, 72, 1, 1);
            typeof(WorldSession).GetMethod("AddEarnedAdOffer", flags).Invoke(world, new object[] { updated, AdOpportunity.BattleVictory, 12, battle });
            Assert.That((bool)typeof(WorldSession).GetMethod("CommitCommerce", flags).Invoke(world, new object[] { updated, false }), Is.True);
            string id = world.AdRewardOfferId(AdOpportunity.BattleVictory, _config);
            var preview = world.GetAdRewardOffer(id); Assert.That(preview.Experience, Is.EqualTo(5));
            Assert.That(world.Progress.GetMonsterExperience(_monster.Id), Is.EqualTo(20));
            Assert.That(Commit(world, id, "battle-exp-completed"), Is.True);
            Assert.That(world.Progress.GetMonsterExperience(_monster.Id), Is.EqualTo(25));
            Assert.That(Commit(world, id, "battle-exp-replay"), Is.True);
            Assert.That(new WorldSession(_path).Progress.GetMonsterExperience(_monster.Id), Is.EqualTo(25));
        }
        [TestCase("COMPLETED", 1)] [TestCase("SKIPPED", 0)]
        public void OfficialSdkListenerRequiresTheOriginalUnitAndRequestAndCompletedState(string completion, int rewards)
        {
            _config.RewardedAdUnit = "rewarded-unit";
            var provider = new UnityAdsProvider(); var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(UnityAdsProvider).GetField("_config", flags).SetValue(provider, _config);
            ((string[])typeof(UnityAdsProvider).GetField("_units", flags).GetValue(provider))[0] = _config.RewardedAdUnit;
            var requests = (HashSet<string>)typeof(UnityAdsProvider).GetField("_requests", flags).GetValue(provider);
            requests.Add("first");
            Type listenerType = typeof(UnityAdsProvider).GetNestedType("ShowListener", BindingFlags.NonPublic);
            object listener = Activator.CreateInstance(listenerType, new object[] { provider, AdFormat.Rewarded, "first" });
            _config.RewardedAdUnit = "changed-after-initialization";
            var complete = listenerType.GetMethod("OnUnityAdsShowComplete");
            object state = Enum.Parse(complete.GetParameters()[1].ParameterType, completion);
            int granted = 0, closed = 0;
            provider.Event += e => { if (e.Signal == AdSignal.Rewarded) granted++; if (e.Signal == AdSignal.Closed) closed++; };
            complete.Invoke(listener, new object[] { "wrong-unit", state }); Assert.That(closed, Is.Zero);
            complete.Invoke(listener, new object[] { "rewarded-unit", state }); Assert.That(granted, Is.EqualTo(rewards)); Assert.That(closed, Is.EqualTo(1));
            requests.Add("new-request"); complete.Invoke(listener, new object[] { "rewarded-unit", state });
            Assert.That(closed, Is.EqualTo(1)); Assert.That(requests, Does.Contain("new-request")); provider.Dispose();
        }
        [Test] public void NormalDailyRewardIsSavedBeforeAnyOptionalAd()
        {
            var world = World(); var status = world.GetPeriodicRewardStatus(); int before = world.Progress.Coins;
            Assert.That(world.TryClaimPeriodicReward(PeriodicRewardKind.Daily, "normal-daily"), Is.True);
            Assert.That(world.Progress.Coins, Is.EqualTo(before + status.DailyReward.Coins));
            Assert.That(world.AdRewardOfferId(AdOpportunity.DailyReward, _config), Is.Not.Null);
            Assert.That(new WorldSession(_path).Progress.Coins, Is.EqualTo(world.Progress.Coins));
        }
        [Test] public void BannerCachesWithoutARefreshLoopAndHidesWhenTheMenuCloses()
        {
            double now = 0; var provider = new EditorMockAdProvider(); provider.Initialize(_config, default, false);
            using (var banner = new BannerController(provider, _config, () => now))
            {
                int impressions = 0; banner.AcceptedEvent += e => { if (e.Signal == AdSignal.Displayed) impressions++; };
                banner.Tick(true); banner.Tick(true); Assert.That(banner.Visible, Is.True);
                for (int i = 0; i < 1000; i++) { now++; banner.Tick(true); }
                Assert.That(impressions, Is.EqualTo(1)); banner.Tick(false); Assert.That(banner.Visible, Is.False);
                banner.Tick(true); Assert.That(banner.Visible, Is.False); banner.Tick(true); Assert.That(banner.Visible, Is.True); Assert.That(impressions, Is.EqualTo(2));
            }
            provider.Dispose();
        }
        [TestCase(0, 540, 1, true)] [TestCase(20, 540, 1, false)] [TestCase(0, 300, 1, false)] [TestCase(0, 540, 2, false)]
        public void NativeBannerRequiresASafeReservedPhysicalRegion(float inset, float width, float density, bool expected) =>
            Assert.That(AdBannerSlot.FitsSafeScreen(new Rect(0, inset, width, 960 - inset), new Vector2(width, 960), density), Is.EqualTo(expected));
        [Test] public void LocalAnalyticsSeparateMockAndSdkAndDoNotInventImpressions()
        {
            var analytics = new AdAnalyticsService(_config); analytics.Begin(123);
            analytics.Record("offer", "ShopBonus", true); analytics.Record("opt_in", "ShopBonus", true);
            Assert.That(analytics.Snapshot.Metrics.Any(row => row.Event == "impression"), Is.False);
            analytics.Record("impression", "ShopBonus", true); analytics.Record("impression", "ShopBonus", false);
            Assert.That(analytics.Snapshot.Metrics.Count(row => row.Event == "impression"), Is.EqualTo(2));
            for (int i = 0; i < 1000; i++) analytics.Record("offer", "ShopBonus", true);
            Assert.That(analytics.Snapshot.Recent.Count, Is.EqualTo(32)); Assert.That(analytics.Snapshot.Metrics.Count, Is.EqualTo(4));
        }
        [Test] public void AdditiveCourseKeepsItsParentScenesCriticalPresentationGuards()
        {
            var parent = EditorSceneManager.OpenScene(AdsDevelopmentAuthoring.HomePath, OpenSceneMode.Single);
            var course = EditorSceneManager.OpenScene(AdaptiveAdsAuthoring.Root + "/Scenes/World Map/World Map.unity", OpenSceneMode.Additive);
            try
            {
                var parentRoot = new GameObject("Ads guard test service"); parentRoot.SetActive(false);
                SceneManager.MoveGameObjectToScene(parentRoot, parent);
                var parentDialogue = parent.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<StoryDialogueView>(true)).First();
                var service = parentRoot.AddComponent<AdvertisingService>();
                var courseDialogue = course.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<StoryDialogueView>(true)).First();
                typeof(AdvertisingService).GetMethod("CachePresentation", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(service, new object[] { course });
                var guards = (StoryDialogueView[])typeof(AdvertisingService).GetField("_dialogues", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(service);
                Assert.That(guards, Does.Contain(parentDialogue)); Assert.That(guards, Does.Contain(courseDialogue));
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
        [Test] public void AuthoredButtonsHaveRealBindingsAndStartHiddenInAllThreeScenes()
        {
            int count = 0;
            foreach (string path in new[] { AdsDevelopmentAuthoring.HomePath, AdaptiveAdsAuthoring.Root + "/Scenes/World Map/World Map.unity", AdaptiveAdsAuthoring.Root + "/Scenes/Battle/Battle.unity" })
            {
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    foreach (var button in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<AdRewardButton>(true)))
                    {
                        count++; var fields = new SerializedObject(button);
                        foreach (string field in new[] { "_content", "_button", "_label", "_icon", "_coin", "_recovery" }) Assert.That(fields.FindProperty(field).objectReferenceValue, Is.Not.Null, path + " " + field);
                        Assert.That(((GameObject)fields.FindProperty("_content").objectReferenceValue).activeSelf, Is.False);
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            Assert.That(count, Is.GreaterThanOrEqualTo(8));
        }
    }
}
