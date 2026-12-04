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
            SkillLearning.Progression(monster).Where(skill => !skill.IsDivineSignature &&
                !MonsterSkillProgressionAuthoring.NativeStarterSkillIds.Contains(skill.Id));

        [Test] public void NativeStartersAndMajorityRemainWhileCrossElementSkillsAreCurated()
        {
            foreach(var monster in LoadPublishedMonsters())
            {
                var skills=ExistingRegularArsenal(monster).ToArray();
                var primary=EstablishedOpeningElement(monster);
                Assert.That(skills[0].Element,Is.EqualTo(primary),monster.Id);
                Assert.That(skills.Count(s=>s.Element==primary),Is.GreaterThanOrEqualTo(skills.Length*.7),monster.Id);
                Assert.That(skills.Any(s=>s.Element!=primary),Is.True,monster.Id);
                foreach(var skill in SkillLearning.Progression(monster).Where(skill => !skill.IsDivineSignature))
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
        [Test] public void ExplicitChoicesAllowOtherElementsButRejectUnknownsAndDuplicates()
        {
            var choices=new[]{"grass-leaf-dart","water-pressure-needle","grass-leaf-dart","unknown"};
            Assert.That(ElementalLearnsets.Order(MapElement.Grass,choices),Is.EqualTo(choices.Take(2)));
            Assert.That(ElementalLearnsets.Add(MapElement.Grass,choices,"electric-lightning-strike"),
                Is.EqualTo(new[]{"grass-leaf-dart","water-pressure-needle","electric-lightning-strike"}));
        }
    }
}
