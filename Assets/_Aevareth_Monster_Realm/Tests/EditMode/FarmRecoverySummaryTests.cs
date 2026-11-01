using System;
using System.IO;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class FarmRecoverySummaryTests
    {
        private string _directory, _path;
        private MonsterDefinition _fire, _water;
        private MonsterDefinition[] Catalog => new[] { _fire, _water };

        [SetUp] public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-farm-summary-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _path = Path.Combine(_directory, "world.json");
            _fire = Monster("flampio", MapElement.Fire); _water = Monster("aquafin", MapElement.Water);
        }
        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_fire); Object.DestroyImmediate(_water);
            foreach (string file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }
        private static MonsterDefinition Monster(string id, MapElement element)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id = monster.DisplayName = id; monster.Element = element; monster.MaxHp = 100;
            var native = BattleSkills.ForElement(element);
            var secondary = BattleSkills.ForElement(element == MapElement.Water ? MapElement.Fire : MapElement.Water)[0];
            monster.SkillProgression = new[] { native[0].Id, native[1].Id, native[2].Id, native[3].Id, secondary.Id };
            return monster;
        }
        private object Summary(WorldSession session)
        {
            Type type = typeof(Aevareth.UI.SanctuaryScreen).Assembly.GetType("Aevareth.UI.FarmRecoverySummary");
            Assert.That(type, Is.Not.Null, "The farm needs a read-only recovery summary of HP and learned move uses.");
            return type.GetMethod("Capture", BindingFlags.Public | BindingFlags.Static).Invoke(null,
                new object[] { session.Progress, session.GetOwnedMonsters("flampio", Catalog) });
        }
        private static long Value(object summary, string property) =>
            Convert.ToInt64(summary.GetType().GetProperty(property).GetValue(summary));
        private static string Use(string monster, BattleSkill skill, int spent) =>
            "{\"monsterId\":\"" + monster + "\",\"skillId\":\"" + skill.Id + "\",\"spent\":" + spent + "}";

        [Test] public void CountsInjuriesAndUsesOnceForEachOwnedCompanionWithoutSaving()
        {
            string original = "{\"version\":9,\"capturedMonsterIds\":[\"aquafin\"],\"monsterHealth\":[{\"monsterId\":\"flampio\",\"hp\":5},{\"monsterId\":\"aquafin\",\"hp\":0}],\"skillUses\":[" +
                Use("flampio", BattleSkills.ForElement(MapElement.Fire)[0], 3) + "," +
                Use("aquafin", BattleSkills.ForElement(MapElement.Water)[0], 25) + "]}";
            File.WriteAllText(_path, original); var session = new WorldSession(_path);
            object summary = Summary(session);
            Assert.That(Value(summary, "Companions"), Is.EqualTo(2));
            Assert.That(Value(summary, "NeedingRecovery"), Is.EqualTo(2));
            Assert.That(Value(summary, "MissingHp"), Is.EqualTo(195));
            Assert.That(Value(summary, "MissingUses"), Is.EqualTo(28));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original), "Viewing recovery must not write a save.");
        }
        [Test] public void FullHpStillNeedsRecoveryWhenAMoveIsDepleted()
        {
            File.WriteAllText(_path, "{\"version\":9,\"skillUses\":[" + Use("flampio", BattleSkills.ForElement(MapElement.Fire)[0], 25) + "]}");
            object summary = Summary(new WorldSession(_path));
            Assert.That(Value(summary, "MissingHp"), Is.Zero);
            Assert.That(Value(summary, "MissingUses"), Is.EqualTo(25));
            Assert.That(Value(summary, "NeedingRecovery"), Is.EqualTo(1));
        }
        [Test] public void IncludesUnequippedLearnedMovesButSkipsUnknownFutureRecords()
        {
            string cross = BattleSkills.ForElement(MapElement.Water)[0].Id;
            File.WriteAllText(_path, "{\"version\":9,\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" + MonsterGrowth.ExperienceForLevel(20) + "}],\"learnedSkills\":[{\"monsterId\":\"flampio\",\"skillIds\":[\"" + cross + "\",\"future-move\"]}],\"skillUses\":[" +
                Use("flampio", BattleSkills.ForElement(MapElement.Water)[0], 7) + ",{\"monsterId\":\"flampio\",\"skillId\":\"future-move\",\"spent\":42}]}" );
            var session = new WorldSession(_path); Assert.That(session.LastError, Is.Empty);
            Assert.That(Value(Summary(session), "MissingUses"), Is.EqualTo(7));
        }
        [Test] public void KnownMoveSpentBeyondItsCapacityCountsOnlyRecoverableUses()
        {
            File.WriteAllText(_path, "{\"version\":9,\"skillUses\":[" + Use("flampio", BattleSkills.ForElement(MapElement.Fire)[0], int.MaxValue) + "]}");
            Assert.That(Value(Summary(new WorldSession(_path)), "MissingUses"), Is.EqualTo(25));
        }
        [Test] public void SuccessfulSpringRefillMakesTheRecoverySummaryEmpty()
        {
            File.WriteAllText(_path, "{\"version\":9,\"skillUses\":[" + Use("flampio", BattleSkills.ForElement(MapElement.Fire)[0], 3) + "]}");
            var session = new WorldSession(_path);
            Assert.That(Value(Summary(session), "NeedingRecovery"), Is.EqualTo(1));
            Assert.That(session.TryRecoverCompanions("flampio", Catalog), Is.True);
            object after = Summary(new WorldSession(_path));
            Assert.That(Value(after, "Companions"), Is.EqualTo(1));
            Assert.That(Value(after, "NeedingRecovery"), Is.Zero);
            Assert.That(Value(after, "MissingHp"), Is.Zero); Assert.That(Value(after, "MissingUses"), Is.Zero);
        }
    }
}
