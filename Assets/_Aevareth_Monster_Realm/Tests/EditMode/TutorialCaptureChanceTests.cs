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
    /// The first-capture lesson's wild target opens wounded so every Prism's real chance is above 50%; the throw then follows
    /// that chance with no forced success. Owned monsters (starter or captured) always have a 0% chance and reject Prisms.
    /// Seed 0's first roll (about .73) fails and seed 1's (about .25) succeeds against the opened target's chance.
    /// </summary>
    public sealed class TutorialCaptureChanceTests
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

        private static void AssertEveryPrismAboveTutorialChance(BattleState battle)
        {
            foreach (var element in Elements.All)
                Assert.That(battle.PrismChance(element), Is.GreaterThan(WorldSession.TutorialCaptureChance), element + " Prism");
        }

        [Test] public void WithoutTheOwedLessonTheWildOpensAtFullHealthAndTheSameRollFails()
        {
            BuyPrisms(1);
            var battle = Battle("start", 1);
            Assert.That(_session.IsTutorialCaptureTarget(battle), Is.False);
            Assert.That(battle.EnemyHp, Is.EqualTo(battle.EnemyMaxHp));
            Assert.That(battle.PrismChance(MapElement.Grass), Is.LessThan(.5));
            Assert.That(_session.TryUseBattleItem(battle, Prism, "attempt"), Is.True, _session.LastError);
            Assert.That(battle.Captured, Is.True, "Seed 1's roll beats even the full-health chance.");
        }

        [Test] public void AnOwedLessonOpensItsTargetAboveHalfChanceAndSavesThatHealth()
        {
            BuyPrisms(1);
            _session.TutorialCaptureOffered = true;
            var battle = Battle("start", 0);
            Assert.That(_session.IsTutorialCaptureTarget(battle), Is.True);
            Assert.That(battle.EnemyHp, Is.LessThan(battle.EnemyMaxHp).And.GreaterThan(0));
            AssertEveryPrismAboveTutorialChance(battle);
            Assert.That(_session.PrismCaptureChance(battle, Prism), Is.EqualTo(battle.PrismChance(MapElement.Grass)), "The shown chance is the real chance.");
            var reloaded = new WorldSession(_path);
            Assert.That(reloaded.TryResumeItemBattle(new[] { _map }, Monsters, "hero"), Is.True, reloaded.LastError);
            reloaded.TutorialCaptureOffered = true;
            var restored = reloaded.CreateBattle("hero", Monsters, 99);
            Assert.That(restored.EnemyHp, Is.EqualTo(battle.EnemyHp), "The opened health is saved with the battle checkpoint.");
        }

        [Test] public void TheTutorialThrowFollowsTheRealRollAndCanFail()
        {
            BuyPrisms(2);
            _session.TutorialCaptureOffered = true;
            var battle = Battle("start", 0);
            double chance = battle.PrismChance(MapElement.Grass);
            Assert.That(chance, Is.GreaterThan(.5).And.LessThan(new System.Random(0).NextDouble()));
            Assert.That(_session.TryUseBattleItem(battle, Prism, "attempt"), Is.True, _session.LastError);
            Assert.That(battle.Captured || battle.IsOver, Is.False, "No success is forced for the tutorial.");
            Assert.That(battle.TurnNumber, Is.EqualTo(1));
            Assert.That(_session.Progress.GetItemCount(Prism.Id), Is.EqualTo(1), "Exactly one Prism is used.");
            Assert.That(_session.HasUsedTutorialCapture, Is.False);
            Assert.That(_session.IsTutorialCaptureTarget(battle), Is.True, "The lesson continues in the same battle.");
        }

        [Test] public void ASuccessfulTutorialThrowSavesItsClaimAndTheMonsterBecomesUncapturable()
        {
            BuyPrisms(2);
            _session.TutorialCaptureOffered = true;
            var battle = Battle("start", 1);
            Assert.That(_session.TryUseBattleItem(battle, Prism, "attempt"), Is.True, _session.LastError);
            Assert.That(battle.Captured && battle.Victory && battle.IsOver, Is.True);
            Assert.That(_session.Progress.CapturedMonsterIds.Count(id => id == "enemy"), Is.EqualTo(1));
            var reloaded = new WorldSession(_path);
            Assert.That(reloaded.HasUsedTutorialCapture, Is.True, "The claim is saved in the same document as the capture.");
            Assert.That(reloaded.Progress.CapturedMonsterIds, Does.Contain("enemy"));
            Assert.That(_session.TryUseBattleItem(battle, Prism, "attempt"), Is.False, "A finished encounter accepts no further capture.");

            // A lost profile write leaves the lesson owed; the saved claim still ends the target.
            _session.TutorialCaptureOffered = true;
            Assert.That(_session.TryEnterWorld(_map), Is.True, _session.LastError);
            var second = Battle("start", 1);
            Assert.That(_session.IsTutorialCaptureTarget(second), Is.False);
            Assert.That(second.EnemyHp, Is.EqualTo(second.EnemyMaxHp));
            AssertOwnedOpponentRejectsPrisms(second);
        }

        [Test] public void TheStarterSpeciesIsNeverCapturable()
        {
            _map.Nodes[0].WildPool = new[] { _hero }; _map.EncounterPool = new[] { _hero };
            BuyPrisms(1);
            _session.TutorialCaptureOffered = true;
            var battle = Battle("start", 1);
            Assert.That(_session.IsTutorialCaptureTarget(battle), Is.False);
            Assert.That(battle.EnemyHp, Is.EqualTo(battle.EnemyMaxHp), "An owned species is not the lesson's target.");
            AssertOwnedOpponentRejectsPrisms(battle);
        }

        private void AssertOwnedOpponentRejectsPrisms(BattleState battle)
        {
            int prisms = _session.Progress.GetItemCount(Prism.Id);
            Assert.That(prisms, Is.GreaterThan(0));
            Assert.That(_session.PrismCaptureChance(battle, Prism), Is.Zero, "An owned monster has a strict 0% chance.");
            Assert.That(_session.BattleItemUseError(battle, Prism), Is.EqualTo(WorldSession.AlreadyOwnedError));
            Assert.That(_session.TryUseBattleItem(battle, Prism, "owned"), Is.False);
            Assert.That(battle.TurnNumber, Is.Zero);
            Assert.That(battle.Captured, Is.False);
            Assert.That(_session.Progress.GetItemCount(Prism.Id), Is.EqualTo(prisms), "No Prism is spent.");
        }

        [Test] public void ANaturalFirstCaptureAlsoEndsTheTarget()
        {
            BuyPrisms(1);
            var battle = Battle("start", 1);
            Assert.That(_session.TryUseBattleItem(battle, Prism, "lucky"), Is.True, _session.LastError);
            Assert.That(battle.Captured, Is.True);
            _session.TutorialCaptureOffered = true;
            Assert.That(_session.HasUsedTutorialCapture, Is.True);
        }

        [Test] public void TrainerCompanionsRemainUncapturable()
        {
            BuyPrisms(1);
            _session.TutorialCaptureOffered = true;
            var battle = Battle("start", 0, trainer: true);
            string before = File.ReadAllText(_path);
            Assert.That(_session.IsTutorialCaptureTarget(battle), Is.False);
            Assert.That(battle.EnemyHp, Is.EqualTo(battle.EnemyMaxHp));
            Assert.That(_session.TryUseBattleItem(battle, Prism, "no"), Is.False);
            Assert.That(battle.TurnNumber, Is.Zero);
            Assert.That(_session.Progress.GetItemCount(Prism.Id), Is.EqualTo(1));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before));
        }

        [Test] public void ARequiredCaptureChallengeIsExcludedFromTheFirstCaptureLesson()
        {
            _map.Nodes[0].RequiresCapture = true;
            BuyPrisms(1);
            _session.TutorialCaptureOffered = true;
            var battle = Battle("start", 0);
            Assert.That(_session.IsTutorialCaptureTarget(battle), Is.False);
        }

        [Test] public void AnAuthoredDivineChallengeKeepsItsNormalCaptureOpening()
        {
            _enemy.Kind = MonsterKind.Divine;
            var node = _map.Nodes[0];
            node.FixedMonster = _enemy;
            node.StandaloneGameplay = true;
            node.RequiresCapture = true;
            BuyPrisms(1);
            _session.TutorialCaptureOffered = true;
            var battle = Battle("start", 0);
            Assert.That(battle.EnemyMonster, Is.SameAs(_enemy));
            Assert.That(_session.IsTutorialCaptureTarget(battle), Is.False);
            Assert.That(battle.EnemyHp, Is.EqualTo(battle.EnemyMaxHp));
            Assert.That(_session.PrismCaptureChance(battle, Prism), Is.EqualTo(.01).Within(1e-9));
            Assert.That(_session.TryUseBattleItem(battle, Prism, "divine-attempt"), Is.True, _session.LastError);
            Assert.That(battle.Captured, Is.False, "Seed zero fails the full-health Divine throw.");
            Assert.That(battle.TurnNumber, Is.EqualTo(1));
            Assert.That(_session.Progress.GetItemCount(Prism.Id), Is.Zero);
            Assert.That(_session.HasUsedTutorialCapture, Is.False);
            var reopened = new WorldSession(_path);
            Assert.That(reopened.TryResumeItemBattle(new[] { _map }, Monsters, "hero"), Is.True, reopened.LastError);
            var restored = reopened.CreateBattle("hero", Monsters, 99);
            Assert.That(restored.PrismChance(MapElement.Grass), Is.EqualTo(battle.PrismChance(MapElement.Grass)));
            Assert.That(restored.TurnNumber, Is.EqualTo(1));
        }

        [Test] public void DivineCaptureCanSucceedAndCannotBeRepeated()
        {
            _enemy.Kind = MonsterKind.Divine;
            var node = _map.Nodes[0];
            node.FixedMonster = _enemy;
            node.StandaloneGameplay = true;
            node.RequiresCapture = true;
            BuyPrisms(1);
            int seed = 0;
            while (seed < 10000 && new System.Random(seed).NextDouble() >= .01) seed++;
            Assert.That(seed, Is.LessThan(10000));
            var battle = Battle("start", seed);
            Assert.That(_session.PrismCaptureChance(battle, Prism), Is.EqualTo(.01).Within(1e-9));
            Assert.That(_session.TryUseBattleItem(battle, Prism, "divine-lucky"), Is.True, _session.LastError);
            Assert.That(battle.Captured && battle.Victory, Is.True);
            Assert.That(new WorldSession(_path).Progress.CapturedMonsterIds, Does.Contain("enemy"));
            Assert.That(_session.PrismCaptureChance(battle, Prism), Is.Zero);
        }
    }
}
