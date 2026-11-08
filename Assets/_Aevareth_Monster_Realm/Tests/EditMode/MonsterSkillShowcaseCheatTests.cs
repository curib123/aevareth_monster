using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterSkillShowcaseCheatTests
    {
        [Test]
        public void ThreeEligibleMonstersCoverAllEightAuthoredSkillsWithoutBreakingFourSlotLimit()
        {
            var all = new HashSet<string>(StringComparer.Ordinal);
            for (int slot = 0; slot < MonsterSkillShowcaseCheatData.TestMonsterIds.Length; slot++)
            {
                MonsterDefinition monster = MonsterSkillShowcaseCheatData.LoadMonster(slot);
                BattleSkill[] skills = MonsterSkillShowcaseCheatData.Loadout(slot);
                Assert.That(skills.Length, Is.EqualTo(4));
                foreach (BattleSkill skill in skills)
                {
                    Assert.That(SkillLearning.Eligible(skill, monster,
                        MonsterSkillShowcaseCheatData.TestLevel, MonsterStats.For(monster, MonsterSkillShowcaseCheatData.TestLevel)),
                        Is.True, monster.Id + " cannot use " + skill.Id);
                    all.Add(skill.Id);
                }
                var battle = new BattleState(monster, monster, false, 2407,
                    MonsterSkillShowcaseCheatData.TestLevel, MonsterSkillShowcaseCheatData.TestLevel,
                    equippedSkills: skills);
                Assert.That(battle.Skills.Select(skill => skill.Id).ToArray(),
                    Is.EqualTo(skills.Select(skill => skill.Id).ToArray()));
                for (int i = 0; i < 4; i++)
                    Assert.That(battle.GetSkillUses(i), Is.EqualTo(skills[i].MaxUses),
                        "All completed skills start their test battle with full usage counts.");
            }
            Assert.That(MonsterSkillShowcaseCheatData.CompletedSkillIds.Length, Is.EqualTo(8));
            Assert.That(MonsterSkillShowcaseCheatData.CompletedSkillIds.All(all.Contains), Is.True);
        }

        [Test]
        public void EveryCompletedSkillHasAnAuthoredSequence()
        {
            Assert.That(MonsterSkillShowcaseCheatData.MissingAuthoredSequences(),
                Is.Empty, "The cheat should not advertise an unimplemented skill animation.");
        }

        [Test]
        public void IsolatedShowcaseSaveLoadsThreeEquippedLevelOneHundredCompanions()
        {
            string folder = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                "Temp", "AevarethSkillShowcaseTests");
            string file = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".json");
            Directory.CreateDirectory(folder);
            try
            {
                File.WriteAllText(file, MonsterSkillShowcaseCheatData.BuildFixtureJson());
                var world = new WorldSession(file);
                Assert.That(world.LoadedSaveVersion, Is.EqualTo(14), world.LastError);
                Assert.That(world.Progress.ActiveMonsterId, Is.EqualTo("leafkit"));
                Assert.That(world.Progress.Coins, Is.EqualTo(100000));
                Assert.That(world.Progress.EquippedMonsterIds,
                    Is.EquivalentTo(MonsterSkillShowcaseCheatData.TestMonsterIds));
                for (int slot = 0; slot < MonsterSkillShowcaseCheatData.TestMonsterIds.Length; slot++)
                {
                    MonsterDefinition monster = MonsterSkillShowcaseCheatData.LoadMonster(slot);
                    Assert.That(world.Progress.CapturedMonsterIds.Contains(monster.Id), Is.True);
                    Assert.That(world.Progress.GetMonsterLevel(monster.Id),
                        Is.EqualTo(MonsterSkillShowcaseCheatData.TestLevel));
                    Assert.That(world.Progress.GetEquippedSkills(monster).Select(skill => skill?.Id).ToArray(),
                        Is.EqualTo(MonsterSkillShowcaseCheatData.EquippedLoadouts[slot]));
                }
                Assert.That(Path.GetFullPath(file),
                    Is.Not.EqualTo(Path.GetFullPath(Aevareth.Core.JourneySavePaths.WorldPath)));
            }
            finally
            {
                if (File.Exists(file)) File.Delete(file);
            }
        }
    }
}
