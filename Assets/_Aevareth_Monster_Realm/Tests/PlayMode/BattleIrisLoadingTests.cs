using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed class BattleIrisLoadingTests
    {
        private const string Course = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity";
        private const string AlternateCourse = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Tideglass Coast.unity";
        private static readonly BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly BindingFlags StaticMethods = BindingFlags.Static | BindingFlags.NonPublic;
        private string _path;
        private AsyncOperation _operation;
        private bool _setupPending, _hadMotionPreference;
        private int _motionPreference;
        private float _previousTimeScale;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            ValidationSession.RequireSafeStorage();
            _previousTimeScale = Time.timeScale;
            _hadMotionPreference = PlayerPrefs.HasKey(AevarethUiPreferences.ReducedMotionKey);
            _motionPreference = PlayerPrefs.GetInt(AevarethUiPreferences.ReducedMotionKey);
            AevarethUiPreferences.ReducedMotion = false;
            _path = SceneManager.GetSceneByPath(Course).isLoaded ? AlternateCourse : Course;
            Assert.That(SceneManager.GetSceneByPath(_path).isLoaded, Is.False, "The chosen additive test course must start unloaded.");
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_setupPending) EndSetup();
            if (_operation != null && !_operation.isDone)
            {
                _operation.allowSceneActivation = true;
                float deadline = Time.realtimeSinceStartup + 30f;
                while (!_operation.isDone && Time.realtimeSinceStartup < deadline) yield return null;
            }
            foreach (var overlay in Resources.FindObjectsOfTypeAll<GildedLoadingScreen>())
                if (overlay != null && overlay.gameObject.scene.IsValid()) Object.Destroy(overlay.gameObject);
            yield return null;
            Scene loaded = SceneManager.GetSceneByPath(_path);
            if (loaded.IsValid() && loaded.isLoaded && loaded != SceneManager.GetActiveScene())
                yield return SceneManager.UnloadSceneAsync(loaded);
            Time.timeScale = _previousTimeScale;
            if (_hadMotionPreference) PlayerPrefs.SetInt(AevarethUiPreferences.ReducedMotionKey, _motionPreference);
            else PlayerPrefs.DeleteKey(AevarethUiPreferences.ReducedMotionKey);
            PlayerPrefs.Save();
        }

        [UnityTest]
        public IEnumerator IrisClosesBeforeActivationWaitsForSetupAndReopens()
        {
            BeginSetup();
            Time.timeScale = 0f;
            _operation = StartIris(_path, MapElement.Fire);
            Assert.That(_operation, Is.Not.Null);
            Assert.That(_operation.allowSceneActivation, Is.False, "Scene activation waits until the iris covers the screen.");
            var overlay = Object.FindAnyObjectByType<GildedLoadingScreen>();
            Assert.That(overlay, Is.Not.Null);
            var iris = Iris(overlay);
            Assert.That((Color)Field(iris, "_elementColor"), Is.EqualTo(MapElementGraphic.ElementColor(MapElement.Fire)),
                "The wild monster's actual element controls the transition tint.");
            bool closing = false, closed = false, closingCapture = false;
            float deadline = Time.realtimeSinceStartup + 30f;
            while ((!_operation.isDone || !closed) && Time.realtimeSinceStartup < deadline)
            {
                float aperture = Aperture(iris);
                if (!closed && aperture > .02f && aperture < .98f) closing = true;
                if (!closingCapture && aperture > .3f && aperture < .65f)
                { CaptureFrame("iris-closing"); closingCapture = true; }
                if (aperture <= .02f) closed = true;
                yield return null;
            }
            Assert.That(_operation.isDone, Is.True, "The destination must actually load.");
            Assert.That(closing && closed, Is.True, "The screen must visibly close before revealing the next scene.");
            Assert.That(GildedLoadingScreen.IsVisible, Is.True, "The overlay must wait for destination setup.");
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(Aperture(iris), Is.LessThanOrEqualTo(.02f), "Do not reveal the destination while setup is pending.");
            EndSetup();
            bool opening = false, openingCapture = false;
            deadline = Time.realtimeSinceStartup + 10f;
            while (GildedLoadingScreen.IsVisible && Time.realtimeSinceStartup < deadline)
            {
                if (iris != null)
                {
                    float aperture = Aperture(iris);
                    if (aperture > .02f && aperture < .98f) opening = true;
                    if (!openingCapture && aperture > .3f && aperture < .65f)
                    { CaptureFrame("iris-opening"); openingCapture = true; }
                }
                yield return null;
            }
            Assert.That(opening, Is.True, "The closed iris must animate open after setup.");
            Assert.That(GildedLoadingScreen.IsVisible, Is.False);
            Assert.That(SceneManager.GetSceneByPath(_path).isLoaded, Is.True);
        }

        [UnityTest]
        public IEnumerator ReducedMotionUsesStationaryFadeAndWaitsForSetup()
        {
            AevarethUiPreferences.ReducedMotion = true;
            BeginSetup();
            _operation = StartIris(_path, MapElement.Water);
            var overlay = Object.FindAnyObjectByType<GildedLoadingScreen>();
            Assert.That(overlay, Is.Not.Null);
            var iris = Iris(overlay);
            Assert.That((Color)Field(iris, "_elementColor"), Is.EqualTo(MapElementGraphic.ElementColor(MapElement.Water)));
            var fade = Field(overlay, "_irisFade") as CanvasGroup;
            Assert.That(fade, Is.Not.Null);
            float initialAperture = Aperture(iris);
            bool sampledFade = false;
            float deadline = Time.realtimeSinceStartup + 30f;
            while (!_operation.isDone && Time.realtimeSinceStartup < deadline)
            {
                Assert.That(Aperture(iris), Is.EqualTo(initialAperture).Within(.001f), "Reduced motion must not animate the iris size.");
                sampledFade |= fade.alpha > .01f && fade.alpha < .99f;
                yield return null;
            }
            Assert.That(_operation.isDone, Is.True);
            Assert.That(GildedLoadingScreen.IsVisible, Is.True);
            EndSetup();
            deadline = Time.realtimeSinceStartup + 10f;
            while (GildedLoadingScreen.IsVisible && Time.realtimeSinceStartup < deadline)
            {
                if (fade != null) sampledFade |= fade.alpha > .01f && fade.alpha < .99f;
                if (iris != null) Assert.That(Aperture(iris), Is.EqualTo(initialAperture).Within(.001f));
                yield return null;
            }
            Assert.That(sampledFade, Is.True, "Reduced motion uses a stationary fade.");
            Assert.That(GildedLoadingScreen.IsVisible, Is.False);
        }

        [UnityTest]
        public IEnumerator DuplicateRequestsReuseOneOperationAndOneOverlay()
        {
            BeginSetup();
            _operation = StartIris(_path, MapElement.Grass);
            var duplicate = StartIris(_path, MapElement.Grass);
            Assert.That(duplicate, Is.SameAs(_operation));
            Assert.That(Object.FindObjectsByType<GildedLoadingScreen>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            float deadline = Time.realtimeSinceStartup + 30f;
            while (!_operation.isDone && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(_operation.isDone, Is.True);
            EndSetup();
            deadline = Time.realtimeSinceStartup + 10f;
            while (GildedLoadingScreen.IsVisible && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(GildedLoadingScreen.IsVisible, Is.False);
        }

        /// <summary>Leaving a battle closes the iris first; the loading panel then waits over the changing world scenes, not a flat colour.</summary>
        [UnityTest]
        public IEnumerator ClosedIrisShowsTheChangingSceneBehindTheLoadingPanelAndLeavesTheRevealClear()
        {
            BeginSetup();
            _operation = StartIris(_path, MapElement.Fire);
            var overlay = Object.FindAnyObjectByType<GildedLoadingScreen>();
            Assert.That(overlay, Is.Not.Null);
            var backdrop = (GameObject)Field(overlay, "_irisBackdrop");
            var panel = (CanvasGroup)Field(overlay, "_irisLoadingGroup");
            var iris = Iris(overlay);
            Assert.That(backdrop.activeSelf, Is.False, "The scenes stay hidden while the iris closes, so they never replace the real scene.");
            Assert.That(backdrop.transform.GetSiblingIndex(), Is.GreaterThan(iris.transform.GetSiblingIndex()), "The scenes stand above the closed iris.");
            float deadline = Time.realtimeSinceStartup + 30f;
            while (panel.alpha < .99f && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(panel.alpha, Is.GreaterThanOrEqualTo(.99f), "Setup is pending, so the loading panel appears over the closed iris.");
            Assert.That(backdrop.activeSelf, Is.True, "The changing scene shows behind the loading panel.");
            Assert.That(backdrop.GetComponent<CanvasGroup>().alpha, Is.EqualTo(panel.alpha).Within(.01f));
            var scenes = backdrop.GetComponentInChildren<WorldSceneBackdrop>();
            Assert.That(scenes, Is.Not.Null);
            Assert.That(scenes.CurrentSceneId, Is.Not.Empty);
            EndSetup();
            deadline = Time.realtimeSinceStartup + 10f;
            while (GildedLoadingScreen.IsVisible && Time.realtimeSinceStartup < deadline)
            {
                if (panel != null && panel.alpha <= 0f) Assert.That(backdrop.activeSelf, Is.False, "The scenes are gone before the iris reveals the real scene.");
                yield return null;
            }
            Assert.That(GildedLoadingScreen.IsVisible, Is.False);
        }

        private static void CaptureFrame(string name)
        {
            string directory = Environment.GetEnvironmentVariable("AEVARETH_IRIS_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(directory)) return;
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION")))
                throw new InvalidOperationException("Iris captures require an isolated test session.");
            directory = Path.GetFullPath(directory);
            if ((directory + Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Iris captures must stay outside Assets.");
            Directory.CreateDirectory(directory);
            ScreenCapture.CaptureScreenshot(Path.Combine(directory, name + ".png"));
        }

        private static AsyncOperation StartIris(string path, MapElement element)
        {
            var method = typeof(GildedLoadingScreen).GetMethod("LoadBattleIrisAsync", BindingFlags.Public | BindingFlags.Static,
                null, new[] { typeof(string), typeof(MapElement), typeof(LoadSceneMode) }, null);
            Assert.That(method, Is.Not.Null, "Battle loading needs the dedicated iris entry point.");
            return (AsyncOperation)method.Invoke(null, new object[] { path, element, LoadSceneMode.Additive });
        }

        private static Component Iris(GildedLoadingScreen overlay)
        {
            var iris = Field(overlay, "_irisGraphic") as Component;
            Assert.That(iris, Is.Not.Null, "The loader must use its authored iris graphic.");
            Assert.That(iris.GetType().GetProperty("Aperture"), Is.Not.Null);
            return iris;
        }

        private static object Field(object target, string name)
        {
            var field = target.GetType().GetField(name, InstanceFields);
            Assert.That(field, Is.Not.Null, name);
            return field.GetValue(target);
        }

        private static float Aperture(Component iris) => (float)iris.GetType().GetProperty("Aperture").GetValue(iris);
        private void BeginSetup() { typeof(GildedLoadingScreen).GetMethod("BeginSceneSetup", StaticMethods).Invoke(null, null); _setupPending = true; }
        private void EndSetup() { typeof(GildedLoadingScreen).GetMethod("EndSceneSetup", StaticMethods).Invoke(null, null); _setupPending = false; }
    }
}
