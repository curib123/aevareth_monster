using System;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattlePartyStateTests
    {
        private MonsterDefinition _lead, _reserve, _enemy;

        [SetUp] public void SetUp()
        {
            _lead = Monster("lead", 50, 8);
            _reserve = Monster("reserve", 70, 8);
            _enemy = Monster("enemy", 500, 8);
        }

        [TearDown] public void TearDown()
        { Object.DestroyImmediate(_lead); Object.DestroyImmediate(_reserve); Object.DestroyImmediate(_enemy); }

        private static MonsterDefinition Monster(string id, int hp, int attack)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id = monster.DisplayName = id;
            monster.MaxHp = hp; monster.Attack = attack; monster.Defence = 1;
            monster.SkillProgression = BattleSkills.ForElement(monster.Element).Select(skill => skill.Id).ToArray();
            return monster;
        }

        private BattleState Party(int leadHp = 50, int reserveHp = 70, int seed = 72)
        {
            var battle = new BattleState(_lead, _enemy, false, seed, 15, 1, leadHp, MonsterStats.For(_lead, 1));
            battle.ConfigurePlayerParty(new[] {
                new BattlePartyMember(_lead, 15, leadHp, MonsterStats.For(_lead, 1), BattleSkills.ForElement(_lead.Element)),
                new BattlePartyMember(_reserve, 15, reserveHp, MonsterStats.For(_reserve, 1), BattleSkills.ForElement(_reserve.Element)) });
            return battle;
        }

        [Test] public void SwitchingCostsOneTurnAndPreservesEachFightersHealthAndSkillUses()
        {
            var battle = Party();
            Assert.That(battle.TryUseSkill(0), Is.True);
            int hp = battle.PlayerHp, uses = battle.GetSkillUses(0), turn = battle.TurnNumber;
            Assert.That(battle.TrySwitchPlayer(1), Is.True);
            Assert.That(battle.TurnNumber, Is.EqualTo(turn + 1));
            Assert.That(battle.LastEnemyActed, Is.True);
            Assert.That(battle.GetPartyMember(0).Hp, Is.EqualTo(hp));
            Assert.That(battle.TrySwitchPlayer(0), Is.True);
            Assert.That(battle.GetSkillUses(0), Is.EqualTo(uses));
            Assert.That(battle.ActivePlayerIndex, Is.Zero);
        }

        [Test] public void FaintedLeadRequiresReplacementWithoutGivingEnemyAnotherTurn()
        {
            var battle = Party(1);
            battle.Attack(false);
            Assert.That(battle.IsOver, Is.False);
            Assert.That(battle.NeedsPlayerReplacement, Is.True);
            int turn = battle.TurnNumber, reserveHp = battle.GetPartyMember(1).Hp;
            int enemyHp = battle.EnemyHp;
            battle.Attack(false); battle.Retreat();
            Assert.That(battle.TryUseSkill(0), Is.False);
            Assert.That(battle.TurnNumber, Is.EqualTo(turn));
            Assert.That(battle.EnemyHp, Is.EqualTo(enemyHp));
            Assert.That(battle.IsOver, Is.False);
            Assert.That(battle.CanSwitchPlayer(0), Is.False);
            Assert.That(battle.TrySwitchPlayer(1), Is.True);
            Assert.That(battle.NeedsPlayerReplacement, Is.False);
            Assert.That(battle.TurnNumber, Is.EqualTo(turn));
            Assert.That(battle.PlayerHp, Is.EqualTo(reserveHp));
        }

        [Test] public void FaintedReserveCannotBeSwitchedInAndAllFaintedEndsBattle()
        {
            var battle = Party(1, 0);
            Assert.That(battle.CanSwitchPlayer(1), Is.False);
            battle.Attack(false);
            Assert.That(battle.IsOver, Is.True);
            Assert.That(battle.Victory, Is.False);
        }

        [Test] public void BenchedFighterRetainsShieldAndUsesWithoutBeingRefreshed()
        {
            var battle = Party();
            Assert.That(battle.TryUseSkill(3), Is.True);
            int shield = battle.PlayerShield, uses = battle.GetSkillUses(3);
            Assert.That(battle.TrySwitchPlayer(1), Is.True);
            Assert.That(battle.GetPartyMember(0).Shield, Is.EqualTo(shield));
            Assert.That(battle.GetPartySkillUses(0, 3), Is.EqualTo(uses));
        }

        [Test] public void PartyCheckpointRestoresPendingReplacementAndRandomSequence()
        {
            var battle = Party(1);
            battle.Attack(false);
            var capture = typeof(BattleState).GetMethod("CaptureSnapshot", BindingFlags.Instance | BindingFlags.NonPublic);
            var snapshot = (BattleSnapshot)capture.Invoke(battle, null);
            Assert.That(snapshot.version, Is.EqualTo(3));
            Assert.That(snapshot.IsValid, Is.True);
            var restore = typeof(BattleState).GetMethod("RestorePartySnapshot", BindingFlags.Static | BindingFlags.NonPublic);
            var resumed = (BattleState)restore.Invoke(null, new object[] { snapshot, _enemy, new[] { _lead, _reserve } });
            Assert.That(resumed.NeedsPlayerReplacement, Is.True);
            Assert.That(resumed.TrySwitchPlayer(1), Is.True);
            Assert.That(battle.TrySwitchPlayer(1), Is.True);
            resumed.Attack(false); battle.Attack(false);
            Assert.That(resumed.PlayerHp, Is.EqualTo(battle.PlayerHp));
            Assert.That(resumed.EnemyHp, Is.EqualTo(battle.EnemyHp));
        }

        [Test] public void TransactionPreviewDoesNotChangeTheLiveParty()
        {
            var battle = Party();
            var copy = typeof(BattleState).GetMethod("CopyForTransaction", BindingFlags.Instance | BindingFlags.NonPublic);
            var preview = (BattleState)copy.Invoke(battle, null);
            Assert.That(preview.TrySwitchPlayer(1), Is.True);
            Assert.That(battle.ActivePlayerIndex, Is.Zero);
            Assert.That(battle.TurnNumber, Is.Zero);
            Assert.That(battle.GetPartyMember(1).Hp, Is.EqualTo(70));
        }

        [Test] public void BenchHealingDoesNotSwitchAndEnemyStillActs()
        {
            var catalog = CommerceCatalog.CreateDefaults();
            try
            {
                var battle = Party(50, 30);
                var item = catalog.FindItem(ItemIds.VitalDraught);
                Assert.That(battle.ItemUseError(item, 1), Is.Empty);
                var use = typeof(BattleState).GetMethod("TryUseItem", BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new[] { typeof(ItemDefinition), typeof(int) }, null);
                Assert.That((bool)use.Invoke(battle, new object[] { item, 1 }), Is.True);
                Assert.That(battle.ActivePlayerIndex, Is.Zero);
                Assert.That(battle.GetPartyMember(1).Hp, Is.GreaterThan(30));
                Assert.That(battle.LastMessage, Does.Contain("reserve"));
                Assert.That(battle.GetPartyContribution(0).HealingPerformed, Is.GreaterThan(0));
                Assert.That(battle.GetPartyContribution(1).HealingPerformed, Is.Zero);
                Assert.That(battle.LastEnemyActed, Is.True);
                Assert.That(battle.TurnNumber, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(catalog); }
        }

        [Test] public void ReserveEmpowerIdentifiesItsTargetAndCreditsTheActingCompanion()
        {
            var catalog = CommerceCatalog.CreateDefaults();
            try
            {
                var battle = Party();
                var item = catalog.FindItem(ItemIds.EmpowerTonic);
                Assert.That(battle.ItemUseError(item, 1), Is.Empty);
                var use = typeof(BattleState).GetMethod("TryUseItem", BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new[] { typeof(ItemDefinition), typeof(int) }, null);
                Assert.That((bool)use.Invoke(battle, new object[] { item, 1 }), Is.True);
                Assert.That(battle.LastMessage, Does.Contain("reserve gained Empower"));
                Assert.That(battle.GetPartyMember(1).Status, Does.Contain("EMPOWER"));
                Assert.That(battle.ActivePlayerIndex, Is.Zero);
                Assert.That(battle.GetPartyContribution(0).SupportActions, Is.EqualTo(1));
                Assert.That(battle.GetPartyContribution(1).SupportActions, Is.Zero);
            }
            finally { Object.DestroyImmediate(catalog); }
        }

        [Test] public void EmpowerSupportItemPreservesTheActiveShield()
        {
            var catalog = CommerceCatalog.CreateDefaults();
            try
            {
                var shield = BattleSkills.Find("grass-root-aegis");
                var enemyAttack = BattleSkills.Find("grass-leaf-dart");
                _lead.SkillProgression = new[] { shield.Id };
                _enemy.SkillProgression = new[] { enemyAttack.Id };
                var battle = new BattleState(_lead, _enemy, false, 72, 15, 1,
                    playerStats: new MonsterStats(300, 8, 50, 0), equippedSkills: new[] { shield },
                    enemyStats: new MonsterStats(500, 1, 1, 0), enemyEquipment: new[] { enemyAttack });
                Assert.That(battle.TryUseSkill(0), Is.True);
                int shieldHp = battle.PlayerShield, shieldHits = battle.PlayerShieldHits;
                Assert.That(shieldHp, Is.Positive);
                var item = catalog.FindItem(ItemIds.EmpowerTonic);
                Assert.That(battle.ItemUseError(item, 0), Is.Empty);
                var use = typeof(BattleState).GetMethod("TryUseItem",
                    BindingFlags.Instance | BindingFlags.NonPublic, null,
                    new[] { typeof(ItemDefinition), typeof(int) }, null);
                Assert.That((bool)use.Invoke(battle, new object[] { item, 0 }), Is.True);
                Assert.That(battle.StatusAfterPlayerAction(false).Shield, Is.EqualTo(shieldHp));
                Assert.That(battle.PlayerShield, Is.EqualTo(shieldHp - battle.LastEnemyShieldAbsorbed));
                Assert.That(battle.PlayerShieldHits, Is.EqualTo(shieldHits - 1));
                Assert.That(battle.GetStatusTurns(false, StatusKind.Empower), Is.GreaterThan(0));
                Assert.That(battle.GetStatusHits(false, StatusKind.Guard), Is.Zero);
                Assert.That(battle.GetStatusHits(false, StatusKind.Focus), Is.Zero);
            }
            finally { Object.DestroyImmediate(catalog); }
        }

        [Test] public void ContributionCountsRealOutcomesAndSurvivesCheckpoint()
        {
            var battle = Party();
            int enemyBefore = battle.EnemyHp;
            battle.Attack(false);
            var lead = battle.GetPartyContribution(0);
            Assert.That(lead.DamageDealt, Is.EqualTo(enemyBefore - battle.EnemyHp));
            Assert.That(lead.MeaningfulActions, Is.EqualTo(1));
            Assert.That(battle.TrySwitchPlayer(1), Is.True);
            Assert.That(battle.GetPartyContribution(1).MeaningfulActions, Is.Zero, "Switching alone is not participation.");
            var capture = typeof(BattleState).GetMethod("CaptureSnapshot", BindingFlags.Instance | BindingFlags.NonPublic);
            var snapshot = (BattleSnapshot)capture.Invoke(battle, null);
            var restore = typeof(BattleState).GetMethod("RestorePartySnapshot", BindingFlags.Static | BindingFlags.NonPublic);
            var resumed = (BattleState)restore.Invoke(null, new object[] { snapshot, _enemy, new[] { _lead, _reserve } });
            Assert.That(resumed.GetPartyContribution(0).DamageDealt, Is.EqualTo(lead.DamageDealt));
            Assert.That(resumed.GetPartyContribution(0).MeaningfulActions, Is.EqualTo(lead.MeaningfulActions));
        }

        [TestCase(false)] [TestCase(true)]
        public void FirstTurnFullHealthCaptureCreditsOnlyTheCapturingCompanion(bool prism)
        {
            var catalog = CommerceCatalog.CreateDefaults();
            try
            {
                var item = catalog.FindItem(ItemIds.Prism(MapElement.Grass));
                var use = typeof(BattleState).GetMethod("TryUseItem", BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new[] { typeof(ItemDefinition) }, null);
                bool observed = false;
                for (int seed = 0; seed < 100 && !observed; seed++)
                {
                    var battle = Party(seed: seed);
                    Assert.That(battle.EnemyHp, Is.EqualTo(battle.EnemyMaxHp));
                    if (prism) Assert.That((bool)use.Invoke(battle, new object[] { item }), Is.True);
                    else battle.TryCapture();
                    if (!battle.Captured)
                    {
                        Assert.That(battle.GetPartyContribution(0).MeaningfulActions, Is.Zero,
                            "An unsuccessful capture alone must not grant participation.");
                        continue;
                    }
                    observed = true;
                    Assert.That(battle.TurnNumber, Is.EqualTo(1));
                    Assert.That(battle.GetPartyContribution(0).MeaningfulActions, Is.EqualTo(1));
                    Assert.That(battle.GetPartyContribution(1).MeaningfulActions, Is.Zero);
                }
                Assert.That(observed, Is.True, "The deterministic seeds must include a successful first-turn capture.");
            }
            finally { Object.DestroyImmediate(catalog); }
        }

        [Test] public void TrainerSendsNextCompanionAndOnlyFinalKnockoutWinsAcrossRestore()
        {
            var leadStats = MonsterStats.For(_lead, 1);
            var enemyStats = new MonsterStats(1, 50, 50, 0f);
            var battle = new BattleState(_lead, _enemy, true, 72, 1, 1, 50, leadStats,
                enemySkillSeed: 12, enemyStats: enemyStats);
            battle.ConfigurePlayerParty(new[] { new BattlePartyMember(_lead, 1, 50, leadStats, new[] { BattleSkills.ForElement(_lead.Element)[0] }) });
            battle.ConfigureTrainerTeam(new[] {
                new BattleEnemyMember(_enemy, 1, enemyStats, 12),
                new BattleEnemyMember(_reserve, 1, enemyStats, 13) });
            battle.Attack(false);
            Assert.That(battle.IsOver, Is.False);
            Assert.That(battle.LastEnemyReplaced, Is.True);
            Assert.That(battle.ActiveEnemyIndex, Is.EqualTo(1));
            Assert.That(battle.EnemyMonster, Is.SameAs(_reserve));
            Assert.That(battle.GetEnemyTeamMember(0).IsDefeated, Is.True);
            Assert.That(battle.EnemyHpAfterPlayerAction, Is.Zero);
            Assert.That(battle.LastEnemyActed, Is.False);
            var capture = typeof(BattleState).GetMethod("CaptureSnapshot", BindingFlags.Instance | BindingFlags.NonPublic);
            var snapshot = (BattleSnapshot)capture.Invoke(battle, null);
            Assert.That(snapshot.IsValid, Is.True);
            var restore = typeof(BattleState).GetMethod("RestorePartySnapshot", BindingFlags.Static | BindingFlags.NonPublic);
            var resumed = (BattleState)restore.Invoke(null, new object[] { snapshot, _enemy, new[] { _lead, _reserve, _enemy } });
            Assert.That(resumed.ActiveEnemyIndex, Is.EqualTo(1));
            Assert.That(resumed.EnemyMonster, Is.SameAs(_reserve));
            resumed.Attack(false); battle.Attack(false);
            Assert.That(resumed.IsOver && resumed.Victory, Is.True);
            Assert.That(battle.IsOver && battle.Victory, Is.True);
            Assert.That(resumed.TurnNumber, Is.EqualTo(battle.TurnNumber));
        }

        [Test] public void InconsistentOrDuplicatePartyCheckpointCannotBeRestored()
        {
            var battle = Party();
            var capture = typeof(BattleState).GetMethod("CaptureSnapshot", BindingFlags.Instance | BindingFlags.NonPublic);
            var snapshot = (BattleSnapshot)capture.Invoke(battle, null);
            Assert.That(snapshot.IsValid, Is.True);
            var altered = snapshot.Copy();
            altered.playerParty[0].fighter.hp--;
            Assert.That(altered.IsValid, Is.False);
            altered = snapshot.Copy();
            altered.playerParty[1].monsterId = altered.playerParty[0].monsterId;
            Assert.That(altered.IsValid, Is.False);
            Assert.That(snapshot.IsValid, Is.True, "Copying or validating a checkpoint must not mutate it.");
        }

        [TestCase(false, false, false)] [TestCase(false, false, true)]
        [TestCase(false, true, false)] [TestCase(false, true, true)]
        [TestCase(true, false, false)] [TestCase(true, false, true)]
        [TestCase(true, true, false)] [TestCase(true, true, true)]
        public void SimultaneousTrainerKnockoutsResolveBothTeams(bool burn, bool playerReserve, bool trainerReserve)
        {
            var next = Monster("next-enemy", 1000, 100);
            try
            {
                var stats = new MonsterStats(1000, burn ? 1 : 100, 0, 0);
                var skills = new[] { BattleSkills.Find("grass-leaf-dart") };
                var battle = new BattleState(_lead, _enemy, true, 123, 50, 50,
                    playerStats: stats, enemyStats: stats, equippedSkills: skills, enemyEquipment: skills);
                var party = new[] { new BattlePartyMember(_lead, 50, 1000, stats, skills),
                    new BattlePartyMember(_reserve, 50, 1000, stats, skills) };
                battle.ConfigurePlayerParty(party.Take(playerReserve ? 2 : 1).ToArray());
                var team = new[] { new BattleEnemyMember(_enemy, 50, stats, battle.EnemySkillSeed, skills: skills),
                    new BattleEnemyMember(next, 50, stats, 42, skills: skills) };
                battle.ConfigureTrainerTeam(team.Take(trainerReserve ? 2 : 1).ToArray());
                var capture = typeof(BattleState).GetMethod("CaptureSnapshot", BindingFlags.Instance | BindingFlags.NonPublic);
                var restore = typeof(BattleState).GetMethod("RestorePartySnapshot", BindingFlags.Static | BindingFlags.NonPublic);
                var state = (BattleSnapshot)capture.Invoke(battle, null);
                state.player.hp = burn ? 51 : 10; state.enemy.hp = burn ? 51 : 20;
                if (burn)
                {
                    state.player.condition = state.enemy.condition = (int)ElementalCondition.Burn;
                    state.player.conditionTurns = state.enemy.conditionTurns = 2;
                }
                else { state.enemy.shield = 50; state.enemy.shieldTurns = 2; state.enemy.shieldReflect = 30; }
                state.playerParty[0].fighter = state.player;
                state.enemyTeam[0].fighter = state.enemy;
                Assert.That(state.IsValid, Is.True);
                var definitions = new[] { _lead, _reserve, _enemy, next };
                battle = (BattleState)restore.Invoke(null, new object[] { state, _enemy, definitions });
                battle.Attack(false);
                Assert.That(battle.PlayerHp, Is.Zero);
                Assert.That(battle.GetEnemyTeamMember(0).Hp, Is.Zero);
                if (!trainerReserve)
                {
                    Assert.That(battle.IsOver && battle.Victory, Is.True, "The final-opponent mutual knockout retains victory.");
                    return;
                }
                Assert.That(battle.ActiveEnemyIndex, Is.EqualTo(1));
                if (!playerReserve)
                {
                    Assert.That(battle.IsOver && !battle.Victory, Is.True);
                    return;
                }
                Assert.That(battle.IsOver, Is.False);
                Assert.That(battle.NeedsPlayerReplacement, Is.True);
                state = (BattleSnapshot)capture.Invoke(battle, null);
                var loaded = JsonUtility.FromJson<BattleSnapshot>(JsonUtility.ToJson(state));
                Assert.That(loaded.IsValid, Is.True, "Both knockout outcomes must survive the checkpoint.");
                var resumed = (BattleState)restore.Invoke(null, new object[] { loaded, _enemy, definitions });
                int turn = resumed.TurnNumber, hp = resumed.GetPartyMember(1).Hp;
                Assert.That(resumed.TrySwitchPlayer(1), Is.True);
                Assert.That(resumed.TurnNumber, Is.EqualTo(turn));
                Assert.That(resumed.PlayerHp, Is.EqualTo(hp));
                Assert.That(resumed.LastEnemyActed, Is.False);
                Assert.That(((BattleSnapshot)capture.Invoke(resumed, null)).IsValid, Is.True);
            }
            finally { Object.DestroyImmediate(next); }
        }

        [Test] public void WildPartyCheckpointSurvivesUnityJsonRoundTripWithoutAnEnemyTeam()
        {
            var battle = Party();
            battle.Attack(false);
            var capture = typeof(BattleState).GetMethod("CaptureSnapshot", BindingFlags.Instance | BindingFlags.NonPublic);
            var snapshot = (BattleSnapshot)capture.Invoke(battle, null);
            var loaded = JsonUtility.FromJson<BattleSnapshot>(JsonUtility.ToJson(snapshot));
            Assert.That(loaded.IsValid, Is.True, "A wild encounter has no trainer team after JSON restoration.");
            var restore = typeof(BattleState).GetMethod("RestorePartySnapshot", BindingFlags.Static | BindingFlags.NonPublic);
            var resumed = (BattleState)restore.Invoke(null, new object[] { loaded, _enemy, new[] { _lead, _reserve, _enemy } });
            Assert.That(resumed.EnemyMonster, Is.SameAs(_enemy));
            Assert.That(resumed.EnemyTeamCount, Is.EqualTo(1));
            Assert.That(resumed.PlayerHp, Is.EqualTo(battle.PlayerHp));
            Assert.That(resumed.EnemyHp, Is.EqualTo(battle.EnemyHp));
        }
    }
}
