using System;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Connects movement sounds to the existing authored player effect beats.</summary>
    public static class PlatformerMotionAudioAuthoring
    {
        private const string PlayerPath = "Assets/_Aevareth_Monster_Realm/Prefabs/PlatformerPlayer.prefab";

        [MenuItem("Tools/Aevareth/Platformer/Add Motion Audio")]
        public static void AddMotionAudio()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var player = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                if (player.GetComponent<PlatformerMotionAudio>() != null)
                    throw new InvalidOperationException("Movement audio already exists; tune it in the player prefab.");
                var effects = player.GetComponent<PlatformerFootstepEffects>();
                if (effects == null) throw new InvalidOperationException("Author the player footstep dust first.");
                var audio = player.AddComponent<PlatformerMotionAudio>();
                var fields = new SerializedObject(audio);
                fields.FindProperty("_effects").objectReferenceValue = effects;
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(player, PlayerPath) == null)
                    throw new InvalidOperationException("Could not save the player movement audio.");
                AssetDatabase.SaveAssets();
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
        }
    }
}
