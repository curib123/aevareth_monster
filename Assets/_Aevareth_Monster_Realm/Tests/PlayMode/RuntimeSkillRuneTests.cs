using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.PlayMode
{
    public sealed class RuntimeSkillRuneTests
    {
        [Test] public void ProductionRuneResourceLoadsCompletedSkillsAndLeavesDeferredSupportsOnTheirFallback()
        {
            ValidationSession.RequireSafeStorage();
            var library = Resources.Load<SkillRuneLibrary>("Aevareth/SkillRunes");
            Assert.That(library, Is.Not.Null);
            int count = 0;
            foreach (BattleSkill skill in BattleSkills.All)
            {
                if (skill.Readiness == SkillReadiness.ReadyForVisualProduction)
                {
                    Assert.That(library.Find(skill.Id), Is.Null, skill.Id);
                    continue;
                }
                var sprite = library.Find(skill.Id);
                Assert.That(sprite, Is.Not.Null, skill.Id);
                Assert.That(sprite.name, Is.EqualTo("rune_" + (skill.Id == "grass-leafsplit-volley" ? "grass-leaf-dart" : skill.Id)));
                count++;
            }
            Assert.That(count, Is.EqualTo(BattleSkills.All.Count(skill => skill.Readiness != SkillReadiness.ReadyForVisualProduction)),
                "Every published combat skill has its authored rune or the configured shared art.");
        }
    }
}
