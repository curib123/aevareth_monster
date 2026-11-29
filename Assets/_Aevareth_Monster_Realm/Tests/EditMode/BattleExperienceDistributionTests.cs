using System;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattleExperienceDistributionTests
    {
        private MonsterDefinition _lead, _reserve, _enemy;
        [SetUp] public void SetUp()
        {
            _lead=Monster("lead",120,12); _reserve=Monster("reserve",120,12); _enemy=Monster("enemy",500,5);
        }
        [TearDown] public void TearDown()
        { Object.DestroyImmediate(_lead); Object.DestroyImmediate(_reserve); Object.DestroyImmediate(_enemy); }
        private static MonsterDefinition Monster(string id,int hp,int attack)
        {
            var m=ScriptableObject.CreateInstance<MonsterDefinition>();m.Id=m.DisplayName=id;
            m.MaxHp=hp;m.Attack=attack;m.Defence=3;
            m.SkillProgression=PartyEquipment().Select(skill=>skill.Id).ToArray();return m;
        }
        private static BattleSkill[] PartyEquipment() => new[] { BattleSkills.Find("grass-leaf-dart"),
            BattleSkills.Find("grass-seed-lance"), BattleSkills.Find("grass-thornbind"), BattleSkills.Find("grass-root-aegis") };
        private BattleState Party(int seed=72,int leadLevel=15,int reserveLevel=15)
        {
            var battle=new BattleState(_lead,_enemy,false,seed,leadLevel,1,playerStats:MonsterStats.For(_lead,1),
                equippedSkills:leadLevel>=15?PartyEquipment():new[]{PartyEquipment()[0]});
            battle.ConfigurePlayerParty(new[] {
                new BattlePartyMember(_lead,leadLevel,120,MonsterStats.For(_lead,1),battle.Skills),
                new BattlePartyMember(_reserve,reserveLevel,120,MonsterStats.For(_reserve,1),
                    reserveLevel>=15?PartyEquipment():new[]{PartyEquipment()[0]}) });
            return battle;
        }
        private static BattleState Resume(BattleState battle, MonsterDefinition enemy, MonsterDefinition[] definitions)
        {
            var capture=typeof(BattleState).GetMethod("CaptureSnapshot",BindingFlags.Instance|BindingFlags.NonPublic);
            var snapshot=(BattleSnapshot)capture.Invoke(battle,null);
            var restore=typeof(BattleState).GetMethod("RestorePartySnapshot",BindingFlags.Static|BindingFlags.NonPublic);
            return (BattleState)restore.Invoke(null,new object[]{snapshot,enemy,definitions});
        }
        [TestCase(1)] [TestCase(7)] [TestCase(100)] [TestCase(100003)]
        public void OneExistingRewardIsConservedAcrossMeaningfulParticipants(int reward)
        {
            var battle=Party();battle.Attack(false);
            Assert.That(battle.TrySwitchPlayer(1),Is.True);battle.Attack(false);
            var awards=BattleExperienceDistribution.Calculate(reward,battle,new WorldProgress());
            Assert.That(awards.Sum(),Is.EqualTo(reward));
            Assert.That(awards.All(value=>value>=0),Is.True);
        }
        [Test]
        public void InactiveReserveReceivesOnlyTheSharedPartyPortion()
        {
            var battle=Party();battle.Attack(false);Assert.That(battle.TrySwitchPlayer(1),Is.True);
            Assert.That(battle.GetPartyContribution(1).MeaningfulActions,Is.Zero);
            var awards=BattleExperienceDistribution.Calculate(100,battle,new WorldProgress());
            Assert.That(awards,Is.EqualTo(new[]{80,20}));
        }
        [Test]
        public void ShieldSupportAndItsAbsorbedDamageCanEarnExperienceWithoutDealingDamage()
        {
            var battle=Party();Assert.That(battle.TryUseSkill(3),Is.True);
            Assert.That(battle.GetPartyContribution(0).SupportActions,Is.GreaterThan(0));
            Assert.That(battle.TrySwitchPlayer(1),Is.True);battle.Attack(false);
            var awards=BattleExperienceDistribution.Calculate(100,battle,new WorldProgress());
            Assert.That(awards[0],Is.GreaterThan(0));Assert.That(awards[1],Is.GreaterThan(0));
            Assert.That(awards.Sum(),Is.EqualTo(100));
        }
        [Test]
        public void MaximumLevelMemberGetsNoExperienceAndShareGoesToOtherParticipant()
        {
            var battle=Party();battle.Attack(false);Assert.That(battle.TrySwitchPlayer(1),Is.True);battle.Attack(false);
            var progress=new WorldProgress();
            typeof(WorldProgress).GetMethod("AddMonsterExperience",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(progress,new object[]{_lead,MonsterGrowth.MaxExperience,true});
            var awards=BattleExperienceDistribution.Calculate(100,battle,progress);
            Assert.That(awards,Is.EqualTo(new[]{0,100}));
        }
        [Test]
        public void NearLevelCapRemainderIsRedistributedWithoutExceedingTheCap()
        {
            var battle=Party();battle.Attack(false);Assert.That(battle.TrySwitchPlayer(1),Is.True);battle.Attack(false);
            var progress=new WorldProgress();
            var add=typeof(WorldProgress).GetMethod("AddMonsterExperience",BindingFlags.Instance|BindingFlags.NonPublic);
            add.Invoke(progress,new object[]{_lead,MonsterGrowth.MaxExperience-5,true});
            var awards=BattleExperienceDistribution.Calculate(100,battle,progress);
            Assert.That(awards.Sum(),Is.EqualTo(100));
            Assert.That(awards[0],Is.LessThanOrEqualTo(5));
            Assert.That(awards[1],Is.GreaterThanOrEqualTo(95));
            add.Invoke(progress,new object[]{_lead,awards[0],true});
            Assert.That(progress.GetMonsterExperience(_lead.Id),Is.LessThanOrEqualTo(MonsterGrowth.MaxExperience));
            Assert.That(progress.GetMonsterLevel(_lead.Id),Is.LessThanOrEqualTo(MonsterGrowth.MaxLevel));
        }
        [Test]
        public void MeaningfulDefenderReceivesCreditForDamageAndShieldMitigation()
        {
            var battle=Party();
            var capture=typeof(BattleState).GetMethod("CaptureSnapshot",BindingFlags.Instance|BindingFlags.NonPublic);
            var state=(BattleSnapshot)capture.Invoke(battle,null);
            foreach(var member in state.playerParty)
            {
                member.meaningfulActions=1;member.damageDealt=10;member.damageToShield=0;
                member.damageReceived=0;member.shieldAbsorbed=0;member.healingPerformed=0;
                member.supportActions=0;member.supportMask=0;
            }
            state.playerParty[0].damageReceived=50;state.playerParty[0].shieldAbsorbed=25;
            var restore=typeof(BattleState).GetMethod("RestorePartySnapshot",BindingFlags.Static|BindingFlags.NonPublic);
            var restored=(BattleState)restore.Invoke(null,new object[]{state,_enemy,new[]{_lead,_reserve}});
            var awards=BattleExperienceDistribution.Calculate(100,restored,new WorldProgress());
            Assert.That(awards[0],Is.GreaterThan(awards[1]));
            Assert.That(awards[1],Is.GreaterThan(0));Assert.That(awards.Sum(),Is.EqualTo(100));
        }
        [TestCase(29, false)] [TestCase(30, true)]
        public void AReserveReceivesDefensiveCreditOnlyForSubstantialDamage(int absorbed, bool eligible)
        {
            var battle=Party();
            var capture=typeof(BattleState).GetMethod("CaptureSnapshot",BindingFlags.Instance|BindingFlags.NonPublic);
            var state=(BattleSnapshot)capture.Invoke(battle,null);
            state.playerParty[0].meaningfulActions=1;state.playerParty[0].damageDealt=10;
            state.playerParty[1].meaningfulActions=0;state.playerParty[1].damageReceived=absorbed;
            var restore=typeof(BattleState).GetMethod("RestorePartySnapshot",BindingFlags.Static|BindingFlags.NonPublic);
            var restored=(BattleState)restore.Invoke(null,new object[]{state,_enemy,new[]{_lead,_reserve}});
            var awards=BattleExperienceDistribution.Calculate(100,restored,new WorldProgress());
            Assert.That(awards[1]>20,Is.EqualTo(eligible));Assert.That(awards.Sum(),Is.EqualTo(100));
        }
        [Test]
        public void SuccessfulFirstTurnCaptureSharesWithThePartyAndCreditsTheCapturingFighter()
        {
            bool captured=false;
            for(int seed=0;seed<100&&!captured;seed++)
            {
                var battle=Party(seed);battle.TryCapture();if(!battle.Captured)continue;
                captured=true;var awards=BattleExperienceDistribution.Calculate(73,battle,new WorldProgress());
                Assert.That(awards,Is.EqualTo(new[]{59,14}));
            }
            Assert.That(captured,Is.True,"The deterministic seed range must include a successful capture.");
        }
        [Test]
        public void CappedContributorCannotStrandTheContributionPool()
        {
            var battle=Party();battle.Attack(false);
            var progress=new WorldProgress();
            typeof(WorldProgress).GetMethod("AddMonsterExperience",BindingFlags.Instance|BindingFlags.NonPublic)
                .Invoke(progress,new object[]{_lead,MonsterGrowth.MaxExperience,true});
            Assert.That(BattleExperienceDistribution.Calculate(100,battle,progress),Is.EqualTo(new[]{0,100}));
        }
        [Test]
        public void VictoryWithoutContributionRecordsSharesTheWholePoolDeterministically()
        {
            var battle=Party();
            Assert.That(BattleExperienceDistribution.Calculate(7,battle,new WorldProgress()),Is.EqualTo(new[]{4,3}));
            Assert.That(BattleExperienceDistribution.Calculate(7,battle,new WorldProgress()),Is.EqualTo(new[]{4,3}));
        }
        [TestCase(30,10)] [TestCase(99,1)]
        public void CatchUpIsCappedAtDoubleWeightAndDoesNotCreateExperience(int leadLevel,int reserveLevel)
        {
            var battle=Party(72,leadLevel,reserveLevel);
            var awards=BattleExperienceDistribution.Calculate(300,battle,new WorldProgress());
            Assert.That(awards,Is.EqualTo(new[]{100,200}));
            Assert.That(awards.Sum(),Is.EqualTo(300));
        }
        [Test]
        public void CatchUpAlsoWeightsEqualContributionsWithinTheSamePool()
        {
            var battle=Party(72,30,10);
            var state=(BattleSnapshot)typeof(BattleState).GetMethod("CaptureSnapshot",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(battle,null);
            foreach(var member in state.playerParty){member.meaningfulActions=1;member.damageDealt=10;}
            var restored=(BattleState)typeof(BattleState).GetMethod("RestorePartySnapshot",BindingFlags.Static|BindingFlags.NonPublic)
                .Invoke(null,new object[]{state,_enemy,new[]{_lead,_reserve}});
            Assert.That(BattleExperienceDistribution.Calculate(300,restored,new WorldProgress()),Is.EqualTo(new[]{100,200}));
        }
        [Test]
        public void FrozenMaximumLevelMemberReceivesNoExperience()
        {
            var battle=Party(72,MonsterGrowth.MaxLevel,15);
            Assert.That(BattleExperienceDistribution.Calculate(100,battle,new WorldProgress()),Is.EqualTo(new[]{0,100}));
        }
        [Test]
        public void FourMemberPartySeparatesSharedAndContributionPools()
        {
            var third=Monster("third",120,12);var fourth=Monster("fourth",120,12);
            try
            {
                var members=new[]{_lead,_reserve,third,fourth};
                var battle=new BattleState(_lead,_enemy,false,72,15,1,playerStats:MonsterStats.For(_lead,1),equippedSkills:PartyEquipment());
                battle.ConfigurePlayerParty(members.Select(member=>new BattlePartyMember(member,15,120,MonsterStats.For(member,1),PartyEquipment())).ToArray());
                var state=(BattleSnapshot)typeof(BattleState).GetMethod("CaptureSnapshot",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(battle,null);
                int[] damage={60,30,10,0};
                for(int i=0;i<members.Length;i++){state.playerParty[i].damageDealt=damage[i];state.playerParty[i].meaningfulActions=damage[i]>0?1:0;}
                var restored=(BattleState)typeof(BattleState).GetMethod("RestorePartySnapshot",BindingFlags.Static|BindingFlags.NonPublic)
                    .Invoke(null,new object[]{state,_enemy,members});
                Assert.That(BattleExperienceDistribution.Calculate(1000,restored,new WorldProgress()),Is.EqualTo(new[]{460,280,160,100}));
            }
            finally { Object.DestroyImmediate(third);Object.DestroyImmediate(fourth); }
        }
        [Test]
        public void RewardsStopAtTheCombinedRemainingCapacityEvenForTheLargestPool()
        {
            var battle=Party();var progress=new WorldProgress();
            var add=typeof(WorldProgress).GetMethod("AddMonsterExperience",BindingFlags.Instance|BindingFlags.NonPublic);
            add.Invoke(progress,new object[]{_lead,MonsterGrowth.MaxExperience-2,true});
            add.Invoke(progress,new object[]{_reserve,MonsterGrowth.MaxExperience-3,true});
            Assert.That(BattleExperienceDistribution.Calculate(int.MaxValue,battle,progress),Is.EqualTo(new[]{2,3}));
        }
        [Test]
        public void InterruptedBattleRestoresTheSameContributionsAndExperienceShares()
        {
            var battle=Party();Assert.That(battle.TryUseSkill(3),Is.True);Assert.That(battle.TrySwitchPlayer(1),Is.True);battle.Attack(false);
            var before=BattleExperienceDistribution.Calculate(113,battle,new WorldProgress());
            var restored=Resume(battle,_enemy,new[]{_lead,_reserve});
            Assert.That(BattleExperienceDistribution.Calculate(113,restored,new WorldProgress()),Is.EqualTo(before));
            Assert.That(restored.GetPartyContribution(0).SupportActions,Is.EqualTo(battle.GetPartyContribution(0).SupportActions));
            Assert.That(restored.GetPartyContribution(1).DamageDealt,Is.EqualTo(battle.GetPartyContribution(1).DamageDealt));
        }
    }
}
