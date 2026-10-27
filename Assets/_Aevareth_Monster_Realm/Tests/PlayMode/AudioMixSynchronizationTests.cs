using System.Collections;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class AudioMixSynchronizationTests
    {
        [UnityTest] public IEnumerator SavedResultProtectsBothFeedbackLayersAndLimitedSemanticCuesNeverFallBackToClicks()
        {
            var root=Object.FindAnyObjectByType<AevarethUiRuntime>();Assert.That(root,Is.Not.Null);
            bool hadMute=PlayerPrefs.HasKey(AevarethUiPreferences.MutedKey),hadUi=PlayerPrefs.HasKey(AevarethUiPreferences.UiVolumeKey);
            int mute=PlayerPrefs.GetInt(AevarethUiPreferences.MutedKey);float uiVolume=PlayerPrefs.GetFloat(AevarethUiPreferences.UiVolumeKey);
            var ui=root.GetComponent<AevarethUiAudio>();var sfx=root.GetComponent<NonSkillSfxPlayer>();
            var legacy=root.GetComponentsInChildren<AudioSource>().Single(v=>v.name=="UI Audio Voice");
            try
            {
                root.gameObject.SendMessage("OnApplicationPause",false);root.gameObject.SendMessage("OnApplicationFocus",true);
                AevarethUiPreferences.Muted=false;AevarethUiPreferences.UiVolume=1;
                ui.SetPaused(true);ui.SetPaused(false);legacy.clip=null;sfx.StopAll();
                Assert.That(sfx.Play("sfx_ui_modal_open"),Is.True);
                var paper=root.GetComponentsInChildren<AudioSource>().Single(v=>v.clip!=null&&v.clip.name=="sfx_ui_modal_open");
                float before=paper.volume;
                AevarethUiRuntime.PlayCue("ui_purchase");
                Assert.That(legacy.clip,Is.Not.Null);Assert.That(legacy.volume,Is.LessThan(.5f));
                Assert.That(paper.volume,Is.LessThanOrEqualTo(before*.3f));
                Assert.That(sfx.Play("sfx_ui_tab_switch"),Is.False,"A raw incidental must not mask the result.");
                ui.SetPaused(true);ui.SetPaused(false);legacy.clip=null;
                AevarethUiRuntime.PlayCue("sfx_ui_tab_switch"); // Still protected; this semantic event is intentionally quiet.
                Assert.That(ui.TryPlay("ui_click"),Is.False,"Do not substitute a generic click for a rate-limited semantic cue.");
                Assert.That(legacy.clip,Is.Null);
                Assert.That(root.GetComponentsInChildren<AudioSource>().Length,Is.EqualTo(9));
                yield return null;
            }
            finally
            {
                sfx.StopAll();ui.SetPaused(true);ui.SetPaused(false);
                if(hadMute)PlayerPrefs.SetInt(AevarethUiPreferences.MutedKey,mute);else PlayerPrefs.DeleteKey(AevarethUiPreferences.MutedKey);
                if(hadUi)PlayerPrefs.SetFloat(AevarethUiPreferences.UiVolumeKey,uiVolume);else PlayerPrefs.DeleteKey(AevarethUiPreferences.UiVolumeKey);
                PlayerPrefs.Save();root.gameObject.SendMessage("RefreshAudioPreferences");sfx.RefreshPreferences();
            }
        }
    }
}
