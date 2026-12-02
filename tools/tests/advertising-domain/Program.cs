using System;
using System.Collections;
using System.Reflection;
using Aevareth.Core.Advertising;
using Unity.Services.LevelPlay;

internal static class Program
{
    private static int _assertions, _failures;
    private static readonly AdsPrivacy Privacy = new AdsPrivacy(true, true, false, false, false);
    private sealed class Fixture : IDisposable
    {
        public double Now;
        public readonly AdsConfiguration Config = new AdsConfiguration
        {
            EnableNetworkTests = true, DashboardForcesUnityTestAds = true,
            AndroidAppKey = "fixture", RewardedAdUnit = "fixture-r", InterstitialAdUnit = "fixture-i"
        };
        public readonly LevelPlayTestAdProvider Provider;
        public readonly AdController Controller;
        public LevelPlayRewardedAd Rewarded => LevelPlayRewardedAd.Latest;
        public LevelPlayInterstitialAd Interstitial => LevelPlayInterstitialAd.Latest;
        public Fixture(bool initialize = true, bool enabled = true)
        {
            LevelPlay.Reset();
            // Isolate static SDK ownership when comparing these fixtures against the historical source too.
            typeof(LevelPlayTestAdProvider).GetField("_owner", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, null);
            Provider = new LevelPlayTestAdProvider();
            Controller = new AdController(Provider, Config, () => Now, enabled);
            Controller.SetEnvironment(true, false);
            if (initialize) { Controller.Initialize(Privacy); LevelPlay.Complete(); }
        }
        public void LoadReward(string id) { Controller.Load(AdFormat.Rewarded); Rewarded.Loaded(id); }
        public void LoadInterstitial(string id) { Controller.Load(AdFormat.Interstitial); Interstitial.Loaded(id); }
        public void Dispose() => Controller.Dispose();
    }
    private static void Check(bool condition, string message)
    {
        _assertions++;
        if (!condition) throw new InvalidOperationException(message);
    }
    private static int Count(object owner, string field) => ((IDictionary)owner.GetType()
        .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(owner)).Count;
    private static void Run(string name, Action check)
    {
        try { check(); Console.WriteLine("PASS " + name); }
        catch (Exception error) { _failures++; Console.WriteLine("FAIL " + name + ": " + error.Message); }
    }
    public static int Main()
    {
        Run("silent initialization reaches the SDK on bounded retries", () =>
        {
            using var f = new Fixture(false);
            f.Controller.Initialize(Privacy); f.Controller.Initialize(Privacy);
            Check(LevelPlay.InitCalls == 1, "Concurrent initialization must be coalesced.");
            f.Now = 31; f.Controller.Tick(); f.Now = 34; f.Controller.Tick();
            Check(LevelPlay.InitCalls == 2, "Timed-out initialization did not retry the SDK.");
            foreach (double t in new[] { 65d, 70d, 101d, 110d, 141d, 1000d }) { f.Now = t; f.Controller.Tick(); }
            Check(LevelPlay.InitCalls == 4, "Initial request plus three retries must be bounded.");
            LevelPlay.Complete(); LevelPlay.Fail();
            Check(f.Controller.Initialized, "Late failure must not undo established initialization.");
        });
        Run("stale rewarded readiness can reload", () =>
        {
            using var f = new Fixture(); f.LoadReward("A");
            Check(f.Controller.Available(AdFormat.Rewarded), "Loaded rewarded ad unavailable.");
            f.Rewarded.Ready = false;
            Check(!f.Controller.Available(AdFormat.Rewarded), "SDK readiness must be respected.");
            int calls = f.Rewarded.LoadCalls; f.Controller.Load(AdFormat.Rewarded);
            Check(f.Rewarded.LoadCalls == calls + 1, "Cached readiness blocked a required reload.");
            f.Rewarded.Loaded("B"); Check(f.Controller.Available(AdFormat.Rewarded), "Reload did not restore availability.");
        });
        Run("stale interstitial readiness can reload after resume", () =>
        {
            using var f = new Fixture(); f.LoadInterstitial("A");
            f.Interstitial.Ready = false; int calls = f.Interstitial.LoadCalls;
            f.Controller.SetEnvironment(true, true); f.Controller.SetEnvironment(true, false);
            Check(f.Interstitial.LoadCalls == calls + 1, "Resume did not refresh stale interstitial readiness.");
        });
        Run("old rewarded failure cannot cancel the current reward", () =>
        {
            using var f = new Fixture(); int a = 0, b = 0;
            f.LoadReward("A"); Check(f.Controller.ShowRewarded(_ => a++, true), "A failed to start."); f.Rewarded.Closed("A");
            f.LoadReward("B"); Check(f.Controller.ShowRewarded(_ => b++, true), "B failed to start.");
            f.Rewarded.Failed("A"); Check(f.Controller.Busy, "Old A failure cancelled B.");
            f.Rewarded.Reward("B"); f.Rewarded.Reward("B");
            Check(b == 1, "B's verified reward was lost or duplicated.");
            f.Rewarded.Reward("A"); Check(a == 0, "Failed A should not grant a late reward.");
            f.Rewarded.Closed("B"); Check(!f.Controller.Busy, "B close did not release the presentation.");
            Check(Count(f.Provider, "_rewardRequests") == 0, "Settled auction mappings were retained.");
        });
        Run("late rewards stay with their offer across a subsequent show", () =>
        {
            using var f = new Fixture(); int a = 0, b = 0;
            f.LoadReward("A"); f.Controller.ShowRewarded(_ => a++, true); f.Rewarded.Closed("A");
            f.LoadReward("B"); f.Controller.ShowRewarded(_ => b++, true);
            f.Rewarded.Reward("A"); Check(a == 1 && b == 0 && f.Controller.Busy, "Late A reward affected B.");
            f.Rewarded.Reward("B"); Check(b == 1 && f.Controller.Busy, "Reward-before-close must keep B busy.");
            f.Rewarded.Closed("B"); f.Rewarded.Reward("A");
            Check(!f.Controller.Busy && a == 1 && b == 1, "Close or duplicate reward changed the result.");
            Check(Count(f.Controller, "_completions") == 0 && Count(f.Provider, "_rewardRequests") == 0, "Completed rewards leaked callback state.");
        });
        Run("unknown and malformed auction callbacks cannot fail the current show", () =>
        {
            using var f = new Fixture(); int rewards = 0;
            f.LoadReward("B"); f.Controller.ShowRewarded(_ => rewards++, true);
            f.Rewarded.Failed("unknown"); f.Rewarded.Failed(null); f.Rewarded.Closed(null); f.Rewarded.Reward(null);
            f.Rewarded.Displayed("unknown", "other-network");
            Check(f.Controller.Busy && rewards == 0, "Uncorrelated callback affected B.");
            f.Rewarded.Closed("B"); f.Rewarded.Reward("B");
            Check(!f.Controller.Busy && rewards == 1, "B reward-after-close was not preserved.");
        });
        Run("interstitial old terminal events cannot affect the next show or cap", () =>
        {
            using var f = new Fixture(); f.LoadInterstitial("A");
            Check(f.Controller.ShowManualInterstitial(true), "A interstitial failed to start.");
            f.Interstitial.Displayed("A"); f.Interstitial.Closed("A"); f.Now = 181;
            f.LoadInterstitial("B"); Check(f.Controller.ShowManualInterstitial(true), "B interstitial failed to start.");
            f.Interstitial.Displayed("A"); f.Interstitial.Failed("A"); f.Interstitial.Closed("A"); f.Interstitial.Closed(null);
            Check(f.Controller.Busy, "Old interstitial event cancelled B.");
            int count = (int)typeof(AdController).GetField("_interstitialCount", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(f.Controller);
            Check(count == 1, "Old displayed callback consumed another frequency-cap slot.");
            f.Interstitial.Displayed("B"); f.Interstitial.Closed("B"); f.Now = 600; f.LoadInterstitial("C");
            Check(!f.Controller.ShowManualInterstitial(true), "Two actual impressions must enforce the existing session cap.");
        });
        Run("closed unrewarded callbacks have bounded retention and expire", () =>
        {
            using var f = new Fixture(); int rewards = 0;
            for (int i = 0; i < 32; i++) { string id = "skipped-" + i; f.LoadReward(id); Check(f.Controller.ShowRewarded(_ => rewards++, true), "Early pending-reward capacity rejection."); f.Rewarded.Closed(id); }
            f.LoadReward("next"); Check(!f.Controller.ShowRewarded(_ => rewards++, true), "Unbounded pending reward callbacks accepted.");
            Check(Count(f.Controller, "_completions") == 32 && Count(f.Provider, "_rewardRequests") == 32, "Retention limit is inconsistent.");
            f.Now = 301; f.Controller.Tick();
            Check(Count(f.Controller, "_completions") == 0 && Count(f.Provider, "_rewardRequests") == 0, "Expired callbacks or auction mappings leaked.");
            f.Rewarded.Reward("skipped-0"); Check(rewards == 0, "Expired unknown reward was accepted.");
            Check(f.Controller.ShowRewarded(_ => rewards++, true), "Expired retention should unblock optional ads.");
            f.Rewarded.Reward("next"); f.Rewarded.Closed("next"); Check(rewards == 1, "Fresh reward was lost after expiry.");
        });
        Run("repeated completed rewards do not accumulate maps", () =>
        {
            using var f = new Fixture(); int rewards = 0;
            for (int i = 0; i < 200; i++)
            {
                string id = "complete-" + i; f.LoadReward(id); Check(f.Controller.ShowRewarded(_ => rewards++, true), "Completed rewards exhausted retention.");
                if (i % 2 == 0) { f.Rewarded.Reward(id); f.Rewarded.Closed(id); } else { f.Rewarded.Closed(id); f.Rewarded.Reward(id); }
                Check(Count(f.Controller, "_completions") == 0 && Count(f.Provider, "_rewardRequests") == 0, "Settled request state leaked.");
            }
            Check(rewards == 200, "Expected exactly one reward per completed impression.");
        });
        Run("presentation timeout cleans the original request without a reward", () =>
        {
            using var f = new Fixture(); int rewards = 0;
            f.LoadReward("A"); f.Controller.ShowRewarded(_ => rewards++, true); f.Now = 301; f.Controller.Tick();
            Check(!f.Controller.Busy && Count(f.Provider, "_rewardRequests") == 0, "Timeout left a request active.");
            f.Rewarded.Reward("A"); Check(rewards == 0, "Timed-out presentation granted a reward.");
            f.LoadInterstitial("I"); f.Controller.ShowManualInterstitial(true); f.Now = 602; f.Controller.Tick();
            Check(!f.Controller.Busy, "Interstitial timeout did not release the controller.");
        });
        Run("disabled ads, disabled network tests, and explicit privacy denial stay blocked", () =>
        {
            using (var f = new Fixture(false, false)) { f.Controller.Initialize(Privacy); Check(LevelPlay.InitCalls == 0, "Disabled ads initialized SDK."); }
            using (var f = new Fixture(false)) { f.Controller.Initialize(new AdsPrivacy(true, false, false, true, false)); Check(LevelPlay.InitCalls == 0, "Explicit privacy denial initialized SDK."); f.Config.EnableNetworkTests = false; f.Controller.Initialize(Privacy); Check(LevelPlay.InitCalls == 0, "Disabled network tests initialized SDK."); }
        });
        Console.WriteLine($"Advertising domain: {_assertions} assertions; {_failures} failed scenarios.");
        return _failures == 0 ? 0 : 1;
    }
}
