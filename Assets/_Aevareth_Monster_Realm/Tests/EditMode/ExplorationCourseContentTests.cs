using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Tests.EditMode
{
    public sealed class ExplorationCourseContentTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private Scene _preview;
        [TearDown]
        public void ClosePreview() { if (_preview.IsValid()) EditorSceneManager.ClosePreviewScene(_preview); }
        private static IEnumerable<string> Worlds => RealmAdventureContent.WorldIds.Where(id =>
            string.IsNullOrEmpty(Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD")) || Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD") == id);

        [TestCaseSource(nameof(Worlds))]
        public void SavedWorldHasEightAnimatedRewardBoxesAndNativeOptionalWildlife(string id)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");
            var course = Course(map);
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            float ground = ((Transform)new SerializedObject(points.Single(point => point.Matches(id, "arrival"))).FindProperty("_checkpoint").objectReferenceValue).position.y - .03f;
            var treasures = map.Nodes.Where(node => node.Trigger == NodeTrigger.Treasure).ToArray();
            Assert.That(treasures.Length, Is.EqualTo(4), id);
            foreach (var node in treasures)
            {
                var point = points.Single(item => item.Matches(id, node.Id));
                var chest = (PlatformerTreasureChest)new SerializedObject(point).FindProperty("_chest").objectReferenceValue;
                Assert.That(chest, Is.Not.Null, id + "/" + node.Id);
                var animator = (Animator)new SerializedObject(chest).FindProperty("_animator").objectReferenceValue;
                Assert.That(animator.runtimeAnimatorController, Is.Not.Null);
                Assert.That(node.AllowReplay, Is.False);
                Assert.That(node.RandomTreasureRewards, Is.Not.Null);
                Assert.That(node.HasValidTreasureRewards(CommerceCatalog.Load()), Is.True);
                if (id != "verdant-reach" && node.Id.StartsWith("exploration-cache-", StringComparison.Ordinal))
                    Assert.That(point.GetComponent<BoxCollider2D>().bounds.min.y, Is.GreaterThan(ground + 1.8f), "A raised box must require reaching its shelf.");
            }
            var roaming = map.Nodes.Where(node => node.Id.StartsWith("roaming-wild-", StringComparison.Ordinal)).ToArray();
            int worldIndex = Array.IndexOf(RealmAdventureContent.WorldIds, id);
            Assert.That(worldIndex, Is.GreaterThanOrEqualTo(0));
            Assert.That(roaming.Length, Is.EqualTo(8 + Math.Max(0, worldIndex / 2)), id + " should scale authored habitat density with course width.");
            Assert.That(roaming.Select(node => node.WildPool[0].Id).Distinct().Count(), Is.EqualTo(5));
            foreach (var node in roaming)
            {
                Assert.That(node.Trigger, Is.EqualTo(NodeTrigger.Wild));
                Assert.That(node.IsStory || node.Legendary, Is.False);
                Assert.That(node.WildPool.Length, Is.EqualTo(1));
                Assert.That(node.WildPool[0].Type, Is.EqualTo(MonsterType.Common));
                Assert.That(node.WildPool[0].Element, Is.EqualTo(map.Element));
                Assert.That(points.Count(point => point.Matches(id, node.Id)), Is.EqualTo(1));
            }
        }

        [TestCaseSource(nameof(Worlds))]
        public void SavedLegendaryDiscoveryHasOneUniqueFamilyCluesAndSynchronizedPresentation(string id)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + id + ".asset");
            var secrets = map.Nodes.Where(node => WorldSession.HiddenLegendary(node) != null).ToArray();
            if (map.Element != MapElement.Grass && map.Element != MapElement.Water && map.Element != MapElement.Dark)
            {
                Assert.That(secrets, Is.Empty, "Only Grass, Water and Dark Legendary families remain available.");
                return;
            }
            var course = Course(map);
            Assert.That(secrets.Length, Is.EqualTo(1));
            Assert.That(secrets[0].IsStory, Is.False);
            Assert.That(secrets[0].CaptureResistance, Is.EqualTo(3f));
            Assert.That(secrets[0].Dialogue, Is.Not.Empty);
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(id, secrets[0].Id));
            var reveal = (PlatformerLegendaryReveal)new SerializedObject(point).FindProperty("_legendaryReveal").objectReferenceValue;
            Assert.That(reveal, Is.Not.Null);
            var fields = new SerializedObject(reveal);
            Assert.That(fields.FindProperty("_artwork").objectReferenceValue, Is.Not.Null);
            Assert.That(fields.FindProperty("_particles").objectReferenceValue, Is.Not.Null);
            var motion = fields.FindProperty("_motion").objectReferenceValue as PlatformerDiscoveryMotion;
            Assert.That(motion, Is.Not.Null);
            var motionFields = new SerializedObject(motion);
            var audio = (AudioSource)motionFields.FindProperty("_audio").objectReferenceValue;
            var clip = (AudioClip)motionFields.FindProperty("_revealSound").objectReferenceValue;
            Assert.That(audio.playOnAwake, Is.False);
            Assert.That(clip, Is.Not.Null);
            Assert.That(AssetDatabase.GetAssetPath(clip), Is.EqualTo(Root + "Art/Audio/ElementalDiscoveries/" + id + "-reveal.wav"));
            Assert.That(clip.length, Is.EqualTo(.48f).Within(.02f), "The cue accompanies the elemental reveal beat.");
            var root = course.transform.Find("Exploration Adventure");
            Assert.That(root, Is.Not.Null);
            Assert.That(root.GetComponentsInChildren<TextMesh>(true).Any(text => text.name == "Refuge Clue"), Is.True);
            Assert.That(map.Nodes.Count(node => node.Trigger == NodeTrigger.Boss), Is.EqualTo(1), "The authored final boss remains separate.");
        }

        private GameObject Course(MapDefinition map)
        {
            if (map.Id == "verdant-reach")
            {
                _preview = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Platformer/Verdant Reach.unity");
                return _preview.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single().gameObject;
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/" +
                (map.Id == "tideglass-coast" ? "TideglassPlaceholder" : map.DisplayName.Replace(" ", "") + "Course") + ".prefab");
        }
    }
}
