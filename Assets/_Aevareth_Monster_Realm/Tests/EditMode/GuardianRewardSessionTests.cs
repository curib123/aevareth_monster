using System;
using System.IO;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class GuardianRewardSessionTests
    {
        [TestCase(MonsterAcquisitionMethods.GuardianVictory)]
        [TestCase(MonsterAcquisitionMethods.Shop)]
        public void RetiredCompanionStaysInSaveWithoutOccupyingAnActivePartyOrFarmSlot(MonsterAcquisitionMethods method)
        {
            string folder = Path.Combine(Path.GetTempPath(), "aevareth-retired-roster-test", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "world.json");
            var hero = Monster("hero");
            var retired = Monster("old-guardian");
            retired.AcquisitionMethods = method;
            retired.IsRetired = true;
            try
            {
                File.WriteAllText(path, "{\"version\":14,\"activeMonsterId\":\"old-guardian\"," +
                    "\"capturedMonsterIds\":[\"old-guardian\"],\"equippedMonsterIds\":[\"old-guardian\"]," +
                    "\"farmSlots\":[\"old-guardian\",\"\",\"\"]}");
                var session = new WorldSession(path);
                Assert.That(session.LastError, Is.Empty);
                var catalog = new[] { hero, retired };

                Assert.That(session.GetActiveMonster(hero.Id, catalog), Is.SameAs(hero));
                Assert.That(session.GetEquippedMonsters(hero.Id, catalog), Is.EqualTo(new[] { hero }));
                Assert.That(new MonsterCodexIndex(catalog, null, session.Progress, hero.Id).Entries.Count, Is.EqualTo(1));
                Assert.That(session.GetAvailableFarmResidentId(0, catalog), Is.Empty);
                Assert.That(session.Progress.GetFarmMonster(0), Is.EqualTo(retired.Id));
                Assert.That(session.TryAssignFarm(0, hero.Id, hero.Id, catalog), Is.True, session.LastError);
                Assert.That(session.Progress.CapturedMonsterIds, Does.Contain(retired.Id));
                Assert.That(session.Progress.EquippedMonsterIds, Does.Contain(retired.Id));
            }
            finally
            {
                Object.DestroyImmediate(hero); Object.DestroyImmediate(retired);
                Directory.Delete(folder, true);
            }
        }

        [TestCase(MonsterAcquisitionMethods.GuardianVictory)]
        [TestCase(MonsterAcquisitionMethods.Shop)]
        public void SuspendedFightWithRetiredMonsterReturnsToItsUnresolvedNode(MonsterAcquisitionMethods method)
        {
            string folder = Path.Combine(Path.GetTempPath(), "aevareth-retired-guardian-test", Guid.NewGuid().ToString("N"));
            string path = Path.Combine(folder, "world.json");
            var hero = Monster("hero");
            var retired = Monster("old-guardian");
            var replacement = Monster("replacement");
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                var boss = new MapNodeDefinition { Id = "guardian", Trigger = NodeTrigger.Boss, TrainerMonster = retired, AllowReplay = false };
                map.Id = "guardian-test";
                map.GuardianChallengeNodeId = boss.Id;
                map.Nodes = new[] { boss };
                retired.AcquisitionMethods = method;
                var catalog = new[] { hero, retired, replacement };
                var original = new WorldSession(path);
                original.SelectMap(map);
                Assert.That(original.VisitNode(map, boss.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
                original.CreateBattle(hero.Id, catalog, 42);

                boss.TrainerMonster = replacement;
                retired.IsRetired = true;
                var reopened = new WorldSession(path);
                Assert.That(reopened.HasPendingBattle, Is.True);
                Assert.That(reopened.TryClearRemovedRosterBattle(hero.Id, catalog), Is.True, reopened.LastError);
                var continued = new WorldSession(path);
                Assert.That(continued.HasPendingBattle, Is.False);
                Assert.That(continued.Progress.GetCurrentNodeId(map.Id), Is.EqualTo(boss.Id));
                Assert.That(continued.Progress.HasCompleted(map.Id, boss.Id), Is.False);
                Assert.That(continued.VisitNode(map, boss.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(continued.Encounter.Enemy, Is.SameAs(replacement));
            }
            finally
            {
                Object.DestroyImmediate(map); Object.DestroyImmediate(hero);
                Object.DestroyImmediate(retired); Object.DestroyImmediate(replacement);
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        private static MonsterDefinition Monster(string id)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id = id;
            monster.SkillProgression = new[] { BattleSkills.ForElement(monster.Element)[0].Id };
            return monster;
        }
    }
}
