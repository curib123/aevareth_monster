using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerWorldEncounterAuthoringTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [TestCase("tideglass-coast", "abysswarden", "selendra", "tideclaw")]
        [TestCase("emberfall-peaks", "emberwarden", "fengyra", "pyrekit")]
        [TestCase("zephyr-heights", "galewarden", "garuvia", "zephmoth")]
        [TestCase("stormforge-reach", "stormwarden", "raijun", "voltalet")]
        [TestCase("frostveil-expanse", "glacierwarden", "skadyr", "snowlet")]
        [TestCase("dawnspire-sanctuary", "dawnwarden", "simuriel", "prismwyr")]
        [TestCase("umbral-hollow", "duskwarden", "sphyris", "vesperbat")]
        [TestCase("venomfen-marsh", "thornwarden", "naginara", "venslug")]
        [TestCase("astral-reverie", "mindwarden", "quetzelle", "somni")]
        public void MapUpgradeChangesOnlyGuardianSpeciesAndAddsOneOptionalCanonicalSecret(string worldId, string guardianId, string legendaryId, string oldGuardianId)
        {
            var map = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + worldId + ".asset"));
            try
            {
                string secretId = PlatformerWorldEncounterAuthoring.SecretLocationId(worldId);
                map.Nodes = map.Nodes.Where(node => node.Id != secretId).ToArray();
                var boss = map.Nodes.Single(node => node.Id == "guardian");
                var original = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + oldGuardianId + ".asset");
                boss.TrainerMonster = original;
                string before = EditorJsonUtility.ToJson(map);
                int count = map.Nodes.Length;
                string postgame = JsonUtility.ToJson(map.Nodes.Single(node => node.Id == "adv-legendary"));
                Assert.That(PlatformerWorldEncounterAuthoring.ConfigureMap(map), Is.True);
                Assert.That(boss.TrainerMonster.Id, Is.EqualTo(guardianId));
                Assert.That(boss.TrainerMonster.Type, Is.EqualTo(MonsterType.AncientGuardian));
                Assert.That(map.Nodes.Length, Is.EqualTo(count + 1));
                var hidden = map.Nodes.Single(node => node.Id == secretId);
                Assert.That(hidden.WildPool.Single().Id, Is.EqualTo(legendaryId));
                Assert.That(hidden.WildPool[0].Type, Is.EqualTo(MonsterType.Legendary));
                Assert.That(hidden.Level, Is.EqualTo(1));
                Assert.That(hidden.HideUntilUnlocked && hidden.Legendary && hidden.AllowReplay, Is.True);
                Assert.That(hidden.IsStory, Is.False);
                Assert.That(hidden.PrerequisiteNodeIds, Is.EqualTo(new[] { "wild-ruins" }));
                Assert.That(JsonUtility.ToJson(map.Nodes.Single(node => node.Id == "adv-legendary")), Is.EqualTo(postgame), "Existing postgame investigations retain their species, flags and rewards.");
                string upgraded = EditorJsonUtility.ToJson(map);
                Assert.That(PlatformerWorldEncounterAuthoring.ConfigureMap(map), Is.False);
                Assert.That(EditorJsonUtility.ToJson(map), Is.EqualTo(upgraded));
                map.Nodes = map.Nodes.Where(node => node != hidden).ToArray(); boss.TrainerMonster = original;
                Assert.That(EditorJsonUtility.ToJson(map), Is.EqualTo(before), "Every existing node and map field is retained.");
            }
            finally { Object.DestroyImmediate(map); }
        }

        [Test]
        public void BrokenGuardianStoryGateIsRejectedBeforeEitherMapChange()
        {
            var map = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/tideglass-coast.asset"));
            try
            {
                map.Nodes.Single(node => node.Id == "guardian").RequiredStoryFlag = string.Empty;
                string before = EditorJsonUtility.ToJson(map);
                Assert.Throws<InvalidOperationException>(() => PlatformerWorldEncounterAuthoring.ConfigureMap(map));
                Assert.That(EditorJsonUtility.ToJson(map), Is.EqualTo(before));
            }
            finally { Object.DestroyImmediate(map); }
        }

        [Test]
        public void VerdantCannotBeMutatedBySuccessorAuthoring()
        {
            var map = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset"));
            try
            {
                string before = EditorJsonUtility.ToJson(map);
                Assert.Throws<InvalidOperationException>(() => PlatformerWorldEncounterAuthoring.ConfigureMap(map));
                Assert.That(EditorJsonUtility.ToJson(map), Is.EqualTo(before));
                Assert.That(PlatformerWorldEncounterAuthoring.SecretLocationId(map.Id), Is.EqualTo("secret-kodorei-canopy"));
            }
            finally { Object.DestroyImmediate(map); }
        }

        [Test]
        public void SecretRequiresExplorationMilestoneAndStartsCanonicalLegendaryAtLevelOne()
        {
            var selected = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/tideglass-coast.asset"));
            var map = ScriptableObject.CreateInstance<MapDefinition>();
            try
            {
                PlatformerWorldEncounterAuthoring.ConfigureMap(selected);
                var hidden = selected.Nodes.Single(node => node.Id == PlatformerWorldEncounterAuthoring.SecretLocationId(selected.Id));
                var milestone = new MapNodeDefinition { Id = "wild-ruins", Trigger = NodeTrigger.None };
                map.Id = "secret-test"; map.Nodes = new[] { milestone, hidden };
                var world = new WorldSession(); world.SelectMap(map);
                Assert.That(world.CanReachPlatformerLocation(map, hidden, out _), Is.False);
                Assert.That(world.CompleteNode(map, milestone), Is.True);
                Assert.That(world.CanReachPlatformerLocation(map, hidden, out _), Is.True);
                Assert.That(world.TryBeginPlatformerTravel(map, hidden.Id), Is.True);
                Assert.That(world.ArriveAtNode(), Is.True);
                Assert.That(world.VisitNode(map, hidden.Id, 1), Is.EqualTo(NodeVisitResult.Battle));
                Assert.That(world.Encounter.Enemy.Id, Is.EqualTo("selendra"));
                Assert.That(world.Encounter.Level, Is.EqualTo(1));
            }
            finally { Object.DestroyImmediate(selected); Object.DestroyImmediate(map); }
        }

        [Test]
        public void CourseUpgradeBindsExactlyOneHiddenPointAndPreservesFinalGuardianCheckpoint()
        {
            var map = Object.Instantiate(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/tideglass-coast.asset"));
            var course = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/TideglassPlaceholder.prefab"));
            try
            {
                PlatformerWorldEncounterAuthoring.ConfigureMap(map);
                var boss = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(point => point.Matches(map.Id, "guardian"));
                var bossFields = new SerializedObject(boss);
                var checkpoint = bossFields.FindProperty("_checkpoint").objectReferenceValue;
                Vector3 bossPosition = boss.transform.localPosition;
                PlatformerWorldEncounterAuthoring.ConfigureCourse(course, map, -800f, 0f);
                PlatformerWorldEncounterAuthoring.ConfigureCourse(course, map, -800f, 0f);
                var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
                string hiddenId = PlatformerWorldEncounterAuthoring.SecretLocationId(map.Id);
                var point = points.Single(item => item.Matches(map.Id, hiddenId));
                Assert.That(course.GetComponent<PlatformerAdventureView>().SupportsLocation(map.Id, hiddenId), Is.True);
                Assert.That(point.GetComponent<BoxCollider2D>().isTrigger, Is.True);
                Assert.That(point.transform.localPosition.y, Is.EqualTo(2.55f));
                Assert.That(new SerializedObject(point).FindProperty("_onlyWhenAvailable").boolValue, Is.True);
                Assert.That(boss.transform.localPosition, Is.EqualTo(bossPosition));
                Assert.That(new SerializedObject(boss).FindProperty("_checkpoint").objectReferenceValue, Is.SameAs(checkpoint));
                var actors = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
                var secretActors = Enumerable.Range(0, actors.arraySize).Select(i => actors.GetArrayElementAtIndex(i)).Where(actor =>
                    actor.FindPropertyRelative("WorldId").stringValue == map.Id && actor.FindPropertyRelative("LocationId").stringValue == hiddenId).ToArray();
                Assert.That(secretActors.Length, Is.EqualTo(1));
                var visual = secretActors[0].FindPropertyRelative("Visual").objectReferenceValue as GameObject;
                Assert.That(visual.GetComponentInChildren<SpriteRenderer>(true).sprite, Is.SameAs(map.Nodes.Single(node => node.Id == hiddenId).WildPool[0].Front));
            }
            finally { Object.DestroyImmediate(course); Object.DestroyImmediate(map); }
        }
    }
}
