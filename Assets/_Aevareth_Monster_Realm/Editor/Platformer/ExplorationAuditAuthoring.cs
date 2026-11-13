using System;
using System.Linq;
using Aevareth.UI;
using Aevareth.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, narrow, idempotent corrections found by the exploration audit. It changes only what the audit proved wrong in the saved
    /// Verdant scene, never terrain, checkpoints, story data or any other course, and never runs on import, startup or Play Mode entry.
    /// Run it in a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.
    /// </summary>
    public static class ExplorationAuditAuthoring
    {
        private const string VerdantScene = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity";
        private const string TreasureLocation = "treasure-hollow";
        private const string CreatureLocation = "wild-meadow";

        [MenuItem("Tools/Aevareth/Platformer/Apply Exploration Audit Fixes")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run in a closed batch Unity Editor with an isolated AEVARETH_TEST_SESSION.");
            var scene = EditorSceneManager.OpenScene(VerdantScene, OpenSceneMode.Single);
            var view = UnityEngine.Object.FindObjectsByType<PlatformerAdventureView>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single();
            bool changed = false;
            changed |= RemoveDuplicateFoxfireChest(view);
            changed |= ReleaseDefeatedCreature(view);
            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + VerdantScene);
                Debug.Log("EXPLORATION_AUDIT_FIXES_APPLIED");
            }
            else Debug.Log("EXPLORATION_AUDIT_FIXES_ALREADY_APPLIED");
        }

        private static GameObject ActorVisual(PlatformerStoryPresentation presentation, string location)
        {
            var actors = new SerializedObject(presentation).FindProperty("_actors");
            for (int i = 0; i < actors.arraySize; i++)
            {
                var actor = actors.GetArrayElementAtIndex(i);
                if (actor.FindPropertyRelative("LocationId").stringValue == location) return actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject;
            }
            return null;
        }

        /// <summary>
        /// The Foxfire cache has two chests: the original prop (its own artwork and animator) and the chest character every treasure
        /// location of the course got later. The story point opens the second, so the first one is a closed chest that never opens.
        /// Keep the one the point opens and retire the original's artwork.
        /// </summary>
        private static bool RemoveDuplicateFoxfireChest(PlatformerAdventureView view)
        {
            var presentation = view.GetComponent<PlatformerStoryPresentation>() ?? throw new InvalidOperationException("The Verdant story presentation is missing.");
            var visual = ActorVisual(presentation, TreasureLocation) ?? throw new InvalidOperationException("The Verdant treasure character is missing.");
            var kept = visual.GetComponentInChildren<PlatformerTreasureChest>(true) ?? throw new InvalidOperationException("The Verdant treasure character has no chest.");
            var original = view.transform.Find("Foxfire Chest");
            if (original == null) return false;
            var point = original.GetComponent<PlatformerStoryPoint>() ?? throw new InvalidOperationException("The original Foxfire chest lost its story point.");
            var pointFields = new SerializedObject(point);
            bool changed = false;
            if (pointFields.FindProperty("_chest").objectReferenceValue != kept)
            {
                pointFields.FindProperty("_chest").objectReferenceValue = kept;
                pointFields.ApplyModifiedPropertiesWithoutUndo();
                changed = true;
            }
            var orphan = original.GetComponent<PlatformerTreasureChest>();
            if (orphan != null && orphan != kept)
            {
                UnityEngine.Object.DestroyImmediate(orphan);
                changed = true;
            }
            var art = original.Find("Chest Artwork");
            if (art != null)
            {
                foreach (var renderer in art.GetComponents<SpriteRenderer>()) { UnityEngine.Object.DestroyImmediate(renderer); changed = true; }
                foreach (var animator in art.GetComponents<Animator>()) { UnityEngine.Object.DestroyImmediate(animator); changed = true; }
                if (art.gameObject.activeSelf) { art.gameObject.SetActive(false); changed = true; }
            }
            return changed;
        }

        /// <summary>
        /// The Emerald Falls creature was set to stay standing after step three, so a creature that was defeated stayed on screen. A creature
        /// leaves once it was fought; only friendly characters stay.
        /// </summary>
        private static bool ReleaseDefeatedCreature(PlatformerAdventureView view)
        {
            var presentation = view.GetComponent<PlatformerStoryPresentation>();
            var fields = new SerializedObject(presentation);
            var actors = fields.FindProperty("_actors");
            bool changed = false;
            for (int i = 0; i < actors.arraySize; i++)
            {
                var actor = actors.GetArrayElementAtIndex(i);
                if (actor.FindPropertyRelative("LocationId").stringValue != CreatureLocation) continue;
                var stays = actor.FindPropertyRelative("StaysAfterStepId");
                if (stays.stringValue.Length == 0) continue;
                stays.stringValue = string.Empty;
                changed = true;
            }
            if (changed) fields.ApplyModifiedPropertiesWithoutUndo();
            return changed;
        }
    }
}
