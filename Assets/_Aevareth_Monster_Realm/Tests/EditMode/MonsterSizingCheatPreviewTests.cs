using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterSizingCheatPreviewTests
    {
        private const string Leafkit = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset";

        [Test]
        public void FixtureUnlocksChosenMonsterAndLevelWithoutUsingProductionSave()
        {
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Leafkit);
            Assert.That(monster, Is.Not.Null);
            string folder = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                "Temp", "AevarethCheatSizingTests");
            string path = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".json");
            Directory.CreateDirectory(folder);
            try
            {
                const int level = 80;
                string fixture = MonsterSizingCheatPreview.BuildFixtureJson(monster, level);
                File.WriteAllText(path, fixture);
                var session = new WorldSession(path);
                Assert.That(session.LoadedSaveVersion, Is.EqualTo(WorldSession.CurrentSaveVersion), session.LastError);
                Assert.That(session.Progress.ActiveMonsterId, Is.EqualTo(monster.Id));
                Assert.That(session.Progress.GetMonsterLevel(monster.Id), Is.EqualTo(level));
                Assert.That(session.Progress.CapturedMonsterIds.Contains(monster.Id), Is.True);
                Assert.That(session.Progress.SeenMonsterIds.Contains(monster.Id), Is.True);
                Assert.That(session.Progress.EquippedMonsterIds.Contains(monster.Id), Is.True);
                Assert.That(session.Progress.EquippedMonsterIds.Count, Is.LessThanOrEqualTo(4));
                Assert.That(session.Progress.Coins, Is.EqualTo(100000));
                Assert.That(Path.GetFullPath(path), Is.Not.EqualTo(Path.GetFullPath(
                    Aevareth.Core.JourneySavePaths.WorldPath)));
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Test]
        public void AvailableStagesAreUniqueAndHaveTheCorrectEvolutionSprite()
        {
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Leafkit);
            Assert.That(monster, Is.Not.Null);
            var levels = MonsterSizingCheatPreview.AvailableStageLevels(monster);
            Assert.That(levels.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(levels.First(), Is.EqualTo(1));
            var stages = levels.Select(monster.GetEvolutionStage).ToArray();
            Assert.That(stages.Distinct().Count(), Is.EqualTo(stages.Length));
            foreach (int level in levels)
            {
                Assert.That(level, Is.InRange(1, MonsterGrowth.MaxLevel));
                Assert.That(monster.GetFrontForLevel(level), Is.Not.Null);
            }
        }
    }
}
