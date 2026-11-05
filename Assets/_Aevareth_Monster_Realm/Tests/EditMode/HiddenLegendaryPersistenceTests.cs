using System;
using System.IO;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class HiddenLegendaryPersistenceTests
    {
        private string _folder, _path;
        private MonsterDefinition _hero, _legendary;
        private MapDefinition _map;
        private MapNodeDefinition Secret => _map.Nodes[0];
        private MonsterDefinition[] Monsters => new[] { _hero, _legendary };

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "AevarethHiddenLegendary", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            _path = Path.Combine(_folder, "world.json");
            _hero = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset"));
            _hero.Id = "hero"; _hero.MaxHp = 1000; _hero.Attack = 1000; _hero.CritPercent = 0;
            _legendary = Object.Instantiate(_hero);
            _legendary.Id = "hidden-legend"; _legendary.Type = MonsterType.Legendary;
            _legendary.AcquisitionMethods = MonsterAcquisitionMethods.SecretEncounter;
            _legendary.MaxHp = 1; _legendary.Attack = 1; _legendary.Defence = 0;
            _map = ScriptableObject.CreateInstance<MapDefinition>();
            _map.Id = "hidden-realm"; _map.EncounterPool = new[] { _hero };
            _map.Nodes = new[] {
                new MapNodeDefinition { Id = "secret-refuge", Trigger = NodeTrigger.Wild, Legendary = true,
                    WildPool = new[] { _legendary }, Level = 1, CaptureResistance = 1.65f, AllowReplay = true,
                    HideUntilUnlocked = true, RewardCoins = 23 },
                new MapNodeDefinition { Id = "path", Trigger = NodeTrigger.None }
            };
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_hero); Object.DestroyImmediate(_legendary); Object.DestroyImmediate(_map);
            Assert.That(Path.GetFullPath(_folder).StartsWith(Path.GetFullPath(Path.Combine(Path.GetTempPath(),
                "AevarethHiddenLegendary")) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase), Is.True);
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        private WorldSession Load(string extra = "")
        {
            File.WriteAllText(_path, "{\"version\":13,\"activeMonsterId\":\"hero\",\"skillSeed\":7," +
                "\"inventory\":[{\"itemId\":\"prism-land\",\"count\":1}]" + extra + "}");
            var world = new WorldSession(_path);
            world.SelectMap(_map);
            return world;
        }

        private BattleState Battle(WorldSession world, int seed = 1)
        {
            Assert.That(world.VisitNode(_map, Secret.Id, seed), Is.EqualTo(NodeVisitResult.Battle), world.LastError);
            return world.CreateBattle("hero", Monsters, seed);
        }

        private void LeaveAndReturn(WorldSession world)
        {
            Assert.That(world.TryBeginPlatformerTravel(_map, "path"), Is.True, world.LastError);
            Assert.That(world.ArriveAtNode(), Is.True, world.LastError);
            Assert.That(world.TryBeginPlatformerTravel(_map, Secret.Id), Is.True, world.LastError);
            Assert.That(world.ArriveAtNode(), Is.True, world.LastError);
        }

        [Test]
        public void EnteringHiddenEncounterPersistsDiscoveryBeforeBattleAndOnlyOnce()
        {
            var world = Load();
            Assert.That(world.VisitNode(_map, Secret.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
            var reopened = new WorldSession(_path);
            Assert.That(reopened.Progress.HasSeenMonster(_legendary.Id), Is.True);
            Assert.That(reopened.Progress.HasStoryFlag("legendary-discovered:hidden-legend"), Is.True);
            string saved = File.ReadAllText(_path);
            Assert.That(world.RecordEncounterSeen(), Is.True);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved), "Repeated discovery must not rewrite the save.");
        }

        [Test]
        public void FailedDiscoverySaveDoesNotPublishEncounterOrProgress()
        {
            var world = Load();
            File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(world.VisitNode(_map, Secret.Id, 1), Is.EqualTo(NodeVisitResult.Locked));
            Assert.That(world.Encounter, Is.Null);
            Assert.That(world.Progress.HasSeenMonster(_legendary.Id), Is.False);
            Assert.That(world.Progress.HasStoryFlag("legendary-discovered:hidden-legend"), Is.False);
        }

        [Test]
        public void DefeatingHiddenLegendaryPermanentlyClosesEncounterAndPreventsRewardFarming()
        {
            var world = Load(); var battle = Battle(world);
            Assert.That(world.TryBattleAttack(battle), Is.True, world.LastError);
            Assert.That(battle.Victory, Is.True); Assert.That(battle.Captured, Is.False);
            Assert.That(world.Progress.HasStoryFlag("legendary-defeated:hidden-legend"), Is.True);
            Assert.That(world.Progress.HasStoryFlag("legendary-captured:hidden-legend"), Is.False);
            int coins = world.Progress.Coins, experience = world.Progress.GetMonsterExperience(_hero.Id);
            LeaveAndReturn(world);
            Assert.That(world.HasNodeEvent(_map, Secret), Is.False);
            Assert.That(world.GetWildPreview(_map, Secret, 1), Is.Null);
            Assert.That(world.IsNodeVisible(_map, Secret), Is.False);
            Assert.That(world.VisitNode(_map, Secret.Id, 1), Is.EqualTo(NodeVisitResult.Empty));
            Assert.That(world.Progress.Coins, Is.EqualTo(coins));
            Assert.That(world.Progress.GetMonsterExperience(_hero.Id), Is.EqualTo(experience));
            Assert.That(new WorldSession(_path).HasNodeEvent(_map, Secret), Is.False);
        }

        [Test]
        public void CapturingHiddenLegendaryAtOneHpPersistsLevelOneAndCannotRepeatAfterRelease()
        {
            var prism = CommerceCatalog.Load().PrismFor(MapElement.Grass);
            for (int seed = 0; seed < 100; seed++)
            {
                var world = Load(); var battle = Battle(world, seed);
                Assert.That(battle.EnemyHp, Is.EqualTo(1));
                Assert.That(world.TryCapturePrism(battle, prism.Id, "hidden-capture-" + seed, battle.TurnNumber), Is.True, world.LastError);
                if (!battle.Captured) continue;
                Assert.That(world.Progress.HasStoryFlag("legendary-captured:hidden-legend"), Is.True);
                Assert.That(world.Progress.HasStoryFlag("legendary-defeated:hidden-legend"), Is.False);
                Assert.That(world.Progress.GetMonsterLevel(_legendary.Id), Is.EqualTo(1));
                Assert.That(world.TryRemoveMonster(_legendary.Id, _hero.Id, Monsters), Is.True, world.LastError);
                var reopened = new WorldSession(_path); reopened.SelectMap(_map); LeaveAndReturn(reopened);
                Assert.That(reopened.Progress.CapturedMonsterIds, Does.Not.Contain(_legendary.Id));
                Assert.That(reopened.Progress.HasStoryFlag("legendary-captured:hidden-legend"), Is.True);
                Assert.That(reopened.HasNodeEvent(_map, Secret), Is.False);
                Assert.That(reopened.VisitNode(_map, Secret.Id, seed), Is.EqualTo(NodeVisitResult.Empty));
                return;
            }
            Assert.Fail("Expected a successful capture in the deterministic seed range.");
        }

        [Test]
        public void FailedVictorySaveKeepsBattleAndSecretAvailableUntilRetryCommits()
        {
            var world = Load(); var battle = Battle(world);
            int coins = world.Progress.Coins, experience = world.Progress.GetMonsterExperience(_hero.Id);
            File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(world.TryBattleAttack(battle), Is.False);
            Assert.That(battle.IsOver, Is.False);
            Assert.That(world.Progress.HasStoryFlag("legendary-defeated:hidden-legend"), Is.False);
            Assert.That(world.Progress.HasCompleted(_map.Id, Secret.Id), Is.False);
            Assert.That(world.Progress.Coins, Is.EqualTo(coins));
            Assert.That(world.Progress.GetMonsterExperience(_hero.Id), Is.EqualTo(experience));
            Directory.Delete(_path);
            Assert.That(world.TryBattleAttack(battle), Is.True, world.LastError);
            Assert.That(world.Progress.HasStoryFlag("legendary-defeated:hidden-legend"), Is.True);
            Assert.That(new WorldSession(_path).HasNodeEvent(_map, Secret), Is.False);
        }

        [Test]
        public void LegacyRepeatCheckpointCanFinishWithoutReacquiringReleasedLegendaryOrAwardingRewards()
        {
            var prism = CommerceCatalog.Load().PrismFor(MapElement.Grass);
            for (int seed = 0; seed < 100; seed++)
            {
                // Reproduce an accepted pre-upgrade replay checkpoint using its former unrestricted acquisition rules.
                _legendary.AcquisitionMethods = MonsterAcquisitionMethods.Legacy;
                var world = Load(",\"monsterExperience\":[{\"monsterId\":\"hidden-legend\",\"experience\":0}]");
                Battle(world, seed);
                _legendary.AcquisitionMethods = MonsterAcquisitionMethods.SecretEncounter;
                var reopened = new WorldSession(_path);
                Assert.That(reopened.TryResumeItemBattle(new[] { _map }, Monsters, _hero.Id), Is.True, reopened.LastError);
                var battle = reopened.CreateBattle(_hero.Id, Monsters, 999);
                int coins = reopened.Progress.Coins, experience = reopened.Progress.GetMonsterExperience(_hero.Id);
                Assert.That(reopened.TryCapturePrism(battle, prism.Id, "legacy-hidden-capture-" + seed, battle.TurnNumber), Is.True, reopened.LastError);
                if (!battle.Captured) continue;
                Assert.That(reopened.HasPendingBattle, Is.False);
                Assert.That(reopened.Encounter, Is.Null);
                Assert.That(reopened.Progress.CapturedMonsterIds, Does.Not.Contain(_legendary.Id));
                Assert.That(reopened.Progress.Coins, Is.EqualTo(coins));
                Assert.That(reopened.Progress.GetMonsterExperience(_hero.Id), Is.EqualTo(experience));
                Assert.That(new WorldSession(_path).HasNodeEvent(_map, Secret), Is.False);
                return;
            }
            Assert.Fail("Expected a successful legacy battle result in the deterministic seed range.");
        }

        [TestCase(",\"capturedMonsterIds\":[\"hidden-legend\"]")]
        [TestCase(",\"monsterExperience\":[{\"monsterId\":\"hidden-legend\",\"experience\":0}]")]
        [TestCase(",\"completedNodes\":[\"hidden-realm/secret-refuge\"]")]
        [TestCase(",\"storyFlags\":[\"legendary-defeated:hidden-legend\"]")]
        [TestCase(",\"storyFlags\":[\"legendary-captured:hidden-legend\"]")]
        public void ExistingTerminalEvidencePreventsHiddenEncounterWithoutRewritingOlderSaves(string extra)
        {
            var world = Load(extra); string before = File.ReadAllText(_path);
            Assert.That(world.HasNodeEvent(_map, Secret), Is.False);
            Assert.That(world.VisitNode(_map, Secret.Id, 1), Is.EqualTo(NodeVisitResult.Empty));
            Assert.That(world.IsNodeVisible(_map, Secret), Is.False);
            Assert.That(world.Encounter, Is.Null);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EncounterLossOrRetreatPreservesDiscoveryAndAllowsRetry(bool retreat)
        {
            var world = Load();
            if (retreat) Assert.That(world.TryBattleRetreat(Battle(world)), Is.True, world.LastError);
            else
            {
                Assert.That(world.VisitNode(_map, Secret.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(world.ResolveEncounter(false, false), Is.True, world.LastError);
            }
            var reopened = new WorldSession(_path); reopened.SelectMap(_map);
            Assert.That(reopened.Progress.HasStoryFlag("legendary-discovered:hidden-legend"), Is.True);
            Assert.That(reopened.Progress.HasStoryFlag("legendary-defeated:hidden-legend"), Is.False);
            Assert.That(reopened.Progress.HasStoryFlag("legendary-captured:hidden-legend"), Is.False);
            Assert.That(reopened.HasNodeEvent(_map, Secret), Is.True);
            Assert.That(reopened.VisitNode(_map, Secret.Id, 2), Is.EqualTo(NodeVisitResult.Battle));
        }

        [Test]
        public void LegacySeenOnlyLegendaryRemainsAvailableAndGetsDiscoveryFlag()
        {
            var world = Load(",\"seenMonsterIds\":[\"hidden-legend\"]");
            Assert.That(world.HasNodeEvent(_map, Secret), Is.True);
            Assert.That(world.VisitNode(_map, Secret.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(new WorldSession(_path).Progress.HasStoryFlag("legendary-discovered:hidden-legend"), Is.True);
        }

        [TestCase(MonsterType.Common, MonsterAcquisitionMethods.WildEncounter)]
        [TestCase(MonsterType.Rare, MonsterAcquisitionMethods.Shop)]
        [TestCase(MonsterType.Legendary, MonsterAcquisitionMethods.Legacy)]
        public void OtherWildAndOlderNativeLegendaryChallengesKeepTheirReplayRules(MonsterType type, MonsterAcquisitionMethods acquisition)
        {
            _legendary.Type = type; _legendary.AcquisitionMethods = acquisition;
            var world = Load();
            Assert.That(world.VisitNode(_map, Secret.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(world.ResolveEncounter(true, false), Is.True, world.LastError);
            LeaveAndReturn(world);
            Assert.That(world.HasNodeEvent(_map, Secret), Is.True);
            Assert.That(world.VisitNode(_map, Secret.Id, 2), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(world.Progress.HasStoryFlag("legendary-defeated:hidden-legend"), Is.False);
        }
    }
}
