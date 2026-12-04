using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Validates the actual published catalog, its authored presentations and production learnsets.
    /// </summary>
    public static partial class CompletedSkillBaselineAudit
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        [MenuItem("Tools/Aevareth/Skills/Validate Published Skill Presentations")]
        public static void Validate()
        {
            var skills = BattleSkills.All;
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(SkillCueImportAuthoring.CatalogPath);
            var runes = Resources.Load<SkillRuneLibrary>("Aevareth/SkillRunes");
            if (catalog == null || runes == null || catalog.Count != skills.Count ||
                skills.Select(skill => skill.Id).Distinct(StringComparer.Ordinal).Count() != skills.Count)
                throw new InvalidOperationException("Published skill IDs, presentation assets and runes must have matching identities.");
            foreach (var skill in skills)
            {
                var owner = catalog.Find(skill.Id);
                if (owner == null || !EditorUtility.IsPersistent(owner) || owner.Artwork == null ||
                    runes.Find(skill.Id) != owner.Artwork || owner.AuthoredSequence == null ||
                    owner.AuthoredSequence.Sprites.Length == 0 || owner.AuthoredSequence.Sprites.Any(track =>
                        track.Image == null || track.Frames == null || track.Frames.Length == 0 || track.Frames.Any(sprite => sprite == null)))
                    throw new InvalidOperationException("Incomplete authored skill presentation or rune: " + skill.Id);
                if (skill.MaxUses <= 0 || skill.EnergyCost != 0)
                    throw new InvalidOperationException("Broken use-count rules: " + skill.Id);
            }
            var cues = SkillCueImportAuthoring.LiveCues();
            string monsterRoot = Root + "Data/Adventure/Monsters/";
            foreach (var family in ElementalWorldContent.ReadProductionMonsters().Where(family => !family.retired))
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(monsterRoot + family.id + ".asset");
                if (monster == null || monster.IsRetired || monster.SkillProgression == null ||
                    monster.SkillProgression.Length == 0 || monster.SkillProgression.Any(id => !BattleSkills.IsAvailable(id)))
                    throw new InvalidOperationException("Invalid production learnset: " + family.id);
            }
            Debug.Log($"AEVARETH_PUBLISHED_SKILLS_VALID skills={skills.Count} cues={cues.Count}");
        }
    }
}
