using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class GameAudioImportTests
    {
        [Test] public void EveryMusicCueHasAnImportedStereoStreamAndAndroidOverride()
        {
            using (var catalog = GameMusicCatalog.Load())
            {
                Assert.That(catalog.Count, Is.EqualTo(31));
                foreach (var cue in catalog.Cues)
                {
                    string path = "Assets/_Aevareth_Monster_Realm/Resources/" + cue.resource + ".ogg";
                    var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    Assert.That(clip, Is.Not.Null, cue.id);
                    Assert.That(clip.channels, Is.EqualTo(2), cue.id);
                    Assert.That(clip.frequency, Is.EqualTo(48000), cue.id);
                    Assert.That(clip.length, Is.EqualTo(cue.durationSeconds).Within(.08f), cue.id);
                    var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                    Assert.That(importer.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.Streaming), cue.id);
                    Assert.That(importer.defaultSampleSettings.preloadAudioData, Is.False, cue.id);
                    Assert.That(importer.GetOverrideSampleSettings("Android").loadType, Is.EqualTo(AudioClipLoadType.Streaming), cue.id);
                }
            }
        }

        [Test] public void CatalogCuesAreShortMonoPcmAndAllPrismsAndLegacyUiCuesResolve()
        {
            var text = Resources.Load<TextAsset>(NonSkillSfxPlayer.CatalogResource);
            var catalog = JsonUtility.FromJson<NonSkillSfxCatalog>(text.text);
            var idsInCatalog = catalog.cues.Select(cue => cue.id).ToArray();
            Assert.That(idsInCatalog.Where(id => id.StartsWith("sfx_prism_element_", System.StringComparison.Ordinal)),
                Is.EquivalentTo(Elements.All.Select(PrismCues.Element)));
            Assert.That(catalog.cues.Any(cue => cue.id == "sfx_world_wind_organ"), Is.True);
            foreach (var cue in catalog.cues)
            {
                var clip = Resources.Load<AudioClip>(cue.resource);
                Assert.That(clip, Is.Not.Null, cue.id);
                Assert.That(clip.channels, Is.EqualTo(1), cue.id);
                Assert.That(clip.length, Is.InRange(.04f, 3f), cue.id);
                var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(clip));
                Assert.That(importer.defaultSampleSettings.compressionFormat, Is.EqualTo(AudioCompressionFormat.PCM), cue.id);
                Assert.That(importer.defaultSampleSettings.loadType, Is.EqualTo(AudioClipLoadType.DecompressOnLoad), cue.id);
            }
            var theme = AevarethUiRuntime.ResolveTheme();
            string[] ids = { "cancel", "capture_failure", "capture_success", "click", "close", "confirm", "defeat", "error", "item", "levelup", "locked", "notification", "open", "purchase", "quest", "skill", "victory" };
            Assert.That(ids.All(id => theme.FindCue("ui_" + id) != null), Is.True);
        }

        [Test] public void SemanticAdmissionSuppressesGenericClickInEitherListenerOrder()
        {
            bool hadMute = PlayerPrefs.HasKey(AevarethUiPreferences.MutedKey);
            int mute = PlayerPrefs.GetInt(AevarethUiPreferences.MutedKey);
            bool hadVolume = PlayerPrefs.HasKey(AevarethUiPreferences.UiVolumeKey);
            float volume = PlayerPrefs.GetFloat(AevarethUiPreferences.UiVolumeKey);
            var host = new GameObject("Isolated semantic audio order");
            try
            {
                AevarethUiPreferences.Muted = false; AevarethUiPreferences.UiVolume = 1;
                var ui = host.AddComponent<AevarethUiAudio>();
                var authoredVoice = new GameObject("UI Audio Voice").AddComponent<AudioSource>();
                authoredVoice.transform.SetParent(host.transform, false); authoredVoice.playOnAwake = false;
                typeof(AevarethUiAudio).GetField("_voice", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(ui, authoredVoice);
                ui.Configure(AevarethUiRuntime.ResolveTheme());
                ui.Play("ui_click"); ui.SuppressIncidental();
                var voice = host.GetComponentInChildren<AudioSource>();
                Assert.That(voice.clip, Is.Null);
                ui.Play("ui_click"); Assert.That(voice.clip, Is.Null);
                ui.Play("ui_purchase"); Assert.That(voice.clip, Is.Not.Null);
                var result = voice.clip; ui.SuppressIncidental(); ui.Play("ui_click");
                Assert.That(voice.clip, Is.SameAs(result), "A real saved result must survive incidental focus/click feedback.");
            }
            finally
            {
                Object.DestroyImmediate(host);
                if (hadMute) PlayerPrefs.SetInt(AevarethUiPreferences.MutedKey, mute); else PlayerPrefs.DeleteKey(AevarethUiPreferences.MutedKey);
                if (hadVolume) PlayerPrefs.SetFloat(AevarethUiPreferences.UiVolumeKey, volume); else PlayerPrefs.DeleteKey(AevarethUiPreferences.UiVolumeKey);
                PlayerPrefs.Save();
            }
        }
    }
}
