using System;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class RealmAllocationValueTests
    {
        private MonsterDefinition _monster;
        private GameBalance _rules;
        [SetUp] public void SetUp()
        {
            _monster=ScriptableObject.CreateInstance<MonsterDefinition>();_monster.Id="allocation-fixture";_monster.MaxHp=72;_monster.Attack=12;_monster.Defence=6;_monster.CritPercent=5;
            _rules=ScriptableObject.CreateInstance<GameBalance>();
        }
        [TearDown] public void TearDown(){Object.DestroyImmediate(_monster);Object.DestroyImmediate(_rules);}
        [TestCase(1, 1)] [TestCase(1, 10)] [TestCase(80, 1)] [TestCase(80, 10)]
        public void EachAllocatedPointAddsItsFixedStatGain(int level, int points)
        {
            var allocation=new StatAllocation{Offence=points,Defence=points,Hp=points,Critical=points};
            var before=MonsterStats.For(_monster,level);var after=MonsterStats.For(_monster,level,allocation);
            Assert.That(after.MaxHp-before.MaxHp,Is.EqualTo(points*5));
            Assert.That(after.Offence-before.Offence,Is.EqualTo(points));
            Assert.That(after.Defence-before.Defence,Is.EqualTo(points));
            Assert.That(after.CriticalChance-before.CriticalChance,Is.EqualTo(points*.005f).Within(.00001f));
            Assert.That(allocation.Total,Is.EqualTo(points*4));
        }
        [TestCase(25, 25)]
        [TestCase(26, 26)]
        [TestCase(27, 29)]
        [TestCase(46, 86)]
        [TestCase(47, 87)]
        public void DefenceSpecializationAddsBoundedGainsWithoutChangingOtherStats(int spent, int gained)
        {
            var before = MonsterStats.For(_monster, 100);
            var allocation = new StatAllocation { Defence = spent };
            var after = MonsterStats.For(_monster, 100, allocation);
            Assert.That(after.Defence - before.Defence, Is.EqualTo(gained));
            Assert.That((after.MaxHp, after.Offence, after.CriticalChance),
                Is.EqualTo((before.MaxHp, before.Offence, before.CriticalChance)));
            Assert.That(allocation.Defence, Is.EqualTo(spent));
        }

        [TestCase(18, .14f)]
        [TestCase(19, .15f)]
        [TestCase(48, .44f)]
        [TestCase(49, .445f)]
        public void CriticalSpecializationIncreasesOnlyTheBoundedTrainingWindow(int spent, float chance)
        {
            var before = MonsterStats.For(_monster, 100);
            var after = MonsterStats.For(_monster, 100, new StatAllocation { Critical = spent });
            Assert.That(after.CriticalChance, Is.EqualTo(chance).Within(.00001f));
            Assert.That((after.MaxHp, after.Offence, after.Defence),
                Is.EqualTo((before.MaxHp, before.Offence, before.Defence)));
        }

        [Test] public void AllocationGainsRespectExistingCriticalCapAndSaturateLargeValues()
        {
            _monster.Defence=0;
            var stats=MonsterStats.For(_monster,1,new StatAllocation{Hp=int.MaxValue,Offence=int.MaxValue,Defence=int.MaxValue,Critical=int.MaxValue});
            Assert.That(stats.MaxHp,Is.EqualTo(int.MaxValue));Assert.That(stats.Offence,Is.EqualTo(int.MaxValue));
            Assert.That(stats.Defence,Is.EqualTo(int.MaxValue));Assert.That(stats.CriticalChance,Is.EqualTo(.5f));
            Assert.That(MonsterStats.For(_monster,1,new StatAllocation{Defence=1}).Defence,Is.EqualTo(1));
        }
        [Test] public void PositiveFloorNeverExceedsConfiguredMaximumOrRewritesPointRecords()
        {
            var allocation=new StatAllocation{Offence=119,Defence=119,Hp=119,Critical=119};
            foreach(int scaled in new[]{1,6,12,24,48,72,357})
            {
                int limit=(int)Math.Floor(scaled*_rules.MaximumAllocationBonus);int previous=0;
                foreach(int points in new[]{0,1,2,3,10,20,60,119,int.MaxValue})
                {
                    int value=_rules.AllocationBonus(scaled,points);Assert.That(value,Is.GreaterThanOrEqualTo(previous));Assert.That(value,Is.InRange(0,limit));previous=value;
                }
            }
            MonsterStats.For(_monster,100,allocation);Assert.That(allocation.Offence,Is.EqualTo(119));Assert.That(allocation.Defence,Is.EqualTo(119));Assert.That(allocation.Hp,Is.EqualTo(119));Assert.That(allocation.Critical,Is.EqualTo(119));
        }
        [Test] public void ConfiguredZeroOrSubIntegerMaximumDoesNotManufactureExtraStatPoints()
        {
            _rules.MaximumAllocationBonus=0;Assert.That(_rules.AllocationBonus(12,1),Is.Zero);Assert.That(_rules.AllocationBonus(12,119),Is.Zero);
            _rules.MaximumAllocationBonus=.05f;Assert.That(_rules.AllocationBonus(12,1),Is.Zero);Assert.That(_rules.AllocationBonus(12,int.MaxValue),Is.Zero);
        }
        [Test] public void DefaultFloorKeepsZeroAllocationUnchangedAndRejectsNegativeValue()
        {
            Assert.That(_rules.AllocationBonus(12,0),Is.Zero);Assert.That(_rules.AllocationBonus(12,-1),Is.Zero);Assert.That(_rules.AllocationBonus(0,1),Is.Zero);
        }
    }
}
