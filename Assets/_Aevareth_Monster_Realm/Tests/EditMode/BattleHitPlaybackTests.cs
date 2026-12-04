using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattleHitPlaybackTests
    {
        private readonly List<Object> _assets = new List<Object>();
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private static IEnumerable<string> MultiHits => BattleSkills.All
            .Where(s => (s.Effects?.Hits ?? 1) > 1).Select(s => s.Id);

        [TearDown] public void TearDown() { foreach (var asset in _assets) Object.DestroyImmediate(asset); }

        private MonsterDefinition Monster(string id)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id = monster.DisplayName = id;
            monster.MaxHp = 600; monster.Attack = 30; monster.Defence = 12; monster.CritPercent = 0;
            _assets.Add(monster);
            return monster;
        }

        private BattleState Battle(string id, bool enemy = false)
        {
            var skill = BattleSkills.Find(id);
            var quiet = BattleSkills.Find("ice-crystal-poise");
            Assert.That(skill, Is.Not.Null, id);
            Assert.That(quiet, Is.Not.Null);
            Assert.That(quiet.DealsDamage, Is.False);
            return BattleLab.Create(Monster("hero"), Monster("foe"), 7, 20, 20,
                new[] { enemy ? quiet : skill }, new[] { enemy ? skill : quiet });
        }

        private static object Call(BattleState battle, string method, params object[] arguments)
        {
            var target = typeof(BattleState).GetMethods(Hidden).SingleOrDefault(m => m.Name == method && m.GetParameters().Length == arguments.Length);
            Assert.That(target, Is.Not.Null, "Combat must expose " + method + " through its existing authority.");
            return target.Invoke(battle, arguments);
        }

        private static void Shield(BattleState battle, int value)
        {
            object fighter = typeof(BattleState).GetField("_enemy", Hidden).GetValue(battle);
            foreach (string name in new[] { "Shield", "ShieldTurns", "ShieldHits" })
                fighter.GetType().GetField(name, Hidden).SetValue(fighter, name == "Shield" ? value : 3);
        }

        private static string Snapshot(BattleState battle) => JsonUtility.ToJson(Call(battle, "CaptureSnapshot"));

        [TestCase("dark-hollow-curse", "CURSE", false)]
        [TestCase("water-waterlogged-drag", "SOAKED", true)]
        public void ConditionFeedbackFollowsTheResolvedApplicationAcrossHitPlayback(string id, string label, bool enemyCaster)
        {
            var skill = BattleSkills.Find(id);
            var quiet = BattleSkills.Find("ice-crystal-poise");
            var hero = Monster("hero");
            var foe = Monster("foe");
            bool sawApplied = false, sawResisted = false;
            var feedback = typeof(BattleCinematicPlayer).GetMethod("ImpactFeedback", BindingFlags.NonPublic | BindingFlags.Static);
            string Text(int damage, bool blocked, bool? applied) =>
                (string)feedback.Invoke(null, new object[] { skill, damage, false, blocked, applied, 0 });
            Assert.That(Text(0, true, null), Is.EqualTo("BLOCK"));
            Assert.That(Text(0, false, null), Is.Empty);
            Assert.That(Text(7, false, null), Is.EqualTo("−7"));
            for (int seed = 1; seed <= 256 && !(sawApplied && sawResisted); seed++)
            {
                var battle = BattleLab.Create(hero, foe, seed, 20, 20,
                    new[] { enemyCaster ? quiet : skill }, new[] { enemyCaster ? skill : quiet });
                var preview = (BattleState)Call(battle, "CreateCinematicPreview");
                Assert.That(preview.TryUseSkill(0), Is.True);
                Call(battle, "BeginHitPlayback", preview);
                Assert.That((bool)Call(battle, "TryPublishHit", false, 0), Is.True);
                if (enemyCaster)
                {
                    Assert.That(battle.LastEnemyDebuffApplied, Is.Null, "Enemy feedback is still in the future.");
                    Assert.That((bool)Call(battle, "TryPublishHit", true, 0), Is.True);
                }
                bool applied = (enemyCaster ? battle.PlayerCondition : battle.EnemyCondition) == skill.Effects.Applies;
                bool? reported = enemyCaster ? battle.LastEnemyDebuffApplied : battle.LastPlayerDebuffApplied;
                Assert.That(reported, Is.EqualTo(applied), "Published contact must match the observed condition.");
                int damage = enemyCaster ? battle.LastEnemyDamage : battle.LastPlayerDamage;
                Assert.That(Text(damage, false, reported), Is.EqualTo((applied ? label : "RESIST") + (damage > 0 ? "\n−" + damage : "")));
                Call(battle, "CompleteHitPlayback");
                Assert.That(enemyCaster ? battle.LastEnemyDebuffApplied : battle.LastPlayerDebuffApplied, Is.EqualTo(reported));
                Assert.That(Snapshot(battle), Is.EqualTo(Snapshot(preview)), "Presentation must never reroll a condition.");
                sawApplied |= applied;
                sawResisted |= !applied;
            }
            Assert.That(sawApplied && sawResisted, Is.True);
        }

        [TestCase("fire-flarecaster-salvo", ElementalCondition.Burn)]
        [TestCase("electric-chainspark-lash", ElementalCondition.Shock)]
        public void AThreeHitSetupPublishesItsConditionOnlyAtTheFinalContact(string id, ElementalCondition condition)
        {
            var skill = BattleSkills.Find(id);
            var quiet = BattleSkills.Find("grass-leaf-dart");
            var stats = new MonsterStats(1200, 100, 20, 0);
            var battle = BattleLab.Create(Monster("hero"), Monster("foe"), 11, 50, 50,
                new[] { skill }, new[] { quiet }, playerStats: stats, enemyStats: stats);
            var preview = (BattleState)Call(battle, "CreateCinematicPreview");
            Assert.That(preview.TryUseSkill(0), Is.True);
            Call(battle, "BeginHitPlayback", preview);
            for (int hit = 0; hit < 3; hit++)
            {
                Assert.That((bool)Call(battle, "TryPublishHit", false, hit), Is.True);
                Assert.That(battle.LastPlayerDebuffApplied, Is.EqualTo(hit == 2 ? (bool?)true : null));
                Assert.That(battle.EnemyCondition, Is.EqualTo(hit == 2 ? condition : ElementalCondition.None));
            }
            var feedback = typeof(BattleCinematicPlayer).GetMethod("ImpactFeedback", BindingFlags.NonPublic | BindingFlags.Static);
            var label = feedback.Invoke(null, new object[] { skill, 17, true, false, battle.LastPlayerDebuffApplied, 0 });
            Assert.That(label, Is.EqualTo(condition.ToString().ToUpperInvariant() + "\nCRIT −17"));
            Call(battle, "CompleteHitPlayback");
            Assert.That(Snapshot(battle), Is.EqualTo(Snapshot(preview)));
        }

        [TestCase(0, "")]
        [TestCase(16, "+16 HP")]
        public void PureRecoveryFeedbackShowsOnlyHpActuallyRecovered(int healing, string label)
        {
            var skill = BattleSkillPipeline.Find("metal-alloy-reforge");
            var feedback = typeof(BattleCinematicPlayer).GetMethod("ImpactFeedback", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(feedback.Invoke(null, new object[] { skill, 0, false, false, null, healing }), Is.EqualTo(label));
        }

        private BattleState PartyBattle()
        {
            var lead = Monster("lead"); var reserve = Monster("reserve"); var foe = Monster("foe");
            var single = BattleSkills.Find("grass-leaf-dart");
            var multi = BattleSkills.Find("grass-rootfist-barrage");
            lead.SkillProgression = reserve.SkillProgression = new[] { single.Id };
            foe.SkillProgression = new[] { multi.Id };
            var stats = MonsterStats.For(lead, 20); var reserveStats = MonsterStats.For(reserve, 20);
            var battle = new BattleState(lead, foe, false, 7, 20, 20, equippedSkills: new[] { single }, enemyEquipment: new[] { multi });
            battle.ConfigurePlayerParty(new[] {
                new BattlePartyMember(lead, 20, stats.MaxHp, stats, new[] { single }),
                new BattlePartyMember(reserve, 20, reserveStats.MaxHp / 2, reserveStats, new[] { single }) });
            return battle;
        }

        [Test] public void SwitchFramePublishesTheNewCompanionBeforeItsEnemyReply()
        {
            var battle = PartyBattle();
            var preview = (BattleState)Call(battle, "CreateCinematicPreview");
            Assert.That(preview.TrySwitchPlayer(1), Is.True);
            Call(battle, "BeginHitPlayback", preview);
            Assert.That((bool)Call(battle, "TryPublishHit", false, 0), Is.True);
            Assert.That(battle.ActivePlayerIndex, Is.EqualTo(1));
            Assert.That(battle.PlayerMonster.Id, Is.EqualTo("reserve"));
            Assert.That(battle.PlayerHp, Is.EqualTo(battle.GetPartyMember(1).Hp));
            Assert.That((bool)Call(battle, "TryPublishHit", true, 0), Is.True);
            Call(battle, "CompleteHitPlayback");
            Assert.That(Snapshot(battle), Is.EqualTo(Snapshot(preview)));
        }

        [Test] public void ReserveItemFrameKeepsItsTargetSeparateFromTheActiveDefender()
        {
            var battle = PartyBattle();
            var preview = (BattleState)Call(battle, "CreateCinematicPreview");
            var catalog = CommerceCatalog.CreateDefaults(); _assets.Add(catalog);
            Assert.That((bool)Call(preview, "TryUseItem", catalog.FindItem(ItemIds.GreaterVitalDraught), 1), Is.True);
            Call(battle, "BeginHitPlayback", preview);
            Assert.That((bool)Call(battle, "TryPublishHit", false, 0), Is.True);
            Assert.That(battle.GetPartyMember(1).Hp, Is.EqualTo(preview.GetPartyMember(1).Hp));
            Assert.That(battle.ActivePlayerIndex, Is.Zero);
            Assert.That((bool)Call(battle, "TryPublishHit", true, 0), Is.True);
            Call(battle, "CompleteHitPlayback");
            Assert.That(Snapshot(battle), Is.EqualTo(Snapshot(preview)));
        }

        [TestCaseSource(nameof(MultiHits))]
        public void EachContactPublishesOnlyItsOwnAuthoritativeShieldAndHealthChange(string id)
        {
            var battle = Battle(id);
            Shield(battle, 20);
            var preview = (BattleState)Call(battle, "CreateCinematicPreview");
            Assert.That(preview.TryUseSkill(0), Is.True);
            int hp = battle.EnemyHp, shield = battle.EnemyShield;
            string expected = Snapshot(preview);
            Call(battle, "BeginHitPlayback", preview);
            Assert.That(battle.EnemyHp, Is.EqualTo(hp));
            Assert.That(battle.GetSkillUses(0), Is.EqualTo(battle.Skills[0].MaxUses));
            Assert.That((bool)Call(battle, "TryPublishHit", true, 0), Is.False, "Enemy cannot precede the player.");
            int hits = preview.LastPlayerHits;
            for (int i = 0; i < hits; i++)
            {
                Assert.That((bool)Call(battle, "TryPublishHit", false, i), Is.True, id + " strike " + i);
                Assert.That(battle.LastPlayerHits, Is.EqualTo(i + 1));
                Assert.That(battle.GetSkillUses(0), Is.EqualTo(battle.Skills[0].MaxUses - 1));
                Assert.That(battle.EnemyHp, Is.LessThanOrEqualTo(hp));
                Assert.That(battle.EnemyShield, Is.LessThanOrEqualTo(shield));
                Assert.That(battle.EnemyHp < hp || battle.EnemyShield < shield, Is.True);
                hp = battle.EnemyHp; shield = battle.EnemyShield;
                Assert.That((bool)Call(battle, "TryPublishHit", false, i), Is.False, "Duplicate marker is inert.");
                Assert.That(battle.EnemyHp, Is.EqualTo(hp));
                if (i < hits - 1) Assert.That(battle.LastPlayerDamage + battle.LastPlayerShieldAbsorbed,
                    Is.LessThan(preview.LastPlayerDamage + preview.LastPlayerShieldAbsorbed));
            }
            Call(battle, "CompleteHitPlayback");
            Assert.That(Snapshot(battle), Is.EqualTo(expected), "No outcome, random stream or save-format change.");
            Assert.That((bool)Call(battle, "TryPublishHit", false, hits), Is.False);
        }

        [TestCaseSource(nameof(MultiHits))]
        public void EnemyHitsRemainUnpublishedUntilTheirOwnMarkersAndInterruptionFinishesTheSecuredTurn(string id)
        {
            var battle = Battle(id, true);
            var preview = (BattleState)Call(battle, "CreateCinematicPreview");
            Assert.That(preview.TryUseSkill(0), Is.True);
            int before = battle.PlayerHp;
            string expected = Snapshot(preview);
            Call(battle, "BeginHitPlayback", preview);
            Assert.That((bool)Call(battle, "TryPublishHit", false, 0), Is.True);
            Assert.That(battle.PlayerHp, Is.EqualTo(before), "Player phase cannot publish the enemy's future damage.");
            Assert.That((bool)Call(battle, "TryPublishHit", true, 1), Is.False, "A skipped strike is rejected.");
            Assert.That((bool)Call(battle, "TryPublishHit", true, 0), Is.True);
            Assert.That(battle.LastEnemyHits, Is.EqualTo(1));
            Assert.That(battle.PlayerHp, Is.GreaterThan(preview.PlayerHp));
            Call(battle, "CompleteHitPlayback");
            Assert.That(Snapshot(battle), Is.EqualTo(expected));
            Call(battle, "CompleteHitPlayback");
            Assert.That(Snapshot(battle), Is.EqualTo(expected), "Repeated close cannot reroll or spend another use.");
        }
    }
}
