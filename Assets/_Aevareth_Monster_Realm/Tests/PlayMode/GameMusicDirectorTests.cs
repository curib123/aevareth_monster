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
            var authoredVoices = new AudioSource[2];
            for (int voiceIndex = 0; voiceIndex < authoredVoices.Length; voiceIndex++)
            {
                authoredVoices[voiceIndex] = new GameObject("Authored test voice " + voiceIndex).AddComponent<AudioSource>();
                authoredVoices[voiceIndex].transform.SetParent(_host.transform, false); authoredVoices[voiceIndex].playOnAwake = false;
            }
            typeof(AevarethAudioDirector).GetField("_voices", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(_director, authoredVoices);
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

        private void AdvanceMusic(float seconds) => typeof(AevarethAudioDirector)
            .GetMethod("AdvanceMix", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_director, new object[] { seconds });

        [Test] public void DifferentMelodiesHandoffSmoothlyWithoutAudibleOverlapOrEatingTheOpening()
        {
            AevarethUiPreferences.Muted = false; AevarethUiPreferences.MusicVolume = 1f;
            _director.enabled = false; // Deterministic envelope steps; no competing frame clock.
            Begin("first", _first); AdvanceMusic(1f);
            var voices = _host.GetComponentsInChildren<AudioSource>();
            var outgoing = voices[0].clip == _first ? voices[0] : voices[1];
            var incoming = outgoing == voices[0] ? voices[1] : voices[0];
            Assert.That(outgoing.volume, Is.EqualTo(1f));
            Begin("second", _second);
            Assert.That(incoming.clip, Is.SameAs(_second));
            Assert.That(incoming.isPlaying, Is.False, "The new opening must wait for outgoing attenuation.");
            Begin("superseded", _second); Begin("second", _second);
            Assert.That(outgoing.volume, Is.EqualTo(1f), "Rapid replacement must touch only the silent armed voice.");
            float priorOutgoing = outgoing.volume, priorIncoming = incoming.volume;
            for (int sample = 0; sample < 100; sample++)
            {
                AdvanceMusic(.01f);
                Assert.That(outgoing.volume, Is.InRange(0f, 1f));
                Assert.That(incoming.volume, Is.InRange(0f, 1f));
                Assert.That(Mathf.Abs(outgoing.volume - priorOutgoing), Is.LessThan(.08f));
                Assert.That(Mathf.Abs(incoming.volume - priorIncoming), Is.LessThan(.08f));
                Assert.That(outgoing.volume > .0001f && incoming.volume > .0001f, Is.False,
                    "Unrelated foreground melodies must never overlap during their handoff.");
                if (outgoing.volume > 0f) Assert.That(incoming.isPlaying, Is.False);
                priorOutgoing = outgoing.volume; priorIncoming = incoming.volume;
            }
            Assert.That(outgoing.clip, Is.Null);
            Assert.That(incoming.isPlaying, Is.True);
            Assert.That(incoming.volume, Is.EqualTo(1f));
        }

        [Test] public void FocusLossFreezesAnArmedHandoffAndRapidReversionKeepsThePlayingVoice()
        {
            AevarethUiPreferences.Muted = false; AevarethUiPreferences.MusicVolume = 1f;
            _director.enabled = false;
            Begin("first", _first); AdvanceMusic(1f);
            var firstVoice = System.Array.Find(_host.GetComponentsInChildren<AudioSource>(), source => source.clip == _first);
            Begin("second", _second); AdvanceMusic(.1f);
            float before = firstVoice.volume;
            _director.SendMessage("OnApplicationFocus", false);
            AdvanceMusic(2f);
            Assert.That(firstVoice.volume, Is.EqualTo(before));
            Assert.That(firstVoice.isPlaying, Is.False);
            _director.RequestCue("first");
            _director.SendMessage("OnApplicationFocus", true);
            AdvanceMusic(1f);
            Assert.That(_director.CurrentCueId, Is.EqualTo("first"));
            Assert.That(firstVoice.clip, Is.SameAs(_first));
            Assert.That(firstVoice.volume, Is.EqualTo(1f));
            foreach (var voice in _host.GetComponentsInChildren<AudioSource>())
                if (voice != firstVoice) Assert.That(voice.clip, Is.Null, "The superseded silent opening is retired.");
        }

        [UnityTest] public IEnumerator PendingMissingLoadCannotReplaceTheLatestResidentCue()
        {
            Begin("first", _first);
            yield return new WaitForSecondsRealtime(.1f);
            var firstVoice = System.Array.Find(_host.GetComponentsInChildren<AudioSource>(), source => source.clip == _first);
            _director.SendMessage("OnApplicationFocus", false);
            _director.RequestCue("missing-clip");
            yield return null;
            _director.RequestCue("first");
            _director.SendMessage("OnApplicationFocus", true);
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(_director.CurrentCueId, Is.EqualTo("first"));
            Assert.That(_director.RequestedCueId, Is.EqualTo("first"));
            Assert.That(firstVoice.clip, Is.SameAs(_first));
            Assert.That(_host.GetComponentsInChildren<AudioSource>().Length, Is.EqualTo(2));
        }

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
