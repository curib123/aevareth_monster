using System;
using System.IO;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit additive authoring of the persistent presentation audio island.</summary>
    public static class EditorFirstAudioAuthoring
    {
        public const string PrefabPath = "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/PresentationRuntime.prefab";
        public static void Author()
        {
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, "..")).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode ||
                !string.Equals(project, Path.GetFullPath("C:/AevarethCleanupValidation-20261029"), StringComparison.OrdinalIgnoreCase) ||
                PlayerSettings.companyName != "CodexValidation" || PlayerSettings.productName != "AevarethExplorationValidated")
                throw new InvalidOperationException("Author only in the prescribed disposable validation project and save identity.");
            // Existing authored voice tuning is deliberately retained across repeated author runs.
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null) return;
            var root = new GameObject("Aevareth UI Presentation");
            root.SetActive(false);
            try
            {
                var runtime = root.AddComponent<AevarethUiRuntime>();
                var ui = root.AddComponent<AevarethUiAudio>();
                var sfx = root.AddComponent<NonSkillSfxPlayer>();
                var music = root.AddComponent<AevarethAudioDirector>();
                Set(runtime, "_audio", ui); Set(runtime, "_sfx", sfx);
                Set(ui, "_theme", Resources.Load<AevarethUiTheme>(AevarethUiRuntime.ThemeResource));
                var uiVoice = Voice(root, "UI Audio Voice", 160);
                uiVoice.ignoreListenerPause = true;
                Set(ui, "_voice", uiVoice);
                var musicVoices = new AudioSource[2];
                for (int i = 0; i < 2; i++)
                {
                    musicVoices[i] = Voice(root, i == 0 ? "Music A" : "Music B", 128);
                    musicVoices[i].volume = 0f;
                    // Preserve the original music source default (doppler 1); this is a 2D voice.
                    musicVoices[i].dopplerLevel = 1f;
                }
                SetArray(music, "_voices", musicVoices);
                var sfxVoices = new AudioSource[NonSkillSfxPlayer.VoiceLimit];
                for (int i = 0; i < sfxVoices.Length; i++) sfxVoices[i] = Voice(root, "Non-Skill SFX Voice " + (i + 1), 150);
                SetArray(sfx, "_voices", sfxVoices);
                root.SetActive(true);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssets();
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static AudioSource Voice(GameObject root, string name, int priority)
        {
            var child = new GameObject(name);
            child.transform.SetParent(root.transform, false);
            var voice = child.AddComponent<AudioSource>();
            voice.playOnAwake = false; voice.loop = false; voice.spatialBlend = 0f;
            voice.dopplerLevel = 0f; voice.priority = priority;
            return voice;
        }
        private static void Set(UnityEngine.Object owner, string field, UnityEngine.Object value)
        {
            var data = new SerializedObject(owner);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void SetArray(UnityEngine.Object owner, string field, AudioSource[] values)
        {
            var data = new SerializedObject(owner); var array = data.FindProperty(field);
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
