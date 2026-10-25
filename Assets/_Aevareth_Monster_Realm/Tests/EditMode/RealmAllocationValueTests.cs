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
        [TestCase(MonsterStat.Offence)] [TestCase(MonsterStat.Defence)] [TestCase(MonsterStat.Hp)] [TestCase(MonsterStat.Critical)]
        public void DefaultFirstPointProvidesPositiveValueAtLevelTwo(MonsterStat stat)
        {
            var allocation=new StatAllocation();switch(stat){case MonsterStat.Offence:allocation.Offence=1;break;case MonsterStat.Defence:allocation.Defence=1;break;case MonsterStat.Hp:allocation.Hp=1;break;case MonsterStat.Critical:allocation.Critical=1;break;}
            var before=MonsterStats.For(_monster,2);var after=MonsterStats.For(_monster,2,allocation);
            switch(stat)
            {
                case MonsterStat.Offence:Assert.That(after.Offence,Is.GreaterThan(before.Offence));break;
                case MonsterStat.Defence:Assert.That(after.Defence,Is.GreaterThan(before.Defence));break;
                case MonsterStat.Hp:Assert.That(after.MaxHp,Is.GreaterThan(before.MaxHp));break;
                default:Assert.That(after.CriticalChance,Is.GreaterThan(before.CriticalChance));break;
            }
            Assert.That(allocation.Total,Is.EqualTo(1));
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
