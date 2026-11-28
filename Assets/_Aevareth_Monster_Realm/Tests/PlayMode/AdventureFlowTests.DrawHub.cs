using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(300000)]
        public IEnumerator SavedDrawHubQuotesFiveModesAndCommitsBeforeShowingTheReward()
        {
            File.WriteAllText(WorldPath, "{\"version\":15,\"crystals\":35,\"inventory\":[{\"itemId\":\"draw-ticket\",\"count\":1}]}");
            yield return LoadScene(HomePath);
            var host = SceneComponent<CommerceHost>();
            bool homeModal = host.GetComponentInChildren<WayfarerDrawView>(true).UsesHomeModal;
            var world = AppRoot.Instance.World;
            var clock = new RewardClockFake();
            world.RewardTimeSource = clock;
            string pictures = Environment.GetEnvironmentVariable("AEVARETH_DRAW_CAPTURE_DIR");

            if (homeModal) yield return Click(FindButton("Home Draw Button"));
            else
            {
                yield return Click(ActiveCommerceButton("Celestial Shop Button"));
                yield return Click(FindButton("Open Draw Hub"));
            }
            Assert.That(host.PageName, Is.EqualTo("Draws"));
            if (homeModal && !string.IsNullOrEmpty(pictures))
            {
                yield return Click(FindButton("Draw Details"));
                yield return CaptureHome(pictures, "draw-hub-details");
                yield return ClickToDismiss(FindButton("Draw Details Back"));
            }
            yield return CheckDrawOdds(homeModal, "50%");
            string ticketText = FindButton("Use Draw Tickets").GetComponentInChildren<UnityEngine.UI.Text>().text;
            if (homeModal) Assert.That(ticketText, Is.EqualTo("1"));
            else Assert.That(ticketText, Does.Contain("1 Ticket").And.Contain("1 owned"));
            yield return Click(FindButton("Use Draw Crystals"));
            CheckDrawCost(homeModal, 8);
            if (!string.IsNullOrEmpty(pictures)) yield return CaptureHome(pictures, "draw-hub-item-odds");

            string before = File.ReadAllText(WorldPath);
            yield return Click(FindButton("Draw Mode Monster Draws"));
            yield return CheckDrawOdds(homeModal, "80%", "20%");
            CheckDrawCost(homeModal, 12);
            yield return Click(FindButton("Draw Mode Mixed Draws"));
            yield return CheckDrawOdds(homeModal, "42%", "4%");
            CheckDrawCost(homeModal, 10);
            yield return Click(FindButton("Draw Mode Weekly Special Draw"));
            Assert.That(FindButton("Confirm Draw", false).interactable, Is.False);
            Assert.That(FindText("Draw Status").text, Does.Contain("0 of 5 daily gift claims"));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(before), "Browsing odds and changing payment are read-only.");

            yield return Click(FindButton("Draw Mode Item Draws"));
            int crystals = world.Progress.Crystals;
            var firstDraw = FindButton("Confirm Draw");
            yield return Click(firstDraw);
            Assert.That(FindObject("Draw Result Overlay").activeInHierarchy, Is.True);
            Assert.That(host.NavigationRoot.name, Is.EqualTo(homeModal ? "Home Draw Modal" : "Draw Result Overlay"));
            Assert.That(new WorldSession(WorldPath).Progress.Crystals, Is.EqualTo(crystals - 8));
            string receipt = File.ReadAllText(WorldPath);
            firstDraw.onClick.Invoke();
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(receipt), "A second confirm while the result is open cannot spend again.");
            if (!string.IsNullOrEmpty(pictures)) yield return CaptureReveal(pictures, "draw-item");
            if (FindObject("Skip Draw Reveal").activeInHierarchy)
                yield return Click(FindButton("Skip Draw Reveal"));
            Assert.That(FindText("Draw Reward Text").gameObject.activeInHierarchy, Is.True);
            Assert.That(FindText("Draw Reward Text").text, Is.Not.Empty);
            yield return new UnityEngine.WaitForSecondsRealtime(.15f);
            Assert.That(FindObject("Draw Result Overlay").activeInHierarchy, Is.True, "Only a manual action dismisses the result.");
            if (!string.IsNullOrEmpty(pictures)) yield return CaptureHome(pictures, "draw-hub-paid-result");
            yield return ClickToDismiss(FindButton("Close Draw Result"));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(receipt), "Revealing or closing a result never runs the draw again.");

            yield return Click(FindButton("Draw Mode Mixed Draws"));
            yield return Click(FindButton("Confirm Draw"));
            Assert.That(new WorldSession(WorldPath).Progress.Crystals, Is.EqualTo(crystals - 18));
            if (FindObject("Skip Draw Reveal").activeInHierarchy)
                yield return Click(FindButton("Skip Draw Reveal"));
            yield return ClickToDismiss(FindButton("Close Draw Result"));

            yield return Click(FindButton("Draw Mode Monster Draws"));
            yield return Click(FindButton("Use Draw Tickets"));
            int tickets = world.Progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId);
            yield return Click(FindButton("Confirm Draw"));
            Assert.That(new WorldSession(WorldPath).Progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId),
                Is.EqualTo(tickets - 1));
            Assert.That(world.Progress.Crystals, Is.EqualTo(crystals - 18));
            if (!string.IsNullOrEmpty(pictures)) yield return CaptureReveal(pictures, "draw-monster-mode");
            if (FindObject("Skip Draw Reveal").activeInHierarchy)
                yield return Click(FindButton("Skip Draw Reveal"));
            yield return ClickToDismiss(FindButton("Close Draw Result"));

            yield return Click(FindButton("Draw Mode Free Daily Spin"));
            Assert.That(FindObject("Draw Payment Choices").activeInHierarchy, Is.False);
            yield return CheckDrawOdds(homeModal, "55%");
            yield return Click(FindButton("Confirm Draw"));
            if (FindObject("Skip Draw Reveal").activeInHierarchy)
                yield return Click(FindButton("Skip Draw Reveal"));
            yield return ClickToDismiss(FindButton("Close Draw Result"));
            Assert.That(world.Progress.Crystals, Is.EqualTo(crystals - 18));
            Assert.That(FindButton("Confirm Draw", false).interactable, Is.False);
            Assert.That(FindText("Draw Status").text, Does.Contain("already claimed"));

            // Home anchors the protected clock to the real date before the fake source is installed, so start the
            // five daily claims just after a weekly reset; otherwise the result depends on the day the test runs.
            clock.Pass(world.GetDrawQuote(DrawMode.WeeklySpecial, DrawPayment.Free, null, null, null).AvailableIn +
                TimeSpan.FromMinutes(5));
            var freeDraw = FindButton("Confirm Draw", false);
            yield return WaitFor(() => freeDraw.interactable, "The next day's free spin becomes available in place.");
            Assert.That(host.NavigationRoot.GetComponentsInChildren<UnityEngine.UI.Button>()
                .Any(button => button != freeDraw && button.navigation.selectOnDown == freeDraw), Is.True,
                "Controller navigation can reach the free spin as soon as it unlocks.");
            for (int day = 0; day < WayfarerDrawCatalog.WeeklyRequiredClaims; day++)
            {
                if (day > 0) clock.Pass(TimeSpan.FromDays(1));
                Assert.That(world.TryClaimPeriodicReward(PeriodicRewardKind.Daily, "draw-hub-day-" + day),
                    Is.True, world.LastError);
            }
            yield return Click(FindButton("Draw Mode Weekly Special Draw"));
            Assert.That(FindText("Draw Status").text, Does.Contain("5 of 5 daily gift claims"));
            yield return Click(FindButton("Confirm Draw"));
            if (FindObject("Skip Draw Reveal").activeInHierarchy)
                yield return Click(FindButton("Skip Draw Reveal"));
            yield return ClickToDismiss(FindButton("Close Draw Result"));
            Assert.That(FindButton("Confirm Draw", false).interactable, Is.False);
            Assert.That(FindText("Draw Status").text, Does.Contain("already claimed"));
            yield return ClickToDismiss(FindButton(homeModal ? "Close Draw Modal" : "Draw Hub Back to Shop"));
            Assert.That(host.PageName, Is.EqualTo(homeModal ? string.Empty : "Shop"));
            if (homeModal)
            {
                Assert.That(UnityEngine.EventSystems.EventSystem.current.currentSelectedGameObject.name, Is.EqualTo("Home Draw Button"));
                yield return Click(ActiveCommerceButton("Celestial Shop Button"));
                Assert.That(host.GetComponentsInChildren<UnityEngine.UI.Button>(true).Any(button => button.name == "Open Draw Hub"), Is.False);
            }
        }

        /// <summary>Animation evidence: the gathering seal, then the reward while its motes spread.</summary>
        private static IEnumerator CaptureReveal(string pictures, string name)
        {
            if (!FindObject("Skip Draw Reveal").activeInHierarchy) yield break;
            yield return new UnityEngine.WaitForSecondsRealtime(.4f);
            yield return CaptureHome(pictures, name + "-anticipation");
            float waited = 0f;
            while (!FindObject("Close Draw Result").activeInHierarchy && waited < 5f) { waited += UnityEngine.Time.unscaledDeltaTime; yield return null; }
            yield return CaptureHome(pictures, name + "-reveal");
        }

        private IEnumerator CheckDrawOdds(bool homeModal, params string[] percentages)
        {
            if (homeModal) yield return Click(FindButton("Draw Details"));
            foreach (string percentage in percentages) Assert.That(FindText("Draw Odds").text, Does.Contain(percentage));
            Assert.That(FindText("Draw Minimum Reward").text, Is.Not.Empty);
            if (homeModal) yield return ClickToDismiss(FindButton("Draw Details Back"));
        }

        private void CheckDrawCost(bool homeModal, int crystals)
        {
            if (homeModal) Assert.That(FindText("Draw Cost").text, Is.EqualTo(crystals.ToString()));
            else Assert.That(FindButton("Confirm Draw").GetComponentInChildren<UnityEngine.UI.Text>().text, Does.Contain(crystals + " Crystals"));
        }
    }
}
