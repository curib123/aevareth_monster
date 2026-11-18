using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    /// <summary>
    /// The first-capture lesson guarantees exactly one legal wild Prism capture per journey. It never changes the capture
    /// formula, never bypasses trainer, Legendary or Ancient Guardian rules, and commits its claim with the capture itself.
    /// Seed 0's first roll fails against this fixture's full-health chance; see ValidFailedCaptureUsesOnePrismAndOneTurn.
    /// </summary>
    public sealed class TutorialCaptureGuaranteeTests
    {
        private string _folder, _path;
        private CommerceCatalog _catalog;
        private MonsterDefinition _hero, _enemy;
        private MapDefinition _map;
        private WorldSession _session;
        private MonsterDefinition[] Monsters => new[] { _hero, _enemy };
        private ItemDefinition Prism => _catalog.FindItem(ItemIds.Prism(MapElement.Grass));

        [SetUp] public void Setup()
        {
            _folder = Path.Combine(Path.GetTempPath(), "AevarethTutorialCaptureTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder); _path = Path.Combine(_folder, "world.json");
            _catalog = CommerceCatalog.CreateDefaults();
            _hero = Monster("hero", 72, 12); _enemy = Monster("enemy", 300, 1);
            _map = ScriptableObject.CreateInstance<MapDefinition>(); _map.Id = "realm"; _map.DisplayName = "Realm"; _map.EncounterPool = new[] { _enemy };
            _map.Nodes = new[] { new MapNodeDefinition { Id = "start", Trigger = NodeTrigger.Wild, WildPool = new[] { _enemy }, RewardCoins = 20 } };
            File.WriteAllText(_path, "{\"version\":11,\"coins\":1000,\"activeMonsterId\":\"hero\",\"skillSeed\":7,\"seenMonsterIds\":[\"hero\",\"enemy\"],\"monsterHealth\":[{\"monsterId\":\"hero\",\"hp\":36}]}");
            _session = new WorldSession(_path);
        }

        [TearDown] public void TearDown()
        {
            foreach (Object asset in new Object[] { _catalog, _hero, _enemy, _map }) Object.DestroyImmediate(asset);
            Assert.That(Path.GetFullPath(_folder).StartsWith(Path.GetFullPath(Path.Combine(Path.GetTempPath(), "AevarethTutorialCaptureTests")) + Path.DirectorySeparatorChar), Is.True);
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private static MonsterDefinition Monster(string id, int hp, int attack)
        {
            var m = ScriptableObject.CreateInstance<MonsterDefinition>();
            m.Id = id; m.DisplayName = id; m.MaxHp = hp; m.Attack = attack; m.Defence = 1; m.CritPercent = 5;
            m.SkillProgression = new[] { BattleSkills.ForElement(m.Element)[0].Id };
            return m;
        }

        private void BuyPrisms(int count) => Assert.That(_session.TryPurchaseItem(_catalog, Prism.Id, count, "buy-" + Guid.NewGuid().ToString("N")), Is.True, _session.LastError);

        private BattleState Battle(string node, int seed, bool trainer = false)
        {
            if (trainer) { _map.Nodes[0].Trigger = NodeTrigger.Trainer; _map.Nodes[0].TrainerMonster = _enemy; }
            _session.SelectMap(_map);
            Assert.That(_session.VisitNode(_map, node, 1), Is.EqualTo(NodeVisitResult.Battle), _session.LastError);
            return _session.CreateBattle("hero", Monsters, seed);
        }

        [Test] public void WithoutTheOwedLessonTheSameRollStillFails()
        {
            BuyPrisms(1);
            var battle = Battle("start", 0);
            Assert.That(_session.TutorialCaptureOffered, Is.False);
            Assert.That(_session.IsTutorialCaptureGuaranteed(battle, Prism), Is.False);
            Assert.That(_session.TryUseBattleItem(battle, Prism, "attempt"), Is.True, _session.LastError);
            Assert.That(battle.Captured, Is.False, "The normal capture formula and seeded roll are unchanged.");
            Assert.That(_session.HasUsedTutorialCapture, Is.False);
        }

        [Test] public void AnOwedLessonGuaranteesOneLegalWildCaptureAndSavesItsClaimWithTheCapture()
        {
            BuyPrisms(1);
            _map.CommonWildBaseHpCap = 13;
            _map.CommonWildOffencePercent = 55;
            _session.TutorialCaptureOffered = true;
            var battle = Battle("start", 0);
            double chance = battle.PrismChance(MapElement.Grass);
            Assert.That(chance, Is.GreaterThan(0).And.LessThan(1), "The real formula still applies to the displayed chance.");
            Assert.That(_session.IsTutorialCaptureGuaranteed(battle, Prism), Is.True);
            Assert.That(_session.PrismCaptureChance(battle, Prism), Is.EqualTo(chance), "The lesson does not rewrite the shown chance.");
            Assert.That(_session.TryUseBattleItem(battle, Prism, "attempt"), Is.True, _session.LastError);
            Assert.That(battle.Captured && battle.Victory && battle.IsOver, Is.True);
            Assert.That(battle.TurnNumber, Is.EqualTo(1));
            Assert.That(_session.Progress.GetItemCount(Prism.Id), Is.Zero, "Exactly one Prism is used.");
            Assert.That(_session.Progress.CapturedMonsterIds, Does.Contain("enemy"));
            Assert.That(_session.HasUsedTutorialCapture, Is.True);
            var reloaded = new WorldSession(_path);
            Assert.That(reloaded.HasUsedTutorialCapture, Is.True, "The claim is saved in the same document as the capture.");
            Assert.That(reloaded.Progress.CapturedMonsterIds, Does.Contain("enemy"));
            Assert.That(reloaded.Progress.GetMonsterStats(_enemy).MaxHp, Is.EqualTo(MonsterStats.For(_enemy, battle.EnemyLevel).MaxHp));
            Assert.That(reloaded.Progress.GetMonsterHp(_enemy), Is.GreaterThan(battle.EnemyMaxHp));
            Assert.That(_session.TryUseBattleItem(battle, Prism, "attempt"), Is.False, "A finished encounter accepts no further capture.");
            Assert.That(_session.Progress.GetItemCount(Prism.Id), Is.Zero, "A repeated command never spends a second Prism.");
            Assert.That(_session.Progress.CapturedMonsterIds.Count(id => id == "enemy"), Is.EqualTo(1), "The capture is recorded once.");
        }

        [Test] public void TheGuaranteeIsSpentByItsCaptureEvenIfTheLessonIsStillMarkedOwed()
        {
            BuyPrisms(2);
            _session.TutorialCaptureOffered = true;
            var first = Battle("start", 0);
            Assert.That(_session.TryUseBattleItem(first, Prism, "first"), Is.True, _session.LastError);
            Assert.That(first.Captured, Is.True);
            // A lost profile write leaves the lesson owed; the saved claim still prevents a second guarantee.
            _session.TutorialCaptureOffered = true;
            Assert.That(_session.TryEnterWorld(_map), Is.True, _session.LastError);
            var second = Battle("start", 0);
            Assert.That(_session.IsTutorialCaptureGuaranteed(second, Prism), Is.False);
            Assert.That(_session.TryUseBattleItem(second, Prism, "second"), Is.True, _session.LastError);
            Assert.That(second.Captured, Is.False, "Later captures use the normal chance.");
        }

        [Test] public void ANaturalFirstCaptureAlsoSpendsTheGuarantee()
        {
            BuyPrisms(1);
            var battle = Battle("start", 1);
            Assert.That(_session.TryUseBattleItem(battle, Prism, "lucky"), Is.True, _session.LastError);
            Assert.That(battle.Captured, Is.True, "Seed 1's first roll succeeds on its own.");
            _session.TutorialCaptureOffered = true;
            Assert.That(_session.HasUsedTutorialCapture, Is.True);
        }

        [Test] public void TrainerCompanionsRemainUncapturable()
        {
            BuyPrisms(1);
            _session.TutorialCaptureOffered = true;
            var battle = Battle("start", 0, trainer: true);
            string before = File.ReadAllText(_path);
            Assert.That(_session.IsTutorialCaptureGuaranteed(battle, Prism), Is.False);
            Assert.That(_session.TryUseBattleItem(battle, Prism, "no"), Is.False);
            Assert.That(battle.TurnNumber, Is.Zero);
            Assert.That(_session.Progress.GetItemCount(Prism.Id), Is.EqualTo(1));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before));
        }

        [TestCase(MonsterType.Legendary)]
        [TestCase(MonsterType.AncientGuardian)]
        public void LegendaryAndGuardianRulesAreNeverBypassed(MonsterType type)
        {
            _enemy.Type = type;
            BuyPrisms(1);
            _session.TutorialCaptureOffered = true;
            var battle = Battle("start", 0);
            Assert.That(_session.IsTutorialCaptureGuaranteed(battle, Prism), Is.False);
            Assert.That(_session.TryUseBattleItem(battle, Prism, "no"), Is.False, "A full-health " + type + " cannot be captured at all.");
            Assert.That(battle.Captured, Is.False);
            Assert.That(_session.Progress.GetItemCount(Prism.Id), Is.EqualTo(1));
        }

        [Test] public void AHiddenLegendaryNodeIsExcludedEvenForAnEligibleSpecies()
        {
            _map.Nodes[0].Legendary = true;
            BuyPrisms(1);
            _session.TutorialCaptureOffered = true;
            var battle = Battle("start", 0);
            Assert.That(_session.IsTutorialCaptureGuaranteed(battle, Prism), Is.False);
        }
    }
}
