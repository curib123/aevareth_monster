using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The developer-only catalog of 70 prototype skills: its shape, its isolation from the game, and that every
    /// definition resolves a bounded, valid turn in the Editor lab.</summary>
    public sealed class SkillPrototypeCatalogTests
    {
        private static readonly string[] ElementNames = { "Land", "Air", "Electric", "Fire", "Ice", "Water", "Dark", "Light", "Poison", "Psychic" };
        private IReadOnlyList<SkillPrototype> _catalog;
        private readonly List<Object> _assets = new List<Object>();

        [OneTimeSetUp] public void Load() => _catalog = SkillPrototypeCatalog.Load();

        [TearDown] public void DestroyFixtures()
        {
            foreach (var asset in _assets) Object.DestroyImmediate(asset);
            _assets.Clear();
        }

        [Test] public void CatalogHoldsSeventyOriginalDefinitionsInTheRequestedShape()
        {
            Assert.That(_catalog.Count, Is.EqualTo(70));
            var byKind = _catalog.GroupBy(p => p.Skill.Kind).ToDictionary(g => g.Key, g => g.Count());
            Assert.That(byKind[SkillKind.Ranged], Is.EqualTo(29)); Assert.That(byKind[SkillKind.Direct], Is.EqualTo(19));
            Assert.That(byKind[SkillKind.Buff], Is.EqualTo(6)); Assert.That(byKind[SkillKind.Debuff], Is.EqualTo(6));
            Assert.That(byKind[SkillKind.Shield], Is.EqualTo(10));
            foreach (string element in ElementNames)
                Assert.That(_catalog.Count(p => p.Record.element == element), Is.EqualTo(7), element + " has seven prototypes.");
            Assert.That(_catalog.Select(p => p.Skill.Id).Distinct().Count(), Is.EqualTo(70));
            Assert.That(_catalog.Select(p => p.Skill.DisplayName).Distinct().Count(), Is.EqualTo(70));
            Assert.That(_catalog.Select(p => p.Record.animation).Distinct().Count(), Is.EqualTo(70), "Every skill has its own choreography.");
            foreach (var prototype in _catalog)
            {
                Assert.That(prototype.Readiness, Is.Not.EqualTo(SkillReadiness.ProductionReady));
                Assert.That(prototype.Skill.EnergyCost, Is.Zero, "Usage counts only, never energy.");
                Assert.That(prototype.Skill.Description, Is.Not.Empty);
                Assert.That(prototype.Record.sfx, Does.Contain("Five original phases"));
                if (prototype.Skill.Kind == SkillKind.Direct) StringAssert.Contains("returns and restores position", prototype.Record.animation);
                if (prototype.Skill.Kind == SkillKind.Ranged) StringAssert.Contains("stays at its anchor", prototype.Record.animation);
            }
        }

        [Test] public void WaveOneHoldsSevenPrototypesPerElementAllReadyForVisualProductionOrPromoted()
        {
            var wave = _catalog.Where(p => p.Record.wave == 1).ToArray();
            Assert.That(wave.Length, Is.EqualTo(_catalog.Count), "Every remaining prototype belongs to wave one.");
            foreach (string element in ElementNames) Assert.That(wave.Count(p => p.Record.element == element), Is.EqualTo(7), element);
            // A promoted record keeps its id and lab milestone and is marked Tested; see VenomRuptureTests.
            var promoted = new[] { "proto-poison-venom-rupture" }.Concat(BattleSkillPipeline.Promoted.Select(BattleSkillPipeline.PrototypeIdOf)).ToArray();
            Assert.That(wave.All(p => p.Readiness == (promoted.Contains(p.Record.id) ? SkillReadiness.Tested : SkillReadiness.ReadyForVisualProduction)), Is.True);
            var tested = typeof(ModularCombatEffectTests).GetMethods().SelectMany(m => m.GetCustomAttributes(typeof(TestAttribute), false).Length > 0 ? new[] { m } : Array.Empty<MethodInfo>()).Count();
            Assert.That(tested, Is.GreaterThanOrEqualTo(10), "The original wave-one mechanics have dedicated lab tests.");
        }

        [Test] public void SixtyPrototypesHaveTheirOwnAuthoredSequenceWithASignatureAndAFinish()
        {
            var authored = _catalog.Where(p => p.Record.animation.StartsWith("Sequence (~", StringComparison.Ordinal)).ToArray();
            Assert.That(authored.Length, Is.EqualTo(60));
            foreach (var prototype in authored)
            {
                // Ready for visual production, or Tested once the code-ready pipeline has produced and promoted it.
                var promoted = BattleSkillPipeline.Promoted.Select(BattleSkillPipeline.PrototypeIdOf).Contains(prototype.Record.id);
                Assert.That(prototype.Readiness, Is.EqualTo(promoted ? SkillReadiness.Tested : SkillReadiness.ReadyForVisualProduction), prototype.Skill.Id);
                StringAssert.Contains("Signature:", prototype.Record.animation, prototype.Skill.Id);
                StringAssert.Contains("Finish:", prototype.Record.animation, prototype.Skill.Id);
            }
        }

        [Test] public void PrototypesNeverReachProductionCatalogsLearnsetsOrShippedData()
        {
            foreach (var prototype in _catalog)
            {
                Assert.That(BattleSkills.Find(prototype.Skill.Id), Is.Null, prototype.Skill.Id);
                Assert.That(BattleSkills.IsAvailable(prototype.Skill.Id), Is.False);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:MonsterDefinition"))
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.That(monster.SkillProgression.Any(id => id.StartsWith(SkillPrototypeCatalog.IdPrefix, StringComparison.Ordinal)), Is.False, monster.Id);
                foreach (var prototype in _catalog.Take(5))
                    Assert.That(SkillLearning.Eligible(prototype.Skill, monster, 100, default), Is.False, "Prototypes are never learnable.");
            }
            Assert.That(SkillPrototypeCatalog.RelativePath, Does.Not.Contain("/Resources/"), "The catalog is never loaded into a player build.");
        }

        [Test] public void EveryPrototypeResolvesABoundedValidTurnInTheLab()
        {
            var capture = typeof(BattleState).GetMethod("CaptureSnapshot", BindingFlags.Instance | BindingFlags.NonPublic);
            var foe = BattleSkills.Find("grass-leaf-dart");
            foreach (var prototype in _catalog)
            {
                var player = Monster("hero", prototype.Skill.Element);
                var enemy = Monster("foe", MapElement.Grass);
                var battle = BattleLab.Create(player, enemy, 3, 30, 30, new[] { prototype.Skill }, new[] { foe });
                int enemyBefore = battle.EnemyHp;
                Assert.That(battle.TryUseSkill(0), Is.True, prototype.Skill.Id + ": " + battle.LastMessage);
                Assert.That(battle.GetSkillUses(0), Is.EqualTo(prototype.Skill.MaxUses - 1), prototype.Skill.Id + " spends exactly one use.");
                Assert.That(battle.LastPlayerDamage, Is.InRange(0, enemyBefore), prototype.Skill.Id);
                Assert.That(battle.LastPlayerHits, Is.InRange(0, SkillEffects.MaxHits), prototype.Skill.Id);
                if (prototype.Skill.DealsDamage) Assert.That(battle.LastPlayerDamage + battle.LastPlayerShieldAbsorbed, Is.GreaterThan(0), prototype.Skill.Id + " lands its hit.");
                Assert.That(battle.PlayerHp, Is.InRange(0, battle.PlayerMaxHp)); Assert.That(battle.EnemyHp, Is.InRange(0, battle.EnemyMaxHp));
                var snapshot = (BattleSnapshot)capture.Invoke(battle, null);
                Assert.That(snapshot.IsValid, Is.True, prototype.Skill.Id + " leaves a valid checkpoint state.");
            }
        }

        private MonsterDefinition Monster(string id, MapElement element)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id = id; monster.DisplayName = id; monster.Element = element;
            monster.MaxHp = 400; monster.Attack = 30; monster.Defence = 12; monster.CritPercent = 5;
            _assets.Add(monster);
            return monster;
        }
    }
}
