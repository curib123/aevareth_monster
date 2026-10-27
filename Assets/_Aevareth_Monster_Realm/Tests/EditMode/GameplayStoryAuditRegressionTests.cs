using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class GameplayStoryAuditRegressionTests
    {
        private WorldSession _world;
        private MapDefinition _map;
        private MonsterDefinition _monster;
        private CommerceCatalog _commerce;
        private RealmAdventureCatalog _catalog;
        private GameObject _root;

        [SetUp]
        public void SetUp()
        {
            _monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _monster.Id = "leafkit";
            _monster.MaxHp = 100;
            _map = ScriptableObject.CreateInstance<MapDefinition>();
            _map.Id = "audit-realm";
            _map.Nodes = new[] {
                new MapNodeDefinition { Id = "arrival", AllowReplay = false, NeighborNodeIds = new[] { "clue" } },
                new MapNodeDefinition { Id = "clue", Title = "The remembered bell", Trigger = NodeTrigger.Npc,
                    AdventureId = "audit-clue", IsStory = true, AllowReplay = false, NeighborNodeIds = new[] { "arrival" } }
            };
            _catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            _catalog.Activities = new[] { new AdventureActivity { Id = "audit-clue", MapId = _map.Id,
                NodeId = "clue", Title = "The remembered bell", Choices = new[] { new AdventureChoice { Id = "listen" } } } };
            _catalog.Chapters = new[] { new RealmChapter { MapId = _map.Id, Title = "The shared lantern",
                MainActivityIds = new[] { "audit-clue" } } };
            _commerce = CommerceCatalog.CreateDefaults();
            _world = new WorldSession();
            _world.SelectMap(_map);
            Assert.That(_world.TryInitializeAdventure(_catalog, _commerce, "leafkit", new[] { _monster }), Is.True);
            _root = new GameObject("Audit UI", typeof(RectTransform), typeof(Canvas));
            _root.SetActive(false);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_catalog);
            Object.DestroyImmediate(_commerce);
            Object.DestroyImmediate(_map);
            Object.DestroyImmediate(_monster);
        }

        [Test]
        public void HomeObjectiveUsesTheSameExpandedQuestAsTheJournal()
        {
            var home = _root.AddComponent<HomeHubScreen>();
            Text objective = Label("Objective");
            Set(home, "_objective", objective);
            home.RefreshParty(_world, _monster);
            Assert.That(objective.text, Is.EqualTo(_world.GetQuestObjective()));
            Assert.That(objective.text, Does.Contain("The remembered bell"));
        }

        [Test]
        public void HomeQuestCardSeparatesTheExpandedChapterFromItsAction()
        {
            var home = _root.AddComponent<HomeHubScreen>();
            Set(home, "_gildedLayout", _root.AddComponent<GildedLayout>());
            Text title = Label("Quest title"), goal = Label("Quest goal");
            Set(home, "_gildedQuestTitle", title);
            Set(home, "_gildedQuestGoal", goal);
            home.RefreshParty(_world, _monster);
            Assert.That(title.text, Is.EqualTo("The shared lantern"));
            Assert.That(goal.text, Does.Contain("The remembered bell"));
        }

        [Test]
        public void ExplorationHeaderNamesTheNextRequiredAction()
        {
            var field = _root.AddComponent<AdventureFieldView>();
            Text title = Label("Field objective");
            Set(field, "_objectiveLabel", title);
            Set(field, "_map", _map);
            field.ConfigureSession(_world);
            typeof(AdventureFieldView).GetMethod("RefreshGuidance", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(field, null);
            Assert.That(title.text, Is.EqualTo("Next: The remembered bell"));
        }

        [TestCase(NodeTrigger.Treasure)]
        [TestCase(NodeTrigger.Portal)]
        public void MissingLegacyStoryMilestoneRemainsAnActionableNextStop(NodeTrigger trigger)
        {
            var treasure = _map.Nodes[0];
            treasure.Trigger = trigger;
            treasure.AllowReplay = trigger == NodeTrigger.Portal;
            treasure.IsStory = true;
            Assert.That(_world.CompleteNode(_map, treasure), Is.True);
            treasure.GrantedStoryFlag = "audit-missing-story-milestone";
            Assert.That(_world.HasNodeEvent(_map, treasure), Is.True);
            Assert.That(ExplorationGuidance.NextStep(_world, _map), Is.SameAs(treasure),
                "A credited treasure with a missing story flag still needs its finite repair interaction.");
            Assert.That(_world.Progress.HasStoryFlag(treasure.GrantedStoryFlag), Is.False,
                "Reading guidance must not itself repair or save progress.");
        }

        [Test]
        public void ACompletedLegacyReturnPassageCannotAnnounceTheFinaleWithoutItsHomecomingFlag()
        {
            string folder = Path.Combine(Path.GetTempPath(), "aevareth-finale-audit-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "world.json");
            try
            {
                string nodes = string.Join(",", PostgameRules.WorldIds.Select(id => "\"" + id + "/guardian\"")
                    .Concat(new[] { "\"astral-reverie/world-passage\"" }));
                string flags = string.Join(",", PostgameRules.FinalStoryFlags.Where(f => f != "concord-homecoming").Select(f => "\"" + f + "\""));
                File.WriteAllText(path, "{\"version\":13,\"completedNodes\":[" + nodes + "],\"storyFlags\":[" + flags + "]}");
                var session = new WorldSession(path);
                string saved = File.ReadAllText(path);
                Assert.That(PostgameRules.MainAdventureComplete(session.Progress), Is.False);
                Assert.That(CampaignJournal.Objective(session.Progress), Does.Contain("Concord Homecoming").And.Not.Contain("story complete"));
                Assert.That(File.ReadAllText(path), Is.EqualTo(saved));
            }
            finally { File.Delete(path); Directory.Delete(folder); }
        }

        [Test]
        public void CompletedLegacyStopWithANewInvestigationRemainsAnActionableNextStop()
        {
            var node = _map.Nodes[0];
            Assert.That(_world.CompleteNode(_map, node), Is.True);
            // Expansion content may reuse an old, already credited quiet landing.
            node.AdventureId = "audit-clue";
            _catalog.Activities[0].NodeId = node.Id;
            Assert.That(_world.GetAdventureActivity(_map, node), Is.Not.Null);
            Assert.That(_world.HasNodeEvent(_map, node), Is.True);
            Assert.That(ExplorationGuidance.NextStep(_world, _map), Is.SameAs(node));
            Assert.That(ExplorationGuidance.ActionLabel(_world, _map, node), Is.Not.EqualTo("RECENTER"));
        }

        [Test]
        public void InvestigationWithoutItsEarlierEvidenceDoesNotTrapNextStopAtTheCurrentLanding()
        {
            var node = _map.Nodes[0];
            Assert.That(_world.CompleteNode(_map, node), Is.True);
            node.AdventureId = "audit-clue";
            _catalog.Activities[0].NodeId = node.Id;
            _catalog.Activities[0].RequiredFlags = new[] { "unearned-evidence" };
            Assert.That(ExplorationGuidance.NextStep(_world, _map), Is.SameAs(_map.Nodes[1]));
        }

        [Test]
        public void AuthoredAdventureRoutesDoNotRenderDottedConnectors()
        {
            var route = _root.AddComponent<MapRouteGraphic>();
            route.Configure(new[] { Vector2.zero, new Vector2(200, 300) }, Color.white);
            using (var vertices = new VertexHelper())
            {
                typeof(MapRouteGraphic).GetMethod("OnPopulateMesh", BindingFlags.Instance | BindingFlags.NonPublic,
                    null, new[] { typeof(VertexHelper) }, null).Invoke(route, new object[] { vertices });
                Assert.That(vertices.currentVertCount, Is.Zero);
            }
            Assert.That(route.raycastTarget, Is.False);
        }

        private Text Label(string name)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(Text));
            label.transform.SetParent(_root.transform, false);
            return label.GetComponent<Text>();
        }

        private static void Set(object target, string field, object value) =>
            target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }
}
