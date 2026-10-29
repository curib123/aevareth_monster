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
        [Test] public void TheTwelvePreferredRecordingsKeepTheirExactPayloadAndCorrectGameSlot()
        {
            var expected=new Dictionary<string,string>
            {
                {"bgm_home_lanternrest","98b47975c471942bb7a537081bde40a6e34d2c38db900339bc74f3c62fc69436"},
                {"bgm_world_verdant_reach","4da12d8a8fde4c798a7f8e6341d15a2a5e7192b1c6dfd8616d585ae5fbaa6fc9"},
                {"bgm_world_emberfall_peaks","cf059096f22448f39f4a3add0aebc59dcc876c672c7a92655b95bf848996912f"},
                {"bgm_world_tideglass_coast","0c33d24596932e66cf09ce6bc91b8e1f6d0761db7a7f36d7fa76f07d0084d639"},
                {"bgm_world_frostveil_expanse","b7ea0e5157890e5ac491ea48cddd8da18ac5e621b4df38225003449a0e1b59c4"},
                {"bgm_world_stormforge_reach","012edbc3df2f3391c7dbd0d86a69f2ecdc43e2ef0c465e95f98f5cc419fd7b45"},
                {"bgm_world_umbral_hollow","7ee7ba2a3c8d3e465cdb8591df24009767e895c4e2633a8f570a61fd077b7920"},
                {"bgm_world_dawnspire_sanctuary","7ef36c4000ca240d3498557ee19114946293784033c2527799f3a3e8f068359d"},
                {"bgm_world_zephyr_heights","2f0b13ba76d5e0f9059eddd3a55500be8eec9bfe53920754802389e4a436c055"},
                {"bgm_world_venomfen_marsh","acb1fa09a2817bc5ecec0f6330496c2588778a1398f4e37ee116220388a07440"},
                {"bgm_world_astral_reverie","8efccb45be3f690c17e29b5a00b8bde4dceff840a7956c2cf2f51e0660f58daf"},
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
