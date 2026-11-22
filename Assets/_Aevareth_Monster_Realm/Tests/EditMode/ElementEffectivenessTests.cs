using System;
using System.Collections.Generic;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class ElementEffectivenessTests
    {
        // Rows and columns follow the stable serialized MapElement ordering.
        private static readonly string[] Expected =
        {
            "NAANNADNDD",
            "DNDAAANNND",
            "DANANANNDD",
            "NDDNADAANN",
            "NDNDNDAAAN",
            "DDDAANNANN",
            "ANNDDNNDAA",
            "NNNDDDANAA",
            "ANANDNDDNA",
            "AAANNNDDDN"
        };

        public static IEnumerable<TestCaseData> EveryMatchup()
        {
            foreach (MapElement attack in Elements.All)
            foreach (MapElement defend in Elements.All)
            {
                char value = Expected[(int)attack][(int)defend];
                yield return new TestCaseData(attack, defend, value == 'A' ? 150 : value == 'D' ? 75 : 100);
            }
        }

        [TestCaseSource(nameof(EveryMatchup))]
        public void MatchupUsesTheSpecifiedV1Percent(MapElement attacker, MapElement defender, int expected)
        {
            Assert.That(Elements.EffectivenessPercent(attacker, defender), Is.EqualTo(expected));
        }

        [TestCaseSource(nameof(EveryMatchup))]
        public void EveryMatchupAffectsTheActualSkillDamage(MapElement attacker, MapElement defender, int expected)
        {
            var player = Monster(attacker);
            var target = Monster(defender);
            try
            {
                target.Defence = 10;
                var move = BattleSkills.ForElement(attacker)[0];
                var battle = new BattleState(player, target, false, 0, 1, 1, null,
                    new MonsterStats(1000, 32, 0, 0f), new[] { move });
                int damage = ExpectedDamage(move, expected);
                Assert.That(battle.PreviewSkillDamage(0), Is.EqualTo(damage));
                Assert.That(battle.TryUseSkill(0), Is.True);
                Assert.That(battle.LastPlayerDamage, Is.EqualTo(damage));
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(target); }
        }

        [Test]
        public void ElementMultiplierAppliesAfterDefence()
        {
            var player = Monster(MapElement.Fire);
            var target = Monster(MapElement.Water);
            try
            {
                target.Defence = 10;
                var move = BattleSkills.ForElement(MapElement.Fire)[0];
                var battle = new BattleState(player, target, false, 0, 1, 1, null,
                    new MonsterStats(1000, 32, 0, 0f), new[] { move });
                // Cinder Brand: round(32 * 90%) - 10 * 50% = 24; Fire vs Water = 150%.
                Assert.That(battle.PreviewSkillDamage(0), Is.EqualTo(36));
                Assert.That(battle.TryUseSkill(0), Is.True);
                Assert.That(battle.LastPlayerDamage, Is.EqualTo(36));
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(target); }
        }

        [Test]
        public void LegacyCheckpointUsesV1BeforeCriticalAndShieldAbsorption()
        {
            var player = Monster(MapElement.Fire);
            var target = Monster(MapElement.Water);
            try
            {
                target.Defence = 10;
                var stats = new MonsterStats(1000, 32, 0, .5f);
                var battle = new BattleState(player, target, false, 1, 1, 1, null, stats);
                var capture = typeof(BattleState).GetMethod("CaptureSnapshot", BindingFlags.NonPublic | BindingFlags.Instance);
                var restore = typeof(BattleState).GetMethod("RestoreSnapshot", BindingFlags.NonPublic | BindingFlags.Static);
                var saved = (BattleSnapshot)capture.Invoke(battle, null);
                saved.rules.strongPercent = 125;
                saved.enemy.shield = 25;
                saved.enemy.shieldTurns = 2;
                var loaded = JsonUtility.FromJson<BattleSnapshot>(JsonUtility.ToJson(saved));
                Assert.That(loaded.rules.strongPercent, Is.EqualTo(125), "The legacy value remains readable in saved data.");
                var resumed = (BattleState)restore.Invoke(null, new object[] { loaded, player, target, stats });
                Assert.That(resumed.PreviewSkillDamage(0), Is.EqualTo(36), "Current elemental rules apply after resuming.");
                Assert.That(resumed.TryUseSkill(0), Is.True);
                Assert.That(resumed.LastPlayerCritical, Is.True);
                Assert.That(resumed.LastPlayerShieldAbsorbed, Is.EqualTo(25));
                Assert.That(resumed.LastPlayerDamage, Is.EqualTo(29), "36 becomes 54 on a critical hit before the shield absorbs 25.");
                Assert.That(resumed.EnemyHpAfterPlayerAction, Is.EqualTo(971));
            }
            finally { Object.DestroyImmediate(player); Object.DestroyImmediate(target); }
        }

        [Test]
        public void InvalidElementValuesAreRejected()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => Elements.EffectivenessPercent((MapElement)(-1), MapElement.Fire));
            Assert.Throws<ArgumentOutOfRangeException>(() => Elements.EffectivenessPercent(MapElement.Fire, (MapElement)10));
        }

        [Test]
        public void MissingDuplicateAndUnknownConfigurationIsRejected()
        {
            var parse = typeof(Elements).GetMethod("ParseEffectiveness", BindingFlags.NonPublic | BindingFlags.Static);
            Assert.That(parse, Is.Not.Null);
            var asset = Resources.Load<TextAsset>("Aevareth/Adventure/ElementEffectiveness");
            Assert.That(asset, Is.Not.Null);
            string json = asset.text;
            string missingRows = "{\"system\":\"AevarethElementEffectiveness\",\"version\":1,\"advantagePercent\":150,\"disadvantagePercent\":75,\"neutralPercent\":100,\"elements\":[]}";
            string[] malformed =
            {
                null,
                missingRows,
                json.Replace("\"element\":\"Fire\"", "\"element\":\"Grass\""),
                json.Replace("\"element\":\"Fire\"", "\"element\":\"Unknown\""),
                json.Replace("[\"Fire\",\"Water\",\"Ice\"]", "[\"Fire\",\"Fire\",\"Ice\"]")
            };
            foreach (string value in malformed)
            {
                if (value != null && value != missingRows) Assert.That(value, Is.Not.EqualTo(json));
                var error = Assert.Throws<TargetInvocationException>(() => parse.Invoke(null, new object[] { value }));
                Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
            }
        }

        private static int ExpectedDamage(BattleSkill skill, int matchup)
        {
            int hits=skill.Effects?.Hits??1, defence=skill.Behavior==SkillBehavior.Piercing?5:10, result=0;
            defence=defence*(100-(skill.Effects?.PiercePercent??0))/100;
            for(int hit=0;hit<hits;hit++)
            {
                int power=skill.PowerPercent/hits+(hit==0?skill.PowerPercent%hits:0);
                int neutral=Math.Max(1,(32*power+50)/100-defence*50/(100*hits));
                result+=(neutral*matchup+50)/100;
            }
            return result;
        }

        private static MonsterDefinition Monster(MapElement element)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id = monster.DisplayName = element.ToString();
            monster.Element = element; monster.MaxHp = 1000; monster.Attack = 32;
            monster.SkillProgression = new[] { BattleSkills.ForElement(element)[0].Id };
            monster.Defence = monster.CritPercent = 0; monster.Passive = PassiveKind.None;
            return monster;
        }
    }
}
