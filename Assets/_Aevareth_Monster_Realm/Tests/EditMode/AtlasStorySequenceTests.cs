using System;
using System.IO;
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
    /// <summary>One story order across the Atlas: numbered chapters on a serpentine road, chained unlocks and passages.</summary>
    public sealed class AtlasStorySequenceTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] Order = AtlasStorySequenceAuthoring.StoryOrder;
        private static MapDefinition Map(string id) => AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");

        [Test]
        public void StoryOrderKeepsTheCampaignThenPlacesEachHybridAfterTheElementsItFuses()
        {
            Assert.That(Order.Take(10), Is.EqualTo(PostgameRules.WorldIds), "The Falling Star chapters stay first and in order.");
            Assert.That(Order, Has.Length.EqualTo(22)); Assert.That(Order, Is.Unique);
            int Chapter(string id) => Array.IndexOf(Order, id);
            Assert.That(Chapter("emberfrost-rift"), Is.GreaterThan(Math.Max(Chapter("emberfall-peaks"), Chapter("frostveil-expanse"))));
            Assert.That(Chapter("prismtide-lagoon"), Is.GreaterThan(Math.Max(Chapter("sapphire-spires"), Chapter("tideglass-coast"))));
            Assert.That(Chapter("stormroot-wilds"), Is.GreaterThan(Math.Max(Chapter("cedarheart-grove"), Chapter("stormforge-reach"))));
            Assert.That(Order.Last(), Is.EqualTo("twinfold-confluence"), "The general fusion closes the journey.");
        }

        [Test]
        public void AtlasShowsNumberedChaptersOnAContinuousRoad()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/World Map/World Map.unity");
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldSelectionView>(true)).Single();
                var nodes = new SerializedObject(view).FindProperty("_nodes");
                var markers = Enumerable.Range(0, nodes.arraySize).Select(i => (WorldSelectionNodeView)nodes.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
                Assert.That(markers.Select(node => node.Map.Id), Is.EqualTo(Order));
                var content = view.Scroll.content;
                var continents = content.GetComponentsInChildren<AtlasContinent>(true);
                for (int i = 0; i < markers.Length; i++)
                {
                    Assert.That(markers[i].Position, Is.EqualTo(AtlasStorySequenceAuthoring.Position(i)), Order[i]);
                    if (i > 0) Assert.That(Vector2.Distance(markers[i].Position, markers[i - 1].Position), Is.LessThanOrEqualTo(700.01f), "Chapter " + (i + 1) + " sits beside the previous one.");
                    var badge = markers[i].transform.Find("World Island Visual/" + AtlasStorySequenceAuthoring.BadgeName);
                    Assert.That(badge, Is.Not.Null, Order[i]);
                    Assert.That(badge.GetComponentInChildren<Text>(true).text, Is.EqualTo((i + 1).ToString()));
                    Assert.That(badge.GetComponent<Image>().raycastTarget, Is.False, "The badge never blocks the marker button.");
                    var island = (RectTransform)continents.Single(item => item.Map.Id == Order[i]).transform;
                    Assert.That(Vector2.Distance(island.anchoredPosition, markers[i].Position), Is.LessThan(350f), Order[i] + " continent follows its marker.");
                    float bottom = markers[i].Position.y + 255f, right = markers[i].Position.x + 335f;
                    Assert.That(bottom <= content.rect.height && right <= content.rect.width, Is.True, Order[i] + " stays inside the scroll content.");
                }
                for (int k = 1; k < markers.Length; k++)
                {
                    var trail = new SerializedObject(content.GetComponentsInChildren<MapRouteGraphic>(true).Single(item => item.name == "Golden World Trail " + k));
                    Assert.That(trail.FindProperty("_from").vector2Value, Is.EqualTo(markers[k - 1].Position + new Vector2(96f, -88f)), "trail " + k);
                    Assert.That(trail.FindProperty("_to").vector2Value, Is.EqualTo(markers[k].Position + new Vector2(96f, -88f)), "trail " + k);
                }
                Assert.That(content.GetComponentsInChildren<MapRouteGraphic>(true), Has.Length.EqualTo(markers.Length - 1));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase("World Map/World Map")]
        [TestCase("Home/Home")]
        public void EverySavedWorldListFollowsTheStoryOrder(string name)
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
            var catalog = AssetDatabase.LoadAssetAtPath<WorldSceneCatalog>(WorldSceneBackdropAuthoring.CatalogPath);
            Assert.That(catalog.Entries.Skip(11).Select(entry => entry.WorldId), Is.EqualTo(Order.Skip(10)), "Added chapters follow the campaign backdrops in story order.");
        }

        [Test]
        public void EachLaterChapterRequiresTheOneBeforeAndPassagesFollowTheRoad()
        {
            for (int i = 1; i < Order.Length; i++)
            {
                var map = Map(Order[i]);
                Assert.That(map.RequiredWorldId, Is.EqualTo(Order[i - 1]), Order[i] + " unlocks after chapter " + i);
                // Campaign worlds name their forward passage differently (Tideglass uses its sigil passage).
                var next = Map(Order[i - 1]).Nodes.Where(node => node.Trigger == NodeTrigger.Portal && node.TargetWorldId == Order[i]).ToArray();
                Assert.That(next, Is.Not.Empty, Order[i - 1] + " leads on to chapter " + (i + 1));
                if (i - 1 >= 9) Assert.That(next.Single().Title, Is.EqualTo(map.DisplayName), "From Astral on, a passage is titled by its destination.");
                if (i >= 10) Assert.That(map.Nodes.Single(node => node.Id == "passage-back").TargetWorldId, Is.EqualTo(Order[i - 1]));
            }
        }

        [Test]
        public void AtlasRevealsOneChapterAtATimeAsTheJourneyReachesEachWorld()
        {
            string directory = Path.Combine(Path.GetTempPath(), "aevareth-sequence-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var session = new WorldSession(Path.Combine(directory, "world-progress.json")) { ExplorationContent = false };
                var verdant = Map(Order[0]); var tideglass = Map(Order[1]); var emberfall = Map(Order[2]);
                Assert.That(session.IsWorldUnlocked(verdant), Is.True, "A new journey opens chapter 1.");
                Assert.That(session.IsWorldUnlocked(tideglass), Is.False, "Chapter 2 waits until chapter 1 is reached.");
                Assert.That(session.TryEnterWorld(tideglass), Is.False, "A locked chapter cannot be entered from the Atlas.");
                Assert.That(session.TryEnterWorld(verdant), Is.True, session.LastError);
                Assert.That(session.IsWorldUnlocked(tideglass), Is.True);
                Assert.That(session.IsWorldUnlocked(emberfall), Is.False, "Chapters are never skipped.");
                Assert.That(session.TryEnterWorld(tideglass), Is.True, session.LastError);
                Assert.That(session.IsWorldUnlocked(emberfall), Is.True);
                Assert.That(session.IsWorldUnlocked(verdant), Is.True, "Reached chapters stay open.");
                var terra = Map(Order[10]); var dragonspire = Map(Order[11]);
                Assert.That(session.IsWorldUnlocked(terra), Is.False);
                Assert.That(session.IsWorldUnlocked(dragonspire), Is.False);
            }
            finally { Directory.Delete(directory, true); }
        }
    }
}
