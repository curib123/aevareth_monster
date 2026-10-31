using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator MedievalAudioNativeHomeSettingsPreserveBedSavesAndBoundedVoices()
        {
            using (var preferences = new MedievalAudioPreferenceScope())
            {
                yield return LoadScene(HomePath);
                var presentation = MedievalPresentationRoot();
                MedievalForeground(presentation);
                var director = presentation.GetComponent<AevarethAudioDirector>();
                var sfx = presentation.GetComponent<NonSkillSfxPlayer>();
                Assert.That(Object.FindObjectsByType<AevarethAudioDirector>().Length, Is.EqualTo(1));
                Assert.That(Object.FindObjectsByType<NonSkillSfxPlayer>().Length, Is.EqualTo(1));
                Assert.That(Object.FindObjectsByType<AevarethUiAudio>().Length, Is.EqualTo(1));
                Assert.That(presentation.GetComponentsInChildren<AudioListener>(true), Is.Empty);
                Assert.That(presentation.GetComponentsInChildren<AudioSource>(true).Length, Is.EqualTo(9));
                yield return MedievalWaitForMusic(director, "bgm_home_lanternrest");
                // Let the normal opening fade and Home initialization settle before the read-only baseline.
                yield return new WaitForSecondsRealtime(1.7f);
                var source = MedievalMusicVoice(director, "bgm_home_lanternrest");
                var clip = source.clip;
                Assert.That(source.loop, Is.True);
                Assert.That(clip.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
                Assert.That(source.isPlaying, Is.True, "The imported stream must actually start in the foreground fixture.");
                byte[] world = File.ReadAllBytes(WorldPath), profile = File.ReadAllBytes(ProfilePath);
                float time = source.time, started = Time.realtimeSinceStartup;

                for (int i = 0; i < 100; i++) director.RequestCue("bgm_home_lanternrest");
                yield return Click(VisibleGildedSettingsButton());
                var host = SceneComponent<CommerceHost>();
                Assert.That(host.IsOpen, Is.True);
                MedievalAssertSameBed(director, source, clip, "bgm_home_lanternrest", time, started);
                var music = CurrentVisibleUi<Slider>("Music Volume Slider");
                var ui = CurrentVisibleUi<Slider>("UI Volume Slider");
                var worldSfx = CurrentVisibleUi<Slider>("World SFX Volume Slider");
                Assert.That(music.value, Is.EqualTo(.5f).Within(.001f));
                ui.value = .2f;
                Assert.That(AevarethUiPreferences.MusicVolume, Is.EqualTo(.5f));
                Assert.That(AevarethUiPreferences.WorldSfxVolume, Is.EqualTo(.75f));
                music.value = .4f;
                Assert.That(AevarethUiPreferences.UiVolume, Is.EqualTo(.2f));
                Assert.That(AevarethUiPreferences.WorldSfxVolume, Is.EqualTo(.75f));
                worldSfx.value = .3f;
                Assert.That(AevarethUiPreferences.MusicVolume, Is.EqualTo(.4f));
                Assert.That(AevarethUiPreferences.UiVolume, Is.EqualTo(.2f));
                Assert.That(AevarethUiPreferences.WorldSfxVolume, Is.EqualTo(.3f));
                yield return Click(CurrentVisibleUi<Button>("Close Settings"));
                yield return WaitFor(() => !host.IsOpen && !SceneComponent<HomeScreen>().IsCollectionOpen,
                    "Native settings close restores the Home presenter.");
                MedievalAssertSameBed(director, source, clip, "bgm_home_lanternrest", time, started);

                for (int i = 0; i < 100; i++) AevarethUiRuntime.PlayCue("sfx_ui_page_turn");
                Assert.That(sfx.GetComponentsInChildren<AudioSource>(true).Length, Is.EqualTo(9),
                    "The SFX component shares the persistent root with the two music voices and old UI voice.");
                Assert.That(presentation.GetComponentsInChildren<AudioSource>(true).Count(v => v.name.StartsWith("Non-Skill SFX Voice ", StringComparison.Ordinal)),
                    Is.EqualTo(NonSkillSfxPlayer.VoiceLimit));
                Assert.That(sfx.Play("sfx_missing_native_validation_cue"), Is.False);
                AevarethUiRuntime.PlayCue("ui_notification");
                AevarethUiPreferences.Muted = true;
                foreach (var voice in presentation.GetComponentsInChildren<AudioSource>(true))
                    Assert.That(voice.volume <= .00001f || !voice.isPlaying, Is.True, voice.name + " must silence immediately.");
                Assert.That(AevarethUiPreferences.MusicVolume, Is.EqualTo(.4f));
                Assert.That(AevarethUiPreferences.UiVolume, Is.EqualTo(.2f));
                Assert.That(AevarethUiPreferences.WorldSfxVolume, Is.EqualTo(.3f));
                Assert.That(File.ReadAllBytes(WorldPath), Is.EqualTo(world));
                Assert.That(File.ReadAllBytes(ProfilePath), Is.EqualTo(profile));
            }
        }

        [UnityTest]
        public IEnumerator MedievalAudioNativeAtlasLockedInspectionAndFieldModalsKeepAuthoritativeBeds()
        {
            using (var preferences = new MedievalAudioPreferenceScope())
            {
                yield return LoadScene(MapPath);
                var presentation = MedievalPresentationRoot();
                MedievalForeground(presentation);
                var director = presentation.GetComponent<AevarethAudioDirector>();
                var screen = CurrentMapScreen();
                yield return MedievalWaitForMusic(director, "bgm_atlas_ten_seals");
                Assert.That(screen.IsWorldSelectionOpen, Is.True);
                var maps = WorldMaps();
                var locked = maps[1];
                Assert.That(AppRoot.Instance.World.IsWorldUnlocked(locked), Is.False);
                byte[] atlasWorld = File.ReadAllBytes(WorldPath), profile = File.ReadAllBytes(ProfilePath);
                yield return Hover(FindButton("WorldNode_" + locked.Id));
                yield return Click(FindButton("WorldNode_" + locked.Id));
                Assert.That(screen.IsPlatformerOpen || screen.IsSelectingWorld, Is.False);
                Assert.That(director.RequestedCueId, Is.EqualTo("bgm_atlas_ten_seals"));
                Assert.That(director.CurrentCueId, Is.EqualTo("bgm_atlas_ten_seals"));
                Assert.That(File.ReadAllBytes(WorldPath), Is.EqualTo(atlasWorld));

                yield return EnterWorld("verdant-reach");
                yield return MedievalWaitForMusic(director, "bgm_world_verdant_reach");
                yield return new WaitForSecondsRealtime(1.7f);
                Assert.That(screen.IsPlatformerOpen, Is.True);
                Assert.That(AppRoot.Instance.World.Progress.CurrentMapId, Is.EqualTo("verdant-reach"));
                var source = MedievalMusicVoice(director, "bgm_world_verdant_reach");
                var clip = source.clip;
                Assert.That(clip.loadType, Is.EqualTo(AudioClipLoadType.Streaming));
                // Existing field visibility/discovery commits are part of entry, before this passive baseline.
                byte[] fieldWorld = File.ReadAllBytes(WorldPath);
                float time = source.time, started = Time.realtimeSinceStartup;
                screen.ShowMapDetails();
                yield return null;
                Assert.That(SceneComponent<RealmAdventureHost>().IsOpen, Is.True);
                MedievalAssertSameBed(director, source, clip, "bgm_world_verdant_reach", time, started);
                yield return Click(ActiveCommerceButton("Close Realm Panel"));
                yield return WaitFor(() => !screen.IsModalOpen, "Closing Journal restores field input after its close guard.");
                yield return OpenJourneyWorldSelection();
                yield return MedievalWaitForMusic(director, "bgm_atlas_ten_seals");
                source=MedievalMusicVoice(director,"bgm_atlas_ten_seals");clip=source.clip;time=source.time;started=Time.realtimeSinceStartup;
                yield return Click(VisibleGildedSettingsButton());
                Assert.That(SceneComponent<CommerceHost>().IsOpen, Is.True);
                MedievalAssertSameBed(director, source, clip, "bgm_atlas_ten_seals", time, started);
                yield return Click(CurrentVisibleUi<Button>("Close Settings"));
                yield return WaitFor(() => !screen.IsModalOpen, "Closing shared settings restores atlas input.");
                MedievalAssertSameBed(director, source, clip, "bgm_atlas_ten_seals", time, started);
                Assert.That(File.ReadAllBytes(WorldPath), Is.EqualTo(fieldWorld));
                Assert.That(File.ReadAllBytes(ProfilePath), Is.EqualTo(profile));
            }
        }

        private static AevarethUiRuntime MedievalPresentationRoot()
        {
            var roots = Object.FindObjectsByType<AevarethUiRuntime>();
            Assert.That(roots.Length, Is.EqualTo(1), "The existing presentation root is the sole audio owner.");
            return roots[0];
        }

        private static void MedievalForeground(AevarethUiRuntime presentation)
        {
            presentation.gameObject.SendMessage("OnApplicationPause", false, SendMessageOptions.DontRequireReceiver);
            presentation.gameObject.SendMessage("OnApplicationFocus", true, SendMessageOptions.DontRequireReceiver);
        }

        private static IEnumerator MedievalWaitForMusic(AevarethAudioDirector director, string cue)
        {
            yield return WaitFor(() => director.CurrentCueId == cue &&
                director.GetComponentsInChildren<AudioSource>(true).Any(source => source.clip != null && source.clip.name == cue),
                "The actual imported stream should become the active cue: " + cue);
        }

        private static AudioSource MedievalMusicVoice(AevarethAudioDirector director, string cue) =>
            director.GetComponentsInChildren<AudioSource>(true).Single(source => source.clip != null && source.clip.name == cue);

        private static void MedievalAssertSameBed(AevarethAudioDirector director, AudioSource source, AudioClip clip,
            string cue, float before, float started)
        {
            Assert.That(director.RequestedCueId, Is.EqualTo(cue));
            Assert.That(director.CurrentCueId, Is.EqualTo(cue));
            Assert.That(source.clip, Is.SameAs(clip), "Modal presentation must retain the imported clip and voice.");
            float advance = source.time - before;
            if (advance < 0f) advance += clip.length;
            Assert.That(advance, Is.LessThanOrEqualTo(Time.realtimeSinceStartup - started + .5f),
                "The playhead must advance naturally, including a possible loop boundary, without restarting.");
        }

        private sealed class MedievalAudioPreferenceScope : IDisposable
        {
            private readonly string[] _keys = { AevarethUiPreferences.MutedKey, AevarethUiPreferences.MusicVolumeKey,
                AevarethUiPreferences.UiVolumeKey, AevarethUiPreferences.WorldSfxVolumeKey };
            private readonly bool[] _existed = new bool[4];
            private readonly float[] _values = new float[4];
            public MedievalAudioPreferenceScope()
            {
                for (int i = 0; i < _keys.Length; i++)
                { _existed[i] = PlayerPrefs.HasKey(_keys[i]); _values[i] = i == 0 ? PlayerPrefs.GetInt(_keys[i]) : PlayerPrefs.GetFloat(_keys[i]); }
                AevarethUiPreferences.Muted = false; AevarethUiPreferences.MusicVolume = .5f;
                AevarethUiPreferences.UiVolume = .65f; AevarethUiPreferences.WorldSfxVolume = .75f;
            }
            public void Dispose()
            {
                for (int i = 0; i < _keys.Length; i++)
                {
                    if (!_existed[i]) PlayerPrefs.DeleteKey(_keys[i]);
                    else if (i == 0) PlayerPrefs.SetInt(_keys[i], (int)_values[i]);
                    else PlayerPrefs.SetFloat(_keys[i], _values[i]);
                }
                PlayerPrefs.Save();
                foreach (var director in Object.FindObjectsByType<AevarethAudioDirector>()) director.RefreshPreferences();
                foreach (var sfx in Object.FindObjectsByType<NonSkillSfxPlayer>()) sfx.RefreshPreferences();
                foreach (var ui in Object.FindObjectsByType<AevarethUiAudio>()) ui.RefreshPreferences();
            }
        }
    }
}
