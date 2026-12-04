using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class SkillAssignmentTests
    {
        [Serializable] private sealed class SavedEncounter { public ItemBattleCheckpoint pendingItemBattle; }
        private MonsterDefinition _monster;
        private string _directory, _path;
        [SetUp] public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-assignment-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _path = Path.Combine(_directory, "world.json");
            _monster = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset"));
        }
        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_monster);
            foreach (string file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }
        [Test] public void AllAuthoredMonstersLearnExactlyOneDistinctMoveAtEachMilestone()
        {
            var sequences = new HashSet<string>();
            var starters = new Dictionary<MapElement, HashSet<string>>();
            var openingPairs = new Dictionary<MapElement, HashSet<string>>();
            foreach (var monster in ElementalLearnsetTests.LoadPublishedMonsters())
            {
                Assert.That(monster.SkillProgression, Has.Length.InRange(4,21), monster.Id);
                Assert.That(monster.SkillProgression.All(id => BattleSkills.Find(id) != null), Is.True, monster.Id);
                Assert.That(sequences.Add(string.Join(",", monster.SkillProgression)), Is.True, monster.Id);
                BattleSkill opening = BattleSkills.Find(monster.SkillProgression[0]);
                Assert.That(opening.PowerPercent, Is.GreaterThan(0), monster.Id);
                if (!starters.ContainsKey(monster.Element)) { starters.Add(monster.Element, new HashSet<string>()); openingPairs.Add(monster.Element, new HashSet<string>()); }
                starters[monster.Element].Add(monster.SkillProgression[0]);
                openingPairs[monster.Element].Add(monster.SkillProgression[0] + "/" + monster.SkillProgression[1]);
                string[] previous = Array.Empty<string>();
                for (int level = 1; level <= 100; level++)
                {
                    var stats = MonsterStats.For(monster, level);
                    var selected = SkillLearning.Generate(monster, level, stats, 1).Select(s => s.Id).ToArray();
                    Assert.That(selected.Length, Is.EqualTo(monster.SkillUnlockLevels.Count(unlock => unlock <= level)), monster.Id + " level " + level);
                    Assert.That(selected.Distinct().Count(), Is.EqualTo(selected.Length), monster.Id);
                    Assert.That(selected.Take(previous.Length), Is.EqualTo(previous), monster.Id);
                    Assert.That(SkillLearning.Generate(monster, level, stats, 999).Select(s => s.Id), Is.EqualTo(selected));
                    previous = selected;
                }
                Assert.That(SkillLearning.Generate(monster, 101, MonsterStats.For(monster, 101), 1).Select(s => s.Id), Is.EqualTo(previous));
            }
            foreach (MapElement element in Elements.All)
            {
                Assert.That(starters[element].Count, Is.GreaterThanOrEqualTo(1), element.ToString());
                Assert.That(openingPairs[element].Count, Is.GreaterThanOrEqualTo(1), element.ToString());
            }
        }
        [Test] public void ProgressionAddsOneMoveAtEachMilestoneAndSurvivesReload()
        {
            int[] levels = { 1, 5, 10, 15, 20, 40, 80, 100 };
            for (int i = 0; i < levels.Length; i++)
            {
                File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"skillSeed\":12345,\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" +
                    MonsterGrowth.ExperienceForLevel(levels[i]) + "}]}" );
                var session = new WorldSession(_path);
                Assert.That(session.LastError, Is.Empty);
                var known = session.Progress.GetKnownSkillIds(_monster);
                Assert.That(known.Count, Is.EqualTo(_monster.SkillUnlockLevels.Count(unlock => unlock <= levels[i])));
                var equipped = session.Progress.GetEquippedSkills(_monster).Where(s => s != null).Select(s => s.Id).ToArray();
                Assert.That(equipped.Length, Is.EqualTo(Math.Min(4, known.Count)));
                Assert.That(equipped.All(known.Contains), Is.True);
                Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True);
                var initialized = session.Progress.GetKnownSkillIds(_monster);
                Assert.That(initialized, Is.SupersetOf(known));
                var reloaded = new WorldSession(_path).Progress;
                Assert.That(reloaded.GetKnownSkillIds(_monster), Is.EqualTo(initialized));
                Assert.That(reloaded.GetEquippedSkills(_monster).Where(s => s != null).Select(s => s.Id), Is.EqualTo(equipped));
            }
        }

        [Test] public void PublishedNativeStartersReachEveryActiveMatchingFamily()
        {
            var skills = MonsterSkillProgressionAuthoring.NativeStarterSkillIds.Select(BattleSkills.Find).ToArray();
            Assert.That(skills, Has.Length.EqualTo(28));
            Assert.That(skills, Has.None.Null);
            var families = ElementalLearnsetTests.LoadPublishedMonsters();
            foreach (var group in skills.GroupBy(skill => skill.Element))
            {
                var matching = families.Where(monster => monster.Element == group.Key).ToArray();
                Assert.That(matching, Is.Not.Empty, group.Key.ToString());
                foreach (var family in matching)
                {
                    foreach (var skill in group)
                        Assert.That(SkillLearning.UnlockLevel(family, skill), Is.InRange(5, 100), family.Id + "/" + skill.Id);
                    var draft = MonsterSkillProgressionAuthoring.AddNativeSkills(family, group.ToArray());
                    Assert.That(draft.ids, Is.EqualTo(family.SkillProgression), family.Id);
                    Assert.That(draft.levels, Is.EqualTo(family.SkillUnlockLevels), family.Id);
                }
            }
        }

        [Test] public void NativeAdmissionFillsGapsWithoutChangingSavedSlotsOrUnlocks()
        {
            _monster.Element = MapElement.Wood;
            _monster.SkillProgression = _monster.SkillProgression.Take(4).ToArray();
            _monster.SkillUnlockLevels = new[] { 1, 5, 10, 20 };
            var prior = _monster.SkillProgression.Zip(_monster.SkillUnlockLevels, (id, level) => (id, level)).ToArray();
            File.WriteAllText(_path, @"{""version"":" + WorldSession.CurrentSaveVersion +
                @",""monsterExperience"":[{""monsterId"":""leafkit"",""experience"":" +
                MonsterGrowth.ExperienceForLevel(20) + "}]}");
            var session = new WorldSession(_path);
            Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True);
            var equipped = session.Progress.GetEquippedSkills(_monster).Select(skill => skill.Id).ToArray();

            var opener = BattleSkills.Find("wood-acorn-knock");
            Assert.That(opener, Is.Not.Null);
            var draft = MonsterSkillProgressionAuthoring.AddNativeSkills(_monster, new[] { opener });
            Assert.That(draft.ids[3], Is.EqualTo(opener.Id));
            Assert.That(draft.levels[3], Is.EqualTo(15));
            _monster.SkillProgression = draft.ids;
            _monster.SkillUnlockLevels = draft.levels;
            foreach (var (id, level) in prior)
                Assert.That(SkillLearning.UnlockLevel(_monster, BattleSkills.Find(id)), Is.EqualTo(level), id);
            var restored = new WorldSession(_path).Progress;
            Assert.That(restored.GetEquippedSkills(_monster).Select(skill => skill.Id), Is.EqualTo(equipped));
            Assert.That(restored.GetKnownSkillIds(_monster), Does.Contain(opener.Id));
        }

        [Test] public void RillipLearnsSoakedPayoffWithoutDisplacingSavedBonus()
        {
            const int level = 20;
            const string bonus = "grass-leaf-dart";
            var rillip = ElementalLearnsetTests.LoadPublishedMonsters().Single(monster => monster.Id == "rillkit");
            var setup = BattleSkills.Find("water-waterlogged-drag");
            var payoff = BattleSkills.Find("electric-tidecall-arc");
            Assert.That(SkillLearning.UnlockLevel(rillip, setup), Is.EqualTo(15));
            Assert.That(SkillLearning.UnlockLevel(rillip, payoff), Is.EqualTo(level));
            Assert.That(SkillLearning.Eligible(payoff, rillip, level - 1, default), Is.False);
            Assert.That(SkillLearning.Eligible(payoff, rillip, level, default, nativeOnly: true), Is.False);

            File.WriteAllText(_path, FormattableString.Invariant($@"{{""version"":{WorldSession.CurrentSaveVersion},
                ""monsterExperience"":[{{""monsterId"":""rillkit"",""experience"":{MonsterGrowth.ExperienceForLevel(level)}}}],
                ""instanceSkillUnlocks"":[{{""monsterId"":""rillkit"",""unlocks"":[{{""skillId"":""{bonus}"",""level"":{level}}}]}}],
                ""equippedSkills"":[{{""monsterId"":""rillkit"",""skillIds"":[""{bonus}"",""{setup.Id}"",""water-pressure-needle"",""water-riptide-lance""],""fixedSlots"":true}}]}}"));
            var restored = new WorldSession(_path);
            Assert.That(restored.LastError, Is.Empty);
            Assert.That(restored.Progress.GetKnownSkillIds(rillip), Does.Contain(payoff.Id).And.Contain(bonus));
            Assert.That(restored.Progress.GetSkillUnlockLevel(rillip, BattleSkills.Find(bonus)), Is.EqualTo(level));
            Assert.That(restored.Progress.GetEquippedSkills(rillip).Select(skill => skill?.Id),
                Is.EqualTo(new[] { bonus, setup.Id, "water-pressure-needle", "water-riptide-lance" }));

            var enemyMove = BattleSkills.Find("fire-cinder-brand");
            _monster.Element = MapElement.Fire;
            _monster.Passive = PassiveKind.None;
            _monster.SkillProgression = new[] { enemyMove.Id };
            _monster.SkillUnlockLevels = new[] { 1 };
            var stats = new MonsterStats(500, 30, 12, 0);
            Assert.That(EnemyLoadouts.For(rillip, level, stats, 11, EnemyStrategy.Controller, difficultyTier: 3),
                Has.Member(setup).And.Member(payoff));
            var battle = new BattleState(rillip, _monster, false, 11, level, level,
                playerStats: stats, equippedSkills: new[] { setup, payoff }, enemyStats: stats, enemyEquipment: new[] { enemyMove });
            Assert.That(battle.TryUseSkill(0), Is.True);
            Assert.That(battle.EnemyCondition, Is.EqualTo(ElementalCondition.Soaked));
            Assert.That(battle.TryUseSkill(1), Is.True);
            Assert.That(battle.LastPlayerCombo, Is.True);
            Assert.That(battle.EnemyCondition, Is.EqualTo(ElementalCondition.None));
            Assert.That(battle.GetSkillUses(0), Is.EqualTo(setup.MaxUses - 1));
            Assert.That(battle.GetSkillUses(1), Is.EqualTo(payoff.MaxUses - 1));
        }

        [Test] public void LockedOrUnassignedMovesCannotBeLearnedOrEquipped()
        {
            var session = new WorldSession(_path);
            Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True);
            string original = File.ReadAllText(_path);
            var locked = SkillLearning.Progression(_monster)[1];
            Assert.That(session.TryLearnSkill(_monster.Id, locked.Id, 1, null, _monster.Id, new[] { _monster }, "locked"), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
            Assert.That(session.Progress.GetKnownSkillIds(_monster).Count, Is.EqualTo(1));
            var slots = session.Progress.GetEquippedSkills(_monster);
            Assert.That(slots.Count(s => s != null), Is.EqualTo(1));
            Assert.That(slots.Count(s => s == null), Is.EqualTo(3));
            var enemy = Object.Instantiate(_monster);
            try
            {
                Assert.Throws<ArgumentException>(() => new BattleState(_monster, enemy, false, 1, 1, 1,
                    equippedSkills: new[] { locked }));
            }
            finally { Object.DestroyImmediate(enemy); }
        }
        [Test] public void ExistingTrainingCannotBlockLaterAutomaticUnlocks()
        {
            var session = new WorldSession(_path);
            Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True);
            string original = File.ReadAllText(_path);
            string leveled = original.Replace("\"monsterExperience\": []", "\"monsterExperience\": [{\"monsterId\":\"leafkit\",\"experience\":" +
                MonsterGrowth.ExperienceForLevel(40) + "}]");
            Assert.That(leveled, Is.Not.EqualTo(original));
            File.WriteAllText(_path, leveled);
            var progressed = new WorldSession(_path);
            Assert.That(progressed.LastError, Is.Empty);
            var expected = progressed.Progress.GetSkillProgression(_monster)
                .Where(skill => progressed.Progress.GetSkillUnlockLevel(_monster, skill) <= 40).Select(s => s.Id).ToArray();
            Assert.That(expected, Is.SupersetOf(SkillLearning.Generate(_monster, 40, MonsterStats.For(_monster, 40), 0).Select(s => s.Id)));
            Assert.That(progressed.Progress.GetKnownSkillIds(_monster), Is.EqualTo(expected));
            Assert.That(progressed.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True);
            Assert.That(new WorldSession(_path).Progress.GetKnownSkillIds(_monster), Is.EqualTo(expected));
        }

        [Test] public void RandomCompanionUnlockIsListedWhileLockedAndCanBeEquippedAfterGrowthAndReload()
        {
            var catalog = new[] { _monster };
            const int accountSeed = 12345;
            var bonus = ElementalLearnsets.ForInstance(_monster, SkillLearning.Seed(accountSeed, _monster.Id)).First();
            int startExperience = MonsterGrowth.ExperienceForLevel(bonus.Level) - 1;
            File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"skillSeed\":" + accountSeed +
                ",\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" + startExperience + "}]," +
                "\"inventory\":[{\"itemId\":\"growth-berry\",\"count\":1}]}");
            var session = new WorldSession(_path);
            Assert.That(session.InitializeCompanionSkills(_monster.Id, catalog), Is.True, session.LastError);

            var codex = new MonsterCodexIndex(catalog, null, session.Progress, _monster.Id).Entries.Single();
            var skill = BattleSkills.Find(bonus.SkillId);
            Assert.That(codex.SkillProgression, Has.Member(skill));
            Assert.That(codex.GetSkillUnlockLevel(skill), Is.EqualTo(bonus.Level));
            Assert.That(codex.KnownSkills, Has.No.Member(skill));
            string current = session.Progress.GetEquippedSkills(_monster)[0].Id;
            Assert.That(session.TryLearnSkill(_monster.Id, skill.Id, 0, current, _monster.Id, catalog, "early"), Is.False);
            Assert.That(session.LastError, Does.Contain("unavailable"));

            Assert.That(session.TryUseMonsterItem(CommerceCatalog.Load(), ItemIds.GrowthBerry, _monster.Id,
                _monster.Id, catalog, "instance-unlock"), Is.True, session.LastError);
            var reloaded = new WorldSession(_path);
            Assert.That(reloaded.GetPendingProgression(catalog).Single().NewSkills, Has.Member(skill));
            Assert.That(reloaded.Progress.GetKnownSkillIds(_monster), Does.Contain(skill.Id));
            Assert.That(reloaded.TryRevealSkillUnlock(_monster.Id, skill.Id), Is.True, reloaded.LastError);
            Assert.That(reloaded.TryResolveSkillUnlock(_monster.Id, skill.Id, 0, current, _monster.Id, catalog), Is.True, reloaded.LastError);

            var saved = new WorldSession(_path).Progress;
            Assert.That(saved.GetEquippedSkills(_monster)[0], Is.EqualTo(skill));
            Assert.That(saved.GetSkillProgression(_monster), Is.EqualTo(codex.SkillProgression));
        }

        [Test] public void OldCompanionGetsOneSavedRollAndKeepsItsEquippedMoves()
        {
            int experience = MonsterGrowth.ExperienceForLevel(80);
            var catalog = new[] { _monster };
            File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion +
                ",\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" + experience + "}]}");
            var legacy = new WorldSession(_path);
            var oldSlots = legacy.Progress.GetEquippedSkills(_monster);
            var authored = legacy.Progress.GetSkillProgression(_monster);
            Assert.That(legacy.InitializeCompanionSkills(_monster.Id, catalog), Is.True, legacy.LastError);
            var reloaded = new WorldSession(_path);
            var progression = reloaded.Progress.GetSkillProgression(_monster);
            Assert.That(progression, Is.SupersetOf(authored));
            Assert.That(progression.Count, Is.EqualTo(authored.Count + ElementalLearnsets.MaximumInstanceSkills));
            Assert.That(reloaded.Progress.GetEquippedSkills(_monster), Is.EqualTo(oldSlots));
            Assert.That(reloaded.GetPendingProgression(catalog), Is.Empty);

            string saved = File.ReadAllText(_path);
            Assert.That(reloaded.InitializeCompanionSkills(_monster.Id, catalog), Is.True, reloaded.LastError);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));

            var bonus = progression.First(skill => !authored.Contains(skill));
            int milestone = reloaded.Progress.GetSkillUnlockLevel(_monster, bonus);
            var newFamilySkill = BattleSkills.All.First(skill => !progression.Contains(skill));
            _monster.SkillProgression = _monster.SkillProgression.Append(newFamilySkill.Id).ToArray();
            _monster.SkillUnlockLevels = _monster.SkillUnlockLevels.Append(milestone).ToArray();
            var afterCatalogUpdate = new WorldSession(_path).Progress;
            Assert.That(afterCatalogUpdate.GetSkillProgression(_monster), Has.Member(bonus).And.Member(newFamilySkill));
            Assert.That(afterCatalogUpdate.GetSkillUnlockLevel(_monster, bonus), Is.EqualTo(milestone));
        }

        [Test] public void FullFamilyExpansionKeepsAnEquippedSavedInstanceMoveAndItsEarlierLevel()
        {
            const int level = 80;
            var catalog = new[] { _monster };
            File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"skillSeed\":12345," +
                "\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" + MonsterGrowth.ExperienceForLevel(level) + "}]," +
                "\"inventory\":[{\"itemId\":\"" + ItemIds.LearnSkillItem + "\",\"count\":1}]}");
            var session = new WorldSession(_path);
            Assert.That(session.InitializeCompanionSkills(_monster.Id, catalog), Is.True, session.LastError);
            var original = session.Progress.GetSkillProgression(_monster);
            var bonus = original.First(skill => !_monster.SkillProgression.Contains(skill.Id));
            int milestone = session.Progress.GetSkillUnlockLevel(_monster, bonus);
            string equipped = session.Progress.GetEquippedSkills(_monster)[0].Id;
            Assert.That(session.TryLearnSkill(_monster.Id, bonus.Id, 0, equipped, _monster.Id, catalog, "equip-frozen-move"), Is.True, session.LastError);

            var free = Enumerable.Range(1, MonsterGrowth.MaxLevel / 5).Select(step => step * 5)
                .Where(unlock => !_monster.SkillUnlockLevels.Contains(unlock)).ToArray();
            var additions = BattleSkills.All.Where(skill => !original.Contains(skill)).Take(free.Length).ToArray();
            var expanded = _monster.SkillProgression.Zip(_monster.SkillUnlockLevels, (id, unlock) => (id, unlock))
                .Concat(additions.Zip(free, (skill, unlock) => (id: skill.Id, unlock))).OrderBy(entry => entry.unlock).ToArray();
            Assert.That(expanded, Has.Length.EqualTo(SkillLearning.MaximumAutomaticSkills));
            _monster.SkillProgression = expanded.Select(entry => entry.id).ToArray();
            _monster.SkillUnlockLevels = expanded.Select(entry => entry.unlock).ToArray();

            void CheckSavedMove()
            {
                var restored = new WorldSession(_path).Progress;
                Assert.That(restored.GetSkillProgression(_monster).Count(skill => skill == bonus), Is.EqualTo(1));
                Assert.That(restored.GetSkillUnlockLevel(_monster, bonus), Is.EqualTo(milestone));
                Assert.That(restored.GetEquippedSkills(_monster)[0], Is.EqualTo(bonus));
            }

            CheckSavedMove();
            int laterIndex = Array.IndexOf(_monster.SkillProgression, additions.Last().Id);
            Assert.That(_monster.SkillUnlockLevels[laterIndex], Is.GreaterThan(level));
            _monster.SkillProgression[laterIndex] = bonus.Id;
            CheckSavedMove();
        }

        [Test] public void SparseAndLegacySlotsRetainSavedDataButOnlyExposeUnlockedMoves()
        {
            var known = SkillLearning.Progression(_monster);
            string legacy = BattleSkills.All.First(s => !known.Contains(s)).Id;
            File.WriteAllText(_path, "{\"version\":13,\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":280}],\"equippedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[\"" + legacy + "\",\"\",\"" + known[1].Id + "\",\"" + known[0].Id + "\"]}]}");
            var session = new WorldSession(_path);
            Assert.That(session.LastError, Is.Empty);
            var slots = session.Progress.GetEquippedSkills(_monster);
            Assert.That(slots.Select(s => s?.Id), Is.EqualTo(new[] { null, null, known[1].Id, known[0].Id }));
            Assert.That(session.Save(), Is.True);
            Assert.That(File.ReadAllText(_path), Does.Contain(legacy));
            Assert.That(new WorldSession(_path).Progress.GetEquippedSkills(_monster).Select(s => s?.Id), Is.EqualTo(slots.Select(s => s?.Id)));
        }

        [Test] public void CapturesKeepTheEncounterSeedAndLearnedMovesThroughReload()
        {
            var enemy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/aquafin.asset"));
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                enemy.Id = enemy.DisplayName = "aquafin"; enemy.Element = MapElement.Water;
                enemy.MaxHp = 60; enemy.Attack = 12; enemy.CritPercent = 0;
                _monster.MaxHp = 100000;
                map.Id = "test-world"; map.EncounterPool = new[] { enemy };
                map.Nodes = new[] { new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild,Level=80 } };
                File.WriteAllText(_path,"{\"version\":13,\"skillSeed\":12345,\"inventory\":[{\"itemId\":\"prism-water\",\"count\":100}]}");
                var catalog = new[] { _monster, enemy };
                var session = new WorldSession(_path);
                Assert.That(session.VisitNode(map, "wild", 7), Is.EqualTo(NodeVisitResult.Battle));
                var battle = session.CreateBattle(_monster.Id, catalog, 7);
                string[] expected = battle.EnemySkills.Select(s => s.Id).ToArray();
                var snapshot = JsonUtility.FromJson<SavedEncounter>(File.ReadAllText(_path)).pendingItemBattle.state;
                var encounterUnlocks = snapshot.enemyInstanceSkills
                    .Select(unlock => new InstanceSkillUnlock(unlock.id, unlock.level)).ToArray();
                Assert.That(encounterUnlocks, Is.Not.Empty);
                string[] learned = SkillLearning.Generate(enemy, battle.EnemyLevel, MonsterStats.For(enemy, battle.EnemyLevel),
                    battle.EnemySkillSeed, encounterUnlocks).Select(s => s.Id).ToArray();
                session = new WorldSession(_path);
                Assert.That(session.TryResumeItemBattle(new[] { map }, catalog, _monster.Id), Is.True, session.LastError);
                battle = session.CreateBattle(_monster.Id, catalog, 999);
                Assert.That(battle.EnemySkills.Select(skill => skill.Id), Is.EqualTo(expected));
                var products=CommerceCatalog.CreateDefaults();
                try{for(int i=0;i<100&&!battle.IsOver;i++)Assert.That(session.TryUseBattleItem(battle,products.PrismFor(MapElement.Water),"capture-"+i),Is.True,session.LastError);}
                finally{Object.DestroyImmediate(products);}
                Assert.That(battle.Captured, Is.True);
                Assert.That(session.ResolveBattle(battle), Is.True);
                var reloaded = new WorldSession(_path);
                Assert.That(reloaded.Progress.GetKnownSkillIds(enemy), Is.EquivalentTo(learned));
                Assert.That(encounterUnlocks.Select(unlock => reloaded.Progress.GetSkillUnlockLevel(enemy, BattleSkills.Find(unlock.SkillId))),
                    Is.EqualTo(encounterUnlocks.Select(unlock => unlock.Level)));
                Assert.That(reloaded.Progress.GetEquippedSkills(enemy).Where(s => s != null).Select(s => s.Id), Is.EquivalentTo(expected));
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
            File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"skillSeed\":12345,\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" +
                MonsterGrowth.ExperienceForLevel(level) + "}],\"learnedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[" + learned + "]}]}" );
            var session = new WorldSession(_path);
            Assert.That(session.InitializeCompanionSkills(_monster.Id, new[] { _monster }), Is.True, session.LastError);
            string[] expected = session.Progress.GetEquippedSkills(_monster).Where(s => s != null).Select(s => s.Id).ToArray();
            string original = File.ReadAllText(_path);
            for (int warmup = 0; warmup < 64; warmup++) session.Progress.GetEquippedSkills(_monster);

            const int reads = 2000;
            long checksum = 0;
            var watch = new Stopwatch();
            long before = GC.GetAllocatedBytesForCurrentThread();
            watch.Start();
            for (int read = 0; read < reads; read++)
                foreach (BattleSkill skill in session.Progress.GetEquippedSkills(_monster)) if (skill != null) checksum += skill.Id.Length;
            watch.Stop();
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.That(checksum, Is.EqualTo((long)reads * expected.Sum(id => id.Length)));
            Assert.That(session.Progress.GetEquippedSkills(_monster).Where(s => s != null).Select(s => s.Id), Is.EqualTo(expected));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original), "Presentation reads must leave the saved training untouched.");
            TestContext.WriteLine("Equipped reads level=" + level + "; reads=" + reads + "; bytes=" + allocated +
                "; elapsedMs=" + watch.Elapsed.TotalMilliseconds.ToString("F3") + "; skills=" + string.Join(",", expected));
        }
        [TestCase("\"skillSeed\":-1")]
        [TestCase("\"monsterSkillSeeds\":[{\"monsterId\":\"leafkit\",\"seed\":0}]")]
        [TestCase("\"monsterSkillSeeds\":[{\"monsterId\":\"leafkit\",\"seed\":1},{\"monsterId\":\"leafkit\",\"seed\":2}]")]
        [TestCase("\"instanceSkillUnlocks\":[{\"monsterId\":\"leafkit\",\"unlocks\":[{\"skillId\":\"grass-leaf-dart\",\"level\":19}]}]")]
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
