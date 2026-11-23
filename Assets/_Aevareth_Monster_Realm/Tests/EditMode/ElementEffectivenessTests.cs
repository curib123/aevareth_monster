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
        private static readonly string[] OriginalSnapshot =
        {
            "NAANNADNDD", "DNDAAANNND", "DANANANNDD", "NDDNADAANN", "NDNDNDAAAN",
            "DDDAANNANN", "ANNDDNNDAA", "NNNDDDANAA", "ANANDNDDNA", "AAANNNDDDN"
        };
        // Rows and columns follow the stable serialized MapElement ordering.
        private static readonly string[] Expected =
        {
            "NAANNADNDDANNDNNNNN",
            "DNDAAANNNDNNNNNDNNA",
            "DANANANNDDNNNANANNN",
            "NDDNADAANNNNNNNNNNN",
            "NDNDNDAAANNNNANDDNA",
            "DDDAANNANNNANDNNNNN",
            "ANNDDNNDAANNNNDNDNN",
            "NNNDDDANAANNNNDNNNN",
            "ANANDNDDNANNADDADND",
            "AAANNNDDDNNNNNNNNAN",
            "DNADADNNANNNNNANANN",
            "NAANADDNNNNNDDNNNNN",
            "NNNNNNDADADANDNNNAD",
            "NDDNDANNNNNNADANANN",
            "NNDANNNANNDANDNNNNN",
            "NADNANNNDNANNDNNNNN",
            "NNNNNNANNADNNDDNNAN",
            "NNNNNNDNNDNAANNNNDA",
            "NDNNDNNNDNNNNAANANN"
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

        public static IEnumerable<TestCaseData> ExistingSkillMatchups()
        {
            foreach (var test in EveryMatchup())
                // The original 100 battle fixtures retain production equipment; new arsenals arrive in phase 3.
                if ((int)(MapElement)test.Arguments[0] < 10 && (int)(MapElement)test.Arguments[1] < 10) yield return test;
        }

        [Test]
        public void OriginalHundredDirectedPairsRemainUnchanged()
        {
            for (int attacker = 0; attacker < 10; attacker++)
            {
                Assert.That(Expected[attacker].Substring(0, 10), Is.EqualTo(OriginalSnapshot[attacker]));
                for (int defender = 0; defender < 10; defender++)
                {
                    char cell = OriginalSnapshot[attacker][defender];
                    Assert.That(Elements.EffectivenessPercent((MapElement)attacker, (MapElement)defender),
                        Is.EqualTo(cell == 'A' ? 150 : cell == 'D' ? 75 : 100));
                }
            }
        }

        [Test]
        public void ParserAcceptsVariableAndEmptyCategoriesWhenTheDefenderUnionIsComplete()
        {
            var parse = typeof(Elements).GetMethod("ParseEffectiveness", BindingFlags.NonPublic | BindingFlags.Static);
            string json = Resources.Load<TextAsset>("Aevareth/Adventure/ElementEffectiveness").text;
            string moved = json.Replace("\"advantage\":[\"Fire\",\"Water\",\"Ice\",\"Land\"]", "\"advantage\":[]")
                .Replace("\"neutral\":[\"Grass\",\"Air\",\"Electric\",\"Dark\",\"Dragonic\",\"Mythic\",\"Crystal\",\"Wood\",\"Glass\",\"Hybrid\",\"Tech\"]",
                    "\"neutral\":[\"Grass\",\"Air\",\"Electric\",\"Dark\",\"Dragonic\",\"Mythic\",\"Crystal\",\"Wood\",\"Glass\",\"Hybrid\",\"Tech\",\"Fire\",\"Water\",\"Ice\",\"Land\"]");
            Assert.That(moved, Is.Not.EqualTo(json));
            var table = (int[,])parse.Invoke(null, new object[] { moved });
            Assert.That(table[0, (int)MapElement.Fire], Is.EqualTo(100));
            Assert.That(table[0, (int)MapElement.Light], Is.EqualTo(75));
        }

        [TestCaseSource(nameof(EveryMatchup))]
        public void MatchupUsesTheSpecifiedV1Percent(MapElement attacker, MapElement defender, int expected)
        {
            Assert.That(Elements.EffectivenessPercent(attacker, defender), Is.EqualTo(expected));
        }

        [TestCaseSource(nameof(ExistingSkillMatchups))]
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
            Assert.Throws<ArgumentOutOfRangeException>(() => Elements.EffectivenessPercent((MapElement)19, MapElement.Fire));
            Assert.Throws<ArgumentOutOfRangeException>(() => Elements.EffectivenessPercent(MapElement.Fire, (MapElement)(-1)));
            Assert.Throws<ArgumentOutOfRangeException>(() => Elements.EffectivenessPercent(MapElement.Fire, (MapElement)19));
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
                json.Replace("[\"Fire\",\"Water\",\"Ice\",\"Land\"]", "[\"Fire\",\"Fire\",\"Ice\",\"Land\"]"),
                json.Replace("[\"Fire\",\"Water\",\"Ice\",\"Land\"]", "[\"Light\",\"Water\",\"Ice\",\"Land\"]"),
                json.Replace("[\"Fire\",\"Water\",\"Ice\",\"Land\"]", "[\"Fire\",\"Water\",\"Ice\"]"),
                json.Replace("[\"Fire\",\"Water\",\"Ice\",\"Land\"]", "null"),
                json.Replace("[\"Fire\",\"Water\",\"Ice\",\"Land\"]", "[\"Unknown\",\"Water\",\"Ice\",\"Land\"]")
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
            monster.SkillProgression = BattleSkills.ForElement(element).Count == 0 ? Array.Empty<string>() : new[] { BattleSkills.ForElement(element)[0].Id };
            monster.Defence = monster.CritPercent = 0; monster.Passive = PassiveKind.None;
            return monster;
        }
    }
}
