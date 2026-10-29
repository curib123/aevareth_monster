using System.Collections.Generic;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class EditorFirstAudioTests
    {
        [Test]
        public void PresentationPrefabHasNineDistinctSerializedVoicesAndNoListener()
        {
            var runtime = Resources.Load<AevarethUiRuntime>(AevarethUiRuntime.PresentationResource);
            Assert.That(runtime, Is.Not.Null, "Run the isolated EditorFirstAudioAuthoring.Author method.");
            Assert.That(runtime.gameObject.activeSelf, Is.True);
            Assert.That(runtime.GetComponentsInChildren<AudioListener>(true), Is.Empty);
            Assert.That(runtime.GetComponentsInChildren<AudioSource>(true).Length, Is.EqualTo(9));
            var refs = new HashSet<AudioSource>();
            var runtimeData = new SerializedObject(runtime);
            Assert.That(runtimeData.FindProperty("_audio").objectReferenceValue, Is.SameAs(runtime.GetComponent<AevarethUiAudio>()));
            Assert.That(runtimeData.FindProperty("_sfx").objectReferenceValue, Is.SameAs(runtime.GetComponent<NonSkillSfxPlayer>()));
            var ui = new SerializedObject(runtime.GetComponent<AevarethUiAudio>());
            var uiVoice = (AudioSource)ui.FindProperty("_voice").objectReferenceValue;
            CheckVoice(runtime, uiVoice, refs, 160);
            Assert.That(ui.FindProperty("_ignoreListenerPause").boolValue, Is.True);
            CheckArray(runtime, runtime.GetComponent<AevarethAudioDirector>(), 2, 128, refs);
            CheckArray(runtime, runtime.GetComponent<NonSkillSfxPlayer>(), NonSkillSfxPlayer.VoiceLimit, 150, refs);
            Assert.That(refs.Count, Is.EqualTo(9));
        }

        [Test]
        public void RepeatedConfigureRetainsAuthoredSourcesAndTuning()
        {
            var prefab = Resources.Load<AevarethUiRuntime>(AevarethUiRuntime.PresentationResource);
            Assert.That(prefab, Is.Not.Null);
            var host = Object.Instantiate(prefab.gameObject);
            try
            {
                var voices = host.GetComponentsInChildren<AudioSource>(true);
                foreach (var source in voices) source.dopplerLevel = .37f;
                var ui = host.GetComponent<AevarethUiAudio>();
                var sfx = host.GetComponent<NonSkillSfxPlayer>();
                for (int i = 0; i < 3; i++) { ui.Configure(AevarethUiRuntime.ResolveTheme()); sfx.Configure(); }
                var uiData = new SerializedObject(ui);
                var uiVoice = (AudioSource)uiData.FindProperty("_voice").objectReferenceValue;
                Assert.That(uiVoice.ignoreListenerPause, Is.True, "Bind Unity's nonserialized source policy at Configure.");
                CollectionAssert.AreEquivalent(voices, host.GetComponentsInChildren<AudioSource>(true));
                foreach (var source in voices) Assert.That(source.dopplerLevel, Is.EqualTo(.37f));
            }
            finally { Object.DestroyImmediate(host); }
        }

        private static void CheckArray(AevarethUiRuntime root, Object owner, int count, int priority, HashSet<AudioSource> refs)
        {
            Assert.That(owner, Is.Not.Null);
            var array = new SerializedObject(owner).FindProperty("_voices");
            Assert.That(array.arraySize, Is.EqualTo(count));
            for (int i = 0; i < count; i++) CheckVoice(root, (AudioSource)array.GetArrayElementAtIndex(i).objectReferenceValue, refs, priority);
        }
        private static void CheckVoice(AevarethUiRuntime root, AudioSource voice, HashSet<AudioSource> refs, int priority)
        {
            Assert.That(voice, Is.Not.Null);
            Assert.That(voice.transform.IsChildOf(root.transform), Is.True);
            Assert.That(refs.Add(voice), Is.True, "Voice ownership must be distinct.");
            Assert.That(voice.playOnAwake, Is.False); Assert.That(voice.loop, Is.False);
            Assert.That(voice.spatialBlend, Is.Zero); Assert.That(voice.priority, Is.EqualTo(priority));
        }
    }
}
