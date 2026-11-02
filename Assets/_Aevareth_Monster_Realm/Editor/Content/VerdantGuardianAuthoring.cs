using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicitly replaces only Verdant's existing final guardian's monster.</summary>
    public static class VerdantGuardianAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string MapPath = Root + "Data/Adventure/Maps/verdant-reach.asset";
        private const string GuardianPath = Root + "Data/Adventure/Monsters/oakwarden.asset";
        private const string FrontPath = Root + "Art/Monsters/oakwarden/stage_5/front.png";
        private const string BackPath = Root + "Art/Monsters/oakwarden/stage_5/back.png";

        [MenuItem("Tools/Aevareth/Project/Assign Verdant Ancient Guardian")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed, clean batch Editor with an explicit AEVARETH_TEST_SESSION.");
            JourneySavePaths.ResolveDirectory(Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION"));
            if (PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Close Prefab Mode before authoring the Verdant guardian.");

            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(MapPath);
            var guardian = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(GuardianPath);
            if (map == null || guardian == null)
                throw new InvalidOperationException("The existing Verdant map and authored oakwarden definition are required.");
            if (EditorUtility.IsDirty(map) || EditorUtility.IsDirty(guardian))
                throw new InvalidOperationException("Save or preserve outstanding map and guardian asset edits before authoring.");
            var node = Validate(map, guardian);
            if (AssetDatabase.GetAssetPath(guardian.EvolutionFront[4]) != FrontPath ||
                AssetDatabase.GetAssetPath(guardian.EvolutionBack[4]) != BackPath)
                throw new InvalidOperationException("Oakwarden's imported Stage 5 front and back must use its own authored PNG sprites.");
            if (Assign(map, node, guardian)) AssetDatabase.SaveAssetIfDirty(map);
        }

        // Set only the existing trainer reference. Level, route, story gates and rewards remain authored on the node.
        private static bool Assign(MapDefinition map, MapNodeDefinition node, MonsterDefinition guardian)
        {
            if (node.TrainerMonster == guardian) return false;
            var data = new SerializedObject(map);
            var nodes = data.FindProperty("Nodes");
            int index = Array.IndexOf(map.Nodes, node);
            var trainer = index >= 0 && nodes != null && index < nodes.arraySize
                ? nodes.GetArrayElementAtIndex(index).FindPropertyRelative("TrainerMonster") : null;
            if (trainer == null) throw new InvalidOperationException("The existing guardian trainer binding is missing.");
            trainer.objectReferenceValue = guardian;
            data.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }

        // Separated from the asset write so every precondition is checked before modifying the map.
        private static MapNodeDefinition Validate(MapDefinition map, MonsterDefinition guardian)
        {
            if (map == null || map.Id != "verdant-reach" || map.Element != MapElement.Grass || map.Nodes == null)
                throw new InvalidOperationException("The target must be the existing Verdant Reach map.");
            if (guardian == null || guardian.Id != "oakwarden" || guardian.Element != map.Element ||
                guardian.Type != MonsterType.AncientGuardian || guardian.AcquisitionMethods != MonsterAcquisitionMethods.GuardianVictory ||
                guardian.LockedEvolutionStage != 5 || guardian.EncounterLevelOverride != 0 || guardian.AcquiredLevelOverride != 1 ||
                guardian.MaxHp <= 0 || guardian.Attack <= 0 || guardian.Defence < 0 || guardian.CritPercent < 0 || guardian.CritPercent > 100)
                throw new InvalidOperationException("Oakwarden must be a valid, reward-only Ancient Guardian with a permanent Stage 5 form and Level 1 acquisition.");
            if (guardian.EvolutionFront == null || guardian.EvolutionBack == null || guardian.EvolutionFront.Length != 5 ||
                guardian.EvolutionBack.Length != 5 || guardian.EvolutionFront.Any(sprite => sprite == null) ||
                guardian.EvolutionBack.Any(sprite => sprite == null) || guardian.Front == null || guardian.Back == null ||
                guardian.GetFrontForLevel(1) != guardian.EvolutionFront[4] || guardian.GetBackForLevel(1) != guardian.EvolutionBack[4])
                throw new InvalidOperationException("Oakwarden requires all five front and back sprites, including both Stage 5 views.");
            var nodes = map.Nodes.Where(candidate => candidate != null && candidate.Id == "guardian").ToArray();
            if (nodes.Length != 1) throw new InvalidOperationException("Verdant must have exactly one existing guardian node.");
            var node = nodes[0];
            if (node.Trigger != NodeTrigger.Boss || !node.IsStory || node.Level <= 1 || node.Level > MonsterGrowth.MaxLevel ||
                node.TrainerMonster == null || (node.TrainerMonster != guardian && node.TrainerMonster.Type != MonsterType.Common) ||
                (node.TrainerTeam != null && node.TrainerTeam.Length != 0) || node.Legendary ||
                node.PrerequisiteNodeIds == null || node.PrerequisiteNodeIds.Length == 0 ||
                string.IsNullOrEmpty(node.RequiredStoryFlag) || node.AdventureRequiredFlags == null || node.AdventureRequiredFlags.Length == 0)
                throw new InvalidOperationException("The existing balanced guardian, story gates and single-monster encounter must remain configured.");
            if ((map.EncounterPool != null && map.EncounterPool.Contains(guardian)) || map.Nodes.Any(candidate =>
                    candidate != null && candidate.Trigger == NodeTrigger.Wild && candidate.WildPool != null && candidate.WildPool.Contains(guardian)))
                throw new InvalidOperationException("The reward-only guardian must not be configured in an ordinary wild pool.");
            return node;
        }
    }
}
