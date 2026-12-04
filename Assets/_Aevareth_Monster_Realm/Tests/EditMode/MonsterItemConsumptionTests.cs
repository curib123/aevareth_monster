using System;
using System.Collections.Generic;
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
        public void GrowthFoodAdvancesALevelCappedCapturedFormOncePerFeedingAndSurvivesReload()
        {
            const string form = ",\"monsterForms\":[{\"monsterId\":\"leafkit\",\"stage\":1,\"level\":100}]";
            var session = Load(Berry, MonsterGrowth.MaxExperience, extra: form);
            var item = _items.FindItem(Berry);
            var stats = session.Progress.GetMonsterStats(_hero);
            Assert.That(session.Progress.GetMonsterStage(_hero), Is.EqualTo(1));
            Assert.That(session.GetMonsterItemEvolutionStage(item, _hero), Is.EqualTo(2));

            File.Delete(_path);
            Directory.CreateDirectory(_path);
            Assert.That(Use(session, Berry, "first-form"), Is.False);
            Assert.That(session.Progress.GetMonsterStage(_hero), Is.EqualTo(1));
            Assert.That(session.Progress.GetItemCount(Berry), Is.EqualTo(2));
            Directory.Delete(_path);

            Assert.That(Use(session, Berry, "first-form"), Is.True, session.LastError);
            var reopened = new WorldSession(_path);
            Assert.That(reopened.LastError, Is.Empty);
            Assert.That(Use(reopened, Berry, "first-form"), Is.True, reopened.LastError);
            Assert.That(reopened.Progress.GetItemCount(Berry), Is.EqualTo(1));
            var receipt = reopened.GetPendingProgression(Monsters).Single();
            Assert.That(receipt.Evolutions.Single().BeforeStage, Is.EqualTo(1));
            Assert.That(receipt.Evolutions.Single().Stage, Is.EqualTo(2));
            Assert.That(receipt.EarnedExperience, Is.Zero);
            Assert.That(receipt.PointsEarned, Is.Zero);
            Assert.That(_hero.GetFamilyEvolutionBonus(2).HpPercent, Is.EqualTo(4));
            int secondFormHp = stats.MaxHp + (stats.MaxHp * 4 + 50) / 100;
            Assert.That(reopened.Progress.GetMonsterStats(_hero).MaxHp, Is.EqualTo(secondFormHp));
            Assert.That(receipt.AfterStats.MaxHp, Is.EqualTo(secondFormHp));
            Assert.That(Use(reopened, Berry, "final-form"), Is.False);
            Assert.That(reopened.TryCompleteEvolution(HeroId, 2), Is.True, reopened.LastError);
            Assert.That(Use(reopened, Berry, "final-form"), Is.True, reopened.LastError);

            var final = new WorldSession(_path);
            Assert.That(final.GetPendingProgression(Monsters).Single().Evolutions.Single().Stage, Is.EqualTo(3));
            Assert.That(final.Progress.GetMonsterStage(_hero), Is.EqualTo(3));
            var evolvedStats = final.Progress.GetMonsterStats(_hero);
            Assert.That(evolvedStats, Is.EqualTo(MonsterStats.For(_hero, MonsterGrowth.MaxLevel, stage: 3)));
            Assert.That(_hero.GetFamilyEvolutionBonus(3).HpPercent, Is.EqualTo(8));
            Assert.That(evolvedStats.MaxHp, Is.EqualTo(stats.MaxHp + (stats.MaxHp * 8 + 50) / 100));
            Assert.That(evolvedStats.CriticalChance, Is.EqualTo(stats.CriticalChance));
            Assert.That(evolvedStats.Offence, Is.GreaterThan(stats.Offence));
            Assert.That(evolvedStats.Defence, Is.GreaterThan(stats.Defence));
            Assert.That(final.Progress.GetItemCount(Berry), Is.Zero);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void DivineSignatureUnlockKeepsOneChoiceAcrossReloads(bool cappedEvolution)
        {
            const string id = "light-crownwake-roar";
            var signature = BattleSkillPipeline.Find(id);
            Assert.That(signature, Is.Not.Null);
            string hero = signature.DivineFamilyId;
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/" + hero + ".asset");
            Assert.That(monster, Is.Not.Null);
            var catalog = new[] { monster };
            // Exercise the real candidate when the test runs before its separate presentation promotion.
            var byId = Registry("ById");
            var signatures = Registry("DivineSignatures");
            bool temporary = BattleSkills.Find(id) == null;
            if (temporary)
            {
                signatures.Add(hero, signature);
                byId.Add(id, signature);
            }
            try
            {
                int experience = MonsterGrowth.MaxExperience - (cappedEvolution ? 0 : 1);
                File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion +
                    ",\"experienceCurve\":" + JsonUtility.ToJson(GameBalance.Current.ExperienceCurve) +
                    ",\"monsterExperience\":[{\"monsterId\":\"" + hero + "\",\"experience\":" + experience + "}]," +
                    "\"monsterForms\":[{\"monsterId\":\"" + hero + "\",\"stage\":" + (cappedEvolution ? 2 : 3) +
                    ",\"level\":" + MonsterGrowth.LevelFromExperience(experience) + "}]," +
                    "\"inventory\":[{\"itemId\":\"" + Berry + "\",\"count\":1}]}");
                var session = new WorldSession(_path);
                Assert.That(session.LastError, Is.Empty);
                Assert.That(session.Progress.GetKnownSkillIds(monster), Does.Not.Contain(id));
                var prior = session.Progress.GetEquippedSkills(monster).ToArray();
                Assert.That(prior.All(skill => skill != null), Is.True);
                Assert.That(session.TryLearnSkill(hero, id, 0, prior[0].Id, hero, catalog, "premature"), Is.False);
                Assert.That(session.LastError, Does.Contain("Stage 3"));

                Assert.That(session.TryUseMonsterItem(_items, Berry, hero, hero, catalog, "earn-third-form"), Is.True, session.LastError);
                var reopened = new WorldSession(_path);
                var receipt = reopened.GetPendingProgression(catalog).Single();
                Assert.That(receipt.EarnedExperience, Is.EqualTo(cappedEvolution ? 0 : 1));
                Assert.That(receipt.Evolutions.Select(step => step.Stage),
                    Is.EqualTo(cappedEvolution ? new[] { 3 } : Array.Empty<int>()));
                Assert.That(receipt.NewSkills.Where(skill => skill.IsDivineSignature).Select(skill => skill.Id), Is.EqualTo(new[] { id }));
                Assert.That(reopened.Progress.GetEquippedSkills(monster), Is.EqualTo(prior));
                Assert.That(reopened.TryCompleteEvolution(hero, 3), Is.True, reopened.LastError);

                var settledForm = new WorldSession(_path);
                Assert.That(settledForm.LastError, Is.Empty);
                receipt = settledForm.GetPendingProgression(catalog).Single();
                Assert.That(receipt.Evolutions, Is.Empty);
                Assert.That(receipt.NewSkills.Where(skill => skill.IsDivineSignature).Select(skill => skill.Id), Is.EqualTo(new[] { id }));
                Assert.That(settledForm.TryRevealSkillUnlock(hero, id), Is.True, settledForm.LastError);
                Assert.That(settledForm.TryResolveSkillUnlock(hero, id, 0, prior[0].Id, hero, catalog), Is.True, settledForm.LastError);
                foreach (var regular in receipt.NewSkills.Where(skill => !skill.IsDivineSignature))
                    Assert.That(settledForm.TryResolveSkillUnlock(hero, regular.Id, WorldSession.PendingSkillChoice,
                        null, hero, catalog), Is.True, settledForm.LastError);

                var final = new WorldSession(_path);
                Assert.That(final.GetPendingProgression(catalog), Is.Empty);
                Assert.That(final.Progress.GetEquippedSkills(monster).Select(skill => skill.Id),
                    Is.EqualTo(new[] { id }.Concat(prior.Skip(1).Select(skill => skill.Id))));
                Assert.That(final.Progress.GetSkillUses(hero, BattleSkills.Find(id)), Is.EqualTo(2));
                Assert.That(final.Progress.GetMonsterExperience(hero), Is.EqualTo(MonsterGrowth.MaxExperience));
            }
            finally
            {
                if (temporary)
                {
                    signatures.Remove(hero);
                    byId.Remove(id);
                }
            }

            Dictionary<string, BattleSkill> Registry(string field) => (Dictionary<string, BattleSkill>)typeof(BattleSkills)
                .GetField(field, BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        }

        [Test]
        public void FoodQueuesTheExistingEvolutionAndSkillPresentationAndAutoFillsAnEmptySlot()
        {
            int milestone = GameBalance.Current.EvolutionTwo;
            var session = Load(Berry, MonsterGrowth.ExperienceForLevel(milestone) - 1);
            BattleSkill unlocked = SkillLearning.Progression(_hero).Single(skill => SkillLearning.UnlockLevel(_hero, skill) == milestone);
            Assert.That(session.Progress.GetEquippedSkills(_hero)[3], Is.Null);
            Assert.That(Use(session, Berry, "earn-growth"), Is.True, session.LastError);

            var reopened = new WorldSession(_path);
            Assert.That(reopened.Progress.GetMonsterLevel(HeroId), Is.EqualTo(milestone));
            Assert.That(reopened.Progress.GetEquippedSkills(_hero)[3], Is.SameAs(unlocked));
            var receipt = reopened.GetPendingProgression(Monsters).Single();
            Assert.That(receipt.MonsterId, Is.EqualTo(HeroId));
            Assert.That(receipt.NewSkills, Does.Contain(unlocked));
            Assert.That(receipt.Evolutions.Select(evolution => evolution.Stage), Is.EqualTo(new[] { 2 }));
        }

        [Test]
        public void FeastCrossesTwoLevelsAndPendingProgressTracksASecondFeedingAfterReload()
        {
            int milestone = GameBalance.Current.EvolutionTwo;
            int start = MonsterGrowth.ExperienceForLevel(milestone) - 30;
            var session = Load(Feast, start, additionalItem: Berry);
            Assert.That(Use(session, Feast, "first-feast"), Is.True, session.LastError);
            var reopened = new WorldSession(_path);
            int afterFeast = start + 2 * MonsterGrowth.ExperienceToNextLevel(start);
            Assert.That(reopened.Progress.GetMonsterExperience(HeroId), Is.EqualTo(afterFeast));
            Assert.That(reopened.Progress.GetMonsterLevel(HeroId), Is.EqualTo(milestone + 1));
            var firstReceipt = reopened.GetPendingProgression(Monsters).Single();
            Assert.That(firstReceipt.Levels.Select(step => step.Level), Is.EqualTo(new[] { milestone, milestone + 1 }));
            Assert.That(firstReceipt.AfterStats.MaxHp, Is.EqualTo(reopened.Progress.GetMonsterStats(_hero).MaxHp));
            Assert.That(firstReceipt.Evolutions.Select(evolution => evolution.Stage), Is.EqualTo(new[] { 2 }));

            int berryExperience = reopened.GetMonsterItemExperience(_items.FindItem(Berry), _hero);
            Assert.That(Use(reopened, Berry, "follow-up-berry"), Is.True, reopened.LastError);
            var final = new WorldSession(_path);
            Assert.That(final.LastError, Is.Empty);
            Assert.That(final.Progress.GetMonsterLevel(HeroId), Is.EqualTo(milestone + 1));
            var finalReceipt = final.GetPendingProgression(Monsters).Single();
            Assert.That(finalReceipt.BeforeExperience, Is.EqualTo(start));
            Assert.That(finalReceipt.AfterExperience, Is.EqualTo(afterFeast + berryExperience));
            Assert.That(finalReceipt.AfterExperience, Is.EqualTo(final.Progress.GetMonsterExperience(HeroId)));
            Assert.That(finalReceipt.Levels.Select(step => step.Level), Is.EqualTo(new[] { milestone, milestone + 1 }));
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
        public void RetiredRelicsLeaveOldInventoryWithoutChangingOtherSavedItems()
        {
            const string relic = "evolution-relic-verdant-reach";
            int experience = MonsterGrowth.ExperienceForLevel(40);
            var session = Load(relic, experience, additionalItem: Berry);
            string legacySave = File.ReadAllText(_path);
            Assert.That(_items.IsValid, Is.True);
            Assert.That(_items.FindItem(relic), Is.Null);
            Assert.That(session.LastError, Is.Empty);
            Assert.That(session.Progress.GetItemCount(relic), Is.Zero);
            Assert.That(session.Progress.GetItemCount(Berry), Is.EqualTo(1));
            Assert.That(Use(session, relic, "retired-relic"), Is.False);
            Assert.That(session.TryPurchaseItem(_items, relic, 1, "retired-purchase"), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(legacySave));

            Assert.That(session.Save(), Is.True, session.LastError);
            var reopened = new WorldSession(_path);
            Assert.That(reopened.Progress.GetItemCount(relic), Is.Zero);
            Assert.That(reopened.Progress.GetItemCount(Berry), Is.EqualTo(1));
            Assert.That(reopened.Progress.GetMonsterExperience(HeroId), Is.EqualTo(experience));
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
