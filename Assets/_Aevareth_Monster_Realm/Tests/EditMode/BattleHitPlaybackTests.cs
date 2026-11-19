using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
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
