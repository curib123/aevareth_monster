using System;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    public static partial class BattleGroundPerspectiveAuthoring
    {
        [MenuItem("Tools/Aevareth/Battle/Apply Reference Composition Defaults")]
        public static void AuthorReferenceComposition()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string before = File.ReadAllText(ScenePath);
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var data = new SerializedObject(stage);
                Undo.RecordObject(stage, "Apply reference battle composition");
                data.FindProperty("_referenceComposition").boolValue = true;
                data.FindProperty("_referenceBattlefieldAspect").floatValue = 1.1f;
                // 2.5D depth: the near companion stands low in the left foreground and the opponent farther back
                // toward the horizon (79% across, 70% up the field), leaving more negative space between both fighters.
                data.FindProperty("_referencePlayerContact").vector2Value = new Vector2(.30f, .10f);
                data.FindProperty("_referenceEnemyContact").vector2Value = new Vector2(.79f, .70f);
                data.FindProperty("_referenceGroundClearance").floatValue = 72f;
                data.FindProperty("_referenceMonsterExtent").floatValue = 440f;
                data.FindProperty("_directStrikeFarScale").floatValue = BattleStageLayout.DefaultDirectStrikeFarScale;
                data.FindProperty("_referenceShadowScale").vector2Value = new Vector2(1.15f, 1f);
                data.FindProperty("_referenceShadowOpacity").floatValue = 1.35f;
                data.FindProperty("_referencePlayerShadowOffset").vector2Value = new Vector2(-.02f, -.015f);
                data.FindProperty("_referenceEnemyShadowOffset").vector2Value = new Vector2(.01f, -.015f);
                bool missingExtent = !before.Contains("  _referenceMonsterExtent:");
                if (!data.ApplyModifiedProperties() && !missingExtent) { Debug.Log("Reference battle composition defaults already saved."); return; }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save reference battle composition.");
                const string blocks = @"(?ms)^--- !u!114 &-?\d+\r?\n.*?(?=^--- !u!|\z)";
                string saved = File.ReadAllText(ScenePath);
                string stageBlock = Regex.Matches(saved, blocks).Cast<Match>().Single(match => match.Value.Contains("  _elementGroundAnchors:")).Value;
                int replaced = 0;
                string merged = Regex.Replace(before, blocks, match =>
                {
                    if (!match.Value.Contains("  _elementGroundAnchors:")) return match.Value;
                    replaced++; return stageBlock;
                });
                if (replaced != 1) throw new InvalidOperationException("Require one existing battle stage owner.");
                File.WriteAllText(ScenePath, merged, new UTF8Encoding(false));
                AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("REFERENCE_BATTLE_AUTHORED: saved existing stage tuning only; UI, artwork, camera and gameplay owners retained.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
