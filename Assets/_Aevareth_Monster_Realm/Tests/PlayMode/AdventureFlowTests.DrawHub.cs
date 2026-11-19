using System;
using System.Collections;
using System.IO;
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
            var world = AppRoot.Instance.World;
            var clock = new RewardClockFake();
            world.RewardTimeSource = clock;
            string pictures = Environment.GetEnvironmentVariable("AEVARETH_DRAW_CAPTURE_DIR");

            yield return Click(ActiveCommerceButton("Celestial Shop Button"));
            yield return Click(FindButton("Open Draw Hub"));
            Assert.That(host.PageName, Is.EqualTo("Draws"));
            Assert.That(FindText("Draw Odds").text, Does.Contain("50%"));
            Assert.That(FindText("Draw Minimum Reward").text, Is.Not.Empty);
            Assert.That(FindButton("Use Draw Tickets").GetComponentInChildren<UnityEngine.UI.Text>().text,
                Does.Contain("1 Ticket").And.Contain("1 owned"));
            yield return Click(FindButton("Use Draw Crystals"));
            Assert.That(FindButton("Confirm Draw").GetComponentInChildren<UnityEngine.UI.Text>().text, Does.Contain("8 Crystals"));
            if (!string.IsNullOrEmpty(pictures)) yield return CaptureHome(pictures, "draw-hub-item-odds");

            string before = File.ReadAllText(WorldPath);
            yield return Click(FindButton("Draw Mode Monster Draws"));
            Assert.That(FindText("Draw Odds").text, Does.Contain("80%").And.Contain("20%"));
            Assert.That(FindButton("Confirm Draw").GetComponentInChildren<UnityEngine.UI.Text>().text, Does.Contain("12 Crystals"));
            yield return Click(FindButton("Draw Mode Mixed Draws"));
            Assert.That(FindText("Draw Odds").text, Does.Contain("42%").And.Contain("4%"));
            Assert.That(FindButton("Confirm Draw").GetComponentInChildren<UnityEngine.UI.Text>().text, Does.Contain("10 Crystals"));
            yield return Click(FindButton("Draw Mode Weekly Special Draw"));
            Assert.That(FindButton("Confirm Draw", false).interactable, Is.False);
            Assert.That(FindText("Draw Status").text, Does.Contain("0 of 5 daily claims"));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(before), "Browsing odds and changing payment are read-only.");

            yield return Click(FindButton("Draw Mode Item Draws"));
            int crystals = world.Progress.Crystals;
            yield return Click(FindButton("Confirm Draw"));
            Assert.That(FindObject("Draw Result Overlay").activeInHierarchy, Is.True);
            Assert.That(host.NavigationRoot.name, Is.EqualTo("Draw Result Overlay"));
            Assert.That(new WorldSession(WorldPath).Progress.Crystals, Is.EqualTo(crystals - 8));
            string receipt = File.ReadAllText(WorldPath);
            if (FindObject("Skip Draw Reveal").activeInHierarchy)
                yield return Click(FindButton("Skip Draw Reveal"));
            Assert.That(FindText("Draw Reward Text").gameObject.activeInHierarchy, Is.True);
            Assert.That(FindText("Draw Reward Text").text, Is.Not.Empty);
            if (!string.IsNullOrEmpty(pictures)) yield return CaptureHome(pictures, "draw-hub-paid-result");
            yield return Click(FindButton("Close Draw Result"));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(receipt), "Revealing or closing a result never runs the draw again.");

            yield return Click(FindButton("Draw Mode Monster Draws"));
            yield return Click(FindButton("Use Draw Tickets"));
            int tickets = world.Progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId);
            yield return Click(FindButton("Confirm Draw"));
            Assert.That(new WorldSession(WorldPath).Progress.GetItemCount(WayfarerDrawCatalog.DrawTicketId),
                Is.EqualTo(tickets - 1));
            Assert.That(world.Progress.Crystals, Is.EqualTo(crystals - 8));
            if (FindObject("Skip Draw Reveal").activeInHierarchy)
                yield return Click(FindButton("Skip Draw Reveal"));
            yield return Click(FindButton("Close Draw Result"));

            yield return Click(FindButton("Draw Mode Free Daily Spin"));
            Assert.That(FindObject("Draw Payment Choices").activeInHierarchy, Is.False);
            Assert.That(FindText("Draw Odds").text, Does.Contain("55%"));
            yield return Click(FindButton("Confirm Draw"));
            if (FindObject("Skip Draw Reveal").activeInHierarchy)
                yield return Click(FindButton("Skip Draw Reveal"));
            yield return Click(FindButton("Close Draw Result"));
            Assert.That(world.Progress.Crystals, Is.EqualTo(crystals - 8));
            Assert.That(FindButton("Confirm Draw", false).interactable, Is.False);
            Assert.That(FindText("Draw Status").text, Does.Contain("already claimed"));

            // Home anchors the protected clock to the real date before the fake source is installed, so start the
            // five daily claims just after a weekly reset; otherwise the result depends on the day the test runs.
            clock.Pass(world.GetDrawQuote(DrawMode.WeeklySpecial, DrawPayment.Free, null, null, null).AvailableIn +
                TimeSpan.FromMinutes(5));
            for (int day = 0; day < WayfarerDrawCatalog.WeeklyRequiredClaims; day++)
            {
                if (day > 0) clock.Pass(TimeSpan.FromDays(1));
                Assert.That(world.TryClaimPeriodicReward(PeriodicRewardKind.Daily, "draw-hub-day-" + day),
                    Is.True, world.LastError);
            }
            yield return Click(FindButton("Draw Mode Weekly Special Draw"));
            Assert.That(FindText("Draw Status").text, Does.Contain("5 of 5 daily claims"));
            yield return Click(FindButton("Confirm Draw"));
            if (FindObject("Skip Draw Reveal").activeInHierarchy)
                yield return Click(FindButton("Skip Draw Reveal"));
            yield return Click(FindButton("Close Draw Result"));
            Assert.That(FindButton("Confirm Draw", false).interactable, Is.False);
            Assert.That(FindText("Draw Status").text, Does.Contain("already claimed"));
            yield return Click(FindButton("Draw Hub Back to Shop"));
            Assert.That(host.PageName, Is.EqualTo("Shop"));
        }
    }
}
