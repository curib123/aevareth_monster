using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class ExplorationLayoutTests
    {
        private const string Maps = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/";

        [TestCase("emberfall-peaks", 600f,1420f, 520f,143f)]
        [TestCase("zephyr-heights", 510f,1515f, 400f,132f)]
        [TestCase("stormforge-reach", 646f,1590f, 539f,164f)]
        [TestCase("frostveil-expanse", 370f,1450f, 398f,145f)]
        [TestCase("dawnspire-sanctuary", 45f,1475f, 565f,183f)]
        [TestCase("umbral-hollow", 580f,1650f, 581f,155f)]
        [TestCase("venomfen-marsh", 345f,1459f, 676f,141f)]
        [TestCase("astral-reverie", 245f,1446f, 611f,211f)]
        public void NewRealmArrivalsAndGuardianFeetMatchTheirReviewedPaintedLandings(string id,
            float arrivalX, float arrivalY, float guardianX, float guardianY)
        {
            MapDefinition map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Maps + id + ".asset");
            Vector2 PaintingPixel(string nodeId)
            {
                Vector2 point = map.Nodes.Single(node => node.Id == nodeId).FieldPosition;
                return new Vector2(point.x * map.ExplorationArt.rect.width, (1f - point.y) * map.ExplorationArt.rect.height);
            }
            Assert.That(Vector2.Distance(PaintingPixel("arrival"), new Vector2(arrivalX, arrivalY)), Is.LessThan(1f),
                "Arrival belongs on its source-painted dock, road or plaza.");
            Assert.That(Vector2.Distance(PaintingPixel("guardian"), new Vector2(guardianX, guardianY)), Is.LessThan(1f),
                "The guardian belongs on the source-painted crown plaza.");
        }

        [TestCase("verdant-reach")]
        [TestCase("tideglass-coast")]
        [TestCase("emberfall-peaks")]
        [TestCase("zephyr-heights")]
        [TestCase("stormforge-reach")]
        [TestCase("frostveil-expanse")]
        [TestCase("dawnspire-sanctuary")]
        [TestCase("umbral-hollow")]
        [TestCase("venomfen-marsh")]
        [TestCase("astral-reverie")]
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
        [TestCase("emberfall-peaks")]
        [TestCase("zephyr-heights")]
        [TestCase("stormforge-reach")]
        [TestCase("frostveil-expanse")]
        [TestCase("dawnspire-sanctuary")]
        [TestCase("umbral-hollow")]
        [TestCase("venomfen-marsh")]
        [TestCase("astral-reverie")]
        public void OriginalMainRoadRetainsItsNonCombatSpacingWhileAuthoredBranchesAreAdded(string id)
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
                Assert.That(node.NeighborNodeIds.Count(neighbor=>!neighbor.StartsWith("adv-",StringComparison.Ordinal)), Is.EqualTo(2),
                    "Both original road edges must survive; new authored districts may add reciprocal junctions.");
                // Trail landings no longer carry main-story interactions: the story they belonged to was deleted.
                foreach (string neighbor in node.NeighborNodeIds)
                    Assert.That(map.Nodes.Single(other => other.Id == neighbor).NeighborNodeIds, Does.Contain(node.Id));
            }
        }

        [Test]
        public void PublishedAtlasCoversEveryElementAndRetainsTheOriginalFireCompanions()
        {
            MapDefinition[] worlds = AssetDatabase.FindAssets("t:MapDefinition", new[] { Maps.TrimEnd('/') })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            var atlas = RealmAdventureCatalog.Load().Worlds;
            Assert.That(atlas, Is.EquivalentTo(worlds));
            Assert.That(atlas.Count(world => !world.IsEndless), Is.EqualTo(GameBalance.CampaignChapterCount));
            Assert.That(atlas.Count(world => world.IsEndless), Is.EqualTo(1));
            Assert.That(atlas.Where(world => !world.IsEndless).Select(world => world.Element).Distinct(), Is.EquivalentTo(Elements.All));
            MapDefinition fire = AssetDatabase.LoadAssetAtPath<MapDefinition>(Maps + "emberfall-peaks.asset");
            Assert.That(fire, Is.Not.Null);
            Assert.That(fire.EncounterPool.Select(monster => monster.Id),
                Is.EquivalentTo(new[] { "flampio", "broncalf", "emberlyn", "glovik", "pyrekit" }));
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
                    if (!next.Id.StartsWith("adv-",StringComparison.Ordinal) && next.Trigger == NodeTrigger.None && visited.Add(id)) queue.Enqueue((id, item.quiet + 1));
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
