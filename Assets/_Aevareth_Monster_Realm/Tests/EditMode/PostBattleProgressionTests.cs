using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class PostBattleProgressionTests
    {
        private string _path;
        private MonsterDefinition _monster;
        [SetUp] public void SetUp()
        {
            _path = Path.Combine(Path.GetTempPath(), "aevareth-receipt-" + Guid.NewGuid().ToString("N") + ".json");
            _monster = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset"));
            _monster.Id = "receipt-companion"; _monster.DisplayName = "Receipt Companion";
            _monster.EvolutionFront = new Sprite[5];
        }
        [TearDown] public void TearDown() { Object.DestroyImmediate(_monster); if (File.Exists(_path)) File.Delete(_path); }

        [Test] public void ExistingMonsterDefinitionsDefaultToCommonLegacyAcquisition()
        {
            Assert.That(_monster.Type, Is.EqualTo(MonsterType.Common));
            Assert.That(_monster.AcquisitionMethods, Is.EqualTo(MonsterAcquisitionMethods.Legacy));
            Assert.That(_monster.LockedEvolutionStage, Is.Zero);
            Assert.That(_monster.ShopPriceOverride, Is.Zero);
            Assert.That(_monster.EncounterLevelOverride, Is.Zero);
            Assert.That(_monster.AcquiredLevelOverride, Is.Zero);
        }

        [Test] public void AnOrdinaryGainKeepsItsExactStartingAndEndingExp()
        {
            object record = Create(10, 25);
            Assert.That(Value(record, "BeforeExperience"), Is.EqualTo(10));
            Assert.That(Value(record, "AfterExperience"), Is.EqualTo(25));
            Assert.That(Value(record, "EarnedExperience"), Is.EqualTo(15));
            Assert.That(List(record, "Levels").Count, Is.Zero);
        }
        [Test] public void MultipleLevelsKeepExcessExpAndEveryEvolutionAndManualPoint()
        {
            int before = MonsterGrowth.ExperienceForLevel(9), after = MonsterGrowth.ExperienceForLevel(21) + 17;
            object record = Create(before, after);
            Assert.That(List(record, "Levels").Count, Is.EqualTo(12));
            Assert.That(List(record, "Evolutions").Count, Is.EqualTo(2));
            Assert.That(Value(record, "AfterExperience"), Is.EqualTo(after));
            Assert.That(Value(record, "PointsEarned"), Is.EqualTo(22));
            Assert.That(Value(record, "FreeStatPoints"), Is.EqualTo(MonsterGrowth.PointBudget(21, 5)));
        }
        [TestCase(2,1)][TestCase(3,2)][TestCase(4,3)][TestCase(5,4)]
        public void OnlyProducedFormsCanEvolve(int forms, int expected)
        {
            _monster.EvolutionFront = new Sprite[forms];
            object record = Create(0, MonsterGrowth.MaxExperience);
            Assert.That(List(record, "Evolutions").Count, Is.EqualTo(expected));
            Assert.That(Value(record, "PointsEarned"), Is.EqualTo(99 + expected * 5));
            Assert.That(Value(record, "FinalStage"), Is.EqualTo(forms));
        }
        [Test] public void AMaxLevelCompanionCreatesANoGainSummaryWithoutAnotherLevel()
        {
            object record = Create(MonsterGrowth.MaxExperience, MonsterGrowth.MaxExperience);
            Assert.That(Value(record, "EarnedExperience"), Is.Zero);
            Assert.That(List(record, "Levels").Count, Is.Zero);
            Assert.That(List(record, "Evolutions").Count, Is.Zero);
            Assert.That(Value(record, "PointsEarned"), Is.Zero);
        }
        [TestCase(false)] [TestCase(true)]
        public void GuardianKeepsItsFifthFormWithoutReceivingBossLevelStatsOrFakeEvolutions(bool canonicalArtwork)
        {
            var texture = new Texture2D(2, 1);
            var front = Sprite.Create(texture, new Rect(0, 0, 1, 1), Vector2.one * .5f);
            var back = Sprite.Create(texture, new Rect(1, 0, 1, 1), Vector2.one * .5f);
            try
            {
                Assert.That(_monster.Type, Is.EqualTo(MonsterType.Common));
                var commonStats = MonsterStats.For(_monster, 1);
                _monster.Type = MonsterType.AncientGuardian;
                _monster.EvolutionFront[4] = front;
                _monster.EvolutionBack = new Sprite[5]; _monster.EvolutionBack[4] = back;
                _monster.BattlePresentation = new MonsterBattlePresentation[5];
                if (canonicalArtwork) _monster.BattlePresentation[4] = MonsterBattlePresentation.Grounded;
                Sprite expectedBack = canonicalArtwork ? front : back;
                Assert.That(_monster.GetEvolutionStage(1), Is.EqualTo(5));
                Assert.That(_monster.GetEvolutionStage(100), Is.EqualTo(5));
                Assert.That(_monster.GetFrontForLevel(1), Is.SameAs(front));
                Assert.That(_monster.GetBackForLevel(1), Is.SameAs(expectedBack));
                var stats = MonsterStats.For(_monster, 1);
                Assert.That(stats.MaxHp, Is.EqualTo(commonStats.MaxHp));
                Assert.That(stats.Offence, Is.EqualTo(commonStats.Offence));
                Assert.That(stats.Defence, Is.EqualTo(commonStats.Defence));
                Assert.That(MonsterGrowth.PointBudget(1, 5), Is.Zero);
                var receipt = MonsterProgressionRecord.Preview(_monster, 0, MonsterGrowth.ExperienceForLevel(10));
                Assert.That(receipt.InitialStage, Is.EqualTo(5));
                Assert.That(receipt.FinalStage, Is.EqualTo(5));
                Assert.That(receipt.Evolutions, Is.Empty);
                Assert.That(receipt.PointsEarned, Is.EqualTo(MonsterGrowth.PointBudget(10, 5)));
                var entry = new MonsterCodexIndex(new[] { _monster }, null, new WorldProgress(), _monster.Id).Entries[0];
                Assert.That(entry.CompanionStage, Is.EqualTo(5), "An unanchored legacy Guardian keeps its owned form.");
                Assert.That(entry.Forms.Count, Is.EqualTo(5));
                Assert.That(entry.Forms[4].Stage, Is.EqualTo(5));
                Assert.That(entry.Forms[4].Unlocked, Is.True);
                Assert.That(entry.Forms[4].Front, Is.SameAs(front));
                Assert.That(entry.Forms[4].Back, Is.SameAs(expectedBack));
            }
            finally { Object.DestroyImmediate(front); Object.DestroyImmediate(back); Object.DestroyImmediate(texture); }
        }
        [Test] public void SkillNoticesUseTheKnownSkillDifferenceFromSavedSnapshots()
        {
            object record = Create(MonsterGrowth.ExperienceForLevel(9), MonsterGrowth.ExperienceForLevel(40));
            Assert.That(List(record, "NewSkills").Count, Is.GreaterThanOrEqualTo(2));
            foreach (BattleSkill skill in List(record, "NewSkills")) Assert.That(BattleSkills.Find(skill.Id), Is.SameAs(skill));
        }
        [Test] public void AJumpToTheLevelCapNotifiesEachSkillAtItsOwnMilestone()
        {
            var record = MonsterProgressionRecord.Create(_monster, Progress(0), Progress(MonsterGrowth.MaxExperience));
            Assert.That(record.FinalLevel, Is.EqualTo(100));
            var progression = SkillLearning.Progression(_monster);
            Assert.That(record.NewSkills.Count, Is.EqualTo(progression.Count - 1),
                "The level-one opening skill is already known in the before snapshot.");
            foreach (var step in record.Levels)
            {
                var expected = progression.Where(skill => step.Level > 1 &&
                    SkillLearning.UnlockLevel(_monster, skill) == step.Level).Select(skill => skill.Id).ToArray();
                Assert.That(step.NewSkills.Select(skill => skill.Id), Is.EqualTo(expected), "level " + step.Level);
            }
        }
        [Test] public void ReceiptsAreReadOnlyAndNeverAllocateOrSavePoints()
        {
            WorldProgress before = Progress(0), after = Progress(100);
            string saved = File.ReadAllText(_path);
            object record = Create(before, after);
            Assert.That(before.GetMonsterExperience(_monster.Id), Is.Zero);
            Assert.That(after.GetAllocation(_monster.Id).Total, Is.Zero);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
            Assert.Throws<NotSupportedException>(() => List(record, "Levels").Clear());
        }
        [Test] public void ASessionHasAnEmptyReceiptQueueBeforeAnyCommittedBattle()
        {
            PropertyInfo property = typeof(WorldSession).GetProperty("LastBattleProgression");
            Assert.That(property, Is.Not.Null);
            Assert.That((IEnumerable)property.GetValue(new WorldSession()), Is.Empty);
        }
        private WorldProgress Progress(int experience)
        {
            File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"monsterExperience\":[{\"monsterId\":\"" + _monster.Id + "\",\"experience\":" + experience + "}]}");
            return new WorldSession(_path).Progress;
        }
        private object Create(int before, int after) => Create(Progress(before), Progress(after));
        private object Create(WorldProgress before, WorldProgress after)
        {
            Type type = typeof(WorldSession).Assembly.GetType("Aevareth.Adventure.MonsterProgressionRecord");
            Assert.That(type, Is.Not.Null, "Progression presentation needs an immutable committed receipt.");
            return type.GetMethod("Create").Invoke(null, new object[] {_monster, before, after});
        }
        private static object Value(object record, string property) => record.GetType().GetProperty(property).GetValue(record);
        private static IList List(object record, string property) => (IList)Value(record, property);
    }
}
