using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Production gate for the current eight complete skill presentations.
    /// This tool does not generate fake names, generic replacement art, or
    /// gameplay assets. A future skill is admitted to the catalog only once
    /// its own icon, full presentation, phase audio, and progression are authored.
    /// </summary>
    public static class CompletedSkillBaselineAudit
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public static readonly string[] CompletedIds =
        {
            "grass-leaf-dart", "electric-lightning-dash",
            "grass-grove-focus", "grass-root-aegis",
            "grass-thornbind", "grass-verdant-surge",
            "grass-seed-lance", "water-pressure-needle"
        };

        [MenuItem("Tools/Aevareth/Skills/Validate Eight Completed Skill Baseline")]
        public static void Validate()
        {
            var ids=BattleSkills.All.Select(skill=>skill.Id).ToArray();
            if(!ids.SequenceEqual(CompletedIds))
                throw new InvalidOperationException(
                    "The active skill catalog does not match the eight approved skills.");
            if(ids.Distinct(StringComparer.Ordinal).Count()!=ids.Length)
                throw new InvalidOperationException("Duplicate active skill IDs.");
            string prefabRoot=Root+"Prefabs/Skills/";
            string runeRoot=Root+"Art/UI/Generated/Icons/Skills/";
            string audioRoot=Root+"Audio/Skills/V2/";
            foreach(string id in CompletedIds)
            {
                string prefabPath=prefabRoot+id+".prefab";
                var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(prefabPath);
                var source=BattleSkills.Find(id);
                if(owner==null || source==null || owner.SkillId!=id ||
                    owner.Artwork==null || owner.AuthoredSequence==null ||
                    owner.AuthoredSequence.Sprites.Length==0 ||
                    owner.AuthoredSequence.Sprites.Any(track=>track.Image==null ||
                        track.Frames==null || track.Frames.Length==0 ||
                        track.Frames.Any(sprite=>sprite==null)))
                    throw new InvalidOperationException("Incomplete authored skill: "+id);
                if(AssetDatabase.LoadAssetAtPath<Sprite>(runeRoot+"rune_"+id+".png")==null)
                    throw new InvalidOperationException("Missing real rune icon: "+id);
                if(source.MaxUses<=0 || source.EnergyCost!=0)
                    throw new InvalidOperationException("Broken cast-only combat rules: "+id);
                foreach(string phase in new[]{"charge","release","impact","block","recovery"})
                    if(AssetDatabase.LoadAssetAtPath<AudioClip>(
                        audioRoot+id+"-"+phase+".wav")==null)
                        throw new InvalidOperationException("Missing skill-specific SFX: "+id+" "+phase);
            }
            var prefabs=Directory.GetFiles(prefabRoot,"*.prefab")
                .Select(Path.GetFileNameWithoutExtension)
                .Where(id=>id!="ElectricPassiveIndicator").ToArray();
            if(prefabs.Length!=8 || prefabs.Except(ids).Any())
                throw new InvalidOperationException("An unimplemented skill prefab remains.");
            var icons=Directory.GetFiles(runeRoot,"rune_*.png")
                .Select(Path.GetFileNameWithoutExtension)
                .Select(name=>name.Substring("rune_".Length)).ToArray();
            if(icons.Length!=8 || icons.Except(ids).Any())
                throw new InvalidOperationException("An unimplemented skill icon remains.");
            var clips=Directory.GetFiles(audioRoot,"*.wav").Select(Path.GetFileName).ToArray();
            if(clips.Length!=40 || clips.Any(file=>!CompletedIds.Any(id=>
                new[]{"charge","release","impact","block","recovery"}
                    .Any(phase=>file==id+"-"+phase+".wav"))))
                throw new InvalidOperationException("Skill-specific V2 SFX contains retired audio.");
            string monsterRoot=Root+"Data/Adventure/Monsters/";
            var monsterGuids=AssetDatabase.FindAssets("t:MonsterDefinition",new[]{monsterRoot});
            if(monsterGuids.Length!=80)throw new InvalidOperationException(
                "Expected eighty monster families.");
            foreach(string guid in monsterGuids)
            {
                var monster=AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                    AssetDatabase.GUIDToAssetPath(guid));
                if(monster==null || monster.SkillProgression==null ||
                    monster.SkillProgression.Any(id=>!BattleSkills.IsAvailable(id)))
                    throw new InvalidOperationException(
                        "A monster still learns a retired skill: "+guid);
            }
            Debug.Log("AEVARETH_EIGHT_SKILL_BASELINE_VALID: eight real icons, " +
                "eight authoring prefabs, forty phase audio cues, only supported " +
                "monster progressions, and no unimplemented active skill IDs.");
        }
    }
}
