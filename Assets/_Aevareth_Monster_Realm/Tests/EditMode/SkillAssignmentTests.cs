using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillAssignmentTests
    {
        private MonsterDefinition _monster;
        private string _directory, _path;
        [SetUp] public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-assignment-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _path = Path.Combine(_directory, "world.json");
            _monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _monster.Id = _monster.DisplayName = "leafkit"; _monster.EvolutionFront = new Sprite[5];
        }
        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_monster);
            foreach (string file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }
        [Test] public void AllElementsAndProgressionBoundariesRespectRequirementsAndNeverDuplicateAssignments()
        {
            foreach (MapElement element in Elements.All)
            foreach (int level in new[] { 1, 9, 10, 19, 20, 39, 40, 79, 80, 100 })
            for (int seed = 1; seed <= 32; seed++)
            {
                _monster.Element = element;
                var stats = MonsterStats.For(_monster, level);
                var selected = SkillLearning.Generate(_monster, level, stats, seed);
                Assert.That(selected.Count, Is.InRange(4, 8));
                Assert.That(selected.Select(s => s.Id).Distinct().Count(), Is.EqualTo(selected.Count));
                foreach (var skill in selected)
                {
                    Assert.That(skill.Element, Is.EqualTo(element));
                    Assert.That(skill.UnlockLevel, Is.LessThanOrEqualTo(level));
                    Assert.That(skill.MinimumOffence, Is.LessThanOrEqualTo(stats.Offence));
                    Assert.That(skill.MinimumDefence, Is.LessThanOrEqualTo(stats.Defence));
                }
                if (level < 40) Assert.That(selected.Any(s => s.Role == SkillRole.Ultimate), Is.False);
                Assert.That(selected.Any(s => s.Kind == SkillKind.Direct), Is.True);
                Assert.That(selected.Any(s => s.Kind == SkillKind.Ranged), Is.True);
            }
        }
        [Test] public void ProgressionAddsMovesAtExistingMilestonesWithoutReplacingTheFourStartingChoices()
        {
            string[] first = null;
            int[] levels = { 1, 10, 20, 40, 80 };
            for (int i = 0; i < levels.Length; i++)
            {
                File.WriteAllText(_path, "{\"version\":10,\"skillSeed\":12345,\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" +
                    MonsterGrowth.ExperienceForLevel(levels[i]) + "}]}" );
                var session = new WorldSession(_path);
                Assert.That(session.LastError, Is.Empty);
                var known = session.Progress.GetKnownSkillIds(_monster);
                Assert.That(known.Count, Is.EqualTo(4 + i));
                var equipped = session.Progress.GetEquippedSkills(_monster).Select(s => s.Id).ToArray();
                if (first == null) first = equipped;
                else Assert.That(equipped, Is.EqualTo(first));
                Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True);
                Assert.That(new WorldSession(_path).Progress.GetKnownSkillIds(_monster), Is.EquivalentTo(known));
            }
        }
        [Test] public void ManualLearningPreservesExistingTrainingAndLockedOrStatIncompatibleMovesNeverWrite()
        {
            var session = new WorldSession(_path);
            Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True);
            string original = File.ReadAllText(_path);
            Assert.That(session.TryLearnSkill(_monster.Id, "grass-worldroot-rupture", _monster.Id, new[] { _monster }), Is.False);
            _monster.Attack = 1;
            Assert.That(session.TryLearnSkill(_monster.Id, "grass-seed-lance", _monster.Id, new[] { _monster }), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
            _monster.Attack = 12;
            foreach (var skill in BattleSkills.All.Where(s => s.UnlockLevel == 1))
                session.TryLearnSkill(_monster.Id, skill.Id, _monster.Id, new[] { _monster });
            Assert.That(session.Progress.GetKnownSkillIds(_monster).Count, Is.EqualTo(80));
            var unlearned = BattleSkills.Find("grass-worldroot-rupture");
            original = File.ReadAllText(_path);
            Assert.That(session.TryLearnSkill(_monster.Id, unlearned.Id, _monster.Id, new[] { _monster }), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }
        [Test] public void ExplicitTrainingCannotBlockLaterAutomaticDebuffsAndUltimates()
        {
            var session = new WorldSession(_path);
            Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True);
            var equipped = session.Progress.GetEquippedSkills(_monster).Select(s => s.Id).ToArray();
            foreach (var skill in BattleSkills.All.Where(s => s.UnlockLevel == 1))
                session.TryLearnSkill(_monster.Id, skill.Id, _monster.Id, new[] { _monster });
            Assert.That(session.Progress.GetKnownSkillIds(_monster).Count, Is.GreaterThanOrEqualTo(12));
            string original = File.ReadAllText(_path);
            string leveled = original.Replace("\"monsterExperience\": []", "\"monsterExperience\": [{\"monsterId\":\"leafkit\",\"experience\":" +
                MonsterGrowth.ExperienceForLevel(40) + "}]");
            Assert.That(leveled, Is.Not.EqualTo(original));
            File.WriteAllText(_path, leveled);
            var progressed = new WorldSession(_path);
            Assert.That(progressed.LastError, Is.Empty);
            Assert.That(progressed.Progress.GetKnownSkillIds(_monster), Does.Contain("grass-thornbind"));
            Assert.That(progressed.Progress.GetKnownSkillIds(_monster), Does.Contain("grass-verdant-surge"));
            Assert.That(progressed.Progress.GetEquippedSkills(_monster).Select(s => s.Id), Is.EqualTo(equipped));
            Assert.That(progressed.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True);
            Assert.That(new WorldSession(_path).Progress.GetKnownSkillIds(_monster), Does.Contain("grass-verdant-surge"));
        }

        [Test] public void CapturesKeepTheEncounterSeedAndLearnedMovesThroughReload()
        {
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                enemy.Id = enemy.DisplayName = "aquafin"; enemy.Element = MapElement.Water;
                enemy.MaxHp = 60; enemy.Attack = 12; enemy.CritPercent = 0;
                _monster.MaxHp = 100000;
                map.Id = "test-world"; map.EncounterPool = new[] { enemy };
                map.Nodes = new[] { new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild,Level=80 } };
                File.WriteAllText(_path,"{\"version\":13,\"skillSeed\":12345,\"inventory\":[{\"itemId\":\"prism-water\",\"count\":100}]}");
                var session = new WorldSession(_path);
                Assert.That(session.VisitNode(map, "wild", 7), Is.EqualTo(NodeVisitResult.Battle));
                var battle = session.CreateBattle(_monster.Id, new[] { _monster, enemy }, 7);
                string[] expected = battle.EnemySkills.Select(s => s.Id).ToArray();
                string[] learned=SkillLearning.Generate(enemy,battle.EnemyLevel,MonsterStats.For(enemy,battle.EnemyLevel),battle.EnemySkillSeed).Select(s=>s.Id).ToArray();
                var products=CommerceCatalog.CreateDefaults();
                try{for(int i=0;i<100&&!battle.IsOver;i++)Assert.That(session.TryUseBattleItem(battle,products.PrismFor(MapElement.Water),"capture-"+i),Is.True,session.LastError);}
                finally{Object.DestroyImmediate(products);}
                Assert.That(battle.Captured, Is.True);
                Assert.That(session.ResolveBattle(battle), Is.True);
                var reloaded = new WorldSession(_path);
                Assert.That(reloaded.Progress.GetKnownSkillIds(enemy), Is.EquivalentTo(learned));
                Assert.That(reloaded.Progress.GetEquippedSkills(enemy).Select(s => s.Id), Is.EquivalentTo(expected));
                Assert.That(reloaded.Progress.GetItemCount("prism-water"),Is.EqualTo(100-battle.TurnNumber));
            }
            finally { Object.DestroyImmediate(enemy); Object.DestroyImmediate(map); }
        }

        [TestCase(1)]
        [TestCase(80)]
        public void EquippedSkillReadsRemainStableAndReportTheirAllocationCost(int level)
        {
            string learned = string.Join(",", BattleSkills.All.Where(s => s.UnlockLevel == 1)
                .Select(s => "\"" + s.Id + "\""));
            File.WriteAllText(_path, "{\"version\":13,\"skillSeed\":12345,\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" +
                MonsterGrowth.ExperienceForLevel(level) + "}],\"learnedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[" + learned + "]}]}" );
            var session = new WorldSession(_path);
            Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True, session.LastError);
            string[] expected = session.Progress.GetEquippedSkills(_monster).Select(s => s.Id).ToArray();
            string original = File.ReadAllText(_path);
            for (int warmup = 0; warmup < 64; warmup++) session.Progress.GetEquippedSkills(_monster);

            const int reads = 2000;
            long checksum = 0;
            var watch = new Stopwatch();
            long before = GC.GetAllocatedBytesForCurrentThread();
            watch.Start();
            for (int read = 0; read < reads; read++)
                foreach (BattleSkill skill in session.Progress.GetEquippedSkills(_monster)) checksum += skill.Id.Length;
            watch.Stop();
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.That(checksum, Is.EqualTo((long)reads * expected.Sum(id => id.Length)));
            Assert.That(session.Progress.GetEquippedSkills(_monster).Select(s => s.Id), Is.EqualTo(expected));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original), "Presentation reads must leave the saved training untouched.");
            TestContext.WriteLine("Equipped reads level=" + level + "; reads=" + reads + "; bytes=" + allocated +
                "; elapsedMs=" + watch.Elapsed.TotalMilliseconds.ToString("F3") + "; skills=" + string.Join(",", expected));
        }
        [TestCase("\"skillSeed\":-1")]
        [TestCase("\"monsterSkillSeeds\":[{\"monsterId\":\"leafkit\",\"seed\":0}]")]
        [TestCase("\"monsterSkillSeeds\":[{\"monsterId\":\"leafkit\",\"seed\":1},{\"monsterId\":\"leafkit\",\"seed\":2}]")]
        public void MalformedAssignmentRecordsProtectTheOriginalSave(string fragment)
        {
            string original = "{\"version\":10," + fragment + "}"; File.WriteAllText(_path, original);
            var session = new WorldSession(_path);
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.Save(), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }
    }
}
