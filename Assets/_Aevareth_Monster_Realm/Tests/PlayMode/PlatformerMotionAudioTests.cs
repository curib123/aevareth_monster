#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerMotionAudioTests
    {
        [UnityTest]
        public IEnumerator AuthoredMovementCuesUseSharedWorldVoicesAndRespectAudioPreferences()
        {
            var root = Object.FindAnyObjectByType<AevarethUiRuntime>();
            Assert.That(root, Is.Not.Null, "The existing presentation root must supply shared sound voices.");
            var sounds = root.GetComponent<NonSkillSfxPlayer>();
            Assert.That(sounds, Is.Not.Null);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/PlatformerPlayer.prefab");
            Assert.That(prefab, Is.Not.Null);
            var player = Object.Instantiate(prefab);
            bool hadMute = PlayerPrefs.HasKey(AevarethUiPreferences.MutedKey);
            int mute = PlayerPrefs.GetInt(AevarethUiPreferences.MutedKey);
            bool hadWorld = PlayerPrefs.HasKey(AevarethUiPreferences.WorldSfxVolumeKey);
            float world = PlayerPrefs.GetFloat(AevarethUiPreferences.WorldSfxVolumeKey);
            float listener = AudioListener.volume;
            try
            {
                var effects = player.GetComponent<PlatformerFootstepEffects>();
                var audio = player.GetComponent<PlatformerMotionAudio>();
                Assert.That(effects, Is.Not.Null);
                Assert.That(audio, Is.Not.Null);
                var cueField = typeof(PlatformerFootstepEffects).GetField("Cue", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(cueField, Is.Not.Null);
                var listeners = (Action<PlatformerMotionCue>)cueField.GetValue(effects);
                Assert.That(listeners, Is.Not.Null, "The authored audio must subscribe to motion events.");
                var voices = (AudioSource[])typeof(NonSkillSfxPlayer).GetField("_voices", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(sounds);
                Assert.That(voices.Length, Is.EqualTo(NonSkillSfxPlayer.VoiceLimit));
                root.gameObject.SendMessage("OnApplicationPause", false);
                root.gameObject.SendMessage("OnApplicationFocus", true);
                AevarethUiPreferences.Muted = false;
                AevarethUiPreferences.WorldSfxVolume = .5f;
                AudioListener.volume = 0f;

                foreach (var example in new[] {
                    (cue: PlatformerMotionCue.Walk, clip: "sfx_world_step_soft", gain: .36f),
                    (cue: PlatformerMotionCue.Run, clip: "sfx_world_step_soft", gain: .44f),
                    (cue: PlatformerMotionCue.Slide, clip: "sfx_platformer_slide", gain: .42f),
                    (cue: PlatformerMotionCue.Land, clip: "sfx_platformer_land", gain: .48f) })
                {
                    sounds.StopAll();
                    listeners(example.cue);
                    var playing = voices.SingleOrDefault(v => v.clip != null);
                    Assert.That(playing, Is.Not.Null, example.cue + " must reach an existing shared voice.");
                    Assert.That(playing.clip.name, Is.EqualTo(example.clip));
                    Assert.That(playing.volume, Is.EqualTo(example.gain * .5f).Within(.01f));
                }

                sounds.StopAll();
                AevarethUiPreferences.WorldSfxVolume = 0f;
                listeners(PlatformerMotionCue.Walk);
                Assert.That(voices.All(v => v.clip == null), Is.True, "World volume zero silences movement.");
                AevarethUiPreferences.WorldSfxVolume = 1f;
                AevarethUiPreferences.Muted = true;
                listeners(PlatformerMotionCue.Land);
                Assert.That(voices.All(v => v.clip == null), Is.True, "Master mute silences movement.");
                AevarethUiPreferences.Muted = false;
                audio.enabled = false;
                sounds.StopAll();
                Assert.That(cueField.GetValue(effects), Is.Null, "Disabling audio must unsubscribe from motion events.");
            }
            finally
            {
                sounds.StopAll();
                Object.Destroy(player);
                if (hadMute) PlayerPrefs.SetInt(AevarethUiPreferences.MutedKey, mute);
                else PlayerPrefs.DeleteKey(AevarethUiPreferences.MutedKey);
                if (hadWorld) PlayerPrefs.SetFloat(AevarethUiPreferences.WorldSfxVolumeKey, world);
                else PlayerPrefs.DeleteKey(AevarethUiPreferences.WorldSfxVolumeKey);
                PlayerPrefs.Save();
                root.gameObject.SendMessage("RefreshAudioPreferences");
                sounds.RefreshPreferences();
                AudioListener.volume = listener;
            }
            yield return null;
        }
    }
}
#endif
