using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class VerdantTrainerTeamAuthoring
    {
        private sealed class CampaignAssignment
        {
            internal int NodeIndex;
            internal TrainerTeamMember[] Team;
        }

        [MenuItem("Tools/Aevareth/Project/Author Campaign Trainer Teams")]
        public static void AuthorCampaignTeams()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            const string folder = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/";
            var maps = RealmAdventureContent.WorldIds.Select(id =>
                AssetDatabase.LoadAssetAtPath<MapDefinition>(folder + id + ".asset")).ToArray();
            if (maps.Any(map => map == null))
                throw new InvalidOperationException("All ten existing campaign maps are required before trainer authoring.");
            // Preflight every map before applying any changes to saved assets.
            var plans = maps.Select(PlanCampaignTeams).ToArray();
            int changed = 0;
            for (int index = 0; index < maps.Length; index++)
            {
                if (plans[index].Count == 0) continue;
                var serialized = new SerializedObject(maps[index]);
                var nodes = serialized.FindProperty("Nodes");
                foreach (var assignment in plans[index])
                {
                    var team = nodes.GetArrayElementAtIndex(assignment.NodeIndex).FindPropertyRelative("TrainerTeam");
                    team.arraySize = assignment.Team.Length;
                    for (int memberIndex = 0; memberIndex < assignment.Team.Length; memberIndex++)
                    {
                        var member = team.GetArrayElementAtIndex(memberIndex);
                        member.FindPropertyRelative("Monster").objectReferenceValue = assignment.Team[memberIndex].Monster;
                        member.FindPropertyRelative("Level").intValue = assignment.Team[memberIndex].Level;
                    }
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(maps[index]);
                AssetDatabase.SaveAssetIfDirty(maps[index]);
                changed += plans[index].Count;
            }
            Debug.Log("Campaign trainer authoring added teams to " + changed + " existing trainers; configured teams and guardian encounters were preserved.");
        }

        /// <summary>Applies the same preflight to an unsaved map for explicit authoring tests.</summary>
        public static int ConfigureCampaignMap(MapDefinition map)
        {
            if (map != null && EditorUtility.IsPersistent(map))
                throw new InvalidOperationException("Use Author Campaign Trainer Teams to modify saved campaign maps.");
            var plan = PlanCampaignTeams(map);
            foreach (var assignment in plan) map.Nodes[assignment.NodeIndex].TrainerTeam = assignment.Team;
            return plan.Count;
        }

        private static List<CampaignAssignment> PlanCampaignTeams(MapDefinition map)
        {
            if (map == null || !RealmAdventureContent.WorldIds.Contains(map.Id) || map.Nodes == null || map.EncounterPool == null ||
                map.Nodes.Any(node => node == null || string.IsNullOrWhiteSpace(node.Id)) ||
                map.Nodes.Select(node => node.Id).Distinct(StringComparer.Ordinal).Count() != map.Nodes.Length)
                throw new InvalidOperationException("Trainer authoring requires an existing canonical map with unique, intact nodes.");
            var natives = map.EncounterPool.Where(monster => monster != null && monster.Type == MonsterType.Common &&
                    monster.Element == map.Element && !string.IsNullOrWhiteSpace(monster.Id) && monster.MaxHp > 0 && monster.Attack > 0)
                .GroupBy(monster => monster.Id, StringComparer.Ordinal).Select(group => group.First()).ToArray();
            var plan = new List<CampaignAssignment>();
            for (int index = 0; index < map.Nodes.Length; index++)
            {
                var node = map.Nodes[index];
                if (node.Trigger != NodeTrigger.Trainer) continue;
                if (!node.TryGetTrainerTeam(out _, out string error))
                    throw new InvalidOperationException(map.Id + "/" + node.Id + ": " + error);
                // Explicit designer teams, including deliberate single-member teams, retain authority.
                if (node.TrainerTeam != null && node.TrainerTeam.Length != 0) continue;
                int count = node.Level <= 5 ? 1 : node.Level <= 24 ? 2 : node.Level <= 59 ? 3 : 4;
                if (count == 1) continue;
                if (node.Level < 1 || node.Level > MonsterGrowth.MaxLevel)
                    throw new InvalidOperationException("The trainer's original lead level is invalid: " + map.Id + "/" + node.Id);
                int leadIndex = Array.FindIndex(natives, monster => monster.Id == node.TrainerMonster.Id);
                int start = natives.Length == 0 ? 0 : (leadIndex + 1) % natives.Length;
                var reserves = natives.Skip(start).Concat(natives.Take(start))
                    .Where(monster => monster.Id != node.TrainerMonster.Id).Take(count - 1).ToArray();
                if (reserves.Length != count - 1)
                    throw new InvalidOperationException("Not enough distinct native Common reserves for " + map.Id + "/" + node.Id);
                int percent = count == 2 ? 75 : count == 3 ? 65 : 60;
                var team = new TrainerTeamMember[count];
                team[0] = new TrainerTeamMember { Monster = node.TrainerMonster, Level = node.Level };
                for (int slot = 1; slot < count; slot++)
                    team[slot] = new TrainerTeamMember { Monster = reserves[slot - 1], Level = Math.Max(1, node.Level * percent / 100) };
                plan.Add(new CampaignAssignment { NodeIndex = index, Team = team });
            }
            return plan;
        }
    }
}
