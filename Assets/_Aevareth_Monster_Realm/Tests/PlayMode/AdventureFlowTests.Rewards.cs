using System;
using System.Collections;
using System.IO;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>The daily and weekly rewards screen on Home, driven by real pointer input.</summary>
    public sealed partial class AdventureFlowTests
    {
        private sealed class RewardClockFake : IRewardTimeSource
        {
            public DateTime Utc = new DateTime(2026, 11, 9, 12, 0, 0, DateTimeKind.Utc);
            public long Uptime = 3_600_000;
            public DateTime UtcNow => Utc;
            public long MonotonicMilliseconds => Uptime;
            public string BootId => "7";
            public void Pass(TimeSpan time) { Utc += time; Uptime += (long)time.TotalMilliseconds; }
        }

        private static IEnumerator CaptureHome(string directory, string name)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) yield break;
            // Let a card that just opened finish its short entrance before the evidence frame.
            yield return new WaitForSecondsRealtime(.3f);
            Directory.CreateDirectory(directory);
            var camera = Camera.main; var size = new Vector2Int(1080, 1920);
            var target = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camera.targetTexture = target;
            yield return null; yield return null; yield return null;
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            var previous = RenderTexture.active; RenderTexture.active = target;
            var image = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0); image.Apply();
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null; target.Release();
            UnityEngine.Object.Destroy(image);
            yield return null; yield return null; yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator DailyRewardsAreClaimedFromHomeAndTheBadgeFollowsTheProtectedClock()
        {
            yield return LoadScene(HomePath);
            var clock = new RewardClockFake();
            var world = AppRoot.Instance.World;
            world.RewardTimeSource = clock;
            var view = SceneComponent<PeriodicRewardsView>();
            var home = SceneComponent<HomeScreen>();
            string pictures = Environment.GetEnvironmentVariable("AEVARETH_REWARDS_CAPTURE_DIR");

            var launcher = FindButton("Home Rewards Button");
            var badge = FindObject("Rewards Badge");
            yield return WaitFor(() => badge.activeInHierarchy, "A gift is waiting: the tile shows its badge.");
            Assert.That(view.IsOpen, Is.False);
            int coins = world.Progress.Coins;

            if (!string.IsNullOrEmpty(pictures)) yield return CaptureHome(pictures, "rewards-tile");
            yield return Click(launcher);
            Assert.That(view.IsOpen, Is.True, "The Rewards tile opens the screen.");
            Assert.That(home.IsCollectionOpen, Is.True, "Home treats it like every other modal.");
            Assert.That(FindText("Run Label").text, Does.StartWith("Day 1 of 7"));
            Assert.That(FindButton("Claim Daily Reward").interactable, Is.True);
            Assert.That(FindButton("Claim Weekly Reward", false).interactable, Is.False, "The chest needs five days.");
            if (!string.IsNullOrEmpty(pictures)) yield return CaptureHome(pictures, "rewards-open");

            yield return Click(FindButton("Claim Daily Reward"));
            if (!string.IsNullOrEmpty(pictures))
            {
                // Animation evidence: the stamp and burst mid-celebration (the capture itself waits 0.3 s).
                yield return CaptureHome(pictures, "rewards-claim-burst");
                yield return new WaitForSecondsRealtime(1f);
            }
            Assert.That(world.Progress.Coins, Is.EqualTo(coins + 20), "Day 1 pays 20 coins through the saved transaction.");
            Assert.That(FindText("Claim Result").text, Does.Contain("20 coins"));
            Assert.That(FindButton("Claim Daily Reward", false).interactable, Is.False);
            Assert.That(FindText("Daily Status").text, Does.StartWith("Next gift in"));
            if (!string.IsNullOrEmpty(pictures)) yield return CaptureHome(pictures, "rewards-claimed");

            // Moving the phone clock around changes nothing.
            clock.Utc -= TimeSpan.FromDays(3); clock.Uptime += 120_000;
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.That(FindButton("Claim Daily Reward", false).interactable, Is.False, "Setting the date back does not reopen today's reward.");
            clock.Utc += TimeSpan.FromDays(10);
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.That(FindButton("Claim Daily Reward", false).interactable, Is.False, "Setting the date forward while the phone stays on does not skip ahead.");
            Assert.That(FindText("Rewards Footer").text, Does.Contain("clock changed"), "The player is told why.");

            yield return ClickToDismiss(FindButton("Close Rewards"));
            Assert.That(view.IsOpen, Is.False);
            Assert.That(badge.activeInHierarchy, Is.False, "Nothing left to claim: the badge is gone.");

            // A real day later the gift returns with Day 2.
            clock.Pass(TimeSpan.FromHours(24));
            yield return WaitFor(() => badge.activeInHierarchy, "The next day the badge returns.");
            yield return Click(launcher);
            Assert.That(FindText("Run Label").text, Does.StartWith("Day 2 of 7"));
            yield return Click(FindButton("Claim Daily Reward"));
            Assert.That(world.Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(1), "Day 2 is a Vital Draught.");
            Assert.That(new WorldSession(JourneySavePaths.WorldPath).Progress.GetItemCount(ItemIds.VitalDraught), Is.EqualTo(1), "It is saved.");

            AevarethUiPreferences.ReducedMotion = true;
            view.Close();
            Assert.That(view.IsOpen, Is.False, "Reduced motion dismisses the Rewards card immediately.");
            view.Open();
            Assert.That(FindButton("Close Rewards").IsInteractable(), Is.True, "Reopening restores the card's controls.");
        }
    }
}
