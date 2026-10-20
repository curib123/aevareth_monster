using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class ExplorationLayoutTests
    {
        private const string Maps = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/";

        [TestCase("verdant-reach")]
        [TestCase("tideglass-coast")]
        public void FieldsAreWideAndLongAndUseTheirOwnTerrainInTheOverview(string id)
        {
            MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Maps + id + ".asset");
            Assert.That(map.ExplorationArt != null, Is.True, "The authored sprite subasset must still exist after imports.");
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(map.ExplorationArt)) as TextureImporter;
            Assert.That(importer.spriteImportMode, Is.EqualTo(SpriteImportMode.Single));
            Assert.That(map.FieldSize.x, Is.GreaterThanOrEqualTo(3200f));
            Assert.That(map.FieldSize.y, Is.GreaterThanOrEqualTo(5500f));
            Assert.That(map.MapArt, Is.SameAs(map.ExplorationArt));
            Assert.That(map.FieldSize.x / map.FieldSize.y,
                Is.EqualTo(map.ExplorationArt.rect.width / map.ExplorationArt.rect.height).Within(0.0001f));
            foreach (MapNodeDefinition node in map.Nodes)
                Assert.That(node.Position, Is.EqualTo(node.FieldPosition), node.Id);
            Assert.That(map.Routes.Length, Is.EqualTo(map.FieldRoutes.Length));
        }

        [TestCase("verdant-reach")]
        [TestCase("tideglass-coast")]
        public void MainEncountersHaveThreeToFiveQuietStopsBetweenThem(string id)
        {
            MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Maps + id + ".asset");
            string[] events = { "keeper", "wild-meadow", "wild-canopy", "lorekeeper", "wild-ruins", "sentinel", "guardian" };
            for (int i = 1; i < events.Length; i++)
            {
                int quiet = QuietDistance(map, events[i - 1], events[i]);
                Assert.That(quiet, Is.InRange(3, 5), events[i - 1] + " to " + events[i]);
            }
            foreach (MapNodeDefinition node in map.Nodes.Where(node => node.Id.StartsWith("trail-")))
            {
                Assert.That(node.Trigger, Is.EqualTo(NodeTrigger.None));
                Assert.That(node.RewardCoins, Is.Zero, "Walking must not create a coin farm.");
                Assert.That(node.NeighborNodeIds.Length, Is.EqualTo(2));
                foreach (string neighbor in node.NeighborNodeIds)
                    Assert.That(map.Nodes.Single(other => other.Id == neighbor).NeighborNodeIds, Does.Contain(node.Id));
            }
        }

        [Test]
        public void RetiredFireWorldIsRemovedButItsCompanionsRemainAvailable()
        {
            Assert.That(AssetDatabase.FindAssets("t:MapDefinition", new[] { Maps.TrimEnd('/') }), Has.Length.EqualTo(2));
            Assert.That(AssetDatabase.LoadAssetAtPath<MapDefinition>(Maps + "emberfall-peaks.asset"), Is.Null);
            Assert.That(AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Maps.Replace("Maps/", "Monsters/") + "flampio.asset"), Is.Not.Null);
        }

        private static int QuietDistance(MapDefinition map, string start, string end)
        {
            var queue = new Queue<(string id, int quiet)>();
            var visited = new HashSet<string> { start };
            queue.Enqueue((start, 0));
            while (queue.Count > 0)
            {
                var item = queue.Dequeue();
                foreach (string id in map.Nodes.Single(node => node.Id == item.id).NeighborNodeIds)
                {
                    if (id == end) return item.quiet;
                    MapNodeDefinition next = map.Nodes.Single(node => node.Id == id);
                    if (next.Trigger == NodeTrigger.None && visited.Add(id)) queue.Enqueue((id, item.quiet + 1));
                }
            }
            Assert.Fail("No quiet trail connects " + start + " to " + end);
            return -1;
        }

        [Test]
        public void EveryEnabledSceneExistsAndRetainsItsScriptsAfterCleanup()
        {
            var previous = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (EditorBuildSettingsScene entry in EditorBuildSettings.scenes.Where(entry => entry.enabled))
                {
                    Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(entry.path), Is.Not.Null, entry.path);
                    var scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
                    foreach (GameObject root in scene.GetRootGameObjects())
                        foreach (Component component in root.GetComponentsInChildren<Component>(true))
                            Assert.That(component, Is.Not.Null, "Missing script in " + entry.path + ": " + root.name);
                }
            }
            finally
            {
                if (previous.Any(scene => scene.isActive && scene.isLoaded && !string.IsNullOrEmpty(scene.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
