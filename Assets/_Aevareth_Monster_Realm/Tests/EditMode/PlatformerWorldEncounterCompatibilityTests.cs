using System;
using System.IO;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerWorldEncounterCompatibilityTests
    {
        [TestCase("verdant-reach", "tuskroot", "oakwarden")]
        [TestCase("tideglass-coast", "tideclaw", "abysswarden")]
        [TestCase("emberfall-peaks", "pyrekit", "emberwarden")]
        [TestCase("zephyr-heights", "zephmoth", "galewarden")]
        [TestCase("stormforge-reach", "voltalet", "stormwarden")]
        [TestCase("frostveil-expanse", "snowlet", "glacierwarden")]
        [TestCase("dawnspire-sanctuary", "prismwyr", "dawnwarden")]
        [TestCase("umbral-hollow", "vesperbat", "duskwarden")]
        [TestCase("venomfen-marsh", "venslug", "thornwarden")]
        [TestCase("astral-reverie", "somni", "mindwarden")]
        public void CheckpointedOriginalGuardianResumesThenCanonicalGuardianRemainsEarnable(string worldId, string oldId, string guardianId)
        {
            string folder = Path.Combine(Path.GetTempPath(), "AevarethGuardianCompatibility", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder); string path = Path.Combine(folder, "world.json");
            var hero = Monster("hero", 72, 1000); var original = Monster(oldId, 1, 1); var guardian = Monster(guardianId, 1, 1);
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                guardian.Type = MonsterType.AncientGuardian; guardian.AcquisitionMethods = MonsterAcquisitionMethods.GuardianVictory;
                guardian.LockedEvolutionStage = 3;
                map.Id = worldId; map.DisplayName = worldId;
                map.Nodes = new[] { new MapNodeDefinition { Id = "guardian", Trigger = NodeTrigger.Boss, Level = 7, TrainerMonster = original, AllowReplay = true } };
                File.WriteAllText(path, "{\"version\":12,\"activeMonsterId\":\"hero\",\"skillSeed\":7,\"inventory\":[]}");
                var catalog = new[] { hero, original, guardian };
                var world = new WorldSession(path); world.SelectMap(map);
                Assert.That(world.VisitNode(map, "guardian", 1), Is.EqualTo(NodeVisitResult.Battle));
                world.CreateBattle("hero", catalog, 0);
                map.Nodes[0].TrainerMonster = guardian;
                var reopened = new WorldSession(path); string before = File.ReadAllText(path);
                Assert.That(reopened.TryResumeItemBattle(new[] { map }, catalog, "hero"), Is.True, reopened.LastError);
                Assert.That(File.ReadAllText(path), Is.EqualTo(before), "Resuming compatibility never rewrites the checkpoint.");
                var resumed = reopened.CreateBattle("hero", catalog, 0);
                Assert.That(resumed.EnemyMonster.Id, Is.EqualTo(oldId));
                Assert.That(reopened.TryBattleAttack(resumed), Is.True, reopened.LastError);
                Assert.That(reopened.Progress.HasCompleted(worldId, "guardian"), Is.True);
                Assert.That(reopened.Progress.CapturedMonsterIds, Does.Not.Contain(guardianId));
                Assert.That(reopened.HasNodeEvent(map, map.Nodes[0]), Is.True);
                Assert.That(reopened.VisitNode(map, "guardian", 1), Is.EqualTo(NodeVisitResult.Battle));
                var canonical = reopened.CreateBattle("hero", catalog, 0);
                Assert.That(canonical.EnemyMonster.Id, Is.EqualTo(guardianId));
                Assert.That(reopened.TryBattleAttack(canonical), Is.True, reopened.LastError);
                Assert.That(new WorldSession(path).Progress.CapturedMonsterIds, Does.Contain(guardianId));
                Assert.That(new WorldSession(path).Progress.GetMonsterLevel(guardianId), Is.EqualTo(1));
            }
            finally
            {
                Object.DestroyImmediate(map); Object.DestroyImmediate(hero); Object.DestroyImmediate(original); Object.DestroyImmediate(guardian);
                string allowed = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "AevarethGuardianCompatibility")) + Path.DirectorySeparatorChar;
                Assert.That(Path.GetFullPath(folder).StartsWith(allowed, StringComparison.OrdinalIgnoreCase), Is.True);
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        private static MonsterDefinition Monster(string id, int hp, int attack)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id = id; monster.DisplayName = id; monster.MaxHp = hp; monster.Attack = attack; monster.Defence = 0;
            monster.SkillProgression = new[] { BattleSkills.ForElement(monster.Element)[0].Id };
            return monster;
        }
    }
}
