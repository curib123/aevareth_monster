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

        // The fixture monster learns the skill at its progression slot (index x 5); using that level, as the Venom Rupture
        // check does, keeps the wild opponent alive through the cast, so no victory motion runs on the measured clock.
        private static int LearnLevel(BattleSkill skill)
        {
#if UNITY_EDITOR
            var monster = UnityEditor.AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/bramblekin.asset");
            int level = SkillLearning.UnlockLevel(monster, skill);
            Assert.That(level, Is.GreaterThan(0), skill.Id + " is learnable by the fixture monster.");
            return Math.Max(60, level);
#else
            return MonsterGrowth.MaxLevel;
#endif
        }

        [UnityTest]
        public IEnumerator PromotedPipelineAttackCastsOnceAtContactAndRestores([ValueSource(nameof(PromotedPipelineAttacks))] string id)
        {
            var skill = BattleSkills.Find(id);
            yield return NewSkillCastsOnceAtContact(id, skill.MaxUses, skill.Kind == SkillKind.Direct, level: LearnLevel(skill));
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
                yield return NewSkillCastsOnceAtContact(id, skill.MaxUses, false, true, LearnLevel(skill));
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
