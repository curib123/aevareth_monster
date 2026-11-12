using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Binds Lightning Dash to its own five original cues (tools/audio/lightning-dash.py), replacing the generic element-wide Grass-* clips.
    /// Explicit, scoped and idempotent: only the existing cue references change; the prefab, its timing and every GUID stay as they were.
    /// </summary>
    public static class LightningDashAudioAuthoring
    {
        public const string Folder = "Assets/_Aevareth_Monster_Realm/Audio/Skills/LightningDash/";
        public const string PrefabPath = "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/electric-lightning-dash.prefab";
        public static readonly string[] Phases = { "charge", "release", "impact", "block" };
        public static string Path(string phase) => Folder + "electric-lightning-dash-" + phase + ".wav";

        [MenuItem("Tools/Aevareth/Skills/Author Lightning Dash Original Audio")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes(); CommerceShellBuilder.Guard(allowScopedSession: true);
            var clips = Phases.Concat(new[] { "recovery" }).Select(phase => AssetDatabase.LoadAssetAtPath<AudioClip>(Path(phase)) ??
                throw new InvalidOperationException("Missing Lightning Dash cue " + Path(phase))).ToArray();
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var owner = root.GetComponent<BattleSkillPresentation>() ?? throw new InvalidOperationException("Missing the Lightning Dash presentation.");
                var data = new SerializedObject(owner);
                var cues = data.FindProperty("_cues");
                for (int i = 0; i < Phases.Length; i++) cues.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
                data.FindProperty("_recoveryCue").objectReferenceValue = clips[4];
                data.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(root, PrefabPath) == null) throw new InvalidOperationException("Could not save Lightning Dash.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.LightningDashAudioAuthoring.AuthorBatch</summary>
        public static void AuthorBatch() => Author();
    }
}
