using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class SuppliedOstTests
    {
        // No supplied music recording remains: Home, every field and every battle cue play the generated
        // loops pinned by CalmHarpMusicTests, ElementalWorldMusicTests and BattleMusicTests.
        [Test] public void LegacyFeedbackIsCalibratedWithoutChangingUserVolumeAndFastClicksDoNotChopTheVoice()
        {
            bool hadMute=PlayerPrefs.HasKey(AevarethUiPreferences.MutedKey),hadUi=PlayerPrefs.HasKey(AevarethUiPreferences.UiVolumeKey);
            int mute=PlayerPrefs.GetInt(AevarethUiPreferences.MutedKey);float volume=PlayerPrefs.GetFloat(AevarethUiPreferences.UiVolumeKey);
            var host=new GameObject("Isolated calibrated feedback");
            try
            {
                AevarethUiPreferences.Muted=false;AevarethUiPreferences.UiVolume=1;
                var audio=host.AddComponent<AevarethUiAudio>();
                var authoredVoice = new GameObject("UI Audio Voice").AddComponent<AudioSource>();
                authoredVoice.transform.SetParent(host.transform, false); authoredVoice.playOnAwake = false;
                typeof(AevarethUiAudio).GetField("_voice", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(audio, authoredVoice);
                audio.Configure(AevarethUiRuntime.ResolveTheme());
                Assert.That(audio.TryPlay("ui_click"),Is.True);
                var voice=host.GetComponentInChildren<AudioSource>();var clip=voice.clip;float full=voice.volume;
                Assert.That(full,Is.InRange(.2f,.45f));Assert.That(AevarethUiPreferences.UiVolume,Is.EqualTo(1));
                Assert.That(audio.TryPlay("ui_click"),Is.False);Assert.That(voice.clip,Is.SameAs(clip));
                AevarethUiPreferences.UiVolume=.5f;audio.RefreshPreferences();
                Assert.That(voice.volume,Is.EqualTo(full*.5f).Within(.0001f));
                Assert.That(audio.TryPlay("ui_purchase"),Is.True,"A confirmed result bypasses incidental repetition gating.");
                Assert.That(audio.PlayingResult,Is.True);Assert.That(voice.volume,Is.LessThan(.25f));
            }
            finally
            {
                Object.DestroyImmediate(host);
                if(hadMute)PlayerPrefs.SetInt(AevarethUiPreferences.MutedKey,mute);else PlayerPrefs.DeleteKey(AevarethUiPreferences.MutedKey);
                if(hadUi)PlayerPrefs.SetFloat(AevarethUiPreferences.UiVolumeKey,volume);else PlayerPrefs.DeleteKey(AevarethUiPreferences.UiVolumeKey);
                PlayerPrefs.Save();
            }
        }
    }
}
