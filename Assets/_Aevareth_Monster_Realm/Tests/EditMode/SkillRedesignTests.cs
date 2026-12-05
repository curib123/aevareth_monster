using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillRedesignTests
    {
        private MonsterDefinition _monster;
        private string _directory;
        [SetUp] public void SetUp()
        {
            _monster = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset"));
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-skill-redesign-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
        }
        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_monster);
            foreach (string file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }
        [Test] public void PublishedLearnsetsAndAuthoredOpeningAttacksCoverEveryCompanion()
        {
            Assert.That(BattleSkills.All.Select(skill => skill.Id), Is.Unique);
            foreach (MapElement element in Elements.All)
            {
                var skills = BattleSkills.NativeLearnset(element);
                Assert.That(skills.Select(skill => skill.Id),
                    Is.EquivalentTo(BattleSkills.All.Where(skill => skill.Element == element).Select(skill => skill.Id)), element.ToString());
                Assert.That(BattleSkills.ForElement(element),
                    Is.EqualTo(skills.Where(skill => skill.DealsDamage).Take(4)), element.ToString());
                if (element != MapElement.Hybrid)
                {
                    Assert.That(BattleSkills.ForElement(element), Is.Not.Empty, element.ToString());
                    Assert.That(skills.Select(skill => skill.Role).Distinct().Count(), Is.GreaterThanOrEqualTo(2), element.ToString());
                }
            }

            foreach (var monster in ElementalLearnsetTests.LoadPublishedMonsters())
            {
                var opening = SkillLearning.Progression(monster)[0];
                Assert.That(opening.DealsDamage, Is.True, monster.Id);
                Assert.That(opening.Element, Is.EqualTo(ElementalLearnsetTests.EstablishedOpeningElement(monster)), monster.Id);
                Assert.That(SkillLearning.UnlockLevel(monster, opening), Is.EqualTo(1), monster.Id);
            }
        }
        [Test] public void NewCompanionsStartWithOneMoveConsistentAcrossJourneys()
        {
            var combinations = new HashSet<string>();
            for (int i = 0; i < 32; i++)
            {
                var progress = new WorldSession().Progress;
                var known = progress.GetKnownSkillIds(_monster);
                var moves = progress.GetEquippedSkills(_monster).Where(s => s != null).ToArray();
                Assert.That(known.Count, Is.EqualTo(1));
                Assert.That(moves.Length, Is.EqualTo(1));
                Assert.That(known, Does.Contain(moves[0].Id));
                combinations.Add(string.Join(",", moves.Select(s => s.Id)));
                Assert.That(progress.GetEquippedSkills(_monster).Where(s => s != null).Select(s => s.Id), Is.EqualTo(moves.Select(s => s.Id)));
            }
            Assert.That(combinations.Count, Is.EqualTo(1));
        }
        [Test] public void NewJourneyLoadoutSurvivesSaveAndReloadWithoutChangingSharedDefinitions()
        {
            string path = Path.Combine(_directory, "world.json");
            var session = new WorldSession(path);
            var before = session.Progress.GetEquippedSkills(_monster).Where(s => s != null).Select(s => s.Id).ToArray();
            Assert.That(session.Save(), Is.True);
            Assert.That(new WorldSession(path).Progress.GetEquippedSkills(_monster).Where(s => s != null).Select(s => s.Id), Is.EqualTo(before));
            Assert.That(_monster.Id, Is.EqualTo("leafkit"));
        }
        [Test] public void LegacyJourneyKeepsUnknownMoveRecordsButUsesAuthoredUnlocks()
        {
            string path = Path.Combine(_directory, "legacy.json");
            string document = "{\"version\":9,\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":64780}]," +
                "\"learnedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[\"future-skill\"]}]}";
            File.WriteAllText(path, document);
            var session = new WorldSession(path);
            Assert.That(session.LastError, Is.Empty);
            int level = session.Progress.GetMonsterLevel(_monster.Id);
            var authored = _monster.SkillProgression.Where((id, index) => _monster.SkillUnlockLevels[index] <= level);
            Assert.That(session.Progress.GetKnownSkillIds(_monster), Is.EqualTo(authored));
            Assert.That(File.ReadAllText(path), Is.EqualTo(document));
            Assert.That(session.Save(), Is.True);
            Assert.That(File.ReadAllText(path), Does.Contain("future-skill"));
            Assert.That(new WorldSession(path).Progress.GetKnownSkillIds(_monster), Does.Not.Contain("future-skill"));
        }
        [Test] public void ChangingBaseStatsNeverRerollsAnAlreadyPersistedStartingLoadout()
        {
            _monster.Attack = 1; _monster.Defence = 0;
            string path = Path.Combine(_directory, "persisted.json");
            var session = new WorldSession(path);
            Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True);
            var before = session.Progress.GetKnownSkillIds(_monster).ToArray();
            _monster.Attack = 40; _monster.Defence = 40;
            Assert.That(session.Progress.GetKnownSkillIds(_monster), Is.EquivalentTo(before));
            Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True);
            Assert.That(new WorldSession(path).Progress.GetKnownSkillIds(_monster), Is.EquivalentTo(before));
        }
        [Test] public void FailedInitializationKeepsTheOriginalSeedAndAssignmentsForRetry()
        {
            string path = Path.Combine(_directory, "blocked.json");
            Directory.CreateDirectory(path);
            var session = new WorldSession(path);
            var before = session.Progress;
            var expected = before.GetEquippedSkills(_monster).Where(s => s != null).Select(s => s.Id).ToArray();
            Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.False);
            Assert.That(session.Progress, Is.SameAs(before));
            Directory.Delete(path);
            Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True);
            Assert.That(new WorldSession(path).Progress.GetEquippedSkills(_monster).Where(s => s != null).Select(s => s.Id), Is.EqualTo(expected));
            string saved = File.ReadAllText(path);
            Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True);
            Assert.That(File.ReadAllText(path), Is.EqualTo(saved));
        }
        [Test] public void PiercingIgnoresHalfDefenceAndDrainRestoresHealthAtImpact()
        {
            _monster.Passive = PassiveKind.None;
            var enemy = Object.Instantiate(_monster);
            try
            {
                enemy.Id = enemy.DisplayName = "defender"; enemy.MaxHp = 10000; enemy.Defence = 20; enemy.Attack = 1; enemy.CritPercent = 0;
                _monster.SkillProgression[0] = "grass-seed-lance";
                var pierce = new BattleState(_monster, enemy, false, 1, 1, 1, null,
                    new MonsterStats(1000, 32, 0, 0), new[] { BattleSkills.Find("grass-seed-lance") });
                Assert.That(pierce.PreviewSkillDamage(0), Is.EqualTo(27));
                Assert.That(pierce.TryUseSkill(0), Is.True);
                Assert.That(pierce.LastPlayerDamage, Is.EqualTo(27));
                _monster.SkillProgression[0] = "dark-moonclaw-rend";
                var drain = new BattleState(_monster, enemy, false, 1, 1, 1, 200,
                    new MonsterStats(1000, 100, 0, 0), new[] { BattleSkills.Find("dark-moonclaw-rend") });
                Assert.That(drain.TryUseSkill(0), Is.True);
                int healed = drain.LastPlayerDamage / 5;
                Assert.That(healed, Is.GreaterThan(0));
                Assert.That(drain.LastPlayerHealing, Is.EqualTo(healed));
                Assert.That(drain.PlayerHpAfterPlayerAction, Is.EqualTo(200 + healed));
            }
            finally { Object.DestroyImmediate(enemy); }
        }
        [Test] public void SunderReducesDefenceTemporarilyAndRequirementsCannotBeBypassedAtBattleEntry()
        {
            var enemy = Object.Instantiate(_monster);
            try
            {
                enemy.Id = "defender"; enemy.MaxHp = 10000; enemy.Defence = 100; enemy.Attack = 1;
                var skill = BattleSkills.Find("metal-anneal-crack");
                Assert.That(skill.DealsDamage && skill.AppliesDebuff, Is.True);
                _monster.SkillProgression[4] = skill.Id;
                _monster.SkillUnlockLevels[4] = skill.UnlockLevel;
                BattleState Cast(int seed)
                {
                    var battle = new BattleState(_monster, enemy, false, seed, skill.UnlockLevel, 1, null,
                        new MonsterStats(1000, 32, 0, 0), new[] { skill });
                    Assert.That(battle.TryUseSkill(0), Is.True);
                    Assert.That(battle.LastPlayerDamage, Is.GreaterThan(0));
                    return battle;
                }
                var sunder = Enumerable.Range(1, 32).Select(Cast)
                    .First(battle => battle.GetStatusHits(true, StatusKind.Sunder) > 0);
                Assert.That(sunder.EnemyDefence, Is.EqualTo(80));
                Assert.That(sunder.GetStatusHits(true, StatusKind.Sunder), Is.GreaterThan(0));
                for (int i = 0; i < skill.DurationHits; i++) sunder.Attack(false);
                Assert.That(sunder.EnemyDefence, Is.EqualTo(100));
                Assert.Throws<ArgumentException>(() => new BattleState(_monster, enemy, false, 1, 1, 1, null,
                    new MonsterStats(1000, 1, 0, 0), new[] { skill }));
            }
            finally { Object.DestroyImmediate(enemy); }
        }
    }
}
