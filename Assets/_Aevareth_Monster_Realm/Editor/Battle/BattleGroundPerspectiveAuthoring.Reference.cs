using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    public static partial class BattleGroundPerspectiveAuthoring
    {
        [MenuItem("Tools/Aevareth/Battle/Author Battle World Composition")]
        public static void AuthorReferenceComposition()
        {
            if (!JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Author battle composition in a scoped batch Editor.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string before = File.ReadAllText(ScenePath);
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var data = new SerializedObject(stage);
                data.FindProperty("_referenceComposition").boolValue = true;
                data.FindProperty("_referencePlayerContact").vector2Value = new Vector2(.285f, .19f);
                data.FindProperty("_referenceEnemyContact").vector2Value = new Vector2(.80f, .41f);
                data.FindProperty("_referenceGroundClearance").floatValue = 44f;
                data.FindProperty("_referenceMonsterExtent").floatValue = 540f;
                data.FindProperty("_referenceMonsterMagnification").floatValue = 3f;
                data.FindProperty("_referenceStageOneScale").floatValue = .80f;
                data.FindProperty("_referenceStageTwoScale").floatValue = 1.3f;
                data.FindProperty("_referenceStageThreeScale").floatValue = 1.5f;
                data.FindProperty("_finalFormDisplayScale").floatValue = .7f;
                data.FindProperty("_finalFormBodyFraction").floatValue = .68f;
                data.FindProperty("_finalFormApproachGap").floatValue = 80f;
                data.FindProperty("_directStrikeFarScale").floatValue = .80f;
                data.FindProperty("_referenceShadowScale").vector2Value = new Vector2(1.15f, 1f);
                data.FindProperty("_referenceShadowOpacity").floatValue = 1.35f;
                data.FindProperty("_referencePlayerShadowOffset").vector2Value = new Vector2(-.02f, -.015f);
                data.FindProperty("_referenceEnemyShadowOffset").vector2Value = new Vector2(.01f, -.015f);
                data.FindProperty("_healthPanelWidth").floatValue = 704f;
                data.FindProperty("_healthPanelAspect").floatValue = 5.85f;
                data.FindProperty("_enemyHealthLeadingInset").floatValue = 40f;
                data.FindProperty("_enemyHealthTopInset").floatValue = 58f;
                data.FindProperty("_playerHealthCenterOffset").floatValue = 140f;
                data.FindProperty("_playerHealthWidth").floatValue = 728f;
                data.FindProperty("_playerHealthDeckGap").floatValue = 16f;
                data.FindProperty("_actionY").floatValue = 76f;
                data.FindProperty("_actionDiameter").floatValue = 104f;
                data.FindProperty("_itemOffset").floatValue = -220f;
                data.FindProperty("_switchOffset").floatValue = 0f;
                data.FindProperty("_retreatOffset").floatValue = 220f;
                data.FindProperty("_skillGridY").floatValue = 307f;
                data.FindProperty("_skillCardHeight").floatValue = 144f;
                data.ApplyModifiedPropertiesWithoutUndo();
                var savedObjects = new HashSet<string> { LocalId(stage) };
                var view = new SerializedObject(stage.GetComponent<GildedBattleView>());
                var feedback = (Image)view.FindProperty("_feedbackPlate").objectReferenceValue;
                feedback.gameObject.SetActive(false);
                savedObjects.Add(LocalId(feedback.gameObject));
                BattleHudArtworkAuthoring.ConfigureCommandDeck(stage, savedObjects);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save reference battle composition.");
                MergeLayerBlocks(before, savedObjects, new HashSet<string>());
                Debug.Log("BATTLE_WORLD_COMPOSITION_AUTHORED: saved the stage and command deck artwork.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
