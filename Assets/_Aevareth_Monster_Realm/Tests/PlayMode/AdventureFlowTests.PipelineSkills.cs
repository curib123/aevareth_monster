using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    /// <summary>
    /// Live checks for every promoted code-ready pipeline skill (docs/skill-production-pipeline.md), so promoting a skill needs
    /// no new test code: an interrupted cast spends nothing and restores every pose, a full cast commits exactly one hit at the
    /// contact marker, a ranged caster never travels and a direct one does, and reduced motion keeps arena and poses still.
    /// </summary>
    public sealed partial class AdventureFlowTests
    {
        private static IEnumerable<string> PromotedPipelineAttacks() =>
            BattleSkillPipeline.Promoted.Where(id => BattleSkills.Find(id)?.DealsDamage == true);

        // The fixture is the monster that learns the skill earliest (usually one of its own element, by the elemental learnsets;
        // Bramblekin wins ties), casting at exactly that learn level: a stronger caster can knock the wild opponent out mid-cast,
        // and the victory motion would then run on the measured clock.
        private static (string monster, int level) Fixture(BattleSkill skill)
        {
#if UNITY_EDITOR
            const string folder = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters";
            var monsters = UnityEditor.AssetDatabase.FindAssets("t:MonsterDefinition", new[] { folder })
                .Select(guid => UnityEditor.AssetDatabase.LoadAssetAtPath<MonsterDefinition>(UnityEditor.AssetDatabase.GUIDToAssetPath(guid)))
                .Where(m => m != null).OrderBy(m => m.Id, StringComparer.Ordinal).ToArray();
            var monster = monsters.Where(m => SkillLearning.UnlockLevel(m, skill) > 0)
                .OrderBy(m => SkillLearning.UnlockLevel(m, skill)).ThenBy(m => m.Id == "bramblekin" ? 0 : 1).First();
            return (monster.Id, SkillLearning.UnlockLevel(monster, skill));
#else
            return ("bramblekin", MonsterGrowth.MaxLevel);
#endif
        }

        [UnityTest]
        public IEnumerator PromotedPipelineAttackCastsOnceAtContactAndRestores([ValueSource(nameof(PromotedPipelineAttacks))] string id)
        {
            var skill = BattleSkills.Find(id);
            var fixture = Fixture(skill);
            yield return NewSkillCastsOnceAtContact(id, skill.MaxUses, skill.Kind == SkillKind.Direct, level: fixture.level, monsterId: fixture.monster);
        }

        [UnityTest]
        public IEnumerator PromotedPipelineAttackKeepsReducedMotionAndFlashStill([ValueSource(nameof(PromotedPipelineAttacks))] string id)
        {
            var skill = BattleSkills.Find(id);
            string key = AevarethUiPreferences.ReducedFlashKey;
            bool had = PlayerPrefs.HasKey(key);
            int value = PlayerPrefs.GetInt(key);
            bool motion = AevarethUiPreferences.ReducedMotion;
            try
            {
                PlayerPrefs.SetInt(key, 1);
                AevarethUiPreferences.ReducedMotion = true;
                // Reduced motion keeps every pose still, so no skill travels here (Direct travel is checked by the test above).
                var fixture = Fixture(skill);
                yield return NewSkillCastsOnceAtContact(id, skill.MaxUses, false, true, fixture.level, fixture.monster);
            }
            finally
            {
                AevarethUiPreferences.ReducedMotion = motion;
                if (had) PlayerPrefs.SetInt(key, value); else PlayerPrefs.DeleteKey(key);
            }
        }

        [UnityTest]
        public IEnumerator PromotedPipelineSkillsLiveCastsRenderFromBothSides()
        {
            if (BattleSkillPipeline.Promoted.Count == 0) Assert.Ignore("No pipeline skill is promoted yet.");
            yield return CaptureLiveSkillCasts(BattleSkillPipeline.Promoted.ToArray(), true, MapElement.Grass, true, stillTolerance: 10f);
        }
    }
}
