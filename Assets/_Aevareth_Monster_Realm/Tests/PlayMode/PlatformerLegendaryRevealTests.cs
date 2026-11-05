using System.Collections;
using System.Reflection;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerLegendaryRevealTests
    {
        [UnityTest]
        public IEnumerator RevealUsesWorldSoundVolumeAndGlobalMuteInsteadOfUiVolume()
        {
            Assert.That(JourneySavePaths.IsTestSession, Is.True, "Presentation preferences require a scoped native test session.");
            float oldWorld = AevarethUiPreferences.WorldSfxVolume, oldUi = AevarethUiPreferences.UiVolume;
            bool oldMuted = AevarethUiPreferences.Muted;
            var root = new GameObject("Legendary reveal audio"); root.SetActive(false);
            var audio = root.AddComponent<AudioSource>(); audio.playOnAwake = false;
            var clip = AudioClip.Create("Silent reveal fixture", 2205, 1, 22050, false); audio.clip = clip;
            var reveal = root.AddComponent<PlatformerLegendaryReveal>();
            typeof(PlatformerLegendaryReveal).GetField("_audio", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(reveal, audio);
            try
            {
                AevarethUiPreferences.Muted = false;
                AevarethUiPreferences.UiVolume = 1f;
                AevarethUiPreferences.WorldSfxVolume = 0f;
                root.SetActive(true); reveal.PlayDiscovery();
                Assert.That(audio.volume, Is.Zero, "Turning world sounds off must silence the in-world discovery.");
                root.SetActive(false);
                AevarethUiPreferences.UiVolume = 0f;
                AevarethUiPreferences.WorldSfxVolume = .5f;
                root.SetActive(true); reveal.PlayDiscovery();
                Assert.That(audio.volume, Is.EqualTo(.16f).Within(.001f), "UI volume must not control the world discovery cue.");
                Assert.That(audio.mute, Is.False);
                root.SetActive(false);
                AevarethUiPreferences.Muted = true;
                root.SetActive(true); reveal.PlayDiscovery();
                Assert.That(audio.mute, Is.True);
                yield return null;
            }
            finally
            {
                root.SetActive(false);
                AevarethUiPreferences.WorldSfxVolume = oldWorld; AevarethUiPreferences.UiVolume = oldUi; AevarethUiPreferences.Muted = oldMuted;
                Object.Destroy(root); Object.Destroy(clip);
            }
        }
    }
}
