using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CompanionTrainingPersistenceTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private string _directory, _path;
        private MonsterDefinition _monster;
        [SetUp] public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-training-save-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _path = Path.Combine(_directory, "world.json");
            _monster = Monster("leafkit"); _monster.EvolutionFront = new Sprite[5];
        }
        [TearDown] public void TearDown()
        {
            foreach (var asset in _assets) Object.DestroyImmediate(asset); _assets.Clear();
            if (Directory.Exists(_path)) Directory.Delete(_path);
            foreach (string path in Directory.GetFiles(_directory)) File.Delete(path);
            Directory.Delete(_directory);
        }
        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)] [TestCase(7)]
        public void LegacyLoadsAreReadOnlyAndTheFirstCommitUpgradesWithoutLosingKnownOrUnknownProgress(int version)
        {
            string document = "{\"version\":" + version + ",\"currentMapId\":\"retired-future-world\"," +
                "\"capturedMonsterIds\":[\"future-monster\"],\"storyFlags\":[\"kept-story\"]," +
                "\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":4180}]," +
                "\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":7}],\"farmSlots\":[\"\",\"\",\"\"]}";
            File.WriteAllText(_path, document); var session = new WorldSession(_path);
            Assert.That(session.LastError, Is.Empty);
            int level = version >= 4 ? 20 : 1;
            Assert.That(session.Progress.GetFreeStatPoints(_monster), Is.EqualTo(MonsterGrowth.PointBudget(level, 5)));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(document));
            Assert.That(session.Save(), Is.True);
            var loaded = new WorldSession(_path);
            Assert.That(JsonUtility.FromJson<SaveHeader>(File.ReadAllText(_path)).version, Is.EqualTo(WorldSession.CurrentSaveVersion));
            Assert.That(loaded.Progress.CurrentMapId, Is.EqualTo("retired-future-world"));
            Assert.That(loaded.Progress.CapturedMonsterIds, Does.Contain("future-monster"));
            Assert.That(loaded.Progress.HasStoryFlag("kept-story"), Is.True);
            Assert.That(loaded.Progress.GetMonsterLevel(_monster.Id), Is.EqualTo(level));
            if (version == 7) Assert.That(loaded.Progress.GetMonsterHp(_monster), Is.EqualTo(7));
        }
        [Test]
        public void StatsSpendExactlyOnePointAndHpAddsOnlyItsIncreaseToExistingInjury()
        {
            var session = Session(10); var before = session.Progress.GetMonsterStats(_monster);
            int budget = session.Progress.GetFreeStatPoints(_monster);
            foreach (MonsterStat stat in Enum.GetValues(typeof(MonsterStat)))
                Assert.That(session.TryAllocateStat(_monster.Id, stat, _monster.Id, new[] { _monster }), Is.True);
            var after = session.Progress.GetMonsterStats(_monster);
            Assert.That(after.Offence, Is.EqualTo(before.Offence + 1));
            Assert.That(after.Defence, Is.EqualTo(before.Defence + 1));
            Assert.That(after.MaxHp, Is.EqualTo(before.MaxHp + 5));
            Assert.That(after.CriticalChance, Is.EqualTo(before.CriticalChance + .005f).Within(.00001f));
            Assert.That(session.Progress.GetMonsterHp(_monster), Is.EqualTo(12));
            Assert.That(session.Progress.GetFreeStatPoints(_monster), Is.EqualTo(budget - 4));
            var reloaded = new WorldSession(_path);
            Assert.That(reloaded.Progress.GetAllocation(_monster.Id).Total, Is.EqualTo(4));
            Assert.That(reloaded.Progress.GetMonsterHp(_monster), Is.EqualTo(12));
            var restored = reloaded.Progress.GetMonsterStats(_monster);
            Assert.That(restored.MaxHp, Is.EqualTo(after.MaxHp));
            Assert.That(restored.Offence, Is.EqualTo(after.Offence));
            Assert.That(restored.Defence, Is.EqualTo(after.Defence));
            Assert.That(restored.CriticalChance, Is.EqualTo(after.CriticalChance).Within(.00001f));
            StatAllocation detached = session.Progress.GetAllocation(_monster.Id); detached.Hp = 999;
            Assert.That(session.Progress.GetAllocation(_monster.Id).Hp, Is.EqualTo(1));
        }
        [Test]
        public void FailedPointWriteLeavesTheOriginalProgressObjectAndCanBeRetriedOnce()
        {
            var session = Session(10); WorldProgress before = session.Progress;
            int free = before.GetFreeStatPoints(_monster);
            File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Hp, _monster.Id, new[] { _monster }), Is.False);
            Assert.That(session.Progress, Is.SameAs(before));
            Assert.That(before.GetAllocation(_monster.Id).Total, Is.Zero);
            Assert.That(before.GetMonsterHp(_monster), Is.EqualTo(7));
            Directory.Delete(_path);
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Hp, _monster.Id, new[] { _monster }), Is.True);
            Assert.That(session.Progress.GetFreeStatPoints(_monster), Is.EqualTo(free - 1));
            Assert.That(session.Progress.GetMonsterHp(_monster), Is.EqualTo(12));
        }
        [TestCase(1, 0)] [TestCase(9, 8)] [TestCase(10, 14)] [TestCase(20, 24)] [TestCase(40, 44)] [TestCase(80, 84)] [TestCase(100, 104)]
        public void UnproducedStagesNeverAwardEvolutionPoints(int level, int expected)
        {
            _monster.EvolutionFront = new Sprite[2]; var session = Session(level);
            Assert.That(session.Progress.GetFreeStatPoints(_monster), Is.EqualTo(expected));
        }
        [Test]
        public void NoPointsUnownedSpeciesInvalidStatsAndCriticalCapDoNotChangeTheDocument()
        {
            var session = Session(1); string original = File.ReadAllText(_path);
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Offence, _monster.Id, new[] { _monster }), Is.False);
            Assert.That(session.TryAllocateStat("unowned", MonsterStat.Hp, _monster.Id, new[] { _monster, Monster("unowned") }), Is.False);
            Assert.That(session.TryAllocateStat(_monster.Id, (MonsterStat)999, _monster.Id, new[] { _monster }), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
            session = Session(100); _monster.CritPercent = 50; original = File.ReadAllText(_path);
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Critical, _monster.Id, new[] { _monster }), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }
        [TestCase(1)] [TestCase(10)] [TestCase(40)] [TestCase(100)]
        public void AuthoredMovesAreDerivedFromLevelWithoutAWrite(int level)
        {
            var session = Session(level); string original = File.ReadAllText(_path);
            var expected = _monster.SkillProgression.Where((_, index) => _monster.SkillUnlockLevels[index] <= level);
            Assert.That(session.Progress.GetKnownSkillIds(_monster), Is.EquivalentTo(expected));
            Assert.That(session.Progress.GetEquippedSkills(_monster).Count, Is.EqualTo(4));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }
        [Test]
        public void AuthoredCrossElementSkillsAndFourDistinctSlotsPersistAndRespectUnlockLevels()
        {
            var session = Session(1);
            BattleSkill crossElement = BattleSkills.Find("fire-flarecaster-salvo");
            BattleSkill late = BattleSkills.Find("electric-stormveil-surge");
            int crossElementLevel = SkillLearning.UnlockLevel(_monster, crossElement);
            Assert.That(crossElement.Element, Is.Not.EqualTo(_monster.Element));
            Assert.That(crossElementLevel, Is.GreaterThan(1));
            Assert.That(SkillLearning.UnlockLevel(_monster, late), Is.GreaterThan(crossElementLevel));
            Assert.That(Learn(session, late.Id, 0), Is.False);
            Assert.That(Learn(session, crossElement.Id, 0), Is.False);
            session = Session(crossElementLevel, learnItems: 1);
            Assert.That(Learn(session, late.Id, 0), Is.False);
            Assert.That(Learn(session, crossElement.Id, -1), Is.False);
            Assert.That(Learn(session, crossElement.Id, 4), Is.False);
            Assert.That(Learn(session, crossElement.Id, 2), Is.True);
            Assert.That(Learn(session, crossElement.Id, 1), Is.False);
            var loaded = new WorldSession(_path);
            Assert.That(loaded.Progress.GetItemCount(ItemIds.LearnSkillItem), Is.Zero);
            Assert.That(loaded.Progress.GetKnownSkillIds(_monster), Does.Contain(crossElement.Id));
            Assert.That(loaded.Progress.GetEquippedSkills(_monster)[2].Id, Is.EqualTo(crossElement.Id));
            Assert.That(loaded.Progress.GetEquippedSkills(_monster).Select(s => s.Id).Distinct().Count(), Is.EqualTo(4));
            Assert.That(loaded.Progress.ActiveMonsterId, Is.Empty);
        }
        [Test]
        public void UnknownMonsterRecordsSurviveAndUnavailableSkillSlotsUseFallbacks()
        {
            var progression = SkillLearning.Progression(_monster);
            var move = progression[4];
            int unlockLevel = SkillLearning.UnlockLevel(_monster, move);
            int legacyExperience = 10 * (unlockLevel - 1) * (unlockLevel + 2);
            int tomePrice = CommerceCatalog.Load().FindItem(ItemIds.LearnSkillItem).Price;
            File.WriteAllText(_path, "{\"version\":8,\"coins\":" + tomePrice + ",\"statAllocations\":[{\"monsterId\":\"future-monster\",\"offence\":7}]," +
                "\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" + legacyExperience + "}]," +
                "\"learnedSkills\":[{\"monsterId\":\"future-monster\",\"skillIds\":[\"" + progression[0].Id + "\"]},{\"monsterId\":\"leafkit\",\"skillIds\":[\"future-move\"]}]," +
                "\"equippedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[\"future-move\",\"" + progression[0].Id + "\",\"" + progression[1].Id + "\",\"" + progression[2].Id + "\"]}]}" );
            var session = new WorldSession(_path); Assert.That(session.LastError, Is.Empty);
            Assert.That(session.TryPurchaseItem(CommerceCatalog.Load(), ItemIds.LearnSkillItem, 1, "old-save-learning-item"), Is.True, session.LastError);
            Assert.That(Learn(session, move.Id, 1), Is.True);
            var saved = JsonUtility.FromJson<TrainingSave>(File.ReadAllText(_path));
            var equipped = saved.equippedSkills.Single(r => r.monsterId == _monster.Id).skillIds;
            Assert.That(equipped[0], Is.EqualTo(progression[3].Id));
            Assert.That(equipped[1], Is.EqualTo(move.Id));
            Assert.That(saved.learnedSkills.Single(r => r.monsterId == "future-monster").skillIds, Does.Contain(progression[0].Id));
            Assert.That(new WorldSession(_path).Progress.GetAllocation("future-monster").Offence, Is.EqualTo(7));
            Assert.That(session.GetOwnedMonsters(_monster.Id, new[] { _monster, Monster("future-monster") }).Count, Is.EqualTo(1));
        }
        [TestCase("\"statAllocations\":[null]")]
        [TestCase("\"statAllocations\":[{\"monsterId\":\"leafkit\",\"hp\":-1}]")]
        [TestCase("\"statAllocations\":[{\"monsterId\":\"leafkit\",\"offence\":1000,\"hp\":1}]")]
        [TestCase("\"statAllocations\":[{\"monsterId\":\"leafkit\",\"offence\":2147483647}]")]
        [TestCase("\"statAllocations\":[{\"monsterId\":\"leafkit\"},{\"monsterId\":\"leafkit\"}]")]
        [TestCase("\"learnedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[\"future\",\"future\"]}]")]
        [TestCase("\"learnedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[\"bad\\nmove\"]}]")]
        [TestCase("\"equippedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[\"a\",\"b\",\"c\"]}]")]
        [TestCase("\"equippedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[\"a\",\"a\",\"b\",\"c\"]}]")]
        public void MalformedTrainingProtectsTheOriginalSave(string fragment)
        {
            string document = "{\"version\":8," + fragment + "}"; File.WriteAllText(_path, document);
            var session = new WorldSession(_path);
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.Save(), Is.False);
            Assert.That(Learn(session, BattleSkills.ForElement(MapElement.Water)[0].Id, 0), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(document));
        }
        [Test]
        public void FarmRestAndBattleSnapshotUseTrainedMaximumAndOffence()
        {
            var session = Session(10); var catalog = new[] { _monster };
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Hp, _monster.Id, catalog), Is.True);
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Offence, _monster.Id, catalog), Is.True);
            Assert.That(session.TryAssignFarm(0, _monster.Id, _monster.Id, catalog), Is.True);
            Assert.That(session.TryRestFarm(_monster.Id, catalog), Is.True);
            var trained = session.Progress.GetMonsterStats(_monster);
            Assert.That(session.Progress.GetMonsterHp(_monster), Is.EqualTo(trained.MaxHp));
            Assert.That(session.TryWithdrawFarm(0), Is.True);
            var map = Map();
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            var battle = session.CreateBattle(_monster.Id, catalog, 0);
            Assert.That(battle.PlayerMaxHp, Is.EqualTo(trained.MaxHp));
            Assert.That(battle.PlayerAttack, Is.EqualTo(trained.Offence));
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Hp, _monster.Id, catalog), Is.False);
        }
        [Test]
        public void FailedTrainingMilestoneVictoryCannotGrantOrConsumeItsDerivedPointsBeforeTheSuccessfulRetry()
        {
            var session = Session(9,MonsterGrowth.ExperienceForLevel(10)-1); var map = Map(); map.Nodes[0].Level = 10;
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            var battle = CreateWinningBattle(session);
            WorldProgress before = session.Progress; EncounterContext pending = session.Encounter;
            Assert.That(before.GetFreeStatPoints(_monster), Is.EqualTo(8));
            File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(session.TryBattleAttack(battle), Is.False);
            Assert.That(session.Progress, Is.SameAs(before));
            Assert.That(session.Encounter, Is.SameAs(pending));
            Assert.That(session.Progress.GetFreeStatPoints(_monster), Is.EqualTo(8));
            Assert.That(session.LastBattleProgression, Is.Empty);
            Assert.That(battle.TurnNumber, Is.Zero);
            Directory.Delete(_path);
            Assert.That(session.TryBattleAttack(battle), Is.True, session.LastError);
            Assert.That(battle.Victory, Is.True);
            Assert.That(session.Progress.GetMonsterLevel(_monster.Id), Is.EqualTo(10));
            Assert.That(session.Progress.GetFreeStatPoints(_monster), Is.EqualTo(14));
            Assert.That(session.LastBattleProgression, Has.Count.EqualTo(1));
            int committedExperience = session.Progress.GetMonsterExperience(_monster.Id);
            Assert.That(session.ResolveBattle(battle), Is.True);
            Assert.That(session.Progress.GetMonsterExperience(_monster.Id), Is.EqualTo(committedExperience));
            Assert.That(new WorldSession(_path).Progress.GetFreeStatPoints(_monster), Is.EqualTo(14));
        }
        [Test]
        public void AHighLevelCaptureHasOnlyThePointsForItsProducedFormsWithoutASeparateGrantRecord()
        {
            var session = Session(1); var map = Map(); map.Nodes[0].Level = 40;
            MonsterDefinition captured = map.EncounterPool[0]; captured.EvolutionFront = new Sprite[3];
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.ResolveEncounter(true, true), Is.True);
            Assert.That(new WorldSession(_path).Progress.GetMonsterLevel(captured.Id), Is.EqualTo(40));
            Assert.That(session.Progress.GetFreeStatPoints(captured), Is.EqualTo(49));
        }
        [Test]
        public void TravelAndPendingEncountersBlockTrainingWithoutChangingTheReservedAction()
        {
            var session = Session(10); var map = Map(); var catalog = new[] { _monster };
            session.SelectMap(map);
            string original = File.ReadAllText(_path);
            Assert.That(session.TryBeginTravel(map, "trail"), Is.True);
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Hp, _monster.Id, catalog), Is.False);
            Assert.That(Learn(session, BattleSkills.ForElement(MapElement.Water)[0].Id, 0), Is.False);
            Assert.That(session.IsTravelling, Is.True);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
            session.CancelTravel();
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            EncounterContext pending = session.Encounter;
            Assert.That(session.TryAllocateStat(_monster.Id, MonsterStat.Hp, _monster.Id, catalog), Is.False);
            Assert.That(Learn(session, BattleSkills.ForElement(MapElement.Water)[0].Id, 0), Is.False);
            Assert.That(Learn(session, BattleSkills.ForElement(MapElement.Grass)[0].Id, 0), Is.False);
            Assert.That(session.Encounter, Is.SameAs(pending));
        }
        [Test]
        public void LevelGainEquipsVacantSlotsAndOffersEachRemainingUnlockOnce()
        {
            var session = ResolveSkillUnlockBattle(0);
            var progression = SkillLearning.Progression(_monster);
            var catalog = new[] { _monster };
            var reloaded = new WorldSession(_path);
            Assert.That(reloaded.Progress.GetEquippedSkills(_monster), Is.EqualTo(progression.Take(4)));
            Assert.That(reloaded.Progress.GetKnownSkillIds(_monster), Is.EqualTo(progression.Take(6).Select(skill => skill.Id)));
            Assert.That(session.LastBattleProgression.Single().NewSkills, Is.EqualTo(progression.Skip(1).Take(5)));
            for (int slot = 1; slot < 4; slot++)
            {
                string autoEquipped = progression[slot].Id;
                Assert.That(reloaded.GetPendingSkillUnlockSlot(_monster.Id, autoEquipped), Is.EqualTo(slot));
                Assert.That(reloaded.TryRevealSkillUnlock(_monster.Id, autoEquipped), Is.True, reloaded.LastError);
            }
            string offered = progression[4].Id;
            string previous = progression[2].Id;
            Assert.That(reloaded.GetPendingSkillUnlockSlot(_monster.Id, offered), Is.EqualTo(WorldSession.PendingSkillChoice));
            Assert.That(reloaded.TryResolveSkillUnlock(_monster.Id, offered, 2, previous, _monster.Id, catalog), Is.False);
            Assert.That(reloaded.TryRevealSkillUnlock(_monster.Id, offered), Is.True, reloaded.LastError);
            reloaded = new WorldSession(_path);
            Assert.That(reloaded.HasRevealedSkillUnlock(_monster.Id, offered), Is.True);
            Assert.That(reloaded.TryResolveSkillUnlock(_monster.Id, offered, 2, progression[1].Id, _monster.Id, catalog), Is.False);
            Assert.That(reloaded.TryResolveSkillUnlock(_monster.Id, offered, 2, previous, _monster.Id, catalog), Is.True, reloaded.LastError);
            Assert.That(reloaded.TryResolveSkillUnlock(_monster.Id, offered, 2, previous, _monster.Id, catalog), Is.False);
            var committed = new WorldSession(_path);
            Assert.That(committed.Progress.GetEquippedSkills(_monster)[2].Id, Is.EqualTo(offered));
            Assert.That(committed.Progress.GetKnownSkillIds(_monster), Does.Contain(previous));
            Assert.That(committed.GetPendingProgression(catalog).Single().NewSkills, Is.EqualTo(new[] { progression[5] }));
            Assert.That(committed.Progress.GetItemCount(ItemIds.LearnSkillItem), Is.Zero);
        }

        [Test]
        public void SkippedSkillStaysUnlockedAndPaidReplacementIsAtomicAndIdempotent()
        {
            var session = ResolveSkillUnlockBattle(1);
            var catalog = new[] { _monster };
            var progression = SkillLearning.Progression(_monster);
            string offered = progression[4].Id, previous = progression[0].Id;
            Assert.That(Learn(session, offered, 0), Is.False, "Ordinary training cannot bypass the pending free offer.");
            foreach (var skill in session.GetPendingProgression(catalog).Single().NewSkills)
            {
                if (session.GetPendingSkillUnlockSlot(_monster.Id, skill.Id) == WorldSession.PendingSkillChoice)
                    Assert.That(session.TryResolveSkillUnlock(_monster.Id, skill.Id, -1, null, _monster.Id, catalog), Is.True);
                else Assert.That(session.TryRevealSkillUnlock(_monster.Id, skill.Id), Is.True);
            }
            session = new WorldSession(_path);
            Assert.That(session.HasPendingProgression, Is.False);
            Assert.That(session.Progress.GetKnownSkillIds(_monster), Does.Contain(offered));
            Assert.That(session.Progress.GetEquippedSkills(_monster).Select(skill => skill.Id), Is.EqualTo(progression.Take(4).Select(skill => skill.Id)));
            Assert.That(session.Progress.GetItemCount(ItemIds.LearnSkillItem), Is.EqualTo(1));
            WorldProgress before = session.Progress;

            File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(session.TryLearnSkill(_monster.Id, offered, 0, previous, _monster.Id, catalog, "learn-skipped"), Is.False);
            Assert.That(session.Progress, Is.SameAs(before));
            Assert.That(before.GetItemCount(ItemIds.LearnSkillItem), Is.EqualTo(1));
            Assert.That(before.GetEquippedSkills(_monster)[0].Id, Is.EqualTo(previous));
            Directory.Delete(_path);
            Assert.That(session.TryLearnSkill(_monster.Id, offered, 0, progression[1].Id, _monster.Id, catalog, "stale-confirmation"), Is.False);
            Assert.That(session.Progress.GetItemCount(ItemIds.LearnSkillItem), Is.EqualTo(1));
            Assert.That(session.TryLearnSkill(_monster.Id, offered, 0, previous, _monster.Id, catalog, "learn-skipped"), Is.True, session.LastError);

            var reloaded = new WorldSession(_path);
            Assert.That(reloaded.TryLearnSkill(_monster.Id, offered, 0, previous, _monster.Id, catalog, "learn-skipped"), Is.True);
            Assert.That(reloaded.Progress.GetItemCount(ItemIds.LearnSkillItem), Is.Zero);
            Assert.That(reloaded.Progress.GetEquippedSkills(_monster)[0].Id, Is.EqualTo(offered));
            Assert.That(reloaded.Progress.GetKnownSkillIds(_monster), Does.Contain(previous));
            Assert.That(Learn(reloaded, previous, 0), Is.False);
            Assert.That(reloaded.LastError, Does.Contain("Skill Memory Tome"));
        }

        [Test]
        public void AReceiptBeyondSavedExperienceIsRejectedWithoutRewritingTheJourney()
        {
            const string saved = "{\"version\":15,\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":0}]," +
                "\"pendingProgression\":[{\"monsterId\":\"leafkit\",\"beforeExperience\":0,\"afterExperience\":1080," +
                "\"evolutionStages\":[2],\"skillUnlocks\":[]}]}";
            File.WriteAllText(_path, saved);
            var session = new WorldSession(_path);
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.Save(), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
        }

        [Test]
        public void ConsumableExperiencePersistsEvolutionAndSkillEventsUntilEachIsHandled()
        {
            SetSimultaneousUnlocks();
            for (int i = 1; i <= 5; i++) _monster.SkillUnlockLevels[i] = GameBalance.Current.EvolutionTwo;
            var catalog = new[] { _monster };
            int startExperience = MonsterGrowth.ExperienceForLevel(GameBalance.Current.EvolutionTwo) - 1;
            File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion +
                ",\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" + startExperience + "}]," +
                "\"inventory\":[{\"itemId\":\"growth-berry\",\"count\":1}]}");
            var session = new WorldSession(_path);
            Assert.That(session.TryUseMonsterItem(CommerceCatalog.Load(), ItemIds.GrowthBerry, _monster.Id,
                _monster.Id, catalog, "earned-evolution"), Is.True, session.LastError);
            var reloaded = new WorldSession(_path);
            var record = reloaded.GetPendingProgression(catalog).Single();
            Assert.That(record.FinalLevel, Is.EqualTo(GameBalance.Current.EvolutionTwo));
            Assert.That(record.NewSkills.Count, Is.EqualTo(5));
            Assert.That(record.Evolutions.Count, Is.Positive);
            foreach (var evolution in record.Evolutions)
                Assert.That(reloaded.TryCompleteEvolution(_monster.Id, evolution.Stage), Is.True, reloaded.LastError);
            reloaded = new WorldSession(_path);
            Assert.That(reloaded.GetPendingProgression(catalog).Single().Evolutions, Is.Empty);
            Assert.That(reloaded.GetPendingProgression(catalog).Single().NewSkills, Is.EqualTo(record.NewSkills));
            foreach (var skill in record.NewSkills)
            {
                Assert.That(reloaded.TryRevealSkillUnlock(_monster.Id, skill.Id), Is.True, reloaded.LastError);
                if (reloaded.GetPendingSkillUnlockSlot(_monster.Id, skill.Id) == WorldSession.PendingSkillChoice)
                    Assert.That(reloaded.TryResolveSkillUnlock(_monster.Id, skill.Id, -1, null, _monster.Id, catalog), Is.True);
            }
            reloaded = new WorldSession(_path);
            Assert.That(reloaded.HasPendingProgression, Is.False);
            Assert.That(reloaded.TryRecoverCompanions(_monster.Id, catalog), Is.True);
            Assert.That(new WorldSession(_path).GetPendingProgression(catalog), Is.Empty);
            Assert.That(reloaded.Progress.GetMonsterLevel(_monster.Id), Is.EqualTo(record.FinalLevel));
            Assert.That(reloaded.Progress.GetKnownSkillIds(_monster).Count, Is.EqualTo(6));
        }

        [Test]
        public void ReceiptPartsAnUpdateCanNoLongerPresentAreDroppedInsteadOfBlockingTheCompanion()
        {
            var session = ResolveSkillUnlockBattle(1);
            var catalog = new[] { _monster };
            var progression = SkillLearning.Progression(_monster);
            // A later catalog moves the two offered moves outside this receipt's level 4 to 5 range.
            _monster.SkillUnlockLevels[4] = _monster.SkillUnlockLevels[5] = 100;
            var record = session.GetPendingProgression(catalog).Single();
            Assert.That(record.NewSkills.Select(skill => skill.Id), Is.EqualTo(progression.Skip(1).Take(3).Select(skill => skill.Id)));
            foreach (var skill in record.NewSkills)
                Assert.That(session.TryRevealSkillUnlock(_monster.Id, skill.Id), Is.True, session.LastError);
            Assert.That(session.HasPendingProgressionFor(_monster.Id), Is.False, "Only presentable parts may keep the companion waiting.");
            Assert.That(new WorldSession(_path).HasPendingProgression, Is.False);

            session = ResolveSkillUnlockBattle(1);
            for (int i = 1; i < _monster.SkillUnlockLevels.Length; i++) _monster.SkillUnlockLevels[i] = 100;
            Assert.That(session.GetPendingProgression(catalog), Is.Empty);
            Assert.That(session.HasPendingProgressionFor(_monster.Id), Is.False);
            Assert.That(session.Save(), Is.True, session.LastError);
            Assert.That(new WorldSession(_path).HasPendingProgression, Is.False, "The discarded receipt is saved with the next commit.");
        }

        [Test]
        public void UnlocksFillSavedSlotsWhoseMovesWereRetiredAndNeverDuplicateAnEquippedMove()
        {
            SetSimultaneousUnlocks();
            var progression = SkillLearning.Progression(_monster);
            File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" +
                (MonsterGrowth.ExperienceForLevel(5) - 1) + "}],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":7}]," +
                "\"equippedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":[\"" + progression[0].Id + "\",\"retired-b\",\"" +
                progression[2].Id + "\",\"retired-d\"],\"fixedSlots\":true}]}");
            var session = new WorldSession(_path);
            Assert.That(session.Progress.GetEquippedSkills(_monster).Count(skill => skill != null), Is.EqualTo(1),
                "A saved move above the companion's level and retired moves are both unavailable before the level-up.");
            var map = Map(); map.Nodes[0].Level = 4;
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            WinBattle(session);

            var reloaded = new WorldSession(_path);
            Assert.That(reloaded.Progress.GetEquippedSkills(_monster).Select(skill => skill?.Id),
                Is.EqualTo(new[] { progression[0].Id, progression[1].Id, progression[2].Id, progression[3].Id }));
            Assert.That(reloaded.GetPendingSkillUnlockSlot(_monster.Id, progression[1].Id), Is.EqualTo(1));
            Assert.That(reloaded.GetPendingSkillUnlockSlot(_monster.Id, progression[2].Id), Is.EqualTo(2),
                "A move already saved in a slot is revealed there instead of being equipped twice.");
            Assert.That(reloaded.GetPendingSkillUnlockSlot(_monster.Id, progression[3].Id), Is.EqualTo(3));
            Assert.That(reloaded.GetPendingSkillUnlockSlot(_monster.Id, progression[4].Id), Is.EqualTo(WorldSession.PendingSkillChoice));
        }

        [Test]
        public void AFixedLoadoutWhoseEveryMoveWasRetiredStillBattlesWithoutRewritingItsSlots()
        {
            string saved = "{\"version\":15,\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" +
                MonsterGrowth.ExperienceForLevel(20) + "}],\"equippedSkills\":[{\"monsterId\":\"leafkit\",\"skillIds\":" +
                "[\"gone-a\",\"gone-b\",\"gone-c\",\"gone-d\"],\"fixedSlots\":true}]}";
            File.WriteAllText(_path, saved);
            var session = new WorldSession(_path);
            var equipped = session.Progress.GetEquippedSkills(_monster).Where(skill => skill != null).ToArray();
            Assert.That(equipped, Is.Not.Empty, "Battle entry needs at least one known move.");
            Assert.That(equipped.All(skill => session.Progress.GetKnownSkillIds(_monster).Contains(skill.Id)), Is.True);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
            Assert.That(session.Save(), Is.True, session.LastError);
            Assert.That(File.ReadAllText(_path), Does.Contain("gone-a"), "Reading fallbacks never rewrites the saved slots.");
        }

        [Test]
        public void AcknowledgedReceiptsResumeWithoutReplayingTheirGrowth()
        {
            var session = ResolveSkillUnlockBattle(1);
            var catalog = new[] { _monster };
            var progression = SkillLearning.Progression(_monster);
            Assert.That(new WorldSession(_path).GetPendingProgression(catalog).Single().GrowthPresented, Is.False,
                "An unseen receipt plays its EXP and level growth first.");
            Assert.That(session.TryRevealSkillUnlock(_monster.Id, progression[1].Id), Is.True, session.LastError);
            var resumed = new WorldSession(_path).GetPendingProgression(catalog).Single();
            Assert.That(resumed.GrowthPresented, Is.True);
            Assert.That(resumed.NewSkills, Has.No.Member(progression[1]));
            Assert.That(resumed.NewSkills, Has.Member(progression[4]));
        }

        private bool Learn(WorldSession session, string skillId, int slot)
        {
            string expected = slot >= 0 && slot < 4 ? session.Progress.GetEquippedSkills(_monster)[slot]?.Id : null;
            return session.TryLearnSkill(_monster.Id, skillId, slot, expected, _monster.Id,
                new[] { _monster }, Guid.NewGuid().ToString("N"));
        }

        private WorldSession ResolveSkillUnlockBattle(int learnItems)
        {
            SetSimultaneousUnlocks();
            var session = Session(4, MonsterGrowth.ExperienceForLevel(5) - 1, learnItems);
            var map = Map(); map.Nodes[0].Level = 4;
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
            WinBattle(session);
            return session;
        }

        private BattleState CreateWinningBattle(WorldSession session)
        {
            _monster.Attack = 10000;
            return session.CreateBattle(_monster.Id, new[] { _monster }, 42);
        }

        private void WinBattle(WorldSession session)
        {
            var battle = CreateWinningBattle(session);
            Assert.That(session.TryBattleAttack(battle), Is.True, session.LastError);
            Assert.That(battle.Victory, Is.True);
        }

        private void SetSimultaneousUnlocks()
        {
            _monster.SkillUnlockLevels = Enumerable.Range(0, _monster.SkillProgression.Length)
                .Select(index => index == 0 ? 1 : index < 6 ? 5 : 100).ToArray();
        }

        private WorldSession Session(int level,int? experienceOverride=null, int learnItems=0)
        {
            File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" +
                (experienceOverride??MonsterGrowth.ExperienceForLevel(level)) + "}],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":7}]" +
                (learnItems > 0 ? ",\"inventory\":[{\"itemId\":\"learn-skill-item\",\"count\":" + learnItems + "}]" : string.Empty) + "}");
            return new WorldSession(_path);
        }
        private MonsterDefinition Monster(string id)
        {
            string template = id == "aquafin" ? "aquafin" : "leafkit";
            var authored = AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/" + template + ".asset");
            var monster = Object.Instantiate(authored); _assets.Add(monster);
            monster.Id = monster.DisplayName = id; monster.MaxHp = 60; monster.Attack = 12; monster.Passive = PassiveKind.None; return monster;
        }
        private MapDefinition Map()
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>(); _assets.Add(map); map.Id = "training-map";
            map.EncounterPool = new[] { Monster("aquafin") };
            map.Nodes = new[] { new MapNodeDefinition { Id = "wild", Trigger = NodeTrigger.Wild, NeighborNodeIds = new[] { "trail" } },
                new MapNodeDefinition { Id = "trail", NeighborNodeIds = new[] { "wild" } } };
            return map;
        }
        [Serializable] private sealed class SaveHeader { public int version; }
        [Serializable] private sealed class SkillSave { public string monsterId; public string[] skillIds; }
        [Serializable] private sealed class TrainingSave { public SkillSave[] learnedSkills; public SkillSave[] equippedSkills; }
    }
}
