using System;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Adds the optional Legendary encounter to the existing Verdant course.</summary>
    public static class VerdantSecretEncounterAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string CoursePath = Root + "Prefabs/VerdantCourse.prefab";
        public const string LocationId = "secret-kodorei-canopy";
        public const float PositionX = 232.6f, TriggerHeight = 1f;
        public const float TriggerWidth = .8f, TriggerSizeY = 2.2f;

        [MenuItem("Tools/Aevareth/Story/Author Verdant Hidden Legendary Encounter")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            if (PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Close Prefab Mode before authoring the hidden encounter.");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
            var legendary = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/kodorei.asset");
            if (map == null || map.Id != "verdant-reach" || map.Nodes == null || EditorUtility.IsDirty(map) ||
                Array.Exists(map.Nodes, node => node != null && node.Id == LocationId))
                throw new InvalidOperationException("The Verdant map is dirty, incomplete, or already has the hidden encounter.");
            var milestone = Array.Find(map.Nodes, node => node != null && node.Id == "wild-ruins");
            if (milestone == null || legendary == null || legendary.Id != "kodorei" || legendary.Type != MonsterType.Legendary ||
                legendary.Element != MapElement.Grass || (legendary.AcquisitionMethods & MonsterAcquisitionMethods.SecretEncounter) == 0 ||
                legendary.Front == null || legendary.Back == null || legendary.EvolutionFront == null || legendary.EvolutionFront.Length != MonsterGrowth.MaxEvolutionStage ||
                legendary.EvolutionBack == null || legendary.EvolutionBack.Length != MonsterGrowth.MaxEvolutionStage ||
                Array.Exists(legendary.EvolutionFront, sprite => sprite == null) || Array.Exists(legendary.EvolutionBack, sprite => sprite == null))
                throw new InvalidOperationException("The Verdant milestone and all five Kodorei forms must be registered first.");
            string definitionPath = Root + "Data/Adventure/Monsters/kodorei.asset";
            foreach (string scene in new[] { Root + "Scenes/Home/Home.unity", Root + "Scenes/World Map/World Map.unity" })
                if (Array.IndexOf(AssetDatabase.GetDependencies(scene, true), definitionPath) < 0)
                    throw new InvalidOperationException("Register the Legendary monster in both existing screen catalogs first: " + scene);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(CoursePath) == null)
                throw new InvalidOperationException("The existing Verdant course is missing.");
            var course = PrefabUtility.LoadPrefabContents(CoursePath);
            try
            {
                var view = course.GetComponent<PlatformerAdventureView>();
                var motor = course.GetComponentInChildren<PlatformerMotor>(true);
                var body = motor != null ? motor.GetComponent<Rigidbody2D>() : null;
                var player = motor != null ? motor.GetComponent<CapsuleCollider2D>() : null;
                var respawn = course.GetComponent<PlatformerRespawn>();
                if (view == null || body == null || player == null || respawn == null ||
                    course.transform.Find("Hidden Kodorei Canopy") != null || course.transform.Find("Hidden Kodorei Checkpoint") != null)
                    throw new InvalidOperationException("The existing course is incomplete or already contains the hidden encounter.");
                float ground = float.NaN, halfWidth = player.size.x * .5f;
                foreach (var platform in course.GetComponentsInChildren<BoxCollider2D>(true))
                {
                    if (platform.isTrigger || !platform.name.StartsWith("Platform ", StringComparison.Ordinal)) continue;
                    float center = platform.transform.TransformPoint(platform.offset).x;
                    float half = Mathf.Abs(platform.size.x * platform.transform.lossyScale.x) * .5f;
                    // A battle can return to any position touching the trigger, so
                    // keep the player's entire capsule over ground throughout it.
                    float support = TriggerWidth * .5f + 2f * halfWidth;
                    if (PositionX >= center - half + support && PositionX <= center + half - support)
                    { ground = platform.transform.TransformPoint(platform.offset + Vector2.up * platform.size.y * .5f).y; break; }
                }
                if (float.IsNaN(ground)) throw new InvalidOperationException("The hidden canopy needs existing solid ground.");
                float jump = new SerializedObject(motor).FindProperty("_jumpSpeed").floatValue;
                float gravity = Mathf.Abs(Physics2D.gravity.y * body.gravityScale);
                float standingTop = player.offset.y + player.size.y * .5f + .03f;
                float triggerBottom = TriggerHeight - TriggerSizeY * .5f;
                if (gravity <= 0 || triggerBottom <= standingTop || triggerBottom >= standingTop + jump * jump / (2f * gravity))
                    throw new InvalidOperationException("The hidden canopy is not reachable only by a normal jump.");
                var viewData = new SerializedObject(view);var points = viewData.FindProperty("_storyPoints");
                if (points == null) throw new InvalidOperationException("The course story point list is missing.");
                for (int i = 0; i < points.arraySize; i++)
                {
                    var existing = points.GetArrayElementAtIndex(i).objectReferenceValue as PlatformerStoryPoint;
                    var trigger = existing != null ? existing.GetComponent<BoxCollider2D>() : null;
                    if (trigger == null || Mathf.Abs(existing.transform.position.x - PositionX) <= trigger.size.x * .5f + halfWidth + .15f)
                        throw new InvalidOperationException("The hidden encounter would overlap an existing story trigger.");
                }
                var checkpoint = new GameObject("Hidden Kodorei Checkpoint").transform;
                checkpoint.SetParent(course.transform, false);checkpoint.localPosition = new Vector3(PositionX, ground + .03f, 0f);
                var go = new GameObject("Hidden Kodorei Canopy", typeof(BoxCollider2D), typeof(PlatformerStoryPoint));
                go.transform.SetParent(course.transform, false);go.transform.localPosition = new Vector3(PositionX, ground + TriggerHeight, 0f);
                var collider = go.GetComponent<BoxCollider2D>();collider.isTrigger = true;collider.size = new Vector2(TriggerWidth, TriggerSizeY);
                var point = go.GetComponent<PlatformerStoryPoint>();var pointData = new SerializedObject(point);
                pointData.FindProperty("_player").objectReferenceValue = body;pointData.FindProperty("_respawn").objectReferenceValue = respawn;
                pointData.FindProperty("_checkpoint").objectReferenceValue = checkpoint;pointData.FindProperty("_worldId").stringValue = "verdant-reach";
                pointData.FindProperty("_locationId").stringValue = LocationId;pointData.FindProperty("_onlyWhenAvailable").boolValue = true;
                pointData.ApplyModifiedPropertiesWithoutUndo();
                int index = 0;
                while (index < points.arraySize && ((PlatformerStoryPoint)points.GetArrayElementAtIndex(index).objectReferenceValue).transform.localPosition.x < PositionX) index++;
                points.InsertArrayElementAtIndex(index);points.GetArrayElementAtIndex(index).objectReferenceValue = point;viewData.ApplyModifiedPropertiesWithoutUndo();
                var oldNodes = map.Nodes;var next = new MapNodeDefinition[oldNodes.Length + 1];Array.Copy(oldNodes, next, oldNodes.Length);
                next[oldNodes.Length] = CreateHiddenNode(milestone, legendary);
                try
                {
                    map.Nodes = next;EditorUtility.SetDirty(map);AssetDatabase.SaveAssetIfDirty(map);
                    if (PrefabUtility.SaveAsPrefabAsset(course, CoursePath) == null) throw new InvalidOperationException("Could not save the hidden canopy.");
                }
                catch { map.Nodes = oldNodes;EditorUtility.SetDirty(map);AssetDatabase.SaveAssetIfDirty(map);throw; }
            }
            finally { PrefabUtility.UnloadPrefabContents(course); }
        }

        private static MapNodeDefinition CreateHiddenNode(MapNodeDefinition milestone, MonsterDefinition legendary) =>
            new MapNodeDefinition { Id = LocationId, Title = "Hidden Canopy", Position = milestone.Position,
                FieldPosition = milestone.FieldPosition, Trigger = NodeTrigger.Wild, HideUntilUnlocked = true, AllowReplay = true,
                PrerequisiteNodeIds = new[] { milestone.Id }, WildPool = new[] { legendary }, Level = 1,
                EventId = "verdant-reach/" + LocationId, CaptureResistance = 1.65f, Legendary = true };
    }
}
