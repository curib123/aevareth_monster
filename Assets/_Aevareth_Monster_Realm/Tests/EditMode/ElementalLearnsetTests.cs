using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    public sealed class ElementalLearnsetTests
    {
        private const string Monsters = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters";
        private static readonly string[] WoodExpansionIds = { "wood-timberfall", "wood-bark-palisade" };
        private const string GrassVolleyId = "grass-leafsplit-volley";
        private const string MetalExpansionId = "metal-ferric-salvo";
        private const string CrystalExpansionId = "crystal-geode-eruption";
        private const string GlassExpansionId = "glass-shatter-bloom";
        private const string TechExpansionId = "tech-grid-shear";
        private const string WaterExpansionId = "water-undertow-collapse";
        private const string DragonicExpansionId = "dragonic-wyrmcoil-judgment";
        private const string MetalPierceId = "metal-seam-wedge";
        private const string WoodCadenceId = "wood-heartwood-cadence";
        private const string GlassWardId = "glass-clearvault-ward";
        internal static MonsterDefinition[] LoadPublishedMonsters()
        {
            var monsters = Directory.GetFiles(Monsters, "*.asset")
                .Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>).Where(monster => !monster.IsRetired).ToArray();
            var publishedIds = Aevareth.Editor.ElementalWorldContent.ReadProductionMonsters()
                .Where(family => !family.retired).Select(family => family.id);
            Assert.That(monsters.Select(monster => monster.Id), Is.EquivalentTo(publishedIds));
            return monsters;
        }
        internal static void AssertFollowsRule(MonsterDefinition monster,BattleSkill skill)
        {
            int count=monster.SkillProgression.Count(id=>id==skill.Id);
            Assert.That(count,Is.InRange(0,1),monster.Id);
            Assert.That(SkillLearning.UnlockLevel(monster,skill),count==0?Is.EqualTo(0):Is.InRange(1,100),monster.Id);
            Assert.That(ElementalLearnsets.IsOrdered(monster.Element,monster.SkillProgression),Is.True);
        }

        internal static MapElement EstablishedOpeningElement(MonsterDefinition monster)
        {
            switch (monster.Element)
            {
                case MapElement.Wood: return MapElement.Grass;
                case MapElement.Metal:
                case MapElement.Tech: return MapElement.Electric;
                case MapElement.Glass: return MapElement.Light;
                case MapElement.Crystal: return MapElement.Ice;
                default: return ElementalLearnsets.PrimaryLearnsetElement(monster);
            }
        }

        internal static IEnumerable<BattleSkill> ExistingRegularArsenal(MonsterDefinition monster) =>
            SkillLearning.Progression(monster).Where(skill => !MonsterSkillProgressionAuthoring.NativeStarterSkillIds.Contains(skill.Id) &&
                !WoodExpansionIds.Contains(skill.Id) && skill.Id != GrassVolleyId && skill.Id != MetalExpansionId &&
                skill.Id != CrystalExpansionId && skill.Id != GlassExpansionId && skill.Id != TechExpansionId &&
                skill.Id != WaterExpansionId && skill.Id != DragonicExpansionId &&
                skill.Id != WoodCadenceId && skill.Id != GlassWardId);

        [Test] public void WoodExpansionHasARealNativeUnlockAndRespectsTheExistingOpeners()
        {
            var woods = LoadPublishedMonsters().Where(monster => monster.Element == MapElement.Wood).ToArray();
            Assert.That(woods, Has.Length.EqualTo(7));
            foreach (var monster in woods)
            {
                Assert.That(monster.SkillUnlockLevels[0], Is.EqualTo(1), monster.Id);
                foreach (string id in WoodExpansionIds)
                {
                    var skill = BattleSkills.Find(id);
                    Assert.That(skill, Is.Not.Null, id);
                    int level = SkillLearning.UnlockLevel(monster, skill);
                    Assert.That(level, Is.InRange(skill.UnlockLevel, MonsterGrowth.MaxLevel), monster.Id + "/" + id);
                    Assert.That(SkillLearning.Eligible(skill, monster, level - 1, default), Is.False, monster.Id);
                    Assert.That(SkillLearning.Eligible(skill, monster, level, default), Is.True, monster.Id);
                }
            }
        }

        [Test] public void GrassFamiliesLearnLeafsplitVolleyAtLevelTwentyFive()
        {
            var volley = BattleSkills.Find(GrassVolleyId);
            Assert.That(volley, Is.Not.Null);
            Assert.That(BattleSkills.Find("grass-dawnpetal-mend"), Is.Null);
            Assert.That(BattleSkills.MigrateRetiredId("grass-dawnpetal-mend"), Is.EqualTo(GrassVolleyId));
            var families = LoadPublishedMonsters().Where(monster => monster.Element == MapElement.Grass).ToArray();
            Assert.That(families, Has.Length.EqualTo(7));
            foreach (var family in families)
            {
                Assert.That(SkillLearning.UnlockLevel(family, volley), Is.EqualTo(25), family.Id);
                Assert.That(SkillLearning.Eligible(volley, family, 24, default), Is.False, family.Id);
                Assert.That(SkillLearning.Eligible(volley, family, 25, default, nativeOnly: true), Is.True, family.Id);
            }
        }

        [Test] public void MetalFamiliesLearnFerricSalvoAtLevelFifty()
        {
            var salvo = BattleSkills.Find(MetalExpansionId);
            Assert.That(salvo, Is.Not.Null);
            var families = LoadPublishedMonsters().Where(monster => monster.Element == MapElement.Metal).ToArray();
            Assert.That(families, Has.Length.EqualTo(5));
            foreach (var family in families)
            {
                Assert.That(SkillLearning.UnlockLevel(family, salvo), Is.EqualTo(50), family.Id);
                Assert.That(SkillLearning.Eligible(salvo, family, 49, default), Is.False, family.Id);
                Assert.That(SkillLearning.Eligible(salvo, family, 50, default, nativeOnly: true), Is.True, family.Id);
            }
        }

        [Test] public void MetalFamiliesKeepTheirExistingSeamWedgeMilestoneAfterReforgeRetires()
        {
            var wedge = BattleSkills.Find(MetalPierceId);
            Assert.That(wedge, Is.Not.Null);
            Assert.That(BattleSkills.Find("metal-alloy-reforge"), Is.Null);
            Assert.That(BattleSkills.MigrateRetiredId("metal-alloy-reforge"), Is.EqualTo(MetalPierceId));
            var families = LoadPublishedMonsters().Where(monster => monster.Element == MapElement.Metal).ToArray();
            Assert.That(families, Has.Length.EqualTo(5));
            foreach (var family in families)
            {
                Assert.That(family.SkillProgression.Count(id => id == MetalPierceId), Is.EqualTo(1), family.Id);
                Assert.That(SkillLearning.UnlockLevel(family, wedge), Is.EqualTo(25), family.Id);
                Assert.That(SkillLearning.Eligible(wedge, family, 24, default), Is.False, family.Id);
                Assert.That(SkillLearning.Eligible(wedge, family, 25, default, nativeOnly: true), Is.True, family.Id);
            }
        }

        [TestCase(CrystalExpansionId, MapElement.Crystal, 50, "divine-amethyst-colossus,divine-gemcarapace,geodepaw,opalume")]
        [TestCase(GlassExpansionId, MapElement.Glass, 50, "glasswing,prismotter")]
        [TestCase(TechExpansionId, MapElement.Tech, 50, "bytebell,circuitbun,neonraptor,pulsefin,voltsable")]
        [TestCase(WaterExpansionId, MapElement.Water, 45, "mantarill,ringcoil")]
        [TestCase(DragonicExpansionId, MapElement.Dragonic, 50, "divine-skyribbon,garnetdrake,veildrake")]
        [TestCase(WoodCadenceId, MapElement.Wood, 65, "barkhart,boughowl,cedarhare,grovetort,mossleap")]
        public void TargetFormationsUnlockForReviewedFamiliesAtTheirMilestones(string skillId, MapElement element, int level, string familyIds)
        {
            var skill = BattleSkills.Find(skillId);
            Assert.That(skill, Is.Not.Null, skillId);
            var reviewed = familyIds.Split(',');
            var families = LoadPublishedMonsters().Where(monster => monster.Element == element && monster.SkillProgression.Contains(skillId)).ToArray();
            Assert.That(families.Select(monster => monster.Id), Is.SupersetOf(reviewed));
            foreach (var family in families)
            {
                int milestone = SkillLearning.UnlockLevel(family, skill);
                Assert.That(milestone, Is.InRange(skill.UnlockLevel, MonsterGrowth.MaxLevel), family.Id);
                if (reviewed.Contains(family.Id)) Assert.That(milestone, Is.EqualTo(level), family.Id);
                Assert.That(SkillLearning.Eligible(skill, family, milestone - 1, default), Is.False, family.Id);
                Assert.That(SkillLearning.Eligible(skill, family, milestone, default, nativeOnly: true), Is.True, family.Id);
                if (skillId == WaterExpansionId && reviewed.Contains(family.Id))
                    Assert.That(SkillLearning.UnlockLevel(family, BattleSkills.Find("water-waterlogged-drag")),
                        Is.InRange(1, milestone - 1), family.Id + " already knows its Soaked setup.");
            }
        }

        [Test] public void ClearvaultWardUsesTheFirstFreeGlassMilestoneFromLevelFifty()
        {
            var ward = BattleSkills.Find(GlassWardId);
            Assert.That(ward, Is.Not.Null);
            var families = LoadPublishedMonsters().Where(monster => monster.SkillProgression.Contains(GlassWardId)).ToArray();
            Assert.That(families.Select(monster => monster.Id), Is.EquivalentTo(new[] { "coilglass", "glasswing", "gleamgecko", "prismotter", "sharddrake" }));
            foreach (var family in families)
            {
                int bloomLevel = SkillLearning.UnlockLevel(family, BattleSkills.Find(GlassExpansionId));
                int level = bloomLevel == 50 ? 55 : 50;
                Assert.That(family.Element, Is.EqualTo(MapElement.Glass), family.Id);
                Assert.That(SkillLearning.UnlockLevel(family, ward), Is.EqualTo(level), family.Id);
                Assert.That(SkillLearning.Eligible(ward, family, level - 1, default), Is.False, family.Id);
                Assert.That(SkillLearning.Eligible(ward, family, level, default, nativeOnly: true), Is.True, family.Id);
            }
        }

        [Test] public void NativeStartersAndMajorityRemainWhileCrossElementSkillsAreCurated()
        {
            foreach(var monster in LoadPublishedMonsters())
            {
                var skills = SkillLearning.Progression(monster);
                var primary = EstablishedOpeningElement(monster);
                Assert.That(ExistingRegularArsenal(monster).First().Element, Is.EqualTo(primary), monster.Id);
                int nativeAndOpening = skills.Count(skill => skill.Element == monster.Element || skill.Element == primary);
                Assert.That(nativeAndOpening * 2, Is.GreaterThanOrEqualTo(skills.Count), monster.Id);
                Assert.That(skills.Any(skill => skill.Element != primary), Is.True, monster.Id);
                foreach(var skill in skills)
                    AssertFollowsRule(monster,skill);
            }
        }
        [Test] public void SeededDraftIsIdempotentAndNeverAssignsTheWholeCatalog()
        {
            foreach(var monster in LoadPublishedMonsters())
            {
                var draft = ElementalLearnsets.Randomize(monster,20261116);
                Assert.That(draft.Length,Is.InRange(4,SkillLearning.MaximumAutomaticSkills));
                var primary = ElementalLearnsets.PrimaryLearnsetElement(monster);
                if (primary == EstablishedOpeningElement(monster))
                    Assert.That(draft[0],Is.EqualTo(monster.SkillProgression[0]));
                else
                {
                    Assert.That(BattleSkills.Find(draft[0]).Element, Is.EqualTo(primary), monster.Id);
                    Assert.That(BattleSkills.Find(draft[0]).DealsDamage, Is.True, monster.Id);
                }
                Assert.That(ElementalLearnsets.Randomize(monster,20261116), Is.EqualTo(draft), monster.Id);
                Assert.That(draft.Distinct().Count(),Is.EqualTo(draft.Length));
                Assert.That(monster.SkillProgression.Length,Is.LessThan(BattleSkills.All.Count));
            }
        }

        [Test] public void InstanceBonusesVaryBySeedWithoutChangingAuthoredMilestones()
        {
            foreach (var monster in LoadPublishedMonsters())
            {
                var authored = SkillLearning.Progression(monster);
                var bonuses = ElementalLearnsets.ForInstance(monster, 1205);
                Assert.That(bonuses.Length, Is.EqualTo(ElementalLearnsets.MaximumInstanceSkills), monster.Id);
                Assert.That(ElementalLearnsets.ForInstance(monster, 1205).Select(unlock => (unlock.SkillId, unlock.Level)),
                    Is.EqualTo(bonuses.Select(unlock => (unlock.SkillId, unlock.Level))), monster.Id);
                Assert.That(Enumerable.Range(1205, 8)
                    .Select(seed => string.Join(",", ElementalLearnsets.ForInstance(monster, seed).Select(unlock => unlock.SkillId)))
                    .Distinct().Count(), Is.GreaterThan(1), monster.Id);

                var progression = SkillLearning.Progression(monster, bonuses);
                Assert.That(progression.Count, Is.EqualTo(authored.Count + bonuses.Length), monster.Id);
                var levels = progression.Select(skill => SkillLearning.UnlockLevel(monster, skill, bonuses)).ToArray();
                Assert.That(levels, Is.Ordered.Ascending.And.Unique, monster.Id);
                foreach (var skill in authored)
                    Assert.That(SkillLearning.UnlockLevel(monster, skill, bonuses), Is.EqualTo(SkillLearning.UnlockLevel(monster, skill)), skill.Id);

                var primary = ElementalLearnsets.PrimaryLearnsetElement(monster);
                var moves = bonuses.Select(unlock => BattleSkills.Find(unlock.SkillId)).ToArray();
                Assert.That(moves.Any(skill => skill.Element != primary), Is.True, monster.Id);
                Assert.That(moves.Select(skill => skill.PowerPercent), Is.Ordered.Ascending.And.Unique, monster.Id);
                foreach (var unlock in bonuses)
                {
                    var skill = BattleSkills.Find(unlock.SkillId);
                    Assert.That(skill.Type, Is.EqualTo(SkillType.Attack), skill.Id);
                    Assert.That(skill.UnlockLevel, Is.LessThanOrEqualTo(unlock.Level), skill.Id);
                    Assert.That(SkillLearning.UnlockLevel(monster, skill), Is.Zero, skill.Id);
                    Assert.That(SkillLearning.Eligible(skill, monster, unlock.Level - 1, default, instanceSkills: bonuses), Is.False, skill.Id);
                    Assert.That(SkillLearning.Eligible(skill, monster, unlock.Level, default, instanceSkills: bonuses), Is.True, skill.Id);
                }
            }
        }

        [Test] public void ExplicitChoicesAllowOtherElementsButRejectUnknownsAndDuplicates()
        {
            var choices=new[]{"grass-leaf-dart","water-pressure-needle","grass-leaf-dart","unknown"};
            Assert.That(ElementalLearnsets.Order(MapElement.Grass,choices),Is.EqualTo(choices.Take(2)));
            Assert.That(ElementalLearnsets.Add(MapElement.Grass,choices,"electric-lightning-strike"),
                Is.EqualTo(new[]{"grass-leaf-dart","water-pressure-needle","electric-lightning-strike"}));
        }
    }
}
