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
        [TestCase("verdant-reach", "tuskroot")]
        [TestCase("tideglass-coast", "tideclaw")]
        [TestCase("emberfall-peaks", "pyrekit")]
        [TestCase("zephyr-heights", "zephmoth")]
        [TestCase("stormforge-reach", "voltalet")]
        [TestCase("frostveil-expanse", "snowlet")]
        [TestCase("dawnspire-sanctuary", "prismwyr")]
        [TestCase("umbral-hollow", "vesperbat")]
        [TestCase("venomfen-marsh", "venslug")]
        [TestCase("astral-reverie", "somni")]
        public void CheckpointedCampaignBossStillResumesWithoutGrantingTheOpponent(string worldId, string bossId)
        {
            string folder = Path.Combine(Path.GetTempPath(), "AevarethGuardianCompatibility", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder); string path = Path.Combine(folder, "world.json");
            var hero = Monster("hero", 72, 1000); var original = Monster(bossId, 1, 1);
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                map.Id = worldId; map.DisplayName = worldId;
                map.Nodes = new[] { new MapNodeDefinition { Id = "guardian", Trigger = NodeTrigger.Boss, Level = 7, TrainerMonster = original, AllowReplay = true } };
                File.WriteAllText(path, "{\"version\":12,\"activeMonsterId\":\"hero\",\"skillSeed\":7,\"inventory\":[]}");
                var catalog = new[] { hero, original };
                var world = new WorldSession(path); world.SelectMap(map);
                Assert.That(world.VisitNode(map, "guardian", 1), Is.EqualTo(NodeVisitResult.Battle));
                world.CreateBattle("hero", catalog, 0);
                var reopened = new WorldSession(path); string before = File.ReadAllText(path);
                Assert.That(reopened.TryResumeItemBattle(new[] { map }, catalog, "hero"), Is.True, reopened.LastError);
                Assert.That(File.ReadAllText(path), Is.EqualTo(before), "Resuming compatibility never rewrites the checkpoint.");
                var resumed = reopened.CreateBattle("hero", catalog, 0);
                Assert.That(resumed.EnemyMonster.Id, Is.EqualTo(bossId));
                Assert.That(reopened.TryBattleAttack(resumed), Is.True, reopened.LastError);
                Assert.That(reopened.Progress.HasCompleted(worldId, "guardian"), Is.True);
                Assert.That(reopened.Progress.CapturedMonsterIds, Does.Not.Contain(bossId));
                Assert.That(reopened.HasNodeEvent(map, map.Nodes[0]), Is.True);
                Assert.That(reopened.VisitNode(map, "guardian", 1), Is.EqualTo(NodeVisitResult.Battle));
                var replay = reopened.CreateBattle("hero", catalog, 0);
                Assert.That(replay.EnemyMonster.Id, Is.EqualTo(bossId));
                Assert.That(reopened.TryBattleAttack(replay), Is.True, reopened.LastError);
                Assert.That(new WorldSession(path).Progress.CapturedMonsterIds, Does.Not.Contain(bossId));
            }
            finally
            {
                Object.DestroyImmediate(map); Object.DestroyImmediate(hero); Object.DestroyImmediate(original);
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
