using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class AdventureTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private string _directory;
        private string _savePath;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-world-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _savePath = Path.Combine(_directory, "world-progress.json");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (ScriptableObject asset in _assets)
                Object.DestroyImmediate(asset);
            _assets.Clear();
            if (Directory.Exists(_savePath))
                Directory.Delete(_savePath);
            foreach (string path in Directory.GetFiles(_directory))
                File.Delete(path);
            Directory.Delete(_directory);
        }

        [Test]
        public void SelectedMapSurvivesANewSessionWithoutChangingTheJourneyProfile()
        {
            string profilePath = Path.Combine(_directory, "journey-profile.json");
            File.WriteAllText(profilePath, "existing character profile");
            var session = new WorldSession(_savePath);

            session.SelectMap(Map("meadow"));

            Assert.That(new WorldSession(_savePath).Progress.CurrentMapId, Is.EqualTo("meadow"));
            Assert.That(File.ReadAllText(profilePath), Is.EqualTo("existing character profile"));
        }

        [Test]
        public void NodeDispatchCompletesEmptyNodesButWaitsForDialogueConfirmation()
        {
            MapDefinition map = Map("meadow",
                Node("arrival", NodeTrigger.None), Node("guide", NodeTrigger.Npc));
            var session = new WorldSession();

            Assert.That(session.VisitNode(map, "guide", 4), Is.EqualTo(NodeVisitResult.Locked),
                "An unlocked location cannot be entered before the player travels there.");
            Assert.That(session.VisitNode(map, "arrival", 4), Is.EqualTo(NodeVisitResult.Empty));
            Assert.That(session.Progress.HasCompleted("meadow", "arrival"), Is.True);
            Assert.That(session.TryBeginTravel(map, "guide"), Is.True);
            Assert.That(session.ArriveAtNode(), Is.True);
            Assert.That(session.VisitNode(map, "guide", 4), Is.EqualTo(NodeVisitResult.Dialogue));
            Assert.That(session.Progress.HasCompleted("meadow", "guide"), Is.False);
            Assert.That(session.CompleteNode(map, map.Nodes[1]), Is.True);
            Assert.That(session.Progress.HasCompleted("meadow", "guide"), Is.True);
        }

        [Test]
        public void ExplicitPrerequisitesAndStoryFlagsUnlockWithoutRequiringOptionalNodes()
        {
            var guide = Node("guide", NodeTrigger.Npc);
            guide.IsStory = true;
            guide.GrantedStoryFlag = "guide-met";
            var optional = Node("optional", NodeTrigger.Npc);
            var gate = Node("gate", NodeTrigger.None);
            gate.PrerequisiteNodeIds = new[] { "guide" };
            gate.RequiredStoryFlag = "guide-met";
            MapDefinition map = Map("meadow", guide, optional, gate);
            var session = new WorldSession();

            Assert.That(session.VisitNode(map, "gate", 0), Is.EqualTo(NodeVisitResult.Locked));
            Assert.That(session.Progress.HasCompleted("meadow", "gate"), Is.False);
            Assert.That(session.CompleteNode(map, guide), Is.True);
            Assert.That(session.IsUnlocked(map, gate), Is.True);
            Assert.That(session.Progress.HasCompleted("meadow", "optional"), Is.False);
            Assert.That(session.Progress.HasStoryFlag("guide-met"), Is.True);
        }

        [Test]
        public void StoryFlagAloneDoesNotBypassARequiredNodeInAnotherMap()
        {
            var flagNode = Node("guide", NodeTrigger.Npc);
            flagNode.GrantedStoryFlag = "guide-met";
            var gate = Node("gate", NodeTrigger.None);
            gate.RequiredStoryFlag = "guide-met";
            gate.PrerequisiteNodeIds = new[] { "guide" };
            var session = new WorldSession();
            MapDefinition first = Map("first", flagNode);
            MapDefinition second = Map("second", Node("guide", NodeTrigger.Npc), gate);

            session.CompleteNode(first, flagNode);

            Assert.That(session.IsUnlocked(second, gate), Is.False,
                "Node completion belongs to its region, while story flags can span regions.");
        }

        [Test]
        public void ConfirmedDialoguePersistsItsNodeAndStoryFlagImmediately()
        {
            var guide = Node("guide", NodeTrigger.Npc);
            guide.GrantedStoryFlag = "guide-met";
            MapDefinition map = Map("meadow", guide);
            var session = new WorldSession(_savePath);
            session.VisitNode(map, "guide", 0);

            Assert.That(File.Exists(_savePath), Is.False);
            Assert.That(session.CompleteNode(map, guide), Is.True);

            WorldProgress loaded = new WorldSession(_savePath).Progress;
            Assert.That(loaded.HasCompleted("meadow", "guide"), Is.True);
            Assert.That(loaded.HasStoryFlag("guide-met"), Is.True);
            Assert.That(loaded.CurrentMapId, Is.EqualTo("meadow"));
        }

        [Test, Platform("Win")]
        public void NodeSaveRetriesATemporaryReplacementLockAndAwardsTheNodeOnce()
        {
            MapNodeDefinition treasure = Node("treasure", NodeTrigger.Treasure);
            treasure.RewardCoins = 17;
            MapDefinition map = Map("replacement-lock", treasure);
            var session = new WorldSession(_savePath);
            Assert.That(session.Save(), Is.True, session.LastError);
            byte[] previous = File.ReadAllBytes(_savePath);

            using (var reader = new FileStream(_savePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (var release = new Timer(_ => reader.Dispose(), null, 500, Timeout.Infinite))
                Assert.That(session.CompleteNode(map, treasure), Is.True, session.LastError);

            Assert.That(session.Progress.HasCompleted(map.Id, treasure.Id), Is.True);
            Assert.That(new WorldSession(_savePath).Progress.Coins, Is.EqualTo(17));
            string[] backups = Directory.GetFiles(_directory, "world-progress.json.backup-*");
            Assert.That(backups, Has.Length.EqualTo(1), "Replacement retries preserve one original backup.");
            Assert.That(File.ReadAllBytes(backups[0]), Is.EqualTo(previous));
            Assert.That(Directory.GetFiles(_directory, "world-progress.json.tmp-*"), Is.Empty);
            Assert.That(session.CompleteNode(map, treasure), Is.True, session.LastError);
            Assert.That(session.Progress.Coins, Is.EqualTo(17), "A successful retry cannot award the completed node twice.");
        }

        [Test, Platform("Win")]
        public void PersistentReplacementLockKeepsWorldProgressUnpublishedAndCanRetryAfterRelease()
        {
            MapNodeDefinition treasure = Node("treasure", NodeTrigger.Treasure);
            treasure.RewardCoins = 17;
            MapDefinition map = Map("replacement-lock", treasure);
            var session = new WorldSession(_savePath);
            Assert.That(session.Save(), Is.True, session.LastError);
            WorldProgress original = session.Progress;
            byte[] previous = File.ReadAllBytes(_savePath);

            using (var reader = new FileStream(_savePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                Assert.That(session.CompleteNode(map, treasure), Is.False);
                TestContext.WriteLine("WORLD_REPLACE_LOCK error=" + session.LastError);
                Assert.That(session.Progress, Is.SameAs(original));
                Assert.That(session.Progress.Coins, Is.Zero);
                Assert.That(File.ReadAllBytes(_savePath), Is.EqualTo(previous));
                Assert.That(Directory.GetFiles(_directory, "world-progress.json.tmp-*"), Is.Empty);
            }

            Assert.That(session.CompleteNode(map, treasure), Is.True, session.LastError);
            Assert.That(new WorldSession(_savePath).Progress.Coins, Is.EqualTo(17));
        }

        [Test]
        public void WildEncounterSelectionUsesAllFiveConfiguredSpeciesAndIsRepeatable()
        {
            MapDefinition map = Map("meadow", Node("wild-1", NodeTrigger.Wild), Node("wild-2", NodeTrigger.Wild),
                Node("wild-3", NodeTrigger.Wild), Node("wild-4", NodeTrigger.Wild), Node("wild-5", NodeTrigger.Wild));
            map.EncounterPool = new[]
            {
                Monster("a"), Monster("b"), Monster("c"), Monster("d"), Monster("e")
            };
            var seen = new List<string>();

            foreach (var node in map.Nodes)
            {
                string saved = "{\"version\":12,\"skillSeed\":41,\"currentMapId\":\"meadow\"," +
                    "\"currentNodes\":[{\"mapId\":\"meadow\",\"nodeId\":\"" + node.Id + "\"}]}";
                File.WriteAllText(_savePath, saved);
                var first = new WorldSession(_savePath);
                var reopened = new WorldSession(_savePath);

                Assert.That(first.TryGetWildEncounterPreview(map, node, out var preview, out int level, out int stage), Is.True);
                Assert.That(first.VisitNode(map, node.Id, 0), Is.EqualTo(NodeVisitResult.Battle), first.LastError);
                Assert.That(reopened.VisitNode(map, node.Id, 99), Is.EqualTo(NodeVisitResult.Battle), reopened.LastError);
                Assert.That(first.Encounter.Enemy, Is.SameAs(preview));
                Assert.That(reopened.Encounter.Enemy, Is.SameAs(preview));
                Assert.That(reopened.Encounter.Level, Is.EqualTo(level));
                Assert.That(reopened.Encounter.Stage, Is.EqualTo(stage));
                Assert.That(first.Encounter.IsTrainer, Is.False);
                Assert.That(first.Encounter.Map, Is.SameAs(map));
                Assert.That(first.Encounter.Node, Is.SameAs(node));
                seen.Add(first.Encounter.Enemy.Id);
            }

            Assert.That(seen, Is.EquivalentTo(new[] { "a", "b", "c", "d", "e" }));
        }

        [Test]
        public void TrainerUsesItsConfiguredEnemyAndOneEncounterCannotReplaceAnother()
        {
            var trainer = Node("trainer", NodeTrigger.Trainer);
            trainer.TrainerMonster = Monster("sentinel");
            trainer.Level = 9;
            MapDefinition map = Map("meadow", trainer, Node("rest", NodeTrigger.None));
            var session = new WorldSession();

            Assert.That(session.VisitNode(map, "trainer", 7), Is.EqualTo(NodeVisitResult.Battle));
            EncounterContext encounter = session.Encounter;
            Assert.That(encounter.Enemy.Id, Is.EqualTo("sentinel"));
            Assert.That(encounter.IsTrainer, Is.True);
            Assert.That(encounter.Level, Is.EqualTo(9));
            Assert.That(session.VisitNode(map, "rest", 7), Is.EqualTo(NodeVisitResult.Locked));
            Assert.That(session.Encounter, Is.SameAs(encounter));
            session.CancelEncounter();
            Assert.That(session.Encounter, Is.Null);
            Assert.That(session.Progress.HasCompleted("meadow", "trainer"), Is.False);
        }

        [Test]
        public void WinningAndCapturingPersistButPendingOrLostEncountersDoNotCompleteNodes()
        {
            var wild = Node("wild", NodeTrigger.Wild);
            wild.GrantedStoryFlag = "first-victory";
            MapDefinition map = Map("meadow", wild);
            map.EncounterPool = new[] { Monster("mossling") };
            var session = new WorldSession(_savePath);

            session.VisitNode(map, "wild", 0);
            Assert.That(File.Exists(_savePath), Is.False, "A pending battle is runtime state.");
            Assert.That(session.ResolveEncounter(false, false), Is.True);
            Assert.That(session.Progress.HasCompleted("meadow", "wild"), Is.False);
            Assert.That(session.Encounter, Is.Null);
            session.VisitNode(map, "wild", 0);
            Assert.That(session.ResolveEncounter(true, true), Is.True);

            WorldProgress loaded = new WorldSession(_savePath).Progress;
            Assert.That(loaded.HasCompleted("meadow", "wild"), Is.True);
            Assert.That(loaded.HasStoryFlag("first-victory"), Is.True);
            Assert.That(loaded.CapturedMonsterIds, Does.Contain("mossling"));
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Empty),
                "A victorious wild encounter remains depleted until the player leaves and revisits.");
            Assert.That(loaded.IsWildDepleted("meadow", "wild"), Is.True);
        }

        [TestCase("{ interrupted save")]
        [TestCase("{\"version\":999,\"currentMapId\":\"future-region\"}")]
        [TestCase("{\"version\":1,\"completedNodes\":[\"broken-node-key\"]}")]
        [TestCase("{\"version\":2,\"coins\":-1}")]
        [TestCase("{\"version\":2,\"currentNodes\":[{\"mapId\":\"meadow\",\"nodeId\":\"\"}]}")]
        public void CorruptWorldSaveRemainsUntouchedAndReportsWhyProgressCannotOverwriteIt(string malformed)
        {
            File.WriteAllText(_savePath, malformed);
            var session = new WorldSession(_savePath);
            MapDefinition map = Map("meadow", Node("rest", NodeTrigger.None));

            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.Progress.CompletedNodes, Is.Empty);
            session.SelectMap(map);
            Assert.That(session.CompleteNode(map, map.Nodes[0]), Is.False);
            Assert.That(session.Save(), Is.False);
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(malformed));
            Assert.That(session.LastError, Is.Not.Empty);
        }

        [Test]
        public void UnwritableProgressDoesNotClaimACompletedNodeOrDropItsEncounter()
        {
            Directory.CreateDirectory(_savePath);
            MapDefinition map = Map("meadow", Node("wild", NodeTrigger.Wild));
            map.Nodes[0].RewardCoins = 7;
            map.EncounterPool = new[] { Monster("mossling") };
            var session = new WorldSession(_savePath);
            session.VisitNode(map, "wild", 0);
            EncounterContext encounter = session.Encounter;

            Assert.That(session.ResolveEncounter(true, false), Is.False);
            Assert.That(session.Progress.HasCompleted("meadow", "wild"), Is.False);
            Assert.That(session.Progress.Coins, Is.Zero);
            Assert.That(session.Encounter, Is.SameAs(encounter));
            Assert.That(session.LastError, Is.Not.Empty);

            Directory.Delete(_savePath);
            Assert.That(session.ResolveEncounter(true, false), Is.True,
                "A recoverable write error can be retried without replacing the pending result.");
            Assert.That(new WorldSession(_savePath).Progress.HasCompleted("meadow", "wild"), Is.True);
            Assert.That(new WorldSession(_savePath).Progress.Coins, Is.EqualTo(7));
            Assert.That(session.Encounter, Is.Null);
            Assert.That(session.LastError, Is.Empty);
        }

        [Test]
        public void EncounterResolutionRejectsTrainerCaptureAndDuplicateResults()
        {
            var trainer = Node("trainer", NodeTrigger.Trainer);
            trainer.TrainerMonster = Monster("sentinel");
            MapDefinition map = Map("meadow", trainer);
            var session = new WorldSession();
            session.VisitNode(map, "trainer", 0);

            Assert.That(session.ResolveEncounter(true, true), Is.False);
            Assert.That(session.Progress.CapturedMonsterIds, Is.Empty);
            Assert.That(session.Progress.HasCompleted("meadow", "trainer"), Is.False);
            Assert.That(session.Encounter, Is.Not.Null);
            Assert.That(session.ResolveEncounter(true, false), Is.True);
            Assert.That(session.ResolveEncounter(true, false), Is.False);
            Assert.That(session.Progress.CompletedNodes, Has.Count.EqualTo(1));
        }

        [Test]
        public void CompletionRewardsCoinsOnlyOnceAndSystemGrantsDoNotMoveThePlayer()
        {
            var camp = Node("camp", NodeTrigger.None);
            var quest = Node("quest", NodeTrigger.Npc);
            quest.RewardCoins = 35;
            quest.EventId = "keeper-event";
            quest.QuestId = "keeper-quest";
            MapDefinition map = Map("meadow", camp, quest);
            var session = new WorldSession(_savePath);

            Assert.That(session.CompleteNode(map, quest), Is.True);
            Assert.That(session.Progress.Coins, Is.EqualTo(35));
            Assert.That(session.GetCurrentNode(map), Is.SameAs(camp));
            Assert.That(session.CompleteNode(map, quest), Is.True);
            Assert.That(session.Progress.Coins, Is.EqualTo(35));
            Assert.That(new WorldSession(_savePath).Progress.Coins, Is.EqualTo(35));
        }

        [Test]
        public void BossVictoryCannotCaptureAndRepeatIncomeDoesNotRepeatItsFirstClearReward()
        {
            var boss = Node("boss", NodeTrigger.Boss);
            boss.TrainerMonster = Monster("guardian");
            boss.RewardCoins = 100;
            boss.GrantedStoryFlag = "guardian-defeated";
            MapDefinition map = Map("meadow", boss);
            var session = new WorldSession(_savePath);

            Assert.That(session.VisitNode(map, "boss", 0), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.Encounter.IsTrainer, Is.True);
            Assert.That(session.ResolveEncounter(true, true), Is.False);
            Assert.That(session.Progress.Coins, Is.Zero);
            Assert.That(session.ResolveEncounter(true, false), Is.True);
            Assert.That(session.Progress.Coins, Is.EqualTo(100));
            Assert.That(session.Progress.HasStoryFlag("guardian-defeated"), Is.True);
            Assert.That(session.VisitNode(map, "boss", 0), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.ResolveEncounter(true, false), Is.True);
            Assert.That(new WorldSession(_savePath).Progress.Coins, Is.EqualTo(100 + GameBalance.Current.RepeatCoins(true,true)));
            Assert.That(session.Progress.CapturedMonsterIds, Is.Empty);
        }

        [Test]
        public void CompletedNonReplayableNodeCanBeTraversedWithoutStartingItsEventAgain()
        {
            var camp = Node("camp", NodeTrigger.None);
            var boss = Node("boss", NodeTrigger.Boss);
            boss.AllowReplay = false;
            boss.TrainerMonster = Monster("guardian");
            boss.RewardCoins = 40;
            MapDefinition map = Map("meadow", camp, boss);
            var session = new WorldSession();
            session.CompleteNode(map, boss);

            Assert.That(session.TryBeginTravel(map, "boss"), Is.True);
            Assert.That(session.ArriveAtNode(), Is.True);
            Assert.That(session.VisitNode(map, "boss", 0), Is.EqualTo(NodeVisitResult.Empty));
            Assert.That(session.Encounter, Is.Null);
            Assert.That(session.Progress.Coins, Is.EqualTo(40));
        }

        [Test]
        public void SpecialAttackIsStrongerAndDefeatedEnemiesCannotRetaliate()
        {
            MonsterDefinition player = Monster("ally", 60, 15);
            MonsterDefinition enemy = Monster("enemy", 20, 7);
            player.Element = MapElement.Electric;
            player.SkillProgression = new[] { "grass-leaf-dart", "electric-lightning-dash" };
            enemy.Element = MapElement.Water;
            var normal = new BattleState(player, enemy, false, 1, 5, 1, playerStats:MonsterStats.For(player,1));
            var special = new BattleState(player, enemy, false, 1, 5, 1, playerStats:MonsterStats.For(player,1));

            normal.Attack(false);
            special.Attack(true);

            Assert.That(normal.EnemyHp, Is.InRange(1, 19));
            Assert.That(normal.PlayerHp, Is.LessThan(60));
            Assert.That(special.EnemyHp, Is.Zero);
            Assert.That(special.PlayerHp, Is.EqualTo(60));
            Assert.That(special.IsOver, Is.True);
            Assert.That(special.Victory, Is.True);
            special.Attack(false);
            special.TryCapture();
            special.Retreat();
            Assert.That(special.PlayerHp, Is.EqualTo(60));
            Assert.That(special.Victory, Is.True);
            Assert.That(special.Captured, Is.False);
        }

        [Test]
        public void FailedWildCaptureRetaliatesWhileTrainerCaptureIsRejected()
        {
            MonsterDefinition player = Monster("ally", 60, 12);
            MonsterDefinition enemy = Monster("enemy", 60, 7);
            var wild = new BattleState(player, enemy, false, 0);
            var trainer = new BattleState(player, enemy, true, 0);

            Assert.That(wild.TryCapture(), Is.False);
            Assert.That(wild.PlayerHp, Is.LessThan(60));
            Assert.That(wild.IsOver, Is.False);
            Assert.That(trainer.TryCapture(), Is.False);
            Assert.That(trainer.PlayerHp, Is.EqualTo(60));
            Assert.That(trainer.Captured, Is.False);
            Assert.That(trainer.IsOver, Is.False);
        }

        [Test]
        public void WeakenedWildCaptureIsRepeatableAndTerminal()
        {
            MonsterDefinition player = Monster("ally", 60, 40);
            MonsterDefinition enemy = Monster("enemy", 60, 7);
            var first = new BattleState(player, enemy, false, 1);
            var second = new BattleState(player, enemy, false, 1);
            first.Attack(false);
            second.Attack(false);

            Assert.That(first.TryCapture(), Is.True);
            Assert.That(second.TryCapture(), Is.True);
            Assert.That(first.Captured, Is.True);
            Assert.That(first.Victory, Is.True);
            Assert.That(first.IsOver, Is.True);
            int hp = first.PlayerHp;
            first.Attack(true);
            Assert.That(first.PlayerHp, Is.EqualTo(hp));
        }

        [Test]
        public void DefeatAndRetreatEndTheBattleWithoutAwardingVictory()
        {
            MonsterDefinition player = Monster("ally", 10, 1);
            MonsterDefinition enemy = Monster("enemy", 60, 20);
            var defeated = new BattleState(player, enemy, false, 0);
            defeated.Attack(false);

            Assert.That(defeated.PlayerHp, Is.Zero);
            Assert.That(defeated.IsOver, Is.True);
            Assert.That(defeated.Victory, Is.False);
            int enemyHp = defeated.EnemyHp;
            defeated.Attack(true);
            Assert.That(defeated.EnemyHp, Is.EqualTo(enemyHp));

            var retreated = new BattleState(player, enemy, false, 0);
            retreated.Retreat();
            Assert.That(retreated.IsOver, Is.True);
            Assert.That(retreated.Victory, Is.False);
            Assert.That(retreated.Captured, Is.False);
            Assert.That(retreated.LastMessage, Is.Not.Empty);
        }

        private MapDefinition Map(string id, params MapNodeDefinition[] nodes)
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            _assets.Add(map);
            map.Id = id;
            map.DisplayName = id;
            map.Nodes = nodes;
            // These fixtures use a simple reciprocal route; travel-specific graph cases live separately.
            for (int i = 0; i < nodes.Length; i++)
            {
                var neighbors = new List<string>();
                if (i > 0) neighbors.Add(nodes[i - 1].Id);
                if (i + 1 < nodes.Length) neighbors.Add(nodes[i + 1].Id);
                nodes[i].NeighborNodeIds = neighbors.ToArray();
            }
            return map;
        }

        private static MapNodeDefinition Node(string id, NodeTrigger trigger)
        {
            return new MapNodeDefinition { Id = id, Title = id, Trigger = trigger };
        }

        private MonsterDefinition Monster(string id, int hp = 60, int attack = 12)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _assets.Add(monster);
            monster.Id = id;
            monster.DisplayName = id;
            monster.MaxHp = hp;
            monster.Attack = attack;
            monster.SkillProgression = new[] { BattleSkills.ForElement(MapElement.Grass)[0].Id, BattleSkills.ForElement(MapElement.Grass)[1].Id };
            return monster;
        }
    }
}
