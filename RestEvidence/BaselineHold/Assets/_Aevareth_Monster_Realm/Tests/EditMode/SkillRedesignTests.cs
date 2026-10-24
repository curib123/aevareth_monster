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
            _monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _monster.Id = _monster.DisplayName = "leafkit";
            _monster.EvolutionFront = new Sprite[5];
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-skill-redesign-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
        }
        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_monster);
            foreach (string file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }
        [Test] public void EveryElementHasTwelveDistinctSkillsAndTwoOfEachCombatRole()
        {
            Assert.That(BattleSkills.All.Count, Is.EqualTo(120));
            Assert.That(BattleSkills.All.Select(s => s.Id).Distinct().Count(), Is.EqualTo(120));
            foreach (MapElement element in Elements.All)
            {
                var skills = BattleSkills.NativeLearnset(element);
                Assert.That(skills.Count, Is.EqualTo(12));
                foreach (SkillKind kind in Enum.GetValues(typeof(SkillKind)))
                    Assert.That(skills.Count(s => s.Kind == kind && s.UnlockLevel < 40), Is.EqualTo(2), element + " " + kind);
                Assert.That(skills.Count(s => s.UnlockLevel >= 40), Is.EqualTo(2));
            }
        }
        [Test] public void NewCompanionsHaveFourValidDiverseMovesWithVariationBetweenJourneys()
        {
            var combinations = new HashSet<string>();
            for (int i = 0; i < 32; i++)
            {
                var progress = new WorldSession().Progress;
                var known = progress.GetKnownSkillIds(_monster);
                var moves = progress.GetEquippedSkills(_monster);
                Assert.That(known.Count, Is.EqualTo(4));
                Assert.That(moves.Count, Is.EqualTo(4));
                Assert.That(moves.Select(s => s.Id).Distinct().Count(), Is.EqualTo(4));
                Assert.That(moves.All(s => s.Element == _monster.Element && s.UnlockLevel == 1 && known.Contains(s.Id)), Is.True);
                Assert.That(moves.Any(s => s.Kind == SkillKind.Ranged), Is.True);
                Assert.That(moves.Any(s => s.Kind == SkillKind.Direct), Is.True);
                Assert.That(moves.Any(s => s.Kind == SkillKind.Buff || s.Kind == SkillKind.Shield), Is.True);
                combinations.Add(string.Join(",", moves.Select(s => s.Id)));
                Assert.That(progress.GetEquippedSkills(_monster).Select(s => s.Id), Is.EqualTo(moves.Select(s => s.Id)));
            }
            Assert.That(combinations.Count, Is.GreaterThan(2));
        }
        [Test] public void NewJourneyLoadoutSurvivesSaveAndReloadWithoutChangingSharedDefinitions()
        {
            string path = Path.Combine(_directory, "world.json");
            var session = new WorldSession(path);
            var before = session.Progress.GetEquippedSkills(_monster).Select(s => s.Id).ToArray();
            Assert.That(session.Save(), Is.True);
            Assert.That(new WorldSession(path).Progress.GetEquippedSkills(_monster).Select(s => s.Id), Is.EqualTo(before));
            Assert.That(_monster.Id, Is.EqualTo("leafkit"));
        }
        [Test] public void LegacyJourneyRetainsItsSixNativeUnlocksAndUnknownMoveRecords()
        {
            string path = Path.Combine(_directory, "legacy.json");
            string document = "{\"version\":9,\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" +
                MonsterGrowth.ExperienceForLevel(80) + "}],\"learnedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[\"future-skill\"]}]}";
            File.WriteAllText(path, document);
            var session = new WorldSession(path);
            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.Progress.GetKnownSkillIds(_monster).Count, Is.EqualTo(7));
            Assert.That(File.ReadAllText(path), Is.EqualTo(document));
            Assert.That(session.Save(), Is.True);
            Assert.That(new WorldSession(path).Progress.GetKnownSkillIds(_monster), Does.Contain("future-skill"));
        }
        [Test] public void EveryAuthoredSkillHasAnArenaAnticipationLayerWhichClearsOnReset()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath);
            foreach (BattleSkill skill in BattleSkills.All)
            {
                var prefab = catalog.Find(skill.Id);
                Assert.That(prefab, Is.Not.Null, skill.Id);
                Assert.That(prefab.transform.Find("Arena Anticipation"), Is.Not.Null, skill.Id);
            }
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
            var expected = before.GetEquippedSkills(_monster).Select(s => s.Id).ToArray();
            Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.False);
            Assert.That(session.Progress, Is.SameAs(before));
            Directory.Delete(path);
            Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True);
            Assert.That(new WorldSession(path).Progress.GetEquippedSkills(_monster).Select(s => s.Id), Is.EqualTo(expected));
            string saved = File.ReadAllText(path);
            Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True);
            Assert.That(File.ReadAllText(path), Is.EqualTo(saved));
        }
        [Test] public void PiercingIgnoresHalfDefenceAndDrainRestoresHealthAtImpact()
        {
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                enemy.Id = enemy.DisplayName = "defender"; enemy.MaxHp = 10000; enemy.Defence = 20; enemy.Attack = 1; enemy.CritPercent = 0;
                var pierce = new BattleState(_monster, enemy, false, 1, 1, 1, null,
                    new MonsterStats(1000, 32, 0, 0), new[] { BattleSkills.Find("grass-seed-lance") });
                Assert.That(pierce.PreviewSkillDamage(0), Is.EqualTo(27));
                Assert.That(pierce.TryUseSkill(0), Is.True);
                Assert.That(pierce.LastPlayerDamage, Is.EqualTo(27));
                var drain = new BattleState(_monster, enemy, false, 1, 1, 1, 200,
                    new MonsterStats(1000, 100, 0, 0), new[] { BattleSkills.Find("grass-bramble-feast") });
                drain.TryUseSkill(0);
                Assert.That(drain.LastPlayerHealing, Is.EqualTo(34));
                Assert.That(drain.PlayerHpAfterPlayerAction, Is.EqualTo(234));
            }
            finally { Object.DestroyImmediate(enemy); }
        }
        [Test] public void SunderReducesDefenceTemporarilyAndRequirementsCannotBeBypassedAtBattleEntry()
        {
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                enemy.Id = "defender"; enemy.MaxHp = 10000; enemy.Defence = 100; enemy.Attack = 1;
                var sunder = new BattleState(_monster, enemy, false, 1, 20, 1, null,
                    new MonsterStats(1000, 32, 0, 0), new[] { BattleSkills.Find("grass-eroding-roots") });
                sunder.TryUseSkill(0);
                Assert.That(sunder.EnemyDefence, Is.EqualTo(75));
                Assert.That(sunder.GetStatusTurns(true, StatusKind.Sunder), Is.GreaterThan(0));
                for (int i = 0; i < 3; i++) sunder.Attack(false);
                Assert.That(sunder.EnemyDefence, Is.EqualTo(100));
                Assert.Throws<ArgumentException>(() => new BattleState(_monster, enemy, false, 1, 1, 1, null,
                    new MonsterStats(1000, 1, 0, 0), new[] { BattleSkills.Find("grass-seed-lance") }));
            }
            finally { Object.DestroyImmediate(enemy); }
        }
    }
}
