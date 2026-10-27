using System.Collections;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class GameMasterAudioTests
    {
        [UnityTest] public IEnumerator MasterGateSilencesLegacyAudioWithoutChangingPlaybackOrDuplicatingRoots()
        {
            var root=Object.FindFirstObjectByType<AevarethUiRuntime>();
            Assert.That(root,Is.Not.Null);
            bool hadMute=PlayerPrefs.HasKey(AevarethUiPreferences.MutedKey);
            int mute=PlayerPrefs.GetInt(AevarethUiPreferences.MutedKey);
            float listenerBefore=AudioListener.volume;
            var host=new GameObject("Isolated legacy audio validation");
            var clip=AudioClip.Create("Synthetic legacy voice",48000,1,48000,false);
            try
            {
                root.gameObject.SendMessage("OnApplicationPause",false);
                root.gameObject.SendMessage("OnApplicationFocus",true);
                AevarethUiPreferences.Muted=false;
                float foregroundLevel=AudioListener.volume;
                Assert.That(foregroundLevel,Is.GreaterThan(0));
                var voice=host.AddComponent<AudioSource>();voice.playOnAwake=false;voice.loop=true;voice.clip=clip;voice.volume=.04f;voice.Play();
                yield return null;
                Assert.That(voice.isPlaying,Is.True);
                float position=voice.time;
                AevarethUiPreferences.Muted=true;
                Assert.That(AudioListener.volume,Is.Zero);
                Assert.That(voice.volume,Is.EqualTo(.04f));
                Assert.That(voice.isPlaying,Is.True,"Master silence must preserve the legacy owner's playback timing.");
                new GameObject("Duplicate presentation validation").AddComponent<AevarethUiRuntime>();
                yield return null;
                Assert.That(AudioListener.volume,Is.Zero,"Destroying a rejected singleton must not restore master output.");
                Assert.That(Object.FindObjectsByType<AevarethUiRuntime>().Length,Is.EqualTo(1));
                Assert.That(voice.time,Is.GreaterThanOrEqualTo(position));
                AevarethUiPreferences.Muted=false;Assert.That(AudioListener.volume,Is.EqualTo(foregroundLevel));
                PlayerPrefs.SetInt(AevarethUiPreferences.MutedKey,1);yield return null;
                Assert.That(AudioListener.volume,Is.Zero,"Legacy direct key writes are observed too.");
                AevarethUiPreferences.Muted=false;
                root.gameObject.SendMessage("OnApplicationPause",true);
                root.gameObject.SendMessage("OnApplicationFocus",false);
                root.gameObject.SendMessage("OnApplicationPause",false);
                Assert.That(AudioListener.volume,Is.Zero);
                root.gameObject.SendMessage("OnApplicationFocus",true);
                Assert.That(AudioListener.volume,Is.EqualTo(foregroundLevel));
            }
            finally
            {
                Object.DestroyImmediate(host);Object.DestroyImmediate(clip);
                if(hadMute)PlayerPrefs.SetInt(AevarethUiPreferences.MutedKey,mute);else PlayerPrefs.DeleteKey(AevarethUiPreferences.MutedKey);
                PlayerPrefs.Save();root.gameObject.SendMessage("RefreshAudioPreferences");AudioListener.volume=listenerBefore;
            }
        }
    }
}
