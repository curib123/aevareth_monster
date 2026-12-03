using System.Collections;
using System.Reflection;
using Aevareth.Adventure;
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
        private bool _hadMutePreference;
        private int _mutePreference;
        private bool _hadVolumePreference;
        private float _volumePreference;
        private AudioClip _resultClip, _clickClip;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _hadMotionPreference = PlayerPrefs.HasKey(AevarethUiPreferences.ReducedMotionKey);
            _motionPreference = PlayerPrefs.GetInt(AevarethUiPreferences.ReducedMotionKey);
            _hadMutePreference = PlayerPrefs.HasKey(AevarethUiPreferences.MutedKey);
            _mutePreference = PlayerPrefs.GetInt(AevarethUiPreferences.MutedKey, 0);
            PlayerPrefs.SetInt(AevarethUiPreferences.MutedKey, 0);
            _hadVolumePreference = PlayerPrefs.HasKey(AevarethUiPreferences.UiVolumeKey);
            _volumePreference = PlayerPrefs.GetFloat(AevarethUiPreferences.UiVolumeKey, 1);
            PlayerPrefs.SetFloat(AevarethUiPreferences.UiVolumeKey, 1);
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
            if (_hadMutePreference) PlayerPrefs.SetInt(AevarethUiPreferences.MutedKey, _mutePreference);
            else PlayerPrefs.DeleteKey(AevarethUiPreferences.MutedKey);
            if (_hadVolumePreference) PlayerPrefs.SetFloat(AevarethUiPreferences.UiVolumeKey, _volumePreference);
            else PlayerPrefs.DeleteKey(AevarethUiPreferences.UiVolumeKey);
            PlayerPrefs.Save();
            if (_root != null) Object.Destroy(_root);
            if (_theme != null) Object.Destroy(_theme);
            if (_resultClip != null) Object.Destroy(_resultClip);
            if (_clickClip != null) Object.Destroy(_clickClip);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ProgressionPlaysLevelAndEvolutionThenContinuesToFinalForm()
        {
            var texture=new Texture2D(8,8);
            var before=Sprite.Create(texture,new Rect(0,0,4,8),Vector2.one*.5f);
            var after=Sprite.Create(texture,new Rect(4,0,4,8),Vector2.one*.5f);
            var monster=ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id="animation-preview";monster.DisplayName="Preview";monster.EvolutionFront=new[]{before,after};
            try
            {
                var view=_root.AddComponent<ProgressionSequenceController>();
                var portrait=new GameObject("Before",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image)).GetComponent<Image>();
                var evolved=new GameObject("After",typeof(RectTransform),typeof(CanvasRenderer),typeof(Image)).GetComponent<Image>();
                portrait.transform.SetParent(_root.transform,false);evolved.transform.SetParent(_root.transform,false);
                var flags=BindingFlags.Instance|BindingFlags.NonPublic;
                typeof(ProgressionSequenceController).GetField("_portrait",flags).SetValue(view,portrait);
                typeof(ProgressionSequenceController).GetField("_afterPortrait",flags).SetValue(view,evolved);
                typeof(ProgressionSequenceController).GetField("_levelCelebrationSeconds",flags).SetValue(view,.2f);
                typeof(ProgressionSequenceController).GetField("_evolutionTransitionSeconds",flags).SetValue(view,.6f);
                int evolutionExperience = MonsterGrowth.ExperienceForLevel(GameBalance.Current.EvolutionTwo);
                var record = MonsterProgressionRecord.Preview(monster, evolutionExperience - 60, evolutionExperience + 40);
                Time.timeScale=0;
                view.Present(new[]{record},true);
                bool sawLevel=false,sawEvolution=false,sawBlend=false;
                float deadline=Time.realtimeSinceStartup+8f;
                while(view.Phase!=ProgressionPhase.EvolutionComplete && Time.realtimeSinceStartup<deadline)
                {
                    sawLevel|=view.Phase==ProgressionPhase.LevelUp;
                    sawEvolution|=view.Phase==ProgressionPhase.Evolution;
                    sawBlend|=view.Phase==ProgressionPhase.Evolution && evolved.color.a>0f && evolved.color.a<1f;
                    yield return null;
                }
                Assert.That(sawLevel&&sawEvolution&&sawBlend,Is.True,"Level-up and the form blend must both be visible.");
                Assert.That(view.Phase,Is.EqualTo(ProgressionPhase.EvolutionComplete));
                Assert.That(portrait.sprite,Is.SameAs(after));
                view.Continue();yield return null;
                // The sample receipt also unlocks a skill: its card opens only after the evolution and waits for Continue.
                deadline=Time.realtimeSinceStartup+8f;
                while(view.Phase!=ProgressionPhase.Summary && Time.realtimeSinceStartup<deadline)
                {
                    Assert.That(view.Phase,Is.Not.EqualTo(ProgressionPhase.Evolution),"Evolution finished before any unlock.");
                    if(view.IsAwaitingSkillContinue)view.ContinueSkill();
                    yield return null;
                }
                Assert.That(view.Phase,Is.EqualTo(ProgressionPhase.Summary));
                Assert.That(view.DisplayedExperience,Is.EqualTo(record.AfterExperience));
            }
            finally { Object.Destroy(monster);Object.Destroy(before);Object.Destroy(after);Object.Destroy(texture); }
        }

        [UnityTest]
        public IEnumerator ResultRevealUsesUnscaledTimeAndRestoresOnDisableOrReducedMotion()
        {
            _root.SetActive(false);
            var screen=_root.AddComponent<BattleScreen>();
            var group=new GameObject("Result",typeof(RectTransform),typeof(CanvasGroup)).GetComponent<CanvasGroup>();
            group.transform.SetParent(_root.transform,false);
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            typeof(BattleScreen).GetField("_resultCanvasGroup",flags).SetValue(screen,group);
            typeof(BattleScreen).GetField("_initialized",flags).SetValue(screen,true);
            _root.SetActive(true);
            var reveal=typeof(BattleScreen).GetMethod("RevealResult",flags);
            Time.timeScale=0;
            screen.StartCoroutine((IEnumerator)reveal.Invoke(screen,new object[]{true}));
            Assert.That(group.alpha,Is.Zero);
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(group.alpha,Is.InRange(.01f,.99f));
            screen.enabled=false;
            Assert.That(group.alpha,Is.EqualTo(1f));
            screen.enabled=true;
            screen.StartCoroutine((IEnumerator)reveal.Invoke(screen,new object[]{false}));
            AevarethUiPreferences.ReducedMotion=true;
            yield return null;
            Assert.That(group.alpha,Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator ImportantUiResultSurvivesIncidentalClickAndMuteCancelsItsProtectionImmediately()
        {
            _resultClip = AudioClip.Create("Result cue", 44100, 1, 44100, false);
            _clickClip = AudioClip.Create("Click cue", 4410, 1, 44100, false);
            typeof(AevarethUiTheme).GetField("_cues", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_theme,
                new[] { new AevarethUiTheme.NamedCue { Id = "ui_victory", Clip = _resultClip },
                    new AevarethUiTheme.NamedCue { Id = "ui_click", Clip = _clickClip } });
            var audio = _root.AddComponent<AevarethUiAudio>();
            var authoredVoice = new GameObject("UI Audio Voice").AddComponent<AudioSource>();
            authoredVoice.transform.SetParent(_root.transform, false); authoredVoice.playOnAwake = false;
            typeof(AevarethUiAudio).GetField("_voice", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(audio, authoredVoice);
            audio.Configure(_theme);
            audio.Play("ui_victory");
            var voice = _root.GetComponentInChildren<AudioSource>();
            Assert.That(voice.clip, Is.SameAs(_resultClip));
            audio.Play("ui_click");
            Assert.That(voice.clip, Is.SameAs(_resultClip), "A pointer click must not cut off the just-accepted battle result.");
            PlayerPrefs.SetInt(AevarethUiPreferences.MutedKey, 1);
            audio.RefreshPreferences();
            Assert.That(voice.clip, Is.Null);
            Assert.That(voice.isPlaying, Is.False);
            PlayerPrefs.SetInt(AevarethUiPreferences.MutedKey, 0);
            audio.Play("ui_click");
            Assert.That(voice.clip, Is.SameAs(_clickClip), "Unmuting must not retain a stale priority reservation.");
            Time.timeScale = 0;
            audio.Play("ui_victory");
            yield return new WaitForSecondsRealtime(1.1f);
            audio.Play("ui_click");
            Assert.That(voice.clip, Is.SameAs(_clickClip), "Result protection must expire even while the game clock is paused.");
            Assert.That(_root.GetComponentsInChildren<AudioSource>(true), Has.Length.EqualTo(1));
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
            Object.Destroy(_root);
#if UNITY_EDITOR
            var fixture=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Tests/Fixtures/LegacySettingsHost.prefab");
#else
            var fixture=Resources.Load<GameObject>("Aevareth/Validation/LegacySettingsHost");
#endif
            Assert.That(fixture,Is.Not.Null,"Run EditorFirstSkinAuthoring.Author before PlayMode validation.");
            _root=Object.Instantiate(fixture);
            HomeScreen home=_root.GetComponent<HomeScreen>();
            Assert.That(home.enabled,Is.False,"The isolated host must never run journey persistence.");
            var settings=_root.GetComponent<AevarethSettingsPanel>();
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
