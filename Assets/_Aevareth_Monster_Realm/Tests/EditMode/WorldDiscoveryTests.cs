using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class WorldDiscoveryTests
    {
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();
        private string _directory;
        private string _savePath;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-discovery-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _savePath = Path.Combine(_directory, "world-progress.json");
        }

        [TearDown]
        public void TearDown()
        {
            foreach (ScriptableObject asset in _assets) Object.DestroyImmediate(asset);
            _assets.Clear();
            if (Directory.Exists(_savePath)) Directory.Delete(_savePath);
            foreach (string path in Directory.GetFiles(_directory)) File.Delete(path);
            Directory.Delete(_directory);
        }

        [Test]
        public void WorldsUnlockInGuardianOrderAndLockedActionsNeverMutateProgress()
        {
            MapDefinition grass = World("verdant-reach");
            MapDefinition water = World("tideglass-coast", grass.Id);
            MapDefinition fire = World("emberfall-peaks", water.Id);
            var session = new WorldSession(_savePath);
            Assert.That(session.IsWorldUnlocked(grass), Is.True);
            Assert.That(session.IsWorldUnlocked(water), Is.False);
            Assert.That(session.GetWorldLockedReason(water), Does.Contain("Verdant Reach"));
            Assert.That(session.IsWorldUnlocked(fire), Is.False);
            Assert.That(session.IsWorldCompleted(grass), Is.False);
            session.SelectMap(water);
            Assert.That(session.Progress.CurrentMapId, Is.Empty);
            Assert.That(session.Progress.GetCurrentNodeId(water.Id), Is.Empty);
            Assert.That(session.CanTravelTo(water, water.Nodes[0], out string reason), Is.False);
            Assert.That(reason, Is.Not.Empty);
            Assert.That(session.VisitNode(water, water.Nodes[0].Id, 0), Is.EqualTo(NodeVisitResult.Locked));
            Assert.That(session.CompleteNode(water, water.Nodes[0]), Is.False);
            Assert.That(File.Exists(_savePath), Is.False);

            Assert.That(session.CompleteNode(grass, grass.Nodes[1]), Is.True);
            Assert.That(session.IsWorldCompleted(grass), Is.True);
            Assert.That(session.IsWorldUnlocked(water), Is.True);
            Assert.That(session.IsWorldUnlocked(fire), Is.False);
            session.SelectMap(water);
            Assert.That(session.Progress.CurrentMapId, Is.EqualTo(water.Id));
            Assert.That(session.CompleteNode(water, water.Nodes[1]), Is.True);
            Assert.That(session.IsWorldUnlocked(fire), Is.True);
            Assert.That(new WorldSession(_savePath).IsWorldUnlocked(fire), Is.True);
        }

        [Test]
        public void ModernWorldCompletionRequiresTheEntireAuthoredChapterAfterGuardianVictory()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/";
            var verdant = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + "verdant-reach.asset");
            var tideglass = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + "tideglass-coast.asset");
            var chapter = RealmAdventureCatalog.Load().Chapters.Single(c => c.MapId == verdant.Id);
            void SaveWithFlags(IEnumerable<string> flags)
            {
                string savedFlags = string.Join(",", flags.Select(f => "\"" + f + "\""));
                File.WriteAllText(_savePath, "{\"version\":13,\"currentMapId\":\"verdant-reach\",\"completedNodes\":[\"verdant-reach/guardian\"],\"storyFlags\":[" + savedFlags + "]}");
            }
            SaveWithFlags(new[] { AdventureFlags.Initialized });
            var incomplete = new WorldSession(_savePath);
            Assert.That(incomplete.IsWorldCompleted(verdant), Is.False);
            Assert.That(incomplete.IsWorldUnlocked(tideglass), Is.False);
            Assert.That(incomplete.TryEnterWorld(tideglass), Is.False);
            Assert.That(new WorldSession(_savePath).IsWorldUnlocked(tideglass), Is.False);

            var mandatory = RealmAdventureCatalog.Load().Quests.Where(q => q.MapId == verdant.Id && !q.Optional)
                .SelectMany(q => q.ActivityIds);
            SaveWithFlags(new[] { AdventureFlags.Initialized }.Concat(chapter.MainActivityIds.Concat(mandatory).Distinct().Select(AdventureFlags.Done)));
            var complete = new WorldSession(_savePath);
            Assert.That(complete.IsWorldCompleted(verdant), Is.True);
            Assert.That(complete.IsWorldUnlocked(tideglass), Is.True);
            Assert.That(new WorldSession(_savePath).IsWorldUnlocked(tideglass), Is.True);
        }

        [Test]
        public void EveryChapterGatesItsSuccessorAndTheTenthCanGateAFutureWorld()
        {
            const string root = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/";
            var catalog = RealmAdventureCatalog.Load();
            var future = World("future-world", RealmAdventureContent.WorldIds.Last());
            for (int i = 0; i < RealmAdventureContent.WorldIds.Length; i++)
            {
                string id = RealmAdventureContent.WorldIds[i];
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + id + ".asset");
                var next = i + 1 < RealmAdventureContent.WorldIds.Length
                    ? AssetDatabase.LoadAssetAtPath<MapDefinition>(root + RealmAdventureContent.WorldIds[i + 1] + ".asset") : future;
                var chapter = catalog.Chapters.Single(c => c.MapId == id);
                var mandatory = catalog.Quests.Where(q => q.MapId == id && !q.Optional).SelectMany(q => q.ActivityIds);
                var completed = chapter.MainActivityIds.Concat(mandatory).Where(activity => activity != chapter.MainActivityIds.Last()).Distinct();
                var flags = new[] { AdventureFlags.Initialized }.Concat(PostgameRules.FinalStoryFlags)
                    .Concat(completed.Select(AdventureFlags.Done)).ToList();
                void Save()
                {
                    File.WriteAllText(_savePath, "{\"version\":13,\"currentMapId\":\"" + id + "\",\"completedNodes\":[\"" + id + "/guardian\"],\"storyFlags\":[" +
                        string.Join(",", flags.Select(flag => "\"" + flag + "\"")) + "]}");
                }
                Save();
                var incomplete = new WorldSession(_savePath);
                Assert.That(incomplete.IsWorldCompleted(map), Is.False, id);
                Assert.That(incomplete.IsWorldUnlocked(next), Is.False, id);
                flags.Add(AdventureFlags.Done(chapter.MainActivityIds.Last()));
                Save();
                var complete = new WorldSession(_savePath);
                Assert.That(complete.IsWorldCompleted(map), Is.True, id);
                Assert.That(complete.IsWorldUnlocked(next), Is.True, id);
            }
        }

        [Test]
        public void ARequiredWorldQuestMustFinishEvenWhenTheChapterAndGuardianAreComplete()
        {
            var map = World("quest-world");
            var next = World("quest-next", map.Id);
            var catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            _assets.Add(catalog);
            catalog.Chapters = new[] { new RealmChapter { MapId = map.Id, MainActivityIds = new[] { "chapter-step" } } };
            catalog.Quests = new[] { new RealmQuest { MapId = map.Id, Id = "required-quest", Optional = false, ActivityIds = new[] { "quest-step" } } };
            void Save(bool questComplete)
            {
                string flags = "\"" + AdventureFlags.Initialized + "\",\"" + AdventureFlags.Done("chapter-step") + "\"" +
                    ",\"atlas-unlock-earned-quest-world-guardian\"" +
                    (questComplete ? ",\"" + AdventureFlags.Done("quest-step") + "\"" : string.Empty);
                File.WriteAllText(_savePath, "{\"version\":13,\"currentMapId\":\"quest-world\",\"completedNodes\":[\"quest-world/guardian\"],\"storyFlags\":[" + flags + "]}");
            }
            WorldSession Load()
            {
                var session = new WorldSession(_savePath);
                typeof(WorldSession).GetField("_adventureCatalog", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(session, catalog);
                return session;
            }
            Save(false);
            var incomplete = Load();
            Assert.That(incomplete.IsWorldUnlocked(next), Is.False);
            Assert.That(incomplete.PendingWorldUnlock(new[] { map, next }), Is.Null);
            Save(true);
            var complete = Load();
            Assert.That(complete.IsWorldUnlocked(next), Is.True);
            Assert.That(complete.PendingWorldUnlock(new[] { map, next }), Is.SameAs(next));
            Assert.That(complete.TryAcknowledgeWorldUnlock(next), Is.True);
            Assert.That(Load().PendingWorldUnlock(new[] { map, next }), Is.Null);
        }

        [Test]
        public void PostgameCannotOpenWhileAnyModernWorldStoryIsIncomplete()
        {
            var catalog = RealmAdventureCatalog.Load();
            string completed = string.Join(",", RealmAdventureContent.WorldIds.Select(id => "\"" + id + "/guardian\""));
            var flags = new[] { AdventureFlags.Initialized }.Concat(PostgameRules.FinalStoryFlags).ToList();
            void Save() => File.WriteAllText(_savePath, "{\"version\":13,\"currentMapId\":\"verdant-reach\",\"completedNodes\":[" + completed +
                "],\"storyFlags\":[" + string.Join(",", flags.Select(flag => "\"" + flag + "\"")) + "]}");
            Save();
            var incomplete = new WorldSession(_savePath);
            Assert.That(incomplete.CanBeginEpilogue(catalog), Is.False);
            Assert.That(incomplete.GetQuestObjective(), Does.Contain("remaining world stories"));
            flags.Add(AdventureFlags.EpilogueDone);
            Save();
            Assert.That(new WorldSession(_savePath).PostgameUnlocked, Is.False);
            flags.AddRange(catalog.Chapters.SelectMany(chapter => chapter.MainActivityIds).Select(AdventureFlags.Done));
            flags.AddRange(catalog.Quests.Where(quest => !quest.Optional).SelectMany(quest => quest.ActivityIds).Select(AdventureFlags.Done));
            flags = flags.Distinct().ToList();
            Save();
            Assert.That(new WorldSession(_savePath).PostgameUnlocked, Is.True);
        }

        [Test]
        public void ExplorationReturnIntentIsConsumedOnceAndNeverSaved()
        {
            var session = new WorldSession(_savePath);
            Assert.That(session.ConsumeExplorationReturnIntent(), Is.False);
            session.RequestExplorationReturn();
            Assert.That(session.ConsumeExplorationReturnIntent(), Is.True);
            Assert.That(session.ConsumeExplorationReturnIntent(), Is.False);
            session.RequestExplorationReturn();
            Assert.That(new WorldSession(_savePath).ConsumeExplorationReturnIntent(), Is.False);
            Assert.That(File.Exists(_savePath), Is.False);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void LegacyVisitedWorldsStayAvailableWithoutRewritingTheirSave(int version)
        {
            MapDefinition water = World("tideglass-coast", "verdant-reach");
            var markers = new List<string> {
                "\"currentMapId\":\"tideglass-coast\"",
                "\"completedNodes\":[\"tideglass-coast/guardian\"]"
            };
            if (version >= 2) markers.Add("\"currentNodes\":[{\"mapId\":\"tideglass-coast\",\"nodeId\":\"arrival\"}]");
            foreach (string marker in markers)
            {
                string document = "{\"version\":" + version + "," + marker + "}";
                File.WriteAllText(_savePath, document);
                var session = new WorldSession(_savePath);
                Assert.That(session.LastError, Is.Empty);
                Assert.That(session.IsWorldUnlocked(water), Is.True, marker);
                Assert.That(File.ReadAllText(_savePath), Is.EqualTo(document));
            }
        }

        [Test]
        public void CompletedLegacyLocationsRemainReplayableAfterTheRouteGrows()
        {
            MapDefinition map = BattleMap(NodeTrigger.Wild);
            map.Nodes[0].PrerequisiteNodeIds = new[] { "new-stop" };
            map.Nodes[0].RequiredStoryFlag = "new-story";
            File.WriteAllText(_savePath, "{\"version\":4,\"completedNodes\":[\"test-world/wild\"]}");
            var session = new WorldSession(_savePath);
            Assert.That(session.IsUnlocked(map, map.Nodes[0]), Is.False,
                "Unlock reporting continues to describe unmet prerequisites after content changes.");
            Assert.That(session.GetLockedReason(map, map.Nodes[0]), Is.Not.Empty);
            Assert.That(session.CanTravelTo(map, map.Nodes[0], out string reason), Is.True);
            Assert.That(reason, Is.Empty);
            Assert.That(session.CompleteNode(map, map.Nodes[0]), Is.True,
                "An already-completed event can be confirmed without new prerequisites or rewards.");
            Assert.That(session.Progress.Coins, Is.Zero);
            Assert.That(session.TryBeginTravel(map, "wild"), Is.True);
            Assert.That(session.ArriveAtNode(), Is.True);
            Assert.That(session.VisitNode(map, "wild", 0), Is.EqualTo(NodeVisitResult.Battle));
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void LegacyCapturesBecomeUniqueDiscoveriesWithoutRewritingOnLoad(int version)
        {
            string document = "{\"version\":" + version + ",\"capturedMonsterIds\":[\"aquafin\",\"future-species\",\"aquafin\"]}";
            File.WriteAllText(_savePath, document);
            var session = new WorldSession(_savePath);
            Assert.That(session.Progress.SeenMonsterIds, Is.EquivalentTo(new[] { "aquafin", "future-species" }));
            Assert.That(session.Progress.HasSeenMonster("aquafin"), Is.True);
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(document));
            Assert.That(session.Save(), Is.True);
            Assert.That(File.ReadAllText(_savePath), Does.Contain("\"version\": " + WorldSession.CurrentSaveVersion));
            Assert.That(new WorldSession(_savePath).Progress.HasSeenMonster("future-species"), Is.True);
        }

        [Test]
        public void PreparingAndCancellingAnEncounterNeverDiscoversItsSpecies()
        {
            MapDefinition map = BattleMap(NodeTrigger.Wild);
            var session = new WorldSession(_savePath);
            Assert.That(session.VisitNode(map, "wild", 1), Is.EqualTo(NodeVisitResult.Battle));
            Assert.That(session.Progress.SeenMonsterIds, Is.Empty);
            session.CancelEncounter();
            Assert.That(session.Progress.SeenMonsterIds, Is.Empty);
            Assert.That(session.RecordEncounterSeen(), Is.False);
            Assert.That(File.Exists(_savePath), Is.False);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void InvalidPendingEncountersCannotRecordDiscoveries(int invalid)
        {
            MapDefinition map = BattleMap(NodeTrigger.Wild);
            var session = new WorldSession(_savePath);
            session.VisitNode(map, "wild", 0);
            if (invalid == 0) session.Encounter.Enemy.Id = "  ";
            if (invalid == 1) session.Encounter.Enemy.MaxHp = 0;
            if (invalid == 2) session.Encounter.Node.Trigger = NodeTrigger.Npc;
            if (invalid == 3) map.Id = string.Empty;
            Assert.That(session.RecordEncounterSeen(), Is.False);
            Assert.That(session.ResolveEncounter(false, false), Is.False);
            Assert.That(session.Progress.SeenMonsterIds, Is.Empty);
            Assert.That(File.Exists(_savePath), Is.False);
        }

        [Test]
        public void CaptureResolutionIncludesDiscoveryInTheSameSavedResult()
        {
            MapDefinition map = BattleMap(NodeTrigger.Wild);
            var session = new WorldSession(_savePath);
            session.VisitNode(map, "wild", 0);
            Assert.That(session.ResolveEncounter(true, true), Is.True);
            WorldProgress loaded = new WorldSession(_savePath).Progress;
            Assert.That(loaded.HasSeenMonster("aquafin"), Is.True);
            Assert.That(loaded.CapturedMonsterIds, Is.EquivalentTo(new[] { "aquafin" }));
            Assert.That(loaded.SeenMonsterIds, Is.EquivalentTo(new[] { "aquafin" }));
        }

        [TestCase(NodeTrigger.Wild)]
        [TestCase(NodeTrigger.Trainer)]
        [TestCase(NodeTrigger.Boss)]
        public void EnteringBattleDiscoversOnceAndPersistsWithoutGrantingCaptureOrRewards(NodeTrigger trigger)
        {
            MapDefinition map = BattleMap(trigger);
            var session = new WorldSession(_savePath);
            session.VisitNode(map, "wild", 4);
            string enemy = session.Encounter.Enemy.Id;
            Assert.That(session.RecordEncounterSeen(), Is.True);
            Assert.That(session.Progress.HasSeenMonster(enemy), Is.True);
            Assert.That(session.Progress.CapturedMonsterIds, Is.Empty);
            Assert.That(session.Progress.CompletedNodes, Is.Empty);
            Assert.That(session.Progress.Coins, Is.Zero);
            Assert.That(new WorldSession(_savePath).Progress.HasSeenMonster(enemy), Is.True);
            string document = File.ReadAllText(_savePath);
            int backups = Directory.GetFiles(_directory, "*.backup-*").Length;
            Assert.That(session.RecordEncounterSeen(), Is.True);
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(document));
            Assert.That(Directory.GetFiles(_directory, "*.backup-*").Length, Is.EqualTo(backups));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FailedDiscoveryAndTerminalSaveCanRetryWithoutExposingUncommittedState(bool victory)
        {
            MapDefinition map = BattleMap(NodeTrigger.Wild);
            var session = new WorldSession(_savePath);
            session.VisitNode(map, "wild", 2);
            EncounterContext pending = session.Encounter;
            Directory.CreateDirectory(_savePath);
            Assert.That(session.RecordEncounterSeen(), Is.False);
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.Progress.SeenMonsterIds, Is.Empty);
            Assert.That(session.ResolveEncounter(victory, false), Is.False);
            Assert.That(session.Encounter, Is.SameAs(pending));
            Assert.That(session.Progress.SeenMonsterIds, Is.Empty);
            Assert.That(session.Progress.CompletedNodes, Is.Empty);
            Assert.That(session.Progress.Coins, Is.Zero);
            Directory.Delete(_savePath);
            Assert.That(session.ResolveEncounter(victory, false), Is.True);
            Assert.That(session.Encounter, Is.Null);
            Assert.That(session.Progress.HasSeenMonster(pending.Enemy.Id), Is.True);
            Assert.That(session.Progress.HasCompleted(map.Id, "wild"), Is.EqualTo(victory));
            Assert.That(new WorldSession(_savePath).Progress.HasSeenMonster(pending.Enemy.Id), Is.True);
        }

        [Test]
        public void DiscoveryCanBeRetriedBeforeBattleAndRemainsKnownAfterCancellation()
        {
            MapDefinition map = BattleMap(NodeTrigger.Trainer);
            var session = new WorldSession(_savePath);
            session.VisitNode(map, "wild", 2);
            Directory.CreateDirectory(_savePath);
            Assert.That(session.RecordEncounterSeen(), Is.False);
            Directory.Delete(_savePath);
            Assert.That(session.RecordEncounterSeen(), Is.True);
            string id = session.Encounter.Enemy.Id;
            session.CancelEncounter();
            Assert.That(new WorldSession(_savePath).Progress.HasSeenMonster(id), Is.True);
        }

        [TestCase("{\"version\":16}")]
        [TestCase("{\"version\":5,\"seenMonsterIds\":[\"\"]}")]
        [TestCase("{\"version\":5,\"seenMonsterIds\":[\"   \"]}")]
        [TestCase("{\"version\":5,\"seenMonsterIds\":[\"leaf\\nkit\"]}")]
        [TestCase("{\"version\":5,\"seenMonsterIds\":[\"leafkit\",\"leafkit\"]}")]
        public void MalformedOrFutureDiscoveriesPreserveTheSourceAndBlockWrites(string document)
        {
            File.WriteAllText(_savePath, document);
            MapDefinition map = BattleMap(NodeTrigger.Wild);
            var session = new WorldSession(_savePath);
            Assert.That(session.LastError, Is.Not.Empty);
            Assert.That(session.Save(), Is.False);
            session.VisitNode(map, "wild", 0);
            Assert.That(session.RecordEncounterSeen(), Is.False);
            Assert.That(session.ResolveEncounter(false, false), Is.False);
            Assert.That(session.Progress.SeenMonsterIds, Is.Empty);
            Assert.That(File.ReadAllText(_savePath), Is.EqualTo(document));
            Assert.That(Directory.GetFiles(_directory), Has.Length.EqualTo(1));
        }

        [Test]
        public void UnknownDiscoveryIdsAndExistingProgressSurviveSaveAndReload()
        {
            File.WriteAllText(_savePath, "{\"version\":5,\"currentMapId\":\"old-world\"," +
                "\"seenMonsterIds\":[\"future-species\"],\"capturedMonsterIds\":[\"aquafin\"]," +
                "\"completedNodes\":[\"old-world/guardian\"],\"storyFlags\":[\"old-story\"],\"coins\":47," +
                "\"currentNodes\":[{\"mapId\":\"old-world\",\"nodeId\":\"guardian\"}]," +
                "\"activeMonsterId\":\"aquafin\",\"monsterExperience\":[{\"monsterId\":\"aquafin\",\"experience\":321}]}");
            var session = new WorldSession(_savePath);
            Assert.That(session.Save(), Is.True);
            WorldProgress progress = new WorldSession(_savePath).Progress;
            Assert.That(progress.SeenMonsterIds, Is.EquivalentTo(new[] { "future-species", "aquafin" }));
            Assert.That(progress.HasCompleted("old-world", "guardian"), Is.True);
            Assert.That(progress.HasStoryFlag("old-story"), Is.True);
            Assert.That(progress.Coins, Is.EqualTo(47));
            Assert.That(progress.GetCurrentNodeId("old-world"), Is.EqualTo("guardian"));
            Assert.That(progress.ActiveMonsterId, Is.EqualTo("aquafin"));
            Assert.That(progress.GetMonsterExperience("aquafin"), Is.EqualTo(251));
        }

        [Test]
        public void EverySeededWildDrawStaysWithinTheFiveSpeciesBiomePool()
        {
            MapDefinition map = BattleMap(NodeTrigger.Wild);
            map.EncounterPool = Enumerable.Range(0, 5).Select(index => Monster("species-" + index)).ToArray();
            var encountered = new HashSet<string>();
            var session = new WorldSession();
            for (int seed = 0; seed < 100; seed++)
            {
                Assert.That(session.VisitNode(map, "wild", seed), Is.EqualTo(NodeVisitResult.Battle));
                string id = session.Encounter.Enemy.Id;
                Assert.That(map.EncounterPool.Any(monster => monster.Id == id), Is.True);
                encountered.Add(id);
                session.CancelEncounter();
            }
            Assert.That(encountered, Has.Count.EqualTo(5));
            Assert.That(session.Progress.SeenMonsterIds, Is.Empty);
        }

        private MapDefinition World(string id, string required = null)
        {
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            _assets.Add(map);
            map.Id = id;
            map.RequiredWorldId = required;
            map.RequiredWorldNodeId = "guardian";
            map.Nodes = new[] { new MapNodeDefinition { Id = "arrival" },
                new MapNodeDefinition { Id = "guardian", Trigger = NodeTrigger.Boss } };
            return map;
        }

        private MapDefinition BattleMap(NodeTrigger trigger)
        {
            MapDefinition map = World("test-world");
            MonsterDefinition enemy = Monster("aquafin");
            map.EncounterPool = new[] { enemy };
            map.Nodes = new[] { new MapNodeDefinition { Id = "wild", Trigger = trigger,
                TrainerMonster = enemy, AllowReplay = true, RewardCoins = 40 } };
            return map;
        }

        private MonsterDefinition Monster(string id)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _assets.Add(monster);
            monster.Id = id;
            monster.MaxHp = 72;
            monster.Attack = 12;
            return monster;
        }
    }
}
