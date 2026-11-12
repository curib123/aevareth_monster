using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class SuppliedOstTests
    {
        // Home and every elemental field left this set when they were replaced by the calm harp loops
        // and the elemental world loops (see CalmHarpMusicTests and ElementalWorldMusicTests); the
        // ordinary wild-battle recording is the one supplied recording still in the game.
        [Test] public void TheSuppliedWildBattleRecordingKeepsItsExactPayloadAndCorrectGameSlot()
        {
            var expected=new Dictionary<string,string>
            {
                {"bgm_battle_wild","6b1741bc84c3e567b49e8abfcb8fe7ad2856ed787f70568f9e83ef35625fc925"},
            };
            using(var catalog=GameMusicCatalog.Load())
            using(var sha=SHA256.Create())
                foreach(var pair in expected)
                {
                    var cue=catalog.Find(pair.Key);Assert.That(cue,Is.Not.Null);
                    string path="Assets/_Aevareth_Monster_Realm/Resources/"+cue.resource+".ogg";
                    string actual=System.BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();
                    Assert.That(actual,Is.EqualTo(pair.Value),pair.Key+" must use the supplied recording, not a replacement composition.");
                    Assert.That(cue.gain,Is.InRange(.3f,1f),"Level matching attenuates the louder reference tracks.");
                    Assert.That(cue.bpm,Is.GreaterThan(0));Assert.That(cue.beatUnit==4||cue.beatUnit==8,Is.True);
                }
        }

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
