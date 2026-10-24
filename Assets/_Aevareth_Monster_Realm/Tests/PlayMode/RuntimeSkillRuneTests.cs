using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.PlayMode
{
    public sealed class RuntimeSkillRuneTests
    {
        [Test] public void ProductionRuneResourceLoadsAllOneHundredTwentyMatchingSpritesOnTheTargetPlayer()
        {
            Assert.That(Application.companyName, Is.EqualTo("CodexValidation"));
            Assert.That(Application.productName, Is.EqualTo("AevarethExplorationValidated"));
            var library = Resources.Load<SkillRuneLibrary>("Aevareth/SkillRunes");
            Assert.That(library, Is.Not.Null);
            int count = 0;
            foreach (BattleSkill skill in BattleSkills.All)
            {
                var sprite = library.Find(skill.Id);
                Assert.That(sprite, Is.Not.Null, skill.Id);
                Assert.That(sprite.name, Is.EqualTo("rune_" + skill.Id));
                count++;
            }
            Assert.That(count, Is.EqualTo(120));
        }
    }
}
