using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class HybridSkillContractTests
    {
        [Serializable] private sealed class Baseline { public Entry[] skills; }
        [Serializable] private sealed class Entry
        {
            public string id, name, type, iconGuid, originalEffect;
            public long iconFileId;
            public int maxUses;
        }

        [Test]
        public void AllOriginalNamesIconsAndUseCapsMatchTheFrozenSource()
        {
            var source = AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/_Aevareth_Monster_Realm/Tests/Fixtures/skill-hybrid-identity.json");
            var entries = JsonUtility.FromJson<Baseline>(source.text).skills;
            Assert.That(entries, Has.Length.EqualTo(120));
            foreach (var entry in entries)
            {
                var skill = BattleSkills.Find(entry.id);
                Assert.That(skill, Is.Not.Null, entry.id);
                Assert.That(skill.DisplayName, Is.EqualTo(entry.name), entry.id);
                Assert.That(skill.MaxUses, Is.EqualTo(entry.maxUses), entry.id);
                Assert.That(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(SkillArtworkView.Resolve(skill),
                    out string guid, out long localId), Is.True, entry.id);
                Assert.That(guid, Is.EqualTo(entry.iconGuid), entry.id);
                Assert.That(localId, Is.EqualTo(entry.iconFileId), entry.id);
                var type = typeof(BattleSkill).GetProperty("Type");
                Assert.That(type, Is.Not.Null, "Gameplay type must be independent of the retained serialized presentation enums.");
                Assert.That(type.GetValue(skill).ToString(), Is.EqualTo(entry.type), entry.id);
            }
        }

        [Test]
        public void FiveSkillKindsRemainAndPassiveIsNotASkillTypeAndLegacyEnumNumbersStayStable()
        {
            var type = typeof(BattleSkill).Assembly.GetType("Aevareth.Adventure.SkillType");
            Assert.That(type, Is.Not.Null);
            Assert.That(Enum.GetNames(type), Is.EqualTo(new[] { "Attack", "Buff", "Debuff", "Shield" }),
                "Passive is not a skill type; Attack covers the Ranged and Direct kinds.");
            Assert.That(Enum.GetNames(typeof(SkillKind)), Is.EqualTo(new[] { "Ranged", "Direct", "Buff", "Shield", "Debuff" }));
            Assert.That(Enum.GetNames(typeof(SkillRole)), Is.EqualTo(new[] { "Ranged", "Direct", "Buff", "Shield", "Debuff" }));
            Assert.That((int)SkillKind.Ranged, Is.Zero);
            Assert.That((int)SkillKind.Direct, Is.EqualTo(1));
            Assert.That((int)SkillKind.Buff, Is.EqualTo(2));
            Assert.That((int)SkillKind.Shield, Is.EqualTo(3));
            Assert.That((int)SkillKind.Debuff, Is.EqualTo(4));
        }

        [Test]
        public void AcceptedCastsSpendOnlyUsesAndNeverLegacyEnergy()
        {
            var player = ScriptableObject.CreateInstance<MonsterDefinition>();
            var enemy = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                player.Id = "hybrid-player"; enemy.Id = "hybrid-enemy";
                player.Element = enemy.Element = MapElement.Water;
                player.SkillProgression = new[] { "water-pressure-needle" };
                enemy.SkillProgression = new[] { "water-bubble-shot" };
                var skill = BattleSkills.Find("water-pressure-needle");
                var battle = new BattleState(player, enemy, false, 1, 1, 1, null,
                    new MonsterStats(10000, 20, 10, 0), new[] { skill },
                    enemyStats: new MonsterStats(10000, 1, 10, 0));
                int playerEnergy = battle.PlayerEnergy, enemyEnergy = battle.EnemyEnergy;
                Assert.That(battle.TryUseSkill(0), Is.True);
                Assert.That(battle.GetSkillUses(0), Is.EqualTo(24));
                Assert.That(battle.PlayerEnergy, Is.EqualTo(playerEnergy));
                Assert.That(battle.EnemyEnergy, Is.EqualTo(enemyEnergy));
                Assert.That(BattleSkills.All.All(s => s.EnergyCost == 0), Is.True);
            }
            finally { UnityEngine.Object.DestroyImmediate(player); UnityEngine.Object.DestroyImmediate(enemy); }
        }
    }
}
