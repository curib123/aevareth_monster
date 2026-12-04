using System;
using System.Linq;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Editor-first authoring for the eight completed prototype skills.</summary>
    public static class MonsterSkillProgressionAuthoring
    {
        public static string[] For(MonsterDefinition monster)
        {
            if(monster==null)throw new ArgumentNullException(nameof(monster));
            var ids=BattleSkills.All.Where(skill=>!skill.IsDivineSignature).Select(skill=>skill.Id).ToArray();
            if(monster.Element==MapElement.Water)
            {
                string water=ids[7];
                Array.Copy(ids,0,ids,1,7);
                ids[0]=water;
            }
            return ids;
        }

        [MenuItem("Tools/Aevareth/Project/Author Monster Skill Progressions")]
        [MenuItem("Tools/Aevareth/Skills/Apply Eight-Skill Prototype Progressions")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var guids=AssetDatabase.FindAssets("t:MonsterDefinition",
                new[]{"Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters"});
            if(guids.Length!=80)throw new InvalidOperationException("Expected 80 monster families.");
            foreach(string guid in guids)
            {
                var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if(monster==null)throw new InvalidOperationException("Missing monster asset.");
                var selected=For(monster);
                if(selected.Length!=8 || selected.Distinct().Count()!=8 ||
                    selected.Any(id=>!BattleSkills.IsAvailable(id)))
                    throw new InvalidOperationException("Invalid eight-skill progression.");
                if(monster.SkillProgression.SequenceEqual(selected))continue;
                Undo.RecordObject(monster,"Apply Eight Authored Skills");
                monster.SkillProgression=selected;
                EditorUtility.SetDirty(monster);
            }
            AssetDatabase.SaveAssets();
        }
    }
}
