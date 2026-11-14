using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    /// <summary>
    /// The hybrid elemental learnsets: every monster keeps its four opening moves, then learns its own element's skills, then
    /// the others in their existing order, within the learnable slots. Shared by the per-skill asset tests through
    /// <see cref="AssertFollowsRule"/>.
    /// </summary>
    public sealed class ElementalLearnsetTests
    {
        private const string Monsters = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters";

        // The four authored opening sequences before the migration; the migration never changes an opening move.
        private static readonly string[][] Openings =
        {
            new[] { "grass-leaf-dart", "electric-lightning-dash", "grass-grove-focus", "grass-root-aegis" },
            new[] { "water-pressure-needle", "electric-lightning-strike", "air-skyfang-blitz", "grass-leaf-dart" },
            new[] { "electric-lightning-strike", "water-pressure-needle", "air-skyfang-blitz", "grass-leaf-dart" },
            new[] { "electric-lightning-dash", "grass-leaf-dart", "grass-grove-focus", "grass-root-aegis" },
        };

        internal static MonsterDefinition[] LoadMonsters()
        {
            var monsters = Directory.GetFiles(Monsters, "*.asset").Select(AssetDatabase.LoadAssetAtPath<MonsterDefinition>).ToArray();
            Assert.That(monsters, Has.Length.EqualTo(80));
            return monsters;
        }

        /// <summary>The per-skill checks: present once, learnable, and placed by the elemental rule.</summary>
        internal static void AssertFollowsRule(MonsterDefinition monster, BattleSkill skill)
        {
            Assert.That(monster.SkillProgression.Count(id => id == skill.Id), Is.EqualTo(1), monster.Id);
            Assert.That(SkillLearning.UnlockLevel(monster, skill), Is.InRange(1, MonsterGrowth.MaxLevel), monster.Id + " can learn " + skill.Id);
            Assert.That(ElementalLearnsets.IsOrdered(monster.Element, monster.SkillProgression), Is.True, monster.Id);
            if (monster.Element != skill.Element) return;
            int index = System.Array.IndexOf(monster.SkillProgression, skill.Id);
            Assert.That(monster.SkillProgression.Skip(ElementalLearnsets.StarterSkills).Take(System.Math.Max(0, index - ElementalLearnsets.StarterSkills))
                .All(id => ElementalLearnsets.ElementOf(id) == monster.Element), Is.True, monster.Id + ": own-element skills come first after the openings.");
        }

        [Test] public void EveryMonsterKeepsItsOpeningMovesThenLearnsItsOwnElementFirst()
        {
            foreach (var monster in LoadMonsters())
            {
                var progression = monster.SkillProgression;
                Assert.That(Openings.Any(opening => progression.Take(4).SequenceEqual(opening)), Is.True, monster.Id + " keeps an authored opening.");
                Assert.That(progression.Distinct().Count(), Is.EqualTo(progression.Length), monster.Id);
                Assert.That(progression.Length, Is.LessThanOrEqualTo(SkillLearning.MaximumAutomaticSkills), monster.Id);
                Assert.That(ElementalLearnsets.IsOrdered(monster.Element, progression), Is.True, monster.Id);
                Assert.That(progression, Is.EqualTo(ElementalLearnsets.Order(monster.Element, progression)), monster.Id + " is already in rule order.");
                foreach (string id in progression)
                    Assert.That(SkillLearning.UnlockLevel(monster, BattleSkills.Find(id)), Is.InRange(1, MonsterGrowth.MaxLevel), monster.Id + " " + id);
                foreach (var own in BattleSkills.All.Where(skill => skill.Element == monster.Element))
                    Assert.That(progression, Does.Contain(own.Id), monster.Id + " learns every skill of its own element.");
            }
        }

        [Test] public void OwnElementSkillsUnlockNoLaterThanAnyOtherNonOpeningSkill()
        {
            foreach (var monster in LoadMonsters())
            {
                var later = monster.SkillProgression.Skip(ElementalLearnsets.StarterSkills).Select(id => BattleSkills.Find(id)).ToArray();
                var own = later.Where(skill => skill.Element == monster.Element).Select(skill => SkillLearning.UnlockLevel(monster, skill)).DefaultIfEmpty(0).Max();
                var other = later.Where(skill => skill.Element != monster.Element).Select(skill => SkillLearning.UnlockLevel(monster, skill)).DefaultIfEmpty(int.MaxValue).Min();
                Assert.That(own, Is.LessThan(other), monster.Id);
            }
        }

        [Test] public void TheRuleOrdersAndAddsWithoutLosingOpeningsOrOwnElementSkills()
        {
            var shared = new[] { "grass-leaf-dart", "electric-lightning-dash", "grass-grove-focus", "grass-root-aegis", "grass-thornbind",
                "water-pressure-needle", "poison-venomglass-dart", "dark-moonclaw-rend", "poison-venom-rupture" };
            Assert.That(ElementalLearnsets.Order(MapElement.Poison, shared), Is.EqualTo(new[] { "grass-leaf-dart", "electric-lightning-dash",
                "grass-grove-focus", "grass-root-aegis", "poison-venomglass-dart", "poison-venom-rupture", "grass-thornbind",
                "water-pressure-needle", "dark-moonclaw-rend" }));
            Assert.That(ElementalLearnsets.Order(MapElement.Ice, shared), Is.EqualTo(shared), "No own-element skill: unchanged.");
            var poison = ElementalLearnsets.Order(MapElement.Poison, shared);
            var withPipeline = ElementalLearnsets.Add(MapElement.Poison, poison, "poison-toxic-spore-rain");
            Assert.That(System.Array.IndexOf(withPipeline, "poison-toxic-spore-rain"), Is.EqualTo(6), "A new own-element skill ends the own block.");
            Assert.That(ElementalLearnsets.Add(MapElement.Fire, shared, "poison-toxic-spore-rain").Last(), Is.EqualTo("poison-toxic-spore-rain"),
                "Another element's new skill is appended while a slot remains.");
            var full = Enumerable.Range(0, SkillLearning.MaximumAutomaticSkills).Select(i => i < 4 ? shared[i] : "grass-filler-" + i).ToArray();
            Assert.That(ElementalLearnsets.Add(MapElement.Fire, full, "poison-toxic-spore-rain"), Is.EqualTo(full), "A full progression skips other elements.");
            var crowded = ElementalLearnsets.Add(MapElement.Poison, full, "poison-toxic-spore-rain");
            Assert.That(crowded, Has.Length.EqualTo(SkillLearning.MaximumAutomaticSkills));
            Assert.That(crowded[4], Is.EqualTo("poison-toxic-spore-rain"), "An own-element skill displaces the last other-element skill.");
            Assert.That(crowded.Take(4), Is.EqualTo(full.Take(4)));
        }
    }
}
