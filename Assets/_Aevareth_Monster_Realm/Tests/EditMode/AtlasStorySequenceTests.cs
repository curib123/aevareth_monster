using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class AtlasStorySequenceTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        internal static readonly string[] Order =
        {
            "verdant-reach", "terra-crown-badlands", "tideglass-coast", "emberfall-peaks", "zephyr-heights",
            "cedarheart-grove", "frostveil-expanse", "stormforge-reach", "venomfen-marsh",
            "steelcrest-citadel", "clearpane-terraces", "sapphire-spires", "neonvault-sanctum",
            "dawnspire-sanctuary", "umbral-hollow", "astral-reverie", "dragonspire-aerie", "mythveil-gardens",
            "emberfrost-rift", "prismtide-lagoon", "stormroot-wilds", "twinfold-confluence",
            "psionic-crystal-nexus", "eclipse-eternum", "aevareth-origin-realm",
        };
        private static MapDefinition Map(string id) => AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");

        [Test]
        public void PublishedSequenceContainsEveryWorldOnceAndEndsTheCampaignAtEclipse()
        {
            var worlds = RealmAdventureCatalog.Load().Worlds;
            Assert.That(worlds.Select(map => map.Id), Is.EqualTo(Order));
            Assert.That(AtlasStorySequenceAuthoring.StoryOrder, Is.EqualTo(Order));
            Assert.That(AssetDatabase.FindAssets("t:MapDefinition", new[] { Root + "Data/Adventure/Maps" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid)).Id), Is.EquivalentTo(Order));
            var elements = new[]
            {
                MapElement.Grass, MapElement.Land, MapElement.Water, MapElement.Fire, MapElement.Air,
                MapElement.Wood, MapElement.Ice, MapElement.Electric, MapElement.Poison,
                MapElement.Metal, MapElement.Glass, MapElement.Crystal, MapElement.Tech,
                MapElement.Light, MapElement.Dark, MapElement.Psychic, MapElement.Dragonic, MapElement.Mythic,
            };
            Assert.That(worlds.Take(18).Select(map => map.Element), Is.EqualTo(elements));
            Assert.That(worlds.Skip(18).Take(6).Select(map => map.Element), Is.All.EqualTo(MapElement.Hybrid));
            Assert.That(Map("psionic-crystal-nexus").ConvergingElements, Is.EqualTo(new[] { MapElement.Psychic, MapElement.Crystal }));
            Assert.That(Map("eclipse-eternum").ConvergingElements, Is.EqualTo(new[] { MapElement.Light, MapElement.Dark }));
            Assert.That(Map("aevareth-origin-realm").ConvergingElements, Is.EquivalentTo(elements));
            Assert.That(worlds.Where(map => map.IsEndless).Select(map => map.Id), Is.EqualTo(new[] { Order.Last() }));
            Assert.That(Map(Order.Last()).CampaignCompletionNodeId, Is.Empty);
        }

        [Test]
        public void AtlasShows24NumberedChaptersAndAnEndlessMarkerOnTheSavedRoad()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/World Map/World Map.unity");
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldSelectionView>(true)).Single();
                var nodeArray = new SerializedObject(view).FindProperty("_nodes");
                var markers = Enumerable.Range(0, nodeArray.arraySize).Select(i => (WorldSelectionNodeView)nodeArray.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                Assert.That(markers.Select(node => node.Map.Id), Is.EqualTo(Order));
                var content = view.Scroll.content;
                var continents = content.GetComponentsInChildren<AtlasContinent>(true);
                Assert.That(continents.Select(island => island.Map.Id), Is.EquivalentTo(Order));
                for (int i = 0; i < markers.Length; i++)
                {
                    Assert.That(markers[i].Position, Is.EqualTo(AtlasStorySequenceAuthoring.Position(i)), Order[i]);
                    var badge = markers[i].transform.Find("World Island Visual/" + AtlasStorySequenceAuthoring.BadgeName);
                    Assert.That(badge, Is.Not.Null, Order[i]);
                    Assert.That(badge.GetComponentInChildren<Text>(true).text, Is.EqualTo(markers[i].Map.IsEndless ? "Endless" : (i + 1).ToString()));
                    Assert.That(badge.GetComponent<Image>().raycastTarget, Is.False);
                    var island = continents.Single(item => item.Map.Id == Order[i]);
                    Assert.That(Vector2.Distance(((RectTransform)island.transform).anchoredPosition, markers[i].Position), Is.LessThan(350f), Order[i]);
                    var hit = (RectTransform)markers[i].transform;
                    Vector2 min = markers[i].Position + hit.rect.min;
                    Vector2 max = markers[i].Position + hit.rect.max;
                    Assert.That(content.rect.Contains(min) && content.rect.Contains(max), Is.True, Order[i]);
                    for (int next = i + 1; next < markers.Length; next++)
                    {
                        var neighbor = (RectTransform)markers[next].transform;
                        var other = new Rect(markers[next].Position + neighbor.rect.min, neighbor.rect.size);
                        Assert.That(new Rect(min, hit.rect.size).Overlaps(other), Is.False, Order[i] + "/" + Order[next]);
                    }
                    if (i < 22) continue;
                    var art = AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/Worlds/Atlas/Continents/" + Order[i] + ".png");
                    Assert.That(art, Is.Not.Null, Order[i]);
                    Assert.That(markers[i].Map.MapArt, Is.SameAs(art));
                    Assert.That(island.GetComponent<Image>().sprite, Is.SameAs(art));
                }
                var trails = content.GetComponentsInChildren<MapRouteGraphic>(true);
                Assert.That(trails, Has.Length.EqualTo(markers.Length - 1));
                Assert.That(content.rect.height, Is.GreaterThan(content.rect.width * 2));
                for (int i = 1; i < markers.Length; i++)
                {
                    var trail = new SerializedObject(trails.Single(item => item.name == "Golden World Trail " + i));
                    var offset = new Vector2(96f, -88f);
                    Assert.That(trail.FindProperty("_from").vector2Value, Is.EqualTo(markers[i - 1].Position + offset), "trail " + i);
                    Assert.That(trail.FindProperty("_to").vector2Value, Is.EqualTo(markers[i].Position + offset), "trail " + i);
                    Assert.That(trail.FindProperty("_atlasStrokeWidth").floatValue, Is.GreaterThan(0), "trail " + i);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase("World Map/World Map")]
        [TestCase("Home/Home")]
        public void SavedConsumersFollowTheSequenceAndOnlyExistingCoursesAreRegistered(string name)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/" + name + ".unity");
            try
            {
                int lists = 0;
                foreach (var component in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)).Where(item => item != null))
                {
                    var data = new SerializedObject(component);
                    var maps = data.FindProperty("_maps");
                    if (maps != null && maps.isArray && maps.arraySize > 0 && maps.GetArrayElementAtIndex(0).propertyType == SerializedPropertyType.ObjectReference)
                    {
                        Assert.That(Enumerable.Range(0, maps.arraySize).Select(i => ((MapDefinition)maps.GetArrayElementAtIndex(i).objectReferenceValue).Id), Is.EqualTo(Order), component.name);
                        lists++;
                    }
                    var courses = data.FindProperty("_courseScenes");
                    if (courses != null && courses.isArray)
                        Assert.That(Enumerable.Range(0, courses.arraySize).Select(i => ((MapDefinition)courses.GetArrayElementAtIndex(i).FindPropertyRelative("Map").objectReferenceValue).Id), Is.EqualTo(Order));
                }
                Assert.That(lists, Is.GreaterThan(0));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void CampaignWorldsHaveAnActiveBossAndPassagesHaveRealLandings()
        {
            Assert.That(Map(Order[0]).RequiredWorldId, Is.Empty);
            for (int i = 1; i < Order.Length; i++)
            {
                var map = Map(Order[i]);
                var previous = Map(Order[i - 1]);
                Assert.That(map.RequiredWorldId, Is.EqualTo(previous.Id), map.Id);
                Assert.That(map.RequiredWorldNodeId, Is.EqualTo(previous.CampaignCompletionNodeId), map.Id);
                Assert.That(previous.Nodes.Count(node => node.Id == previous.CampaignCompletionNodeId), Is.EqualTo(1), previous.Id);
                var boss = previous.Nodes.Single(node => node.Id == previous.GuardianChallengeNodeId);
                Assert.That(boss.Trigger, Is.EqualTo(NodeTrigger.Boss), previous.Id);
                Assert.That(boss.IsRetired, Is.False, previous.Id);
                Assert.That(boss.TryGetTrainerTeam(out _, out string error), Is.True, previous.Id + ": " + error);
                var passage = previous.Nodes.Single(node => node.Id == (i <= 22 ? previous.CampaignCompletionNodeId : "world-passage"));
                Assert.That(passage.Trigger, Is.EqualTo(NodeTrigger.Portal), previous.Id);
                Assert.That(passage.TargetWorldId, Is.EqualTo(map.Id), previous.Id);
                Assert.That(passage.TargetNodeId, Is.EqualTo("arrival"), previous.Id);
                Assert.That(map.Nodes.Count(node => node.Id == "arrival"), Is.EqualTo(1), map.Id);
                foreach (var back in map.Nodes.Where(node => node.Trigger == NodeTrigger.Portal &&
                    (node.Id == "passage-back" || node.Id == "return-passage" || map.Id == "tideglass-coast" && node.Id == "world-passage")))
                {
                    Assert.That(back.TargetWorldId, Is.EqualTo(previous.Id), map.Id);
                    Assert.That(previous.Nodes.Count(node => node.Id == back.TargetNodeId), Is.EqualTo(1), map.Id);
                }
            }
        }
    }
}
