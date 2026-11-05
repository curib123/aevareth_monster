using System;
using System.Linq;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Adds explicit teams to existing Verdant trainers without changing story nodes or rewards.</summary>
    public static partial class VerdantTrainerTeamAuthoring
    {
        private const string MapPath="Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset";
        private sealed class Assignment
        {
            public string Node, Lead;
            public int LeadLevel;
            public string[] Monsters;
            public int[] Levels;
        }
        private static readonly Assignment[] Assignments=
        {
            new Assignment { Node="sentinel", Lead="tuskroot", LeadLevel=10,
                Monsters=new[]{"tuskroot","barkskip"}, Levels=new[]{10,8} },
            new Assignment { Node="rival", Lead="bramblekin", LeadLevel=8,
                Monsters=new[]{"bramblekin","barkskip","leafkit"}, Levels=new[]{8,4,4} },
            new Assignment { Node="root-warden", Lead="mosshellet", LeadLevel=18,
                Monsters=new[]{"mosshellet","bramblekin","tuskroot","barkskip"}, Levels=new[]{18,6,6,6} }
        };

        [MenuItem("Tools/Aevareth/Project/Author Verdant Trainer Teams")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(MapPath);
            if(map==null||map.Id!="verdant-reach"||map.Nodes==null||map.EncounterPool==null)
                throw new InvalidOperationException("The existing Verdant map and native encounter pool are required.");
            var first=map.Nodes.SingleOrDefault(node=>node!=null&&node.Id=="sparring");
            if(first==null||first.Trigger!=NodeTrigger.Trainer||first.TrainerMonster==null||first.TrainerMonster.Id!="barkskip"||
               first.Level!=5||(first.TrainerTeam!=null&&first.TrainerTeam.Length!=0))
                throw new InvalidOperationException("The existing first trainer has changed; inspect the course before authoring teams.");
            var indices=new int[Assignments.Length];
            var definitions=new MonsterDefinition[Assignments.Length][];
            for(int i=0;i<Assignments.Length;i++)
            {
                var assignment=Assignments[i];
                indices[i]=Array.FindIndex(map.Nodes,node=>node!=null&&node.Id==assignment.Node);
                if(indices[i]<0)throw new InvalidOperationException("Missing existing trainer "+assignment.Node);
                var node=map.Nodes[indices[i]];
                if(node.Trigger!=NodeTrigger.Trainer||node.TrainerMonster==null||node.TrainerMonster.Id!=assignment.Lead||
                   node.Level!=assignment.LeadLevel||(node.TrainerTeam!=null&&node.TrainerTeam.Length!=0))
                    throw new InvalidOperationException("The trainer's existing lead, level or team has changed: "+assignment.Node);
                definitions[i]=new MonsterDefinition[assignment.Monsters.Length];
                for(int j=0;j<assignment.Monsters.Length;j++)
                {
                    definitions[i][j]=map.EncounterPool.SingleOrDefault(monster=>monster!=null&&monster.Id==assignment.Monsters[j]);
                    if(definitions[i][j]==null||definitions[i][j].Element!=map.Element)
                        throw new InvalidOperationException("The configured native companion is missing: "+assignment.Monsters[j]);
                }
            }
            var serialized=new SerializedObject(map);
            var nodes=serialized.FindProperty("Nodes");
            for(int i=0;i<Assignments.Length;i++)
            {
                var team=nodes.GetArrayElementAtIndex(indices[i]).FindPropertyRelative("TrainerTeam");
                team.arraySize=definitions[i].Length;
                for(int j=0;j<definitions[i].Length;j++)
                {
                    var member=team.GetArrayElementAtIndex(j);
                    member.FindPropertyRelative("Monster").objectReferenceValue=definitions[i][j];
                    member.FindPropertyRelative("Level").intValue=Assignments[i].Levels[j];
                }
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(map);AssetDatabase.SaveAssetIfDirty(map);
        }

        [MenuItem("Tools/Aevareth/Project/Tune Verdant Trainer Reserves")]
        public static void TuneReserves()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(MapPath);
            if(map==null||map.Id!="verdant-reach"||map.Nodes==null)
                throw new InvalidOperationException("The existing Verdant map is required.");
            // Only the previously authored reserves may be changed; never rewrite a designer's altered team.
            int[][] previousLevels={new[]{8,6,6},new[]{18,14,14,14}};
            var indices=new int[2];
            for(int i=0;i<indices.Length;i++)
            {
                var expected=Assignments[i+1];
                indices[i]=Array.FindIndex(map.Nodes,node=>node!=null&&node.Id==expected.Node);
                if(indices[i]<0)throw new InvalidOperationException("Missing existing trainer "+expected.Node);
                var node=map.Nodes[indices[i]];
                if(node.Trigger!=NodeTrigger.Trainer||node.TrainerMonster==null||node.TrainerMonster.Id!=expected.Lead||
                   node.Level!=expected.LeadLevel||node.TrainerTeam==null||node.TrainerTeam.Length!=expected.Monsters.Length)
                    throw new InvalidOperationException("The trainer's existing lead or team has changed: "+expected.Node);
                for(int j=0;j<expected.Monsters.Length;j++)
                {
                    var member=node.TrainerTeam[j];
                    if(member==null||member.Monster==null||member.Monster.Id!=expected.Monsters[j]||member.Level!=previousLevels[i][j])
                        throw new InvalidOperationException("The trainer's existing team has changed: "+expected.Node+" slot "+(j+1));
                }
            }
            var serialized=new SerializedObject(map);var nodes=serialized.FindProperty("Nodes");
            for(int i=0;i<indices.Length;i++)
            {
                var team=nodes.GetArrayElementAtIndex(indices[i]).FindPropertyRelative("TrainerTeam");
                for(int j=1;j<Assignments[i+1].Levels.Length;j++)
                    team.GetArrayElementAtIndex(j).FindPropertyRelative("Level").intValue=Assignments[i+1].Levels[j];
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(map);AssetDatabase.SaveAssetIfDirty(map);
        }
    }
}
