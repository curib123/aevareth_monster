using System.Collections;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed class AevarethUiFeedbackTests
    {
        private GameObject _root;
        private AevarethUiTheme _theme;
        private float _timeScale;
        private bool _hadMotionPreference;
        private int _motionPreference;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _hadMotionPreference = PlayerPrefs.HasKey(AevarethUiPreferences.ReducedMotionKey);
            _motionPreference = PlayerPrefs.GetInt(AevarethUiPreferences.ReducedMotionKey);
            PlayerPrefs.SetInt(AevarethUiPreferences.ReducedMotionKey, 0);
            _root = new GameObject("UI feedback test", typeof(RectTransform));
            _theme = ScriptableObject.CreateInstance<AevarethUiTheme>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = _timeScale;
            if (_hadMotionPreference) PlayerPrefs.SetInt(AevarethUiPreferences.ReducedMotionKey, _motionPreference);
            else PlayerPrefs.DeleteKey(AevarethUiPreferences.ReducedMotionKey);
            PlayerPrefs.Save();
            if (_root != null) Object.Destroy(_root);
            if (_theme != null) Object.Destroy(_theme);
            yield return null;
        }

        [UnityTest]
        public IEnumerator NativeSubmitRunsOneCommandAfterRepeatedFeedbackEnableAndConfiguration()
        {
            Button button = _root.AddComponent<Button>();
            var feedback = _root.AddComponent<AevarethButtonFeedback>();
            int commands = 0;
            button.onClick.AddListener(() => { commands++; button.interactable = false; });
            for (int i = 0; i < 5; i++)
            {
                feedback.Configure(_theme, null);
                feedback.enabled = false;
                feedback.enabled = true;
            }
            ExecuteEvents.Execute(button.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            yield return null;
            Assert.That(commands, Is.EqualTo(1));
            Assert.That(button.interactable, Is.False);
            Assert.That(button.transform.localScale, Is.EqualTo(Vector3.one));
        }

        [UnityTest]
        public IEnumerator ProgressUsesUnscaledTimeAndDisableFinishesOnlyItsDisplay()
        {
            Image fill = _root.AddComponent<Image>();
            var bar = _root.AddComponent<AevarethProgressBar>();
            bar.Configure(fill, _theme);
            bar.SetValue(0f, false);
            Time.timeScale = 0f;
            bar.SetValue(1f);
            float deadline = Time.realtimeSinceStartup + 2f;
            while (bar.DisplayedValue < 1f && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(bar.DisplayedValue, Is.EqualTo(1f));
            Assert.That(Time.timeScale, Is.Zero);
            bar.SetValue(0.25f);
            yield return null;
            _root.SetActive(false);
            Assert.That(bar.TargetValue, Is.EqualTo(0.25f));
            Assert.That(fill.fillAmount, Is.EqualTo(0.25f));
            Assert.That(Time.timeScale, Is.Zero);
        }

        [UnityTest]
        public IEnumerator SettingsSubmitAndCancelRespectOpeningFrameAndHelpDepth()
        {
            _root.SetActive(false);
            _root.AddComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            HomeScreen home = _root.AddComponent<HomeScreen>();
            home.enabled = false; // Keep AppRoot and all real journey persistence out of this fixture.
            var footer = new GameObject("Farm Navigation", typeof(RectTransform)).GetComponent<RectTransform>();
            footer.SetParent(_root.transform, false);
            footer.sizeDelta = new Vector2(1080f, 330f);
            var settings = _root.AddComponent<AevarethSettingsPanel>();
            _root.SetActive(true);
            settings.Configure(home, _theme, null);
            Button launch = null, help = null;
            foreach (Button button in _root.GetComponentsInChildren<Button>(true))
            {
                if (button.name == "PresentationSettingsButton") launch = button;
                if (button.name == "SettingsHelpButton") help = button;
            }
            Assert.That(launch, Is.Not.Null);
            Assert.That(help, Is.Not.Null);
            ExecuteEvents.Execute(launch.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            Assert.That(settings.IsOpen, Is.True);
            Assert.That(home.IsCollectionOpen, Is.True);
            settings.OnCancel(new BaseEventData(EventSystem.current));
            Assert.That(settings.IsOpen, Is.True, "Opening-frame Cancel cannot immediately dismiss a new overlay.");
            yield return null;
            ExecuteEvents.Execute(help.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            Assert.That(settings.IsHelpOpen, Is.True);
            yield return null;
            settings.OnCancel(new BaseEventData(EventSystem.current));
            Assert.That(settings.IsOpen, Is.True);
            Assert.That(settings.IsHelpOpen, Is.False);
            yield return null;
            settings.OnCancel(new BaseEventData(EventSystem.current));
            Assert.That(settings.IsOpen, Is.False);
            Assert.That(home.IsCollectionOpen, Is.False);
            Assert.That(launch.interactable, Is.True);
            Assert.That(home.enabled, Is.False);
        }
    }
}
