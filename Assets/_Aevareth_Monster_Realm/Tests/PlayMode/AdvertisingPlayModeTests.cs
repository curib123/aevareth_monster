#if UNITY_EDITOR
using System;
using System.Collections;
using System.Reflection;
using Aevareth.Core;
using Aevareth.Core.Advertising;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed class AdvertisingPlayModeTests
    {
        private GameObject _root;
        private AdsConfiguration _configuration;
        private AdTestStorageScope _storage;
        [SetUp] public void Setup() { _storage = new AdTestStorageScope(); }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (_root != null) Object.Destroy(_root);
            if (_configuration != null) Object.Destroy(_configuration);
            yield return null;
            _storage?.Dispose(); _storage = null;
        }
        [UnityTest] public IEnumerator AuthoredServiceSurvivesSceneChangesAndCleansUpCallbacks()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True);
            Assert.That(AppRoot.Instance, Is.Null);
            _root = new GameObject("Ads isolated lifecycle test"); _root.SetActive(false);
            _root.AddComponent<AppRoot>();
            var service = _root.AddComponent<AdvertisingService>();
            _configuration = ScriptableObject.CreateInstance<AdsConfiguration>();
            _configuration.EnableNetworkTests = true;
            typeof(AdvertisingService).GetField("_configuration", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(service, _configuration);
            _root.SetActive(true); yield return null;
            service.InitializeForTester(false, default);
            service.Controller.Load(AdFormat.Rewarded);
            Assert.That(service.Controller.Available(AdFormat.Rewarded), Is.True);
            var previousScene = SceneManager.GetActiveScene(); var next = SceneManager.CreateScene("Ads lifecycle next scene");
            SceneManager.SetActiveScene(next);
            var screen = new GameObject("Disposable ad screen"); yield return null;
            Object.Destroy(screen); yield return null;
            Assert.That(AdvertisingService.Instance, Is.SameAs(service)); Assert.That(service.Controller.Initialized, Is.True);
            int callbacks = 0; Assert.That(service.Controller.ShowRewarded(_ => callbacks++, true), Is.True);
            Assert.That(callbacks, Is.EqualTo(1));
            var controller = service.Controller;
            SceneManager.SetActiveScene(previousScene); yield return SceneManager.UnloadSceneAsync(next);
            Object.Destroy(_root); yield return null;
            Assert.That(AdvertisingService.Instance, Is.Null); Assert.That(AppRoot.Instance, Is.Null);
            Assert.That(controller.ShowRewarded(_ => Assert.Fail("Destroyed provider callback"), true), Is.False);
        }
        [UnityTest] public IEnumerator PausedPresentationDoesNotBlockCoreSceneLifecycle()
        {
            _configuration = ScriptableObject.CreateInstance<AdsConfiguration>();
            using (var controller = new AdController(new EditorMockAdProvider(), _configuration, () => Time.realtimeSinceStartupAsDouble, true))
            {
                controller.SetEnvironment(false, false); controller.Initialize(default); controller.Load(AdFormat.Rewarded);
                controller.SetEnvironment(false, true);
                Assert.That(controller.ShowRewarded(_ => Assert.Fail("Paused reward"), true), Is.False);
                yield return null;
                controller.SetEnvironment(false, false);
                int rewards = 0; Assert.That(controller.ShowRewarded(_ => rewards++, true), Is.True);
                Assert.That(rewards, Is.EqualTo(1));
            }
        }
        [TestCase(MockAdOutcome.Completed, 1)] [TestCase(MockAdOutcome.Skipped, 0)]
        [TestCase(MockAdOutcome.Failed, 0)] [TestCase(MockAdOutcome.Unavailable, 0)]
        public void EditorMockNeverRewardsFailedIncompleteOrUnavailableAds(MockAdOutcome outcome, int expected)
        {
            _configuration = ScriptableObject.CreateInstance<AdsConfiguration>();
            var provider = new EditorMockAdProvider { Outcome = outcome };
            using (var controller = new AdController(provider, _configuration, () => 0, true))
            {
                controller.SetEnvironment(false, false); controller.Initialize(default); controller.Load(AdFormat.Rewarded);
                int rewards = 0; controller.ShowRewarded(_ => rewards++, true);
                Assert.That(rewards, Is.EqualTo(expected)); Assert.That(controller.Busy, Is.False);
            }
        }
    }
}
#endif
