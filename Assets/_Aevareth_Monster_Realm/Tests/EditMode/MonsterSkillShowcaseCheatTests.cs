using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterSkillShowcaseCheatTests
    {
        [Test]
        public void ThreeLegalFourSkillLoadoutsCoverEightShowcaseSkills()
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
        public void FreshNormalSaveStartsWithVerdantReachUnlocked()
        {
            var first = AssetDatabase.LoadAssetAtPath<MapDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            Assert.That(first, Is.Not.Null);
            Assert.That(first.RequiredWorldId, Is.Empty);
            string folder = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                "Temp", "AevarethSkillShowcaseTests");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".json");
            var fresh = new WorldSession(file);
            Assert.That(fresh.IsWorldUnlocked(first), Is.True,
                "The opening realm must never require a guardian or an installed cheat.");
            Assert.That(fresh.Progress.CurrentMapId, Is.Empty);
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
                Assert.That(world.LoadedSaveVersion, Is.EqualTo(WorldSession.CurrentSaveVersion), world.LastError);
                Assert.That(world.Progress.ActiveMonsterId, Is.EqualTo("leafkit"));
                Assert.That(world.Progress.Coins, Is.EqualTo(100000));
                var maps = AssetDatabase.FindAssets("t:MapDefinition", new[]
                    { "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps" })
                    .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                    .ToArray();
                Assert.That(maps.Length, Is.EqualTo(Aevareth.Editor.PlatformerCourseAudit.WorldIds.Length));
                foreach (var map in maps)
                {
                    Assert.That(world.IsWorldUnlocked(map), Is.True, map.Id + " should be open for testing.");
                    Assert.That(world.Progress.GetCurrentNodeId(map.Id), Is.Not.Empty,
                        map.Id + " needs an existing test-session starting location.");
                }
                Assert.That(world.Progress.CompletedNodes, Is.Empty);
                Assert.That(world.CampaignCompleted, Is.False);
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
