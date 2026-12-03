using System.Collections.Generic;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class NonSkillSfxTests
    {
        private readonly string[] _keys = { AevarethUiPreferences.MusicVolumeKey,
            AevarethUiPreferences.WorldSfxVolumeKey, AevarethUiPreferences.UiVolumeKey };
        private readonly Dictionary<string, float> _saved = new Dictionary<string, float>();
        private readonly HashSet<string> _had = new HashSet<string>();
        private bool _hadMute;
        private int _muted;
        private GameObject _root;

        [SetUp]
        public void SetUp()
        {
            foreach (string key in _keys)
            {
                if (PlayerPrefs.HasKey(key)) _had.Add(key);
                _saved[key] = PlayerPrefs.GetFloat(key);
                PlayerPrefs.DeleteKey(key);
            }
            _hadMute = PlayerPrefs.HasKey(AevarethUiPreferences.MutedKey);
            _muted = PlayerPrefs.GetInt(AevarethUiPreferences.MutedKey);
            PlayerPrefs.SetInt(AevarethUiPreferences.MutedKey, 0);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            foreach (string key in _keys)
                if (_had.Contains(key)) PlayerPrefs.SetFloat(key, _saved[key]);
                else PlayerPrefs.DeleteKey(key);
            if (_hadMute) PlayerPrefs.SetInt(AevarethUiPreferences.MutedKey, _muted);
            else PlayerPrefs.DeleteKey(AevarethUiPreferences.MutedKey);
            PlayerPrefs.Save();
            _had.Clear();_saved.Clear();
        }

        [Test]
        public void NewVolumeDefaultsAndBoundsLeaveExistingUiPreferenceIndependent()
        {
            Assert.That(AevarethUiPreferences.MusicVolume, Is.EqualTo(.35f).Within(.0001f));
            Assert.That(AevarethUiPreferences.WorldSfxVolume, Is.EqualTo(.8f).Within(.0001f));
            AevarethUiPreferences.UiVolume = .42f;
            AevarethUiPreferences.MusicVolume = -1f;
            AevarethUiPreferences.WorldSfxVolume = 7f;
            Assert.That(AevarethUiPreferences.MusicVolume, Is.Zero);
            Assert.That(AevarethUiPreferences.WorldSfxVolume, Is.EqualTo(1f));
            Assert.That(AevarethUiPreferences.UiVolume, Is.EqualTo(.42f).Within(.0001f));
            AevarethUiPreferences.MusicVolume = float.NaN;
            AevarethUiPreferences.WorldSfxVolume = float.PositiveInfinity;
            Assert.That(AevarethUiPreferences.MusicVolume, Is.EqualTo(.35f).Within(.0001f));
            Assert.That(AevarethUiPreferences.WorldSfxVolume, Is.EqualTo(.8f).Within(.0001f));
            Assert.That(AevarethUiPreferences.MutedKey, Does.EndWith("Aevareth.Presentation.Muted"));
            Assert.That(AevarethUiPreferences.UiVolumeKey, Does.EndWith("Aevareth.Presentation.UiVolume"));
        }

        [Test]
        public void PreferenceChangeNotificationIsSynchronousAndCanBeUnsubscribed()
        {
            int changes = 0;
            System.Action listener = () => changes++;
            AevarethUiPreferences.Changed += listener;
            try
            {
                AevarethUiPreferences.MusicVolume = .2f;
                AevarethUiPreferences.WorldSfxVolume = .4f;
                AevarethUiPreferences.Muted = true;
                Assert.That(changes, Is.EqualTo(3));
            }
            finally { AevarethUiPreferences.Changed -= listener; }
            AevarethUiPreferences.Muted = false;
            Assert.That(changes, Is.EqualTo(3));
        }

        [Test]
        public void IncidentalBurstIsLimitedButTheSameCueRepeatsWithoutACooldown()
        {
            var policy = new NonSkillSfxVoicePolicy(6);
            Assert.That(policy.TryAcquire("node", 0, .2f, 1f, out _), Is.True);
            Assert.That(policy.TryAcquire("node", 0, .2f, 1.05f, out _), Is.False);
            Assert.That(policy.TryAcquire("step", 0, .2f, 1.01f, out _), Is.False);
            Assert.That(policy.TryAcquire("node", 0, .2f, 1.11f, out _), Is.True,
                "Cues have no per-cue cooldown; only the short incidental window applies.");
        }

        [Test]
        public void SixVoicesProtectAcceptedResultsAndStealOnlyLowerPriority()
        {
            var policy = new NonSkillSfxVoicePolicy(6);
            var indices = new HashSet<int>();
            for (int i = 0; i < 6; i++)
            {
                Assert.That(policy.TryAcquire("result"+i, 2, 2f, 1f, out int index), Is.True);
                indices.Add(index);
            }
            Assert.That(indices.Count, Is.EqualTo(6));
            for (int i = 0; i < 100; i++)
                Assert.That(policy.TryAcquire("tap"+i, 0, .2f, 1.1f, out _), Is.False);
            policy.Clear();
            for (int i = 0; i < 6; i++)
                Assert.That(policy.TryAcquire("navigation"+i, 1, 1f, 2f, out _), Is.True);
            Assert.That(policy.TryAcquire("quest", 2, 1f, 2.1f, out int stolen), Is.True);
            Assert.That(stolen, Is.InRange(0, 5));
        }

        [Test]
        public void PositiveAndExternalResultsProtectAgainstLaterIncidentalTails()
        {
            var policy = new NonSkillSfxVoicePolicy(6);
            Assert.That(policy.TryAcquire("quest", 2, .6f, 1f, out _), Is.True);
            Assert.That(policy.TryAcquire("modal", 0, .2f, 1.1f, out _), Is.False);
            Assert.That(policy.TryAcquire("page", 0, .2f, 1.36f, out _), Is.True);
            policy.ProtectResult(2f, .5f);
            Assert.That(policy.TryAcquire("step", 0, .14f, 2.2f, out _), Is.False);
            Assert.That(policy.TryAcquire("step", 0, .14f, 2.51f, out _), Is.True);
        }

        [Test]
        public void ExternalResultGuardRetainsIndependentUiAndWorldVolumeSilence()
        {
            _root = new GameObject("Isolated non-skill mix");
            var player = _root.AddComponent<NonSkillSfxPlayer>();
            var authoredVoices = new AudioSource[6];
            for (int voiceIndex = 0; voiceIndex < authoredVoices.Length; voiceIndex++)
            {
                authoredVoices[voiceIndex] = new GameObject("Authored test voice " + voiceIndex).AddComponent<AudioSource>();
                authoredVoices[voiceIndex].transform.SetParent(_root.transform, false); authoredVoices[voiceIndex].playOnAwake = false;
            }
            typeof(NonSkillSfxPlayer).GetField("_voices", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(player, authoredVoices);
            player.Configure();
            player.ProtectExternalResult(.35f);
            Assert.That(player.Play("sfx_ui_focus"), Is.False);
            player.StopAll();
            AevarethUiPreferences.WorldSfxVolume = 0f;
            Assert.That(player.Play("sfx_world_step_soft"), Is.False);
            Assert.That(AevarethUiPreferences.UiVolume, Is.EqualTo(1f));
            AevarethUiPreferences.UiVolume = 0f;
            Assert.That(player.Play("sfx_ui_focus"), Is.False);
            AevarethUiPreferences.Muted = true;
            player.ProtectExternalResult();
            Assert.That(player.Play("sfx_quest_claim"), Is.False);
            foreach(var voice in _root.GetComponentsInChildren<AudioSource>())
                Assert.That(voice.clip, Is.Null);
        }

        [Test]
        public void CatalogHasUniqueExistingMonoPcmCues()
        {
            var json = Resources.Load<TextAsset>(NonSkillSfxPlayer.CatalogResource);
            Assert.That(json, Is.Not.Null);
            var catalog = JsonUtility.FromJson<NonSkillSfxCatalog>(json.text);
            Assert.That(catalog.cues, Has.Length.EqualTo(77));
            Assert.That(catalog.cues.Select(cue=>cue.id).Distinct().Count(), Is.EqualTo(catalog.cues.Length));
            foreach (var cue in catalog.cues)
            {
                AudioClip clip = Resources.Load<AudioClip>(cue.resource);
                Assert.That(clip, Is.Not.Null, cue.id);
                Assert.That(clip.channels, Is.EqualTo(1), cue.id);
                Assert.That(clip.length, Is.InRange(.08f, 2f), cue.id);
                var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
                Assert.That(importer.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad), cue.id);
                Assert.That(importer.defaultSampleSettings.compressionFormat, Is.EqualTo(AudioCompressionFormat.PCM), cue.id);
                Assert.That(cue.id.StartsWith("sfx_"), Is.True);
                Assert.That(cue.resource.Contains("Skills"), Is.False);
            }
        }

        [Test]
        public void RepeatedConfigureRemainsSixVoicesAndCreatesNoListener()
        {
            _root = new GameObject("Isolated non-skill audio");
            var player = _root.AddComponent<NonSkillSfxPlayer>();
            var authoredVoices = new AudioSource[6];
            for (int voiceIndex = 0; voiceIndex < authoredVoices.Length; voiceIndex++)
            {
                authoredVoices[voiceIndex] = new GameObject("Authored test voice " + voiceIndex).AddComponent<AudioSource>();
                authoredVoices[voiceIndex].transform.SetParent(_root.transform, false); authoredVoices[voiceIndex].playOnAwake = false;
            }
            typeof(NonSkillSfxPlayer).GetField("_voices", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(player, authoredVoices);
            player.Configure();player.Configure();
            Assert.That(_root.GetComponentsInChildren<AudioSource>(true).Length, Is.EqualTo(6));
            Assert.That(_root.GetComponentsInChildren<AudioListener>(true).Length, Is.Zero);
            Assert.That(player.Play("missing"), Is.False);
            player.SetPaused(true);
            Assert.That(player.Play("sfx_quest_claim"), Is.False);
            player.SetPaused(false);
            AevarethUiPreferences.Muted = true;
            Assert.That(player.Play("sfx_quest_claim"), Is.False);
            foreach (var source in _root.GetComponentsInChildren<AudioSource>())
                Assert.That(source.clip, Is.Null);
        }

        [Test]
        public void SharedSettingsContainsThreeIndependentVolumesAndRetainsExistingControls()
        {
            _root = new GameObject("Isolated settings", typeof(RectTransform));
            var view = _root.AddComponent<SharedSettingsView>();
            view.Author(CommerceUiTheme.Load());
            view.Open(CommerceUiTheme.Load(), ()=>{}, ()=>{});
            Slider[] sliders = _root.GetComponentsInChildren<Slider>(true);
            Assert.That(sliders.Length, Is.EqualTo(3));
            Assert.That(_root.GetComponentsInChildren<Toggle>(true).Length, Is.EqualTo(3));
            sliders.Single(s=>s.name=="Music Volume Slider").value=.2f;
            sliders.Single(s=>s.name=="World SFX Volume Slider").value=.6f;
            Assert.That(AevarethUiPreferences.MusicVolume, Is.EqualTo(.2f).Within(.0001f));
            Assert.That(AevarethUiPreferences.WorldSfxVolume, Is.EqualTo(.6f).Within(.0001f));
            Assert.That(AevarethUiPreferences.UiVolume, Is.EqualTo(1f));
            Assert.That(_root.GetComponentsInChildren<Button>(true).Any(b=>b.name=="How to Play"), Is.True);
            Assert.That(_root.GetComponentsInChildren<Button>(true).Any(b=>b.name=="Title Screen"), Is.True);
        }
    }
}
