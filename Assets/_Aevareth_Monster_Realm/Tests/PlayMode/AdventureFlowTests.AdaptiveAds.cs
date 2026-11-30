#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.Core.Advertising;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(300000)]
        public IEnumerator AdaptiveShopBonusIsOptionalAndOnlyCompletedViewsChangeTheWallet()
        {
            SeedHomeTutorial(HomeTutorialStatus.Completed);
            File.WriteAllText(WorldPath, "{\"version\":15,\"coins\":100}");
            Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/Core/AppRoot.prefab"));
            yield return LoadScene(HomePath);
            yield return WaitFor(() => !GildedLoadingScreen.IsVisible && !HomeTutorialController.IsRunning, "Home is ready for optional ads.");
            var home = Object.FindAnyObjectByType<HomeScreen>(); var host = home.GetComponent<CommerceHost>(); var ads = AdvertisingService.Instance;
            var source = AppRoot.Instance.World.RewardTimeSource;
            var clock = new RewardClockFake { Utc = source.UtcNow, Uptime = source.MonotonicMilliseconds }; AppRoot.Instance.World.RewardTimeSource = clock;
            ads.InitializeForTester(false, default); ads.SetMockOutcome(MockAdOutcome.Skipped); ads.Controller.Load(AdFormat.Rewarded);
            host.OpenShop(); yield return null;
            var offer = host.InventoryView.GetComponentsInChildren<AdRewardButton>(true).Single(); offer.Refresh();
            var button = offer.GetComponentsInChildren<Button>(true).Single();
            Assert.That(button.gameObject.activeInHierarchy, Is.True); int before = AppRoot.Instance.World.Progress.Coins;
            yield return CaptureHome("Logs/AdsAdaptive-20261130/runtime", "shop-offer");
            yield return Click(button);
            Assert.That(AppRoot.Instance.World.Progress.Coins, Is.EqualTo(before));
            Assert.That(host.PageName, Is.EqualTo("Shop"));
            clock.Pass(TimeSpan.FromSeconds(121)); ads.SetMockOutcome(MockAdOutcome.Completed); ads.Controller.Load(AdFormat.Rewarded);
            offer.Refresh(); Assert.That(button.gameObject.activeInHierarchy, Is.True);
            yield return Click(button);
            Assert.That(AppRoot.Instance.World.Progress.Coins, Is.EqualTo(before + 10));
            Assert.That(new WorldSession(WorldPath).Progress.Coins, Is.EqualTo(before + 10));
            Assert.That(ads.Frequency.State.SuppressUntil - ads.Now, Is.GreaterThanOrEqualTo(299));
            button.onClick.Invoke(); Assert.That(AppRoot.Instance.World.Progress.Coins, Is.EqualTo(before + 10));
            clock.Pass(TimeSpan.FromSeconds(61)); ads.Controller.Load(AdFormat.Rewarded);
            Assert.That(ads.Controller.ShowRewarded(_ => { }, true), Is.True);
            Assert.That(ads.Analytics.Snapshot.Metrics.Single(row => row.Event == "impression" && row.Placement == "diagnostic").Count, Is.EqualTo(1));
            Assert.That(ads.Analytics.Snapshot.Metrics.Single(row => row.Event == "impression" && row.Placement == "ShopBonus").Count, Is.EqualTo(2));
            host.Close(); yield return null; Assert.That(ads.Controller.Busy, Is.False);
        }
        [UnityTest, Timeout(300000)]
        public IEnumerator AdTicketIsSharedByBothDrawModesAndNormalDrawRemainsAvailable()
        {
            SeedHomeTutorial(HomeTutorialStatus.Completed);
            File.WriteAllText(WorldPath, "{\"version\":15,\"coins\":100}");
            Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/Core/AppRoot.prefab"));
            yield return LoadScene(HomePath);
            yield return WaitFor(() => !GildedLoadingScreen.IsVisible && !HomeTutorialController.IsRunning, "Home is ready for the Draw Hub.");
            var home = Object.FindAnyObjectByType<HomeScreen>(); var host = home.GetComponent<CommerceHost>(); var ads = AdvertisingService.Instance;
            var source = AppRoot.Instance.World.RewardTimeSource;
            var clock = new RewardClockFake { Utc = source.UtcNow, Uptime = source.MonotonicMilliseconds }; AppRoot.Instance.World.RewardTimeSource = clock;
            ads.InitializeForTester(false, default); ads.Controller.Load(AdFormat.Rewarded); host.OpenDrawHub(); yield return null;
            var offer = host.GetComponentsInChildren<AdRewardButton>(true).Single(view => view.name == "Draw Optional Ad Ticket");
            offer.Refresh(); var button = offer.GetComponentsInChildren<Button>(true).Single();
            int before = AppRoot.Instance.World.Progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId);
            yield return CaptureHome("Logs/AdsAdaptive-20261130/runtime", "draw-ticket-offer");
            yield return Click(button);
            Assert.That(AppRoot.Instance.World.Progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId), Is.EqualTo(before + 1));
            Assert.That(AppRoot.Instance.World.Progress.CapturedMonsterIds, Is.Empty);
            clock.Pass(TimeSpan.FromSeconds(601)); ads.Controller.Load(AdFormat.Rewarded); offer.Refresh();
            Assert.That(button.gameObject.activeInHierarchy, Is.False, "Switching draw modes cannot earn another weekly ticket.");
            yield return Click(FindButton("Use Draw Tickets"));
            Assert.That(FindButton("Confirm Draw").interactable, Is.True);
            yield return Click(FindButton("Confirm Draw"));
            Assert.That(host.PageName, Is.EqualTo("Draws"));
        }
    }
}
#endif
