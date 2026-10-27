using System.Collections;
using System.IO;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class GameMusicDirectorTests
    {
        private GameObject _host;
        private AevarethAudioDirector _director;
        private AudioClip _first, _second;
        private bool _hadMute, _hadVolume;
        private int _mute;
        private float _volume;
        private string _validationSave;

        [SetUp] public void SetUp()
        {
            _hadMute = PlayerPrefs.HasKey(AevarethUiPreferences.MutedKey);
            _hadVolume = PlayerPrefs.HasKey(AevarethUiPreferences.MusicVolumeKey);
            _mute = PlayerPrefs.GetInt(AevarethUiPreferences.MutedKey);
            _volume = PlayerPrefs.GetFloat(AevarethUiPreferences.MusicVolumeKey);
            _host = new GameObject("Isolated music fixture");
            _director = _host.AddComponent<AevarethAudioDirector>();
            _director.Configure(GameMusicCatalog.Parse("{\"cues\":[{\"id\":\"first\",\"resource\":\"Aevareth/Audio/Music/first\",\"loop\":true},{\"id\":\"second\",\"resource\":\"Aevareth/Audio/Music/second\",\"loop\":true},{\"id\":\"missing-clip\",\"resource\":\"Aevareth/Audio/Music/does-not-exist\"}]}"), false);
            _first = AudioClip.Create("Synthetic first bed", 48000 * 12, 1, 48000, false);
            _second = AudioClip.Create("Synthetic second bed", 48000 * 12, 1, 48000, false);
            _director.SetContext(new MusicContextResolver.Context("", 1f));
        }

        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_host); Object.DestroyImmediate(_first); Object.DestroyImmediate(_second);
            if (_validationSave != null && File.Exists(_validationSave)) File.Delete(_validationSave);
            if (_hadMute) PlayerPrefs.SetInt(AevarethUiPreferences.MutedKey, _mute); else PlayerPrefs.DeleteKey(AevarethUiPreferences.MutedKey);
            if (_hadVolume) PlayerPrefs.SetFloat(AevarethUiPreferences.MusicVolumeKey, _volume); else PlayerPrefs.DeleteKey(AevarethUiPreferences.MusicVolumeKey);
            PlayerPrefs.Save();
        }

        private void Begin(string id, AudioClip clip) => typeof(AevarethAudioDirector)
            .GetMethod("StartCue", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(_director, new object[] { new GameMusicCatalog.Cue { id = id, loop = true, gain = 1f }, clip });

        [UnityTest] public IEnumerator CrossfadeHasTwoVoicesAndIdenticalRequestPreservesPlayhead()
        {
            Begin("first", _first); yield return new WaitForSecondsRealtime(.15f);
            var voices = _host.GetComponentsInChildren<AudioSource>();
            Assert.That(voices.Length, Is.EqualTo(2));
            Assert.That(_host.GetComponentsInChildren<AudioListener>().Length, Is.Zero);
            var firstVoice = voices[0].clip == _first ? voices[0] : voices[1];
            float before = firstVoice.time;
            // The authored loader and repeated resolver requests share this same stable identity path.
            _director.RequestCue("first"); _director.RequestCue("first");
            yield return new WaitForSecondsRealtime(.08f);
            Assert.That(firstVoice.time, Is.GreaterThanOrEqualTo(before));
            Begin("second", _second); yield return new WaitForSecondsRealtime(.1f);
            Assert.That(_host.GetComponentsInChildren<AudioSource>().Length, Is.EqualTo(2));
            yield return new WaitForSecondsRealtime(1.7f);
            Assert.That(_director.CurrentCueId, Is.EqualTo("second"));
            int attached = 0; foreach (var voice in voices) if (voice.clip != null) attached++;
            Assert.That(attached, Is.EqualTo(1));
        }

        [UnityTest] public IEnumerator PauseFocusAndDisableOwnOnlyMusicAndMuteIsImmediate()
        {
            AevarethUiPreferences.Muted = false; AevarethUiPreferences.MusicVolume = .5f;
            Begin("first", _first); yield return new WaitForSecondsRealtime(.15f);
            var voices = _host.GetComponentsInChildren<AudioSource>();
            _director.SendMessage("OnApplicationPause", true);
            foreach (var voice in voices) Assert.That(voice.isPlaying, Is.False);
            _director.SendMessage("OnApplicationFocus", false);
            _director.SendMessage("OnApplicationPause", false);
            foreach (var voice in voices) Assert.That(voice.isPlaying, Is.False);
            _director.SendMessage("OnApplicationFocus", true);
            AevarethUiPreferences.Muted = true;
            foreach (var voice in voices) Assert.That(voice.volume, Is.Zero);
            _director.enabled = false;
            foreach (var voice in voices) { Assert.That(voice.isPlaying, Is.False); Assert.That(voice.clip, Is.Null); }
        }

        [UnityTest] public IEnumerator MissingCueAndPassiveRoutingHaveNoProgressSideEffects()
        {
            _validationSave = Path.Combine(Path.GetTempPath(), "AevarethMusicValidation-" + System.Guid.NewGuid().ToString("N") + ".json");
            var session = new WorldSession(_validationSave);
            Assert.That(session.Save(), Is.True);
            string before = File.ReadAllText(_validationSave);
            _director.RequestCue("nonexistent-cue"); yield return null;
            var state = new MusicContextResolver.Snapshot { SceneName = "World Map", FieldVisible = true, SavedMapId = "verdant-reach" };
            for (int i = 0; i < 100; i++)
            {
                state.ModalVisible = (i & 1) == 0;
                _director.SetContext(MusicContextResolver.Resolve(state, null));
            }
            Assert.That(File.ReadAllText(_validationSave), Is.EqualTo(before));
            Assert.That(session.Encounter, Is.Null);
            foreach (var voice in _host.GetComponentsInChildren<AudioSource>()) Assert.That(voice.isPlaying, Is.False);
        }

        [UnityTest] public IEnumerator MissingClipFinishesWithoutStartingOrGrowingVoices()
        {
            _director.SetContext(new MusicContextResolver.Context("missing-clip"));
            yield return new WaitForSecondsRealtime(.5f);
            Assert.That(_director.CurrentCueId, Is.Empty);
            var voices = _host.GetComponentsInChildren<AudioSource>();
            Assert.That(voices.Length, Is.EqualTo(2));
            foreach (var voice in voices) Assert.That(voice.clip, Is.Null);
        }

        [UnityTest] public IEnumerator ImmediateContinueStopsScoreBeforeIncomingFieldStreamLoads()
        {
            _director.SetContext(new MusicContextResolver.Context(MusicContextResolver.FirstJourney, 1f, false, .2f));
            Begin(MusicContextResolver.FirstJourney, _first);
            yield return null;
            Assert.That(_director.CurrentCueId, Is.EqualTo(MusicContextResolver.FirstJourney));
            _director.SetContext(new MusicContextResolver.Context("missing-clip"));
            foreach (var voice in _host.GetComponentsInChildren<AudioSource>())
            { Assert.That(voice.clip, Is.Null); Assert.That(voice.isPlaying, Is.False); }
            yield return null;
            Assert.That(_director.RequestedCueId, Is.EqualTo("missing-clip"));
        }
    }
}
