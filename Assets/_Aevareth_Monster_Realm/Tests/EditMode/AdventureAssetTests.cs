using System.Linq;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace Aevareth.Tests.EditMode
{
    public sealed class AdventureAssetTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";

        [Test]
        public void SampleRegionsHaveFiveDistinctMatchingSpeciesAndBothEnvironments()
        {
            var maps = AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "/Data/Adventure/Maps" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .ToArray();
            Assert.That(maps, Has.Length.EqualTo(2));
            Assert.That(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/emberfall-peaks.asset"), Is.Null,
                "The retired Fire world is removed; its companions remain in the catalog.");
            Assert.That(maps.Select(map => map.Element).Distinct().Count(), Is.EqualTo(2));
            foreach (MapDefinition map in maps)
            {
                Assert.That(map.MapArt, Is.Not.Null, map.Id);
                Assert.That(map.BattleArt, Is.Not.Null, map.Id);
                Assert.That(map.EncounterPool, Has.Length.EqualTo(5), map.Id);
                Assert.That(map.Description, Is.Not.Empty, map.Id);
                Assert.That(map.Nodes, Has.Length.GreaterThan(22), map.Id);
                Assert.That(map.ExplorationArt, Is.Not.Null, map.Id);
                Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.None), Is.GreaterThanOrEqualTo(6));
                Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Wild), Is.EqualTo(3));
                Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Npc && node.IsStory), Is.EqualTo(2));
                Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Npc && !node.IsStory), Is.EqualTo(2));
                Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Trainer && !node.IsStory), Is.EqualTo(2));
                Assert.That(map.FieldSize.x, Is.EqualTo(3200f));
                Assert.That(map.FieldSize.y, Is.GreaterThan(map.FieldSize.x));
                Assert.That(map.FieldRoutes.Length, Is.GreaterThanOrEqualTo(map.Nodes.Length), "Loops must reconnect the branched field.");
                Assert.That(map.Nodes.Select(node => node.FieldPosition).Distinct().Count(), Is.EqualTo(map.Nodes.Length),
                    "Each exploration stop owns a permanent terrain position.");
                string requiredWorld = map.Element == MapElement.Water ? "verdant-reach" :
                    map.Element == MapElement.Fire ? "tideglass-coast" : string.Empty;
                Assert.That(map.RequiredWorldId, Is.EqualTo(requiredWorld));
                Assert.That(map.RequiredWorldNodeId, Is.EqualTo(string.IsNullOrEmpty(requiredWorld) ? string.Empty : "guardian"));
                Assert.That(map.EncounterPool.Select(monster => monster.Id).Distinct().Count(), Is.EqualTo(5));
                foreach (MonsterDefinition monster in map.EncounterPool)
                {
                    Assert.That(monster.Element, Is.EqualTo(map.Element));
                    Assert.That(monster.Front, Is.Not.Null, monster.Id);
                    Assert.That(monster.Back, Is.Not.Null, monster.Id);
                    Assert.That(monster.Front.rect.width * monster.Front.rect.height,
                        Is.GreaterThan(600000), "Use the creature sprite, not tiny automatically sliced particles: " + monster.Id);
                    Assert.That(monster.Back.rect.width * monster.Back.rect.height,
                        Is.GreaterThan(600000), "Use the creature sprite, not tiny automatically sliced particles: " + monster.Id);
                    Assert.That(monster.MaxHp, Is.GreaterThan(0));
                    Assert.That(monster.Attack, Is.GreaterThan(0));
                }
                Assert.That(map.Nodes.Select(node => node.Id).Distinct().Count(), Is.EqualTo(map.Nodes.Length));
                foreach (MapNodeDefinition node in map.Nodes)
                {
                    Assert.That(node.Position.x, Is.InRange(0f, 1f), node.Id);
                    Assert.That(node.Position.y, Is.InRange(0f, 1f), node.Id);
                    Assert.That(node.FieldPosition.x, Is.InRange(0f, 1f), node.Id);
                    Assert.That(node.FieldPosition.y, Is.InRange(0f, 1f), node.Id);
                    Assert.That(node.EventId, Is.EqualTo(map.Id + "/" + node.Id));
                    Assert.That(node.RewardCoins, Is.GreaterThanOrEqualTo(0));
                    Assert.That(node.NeighborNodeIds, Is.Not.Empty, node.Id);
                    foreach (string neighbor in node.NeighborNodeIds)
                    {
                        MapNodeDefinition linked = map.Nodes.SingleOrDefault(candidate => candidate.Id == neighbor);
                        Assert.That(linked, Is.Not.Null, "Missing neighbor: " + node.Id);
                        Assert.That(linked.NeighborNodeIds, Does.Contain(node.Id), "Travel links must be reciprocal.");
                        Assert.That(map.FieldRoutes.Any(route =>
                            (route.FromNodeId == node.Id && route.ToNodeId == neighbor) ||
                            (route.FromNodeId == neighbor && route.ToNodeId == node.Id)), Is.True,
                            "Every exploration edge needs an authored terrain trace: " + node.Id + " / " + neighbor);
                    }
                    foreach (string prerequisite in node.PrerequisiteNodeIds)
                        Assert.That(map.Nodes.Any(candidate => candidate.Id == prerequisite), Is.True, node.Id);
                    if (!string.IsNullOrEmpty(node.RequiredStoryFlag))
                        Assert.That(maps.SelectMany(region => region.Nodes).Any(candidate => candidate.GrantedStoryFlag == node.RequiredStoryFlag ||
                            candidate.StoryPhases.Any(phase => phase.GrantedStoryFlag == node.RequiredStoryFlag)), Is.True, node.Id);
                    if (node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss)
                        Assert.That(node.TrainerMonster, Is.Not.Null);
                }
                Assert.That(map.Nodes.Any(node => node.Trigger == NodeTrigger.Npc && node.IsStory), Is.True);
                Assert.That(map.Nodes.Any(node => node.Trigger == NodeTrigger.Npc && !node.IsStory), Is.True);
                Assert.That(map.Nodes.Any(node => node.Trigger == NodeTrigger.Trainer && node.IsStory), Is.True);
                Assert.That(map.Nodes.Any(node => node.Trigger == NodeTrigger.Trainer && !node.IsStory), Is.True);
                Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Boss), Is.EqualTo(1));
                foreach (MapNodeDefinition ambient in map.Nodes.Where(node => node.Trigger == NodeTrigger.Npc && !node.IsStory))
                    Assert.That(ambient.AllowReplay, Is.True, "Ambient greetings remain available after the first visit.");
                foreach (MapRouteDefinition route in map.FieldRoutes)
                {
                    Assert.That(route.Waypoints, Has.Length.GreaterThanOrEqualTo(2));
                    Assert.That(route.Waypoints[0], Is.EqualTo(map.Nodes.Single(node => node.Id == route.FromNodeId).FieldPosition));
                    Assert.That(route.Waypoints.Last(), Is.EqualTo(map.Nodes.Single(node => node.Id == route.ToNodeId).FieldPosition));
                }
            }
        }

        [TestCase("verdant-reach")]
        [TestCase("tideglass-coast")]
        public void StoryRouteReachesTheGuardianWithoutRequiringOptionalBranches(string id)
        {
            MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset");
            var session = new WorldSession();
            string[] worldIds = { "verdant-reach", "tideglass-coast" };
            string[] mainIds = { "arrival", "keeper", "path-brook", "wild-meadow", "path-bridge", "wild-canopy", "lorekeeper", "wild-ruins", "path-rise", "sentinel", "shrine", "guardian" };
            foreach (string previous in worldIds.TakeWhile(worldId => worldId != id))
            {
                MapDefinition earlier = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + previous + ".asset");
                foreach (MapNodeDefinition step in mainIds.Select(nodeId => earlier.Nodes.Single(node => node.Id == nodeId)))
                    Assert.That(session.CompleteNode(earlier, step), Is.True, session.LastError);
            }
            int initialCoins = session.Progress.Coins;
            session.SelectMap(map);
            var routeList = new List<MapNodeDefinition> { map.Nodes.Single(node => node.Id == mainIds[0]) };
            for (int i = 1; i < mainIds.Length; i++)
                routeList.AddRange(QuietPath(map, routeList.Last(), map.Nodes.Single(node => node.Id == mainIds[i])));
            MapNodeDefinition[] route = routeList.ToArray();
            Assert.That(session.GetCurrentNode(map), Is.SameAs(route[0]));
            foreach (MapNodeDefinition node in route)
            {
                Assert.That(session.TryBeginTravel(map, node.Id), Is.True, node.Id + ": " + session.LastError);
                Assert.That(session.ArriveAtNode(), Is.True);
                NodeVisitResult result = session.VisitNode(map, node.Id, 17);
                Assert.That(result, Is.Not.EqualTo(NodeVisitResult.Locked), node.Id);
                if (result == NodeVisitResult.Dialogue) Assert.That(session.CompleteNode(map, node), Is.True);
                if (result == NodeVisitResult.Battle) Assert.That(session.ResolveEncounter(true, false), Is.True);
                Assert.That(session.Progress.HasCompleted(map.Id, node.Id), Is.True);
            }
            Assert.That(route.Last().Trigger, Is.EqualTo(NodeTrigger.Boss));
            Assert.That(session.Progress.Coins - initialCoins, Is.EqualTo(route.Sum(node => node.RewardCoins)));
            foreach (MapNodeDefinition optional in map.Nodes.Where(node => !node.IsStory && !node.Id.StartsWith("trail-")))
                Assert.That(session.Progress.HasCompleted(map.Id, optional.Id), Is.False);
        }

        private static IEnumerable<MapNodeDefinition> QuietPath(MapDefinition map, MapNodeDefinition start, MapNodeDefinition end)
        {
            var queue = new Queue<MapNodeDefinition>();
            var previous = new Dictionary<string, MapNodeDefinition> { [start.Id] = null };
            queue.Enqueue(start);
            while (queue.Count > 0 && !previous.ContainsKey(end.Id))
            {
                MapNodeDefinition current = queue.Dequeue();
                foreach (string id in current.NeighborNodeIds)
                {
                    MapNodeDefinition next = map.Nodes.Single(node => node.Id == id);
                    if (previous.ContainsKey(id) || (next.Trigger != NodeTrigger.None && next != end)) continue;
                    previous.Add(id, current);
                    queue.Enqueue(next);
                }
            }
            Assert.That(previous.ContainsKey(end.Id), Is.True);
            var path = new Stack<MapNodeDefinition>();
            for (MapNodeDefinition node = end; node != start; node = previous[node.Id]) path.Push(node);
            return path;
        }

        [Test]
        public void LanternQuestReturnsAcrossBothWorldsAndOnlyOpensTheRootAfterRecoveringThePearl()
        {
            MapDefinition forest = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/verdant-reach.asset");
            MapDefinition coast = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/tideglass-coast.asset");
            var session = new WorldSession();
            MapNodeDefinition lira = forest.Nodes.Single(node => node.Id == "keeper");
            MapNodeDefinition mira = coast.Nodes.Single(node => node.Id == "keeper");
            MapNodeDefinition hidden = forest.Nodes.Single(node => node.Id == "hidden-root");
            Assert.That(session.CompleteNode(forest, hidden), Is.False);
            string[] main = { "arrival", "keeper", "path-brook", "wild-meadow", "path-bridge", "wild-canopy", "lorekeeper", "wild-ruins", "path-rise", "sentinel", "shrine", "guardian" };
            foreach (string id in main) Assert.That(session.CompleteNode(forest, forest.Nodes.Single(node => node.Id == id)), Is.True, session.LastError);
            Assert.That(session.Progress.HasStoryFlag("lanterns-heart-failing"), Is.True);
            Assert.That(session.HasNodeEvent(forest, lira), Is.False, "Lira waits for new information after giving her first quest.");
            Assert.That(session.IsWorldUnlocked(coast), Is.True);
            foreach (string id in main.TakeWhile(id => id != "path-rise"))
                Assert.That(session.CompleteNode(coast, coast.Nodes.Single(node => node.Id == id)), Is.True, session.LastError);
            Assert.That(session.Progress.HasStoryFlag("lanterns-sea-beacon"), Is.True);
            Assert.That(session.HasNodeEvent(coast, mira), Is.False);
            Assert.That(session.CompleteNode(coast, coast.Nodes.Single(node => node.Id == "echo-pearl")), Is.True);
            Assert.That(session.Progress.HasStoryFlag("lanterns-echo-pearl"), Is.True);
            Assert.That(session.HasNodeEvent(forest, lira), Is.True);
            Assert.That(session.GetNodeDialogue(forest, lira), Does.Contain("root"));
            Assert.That(session.CompleteNode(forest, lira), Is.True);
            Assert.That(session.Progress.HasStoryFlag("lanterns-hidden-root-open"), Is.True);
            Assert.That(session.CompleteNode(forest, forest.Nodes.Single(node => node.Id == "heart-tree")), Is.True);
            Assert.That(session.CompleteNode(forest, forest.Nodes.Single(node => node.Id == "root-warden")), Is.True);
            Assert.That(session.CompleteNode(forest, hidden), Is.True);
            Assert.That(session.Progress.HasStoryFlag("lanterns-root-spark"), Is.True);
            Assert.That(session.HasNodeEvent(coast, mira), Is.True);
            Assert.That(session.CompleteNode(coast, mira), Is.True);
            Assert.That(session.Progress.HasStoryFlag("lanterns-beacon-restored"), Is.True);
            Assert.That(session.HasNodeEvent(coast, mira), Is.False);
            Assert.That(session.HasNodeEvent(forest, lira), Is.True, "The restored beacon unlocks Lira's optional homecoming phase.");
        }

        [TestCase("World Map", "World Map", typeof(WorldMapScreen), "_maps", 2)]
        [TestCase("Battle", "Battle", typeof(BattleScreen), "_monsters", 15)]
        public void SharedScenesRetainPersistentDefinitionsAndOwnedInput(string directory, string file,
            System.Type screenType, string field, int expected)
        {
            string path = Root + "/Scenes/" + directory + "/" + file + ".unity";
            Assert.That(EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path == path), Is.True);
            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                Component screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren(screenType, true)).Single();
                var serialized = new SerializedObject(screen);
                SerializedProperty definitions = serialized.FindProperty(field);
                Assert.That(definitions.arraySize, Is.EqualTo(expected));
                for (int i = 0; i < definitions.arraySize; i++)
                    Assert.That(definitions.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null,
                        "Scene definitions must survive saving and reopening, including assets unloaded during authoring.");
                var inputs = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<InputSystemUIInputModule>()).ToArray();
                Assert.That(inputs, Has.Length.EqualTo(1));
                Assert.That(inputs[0], Is.TypeOf<JourneyInputModule>());
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
