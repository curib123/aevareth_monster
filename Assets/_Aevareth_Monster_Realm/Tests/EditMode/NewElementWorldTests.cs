using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The nine empty Metal, Crystal, Wood, Glass, Tech and Hybrid worlds appended after the Land/Dragonic/Mythic three.</summary>
    public sealed class NewElementWorldTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] Ids = PlatformerWorldSceneAuthoring.NewElementWorlds.Ids;
        private static readonly string[] Names = PlatformerWorldSceneAuthoring.NewElementWorlds.Names;
        private static MapDefinition Map(string id) => AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");

        [Test]
        public void AtlasKeepsTheNineWorldsAndTheirRegisteredCourses()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/World Map/World Map.unity");
            try
            {
                var owner = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var view = owner.GetComponentInChildren<WorldSelectionView>(true);
                var nodes = new SerializedObject(view).FindProperty("_nodes");
                var markers = Enumerable.Range(0, nodes.arraySize).Select(i => (WorldSelectionNodeView)nodes.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                Assert.That(markers.Select(node => node.Map.Id), Is.SupersetOf(Ids));
                Assert.That(view.Scroll.content.GetComponentsInChildren<AtlasContinent>(true).Select(item => item.Map.Id), Is.EquivalentTo(markers.Select(node => node.Map.Id)));
                Assert.That(view.Scroll.content.rect.height, Is.GreaterThanOrEqualTo(3900f), "The second new row must stay inside the scroll content.");
                var registry = new SerializedObject(owner).FindProperty("_courseScenes");
                Assert.That(registry.arraySize, Is.EqualTo(RealmAdventureCatalog.Load().Worlds.Length));
                for (int i = 0; i < Ids.Length; i++)
                {
                    var entry = Enumerable.Range(0, registry.arraySize).Select(registry.GetArrayElementAtIndex)
                        .Single(item => item.FindPropertyRelative("Map").objectReferenceValue == Map(Ids[i]));
                    Assert.That(entry.FindPropertyRelative("ScenePath").stringValue, Is.EqualTo(Root + "Scenes/Platformer/" + Names[i] + ".unity"));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void EveryNewWorldIsAChainedCourseWithMatchingNativeFamilies()
        {
            var elements = PlatformerWorldSceneAuthoring.NewElementWorlds.Elements;
            Assert.That(elements.Count(element => element == MapElement.Hybrid), Is.EqualTo(4), "Hybrid fuses two elements in four worlds.");
            for (int i = 0; i < Ids.Length; i++)
            {
                var map = Map(Ids[i]);
                Assert.That(map, Is.Not.Null, Ids[i]);
                Assert.That(map.Element, Is.EqualTo(elements[i]), Ids[i]);
                Assert.That(map.MapArt != null && map.ExplorationArt != null && map.BattleArt != null, Is.True, Ids[i]);
                int expectedFamilies = map.Id == "prismtide-lagoon" ? 6 : map.Id is "clearpane-terraces" or "cedarheart-grove" or "sapphire-spires"
                    or "neonvault-sanctum" or "steelcrest-citadel" or "emberfrost-rift" or "stormroot-wilds" or "twinfold-confluence" ? 5 : 1;
                Assert.That(map.EncounterPool, Has.Length.EqualTo(expectedFamilies), Ids[i]);
                Assert.That(map.EncounterPool.Select(monster => monster.Element), Is.All.EqualTo(map.Element), Ids[i]);
                Assert.That(map.Nodes.All(node => !node.IsStory && string.IsNullOrEmpty(node.QuestId) && string.IsNullOrEmpty(node.AdventureId)), Is.True, Ids[i]);
                string path = Root + "Scenes/Platformer/" + Names[i] + ".unity";
                Assert.That(EditorBuildSettings.scenes.Count(scene => scene.enabled && scene.path == path), Is.EqualTo(1), path);
                Assert.That(File.Exists(Root + "Prefabs/" + Names[i].Replace(" ", "") + "Course.prefab"), Is.True, Names[i]);
            }
        }

        [Test]
        public void ExistingCoursePassagesKeepARealLandingInTheApprovedSequence()
        {
            foreach (string id in Ids)
            {
                int index = System.Array.IndexOf(AtlasStorySequenceTests.Order, id);
                var map = Map(id);
                var back = map.Nodes.Single(node => node.Id == "passage-back");
                var next = map.Nodes.Single(node => node.Id == "world-passage");
                Assert.That(back.TargetWorldId, Is.EqualTo(AtlasStorySequenceTests.Order[index - 1]));
                Assert.That(next.TargetWorldId, Is.EqualTo(AtlasStorySequenceTests.Order[index + 1]));
                foreach (var node in new[] { back, next }) Assert.That(Map(node.TargetWorldId).Nodes.Any(target => target.Id == node.TargetNodeId), Is.True, node.Id);
            }
        }

        [Test]
        public void BattleKeepsOneMeasuredFloorAnchorPerNewElement()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var anchors = new SerializedObject(stage).FindProperty("_elementGroundAnchors");
                var elements = Enumerable.Range(0, anchors.arraySize).Select(i => anchors.GetArrayElementAtIndex(i).FindPropertyRelative("Element").intValue).ToArray();
                Assert.That(elements, Is.Unique);
                foreach (var element in new[] { MapElement.Metal, MapElement.Crystal, MapElement.Wood, MapElement.Glass, MapElement.Hybrid, MapElement.Tech })
                    Assert.That(elements, Does.Contain((int)element), element.ToString());
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void RepeatingTheCompleteAuthoringOperationDoesNotWriteAnyOutput()
        {
            var paths = Ids.SelectMany((id, i) => new[] { Root + "Data/Adventure/Maps/" + id + ".asset", Root + "Prefabs/" + Names[i].Replace(" ", "") + "Course.prefab",
                    Root + "Scenes/Platformer/" + Names[i] + ".unity", Root + "Prefabs/UI/AtlasContinents/" + id + ".prefab" })
                .Concat(new[] { Root + "Scenes/World Map/World Map.unity", Root + "Scenes/Home/Home.unity", Root + "Scenes/Battle/Battle.unity",
                    WorldSceneBackdropAuthoring.CatalogPath, Root + "Data/Adventure/Maps/mythveil-gardens.asset", "ProjectSettings/EditorBuildSettings.asset" }).ToArray();
            var before = paths.ToDictionary(path => path, File.ReadAllBytes);
            PlatformerWorldSceneAuthoring.AuthorNewElementWorlds();
            foreach (var pair in before) Assert.That(File.ReadAllBytes(pair.Key), Is.EqualTo(pair.Value), pair.Key);
        }
    }
}
