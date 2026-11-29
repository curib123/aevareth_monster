using System;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class ElementalCoreTests
    {
        [Test] public void ProductionElementsAreAvailableWithoutRenumberingLegacySaves()
        {
            Assert.That(Enum.GetValues(typeof(MapElement)).Length,Is.EqualTo(Elements.All.Count));
            Assert.That((int)MapElement.Grass,Is.Zero); Assert.That((int)MapElement.Water,Is.EqualTo(1)); Assert.That((int)MapElement.Fire,Is.EqualTo(2));
        }
        [TestCase(1,1)] [TestCase(14,1)] [TestCase(15,2)] [TestCase(20,2)]
        [TestCase(39,2)] [TestCase(40,3)] [TestCase(79,3)] [TestCase(80,3)] [TestCase(100,3)]
        public void ProducedFormsUseTheRequestedEvolutionMilestones(int level,int stage)
        {
            var m=ScriptableObject.CreateInstance<MonsterDefinition>();
            try { m.EvolutionFront=new Sprite[5]; Assert.That(m.GetEvolutionStage(level),Is.EqualTo(stage)); }
            finally { UnityEngine.Object.DestroyImmediate(m); }
        }
        [Test] public void LevelOneHundredExtendsExistingExperienceThresholds()
        {
            Assert.That(MonsterGrowth.MaxLevel,Is.EqualTo(100));
            Assert.That(MonsterGrowth.ExperienceForLevel(20),Is.EqualTo(3115));
            Assert.That(MonsterGrowth.ExperienceForLevel(80),Is.GreaterThan(MonsterGrowth.ExperienceForLevel(40)));
            Assert.That(MonsterGrowth.LevelFromExperience(MonsterGrowth.MaxExperience),Is.EqualTo(100));
        }
        [TestCase(1,0)] [TestCase(9,8)] [TestCase(10,14)] [TestCase(20,29)] [TestCase(40,54)] [TestCase(80,99)]
        public void PointBudgetPreservesHistoricalTrainingMilestonesAcrossTheEvolutionRetune(int level,int expected)
        {
            MethodInfo method=typeof(MonsterGrowth).GetMethod("PointBudget");
            Assert.That(method,Is.Not.Null,"Level and evolution stat points need one deterministic budget.");
            Assert.That(method.Invoke(null,new object[]{level,5}),Is.EqualTo(expected));
        }
        [Test] public void NativeMovesIncludeTacticalOptionsAndAllElementsHaveSharedSkills()
        {
            var all=typeof(BattleSkills).GetProperty("All"); Assert.That(all,Is.Not.Null);
            Assert.That(typeof(BattleSkill).GetProperty("Kind"),Is.Not.Null);
            Assert.That(typeof(BattleSkill).GetProperty("CooldownTurns"),Is.Null,"Skill cooldowns were removed.");
            Assert.That(typeof(BattleState).GetProperty("PlayerShield"),Is.Not.Null);
        }
    }
}
