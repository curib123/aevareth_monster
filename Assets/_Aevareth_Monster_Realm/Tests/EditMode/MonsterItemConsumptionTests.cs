using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterItemConsumptionTests
    {
        private const string HeroId = "leafkit";
        private const string Berry = "growth-berry";
        private const string Feast = "astral-feast";
        private const string Reset = "training-reset-seed";
        private const string SpentStats = ",\"statAllocations\":[{\"monsterId\":\"leafkit\",\"offence\":2,\"defence\":1,\"hp\":3,\"critical\":1}]";
        private const string SpentSkill = ",\"skillUses\":[{\"monsterId\":\"leafkit\",\"skillId\":\"grass-leaf-dart\",\"spent\":2}]";
        private string _directory, _path;
        private CommerceCatalog _items;
        private MonsterDefinition _hero, _other;
        private MonsterDefinition[] Monsters => new[] { _hero, _other };

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "AevarethMonsterItems", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "world.json");
            _items = AssetDatabase.LoadAssetAtPath<CommerceCatalog>(
                "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Commerce/CommerceCatalog.asset");
            _hero = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
            _other = ScriptableObject.CreateInstance<MonsterDefinition>();
            _other.Id = "unowned";
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_other);
            if (Directory.Exists(_path)) Directory.Delete(_path);
            foreach (string file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }

        [TestCase(Berry, 25)]
        [TestCase("spirit-fruit", 50)]
        [TestCase("elder-nectar", 100)]
        [TestCase(Feast, 200)]
        public void FoodUsesOneInitialLevelSpanAndStoresOneTransaction(string itemId, int percent)
        {
            int start = MonsterGrowth.ExperienceForLevel(18) + 7;
            WorldSession session = Load(itemId, start, hp: 23, extra: SpentSkill);
            ItemDefinition item = _items.FindItem(itemId);
            Assert.That(item?.Percent, Is.EqualTo(percent));
            int expected = (MonsterGrowth.ExperienceToNextLevel(start) * percent + 99) / 100;
            int uses = session.Progress.GetSkillUses(HeroId, BattleSkills.Find("grass-leaf-dart"));
            Assert.That(session.GetMonsterItemExperience(item, _hero), Is.EqualTo(expected));
            Assert.That(session.MonsterItemUseError(item, HeroId, HeroId, Monsters), Is.Empty);

            Assert.That(Use(session, itemId, "one-feeding"), Is.True, session.LastError);
            var reopened = new WorldSession(_path);
            Assert.That(reopened.Progress.GetMonsterExperience(HeroId), Is.EqualTo(start + expected));
            Assert.That(reopened.Progress.GetItemCount(itemId), Is.EqualTo(1));
            Assert.That(reopened.Progress.GetMonsterHp(_hero), Is.EqualTo(23));
            Assert.That(reopened.Progress.GetSkillUses(HeroId, BattleSkills.Find("grass-leaf-dart")), Is.EqualTo(uses));
            string committed = File.ReadAllText(_path);
            Assert.That(Use(reopened, itemId, "one-feeding"), Is.True, reopened.LastError);
            Assert.That(reopened.TryUseMonsterItem(_items, itemId, _other.Id, HeroId, Monsters, "one-feeding"), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(committed));
        }

        [Test]
        public void FoodStopsAtLevelOneHundredAndRejectsAnotherConsumption()
        {
            var session = Load(Feast, MonsterGrowth.MaxExperience - 4);
            ItemDefinition item = _items.FindItem(Feast);
            Assert.That(session.GetMonsterItemExperience(item, _hero), Is.EqualTo(4));
            Assert.That(Use(session, Feast, "reach-cap"), Is.True, session.LastError);
            Assert.That(session.Progress.GetMonsterExperience(HeroId), Is.EqualTo(MonsterGrowth.MaxExperience));
            string committed = File.ReadAllText(_path);
            Assert.That(session.GetMonsterItemExperience(item, _hero), Is.Zero);
            Assert.That(session.MonsterItemUseError(item, HeroId, HeroId, Monsters), Does.Contain("level 100"));
            Assert.That(Use(session, Feast, "above-cap"), Is.False);
            Assert.That(session.Progress.GetItemCount(Feast), Is.EqualTo(1));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(committed));
        }

        [Test]
        public void FoodQueuesTheExistingEvolutionAndSkillPresentationAndAutoFillsAnEmptySlot()
        {
            var session = Load(Berry, MonsterGrowth.ExperienceForLevel(10) - 1);
            BattleSkill unlocked = SkillLearning.Progression(_hero).Single(skill => SkillLearning.UnlockLevel(_hero, skill) == 10);
            Assert.That(session.Progress.GetEquippedSkills(_hero)[2], Is.Null);
            Assert.That(Use(session, Berry, "earn-growth"), Is.True, session.LastError);

            var reopened = new WorldSession(_path);
            Assert.That(reopened.Progress.GetMonsterLevel(HeroId), Is.EqualTo(10));
            Assert.That(reopened.Progress.GetEquippedSkills(_hero)[2], Is.SameAs(unlocked));
            var receipt = reopened.GetPendingProgression(Monsters).Single();
            Assert.That(receipt.MonsterId, Is.EqualTo(HeroId));
            Assert.That(receipt.NewSkills, Does.Contain(unlocked));
            Assert.That(receipt.Evolutions.Select(evolution => evolution.Stage), Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void FeastCrossesTwoLevelsAndPendingProgressTracksASecondFeedingAfterReload()
        {
            int start = MonsterGrowth.ExperienceForLevel(10) - 10;
            var session = Load(Feast, start, additionalItem: Berry);
            Assert.That(Use(session, Feast, "first-feast"), Is.True, session.LastError);
            var reopened = new WorldSession(_path);
            int afterFeast = start + 2 * MonsterGrowth.ExperienceToNextLevel(start);
            Assert.That(reopened.Progress.GetMonsterExperience(HeroId), Is.EqualTo(afterFeast));
            Assert.That(reopened.Progress.GetMonsterLevel(HeroId), Is.EqualTo(11));
            var firstReceipt = reopened.GetPendingProgression(Monsters).Single();
            Assert.That(firstReceipt.Levels.Select(step => step.Level), Is.EqualTo(new[] { 10, 11 }));
            Assert.That(firstReceipt.AfterStats.MaxHp, Is.EqualTo(reopened.Progress.GetMonsterStats(_hero).MaxHp));
            Assert.That(firstReceipt.Evolutions.Select(evolution => evolution.Stage), Is.EqualTo(new[] { 2 }));

            int berryExperience = reopened.GetMonsterItemExperience(_items.FindItem(Berry), _hero);
            Assert.That(Use(reopened, Berry, "follow-up-berry"), Is.True, reopened.LastError);
            var final = new WorldSession(_path);
            Assert.That(final.LastError, Is.Empty);
            Assert.That(final.Progress.GetMonsterLevel(HeroId), Is.EqualTo(11));
            var finalReceipt = final.GetPendingProgression(Monsters).Single();
            Assert.That(finalReceipt.BeforeExperience, Is.EqualTo(start));
            Assert.That(finalReceipt.AfterExperience, Is.EqualTo(afterFeast + berryExperience));
            Assert.That(finalReceipt.AfterExperience, Is.EqualTo(final.Progress.GetMonsterExperience(HeroId)));
            Assert.That(finalReceipt.Levels.Select(step => step.Level), Is.EqualTo(new[] { 10, 11 }));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(40)]
        public void ResetRefundsExactlyTheSpentPointsAndPreservesHealthAndMoves(int oldHp)
        {
            int experience = MonsterGrowth.ExperienceForLevel(20);
            var session = Load(Reset, experience, oldHp, SpentStats + SpentSkill);
            var stats = session.Progress.GetMonsterStats(_hero);
            int free = session.Progress.GetFreeStatPoints(_hero);
            int pointsSpent = session.Progress.GetAllocation(HeroId).Total;
            BattleSkill[] equipped = session.Progress.GetEquippedSkills(_hero).ToArray();
            int uses = session.Progress.GetSkillUses(HeroId, equipped[0]);
            Assert.That(pointsSpent, Is.GreaterThan(0));
            Assert.That(Use(session, Reset, "reset-stats"), Is.True, session.LastError);

            var reopened = new WorldSession(_path);
            Assert.That(reopened.Progress.GetAllocation(HeroId).Total, Is.Zero);
            Assert.That(reopened.Progress.GetFreeStatPoints(_hero), Is.EqualTo(free + pointsSpent));
            Assert.That(reopened.Progress.GetMonsterExperience(HeroId), Is.EqualTo(experience));
            Assert.That(reopened.Progress.GetEquippedSkills(_hero), Is.EqualTo(equipped));
            Assert.That(reopened.Progress.GetSkillUses(HeroId, equipped[0]), Is.EqualTo(uses));
            int newMax = reopened.Progress.GetMonsterStats(_hero).MaxHp;
            Assert.That(reopened.Progress.GetMonsterHp(_hero), Is.EqualTo(oldHp == 0 ? 0 : Math.Max(1, oldHp * newMax / stats.MaxHp)));
            Assert.That(reopened.Progress.GetItemCount(Reset), Is.EqualTo(1));
            Assert.That(Use(reopened, Reset, "reset-stats"), Is.True, reopened.LastError);
            Assert.That(Use(reopened, Reset, "nothing-to-reset"), Is.False);
            Assert.That(reopened.Progress.GetItemCount(Reset), Is.EqualTo(1));
        }

        [Test]
        public void UnownedTargetAndFailedSaveDoNotPublishAnyChanges()
        {
            var session = Load(Berry, MonsterGrowth.ExperienceForLevel(10) - 1);
            string original = File.ReadAllText(_path);
            Assert.That(session.TryUseMonsterItem(_items, Berry, _other.Id, HeroId, Monsters, "unowned-feeding"), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
            var before = session.Progress;
            File.Delete(_path);
            Directory.CreateDirectory(_path);
            Assert.That(Use(session, Berry, "retry-feeding"), Is.False);
            Assert.That(session.Progress, Is.SameAs(before));
            Assert.That(session.Progress.GetItemCount(Berry), Is.EqualTo(2));
            Assert.That(session.HasPendingProgression, Is.False);
            Directory.Delete(_path);
            Assert.That(Use(session, Berry, "retry-feeding"), Is.True, session.LastError);
            Assert.That(new WorldSession(_path).Progress.GetItemCount(Berry), Is.EqualTo(1));
        }

        [Test]
        public void UltimateEvolutionRequiresMatchingRelicAndPersistsExactlyOnce()
        {
            string relic = ItemIds.EvolutionRelicFor(_hero);
            const string wrong = "evolution-relic-umbral-hollow";
            Assert.That(_items.FindItem(relic)?.Effect, Is.EqualTo(ItemEffect.UltimateEvolution));
            var early = Load(relic, MonsterGrowth.ExperienceForLevel(20));
            Assert.That(Use(early, relic, "too-early"), Is.False);
            Assert.That(early.Progress.GetItemCount(relic), Is.EqualTo(2));
            var session = Load(relic, MonsterGrowth.MaxExperience, additionalItem: wrong);
            Assert.That(session.Progress.GetMonsterStage(_hero), Is.EqualTo(4));
            Assert.That(Use(session, wrong, "wrong-element"), Is.False);
            Assert.That(session.Progress.GetItemCount(wrong), Is.EqualTo(1));
            Assert.That(Use(session, relic, "unlock-ultimate"), Is.True, session.LastError);
            var reopened = new WorldSession(_path);
            Assert.That(reopened.Progress.GetMonsterStage(_hero), Is.EqualTo(5));
            Assert.That(reopened.Progress.GetMonsterExperience(HeroId), Is.EqualTo(MonsterGrowth.MaxExperience));
            Assert.That(reopened.Progress.GetItemCount(relic), Is.EqualTo(1));
            Assert.That(Use(reopened, relic, "unlock-ultimate"), Is.True, reopened.LastError);
            Assert.That(Use(reopened, relic, "repeat-ultimate"), Is.False);
            Assert.That(reopened.Progress.GetItemCount(relic), Is.EqualTo(1));
        }

        [Test]
        public void UltimateEvolutionSaveFailureKeepsRelicAndStageFour()
        {
            string relic = ItemIds.EvolutionRelicFor(_hero);
            var session = Load(relic, MonsterGrowth.ExperienceForLevel(40));
            Assert.That(session.Progress.GetMonsterStage(_hero), Is.EqualTo(4));
            File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(Use(session, relic, "retry-ultimate"), Is.False);
            Assert.That(session.Progress.GetItemCount(relic), Is.EqualTo(2));
            Assert.That(session.Progress.GetMonsterStage(_hero), Is.EqualTo(4));
            Directory.Delete(_path);
            Assert.That(Use(session, relic, "retry-ultimate"), Is.True, session.LastError);
            Assert.That(new WorldSession(_path).Progress.GetMonsterStage(_hero), Is.EqualTo(5));
        }

        private WorldSession Load(string itemId, int experience, int hp = 7, string extra = "", string additionalItem = null)
        {
            string inventory = "{\"itemId\":\"" + itemId + "\",\"count\":2}";
            if (additionalItem != null) inventory += ",{\"itemId\":\"" + additionalItem + "\",\"count\":1}";
            File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"inventory\":[" + inventory + "]," +
                "\"activeMonsterId\":\"leafkit\",\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" + experience +
                "}],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":" + hp + "}]" + extra + "}");
            return new WorldSession(_path);
        }

        private bool Use(WorldSession session, string itemId, string transaction) =>
            session.TryUseMonsterItem(_items, itemId, HeroId, HeroId, Monsters, transaction);
    }
}
